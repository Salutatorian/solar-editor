namespace SolarEditor;

partial class Scene
{
    // The section drawings use millimetres. Convert vertices once at the mesh boundary.
    static Vector3 RailPoint(float x, float y, float z) => new Vector3(x, y, z) * .001f;
    static readonly Vector3 RailAluminum = new(.73f), RailCut = new(.88f), RailSteel = new(.51f);

    public void PreviewRail(Vector3 baseCenter, float length)
    {
        // A 45 x 40 extrusion. The upper slot is 12 wide over a 25 wide nut race.
        void Section(Vector3 shade, params (float Z, float Y)[] outline) =>
            RailPrism(baseCenter, Vector3.UnitX, Vector3.UnitZ, length, shade, outline);

        Section(RailAluminum, (-22.5f, .8f), (-21.7f, 0), (21.7f, 0), (22.5f, .8f),
            (22.5f, 2.2f), (-22.5f, 2.2f));
        Section(new(.57f), (-20.5f, 23.2f), (20.5f, 23.2f), (20.5f, 25.4f), (-20.5f, 25.4f));
        foreach (float s in new[] { -1f, 1f })
        {
            // Side returns form shallow accessory channels and leave the sawn ends open.
            Section(RailAluminum, (s*20.5f, 2.2f), (s*22.5f, 2.2f), (s*22.5f, 8.8f),
                (s*21.9f, 9.4f), (s*20.5f, 9.4f));
            Section(RailAluminum, (s*20.5f, 17), (s*21.6f, 17), (s*22.1f, 17.6f),
                (s*22.1f, 36), (s*20.5f, 36));
            Section(new(.52f), (s*12.5f, 2.2f), (s*14.5f, 2.2f), (s*14.5f, 23.2f), (s*12.5f, 23.2f));
            Section(new(.56f), (s*12.5f, 25.4f), (s*14.5f, 25.4f), (s*14.5f, 36), (s*12.5f, 36));
            foreach (float y in new[] { 5f, 19.4f })
                Section(new(.63f), (s*14.5f, y), (s*20.5f, y), (s*20.5f, y+2), (s*14.5f, y+2));

            Section(RailAluminum, (s*6, 36), (s*22.5f, 36), (s*22.5f, 39.3f), (s*21.8f, 40),
                (s*6.7f, 40), (s*6, 39.3f));
            // The closed sidewall is relieved between longitudinal grip ridges.
            foreach (float y in new[] { 27f, 30f, 33f })
                Section(new(.62f), (s*22.1f, y-.45f), (s*22.1f, y+.45f), (s*22.5f, y));
        }
    }

    public void RailGeometry(string part, bool installed, float closure)
    {
        bool clamp = part is "Mid clamp" or "End clamp";
        bool end = part == "End clamp";
        if (part == "Rail" || installed)
            PreviewRail(Vector3.Zero, part == "Rail" ? .21f : clamp ? .186f : .12f);
        if (part == "Rail" && !installed) return;

        // A 1.25 mm thread translates the cap screw through a fixed, captive nut.
        float travel = Math.Clamp(closure, 0, 1) * 6.5f;
        float lift = 6.5f - travel;
        RailNut();
        if (clamp)
        {
            if (installed)
            {
                RailModuleEdge(1);
                if (!end) RailModuleEdge(-1);
            }
            RailClamp(end, lift);
            RailBolt(75 + lift, 49, travel);
        }
        else
        {
            if (installed)
            {
                RailPlate(40, 45, 22, 19, RailAluminum);
                RailAcross(38, RailAluminum, (-22, 45), (-17, 45), (-17, 64),
                    (-17.7f, 65), (-21.3f, 65), (-22, 64));
            }
            RailBolt(45 + lift, 19, travel);
        }
    }

    void RailNut()
    {
        RailPlate(29, 35.6f, 8.5f, 11.9f, RailSteel);
        RailLathe(new(.46f), (5.5f, 35.6f), (5.5f, 38.5f), (5, 39), (4.15f, 39), (4.15f, 35.6f));
        // Fine teeth on the shoulders bear against the underside of the slot lips.
        foreach (float s in new[] { -1f, 1f })
        for (int i=0; i<5; i++)
        {
            float z = s * (6.9f + i);
            RailPrism(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, .014f, new(.66f),
                (z-.45f,35.6f), (z+.45f,35.6f), (z,36));
        }
    }

