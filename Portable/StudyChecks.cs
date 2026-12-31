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
        // The shortcut must stay outside every inspector, including the custom
        // Wireways form. Returning to power must keep the same board and clock.
        if(!Find(this,"Power simulation").IsEffectivelyEnabled)
            throw new Exception("Missing direct power shortcut in the editor.");
        var board=new BoardWindow(example,1){Width=870,Height=560};
        Open(board);
        var power=Find(board,"Power simulation");
        if(power.GetVisualAncestors().OfType<ScrollViewer>().Any())
            throw new Exception("Power simulation scrolls out of view.");
        var pause=In<Button>(board).Single(x=>x.Content?.ToString()?.StartsWith("Pause  ")==true);
        Click(pause);
        var saved=board.Board;
        foreach(var name in new[]{"Board","House & RV","Inverters","Batteries","Breakers","Combiners & feeds",
            "Appliances","Racks","Wireways","Cables"})
        {
            Click(Find(board,name));board.UpdateLayout();
            if(!power.IsEffectivelyVisible || power.Bounds.Width<100 ||
                In<Button>(board).Any(x=>Equals(x.Content,"Run 24 hours")) ||
                !In<TextBlock>(board).Any(t=>t.Text=="AC out"))
                throw new Exception("Missing persistent meters in "+name);
            Click(power);board.UpdateLayout();
            if(!Find(board,"Run 24 hours").IsEffectivelyEnabled || board.Board!=saved || !Equals(pause.Content,"Run"))
                throw new Exception("Returning to power changed board or playback in "+name);
        }
        Click(Find(board,"Batteries"));
        Click(pause);
        for(int i=0;i<100 && board.Board.Energy!.Seconds==saved.Energy!.Seconds;i++)await Task.Delay(50);
        if(board.Board.Energy!.Seconds<=saved.Energy!.Seconds)throw new Exception("Clock stopped while browsing.");
        Click(power);
        if(!pause.Content!.ToString()!.StartsWith("Pause  "))throw new Exception("Lost running clock on return.");
        board.Close();
        var empty=new BoardWindow(NewScene(),1,true);
        Open(empty);
        if(!Find(empty,"Run 24 hours").IsEnabled || !In<TextBlock>(empty).Any(t=>t.Text=="No bank") || empty.Accepted)
            throw new Exception("Direct power on an empty project created equipment or hid the controls.");
        empty.Close();
        Console.WriteLine("Power simulation stays accessible across all equipment tabs with live and paused clocks.");
        var grid=Project.Read(File.ReadAllText(System.IO.Path.Combine(PortableApp.Samples,"Grid backup practice.solar")));
        var snapshot=grid.Snapshot();
        var backup=new BoardWindow(grid,1){Width=870,Height=560};
        Open(backup);
        var toggle=In<Button>(backup).Single(x=>x.Content?.ToString()?.StartsWith("Pause  ")==true);
        Click(toggle);
        Click(Find(backup,"Inverter settings"));backup.UpdateLayout();
        TextBox Input(string title)=>In<TextBox>(backup).Single(t=>Avalonia.Automation.AutomationProperties.GetName(t)==title);
        var charge=Input("AC charge limit (W)");
        var restart=Input("Restart AC (%)");
        var save=Find(backup,"Save settings");
        if(Input("Reserve (%)").Text!="10" || restart.Text!="20" || Input("Start (%)").Text!="20" ||
            Input("Stop (%)").Text!="40" || charge.Text!="2000")
            throw new Exception("Missing grid thresholds in the compact inspector. "+string.Join(", ",In<TextBox>(backup).Select(f=>f.Text)));
        var before=backup.Board;
        var gridOn=EnergySimulation.Step(grid,before,0);
        if(gridOn.GridW<=0 || gridOn.LoadW<=0 || gridOn.BatteryW<=0)
            throw new Exception("Grid example did not import and recharge.");
        restart.Text="9";Click(save);
        if(before!=backup.Board)throw new Exception("Restart below reserve accepted.");
        restart.Text="20";charge.Text="1200";Click(save);backup.UpdateLayout();
        if(backup.Board.Part(1).Policy?.ChargeWatts!=1200 || EnergySimulation.Step(grid,backup.Board,0).GridW>=gridOn.GridW)
            throw new Exception("Changing the charge limit did not change import.");
        Click(Find(backup,"Grid input on · Simulate outage"));backup.UpdateLayout();
        var cut=EnergySimulation.Step(grid,backup.Board,0);
        if(cut.GridW!=0 || cut.LoadW!=0 || cut.BatteryW<=0 || !cut.ChargingOnly.Contains(1) ||
            !In<TextBlock>(backup).Any(t=>t.Text?.Contains("AC restarts at 20%")==true))
            throw new Exception("Outage did not leave PV recovery active.");
        Click(Find(backup,"Grid input off · Restore supply"));backup.UpdateLayout();
        if(EnergySimulation.Step(grid,backup.Board,0).LoadW<=0)throw new Exception("Grid input failed to restore loads.");
        Click(Find(backup,"Power simulation"));backup.UpdateLayout();
        if(!Find(backup,"Run 24 hours").IsEnabled || !Equals(toggle.Content,"Run"))
            throw new Exception("Inverter settings changed the playback state.");
        backup.Close();
        if(grid.Snapshot()!=snapshot)throw new Exception("Grid preview modified the original project.");
        var gridDay=new DayWindow(grid,grid.Equipment!);
        Open(gridDay);
        await Ready(gridDay,"Shade map");
        var imports=In<ComboBox>(gridDay).Single(c=>Equals(c.SelectedItem,"Battery charge"));
        imports.SelectedItem="Grid import";
        gridDay.UpdateLayout();
        var curves=In<DayPlot>(gridDay).Single().Children.OfType<Avalonia.Controls.Shapes.Polyline>().ToArray();
        if(!Equals(imports.SelectedItem,"Grid import") || curves.Length!=2 ||
            curves.Any(p=>p.Points.Count<577) || curves.All(p=>p.Points.All(q=>q.Y==p.Points[0].Y)))
            throw new Exception("Missing interval grid import comparison.");
        gridDay.Close();
        if(grid.Snapshot()!=snapshot)throw new Exception("Grid day test modified the example.");
        Console.WriteLine("Inverter limits, solar recovery, wired grid outage, restoration and discard verified.");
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
        if(chart.Items.Contains("Grid import"))throw new Exception("Off-grid study advertised a grid input.");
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
