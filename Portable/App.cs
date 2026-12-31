using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace SolarEditor;

internal sealed class PortableApp : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if(args.Contains("--check"))return Check();
        return AppBuilder.Configure<PortableApp>().UsePlatformDetect().WithInterFont()
            .StartWithClassicDesktopLifetime(args);
    }

    internal static string Samples
    {
        get
        {
            var bundled=Path.Combine(AppContext.BaseDirectory,"..","Resources","Examples");
            return OperatingSystem.IsMacOS() && Directory.Exists(bundled)?bundled:Path.Combine(AppContext.BaseDirectory,"Examples");
        }
    }

    static int Check()
    {
        var scenes=Directory.GetFiles(Samples,"*.solar");
        if(scenes.Length<10 || Module.Catalog.Count<22000)throw new Exception("Missing sample projects or catalog.");
        var renderer=new SoftwareRenderer();
        foreach(var sample in scenes)
        {
            var site=Project.Read(File.ReadAllText(sample));
            var copy=Project.Read(site.Snapshot());
            if(copy.Units.Count!=site.Units.Count)throw new Exception("Failed project round trip.");
            var pixels=renderer.Draw(new Scene(site,0,0,false,false,true),site,480,320);
            if(pixels.Length!=480*320*4 || pixels.Where((_,index)=>index%4==0).Distinct().Count()<5)
                throw new Exception("Empty viewport: "+sample);
            Console.WriteLine(Path.GetFileName(sample)+" rendered");
        }
        Console.WriteLine($"{scenes.Length} projects and {Module.Catalog.Count} panels verified");
        return 0;
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        UiTheme.Initialize();
        using var icon=typeof(PortableApp).Assembly.GetManifestResourceStream("SolarEditor.Icon.png")
            ??throw new InvalidOperationException("Missing application icon.");
        Styles.Add(new Style(s=>s.OfType<Window>()) {
            Setters={new Setter(Window.BackgroundProperty,UiTheme.Surface),new Setter(Window.ForegroundProperty,UiTheme.Ink),
                new Setter(Window.IconProperty,new WindowIcon(icon))}
        });
        Styles.Add(new Style(s=>s.OfType<Button>()) {
            Setters={new Setter(Button.PaddingProperty,new Thickness(9,5)),new Setter(Button.FontSizeProperty,13d)}
        });
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args=desktop.Args??[];
            var editor=new PortableWindow(args.FirstOrDefault(a=>a.EndsWith(".solar",StringComparison.OrdinalIgnoreCase)));
            desktop.MainWindow=editor;
            if(args.Contains("--smoke"))
            {
                if(OperatingSystem.IsWindows())
                {
                    editor.WindowStartupLocation=WindowStartupLocation.Manual;
                    editor.Position=new PixelPoint(-4000,-3000);
                    editor.ShowActivated=false;editor.ShowInTaskbar=false;
                }
                editor.Opened+=(_,_)=>Dispatcher.UIThread.Post(async ()=>{
                    try { await editor.Verify(); desktop.Shutdown(0); }
                    catch(Exception e){Console.Error.WriteLine(e); Environment.Exit(1);}
                },DispatcherPriority.ApplicationIdle);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
