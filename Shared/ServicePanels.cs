namespace SolarEditor;

// Two illustrative cabinets with a common four-conductor feed and outlet layout.
// Sizes describe the closed envelopes. The hinged parts sweep outside them.
static class ServicePanels
{
    static string[] Ports()=>["AC IN L1","AC IN L2","AC IN N","AC IN PE","OUTLET 1","OUTLET 2","OUTLET 3","OUTLET 4"];
    public static IEnumerable<DeviceSpec> All
    {
        get
        {
            const string outlets="1–2: 5-20R · 3: TT-30R · 4: 14-50R";
            const string notes="Illustrative layout and dimensions. No certified rating or panel schedule. First three outlets are 120 V. Outlet 4 has both legs and neutral.";
            yield return new("rv-service",DeviceKind.Feed,"Photo study","RV power box",330,340,145,"rv-service",Ports(),outlets,"",notes,true);
            yield return new("house-service",DeviceKind.Feed,"Custom","Home panel with outlet sidecar",485,635,170,"house-service",Ports(),outlets,"",notes,true);
        }
    }

    // Coordinates are physical millimetres from the backboard and case center.
    internal static Vector3 Lever(bool house,int bit,bool closed)
    {
        if(bit is < -1 or >3)throw new ArgumentOutOfRangeException(nameof(bit));
        if(!house)return new(bit switch{-1=>-84,0=>-42,1=>-16,2=>10,_=>49},
            closed?58:44,133);
        if(bit<0)return new(-75,closed?224:204,149);
        int side=bit%2==0?-1:1;
        return new(-75+side*(closed?23:41),bit switch{0=>125,1=>93,2=>61,_=>45},149);
    }
    public static Vector3 Switch(BoardPart p,int bit)=>new Vector3(p.X,p.Y,0)+.001f*
        Lever(p.Model=="house-service",bit,bit<0?p.On:(p.OffMask&(1<<bit))==0);

    internal static Vector3 Socket(DeviceSpec s,int i)
    {
        if((uint)i>=8)throw new ArgumentOutOfRangeException(nameof(i));
        bool house=s.Style=="house-service";
        if(i<4)return new((i-1.5f)*(house?40:29),house?-271:-145,.781f*s.DepthMm);
        if(house)return new(161,i switch{4=>205,5=>118,6=>6,_=>-117},145);
        return new(i switch{4 or 5=>-98,6=>-4,_=>95},i switch{4=>-35,5=>-96,6=>-75,_=>-65},120);
    }
}

partial class Scene
{
    public static Vector3 ServiceTerminal(DeviceSpec spec,Vector3 center,int index)=>
        center+.001f*(ServicePanels.Socket(spec,index)-Vector3.UnitZ*(spec.DepthMm*.5f));

    public void DrawService(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,int mask,int occupied,float lid=-1)=>
        new DeviceMesh(this,spec,center,open,selected,on).Service(mask,occupied,lid<0?(open?1:0):Math.Clamp(lid,0,1));

    sealed partial class DeviceMesh
    {
        void Hinge(int first,Vector3 pivot,Matrix4x4 rotation)
        {
            for(int j=first;j<scene.Vertices.Count;j++){
                var v=scene.Vertices[j];
                scene.Vertices[j]=v with {Point=pivot+Vector3.Transform(v.Point-pivot,rotation),
                    Normal=Vector3.TransformNormal(v.Normal,rotation)};
            }
        }

        public void Service(int mask,int occupied,float fraction)
        {
            bool house=spec.Style=="house-service";
            ServiceTrough(house,fraction);
            if(house)LoadCenter(mask,fraction);
            else RvCabinet(mask,fraction);
            for(int n=1;n<=4;n++){
                int flag=1<<(n-1);
                ServiceOutlet(n,(occupied&flag)!=0?1:fraction);
            }
        }

