using System.Text.Json.Serialization;

namespace SolarEditor;

// Station is the distance along the insulation from the positive box.
// Joint 0/1 follows the end of a manufactured lead, even after editing its length.
// A negative joint index is a bend chosen by dragging the jacket.
record Tuck(float Station,float X,float Y,float Height,int Joint=-1);
partial record Cable
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<Tuck>? Tucks {get;init;}
}
readonly record struct Stop(float Station,Vector3 Position,Tuck? Tuck=null);
readonly record struct CableGrip(Cable Cable,float Station,Vector3 Center,int Joint);

partial class Project
{
    public (Unit A,Unit B,float Positive,float Total) Ends(Cable c)
    {
        var a=Units.First(u=>u.Id==c.Positive);
        var b=Units.First(u=>u.Id==c.Negative);
        float plus=a.Module.LengthOf(true);
        return (a,b,plus,plus+c.Extension+b.Module.LengthOf(false));
    }

    public List<Stop> Stops(Cable c)
    {
        var (a,b,positive,total)=Ends(c);
        var deck=Surface(a);
        var start=a.Port(a.Plane(deck),true);
        var end=b.Port(b.Plane(Surface(b)),false);
        var guides=c.Via.Select(Position).ToList();
        guides.Add(end);
        float[] station=new float[guides.Count];
        float distance=0;
        for(int i=0;i<guides.Count;i++)
            station[i]=distance+=Vector3.Distance(i==0?start:guides[i-1],guides[i]);
        List<Stop> stops=[new(0,start)];
        // As before, until a lead is moved, slack is shared between the roof guides.
        for(int i=0;i<guides.Count-1;i++)
            stops.Add(new(distance>1e-7f?total*station[i]/distance:0,guides[i]));
        if(c.Tucks is {Count:>0})
        {
            foreach(var mark in c.Tucks)
            {
                float at=mark.Joint switch {0=>positive,1=>positive+c.Extension,_=>mark.Station};
                stops.Add(new(at,deck.Point(mark.X,mark.Y,mark.Height),mark));
            }
            stops.Sort((x,y)=>x.Station.CompareTo(y.Station));
        }
        stops.Add(new(total,end));
        return stops;
    }
    public static float PolylineLength(IReadOnlyList<Vector3> points)
    {
        float distance=0;
        for(int i=1;i<points.Count;i++)distance+=Vector3.Distance(points[i-1],points[i]);
        return distance;
    }
    public string? RouteIssue(Cable c,Face[]? faces=null)
    {
        if(c.Tucks!=null && c.Tucks.Any(t=>t==null || t.Joint is <-1 or >1 ||
            (t.Joint==1 && c.Extension<=0) || !float.IsFinite(t.X+t.Y+t.Height+t.Station)))
            return "Invalid cable position.";
        var stops=Stops(c);
        var pts=stops.Select(x=>x.Position).ToList();
        faces??=Roofs.SelectMany(r=>r.Faces()).ToArray();
        if(CrossesRoof(pts,faces))return "Cable crosses a roof. Add a guide near the ridge or edge.";
        float required=PolylineLength(pts),available=stops[^1].Station;
        if(required>available+.00001f)return $"Cable {c.Positive}+ → {c.Negative}− is {Length(required-available)} short.";
        for(int i=1;i<stops.Count;i++)
        {
            float length=stops[i].Station-stops[i-1].Station;
            if(length<0 || Vector3.Distance(pts[i-1],pts[i])>length+.00001f)
                return "A lead cannot reach this position. Move the bend or reset the slack.";
        }
        if(CrossesRoof(WirePath(c),faces))return "Cable slack crosses a roof. Add a guide or shorten the extension.";
        return null;
    }
    public Cable MoveGrip(CableGrip grip,Vector3 desired,out bool limited)
    {
        var c=grip.Cable;
        var (a,b,plus,total)=Ends(c);
        var deck=Surface(a);
        limited=true;
        var marks=c.Tucks?.Where(t=>grip.Joint>=0?t.Joint!=grip.Joint:
            (t.Joint>=0 || Math.Abs(t.Station-grip.Station)>.0001f)).ToList()??[];
        var stops=Stops(c with {Tucks=marks});
        float at=grip.Joint switch {0=>plus,1=>plus+c.Extension,_=>grip.Station};
        if(at<=.00001f || at>=total-.00001f)return c;
        int k=stops.FindIndex(s=>s.Station>=at);
        if(k<1)return c;
        var prev=stops[k-1];var next=stops[k];
        float left=at-prev.Station,right=next.Station-at;
        if(left<.00001f || right<.00001f)return c;
        Face? support=null;
        if(a.RoofId==b.RoofId && a.Side==b.Side)
        {
            float height=Vector3.Dot(grip.Center-deck.Center,deck.N);
            float min=grip.Joint>=0?.010f:.0045f;
            // Start from the previous feasible point, including legacy low points.
            support=deck with {Center=deck.Center+deck.N*Math.Clamp(height,0,min)};
            desired+=deck.N*Math.Max(0,min-Vector3.Dot(desired-deck.Center,deck.N));
        }
        var point=JointLimits.Constrain(desired,grip.Center,prev.Position,left,next.Position,right,support);
        limited=Vector3.DistanceSquared(point,desired)>1e-7f;
        var xy=deck.Local(point);
        marks.Add(new(at,xy.X,xy.Y,Vector3.Dot(point-deck.Center,deck.N),grip.Joint));
        return c with {Tucks=marks};
    }

    // Keep the connection as close as possible to the plug the user dropped on.
    public Cable MeetAt(Cable cable,bool draggedPositive,Vector3 target)
    {
        var (_,_,pos,total)=Ends(cable);
        int joint=cable.Extension>0 && draggedPositive?1:0;
        float at=pos+(joint==0?0:cable.Extension);
        if(at<.00001f || total-at<.00001f)return cable;
        var locations=Joints(cable,WirePath(cable)).ToList();
        if(joint>=locations.Count)return cable;
        var result=MoveGrip(new(cable,at,locations[joint].Center,joint),target,out _);
        return RouteIssue(result)==null?result:cable;
    }

    public void Unplug(Cable c)
    {
        var joints=Joints(c,WirePath(c)).ToArray();
        if(joints.Length>0)
        {
            var (a,b,_,_)=Ends(c);
            // Leave a small extraction gap between the two unlatched housings.
            // With an extension the two module leads stop at their own couplings.
            float gap=c.Extension>0?0:.017f;
            var first=joints[0];var last=joints[^1];
            var pa=first.Center-first.Axis*(b.Module.LengthOf(false)==0?gap*2:gap);
            var pb=last.Center+last.Axis*(a.Module.LengthOf(true)==0?gap*2:gap);
            Units[Units.IndexOf(a)]=a.WithFreeTip(Surface(a),true,pa);
            Units[Units.IndexOf(b)]=b.WithFreeTip(Surface(b),false,pb);
        }
        Cables.Remove(c);
    }
    public void Join(Cable c)
    {
        var (a,b,_,_)=Ends(c);
        Units[Units.IndexOf(a)]=a.ClearFreeTip(true);
        Units[Units.IndexOf(b)]=b.ClearFreeTip(false);
        Cables.Add(c);
    }
}
