namespace SolarEditor;

// Positions in metres. The tip is the plane where the collars meet.
// Sex here describes the electrical contact inside the insulating housing.
readonly record struct PlugPose(Vector3 Tip,Vector3 Forward,bool Plus,float Scale)
{
    public Vector3 Gland=>Tip-Forward*(.050f*Scale);
    public Vector3 Nose=>Tip+Forward*((Plus?.021f:0)*Scale);
    public static Vector3 Axis(Vector3 v,Vector3 fallback)=>v.LengthSquared()<1e-12f?fallback:Vector3.Normalize(v);
}

// Picking, dragging and rendering use the same cumulative lengths and gland axis.
// A fixed socket always lands exactly on its bulkhead despite sampling roundoff.
sealed class JointCurve
{
    readonly List<Vector3> path;
    public float[] Stations {get;}
    public JointCurve(List<Vector3> path)
    {
        this.path=path;
        Stations=new float[path.Count];
        for(int i=1;i<path.Count;i++)Stations[i]=Stations[i-1]+Vector3.Distance(path[i],path[i-1]);
    }
    public Vector3 At(float d)
    {
        if(d<=0)return path[0];
        if(d>=Stations[^1])return path[^1];
        int k=Array.BinarySearch(Stations,d);
        if(k>=0)return path[k];
        k=~k;
        return Vector3.Lerp(path[k-1],path[k],(d-Stations[k-1])/Math.Max(1e-8f,Stations[k]-Stations[k-1]));
    }
    public (float at,Vector3 axis,Vector3 center) Coupler(float distance,float scale,Face? deck,Vector3? start,Vector3? end)
    {
        float flank=.05f*scale;
        var at=Math.Clamp(distance,0,Stations[^1]);
        var axis=PlugPose.Axis(At(at+flank)-At(at-flank),Vector3.UnitX);
        if(at<1e-5f && start.HasValue)axis=start.Value;
        if(Stations[^1]-at<1e-5f && end.HasValue)axis=-end.Value;
        var center=At(at);
        if(deck!=null)
        {
            var lift=.010f*scale-Vector3.Dot(center-deck.Center,deck.N);
            if(lift>0 && at>flank && Stations[^1]-at>flank)center+=deck.N*lift;
        }
        return (at,axis,center);
    }
}

partial class Scene
{
    // Finer detail is reserved for the working area on a large site.
    void Connector(PlugPose part,Vector3 up,bool joined,bool detail)
    {
        var axis=part.Forward;
        if(Math.Abs(Vector3.Dot(axis,up))>.97f)
            up=Math.Abs(axis.Y)<.97f?Vector3.UnitY:Vector3.UnitX;
        if(detail)
        {
            PlugBody(part.Tip,axis,up,!part.Plus,joined,part.Scale);
            return;
        }
        var mm=axis*(.001f*part.Scale);
        var p=part.Tip;
        Beam(part.Gland,p-mm*31,.0094f*part.Scale,Black,6);
        Beam(p-mm*31,p,.0079f*part.Scale,Trim,6);
        if(!joined && part.Plus)Beam(p,part.Nose,.004f*part.Scale,Black,6);
    }

    // The stiff body occupies the last part of the lead. A small straight
    // section enters the gland along its axis, including when the jacket sags.
    public static PlugPose LoosePose(Vector3 root,Vector3 tip,Vector3 outward,Vector3 normal,bool plus,float length,float scale)
    {
        if(length<1e-5f)return new(tip,outward,plus,1);
        scale=Math.Min(scale,Math.Max(.25f,length/.078f));
        var pull=PlugPose.Axis(tip-root,outward);
        var lateral=PlugPose.Axis(pull-normal*Vector3.Dot(pull,normal),outward);
        float slack=Math.Clamp((length-Vector3.Distance(root,tip))/.05f,0,1);
        // Aim the rigid end along the returning side of the slack loop.
        float turn=Math.Clamp((length-Vector3.Distance(root,tip))/Math.Max(length,.01f)*4,0,.98f);
        var across=Vector3.Cross(normal,lateral);
        var axis=PlugPose.Axis(Vector3.Lerp(pull,lateral*MathF.Cos(turn)-across*MathF.Sin(turn),slack),pull);
        if(Vector3.Distance(root,tip-axis*.06f*scale)>length-.06f*scale)axis=pull;
        return new(tip,axis,plus,scale);
    }
    public void LooseWire(PlugPose plug,Vector3 root,float length,Face deck,bool detail,
                          float extensionJunction=-1,IReadOnlyList<Vector3>? prefix=null,Unit? owner=null)
    {
        List<Vector3> path=prefix==null?[]:[..prefix];
        if(length>1e-5f)
        {
            float stiff=.060f*plug.Scale;
            var tail=plug.Tip-plug.Forward*stiff;
            if(length>=stiff)
            {
                Face? support=Vector3.Dot(tail-deck.Center,deck.N)>=0&&Vector3.Dot(root-deck.Center,deck.N)>=0?deck:null;
                path.AddRange(LeadPhysics.Hang(root,tail,length-stiff,support));
            }
            else path.Add(root);
            path.Add(plug.Gland+plug.Forward*.0006f);
        }
        else path.Add(root);
        bool markTip=plug.Plus && length>1e-5f;
        if(extensionJunction>=0)JoinedRun(path,[extensionJunction],deck.N,detail,plug.Scale,deck,plug.Plus,
            extensionJunction==0 && owner!=null?owner.Outward(owner.Plane(deck),plug.Plus):null,markFreeEnd:markTip);
        else Jacket(path,plug.Scale,detail,markEnd:markTip);
        Connector(plug,deck.N,false,detail);
        if(owner!=null && detail)Outlet(owner,owner.Plane(deck),plug.Plus,path);
    }

