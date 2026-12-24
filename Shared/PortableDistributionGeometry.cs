namespace SolarEditor;

partial class Scene
{
    // Generic four-way portable cabinet, scaled from the supplied frontal reference.
    // Here X and Y are mm from the center, and Z is mm forward from the backboard.
    static Vector3 DistributionJack(int index)
    {
        if(index<3)return new((index-1)*24,-159,53);
        int number=index-3;
        return new(number%2==0?-69:69,number<2?-73:-149,115);
    }

    sealed partial class DeviceMesh
    {
        const float Mm=.001f;
        static readonly Vector3 SafetyYellow=new(1,.841f,.062f);
        static readonly Vector3 SwitchBlue=new(.096f,.397f,.787f);
        static readonly Vector3 IsolatorRed=new(.804f,.043f,.081f);
        Vector3 Body(float x,float y,float z)=>center+Mm*new Vector3(x,y,z)-Z*(D*.5f);
        void Housing(float x,float y,float z,float w,float h,float d,float shade,float corner)=>
            Shell(x*Mm/W,y*Mm/H,z*Mm/D-.5f,w*Mm/W,h*Mm/H,d*Mm/D,shade,corner/Math.Min(w,h));
        void Plate(float x,float y,float z,float w,float h,float d,Vector3 tint)=>
            scene.Box(Body(x,y,z),X,Y,Z,w*Mm,h*Mm,d*Mm,tint,11);
        void Pad(float x,float y,float z,float w,float h,float d,float gray)=>
            scene.Box(Body(x,y,z),X,Y,Z,w*Mm,h*Mm,d*Mm,new(gray));
        void Stud(float x,float y,float z,float r,float d,float gray,int segments=16)=>
            Pin(Body(x,y,z),Z,r*Mm,d*Mm,gray,segments);
        void Print(string text,float x,float y,float z,float height,float gray=.088f)=>
            Legend(text,Body(x,y,z),height*Mm,gray);
        void Fastener(float x,float y,float z,float radius)
        {
            Stud(x,y,z,radius,2,.326f);
            Stud(x,y,z+.42f,.82f*radius,1,.639f);
            Pad(x,y,z+.63f,1.19f*radius,.25f*radius,.45f,.082f);
            Pad(x,y,z+.63f,.25f*radius,1.19f*radius,.45f,.082f);
        }

        public void Distribution(int occupiedOutlets,int mask,float lid)
        {
            // The lower service recess is open down to the ferrule.
            Housing(0,-17,19.5f,259.8f,354,39,White,12);
            Housing(0,-17,39,258,352,2,.392f,12);
            Housing(0,17,66,253,280,54,White,10);
            for(int side=-1;side<=1;side+=2){
                Housing(side*79,-155.5f,66,94,77,54,White,7);
                Pad(side*79,-121,66,94,19,53,White);
                Pad(side*123,-27,34,6,303,5,.748f);
                foreach(int end in new[]{-1,1}){
                    float y=end<0?-181:147;
                    Stud(side*115,y,94,11,56,.874f,24);
                    Fastener(side*115,y,95,5.6f);
                }
            }
            Handle();
            Gland();
            if(lid<0)lid=open?1:0;
            WeatherPanel(mask,lid);
            if(!open)
                Pad(0,-156,95.6f,70,69,4.5f,White);
            else
            {
                Pad(0,-133,41,53,8,2,.155f);
                Print("AC INPUT",0,-133,42.35f,4.5f,.976f);
                for(int i=0;i<3;i++){
                    var p=DistributionJack(i);
                    Pad(p.X,-153,42.5f,15.6f,28,5,.196f);
                    Pad(p.X,-143,45,15.5f,8,2,.834f);
                    Print(i==0?"L":i==1?"N":"PE",p.X,-143,46.23f,4.7f);
                    Stud(p.X,p.Y,p.Z-2,6.9f,6.5f,.616f,8);
                    Fastener(p.X,p.Y,p.Z,5);
                }
            }
            for(int n=1;n<=4;n++)Receptacle(n,(occupiedOutlets & (1<<(n-1)))!=0?1:lid);
        }

        void Handle()
        {
            Pad(0,162,52,137,8,29,.107f);
            for(int j=-1;j<=1;j+=2)Housing(61*j,166,52,21,18,30,.093f,4);
            // Elliptic sweep, with a thickened grip and molded joints.
            const int steps=30,sides=12;
            Span<Vector3> rim=stackalloc Vector3[2*sides];
            Span<Vector3> radial=stackalloc Vector3[2*sides];
            for(int i=0;i<=steps;i++){
                var (s,c)=MathF.SinCos(i*MathF.PI/steps);
                var p=Body(69*c,163+52*s,52);
                var normal=Vector3.Normalize(new Vector3(52*c,69*s,0));
                int current=(i%2)*sides,previous=sides-current;
                float r=7.35f+2.48f*s;
                for(int j=0;j<sides;j++){
                    var (t,u)=MathF.SinCos(j*MathF.Tau/sides);
                    var n=u*normal+t*Z;
                    radial[current+j]=n;
                    rim[current+j]=p+Mm*r*n;
                }
                if(i==0)continue;
                for(int j=0;j<sides;j++){
                    int k=(j+1)%sides;
                    var n=Vector3.Normalize(radial[current+j]+radial[current+k]);
                    float value=i is 3 or 7 or 24 or 28?.168f:.094f;
                    scene.Quad(rim[previous+j],rim[previous+k],rim[current+k],rim[current+j],n,new(value));
                }
            }
        }