    void RailClamp(bool end, float lift)
    {
        // The lower washer bridges the slot and carries the ground end of the spring.
        RailLathe(new(.41f), (4.2f,40), (9,40), (9.3f,40.3f), (9.3f,41.2f), (9,41.5f), (4.2f,41.5f), (4.2f,40));
        RailSpring(41.5f, 70 + lift);
        RailPlate(70 + lift, 75 + lift, 8.6f, 20, RailAluminum);
        void Section(params (float X, float Y)[] outline) =>
            RailPrism(Up * (lift * .001f), Vector3.UnitZ, Vector3.UnitX, .04f, RailAluminum, outline);

        foreach (float s in new[] { -1f, 1f })
        {
            if (end && s < 0)
            {
                // A return leg provides the second bearing surface on the rail.
                Section((-12.6f,43), (-8.6f,43), (-8.6f,75), (-11.6f,75), (-12.6f,74));
                Section((-21,40), (-8.6f,40), (-8.6f,43), (-20,43), (-21,42));
                continue;
            }
            Section((s*8.6f,70), (s*10.5f,70), (s*10.5f,75.5f), (s*8.6f,79.5f));
            Section((s*8.6f,79.5f), (s*10.5f,75.5f), (s*24.5f,75.5f),
                (s*24.5f,78.2f), (s*23.7f,79), (s*10,79.5f));
            for (int i=0;i<7;i++)
            {
                float x = s*(12.1f + i*1.85f);
                Section((x-.74f,75.5f), (x,75), (x+.74f,75.5f));
            }
        }
    }

    void RailModuleEdge(float s)
    {
        // Cropped 35 mm hollow frame section with glazing rebate and silicone beads.
        Vector3 frame = new(.205f);
        void Rib(float left, float right, float bottom, float top, Vector3 color) =>
            RailAcross(116, color, (s*left,bottom), (s*right,bottom), (s*right,top), (s*left,top));
        Rib(11, 39, 40, 41.7f, frame);
        Rib(11, 12.8f, 41.7f, 73.4f, frame);
        Rib(25, 26.6f, 41.7f, 67, frame);
        Rib(12.8f, 30, 67, 68.5f, frame);
        Rib(20, 21.6f, 68.5f, 73.4f, frame);
        Rib(21.6f, 30, 68.5f, 69, new(.09f));
        Rib(21.6f, 30, 73, 73.4f, new(.09f));
        RailAcross(116, frame, (s*11,73.4f), (s*30,73.4f), (s*30,74.55f),
            (s*29.55f,75), (s*11.45f,75), (s*11,74.55f));

        Rib(21.6f, 87, 69, 73, new(.115f));
        // A fragment of two cells, with a bus ribbon and narrow printed fingers.
        for (int i=0; i<2; i++)
        {
            float z = Sign(i)*29.5f;
            Box(RailPoint(s*58.6f,73.04f,z), Vector3.UnitX, Vector3.UnitZ, Up,
                .055f, .057f, .00008f, new(.17f + i*.018f));
            for (int j=-2; j<=2; j++)
                Box(RailPoint(s*58.6f,73.12f,z+j*12), Vector3.UnitX, Vector3.UnitZ, Up,
                    .0548f, .00045f, .00008f, new(.46f));
        }
        Rib(51, 51.6f, 73.08f, 73.18f, new(.59f));
        Rib(76, 76.6f, 73.08f, 73.18f, new(.59f));
    }