    void Jacket(List<Vector3> path,float scale,bool detail,bool markStart=false,bool markEnd=false)
    {
        if(path.Count<2)return;
        if(!detail && path.Count>12)
        {
            var sample=new List<Vector3>{path[0]};
            for(int i=3;i<path.Count-1;i+=3)sample.Add(path[i]);
            sample.Add(path[^1]);
            path=sample;
            WireTube(path,.0035f*scale,6);
        }
        else WireTube(path,.0035f*scale,14);
        if(markStart)PositiveSleeve(path,false,scale,detail);
        if(markEnd)PositiveSleeve(path,true,scale,detail);
    }

    // Split each run at the actual connector stations measured along the
    // slack curve. Trim the insulation to the two backs of each coupler.
    void JoinedRun(List<Vector3> path,float[] stations,Vector3 up,bool detail,float scale,Face? deck=null,bool positiveFirst=true,Vector3? fixedStart=null,Vector3? fixedEnd=null,bool markFreeEnd=false)
    {
        if(path.Count<2)return;
        var curve=new JointCurve(path);
        var s=curve.Stations;
        float flank=.05f*scale;
        var joints=stations.Select(d=>{
            var (at,axis,center)=curve.Coupler(fixedEnd!=null && d==stations[^1]?s[^1]:d,scale,deck,fixedStart,fixedEnd);
            Connector(new(center,axis,positiveFirst,scale),up,true,detail);
            Connector(new(center,-axis,!positiveFirst,scale),up,true,detail);
            return (at,axis,center);
        }).ToArray();
        for(int i=0;i<=joints.Length;i++)
        {
            float begin=i==0?0:joints[i-1].at+flank-.0004f;
            float end=i==joints.Length?s[^1]:joints[i].at-flank+.0004f;
            if(end<=begin)continue;
            float blend=Math.Min(.078f*scale,(end-begin)*.45f);
            var samples=new SortedSet<float>{begin,end};
            foreach(float d in s)if(d>begin && d<end)samples.Add(d);
            for(int k=1;k<9;k++)
            {
                if(i>0)samples.Add(begin+blend*k/9);
                if(i<joints.Length)samples.Add(end-blend*k/9);
            }
            var segment=new List<Vector3>();
            foreach(float d in samples)
            {
                var p=curve.At(d);
                int j=i>0 && d<begin+blend?i-1:i<joints.Length && d>end-blend?i:-1;
                if(j>=0)
                {
                    var q=joints[j];
                    float t=Math.Clamp((Math.Abs(d-q.at)-flank)/blend,0,1);
                    p=Vector3.Lerp(q.center+(d-q.at)*q.axis,p,t*t*(3-2*t));
                }
                segment.Add(p);
            }
            // Each coupling has exactly one positive jacket. Reverse the marked
            // side when a negative plug is dragged with an extension attached.
            Jacket(segment,scale,detail,markStart:i>0 && !positiveFirst,
                markEnd:i<joints.Length?positiveFirst:markFreeEnd);
        }
    }
    public void CableAssembly(Project p,Cable cable,bool detail,float scale)
    {
        var first=p.Units.First(u=>u.Id==cable.Positive);
        var deck=p.Surface(first);
        var lead=first.Module.LengthOf(true);
        if(cable.Extension>0)scale=Math.Min(scale,Math.Max(.3f,cable.Extension/.12f));
        var line=p.WirePath(cable);
        var last=p.Units.First(u=>u.Id==cable.Negative);
        var front=first.Plane(deck);
        var back=last.Plane(p.Surface(last));
        if(detail)
        {
            Outlet(first,front,true,line);
            Outlet(last,back,false,line,true);
        }
        JoinedRun(line,cable.Extension>0?[lead,lead+cable.Extension]:[lead],deck.N,detail,scale,
            last.RoofId==first.RoofId && last.Side==first.Side?deck:null,true,
            lead==0?first.Outward(front,true):null,last.Module.LengthOf(false)==0?last.Outward(back,false):null);
        foreach(var via in cable.Via)
        {
            var point=p.Position(via);
            var normal=p.Surface(via.RoofId,via.Side).N;
            Beam(point-normal*.015f,point+normal*.015f,.009f,Metal);
        }
    }

