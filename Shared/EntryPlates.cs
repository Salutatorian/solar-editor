namespace SolarEditor;

// One layout drives BOTH the holes in the sheet metal and the conductor paths.
// Hole sizes and assignments are simulation geometry, not a drilling template.
readonly record struct CableEntry(int Port,Vector3 Center,float Bore,float Offset,int Side,float DepthOffset=0,float SeparationLimit=float.PositiveInfinity)
{
    public Vector3 Axis=>Vector3.UnitY*Side;
    public Vector3 Lane=>Center+new Vector3(Offset,0,DepthOffset);
    public float Clearance=>Math.Min(SeparationLimit,Bore-MathF.Sqrt(Offset*Offset+DepthOffset*DepthOffset));
    static readonly System.Collections.Concurrent.ConcurrentDictionary<DeviceSpec,CableEntry[]> cache=new();
    public static CableEntry[] For(DeviceSpec s)=>cache.GetOrAdd(s,Create);
    static CableEntry[] Create(DeviceSpec s)
    {
        if(s.Ports.Length==0 || s.Style is "micro" or "pv-box" or "metered-box" or "wall-outlet" ||
            s.Kind is not (DeviceKind.Feed or DeviceKind.Inverter))return [];
        float w=.001f*s.WidthMm,h=.001f*s.HeightMm,d=.001f*s.DepthMm;
        // Several independent conductors enter one circular gland. Both the
        // visible plate and the jacket solver use these same offsets.
        if(PlugFit.Service(s))
        {
            var center=new Vector3(0,-h*.5f+.005f,.318f*d);
            // A rotated square keeps sockets in left-to-right order while
            // giving each conductor a distinct silhouette in front view.
            float a=.00875f,b=.0025f;
            float bore=d*.111f;
            return [new(0,center,bore,-a,-1, b,.00625f),new(1,center,bore,-b,-1,-a,.00625f),
                    new(2,center,bore, b,-1, a,.00625f),new(3,center,bore, a,-1,-b,.00625f)];
        }
        if(s.Style=="portable-box")
        {
            var center=new Vector3(-.284f*w,-h*.5f+.005f,.318f*d);
            return [new(0,center,.0096f,-.0046f,-1,-.00265f,.0043f),
                    new(1,center,.0096f,0,-1,.0053f,.0043f),
                    new(2,center,.0096f,.0046f,-1,-.00265f,.0043f)];
        }
        var entries=new CableEntry[s.Ports.Length];
        var ids=Enumerable.Range(0,entries.Length).OrderBy(i=>Scene.TerminalPoint(s,Vector3.Zero,i).X);
        foreach(int side in new[]{-1,1})
        {
            bool Upper(int i)=>s.Style=="combiner" && s.Ports[i].StartsWith("PV");
            var row=ids.Where(i=>Upper(i)==(side==1)).ToArray();
            if(row.Length==0)continue;
            bool xp=s.Id=="inv-eg4-6000xp";
            int[][] groups=xp?[[14,0],[1],[2,3,12],[4,5],[6,7,13],[8,9],[10,11]]:row.Select(i=>new[]{i}).ToArray();
            float pitch=(xp?.7744f:.88f)*w/groups.Length;
            for(int k=0;k<groups.Length;k++)
            {
                int[] g=groups[k];
                float bore=xp?(g.Length==1?.011f:g.Length==2?.012f:.014f):Math.Min(.013f,Math.Min(.365f*pitch,d*.09f));
                float x=(k-(groups.Length-1)*.5f)*pitch;
                float z=xp?.326f*d:.33f*d;
                var center=new Vector3(x,side*(.5f*h-.005f),z);
                for(int i=0;i<g.Length;i++)
                    entries[g[i]]=new(g[i],center,bore,(i-(g.Length-1)*.5f)*2*bore/g.Length,side);
            }
        }
        return entries;
    }
}

partial class Scene
{
    void EntryPlates(DeviceSpec spec,Vector3 center)
    {
        float width=.00094f*spec.WidthMm,depth=spec.DepthMm*.001f;
        if(spec.Id=="inv-eg4-6000xp")width*=.88f;
        var x=Vector3.UnitX;var z=Vector3.UnitZ;
        var metal=new Vector3(.168f);
        foreach(var row in CableEntry.For(spec).DistinctBy(e=>e.Center).GroupBy(e=>e.Side))
        {
            var holes=row.OrderBy(e=>e.Center.X).ToArray();
            for(int k=0;k<holes.Length;k++)
            {
                var e=holes[k];var c=center+e.Center;var n=e.Axis;
                float l=k==0?-width/2:(holes[k-1].Center.X+e.Center.X)/2;
                float r=k==holes.Length-1?width/2:(holes[k+1].Center.X+e.Center.X)/2;
                float rear=depth*.185f,front=depth*.454f;
                float radius=e.Bore,half=radius*1.062f;
                void Strip(float a,float b,float p,float q)
                {
                    if(b<=a||q<=p)return;
                    Box(center+x*((a+b)/2)+Up*e.Center.Y+z*((p+q)/2),x,Up,z,b-a,.003f,q-p,metal);
                }
                float left=e.Center.X-half,right=e.Center.X+half;
                Strip(l,left,rear,front);Strip(right,r,rear,front);
                Strip(left,right,rear,e.Center.Z-half);Strip(left,right,e.Center.Z+half,front);
                // Cut the plate into an open annulus. The ferrule has an actual inner wall.
                const int sides=24;
                Vector3 U(int i)
                {
                    var (s,co)=MathF.SinCos(i*MathF.Tau/sides);
                    return x*co+z*s;
                }
                Vector3 Square(Vector3 v)=>v*(half/Math.Max(Math.Abs(v.X),Math.Abs(v.Z)));
                for(int i=0;i<sides;i++)
                {
                    var a=U(i);var b=U(i+1);var outwards=Vector3.Normalize(a+b);
                    foreach(int sign in new[]{-1,1})
                    {
                        var p=c+n*(sign*.0015f);
                        Quad(p+a*radius,p+b*radius,p+Square(b),p+Square(a),n*sign,metal);
                    }
                    void Band(float z0,float r0,float z1,float r1,Vector3 normal,Vector3 paint)
                    {
                        var p=c+n*z0;var q=c+n*z1;
                        Quad(p+a*r0,p+b*r0,q+b*r1,q+a*r1,normal,paint);
                    }
                    float ro=radius*1.18f;
                    Band(-.002f,radius,.0048f,radius,-outwards,Black);
                    Band(.0015f,ro,.0042f,ro,outwards,Trim);
                    Band(.0042f,ro,.005f,ro-.00065f,Vector3.Normalize(outwards+n),Metal);
                    Band(.005f,ro-.00065f,.0048f,radius,n,Black);
                    Band(-.0015f,ro,-.002f,radius,-n,Trim);
                }
            }
        }
    }
}
