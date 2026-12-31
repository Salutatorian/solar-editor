using SolarEditor;

static class PowerTraceTests
{
    static void Check(bool ok,string why)
    {
        if(!ok)throw new Exception("Power trace · "+why);
    }
    static BoardPart Part(int id,string model)=>new(id,model,(id%5-2)*1.25f,(id/5-1)*1.25f,true,true);
    static BoardWire Wire(int from,string a,int to,string b)=>new(new(from,a),new(to,b),default,[],6);
    static PowerBoard Off(PowerBoard b,int id,int mask=0)=>
        b.Replace(mask==0?b.Part(id) with {On=false}:b.Part(id) with {OffMask=mask});

    public static void Run()
    {
        const string cord="startech-pac101146";
        var site=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)],Sun=new(Mode.Unlimited,Local:new DateTime(2026,6,1,9,0,0))};
        var board=new PowerBoard(new(8,6),[
            Part(1,"inv-eg4-6000xp"),Part(2,"eg4-ll-48"),Part(3,"dihool-dhm1b-400-250"),
            Part(4,"schneider-a9f74216"),Part(5,"distribution-4-meter"),
            Part(6,cord) with {On=false},Part(7,cord) with {On=false},Part(8,"airking-9212")],[
            Wire(2,"BAT+",3,"DC IN +"),Wire(3,"DC IN -",2,"BAT-"),
            Wire(1,"BAT+",3,"DC OUT +"),Wire(3,"DC OUT -",1,"BAT-"),
            Wire(1,"LOAD L1",4,"AC IN L"),Wire(1,"N",4,"AC IN N"),Wire(5,"AC IN PE",1,"PE"),
            Wire(4,"AC OUT L",5,"AC IN L"),Wire(5,"AC IN N",4,"AC OUT N"),
            Wire(5,"OUTLET 3",6,"PLUG"),Wire(7,"PLUG",6,"OUTLET 1"),Wire(8,"PLUG",7,"OUTLET 1"),
            Wire(2,"BMS IN",1,"BMS")]);

        PowerTrace Trace(PowerBoard b,int id=8)
        {
            var meter=EnergySimulation.Step(site,b,0);
            var t=EnergySimulation.TracePower(b,meter,id);
            Check(meter.Powered.Contains(id)==(t.Stop==null),"trace disagrees with the meter");
            Check(t.Hops.First().Device==id && t.Hops.Select(h=>h.Device).Distinct().Count()==t.Hops.Length,"ordered unique hops");
            Check(t.Wires.All(w=>w>=0 && w<b.Wires.Length) && t.Wires.Distinct().Count()==t.Wires.Length,"valid cable indices");
            Check(t.Stop==null || t.Hops.Any(h=>h.Device==t.Stop.Device),"stop is inspectable");
            return t;
        }
        TraceStop Fault(PowerBoard b,TraceFault expected,int device,int id=8)
        {
            var failure=Trace(b,id).Stop;
            Check(failure?.Cause==expected && failure.Device==device && !string.IsNullOrWhiteSpace(failure.Action),
                $"expected {expected} at #{device}, got {failure}");
            return failure!;
        }
        var healthy=Trace(board);
        Check(healthy.Stop==null && healthy.Inverter==1 && healthy.Hops.Select(h=>h.Device).SequenceEqual([8,7,6,5,4,1,3,2]),
            "appliance, two extensions, distribution, AC breaker, inverter, DC breaker, battery");
        Check(healthy.Wires.Order().SequenceEqual(Enumerable.Range(0,12)),"both poles, PE, no data lead");
        var reversed=board with {Wires=board.Wires.Select(w=>w.Reverse()).ToArray()};
        Check(Trace(reversed).Hops.SequenceEqual(healthy.Hops),"reversed cords and conductors");
        Check(Trace(Off(board,8),6).Stop==null && Trace(Off(board,8),5).Stop==null,"live at zero W");
        Fault(Off(Off(board,8),5),TraceFault.Off,8);
        Fault(Off(Off(board,4),5,4),TraceFault.OutletOff,5);
        Fault(Off(board,5),TraceFault.MainOff,5);
        Fault(Off(board,4),TraceFault.BreakerOff,4);
        var localOpen=Off(board,4) with {Wires=board.Wires.Where(w=>!w.Has(new(5,"AC IN N"))).ToArray()};
        Check(Fault(localOpen,TraceFault.MissingAc,5).Terminal==new Jack(5,"AC IN N"),"local open input before upstream switch");
        Fault(Off(board,1),TraceFault.InverterOff,1);
        Fault(Off(board,1,2),TraceFault.LoadBreaker,1);
        Check(Trace(Off(board,1,2),1).Stop==null,"open AC output does not turn the inverter off");
        Fault(Off(board,1,1),TraceFault.BatteryBreaker,1);
        Fault(Off(board,3),TraceFault.BreakerOff,3);
        Fault(board.Replace(board.Part(3) with {On=false,OffMask=1}),TraceFault.Tripped,3);
        Fault(Off(board,2),TraceFault.BatteryOff,2);
        Fault(Off(board,2,1),TraceFault.BatteryOff,2);
        Fault(board.Replace(Part(1,"inv-eg4-12000xp")),TraceFault.Unsupported,1);
        Fault(board.Replace(Part(2,"eg4-lp4-24-v2")),TraceFault.IncompatibleBank,2);
        Fault(board with {Energy=new(0,new(){[2]=0})},TraceFault.Depleted,2);
        Fault(board.Replace(Part(4,"schneider-a9f74270")),TraceFault.BranchOverload,4);
        var timed=board.Replace(board.Part(8) with {Schedule=new([new(600,660)])});
        Fault(timed,TraceFault.Timer,8);
        Check(Trace(timed with {Energy=new(3600,[])}).Stop==null,"timer starts without reconnecting");
        Check(Trace(Off(board,5,8)).Stop==null,"unrelated outlet switch ignored");
        for(int i=0;i<12;i++)
        {
            var cut=board with {Wires=board.Wires.Where((_,index)=>i!=index).ToArray()};
            var t=Trace(cut);
            Check(t.Stop?.Cause==(i<4?TraceFault.MissingDc:i<9?TraceFault.MissingAc:TraceFault.Unplugged)
                && t.Stop.Terminal is Jack input && board.Wires[i].Has(input),"lost conductor "+i);
        }
        var loose=board with {Wires=board.Wires.Select((w,i)=>i==10?w with {To=null,Tip=new(0,0,.6f)}:w).ToArray()};
        Check(Fault(loose,TraceFault.Unplugged,7).LooseWire==10 && Trace(loose).Wires.Contains(10),"loose extension tip");
        var cycle=new PowerBoard(board.Mount,[Part(6,cord),Part(7,cord)],[Wire(6,"OUTLET 1",7,"PLUG"),Wire(7,"OUTLET 1",6,"PLUG")]);
        Fault(cycle,TraceFault.Loop,6,6);
        var overloaded=board.Replace(Part(4,"schneider-a9f74240"));
        overloaded=overloaded with {Parts=[..overloaded.Parts,Part(9,"panasonic-sn67ks"),Part(10,"vornado-vh2")],
            Wires=[..board.Wires,Wire(9,"PLUG",5,"OUTLET 1"),Wire(10,"PLUG",5,"OUTLET 2")]};
        Fault(overloaded,TraceFault.Overload,1);
        var twin=board with {Parts=[..board.Parts,Part(9,"inv-eg4-6000xp"),Part(10,"ac-load")],
            Wires=[..board.Wires,Wire(9,"BAT+",2,"BAT2+"),Wire(9,"BAT-",2,"BAT2-"),
                Wire(9,"LOAD L1",10,"L"),Wire(9,"N",10,"N"),Wire(9,"PE",10,"PE")]};
        Fault(twin,TraceFault.SharedBank,2,10);
        Check(Trace(twin).Stop==null && Trace(twin).Hops.SequenceEqual(healthy.Hops),"another inverter's failure stays local");
        var mixed=board with {Parts=[..board.Parts,Part(9,"inv-eg4-6000xp")],
            Wires=board.Wires.Select(w=>w.From==new Jack(1,"N")?w with {From=new(9,"N")}:w).ToArray()};
        Check(Fault(mixed,TraceFault.WrongSupply,5).Terminal==new Jack(5,"AC IN N"),"mixed inverter return");
        var service=new PowerBoard(board.Mount,[board.Part(1),board.Part(2),Part(5,"rv-service"),Part(8,"ev-240")],[
            Wire(1,"BAT+",2,"BAT+"),Wire(1,"BAT-",2,"BAT-"),Wire(1,"LOAD L1",5,"AC IN L1"),
            Wire(5,"AC IN L2",1,"LOAD L2"),Wire(5,"AC IN N",1,"N"),Wire(1,"PE",5,"AC IN PE"),Wire(8,"PLUG",5,"OUTLET 4")]);
        Fault(service,TraceFault.BatteryLimit,1);
        var parallel=service with {Parts=[..service.Parts,Part(9,"eg4-ll-48")],
            Wires=[..service.Wires,Wire(2,"BAT2+",9,"BAT+"),Wire(9,"BAT-",2,"BAT2-")]};
        Check(Trace(parallel).Stop==null && Trace(parallel).Wires.Length==9,"split phase and both parallel packs");
        var pass=Off(Off(parallel,8),2);
        Check(Trace(pass,5).Hops.Select(h=>h.Device).SequenceEqual([5,1,2,9]),"external parallel studs on switched-off pack");
        var dark=Trace(Off(Off(parallel,2),9));
        Check(dark.Stop?.Cause==TraceFault.BatteryOff && dark.Wires.Length==9,"paired but inactive parallel bank");
        var alternate=parallel.Replace(Part(1,"inv-eg4-18kpv"));
        alternate=alternate with {Wires=alternate.Wires.Select(w=>w.From.Name.StartsWith("BAT") && w.From.Device==1?
            w with {From=new Jack(1,"BAT2"+w.From.Name[^1])}:w).ToArray()};
        Check(Trace(alternate).Stop==null && Trace(alternate).Wires.Length==9,"unused first pair on a dual-input inverter");
        Fault(parallel with {Wires=parallel.Wires.Where(w=>!w.Has(new(1,"LOAD L2"))).ToArray()},TraceFault.MissingAc,5);

        var panel=Part(5,HousePanel.Id) with {Circuits=[new(1,15,1,"Kitchen",true),new(3,15,1,"Study",true)]};
        var plate=Part(6,HousePanel.Duplex) with {On=false,PanelId=5,CircuitSlot=1};
        var house=new PowerBoard(board.Mount,[board.Part(1),board.Part(2),panel,plate,Part(8,"hamilton-41065"),
            Part(9,"panasonic-sn67ks"),plate with {Id=10,CircuitSlot=3,X=-2.5f,Y=1.25f}],
            [..service.Wires.Take(6),Wire(6,"OUTLET 1",8,"PLUG"),Wire(6,"OUTLET 2",9,"PLUG")]);
        var preview=Fault(house,TraceFault.Tripped,5);
        Check(preview.Switch==1 && Trace(house,10).Stop==null,"branch trip and live sibling");
        var low=Off(house,9);
        Check(Trace(low).WallOutlet==6 && Trace(low).Hops.Select(h=>h.Device).SequenceEqual([8,6,5,1,2]),"wall outlet, assigned branch, feed");
        Fault(low.Replace(panel with {Circuits=[new(1,15,1,"Kitchen"),new(3,15,1,"Study",true)]}),TraceFault.BranchOff,5);
        Fault(low.Replace(plate with {PanelId=0,CircuitSlot=0}),TraceFault.Unassigned,6);
        Fault(Off(low,5),TraceFault.MainOff,5);
        var held=Fault(low with {Energy=new EnergyState(0,[]){HouseTrips=[new(5,1)]}},TraceFault.Tripped,5);
        Check(held.Action!=preview.Action,"a latched trip needs reset, a paused preview can clear by reducing demand");

        for(int i=1;i<=6;i++)
        {
            site.Units.Add(new(i,1,0,(i-3.5f)*1.2f,0,Module.Default,new(),HasMount:false));
            if(i>1)site.Cables.Add(new(i-1,i,3,[]));
        }
        var solar=board with {Parts=[..board.Parts,Part(9,"string") with {StringStart=1},Part(10,"midnite-mnepv15")],
            Wires=[..board.Wires,Wire(1,"PV1+",10,"DC OUT +"),Wire(9,"PV+",10,"DC IN +"),Wire(1,"PV1-",9,"PV-")]};
        var sunny=Trace(solar);
        Check(sunny.Stop==null && sunny.Wires.Length==15 && sunny.Hops.TakeLast(2).Select(h=>h.Device).SequenceEqual([10,9]),
            "active solar path through a single-pole switch");
        Check(Trace(Off(solar,10)).Hops.SequenceEqual(healthy.Hops),"PV is optional with a working bank");
    }
}
