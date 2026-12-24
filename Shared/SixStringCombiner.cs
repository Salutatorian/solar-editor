namespace SolarEditor;

// Photo study. The supplied envelope is for six strings. The narrower case,
// component locations, and simulated ports are estimates in millimetres.
static class SixStringCombiner
{
    public static readonly DeviceSpec[] All = [Model(4,280),Model(6,340)];
    static DeviceSpec Model(int n,int width)=>new($"combiner-photo-{n}",DeviceKind.Feed,"Photo study",
        $"PV combiner · {n} in / 1 out",width,280,140,"pv-box",
        Enumerable.Range(1,n).SelectMany(i=>new[]{$"PV{i}+",$"PV{i}-"}).Concat(["DC OUT +","DC OUT -"]).ToArray(),
        $"{n} fused inputs · surge module · linked DC switch","",
        (n==4?"Illustrative smaller enclosure. ":"Enclosure size from the reference photo. ")+
        "Simulated layout and switch. Fuses and surge protection are visual only. No verified electrical ratings.",true);

    // Millimetres relative to the centre of the back plate. Each pair is
    // staggered slightly so both bores remain pickable in the front elevation.
    internal static Vector3 Socket(DeviceSpec s,int index)
    {
        if((uint)index>=(uint)s.Ports.Length)throw new ArgumentOutOfRangeException(nameof(index));
        float x=index<s.Ports.Length-2?56-s.WidthMm*.5f+30*(index/2):s.WidthMm*.5f-64;
        return new(x+(index%2)*11,-156,index%2==0?82:44);
    }
    internal static Vector3 Lever(DeviceSpec s,bool on)=>new(s.WidthMm*.5f-60,on?-17:-27,113);
    internal static Vector3 Catch(DeviceSpec s)=>new(s.WidthMm*.5f-11,0,124);
    public static Vector3 Switch(BoardPart p)=>new Vector3(p.X,p.Y,0)+.001f*Lever(p.Spec,p.On);
    public static Vector3 Latch(BoardPart p)=>new Vector3(p.X,p.Y,0)+.001f*Catch(p.Spec);
}

partial class Scene
{
    public static Vector3 CombinerTerminal(DeviceSpec spec,Vector3 center,int index)=>
        center+.001f*(SixStringCombiner.Socket(spec,index)-Vector3.UnitZ*(spec.DepthMm*.5f));

    public void DrawCombiner(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,bool connected=false,float lid=-1)
    {
        int first=Vertices.Count;
        new DeviceMesh(this,spec,center,open,selected,on).PvCabinet(lid<0?(open?1:0):Math.Clamp(lid,0,1));
        for(int i=first;i<Vertices.Count;i++)Vertices[i]=Vertices[i] with {Kind=11};
    }

    sealed partial class DeviceMesh
    {
        static readonly Vector3 PvRed=new(.716f,.037f,.089f),PvBrass=new(.737f,.568f,.269f);