    // Fit a short moulded strain relief where this particular run leaves its
    // junction box. The seal follows the cable as the free end is dragged.
    public void Outlet(Unit u,Face f,bool plus,IReadOnlyList<Vector3> run,bool reverse=false)
    {
        if(run.Count<2 || u.Module.LengthOf(plus)==0)return;
        var root=u.Port(f,plus);
        var box=u.BoxPoint(f,Vector3.DistanceSquared(root,u.BoxPoint(f,0))<=
            Vector3.DistanceSquared(root,u.BoxPoint(f,u.BoxCount-1))?0:u.BoxCount-1);
        var x=u.Landscape?f.V:f.U;
        var y=u.Landscape?-f.U:f.V;
        float w=Math.Min(u.Module.Width*.21f,u.BoxCount==1?.15f:.074f)*.5f;
        float h=Math.Min(.066f,u.Module.Height*.12f)*.5f;
        Vector3 prev=root;
        for(int i=1;i<run.Count;i++)
        {
            var pos=run[reverse?run.Count-1-i:i];
            var a=pos-box;
            if(Math.Abs(Vector3.Dot(a,x))>=w || Math.Abs(Vector3.Dot(a,y))>=h)
            {
                var b=prev-box;
                var dir=PlugPose.Axis(pos-prev,x);
                float Exit(Vector3 basis,float half)
                {
                    float rate=Vector3.Dot(dir,basis);
                    return Math.Abs(rate)<1e-7f?float.PositiveInfinity:(MathF.CopySign(half,rate)-Vector3.Dot(b,basis))/rate;
                }
                float d=Math.Min(Exit(x,w),Exit(y,h));
                if(!float.IsFinite(d))break;
                var pt=prev+dir*d;
                Beam(pt-dir*.004f,pt+dir*.009f,.0072f,Black,12);
                Beam(pt+dir*.007f,pt+dir*.016f,.0056f,Trim,12);
                for(int k=0;k<3;k++)
                    Beam(pt+dir*(.008f+.003f*k),pt+dir*(.0096f+.003f*k),.0063f,Black,12);
                break;
            }
            prev=pos;
        }
    }

    void JunctionBody(Unit u,Face f,int index,bool detail)
    {
        var center=u.BoxPoint(f,index);
        var x=u.Landscape?f.V:f.U;
        var y=u.Landscape?-f.U:f.V;
        float w=Math.Min(u.Module.Width*.21f,u.BoxCount==1?.15f:.074f);
        float h=Math.Min(.066f,u.Module.Height*.12f);
        Box(center,x,y,f.N,w,h,.022f,Black,8);
        if(!detail)return;
        // Raised lid, gasket and moulded ribs remain visible in the wiring cutaway.
        foreach(int sign in new[]{-1,1})
        {
            var p=center+f.N*(.0118f*sign);
            Box(p,x,y,f.N,w*.93f,h*.93f,.002f,new(.23f),8);
            Box(p+f.N*(.0015f*sign),x,y,f.N,w*.86f,h*.85f,.0024f,new(.115f),8);
            for(int ix=-1;ix<=1;ix+=2)
            for(int iy=-1;iy<=1;iy+=2)
            {
                var z=p+x*(ix*w*.34f)+y*(iy*h*.34f)+f.N*(.0028f*sign);
                Beam(z,z+f.N*(.0008f*sign),.0028f,Trim,10);
                Box(z+f.N*(.0009f*sign),x,y,f.N,.0036f,.00065f,.0003f,Black,8);
            }
            for(int k=-1;k<=1;k++)
                Box(p+f.N*(.003f*sign)+y*(k*h*.14f),x,y,f.N,w*.5f,.0025f,.0018f,new(.18f),8);
        }
    }
}
