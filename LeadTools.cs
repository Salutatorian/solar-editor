using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace SolarEditor;

partial class Studio
{
    record Plug(Unit Unit,bool Plus,Vector3 Root,Vector3 Tip,float Length);
    Plug? dragged,receiver;
    Point wireStart;
    View? wireStartView;
    bool wireTravelled;
    Vector3 wireTip;
    float draggedLength;
    string? dropIssue;
    TextBlock wireStatus=Text("");
    float Extra=>(extensionChoice<Feet.Length?Feet[extensionChoice]:customFeet)*.3048f;
    bool Occupied(int id,bool plus)=>project.Cables.Any(c=>(plus?c.Positive:c.Negative)==id);
    void ResetWire()
    {
        if(grip!=null)wireMeshDirty=true;
        grip=null;pulled=pendingConnection=null;dragDeck=null;
        dragged=receiver=null;dropIssue=null;guides.Clear();
    }
    Plug Lead(Unit u,bool plus)
    {
        var plane=u.Plane(project.Surface(u));
        return new(u,plus,u.Port(plane,plus),u.FreeTip(plane,plus,project.Surface(u)),u.Module.LengthOf(plus));
    }
    // Reuse world-space handles while moving a plug. Resting leads only
    // change after a project edit, never on every pointer sample.
    readonly List<(Plug Plug,PlugPose Shape)> sockets=[];
    bool socketsDirty=true;
    void CollectSockets()
    {
        if(!socketsDirty)return;
        sockets.Clear();
        var used=project.Cables.SelectMany(c=>new[]{(c.Positive,true),(c.Negative,false)}).ToHashSet();
        foreach(var u in project.Units)
        {
            if(u.Empty)continue;
            for(int sign=0;sign<2;sign++)
            {
                bool plus=sign==1;
                if(used.Contains((u.Id,plus)))continue;
                var lead=Lead(u,plus);
                sockets.Add((lead,ShapeOf(lead)));
            }
        }
        socketsDirty=false;
    }
    Plug? FreeAt(Point cursor,Plug? exclude=null)
    {
        bool Inside(Point p)=>p.X>=0 && p.Y>=0 && p.X<viewport.ActualWidth && p.Y<viewport.ActualHeight;
        if(!Inside(cursor))return null;
        Plug? picked=null;
        double best=14;
        CollectSockets();
        var matrix=project.Camera.Matrix(Aspect);
        Point? ProjectPoint(Vector3 p)
        {
            var clip=Vector4.Transform(new Vector4(p,1),matrix);
            return clip.W<=0?null:new Point((1+clip.X/clip.W)*viewport.ActualWidth*.5,(1-clip.Y/clip.W)*viewport.ActualHeight*.5);
        }
        var right=Vector3.Normalize(Vector3.Cross(project.Camera.Target-project.Camera.Eye,Up));
        foreach(var (lead,shape) in sockets)
        {
            if(exclude!=null && lead.Unit.Id==exclude.Unit.Id && lead.Plus==exclude.Plus)continue;
            if(ProjectPoint(shape.Nose) is not Point point || ProjectPoint(shape.Gland) is not Point back ||
                (!Inside(point) && !Inside(back)))continue;
            var span=point-back;
            double t=Math.Clamp(System.Windows.Vector.Multiply(cursor-back,span)/Math.Max(.00001,span.LengthSquared),0,1);
            double dist=(back+span*t-cursor).Length;
            if(ProjectPoint(shape.Gland+right*(.0095f*shape.Scale)) is Point edge)
                dist=Math.Max(0,dist-Math.Max(0,(back-edge).Length-7));
            if(dist<best){picked=lead;best=dist;}
        }
        return picked;
    }
    void BeginWire(Point cursor)
    {
        ResetWire();dragged=FreeAt(cursor);
        wireStart=cursor;wireStartView=project.Camera;wireTravelled=false;
        if(dragged is Plug lead)
            InitWirePlane(cursor,lead.Tip,project.Surface(lead.Unit));
        else if(GripAt(cursor) is CableGrip part)
        {
            grip=part;pulled=part.Cable;wireMeshDirty=true;
            InitWirePlane(cursor,part.Center,project.Surface(project.Ends(part.Cable).A));
            PreviewCoupling(part.Joint>=0);
        }
        else {Notice("Drag a plug, connector or cable. Right-click to disconnect.");return;}
        if(!flying)BeginGesture(Gesture.Wire,MouseButton.Left,cursor);
        WireMove(cursor);
    }
    Cable Connection(Plug a,Plug b)=>a.Plus?new(a.Unit.Id,b.Unit.Id,Extra,[..guides]):
        new(b.Unit.Id,a.Unit.Id,Extra,guides.AsEnumerable().Reverse().ToList());
    float Remaining(Plug a,out Vector3 origin)
    {
        origin=a.Root;float available=a.Length+Extra;
        foreach(var guide in guides)
        {
            var next=project.Position(guide);available-=Vector3.Distance(origin,next);origin=next;
        }
        return Math.Max(0,available);
    }
    void WireMove(Point cursor)
    {
        wireTravelled|=(cursor-wireStart).Length>=3 || (flying && project.Camera!=wireStartView);
        if(grip is CableGrip joint){MoveAttached(joint,cursor);return;}
        if(dragged is not Plug a)return;
        receiver=wireTravelled?FreeAt(cursor,a):null;
        float remaining=Remaining(a,out var origin);
        var desired=wireTravelled?DragPoint(cursor):a.Tip;
        dropIssue=null;
        pendingConnection=null;
        if(receiver is Plug b)
        {
            desired=b.Root;
            if(b.Unit.Id==a.Unit.Id)dropIssue="Choose a different panel.";
            else if(a.Plus==b.Plus)dropIssue="Connect opposite polarities.";
            else
            {
                var wire=Connection(a,b);
                var (distance,budget)=project.Reach(wire);
                if(distance>budget+.00001f)dropIssue="Short by "+Length(distance-budget)+". Select a longer extension.";
                else if((dropIssue=project.ConnectionIssue(wire))==null)
                {
                    pendingConnection=project.MeetAt(wire,a.Plus,b.Tip);
                    var joints=project.Joints(pendingConnection,project.WirePath(pendingConnection)).ToArray();
                    if(joints.Length>0)desired=(a.Plus?joints[^1]:joints[0]).Center;
                }
            }
        }
        wireTip=LeadPhysics.Limit(origin,desired,remaining);
        draggedLength=a.Length+Extra-remaining+Vector3.Distance(origin,wireTip);
        wireStatus.Text=dropIssue??(receiver!=null?"Release to connect.":
            $"{draggedLength:0.###} / {a.Length+Extra:0.###} m"+(Vector3.Distance(desired,origin)>remaining+.00001f?"   ·   At limit":""));
        PreviewCoupling(receiver!=null && dropIssue==null);
        QueueDraw();
    }
    void WireGuide(bool remove)
    {
        if(dragged==null)return;
        var pointer=flying?Aim:lastPoint;
        if(remove){if(guides.Count!=0)guides.RemoveAt(guides.Count-1);}
        else
        {
            var ray=Ray(pointer);var eye=project.Camera.Eye;
            float best=float.PositiveInfinity;Face? hit=null;
            foreach(var f in project.Roofs.SelectMany(r=>r.Faces()))
            {float t=f.Hit(eye,ray);if(t<best){best=t;hit=f;}}
            if(hit==null)return;
            var p=hit.Local(eye+best*ray);
            var guide=new Pin(hit.Roof.Id,hit.Index,p.X,p.Y);
            var length=Remaining(dragged,out var origin);
            if(Vector3.Distance(project.Position(guide),origin)>length+.00001f){wireStatus.Text="Guide is beyond the end of the lead.";return;}
            guides.Add(guide);
        }
        WireMove(pointer);
    }
    void EndWire(bool commit)
    {
        commit&=flying || (lastPoint.X>=0 && lastPoint.Y>=0 && lastPoint.X<viewport.ActualWidth && lastPoint.Y<viewport.ActualHeight);
        if(grip is CableGrip joint){DropAttached(joint,commit);return;}
        if(dragged is not Plug a)return;
        var issue=dropIssue;
        Cable? cable=commit && issue==null && receiver!=null?pendingConnection:null;
        bool park=commit && issue==null && receiver==null && wireTravelled && a.Length>0;
        ResetWire();
        wireStatus.Text=commit?issue??"":"";
        if(cable!=null)Edit(()=>project.Join(cable));
        else if(park)Park(a,wireTip);
        else {PreviewCoupling(false);QueueDraw();if(commit && issue!=null)Notice(issue);}
    }
    bool DisconnectAt(Point point)
    {
        if(HandlingWire)
        {
            if(gesture==Gesture.Wire)EndGesture(false);else EndWire(false);
            return true;
        }
        if(GripAt(point) is not CableGrip handle)return false;
        Edit(()=>project.Unplug(handle.Cable));
        Notice("Cable removed. Ctrl+Z restores it.");
        return true;
    }