        void ServiceTrough(bool house,float fraction)
        {
            float w=spec.WidthMm,h=spec.HeightMm,d=spec.DepthMm;
            float top=house?-239:-127;
            float bottom=-h*.5f;
            float y=(top+bottom)/2;
            float height=top-bottom;
            float outer=d*.975f;
            // Closed trunk cover is forward of the wiring lanes. Behind the gland
            // the back pan stops just short of EntryPlates' rear edge (0.685 D).
            Housing(0,0,d*.3415f,w-1,h-1,d*.683f,house?.409f:White,house?5:16);
            scene.EntryPlates(spec,center);
            Pad(0,y,d*.685f,w*.935f,height-6,d*.004f,.17f);
            // Return across the top seals the gutter behind the closed panel.
            Pad(0,top-.9f,d*.815f,w*.951f,3.9f,d*.267f,house?.465f:.867f);
            foreach(int side in new[]{-1,1}){
                Pad(side*w*.476f,y,d*.816f,w*.017f,height-4,d*.288f,house?.376f:.801f);
                Pin(Body(side*w*.394f+15,bottom+6,outer),X,.00335f,.03f,.382f,12);
            }
            // Each conductor has its own stationary recess and positive contact
            // with the pick point. The engraved key stays above the bend.
            for(int i=0;i<4;i++)
            {
                var p=ServicePanels.Socket(spec,i);
                float x=p.X;
                Pad(x,p.Y,d*.711f,house?34:24,house?27:18,d*.053f,.091f);
                Pad(x,p.Y, p.Z-4.8f,house?21:15,house?18:12,4,.531f);
                Stud(x,p.Y,p.Z-1.6f,house?6.8f:5.1f,3.6f,.194f);
                Fastener(x,p.Y,p.Z,house?5.4f:4.4f);
                Pad(x,p.Y+(house?21:12),d*.714f,22,house?11:7,7,.891f);
                Print(i switch{0=>"L1",1=>"L2",2=>"N",_=>"PE"},x,p.Y+(house?21:12),d*.715f+3.75f,house?5.6f:4.25f);
            }
            int first=scene.Vertices.Count;
            Housing(0,y,outer,w*.956f,height-3,5.8f,house?.531f:.882f,5);
            Print("AC IN",0,y,outer+3.15f,house?6:4.5f,.254f);
            foreach(int s in new[]{-1,1})Fastener(s*w*.428f,y,outer+2.58f,3.4f);
            if(fraction>0)Hinge(first,Body(0,bottom+5,outer),Matrix4x4.CreateRotationX(1.94f*fraction));
        }

