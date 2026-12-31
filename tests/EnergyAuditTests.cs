using SolarEditor;
using static SolarEditor.EnergySimulation;

static partial class InverterRecoveryTests
{
    const string XP="inv-eg4-6000xp",Hybrid="inv-eg4-18kpv";
    static readonly InverterPolicy Virtual=new(Grid:GridMode.Simulated);
    static readonly InverterPolicy Wired=new(Grid:GridMode.Wired);

    static void BatteryModels()
    {
        var p=Site();
        var b=Mask(Control(SystemUnderTest(Hybrid),Virtual with {ChargeWatts=12000}),4);
        foreach(var (model,capacity,charge,draw) in new (string,int,double,double)[]{
            ("eg4-ll-48",5120,5120,5120),("eg4-lp4-48-v2",5120,5120,5120),
            ("eg4-lp4-48-v2-auto",5120,5120,5120),("eg4-wall-100-in",5120,5120,5120),
            ("eg4-wall-280-aw",14300,7168,7168),("eg4-wall-314-aw",16000,8000,10200),
            ("eg4-wall-314-in",16000,8000,10200),("pylontech-us5000",4800,4800,4800),
            ("pylontech-us3000c",3552,1776,1776),("deye-rw-f16",16000,8192,8192),
            ("deye-rw-g106",10640,5120,5120),("victron-ng-512-100",5120,5120,5120)})
        {
            var part=Part(2,model);
            Near(CapacityWh(part),capacity,model+" capacity");
            var limits=PackLimits(part);
            Near(limits.Charge,charge,model+" charge limit");
            Near(limits.Discharge,draw,model+" discharge limit");
            var q=b.Replace(part);
            if(!part.Spec.Ports.Contains("BMS IN"))q=Unplug(q,1,"BMS");
            Check(q.Issue()==null,model+" board · "+q.Issue());
            var m=Step(p,q,60);
            if(model.StartsWith("eg4-"))
            {
                Near(m.BatteryW,charge,model+" limited grid charge");
                Check(m.Reporting.Contains(2) && m.GridW>0,model+" reports");
                Accounting(q,m,60,model);
                p.SetEquipment(q with {Energy=m.State});
                Check(Project.Read(p.Snapshot()).Equipment!.Part(2).Model==model,"round trip "+model);
                var basic=Control(q,null);
                p.SetEquipment(Unplug(basic,1,"BMS"));
                Check(Project.Read(p.Snapshot()).Version==2,model+" DC-only project stays compatible");
                p.SetEquipment(basic);
                int version=model=="eg4-ll-48"?2:4;
                Check(Project.Read(p.Snapshot()).Version==version,model+" protect data ports");
                var paired=basic with {
                    Parts=[..basic.Parts,Part(5,model)],
                    Wires=[..basic.Wires,Lead(2,"BAT2+",5,"BAT+"),Lead(2,"BAT2-",5,"BAT-"),Lead(2,"BMS OUT",5,"BMS IN")]};
                Check(paired.Issue()==null,model+" paired board · "+paired.Issue());
                var chain=Step(p,Control(paired,Virtual),1);
                Check(chain.Reporting.SetEquals([2,5]) && chain.CapacityWh==2*capacity && chain.GridW>0,model+" paired grid control");
                p.SetEquipment(Unplug(Unplug(paired,1,"BMS"),2,"BMS OUT"));
                Check(Project.Read(p.Snapshot()).Version==version,model+" protect parallel studs");
            }
            else Check(m.GridW==0 && m.GridBlocked.ContainsKey(1),model+" SOC mode unavailable without modeled data");
        }
        var small=Unplug(b,1,"BMS").Replace(Part(2,"eg4-lp4-24-v2"));
        var incompatible=b with {Parts=[..b.Parts,Part(5,"eg4-lp4-48-v2")]};
        Check(incompatible.PairIssue(new(2,"BAT2+"),new(5,"BAT+"))!=null,"mixed models must not share parallel studs");
        Check(Step(p,small,15).CapacityWh==0,"unsupported voltage excluded");
        var xp=Control(Mask(SystemUnderTest(XP,100),4),Virtual with {ChargeWatts=5500});
        var full=Step(p,xp,5);
        Check(full.GridW>6000 && full.GridW<=9000 && full.LoadW==1200,"XP import distinct from output");
        var combined=Control(SystemUnderTest(Hybrid,100),Virtual with {ChargeWatts=1000});
        var both=Step(Site(430),combined,60);
        Near(both.GridW,1000,"hybrid AC budget independent of solar");
        Near(both.BatteryW,(2580*.99-70-1200/.93+1000)*.93,"hybrid combined solar and AC charging");
        Accounting(combined,both,60,"hybrid combined");
    }

