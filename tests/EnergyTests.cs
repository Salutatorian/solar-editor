using SolarEditor;
using static SolarEditor.EnergySimulation;

static class EnergyTests
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Energy simulation · "+reason);
    }
    static BoardPart Device(int id,string model,int start=0)=>new(id,model,(id%5-2)*1.2f,(id/5-1)*1.2f,On:true,StringStart:start);
    static BoardWire Link(int a,string from,int b,string to)=>new(new(a,from),new(b,to),default,[],6);
    static PowerBoard Off(PowerBoard b,int id,int mask=0)=>b.Replace(mask==0?b.Part(id) with {On=false}:b.Part(id) with {OffMask=mask});
    static Project Site(Mode mode=Mode.Unlimited)
    {
        var p=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)],Sun=new(mode)};
        for(int i=1;i<=6;i++)
        {
            p.Units.Add(new(i,1,0,(i-3.5f)*1.2f,0,Module.Default,new(),HasMount:false));
            if(i>1)p.Cables.Add(new(i-1,i,3f,[]));
        }
        return p;
    }

    public static void Run()
    {
        var site=Site();
        var b=new PowerBoard(new(8,6),[
            Device(1,"inv-eg4-6000xp"),Device(2,"eg4-ll-48"),Device(3,"string",1),Device(4,"combiner-2"),
            Device(5,"schneider-a9n61651"),Device(6,"midnite-mnedc175"),Device(7,"load")],[
            Link(2,"BAT+",6,"DC IN +"),Link(6,"DC OUT +",1,"BAT+"),Link(2,"BAT-",1,"BAT-"),
            Link(3,"PV+",4,"PV1+"),Link(4,"PV1-",3,"PV-"),Link(4,"DC OUT +",5,"DC IN +"),
            Link(4,"DC OUT -",5,"DC IN -"),Link(1,"PV1+",5,"DC OUT +"),Link(5,"DC OUT -",1,"PV1-"),
            Link(7,"L1",1,"LOAD L1"),Link(7,"L2",1,"LOAD L2"),Link(7,"N",1,"N"),Link(7,"PE",1,"PE"),
            Link(2,"BMS IN",1,"BMS")]);
        var first=Step(site,b,0);
        Check(first.CapacityWh==5120 && first.StoredWh==1536 && first.State.Seconds==0,"initial charge");
        Check(first.Reporting.SetEquals([2]),"BMS link");
        Check(first.SolarW==2580 && first.BatteryW>0 && first.LoadW==1200,"paired 6-panel input, switched AC load");
        var charge=Step(site,b,600);
        Check(Math.Abs(charge.StoredWh-first.StoredWh-charge.BatteryW/6)<.001 && charge.StoredWh>first.StoredWh,
            "charge integrates displayed watts");
        Check(charge.State.UsedWh==200 && charge.State.ProducedWh==430,"Wh totals");
        var next=b with {Energy=charge.State};
        var saved=Site();
        saved.SetEquipment(next);
        var restored=Project.Read(saved.Snapshot());
        var resumed=Step(restored,restored.Equipment!,0);
        Check(resumed.StoredWh==charge.StoredWh && resumed.State.Seconds==600 && resumed.State.UsedWh==200,
            "project round trip preserves stored energy and elapsed time");
        var drain=Step(site,Off(next,1,4),600);
        Check(drain.SolarW==0 && drain.BatteryW<0 && drain.StoredWh<charge.StoredWh && drain.LoadW>0,"battery only");
        Check(Math.Abs(charge.State.StoredWh[2]-charge.StoredWh)<.001,"step keeps previous snapshot immutable");
        Check(Step(site,Off(b,1,2),60).LoadW==0,"inverter load switch");
        foreach(var off in new[]{Off(b,1,1),Off(b,2,1),Off(b,1),Off(b,2),Off(b,6)})
        {
            var f=Step(site,off,60);
            Check(f.LoadW==0 && f.BatteryW==0 && f.Reporting.Count==0,"bank disconnected");
        }
        foreach(int i in Enumerable.Range(0,b.Wires.Length))
        {
            var wire=(BoardWire[])b.Wires.Clone();
            wire[i]=wire[i] with {To=null};
            var reading=Step(site,b with {Wires=wire},60);
            Check(i switch {
                <3=>reading.BatteryW==0 && reading.LoadW==0,
                <9=>reading.SolarW==0 && reading.BatteryW<0,
                <13=>reading.LoadW==0,
                _=>reading.Reporting.Count==0 && reading.LoadW>0
            },"missing conductor "+i);
        }
        Check(Step(site,Off(b,5),0).SolarW==0,"two-pole PV breaker");
        Check(Step(site,b.Replace(Device(3,"string")),0).SolarW==0,"unassigned string");
        var shortSite=Site();shortSite.Cables.Clear();
        Check(Step(shortSite,b,0).SolarW==0,"low Vmp");
        var high=Site();
        high.Units=high.Units.Select(u=>u with {Module=u.Module with {Watts=950}}).ToList();
        Check(Math.Abs(Step(high,b,0).SolarW-6*32.4f*17)<.01,"6000XP tracker current clipping");
        high.Units=high.Units.Select(u=>u with {Module=u.Module with {Volts=49}}).ToList();
        Check(Step(high,b,0).SolarW==4000,"6000XP tracker wattage clipping");
        var parallel=b with {Parts=[..b.Parts,Device(9,"eg4-ll-48")],Wires=[..b.Wires,
            Link(2,"BAT2+",9,"BAT+"),Link(2,"BAT2-",9,"BAT-"),Link(2,"BMS OUT",9,"BMS IN")]};
        var two=Step(site,parallel,60);
        Check(two.CapacityWh==10240 && two.Reporting.SetEquals([2,9]) &&
            two.DeviceW[2]==two.DeviceW[9] && two.DeviceW[9]>0,"parallel bank and chained BMS");
        Check(Step(site,Off(parallel,9),60).CapacityWh==5120,"individual pack switched off");
        var full=Step(site,parallel,86400);
        Check(full.StoredWh==10240 && full.SolarW<two.SolarW,"full bank curtails excess");
        var depleted=Step(site,Off(next,5),86400);
        Check(depleted.StoredWh==0 && depleted.LoadW<1200 && depleted.LoadW>0,"bank depletion mid-interval");
        Check(depleted.Powered.Count==0 && depleted.Reporting.Count==0,"bank depleted before end of interval");
        Check(Step(site,Off(b with {Energy=depleted.State},5),30).LoadW==0,"empty bank cannot deliver power");
        var location=Site();
        location.Sun=new(Mode.Location,Latitude:0,Longitude:0,Offset:0,Local:new DateTime(2026,3,21,0,0,0));
        Check(Step(location,b,300).SolarW==0,"night");
        var noon=Step(location,b with {Energy=new(43200,[])},0);
        Check(noon.SolarW>0 && location.Sun.Time.Hour==0,"time of day without mutating site");
        Check(SkyAt(location.Sun,86410).Time==new DateTime(2026,3,22,0,0,10),"next day with seconds");
        Check(SkyAt(site.Sun,3600)==site.Sun,"fixed sun");
        foreach(var model in new[]{"inv-eg4-12kpv","inv-eg4-18kpv"})
        {
            var inv=b.Replace(Device(1,model));
            inv=inv with {Wires=inv.Wires.Select(w=>w.From==new Jack(1,"PV1+")?w with {From=new(1,"PV1A+")}:
                w.To==new Jack(1,"PV1-")?w with {To=new(1,"PV1A-")}:w).ToArray()};
            Check(Step(site,inv,10).SolarW>0,model);
            if(model=="inv-eg4-18kpv")
            {
                var second=inv with {Parts=[..inv.Parts,Device(9,"eg4-ll-48")],
                    Wires=[..inv.Wires,Link(9,"BAT+",1,"BAT2+"),Link(9,"BAT-",1,"BAT2-")]};
                Check(Step(site,second,0).CapacityWh==10240,"18kPV second battery pair");
            }
        }

        var extension=EquipmentCatalog.All.First(d=>d.Style=="extension");
        var item=EquipmentCatalog.All.First(d=>d.Style=="appliance" && Appliances.Watts(d.Id) is >60 and <1800);
        var distribution=b with {
            Parts=[..b.Parts.Where(d=>d.Id!=7),Device(7,"distribution-4-meter"),Device(8,"schneider-a9f74216"),
                Device(10,extension.Id),Device(11,item.Id)],
            Wires=[..b.Wires.Where(w=>w.From.Device!=7),Link(1,"LOAD L1",8,"AC IN L"),
                Link(8,"AC OUT L",7,"AC IN L"),Link(1,"N",8,"AC IN N"),Link(8,"AC OUT N",7,"AC IN N"),
                Link(1,"PE",7,"AC IN PE"),Link(7,"OUTLET 3",10,"PLUG"),Link(10,"OUTLET 1",11,"PLUG")]};
        var load=Step(site,distribution,60);
        Check(load.LoadW==Appliances.Watts(item.Id) && load.DeviceW[10]==load.LoadW && load.DeviceW[7]==load.LoadW,
            "metered outlet via extension");
        Check(load.Powered.IsSupersetOf([1,7,10,11]),"live outlet and load");
        var idle=Step(site,Off(distribution,11),0);
        Check(idle.LoadW==0 && idle.Powered.Contains(7) && idle.Powered.Contains(10) && !idle.Powered.Contains(11),
            "zero demand keeps meter and extension live");
        var isolated=Step(site,Off(distribution,8),0);
        Check(isolated.Powered.Contains(1) && !isolated.Powered.Overlaps([7,10,11]),"open AC branch isolates downstream");
        var socket=Step(site,Off(distribution,7,4),0);
        Check(socket.Powered.Contains(7) && !socket.Powered.Overlaps([10,11]),"local outlet isolation");
        foreach(var off in new[]{Off(distribution,7),Off(distribution,7,4),Off(distribution,8),Off(distribution,11)})
            Check(Step(site,off,0).LoadW==0,"branch switch");
        Check(Step(site,Off(distribution,7,8),0).LoadW>0,"switch of unrelated outlet");
        var trip=Step(site,distribution.Replace(Device(8,"schneider-a9f74270")),60);
        Check(trip.LoadW==0 && trip.Notes.Any(n=>n.Contains("Overload")),"overloaded AC breaker");
        Check(!trip.Powered.Overlaps([7,10,11]),"overload turns off downstream supply");
        ApplianceProfiles(distribution);
        var saturated=distribution with {
            Parts=[..distribution.Parts.Where(p=>p.Id!=8),Device(8,"schneider-a9f74240"),
                Device(12,"panasonic-sn67ks"),Device(13,"hamilton-41065"),Device(14,"lectron-l1-j1772")],
            Wires=[..distribution.Wires,Link(12,"PLUG",7,"OUTLET 1"),Link(13,"PLUG",7,"OUTLET 2"),Link(14,"PLUG",7,"OUTLET 4")]};
        var overloaded=Step(site,saturated,60);
        Check(overloaded.DemandW>3000 && overloaded.LoadW==0 && overloaded.BatteryW==0 &&
            overloaded.Notes.Any(n=>n.Contains("Overload")),"single leg overload holds output off");

        var twin=parallel with {
            Parts=[..parallel.Parts,Device(12,"inv-eg4-12kpv"),Device(13,"eg4-ll-48"),Device(14,"ac-load")],
            Wires=[..parallel.Wires,Link(12,"BAT+",13,"BAT+"),Link(12,"BAT-",13,"BAT-"),Link(12,"BMS",13,"BMS IN"),
                Link(12,"LOAD L1",14,"L"),Link(12,"N",14,"N"),Link(12,"PE",14,"PE")]};
        var live=Step(site,twin,60);
        Check(live.Powered.IsSupersetOf([1,7,12,14]) && live.LoadW==1800 && live.DeviceW[12]==600,"separate AC circuits");
        Check(live.ReportingByInverter[1].SequenceEqual([2,9]) && live.ReportingByInverter[12].SequenceEqual([13]),
            "separate inverter telemetry");
        Check(live.SolarByInverter[1]==live.SolarW && live.SolarByInverter[12]==0 && live.DeviceW[13]<0,
            "PV stays on its own inverter");
        var single=Step(site,Off(twin,1),60);
        Check(single.Powered.Contains(12) && !single.Powered.Overlaps([1,7]) && single.Reporting.SetEquals([13])
            && single.SolarByInverter[1]==0 && single.ReportingByInverter[1].Length==0,"one inverter powered off");
        var noData=Step(site,twin with {Wires=twin.Wires.Where(w=>w.From!=new Jack(12,"BMS")).ToArray()},0);
        Check(noData.ReportingByInverter[12].Length==0 && noData.Powered.Contains(14) &&
            noData.Reporting.SetEquals([2,9]),"BMS disconnection leaves power independent");
        foreach(string model in new[]{"rv-service","house-service"})Service(site,parallel,model);
        ProtectedDc(site,b);
        Variable(site,b);
    }

    static void ApplianceProfiles(PowerBoard branch)
    {
        foreach(var model in new[]{"lg-lw8016er","zone-air-9k","makita-bo4556","vornado-vh2"})
        {
            var site=Site();
            float nominal=Appliances.Watts(model);
            bool extension=model=="makita-bo4556";
            Jack plug=new(11,"PLUG"),socket=extension?new(10,"OUTLET 1"):new(7,"OUTLET 3");
            var throughCord=branch.Replace(Device(11,model));
            Check((throughCord.PairIssue(plug,new(10,"OUTLET 1"))==null)==extension &&
                Step(site,throughCord,0).LoadW==(extension?nominal:0),model+" extension compatibility agrees with simulation");
            var start=branch with {
                Parts=[..branch.Parts.Where(p=>p.Id!=11 && (extension || p.Id!=10))
                    .Select(p=>p.Id==10?p with {Open=true}:p),Device(11,model) with {Open=true,Y=.73f}],
                Wires=branch.Wires.Where(w=>!w.Has(plug) && (extension || !w.Has(socket))).ToArray()};
            site.SetEquipment(start);
            var s=new BoardSession(site){Width=1600,Height=1000};
            s.Fit();
            Check(nominal>0 && Step(site,start,0).LoadW==0,model+" unplugged");
            var from=s.Projected(start.Pin(plug));var to=s.Projected(start.Pin(socket));
            s.Down(from,0);s.Move(to,false);s.Up(to,false);
            Check(s.Board.At(plug)?.Has(socket)==true && s.Board.Issue()==null,model+" drag PLUG to socket: "+s.Message);
            if(model is SplitAir.Id or "vornado-vh2")Check(s.Board.At(plug)?.Limit==1.8288f,model+" six foot cord");
            bool air=AirControl.Supports(s.Board.Part(11));
            var fixedLoad=Step(site,s.Board,air?0:900);
            Check(fixedLoad.LoadW==nominal && fixedLoad.DeviceW[11]==nominal && fixedLoad.DeviceW[7]==nominal &&
                fixedLoad.DeviceW[8]==nominal && fixedLoad.State.UsedWh==(air?0:nominal/4d) && fixedLoad.Powered.Contains(11),
                model+" rated demand at startup and consistent energy");
            s.Select(11);s.Fit(true);
            var power=s.Projected(BoardSession.Controls(s.Board.Part(11)).Single(c=>c.Bit==-1).At);
            s.Down(power,0);s.Up(power,false);
            Check(s.Switched && !s.Board.Part(11).On && !Step(site,s.Board,0).Powered.Contains(11),model+" power button");
            s.History(false);s.Fit();to=s.Projected(s.Board.Pin(socket));
            s.Down(to,2);s.Up(to,false);
            Check(s.Board.At(plug)==null && Step(site,s.Board,30).LoadW==0,model+" unplug removes demand");
            s.History(false);
            var live=s.Board with {Variations=true};
            foreach(var disconnected in new[]{Off(live,7,4),Off(live,8),Off(live,11)})
            {
                var isolated=Step(site,disconnected,120);
                Check(!isolated.Powered.Contains(11) && isolated.LoadW==0 && isolated.State.UsedWh==0,
                    model+" no leakage through switches");
            }
            var ratio=Enumerable.Range(0,61).Select(i=>Step(site,live with {Energy=new(i*10,[])},0).LoadW/nominal).ToArray();
            if(air)
            {
                Check(ratio.Min()>.9 && ratio.Max()<1.1 && ratio.Max()>ratio.Min(),model+" modest variation at the same room temperature");
                AirRemotes(s.Board);
                AirRooms(s.Board);
                continue;
            }
            var (min,max)=model=="makita-bo4556"?(.60f,1f):(.985f,1.015f);
            Check(ratio.Min()>=min-.0001 && ratio.Max()<=max+.0001 && ratio.Max()-ratio.Min()>.01,
                model+" bounded running profile");
            var jump=Step(site,live,600);
            var elapsed=live;
            foreach(int seconds in new[]{113,217,149,121})elapsed=elapsed with {Energy=Step(site,elapsed,seconds).State};
            Check(Math.Abs(jump.State.UsedWh-elapsed.Energy!.UsedWh)<.001 &&
                Math.Abs(jump.State.StoredWh[2]-elapsed.Energy.StoredWh[2])<.001 &&
                Math.Abs(jump.State.UsedWh-jump.LoadW/6)<.001,model+" jump agrees with irregular playback steps");
            if(model!="vornado-vh2")continue;
            s.Select(11);s.Fit(true);
            var heat=s.Projected(BoardSession.Controls(s.Board.Part(11)).Single(c=>c.Bit==0).At);
            s.Down(heat,0);s.Up(heat,false);
            Check(nominal==1500 && s.Switched && Step(site,s.Board,0).LoadW==750,"heater low setting");
            var low=Step(site,s.Board with {Variations=true},600);
            Check(low.LoadW==jump.LoadW/2 && low.State.UsedWh==jump.State.UsedWh/2,"heater variation follows low setting");
            var tenAmp=s.Board.Replace(Device(8,"schneider-a9f74210"));
            Check(Step(site,tenAmp,0).LoadW==750 && Step(site,tenAmp.Replace(Device(11,model)),0).LoadW==0,
                "heater setting changes simulated branch overload");
            site.SetEquipment(s.Board);
            var saved=Project.Read(site.Snapshot());
            Check(Step(saved,saved.Equipment!,0).LoadW==750,"heater low setting survives save and reopen");
        }
    }

    static void AirRemotes(PowerBoard source)
    {
        var site=Site();
        var ac=source.Part(11);
        float nominal=Appliances.Watts(ac.Model);
        bool split=ac.Model==SplitAir.Id;
        void Expect(bool ok,string reason)=>Check(ok,ac.Model+" remote · "+reason);

        // Opening an older project still starts at nominal cooling input.
        site.SetEquipment(source);
        var legacy=Project.Read(site.Snapshot()).Equipment!;
        Expect(legacy.Part(11).Climate==null && AirControl.For(legacy.Part(11))==new AirControl() &&
            Step(site,legacy,0).LoadW==nominal,"legacy settings retain nominal cooling");
        Expect(Step(site,source.Replace(ac with {Climate=new AirControl()}),0).LoadW==nominal,
            "explicit default settings retain nominal cooling");
        if(!split)
        {
            var face=new BoardSession(site){Width=1250,Height=800,Meter=Step(site,source,0)};
            face.Select(11);face.Fit(true);
            foreach(var key in BoardSession.Controls(ac).Where(k=>k.Air!=null))
            {
                var hit=face.Projected(key.At);
                Expect(face.SwitchAt(hit)?.Air==key.Air,"face key hit "+key.Name);
                face.Down(hit,0);face.Up(hit,false);
                Expect(face.Switched && AirControl.For(face.Board.Part(11))==new AirControl().Next(ac,key.Air!.Value),
                    "physical button affects remote "+key.Name);
                face.History(false);face.Select(11);
            }
            face.Meter=Step(site,Off(source,7,4),0);
            Expect(BoardSession.Controls(ac).Where(k=>k.Air!=null).All(k=>face.SwitchAt(face.Projected(k.At))==null),
                "unpowered window AC buttons stay inactive");
        }
        var neighbor=Device(12,split?WindowAir.Id:SplitAir.Id) with {Y=.8f};
        var pair=source with {Parts=[..source.Parts,neighbor],Wires=[..source.Wires,Link(12,"PLUG",7,"OUTLET 2")]};
        Expect(pair.Issue()==null,"two independent units fit on the board");
        site.SetEquipment(pair);
        var s=new BoardSession(site);
        AirControl Current()=>AirControl.For(s.Board.Part(11));
        void Press(AirAction key)=>Expect(s.ChangeAir(11,key),"key "+key);
        Expect(!s.ChangeAir(7,AirAction.Warmer) && s.Undo.Count==0,"no AC settings on the distribution box");
        Press(AirAction.Colder);
        var colder=Current();
        Expect(colder.TargetF<72,"cooler setting");
        s.History(false);
        Expect(s.Board.Part(11)==ac,"undo returns to unconfigured state");
        s.History(true);
        Expect(Current()==colder,"redo set point");
        Press(AirAction.Warmer);
        Expect(Current().TargetF==72,"warmer reverses colder");
        HashSet<AirMode> modes=[];
        for(int i=0;i<6;i++){Press(AirAction.Mode);modes.Add(Current().Mode);}
        Expect(modes.Contains(AirMode.Cool) && modes.Contains(AirMode.Fan) &&
            modes.Contains(AirMode.Heat)==split,"only the split unit offers heat");
        Expect((pair.Replace(ac with {Climate=new(72,AirMode.Heat)}).Issue()==null)==split,
            "project validation rejects unsupported heat mode");
        HashSet<AirFan> fans=[];
        for(int i=0;i<6;i++){Press(AirAction.Fan);fans.Add(Current().Fan);}
        Expect(fans.IsSupersetOf([AirFan.Low,AirFan.Medium,AirFan.High]) &&
            fans.Contains(AirFan.Quiet)==split && fans.Contains(AirFan.Turbo)==split,"model-specific fan speeds");
        if(s.Board.Part(11).Climate!=null)Press(AirAction.Reset);
        Press(AirAction.RoomDown);Press(AirAction.Warmer);Press(AirAction.Mode);Press(AirAction.Fan);
        var chosen=Current();
        Expect(chosen.TargetF>72 && chosen.Mode==AirMode.Fan && chosen.Fan!=AirFan.Auto && chosen.RoomF==79,
            "independent remote settings");
        int changes=s.Undo.Count;
        Expect(!s.ChangeAir(11,AirAction.Colder) && s.Undo.Count==changes,"fan mode ignores thermostat keys");
        Expect(s.Board.Part(12)==neighbor && Step(site,s.Board,0).DeviceW[12]==Appliances.Watts(neighbor.Model),
            "other AC and its demand unchanged");
        site.SetEquipment(s.Board);
        var restored=Project.Read(site.Snapshot());
        var loaded=new BoardSession(restored).Board;
        Expect(loaded.Part(11).Climate==chosen && loaded.Part(12)==neighbor &&
            Step(restored,loaded,0).LoadW==Step(site,s.Board,0).LoadW,"save and reopen settings and power");
        Press(AirAction.Reset);
        Expect(s.Board.Part(11).Climate==null && s.Board.Part(12)==neighbor,"reset only the selected unit");
        s.History(false);
        Expect(Current()==chosen,"undo remote reset");

        // Compare identical one-hour runs, each starting with the same battery.
        foreach(bool varying in new[]{false,true})
        {
            PowerBoard Set(int target,AirMode mode,AirFan fan=AirFan.Auto,int? room=null)=>
                source.Replace(ac with {Climate=new(target,mode,fan,room)}) with {Variations=varying};
            double Wh(PowerBoard b)
            {
                var r=Step(site,b,3600);
                Expect(r.Powered.Contains(11) && r.State.Seconds==3600 &&
                    Math.Abs(r.LoadW-r.State.UsedWh)<.002 && Math.Abs(r.LoadW-r.DeviceW[11])<.03,
                    "one-hour meter and delivered Wh agree");
                return r.State.UsedWh;
            }
            double cool=Wh(Set(68,AirMode.Cool)),warm=Wh(Set(78,AirMode.Cool));
            Expect(cool>warm && warm>0,"cooling target response");
            if(split)Expect(Wh(Set(78,AirMode.Heat))>Wh(Set(68,AirMode.Heat)),"heating target response");
            var high=Set(72,AirMode.Fan,AirFan.High);
            double lowFan=Wh(Set(72,AirMode.Fan,AirFan.Low)),highFan=Wh(high);
            Expect(lowFan>0 && highFan>lowFan && highFan<nominal,"fan-only low and high draw");
            double fanNow=Step(site,Set(72,AirMode.Fan,AirFan.Low),0).LoadW;
            Expect(Math.Abs(Step(site,Set(72,AirMode.Cool,AirFan.Low,68),0).LoadW-fanNow)<.01,
                "already cool room starts with only the fan");
            if(split)Expect(Math.Abs(Step(site,Set(72,AirMode.Heat,AirFan.Low,78),0).LoadW-fanNow)<.01,
                "already warm room starts with only the fan");
            var unplugged=high with {Wires=high.Wires.Where(w=>!w.Has(new(11,"PLUG"))).ToArray()};
            foreach(var off in new[]{Off(high,11),unplugged,Off(high,7,4)})
            {
                var r=Step(site,off,3600);
                Expect(!r.Powered.Contains(11) && r.LoadW==0 && r.State.UsedWh==0,"off or unplugged fans draw nothing");
            }
        }
    }

    static void AirRooms(PowerBoard source)
    {
        var site=Site();
        var ac=source.Part(11);
        void Expect(bool ok,string reason)=>Check(ok,ac.Model+" room · "+reason);
        PowerBoard Advance(PowerBoard b,double seconds)=>b with {Energy=Step(site,b,seconds).State};
        double Temp(PowerBoard b,int id=11)=>b.Energy!.Room(b.Part(id)).TemperatureF;
        bool Runs(PowerBoard b,int id=11)=>b.Energy!.Rooms![id].Running;
        var cooling=source.Replace(ac with {Climate=new(68)});

        // Follow both thermostat transitions. A large jump can finish inside
        // any cycle, so check the first stop and restart in short increments.
        void Cycle(PowerBoard start,int initial,int target)
        {
            int direction=Math.Sign(target-initial);
            double Remaining(PowerBoard b)=>direction*(target-Temp(b));
            var first=Advance(start,60);
            Expect(Runs(first) && Remaining(first)>0 && Remaining(first)<Math.Abs(initial-target),
                "gradual first minute toward "+target);
            var b=first;
            while(Runs(b) && b.Energy!.Seconds<3600)b=Advance(b,5);
            Expect(!Runs(b) && Math.Abs(Remaining(b))<.12 && b.Energy!.Seconds<3600,
                "first compressor stop at "+target);
            var idle=Step(site,b,0);
            Expect(idle.Powered.Contains(11) && idle.LoadW>0 && idle.LoadW<Step(site,first,0).LoadW*.3,
                "fan remains live at target with reduced input");
            var off=Advance(Off(b,11),300);
            Expect(!Runs(off) && Remaining(off)>Remaining(b) && Remaining(off)<Math.Abs(initial-target),
                "unconditioned room drifts back toward ambient");
            double until=b.Energy!.Seconds+3600,prior=Remaining(b);
            while(!Runs(b) && b.Energy!.Seconds<until)
            {
                prior=Remaining(b);
                b=Advance(b,prior<.8?5:1);
            }
            Expect(Runs(b) && prior is >.94 and <1.01 && Math.Abs(Remaining(b)-1)<.08 &&
                Step(site,b,0).LoadW>idle.LoadW,"restart only after one degree of drift");
        }
        Cycle(cooling,80,68);
        if(ac.Model==SplitAir.Id)Cycle(source.Replace(ac with {Climate=new(74,AirMode.Heat)}),64,74);

        // A short call for cooling in the last fraction of a substep
        // still has to pass the same branch limit as a continuous one.
        if(ac.Model==WindowAir.Id)
        {
            var nearLimit=cooling.Replace(Device(8,"schneider-a9f74204")) with {
                Energy=new EnergyState(0,[]){Rooms=new(){[11]=new(68.001,80,true)}}};
            var blocked=Step(site,nearLimit,1);
            Expect(blocked.LoadW==0 && blocked.DemandW>480 && blocked.State.Room(ac).TemperatureF>68.001 &&
                !blocked.State.Room(ac).Running,"thermostat cutout cannot hide an overload");
            var next=Step(site,nearLimit with {Energy=blocked.State},4);
            var jump=Step(site,nearLimit,5);
            Expect(Math.Abs(jump.State.UsedWh-next.State.UsedWh)<1e-8 && jump.LoadW<53 &&
                jump.Notes.Any(n=>n.Contains("Overload")) && !jump.State.Room(ac).Running,
                "five-second jump preserves the blocked compressor call and subsequent fan-only demand");
        }
        var active=Advance(cooling,173);
        double before=Temp(active);
        var unplugged=active with {Wires=active.Wires.Where(w=>!w.Has(new(11,"PLUG"))).ToArray()};
        var tripped=active.Replace(Device(8,"schneider-a9f74270"));
        var depleted=Off(active,5) with {Energy=active.Energy! with {StoredWh=new(){[2]=0}}};
        foreach(var stopped in new[]{Off(active,11),Off(active,8),Off(active,7,4),unplugged,tripped,depleted})
        {
            var later=Advance(stopped,300);
            Expect(Temp(later)>before && Temp(later)<80 && !Runs(later) &&
                later.Energy!.UsedWh==active.Energy!.UsedWh,"loss of supply stops cooling and energy draw");
        }
        var fan=Advance(active.Replace(ac with {Climate=new(68,AirMode.Fan)}),300);
        Expect(Temp(fan)>before && !Runs(fan) && fan.Energy!.UsedWh>active.Energy!.UsedWh,
            "fan consumes power without cooling the room");
        Expect(Temp(active)==before && Runs(active),"advancing leaves prior room snapshots untouched");

        var neighbor=Device(12,ac.Model) with {Y=.8f,Climate=new(72,AirMode.Fan,AirFan.Low,70)};
        var pair=cooling with {Parts=[..cooling.Parts,neighbor],Wires=[..cooling.Wires,Link(12,"PLUG",7,"OUTLET 2")]};
        var rooms=Advance(pair,173);
        Expect(Temp(rooms)==before && Runs(rooms) && Temp(rooms,12)>70 && !Runs(rooms,12),
            "two rooms evolve independently");
        site.SetEquipment(rooms);
        var saved=Project.Read(site.Snapshot());
        var session=new BoardSession(saved);
        Expect(Temp(session.Board)==before && Runs(session.Board) && Temp(session.Board,12)==Temp(rooms,12),
            "save and reopen exact temperatures and compressor states");
        session.Select(11);session.Delete();
        Expect(!session.Board.Energy!.Rooms!.ContainsKey(11) && Temp(session.Board,12)==Temp(rooms,12),
            "removing a unit clears only its room");
        session.History(false);
        Expect(Temp(session.Board)==before && Runs(session.Board),"undo restores the removed room");
        Expect(session.ChangeAir(11,AirAction.RoomDown) && Math.Abs(Temp(session.Board)-(before-1))<.0001 &&
            Temp(session.Board,12)==Temp(rooms,12),"manual room adjustment preserves fractional temperature");
        session.History(false);
        Expect(Temp(session.Board)==before && session.ChangeAir(11,AirAction.RoomUp) &&
            Math.Abs(Temp(session.Board)-(before+1))<.0001,"undo room adjustment and raise live temperature");
        Expect(session.ChangeAir(11,AirAction.FanOnly) && session.Toggle(11,-1) && session.Toggle(11,-1) &&
            Math.Abs(Temp(session.Board)-(before+1))<.0001,"mode and power changes preserve room temperature");
        Expect(session.ChangeAir(11,AirAction.Heat)==(ac.Model==SplitAir.Id) &&
            session.ChangeAir(11,AirAction.Cool) && Math.Abs(Temp(session.Board)-(before+1))<.0001,
            "direct Cool and supported Heat controls keep the current temperature");
        Expect(session.ChangeAir(11,AirAction.Reset) && Temp(session.Board)==80 &&
            Temp(session.Board,12)==Temp(rooms,12),"reset only the selected room");

        foreach(bool vary in new[]{false,true})
        {
            var slow=cooling with {Variations=vary};
            var realtime=slow;
            for(int n=0;n<120;n++)realtime=Advance(realtime,1);
            var accelerated=Advance(slow,120);
            Expect(Math.Abs(Temp(accelerated)-Temp(realtime))<.03 &&
                Math.Abs(accelerated.Energy!.UsedWh-realtime.Energy!.UsedWh)<.1,
                "two minutes at one-second and accelerated playback rates agree");
            var jump=Step(site,slow,3600);
            for(int n=0;n<60;n++)slow=Advance(slow,60);
            Expect(Math.Abs(jump.State.UsedWh-jump.LoadW)<.002 &&
                Math.Abs(jump.State.StoredWh[2]-1536-jump.BatteryW)<.002 &&
                Math.Abs(jump.State.ProducedWh-jump.SolarW)<.002,"integrated AC, battery and solar watts reconcile to Wh");
            Expect(Math.Abs(jump.State.Room(ac).TemperatureF-Temp(slow))<.05 &&
                Math.Abs(jump.State.UsedWh-slow.Energy!.UsedWh)<.1,"one-hour jump agrees with sixty one-minute steps");
        }
    }

    static void ProtectedDc(Project site,PowerBoard b)
    {
        var main=b.Replace(Device(6,"dihool-dhm1b-400-250"));
        Check(Step(site,main,0).CapacityWh==0,"a direct return cannot bypass a two-pole battery breaker");
        main=main with {Wires=[..main.Wires.Where(w=>!w.Has(new(2,"BAT-"))),
            Link(6,"DC IN -",2,"BAT-"),Link(1,"BAT-",6,"DC OUT -")]};
        Check(main.Issue()==null,"complete DIHOOL setup validates");
        var charge=Step(site,main,60);
        var discharge=Step(site,Off(main,5),60);
        Check(charge.BatteryW>0 && charge.DeviceW[6]==charge.BatteryW && discharge.BatteryW<0 &&
            discharge.DeviceW[6]==discharge.BatteryW,"two-pole handle carries one charge or discharge flow");
        foreach(var isolated in new[]{Off(main,6),Off(Off(main,6),6,1)})
        {
            var r=Step(site,isolated,60);
            Check(r.DeviceW[6]==0 && r.CapacityWh==0 && r.LoadW==0 && r.StoredWh==0 && r.State.StoredWh[2]==1536,
                "DIHOOL open and tripped states keep the pack isolated");
        }
        foreach(string pin in main.Part(6).Spec.Ports)
        {
            var missing=main with {Wires=main.Wires.Select(w=>w.Has(new(6,pin))?w with {To=null}:w).ToArray()};
            Check(Step(site,missing,0).CapacityWh==0,"missing battery breaker pole "+pin);
        }
        var swapped=main with {Wires=main.Wires.Select(w=>w.Has(new(2,"BAT+"))?w with {From=new(2,"BAT-")}:
            w.Has(new(2,"BAT-"))?w with {To=new(2,"BAT+")}:w).ToArray()};
        Check(Step(site,swapped,0).CapacityWh==0,"reversed battery polarity");
        Check(Step(site,Off(main,4),0).SolarW==2580,"passive legacy combiner");

        var roof=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat) with {Depth=15}],Sun=new(Mode.Unlimited)};
        for(int i=0;i<24;i++)
        {
            roof.Units.Add(new(i+1,1,0,(i%4-1.5f)*1.2f,(i/4-2.5f)*2f,Module.Default with {Watts=60},new(),HasMount:false));
            if(i%4!=0)roof.Cables.Add(new(i,i+1,3,[]));
        }
        foreach(int count in new[]{4,6})
        {
            var panel=main.Replace(Device(4,"combiner-photo-"+count));
            var wires=panel.Wires.Where(w=>w.From.Device!=3 && w.To?.Device!=3).ToList();
            var parts=panel.Parts.Where(d=>d.Id!=3).ToList();
            for(int i=1;i<=count;i++)
            {
                parts.Add(Device(7+i,"string",1+4*(i-1)));
                wires.Add(Link(4,$"PV{i}-",7+i,"PV-"));
                if(i==1)
                {
                    parts.Add(Device(14,"midnite-mnepv15"));
                    wires.Add(Link(8,"PV+",14,"DC IN +"));
                    wires.Add(Link(14,"DC OUT +",4,"PV1+"));
                }
                else wires.Add(Link(7+i,"PV+",4,$"PV{i}+"));
            }
            panel=panel with {Parts=[..parts],Wires=[..wires]};
            Check(panel.Issue()==null,count+" input combiner setup validates");
            EnergyReading Read(PowerBoard layout)=>Step(roof,layout,0);
            var all=Read(panel);
            Check(all.SolarW==count*240 && all.DeviceW[4]==all.SolarW && all.DeviceW[5]==all.SolarW &&
                all.DeviceW[14]==240 && Enumerable.Range(8,count).All(id=>all.DeviceW[id]==240),
                count+" complete branches report only their own flow");
            Check(Read(Off(panel,4)).SolarW==0 && Read(Off(panel,5)).SolarW==0,"combiner main and external PV breaker");
            var opened=Read(Off(panel,14));
            Check(opened.SolarW==(count-1)*240 && opened.DeviceW[14]==0 && opened.DeviceW[8]==0,"one PV input open");
            foreach(string pin in panel.Part(4).Spec.Ports)
            {
                var missing=panel with {Wires=wires.Where(w=>!w.Has(new(4,pin))).ToArray()};
                Check(Read(missing).SolarW==(pin.StartsWith("PV")?(count-1)*240:0),"missing combiner conductor "+pin);
            }
            var cross=panel with {Wires=wires.Select(w=>w.From==new Jack(4,"PV1-")?w with {From=new(4,"PV2-")}:
                w.From==new Jack(4,"PV2-")?w with {From=new(4,"PV1-")}:w).ToArray()};
            Check(Read(cross).SolarW==(count-2)*240,"crossed returns cannot complete a pair");
            Check(Read(panel.Replace(Device(9,"string",1))).SolarW==(count-1)*240,"duplicate feed cannot multiply power");
        }
    }
    static void Variable(Project site,PowerBoard baseline)
    {
        var b=baseline with {Variations=true};
        var first=Step(site,b,0);
        var later=Step(site,b with {Energy=new(27,[])},0);
        Check(first.LoadW!=later.LoadW && first.SolarW==2580 && later.SolarW==2580 &&
            first.State.UsedWh==0 && first.State.Seconds==0,"live demand, fixed unlimited sun and instantaneous reads");
        var custom=Site(Mode.Custom);
        Check(Step(custom,b,0).SolarW==Step(custom,baseline,0).SolarW,"custom sun stays fixed");
        var sky=Site();
        sky.Sun=new(Mode.Location,Latitude:0,Longitude:0,Offset:0,Local:new DateTime(2026,3,21,0,0,0));
        Check(Step(sky,b,900).SolarW==0,"cloud model cannot generate at night");
        var noon=b with {Energy=new(43200,[])};
        var bright=Step(sky,noon with {Variations=false},0);
        var dim=Step(sky,noon,0);
        Check(dim.SolarW>0 && dim.SolarW<bright.SolarW,"location sunlight attenuated before conversion");
        var hour=Step(site,b,3600);
        var repeated=b;
        for(int i=0;i<60;i++)repeated=repeated with {Energy=Step(site,repeated,60).State};
        Check(Math.Abs(hour.State.UsedWh-hour.LoadW)<.001 && Math.Abs(hour.State.UsedWh-repeated.Energy!.UsedWh)<.001 &&
            Math.Abs(hour.State.StoredWh[2]-repeated.Energy.StoredWh[2])<.001,"fast-forward energy agrees with repeated advances");
        Check(Step(site,Off(b,6),1800).LoadW==0 && Step(site,Off(b,5),1800).SolarW==0 &&
            Step(site,Off(b,1,2),1800).LoadW==0,"variation cannot bypass open switches");
        var saved=Site();saved.SetEquipment(b with {Energy=hour.State});
        var restored=Project.Read(saved.Snapshot());
        Check(restored.Equipment!.Variations && Step(restored,restored.Equipment,0).LoadW==Step(site,saved.Equipment!,0).LoadW,
            "simulation time restores the same power profile");
    }

    static void Service(Project site,PowerBoard supply,string model)
    {
        // Two LL packs leave enough battery output headroom for a 24 A, 240 V demand.
        var panel=supply with {
            Parts=[..supply.Parts.Where(d=>d.Id!=7),Device(7,model),Device(10,"startech-pac101146"),
                Device(11,"airking-9212"),Device(12,"mac-mini-m4"),Device(13,"rv-120"),Device(14,"ev-240")],
            Wires=[..supply.Wires.Where(w=>w.From.Device!=7),
                Link(7,"AC IN L1",1,"LOAD L1"),Link(1,"LOAD L2",7,"AC IN L2"),
                Link(7,"AC IN N",1,"N"),Link(1,"PE",7,"AC IN PE")]};
        EnergyReading Read(PowerBoard b)=>Step(site,b,0);
        PowerBoard Connect(params BoardWire[] plugs)=>panel with {Wires=[..panel.Wires,..plugs]};
        var rv=Link(13,"PLUG",7,"OUTLET 3");
        var ev=Link(14,"PLUG",7,"OUTLET 4");
        Check(Read(panel).Powered.Contains(7) && Read(panel).LoadW==0,model+" live empty service");
        var car=Connect(ev);
        Check(car.Issue()==null,model+" compatible EV setup validates");
        var charging=Step(site,car,60);
        Check(charging.Powered.IsSupersetOf([1,7,14]) && charging.LoadW==5760 &&
            charging.DeviceW[7]==5760 && charging.DeviceW[14]==5760 &&
            charging.State.UsedWh==96 && charging.BatteryW<0,model+" split EV demand");
        foreach(string terminal in panel.Part(7).Spec.Ports.Take(4))
        {
            var open=car with {Wires=car.Wires.Where(w=>!w.Has(new(7,terminal))).ToArray()};
            Check(!Read(open).Powered.Overlaps([7,14]) && Read(open).LoadW==0,model+" requires "+terminal);
        }
        foreach(string wrong in new[]{"LOAD L1","GRID L2","GEN L2"})
        {
            var bad=car with {Wires=car.Wires.Select(w=>w.Has(new(7,"AC IN L2"))?w with {From=new(1,wrong)}:w).ToArray()};
            Check(Read(bad).LoadW==0 && !Read(bad).Powered.Contains(7),model+" rejects "+wrong+" as L2");
        }
        var borrowed=car with {Parts=[..car.Parts,Device(15,"inv-eg4-6000xp"),Device(16,"eg4-ll-48")],
            Wires=[..car.Wires.Where(w=>!w.Has(new(7,"AC IN L2"))),Link(15,"LOAD L2",7,"AC IN L2"),
                Link(15,"BAT+",16,"BAT+"),Link(15,"BAT-",16,"BAT-")]};
        var separate=Read(borrowed);
        Check(separate.Powered.SetEquals([1,15]) && separate.LoadW==0,model+" two independent inverters cannot share a feed");
        foreach(var off in new[]{Off(car,7),Off(car,1,2)})
            Check(!Read(off).Powered.Overlaps([7,14]),model+" main or inverter load switch off");
        Check(Read(Off(car,7,8)).Powered.Contains(7) && !Read(Off(car,7,8)).Powered.Contains(14),model+" local EV isolation");
        var mixed=Connect(Link(10,"PLUG",7,"OUTLET 1"),Link(11,"PLUG",10,"OUTLET 1"),Link(12,"PLUG",7,"OUTLET 2"),ev);
        Check(mixed.Issue()==null,model+" mixed service setup validates");
        var balanced=Read(mixed);
        Check(balanced.LoadW==5910 && balanced.DeviceW[7]==5910 && balanced.DeviceW[10]==85 &&
            balanced.Powered.IsSupersetOf([7,10,11,12,14]),model+" opposite 120 V legs alongside EV");
        Check(Read(Off(mixed,7,1)).LoadW==5825 && Read(Off(mixed,7,2)).LoadW==5845,model+" independent regular outlets");
        var fluctuating=mixed with {Variations=true};
        var a=Read(fluctuating);
        var z=Read(fluctuating with {Energy=new(13,[])});
        Check(a.LoadW>0 && z.LoadW>0 && a.DeviceW[10]==a.DeviceW[11] && a.DeviceW[7]==a.LoadW &&
            new[]{11,12,14}.All(id=>a.DeviceW[id]!=z.DeviceW[id]),model+" computer, fan, extension and EV meter changes");
        var heavy=Read(mixed.Replace(Device(11,"panasonic-sn67ks")));
        Check(heavy.LoadW==0 && !heavy.Powered.Contains(7) && heavy.DemandW>6000,model+" total overload");
        foreach(var bad in new[]{Link(13,"PLUG",7,"OUTLET 1"),Link(13,"PLUG",7,"OUTLET 4"),
            Link(7,"OUTLET 3",14,"PLUG"),Link(7,"OUTLET 4",10,"PLUG"),Link(7,"OUTLET 3",11,"PLUG")})
        {
            var wrong=Connect(bad);
            Check(wrong.PairIssue(bad.From,bad.To!.Value)!=null && Read(wrong).Powered.SetEquals([1,7]),
                model+" incompatible plug stays unpowered");
        }
        var extension=Connect(Link(7,"OUTLET 2",10,"PLUG"),Link(10,"OUTLET 1",14,"PLUG"));
        Check(Read(extension).LoadW==0 && !Read(extension).Powered.Contains(14),model+" no conversion through extension");
        var branch=Connect(rv,Link(11,"PLUG",7,"OUTLET 2")).Replace(Device(11,"hamilton-41065"));
        var onePole=branch with {Parts=[..branch.Parts,Device(15,"schneider-a9f74110")],
            Wires=[..branch.Wires.Where(w=>!w.Has(new(7,"AC IN L1"))),
                Link(1,"LOAD L1",15,"AC IN L"),Link(15,"AC OUT L",7,"AC IN L1")]};
        var partial=Read(onePole);
        Check(partial.LoadW==2700 && partial.DeviceW[15]==1200,model+" breaker measures only its own leg");
        var varying=Step(site,onePole with {Variations=true},120);
        Check(varying.LoadW>0 && varying.LoadW<varying.DemandW && varying.Notes.Any(n=>n.Contains("Overload")) &&
            Math.Abs(varying.State.UsedWh-varying.LoadW/30)<.001,model+" varying demand crosses branch limit and affects delivered energy");
        var protectedPanel=branch with {
            Parts=[..branch.Parts,Device(15,"schneider-a9f74316")],
            Wires=[..branch.Wires.Where(w=>!w.Has(new(7,"AC IN L1")) && !w.Has(new(7,"AC IN L2"))),
                Link(1,"LOAD L1",15,"AC IN L1"),Link(15,"AC OUT L1",7,"AC IN L1"),
                Link(1,"LOAD L2",15,"AC IN L2"),Link(15,"AC OUT L2",7,"AC IN L2")]};
        var legs=Read(protectedPanel);
        Check(legs.LoadW==2700 && legs.DeviceW[7]==2700 && legs.DeviceW[15]==2700 &&
            legs.DeviceW[13]==1200 && Read(Off(protectedPanel,7,4)).LoadW==1500,model+" TT-30 and kettle on opposite poles");
        Check(!Read(Off(protectedPanel,15)).Powered.Contains(7),model+" external breaker off");
        var sameLeg=protectedPanel with {Wires=protectedPanel.Wires.Select(w=>w.From.Device==11?w with {To=new(7,"OUTLET 1")}:w).ToArray()};
        var trip=Read(sameLeg);
        Check(trip.DemandW==2700 && trip.LoadW==0 && !trip.Powered.Contains(7) &&
            trip.Notes.Any(n=>n.Contains("Overload")),model+" one 16 A pole overloaded by both loads");
    }
}