        void RvCabinet(int mask,float fraction)
        {
            Housing(0,21,99,322,296,9,White,14);
            foreach(int j in new[]{-1,1})
            {
                foreach(float y in new[]{153,-109})
                {
                    Stud(j*144,y,107,12,17,.852f,16);
                    Fastener(j*144,y,107.9f,5.6f);
                }
                Housing(j*89,127,110,25,10,14,.48f,4);
                Pin(Body(j*89+15,124,121),X,.0043f,.03f,.318f,12);
            }
            Plate(0,148,104.2f,68,17,1.8f,SafetyYellow);
            Print("WARNING",7,151,105.4f,5);
            Print("DISCONNECT SUPPLY",7,144,105.4f,2.7f);
            foreach(int s in new[]{-1,1}){
                var a=Body(-24,154,105.4f);
                var b=Body(-24+6*s,142,105.4f);
                var u=Vector3.Normalize(b-a);
                scene.Box((a+b)*.5f,u,Vector3.Cross(Z,u),Z,Vector3.Distance(a,b),.0011f,.0006f,new(.086f));
            }
            Pad(-24,142,105.6f,13,1,.8f,.096f);
            Pad(-24,148,105.6f,1.2f,5,.7f,.096f);
            Stud(-24,144,105.8f,.72f,.6f,.076f,8);

            Housing(0,64,105,256,125,8,.227f,8);
            Housing(0,67,110,244,103,6,.117f,4);
            Housing(0,66,113,230,92,5,.519f,4);
            for(int j=0;j<2;j++)Pad(0,27+j*67,116,219,5,5,.677f);
            for(int i=0;i<2;i++){
                Pad(86+16*i,61,118,15,63,7,.673f);
                Pad(86+16*i,32,122,9,1,2,.407f);
                Pad(86+16*i,91,122,9,1,2,.407f);
            }
            for(int bit=-1;bit<=3;bit++)
            {
                var lever=ServicePanels.Lever(false,bit,bit<0?on:(mask&(1<<bit))==0);
                float x=lever.X;
                int poles=bit is -1 or 3?2:1;
                float pitch=bit==-1?23:25;
                if(bit<0)Print("MAIN",x,103,116,5);
                else Marker(bit+1,x,102,116,6.3f);
                for(int pole=0;pole<poles;pole++){
                    float a=x+(pole-(poles-1)*.5f)*pitch;
                    Pad(a,61,119,pitch-.6f,65,9,.872f);
                    Plate(a,89,124,pitch-1,1.5f,1,bit<0?IsolatorRed:new(.259f,.401f,.542f));
                    Print("AC",a,83,124,3.5f);
                    for(int k=0;k<3;k++)Pad(a,79-k*2.5f,124,pitch-7-k*2,.64f,1,.452f);
                    Pad(a,51,124,16,28,2,.084f);
                    Pad(a,lever.Y,127,13,14,6,.201f);
                    Print(lever.Y>50?"I":"O",a,lever.Y>50?42:60,125.4f,4,.856f);
                }
                float barWidth=poles*pitch-5;
                Plate(x,lever.Y,130,barWidth,7,6,bit<0?new(.146f):new(.18f,.302f,.457f));
                Plate(x,lever.Y+2.4f,133.2f,barWidth-1,.78f,.7f,new(.518f,.604f,.678f));
            }

            int first=scene.Vertices.Count;
            // Draw the weather window's frame, raised bead and hinges. The aperture
            // is left transparent so the switch positions remain legible.
            foreach(int s in new[]{-1,1}){
                Pad(s*120,64,138,10,118,8,.156f);
                Pad(s*114,67,139,2,102,5,.376f);
                Pad(0,67+s*52,138,239,7,8,.163f);
                Pad(0,67+s*47,139,228,1,4,.423f);
                Pad(s*87,121,129,16,6,17,.216f);
                Stud(s*86,11,143,8.5f,13,.077f,16);
                Stud(s*86,11,144,6.5f,2,.162f,10);
            }
            Pad(0,8,137,233,12,8,.201f);
            Housing(0,4,141,36,9,5,.535f,4);
            if(fraction>0)Hinge(first,Body(0,124,121),Matrix4x4.CreateRotationX(-fraction*1.87f));
        }

