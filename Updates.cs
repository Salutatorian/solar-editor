using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace SolarEditor;

record UpdateSettings(string Repository, bool Automatic);
record UpdateRelease(Version Version, long AssetId, long Size, string Sha256);

static class GitHubUpdates
{
    static string Metadata(string name) => typeof(Studio).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(m => m.Key == name)?.Value ?? "";

    public static readonly string Repository = Metadata("UpdateRepository");
    public static readonly string Asset = Metadata("UpdateVariant") == "light" ? "SolarEditor-Light.exe" : "SolarEditor.exe";
    public static readonly Version Current = Version.Parse(typeof(Studio).Assembly.GetName().Version!.ToString(3));
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(25),
        MaxResponseContentBufferSize = 2 * 1024 * 1024
    };

    public static bool ValidRepository(string? value)
    {
        if (value is null || value.Length > 140) return false;
        var parts = value.Split('/');
        return parts.Length == 2 && parts[0].Length is >= 1 and <= 39 &&
            Regex.IsMatch(parts[0], @"\A[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*\z", RegexOptions.NonBacktracking) &&
            parts[1] is not ("." or "..") && Regex.IsMatch(parts[1], @"\A[A-Za-z0-9_.-]{1,100}\z");
    }

    static Uri Api(string repo, string endpoint)
    {
        if (!ValidRepository(repo)) throw new InvalidDataException("Enter a valid GitHub owner/repository.");
        return new Uri($"https://api.github.com/repos/{repo}/releases/{endpoint}");
    }

    static HttpRequestMessage Request(Uri address, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd($"SolarEditor/{Current}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        if (address.Host == "api.github.com") request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
        return request;
    }

    public static async Task<UpdateRelease?> Latest(string repo, CancellationToken token)
    {
        using var request = Request(Api(repo, "latest"), "application/vnd.github+json");
        using var response = await Client.SendAsync(request, token);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidDataException("No public release found. Check the repository in Updates.");
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidDataException($"GitHub returned HTTP {(int)response.StatusCode}. Try again later.");
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        return ParseRelease(json.RootElement, repo);
    }

    internal static UpdateRelease? ParseRelease(JsonElement release, string repo)
    {
        var tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!ValidRepository(repo) || release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean() ||
            !Regex.IsMatch(tag, @"\A[vV]?(0|[1-9][0-9]{0,4})(\.(0|[1-9][0-9]{0,4})){2}\z") ||
            !Version.TryParse(tag.TrimStart('v','V'), out var version))
            throw new InvalidDataException("The latest release needs a stable v1.2.3 style tag.");
        if (version <= Current) return null;

        var matches = release.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString() == Asset).ToArray();
        if (matches.Length != 1) throw new InvalidDataException($"The release needs exactly one {Asset}.");
        var file = matches[0];
        var url = file.GetProperty("browser_download_url").GetString();
        var expected = $"https://github.com/{repo}/releases/download/{tag}/{Asset}";
        if (!string.Equals(url, expected, StringComparison.OrdinalIgnoreCase) || file.GetProperty("state").GetString() != "uploaded")
            throw new InvalidDataException("GitHub returned an unexpected release asset.");
        string? digest = file.TryGetProperty("digest", out var value) ? value.GetString() : null;
        if (digest == null || !Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
            throw new InvalidDataException("GitHub did not provide a valid SHA-256 digest.");
        var id = file.GetProperty("id").GetInt64();
        var size = file.GetProperty("size").GetInt64();
        if (id <= 0 || size is <= 0 or > int.MaxValue)
            throw new InvalidDataException("The release asset has invalid metadata.");
        return new(version, id, size, digest[7..]);
    }

    internal static bool AssetHost(Uri url) => url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps &&
        url.IsDefaultPort && url.UserInfo.Length == 0 && url.Fragment.Length == 0 &&
        url.IdnHost is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com";

    public static async Task Download(string repo, UpdateRelease release, string destination,
        IProgress<int> progress, CancellationToken token)
    {
        var url = Api(repo, $"assets/{release.AssetId}");
        for (int redirect = 0; redirect <= 3; redirect++)
        {
            using var request = Request(url, "application/octet-stream");
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect &&
                response.Headers.Location is Uri next && AssetHost(next))
            {
                url = next;
                continue;
            }
            if (response.StatusCode != HttpStatusCode.OK ||
                response.Content.Headers.ContentLength is long length && length != release.Size)
                throw new InvalidDataException("GitHub returned an unexpected download response.");
            await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            var buffer = new byte[81920];
            long received = 0;
            int last = -1;
            while (true)
            {
                int count = await source.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
                if (count == 0) break;
                received += count;
                if (received > release.Size) throw new InvalidDataException("Download exceeds its declared size.");
                await output.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                int percent = (int)(received * 100 / release.Size);
                if (percent != last) progress.Report(last = percent);
            }
            if (received != release.Size) throw new InvalidDataException("Download incomplete. Try again.");
            return;
        }
        throw new InvalidDataException("GitHub redirected the download too many times.");
    }
}