    // Only small polarity markings are screen-space. All cables, loose ends,
    // contacts, glands and couplings are meshes in the depth-tested scene.
    void DrawLeads()
    {
        if(!showSigns)return;
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open())
        {
            var outline=new Pen(White,4.1);var ink=new Pen(Ink,1.8);
            void Sign(PlugPose plug)
            {
                if(Screen(plug.Tip) is not Point p || Screen(plug.Gland) is not Point q)return;
                if(p.X<0 || p.Y<0 || p.X>viewport.ActualWidth || p.Y>viewport.ActualHeight)return;
                var arm=p-q;
                if(arm.LengthSquared<.00001)arm=new(1,0);
                var cross=new System.Windows.Vector(-arm.Y,arm.X);
                cross.Normalize();
                double offset=Math.Clamp(12+arm.Length*.22,13,80);
                Point mark=q+.48*arm+cross*offset;
                var h=new System.Windows.Vector(4,0);var v=new System.Windows.Vector(0,4);
                void Draw(Pen pen)
                {
                    dc.DrawLine(pen,mark-h,mark+h);
                    if(plug.Plus)dc.DrawLine(pen,mark-v,mark+v);
                }
                Draw(outline);Draw(ink);
            }
            foreach(var part in shownPlugs)Sign(part);
            if(heldPose is PlugPose current)Sign(current);
        }
        if(drawing.Bounds.IsEmpty)return;
        drawing.Freeze();
        var layer=new Image{Source=new DrawingImage(drawing),IsHitTestVisible=false};
        Canvas.SetLeft(layer,drawing.Bounds.X);Canvas.SetTop(layer,drawing.Bounds.Y);
        overlay.Children.Add(layer);
    }

}