        void LoadCenter(int mask,float fraction)
        {
            float steel=selected?.767f:.568f;
            Housing(-75,37,116,324,545,24,steel,7);
            Housing(-75,37,130,304,520,10,.258f,6);
            Housing(-75,37,135,293,508,5,.697f,5);
            Pad(-75,270,139,211,27,4,.137f);
            Print("SPLIT PHASE",-75,271,141.4f,13,.94f);
            Housing(-75,208,139,140,66,10,.144f,3);
            Print("MAIN",-75,189,144.5f,6,.943f);
            var main=ServicePanels.Lever(true,-1,on);
            foreach(int side in new[]{-1,1})
            {
                Pad(-75+18*side,214,144,24,32,2,.056f);
                foreach(int end in new[]{-1,1})Fastener(-75+54*side,209+end*19,144.5f,4);
            }
            // Recessed two-pole main lever and mechanically linked branch #4.
            Pad(main.X,main.Y,144,65,13,7,.081f);
            Plate(main.X,main.Y,148.1f,59,4,2,on?new(.852f,.883f,.892f):IsolatorRed);
            Pad(-75,-10,138,131,302,2,.102f);
            for(int col=0;col<2;col++)
            {
                int direction=col==0?-1:1;
                for(int row=0;row<9;row++)
                {
                    float y=125-row*32;
                    int circuit=(col,row) switch{(0,0)=>1,(1,1)=>2,(0,2)=>3,(1,2 or 3)=>4,_=>0};
                    bool used=circuit!=0;
                    float x=-75+34*direction;
                    Pad(x,y,139,63,31,5,used?.138f:.618f);
                    if(!used){
                        Pad(x,y-13,142,54,1,1,.339f);
                        continue;
                    }
                    bool active=(mask&(1<<(circuit-1)))==0;
                    var p=ServicePanels.Lever(true,circuit-1,active);
                    Pad(-75+32*direction,y,142,37,17,3,.045f);
                    Pad(p.X,y,144.5f,16,13,4,.289f);
                    if(row!=3){
                        float length=circuit==4?45:18;
                        Pad(p.X,p.Y,147,11,length,4,.083f);
                        Plate(p.X,p.Y,149.2f,2,length-4,.9f,active?new(.815f):IsolatorRed);
                        Marker(circuit,-75+83*direction,p.Y,138.3f,8.4f);
                        string label=circuit==3?"TT-30":circuit==4?"14-50":"5-20";
                        Print(label,-75+116*direction,p.Y+4,138.3f,6.1f);
                        Print(circuit switch{2=>"L2",4=>"L1 L2",_=>"L1"},-75+116*direction,p.Y-5,138.3f,5,.304f);
                    }
                }
                foreach(int end in new[]{-1,1})Fastener(-75+133*direction,32+end*231,138,4);
                Print(col==0?"LEFT":"RIGHT",-75+33*direction,155,138,6);
            }
            Print("BRANCH CIRCUITS",-75,-190,138.5f,8);
            Housing(161,36,120,144,533,19,.435f,7);
            Pad(161,281,131,121,22,4,.154f);
            Print("OUTLETS",161,281,133.3f,9,.964f);
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
                Fastener(161+60*s,36+251*t,130,3.8f);
            for(int v=-203;v<=-179;v+=6)Pad(161,v,130,89,2,2,.193f);
            foreach(int end in new[]{-1,1}){
                Pad(-227,37+end*175,145,15,48,16,.25f);
                Pin(Body(-227,67+end*175,151),Y,.006f,.06f,.588f,14);
            }
            int first=scene.Vertices.Count;
            Housing(-75,37,155,304,517,7,steel,4);
            Pad(-75,175,159,179,46,2,.211f);
            Print("MAIN PANEL",-75,180,160.5f,13,.963f);
            Print("SPLIT PHASE",-75,163,160.5f,6,.862f);
            Housing(46,34,160,32,87,10,.151f,5);
            Housing(46,33,164,19,71,8,.35f,4);
            Fastener(46,49,168,6);
            // Circuit directory on the inside of the door.
            Pad(-75,44,150,206,294,3,.947f);
            for(int i=0;i<12;i++)Pad(-75,147-20*i,148,182,1,1,.307f);
            Pad(-32,37,148,1,220,1,.307f);
            int directory=scene.Vertices.Count;
            Print("CIRCUIT DIRECTORY",-75,169,147.8f,9);
            for(int i=0;i<4;i++)
            {
                float level=137-20*i;
                Print((i+1).ToString(),-143,level,147.8f,7);
                Print(i switch{0=>"5-20R     L1",1=>"5-20R     L2",2=>"TT-30R    L1",_=>"14-50R L1 L2"},-52,level,147.8f,7);
            }
            Hinge(directory,Body(-75,0,147.8f),Matrix4x4.CreateRotationY(MathF.PI));
            if(fraction>0)Hinge(first,Body(-227,37,151),Matrix4x4.CreateRotationY(-2.68f*fraction));
        }