partial class Studio
{
    static string UpdatesFile => Path.Combine(Data, "updates.json");

    static UpdateSettings ReadUpdates()
    {
        var baked = GitHubUpdates.Repository;
        try
        {
            if (File.Exists(UpdatesFile))
            {
                var saved = JsonSerializer.Deserialize<UpdateSettings>(File.ReadAllText(UpdatesFile));
                if (saved != null && GitHubUpdates.ValidRepository(saved.Repository) &&
                    (baked.Length == 0 || string.Equals(saved.Repository, baked, StringComparison.OrdinalIgnoreCase)))
                    return saved;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        return new(baked, GitHubUpdates.ValidRepository(baked));
    }

    FrameworkElement UpdateControl()
    {
        var settings = ReadUpdates();
        UpdateRelease? release = null;
        string? package = null;
        string? lastError = null;
        var lifetime = new CancellationTokenSource();
        var options = Btn("Updates…", () => { });
        var action = Btn("", () => { }, true);
        var panel = Horizontal(options, action);
        foreach (Button b in panel.Children)
        {
            b.MinHeight = 21;
            b.FontSize = 12;
            b.Margin = new(2,0,2,0);
            b.Padding = new(6,1,6,1);
        }

        void ShowState(string? busy = null)
        {
            options.IsEnabled = busy == null;
            options.ToolTip = lastError ?? $"Solar Editor {GitHubUpdates.Current} • Update preferences";
            action.IsEnabled = busy == null;
            action.Visibility = release != null || busy != null ? Visibility.Visible : Visibility.Collapsed;
            action.Content = busy ?? (package == null ? $"Download {release?.Version}" : $"Install {release?.Version}…");
            action.ToolTip = $"{settings.Repository} / {GitHubUpdates.Asset}";
        }

        async Task Run(bool check)
        {
            if (!options.IsEnabled) return;
            lastError = null;
            try
            {
                if (check)
                {
                    ShowState("Checking…");
                    var next = await GitHubUpdates.Latest(settings.Repository, lifetime.Token);
                    if (release != next)
                    {
                        UpdateInstall.Discard(package);
                        package = null;
                        release = next;
                    }
                    if (next == null) Notice($"Solar Editor {GitHubUpdates.Current} is up to date.");
                }
                else if (release != null && package == null)
                {
                    ShowState("Downloading 0%");
                    var candidate = Path.Combine(Data, $"update-{Guid.NewGuid():N}.download");
                    try
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                        timeout.CancelAfter(TimeSpan.FromMinutes(15));
                        var progress = new Progress<int>(percent =>
                        {
                            if (!action.IsEnabled) action.Content = percent == 100 ? "Verifying…" : $"Downloading {percent}%";
                        });
                        await GitHubUpdates.Download(settings.Repository, release, candidate, progress, timeout.Token);
                        await Task.Run(() => UpdateInstall.Verify(candidate, release), timeout.Token);
                        lifetime.Token.ThrowIfCancellationRequested();
                        package = candidate;
                        Notice("Download verified. Choose Install to update and restart.");
                    }
                    finally { if (package == null) UpdateInstall.Discard(candidate); }
                }
                else if (release != null && package != null)
                {
                    if (MessageBox.Show(this, $"Install Solar Editor {release.Version} from {settings.Repository} and restart?",
                        "Install update", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    ShowState("Preparing…");
                    await InstallUpdate(package, release, lifetime.Token);
                }
            }
            catch (Exception ex)
            {
                if (!lifetime.IsCancellationRequested)
                {
                    string message = ex switch
                    {
                        OperationCanceledException => "Update timed out. Try again.",
                        HttpRequestException => "Could not reach GitHub. Check your connection and try again.",
                        JsonException or KeyNotFoundException => "GitHub returned incomplete release information.",
                        _ => ex.Message
                    };
                    Notice(message);
                    lastError = message;
                    if (package != null && ex is InvalidDataException or BadImageFormatException)
                    {
                        UpdateInstall.Discard(package);
                        package = null;
                    }
                }
            }
            finally { ShowState(); }
        }

        options.Click += async (_, _) =>
        {
            if (UpdateDialog(settings) is not UpdateSettings next) return;
            if (next.Repository != settings.Repository)
            {
                UpdateInstall.Discard(package);
                package = null;
                release = null;
            }
            settings = next;
            ShowState();
            if (settings.Repository.Length > 0) await Run(true);
        };
        action.Click += async (_, _) => await Run(false);
        Closed += (_, _) =>
        {
            lifetime.Cancel();
            UpdateInstall.Discard(package);
        };
        if (settings.Automatic) Loaded += async (_, _) => await Run(true);
        ShowState();
        return panel;
    }

    UpdateSettings? UpdateDialog(UpdateSettings current)
    {
        LeaveFlight();
        var dialog = new Window
        {
            Owner=this, WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Title="Solar Editor updates", SizeToContent=SizeToContent.Height, Width=420,
            ShowInTaskbar=false, ResizeMode=ResizeMode.NoResize, Background=White, FontFamily=FontFamily
        };
        var page = new StackPanel { Margin=new(18) };
        dialog.Content = page;
        bool fixedRepo = GitHubUpdates.Repository.Length > 0;
        var repo = Input(current.Repository);
        repo.IsReadOnly = fixedRepo;
        repo.MaxLength = 140;
        page.Children.Add(Text($"Solar Editor {GitHubUpdates.Current}  •  {GitHubUpdates.Asset}",14,true));
        page.Children.Add(new TextBlock { Text="GitHub repository (owner/repository)", Margin=new(0,16,0,3) });
        page.Children.Add(repo);
        if(fixedRepo && GitHubUpdates.ValidRepository(current.Repository))
            page.Children.Add(Btn("Release notes and downloads",()=>Attempt(()=>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    $"https://github.com/{current.Repository}/releases/latest"){UseShellExecute=true}))));
        var trust = new CheckBox { Content="I trust this repository to supply executable updates",
            IsChecked=current.Repository.Length>0, Margin=new(1,8,0,0) };
        if (!fixedRepo) page.Children.Add(trust);
        repo.TextChanged += (_, _) => trust.IsChecked = false;
        var auto = new CheckBox { Content="Check GitHub automatically at startup",
            IsChecked=current.Automatic, Margin=new(1,8,0,0) };
        page.Children.Add(auto);
        page.Children.Add(new TextBlock { Text="You choose when to download and install each release.",
            TextWrapping=TextWrapping.Wrap, Foreground=Muted, Margin=new(0,8,0,14) });
        var validation = new TextBlock { TextWrapping=TextWrapping.Wrap, Foreground=Ink };
        page.Children.Add(validation);
        UpdateSettings? answer = null;
        void SaveOptions(UpdateSettings next)
        {
            try
            {
                Project.AtomicSave(UpdatesFile, JsonSerializer.Serialize(next));
                answer = next;
                dialog.DialogResult = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { validation.Text=ex.Message; }
        }
        var buttons = new DockPanel { LastChildFill=false };
        if (!fixedRepo && current.Repository.Length>0)
            DockIn(buttons, Btn("Disconnect", () => SaveOptions(new("",false))), Dock.Left);
        var check = Btn("Save and check", () =>
        {
            string id = repo.Text.Trim();
            if (!GitHubUpdates.ValidRepository(id)) validation.Text="Enter a GitHub repository as owner/repository.";
            else if (trust.IsChecked!=true) validation.Text="Confirm that you trust the repository first.";
            else SaveOptions(new(id,auto.IsChecked==true));
        }, true);
        check.IsDefault = true;
        var cancel=Btn("Cancel",()=>dialog.Close());
        cancel.IsCancel = true;
        DockIn(buttons,check,Dock.Right);
        DockIn(buttons,cancel,Dock.Right);
        page.Children.Add(buttons);
        return dialog.ShowDialog()==true ? answer : null;
    }
}
