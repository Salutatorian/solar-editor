#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Element=System.Windows.UIElement;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Element=Avalonia.Controls.Control;
using FontWeights=Avalonia.Media.FontWeight;
#endif

namespace SolarEditor;

sealed class ShadeMapWindow:Window
{
    readonly Func<Project> project;
    readonly Sky? dayStart;
    readonly record struct Options(bool Example=false,bool Lower=false,bool Clear=false);
    Options options;
    ShadeMap? study;
    readonly Dictionary<bool,ShadeMap> pins=[];
    readonly ShadePlan plan=new();
    readonly ShadeHours chart=new();
    readonly StackPanel details=new(){Margin=new Thickness(15,0,15,16)};
    readonly TextBlock subtitle=Text("",12.5),status=Text("",12),chartTitle=Text("Hourly panel DC",13,true);
    readonly ComboBox panelList=new(){MaxDropDownHeight=330,HorizontalAlignment=HorizontalAlignment.Stretch};
    readonly ComboBox period=new(){Width=205,MaxDropDownHeight=350,VerticalAlignment=VerticalAlignment.Center};
    readonly Button refresh,pin,example,scenario,locate;
    readonly WrapPanel legend=new(){Margin=new Thickness(12,6,8,4)};
    CancellationTokenSource? running;
    bool closed,binding;
    int hour=-1;
    ShadePanel? chosen;
    string Guide=>study?.Fixed==true?
        "Select a panel to inspect it. Drag to pan, turn the wheel to zoom, or press F to fit.":
        "Select a panel or an hour to inspect it. Drag to pan, turn the wheel to zoom, or press F to fit.";

    public static void Open(Window owner,Func<Project> site,Sky? start=null)
    {
        var map=new ShadeMapWindow(site,start);
#if WINDOWS
        map.Owner=owner;map.Show();
#else
        map.Show(owner);
#endif
    }

