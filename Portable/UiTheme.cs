using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace SolarEditor;

internal static class UiTheme
{
    // The renderer may sample Dark off the UI thread. Only controls use the
    // brushes, which keep their identities so open editors retain input/focus.
    static volatile bool dark=true;
    public static bool Dark=>dark;
    public static string ToggleText=>Dark?"Light mode":"Dark mode";
    public static event Action? Changed;

    public static SolidColorBrush Ink {get;}=new();
    public static SolidColorBrush Muted {get;}=new();
    public static SolidColorBrush Surface {get;}=new();
    public static SolidColorBrush Paper {get;}=new();
    public static SolidColorBrush Canvas {get;}=new();
    public static SolidColorBrush Rule {get;}=new();

    static string? preference;
    internal static void Initialize()
    {
        if(!Environment.GetCommandLineArgs().Any(arg=>arg is "--smoke" or "--check" or "--test"))
        {
            var root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if(Path.IsPathFullyQualified(root))
            {
                preference=Path.Combine(root,"SolarEditor","portable-theme.txt");
                try {dark=File.ReadAllText(preference)!="light";}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){dark=true;}
            }
        }
        Apply();
    }

    static void Apply()
    {
        Ink.Color=Color.Parse(Dark?"#F2F3F5":"#161616");
        Muted.Color=Color.Parse(Dark?"#BDC1C7":"#555555");
        Surface.Color=Color.Parse(Dark?"#151618":"#FFFFFF");
        Paper.Color=Color.Parse(Dark?"#1C1D20":"#F2F2F2");
        Canvas.Color=Color.Parse(Dark?"#202226":"#DEDEDE");
        Rule.Color=Color.Parse(Dark?"#474B51":"#CCCCCC");
        if(Application.Current is { } app)
            app.RequestedThemeVariant=Dark?ThemeVariant.Dark:ThemeVariant.Light;
    }

    public static void Toggle()
    {
        dark=!dark;
        Apply();
        Changed?.Invoke();
        if(preference==null)return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(preference)!);
            Project.AtomicSave(preference,Dark?"dark":"light");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            // A read-only profile should still allow switching for this session.
            Console.Error.WriteLine("Could not save the theme preference. "+ex.Message);
        }
    }
}
