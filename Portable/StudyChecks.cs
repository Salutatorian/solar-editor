using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SolarEditor;

internal sealed partial class PortableWindow
{
    // Exercise the dialogs from the installed archive, including the async
    // results and validation paths that headless model checks do not cover.
    async Task VerifyStudies()
    {
        var example=Project.Read(File.ReadAllText(System.IO.Path.Combine(PortableApp.Samples,"Overnight practice.solar")));
        var original=example.Snapshot();
        var b=example.Equipment!;
        void Open(Window window)
        {
            if(OperatingSystem.IsWindows())
            {
                window.WindowStartupLocation=WindowStartupLocation.Manual;
                window.Position=new PixelPoint(-4400,-3000);
                window.ShowActivated=false;
                window.ShowInTaskbar=false;
            }
            window.Show(this);
            window.UpdateLayout();
        }
        static IEnumerable<T> In<T>(Window w) where T:Control=>w.GetVisualDescendants().OfType<T>();
        static Button Find(Window w,string label)=>In<Button>(w).Single(x=>Equals(x.Content,label));
        static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static async Task Ready(Window w,string label)
        {
            for(int i=0;i<400;i++)
            {
                if(In<Button>(w).Any(x=>Equals(x.Content,label) && x.IsEffectivelyEnabled))return;
                await Task.Delay(50);
            }
            throw new Exception(w.Title+" missing result control "+label);
        }
        var timer=new ScheduleWindow(b,example.Sun,12);
        Open(timer);
        await Ready(timer,"Save schedules");
        var clock=In<TextBox>(timer).First();
        if(clock.Text!="21:30")throw new Exception("Wrong timer in focus.");
        clock.Text="28:08";
        Click(Find(timer,"Save schedules"));
        if(!timer.IsVisible || timer.Edited!=null)throw new Exception("Invalid start time accepted.");
        clock.Text="22:15";
        Click(Find(timer,"Save schedules"));
        if(timer.Edited?.Part(12).Schedule?.Periods.First().Start!=1335)
            throw new Exception("Edited schedule did not commit.");
        var day=new DayWindow(example,b);
        Open(day);
        await Ready(day,"A   First gap");
        var slider=In<Slider>(day).Single();
        double dawn=slider.Value;
        Click(Find(day,"A   First gap"));
        if(dawn<=slider.Value || dawn<=18*3600 || dawn>=22*3600)
            throw new Exception("First gap must precede local sunrise in Overnight practice.");
        var chart=In<ComboBox>(day).Single(c=>Equals(c.SelectedItem,"Battery charge"));
        chart.SelectedItem="Room temperature";
        day.UpdateLayout();
        if(!Equals(chart.SelectedItem,"Room temperature") || !In<DayPlot>(day).Any(p=>p.Children.Count>25))
            throw new Exception("Missing room comparison plot.");
        day.Close();
        var shade=new ShadeMapWindow(()=>example);
        Open(shade);
        await Ready(shade,"Pin result");
        Click(Find(shade,"Shaded example"));
        await Ready(shade,"Lower east roof");
        Click(Find(shade,"Pin result"));
        Click(Find(shade,"Lower east roof"));
        await Ready(shade,"Raise east roof");
        if(!Find(shade,"Clear pin").IsEnabled)throw new Exception("Shade reference was lost.");
        shade.Close();
        if(example.Snapshot()!=original)throw new Exception("A study modified the practice project.");
        Console.WriteLine("Overnight schedule, sunrise, supply gap, temperature chart and pinned shade comparison passed.");
    }
}
