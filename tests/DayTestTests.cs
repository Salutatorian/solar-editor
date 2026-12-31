using SolarEditor;
using static SolarEditor.EnergySimulation;

static class DayTestTests
{
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception("Day test · "+text);
    }
    static void Near(double actual,double expected,string label,double tolerance=.001)=>
        Check(Math.Abs(actual-expected)<=tolerance,$"{label} ({actual}, expected {expected})");

    static PowerBoard Just(PowerBoard b,int id)=>b with {
        Parts=b.Parts.Select(d=>ApplianceSchedule.Supports(d)?d with {On=d.Id==id,Schedule=null}:d).ToArray(),
        Variations=false};
    static PowerBoard Timed(PowerBoard b,int id,params RunPeriod[] hours)=>
        b.Replace(b.Part(id) with {Schedule=new(hours)});

    public static void Run()
    {
        Timers();
        ClockChanges();
        Study();
        SupplyGaps();
        PartialGaps();
        GridImports();
    }

    static void Timers()
    {
        Check(new ApplianceSchedule([new(0,120),new(120,180),new(1234,0)]).Valid(),"adjacent runs");
        foreach(var invalid in new RunPeriod[][]{[],[new(-1,34)],[new(1,1440)],[new(45,45)],
            [new(1400,20),new(19,25)],[new(720,820),new(800,801)]})
            Check(!new ApplianceSchedule(invalid).Valid(),"invalid or overlapping periods rejected");
        Check(new RunPeriod(1330,250).Includes(0) && !new RunPeriod(1330,250).Includes(250),"overnight end exclusive");
        var runs=new ApplianceSchedule([new(720,800),new(1220,1340)]);
        var moved=runs.ShiftTo(1400);
        Check(moved.Valid() && moved.Periods.SequenceEqual([new RunPeriod(1400,40),new RunPeriod(460,580)]) &&
            runs.Periods[0].Start==720,"shift a split schedule past midnight without changing the original");

        var p=Studio.ReadExample("Appliance practice");
        var original=Just(p.Equipment!,12);
        p.Sun=p.Sun with {Mode=Mode.Unlimited,Local=new(2026,3,20,10,0,0)};
        var b=Timed(original,12,new RunPeriod(601,603));
        Check(b.Issue()==null,"valid timer");
        Check(Timed(b,1,new RunPeriod(31,68)).Issue()!=null,"timer on inverter refused");
        var before=Step(p,b,0);
        Check(before.TimerOff.Contains(12) && !before.Powered.Contains(12) && before.LoadW==0,"scheduled off");
        Check(TracePower(b,before,12).Stop?.Cause==TraceFault.Timer,"trace explains a waiting timer");
        var edge=Step(p,b,60);
        Check(edge.LoadW==0 && edge.Powered.Contains(12) && edge.TimerOff.Count==0,"start edge meter and supply");
        var end=Step(p,b,180);
        Near(end.LoadW,1000,"exact stop meter");
        Check(!end.Powered.Contains(12) && end.TimerOff.Contains(12),"end edge stops power");
        var one=Step(p,b,3600);
        Near(one.State.UsedWh,50,"two minutes in accelerated hour");
        Near(one.LoadW,50,"average power");Near(one.DeviceW[12],50,"device average watts");
        var off=Step(p,b.Replace(b.Part(12) with {On=false}),3600);
        Check(off.LoadW==0 && off.TimerOff.Count==0,"manual off beats schedule");
        var two=Step(p,Timed(original,12,new(601,603),new(605,609)),3600);
        Near(two.State.UsedWh,150,"two intervals during one time jump");
        var stepped=b;
        for(int k=0;k<60;k++)stepped=stepped with {Energy=Step(p,stepped,60).State};
        Near(stepped.Energy!.UsedWh,one.State.UsedWh,"minute steps and hour jump");
        Near(stepped.Energy.StoredWh.Values.Sum(),one.StoredWh,"charge state at both rates",.01);
        var fraction=b with {Energy=b.Energy! with {Seconds=59.75}};
        Near(Step(p,fraction,1).State.UsedWh,1500*.75/3600,"fractional first tick");
        p.Sun=p.Sun with {Local=new(2026,3,20,23,45,0)};
        var night=Timed(original,12,new RunPeriod(1430,10));
        Near(Step(p,night,3600).State.UsedWh,500,"crossing midnight");
        var session=new BoardSession(p);
        Check(session.Commit(night),"timer save transaction");
        session.History(false);
        Check(session.Board.Part(12).Schedule==null,"undo restores manual control");
        session.History(true);
        p.SetEquipment(session.Board);
        var restored=Project.Read(p.Snapshot());
        Check(restored.Version==3 && restored.Equipment!.Part(12).Schedule?.Periods.Single()==new RunPeriod(1430,10),"saved timer");
        Near(Step(restored,restored.Equipment!,3600).State.UsedWh,500,"resumed overnight run");
        restored.SetEquipment(original);
        Check(restored.Version==2 && restored.Validate()==null,"unscheduled equipment keeps the old project format");
        Check(Studio.ReadExample("House panel practice").Version==3 &&
            Studio.ReadExample("House practice").Version==2,"separate models and backward compatibility");
        p.Sun=p.Sun with {Local=new(2026,3,20,10,0,0)};
        var cold=Timed(Just(original,11),11,new RunPeriod(600,660));
        var cool=Step(p,cold,3600);
        var warm=Step(p,cold with {Energy=cool.State},3600);
        double temp=cool.State.Room(cold.Part(11)).TemperatureF;
        Check(temp is >=72 and <73.1 && warm.LoadW==0 && warm.State.Room(cold.Part(11)).TemperatureF>temp,
            "AC reaches thermostat then coasts back toward ambient");
    }

    static void ClockChanges()
    {
        var fixedSky=new Sky(Mode.Weather,Local:new(2026,11,1,12,0,0),WeatherTime:new(2026,9,1,23,5,0));
        Check(ApplianceSchedule.ClockAt(fixedSky,3600)==new DateTime(2026,9,2,0,5,0),"weather snapshot anchors clock");
        const string zone="America/New_York";
        if(!TimeZoneInfo.TryFindSystemTimeZoneById(zone,out _))return;
        var p=Studio.ReadExample("Appliance practice");
        p.Sun=new Sky(Mode.Location,Latitude:40.7f,Longitude:-74,Offset:-5,Zone:zone).AtLocal(new(2026,3,8,1,30,0));
        var heater=Just(p.Equipment!,12);
        Check(ApplianceSchedule.ClockAt(p.Sun,1800).Hour==3,"spring clock jumps");
        Near(Step(p,Timed(heater,12,new RunPeriod(120,170)),3600).State.UsedWh,0,"skipped local hour has no use");
        p.Sun=p.Sun.AtLocal(new(2026,11,1,0,55,0));
        Near(Step(p,Timed(heater,12,new RunPeriod(65,75)),5400).State.UsedWh,500,"repeated hour runs twice");
    }

    static void Study()
    {
        var p=Studio.ReadExample("Overnight practice");
        var b=p.Equipment!;
        var saved=p.Snapshot();
        var choices=Options(p,b);
        var battery=choices.Banks.Single();var line=choices.Strings.Single();
        Check(battery.Count==3 && battery.Kwh==5.12f && line.Count==7,"only the wired bank and real feed");
        var bank=new TrialChange(BatteryId:battery.Pack,Batteries:1);
        var extra=new TrialChange(FeedId:line.Feed,Panels:2);
        var pair=DayTest.Compare(p,b,new(),bank);
        var a=pair.A;var other=pair.B;
        Check(a.Points.Length>=289 && a.Points[0].Second==0 && a.Points[^1].Second==86400,"covers an elapsed day");
        Check(a.Points.Zip(a.Points.Skip(1)).All(t=>t.Second.Second>t.First.Second),"strict time axis");
        Check(a.Dawn>a.Dusk && a.Sunrise?.Clock.Hour==6 && a.Points[a.Dawn-1].Dark && !a.Points[a.Dawn].Dark,
            "Saipan horizon crossings");
        Check(a.Gaps.Length>0 && a.Gaps[0].From<a.Sunrise!.Second && a.Gaps[0].Why.Contains("depleted"),"first shortage before dawn");
        Check(other.Gaps.Length==0 && other.Sunrise!.StoredWh>0,"added pack makes it through");
        Near(other.Points[0].StoredWh-a.Points[0].StoredWh,b.Energy!.StoredWh[battery.Pack],"clone starts at same state of charge");
        Near(other.Points[0].CapacityWh-a.Points[0].CapacityWh,5120,"virtual battery nameplate");
        Check(a.RequestedWh>a.UsedWh && a.UsedWh>0 && other.RequestedWh==other.UsedWh,"served versus requested");
        foreach(var result in new[]{a,other})
        {
            var samples=result.Points.Zip(result.Points.Skip(1));
            Check(result.ImportedWh==0 && result.Points.All(pt=>pt.GridW==0),"off-grid day has no imports");
            Near(samples.Sum(t=>t.Second.DeliveredW*(t.Second.Second-t.First.Second)/3600),result.UsedWh,"integrated AC");
            Near(samples.Sum(t=>t.Second.BatteryW*(t.Second.Second-t.First.Second)/3600),
                result.Points[^1].StoredWh-result.Points[0].StoredWh,"integrated battery",.01);
            Check(result.Points.All(pt=>pt.Charge is >=0 and <=1),"bounded battery charge");
        }
        var variants=DayTest.Compare(p,b,bank,extra);
        Check(other.Points.SequenceEqual(variants.A.Points) && variants.B.SolarWh>a.SolarWh &&
            variants.B.Points[0].CapacityWh==a.Points[0].CapacityWh,"identical conditions and panel-only upgrade");
        var reTimed=DayTest.Compare(p,b,new(),new(TimerId:12,StartMinute:600)).B;
        Check(reTimed.Gaps.Length==0 && reTimed.Sunrise!.StoredWh is >1100 and <1300 &&
            reTimed.Points[0].CapacityWh==a.Points[0].CapacityWh,"moving EV demand into daylight avoids the gap");
        var live=b;
        for(int i=0;i<288;i++)live=live with {Energy=Step(p,live,300).State};
        Near(a.UsedWh,live.Energy!.UsedWh,"24-hour study vs five-minute playback",5);
        Near(a.SolarWh,live.Energy.ProducedWh,"solar study vs five-minute playback",5);
        var temps=DayTest.Compare(p,b,new(AirId:11,TargetF:68),new(AirId:11,TargetF:74));
        Check(temps.A.Points.SequenceEqual(a.Points) && temps.B.InterruptedSeconds==0 &&
            temps.B.RequestedWh<temps.A.RequestedWh && temps.B.Sunrise!.TemperatureF>temps.A.Points.Min(s=>s.TemperatureF),
            "thermostat affects room and storage");
        var invalid=DayTest.Compare(p,b,extra with {Panels=24},new(IgnoreTimers:true));
        Check(invalid.A.SolarWh==0 && invalid.A.Notes.Any(n=>n.Contains("Vmp outside")),"overvoltage loses the string");
        Check(invalid.B.RequestedWh>a.RequestedWh,"bypass schedules for one trial");
        Check(p.Snapshot()==saved,"all previews leave the saved design untouched");
        var shortSite=Project.Read(saved);
        int first=shortSite.Equipment!.Part(line.Feed).StringStart;
        var second=shortSite.Cables.Single(w=>w.Positive==first).Negative;
        shortSite.Cables.RemoveAll(w=>w.Positive!=first && w.Positive!=second);
        var shortLine=Options(shortSite,b).Strings.Single();
        Check(shortLine.Count==3 && shortLine.Volts<shortLine.Minimum,"short wired string can be extended");
        var repaired=DayTest.Compare(shortSite,b,new(),extra);
        Check(repaired.A.SolarWh==0 && repaired.B.SolarWh>0 && Step(shortSite,b,0).SolarW==0,
            "only the trial brings the short string into range");
        try{DayTest.Compare(p,b,new(),bank,new CancellationToken(true));throw new Exception("Uncancelled trial");}
        catch(OperationCanceledException){}
        try{DayTest.Compare(p,b,new(BatteryId:1,Batteries:1),new());throw new Exception("Unwired battery offered");}
        catch(ArgumentException){}
    }

    static void SupplyGaps()
    {
        var p=Studio.ReadExample("Appliance practice");
        var original=Just(p.Equipment!,12);
        p.Sun=p.Sun with {Mode=Mode.Unlimited,Local=new(2026,1,10,10,0,0)};
        var timed=Timed(original,12,new RunPeriod(601,603));
        var dead=timed.Replace(timed.Part(9) with {On=false});
        var r=DayTest.Compare(p,dead,new(),new());
        Check(r.A.Requested && r.A.Gaps.Length==1 && r.A.Gaps[0].From==60 && r.A.Gaps[0].To==180 &&
            r.A.Sunrise==null && r.A.Gaps.SequenceEqual(r.B.Gaps),"brief unpowered request, no invented dawn");
        Near(r.A.RequestedWh,50,"isolated load retains its scheduled request");
        Near(r.A.UsedWh,0,"isolated request cannot drain the bank");
        var allOff=Just(original,0);
        var idle=DayTest.Compare(p,allOff,new(),new());
        Check(!idle.A.Requested && idle.A.Gaps.Length==0 && idle.A.Points.SequenceEqual(idle.B.Points),"no demand");
        p.Sun=new Sky(Mode.Location,Latitude:89,Longitude:0,Offset:0,Local:new(2026,12,21,12,0,0));
        var tiny=original with {Energy=new(0,new(){[3]=.25,[4]=0,[5]=0})};
        var dark=DayTest.Compare(p,tiny,new(),new()).A;
        Check(dark.Dawn<0 && dark.Dusk<0 && dark.SolarWh==0,"polar night");
        Near(dark.Gaps[0].From,3600*.25/(1500/.93+70),"partial tick at exhaustion",.01);
        Near(dark.InterruptedSeconds,86400-dark.Gaps[0].From,"contiguous overnight shortage",.01);
    }

    static void PartialGaps()
    {
        var probe=new TestProbe(new(),100);
        probe.BeginTick(100,20);
        probe.Interrupted(2,new(SupplyFault.Depleted),.75);
        probe.InterruptedRange(3,new(SupplyFault.Recovering),.8,.9);
        probe.InterruptedRange(2,new(SupplyFault.Depleted),.1,.3);
        probe.InterruptedRange(1,new(SupplyFault.Recovering),0,.2);
        probe.EndTick();
        probe.BeginTick(120,10);
        probe.InterruptedRange(2,new(SupplyFault.Depleted),0,.5);
        probe.BranchTrip(12,.6);
        probe.EndTick();
        Check(probe.Gaps.Select(g=>(g.From,g.To)).SequenceEqual([(0d,4d),(4d,6d),(15d,25d),(26d,30d)]),
            "overlapping interruptions count once and matching gaps join across ticks");
        Check(probe.Gaps[^1].Why.Contains("#12"),"branch trip begins only after supply returns");
        var why=probe.Gaps[0].Why;
        Check(why.Contains("depleted") && why.Contains("restart"),"recovery gap explains the restart delay");

        var p=Studio.ReadExample("Appliance practice");
        p.Sun=p.Sun with {Mode=Mode.Unlimited};
        var b=Just(p.Equipment!,12);
        b=b.Replace(b.Part(1) with {Policy=new(Restart:1)}) with {Energy=new(0,new(){[3]=0,[4]=0,[5]=0})};
        var charging=Step(p,b,0);
        var day=DayTest.Compare(p,b,new(),new()).A;
        var gap=day.Gaps.Single();
        Check(gap.From==0 && gap.To<300 && gap.Why.Contains("1%"),"AC returns at the selected restart level");
        Near(gap.To,charging.CapacityWh*.01*3600/charging.BatteryW,"initial charge-only seconds",.01);
        Near(day.Points[1].DeliveredW,1500*(300-gap.To)/300,"partially restored AC in first interval",.01);
    }

    static void GridImports()
    {
        var p=Studio.ReadExample("Appliance practice");
        p.Sun=new Sky(Mode.Location,Latitude:89,Longitude:0,Offset:0,Local:new(2026,12,21,11,30,0));
        var b=Timed(Just(p.Equipment!,12),12,new RunPeriod(721,725));
        var policy=new InverterPolicy(Reserve:0,Restart:10,Grid:GridMode.Simulated,Start:20,Stop:40,ChargeWatts:2000);
        b=b.Replace(b.Part(1) with {Policy=policy}) with {
            Energy=b.Energy! with {Seconds=1800,StoredWh=new(){[3]=768,[4]=768,[5]=768},ImportedWh=80000}};
        var pair=DayTest.Compare(p,b,new(),new(TimerId:12,StartMinute:725));
        var start=Step(p,b,60);
        var end=Step(p,b with {Energy=start.State},240);
        Near(pair.A.Points[1].GridW,(end.State.ImportedWh-b.Energy!.ImportedWh)*12,"grid mean through a timer stop");
        Near(pair.A.Points[1].DeliveredW,1200,"four minutes of heater demand");
        Near(pair.B.Points[1].DeliveredW,0,"heater starts at the next interval");
        foreach(var day in new[]{pair.A,pair.B})
        {
            Check(day.ImportedWh>0 && day.Gaps.Length==0 && day.Verdict.Contains("grid"),"assisted service is named");
            Near(day.UsedWh,100,"grid charging excluded from appliance use");
            var samples=day.Points.Zip(day.Points.Skip(1));
            Near(samples.Sum(t=>t.Second.GridW*(t.Second.Second-t.First.Second)/3600),day.ImportedWh,
                "only this day's imported energy",.01);
        }
        var unwired=b.Replace(b.Part(1) with {Policy=policy with {Grid=GridMode.Wired}});
        var blocked=DayTest.Compare(p,unwired,new(),new()).A;
        Check(blocked.ImportedWh==0 && blocked.Notes.Any(n=>n.Contains("Grid input unavailable")),
            "missing wiring is explained without counting previous imports");
        Near(b.Energy.ImportedWh,80000,"trial does not alter the live grid meter");
    }
}