    public ShadeMapWindow(Func<Project> site,Sky? start=null)
    {
        project=site;dayStart=start;
        Title="Daily shade map";WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=UiTheme.Surface;Foreground=UiTheme.Ink;FontSize=13;
        MinWidth=790;MinHeight=540;
#if WINDOWS
        FontFamily=new FontFamily("Segoe UI");
        panelList.Foreground=period.Foreground=UiTheme.Ink;
        Width=Math.Min(1160,SystemParameters.WorkArea.Width*.94);Height=Math.Min(785,SystemParameters.WorkArea.Height*.92);
#else
        Width=1120;Height=752;
#endif
        var body=new DockPanel();
        var header=new DockPanel{Margin=new Thickness(15,12,12,4)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        refresh=ButtonFor("Refresh",()=>{if(running!=null)running.Cancel();else Run(options);});
        pin=ButtonFor("Pin result",()=>{
            if(study==null)return;
            if(!pins.Remove(options.Example))pins[options.Example]=study;
            Update();
        });
        example=ButtonFor("Shaded example",()=>Run(new(!options.Example)));
        scenario=ButtonFor("Use clear sky",()=>Run(options.Example?options with {Lower=!options.Lower}:options with {Clear=!options.Clear}));
        foreach(var b in new[]{refresh,pin,example,scenario})actions.Children.Add(b);
        DockIn(header,actions,Dock.Right);
        header.Children.Add(Text("Daily shade map",21,true));
        DockIn(body,header,Dock.Top);
        subtitle.Margin=new Thickness(16,0,16,12);DockIn(body,subtitle,Dock.Top);
        DockIn(body,Rule(),Dock.Top);
        status.Margin=new Thickness(14,7,14,7);DockIn(body,status,Dock.Bottom);
        DockIn(body,Rule(),Dock.Bottom);

        var inspector=new DockPanel{Background=UiTheme.Paper,Width=296};
        panelList.Margin=new Thickness(14,13,14,4);
        DockIn(inspector,panelList,Dock.Top);
        inspector.Children.Add(new ScrollViewer{Content=details,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        DockIn(body,inspector,Dock.Right);

        var work=new DockPanel();
        var controls=new DockPanel{Margin=new Thickness(12,7,10,7)};
        var zoom=new StackPanel{Orientation=Orientation.Horizontal};
        locate=ButtonFor("Locate",plan.Locate);
        zoom.Children.Add(locate);
        zoom.Children.Add(ButtonFor("−",()=>plan.Zoom(-1)));
        zoom.Children.Add(ButtonFor("+",()=>plan.Zoom(1)));
        zoom.Children.Add(ButtonFor("Fit",plan.Fit));
        DockIn(controls,zoom,Dock.Right);
        period.HorizontalAlignment=HorizontalAlignment.Left;
        controls.Children.Add(period);
        DockIn(work,controls,Dock.Top);
        DockIn(work,chart,Dock.Bottom);
        var caption=new DockPanel{Margin=new Thickness(14,9,12,5)};
        DockIn(caption,Key("Lost",ShadeDrawing.Lost),Dock.Right);
        DockIn(caption,Key("Available",ShadeDrawing.Available),Dock.Right);
        caption.Children.Add(chartTitle);DockIn(work,caption,Dock.Bottom);
        DockIn(work,Rule(),Dock.Bottom);
        DockIn(work,legend,Dock.Bottom);
        work.Children.Add(plan);
        body.Children.Add(work);Content=body;

        panelList.SelectionChanged+=(_,_)=>{
            if(binding || study==null)return;
            int index=panelList.SelectedIndex-1;
            chosen=index<0?null:study.Panels[index];
            Update();
        };
        period.SelectionChanged+=(_,_)=>{
            if(binding || study==null || period.SelectedIndex<0)return;
            hour=period.SelectedIndex-1;Update();
        };
        plan.Pick+=Choose;
        plan.Hover+=id=>{
            if(study==null || running!=null)return;
            var hit=study.Panels.FirstOrDefault(p=>p.Id==id);
            status.Text=hit==null?Guide:$"Panel #{hit.Id}  ·  Roof #{hit.Unit.RoofId}  ·  {Describe(hit.Dc[hour],hour)}";
        };
        chart.Pick+=h=>{if(study?.Fixed==false)period.SelectedIndex=h==hour?0:h+1;};
        chart.Hover+=h=>{
            if(study==null || running!=null)return;
            status.Text=h<0?Guide:$"{Period(study,h)}  ·  {Describe((chosen?.Dc??study.Total)[h],h)}"+
                (study.Fixed?"":"  ·  Click to show this hour on the map.");
        };
        void ThemeChanged(){plan.InvalidateVisual();chart.InvalidateVisual();}
        UiTheme.Changed+=ThemeChanged;
        Closed+=(_,_)=>{closed=true;running?.Cancel();UiTheme.Changed-=ThemeChanged;};
        SetActions();
#if WINDOWS
        Loaded+=(_,_)=>Run(default);
#else
        Opened+=(_,_)=>Run(default);
#endif
    }
    static Border Rule()=>new(){Height=1,Background=UiTheme.Rule};
    static void DockIn(DockPanel panel,Element element,Dock side)
    {
        DockPanel.SetDock(element,side);panel.Children.Add(element);
    }
    static TextBlock Text(string value,double size=12.5,bool strong=false)=>new(){
        Text=value,FontSize=size,Foreground=strong?UiTheme.Ink:UiTheme.Muted,TextWrapping=TextWrapping.Wrap,
        FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    static Button ButtonFor(string label,Action onClick)
    {
        var b=new Button{Content=label,Foreground=UiTheme.Ink,Padding=new Thickness(10,5,10,5),Margin=new Thickness(2),MinWidth=31,
            HorizontalContentAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(_,_)=>onClick();
        return b;
    }
    static StackPanel Key(string value,SolidColorBrush paint)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(1,1,12,2)};
        row.Children.Add(new Border{Width=12,Height=12,Background=paint,Margin=new Thickness(0,0,5,0)});
        row.Children.Add(Text(value,11.5));
        return row;
    }

    void SetActions()
    {
        refresh.Content=running==null?"Refresh":"Cancel";
        pin.Content=pins.ContainsKey(options.Example)?"Clear pin":"Pin result";
        pin.IsEnabled=running==null && (study?.Panels.Length>0 || pins.ContainsKey(options.Example));
        example.Content=options.Example?"My project":"Shaded example";
        example.IsEnabled=scenario.IsEnabled=running==null;
        scenario.Content=options.Example?(options.Lower?"Raise east roof":"Lower east roof"):
            (options.Clear?"Use project sun":"Use clear sky");
        bool show=options.Example || options.Clear || (dayStart??project().Sun).Mode!=Mode.Location;
#if WINDOWS
        scenario.Visibility=show?Visibility.Visible:Visibility.Collapsed;
#else
        scenario.IsVisible=show;
#endif
        locate.IsEnabled=chosen!=null;
    }

    // Only the UI thread reads the live project. A cancellation leaves the
    // previous completed study and any pin untouched.
    async void Run(Options next)
    {
        if(running!=null || closed)return;
        using var job=new CancellationTokenSource();
        running=job;SetActions();
        plan.EmptyMessage="Preparing the map…";plan.InvalidateVisual();
        status.Text="Calculating shade across 24 hours…";
        try
        {
            var input=next.Example?ShadeMap.Example(next.Lower):ShadeMap.Snapshot(project());
            Sky? start=next.Example?null:dayStart;
            if(next.Clear)start=ShadeMap.ClearDay(start??input.Sun);
            var progress=new Progress<int>(n=>{
                if(running==job && !closed)status.Text=$"Calculating shade across 24 hours…   {n}%";
            });
            var result=await Task.Run(()=>ShadeMap.Calculate(input,start,job.Token,progress),job.Token);
            job.Token.ThrowIfCancellationRequested();
            if(!closed)Display(result,next);
        }
        catch(OperationCanceledException) when(job.IsCancellationRequested)
        {
            if(!closed)status.Text=study==null?"Cancelled. Choose Refresh to try again.":"Cancelled. Showing the last completed map.";
        }
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or IOException or KeyNotFoundException)
        {
            if(!closed)status.Text=$"Could not build the shade map. {ex.Message}";
        }
        finally
        {
            running=null;
            if(!closed)
            {
                if(study==null){plan.EmptyMessage="Choose Refresh to calculate a new map.";plan.InvalidateVisual();}
                SetActions();
            }
        }
    }
    void Display(ShadeMap result,Options next)
    {
        bool reset=study==null || options.Example!=next.Example || result.Name!=study.Name;
        study=result;options=next;
        chosen=reset?null:study.Panels.FirstOrDefault(p=>p.Id==chosen?.Id);
        if(reset || study.Fixed)hour=-1;
        Title="Daily shade map  ·  "+result.Name;
        subtitle.Text=Summary(result);
        plan.Set(result,reset);
        chart.Study=result;
        binding=true;
        panelList.ItemsSource=new[]{"All panels  ·  "+result.Panels.Length}.Concat(
            result.Panels.Select(p=>$"Panel #{p.Id}   ·   Roof #{p.Unit.RoofId}")).ToArray();
        panelList.SelectedIndex=chosen==null?0:Array.IndexOf(result.Panels,chosen)+1;
        period.ItemsSource=result.Fixed?new[]{"24 hours  ·  Fixed sun"}:new[]{"Full 24 hours"}.Concat(
            Enumerable.Range(0,24).Select(h=>Period(result,h))).ToArray();
        period.SelectedIndex=hour+1;period.IsEnabled=!result.Fixed;
        binding=false;
        legend.Children.Clear();
        if(study.Bypassed)legend.Children.Add(Key("Unlimited sunlight bypasses shade",ShadeDrawing.Swatches[^1]));
        else
        {
            var label=Text("Loss",12,true);label.Margin=new Thickness(0,0,10,1);legend.Children.Add(label);
            for(int i=0;i<ShadeDrawing.Ranges.Length;i++)
                legend.Children.Add(Key(ShadeDrawing.Ranges[i],ShadeDrawing.Swatches[i]));
        }
        Update();
        status.Text=result.Panels.Length==0?"The map includes every panel, even if it has no wiring.":Guide;
    }
    void Choose(int? id)
    {
        if(study==null)return;
        panelList.SelectedIndex=id==null?0:Array.FindIndex(study.Panels,p=>p.Id==id)+1;
    }
    static string Summary(ShadeMap map)
    {
        var sky=map.Start;
        string Offset(Sky s)=>$"UTC{s.Offset:+0.##;-0.##;+0}";
        string end=sky.Offset==map.End.Offset?"":$" {Offset(map.End)}";
        return map.Name+"   /   "+(sky.Mode switch {
            Mode.Location=>$"{sky.Place}   ·   Clear sky   ·   {sky.Time:dd MMM yyyy HH:mm} {Offset(sky)} → {map.End.Time:dd MMM HH:mm}{end}   ·   5 min samples",
            Mode.Weather=>$"{sky.Place}   ·   Weather at {sky.WeatherTime:dd MMM yyyy HH:mm} held for 24 hours. This is a fixed snapshot.",
            Mode.Custom=>$"Custom sun   ·   {sky.Azimuth:0.#}° azimuth, {sky.Elevation:0.#}° altitude held for 24 hours with no night cycle.",
            _=>"Unlimited sunlight   ·   Every panel stays at rated power for 24 hours, regardless of shade or tilt."
        });
    }
    static string Period(ShadeMap map,int h)
    {
        if(map.Fixed)return $"+{h} to +{h+1} h";
        var from=map.Hour(h);var to=map.Hour(h+1);
        return $"{from.Time:dd MMM HH:mm} – {to.Time:HH:mm}"+(map.Start.Offset!=map.End.Offset?$" (UTC{from.Offset:+0.##;-0.##;+0})":"");
    }
    public static string Percent(ShadeEnergy e)=>e.LossPercent switch {
        null=>"—",0=>"0%",<.1=>"<0.1%",var percent=>$"{percent:0.#}%"};
    public static string Energy(double wh)=>wh switch {
        >=1000=>$"{wh/1000:N2} kWh",>0 and <.1=>"<0.1 Wh",<10=>$"{wh:0.#} Wh",_=>$"{wh:N0} Wh"};
    string Describe(ShadeEnergy e,int at)=>study?.Bypassed==true?$"{Energy(e.AvailableWh)} at rated power  ·  Shade bypassed":
        study?.IsNight(at)==true?"Night  ·  No sunlight":
        e.UnshadedWh<=0?"No available light":
        $"{Energy(e.LossWh)} lost ({Percent(e)})  ·  {Energy(e.AvailableWh)} available  ·  {Energy(e.UnshadedWh)} without shade";

    void Update()
    {
        if(study==null)return;
        var series=chosen?.Dc??study.Total;
        var values=series[hour];
        plan.Hour=hour;plan.Selection=chosen?.Id;plan.InvalidateVisual();
        chart.Hour=hour;chart.Series=series;chart.InvalidateVisual();
        chartTitle.Text=chosen==null?"Hourly DC  ·  All panels":$"Hourly DC  ·  Panel #{chosen.Id}";
        SetActions();
        details.Children.Clear();
        void Line(string value,double size=12.5,bool strong=false,double top=5)
        {
            var row=Text(value,size,strong);row.Margin=new Thickness(0,top,0,0);details.Children.Add(row);
        }
        void Metric(string label,string value)
        {
            var row=new DockPanel{Margin=new Thickness(0,7,0,0)};
            DockIn(row,Text(value,13,true),Dock.Right);row.Children.Add(Text(label));details.Children.Add(row);
        }
        void Split(){var rule=Rule();rule.Margin=new Thickness(0,14,0,7);details.Children.Add(rule);}
        if(study.Panels.Length==0)
        {
            Line("No panels yet",16,true);Line("Add a panel in the editor and choose Refresh. Empty racks have no output.");
            return;
        }
        if(chosen!=null)
        {
            Line(chosen.Unit.Module.Name,13,true);
            string facing=chosen.Tilt<.1?"Horizontal":$"{chosen.Tilt:0.#}° tilt  ·  {chosen.Bearing:0.#}° facing";
            Line($"{chosen.Unit.Module.Watts:0.#} W rated  ·  {facing}");
        }
        Line(hour<0?"Shade loss over 24 hours":"Shade loss this hour",13,true,13);
        if(study.Bypassed)Line("Shade bypassed",20,true);
        else if(study.IsNight(hour))Line("Night · No sunlight",20,true);
        else if(values.UnshadedWh<=0)Line("No available light",20,true);
        else Line($"{Energy(values.LossWh)}  ·  {Percent(values)}",22,true);
        Metric("Available panel DC",Energy(values.AvailableWh));
        Metric("Without shade",Energy(values.UnshadedWh));
        if(chosen==null && !study.Bypassed)Metric("Panels with loss",$"{study.Panels.Count(p=>p.Dc[hour].LossWh>0)} / {study.Panels.Length}");
        if(hour>=0)Metric("Full day loss",$"{Energy(series.Day.LossWh)}  ·  {Percent(series.Day)}");
        if(series.PeakSample is int peak)
        {
            var sky=study.SampleTime(peak);
            Metric("24-hour peak loss",$"{series.PeakWatts:N0} W");
            int peakHour=peak/ShadeMap.PerHour;
            var jump=ButtonFor(hour==peakHour?"Full 24 hours":"Show peak hour",()=>period.SelectedIndex=hour==peakHour?0:peakHour+1);
            jump.FontSize=12;jump.Padding=new Thickness(7,3,7,3);
            var row=new DockPanel{Margin=new Thickness(0,5,0,0)};
            DockIn(row,jump,Dock.Right);row.Children.Add(Text($"{sky.Time:dd MMM HH:mm:ss}"));
            details.Children.Add(row);
        }
        else if(!study.HasBeam && values.UnshadedWh>0)Line("No direct sunlight to block. Only diffuse and reflected light contribute.");
        else if(study.Fixed && !study.Bypassed)Line("Constant projection. No peak hour.");
        if(pins.TryGetValue(options.Example,out var before))
        {
            Split();
            Line("Compared with pin",13,true);
            if(ReferenceEquals(before,study))
                Line(options.Example?"Try lowering or raising the east roof to compare.":"Move a panel in the editor and choose Refresh here.");
            else if(before.Start!=study.Start || before.Name!=study.Name)
                Line("The project or sun settings have changed. Return to the pinned conditions or clear the pin.");
            else
            {
                var previous=chosen==null?before.Total:before.Panels.FirstOrDefault(p=>p.Id==chosen.Id)?.Dc;
                if(previous==null)Line("This panel ID was absent from the pinned layout.");
                else
                {
                    var old=previous[hour];double diff=values.LossWh-old.LossWh;
                    Metric("Pinned loss",Energy(old.LossWh)+"  ·  "+Percent(old));
                    Line(Math.Abs(diff)<.0001?"No change in loss":Energy(Math.Abs(diff))+(diff>0?" more loss":" less loss"),14,true);
                    if(chosen==null && before.Panels.Length!=study.Panels.Length)
                        Line($"Panel count changed from {before.Panels.Length} to {study.Panels.Length}.");
                }
            }
        }
        Split();
        var top=study.Panels.Where(p=>p.Dc[hour].LossWh>0).OrderByDescending(p=>p.Dc[hour].LossWh).ThenBy(p=>p.Id).Take(5).ToArray();
        if(top.Length>0)
        {
            Line("Largest panel losses",13,true);
            foreach(var p in top)
            {
                var e=p.Dc[hour];
                var b=ButtonFor($"#{p.Id}    {Energy(e.LossWh)}   ·   {Percent(e)}",()=>Choose(p.Id));
                b.HorizontalAlignment=HorizontalAlignment.Stretch;
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.Margin=new Thickness(0,4,0,0);b.Padding=new Thickness(9,4,9,4);
                details.Children.Add(b);
            }
            Split();
        }
        Line("Panel DC before wiring, inverter and battery limits. All panels count, including unconnected ones.");
        if(dayStart!=null && !options.Example)Line("The map excludes trial panel additions and cloud variation from the 24-hour test.");
        if(!study.Bypassed)Line("Loss compares the same panel with the direct sun unobstructed. Roofs and other panels can block the beam.");
    }
}
