namespace SolarEditor;

static class Workshop
{
    public const float HeaterWatts=1500,ToolWatts=200;
    public static readonly DeviceSpec Heater=new("vornado-vh2",DeviceKind.Appliance,"Vornado","VH2 · space heater",
        299.72f,302.26f,241.3f,"appliance",["PLUG"],"120 V · 750 W low / 1,500 W high · polarized plug",
        "https://vornado.com/products/vh2-whole-room-heater",
        "6 ft cord. Select low or high heat. The thermostat, automatic shutoff and fan control are visual only.",
        Photo:"https://vornado.com/cdn/shop/files/VH2_Hero.jpg?crop=center&height=645&v=1744838505&width=645");
    public static readonly DeviceSpec Tool=new("makita-bo4556",DeviceKind.Appliance,"Makita","BO4556 · finishing sander",
        112,141,131,"appliance",["PLUG"],"120 V · 2 A · estimated 200 W running",
        "https://makitatools.com/products/details/BO4556",
        "The 200 W estimate uses Makita Singapore’s BO4556 continuous input rating. U.S. demand varies with load. Dust bag removed.",
        Estimated:true,Photo:"https://cdn.makitatools.com/apps/cms/doc/prod/BO4/40ae6f86-814e-4535-862d-ef34d0511680_BO4556_FE.pdf");

    // All points are in mm from the displayed envelope centre, +Z facing out.
    public static readonly Vector3 HeaterEnd=new(122,-130,117),ToolEnd=new(49,2,64);
    public static readonly Vector3 HeaterSwitch=new(0,114,97),ToolSwitch=new(0,39,47);
    internal static readonly Matrix4x4 Slope=Matrix4x4.CreateRotationX(-1.015f);
    internal static readonly Vector3 HeatKey=new(-29,49,0);
    public static readonly Vector3 HeatSwitch=HeaterSwitch+Vector3.Transform(HeatKey,Slope);
}

partial class Scene
{
    sealed partial class DeviceMesh
    {
        // A sequence of superellipses forms the moulded shells. The final
        // parameter grades from an ellipse (1) to a rounded rectangle (<1).
        readonly record struct Profile(float At,float A,float B,float Offset=0,float Shape=1)
        {
            public float Across(float y)=>A*MathF.Pow(MathF.Max(0,1-MathF.Pow(MathF.Abs(y-Offset)/B,2/Shape)),Shape/2);
        }
        void Mould(Vector3 origin,Vector3 u,Vector3 v,Vector3 color,params Profile[] profile)
        {
            const int steps=48;
            var axis=Vector3.Cross(u,v);
            int start=scene.Vertices.Count;
            Vector3 Center(Profile row)=>origin+axis*row.At+v*row.Offset;
            Span<Vector3> rim=stackalloc Vector3[steps];
            for(int j=0;j<profile.Length;j++){
                var row=profile[j];var p=Center(row);
                for(int i=0;i<steps;i++){
                    var (s,c)=MathF.SinCos(MathF.Tau*i/steps);
                    float stretch=MathF.Pow(MathF.Pow(MathF.Abs(c),2/row.Shape)+MathF.Pow(MathF.Abs(s),2/row.Shape),-row.Shape/2);
                    rim[i]=stretch*(u*(row.A*c)+v*(row.B*s));
                    scene.Vertices.Add(new(p+rim[i],axis,color,default,11));
                }
                if(j==0)Cap(p,rim,-axis,color,true);
                if(j==profile.Length-1)Cap(p,rim,axis,color);
            }
            int Vertex(int j,int i)=>start+j*steps+(j==0?0:steps+1)+(i+steps)%steps;
            Vector3 P(int j,int i)=>scene.Vertices[Vertex(j,i)].Point;
            for(int j=0;j<profile.Length;j++)
            for(int i=0;i<steps;i++){
                var tangent=P(j,i+1)-P(j,i-1);
                var along=P(Math.Min(j+1,profile.Length-1),i)-P(Math.Max(0,j-1),i);
                int a=Vertex(j,i);
                var n=Vector3.Normalize(Vector3.Cross(tangent,along));
                scene.Vertices[a]=scene.Vertices[a] with {Normal=n};
                if(j==0)continue;
                int b=Vertex(j,i+1),c=Vertex(j-1,i+1),d=Vertex(j-1,i);
                scene.Indices.Add(d);scene.Indices.Add(c);scene.Indices.Add(a);
                scene.Indices.Add(a);scene.Indices.Add(c);scene.Indices.Add(b);
            }
        }