        public void PvCabinet(float fraction)
        {
            float side=spec.WidthMm*.5f-20;
            int count=spec.Ports.Length/2-1;
            Housing(0,0,2,spec.WidthMm,274,4,White,7);
            Housing(0,0,5,2*side,280,4,White,4);
            Pad(0,138,65,2*side,4,119,White);
            for(int sign=-1;sign<=1;sign+=2){
                Pad(sign*(side-2),0,65,4,272,119,White);
                Pad(sign*(side-6),0,123,12,274,3,White);
                Pad(0,sign*134,123,2*side,12,3,White);
                Pad(-side+1,sign*89,123,8,31,4,.14f);
                Pin(Body(-side-3,sign*89+17,127),Y,.0048f,.034f,.102f);
                Pin(Body(-side-3,sign*89+17.7f,127),Y,.0028f,.0354f,.452f);
                for(int end=-1;end<=1;end+=2){
                    Stud(sign*(side+10),end*106,4.25f,4.3f,2,.18f);
                    Fastener(sign*(side-19),end*111,17,5.6f);
                }
            }
            var latch=SixStringCombiner.Catch(spec);
            Housing(latch.X,latch.Y,110,16,30,28,.101f,4);
            Housing(latch.X,latch.Y,125,15,25,4,.174f,3);
            Fastener(latch.X,0,127.1f,3.3f);
            Pad(side+3,0,115,7,17,8,.12f);
            PvEntries(side,count);
            var pivot=Body(-side-3,0,127);
            var swing=Matrix4x4.CreateRotationY(-1.834f*fraction);
            if(fraction>0){
                PvInternals(side,count);
                // Braided door bond follows the hinge. Both studs are fixed
                // to their respective sheet-metal surfaces.
                var anchor=Body(-side+23,-36,120);
                var tip=pivot+Vector3.Transform(anchor-pivot,swing);
                var root=Body(-side+6,-43,89);
                scene.Beam(root-X*.004f,root+X*.004f,.004f,PvBrass,12);
                var copper=new Vector3(.775f,.467f,.343f);
                var arc=new Vector3[41];
                for(int i=0;i<arc.Length;i++){
                    float t=i/(arc.Length-1f);
                    arc[i]=Vector3.Lerp(root,tip,t)+(X*.017f-Y*.034f)*MathF.Sin(t*MathF.PI);
                }
                scene.WireTube(arc,.0029f,10,copper);
                for(int strand=-1;strand<=1;strand+=2){
                    var braid=new Vector3[arc.Length];
                    for(int i=0;i<arc.Length;i++){
                        var tangent=Vector3.Normalize(arc[Math.Min(i+1,arc.Length-1)]-arc[Math.Max(i-1,0)]);
                        var normal=Vector3.Normalize(Vector3.Cross(tangent,X));
                        var (s,c)=MathF.SinCos(i*MathF.Tau/5);
                        braid[i]=arc[i]+.0029f*strand*(c*normal+s*Vector3.Cross(normal,tangent));
                    }
                    scene.WireTube(braid,.00065f,5,new(.931f,.675f,.492f));
                }
            }
            int first=scene.Vertices.Count;
            Housing(0,0,136,2*side+2,280,6,White,4);
            for(int sign=-1;sign<=1;sign+=2){
                Pad(sign*(side-1),0,130,3,276,9,White);
                Pad(0,sign*138,130,2*side,4,9,White);
                Pad(sign*(side-8),0,129,5,267,7,.131f);
                Pad(0,sign*131,129,2*side-13,5,7,.131f);
                Pad(-side,sign*89,130,9,13,6,.139f);
                Pad(side+4,sign*4,130,10,9,5,.103f);
            }
            Pin(Body(-side+23,-36,120),-Z,.0042f,.014f,.41f);
            Print("PV COMBINER BOX",0,53,139.35f,12);
            Print($"{count} IN   1 OUT",0,72,139.35f,6,.358f);
            PvWarning();
            if(fraction>0)Hinge(first,pivot,swing);
        }

        void PvWarning()
        {
            // Printed triangular warning, including the cutback in the bolt.
            void Triangle(float r,float z,Vector3 color){
                var a=Body(0,-40+r,z);var b=Body(-r*.866f,-40-r*.5f,z);var c=Body(r*.866f,-40-r*.5f,z);
                scene.Quad(a,b,c,Vector3.Lerp(a,c,.5f),Z,color);
            }
            Triangle(41,139.2f,SafetyYellow);
            Triangle(38,139.35f,Rubber);
            Triangle(33,139.5f,SafetyYellow);
            scene.Quad(Body(2,-23,139.67f),Body(-9,-42,139.67f),Body(-3,-42,139.67f),Body(10,-23,139.67f),Z,Rubber);
            scene.Quad(Body(-6,-37,139.7f),Body(-8,-54,139.7f),Body(9,-37,139.7f),Body(1,-37,139.7f),Z,Rubber);
        }

