namespace SolarEditor;

// Keep the handset, power meters and cursor hint on the same snapshot.
readonly record struct AirReadout(BoardPart Device,EnergyReading? Meter)
{
    AirControl Settings=>AirControl.For(Device);
    RoomState Room=>Meter?.State.Room(Device)??RoomState.Initial(Device);
    public double TemperatureF=>Room.TemperatureF;
    public float Watts=>Meter?.DeviceW.GetValueOrDefault(Device.Id)??0;
    public static string Degrees(double f)=>$"{f:0.#}°F / {(f-32)*5/9:0.#}°C";
    public string Temperature=>$"{TemperatureF:0.00}°F / {(TemperatureF-32)*5/9:0.00}°C";
    public string Target=>Settings.Mode==AirMode.Fan?"Fan only":$"Target {Degrees(Settings.TargetF)}";
    public string Status=>!Device.On?"Off":Meter?.TimerOff.Contains(Device.Id)==true?"Scheduled off":
        Meter?.Powered.Contains(Device.Id)!=true?"No supply":
        Settings.Mode==AirMode.Fan?"Fan only":
        Room.Running?(Settings.Mode==AirMode.Heat?"Heating":"Cooling"):
        Math.Abs(TemperatureF-Settings.TargetF)<1?"At target":"Compressor idle";
    public string Ambient
    {
        get
        {
            var delta=Room.AmbientF-TemperatureF;
            string label=Room.Running || Math.Abs(delta)<.01?"Ambient":
                delta>0?"Warming toward":"Cooling toward";
            return $"{label} {Degrees(Room.AmbientF)}";
        }
    }
    public string Summary=>$"Room {Temperature}   ·   {Target}\n{Status}   ·   {Watts:N0} W   ·   Fan {Settings.FanName(Device)}";
}

// Coordinates are in metres on the face of the board. A solar feed references the
// free negative end of a string. No long conductor is drawn through the building.
sealed partial class BoardSession
{
    public PowerBoard Board {get;private set;}
    public readonly Project Site;
    public readonly List<(int Start,string Label)> Strings=[];
    public readonly Stack<PowerBoard> Undo=[],Redo=[];
    public View Camera=new();
    public int Selection,Wire=-1;
    public BoardPart? Selected=>Board.Parts.FirstOrDefault(p=>p.Id==Selection);
    public float Area=6,Limit;
    public float Width=900,Height=710;
    public string Message="";
    public static readonly float[] Gauges=[1.5f,2.5f,4,6,10,16,25,35,50,70,95,120,2.08f,3.31f,5.26f,8.37f,13.3f,21.2f,33.6f,53.5f,67.4f,85,107];
    public static readonly string[] Sizes=Gauges.Take(12).Select(g=>$"{g} mm²").Concat(
        new[]{"14","12","10","8","6","4","2","1/0","2/0","3/0","4/0"}.Select(v=>v+" AWG")).ToArray();

