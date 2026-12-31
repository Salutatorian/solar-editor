#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    int editingInverter;
    Action<EnergyReading>? refreshInverter;
    readonly TextBlock chargeStatus=StudyUi.Label("",12,true);

    void OpenInverterSettings(int id)
    {
        session.Select(id);editingInverter=id;
        powerPage=false;boardPage=false;library=null;keepScroll=false;
        Refresh(false);
    }

    // Keep the reason for a dark board visible even while editing a load.
    void ChargeBanner(EnergyReading meter)
    {
        string text="";
        var paused=Board.Parts.FirstOrDefault(p=>BoardSession.IsHybrid(p) && meter.Failures.ContainsKey(p.Id));
        if(paused!=null)
        {
            int target=InverterPolicy.For(paused).Restart;
            string reason=meter.Failures[paused.Id].Fault switch
            {
                SupplyFault.NoBank=>(paused.OffMask&1)!=0?"Battery breaker off":"No active battery bank",
                SupplyFault.Overload=>"AC overload · Reduce demand",
                SupplyFault.BranchOverload=>"AC breaker overload · Trace power",
                SupplyFault.BatteryLimit when meter.ChargingOnly.Contains(paused.Id)=>"PV charging · Load exceeds battery limit",
                SupplyFault.BatteryLimit=>"Battery power limit · Reduce demand",
                SupplyFault.GridLimit=>"Grid input limit · Reduce demand",
                SupplyFault.Recovering=>$"PV charging · AC restarts at {target}%",
                _ when meter.MissingSolar.Contains(paused.Id)=>(paused.OffMask&4)!=0?"At reserve · PV switch off":"At reserve · Check PV inputs",
                _=>$"Waiting for solar · AC restarts at {target}%"
            };
            text=meter.PacksByInverter.Count>1?$"#{paused.Id}  {reason}":reason;
        }
        if(meter.GridW>0)text+=(text.Length==0?"":"\n")+$"Grid in   {ShortWatts(meter.GridW)}";
        else if(meter.GridBlocked.Count>0)
            text+=(text.Length==0?"":"\n")+$"Grid unavailable · Check inverter #{meter.GridBlocked.First().Key}";
        chargeStatus.Text=text;
        chargeStatus.Margin=new Thickness(2,text==""?0:6,0,0);
#if WINDOWS
        chargeStatus.Visibility=text==""?Visibility.Collapsed:Visibility.Visible;
#else
        chargeStatus.IsVisible=text!="";
#endif
    }

    static string GridSummary(BoardPart inv,EnergyReading m)
    {
        if(!inv.On)return "Inverter off";
        var policy=InverterPolicy.For(inv);
        if(policy.Grid==GridMode.Off)return "Grid off";
        if(m.GridBlocked.TryGetValue(inv.Id,out string? issue))return issue;
        string source=policy.Grid==GridMode.Simulated?"Simulated grid":"Wired grid";
        if(m.GridActive.Contains(inv.Id))
            return $"{source} · {ShortWatts(m.GridByInverter.GetValueOrDefault(inv.Id))} in · stop {policy.Stop}%";
        if(m.GridRequested.Contains(inv.Id))
            return $"{source} · no draw now · stop {policy.Stop}%";
        return $"{source} · ready at {policy.Start}%";
    }

    void InverterSettings(BoardPart inv)
    {
        int id=inv.Id;
        var policy=InverterPolicy.For(inv);
        var inverters=Board.Parts.Where(BoardSession.IsHybrid).ToArray();
        Heading("Inverter settings");
        if(inverters.Length>1)
        {
            var choose=Choice(inverters.Select(d=>$"#{d.Id}   EG4 {d.Spec.Model}").ToArray(),Array.IndexOf(inverters,inv));
            choose.SelectionChanged+=(_,_)=>{
                if(choose.SelectedIndex>=0 && choose.SelectedIndex<inverters.Length)
                    OpenInverterSettings(inverters[choose.SelectedIndex].Id);
            };
        }
        else Note($"#{id}   EG4 {inv.Spec.Model}");
        var reading=Caption("");pane.Children.Add(reading);
        refreshInverter=m=>
        {
            var part=Board.Part(id);
            var packs=m.PacksByInverter.GetValueOrDefault(id)??[];
            double capacity=packs.Sum(n=>EnergySimulation.CapacityWh(Board.Part(n)));
            string soc=capacity==0?"No active bank":"Bank   "+ChargePercent(packs.Sum(n=>m.State.StoredWh.GetValueOrDefault(n)),capacity);
            float net=packs.Sum(n=>m.DeviceW.GetValueOrDefault(n));
            reading.Text=$"{soc}   ·   {(net<0?"Discharging":net>0?"Charging":"Idle")}   {ShortWatts(Math.Abs(net))}\n"+GridSummary(part,m);
        };
        UpdateMeters();

        TextBox Field(string title,int value,StackPanel column)
        {
            var field=new TextBox{Text=value.ToString(),Margin=new Thickness(2),Padding=new Thickness(6,4,6,4)};
            AutomationProperties.SetName(field,title);
            column.Children.Add(Caption(title));column.Children.Add(field);
            return field;
        }
        (TextBox,TextBox) Fields(string l,int a,string r,int b)
        {
            var line=StudyUi.Columns(1,1);
            var left=StudyUi.Cell(line,new StackPanel(),0);var right=StudyUi.Cell(line,new StackPanel(),1);
            pane.Children.Add(line);
            return (Field(l,a,left),Field(r,b,right));
        }
        Heading("Battery recovery");
        var (reserve,restart)=Fields("Reserve (%)",policy.Reserve,"Restart AC (%)",policy.Restart);
        Note("Without grid support, AC pauses at reserve. Solar refills the bank before AC restarts.");
        Heading("Grid charging");
        var grid=Choice(["Off · solar and battery","Simulated grid · no wires","Wired grid · GRID input"],(int)policy.Grid);
        AutomationProperties.SetName(grid,"Grid source");
        var (start,stop)=Fields("Start (%)",policy.Start,"Stop (%)",policy.Stop);
        var rate=Entry("AC charge limit (W)",policy.ChargeWatts.ToString());
        AutomationProperties.SetName(rate,"AC charge limit (W)");
        var hint=Caption("");pane.Children.Add(hint);
        var lineSwitch=ButtonFor("",()=>{
            if(!session.Toggle(id,3)){Say();return;}
            ReadPower();cached=null;Queue();Say();
        });
        pane.Children.Add(lineSwitch);
        void Inputs()
        {
            bool enabled=grid.SelectedIndex>0;
            start.IsEnabled=stop.IsEnabled=rate.IsEnabled=enabled;
            lineSwitch.IsEnabled=policy.Grid!=GridMode.Off;
            lineSwitch.Content=policy.Grid==GridMode.Off?"Grid input disabled":
                (Board.Part(id).OffMask&8)==0?"Grid input on · Simulate outage":"Grid input off · Restore supply";
            hint.Text=enabled?$"0 W supplies loads only. Max {InverterPolicy.MaxCharge(inv):N0} W. SOC control needs all active BMS links.":
                "No utility energy is used. Choose a grid source to charge at low battery.";
        }
        lineSwitch.Click+=(_,_)=>Inputs();
        grid.SelectionChanged+=(_,_)=>Inputs();
        Inputs();
        static int Integer(TextBox t,string name)
        {
            if(int.TryParse(t.Text,out int n))return n;
            throw new FormatException($"Enter a whole number for {name}.");
        }
        var problem=Caption("");problem.Foreground=StudyUi.Alert;
        pane.Children.Add(problem);
        Pair("Save settings",()=>{
            try
            {
                var selected=(GridMode)grid.SelectedIndex;
                var setting=new InverterPolicy(Integer(reserve,"reserve"),Integer(restart,"restart"),selected,
                    selected==GridMode.Off?policy.Start:Integer(start,"grid start"),
                    selected==GridMode.Off?policy.Stop:Integer(stop,"grid stop"),
                    selected==GridMode.Off?policy.ChargeWatts:Integer(rate,"the AC charge limit"));
                if(!session.ConfigureInverter(id,setting)){problem.Text=session.Message;return;}
                policy=setting;problem.Text="";Inputs();ReadPower();cached=null;Queue();Say();
            }
            catch(FormatException ex){problem.Text=ex.Message;}
        },"Back to inverter",Inspect);
        Note("These are per-inverter simulation settings. Apply the board and save the project to keep them.");
    }
}
