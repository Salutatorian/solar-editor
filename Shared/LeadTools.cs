namespace SolarEditor;

partial class Project
{
    public IEnumerable<(Vector3 Center,Vector3 Axis)> Joints(Cable c,List<Vector3> wire)
    {
        if(wire.Count<2)yield break;
        var (a,b,positive,_)=Ends(c);
        var deck=Surface(a);
        var common=a.RoofId==b.RoofId && a.Side==b.Side?deck:null;
        Vector3? start=positive==0?a.Outward(a.Plane(deck),true):null;
        Vector3? end=b.Module.LengthOf(false)==0?b.Outward(b.Plane(Surface(b)),false):null;
        var curve=new JointCurve(wire);
        var scale=c.Extension>0?Math.Clamp(c.Extension/.12f,.3f,1):1;
        int count=c.Extension>0?2:1;
        for(int i=0;i<count;i++)
        {
            float station=i==count-1 && end!=null?curve.Stations[^1]:positive+i*c.Extension;
            var joint=curve.Coupler(station,scale,common,start,end);
            yield return (joint.center,joint.axis);
        }
    }

    public List<Vector3> WirePath(Cable cable)
    {
        var run=Stops(cable);
        var (a,b,_,_)=Ends(cable);
        Face? deck=a.RoofId==b.RoofId && a.Side==b.Side?Surface(a):null;
        var faces=Roofs.SelectMany(r=>r.Faces()).ToArray();
        List<Vector3> points=[run[0].Position];
        for(int i=1;i<run.Count;i++)
        {
            var src=run[i-1].Position;var dest=run[i].Position;
            float length=Math.Max(Vector3.Distance(src,dest),run[i].Station-run[i-1].Station);
            bool Above(Face f)=>Vector3.Dot(src-f.Center,f.N)>=0 && Vector3.Dot(dest-f.Center,f.N)>=0;
            var path=LeadPhysics.Hang(src,dest,length,deck!=null && Above(deck)?deck:null);
            if(CrossesRoof(path,faces))
            {
                // A span across two roofs can land on either one. Only use support
                // planes that keep both fixed endpoints and the entire length intact.
                foreach(var f in faces)
                {
                    if(!Above(f))continue;
                    var candidate=LeadPhysics.Hang(src,dest,length,f);
                    if(CrossesRoof(candidate,faces))continue;
                    path=candidate;break;
                }
            }
            points.AddRange(path.Skip(1));
        }
        return points;
    }
}