    static void TelemetryAndTransfer()
    {
        var p=Site(430);
        var b=Control(SystemUnderTest(XP,512),Virtual);
        var missing=Mask(Unplug(b,1,"BMS"),2);
        var recovered=Step(p,missing,1000);
        Check(recovered.StoredWh>1024 && recovered.State.Cycles==null && recovered.GridW==0,
            "no false call while BMS unavailable");
        var now=Step(p,Mask(b,4) with {Energy=recovered.State},60);
        Check(now.GridW==0 && now.BatteryW<0,"no stale start after telemetry restored");

        var latched=Step(p,Mask(b,4),1);
        var saved=b with {Energy=latched.State};
        var removed=saved.Remove(2);
        Check(removed.Energy!.Cycles==null,"removed bank clears outstanding call");
        var replacement=removed with {Parts=[..removed.Parts,Part(5,"eg4-ll-48")],
            Wires=[..removed.Wires,Lead(5,"BAT+",1,"BAT+"),Lead(5,"BAT-",1,"BAT-"),Lead(1,"BMS",5,"BMS IN")]};
        Check(Step(p,Mask(replacement,4),0).GridW==0,"new 30% bank is above grid start");
        var rewire=replacement with {Parts=[..replacement.Parts,Part(2,"eg4-ll-48")],Energy=latched.State};
        Check(Step(p,Mask(rewire,4),0).GridW==0,"different bank did not inherit controller state");
        var opened=Step(p,Mask(saved,5),10);
        Check(opened.GridW==0 && Step(p,Mask(saved,4) with {Energy=opened.State},1).GridW>0,
            "same bank resumes after breaker closes");
        var hybrid=Control(SystemUnderTest(Hybrid,1000),Virtual with {ChargeWatts=100});
        var dark=Step(p,Mask(hybrid,4),1200);
        var bright=Step(p,hybrid with {Energy=dark.State},1);
        Check(bright.GridActive.Contains(1) && bright.GridRequested.Contains(1),"hybrid grid call continues above start");
        var bypass=Control(hybrid,Virtual with {ChargeWatts=0}) with {Energy=bright.State};
        var idle=Step(p,bypass,1);
        Check(!idle.GridActive.Contains(1) && idle.GridRequested.Contains(1) && idle.GridW==0,"sun covers load during active cycle");

        var ac=Mask(Control(SystemUnderTest(XP),Virtual),4);
        ac=ac with { Parts=[..ac.Parts.Take(3),Part(4,"distribution-4-meter"),Part(5,WindowAir.Id)],
            Wires=[..ac.Wires.Take(5),Lead(1,"LOAD L1",4,"AC IN L"),Lead(1,"N",4,"AC IN N"),
                Lead(1,"PE",4,"AC IN PE"),Lead(4,"OUTLET 1",5,"PLUG")] };
        Check(ac.Issue()==null,"transfer board");
        for(int n=1;n<1000;n++)
        {
            var test=ac with {Energy=new(0,new(){[2]=1024+n*.001}){Rooms=new(){[5]=new(72.5,80,true)}}};
            var m=Step(p,test,5);
            Check(m.LoadW==660 && m.GridW>0 && m.State.Room(test.Part(5)).Running,
                "continuous compressor supply across transfer "+n);
        }
    }

    static PowerBoard WithLines(PowerBoard b,string first="schneider-a9f74116",string second="schneider-a9f74116")
    {
        var q=Control(b,Wired);
        return q with {Parts=[..q.Parts,Part(31,"grid") with {On=false},Part(32,first),Part(33,second)],
            Wires=[..q.Wires,Lead(31,"L1",32,"AC IN L"),Lead(32,"AC OUT L",1,"GRID L1"),
                Lead(31,"L2",33,"AC IN L"),Lead(1,"GRID L2",33,"AC OUT L")]};
    }

