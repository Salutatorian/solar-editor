namespace SolarEditor;

// Top-down coordinates in metres, with positive Y toward the low edge.
record PlanPoint(float X,float Y);

partial record Roof
{
    public static string? OutlineIssue(IReadOnlyList<PlanPoint>? points) =>
        PlanPolygon.Check(points,out _,out _,out _);

    public static Roof FromOutline(int id,IEnumerable<PlanPoint> points,float pitch,float height,Finish finish,
                                   float thickness,float heading=180,float x=0,float z=0)
    {
        if(PlanPolygon.Check(points?.ToList(),out var ring,out var min,out var max) is string issue)
            throw new InvalidOperationException(issue);
        if(!float.IsFinite(pitch) || pitch is <0 or >80 || !float.IsFinite(height) || height<0 ||
           !float.IsFinite(thickness) || thickness is <.0001f or >3 || !float.IsFinite(heading) ||
           !float.IsFinite(x) || !float.IsFinite(z) || !Enum.IsDefined(finish))
            throw new InvalidOperationException("Check the roof height, slope, material and position.");
        var extent=max-min;
        var center=min+extent*.5f;
        return new(id,RoofStyle.Outline,x,z,extent.X,extent.Y,height,pitch,heading,finish,thickness,
            Outline:ring.Select(p=>new PlanPoint(p.X-center.X,p.Y-center.Y)).ToList());
    }

    // The saved list is a template. A width/depth edit scales it without mutating
    // the source polygon or accumulating rounding errors on successive resizes.
    public List<PlanPoint> PlanOutline() =>
        ScaledBoundary(Width,Depth).Select(p=>new PlanPoint(p.X,p.Y)).ToList();

    internal Vector2[] ScaledBoundary(float width,float depth)
    {
        if(Outline is not {Count:>=3})return [];
        int n=Outline.Count;
        if(Outline[0]==Outline[^1])n--;
        var result=new Vector2[n];
        Vector2 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
        for(int i=0;i<n;i++)
        {
            if(Outline[i] is not PlanPoint pt)return [];
            var p=new Vector2(pt.X,pt.Y);
            result[i]=p;
            min=Vector2.Min(min,p);
            max=Vector2.Max(max,p);
        }
        if(max.X<=min.X || max.Y<=min.Y)return [];
        var extent=max-min;
        var center=min+extent*.5f;
        var scale=new Vector2(width,depth)/extent;
        for(int i=0;i<n;i++)result[i]=(result[i]-center)*scale;
        return result;
    }
}

static class PlanPolygon
{
    // Do predicates in double precision even though the renderer stores floats.
    static double Cross(Vector2 a,Vector2 b,Vector2 p) =>
        ((double)b.X-a.X)*(p.Y-(double)a.Y)-((double)b.Y-a.Y)*(p.X-(double)a.X);