    void RailBolt(float seat, float length, float travel)
    {
        float head = seat + 1.5f;
        float tip = head - length;
        const float pitch = 1.25f;
        float rotation = MathF.Tau * travel / pitch;
        RailLathe(new(.58f), (4.2f,seat), (7.7f,seat), (8,seat+.3f), (8,head-.3f),
            (7.7f,head), (4.2f,head), (4.2f,seat));
        RailLathe(RailSteel, (0,tip), (2.9f,tip), (3.35f,tip+.5f), (3.35f,tip+16),
            (3.9f,tip+16.6f), (3.9f,head), (6.1f,head), (6.5f,head+.4f), (6.5f,head+7.4f),
            (5.9f,head+8));
        // Helical flanks continue through the nut. Translation and phase share one pitch.
        Vector3 Thread(float t, float radius, float dy) =>
            RailPolar(radius, tip+.85f+t*pitch+dy, rotation-MathF.Tau*t);
        for(int i=0;i<12*28;i++)
        {
            float t = i/28f, next = (i+1)/28f;
            var crest = Thread(t,4,0);
            var end = Thread(next,4,0);
            for (int side=0;side<2;side++)
            {
                float sign=Sign(side);
                var root = Thread(t,3.34f,sign*.45f);
                var normal = sign * Vector3.Normalize(Vector3.Cross(end-crest,root-crest));
                Quad(crest,end,Thread(next,3.34f,sign*.45f),root,normal,new(.66f));
            }
        }
        // A blind hex drive with a chamfered mouth and recessed floor.
        float top = head+8;
        Vector3 Socket(int i, float depth)
        {
            int edge = i/8;
            float a = rotation + edge*MathF.Tau/6;
            float radius = depth==0 ? 3.85f : 3.47f;
            return Vector3.Lerp(RailPolar(radius, top-depth, a),
                RailPolar(radius, top-depth, a+MathF.Tau/6), (i%8)/8f);
        }
        for (int i=0; i<48; i++)
        {
            float a = rotation+i*MathF.Tau/48;
            float b = rotation+(i+1)*MathF.Tau/48;
            var inner = -Vector3.Normalize(RailPolar(1,0,rotation+(i/8+.5f)*MathF.Tau/6));
            Quad(RailPolar(5.9f,top,a), RailPolar(5.9f,top,b), Socket(i+1,0), Socket(i,0), Up, new(.69f));
            Quad(Socket(i,0), Socket(i+1,0), Socket(i+1,.38f), Socket(i,.38f),
                Vector3.Normalize(inner+Up), RailCut);
            Quad(Socket(i,.38f), Socket(i+1,.38f), Socket(i+1,4.6f), Socket(i,4.6f), inner, new(.245f));
            RailTriangle(Up*((top-4.6f)*.001f), Socket(i,4.6f), Socket(i+1,4.6f), Up, new(.082f));
        }
    }