        void ServiceOutlet(int n,float fraction)
        {
            var pos=ServicePanels.Socket(spec,n+3);
            float x=pos.X,y=pos.Y,z=pos.Z;
            bool small=n<=2;
            var insert=ServiceInsert.Faces[small?0:n-2];
            float r=insert.Radius,half=small?29:n==3?36:41;
            float flange=small?56:half*2+2;
            float back=spec.Style=="house-service"?127:100;
            float depth=z-7-back;
            Housing(x,y,back+depth*.5f,flange,flange,depth,.086f,5);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Fastener(x+i*(flange*.5f-5),y+j*(flange*.5f-5),z-6,2.7f);
            Stud(x,y,z-6,r+2,4,.214f,24);
            Stud(x,y,z-5.6f,r,2,.043f,24);
            var tip=Body(x,y,z);
            if(fraction>0){
                insert.Draw(scene,tip);
                Stud(x,y,z,.93f,.37f,.187f,8);
                float labelX=n==4?x-20:x,labelY=small?y+r-3.65f:y-20;
                Marker(n,labelX,labelY,z+.16f,small?3.45f:4.45f);
            }
            Vector3 hinge;
            if(small){
                hinge=Body(x+half,y,z+3);
                Housing(x+half,y,z-1,8,26,12,.1f,2.5f);
                Pin(hinge+Y*.015f,Y,.0047f,.03f,.097f,14);
                Pin(hinge+Y*.0156f,Y,.0021f,.0312f,.426f,10);
            }
            else{
                hinge=Body(x,y+half,z+3);
                Housing(x,y+half,z-1,30,10,13,.091f,3);
                Pin(hinge+X*.016f,X,.0062f,.032f,.121f,16);
                Pin(hinge+X*.017f,X,.0028f,.034f,.468f,12);
                if(n==4)Stud(x,y-half-4,z-4,10,11,.109f);
            }
            int first=scene.Vertices.Count;
            if(small){
                Stud(x,y,z+6,27.2f,5.5f,.085f,32);
                Stud(x,y,z+6.6f,26.4f,1.6f,.123f,32);
                Housing(x+1,y,z+8,58,20,6,.093f,2.8f);
                Housing(x-2,y,z+11,45,16,1.8f,.152f,2.5f);
                for(int j=0;j<3;j++)Pad(x-16-j*2,y,z+12,.7f,9,.55f,.216f);
            }else{
                Housing(x,y,z+5.7f,half*2-2,half*2-2,10,.095f,6.5f);
                Housing(x,y,z+11,half*2-8,half*2-8,2,.136f,5);
                Housing(x,y+half-2,z+6,24,10,7,.123f,3);
            }
            Marker(n,x,y,z+12.5f,small?5.65f:6.65f);
            if(fraction>0)
            {
                var turn=small?Matrix4x4.CreateRotationY(1.65f*fraction):Matrix4x4.CreateRotationX(-1.58f*fraction);
                Hinge(first,hinge,turn);
            }
        }
    }

    // One immutable mesh per contact pattern. Scan strips between the contour
    // vertices leave actual openings rather than drawing slots over a solid cap.
    sealed class ServiceInsert
    {
        public static readonly ServiceInsert[] Faces=[new(0),new(1),new(2),new(3),new(4)];
        public readonly float Radius;
        readonly List<(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal,Vector3 Color)> faces=[];

