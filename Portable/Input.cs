using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;

namespace SolarEditor;

internal sealed partial class PortableWindow
{
    static double Distance(Point delta)=>Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y);
    float Aspect=>(float)(viewport.Bounds.Width/Math.Max(1,viewport.Bounds.Height));
    Point last,down;
    enum Gesture { None, PendingClick, Pan, Orbit, Zoom, Move, Wire }
    Gesture gesture;
    IPointer? pointer;
    Vector3 zoomAnchor;
    KeyModifiers pressKeys;
    const double DragThreshold=4;
    const string CadHint="Left drag on empty space to pan   ·   Right drag to orbit   ·   Wheel or middle drag to zoom";
    Unit? drag;
    Vector2 grab;
    bool flying;
    readonly HashSet<Key> held=[];
    readonly Stopwatch flightClock=Stopwatch.StartNew();
    readonly DispatcherTimer flyTimer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    record Lead(Unit Panel,bool Plus,Vector3 Root,Vector3 Point);
    Lead? pulled;
    CableGrip? grip;
    Cable? disconnect;
    // The camera changes much more often than the roof and panel geometry.
    Face[]? decks;
    (Unit,Face)[]? fronts;
    Lead[]? freeLeads;
    View? projectedView;
    float projectedAspect;
    Matrix4x4 projection;
    Point? Screen(Vector3 world,View? camera=null)
    {
        camera??=project.Camera;
        var aspect=Aspect;
        if(!ReferenceEquals(projectedView,camera) || projectedAspect!=aspect)
        {
            projectedView=camera;projectedAspect=aspect;
            projection=camera.Matrix(aspect);
        }
        var v=Vector4.Transform(new Vector4(world,1),projection);
        return v.W<=0?null:new Point((v.X/v.W+1)*viewport.Bounds.Width/2,(1-v.Y/v.W)*viewport.Bounds.Height/2);
    }
    Vector3 Ray(Point pt)
    {
        var cam=project.Camera;
        Matrix4x4.Invert(cam.Matrix(Aspect),out var m);
        var v=Vector4.Transform(new Vector4((float)(pt.X*2/viewport.Bounds.Width-1),(float)(1-pt.Y*2/viewport.Bounds.Height),.5f,1),m);
        return Vector3.Normalize(new Vector3(v.X,v.Y,v.Z)/v.W-cam.Eye);
    }
    Face[] Decks=>decks??=project.Roofs.SelectMany(r=>r.Faces()).ToArray();
    (Unit,Face)[] Fronts()
    {
        if(fronts!=null)return fronts;
        var planes=Decks.ToDictionary(f=>(f.Roof.Id,f.Index));
        return fronts=project.Units.Select(u=>(u,u.Front(planes[(u.RoofId,u.Side)]))).ToArray();
    }
    Face? NearestDeck(Vector3 ray,out float nearest)
    {
        nearest=float.PositiveInfinity;
        var eye=project.Camera.Eye;
        Face? hit=null;
        foreach(var face in Decks)
        {
            var distance=face.Hit(eye,ray);
            if(distance<nearest){hit=face;nearest=distance;}
        }
        return hit;
    }
    Face? Deck(Point p)=>NearestDeck(Ray(p),out _);
    Vector2 Local(Face f,Point p)
    {
        var ray=Ray(p);var eye=project.Camera.Eye;
        return f.Local(eye+ray*f.Hit(eye,ray,false));
    }
    Unit? At(Vector3 ray,out float nearest)
    {
        var eye=project.Camera.Eye;
        NearestDeck(ray,out nearest);
        Unit? picked=null;
        foreach(var (u,f) in Fronts())
        {
            if(hidden && !u.HasMount)continue;
            var d=f.Hit(eye,ray);
            if(!float.IsFinite(d) && u.HasMount && u.Mount.Rail!=null)
            {
                var t=f.Hit(eye,ray,false);
                if(t>=nearest)continue;
                var pt=f.Local(eye+ray*t);
                var ends=Extrusion.Bounds(u);
                if(Math.Abs(Math.Abs(pt.Y)-u.Height*u.Mount.RailGap/2)<.03f && pt.X>=ends.Left && pt.X<=ends.Right)d=t;
            }
            if(d<nearest){picked=u;nearest=d;}
        }
        return picked;
    }
    Vector3 ZoomTarget(Point p)
    {
        var camera=project.Camera;var ray=Ray(p);
        At(ray,out float distance);
        if(!float.IsFinite(distance))
            distance=camera.Distance/Math.Max(.001f,Vector3.Dot(ray,Vector3.Normalize(camera.Target-camera.Eye)));
        return camera.Eye+ray*distance;
    }
    void ZoomAt(Vector3 anchor,float steps)
    {
        if(steps==0)return;
        var cam=project.Camera;
        var zoom=Cad.Zoom(cam,steps,1);
        if(zoom.Distance==cam.Distance)return;
        // Move the orbit target with the eye to hold the picked pixel still.
        var target=Vector3.Lerp(cam.Target,anchor,1-zoom.Distance/cam.Distance);
        project.Camera=zoom with {X=target.X,Y=target.Y,Z=target.Z};
        Queue(true);
    }
    Unit? Proposed(Point p,KeyModifiers keys)
    {
        var deck=drag!=null?project.Surface(drag):Deck(p);
        if(deck==null)return null;
        var unit=drag??new Unit(Next(project.Units.Select(u=>u.Id)),deck.Roof.Id,deck.Index,0,0,module,rack,
            landscape,Empty:mode=="rack",HasMount:mode=="rack");
        var pt=Local(deck,p);
        if(!float.IsFinite(pt.X+pt.Y))return null;
        if(drag!=null)pt-=grab;
        else for(int i=0;i<2;i++)
        {
            var raised=project.Resting(unit with {X=pt.X,Y=pt.Y}).Front(deck);
            var ray=Ray(p);var eye=project.Camera.Eye;
            float d=raised.Hit(eye,ray,false);if(float.IsFinite(d))pt=deck.Local(eye+ray*d);
        }
        if(keys.HasFlag(KeyModifiers.Control))
        {
            var match=project.Units.Where(u=>unit.Loose && u.Empty && u.RoofId==unit.RoofId && u.Side==unit.Side &&
                Math.Abs(pt.X-u.X)<=u.Width/2 && Math.Abs(pt.Y-u.Y)<=u.Footprint/2).MinBy(u=>Vector2.DistanceSquared(pt,new(u.X,u.Y)));
            pt=match!=null?new(match.X,match.Y):new(MathF.Round(pt.X*20)/20,MathF.Round(pt.Y*20)/20);
        }
        else if(keys.HasFlag(KeyModifiers.Shift))return project.Align(unit,pt,drag!=null,out _);
        return project.Resting(unit with {X=pt.X,Y=pt.Y});
    }
    void DrawPlacement(Point p,KeyModifiers keys)
    {
        overlay.Children.Clear();
        var u=Proposed(p,keys);if(u==null)return;
        var f=u.Front(project.Surface(u));
        var issue=project.PlacementIssue(u);
        var poly=new Polygon{Stroke=issue==null?Brushes.White:UiTheme.Dark?Brushes.Salmon:Brushes.DarkRed,
            StrokeThickness=2,Fill=new SolidColorBrush(Color.FromArgb(66,255,255,255))};
        foreach(var (x,y) in new[]{(-1,-1),(1,-1),(1,1),(-1,1)})
        {
            var ends=Extrusion.Bounds(u);
            if(Screen(f.Point(u.Empty?(x<0?ends.Left:ends.Right):x*f.W/2,y*f.H/2*(u.Empty?u.Mount.RailGap:1))) is not Point q)return;
            poly.Points.Add(q);
        }
        overlay.Children.Add(poly);
        Notice(issue??$"{u.X:0.###} × {u.Y:0.###} m   ·   Shift to align   ·   Ctrl to snap");
    }
    void Dot(Point p,string text)
    {
        if(p.X<0||p.Y<0||p.X>=viewport.Bounds.Width||p.Y>=viewport.Bounds.Height)return;
        var mark=new Border{Background=UiTheme.Surface,BorderBrush=UiTheme.Ink,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(9),Width=17,Height=17,Child=new TextBlock{Text=text,FontSize=12,
            TextAlignment=TextAlignment.Center,Foreground=UiTheme.Ink}};
        Canvas.SetLeft(mark,p.X-8.5);Canvas.SetTop(mark,p.Y-8.5);overlay.Children.Add(mark);
    }
    void ClampAt(Point p,bool exact)
    {
        if(tracks==null)return;
        bool adding=mode is "mid" or "end";
        var hit=NearestMarker(p,adding && exact).Site;
        if(adding && hit==null)
        {
            float depth=float.PositiveInfinity;var eye=project.Camera.Eye;var ray=Ray(p);
            foreach(var run in tracks.Runs.Where(r=>!r.Fixed))
            {
                var f=run.Plane with {Center=run.Plane.Point(0,0,ClampRun.Top)};
                float d=f.Hit(eye,ray,false);
                if(d>=depth)continue;
                var q=f.Local(eye+ray*d);
                if(!run.Contains(q.X) || Math.Abs(q.Y-run.Y)>.045f)continue;
                depth=d;hit=run.At(q.X,mode=="mid");
                var contact=tracks.Contact(hit);
                if(mode=="end" && (contact.Left||contact.Right))hit=run.At(q.X,false,contact.Left?1:-1);
            }
        }
        if(hit==null){Notice("Choose a compatible rail or a marked position.");return;}
        if(adding && tracks.PlacementIssue(hit) is string issue){Notice(issue);return;}
        Edit(()=>{
            if(mode=="remove")project.Clamps.RemoveAll(c=>c.Key==hit.Key);
            else if(mode=="seat"){
                int index=project.Clamps.FindIndex(c=>c.Key==hit.Key);
                project.Clamps[index]=project.Clamps[index] with {Seated=true};
            }else project.Clamps.Add(new(hit.Key,false,tracks.SystemFor(hit.Key)));
        });
    }
    Lead[] Leads()=>freeLeads??=FreeLeads().ToArray();
    IEnumerable<Lead> FreeLeads()
    {
        foreach(var u in project.Units.Where(u=>!u.Empty))
        foreach(var plus in new[]{true,false})
        {
            if(project.Cables.Any(c=>(plus?c.Positive:c.Negative)==u.Id))continue;
            var deck=project.Surface(u);var f=u.Plane(deck);
            yield return new(u,plus,u.Port(f,plus),u.FreeTip(f,plus,deck));
        }
    }
    Lead? FindLead(Point p)=>Leads().Where(l=>Screen(l.Point) is Point a && Distance(a-p)<18).MinBy(l=>Distance(Screen(l.Point)!.Value-p));
    CableGrip? FindGrip(Point p)
    {
        CableGrip? found=null;double nearest=14;
        foreach(var cable in project.Cables)
        {
            var path=project.WirePath(cable);int joint=0;
            foreach(var node in project.Joints(cable,path))
            {
                if(Screen(node.Center) is Point pos && Distance(pos-p)<nearest){
                    found=new(cable,project.Ends(cable).Positive+joint*cable.Extension,node.Center,joint);
                    nearest=Distance(pos-p);
                }
                joint++;
            }
            if(nearest<10)continue;
            float at=0;
            for(int i=1;i<path.Count;i++){
                var a=path[i-1];var b=path[i];float len=Vector3.Distance(a,b);
                if(Screen(a) is Point start && Screen(b) is Point end){
                    var v=end-start;float t=(float)Math.Clamp(Avalonia.Vector.Dot(p-start,v)/Math.Max(v.X*v.X+v.Y*v.Y,.001),0,1);
                    double distance=Distance(p-(start+v*t));
                    if(distance<nearest){nearest=distance;found=new(cable,at+t*len,Vector3.Lerp(a,b,t),-1);}
                }
                at+=len;
            }
        }
        return found;
    }
    Vector3 AimAt(Point p,Vector3 center)
    {
        var view=project.Camera;var ray=Ray(p);var axis=Vector3.Normalize(view.Target-view.Eye);
        return view.Eye+ray*(Vector3.Dot(center-view.Eye,axis)/Vector3.Dot(ray,axis));
    }
    void DropWire(Point p)
    {
        if(pulled is Lead a){
            var other=FindLead(p);
            if(other!=null && other.Panel!=a.Panel && other.Plus!=a.Plus)
            {
                var cable=new Cable(a.Plus?a.Panel.Id:other.Panel.Id,a.Plus?other.Panel.Id:a.Panel.Id,extension,[]);
                if(project.ConnectionIssue(cable) is string problem){Notice(problem);return;}
                Edit(()=>project.Join(project.MeetAt(cable,a.Plus,other.Point)));
            }
            else if(other==null)
                Edit(()=>project.Units[project.Units.IndexOf(a.Panel)]=a.Panel.WithFreeTip(project.Surface(a.Panel),a.Plus,AimAt(p,a.Point)));
            else Notice("Drag between opposite polarities on different panels.");
        }
        else if(grip is CableGrip item)Edit(()=>project.Cables[project.Cables.IndexOf(item.Cable)]=project.MoveGrip(item,AimAt(p,item.Center),out _));
    }
    void WirePreview(Point p)
    {
        overlay.Children.Clear();
        var start=pulled?.Root??grip?.Center;
        if(start==null || Screen(start.Value) is not Point from)return;
        var target=AimAt(p,pulled?.Point??start.Value);
        if(pulled is Lead lead)target=LeadPhysics.Limit(start.Value,target,lead.Panel.Module.LengthOf(lead.Plus)+extension);
        else if(grip is CableGrip item){
            var moved=project.MoveGrip(item,target,out _);
            var mark=project.Stops(moved).MinBy(s=>Vector3.DistanceSquared(s.Position,target));
            target=mark.Position;
        }
        if(Screen(target) is not Point to)return;
        if(UiTheme.Dark)overlay.Children.Add(new Line{StartPoint=from,EndPoint=to,Stroke=UiTheme.Muted,StrokeThickness=5});
        overlay.Children.Add(new Line{StartPoint=from,EndPoint=to,Stroke=Brushes.Black,StrokeThickness=3});
        Dot(to,pulled==null?"·":pulled.Plus?"+":"−");
    }

    void ToggleFly()
    {
        flying=!flying;held.Clear();viewport.Focus();
        if(flying){flightClock.Restart();flyTimer.Start();Notice("Fly   ·   WASD   ·   Space / C   ·   Drag right to look   ·   Esc returns to CAD");}
        else{flyTimer.Stop();Notice(CadHint);}
    }
    void FlightTick()
    {
        float elapsed=Math.Min(.1f,(float)flightClock.Elapsed.TotalSeconds);flightClock.Restart();
        int Axis(Key a,Key b)=>(held.Contains(a)?1:0)-(held.Contains(b)?1:0);
        var move=new Vector3(Axis(Key.D,Key.A),Axis(Key.Space,Key.C),Axis(Key.W,Key.S));
        if(move==Vector3.Zero)return;
        project.Camera=Flight.Step(project.Camera,move,Vector2.Zero,elapsed*3,.2f);Queue(true);
    }
    void Press(Point p,MouseButton button,KeyModifiers keys)
    {
        down=last=p;pressKeys=keys;HoverClamp(null);overlay.Children.Clear();
        if(button==MouseButton.Middle)
        {
            zoomAnchor=ZoomTarget(p);gesture=Gesture.Zoom;
            return;
        }
        if(button==MouseButton.Right)
        {
            gesture=keys.HasFlag(KeyModifiers.Shift)?Gesture.Pan:Gesture.Orbit;
            if(mode=="wire" && gesture==Gesture.Orbit)disconnect=FindGrip(p)?.Cable;
            return;
        }
        // Leave a click pending until release so panning won't select, add or delete a part.
        gesture=Gesture.PendingClick;
        if(mode=="wire")
        {
            pulled=FindLead(p);if(pulled==null)grip=FindGrip(p);
            if(pulled!=null || grip!=null)gesture=Gesture.Wire;
            return;
        }
        if(mode!="select" || At(Ray(p),out _) is not Unit unit)return;
        selected=unit.Id;roofId=unit.RoofId;side=unit.Side;module=unit.Module;landscape=unit.Landscape;
        if(unit.HasMount)rack=unit.Mount;
        Switch(tool==Tool.Mounts||unit.Empty?Tool.Mounts:Tool.Panels);
        if(unit.Locked || project.Clamps.Any(c=>c.Seated && (c.Key.UnitId==unit.Id || c.Key.NeighborId==unit.Id)) ||
           project.Clamps.Count>0 && new ClampTracks(project).Gripped(unit.Id)){gesture=Gesture.None;return;}
        drag=unit;gesture=Gesture.Move;grab=Local(project.Surface(unit),p)-new Vector2(unit.X,unit.Y);
    }
    void Click(Point p,KeyModifiers keys)
    {
        if(mode is "mid" or "end" or "seat" or "remove")ClampAt(p,keys.HasFlag(KeyModifiers.Control));
        else if(mode is "panel" or "rack")
        {
            if(Proposed(p,keys) is not Unit added)return;
            if(project.PlacementIssue(added) is string problem){Notice(problem);return;}
            Edit(()=>{roofId=added.RoofId;side=added.Side;project.Units.Add(added);});
        }
        else if(mode=="select")
        {
            selected=0;
            if(Deck(p) is Face deck){roofId=deck.Roof.Id;side=deck.Index;rack=MountFit.FirstMatch(deck.Roof)??new();}
            Refresh();
        }
    }
    void DragTo(Point p,KeyModifiers keys)
    {
        if(gesture==Gesture.PendingClick || disconnect!=null)
        {
            if(Distance(p-down)<=DragThreshold)return;
            if(gesture==Gesture.PendingClick)gesture=Gesture.Pan;
            disconnect=null;
        }
        var d=p-last;last=p;
        if(d.X==0 && d.Y==0)return;
        var delta=new Vector2((float)d.X,(float)d.Y);
        switch(gesture)
        {
            case Gesture.Pan:project.Camera=Cad.Pan(project.Camera,delta,(float)viewport.Bounds.Height,1);break;
            case Gesture.Orbit:project.Camera=flying?Flight.Step(project.Camera,Vector3.Zero,delta,0,.2f):Cad.Orbit(project.Camera,delta,1);break;
            case Gesture.Zoom:ZoomAt(zoomAnchor,-delta.Y/50);return;
            case Gesture.Wire:WirePreview(p);return;
            case Gesture.Move:DrawPlacement(p,keys);return;
            default:
                if(mode is "panel" or "rack")DrawPlacement(p,keys);
                else HoverClamp(p);
                return;
        }
        Queue(true);
    }
    void Release(Point p,KeyModifiers keys)
    {
        if(gesture is Gesture.PendingClick or Gesture.Pan or Gesture.Zoom or Gesture.Orbit)DragTo(p,keys);
        if(gesture==Gesture.PendingClick)Click(down,pressKeys);
        else if(disconnect is Cable c && Distance(p-down)<=DragThreshold)Edit(()=>project.Unplug(c));
        else if(gesture==Gesture.Move && drag is Unit original && Distance(p-down)>2 && Proposed(p,keys) is Unit next)
            Edit(()=>project.Units[project.Units.IndexOf(original)]=next);
        else if(gesture==Gesture.Wire && Distance(p-down)>2)DropWire(p);
        CancelGesture();DrawGuides();
    }
    void SetupInput()
    {
        flyTimer.Tick+=(_,_)=>FlightTick();
        Deactivated+=(_,_)=>{held.Clear();CancelGesture();};
        viewport.PointerPressed+=(_,e)=>{
            if(pointer!=null)return;
            var state=e.GetCurrentPoint(viewport).Properties;
            if(!state.IsLeftButtonPressed && !state.IsRightButtonPressed && !state.IsMiddleButtonPressed)return;
            viewport.Focus();
            var button=state.IsMiddleButtonPressed?MouseButton.Middle:state.IsRightButtonPressed?MouseButton.Right:MouseButton.Left;
            Press(e.GetPosition(viewport),button,e.KeyModifiers);
            if(gesture==Gesture.None)return;
            e.Pointer.Capture(viewport);pointer=e.Pointer;e.Handled=true;
        };
        viewport.PointerMoved+=(_,e)=>{
            if(pointer==null || pointer==e.Pointer)DragTo(e.GetPosition(viewport),e.KeyModifiers);
        };
        viewport.PointerExited+=(_,_)=>{
            HoverClamp(null);
            if(gesture==Gesture.None)overlay.Children.Clear();
        };
        viewport.PointerReleased+=(_,e)=>{
            if(e.Pointer!=pointer)return;
            Release(e.GetPosition(viewport),e.KeyModifiers);
            e.Handled=true;
        };
        viewport.PointerCaptureLost+=(_,e)=>{
            if(e.Pointer==pointer){CancelGesture();DrawGuides();}
        };
        viewport.PointerWheelChanged+=(_,e)=>{
            if(gesture==Gesture.None && e.Delta.Y!=0){
                overlay.Children.Clear();HoverClamp(null);
                ZoomAt(ZoomTarget(e.GetPosition(viewport)),(float)e.Delta.Y);
            }
            e.Handled=true;
        };
        KeyDown+=(_,e)=>{
            if(e.Source is TextBox or ComboBox)return;
            if(gesture!=Gesture.None && e.Key!=Key.Escape && !flying)return;
            if((e.KeyModifiers&(KeyModifiers.Control|KeyModifiers.Meta))!=0){
                if(e.Key==Key.Z)History(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                else if(e.Key==Key.Y)History(true);
                else if(e.Key==Key.O)Open();
                else if(e.Key==Key.S)_=Save(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                else return;
            }
            else if(e.Key==Key.Escape){if(flying)ToggleFly();CancelGesture();Begin("select");}
            else if(e.Key is Key.Delete or Key.Back)DeleteSelected();
            else if(flying && e.Key is Key.W or Key.A or Key.S or Key.D or Key.Space or Key.C){FlightTick();held.Add(e.Key);}
            else if(e.Key==Key.R && Selected is Unit u && !u.Locked)Edit(()=>project.Units[project.Units.IndexOf(u)]=u with {Landscape=!u.Landscape});
            else if(e.Key==Key.L && Selected is Unit selectedUnit)Edit(()=>project.Units[project.Units.IndexOf(selectedUnit)]=selectedUnit with {Locked=!selectedUnit.Locked});
            else if(e.Key==Key.F)FitAll();
            else if(e.Key is Key.LeftShift or Key.RightShift && (mode is "panel" or "rack" || drag!=null))DrawPlacement(last,e.KeyModifiers|KeyModifiers.Shift);
            else return;
            e.Handled=true;
        };
        KeyUp+=(_,e)=>{
            if(flying){FlightTick();held.Remove(e.Key);}
            if(gesture is Gesture.None or Gesture.Move && e.Key is Key.LeftShift or Key.RightShift && (mode is "panel" or "rack" || drag!=null))DrawPlacement(last,e.KeyModifiers&~KeyModifiers.Shift);
        };
    }
    void CancelGesture()
    {
        gesture=Gesture.None;drag=null;pulled=null;grip=null;disconnect=null;
        overlay.Children.Clear();HoverClamp(null);
        var captured=pointer;pointer=null;
        if(captured?.Captured==viewport)captured.Capture(null);
    }
}