    void RailSpring(float lower, float upper)
    {
        const int sides=10, steps=8*32;
        const float radius=6.2f, wire=.86f;
        int start = Vertices.Count;
        for(int i=0;i<=steps;i++)
        {
            float angle = i*MathF.Tau/32;
            // Closed end turns sit flat against the bearing faces.
            float y = lower+wire+(upper-lower-2*wire)*Math.Clamp((i-16f)/(steps-32),0,1);
            var radial = new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));
            var center = Up*(y*.001f)+radial*(radius*.001f);
            float pitch = i<16 || i>steps-16 ? 0 : (upper-lower-2*wire)/7;
            var tangent = Vector3.Normalize(Vector3.Cross(radial,Up)*(radius*MathF.Tau)+Up*pitch);
            var axis = Vector3.Cross(tangent,radial);
            for (int j=0;j<sides;j++)
            {
                float a = MathF.Tau*j/sides;
                var normal = radial*MathF.Cos(a)+axis*MathF.Sin(a);
                var point = center+normal*(wire*.001f);
                Vertices.Add(new(point,normal,new(.44f),Vector2.Zero,0));
                if (i==0) continue;
                int p=start+i*sides+j;
                int q=start+i*sides+(j+1)%sides;
                Indices.Add(p-sides); Indices.Add(q-sides); Indices.Add(q);
                Indices.Add(q); Indices.Add(p); Indices.Add(p-sides);
            }
        }
        for (int end=0;end<2;end++)
        {
            int first=start+steps*sides*end;
            var center=RailPoint(radius,end==0 ? lower+wire : upper-wire,0);
            for(int j=0;j<sides;j++)
                RailTriangle(center,Vertices[first+j].Point,Vertices[first+(j+1)%sides].Point,
                    Vector3.UnitZ*Sign(end),RailSteel);
        }
    }

    // Chamfered rectangular stock with a through-bore. Sample its perimeter so the
    // bore, top, bottom and chamfered corners share the same boundary.
    void RailPlate(float bottom, float top, float x, float z, Vector3 color)
    {
        const int sides=48;
        Vector3 Edge(int i, float y)
        {
            float a=i*MathF.Tau/sides;
            var dir=new Vector3(MathF.Cos(a),0,MathF.Sin(a));
            float dx=Math.Abs(dir.X), dz=Math.Abs(dir.Z);
            float r=Math.Min(Math.Min(x/dx,z/dz), (x+z-1.3f)/(dx+dz));
            return dir*(r*.001f) + Up*(y*.001f);
        }
        for (int i=0;i<sides;i++)
        {
            float a=i*MathF.Tau/sides, b=(i+1)*MathF.Tau/sides;
            var lower=Edge(i,bottom); var next=Edge(i+1,bottom);
            var upper=Edge(i,top); var end=Edge(i+1,top);
            Quad(lower,next,end,upper,Vector3.Normalize(Vector3.Cross(Up,next-lower)),color);
            Quad(upper,end,RailPolar(4.15f,top,b),RailPolar(4.15f,top,a),Up,color);
            Quad(lower,next,RailPolar(4.15f,bottom,b),RailPolar(4.15f,bottom,a),-Up,color);
            Quad(RailPolar(4.15f,bottom,a),RailPolar(4.15f,bottom,b),
                RailPolar(4.15f,top,b),RailPolar(4.15f,top,a),
                Vector3.Normalize(RailPolar(-1,0,(a+b)*.5f)),new(.27f));
        }
    }

    static Vector3 RailPolar(float radius, float y, float angle) =>
        RailPoint(radius*MathF.Cos(angle), y, radius*MathF.Sin(angle));

    void RailLathe(Vector3 shade, params (float R, float Y)[] profile)
    {
        for (int i=1; i<profile.Length; i++)
        {
            var (r0,y0)=profile[i-1];
            var (r1,y1)=profile[i];
            for (int k=0; k<48; k++)
            {
                float a = k*MathF.Tau/48, b = (k+1)*MathF.Tau/48;
                var normal=Vector3.Normalize(RailPolar(y1-y0, r0-r1, (a+b)*.5f));
                if (r0==0)
                    RailTriangle(RailPolar(0,y0,a),RailPolar(r1,y1,a),RailPolar(r1,y1,b),normal,shade);
                else
                    Quad(RailPolar(r0,y0,a),RailPolar(r0,y0,b),RailPolar(r1,y1,b),RailPolar(r1,y1,a),normal,shade);
            }
        }
    }

    void RailAcross(float depth, Vector3 color, params (float X,float Y)[] profile) =>
        RailPrism(Vector3.Zero,Vector3.UnitZ,Vector3.UnitX,depth*.001f,color,profile);

    // Convex extrusion with a separate material on the profile's two cut faces.
    void RailPrism(Vector3 center, Vector3 along, Vector3 across, float length, Vector3 color,
                   params (float X,float Y)[] profile)
    {
        var half = along*(length/2);
        Vector3 Point(int i) => center+(across*profile[i].X+Up*profile[i].Y)*.001f;
        var middle = Vector3.Zero;
        for(int i=0;i<profile.Length;i++) middle += Point(i);
        middle /= profile.Length;
        for (int i=0;i<profile.Length;i++)
        {
            var p=Point(i);
            var q=Point((i+1)%profile.Length);
            var normal=Vector3.Normalize(Vector3.Cross(along,q-p));
            if(Vector3.Dot(p-middle,normal)<0) normal=-normal;
            Quad(p-half,q-half,q+half,p+half,normal,color);
            if (i==0 || i+1==profile.Length) continue;
            var cut=color*1.08f;
            RailTriangle(Point(0)+half,p+half,q+half,along,cut);
            RailTriangle(Point(0)-half,p-half,q-half,-along,cut);
        }
    }

    void RailTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector3 color)
    {
        int k=Vertices.Count;
        Vertices.Add(new(a,n,color,Vector2.Zero,0));
        Vertices.Add(new(b,n,color,Vector2.Zero,0));
        Vertices.Add(new(c,n,color,Vector2.Zero,0));
        Indices.Add(k); Indices.Add(k+1); Indices.Add(k+2);
    }
}