        ServiceInsert(int type)
        {
            bool wall=type is 3 or 4,small=type==0 || wall,split=type==2;
            Radius=wall?17.5f:small?23:split?34:29;
            var curves=new List<Vector2[]>();
            var plastic=wall?new Vector3(.926f,.917f,.866f):new Vector3(.173f,.169f,.162f);
            var brass=new Vector3(.919f,.626f,.247f);
            Vector3 Point(Vector2 a,float z=0)=>new(a.X*.001f,a.Y*.001f,z*.001f);
            Vector2[] Circle(float r)=>Enumerable.Range(0,32).Select(i=>{
                var (s,c)=MathF.SinCos(i*MathF.PI/16);
                return r*new Vector2(c,s);
            }).ToArray();
            void Rect(Vector2 center,Vector2 axis,float w,float h)
            {
                var u=axis*w*.5f;
                var v=new Vector2(-axis.Y,axis.X)*h*.5f;
                curves.Add([center-u-v,center+u-v,center+u+v,center-u+v]);
            }
            void Earth(float y,float radius)
            {
                float sign=small?1:-1;
                var hole=new List<Vector2>{new(-radius,y-radius*sign),new(radius,y-radius*sign)};
                for(int j=0;j<=10;j++){
                    var (s,c)=MathF.SinCos(j*MathF.PI/10);
                    hole.Add(new(c*radius,y+s*radius*sign));
                }
                curves.Add(hole.ToArray());
            }
            curves.Add(Circle(Radius));
            if(small)
            {
                // 5-20R neutral T, straight line slot, D-shaped earth.
                if(type==3)Rect(new(-6.35f,3),Vector2.UnitX,2.8f,9);
                else curves.Add([new(-8,-1),new(-5,-1),new(-5,7),new(-8,7),
                    new(-8,4.4f),new(-12,4.4f),new(-12,1.6f),new(-8,1.6f)]);
                Rect(new(6.35f,3),Vector2.UnitX,3,8);
                Earth(-8,3.5f);
            }
            else if(split)
            {
                // Two opposite vertical blades and the lower neutral on a 14-50R.
                foreach(int side in new[]{-1,1})Rect(new(side*14,0),Vector2.UnitX,4,11.5f);
                Rect(new(0,-14),Vector2.UnitX,4,11.5f);
                Earth(15,4.7f);
            }
            else
            {
                // TT-30R has two angled blades below the ground contact.
                foreach(int side in new[]{-1,1})
                    Rect(new(side*10,-6),Vector2.Normalize(new(1,-side)),4,11.5f);
                Earth(10.5f,4.7f);
            }

            var levels=curves.SelectMany(v=>v).Select(v=>MathF.Round(v.Y,4)).Distinct().Order().ToArray();
            for(int k=1;k<levels.Length;k++)
            {
                float lo=levels[k-1],hi=levels[k],mid=(lo+hi)*.5f;
                var edges=new List<(Vector2 A,Vector2 B)>();
                foreach(var contour in curves)
                for(int j=0;j<contour.Length;j++)
                {
                    var p=contour[j];var q=contour[(j+1)%contour.Length];
                    if((p.Y>mid)==(q.Y>mid))continue;
                    Vector2 Cross(float y)=>Vector2.Lerp(p,q,(y-p.Y)/(q.Y-p.Y));
                    edges.Add((Cross(lo),Cross(hi)));
                }
                edges.Sort((l,r)=>(l.A.X+l.B.X).CompareTo(r.A.X+r.B.X));
                for(int i=0;i+1<edges.Count;i+=2)
                {
                    var l=edges[i];var r=edges[i+1];
                    faces.Add((Point(l.A),Point(r.A),Point(r.B),Point(l.B),Vector3.UnitZ,plastic));
                }
            }
            for(int i=0;i<curves.Count;i++)
            {
                var contour=curves[i];
                float area=0;
                for(int k=0;k<contour.Length;k++){
                    var a=contour[k];var b=contour[(k+1)%contour.Length];
                    area+=a.X*b.Y-a.Y*b.X;
                }
                for(int k=0;k<contour.Length;k++){
                    var a=contour[k];var b=contour[(k+1)%contour.Length];
                    var normal=Vector3.Normalize(new Vector3(a.Y-b.Y,b.X-a.X,0))*Math.Sign(area)*(i==0?-1:1);
                    faces.Add((Point(a),Point(b),Point(b,-1.6f),Point(a,-1.6f),normal,i==0?plastic:new(.057f)));
                    faces.Add((Point(a,-1.6f),Point(b,-1.6f),Point(b,-5.65f),Point(a,-5.65f),normal,i==0?plastic:brass));
                }
            }
        }
        public void Draw(Scene scene,Vector3 tip)
        {
            foreach(var f in faces)scene.Quad(tip+f.A,tip+f.B,tip+f.C,tip+f.D,f.Normal,f.Color,11);
        }
    }
}