        // Open bores through the actual underside sheet. Each collar and its
        // routing point use the same centre, including the larger output pair.
        void PvEntries(float side,int count)
        {
            const int divisions=16;
            for(int row=0;row<2;row++){
                float lo=row==0?63:6,hi=row==0?124:63;
                float left=-side;
                for(int i=0;i<=count;i++){
                    var pos=SixStringCombiner.Socket(spec,2*i+row);
                    float x=pos.X,z=pos.Z,r=i<count?6:9,half=r+4.5f;
                    float right=i==count?side:x+15;
                    void Sheet(float a,float b,float p,float q){
                        if(b>a&&q>p)Pad((a+b)/2,-138,(p+q)/2,b-a,4,q-p,White);
                    }
                    Sheet(left,x-half,lo,hi);
                    Sheet(x+half,right,lo,hi);
                    Sheet(x-half,x+half,lo,z-half);
                    Sheet(x-half,x+half,z+half,hi);
                    left=right;
                    var c=Body(x,pos.Y,z);
                    Vector3 Radial(int j){
                        var (sn,cs)=MathF.SinCos(j*MathF.Tau/divisions);
                        return X*cs+Z*sn;
                    }
                    Vector3 Square(Vector3 d)=>d*(half*Mm/Math.Max(Math.Abs(d.X),Math.Abs(d.Z)));
                    for(int k=0;k<divisions;k++){
                        var a=Radial(k);var b=Radial(k+1);var n=Vector3.Normalize(a+b);
                        var u=c+a*(r*Mm);var v=c+b*(r*Mm);
                        var rim=c+a*((r+2)*Mm);var edge=c+b*((r+2)*Mm);
                        var top=c+.020f*Y;
                        scene.Quad(c+Y*.016f+Square(a),c+Y*.016f+Square(b),edge+.016f*Y,rim+.016f*Y,-Y,new(White));
                        scene.Quad(top+Square(b),top+Square(a),rim+.020f*Y,edge+.020f*Y,Y,new(White));
                        scene.Quad(u,rim,edge,v,-Y,Graphite);
                        scene.Quad(u,v,v+.026f*Y,u+.026f*Y,-n,Rubber);
                        scene.Quad(rim,rim+.026f*Y,edge+.026f*Y,edge,n,Rubber);
                        scene.Quad(u+.026f*Y,v+.026f*Y,edge+.026f*Y,rim+.026f*Y,Y,Graphite);
                        // Raised annular compression nut.
                        var f=rim+a*.0019f;var g=edge+b*.0019f;
                        scene.Quad(f+.010f*Y,f+.016f*Y,g+.016f*Y,g+.010f*Y,n,Graphite);
                        scene.Quad(rim+.010f*Y,f+.010f*Y,g+.010f*Y,edge+.010f*Y,-Y,Rubber);
                    }
                    int first=scene.Vertices.Count;
                    var legend=Body(x,-140.3f,z+16);
                    Legend(spec.Ports[2*i+row],legend,.0037f,.09f);
                    Hinge(first,legend,Matrix4x4.CreateRotationX(MathF.PI/2));
                }
            }
        }

        void PvInternals(float side,int n)
        {
            float breaker=SixStringCombiner.Lever(spec,on).X,spd=breaker-56+(n==4?6:0);
            Housing(0,0,11,2*side-26,240,6,.661f,4);
            Pad(0,-6,23,2*side-50,35,13,.485f);
            for(int j=-1;j<=1;j+=2){
                Pad(0,-6+j*15,31,2*side-50,5,4,.738f);
                float x=(side-23)*j*.5f;
                Housing(x,77,21,side-30,15,13,.843f,3);
                Plate(x,77,32,side-32,9,10,PvBrass);
                Pad(x,77,37,side-34,11,1,.773f);
                float label=j<0?x:side-34;
                Disc(Body(label,93,15),.007f,.0015f,j<0?PvRed:new(.074f,.216f,.512f),18);
                Print(j<0?"+":"-",label,93,15.3f,9,.98f);
            }
            float earth=side-60;
            Pad(earth,-88,23,57,12,12,.732f);
            Plate(earth,-88,30,52,8,6,PvBrass);
            for(int k=-2;k<=2;k++)Fastener(earth+k*10,-88,34,3.5f);
            Disc(Body(earth+7,-69,15),.008f,.0015f,PvRed,18);
            for(int i=0;i<3;i++)Pad(earth+7,-69-2*i,15.3f,9-3*i,.8f,.35f,.97f);
            Pad(earth+7,-67,15.3f,.8f,4,.35f,.97f);

            void Tap(float x){
                Stud(x,77,38,4.6f,1.2f,.289f,10);
                Fastener(x,77,38.8f,3.4f);
            }
            for(int j=0;j<n;j++){
                float fuse=-side+49+j*20,pos=-side+44+12*j,neg=24+12*j;
                Tap(pos);Tap(neg);
                var inlet=SixStringCombiner.Socket(spec,j*2);
                var ret=SixStringCombiner.Socket(spec,2*(n-j)-1);
                // The shortest return is the inner run at both bends.
                float lane=-side+36-j*5.1f,high=104+j*5.1f,low=-74-j*5.15f;
                Cable(.00225f,Rubber,Body(ret.X,-155,ret.Z),Body(ret.X,-113,ret.Z),
                    Body(ret.X-11,low,28),Body(lane,low,41),Body(lane,high,41),Body(neg,high,28),Body(neg,77,31));
                Cable(.0026f,PvRed,Body(inlet.X,-155,inlet.Z),Body(inlet.X,-119,inlet.Z),
                    Body(fuse,-66,60),Body(fuse,-36,60));
                Cable(.0024f,PvRed,Body(pos,77,31),Body(pos,64,31),Body(fuse,42,60),Body(fuse,28,60));
                PvModule(fuse,1,j+1);
            }
            for(int end=-1;end<=1;end+=2){
                float tie=-side+36-(n-1)*2.55f;
                Pad(tie,end*52,44,5.1f*n+2,3.5f,1.7f,.727f);
                Pad(tie-2.55f*n,end*52,44.8f,4,5,3,.855f);
            }
            // Paired (+/−) surge leads and isolator taps, dressed across the top.
            Tap(-24);Tap(-11);Tap(12);Tap(side-32);
            Cable(.0024f,PvRed,Body(-24,77,32),Body(-24,56,59),Body(spd-10,54,61),Body(spd-10,27,61));
            Cable(.0024f,Rubber,Body(12,77,32),Body(12,64,40),Body(spd+10,59,46),Body(spd+10,27,56));
            Cable(.0029f,PvRed,Body(-11,77,32),Body(-11,66,50),Body(breaker-10,57,59),Body(breaker-10,26,60));
            Cable(.0029f,Rubber,Body(side-32,77,32),Body(breaker+10,59,48),Body(breaker+10,26,60));
            Cable(.0026f,new(.738f,.715f,.057f),Body(spd,-38,58),Body(spd,-61,58),
                Body(earth-20,-79,29),Body(earth-20,-88,29));
            for(int j=0;j<2;j++){
                var exit=SixStringCombiner.Socket(spec,n*2+j);
                float pole=breaker-10+20*j;
                Cable(.0038f,j==0?PvRed:Rubber,Body(pole,-34,61),Body(pole,-66,60),
                    Body(exit.X,-111,exit.Z),Body(exit.X,-155,exit.Z));
            }
            PvModule(spd,2,0);
            PvModule(breaker,2,-1);
        }