    public BoardSession(Project project,int roofId=0)
    {
        Site=project;
        var roof=project.Roofs.Find(r=>r.Id==roofId)??project.Roofs.FirstOrDefault();
        Board=project.Equipment??new PowerBoard(new(RoofId:roof?.Id??0),[],[]){Variations=true};
        var stats=StringStats.Calculate(project,new Dictionary<int,Power>());
        foreach(var s in stats.Strings)
            Strings.Add((s.OpenNegative,$"String {Strings.Count+1} · {s.PanelCount} panels · {s.Vmp:0.#} Vmp · #{s.OpenNegative}− / #{s.OpenPositive}+"));
        foreach(var u in stats.Unconnected)Strings.Add((u.Id,$"Panel #{u.Id} · {u.Module.Volts:0.#} Vmp"));
        Fit();
    }
    public string Feed(BoardPart p)=>p.StringStart==0?"Unassigned remote pair":
        Strings.FirstOrDefault(s=>s.Start==p.StringStart).Label??"String changed · reassign this pair";
    public void Fit(bool focus=false)
    {
        var item=focus?Selected:null;
        float w=item?.Spec.WidthMm*.001f??Board.Mount.Width;
        float h=item?.Spec.HeightMm*.001f??Board.Mount.Height;
        float aspect=Width/Height;
        float distance=Math.Max(.16f,Math.Max(w/aspect,h)*1.93f);
        if(item==null)
        {
            foreach(var p in Board.Parts)
            {
                var spec=p.Spec;
                float reach=Math.Max((Math.Abs(p.X)+spec.WidthMm*.0005f)/aspect,Math.Abs(p.Y)+spec.HeightMm*.0005f);
                if(HousePanel.IsPanel(p) && p.Open && !p.Interior)
                    reach=Math.Max(reach,Math.Abs(p.X-.416f)/aspect);
                distance=Math.Max(distance,spec.DepthMm*.001f+reach*3.65f);
            }
            foreach(var wire in Board.Wires)foreach(var v in Board.Path(wire))
                distance=Math.Max(distance,v.Z+Math.Max(Math.Abs(v.X)/aspect,Math.Abs(v.Y))*3.65f);
        }
        float x=item?.X??0;
        if(item is {Open:true,Model:"inv-eg4-12kpv" or "inv-eg4-18kpv"})
        {
            x-=w*.43f;
            distance=Math.Max(distance,1.92f*1.89f*w/aspect+item.Spec.DepthMm*.00065f);
        }
        if(item is {Open:true} && item.Spec.Style=="pv-box")
        {
            x-=w*.42f;
            distance=Math.Max(distance,1.95f*1.88f*w/aspect+.17f);
        }
        if(item is {Open:true,Model:"house-service"}){
            x-=.137f;distance=Math.Max(distance,1.92f*.78f/aspect+.17f);
        }
        if(item is {Open:true,Model:"rv-service"})distance*=1.23f;
        if(item is {Open:true,Interior:false,Model:HousePanel.Id}){
            x-=.113f;distance=Math.Max(distance,1.94f*.626f/aspect+.06f);
        }
        Camera=new(0,0,distance,x,item?.Y??0,item?.Spec.DepthMm*.001f??0);
    }
    public void Select(int id)
    {
        if(id!=Selection)HouseSlot=1;
        Selection=id;Wire=-1;Message="";
        if(id>0){
            var spec=Board.Part(id).Spec;
            Message=spec.Model+"   ·   "+(spec.Style switch {
                "dhm1b"=>"Click the handle to switch both poles.",
                HousePanel.Id=>"Click a space to edit its circuit. Click a handle to switch it.",
                "wall-outlet"=>"Drag a plug from an appliance. Drag the edge of the plate to move it.",
                "appliance" or "extension"=>"Drag the plug to an outlet. Double-click to show or hide the plug.",
                _=>"Double-click to open or close."});
        }
    }
    public void SelectWire(int i)
    {
        Selection=0;Wire=i;
        var w=Board.Wires[i];Area=w.Area;Limit=w.Limit;
        Message=$"{w.From.Name} to {w.To?.Name??"loose end"}  ·  {Project.PolylineLength(Board.Path(w)):0.000} m  ·  {Area:0.##} mm²";
    }
    public bool Commit(PowerBoard next)
    {
        if(next.Issue() is string reason){Message=reason;return false;}
        if(next==Board)return true;
        Undo.Push(Board);Redo.Clear();Board=next;Message="";return true;
    }
    public void History(bool forward)
    {
        Cancel();
        var from=forward?Redo:Undo;
        if(!from.TryPop(out var prior))return;
        (forward?Undo:Redo).Push(Board);
        Board=prior;Select(0);Message=forward?"Redone":"Undone";
    }
    public void Delete()
    {
        if(Wire>=0)Commit(Board with {Wires=Board.Wires.Where((w,i)=>i!=Wire).ToArray()});
        else if(Selected!=null)Commit(Board.Remove(Selection));
        Select(0);
    }
    public bool Add(DeviceSpec spec,int layout=0,int start=0,Vector2? target=null,int panelId=0,int circuitSlot=0)
    {
        var m=Board.Mount;
        var test=new BoardPart(Next(Board.Parts.Select(d=>d.Id)),spec.Id,0,0,
            spec.Style is "wireway" or "appliance" or "extension" or "dhm1b" or "pv-box" or "wall-outlet" or HousePanel.Id,
            false,layout,start){PanelId=panelId,CircuitSlot=circuitSlot};
        float x0=(-m.Width+spec.WidthMm*.001f)*.5f,y0=(m.Height-spec.HeightMm*.001f)*.5f;
        IEnumerable<Vector2> Spots()
        {
            if(target is Vector2 t){yield return t;yield break;}
            if(Board.Parts.Length==0)yield return new(0,0);
            if(panelId!=0)
            {
                var panel=Board.Part(panelId);
                for(int n=0;n<5;n++)
                    yield return new(panel.X+(panel.Spec.WidthMm+spec.WidthMm)*.0005f+.075f,panel.Y+.255f-.154f*n);
            }
            if(BatteryBays.Eligible(test))foreach(var enclosure in Board.Parts.Where(p=>p.Spec.Kind==DeviceKind.BatteryRack))
                for(int n=1;n<=BatteryBays.Count(enclosure);n++)
                    yield return new(enclosure.X,BatteryBays.At(test,enclosure,n).Y);
            if(spec.Style=="wireway")
            {
                // Prefer open space just below the selected practice inverter.
                var pivot=Board.Parts.FirstOrDefault(p=>p.Spec.Kind==DeviceKind.Inverter);
                if(pivot!=null)yield return new(pivot.X,pivot.Y-pivot.Spec.HeightMm*.0005f-.070f-spec.HeightMm*.0005f);
            }
            // Packing candidates are the board edges and the edges of existing enclosures.
            var xs=Board.Parts.Select(v=>v.X+(v.Spec.WidthMm+spec.WidthMm)*.0005f+.045f).Append(x0+.05f).Order().ToArray();
            foreach(var y in Board.Parts.Select(v=>v.Y-(v.Spec.HeightMm+spec.HeightMm)*.0005f-.055f).Append(y0-.05f).OrderDescending())
                foreach(var x in xs)yield return new(x,y);
            yield return new(x0,y0);
            if(spec.Style=="wireway")
                for(float y=y0-.025f;y>=-y0;y-=Math.Max(.025f,m.Height/100))
                    for(float x=x0+.025f;x<=-x0;x+=Math.Max(.025f,m.Width/100))
                        yield return new(x,y);
        }
        foreach(var spot in Spots())
        {
            var item=BatteryBays.Place(Board,test with {X=spot.X,Y=spot.Y});
            if(!item.Fits(m.Width,m.Height) || Board.Parts.Any(item.Overlaps))continue;
            if(!Commit(Board with {Parts=[..Board.Parts,item]}))return false;
            Select(item.Id);
            return true;
        }
        Message="No free spot for this size. Move another device or enlarge the board.";return false;
    }
    public bool ResizeCombiner(int count)
    {
        if(Selected is not BoardPart part || part.Spec.Style is not ("pv-box" or "combiner") || count is not (4 or 6))return false;
        string id="combiner-photo-"+count;
        if(part.Model==id)return true;
        var model=EquipmentCatalog.Find(id);
        var used=part.Spec.Ports.Where(port=>!model.Ports.Contains(port) && Board.At(new(part.Id,port))!=null).ToArray();
        if(used.Length>0)
        {
            Message="Move or unplug "+string.Join(", ",used)+" before reducing the input count.";
            return false;
        }
        if(!Commit(Board.Replace(part with {Model=id,On=part.Spec.Style=="combiner" || part.On})))return false;
        Select(part.Id);
        return true;
    }
    public void Practice()
    {
        if(Board.Parts.Length>0){Message="Use an empty board for the EG4 example.";return;}
        var parts=new BoardPart[]{
            new(1,"inv-eg4-6000xp",0,.23f,true),
            new(2,"eg4-lp4-48-v2",0,-.40f,true),
            new(3,"dihool-dhm1b-400-250",-.44f,-.22f,true),
            new(4,"combiner-photo-4",.667f,.367f,true,true),
            new(5,"string",.49f,.17f,true,StringStart:Strings.FirstOrDefault().Start),
            new(6,"pv-isolator",.741f,-.15f,true),
            new(7,"load",-.55f,.29f,true)};
        if(Commit(new PowerBoard(Board.Mount with {Width=1.85f,Height=1.35f},parts,[]){Variations=Board.Variations}))
        {
            Fit();Select(1);
            Message="EG4 practice · drag a terminal to another socket. All leads start disconnected.";
        }
    }
    public void ChangeWire()
    {
        if(Wire<0)return;
        var w=Board.Wires[Wire] with {Area=Area,Limit=Limit};
        if(Commit(WithWire(Board,Wire,w)))SelectWire(Wire);
        else {Area=Board.Wires[Wire].Area;Limit=Board.Wires[Wire].Limit;}
    }
    public void RouteVia(int id)
    {
        if(Wire<0)return;
        var w=Board.Wires[Wire];
        if(id!=0)
        {
            var (a,b)=Wireways.Ends(Board.Part(id));
            var start=w.Via.Length==0?Board.Pin(w.From):w.Via[^1].Point;
            var end=w.To is Jack to?Board.Pin(to):w.Tip.Point;
            if(Vector3.Distance(start,b)+Vector3.Distance(end,a)<Vector3.Distance(start,a)+Vector3.Distance(end,b))id=-id;
        }
        if(Commit(WithWire(Board,Wire,w with {Way=id,BeforeWay=id==0?-1:w.Via.Length})))SelectWire(Wire);
    }
    public void Straighten()
    {
        if(Wire<0)return;
        if(Commit(WithWire(Board,Wire,Board.Wires[Wire] with {Via=[]})))SelectWire(Wire);
    }
    static PowerBoard WithWire(PowerBoard b,int index,BoardWire wire)
    {
        var list=index<0?[..b.Wires,wire]:(BoardWire[])b.Wires.Clone();
        if(index>=0)list[index]=wire;
        return b with {Wires=list};
    }

