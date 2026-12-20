namespace SolarEditor;

partial class Scene
{
    // Generic visual model. Reference profiles and contacts: Stäubli, Original MC4, pp. 6–7
    // https://www.staubli.com/content/dam/ecs/catalogs-brochures/RE/SOL-MC4-11014112-en.pdf#page=6
    // Dimensions below are illustrative millimetres, adapted to the editor's 50 mm lead termination.
    // Gender follows the contact. The male pin is inside the broad receiving housing.
    // Use the same tip and up, opposite forward vectors and matching scale for a mated pair.
    // Cable centre at tip - forward * (.050 * scale), cable radius .0035 * scale.
    public void SolarPlug(Vector3 tip, Vector3 forward, Vector3 up, bool male, bool mated, float scale=1)
    {
        PlugBody(tip,forward,up,male,mated,scale);
        // The inspector shows a straight length of jacket behind the gland.
        // In this simulation the socket is positive. Site sleeves follow the actual cable.
        if (male || !(scale>0) || !float.IsFinite(scale) || forward.LengthSquared()<1e-12f) return;
        var back=Vector3.Normalize(forward)*scale;
        PositiveSleeve([tip-back*.0496f,tip-back*.062f],false,scale,true);
    }

    // A short heat-shrink marker follows the jacket, even at a bend beside a coupling.
    // Only a real section of wire can carry one, so a fixed box outlet gets no marker.
    void PositiveSleeve(IReadOnlyList<Vector3> jacket,bool fromEnd,float scale,bool detail)
    {
        if (jacket.Count<2) return;
        // Jacket caps sit 0.4–0.6 mm inside the gland. Leave a small black margin.
        float near=.0006f+.001f*scale,far=near+.0078f*scale;
        var strip=new List<Vector3>(4);
        float walked=0;
        var p=fromEnd?jacket[^1]:jacket[0];
        for (int i=1;i<jacket.Count && walked<far;i++)
        {
            var q=fromEnd?jacket[^(i+1)]:jacket[i];
            float span=Vector3.Distance(p,q);
            if (span>1e-7f && walked+span>near)
            {
                if (strip.Count==0)strip.Add(Vector3.Lerp(p,q,Math.Clamp((near-walked)/span,0,1)));
                strip.Add(Vector3.Lerp(p,q,Math.Clamp((far-walked)/span,0,1)));
            }
            walked+=span;
            p=q;
        }
        if (strip.Count<2 || walked<near+.001f*scale)return;
        int start=Vertices.Count;
        WireTube(strip,.0039f*scale,detail?20:9);
        for(int i=start;i<Vertices.Count;i++)
            Vertices[i]=Vertices[i] with {Kind=11,Color=new Vector3(.79f,.055f,.045f)};
    }

    void PlugBody(Vector3 tip, Vector3 forward, Vector3 up, bool male, bool mated, float scale)
    {
        if (!(scale > 0) || !float.IsFinite(scale) || forward.LengthSquared() < 1e-12f) return;
        var axis = Vector3.Normalize(forward);
        var across = Vector3.Cross(up, axis);
        if (across.LengthSquared() < 1e-8f)
            across = Vector3.Cross(Math.Abs(axis.Y) < .9f ? Vector3.UnitY : Vector3.UnitX, axis);
        var right = Vector3.Normalize(across);
        var top = Vector3.Cross(axis, right);
        float mm = .001f * scale;
        Vector3 At(Vector3 local) => tip + (right*local.X + top*local.Y + axis*local.Z)*mm;
        var shell = new Vector3(.155f);
        var lip = new Vector3(.21f);
        var grip = new Vector3(.125f);
        var groove = new Vector3(.074f);
        var seal = new Vector3(.045f);
        var silver = new Vector3(.87f);
        var steel = new Vector3(.46f);
        const int resin=8, contact=9;

        // A signed axial profile. Returning toward the cable forms the bore wall.
        // Duplicate normals across changes of slope, interpolate around each circumference.
        void Turn(Vector3 color, int sides, int material, params (float z, float r)[] path)
        {
            for (int j=1; j<path.Length; j++)
            {
                var (z0,r0)=path[j-1];
                var (z1,r1)=path[j];
                var slope=Vector2.Normalize(new Vector2(z1-z0,r0-r1));
                int start=Vertices.Count;
                for (int i=0; i<sides; i++)
                {
                    var (s,c)=MathF.SinCos(MathF.Tau*i/sides);
                    var radial=right*c + top*s;
                    var n=radial*slope.X + axis*slope.Y;
                    float u=(float)i/sides;
                    Vertices.Add(new(tip+(radial*r0+axis*z0)*mm,n,color,new(u,0),material));
                    Vertices.Add(new(tip+(radial*r1+axis*z1)*mm,n,color,new(u,1),material));
                    int a=start+2*i, b=start+2*((i+1)%sides);
                    if (r0>0) { Indices.Add(a); Indices.Add(b); Indices.Add(b+1); }
                    if (r1>0) { Indices.Add(a); Indices.Add(b+1); Indices.Add(a+1); }
                }
            }
        }

        // Faceted features get their own face normals, calculated before conversion to metres.
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 color)
        {
            var n=Vector3.Normalize(Vector3.Cross(b-a,d-a));
            Quad(At(a),At(b),At(c),At(d),right*n.X+top*n.Y+axis*n.Z,color,resin);
        }