        // DIN bodies share a screw recess profile but retain their own faces.
        void PvModule(float x,int poles,int id)
        {
            float width=poles*20-1;
            Housing(x,-5,52,width,74,43,.747f,1.7f);
            Housing(x,-5,76,width-.6f,73,8,.843f,1.5f);
            for(int pole=0;pole<poles;pole++){
                float a=x+(pole-(poles-1)*.5f)*20;
                for(int sign=-1;sign<=1;sign+=2){
                    float y=-5+sign*29;
                    Stud(a,y,80.3f,4.35f,1,.13f);
                    Fastener(a,y,80.65f,3);
                }
                Housing(a,-5,88,18.9f,43,17,.899f,1.5f);
                Print(id>0?"PV":id==0?"SPD":"DC",a,11,96.8f,4);
                Print(id>0?$"F{id}":pole==0?"+":"-",a,4.5f,96.8f,3.8f);
                for(int i=0;i<3;i++)Pad(a,-.5f-1.55f*i,96.8f,12-2*i,.56f,.28f,.335f);
                if(id>0){
                    Pad(a,-13,97,16,13,2,.263f);
                    Housing(a,-12.5f,99,15.4f,11.7f,3,.8f,.9f);
                    Plate(a,-11.2f,101,14.8f,4,1.4f,PvRed);
                    Pad(a,-10.8f,102,3,2,1,.199f);
                    Pad(a,-22,97,13,1,1,.474f);
                }else if(id==0){
                    Pad(a,-10,97,11,6,1,.246f);
                    Plate(a,-10,97.8f,8,4,.7f,new(.113f,.499f,.212f));
                    Print("PV",a,-19,97,3.8f);
                }else{
                    Pad(a,-18,97,13.8f,23,2,.16f);
                    Pad(a,-18,98,11.2f,20,1.3f,.303f);
                }
            }
            if(id<0){
                var lever=SixStringCombiner.Lever(spec,on);
                for(int sign=-1;sign<=1;sign+=2){
                    Plate(x+sign*10,lever.Y,104,10,9,13,PvRed);
                    Print(on?"I":"O",x+sign*10,on?-25:-11,99,3.4f,.92f);
                }
                Plate(x,lever.Y,111,35,9,5,PvRed);
                for(int i=-1;i<=1;i++)Plate(x,lever.Y+i*2,113.6f,33,.75f,.9f,new(.908f,.112f,.073f));
            }
        }
    }
}
