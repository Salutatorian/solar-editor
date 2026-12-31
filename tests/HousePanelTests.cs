using SolarEditor;
using System.Numerics;

static class HousePanelTests
{
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception("House panel · "+text);
    }
    public static void Run()
    {
        var session=new BoardSession(new Project());
        Check(session.Add(EquipmentCatalog.Find(HousePanel.Id)),session.Message);
        var empty=session.Board;
        var d=empty.Part(1);
        Check(d.Open && !d.On && d.Circuits==null && HousePanel.At(d,1)==null,"empty 30-space panel");
        Check(d.Spec.Ports.SequenceEqual(new[]{"AC IN L1","AC IN L2","AC IN N","AC IN PE"}),"independent split-phase cabinet");
        Check(!session.InstallCircuit(1,0,15,1,"Outside") && !session.InstallCircuit(1,30,50,2,"Garage") &&
            !session.InstallCircuit(1,1,100,1,"Wrong") && session.Board==empty,"invalid edits do not enter history");
        Check(session.InstallCircuit(1,1,15,1,"Office") && session.InstallCircuit(1,2,30,2,"Garage") &&
            session.InstallCircuit(1,3,20,1,"Kitchen"),session.Message);
        Check(!session.InstallCircuit(1,4,15,1,"Overlap"),"second row of a two-pole breaker is reserved");
        var populated=session.Board.Part(1);
        Check(HousePanel.At(populated,1)?.Phase==1 && HousePanel.At(populated,3)?.Phase==2 &&
            HousePanel.At(populated,4) is {Phase:0,Slot:2},"row phase and paired handle");
        Check(!session.RenameCircuit(1,3," ") && session.RenameCircuit(1,3,"Studio"),"name validation");
        Check(HousePanel.At(populated,3)!.Name=="Kitchen","earlier snapshots remain immutable");
        session.History(false);Check(HousePanel.At(session.Board.Part(1),3)?.Name=="Kitchen","undo rename");
        session.History(true);Check(HousePanel.At(session.Board.Part(1),3)?.Name=="Studio","redo rename");

        session.Select(1);session.Fit(true);
        void Click(Vector3 point)
        {
            var screen=session.Projected(point);
            session.Down(screen,0);session.Up(screen,false);
        }
        Check(!session.Pins().Any(),"trim conceals feed points");
        Click(HousePanel.Latch(session.Board.Part(1)));
        Check(!session.Board.Part(1).Open,"open door latch is pickable outside case");
        Click(HousePanel.Latch(session.Board.Part(1)));
        Check(session.Board.Part(1).Open,"closed door latch");
        Click(HousePanel.Switch(session.Board.Part(1),0));
        Check(session.Board.Part(1).On,"main switch");
        Click(HousePanel.Switch(session.Board.Part(1),2));
        Check(HousePanel.At(session.Board.Part(1),4)?.On==true,"two-pole switch moves together");
        var before=session.Board;
        Click(HousePanel.Switch(before.Part(1),30));
        Check(session.HouseSlot==30 && session.Board==before,"clicking a blank selects it without changing the board");
        Check(session.Commit(before.Replace(before.Part(1) with {Interior=true})) && session.Pins().Count()==4,"interior exposes inputs");
        foreach(var panel in new[]{session.Board.Part(1),before.Part(1),before.Part(1) with {Open=false}})
        {
            var scene=new Scene();scene.BoardGeometry(before.Replace(panel));
            Check(scene.Vertices.Count>0 && scene.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())) &&
                scene.Indices.All(i=>i>=0 && i<scene.Vertices.Count),"finite cabinet geometry");
        }

        Check(!session.AddOutlet(1,1,HousePanel.Large) && !session.AddOutlet(1,2,HousePanel.Duplex) &&
            !session.AddOutlet(1,1,HousePanel.TSlot),"matching plate types only");
        Check(session.AddOutlet(1,1,HousePanel.Duplex) && session.AddOutlet(1,1,HousePanel.Duplex) &&
            session.AddOutlet(1,2,HousePanel.Large),session.Message);
        Check(!session.LinkOutlet(2,1,2) && !session.LinkOutlet(4,1,4) && session.LinkOutlet(3,1,3),"reassign by first space");
        Check(session.Board.Part(2).PanelId==1 && session.Board.Part(2).CircuitSlot==1 &&
            session.Board.Part(3).CircuitSlot==3 && session.Board.Part(4).CircuitSlot==2,"links are independent");
        Check(session.RemoveCircuit(1,4) && HousePanel.At(session.Board.Part(1),2)==null &&
            session.Board.Part(4).PanelId==0 && session.Board.Part(2).PanelId==1,"removing either pole unlinks only its own outlets");
        session.History(false);
        Check(session.Board.Part(4).PanelId==1 && HousePanel.At(session.Board.Part(1),4)?.Slot==2,"restore links on undo");
        var removed=session.Board.Remove(1);
        Check(removed.Issue()==null && removed.Parts.All(p=>p.PanelId==0 && p.CircuitSlot==0),"no stale links after panel removal");
        var full=empty.Replace(d with {Circuits=Enumerable.Range(1,30).Select(n=>new HouseCircuit(n,15,1,"Room "+n,true)).ToArray()});
        Check(full.Issue()==null && BoardSession.Controls(full.Part(1)).Count(k=>k.Bit>=0)==30,"all thirty branch handles");
        Check(full.Replace(full.Part(1) with {Circuits=[new(1,20,2,"A"),new(3,15,1,"B")]}).Issue()!=null,"reject overlap on load");
        Check(full.Replace(full.Part(1) with {Circuits=[null!]}).Issue()!=null,"reject a missing breaker record");

        var site=Studio.ReadExample("House panel practice");
        var board=site.Equipment!;
        Check(board.Issue()==null && board.Part(9).Circuits?.Length==4,"bundled solar practice");
        EnergyReading Read(PowerBoard b,double seconds=0)=>EnergySimulation.Step(site,b,seconds);
        var meter=Read(board);
        Check(meter.LoadW==1650 && meter.DeviceW[9]==1650 && meter.DeviceW[16]==85 && meter.DeviceW[17]==65 &&
            meter.DeviceW[18]==1500 && meter.DeviceW[19]==0 && meter.Powered.Contains(19),"one reading per appliance, plate and panel");
        Check(Read(board.Replace(board.Part(9) with {On=false})).LoadW==0,"main off");
        Check(Read(board.Replace(board.Part(9) with {Open=false})).LoadW==1650,"door position is independent of supply");
        Check(Read(board with {Wires=board.Wires.Where(w=>!w.Has(new(9,"AC IN N"))).ToArray()}).LoadW==0,"incomplete supply");
        var linked=new BoardSession(site);
        Check(linked.ToggleCircuit(9,1) && Read(linked.Board).LoadW==1500 && !Read(linked.Board).Powered.Contains(16) &&
            !Read(linked.Board).Powered.Contains(17),"one breaker controls both office plates");
        Check(linked.RemoveCircuit(9,1) && linked.Board.Wires.Length==board.Wires.Length &&
            linked.Board.At(new(16,"OUTLET 1"))!=null && Read(linked.Board).LoadW==1500,"unassigned plates preserve plugs");
        Check(linked.InstallCircuit(9,1,15,1,"New") && linked.ToggleCircuit(9,1) &&
            Read(linked.Board).LoadW==1500,"reusing a slot does not reconnect old outlets");
        Check(linked.LinkOutlet(16,9,1) && Read(linked.Board).LoadW==1585,"explicit reassignment reconnects only that plate");
        var moved=board.Replace(board.Part(16) with {X=1.02f});
        Check(moved.Issue()==null && Read(moved).DeviceW[16]==85 && moved.Part(16).CircuitSlot==1,"moving a plugged plate preserves its circuit");
        var drag=new BoardSession(site){Width=630,Height=550};
        drag.Fit();
        var plate=board.Part(16);
        var edge=drag.Projected(new(plate.X+.028f,plate.Y,.014f));
        var drop=edge+new Vector2(12,0);
        drag.Down(edge,0);drag.Up(drop,false);
        Check(drag.Board.Part(16).X>plate.X+.03f && Read(drag.Board).DeviceW[16]==85,"zoomed-out edge drags plate instead of unplugging cord");
        var plug=drag.Projected(drag.Board.Pin(new(16,"OUTLET 1")));
        drag.Down(plug,0);
        Check(drag.Routing,"occupied socket still grabs its own plug");drag.Cancel();
        Check(board.PairIssue(new(14,"PLUG"),new(16,"OUTLET 2"))!=null &&
            board.PairIssue(new(11,"PLUG"),new(19,"OUTLET 1"))!=null,"reject mixed plug families");
        var ev=board.Replace(board.Part(14) with {On=true});
        Check(Read(ev).DeviceW[19]==5760 && Read(ev).LoadW==7410 && Read(ev).HouseTrips.Count==0,"240 V current uses both poles");
        var undersized=ev.Replace(ev.Part(9) with {Circuits=ev.Part(9).Circuits!.Select(c=>c.Slot==2?c with {Amps=20}:c).ToArray()});
        var evTrip=Read(undersized);
        Check(evTrip.HouseTrips.Contains(new(9,2)) && !evTrip.Powered.Contains(19) && evTrip.LoadW==1650,"240 V trip is local");

        var fault=board.Replace(board.Part(13) with {On=true});
        var preview=Read(fault);
        Check(preview.HouseTrips.SetEquals([new(9,3)]) && preview.State.HouseTrips==null &&
            preview.LoadW==150 && preview.DemandW==3150 && !preview.Powered.Contains(18) &&
            !preview.Powered.Contains(12) && preview.Powered.Contains(16) && preview.Powered.Contains(9),"static trip preview isolates only its branch");
        Check(Read(fault.Replace(fault.Part(6) with {On=false}),5).HouseTrips.Count==0,"no false trip with no bank");
        var secondPlate=fault with {
            Parts=[..fault.Parts,new BoardPart(20,HousePanel.Duplex,.875f,-.735f,true){PanelId=9,CircuitSlot=3},
                new BoardPart(21,"startech-pac101146",1.085f,-.712f,true)],
            Wires=[..fault.Wires.Where(w=>!w.Has(new(13,"PLUG"))),
                new(new(13,"PLUG"),new(21,"OUTLET 1"),default,[],2),
                new(new(21,"PLUG"),new(20,"OUTLET 1"),default,[],2)]};
        Check(secondPlate.Issue()==null,secondPlate.Issue()??"extension");
        var multiple=Read(secondPlate);
        Check(multiple.HouseTrips.SetEquals([new(9,3)]) && multiple.LoadW==150 && !multiple.Powered.Contains(20) &&
            !multiple.Powered.Contains(21),"aggregate across multiple plates and extensions");
        var clock=ApplianceSchedule.ClockAt(site.Sun,0);
        int minute=clock.Hour*60+clock.Minute;
        var scheduled=fault.Replace(fault.Part(13) with {Schedule=new([new((minute+1)%1440,(minute+2)%1440)])});
        Check(Read(scheduled).HouseTrips.Count==0 && Read(scheduled).LoadW==1650 &&
            Read(scheduled,180).State.HouseTrips?.Single()==new HouseTrip(9,3),"a short scheduled overlap latches a trip");
        var timed=Read(fault,60);
        Check(timed.State.HouseTrips?.Single()==new HouseTrip(9,3) && Math.Abs(timed.State.UsedWh-2.5)<1e-6,"timed trip latches and accounts delivered energy only");
        site.SetEquipment(board with {Energy=timed.State});
        var roundTrip=Project.Read(site.Snapshot());
        var restored=new BoardSession(roundTrip);
        Check(restored.Board.Part(18).PanelId==9 && restored.Board.Part(18).CircuitSlot==3 &&
            HousePanel.At(restored.Board.Part(9),3)?.Name=="Break room" && Read(restored.Board).LoadW==150,"trip and circuit survive save after demand falls");
        Check(restored.ToggleCircuit(9,3) && restored.Board.Energy!.HouseTrips==null &&
            HousePanel.At(restored.Board.Part(9),3)?.On==false && Read(restored.Board).LoadW==150,"reset to OFF");
        Check(restored.ToggleCircuit(9,3) && Read(restored.Board).LoadW==1650,"restore branch");
        restored.History(false);restored.History(false);
        Check(restored.Board.Energy!.HouseTrips?.Length==1 && Read(restored.Board).LoadW==150,"undo preserves trip");
        Check(restored.RemoveCircuit(9,3) && restored.Board.Energy!.HouseTrips==null,"remove clears latch");
        Check(roundTrip.Equipment!.Remove(9).Issue()==null && roundTrip.Equipment!.Remove(9).Energy!.HouseTrips==null,"remove panel clears latches");
        foreach(string example in new[]{"House practice","RV practice"})
        {
            var old=Studio.ReadExample(example);
            var service=old.Equipment!.Parts.Single(p=>PlugFit.Service(p.Spec));
            Check(service.Spec.Ports.Length==8 && !old.Snapshot().Contains("HouseTrips") &&
                old.Equipment.Issue()==null && !HousePanel.IsPanel(service),"fixed outlet model preserved");
        }
    }
}
