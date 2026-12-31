using System.Diagnostics;
#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using FontWeights=Avalonia.Media.FontWeight;
using Avalonia.Threading;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    readonly DispatcherTimer powerTimer=new(){Interval=TimeSpan.FromMilliseconds(250)};
    readonly DispatcherTimer fanTimer=new(){Interval=TimeSpan.FromMilliseconds(58)};
    readonly Stopwatch fanClock=new();
    float fanAngle;
    readonly DispatcherTimer lidTimer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    readonly Stopwatch playClock=new(),lidClock=new();
    bool powerPage,lifting,recordPlay,keepScroll,manualPause;
    int hinged,rateIndex,seated=15;
    float lidFraction=-1;
    static readonly int[] Rates=[1,2,3,4,5,16,60,300,900,3600];
    TextBlock? totals,bank,notice,now,devicePower;
    Button clockControl=null!;
    readonly TextBlock solarMeter=StudyUi.Label("",14,true);
    readonly TextBlock outputMeter=StudyUi.Label("",14,true);
    readonly TextBlock batteryMeter=StudyUi.Label("",14,true);
    readonly Dictionary<int,TextBlock> meterRows=[];

    void SetupPower()
    {
        fanTimer.Tick+=(_,_)=>{
            var elapsed=fanClock.Elapsed.TotalSeconds;
            fanClock.Restart();
            if(!session.Active && !closed){fanAngle=(fanAngle+(float)elapsed*4)%MathF.Tau;Queue();}
        };
        powerTimer.Tick+=(_,_)=>{
            if(session.Active || closed || !powerTimer.IsEnabled)return;
            double seconds=playClock.Elapsed.TotalSeconds*Rates[rateIndex];
            playClock.Restart();
            Guard(()=>Advance(Math.Min(3600,seconds)));
        };
        lidTimer.Tick+=(_,_)=>{
            float t=Math.Min(1,(float)lidClock.Elapsed.TotalSeconds/.34f);
            float a=t*t*(3-2*t);
            lidFraction=lifting?a:1-a;
            if(t>=1){lidTimer.Stop();lidFraction=-1;hinged=0;}
            cached=null;Queue();
        };
    }
    void AnimateLid(int id,bool opens)
    {
        seated=0;
        for(int i=0;i<4;i++)if(Board.At(new Jack(id,"OUTLET "+(i+1)))!=null)seated|=1<<i;
        hinged=id;lifting=opens;lidFraction=opens?0:1;lidClock.Restart();lidTimer.Start();
        cached=null;Queue();
    }
    void ToggleCover(BoardPart d)
    {
        if(!session.Commit(Board.Replace(d with {Open=!d.Open,Interior=false}))){Say();return;}
        if(PlugFit.Hinged(d.Spec) || d.Spec.Style=="pv-box" || HousePanel.IsPanel(d))AnimateLid(d.Id,!d.Open);
        Inspect();
    }
    Border PowerHeader()
    {
        var stack=new StackPanel();
        var buttons=StudyUi.Columns(1,-108);
        var power=ButtonFor("Power simulation",ShowPower);
        power.FontWeight=FontWeights.SemiBold;
        StudyUi.Cell(buttons,power,0);
        clockControl=StudyUi.Cell(buttons,ButtonFor("Run",PlayPause),1);
        stack.Children.Add(buttons);
        var line=StudyUi.Columns(1,1,1);
        line.Margin=new Thickness(0,6,0,0);
        void Meter(int i,string name,TextBlock value)
        {
            var column=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            var title=StudyUi.Label(name,12,false,UiTheme.Muted);
            value.HorizontalAlignment=title.HorizontalAlignment=HorizontalAlignment.Center;
            column.Children.Add(title);column.Children.Add(value);
            StudyUi.Cell(line,column,i);
        }
        Meter(0,"Solar",solarMeter);Meter(1,"AC out",outputMeter);Meter(2,"Battery",batteryMeter);
        stack.Children.Add(line);
        stack.Children.Add(chargeStatus);
        return new Border{Child=stack,Padding=new Thickness(11,8,11,9),
            BorderBrush=UiTheme.Rule,BorderThickness=new Thickness(0,0,0,1)};
    }
    static string ShortWatts(float watts)=>Math.Abs(watts) switch {
        >=1_000_000=>$"{watts/1_000_000:0.##} MW",
        >=100_000=>$"{watts/1000:0.##} kW",
        _=>$"{watts:N0} W"};
    void ShowPower()
    {
        if(powerPage)
        {
            // Return to the start without rebuilding a partially edited form.
#if WINDOWS
            scroll.ScrollToTop();
#else
            scroll.Offset=default;
#endif
            return;
        }
        library=null;boardPage=false;powerPage=true;keepScroll=false;Refresh(false);
    }
    void ClockDisplay()
    {
        clockControl.Content=powerTimer.IsEnabled?$"Pause  {Rates[rateIndex]:N0}×":"Run";
    }
    void PlaybackSpeed()
    {
        static string Rate(int n)=>n switch {
            1=>"1×   ·   Real time",
            3600=>"3,600×   ·   1 hr / sec",
            >=60=>$"{n:N0}×   ·   {n/60} min / sec",
            _=>$"{n:N0}×   ·   {n} sec / sec"
        };
        var speed=Choice(Rates.Select(Rate).ToArray(),rateIndex);
        speed.SelectionChanged+=(_,_)=>
        {
            if(speed.SelectedIndex<0 || speed.SelectedIndex==rateIndex)return;
            rateIndex=speed.SelectedIndex;
            if(powerTimer.IsEnabled)playClock.Restart();
            ClockDisplay();
        };
        ClockDisplay();
    }
    void PauseTime()
    {
        powerTimer.Stop();fanTimer.Stop();playClock.Reset();recordPlay=false;manualPause=true;
        ClockDisplay();
    }
    void PlayPause()
    {
        if(powerTimer.IsEnabled){PauseTime();return;}
        manualPause=false;playClock.Restart();recordPlay=true;powerTimer.Start();FanMotion();
        ClockDisplay();
    }
    void Jump(int seconds){PauseTime();recordPlay=true;Advance(seconds);}
    void Advance(double seconds)
    {
        if(session.Active || seconds<=0)return;
        if((Board.Energy?.Seconds??0)+seconds>3155760000){PauseTime();status.Text="Time limit reached. Reset the simulation.";return;}
        var next=EnergySimulation.Step(session.Site,Board,seconds);
        if(recordPlay){session.Undo.Push(Board);session.Redo.Clear();recordPlay=false;}
        session.Advance(next.State);
        ReadPower();drawnBoard=null;Queue();
    }
    void FanMotion()
    {
        if(powerTimer.IsEnabled && session.Meter is EnergyReading meter && Board.Parts.Any(p=>
           meter.Powered.Contains(p.Id) && (p.Model=="airking-9212" || p.Model==SplitAir.Id && meter.State.Room(p).Running))){
            if(!fanTimer.IsEnabled){fanClock.Restart();fanTimer.Start();}
        }else fanTimer.Stop();
    }
    void ReadPower()
    {
        // Powered systems run across every equipment pane. Browsing the
        // library on an empty board must not write a new energy snapshot.
        if(!closed && !powerTimer.IsEnabled && !manualPause &&
           Board.Parts.Any(p=>p.On && BoardSession.IsHybrid(p) ||
               AirControl.Supports(p) && Board.Energy?.Rooms?.ContainsKey(p.Id)==true))PlayPause();
        var before=session.Meter;
        session.Meter=EnergySimulation.Step(session.Site,Board,0);
        if(before==null || !before.Powered.SetEquals(session.Meter.Powered) ||
            !before.ChargingOnly.SetEquals(session.Meter.ChargingOnly) ||
            !before.HouseTrips.SetEquals(session.Meter.HouseTrips))cached=null;
        FanMotion();
        UpdateMeters();
    }
    void UpdateMeters()
    {
        if(session.Meter is not EnergyReading m)return;
        // Reuse the meter used for the devices and full power page. Never
        // advance the clock or replace an in-progress edit to show a reading.
        solarMeter.Text=ShortWatts(m.SolarW);
        outputMeter.Text=ShortWatts(m.LoadW);
        batteryMeter.Text=m.CapacityWh>0?ChargePercent(m.StoredWh,m.CapacityWh):"No bank";
        ChargeBanner(m);
        UpdateTrace();
        if(!powerPage)
        {
            if(devicePower!=null && session.Selected is BoardPart d)
                devicePower.Text=DeviceReading(d,m);
            refreshAir?.Invoke(m);
            refreshHouse?.Invoke(m);
            refreshInverter?.Invoke(m);
            return;
        }
        if(totals==null || now==null || bank==null || notice==null)return;
        var elapsed=TimeSpan.FromSeconds(m.State.Seconds);
        var sky=EnergySimulation.SkyAt(session.Site.Sun,m.State.Seconds);
        now.Text=sky.Mode==Mode.Location?$"{sky.Time:ddd d MMM  ·  HH:mm:ss}   local time":
            $"{ApplianceSchedule.ClockAt(sky,m.State.Seconds):HH:mm:ss}   ·   {sky.Mode} sun (fixed)   ·   day {elapsed.Days+1}";
        string flow=m.BatteryW>0?"Charging":m.BatteryW<0?"Discharging":"Idle";
        totals.Text=$"AC demand    {m.DemandW:N0} W\n{flow}    {Math.Abs(m.BatteryW):N0} W";
        bank.Text=(m.CapacityWh>0?$"{ChargePercent(m.StoredWh,m.CapacityWh)}   ·   {Stored(m.StoredWh)} / {m.CapacityWh/1000:0.00} kWh":"No active bank")+
            $"\nBMS   {m.Reporting.Count} of {Board.Parts.Count(p=>p.Spec.Kind==DeviceKind.Battery)} reporting"+
            $"\nSolar   {m.State.ProducedWh/1000:0.000} kWh\nDelivered   {m.State.UsedWh/1000:0.000} kWh"+
            (m.State.ImportedWh>0 || Board.Parts.Any(p=>p.Policy is {Grid:not GridMode.Off})?
                $"\nGrid import   {m.State.ImportedWh/1000:0.000} kWh":"");
        foreach(var d in Board.Parts)
            if(meterRows.TryGetValue(d.Id,out var text))
                text.Text=DeviceReading(d,m)+(d.Schedule==null?"":"\nDaily   "+d.Schedule.Label);
        notice.Text=string.Join("\n",m.Notes);
    }
    static string ChargePercent(double wh,double capacity)=>wh>0 && wh<capacity*.001?"<0.1%":
        wh<capacity && wh>capacity*.999?">99.9%":$"{100*wh/capacity:0.#}%";
    static string Stored(double wh)=>wh>=1000?$"{wh/1000:0.00}":wh>0 && wh<1?"<1 Wh":$"{wh:0.#} Wh";
    static string DeviceReading(BoardPart d,EnergyReading m)
    {
        float watts=m.DeviceW.GetValueOrDefault(d.Id);
        string draw=$"{watts:N0} W";
        if(HousePanel.IsPanel(d))return HousePanel.Reading(d,m);
        if(HousePanel.IsOutlet(d))return $"{draw}  ·  {(m.Powered.Contains(d.Id)?"supplied":"no supply")}";
        if(m.TimerOff.Contains(d.Id) && !AirControl.Supports(d))return "Scheduled off   ·   0 W";
        if(d.Spec.Style=="dhm1b" && d.OffMask==1)return "Tripped · Both poles open";
        if(d.Spec.Kind==DeviceKind.Battery && EnergySimulation.CapacityWh(d)>0)
            return $"{ChargePercent(m.State.StoredWh.GetValueOrDefault(d.Id),EnergySimulation.CapacityWh(d))}   ·   {draw}   ·   {(m.Reporting.Contains(d.Id)?"BMS linked":"local only")}";
        if(BoardSession.IsHybrid(d))return $"PV {m.SolarByInverter.GetValueOrDefault(d.Id):N0} W   ·   AC {draw}   ·   {m.ReportingByInverter.GetValueOrDefault(d.Id)?.Length??0} linked"+
            (d.Policy is {Grid:not GridMode.Off}?"\n"+GridSummary(d,m):"");
        if(AirControl.Supports(d))
        {
            var air=new AirReadout(d,m);
            return $"Room {air.Temperature}\n{air.Target}   ·   Fan {AirControl.For(d).FanName(d)}\n{air.Status}   ·   {draw}";
        }
        if(d.Spec.Style=="appliance" && m.Powered.Contains(d.Id)){
            int volts=d.Model=="ev-240"?240:120;
            return $"{draw}   ·   {volts} V   ·   {watts/volts:0.##} A";
        }
        if(PlugFit.Service(d.Spec) && m.Powered.Contains(d.Id))return $"{draw}   ·   120 / 240 V";
        if(PlugFit.Hinged(d.Spec) || d.Spec.Style is "extension" or "portable-box" or "appliance")
            return $"{draw}   ·   {(m.Powered.Contains(d.Id)?"supplied":!d.On && d.Spec.Style!="extension"?"off":"no supply")}";
        return draw;
    }
    void PowerPane()
    {
        now=Caption("");pane.Children.Add(now);
        Pair("Run 24 hours",OpenDayTest,"Schedules",()=>EditTimers());
        ButtonRow(Board.Variations?"Power variation   ·   On":"Power variation   ·   Off",()=>{
            if(session.Commit(Board with {Variations=!Board.Variations}))Refresh(false);
            else Say();
        });
        PlaybackSpeed();
        Pair("+15 min",()=>Jump(900),"+1 hour",()=>Jump(3600));
        totals=Caption("",true);pane.Children.Add(totals);
        Heading("Battery bank");
        bank=Caption("");pane.Children.Add(bank);
        if(Board.Parts.FirstOrDefault(BoardSession.IsHybrid) is BoardPart first)
            ButtonRow("Inverter settings",()=>OpenInverterSettings(session.Selected is { } device && BoardSession.IsHybrid(device)?device.Id:first.Id));
        Heading("Switches");
        Note("Click a name to inspect it or open its AC remote. Positive battery watts mean charging. AC currents assume unity power factor.");
        meterRows.Clear();
        foreach(var p in Board.Parts.Where(BoardSession.HasSwitch).OrderBy(d=>d.Spec.Kind==DeviceKind.Appliance?0:1))
        {
            int id=p.Id;
            var label=p.Model switch{
                HousePanel.Id=>"House panel",
                "eg4-ll-48"=>"EG4 LL","inv-eg4-6000xp"=>"6000XP","inv-eg4-18kpv"=>"18kPV","inv-eg4-12kpv"=>"12kPV","distribution-4-meter"=>"AC box","ev-240"=>"EV 240 V","rv-120"=>"TT-30 cord","house-service"=>"House","rv-service"=>"RV panel",
                _ when p.Spec.Style=="pv-box"=>"PV combiner",
                _ when p.Spec.Kind==DeviceKind.Breaker=>p.BreakerRole()+" breaker",
                _ when p.Model==WindowAir.Id=>"Window AC",
                _ when p.Model==SplitAir.Id=>"Mini-split",
                _ when p.Model=="vornado-vh2"=>"Heater",
                _ when p.Model=="makita-bo4556"=>"Sander",
                _ when p.Spec.Kind==DeviceKind.Appliance=>p.Spec.Brand,
                _=>p.Spec.Model.Split(' ')[0]};
            Pair($"#{id}  {label}",()=>{session.Select(id);session.Fit(true);Inspect();},SwitchText(p,true),()=>{
                session.Toggle(id,-1);keepScroll=true;Refresh();});
            meterRows[id]=Caption("");pane.Children.Add(meterRows[id]);
        }
        notice=Caption("");pane.Children.Add(notice);
        Note("Variation changes appliance demand and adds passing clouds for Location sun. Custom, live weather snapshots and Unlimited stay fixed. Apply and save to keep the elapsed time and battery levels.");
        var initial=Entry("Initial charge (%)","30");
        ButtonRow("Restart with this charge",()=>{
            var percent=Number(initial,0,100);PauseTime();
            var stored=Board.Parts.Where(p=>p.Spec.Kind==DeviceKind.Battery)
                .ToDictionary(p=>p.Id,p=>EnergySimulation.CapacityWh(p)*percent/100d);
            session.Commit(Board with {Energy=new(0,stored)});ReadPower();Queue();
        });
        UpdateMeters();
    }
    static string SwitchText(BoardPart p,bool showState=false)=>
        p.Spec.Style=="dhm1b" && p.OffMask==1?"Tripped · reset to OFF":
        showState?p.On?"ON   ·   switch off":"OFF   ·   switch on":p.On?"Switch off":"Switch on";
    void SwitchPanel(BoardPart d)
    {
        devicePower=null;
        TraceButton(d);
        if(HousePanel.IsHouse(d.Spec)){HouseEditor(d);return;}
        if(d.Spec.Kind==DeviceKind.BatteryRack){
            Note("Choose a bay or drag a rack battery into an empty slot. Move this frame to move the installed batteries together.");
            for(int k=1;k<=BatteryBays.Count(d);k++){
                int slot=k;
                var installed=Board.Parts.FirstOrDefault(p=>p.Rack==d.Id && p.Slot==slot);
                if(installed!=null)ButtonRow($"Bay {k}   ·   #{installed.Id}  {installed.Spec.Model.Split('·')[0]}",()=>{session.Select(installed.Id);Inspect();});
                else ButtonRow($"Bay {k}   ·   Insert EG4 LL",()=>{if(session.AddToRack(d,slot,"eg4-ll-48"))Inspect();else Say();});
            }
            return;
        }
        if(AirControl.Supports(d)){AirRemote(d);TimerButton(d);return;}
        if(!BoardSession.HasSwitch(d) && d.Spec.Style!="extension")return;
        devicePower=Caption("");pane.Children.Add(devicePower);UpdateMeters();
        if(BoardSession.HasSwitch(d))ButtonRow(SwitchText(d),()=>{session.Toggle(d.Id,-1);Refresh();});
        if(ApplianceSchedule.Supports(d))TimerButton(d);
        void Bit(string name,int index)
        {
            bool live=(d.OffMask&(1<<index))==0;
            ButtonRow($"{name}    ·    {(live?"On":"Off")}",()=>{session.Toggle(d.Id,index);Refresh();});
        }
        if(d.Spec.Kind==DeviceKind.Appliance){
            Note(PlugFit.Label(d,"PLUG")+"   ·   "+$"{Appliances.Demand(d):N0} W nominal");
            if(d.Model=="vornado-vh2")ButtonRow((d.OffMask&1)==0?"High   ·   switch to low":"Low   ·   switch to high",()=>{session.Toggle(d.Id,0);Refresh();});
        }
        if(d.Spec.Style=="dhm1b")Note("One handle switches both poles. The red button trips the breaker. Reset to OFF before switching back on.");
        if(d.Spec.Style=="eg4ll"){
            Bit("Internal breaker",0);
            Note("The blue data lead carries battery status. Use the BMS ports to link the next battery.");
        }
        if(BoardSession.IsHybrid(d)){
            ButtonRow("Inverter settings",()=>OpenInverterSettings(d.Id));
            Bit("Battery breaker",0);Bit("Load breaker",1);Bit("PV disconnect",2);
            if(InverterPolicy.For(d).Grid!=GridMode.Off)Bit("Grid input",3);
            Note("Click the four display buttons for live readings. Battery status requires a BMS link.");
        }
        if(PlugFit.Hinged(d.Spec)){
            for(int i=0;i<4;i++)Bit(PlugFit.Service(d.Spec)?PlugFit.Label(d,"OUTLET "+(i+1)):"Outlet "+(i+1),i);
            Note("Drag an appliance plug onto a numbered cap. It opens as you approach.");
            if(PlugFit.Service(d.Spec))Note("1 and 2 take household plugs. 3 accepts a TT-30 plug. 4 takes the Level 2 charger. The cable thickness is illustrative.");
        }
    }
}
