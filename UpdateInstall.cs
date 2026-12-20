using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32.SafeHandles;

namespace SolarEditor;

static class UpdateInstall
{
    public static void Discard(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Verify(string path, UpdateRelease release)
    {
        using var input = File.OpenRead(path);
        if (release.Version <= GitHubUpdates.Current || input.Length != release.Size ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(input), Convert.FromHexString(release.Sha256)))
            throw new InvalidDataException("The download failed size, version or SHA-256 verification.");
        input.Position = 0;
        using var reader = new PEReader(input, PEStreamOptions.LeaveOpen);
        var info = FileVersionInfo.GetVersionInfo(path);
        if (reader.PEHeaders.CoffHeader.Machine != Machine.Amd64 ||
            reader.PEHeaders.PEHeader?.Subsystem != Subsystem.WindowsGui ||
            (reader.PEHeaders.CoffHeader.Characteristics & Characteristics.Dll) != 0 ||
            info.ProductName != "SolarEditor" || info.OriginalFilename != "SolarEditor.dll" ||
            new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) != release.Version ||
            info.FilePrivatePart != 0)
            throw new InvalidDataException("This file does not match the expected Windows x64 Solar Editor release.");
    }

    public static void RequireSameFile(string a, string b)
    {
        using var left = File.OpenRead(a);
        using var right = File.OpenRead(b);
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(left), SHA256.HashData(right)))
            throw new InvalidDataException("The running editor changed during installation.");
    }
}

partial class Studio
{
    const string InstallFlag = "--solar-install", RestartFlag = "--solar-updated";
    static string HelperFile(string id) => Path.Combine(Data, $"update-helper-{id}.exe");
    static string StageFile(string target, string id) => Path.Combine(Path.GetDirectoryName(target)!, $".solar-{id}.tmp");
    static string UpdatePipe(string id) => "SolarEditor.Update." + id;

    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);

    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);

    static Process RunEditor(string exe, string flag, string id)
    {
        var start = new ProcessStartInfo(exe)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false,
            ArgumentList = { flag, id }
        };
        return Process.Start(start) ?? throw new IOException("Could not start Solar Editor.");
    }

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification="An empty location identifies the portable bundle.")]
    async Task InstallUpdate(string package, UpdateRelease release, CancellationToken token)
    {
        if (typeof(Studio).Assembly.Location.Length != 0 || Environment.ProcessPath is not string target ||
            !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || new Uri(target).IsUnc)
            throw new InvalidOperationException("Only a local portable Solar Editor executable can update itself.");

        string id = Guid.NewGuid().ToString("N"), helper = HelperFile(id), stage = StageFile(target, id);
        bool confirmed = false;
        Process? child = null;
        try
        {
            // The stage is on the destination volume so File.Replace can do an atomic swap.
            await Task.Run(() =>
            {
                File.Copy(package, stage);
                UpdateInstall.Verify(stage, release);
                token.ThrowIfCancellationRequested();
                File.Copy(target, helper);
                UpdateInstall.RequireSameFile(target, helper);
            }, token);
            token.ThrowIfCancellationRequested();

            using var pipe = new NamedPipeServerStream(UpdatePipe(id), PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            child = RunEditor(helper, InstallFlag, id);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            await pipe.WaitForConnectionAsync(timeout.Token);
            byte[] ack = new byte[1];
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint pid) || pid != child.Id ||
                await pipe.ReadAsync(ack, timeout.Token) != 1 || ack[0] != 1)
                throw new IOException("The update helper could not be verified.");

            // Closing invokes CanLeave, including Save and Cancel. No commit is sent on Cancel.
            void Commit(object? sender, EventArgs args)
            {
                using var writer = new BinaryWriter(pipe, System.Text.Encoding.UTF8, true);
                writer.Write(JsonSerializer.Serialize(release));
                writer.Flush();
                confirmed = true;
            }
            Closed += Commit;
            try { Close(); }
            finally { Closed -= Commit; }
        }
        finally
        {
            if (!confirmed)
            {
                UpdateInstall.Discard(stage);
                if (child != null) await Task.Run(() => child.WaitForExit(2500));
                UpdateInstall.Discard(helper);
            }
            child?.Dispose();
        }
    }

    public static bool HandleUpdate(string[] args)
    {
        if (args.Length == 0 || args[0] is not (InstallFlag or RestartFlag)) return false;
        if (args.Length != 2 || !Guid.TryParseExact(args[1], "N", out _)) return true;
        string id = args[1], helper = HelperFile(id);
        if (args[0] == RestartFlag)
        {
            UpdateInstall.Discard(helper);
            return false;
        }
        // Neither the destination nor any executable path comes from command-line data.
        if (!string.Equals(Environment.ProcessPath, helper, StringComparison.OrdinalIgnoreCase)) return true;
        string? stage = null;
        try
        {
            using var pipe = new NamedPipeClientStream(".", UpdatePipe(id), PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect(10000);
            if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid)) return true;
            using var parent = Process.GetProcessById(checked((int)pid));
            string target = parent.MainModule!.FileName;
            UpdateInstall.RequireSameFile(target, helper);
            pipe.WriteByte(1);
            pipe.Flush();
            using var reader = new BinaryReader(pipe);
            var release = JsonSerializer.Deserialize<UpdateRelease>(reader.ReadString()) ?? throw new InvalidDataException();
            stage = StageFile(target, id);
            if (!parent.WaitForExit(30000)) throw new IOException("The editor is still running.");
            UpdateInstall.RequireSameFile(target, helper);
            UpdateInstall.Verify(stage, release);
            string backup = target + "." + id + ".bak";
            File.Replace(stage, target, backup);
            try
            {
                using var locked = File.OpenRead(target);
                UpdateInstall.Verify(target, release);
                using var editor = RunEditor(target, RestartFlag, id);
            }
            catch
            {
                File.Replace(backup, target, null);
                throw;
            }
            UpdateInstall.Discard(backup);
        }
        catch (EndOfStreamException) when (stage == null) { } // Save prompt was cancelled.
        catch (Exception ex)
        {
            MessageBox.Show("Update could not finish. " + ex.Message, "Solar Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { UpdateInstall.Discard(stage); }
        return true;
    }
}