        void Gland()
        {
            // All stages retain a 34 mm clear bore at Z=76 mm. No cover, screw,
            // blind cylinder or chassis panel spans the three conductor lanes.
            const int n=32;
            var top=Body(0,-191,76);
            Vector3 radial=Z;
            for(int i=1;i<=n;i++)
            {
                var (s,c)=MathF.SinCos(i*MathF.Tau/n);
                var next=X*s+Z*c;
                var outwards=Vector3.Normalize(radial+next);
                Vector3 P(Vector3 u,float down,float radius)=>top+Mm*(radius*u-Y*down);
                void Band(float t,float b,float r,float r2,Vector3 normal,float gray)=>
                    scene.Quad(P(radial,t,r),P(next,t,r),P(next,b,r2),P(radial,b,r2),normal,new(gray));
                Band(0,34,17,17,-outwards,.356f);
                Band(0,0,17,24,Y,.813f);
                Band(0,5,24,24,outwards,.57f);
                Band(5,5,24,22,-Y,.44f);
                Band(5,8,22,22,outwards,.49f);
                Band(8,8,22,24,Y,.791f);
                Band(8,25,24,24,outwards,i%2==1?.76f:.919f);
                Band(25,31,24,21,Vector3.Normalize(outwards-.52f*Y),.777f);
                Band(31,34,21,21,outwards,.83f);
                Band(34,34,21,17,-Y,.813f);
                radial=next;
            }
            Pad(0,-191,47,65,6,14,.759f);
            for(int j=-1;j<=1;j+=2)Pad(28*j,-191,73,10,6,39,.756f);
        }

        void Marker(int number,float x,float y,float z,float radius)
        {
            // An opaque decal, without an extra stack of cylinders under each digit.
            Vector3 Arc(int i)
            {
                var (s,c)=MathF.SinCos(i*MathF.PI/11);
                return (X*s+Y*c)*radius*Mm;
            }
            var p=Body(x,y,z);
            for(int i=0;i<11;i++)
                scene.Quad(p+Arc(i),p+Arc(i+1),p+Arc(-i-1),p+Arc(-i),Z,SafetyYellow,11);
            Print(number.ToString(),x,y,z+.28f,radius*1.16f);
        }

        void Receptacle(int number,float fraction)
        {
            bool exposed=fraction>0;
            var p=DistributionJack(number+2);
            float x=p.X,y=p.Y,h=number%2==1?-1:1;
            Housing(x,y,97,78,74,9,.069f,6);
            for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)Fastener(x+a*32,y+b*30,102,3.3f);
            Stud(x,y,111,35,11,.113f,32);
            Stud(x,y,113,31,4,.052f,32);
            float hinge=x+h*36;
            Housing(hinge,y,112,11,33,16,.108f,4);
            Pin(Body(hinge,y+18,114),Y,.006f,.036f,.082f,16);
            Pin(Body(hinge,y+18.7f,114),Y,.0025f,.0374f,.41f,8);
            if(exposed)
            {
                // The reference has opaque covers, so the visible socket insert
                // is an illustrative three-contact face.
                Stud(x,y,p.Z,25,5,.783f,32);
                Pad(x-8,y+5,115.5f,3,12,1.4f,.064f);
                Pad(x+8,y+5,115.5f,3,12,1.4f,.064f);
                Stud(x,y-10,116,4,2,.066f);
                Marker(number,x,y+30,113.4f,4.65f);
            }
            {
                int first=scene.Vertices.Count;
                Stud(x,y,120,36,7.4f,.088f,32);
                Stud(x,y,121,35,1.3f,.112f,32);
                Housing(x+h*4,y,124,83,29,7,.092f,4);
                Housing(x-h*3,y,128,64,24,2,.126f,3);
                Marker(number,x,y,129.3f,7.3f);
                for(int k=-1;k<=1;k++)Pad(x-h*26+k*2,y,129.35f,.71f,15,.7f,.169f);
                if(exposed)
                {
                    var pivot=Body(hinge,y,117);
                    var turn=Matrix4x4.CreateRotationY(h*fraction*1.42f);
                    for(int i=first;i<scene.Vertices.Count;i++)
                    {
                        var v=scene.Vertices[i];
                        scene.Vertices[i]=v with {Point=pivot+Vector3.Transform(v.Point-pivot,turn),Normal=Vector3.TransformNormal(v.Normal,turn)};
                    }
                }
            }
        }