        public void SpaceHeater()
        {
            var linen=new Vector3(.927f,.917f,.870f);
            var back=new Profile(-87,128,123,-20,.64f);
            var flank=new Profile(-48,142,134,-10,.63f);
            Mould(Vector3.Zero,X,Y,linen,
                new(-111,101,101,-35,.74f),new(-105,112,113,-29,.71f),
                back,flank,
                new(-10,149,139,-6,.65f),new(30,149.8f,136,-8,.66f),
                new(58,146,130,-12,.71f),new(76,137,124,-13,.81f),new(82,124,115,-13,.91f));
            // Rear intake and moulded reliefs.
            var rear=new Vector3(0,-33,-112);
            Disc(rear+Z,85,4,Graphite,48);
            for(int i=-12;i<=12;i++){
                float y=6.5f*i,half=MathF.Sqrt(85*85-y*y);
                Slab(0,y-33,-116,2*half,3,5,linen);
            }
            for(int sign=-1;sign<=1;sign+=2){
                Slab(60*sign,-33,-116,4,121,6,linen);
                Mould(new(sign*83,0,0),X,-Z,linen,
                    new(-149,23,72,13,.29f),new(-146,27,78,13,.28f),new(-116,34,80,11,.42f));
                for(int foot=-1;foot<=1;foot+=2)Slab(sign*83,-149.5f,foot*55-12,26,3,18,Rubber);
                for(int j=0;j<12;j++){
                    float y=(j-5.5f)*8;
                    var a=new Vector3(sign*back.Across(y-13),y-13,back.At);
                    var b=new Vector3(sign*flank.Across(y-13),y-13,flank.At);
                    scene.Beam(a,b,2.55f,Graphite,8);
                }
            }
            var hub=new Vector3(0,-19,0);
            Mould(hub,X,Y,linen,new(78,122,122),new(86,124,124),new(95,120,120),new(97,114,114));
            Disc(hub+Z*97.6f,111,4,new(.109f,.102f,.099f),72);
            // Alternating long and short curved vanes leave a clear centre badge.
            for(int i=0;i<40;i++){
                float angle=i*MathF.Tau/40;
                HeaterVane(hub,angle,22,linen);
                HeaterVane(hub,angle+MathF.PI/40,62,linen);
            }
            Loop(hub+Z*98,113,2.9f,linen);
            for(int i=0;i<4;i++)Loop(hub+Z*(109-i*2.6f),42+i*20,1.08f,linen);
            Disc(hub+Z*112,24,14,linen,40);
            Disc(hub+Z*113,21.5f,1.5f,new(.44f,.427f,.387f),40);
            Disc(hub+Z*114,20,1.5f,Graphite,40);
            Legend("VORNADO",hub+Z*114.3f,5.6f,.98f);
            for(int i=-1;i<=1;i++){
                var p=hub+Y*(9+i*2.2f)+Z*114.3f;
                scene.Beam(p-X*(7-i*3),p+X*(7-i*3),.54f,Aluminum,5);
            }
            HeaterPanel(linen);
            Cable(4.1f,Rubber,new(85,-122,-80),new(105,-129,-84),new(119,-134,-66),
                new(122,-136,-36),new(122,-134,65),new(122,-130,95),Workshop.HeaterEnd);
        }

        void HeaterVane(Vector3 hub,float angle,float initial,Vector3 color)
        {
            Vector3 Point(float r,float offset){
                var (s,c)=MathF.SinCos(angle+r*.011f+offset/r);
                return hub+(c*X+s*Y)*r+(115-r*.118f)*Z;
            }
            var a=Point(initial,-1.14f);var b=Point(initial,1.14f);
            int count=initial<40?12:7;
            for(int j=1;j<=count;j++){
                float r=initial+(114-initial)*j/count;
                var c=Point(r,-1.14f);var d=Point(r,1.14f);
                var n=Vector3.Normalize(Vector3.Cross(c-a,Z));
                scene.Quad(a,c,d,b,Vector3.Normalize(Vector3.Cross(c-a,b-a)),color,11);
                scene.Quad(a-Z*4,c-Z*4,c,a,n,color*.88f,11);
                scene.Quad(b,d,d-Z*4,b-Z*4,-n,color*.88f,11);
                a=c;b=d;
            }
        }