        // Gland lip, rear gasket and bevelled shoulder. The rubber opening fits the cable.
        Turn(seal,24,resin,(-49.92f,0),(-49.92f,3.5f),(-50,3.5f),(-50,4.6f),(-49.6f,4.95f),(-49.15f,4.95f));
        Turn(grip,24,resin,(-49.15f,4.95f),(-49.15f,6.5f),(-48.7f,7.55f),(-47.45f,8.8f));

        // Recessed longitudinal flutes with run-out ramps, turning into six spanner flats.
        Vector3 Nut(int ring,int step)
        {
            const int count=72;
            float angle=MathF.Tau*(step%count)/count;
            // The flutes subdivide each of the gland's 24 edges into three spans.
            float edge=step%3==0 ? 1 : MathF.Cos(MathF.PI/24)/MathF.Cos(MathF.PI/72);
            float recess=step%4 is 1 or 2 ? .53f : 0;
            float flat=8.15f/MathF.Cos(MathF.IEEERemainder(angle,MathF.PI/3));
            var (z,r)=ring switch
            {
                0 => (-47.45f,8.8f*edge),
                1 => (-46.65f,9.4f-recess),
                2 => (-37.4f,9.4f-recess),
                3 => (-36.75f,9.4f),
                4 => (-36.2f,flat),
                5 => (-33.2f,flat),
                6 => (-32.6f,7.99f),
                _ => (-32.6f,6.68f)
            };
            return new(MathF.Cos(angle)*r,MathF.Sin(angle)*r,z);
        }
        for (int j=0;j<7;j++)
        {
            int stride=j<4?1:3;
            for (int i=0;i<72;i+=stride)
                Face(Nut(j,i),Nut(j,i+stride),Nut(j+1,i+stride),Nut(j+1,i),
                    j==1 && i%4==1 ? groove : j==2 || j==5 ? lip : shell);
        }

        // Exposed thread crests in the small gap between cap and body.
        for(int i=0;i<3;i++)
        {
            float z=-32.6f+1.6f*i;
            Turn(grip,24,resin,(z,6.68f),(z+.57f,7.44f),(z+.91f,7.44f),(z+1.6f,6.68f));
        }
        Turn(shell,24,resin,(-27.8f,6.68f),(-27.8f,9.04f),(-27.45f,9.45f),(-25.6f,9.45f),
            (-25.15f,9.08f),(-25.15f,8.82f));

        // Bevelled mouldings. Rotate the opposite side by half a turn so winding is preserved.
        void Rib(float side,float offset,Vector3 color,params (float z,float halfWidth,float low,float high)[] stations)
        {
            Vector3 Corner(int j,int k)
            {
                var (z,w,lo,hi)=stations[j];
                const float cut=.18f;
                var (x,y)=(k%8) switch
                {
                    0=>(-w+cut,lo), 1=>(w-cut,lo), 2=>(w,lo+cut), 3=>(w,hi-cut),
                    4=>(w-cut,hi), 5=>(-w+cut,hi), 6=>(-w,hi-cut), _=>(-w,lo+cut)
                };
                return new(side*(offset+x),side*y,z);
            }
            int last=stations.Length-1;
            for (int j=0;j<last;j++)
            for (int k=0;k<8;k++)
                Face(Corner(j,k),Corner(j,k+1),Corner(j+1,k+1),Corner(j+1,k),color);
            for(int k=1;k<=5;k+=2)
            {
                Face(Corner(0,0),Corner(0,k+2),Corner(0,k+1),Corner(0,k),color);
                Face(Corner(last,0),Corner(last,k),Corner(last,k+1),Corner(last,k+2),color);
            }
        }

