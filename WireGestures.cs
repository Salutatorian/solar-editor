using System.Windows;
using System.Windows.Input;

namespace SolarEditor;

partial class Studio
{
    CableGrip? grip;
    Cable? pulled,pendingConnection;
    bool HandlingWire=>grip!=null || dragged!=null;
    float wireHeight;
    Vector3 wireAnchor,dragOffset;
    Face? dragDeck;
    bool alongRoof;

    // Pick the connector along its whole body. A click on exposed jacket
    // picks a distance along the actual curve, including any extension.
    CableGrip? GripAt(Point point)
    {
        double best=9;
        CableGrip? hit=null;
        double Distance(Vector3 start,Vector3 end,out float portion)
        {
            portion=0;
            if(Screen(start) is not Point p || Screen(end) is not Point q)return double.PositiveInfinity;
            var v=q-p;
            portion=(float)Math.Clamp(System.Windows.Vector.Multiply(point-p,v)/Math.Max(.0000001,v.LengthSquared),0,1);
            return (p+v*portion-point).Length;
        }
        foreach(var cable in project.Cables)
        {
            var path=project.WirePath(cable);
            var (a,_,positive,total)=project.Ends(cable);
            var joints=project.Joints(cable,path).ToArray();
            int joint=-1;double closest=double.PositiveInfinity;
            for(int j=0;j<joints.Length;j++)
            {
                var (center,axis)=joints[j];
                var across=Vector3.Cross(axis,project.Camera.Target-project.Camera.Eye);
                across=PlugPose.Axis(across,Vector3.UnitY);
                float size=Screen(center) is Point c && Screen(center+.010f*across) is Point edge?(float)(edge-c).Length:0;
                double dist=Distance(center-.051f*axis,center+.051f*axis,out _)-size;
                if(dist<closest){closest=dist;joint=j;}
            }
            if(closest<best)
            {
                var center=joints[joint].Center;
                hit=new(cable,positive+joint*cable.Extension,center,joint);
                best=closest;
            }
            if(closest<5)continue;
            float station=0;
            for(int i=1;i<path.Count;i++)
            {
                float length=Vector3.Distance(path[i-1],path[i]);
                double dist=Distance(path[i-1],path[i],out float t);
                if(dist<best)
                {
                    float at=Math.Clamp(station+length*t,0,total);
                    var pos=Vector3.Lerp(path[i-1],path[i],t);
                    int which=Math.Abs(at-positive)<.061f?0:cable.Extension>0 && Math.Abs(at-positive-cable.Extension)<.061f?1:-1;
                    if(which>=0 && which<joints.Length)
                    {
                        at=positive+which*cable.Extension;
                        pos=joints[which].Center;
                    }
                    else
                    {
                        // Re-grab an existing bend instead of layering tiny bends on top.
                        var near=project.Stops(cable).Where(s=>s.Tuck is {Joint:<0} && Math.Abs(s.Station-at)<.045f)
                            .OrderBy(s=>Math.Abs(s.Station-at)).FirstOrDefault();
                        if(near.Tuck!=null){at=near.Station;pos=near.Position;}
                    }
                    best=dist;hit=new(cable,at,pos,which);
                }
                station+=length;
            }
        }
        return hit;
    }

    void InitWirePlane(Point cursor,Vector3 at,Face deck)
    {
        wireAnchor=at;dragDeck=deck;wireHeight=0;dragOffset=Vector3.Zero;
        alongRoof=Math.Abs(Vector3.Dot(Ray(cursor),deck.N))>.12f;
        dragOffset=at-DragPoint(cursor);
    }
    Vector3 DragPoint(Point point)
    {
        var deck=dragDeck!;
        var ray=Ray(point);
        var view=project.Camera;
        var normal=alongRoof?deck.N:Vector3.Normalize(view.Target-view.Eye);
        float dot=Vector3.Dot(normal,ray);
        if(Math.Abs(dot)<1e-6f)return wireAnchor;
        float t=Vector3.Dot(wireAnchor-view.Eye,normal)/dot;
        if(t<=0)return wireAnchor;
        var destination=view.Eye+ray*t+dragOffset+deck.N*wireHeight;
        float clearance=grip is CableGrip g?(g.Joint<0?.0045f:.010f):.014f;
        return destination+deck.N*Math.Max(0,clearance-Vector3.Dot(destination-deck.Center,deck.N));
    }
    void WireWheel(int delta,Point cursor)
    {
        if(!HandlingWire)return;
        wireHeight=Math.Clamp(wireHeight+delta/120f*.01f,-10,10);
        wireTravelled=true;
        WireMove(cursor);
    }
    void MoveAttached(CableGrip handle,Point cursor)
    {
        if(!wireTravelled)return;
        var candidate=project.MoveGrip(handle,DragPoint(cursor),out bool limited);
        if(project.RouteIssue(candidate) is string issue)
        {
            wireStatus.Text=issue;
            return; // Retain the last feasible position.
        }
        pulled=candidate;
        var part=handle.Joint>=0?"Connector":"Bend";
        var reach=project.Reach(candidate);
        wireStatus.Text=limited?part+" at reach limit":$"{part}   ·   {Math.Max(0,reach.Available-reach.Required):0.###} m slack";
        QueueDraw();
    }
    void DropAttached(CableGrip handle,bool commit)
    {
        var next=pulled;
        bool move=commit && wireTravelled && next!=null && next!=handle.Cable;
        ResetWire();wireStatus.Text="";
        if(move)Edit(()=>project.Cables[project.Cables.IndexOf(handle.Cable)]=next!);
        else {PreviewCoupling(false);QueueDraw();}
    }

    void Park(Plug lead,Vector3 where)
    {
        var u=lead.Unit;
        var deck=project.Surface(u);
        var unit=u.WithFreeTip(deck,lead.Plus,where);
        var tip=unit.FreeTip(unit.Plane(deck),lead.Plus,deck);
        if(Project.CrossesRoof([lead.Root,tip],project.Roofs.SelectMany(r=>r.Faces()).ToArray()))
        {Notice("That path crosses a roof.");QueueDraw();return;}
        Edit(()=>project.Units[project.Units.IndexOf(u)]=unit);
    }
}