        void HeaterPanel(Vector3 linen)
        {
            var p=Workshop.HeaterSwitch;
            var rot=Workshop.Slope;
            int first=scene.Vertices.Count;
            Mould(p+Y*25,X,Y,linen,new(-34,63,35,3,.5f),new(-6,61,39,0,.51f),new(-3,59,37,0,.57f));
            Mould(p+Y*25,X,Y,new(.722f,.714f,.682f),new(-4,54,36,0,.55f),new(-2.6f,52,35,0,.55f));
            var dial=p+Y*26;
            Disc(dial,15,4,Graphite,30);
            Disc(dial+Z*7,13,8,linen,30);
            for(int i=0;i<18;i++){
                var (sn,cs)=MathF.SinCos(MathF.Tau*i/18);
                Disc(dial+(X*cs+Y*sn)*12.7f+Z*6,.72f,6,linen,6);
            }
            Slab(0,dial.Y,p.Z+6,3,22,4,linen);
            Slab(0,dial.Y+8,p.Z+8.25f,1.8f,4,.7f,Graphite);
            for(int i=0;i<7;i++){
                var (sn,cs)=MathF.SinCos((3-i)*.73f);
                Legend((i+1).ToString(),dial+(-X*sn+Y*cs)*19-Z*2.3f,3.7f,.19f);
            }
            bool low=(mask&1)!=0;
            for(int s=-1;s<=1;s+=2){
                var key=p+Workshop.HeatKey*new Vector3(-s,1,1);
                Disc(key,9.1f,4,Graphite,24);
                Disc(key+Z*(s<0 && !low?1:4),8,5,linen,24);
                Disc(key+Z*(s<0 && !low?1.2f:4.2f),3,1,s<0 && !low?IsolatorRed:Steel,16);
                Legend(s<0?"HIGH":"FAN",key-Y*12-Z*2,4,.152f);
            }
            Slab(0,p.Y,p.Z-1,25,15,5,Graphite);
            var red=on?new Vector3(.998f,.205f,.088f):new Vector3(.581f,.065f,.053f);
            int rocker=scene.Vertices.Count;
            Slab(0,p.Y,p.Z+1.6f,20,11,4,red);
            Legend("I   O",p+Z*3.9f,3.7f,.991f);
            Hinge(rocker,p,Matrix4x4.CreateRotationY(on?.147f:-.147f));
            Hinge(first,p,rot);
            Disc(new(0,99,108),4.1f,16,Graphite,18);
            Disc(new(0,99,109),3.3f,1.8f,red,18);
        }

