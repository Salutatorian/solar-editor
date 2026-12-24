using System.Numerics;
using SolarEditor;

static class PowerInteractionTests
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception("Power interaction · "+reason);
    }
    static BoardSession Session(params BoardPart[] parts)
    {
        var p=new Project {Roofs=[Roof.Create(1,RoofStyle.Flat)]};
        p.SetEquipment(new(new(),parts,[]));
        var s=new BoardSession(p){Width=1400,Height=900};
        s.Fit();
        return s;
    }
    static PowerBoard Reopen(BoardSession s)
    {
        s.Site.SetEquipment(s.Board);
        var project=Project.Read(s.Site.Snapshot());
        Check(project.Version==2 && project.Equipment?.Issue()==null && project.Equipment!=null,"saved board is valid");
        return new BoardSession(project).Board;
    }
    static Vector2 Pin(BoardSession s,int id,string name)=>s.Projected(s.Board.Pin(new(id,name)));
    static void Drag(BoardSession s,Vector2 from,Vector2 to)
    {
        s.Down(from,0);s.Move(to,false);s.Up(to,false);
    }

    public static void Run()
    {
        PowerHardware();
        ServicePlugs();
        RackAndHistory();
        OutletCovers();
        DataAndPower();
        Controls();
    }
    static void PowerHardware()
    {
        foreach(string model in new[]{"house-service","rv-service","daier-pop-4-20a-meter","distribution-4-meter","startech-pac101146"})
        {
            var s=Session(new(1,model,-.32f,0,true),new(2,"mac-mini-m4",.28f,0,true,true));
            var pos=Pin(s,1,"OUTLET 1");var from=Pin(s,2,"PLUG");
            Drag(s,pos,pos+new Vector2(140,200));
            Drag(s,pos,from);
            Check(s.Board.Wires.Length==0 && s.Undo.Count==0,model+" sockets never spawn cords");
            Drag(s,from,pos);
            Check(s.Board.Wires.Single().From==new Jack(2,"PLUG") && s.Board.Wires.Single().To==new Jack(1,"OUTLET 1"),"appliance to "+model);
            Drag(s,from,from+new Vector2(74,194));
            Check(s.Board.Wires.Single().From==new Jack(2,"PLUG") && s.Board.Wires.Single().To==null,"only appliance keeps loose plug");
            if(model is "distribution-4-meter" or "startech-pac101146")continue;
            var part=s.Board.Part(1);
            var holes=CableEntry.For(part.Spec);
            Check(holes.Length==(model.StartsWith("daier")?3:4) && holes.Select(h=>h.Center).Distinct().Count()==1 &&
                holes.All(h=>h.Side==-1),"one bottom gland "+model);
            foreach(var h in holes)
            {
                var cable=new BoardWire(new(1,part.Spec.Ports[h.Port]),null,new(-.21f,-.62f,.03f),[],6);
                var trace=s.Board.Trace(cable);
                Check(trace.Error==null && trace.Points.Contains(part.Center+h.Lane) &&
                    holes.Where(v=>v!=h).All(v=>Vector3.Distance(h.Lane,v.Lane)>2*cable.Radius),model+" gland clear lanes");
            }
        }
        static void Click(BoardSession board,int bit)
        {
            var key=BoardSession.Controls(board.Board.Part(1)).Single(c=>c.Bit==bit);
            var at=board.Projected(key.At);
            board.Down(at,0);board.Up(at,false);
            Check(board.Switched,"physical control "+key.Name);
        }
        foreach(var breaker in Dihool.All)
        {
            var s=Session(new BoardPart(1,breaker.Id,0,0,false,true));
            s.Select(1);s.Fit(true);
            Click(s,-6);
            Check(Reopen(s).Part(1) is {On:false,OffMask:1},"trip and save "+breaker.Id);
            Click(s,-1);
            Check(!s.Board.Part(1).On && s.Board.Part(1).OffMask==0,"first click only resets");
            Click(s,-1);
            Check(s.Board.Part(1).On,"second closes both poles");
        }
        var pv=Session(new(1,"combiner-photo-6",0,0,false,true),new(2,"string",-.38f,-.35f,true));
        pv.Select(1);pv.Fit(true);Click(pv,-7);Check(pv.Board.Part(1).Open,"combiner latch opens");
        Click(pv,-1);Check(!pv.Board.Part(1).On,"combiner switch");Click(pv,-7);
        Check(!pv.Board.Part(1).Open && !BoardSession.Controls(pv.Board.Part(1)).Any(c=>c.Bit==-1),"door hides main");
        var lead=new BoardWire(new(2,"PV+"),new(1,"PV6+"),default,[],6);
        Check(pv.Commit(pv.Board with {Wires=[lead]}) && !pv.ResizeCombiner(4) && pv.Board.Wires[0]==lead,"occupied pair blocks reduction");
        var keep=lead with {To=new(1,"PV2+")};
        Check(pv.Commit(pv.Board with {Wires=[keep]}) && pv.ResizeCombiner(4) && pv.Board.Part(1).Spec.WidthMm<340 &&
             !pv.Board.Part(1).On && Reopen(pv).Wires.Single().To==keep.To,"resize preserves leads, state and case");
        pv.History(false);Check(pv.Board.Part(1).Model=="combiner-photo-6","undo resize");
        pv.History(true);Check(pv.Board.Part(1).Model=="combiner-photo-4","redo resize");
        var coupled=Session(new(1,"combiner-photo-6",0,0,true,true),new(2,"string",-.38f,-.35f,true),
            new(3,"midnite-mnepv15",-.24f,-.35f,true,true));
        var jumper=new BoardWire(new(2,"PV+"),new(3,"DC IN +"),default,[],6);
        var pass=new BoardWire(new(3,"DC OUT +"),new(1,"PV1+"),default,[],6);
        Check(coupled.Commit(coupled.Board with {Wires=[jumper,pass]}),"one-pole path");
        Drag(coupled,Pin(coupled,2,"PV-"),Pin(coupled,1,"PV2-"));
        Check(coupled.Board.Wires.Length==2 && coupled.Message.Contains("same PV input"),"no mismatched single-pole pairs");
        Drag(coupled,Pin(coupled,2,"PV-"),Pin(coupled,1,"PV1-"));
        Check(coupled.Board.Wires.Length==3,"matching return through single-pole pair");
    }
    static void ServicePlugs()
    {
        foreach(var model in new[]{"house-service","rv-service"})
        {
            float previous=0;
            foreach((int number,string device) in new[]{(1,"mac-mini-m4"),(2,"airking-9212"),(3,"rv-120"),(4,"ev-240")})
            {
                var scene=Session(new(1,model,-.32f,0),new(2,device,.38f,0,true,true));
                var plug=Pin(scene,2,"PLUG");
                foreach(int wrong in Enumerable.Range(1,4).Where(n=>n!=number && (n>=3 || number>=3))){
                    Drag(scene,plug,Pin(scene,1,"OUTLET "+wrong));
                    Check(!scene.Board.Part(1).Open && scene.Board.Wires.Length==0,"wrong plug must not open or connect");
                }
                Drag(scene,plug,Pin(scene,1,"OUTLET "+number));
                var board=Reopen(scene);
                var wire=board.Wires.Single();
                Check(board.Part(1).Open && wire.To?.Name=="OUTLET "+number,"service cover and connection");
                float r=board.Jacket(wire);
                Check(r==board.Jacket(wire.Reverse()) && (number<3 || r>previous),"cord gauge and orientation");
                previous=r;
                var mesh=new Scene();mesh.BoardGeometry(board);
                Check(mesh.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())),"inserted plug geometry");
            }
        }
    }
    static void RackAndHistory()
    {
        var s=Session();
        Check(s.Add(EquipmentCatalog.Find("bay-3"),target:Vector2.Zero),"add rack");
        var rack=s.Board.Part(1);
        Check(s.AddToRack(rack,1,"eg4-ll-48") && !s.AddToRack(rack,1,"eg4-ll-48") &&
            !s.AddToRack(rack,4,"eg4-ll-48") && !s.AddToRack(rack,2,"inv-eg4-6000xp"),"rack slot validation");
        Check(s.Add(EquipmentCatalog.Find("eg4-ll-48")) && s.Board.Part(3) is {Rack:1,Slot:2},"auto-fill first empty bay");
        var pack=s.Board.Part(2);
        Vector3 front=new(pack.X,pack.Y+.035f,pack.Spec.DepthMm*.001f);
        Vector2 from=s.Projected(front);
        Drag(s,from,s.Projected(front-Vector3.UnitY*.175f));
        Check(s.Board.Part(2)==pack && s.Board.Part(3).Slot==2,"occupied bay stays occupied");
        Drag(s,from,s.Projected(front-Vector3.UnitY*.35f));
        Check(s.Board.Part(2)==BatteryBays.At(pack,rack,3),"drag into third bay");
        s.History(false);
        Check(s.Board.Part(2)==pack,"undo bay move");
        s.History(true);
        Vector3 edge=new(.272f,0,.49f);
        Drag(s,s.Projected(edge),s.Projected(edge+Vector3.UnitX*.4f));
        var moved=s.Board.Part(1);
        Check(Math.Abs(moved.X-.4f)<.001f && s.Board.Part(2)==BatteryBays.At(pack,moved,3) &&
            s.Board.Part(3)==BatteryBays.At(s.Board.Part(3),moved,2),"moving the frame carries both packs");
        s.Toggle(2,-1);s.Toggle(3,0);
        s.Advance(new(60,new(){[2]=1512,[3]=1967},38,24));
        var restored=Reopen(s);
        Check(restored.Parts.SequenceEqual(s.Board.Parts) && restored.Part(2).On && restored.Part(3).OffMask==1 &&
            restored.Energy?.StoredWh[2]==1512 && restored.Energy.Seconds==60,"bay, switches and charge survive reopen");
        s.Select(1);s.Delete();
        Check(s.Board.Parts.Length==2 && s.Board.Parts.All(d=>d.Rack==0 && d.Slot==0 && d.X==moved.X),"frame deletion releases modules in place");
        s.History(false);
        Check(s.Board.Part(2).Rack==1 && s.Board.Part(3).Slot==2,"undo frame removal");
        s.Select(2);s.Delete();
        Check(s.Board.Energy!.StoredWh.Count==1 && s.Board.Energy.StoredWh[3]==1967,"remove only the deleted module's stored charge");
        s.History(false);
        Check(s.Board.Part(2).Slot==3 && s.Board.Energy!.StoredWh[2]==1512,"undo module removal restores charge");
        Check(s.Redo.Count==1,"undo leaves a redo available");
        s.Advance(new(65,new(){[2]=1511,[3]=1966}));
        Check(s.Redo.Count==0 && s.Board.Energy!.Seconds==65,"advancing after undo starts a new timeline");
    }
    static void OutletCovers()
    {
        for(int n=1;n<=4;n++)
        {
            var s=Session(new(1,"distribution-4-meter",-.25f,0),new(2,"airking-9212",.25f,0,true));
            var name="OUTLET "+n;
            var start=Pin(s,2,"PLUG");var cap=Pin(s,1,name);
            Check(s.Pick(cap)==null,"closed cap hides terminal");
            s.Down(start,0);s.Move(cap,false);
            Check(s.Visible.Part(1).Open && !s.Board.Part(1).Open && s.Lifting==1,"preview opens lid without modifying board");
            s.Advance(new(90,[]));s.Cancel();
            Check(s.Lifting==0 && !s.Visible.Part(1).Open && s.Board.Energy==null && s.Board.Wires.Length==0 && s.Undo.Count==0,"cancel plug preview and suspend clock");
            Drag(s,start,cap);
            Check(s.Lifting==0 && s.Board.Part(1).Open && s.Board.At(new(1,name))?.Has(new(2,"PLUG"))==true,"drag to closed cap "+n);
            Check(Reopen(s).At(new(1,name))?.Has(new(2,"PLUG"))==true,"saved plug "+n);
            s.Down(cap,2);s.Up(cap,false);
            Check(s.Board.Wires.Length==0,"right-click unplugs");
            s.History(false);
            Check(s.Board.Wires.Length==1 && s.Board.Part(1).Open,"undo disconnect");
            s.History(false);
            Check(!s.Board.Part(1).Open && s.Board.Wires.Length==0,"undo plug and cover as a single action");
            s.Zoom(new(700,450),-12);
            Drag(s,Pin(s,2,"PLUG"),Pin(s,1,name));
            Check(s.Board.At(new(1,name))?.Has(new(2,"PLUG"))==true,"nearest cap at overview zoom "+n);
        }

        var occupied=Session(new(1,"distribution-4-meter",0,0),new(2,"airking-9212",.5f,0,true),
            new(3,"airking-9212",-.5f,0,true));
        var outlet=Pin(occupied,1,"OUTLET 2");
        Drag(occupied,Pin(occupied,2,"PLUG"),outlet);
        Check(occupied.Commit(occupied.Board.Replace(occupied.Board.Part(1) with {Open=false})),"close occupied box");
        var before=occupied.Board;
        Drag(occupied,Pin(occupied,3,"PLUG"),outlet);
        Check(occupied.Board==before && occupied.Board.At(new(1,"OUTLET 2"))?.Has(new(2,"PLUG"))==true,
            "second plug cannot displace the first or take a nearby socket");
        occupied.Select(1);occupied.Fit(true);
        outlet=Pin(occupied,1,"OUTLET 2");
        Check(occupied.Pick(outlet)==new Jack(1,"OUTLET 2") && occupied.Pick(Pin(occupied,1,"OUTLET 1"))==null &&
            occupied.Pick(Pin(occupied,1,"AC IN L"))==null,"only occupied outlets stay exposed on a closed box");
        occupied.Down(outlet,2);occupied.Up(outlet,false);
        Check(occupied.Board.Wires.Length==0 && occupied.Pick(outlet)==null,"close-up removal closes the freed socket");
    }
    static void DataAndPower()
    {
        var s=Session(new(1,"inv-eg4-6000xp",-.46f,0,true),new(2,"eg4-ll-48",.26f,.2f,true),new(3,"eg4-ll-48",.26f,-.2f,true));
        void Attempt(int a,string from,int b,string to,bool valid)
        {
            var before=s.Board;
            Check((s.Board.PairIssue(new(a,from),new(b,to))==null)==valid,from+" / "+to+" compatibility");
            Drag(s,Pin(s,a,from),Pin(s,b,to));
            Check(valid?s.Board.At(new(a,from))?.Has(new(b,to))==true:before==s.Board,from+" / "+to+" drag");
        }
        Attempt(1,"BMS",2,"BMS OUT",false);
        Attempt(1,"BMS",2,"BAT+",false);
        Attempt(2,"BMS IN",3,"BMS IN",false);
        Attempt(2,"BMS OUT",3,"BMS OUT",false);
        Attempt(1,"PV1+",2,"BAT+",false);
        Attempt(1,"BAT+",2,"BAT-",false);
        Attempt(1,"BMS",2,"BMS IN",true);
        Attempt(2,"BMS OUT",3,"BMS IN",true);
        Check(Reopen(s).Wires.Length==2,"save data chain");
        s.Select(2);s.Delete();
        Check(s.Board.Wires.Length==0,"deleting middle pack removes both data links");
        s.History(false);
        Check(s.Board.Wires.Length==2,"undo restores data chain");
    }
    static void Controls()
    {
        foreach(string model in new[]{"inv-eg4-6000xp","inv-eg4-12kpv","inv-eg4-18kpv","eg4-ll-48","distribution-4-meter","house-service","rv-service","ev-240","rv-120","airking-9212","midnite-mnedc175","schneider-a9n61651"})
        foreach(bool opened in new[]{false,true})
        {
            var device=new BoardPart(1,model,0,0,opened);
            var s=Session(device);
            var controls=BoardSession.Controls(device).ToArray();
            if(!opened && BoardSession.IsHybrid(device))
                Check(controls.All(c=>c.Bit<0 || c.Bit==2),"closed inverter hides internal breakers");
            if(!opened && device.Spec.Style=="metered-box")Check(controls.Length==0,"closed box hides switches");
            foreach(var key in controls)
            {
                var point=s.Projected(key.At);
                s.Down(point,0);s.Up(point,false);
                Check(s.Switched,model+" "+key.Name+" responds at normal fit");
                if(key.Bit< -1)
                {
                    Check(s.Board.Part(1)==device && s.Undo.Count==0,"display key leaves power controls untouched");
                    continue;
                }
                var expected=key.Bit<0?device with {On=true}:device with {OffMask=1<<key.Bit};
                Check(s.Board.Part(1)==expected,model+" "+key.Name+" toggles only the chosen switch");
                s.History(false);
                Check(s.Board.Part(1)==device,"undo "+key.Name);
            }
        }
        var session=Session(new BoardPart(1,"inv-eg4-6000xp",0,0,true));
        var start=session.Projected(BoardSession.Controls(session.Board.Part(1)).Single(c=>c.Bit==1).At);
        Drag(session,start,start+new Vector2(85,0));
        Check(session.Board.Part(1).X>0 && session.Board.Part(1).OffMask==0 && !session.Switched,
            "dragging from breaker moves enclosure without changing power");
        var l2=Pin(session,1,"LOAD L2");
        session.Down(l2,0);
        Check(session.Routing,"terminal beside switch remains usable");
        session.Cancel();
    }
}