    static void LinesAndProtection()
    {
        var p=Site();
        var b=WithLines(Mask(SystemUnderTest(XP,100),4));
        var m=Step(p,b,10);
        Near(m.GridW,1200+50/.93+2000,"balanced total");
        Near(m.DeviceW[32],m.GridW/2,"L1 meter");
        Near(m.DeviceW[33],m.GridW/2,"L2 meter");
        Near(m.DeviceW[31],m.GridW,"source meter");
        var l=SystemUnderTest(XP,100);
        l=l.Replace(Part(4,"ac-load")) with {Wires=[..l.Wires.Take(5),
            Lead(4,"L",1,"LOAD L1"),Lead(1,"N",4,"N"),Lead(1,"PE",4,"PE")]};
        var single=WithLines(Mask(l,4));
        var one=Step(p,single,10);
        Near(one.DeviceW[32]-one.DeviceW[33],600,"single-phase load carried on L1");
        Near(one.DeviceW[32]+one.DeviceW[33],one.GridW,"grid breakers sum to source");
        var constrained=WithLines(Mask(l,4),second:"schneider-a9f74170");
        var weak=Step(p,constrained,60);
        Near(weak.DeviceW[33],60,"charge respects weakest leg");
        Near(weak.DeviceW[32],660,"strong leg carries outlet and half of charge");
        var insufficient=WithLines(Mask(l,4),first:"schneider-a9f74170");
        var fallback=Step(p,insufficient,10);
        Check(fallback.GridW==0 && fallback.GridActive.Count==0 && fallback.GridBlocked.ContainsKey(1) &&
            fallback.LoadW==600 && fallback.BatteryW<0,"grid fallback is reported");
        var home=Studio.ReadExample("House panel practice");
        var h=home.Equipment!;
        h=h with {Mount=new(12,18),Energy=new(0,new(){[3]=0,[4]=0,[5]=0})};
        h=WithLines(Mask(h.Replace(h.Part(13) with {On=true}),4),"schneider-a9f74170","schneider-a9f74170");
        Check(h.Issue()==null,"constrained house · "+h.Issue());
        var limited=Step(home,h,60);
        Check(limited.GridW==120 && limited.BatteryW>0 && limited.HouseTrips.Count==0 &&
            limited.LoadW==0 && limited.Failures[1].Fault==SupplyFault.GridLimit,"no unpowered trip");
        var available=Step(home,h.Replace(Part(32,"schneider-a9f74116")).Replace(Part(33,"schneider-a9f74116")),60);
        Check(available.HouseTrips.Contains(new(9,3)) && available.LoadW>0,"real trip when upstream supply returns");

        var t=Mask(Control(SystemUnderTest(XP,100),Wired),4);
        var traceBoard=t with {Parts=[..t.Parts.Take(3),Part(6,"grid") with {On=false},
            Part(7,"schneider-a9f74416"),Part(8,"schneider-a9f74216")],
            Wires=[..t.Wires.Take(3),Lead(6,"L1",7,"AC IN L1"),Lead(7,"AC OUT L1",1,"GRID L1"),
                Lead(6,"L2",7,"AC IN L2"),Lead(7,"AC OUT L2",1,"GRID L2"),
                Lead(6,"N",8,"AC IN N"),Lead(8,"AC OUT N",1,"N"),Lead(1,"PE",6,"PE"),
                new(new(7,"AC IN L3"),null,default,[],6)]};
        var trace=TracePower(traceBoard,Step(p,traceBoard,0),1);
        Check(trace.Hops.Any(h=>h.Device==8) && Enumerable.Range(3,7).All(trace.Wires.Contains)
            && !trace.Wires.Contains(10),"trace follows neutral and skips loose L3");
    }