    public PowerBoard Visible=>preview??Board;
    PowerBoard? preview;
    Matrix4x4 Matrix=>Camera.Matrix(Width/Height);
    public Vector2 Projected(Vector3 at)
    {
        var c=Vector4.Transform(new Vector4(at,1),Matrix);
        return c.W<=0?new(-5000,-5000):new((1+c.X/c.W)*Width/2,(1-c.Y/c.W)*Height/2);
    }
    Vector3 PointAt(Vector2 p,float z)
    {
        Matrix4x4.Invert(Matrix,out var inv);
        var h=Vector4.Transform(new Vector4(p.X*2/Width-1,1-p.Y*2/Height,.5f,1),inv);
        var ray=new Vector3(h.X,h.Y,h.Z)/h.W-Camera.Eye;
        return Camera.Eye+ray*((z-Camera.Eye.Z)/ray.Z);
    }
    public IEnumerable<(Jack Port,Vector2 Screen)> Pins()
    {
        foreach(var device in Visible.Parts)
        {
            if(HousePanel.IsPanel(device) && !device.Interior)continue;
            if(!device.Open && !PlugFit.Hinged(device.Spec) && device.Spec.Style is not ("pv-box" or "dhm1b" or "wall-outlet"))continue;
            foreach(string pin in device.Spec.Ports)
            {
                var tip=new Jack(device.Id,pin);
                if(device.Open || device.Spec.Style is "pv-box" or "dhm1b" or "wall-outlet" || pin.StartsWith("OUTLET ") && Visible.At(tip)!=null)
                    yield return(tip,Projected(device.Pin(pin)));
            }
        }
    }
    public Jack? Pick(Vector2 at)
    {
        float best=11;Jack? found=null;
        foreach(var (port,p) in Pins())
        {
            float d=Vector2.Distance(at,p);
            // Keep a plate draggable even when its whole width projects to
            // less than the normal 22 px plug target. Approaching with a cord
            // still gets the full snap radius.
            if(d<best && !Routing && port.Name.StartsWith("OUTLET "))
            {
                var part=Visible.Part(port.Device);
                if(HousePanel.IsOutlet(part))
                {
                    var pos=part.Pin(port.Name);
                    if(Vector3.Distance(pos,PointAt(at,pos.Z))>(part.Model==HousePanel.Large?.035f:.018f))continue;
                }
            }
            if(d<best){best=d;found=port;}
        }
        return found;
    }
    // A switch and socket may be only a few pixels apart at Fit all.
    // Respect the closest target while keeping the full socket drag radius.
    Control? Clickable(Vector2 at,Jack? pin)
    {
        var key=SwitchAt(at);
        if(key==null || pin==null)return key;
        var target=Visible.Pin(pin.Value);
        return Vector2.DistanceSquared(at,Projected(key.Value.At))<Vector2.DistanceSquared(at,Projected(target))?key:null;
    }
    // Intersect the view ray with the whole enclosure. A projection onto
    // the front plane alone loses the visible sides as soon as we orbit.
    public int CaseAt(Vector2 at)
    {
        if(!Matrix4x4.Invert(Matrix,out var inverse))return 0;
        var h=Vector4.Transform(new Vector4(at.X*2/Width-1,1-at.Y*2/Height,.5f,1),inverse);
        var eye=Camera.Eye;
        var direction=Vector3.Normalize(new Vector3(h.X,h.Y,h.Z)/h.W-eye);
        int id=0,frame=0;
        float best=float.PositiveInfinity;
        foreach(var d in Visible.Parts)
        {
            var spec=d.Spec;
            if(HousePanel.IsPanel(d) && d.Open && !d.Interior)
            {
                var door=HousePanel.DoorHit(d,eye,direction);
                if(door<best){best=door;id=d.Id;}
            }
            float near=0,far=best;
            bool Slice(float delta,float rate,float extent)
            {
                if(Math.Abs(rate)<1e-7f)return Math.Abs(delta)<=extent;
                float a=(-extent-delta)/rate,b=(extent-delta)/rate;
                near=Math.Max(near,Math.Min(a,b));far=Math.Min(far,Math.Max(a,b));
                return near<=far;
            }
            if(!Slice(eye.X-d.X,direction.X,spec.WidthMm*.0005f) ||
               !Slice(eye.Y-d.Y,direction.Y,spec.HeightMm*.0005f) ||
               !Slice(eye.Z-spec.DepthMm*.0005f,direction.Z,spec.DepthMm*.0005f))continue;
            if(spec.Kind==DeviceKind.BatteryRack){frame=d.Id;continue;}
            best=near;id=d.Id;
        }
        return id!=0?id:frame;
    }
    public string? HoverLabel(Vector2 at)
    {
        if(at.X<0 || at.Y<0 || at.X>=Width || at.Y>=Height || Active && !Routing)return null;
        var socket=Pick(at);
        var control=Active?null:Clickable(at,socket);
        if(control==null && socket is Jack pin)
        {
            var part=Visible.Part(pin.Device);
            if(HousePanel.IsOutlet(part))return PlugFit.Label(part,pin.Name)+"\n"+OutletHint(part);
            if(pin.Name.StartsWith("OUTLET ") && !Active && Visible.At(pin)==null)
                return PlugFit.Label(part,pin.Name)+"  ·  Drag a plug here from an appliance";
            return part.Spec.Kind==DeviceKind.Breaker || part.Model is "load" or "ac-load"
                ? $"#{pin.Device}  {part.HoverName()}  ·  {pin.Name}" : $"#{pin.Device}  {PlugFit.Label(part,pin.Name)}";
        }
        if(Active)return null;
        if(control is Control c)
        {
            var d=Visible.Part(c.Device);
            if(HousePanel.IsPanel(d))return c.Name;
            if(c.Air is AirAction change)
            {
                var settings=AirControl.For(d);
                string value=change switch {
                    AirAction.Mode=>settings.Mode.ToString(),
                    AirAction.Fan=>settings.FanName(d),
                    _ when settings.Mode==AirMode.Fan=>"Select Cool to adjust",
                    _ when change==AirAction.Colder && settings.TargetF<=AirControl.Minimum(d)=>$"{settings.TargetF} °F minimum",
                    _ when change==AirAction.Warmer && settings.TargetF>=AirControl.Maximum=>$"{settings.TargetF} °F maximum",
                    _=>$"{settings.TargetF} °F"};
                return $"{c.Name}  ·  {value}\n{new AirReadout(d,Meter).Summary}";
            }
            if(d.Spec.Style=="dhm1b" && d.OffMask==1 && c.Bit==-1)return "Battery breaker · Tripped · Click to reset";
            if(d.Model=="vornado-vh2" && c.Bit==0)return ((d.OffMask&1)==0?"High · 1,500 W":"Low · 750 W")+" · Click to switch";
            if(AirControl.Supports(d))return $"{c.Name}  ·  Click to switch\n{new AirReadout(d,Meter).Summary}";
            bool on=c.Bit<0?d.On:(d.OffMask&(1<<c.Bit))==0;
            return c.Bit< -1?c.Name:$"{c.Name}  ·  {(on?"On":"Off")}  ·  Click to switch";
        }
        int id=CaseAt(at);
        if(id==0)return null;
        var device=Visible.Part(id);
        if(HousePanel.IsOutlet(device))return OutletHint(device);
        if(HousePanel.IsPanel(device))return $"#{id}  {device.HoverName()}  ·  "+(device.On?"Main on":"Main off");
        if(AirControl.Supports(device))return $"{device.HoverName()}\n{new AirReadout(device,Meter).Summary}";
        if(device.Spec.Kind==DeviceKind.Appliance)return $"{device.HoverName()}  ·  {Meter?.DeviceW.GetValueOrDefault(device.Id)??0:0} W";
        return device.Spec.Kind==DeviceKind.Breaker || device.Model is "load" or "ac-load" || PlugFit.Hinged(device.Spec) || device.Spec.Style is "portable-box" or "pv-box"
            ? $"#{id}  {device.HoverName()}" : null;
    }
    (int Wire,int Bend,int Span,Vector3 World) CableAt(Vector2 at)
    {
        float best=9;
        (int,int,int,Vector3) result=(-1,-1,-1,default);
        for(int i=0;i<Board.Wires.Length;i++)
        {
            var w=Board.Wires[i];
            var trace=Board.Trace(w);var path=trace.Points;
            if(w.To==null && Vector2.Distance(at,Projected(path[^1]))<11)return (i,-2,0,path[^1]);
            for(int b=0;b<w.Via.Length;b++)
                if(Vector2.Distance(at,Projected(path[trace.Grips[b]]))<8)return (i,b,0,path[trace.Grips[b]]);
            for(int j=1;j<path.Count;j++)
            {
                if(j>trace.DuctStart && j<=trace.DuctEnd && !Board.Part(Math.Abs(w.Way)).Open)continue;
                if(j<=trace.First && !Board.Part(w.From.Device).Open)continue;
                if(j>trace.Last && w.To is Jack end && !Board.Part(end.Device).Open)continue;
                var a=Projected(path[j-1]);var v=Projected(path[j])-a;
                float t=Math.Clamp(Vector2.Dot(at-a,v)/Math.Max(.0001f,v.LengthSquared()),0,1);
                float dist=Vector2.Distance(at,a+t*v);
                if(dist>=best)continue;
                best=dist;
                int slot=trace.Grips.Count(g=>g<j);
                result=(i,w.Way!=0 && j>trace.DuctEnd?-3:-1,slot,Vector3.Lerp(path[j-1],path[j],t));
            }
        }
        return result;
    }

