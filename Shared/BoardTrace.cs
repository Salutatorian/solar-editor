#if WINDOWS
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
#else
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using FontWeights=Avalonia.Media.FontWeight;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    // A dead appliance previews its route on selection. Pinning keeps the
    // original load as the target while switches, cables or other cases change.
    int pinnedTrace,mutedTrace;
    bool traceDetails;
    PowerTrace? trace;
    EnergyReading? tracedMeter;
    StackPanel? tracePanel;
    TextBlock? traceHint,traceStatus;
    readonly Dictionary<int,TextBlock> traceReadings=[];
    static readonly SolidColorBrush routeInk=new(Color.FromRgb(15,32,42));
    static readonly SolidColorBrush routeColor=new(Color.FromRgb(93,239,222));
    static readonly SolidColorBrush stopColor=new(Color.FromRgb(255,130,95));

    void TraceButton(BoardPart d)
    {
        if(!PowerTrace.Supports(d) || pinnedTrace==d.Id)return;
        ButtonRow("Trace power",()=>StartTrace(d.Id));
        if(pinnedTrace!=0 || !d.Spec.Ports.Contains("PLUG"))return;
        traceHint=Caption("");
        traceHint.Foreground=UiTheme.Ink;
        pane.Children.Add(traceHint);
        TraceText();
    }
    void StartTrace(int id)
    {
        pinnedTrace=id;mutedTrace=0;traceDetails=true;
        session.Select(id);Inspect();
        FitTrace();
    }
    void EndTrace()
    {
        mutedTrace=session.Selection;pinnedTrace=0;traceDetails=false;
        Refresh(false);
    }
    void TraceStep(int id)
    {
        traceDetails=false;
        if(HousePanel.IsPanel(Board.Part(id)) && trace is {WallOutlet:>0} path && Board.Part(path.WallOutlet).PanelId==id)
            session.SelectHouseSlot(id,Board.Part(path.WallOutlet).CircuitSlot);
        else session.Select(id);
        session.Fit(true);
        if(trace?.Stop is {LooseWire:>=0} fault && fault.Device==id)
        {
            // A parked plug may be well outside the close-up of its appliance.
            var tip=Board.Path(Board.Wires[fault.LooseWire])[^1];
            session.Camera=new(0,0,.42f,tip.X,tip.Y,tip.Z);
        }
        Inspect();
    }

    void UpdateTrace()
    {
        if(session.Meter is not EnergyReading m)return;
        if(mutedTrace!=session.Selection)mutedTrace=0;
        if(pinnedTrace!=0 && !Board.Parts.Any(p=>p.Id==pinnedTrace && PowerTrace.Supports(p)))
            pinnedTrace=0;
        int id=pinnedTrace;
        if(id==0 && !boardPage && !powerPage && library==null && session.Selected is BoardPart p &&
            p.Id!=mutedTrace && p.Spec.Ports.Contains("PLUG") && !m.Powered.Contains(p.Id))id=p.Id;
        if(ReferenceEquals(tracedMeter,m) && id==(trace?.Target??0))return;
        tracedMeter=m;
        var next=id!=0?EnergySimulation.TracePower(Board,m,id):null;
        // Leave keyboard focus, scroll and projected geometry alone when only
        // watts changed. A timer or a trip can change the route during playback.
        if(next==null || trace==null || next.Stop!=trace.Stop || next.Target!=trace.Target ||
            !next.Hops.SequenceEqual(trace.Hops) || !next.Wires.SequenceEqual(trace.Wires))
        {
            trace=next;
            if(tracePanel!=null && pane.Children.Contains(tracePanel))FillTracePanel();
        }
        if(pane.Children.Count!=0)TraceText();
    }

    void TraceControls()
    {
        traceHint=traceStatus=null;tracePanel=null;traceReadings.Clear();
        if(pinnedTrace==0 || trace==null)return;
        tracePanel=new StackPanel{Margin=new Thickness(0,0,0,7)};
        pane.Children.Add(tracePanel);
        FillTracePanel();
        TraceText();
    }
    void TraceText()
    {
        if(session.Meter is not EnergyReading meter)return;
        var fault=trace?.Stop;
        int step=fault==null?0:1+Array.FindIndex(trace!.Hops,h=>h.Device==fault.Device);
        string reason=fault==null?"":$"Stop at step {step}   ·   #{fault.Device}\n{fault.Reason}";
        if(traceHint!=null)
        {
            traceHint.Text=fault==null?"":reason+"\n"+fault.Action;
#if WINDOWS
            traceHint.Visibility=fault==null?Visibility.Collapsed:Visibility.Visible;
#else
            traceHint.IsVisible=fault!=null;
#endif
        }
        if(trace==null || traceStatus==null || tracePanel==null || !pane.Children.Contains(tracePanel))return;
        traceStatus.Text=fault==null?$"Supplied · {meter.DeviceW.GetValueOrDefault(trace.Target):N0} W":reason;
        foreach(var hop in trace.Hops)
        {
            int id=hop.Device;
            if(!traceReadings.TryGetValue(id,out var text))continue;
            var d=Board.Part(id);
            float watts=meter.DeviceW.GetValueOrDefault(id);
            if(HousePanel.IsPanel(d) && trace.WallOutlet!=0)
            {
                var slot=Board.Part(trace.WallOutlet).CircuitSlot;
                float branch=Board.Parts.Where(p=>p.PanelId==id && p.CircuitSlot==slot).Sum(p=>meter.DeviceW.GetValueOrDefault(p.Id));
                text.Text=$"{branch:N0} W branch · {watts:N0} W panel";
            }
            else if(hop.Socket!=null)text.Text=$"{meter.DeviceW.GetValueOrDefault(trace.Target):N0} W here · {watts:N0} W total";
            else if(d.Spec.Kind is DeviceKind.Inverter or DeviceKind.Battery)text.Text=DeviceReading(d,meter);
            else text.Text=$"{watts:N0} W";
        }
    }
    void FillTracePanel()
    {
        if(tracePanel==null || trace==null)return;
        var controls=tracePanel.Children;
        controls.Clear();traceReadings.Clear();
        int id=trace.Target;
        bool expanded=traceDetails && session.Selection==id && !powerPage && !boardPage && library==null;
        var actions=new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition());actions.ColumnDefinitions.Add(new ColumnDefinition());
        var clear=ButtonFor("End trace",EndTrace);Grid.SetColumn(clear,1);
        actions.Children.Add(expanded?ButtonFor("Fit route",FitTrace):ButtonFor($"Trace #{id}",()=>StartTrace(id)));
        actions.Children.Add(clear);
        if(expanded)controls.Add(Caption($"Power trace   ·   #{id}  {trace.Hops[0].Label}",true));
        controls.Add(actions);
        traceStatus=Caption("",true);
        controls.Add(traceStatus);
        if(trace.Stop is TraceStop fault)
        {
            controls.Add(Caption(fault.Action));
            if(expanded)controls.Add(ButtonFor($"Show stop   ·   #{fault.Device}",()=>TraceStep(fault.Device)));
        }
        if(!expanded)return;
        controls.Add(Caption("Select a step to inspect it."+(trace.WallOutlet!=0?" The dashed line links the outlet to its branch.":"")));
        int step=0;
        foreach(var hop in trace.Hops)
        {
            var line=new DockPanel();
            var badge=TraceNumber(++step,hop.Device==trace.Stop?.Device);
            badge.Margin=new Thickness(0,0,8,0);badge.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(badge,Dock.Left);line.Children.Add(badge);
            var labels=new StackPanel();
            var name=Caption($"#{hop.Device}  {hop.Label}");
            name.Foreground=UiTheme.Ink;name.Margin=default;
            var read=Caption("");read.Margin=default;
            traceReadings[hop.Device]=read;
            labels.Children.Add(name);labels.Children.Add(read);line.Children.Add(labels);
            var button=ButtonFor("",()=>TraceStep(hop.Device));
            AutomationProperties.SetName(button,$"Step {step}, {name.Text}"+(trace.Stop?.Device==hop.Device?", power stops here":""));
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Content=line;
            controls.Add(button);
        }
    }
    static Border TraceNumber(int n,bool fault)=>new(){
        Background=fault?stopColor:routeColor,BorderBrush=routeInk,BorderThickness=new Thickness(1.5),
        CornerRadius=new CornerRadius(14),Height=23,MinWidth=23,Padding=new Thickness(3,0,3,0),
        Child=new TextBlock{Text=n.ToString(),FontWeight=FontWeights.Bold,FontSize=12,Foreground=routeInk,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
    };

    // Fit just the relevant enclosures and routed cables, including loose ends.
    // The camera remains entirely independent of equipment and energy history.
    void FitTrace()
    {
        if(trace==null || WorldHeight<2 || WorldWidth<2)return;
        var low=new Vector3(float.MaxValue);var high=new Vector3(float.MinValue);
        void Include(Vector3 p){low=Vector3.Min(low,p);high=Vector3.Max(high,p);}
        foreach(var hop in trace.Hops)
        {
            var p=Board.Part(hop.Device);
            var r=.0005f*new Vector3(p.Spec.WidthMm,p.Spec.HeightMm,p.Spec.DepthMm);
            Include(p.Center-r);Include(p.Center+r);
        }
        foreach(int index in trace.Wires)foreach(var at in Board.Path(Board.Wires[index]))Include(at);
        var center=(low+high)*.5f;
        float span=Math.Max(high.Y-low.Y,(high.X-low.X)*WorldHeight/WorldWidth);
        session.Camera=new(0,0,Math.Max(.32f,span*1.96f),center.X,center.Y,high.Z);
        Queue();
    }

#if !WINDOWS
    // Exercise the real inspector and switch hit targets in --smoke.
    async Task VerifyPowerTrace()
    {
        var initial=Board;
        int id=Board.Parts.Single(p=>p.Model==WindowAir.Id).Id;
        session.Select(id);Inspect();
        await Task.Delay(120);
        var button=pane.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Content,"Trace power"));
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(120);
        if(Board!=initial || trace is not {Stop:null} || traceLayer.IsHitTestVisible || traceLayer.Children.Count==0)
            throw new Exception("Expected a read-only live trace.");
        var box=trace.Hops.First(h=>h.Socket!=null);
        TraceStep(box.Device);
        void ToggleOutlet()
        {
            var control=BoardSession.Controls(Board.Part(box.Device)).Single(k=>k.Bit==box.Socket![^1]-'1');
            var point=session.Projected(control.At);
            Down(point,0);Up(point,false);
        }
        ToggleOutlet();
        if(trace?.Stop?.Cause!=TraceFault.OutletOff || trace.Stop.Device!=box.Device)
            throw new Exception("A traced outlet did not switch off.");
        ToggleOutlet();
        if(trace is not {Stop:null} || !session.Meter!.Powered.Contains(id))
            throw new Exception("Trace did not recover after switching on.");
        Keys(Avalonia.Input.Key.Escape,false);
        await Task.Delay(120);
        if(trace!=null || traceLayer.Children.Count!=0)throw new Exception("Trace overlay not cleared.");
        Console.WriteLine("Live power trace, outlet switch and recovery verified.");
    }
#endif
}
