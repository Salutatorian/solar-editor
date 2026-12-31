using SolarEditor;
using static SolarEditor.EnergySimulation;

static partial class InverterRecoveryTests
{
    static int count;
    static void Check(bool ok,string message)
    {
        count++;
        if(!ok)throw new Exception("Recovery · "+message);
    }
    static void Near(double a,double b,string label,double tolerance=.001)=>
        Check(double.IsFinite(a) && Math.Abs(a-b)<tolerance,$"{label} · {a} vs {b}");

    static BoardPart Part(int id,string model)=>new(id,model,(id%5-2)*1.4f,(id/5-1)*1.3f,On:true);
    static BoardWire Lead(int a,string p,int b,string q)=>new(new(a,p),new Jack(b,q),default,[],6);
    static PowerBoard Control(PowerBoard b,InverterPolicy? settings)=>b.Replace(b.Part(1) with {Policy=settings});
    static PowerBoard Mask(PowerBoard b,int bit)=>b.Replace(b.Part(1) with {OffMask=bit});
    static PowerBoard Unplug(PowerBoard b,int id,string name)=>b with
        {Wires=b.Wires.Where(w=>!w.Has(new(id,name))).ToArray()};

    static Project Site(float watts=50)
    {
        var p=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)],Sun=new(Mode.Unlimited,Local:new(2026,3,21,8,0,0))};
        for(int k=1;k<=6;k++)
        {
            p.Units.Add(new(k,1,0,(k-3.5f)*1.2f,0,Module.Default with {Watts=watts},new(),HasMount:false));
            if(k>1)p.Cables.Add(new(k-1,k,3,[]));
        }
        return p;
    }
    static PowerBoard SystemUnderTest(string model,double wh=0)
    {
        string pv=model=="inv-eg4-6000xp"?"PV1":"PV1A";
        return new PowerBoard(new(10,7),[Part(1,model),Part(2,"eg4-ll-48"),Part(3,"string") with {StringStart=1},
            Part(4,"load")],[
            Lead(2,"BAT+",1,"BAT+"),Lead(2,"BAT-",1,"BAT-"),Lead(1,"BMS",2,"BMS IN"),
            Lead(3,"PV+",1,pv+"+"),Lead(3,"PV-",1,pv+"-"),
            Lead(4,"L1",1,"LOAD L1"),Lead(4,"L2",1,"LOAD L2"),Lead(1,"N",4,"N"),Lead(1,"PE",4,"PE")])
            {Energy=new(0,new(){[2]=wh})};
    }

    static void Accounting(PowerBoard before,EnergyReading m,double seconds,string label)
    {
        var old=before.Energy!;
        double hours=seconds/3600;
        Near(m.State.ProducedWh-old.ProducedWh,m.SolarW*hours,label+" harvest",.02);
        Near(m.State.UsedWh-old.UsedWh,m.LoadW*hours,label+" delivered",.02);
        Near(m.State.ImportedWh-old.ImportedWh,m.GridW*hours,label+" imported",.02);
        Near(m.State.StoredWh.Values.Sum()-old.StoredWh.Values.Sum(),m.BatteryW*hours,label+" storage",.02);
        Near(m.GridByInverter.Values.Sum(),m.GridW,label+" grid attribution",.1);
        foreach(var (id,wh) in m.State.StoredWh)
        {
            Check(wh>=0 && wh<=CapacityWh(before.Part(id)),label+" pack bound");
            Near(wh-old.StoredWh[id],m.DeviceW[id]*hours,label+" per-pack meter",.03);
        }
        Check(m.SolarW>=0 && m.GridW>=0 && m.LoadW>=0 && m.DemandW>=m.LoadW-.02 &&
            m.BatteryW+m.LoadW<=m.GridW+m.SolarW+.02,label+" no free energy");
    }
    static void Resume(string model,int idle)
    {
        var p=Site();
        var b=SystemUnderTest(model);
        Check(b.Issue()==null,model+" test inputs");
        var m=Step(p,b,0);
        Near(m.SolarW,300,"weak PV");Near(m.BatteryW,(300*.99-idle)*.93,"idle and conversion loss");
        Check(m.DemandW==1200 && m.LoadW==0 && m.ChargingOnly.Contains(1) && m.Reporting.Contains(2) &&
            !m.Powered.Contains(4) && m.Failures[1].Fault==SupplyFault.Recovering,"charge without energizing loads");
        Check(TracePower(b,m,4).Stop?.Cause==TraceFault.Recovering && m.State.Cycles==null,"trace, read-only meter");
        var dawn=Step(p,b,600);
        Accounting(b,dawn,600,model+" sunrise");
        var live=b with {Energy=dawn.State};
        Check(Step(p,live,0).LoadW==0 && dawn.State.Cycles![1].Recovering,"no restart chatter");
        var end=Step(p,live,(512-dawn.State.StoredWh[2])/((300*.99-idle)*.93)*3600);
        Near(end.StoredWh,512,"10% restart");Check(end.Powered.Contains(4) && end.State.Cycles==null,"exact restart edge");
        var restarted=Step(p,b with {Energy=end.State},0);
        Check(restarted.LoadW==1200 && restarted.BatteryW<0,"loads restart by themselves");
        foreach(var stop in new[]{Mask(b,1),Mask(b,4),b.Replace(b.Part(1) with {On=false}),
            b.Replace(b.Part(2) with {On=false}),b.Replace(b.Part(2) with {OffMask=1}),Unplug(b,3,"PV-"),Unplug(b,2,"BAT+")})
        {
            var dead=Step(p,stop,120);
            Check(dead.SolarW==0 && dead.BatteryW==0 && dead.LoadW==0,"disabled path blocks recovery");
        }
        var dark=Step(Site(5),b,900);
        Check(dark.StoredWh==0 && dark.BatteryW==0 && dark.LoadW==0,"sun below idle cannot create energy");
        Check(!dark.MissingSolar.Contains(1) && Step(p,Unplug(b,3,"PV-"),0).MissingSolar.Contains(1),
            "distinguish weak sunlight from a broken PV circuit");
        Check(TracePower(Mask(b,4),Step(p,Mask(b,4),0),4).Stop?.Reason=="No active PV pair","trace blocked PV at reserve");
        var reserve=Control(SystemUnderTest(model,900),new(15,25));
        var night=Mask(reserve,4);
        var low=Step(p,night,3600);
        Near(low.StoredWh,768,"15% cutoff");
        Check(low.State.Cycles![1].Recovering && low.LoadW>0 && low.LoadW<1200 && !low.Powered.Contains(4),"cutoff midway");
        Accounting(night,low,3600,"reserve");
        var ramp=Step(p,reserve with {Energy=low.State},600);
        Check(ramp.StoredWh>768 && ramp.LoadW==0 && ramp.State.Cycles![1].Recovering,"recharge inside restart band");
        var target=Control(Mask(SystemUnderTest(model,512),4),new(Grid:GridMode.Simulated,Start:10,Stop:35,ChargeWatts:1000));
        var assisted=Step(p,target,600);
        Near(assisted.GridW,1200+idle/.93+1000,"pass-through, idle and AC charge");
        Near(assisted.BatteryW,930,"AC charge after losses");
        Check(assisted.SolarW==0 && assisted.GridActive.Contains(1),"grid is counted separately");
        Accounting(target,assisted,600,"grid");
        var resumed=target with {Energy=assisted.State};
        Check(Step(p,resumed,0).GridW>0,"continued grid support above start");
        var lost=Step(p,Mask(resumed,12),60);
        Check(lost.GridW==0 && lost.BatteryW<0 && lost.GridBlocked.ContainsKey(1),"simulated grid outage");
        Check(Step(p,target with {Energy=lost.State},0).GridW>0,"grid restores the interrupted cycle");
        var finish=Step(p,resumed,(.35*5120-assisted.State.StoredWh[2])*3600/930);
        Near(finish.StoredWh,.35*5120,"grid target");
        Check(!finish.GridActive.Contains(1) && Step(p,target with {Energy=finish.State},0).GridW==0,"AC input stops at target");
        var zero=Control(target,new(Grid:GridMode.Simulated,ChargeWatts:0));
        var bypass=Step(p,zero,300);
        Check(bypass.LoadW==1200 && bypass.GridW>1200 && bypass.BatteryW==0,"zero AC charge limit is bypass only");
        var open=Step(p,Unplug(target,1,"BMS"),30);
        Check(open.GridW==0 && open.GridBlocked[1].Contains("BMS") && open.BatteryW<0,"missing SOC link");
        foreach(var disconnected in new[]{Mask(target,5),Unplug(target,2,"BAT-"),target.Replace(target.Part(1) with {On=false})})
            Check(Step(p,disconnected,900).GridW==0,"no charging through a disconnected device");
        var max=Control(b,new(Grid:GridMode.Simulated,ChargeWatts:InverterPolicy.MaxCharge(b.Part(1))));
        var limit=Step(Site(610),max,60);
        Check(limit.BatteryW<=5120 && limit.GridW<=InverterPolicy.MaxCharge(b.Part(1))+1200 &&
            limit.BatteryW>0,"joint current limit");
        Accounting(max,limit,60,"joint limits");
    }

    static void UnequalPacks()
    {
        var p=Site();
        var b=SystemUnderTest("inv-eg4-18kpv");
        b=b with {Parts=[b.Part(1),b.Part(2),Part(5,"eg4-ll-48")],Wires=[..b.Wires.Take(3),
            Lead(2,"BAT2+",5,"BAT+"),Lead(2,"BAT2-",5,"BAT-"),Lead(2,"BMS OUT",5,"BMS IN")],
            Energy=new(0,new(){[2]=0,[5]=5119})};
        b=Control(b,new(Grid:GridMode.Simulated,Start:60,Stop:90,ChargeWatts:12000));
        var fast=Step(p,b,600);
        Near(fast.StoredWh-5119,854.333333,"nearly full pack limited to 1 Wh");
        Accounting(b,fast,600,"two packs charging");
        var ev=b with {Parts=[b.Part(1) with {Policy=null},..b.Parts.Skip(1),Part(6,"rv-service"),Part(7,"ev-240")],
            Wires=[..b.Wires,Lead(1,"LOAD L1",6,"AC IN L1"),Lead(1,"LOAD L2",6,"AC IN L2"),
                Lead(1,"N",6,"AC IN N"),Lead(1,"PE",6,"AC IN PE"),Lead(7,"PLUG",6,"OUTLET 4")],
            Energy=new(0,new(){[2]=5120,[5]=1})};
        var limited=Step(p,ev,600);
        Check(limited.State.UsedWh is >5 and <5.1 && limited.Failures[1].Fault==SupplyFault.BatteryLimit,
            "small pack cannot support 10 minutes of EV charging");
        Accounting(ev,limited,600,"two packs discharging");
        foreach(var sample in new[]{b,ev})CompareSteps(p,sample,600,1);
        var sunny=ev with {Parts=[..ev.Parts,Part(3,"string") with {StringStart=1}],
            Wires=[..ev.Wires,Lead(3,"PV+",1,"PV1A+"),Lead(3,"PV-",1,"PV1A-")]};
        Check(sunny.Issue()==null,"unbalanced EV board · "+sunny.Issue());
        var refill=Step(p,sunny,600);
        Check(refill.ChargingOnly.Contains(1) && refill.State.Cycles?[1].Refilling?.Contains(5)==true &&
            refill.State.StoredWh[5]>32 && refill.State.UsedWh<9,"empty helper recharges despite EV demand");
        Accounting(sunny,refill,600,"uneven battery recharging");
        CompareSteps(p,sunny,600,1);
        p.SetEquipment(sunny with {Energy=refill.State});
        var reopened=Project.Read(p.Snapshot()).Equipment!;
        Check(Step(p,reopened,0).LoadW==0 && Step(p,reopened,0).BatteryW>0,
            "empty helper does not chatter after reopen");
        var restored=Step(p,reopened,8700);
        Check(restored.State.UsedWh>refill.State.UsedWh+100 && restored.SolarW>0,"EV restarts after pack rejoins");
        CompareSteps(p,reopened,8700,30);
        var one=sunny.Remove(5) with {Energy=new(0,new(){[2]=1000})};
        var power=Step(p,one,600);
        Check(power.Failures[1].Fault==SupplyFault.BatteryLimit && power.BatteryW>0 && power.LoadW==0 &&
            power.State.Cycles==null,"single pack can charge while demand exceeds its power ceiling");
        Accounting(one,power,600,"single pack at limit");
        Near(Step(p,one,180000).StoredWh,5120,"single pack charges to full despite excessive demand");
        Check(Step(Site(400),one,5).LoadW>5700,"additional sunlight makes up the deficit");
    }

    static void CompareSteps(Project p,PowerBoard board,int seconds,int step)
    {
        var one=Step(p,board,seconds);
        var many=board;
        for(int t=0;t<seconds;t+=step)many=many with {Energy=Step(p,many,Math.Min(step,seconds-t)).State};
        foreach(var (id,wh) in one.State.StoredWh)
            Near(many.Energy!.StoredWh[id],wh,"fast-forward pack "+id,.005);
        Near(many.Energy!.ImportedWh,one.State.ImportedWh,"fast-forward imports",.005);
        Near(many.Energy!.ProducedWh,one.State.ProducedWh,"fast-forward solar",.005);
        Near(many.Energy!.UsedWh,one.State.UsedWh,"fast-forward loads",.005);
    }

    static void UserScenario()
    {
        var p=Studio.ReadExample("Appliance practice");
        var start=p.Equipment!;
        var overnight=Step(p,start,20*3600);
        Check(overnight.StoredWh==0 && !overnight.Powered.Contains(9),"overnight depletion");
        var morning=Step(p,start with {Energy=overnight.State},7200);
        Check(morning.StoredWh>300 && morning.BatteryW>0 && morning.LoadW==0 &&
            morning.DemandW>morning.SolarW && morning.ChargingOnly.Contains(1),"weak daylight starts recovery without reset");
        p.SetEquipment(start with {Energy=morning.State});
        var copy=Project.Read(p.Snapshot());
        Check(copy.Version==4 && Step(copy,copy.Equipment!,0).ChargingOnly.Contains(1),"saved charge-only state");
        var later=Step(copy,copy.Equipment!,7200);
        Check(later.LoadW>0 && later.Powered.Contains(9),"AC comes back before noon");
        var grid=Studio.ReadExample("Grid backup practice");
        var board=grid.Equipment!;
        var session=new BoardSession(grid);
        var first=Step(grid,board,60);
        Check(first.GridW>0 && first.LoadW>0 && first.DeviceW[14]>0 && first.BatteryW>0,"wired practice");
        Accounting(board,first,60,"practice");
        Check(TracePower(board,first,10).Hops.Any(h=>h.Device==14),"trace includes grid");
        var wired=Unplug(board,1,"GRID L1");
        Check(Step(grid,wired,0).GridBlocked.ContainsKey(1) && Step(grid,wired,0).GridW==0,"partial grid is offline");
        Check(Step(grid,Control(wired,new(Grid:GridMode.Simulated)),0).GridW==0,"no hidden virtual bypass");
        Check(!session.ConfigureInverter(1,new(20,10)) && !session.ConfigureInverter(1,new(Start:20,Stop:20)) &&
            !session.ConfigureInverter(1,new(ChargeWatts:13000)) && !session.ConfigureInverter(2,new()) &&
            session.Undo.Count==0,"rejected settings leave history alone");
        Check(session.ConfigureInverter(1,new(12,24,GridMode.Wired,22,56,1700)),"custom charge policy");
        session.History(false);Check(session.Board.Part(1).Policy==board.Part(1).Policy,"undo");
        session.History(true);Check(session.Board.Part(1).Policy?.ChargeWatts==1700,"redo");
        session.Advance(Step(grid,session.Board,60).State);
        grid.SetEquipment(session.Board);
        var saved=Project.Read(grid.Snapshot());
        Check(saved.Version==4 && saved.Equipment!.Energy!.ImportedWh>0 &&
            saved.Equipment.Part(1).Policy==session.Board.Part(1).Policy &&
            saved.Equipment.Energy.Cycles![1].GridCall,"grid and cycle survive round trip");
        Check(saved.Equipment!.Remove(1).Energy!.Cycles==null,"removed inverter releases its state");
        var house=Studio.ReadExample("House panel practice");
        var panel=house.Equipment!;
        var depleted=panel.Replace(panel.Part(13) with {On=true}) with {Energy=new(0,new(){[3]=0,[4]=0,[5]=0})};
        house.Sun=house.Sun with {Mode=Mode.Unlimited};
        var attempt=Step(house,depleted,60);
        Check(attempt.HouseTrips.Count==0 && attempt.BatteryW>0,"no phantom trip during recovery");
        Check(Step(house,depleted,3600).HouseTrips.Contains(new(9,3)),"real demand trips branch after recovery");
    }
    static void PlaybackParity()
    {
        // Run the real controller, thermostat, schedules and roof together.
        // Irradiance midpoints differ between playback speeds. Compare Wh,
        // not equal instantaneous watts at an arbitrary thermostat edge.
        foreach(string name in new[]{"Appliance practice","Grid backup practice","Overnight practice","House panel practice"})
        {
            var site=Studio.ReadExample(name);
            var board=site.Equipment!;
            var fast=Step(site,board,86400);
            var slow=board;
            for(int t=0;t<86400;t+=30)
                slow=slow with {Energy=Step(site,slow,30).State};
            var state=slow.Energy!;
            Near(fast.State.StoredWh.Values.Sum(),state.StoredWh.Values.Sum(),name+" final charge",2);
            Near(fast.State.ProducedWh,state.ProducedWh,name+" PV",2);
            Near(fast.State.ImportedWh,state.ImportedWh,name+" imported",2);
            Near(fast.State.UsedWh,state.UsedWh,name+" served",2);
            Check(name=="Grid backup practice"?state.ImportedWh>0:state.ImportedWh==0,name+" explicit grid only");
        }
    }
    public static void Run()
    {
        Resume("inv-eg4-6000xp",50);Resume("inv-eg4-12kpv",55);Resume("inv-eg4-18kpv",70);
        UnequalPacks();
        UserScenario();
        BatteryModels();
        TelemetryAndTransfer();
        LinesAndProtection();
        SolarAndTime();
        PlaybackParity();
        Console.WriteLine($"{count} battery recovery and grid checks passed.");
    }
}