    enum ActionKind { Idle, Pan, Move, Orbit, Zoom, Connect, Bend }
    ActionKind action;
    Vector2 start,last;
    Vector3 offset;
    int item,index,knot;
    BoardWire? draft;
    float depth;
    bool moved,allowed;
    Control? pressed;
    public bool Active=>action!=ActionKind.Idle;
    public bool Changing=>action is ActionKind.Move or ActionKind.Connect or ActionKind.Bend;
    public bool Routing=>action is ActionKind.Connect or ActionKind.Bend;
    public void Cancel(){action=ActionKind.Idle;preview=null;draft=null;allowed=moved=false;Lifting=0;pressed=null;}
    public void Down(Vector2 at,int button)
    {
        Cancel();start=last=at;Switched=false;Lifting=0;
        if(button==2){action=ActionKind.Orbit;return;}
        if(button==1){action=ActionKind.Zoom;return;}
        var socket=Pick(at);
        pressed=Clickable(at,socket);
        if(pressed==null && socket is Jack j)
        {
            index=Array.FindIndex(Board.Wires,c=>c.Has(j));
            // Empty receptacles accept a plug but never create a second cord.
            if(index<0 && j.Name.StartsWith("OUTLET "))
            {
                Select(j.Device);Message="Drag the plug from an appliance to this outlet.";
                return;
            }
            float cut=Limit;
            if(cut==0 && j.Name=="PLUG" && Board.Part(j.Device).Model is SplitAir.Id or "vornado-vh2")
                cut=1.8288f; // VH2 factory cord and Zone Air optional cord kit, 6 ft.
            draft=index<0?new(j,null,Bend.At(Board.Pin(j)),[],j.Name.StartsWith("BMS")?3:Area,cut):Board.Wires[index];
            // Keep the appliance end fixed even if a saved cord is oriented socket-first.
            if(draft.To?.Name=="PLUG" || draft.From.Name!="PLUG" && draft.From==j && draft.To!=null)
                draft=draft.Reverse();
            depth=Math.Min(MaxDepth,Board.Pin(j).Z+.05f);
            action=ActionKind.Connect;
            return;
        }
        var under=pressed?.Device??CaseAt(at);
        bool grab=pressed!=null || under!=0 && HousePanel.IsOutlet(Board.Part(under));
        var hit=grab?default:CableAt(at);index=grab?-1:hit.Wire;
        if(index>=0)
        {
            draft=Board.Wires[index];depth=Math.Min(MaxDepth,hit.World.Z);
            if(hit.Bend==-2){action=ActionKind.Connect;return;}
            knot=hit.Bend;
            if(knot<0)
            {
                var list=draft.Via.ToList();knot=hit.Span;
                list.Insert(knot,Bend.At(hit.World));
                int split=draft.Way==0?-1:draft.Split+(hit.Bend==-3?0:1);
                draft=draft with {Via=list.ToArray(),BeforeWay=split};
            }
            action=ActionKind.Bend;return;
        }
        item=under;action=item==0?ActionKind.Pan:ActionKind.Move;
        if(item!=0)
        {
            var part=Board.Part(item);depth=part.Spec.DepthMm*.001f;
            offset=PointAt(at,depth)-new Vector3(part.X,part.Y,0);
        }
    }
    float MaxDepth=>Math.Clamp(Camera.Eye.Z-.04f,.015f,2f);
    public void Zoom(Vector2 at,float steps)
    {
        if(Changing)
        {
            if(action!=ActionKind.Move){depth=Math.Clamp(depth+steps*.025f,.015f,MaxDepth);Move(at,false);}
            return;
        }
        Vector3 anchor=PointAt(at,Camera.Z);
        float distance=Math.Clamp(Camera.Distance*MathF.Pow(1.16f,-steps),.1f,120);
        var t=Vector3.Lerp(Camera.Target,anchor,1-distance/Camera.Distance);
        Camera=Camera with {X=t.X,Y=t.Y,Z=t.Z,Distance=distance};
    }
    public void Move(Vector2 at,bool snap)
    {
        if(!Active)return;
        if(!moved && Vector2.Distance(at,start)<4)return;
        moved=true;var delta=at-last;last=at;
        switch(action)
        {
            case ActionKind.Orbit:
                Camera=Cad.Orbit(Camera,delta,1);
                Camera=Camera with {Azimuth=Math.Clamp(Camera.Azimuth,-75,75),Elevation=Math.Clamp(Camera.Elevation,-70,70)};
                return;
            case ActionKind.Pan:Camera=Cad.Pan(Camera,delta,Height,1);return;
            case ActionKind.Zoom:Zoom(start,-delta.Y/50);return;
        }
        var p=PointAt(at,depth);
        allowed=false;
        if(action==ActionKind.Move)
        {
            p-=offset;
            if(snap){p.X=MathF.Round(p.X*40)/40;p.Y=MathF.Round(p.Y*40)/40;}
            preview=Board.Replace(BatteryBays.Place(Board,Board.Part(item) with {X=p.X,Y=p.Y}));
            Message=$"Move · {p.X:0.000}, {p.Y:0.000} m   ·   Shift snaps to 25 mm";
        }
        else if(draft!=null)
        {
            var w=draft;
            if(action==ActionKind.Bend)
            {
                // Lay an existing jacket into an open channel in one drag.
                var duct=Board.Parts.FirstOrDefault(q=>q.Open && q.Spec.Style=="wireway" && q.Id!=Math.Abs(w.Way) &&
                    Math.Abs(q.X-p.X)<q.Spec.WidthMm*.0005f && Math.Abs(q.Y-p.Y)<q.Spec.HeightMm*.0005f);
                if(duct!=null)
                {
                    var (a,b)=Wireways.Ends(duct);
                    var from=knot==0?Board.Pin(w.From):w.Via[knot-1].Point;
                    var end=knot+1<w.Via.Length?w.Via[knot+1].Point:w.To is Jack to?Board.Pin(to):w.Tip.Point;
                    int sign=Vector3.Distance(from,a)+Vector3.Distance(end,b)<=Vector3.Distance(from,b)+Vector3.Distance(end,a)?1:-1;
                    w=w with {Way=sign*duct.Id,BeforeWay=knot,Via=w.Via.Where((_,i)=>i!=knot).ToArray()};
                }
                else
                {
                    var via=(Bend[])w.Via.Clone();via[knot]=Bend.At(p);w=w with {Via=via};
                }
            }
            else
            {
                Lifting=0;
                var dest=OpenOutlet(at)??Pick(at);
                w=w with {To=dest,Tip=Bend.At(p)};
                if(w.Limit>0 && Project.PolylineLength(Board.Path(w))>w.Limit+.0001f)
                {
                    // Keep the running end in reach even if the pointer moves
                    // beyond the cut length. Never drop onto a distant socket.
                    var root=w.Via.Length==0?Board.Pin(w.From):w.Via[^1].Point;
                    var loose=w with {To=null};
                    float near=0,far=1;
                    for(int i=0;i<12;i++)
                    {
                        float f=(near+far)*.5f;
                        var test=loose with {Tip=Bend.At(Vector3.Lerp(root,p,f))};
                        if(Project.PolylineLength(Board.Path(test))>w.Limit)far=f;
                        else near=f;
                    }
                    preview=WithWire(Board,index,loose with {Tip=Bend.At(Vector3.Lerp(root,p,near))});
                    Message="Full reach · use a longer lead or move the device closer.";
                    return;
                }
            }
            preview=WithWire(Lifting==0?Board:Board.Replace(Board.Part(Lifting) with {Open=true}),index,w);
            string origin=PlugFit.Label(Board.Part(w.From.Device),w.From.Name);
            string target=w.To is Jack stop?PlugFit.Label(Board.Part(stop.Device),stop.Name):"free end";
            Message=$"{origin} → {target}  ·  {Project.PolylineLength(preview.Path(w)):0.000} m  ·  Wheel adjusts depth";
        }
        if((preview?.Issue() ?? (action==ActionKind.Connect ? preview?.PvPairIssue() : null)) is string error){Message=error;preview=null;return;}
        allowed=true;
    }
    public void Up(Vector2 at,bool snap)
    {
        if(!Active)return;
        Move(at,snap);
        if(moved)
        {
            if(Changing && allowed && preview!=null && Commit(preview))
            {
                if(action==ActionKind.Move)Select(item);
                else SelectWire(index<0?Board.Wires.Length-1:index);
            }
        }
        else if(action==ActionKind.Orbit)
        {
            int which=Pick(at) is Jack j?Array.FindIndex(Board.Wires,c=>c.Has(j)):CableAt(at).Wire;
            if(which>=0){SelectWire(which);Delete();Message="Cable removed. Undo restores it.";}
        }
        else if(action==ActionKind.Move && pressed is Control key)Press(key);
        else if(action==ActionKind.Move)Select(item);
        else if(action==ActionKind.Pan)Select(0);
        else if(Changing && index>=0)SelectWire(index);
        else if(action==ActionKind.Connect)Message="Drag from a terminal to another terminal or leave the plug loose.";
        Cancel();
    }
}