        public void PowerTool()
        {
            var teal=new Vector3(.012f,.528f,.598f);
            var sand=new Vector3(.627f,.307f,.152f);
            // The loose dust bag is removed. Leave the rear dust port open.
            Mould(Vector3.Zero,X,-Z,teal,
                new(-49,39,41,-3,.73f),new(-44,46,44,-3,.65f),new(-32,45,42,-3,.65f),
                new(-30,44.6f,41.8f,-2.9f,.67f),new(-26,42,39.5f,-2,.77f),
                new(-21,38,37,-.8f,.92f),new(-16,36.3f,36.2f),new(-11,36,36),new(14,35,36),
                new(24,39,40,0,.83f),new(31,44,44,0,.77f),new(47,46,45,0,.78f),new(55,42,42));
            Disc(new(0,-35,-37),12,21,teal,24);
            Disc(new(0,-35,-57),9.6f,1.4f,Rubber);
            Loop(new(0,-35,-58),10.7f,1.7f,teal);
            // Black overmould wraps the palm and sweeps lower at both sides.
            Mould(Vector3.Zero,X,-Z,Rubber,
                new(44,44,44,0,.8f),new(48,46.7f,46.5f,0,.77f),
                new(55,45,44,0,.8f),new(63,39,37),new(68,28,25),new(70,15,12),new(70.5f,4,3));
            for(int side=-1;side<=1;side+=2){
                for(int i=0;i<6;i++){
                    float y=31+i*3.6f,extent=17+i*1.35f;
                    var path=new Vector3[11];
                    for(int j=0;j<=10;j++){
                        float z=(j-5)*extent/5;
                        float x=new Profile(y,44+(y-31)*.13f,44,0,.78f).Across(z);
                        path[j]=new(side*x,y,z);
                    }
                    scene.WireTube(path,1.14f,6,Rubber);
                }
                for(int j=-2;j<=2;j++){
                    float angle=j*.234f;
                    var (s,c)=MathF.SinCos(angle);
                    var normal=new Vector3(c*side,0,s);
                    var tangent=Vector3.Cross(Y,normal);
                    scene.Box(normal*35.6f+Y*4,tangent,Y,normal,4.4f,20,1.9f,Rubber,11);
                    scene.Box(normal*35.6f+Y*8,tangent,Y,normal,5,2,2.5f,teal,11);
                }
                for(int i=0;i<4;i++){
                    float y=-41+i*2.8f;
                    var section=new Profile(y,44-(y+44)/6,46-(y+44)/12,0,.65f);
                    var path=new Vector3[11];
                    for(int j=0;j<=10;j++){
                        float x=10+2.54f*j;
                        path[j]=new(x*side,y,3+section.Across(x));
                    }
                    scene.WireTube(path,.9f,6,Rubber);
                }
            }
            // Recessed maker plate follows the motor wall. The lettering
            // leans slightly like the raised white wordmark on the body.
            Mould(new(0,2,0),X,Y,teal,new(27,26,14,0,.48f),new(37,24,12,0,.42f));
            Slab(0,3,37.2f,43,13,.7f,new(.009f,.394f,.448f));
            int start=scene.Vertices.Count;
            Legend("MAKITA",new(0,3,37.8f),7.5f,.989f);
            for(int i=start;i<scene.Vertices.Count;i++){
                var q=scene.Vertices[i];
                scene.Vertices[i]=q with {Point=q.Point+X*((q.Point.Y-3)*.22f)};
            }
            Legend("BO4556",new(0,-7,37.4f),3.45f,.95f);
            for(int sign=-1;sign<=1;sign+=2){
                Disc(new(sign*39,-39,36),3.1f,8,Rubber,12);
                Disc(new(sign*39,-39,36.6f),2.1f,1,Steel,10);
                Slab(sign*39,-39,37,3,.5f,.35f,Graphite);
            }
            var p=Workshop.ToolSwitch;
            Mould(p,X,Y,Rubber,new(-6,16,10,0,.63f),new(0,14,9,0,.62f));
            int rocker=scene.Vertices.Count;
            Slab(0,p.Y,p.Z+1,23,12,3,Graphite);
            Legend("I    O",p+Z*2.7f,4.1f,.97f);
            Slab(on?-6:6,p.Y-4,p.Z+2.6f,5,1,.4f,on?Aqua:Steel);
            Hinge(rocker,p,Matrix4x4.CreateRotationY(on?.155f:-.155f));

            // Isolation posts and an eccentric shoe. Sandpaper wraps over the
            // end lips and is retained by the two sprung steel bars.
            for(int sign=-1;sign<=1;sign+=2)
            for(int end=-1;end<=1;end+=2){
                var a=new Vector3(sign*35,-55,end*31);
                scene.Beam(a,a+Y*16,5.7f,Rubber,12);
                scene.Beam(a+Y*3,a+Y*5,6.3f,Graphite,12);
            }
            var shift=on?.56f:0;
            Mould(X*shift,X,-Z,Graphite,new(-69,54.8f,50,0,.15f),new(-67,55.4f,51,0,.13f),new(-56,55.4f,51,0,.12f));
            Mould(X*shift,X,-Z,teal,new(-57,55.3f,51,0,.13f),new(-53,55.3f,51,0,.13f),new(-50,51,47,0,.19f));
            Slab(shift,-69.7f,0,110,1.6f,102,sand);
            for(int sign=-1;sign<=1;sign+=2){
                Slab(shift,-59,51*sign,109,19,1.5f,sand);
                Slab(shift,-49.8f,48*sign,108,1.6f,7,sand);
                for(int i=-3;i<=3;i++)Slab(shift,-59+i*2.4f,51.8f*sign,109,.35f,.2f,sand*.89f);
                float z=47*sign;
                Cable(1.6f,Steel,new(-49,-54,z),new(-48,-47,z),new(-42,-45,z),
                    new(42,-45,z),new(48,-47,z),new(49,-54,z));
                Cable(1.4f,Steel,new(sign*46,-45,z),new(sign*51,-37,z),new(sign*51,-36,4*sign));
                Slab(sign*51,-36,12*sign,7,7,24,Graphite);
            }
            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<4;j++)scene.Beam(new(side*34,-70,-37+j*24),new(side*34,-70.5f,-37+j*24),3.7f,Rubber,14);
            scene.Beam(new(0,36,-36),new(0,36,-55),7,Rubber,16);
            for(int i=0;i<4;i++)Disc(new(0,36,-46-i*2.6f),7.8f,1.2f,Graphite,16);
            Cable(3.6f,Rubber,new(0,36,-54),new(3,36,-61),new(32,33,-61),new(46,18,-54),
                new(50,6,-34),new(50,1,26),new(49,2,46),Workshop.ToolEnd);
        }
    }
}