        if (male)
        {
            // Long shroud with a circular receiving bore and two open release windows.
            Turn(shell,24,resin,(-25.15f,8.82f),(-22.9f,8.82f),(-20.5f,6.13f),(-.55f,6.13f),(0,5.86f));
            if (!mated)
            {
                Turn(lip,24,resin,(0,5.86f),(0,5.32f),(-.5f,4.98f));
                Turn(groove,24,resin,(-.5f,4.98f),(-22.4f,4.98f),(-22.4f,2.5f),(-21.4f,2.5f),(-21.4f,1.93f));
                // Recessed rolled pin, with a bright rounded mouth and dark hollow centre.
                Turn(silver,24,contact,(-21.4f,1.93f),(-6.25f,1.93f),(-5.94f,1.78f),(-5.84f,1.52f),
                    (-5.84f,1.29f),(-6.08f,1.13f));
                Turn(steel,24,contact,(-6.08f,1.13f),(-15.5f,1.13f),(-15.5f,0));
            }
            for(int i=0;i<2;i++)
            {
                float side=Sign(i);
                for(int k=0;k<2;k++)
                    Rib(side,3.85f*Sign(k),shell,(-24.5f,.93f,4.2f,7.6f),(-20.5f,.93f,4.2f,8.88f),
                        (-6.1f,.93f,4.2f,8.88f),(-5.1f,.93f,4.2f,9.47f),(-.42f,.93f,4.2f,9.47f),(0,.8f,4.47f,9.21f));
                Rib(side,0,shell,(-24.7f,3.05f,5.1f,7.5f),(-20.6f,3.05f,5.1f,9.12f),(-17.2f,3.05f,5.1f,9.12f),
                    (-16.45f,3.05f,5.1f,8.4f));
                // Bridge underside is clear of the spring arm, leaving a real rectangular opening.
                Rib(side,0,lip,(-5.35f,3.18f,8.13f,9.17f),(-5.05f,3.18f,8.13f,9.5f),
                    (-.52f,3.18f,8.13f,9.5f),(0,3.18f,8.47f,9.24f));
            }
        }
        else
        {
            Turn(shell,24,resin,(-25.15f,8.82f),(-22.7f,8.82f),(-21.7f,8.18f),(-7,8.18f),
                (-6.4f,8.68f),(-4.1f,8.68f),(-2.9f,7.87f),(-.75f,7.87f),(-.3f,7.47f),(-.3f,5.86f),(0,5.86f));
            for(int i=0;i<2;i++)
            {
                float side=Sign(i);
                // A broad root narrows into a spring, then rises to a ramped locking tooth.
                float lift=mated?0:.52f;
                Rib(side,0,shell,(-8,3.65f,5.9f,8.08f),(-5,3.65f,5.9f,9.25f),
                    (-2.25f,2.48f,6.27f,7.84f),(-.24f,2.48f,6.27f,7.84f),(5.72f,2.44f,6.52f+lift,7.94f+lift),
                    (5.93f,2.44f,6.52f+lift,9.4f+lift),(7.25f,2.44f,6.54f+lift,9.4f+lift),
                    (11.8f,2.18f,6.62f+lift,7.38f+lift));
            }
            if (!mated)
            {
                // Insulated socket barrel, compressible sealing ring, then the flared sleeve inside.
                Turn(grip,24,resin,(0,5.86f),(0,4.28f),(1.74f,4.28f),(1.74f,3.95f),
                    (3.86f,3.95f),(3.86f,4.28f),(20.47f,4.28f),(21,3.96f));
                Turn(seal,24,resin,(1.74f,4.11f),(1.88f,4.64f),(2.34f,4.95f),(3.15f,4.95f),(3.7f,4.65f),(3.86f,4.11f));
                Turn(lip,24,resin,(21,3.96f),(21,3.21f),(20.55f,2.84f));
                Turn(groove,24,resin,(20.55f,2.84f),(17.31f,2.84f),(17.31f,2.56f));
                Turn(silver,24,contact,(17.31f,2.56f),(17.31f,2.29f),(16.88f,2.02f),(13.6f,2.02f));
                Turn(steel,24,contact,(13.6f,2.02f),(4.6f,2.02f),(4.6f,0));
            }
        }
    }
}