    static bool Intersects(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
    {
        if(Math.Max(a.X,b.X)<Math.Min(c.X,d.X) || Math.Max(c.X,d.X)<Math.Min(a.X,b.X) ||
           Math.Max(a.Y,b.Y)<Math.Min(c.Y,d.Y) || Math.Max(c.Y,d.Y)<Math.Min(a.Y,b.Y))return false;
        return Cross(a,b,c)*Cross(a,b,d)<=0 && Cross(c,d,a)*Cross(c,d,b)<=0;
    }

    public static string? Check(IReadOnlyList<PlanPoint>? input,out List<Vector2> ring,out Vector2 min,out Vector2 max)
    {
        ring=[];
        min=new(float.PositiveInfinity);
        max=new(float.NegativeInfinity);
        const string few="Draw at least three distinct roof corners.";
        if(input==null || input.Count<3)return few;
        int count=input.Count;
        if(input[0]==input[^1])count--;
        if(count<3)return few;
        for(int i=0;i<count;i++)
        {
            var p=input[i];
            if(p==null || !float.IsFinite(p.X) || !float.IsFinite(p.Y))return "Invalid roof corner.";
            var v=new Vector2(p.X,p.Y);
            min=Vector2.Min(min,v);
            max=Vector2.Max(max,v);
            ring.Add(v);
        }
        var size=max-min;
        if(size.X is <.5f or >500 || size.Y is <.5f or >500)
            return "The outline must measure 0.5 to 500 m across and deep.";
        for(int i=0;i<count;i++)
        {
            var a=ring[i];
            var b=ring[(i+1)%count];
            var c=ring[(i+2)%count];
            if(Vector2.DistanceSquared(a,b)<1e-10f)return "Two roof corners coincide.";
            if(Cross(a,b,c)==0 && Vector2.Dot(b-a,c-b)<0)return "A roof edge doubles back.";
            for(int j=i+2;j<count;j++)
            {
                if(i==0 && j==count-1)continue;
                if(Intersects(a,b,ring[j],ring[(j+1)%count]))
                    return "Roof edges cannot cross, overlap or touch another corner.";
            }
        }
        double twiceArea=0;
        for(int i=2;i<count;i++)twiceArea+=Cross(ring[0],ring[i-1],ring[i]);
        if(Math.Abs(twiceArea)<1e-7)return "The roof outline must enclose an area.";
        return null;
    }

    // A rectangle fits a simple polygon if its centre lies inside and no
    // boundary edge passes through its open interior. This also catches a
    // concave notch between two inside corners, even on the same side.
    public static bool Contains(Vector2[] ring,float x,float y,float width,float height)
    {
        if(ring.Length<3)return false;
        const double eps=.0001;
        double rx=width*.5-eps,ry=height*.5-eps;
        bool inside=false,boundary=false;
        var a=ring[^1];
        foreach(var b in ring)
        {
            double ax=a.X-(double)x,ay=a.Y-(double)y,bx=b.X-(double)x,by=b.Y-(double)y;
            double dx=bx-ax,dy=by-ay;
            if(rx>0 && ry>0 && Math.Min(ax,bx)<rx && Math.Max(ax,bx)>-rx &&
               Math.Min(ay,by)<ry && Math.Max(ay,by)>-ry &&
               Math.Abs(ax*dy-ay*dx)<rx*Math.Abs(dy)+ry*Math.Abs(dx))return false;
            if((ay>0)!=(by>0) && ax-ay*dx/dy>0)inside=!inside;
            double cross=ax*by-ay*bx;
            if(cross*cross<=eps*eps*(dx*dx+dy*dy) &&
               Math.Min(ax,bx)<=eps && Math.Max(ax,bx)>=-eps &&
               Math.Min(ay,by)<=eps && Math.Max(ay,by)>=-eps)boundary=true;
            a=b;
        }
        return inside || boundary;
    }
}

partial class Scene
{
    // Partition at every corner X. Within a strip the ordered crossings cannot
    // change, so each pair bounds one trapezoid or triangle, including inside a U.
    // Metal profiles add cuts to the same sweep and stop exactly at every edge.
    void OutlineDeck(Face f,Vector2[] ring,Vector3 shade,int material,Vector3 down)
    {
        if(ring.Length<3)return;
        var cuts=new SortedSet<float>(ring.Select(p=>p.X));
        var finish=f.Roof.Cover.Pattern;
        float pitch=finish switch {Finish.Corrugated=>.068f,Finish.Tin=>.19f,Finish.StandingSeam=>.445f,_=>0};
        int bays=pitch==0?0:(int)MathF.Ceiling(f.W/pitch);
        float step=bays>0?f.W/bays:0;
        float half=f.W*.5f;
        bool ripple=finish==Finish.Corrugated;
        float lip=finish==Finish.Tin?.012f:.006f;
        for(int i=0;i<bays;i++)
        {
            float x=i*step-half;
            if(ripple)
            {
                for(int j=0;j<8;j++)cuts.Add(x+j*step/8);
            }
            else if(i>0)
            {
                cuts.Add(x-lip-.003f);cuts.Add(x-lip);
                cuts.Add(x+lip);cuts.Add(x+lip+.003f);
            }
        }
        float Relief(float x)
        {
            if(bays==0)return 0;
            float index=(x+half)/step;
            if(ripple)return .009f*(1+MathF.Cos(index*MathF.Tau));
            float line=MathF.Round(index);
            if(line<1 || line>=bays)return 0;
            return Math.Clamp((lip+.003f-Math.Abs(index-line)*step)/.003f,0,1)*
                (finish==Finish.Tin?.018f:.034f);
        }
        Vector3 Surface(float x,float y,float height)=>f.Point(x,y)+Up*height;
        void Wall(Vector3 p,Vector3 q)
        {
            var outward=Vector3.Cross(q-p,-Up);
            if(outward.LengthSquared()<1e-14f)return;
            Quad(p,q,q-down,p-down,Vector3.Normalize(outward),shade*.76f);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Vector3 color,int kind)
        {
            int start=Vertices.Count;
            Vertices.Add(new(a,n,color,new(0,0),kind));
            Vertices.Add(new(b,n,color,new(0,1),kind));
            Vertices.Add(new(c,n,color,new(1,1),kind));
            Indices.Add(start);Indices.Add(start+1);Indices.Add(start+2);
        }

        var edges=new List<(Vector2 A,Vector2 B)>();
        double area=0;
        for(int i=0;i<ring.Length;i++)
        {
            var p=ring[i];var q=ring[(i+1)%ring.Length];
            area+=(double)p.X*q.Y-(double)p.Y*q.X;
            if(p.X!=q.X)edges.Add(p.X<q.X?(p,q):(q,p));
        }
        // Edges parallel to the sweep have no crossing and need their own end cap.
        for(int i=0;i<ring.Length;i++)
        {
            var p=ring[i];var q=ring[(i+1)%ring.Length];
            if(p.X!=q.X)continue;
            float z=Relief(p.X);
            var a=Surface(p.X,p.Y,z);var b=Surface(q.X,q.Y,z);
            if(area>0)Wall(a,b);else Wall(b,a);
        }
        static float Y(Vector2 a,Vector2 b,float x) => x==a.X?a.Y:x==b.X?b.Y:
            (float)(a.Y+(x-(double)a.X)*(b.Y-(double)a.Y)/(b.X-(double)a.X));
        List<(float Left,float Right)> crossings=[];
        float x0=cuts.Min;
        float z0=Relief(x0);
        foreach(float x1 in cuts)
        {
            if(x1<=x0)continue;
            float z1=Relief(x1);
            crossings.Clear();
            foreach(var (a,b) in edges)
                if(a.X<=x0 && b.X>=x1)crossings.Add((Y(a,b,x0),Y(a,b,x1)));
            crossings.Sort(static (a,b)=>((double)a.Left+a.Right).CompareTo((double)b.Left+b.Right));
            var normal=Vector3.Normalize(Vector3.Cross(f.V,f.U*(x1-x0)+Up*(z1-z0)));
            for(int i=1;i<crossings.Count;i+=2)
            {
                var north=crossings[i-1];var south=crossings[i];
                var a=Surface(x0,north.Left,z0);var b=Surface(x1,north.Right,z1);
                var c=Surface(x1,south.Right,z1);var d=Surface(x0,south.Left,z0);
                if(south.Left>north.Left)
                {
                    Triangle(a,d,c,normal,shade,material);
                    Triangle(a-down,c-down,d-down,-normal,Trim,0);
                }
                if(south.Right>north.Right)
                {
                    Triangle(a,c,b,normal,shade,material);
                    Triangle(a-down,b-down,c-down,-normal,Trim,0);
                }
                Wall(a,b);
                Wall(c,d);
            }
            x0=x1;z0=z1;
        }
    }
}