        void WeatherPanel(int mask,float fraction)
        {
            // Warning decal, two pivots and a clear inspection window.
            Plate(0,137,93.8f,76,23,1.2f,SafetyYellow);
            Print("WARNING",10,142,94.6f,6.5f);
            Print("DISCONNECT SUPPLY",10,134,94.6f,3.05f);
            Print("BEFORE OPENING",10,129,94.6f,3.05f);
            for(int j=-1;j<=1;j+=2){
                var a=Body(-26,146,94.75f);
                var b=Body(-26+j*9,128,94.75f);
                var t=Vector3.Normalize(b-a);
                scene.Box((a+b)*.5f,t,Vector3.Cross(Z,t),Z,Vector3.Distance(a,b),.0014f,.0004f,new(.051f));
            }
            Pad(-26,128,94.75f,19,1.4f,.4f,.051f);
            Pad(-26,136,94.75f,1.9f,6,.4f,.051f);
            Stud(-26,131.7f,94.9f,1,.5f,.051f);
            Housing(0,43,96,226,144,8,.332f,8);
            Housing(0,52,100,215,112,5,.155f,4);
            Housing(0,52,103,208,107,3,.656f,3);
            for(int side=-1;side<=1;side+=2){
                float x=side*73;
                Housing(x,115,104,38,13,23,.823f,3);
                Pin(Body(x+17,110,119),X,.0047f,.034f,.688f,14);
                Pin(Body(x+8,110,119),X,.006f,.016f,.342f,14);
                Stud(x,-21,106,10.8f,9,.061f,24);
                Stud(x,-21,109,8.8f,4,.127f,12);
            }
            Pad(0,-22,103,52,4,5,.173f);
            Housing(0,-26,107,28,8,8,.74f,3);

            // Meter at left, ganged main breaker, four independent branch levers.
            Housing(-78,42,107,45,70,7,.879f,2.1f);
            Pad(-78,47,111,41,35,2,.101f);
            Plate(-78,47,112.1f,38,32,1,new(.14f,.195f,.16f));
            if(on)Print("--.--",-78,47,112.9f,8.7f,.748f);
            Print("AC METER",-78,72,111,3.6f);
            Print("KWH",-89,24,111,3.4f);
            Stud(-68,19,114,4,4,.117f);
            Plate(-68,19,114.2f,5.3f,5.3f,.85f,IsolatorRed);
            Pad(-79,88,105,43,13,2,.849f);
            Print("WARNING",-79,88,106.3f,4.5f);
            for(int k=0;k<6;k++)
            {
                float x=-41.5f+26*k;
                bool main=k<2;
                Pad(x,43,107,25.4f,68,7,.914f);
                Plate(x,73,111,24,3,1,main?IsolatorRed:new(.509f));
                Print(main?(k==0?"MAIN":"TEST"):"AC",x,66,111.5f,4);
                if(k==1)Plate(x,55,113,9,8,4,SafetyYellow);
                else for(int j=0;j<3;j++)Pad(x,59-3*j,111,18-3*j,.64f,1,.376f);
                if(!main)Marker(k-1,x,92,105,6.8f);
                Housing(x,27,111,17,24,2,.108f,2);
                bool enabled=main?on:(mask&(1<<(k-2)))==0;
                float y=enabled?32:22;
                var tint=main?IsolatorRed:SwitchBlue;
                Plate(x,y,115,14,16,7,tint);
                Plate(x,y+(enabled?4:-4),120,16,7,5,tint);
                if(k==0)Plate(x+13,y+(enabled?4:-4),122,43,7,5,tint);
            }

            // The clear pane is deliberately unfilled. Its gasket, rim and edge
            // highlights rotate about the top hinge with the physical hood.
            float angle=fraction*172*MathF.PI/180;
            var (s,c)=MathF.SinCos(angle);
            var up=Y*c-Z*s;
            var face=Y*s+Z*c;
            var pivot=Body(0,110,119)+Mm*(face*10-up);
            void Rim(float x,float y,float w,float h,float z,float depth,float gray)=>
                scene.Box(pivot+Mm*(X*x+up*y+face*z),X,up,face,Mm*w,Mm*h,Mm*depth,new(gray));
            foreach(int j in new[]{-1,1})
            {
                Rim(108*j,-56,5,112,0,6,.147f);
                Rim(104*j,-56,1.5f,107,1,3,.736f);
                Rim(0,-56+j*53,219,6,0,6,.148f);
                Rim(0,-56+j*49,207,1,1,3,.698f);
                Rim(73*j,-1,14,6,-5,10,.42f);
            }
        }
    }
}
