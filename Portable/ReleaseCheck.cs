using System.Net;
using System.Text.Json;

namespace SolarEditor;

// Portable releases are installed by the user. Only the version comes from
// GitHub. Browser navigation always goes to our fixed public releases page.
internal static class ReleaseCheck
{
    internal static readonly Uri Downloads=new("https://github.com/Salutatorian/solar-editor/releases/latest");
    const string Endpoint="https://api.github.com/repos/Salutatorian/solar-editor/releases/latest";
    internal static readonly Version Current=new(typeof(ReleaseCheck).Assembly.GetName().Version!.ToString(3));

    static string Preference
    {
        get
        {
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if(!Path.IsPathFullyQualified(root))throw new IOException("No local settings directory.");
            return Path.Combine(root,"SolarEditor","portable-updates.txt");
        }
    }

    internal static bool Automatic
    {
        get
        {
            try {return File.ReadAllText(Preference)=="on";}
            catch(FileNotFoundException){return true;}
            catch(DirectoryNotFoundException){return true;}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException){return false;}
        }
        set
        {
            string path=Preference;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Project.AtomicSave(path,value?"on":"off");
        }
    }

    internal static Version Parse(JsonElement release)
    {
        if(release.ValueKind==JsonValueKind.Object &&
            release.TryGetProperty("draft",out var draft) && draft.ValueKind==JsonValueKind.False &&
            release.TryGetProperty("prerelease",out var preview) && preview.ValueKind==JsonValueKind.False &&
            release.TryGetProperty("tag_name",out var field) && field.ValueKind==JsonValueKind.String &&
            field.GetString() is {Length:>=5 and <=31} tag)
        {
            string number=tag[0] is 'v' or 'V'?tag[1..]:tag;
            if(Version.TryParse(number,out var v) && v.Build>=0 && v.Revision<0 && v.ToString()==number)return v;
        }
        throw new InvalidDataException("Expected a stable Solar Editor release.");
    }

    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
    {
        Timeout=TimeSpan.FromSeconds(8),
        MaxResponseContentBufferSize=256*1024
    };

    internal static async Task<Version> Latest(CancellationToken cancel)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,Endpoint);
        request.Headers.UserAgent.ParseAdd($"SolarEditor/{Current}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version","2026-03-10");
        using var response=await Client.SendAsync(request,cancel).ConfigureAwait(false);
        if(response.StatusCode!=HttpStatusCode.OK)throw new HttpRequestException();
        using var data=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false));
        return Parse(data.RootElement);
    }
}