    static void SolarAndTime()
    {
        var p=Site(430);
        p.Sun=new(Mode.Location,Latitude:0,Longitude:0,Offset:0,Local:new(2026,3,21,7,0,0));
        var b=Control(SystemUnderTest(XP,1040.693406),Virtual);
        b=b.Replace(b.Part(4) with {Schedule=new([new(420,421)])});
        var day=DayTest.Compare(p,b,new(),new(IgnoreTimers:true)).A;
        var live=b;
        for(int i=0;i<288;i++)
        {
            var m=Step(p,live,300);
            if(i==0)
            {
                Check(m.GridW>0,"sunrise edge enters grid mode during the first minute");
                Near(m.GridW,day.Points[1].GridW,"sunrise grid measurement");
            }
            live=b with {Energy=m.State};
        }
        Near(live.Energy!.ImportedWh,day.ImportedWh,"day and live agree at timer threshold",.005);
        var noon=new DateTime(2026,3,21,12,0,0);
        p.Sun=p.Sun with {Mode=Mode.Weather,Local=noon};
        var night=Step(p,b with {Energy=new(8*3600,new(){[2]=500})},0);
        Check(night.SolarW==0 && night.Notes.Any(s=>s.Contains("weather snapshot")),"missing weather falls back to moving sky");
        var still=p.Sun with {WeatherTime=noon,LiveDirect=850,LiveDiffuse=120,LiveGlobal=970,LiveTemperature=28,
            WeatherOffset=0,Offset=5.75f};
        Check(!still.Moving && SkyAt(still,36000)==still,"real weather is a fixed snapshot");
        Check(still.LocationDay().Time==noon.AddHours(5.75),"weather conversion preserves instant");

        p=Site();
        var hybrid=SystemUnderTest("inv-eg4-12kpv",1800);
        p.Units=p.Units.Select(u=>u with {Module=u.Module with {Volts=40,Watts=400}}).ToList();
        for(int i=7;i<=9;i++)
        {
            p.Units.Add(p.Units[i-7] with {Id=i,Y=2});
            if(i>7)p.Cables.Add(new(i-1,i,3,[]));
        }
        hybrid=hybrid with {Parts=[..hybrid.Parts,Part(5,"string") with {StringStart=7}],
            Wires=[..hybrid.Wires,Lead(5,"PV+",1,"PV1B+"),Lead(5,"PV-",1,"PV1B-")]};
        EnergyReading Sun(float other)
        {
            var probe=new TestProbe(new(),0){Light=_=>p.Units.ToDictionary(m=>m.Id,m=>new Power(m.Id<7?400:other,1000,1))};
            return EnergySimulation.Run(p,hybrid,0,probe);
        }
        var dark=Sun(0);
        Near(dark.SolarW,2400,"dark parallel string cannot halve the sunny string");
        Near(dark.DeviceW[5],0,"dark current is zero");
        var weak=Sun(40);
        Near(weak.SolarW,2400,"stronger operating point wins");
        Check(weak.Notes.Any(n=>n.Contains("shared tracker")),"mixed string voltage disclosed");
        Near(Sun(600).SolarW,3000,"parallel power at the shared voltage");
        var sentinel=Site(300);
        sentinel.Units=sentinel.Units.Select(u=>u with {Id=u.Id-1}).ToList();
        sentinel.Cables.Clear();
        for(int i=1;i<=5;i++)sentinel.Cables.Add(new(i-1,i,3,[]));
        var unassigned=SystemUnderTest(XP,1000).Replace(Part(3,"string"));
        Check(Step(sentinel,unassigned,0).SolarW==0,"zero is never an assigned remote pair");

        var mixed=Site(300);
        mixed.Units=mixed.Units.Take(2).Select(u=>u with {Module=u.Module with {Volts=u.Id==1?44.8f:37.6f}}).ToList();
        mixed.Cables=mixed.Cables.Take(1).ToList();
        var actual=SystemUnderTest(XP,1500);
        Near(Options(mixed,actual).Strings.Single().Extended(1),120,"preview exact tracker boundary");
        var add=DayTest.Compare(mixed,actual,new(),new(FeedId:3,Panels:1));
        Check(add.A.SolarWh==0 && add.B.Points[0].SolarW>800,"extended string on actual tracker boundary");
        mixed.Units[0]=mixed.Units[0] with {Module=mixed.Units[0].Module with {Volts=44.79f}};
        var below=DayTest.Compare(mixed,actual,new(),new(FeedId:3,Panels:1)).B;
        Check(below.SolarWh==0 && below.Notes.Any(n=>n.Contains("119.99 Vmp")),"display sub-tenth volt rejection");
    }
}
