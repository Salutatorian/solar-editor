namespace SolarEditor;

partial class Scene
{
    // Chassis and visible connector tips share the same dimensioned local coordinate system.
    // +Z is the service face. A spec's W/H/D is the outer envelope, in millimetres.
    // Positions are schematic estimates, not manufacturer drilling or termination drawings.
    static Vector3 DeviceSize(DeviceSpec spec)=>new Vector3(spec.WidthMm,spec.HeightMm,spec.DepthMm)*.001f;
    public static Vector3 TerminalPoint(DeviceSpec spec,Vector3 center,int index)=>
        spec.Style=="dhm1b"?DihoolTerminal(spec,center,index):
        spec.Style=="pv-box"?CombinerTerminal(spec,center,index):
        HousePanel.IsHouse(spec)?HousePanel.Terminal(spec,center,index):
        PlugFit.Service(spec)?ServiceTerminal(spec,center,index):
        spec.Style is "appliance" or "extension"?ApplianceTerminal(spec,center,index):
        spec.Id is "inv-eg4-12kpv" or "inv-eg4-18kpv"?EgPvTerminal(spec,center,index):
        IsProtection(spec)?ProtectionTerminal(spec,center,index):
        spec.Style=="eg4ll"?LLTerminal(spec,center,index):
        center+DeviceSize(spec)*DevicePort(spec,index);

    // Use logical port names to map the diagram even if a variant omits a group.
    static Vector3 DevicePort(DeviceSpec s,int i)
    {
        var ports=s.Ports;
        if((uint)i>=(uint)ports.Length)throw new ArgumentOutOfRangeException(nameof(i));
        string port=ports[i];
        static float Across(int slot,int count,float left,float right)=>left+(slot+.5f)*(right-left)/count;
        float Row(float left,float right)=>Across(i,ports.Length,left,right);
        int Before(Func<string,bool> inGroup,out int count)
        {
            int slot=0;count=0;
            for(int j=0;j<ports.Length;j++)if(inGroup(ports[j])){count++;if(j<i)slot++;}
            return slot;
        }
        float Group(Func<string,bool> match,float left,float right)
        {
            int slot=Before(match,out int count);
            return Across(slot,Math.Max(1,count),left,right);
        }
        static bool PV(string name)=>name.StartsWith("PV",StringComparison.Ordinal);
        static bool Battery(string name)=>name.StartsWith("BAT",StringComparison.Ordinal);
        static bool AC(string name)=>name!="BMS" && !PV(name) && !Battery(name) && name is not ("N" or "PE");
        static bool Input(string name)=>name.Contains("IN",StringComparison.Ordinal);
        static bool Outlet(string name)=>name.StartsWith("OUTLET",StringComparison.Ordinal);
        switch(s.Kind)
        {
            case DeviceKind.Battery:
                if(s.Id.StartsWith("eg4-wall-",StringComparison.Ordinal))
                    return port.StartsWith("BMS")?new(port=="BMS IN"?-.044f:.044f,.489f,-.184f):
                        new(Group(Battery,-.442f,.442f),.496f,.145f);
                if(s.Style=="rack"){
                    if(s.Id.StartsWith("pylontech-",StringComparison.Ordinal))
                        return new(Row(.113f,.396f),.134f,.456f);
                    if(port.StartsWith("BMS"))return new(port=="BMS IN"?-.17f:.038f,-.225f,.419f);
                    bool positive=port.EndsWith('+');
                    var x=Group(p=>Battery(p) && p.EndsWith('+')==positive,positive?-.377f:.235f,positive?-.235f:.377f);
                    return new(x,.184f,.457f);
                }
                if(s.Style is "upright" or "post")return new(Row(-.68f,.68f),.494f,.245f);
                if(s.Style=="stack")return new(.385f,.418f+Row(-.054f,.054f),.436f);
                return new(Row(-.35f,.35f),-.376f,.38f);
            case DeviceKind.Breaker:
                if(s.Id.StartsWith("schneider-a9n616",StringComparison.Ordinal))return new(Row(-.5f,.5f),-.379f,.196f);
                if(s.Style=="marine")return new(Row(-.604f,.604f),.222f,.415f);
                bool incoming=Input(port) || port.StartsWith("LINE",StringComparison.Ordinal);
                return new(Group(p=>(Input(p)||p.StartsWith("LINE",StringComparison.Ordinal))==incoming,-.5f,.5f),incoming?.356f:-.356f,s.Style=="panel"?-.16f:.196f);
            case DeviceKind.Feed:
                if(s.Style=="metered-box")return DistributionJack(i)*.001f/DeviceSize(s)-Vector3.UnitZ*.5f;
                if(s.Style=="combiner")
                    return PV(port)?new(Group(PV,-.45f,.45f),.207f,.316f):new(Group(p=>!PV(p),-.22f,.22f),-.253f,.316f);
                if(s.Style=="portable-box"){
                    if(Outlet(port)){
                        int slot=Before(Outlet,out _);
                        return new(.038f+.262f*(slot%2),.105f-.328f*(slot/2),.47f);
                    }
                    return new(-.284f+(i-1)*.096f,-.269f,.251f);
                }
                return new(Row(-.425f,.425f),-.052f,.25f);
        }
        if(s.Style=="micro"){
            bool dc=PV(port)||Battery(port);
            return new(dc?-.461f:.461f,Group(p=>(PV(p)||Battery(p))==dc,-.41f,.34f),.18f);
        }
        // EG4 interface diagrams: 6000XP p. 9, 12000XP p. 16, 18kPV p. 15, FlexBOSS21 p. 21.
        switch(s.Id)
        {
            case "inv-eg4-6000xp":
                if(port=="BMS")return new(-.351f,-.308f,.253f);
                if(Battery(port))return new(Group(Battery,-.212f,.04f),-.341f,.359f);
                if(PV(port))return new(Group(PV,.298f,.44f),-.311f,.288f);
                if(port is "N" or "PE")return new(port=="N"?.12f:.32f,-.39f,.316f);
                return new(Group(AC,.046f,.286f),-.32f,.31f);
            case "inv-eg4-12000xp":
                if(Battery(port))return new(Group(Battery,-.47f,-.29f),-.274f,.352f);
                if(PV(port))return new(Group(PV,.26f,.464f),-.31f,.278f);
                if(port is "N" or "PE")return new(port=="N"?.003f:.244f,-.361f,.32f);
                return new(Group(AC,-.1f,.226f),-.282f,.31f);
            case "inv-eg4-12kpv":
            case "inv-eg4-18kpv":
            case "inv-eg4-flexboss21":
                bool flex=s.Id=="inv-eg4-flexboss21";
                if(PV(port))return new(Group(PV,-.437f,-.229f),-.367f,.297f);
                if(Battery(port))return new(Group(Battery,-.123f,flex?.087f:.124f),-.305f,.329f);
                if(port is "N" or "PE")return new(port=="N"?.35f:-.012f,-.416f,.264f);
                return new(Group(AC,flex?.292f:.145f,.46f),-.327f,.311f);
        }
        return new(Row(-.434f,.434f),-.362f,.318f);
    }

    static bool IsProtection(DeviceSpec spec)=>spec.Id.StartsWith("schneider-a9n616") || spec.Id.StartsWith("midnite-mnedc");
    public void DrawDevice(DeviceSpec spec,Vector3 center,bool open,bool selected,bool switchedOn,bool connected=false,int occupiedOutlets=0,int mask=0,float lid=-1)
    {
        if(spec.Style=="dhm1b"){DrawDihool(spec,center,open,selected,switchedOn,connected,mask);return;}
        if(spec.Style=="pv-box"){DrawCombiner(spec,center,open,selected,switchedOn,connected,lid);return;}
        if(HousePanel.IsHouse(spec)){DrawHouse(new(0,spec.Id,center.X,center.Y,open,switchedOn),selected,lid,null,center);return;}
        if(PlugFit.Service(spec)){DrawService(spec,center,open,selected,switchedOn,mask,occupiedOutlets,lid);return;}
        if(spec.Kind==DeviceKind.BatteryRack){DrawRack(center-Vector3.UnitZ*(spec.DepthMm*.0005f),spec.Id[^1]-'0');return;}
        if(spec.Style is "appliance" or "extension"){DrawAppliance(spec,center,open,selected,switchedOn,mask:mask);return;}
        if(spec.Id is "inv-eg4-12kpv" or "inv-eg4-18kpv"){DrawEgPv(spec,center,open,selected,switchedOn,mask);return;}
        if(IsProtection(spec)){DrawProtection(spec,center,open,selected,switchedOn,connected);return;}
        if(spec.Style=="eg4ll"){
            DrawLL(spec,center,open,selected,switchedOn,connected,mask);
            return;
        }
        if(spec.Style=="metered-box"){
            new DeviceMesh(this,spec,center,open,selected,switchedOn).Distribution(occupiedOutlets,mask,lid);
            return;
        }
        // Direct-access plugs and posts occupy the same space as their dust caps.
        // Recessed service panels close independently over the routed leads.
        bool direct=spec.Kind==DeviceKind.Battery || spec.Style is "portable-box" or "marine" or "micro" or "panel";
        new DeviceMesh(this,spec,center,open || direct && connected,selected,switchedOn,mask).Draw();
    }

    sealed partial class DeviceMesh(Scene scene,DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,int mask=0)
    {
        static readonly Vector3 X=Vector3.UnitX,Y=Vector3.UnitY,Z=Vector3.UnitZ;
        readonly Vector3 size=DeviceSize(spec);
        float cabinetScale=1;
        float W=>size.X*cabinetScale;
        float H=>size.Y;
        float D=>size.Z;
        float Face=>Math.Min(W,H);
        float White=>selected?.974f:.847f;
        float Led=>on?.985f:.245f;
        Vector3 At(float x,float y,float z)=>center+size*new Vector3(x*cabinetScale,y,z);
        void Part(float x,float y,float z,float w,float h,float d,float gray)=>
            scene.Box(At(x,y,z),X,Y,Z,w*W,h*H,d*D,new(gray));
        // One shared center and one vertex per corner, including for little screw heads.
        // Flat shading on the sides stays separate from the planar end face.
        void Cap(Vector3 origin,ReadOnlySpan<Vector3> corners,Vector3 normal,Vector3 color,bool reverse=false)
        {
            int k=scene.Vertices.Count;
            scene.Vertices.Add(new(origin,normal,color,default,0));
            for(int i=0;i<corners.Length;i++)
            {
                scene.Vertices.Add(new(origin+corners[i],normal,color,default,0));
                int a=k+i+1,b=k+1+(i+1)%corners.Length;
                scene.Indices.Add(k);scene.Indices.Add(reverse?b:a);scene.Indices.Add(reverse?a:b);
            }
        }
        void Pin(Vector3 tip,Vector3 normal,float radius,float length,float gray,int sides=12)
        {
            if(length<=0 || radius<=0)return;
            var root=tip-normal*length;
            var u=Vector3.Normalize(Vector3.Cross(normal,Math.Abs(normal.Y)>.96f?X:Y))*radius;
            var v=Vector3.Cross(normal,u);
            var paint=new Vector3(gray);
            Span<Vector3> rim=stackalloc Vector3[sides];
            for(int i=0;i<sides;i++){
                var (s,c)=MathF.SinCos(i*MathF.Tau/sides);
                rim[i]=u*c+v*s;
            }
            for(int i=0;i<sides;i++){
                var a=rim[i];var b=rim[(i+1)%sides];
                scene.Quad(root+a,root+b,tip+b,tip+a,Vector3.Normalize(a+b),paint);
            }
            Cap(tip,rim,normal,paint);
        }
        void Screw(float x,float y,float z,float radius)
        {
            var p=At(x,y,z);
            Pin(p,Z,radius,radius*.43f,.35f,10);
            Pin(p+Z*radius*.1f,Z,radius*.76f,radius*.12f,.82f,10);
            scene.Box(p+Z*radius*.125f,X,Y,Z,radius*1.15f,radius*.233f,radius*.07f,new(.17f));
        }

        // A rounded, folded enclosure with a narrow bevel that catches the light.
        void Shell(float x,float y,float z,float w,float h,float d,float gray,float rounding=.045f)
        {
            float a=w*W*.5f,b=h*H*.5f,r=Math.Min(a,b)*Math.Min(.99f,rounding*2),depth=d*D;
            float bevel=Math.Min(depth*.28f,r*.27f);
            Vector3 front=At(x,y,z)+Z*(depth*.5f),back=front-Z*depth;
            const int n=16;
            Span<Vector3> rim=stackalloc Vector3[n];
            Span<Vector3> normal=stackalloc Vector3[n];
            for(int i=0;i<n;i++)
            {
                var (s,c)=MathF.SinCos((i/4+i%4/3f)*(MathF.PI/2));
                normal[i]=new(c,s,0);
                rim[i]=new Vector3(i/4 is 0 or 3?a-r:r-a,i/4<2?b-r:r-b,0)+normal[i]*r;
            }
            var paint=new Vector3(gray);
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                var u=rim[i];var v=rim[j];var facing=Vector3.Normalize(normal[i]+normal[j]);
                var p=front+u-normal[i]*bevel;var q=front+v-normal[j]*bevel;
                scene.Quad(back+u,back+v,front+v-Z*bevel,front+u-Z*bevel,facing,paint*.92f);
                scene.Quad(front+u-Z*bevel,front+v-Z*bevel,q,p,Vector3.Normalize(facing+Z),paint);
            }
            Cap(back,rim,-Z,paint*.7f,true);
            for(int i=0;i<n;i++)rim[i]-=normal[i]*bevel;
            Cap(front,rim,Z,paint);
        }

        // Recessed status window, key row and segmented indicators.
        void Meter(float x,float y,float z,float w,float h,bool controls)
        {
            Shell(x,y,z-.015f,w,h,.03f,.13f,.11f);
            float relief=Math.Min(1,(.499f-z)/.022f);
            float up=controls?.084f:0;
            Part(x,y+h*up,z+.005f*relief,w*.62f,h*(controls?.46f:.72f),.012f*relief,on?.64f:.27f);
            if(on){
                for(int j=0;j<4;j++)Part(x+(-.202f+j*.058f)*w,y+h*up,z+.013f*relief,w*.04f,h*(.075f+.04f*j),.005f*relief,.21f);
                Part(x+w*.132f,y+h*(up+.068f),z+.013f*relief,w*.2f,h*.037f,.005f*relief,.22f);
                Part(x+w*.1f,y+h*(up-.047f),z+.013f*relief,w*.14f,h*.036f,.005f*relief,.22f);
            }
            if(!controls)return;
            float r=Math.Min(w*W*.046f,h*H*.058f);
            for(int i=0;i<4;i++)Pin(At(x+(i-1.5f)*w*.155f,y-.308f*h,z+.022f*relief),Z,r,.023f*D*relief,.765f);
            Pin(At(x-w*.4f,y+h*.22f,z+.012f*relief),Z,r*.49f,.013f*D*relief,Led);
            Pin(At(x+w*.4f,y+h*.22f,z+.012f*relief),Z,r*.49f,.013f*D*relief,.436f);
        }

        // Printed part identification. Plane geometry keeps the lettering legible
        // without textures or a separate text renderer in the 3D scene.
        public void Legend(string text,Vector3 center,float height,float gray)
        {
            float dot=height/7;
            for(int i=0;i<text.Length;i++)
            {
                // Rows, five bits per row. A contiguous run is one quad.
                ReadOnlySpan<byte> rows=text[i] switch {
                    'E'=>[31,16,16,30,16,16,31], 'G'=>[15,16,16,23,17,17,15],
                    '4'=>[18,18,18,31,2,2,2], 'L'=>[16,16,16,16,16,16,31],
                    'I'=>[31,4,4,4,4,4,31], 'F'=>[31,16,16,30,16,16,16],
                    'P'=>[30,17,17,30,16,16,16], 'O'=>[14,17,17,17,17,17,14],
                    'W'=>[17,17,17,21,21,21,10], 'R'=>[30,17,17,30,20,18,17],
                    'A'=>[14,17,17,31,17,17,17], 'B'=>[30,17,17,30,17,17,30],
                    'C'=>[15,16,16,16,16,16,15], 'D'=>[30,17,17,17,17,17,30],
                    'H'=>[17,17,17,31,17,17,17], 'J'=>[7,2,2,2,2,18,12],
                    'K'=>[17,18,20,24,20,18,17], 'M'=>[17,27,21,21,17,17,17],
                    'N'=>[17,25,21,21,19,17,17], 'Q'=>[14,17,17,17,21,18,13],
                    'S'=>[15,16,16,14,1,1,30], 'T'=>[31,4,4,4,4,4,4],
                    'U'=>[17,17,17,17,17,17,14], 'V'=>[17,17,17,17,17,10,4],
                    'X'=>[17,17,10,4,10,17,17], 'Y'=>[17,17,10,4,4,4,4],
                    'Z'=>[31,1,2,4,8,16,31], '0'=>[14,17,19,21,25,17,14],
                    '1'=>[4,12,4,4,4,4,14], '2'=>[14,17,1,2,4,8,31],
                    '3'=>[30,1,1,14,1,1,30], '5'=>[31,16,16,30,1,1,30],
                    '6'=>[14,16,16,30,17,17,14], '7'=>[31,1,2,4,4,8,8],
                    '8'=>[14,17,17,14,17,17,14], '9'=>[14,17,17,15,1,1,14],
                    '%'=>[17,2,4,4,8,16,17], '+'=>[0,4,4,31,4,4,0], '-'=>[0,0,0,31,0,0,0], '.'=>[0,0,0,0,0,6,6],
                    _=>[]
                };
                var origin=center+X*((6*i-3*text.Length+.5f)*dot);
                for(int j=0;j<rows.Length;j++)
                for(int x=0;x<5;x++)
                {
                    if((rows[j]&(16>>x))==0)continue;
                    int left=x;
                    while(x<4 && (rows[j]&(8>>x))!=0)x++;
                    if(j>0 && rows[j]==rows[j-1])continue;
                    int run=1;
                    while(j+run<rows.Length && rows[j+run]==rows[j])run++;
                    var a=origin+(X*left+Y*(3.5f-j-run))*dot;
                    var b=a+X*((x-left+1)*dot);
                    scene.Quad(a,b,b+Y*(dot*run),a+Y*(dot*run),Z,new(gray));
                }
            }
        }

        // Silk-screen printing and raised terminal identification strips.
        void Ink(string text,float x,float y,float z,float width,float height,float gray=.111f)
        {
            float h=Math.Min(H*height,W*width*7/(6*text.Length));
            Legend(text,At(x,y,z),h,gray);
        }
        void Tag(string text,float x,float y,float z,float w,float h,bool dark=false)
        {
            Part(x,y,z-.006f,w,h,.012f,dark?.104f:.878f);
            Ink(text,x,y,z+.0017f,w*.88f,h*.635f,dark?.955f:.109f);
        }

        void Fan(float y,float r)
        {
            var p=At(.497f,y,0);
            Pin(p-X*.003f*W,X,r,.007f*W,.083f,20);
            Pin(p,X,r*.27f,.012f*W,.32f);
            for(int i=0;i<6;i++)
            {
                var (s,c)=MathF.SinCos(i*MathF.PI/6);
                scene.Box(p,Y*c+Z*s,Z*c-Y*s,X,1.93f*r,.046f*r,.004f*W,new(.57f));
            }
            for(int j=1;j<=3;j++)
            {
                float radius=r*(.25f+.233f*j);
                var v=p+Y*radius;
                for(int i=1;i<=16;i++){
                    var (s,c)=MathF.SinCos(i*MathF.Tau/16);
                    var next=p+radius*(Y*c+Z*s);
                    var axis=Vector3.Normalize(next-v);
                    scene.Box((v+next)*.5f,axis,Vector3.Cross(X,axis),X,Vector3.Distance(v,next),.031f*r,.003f*W,new(.6f));
                    v=next;
                }
            }
        }

        void RailOfPorts(float x,float y,float z,float span,int count)
        {
            for(int k=0;k<count;k++){
                float u=x+((k+.5f)/count-.5f)*span;
                Part(u,y,z,span/count*.88f,.041f,.044f,.52f);
                Part(u,y,z+.023f,span/count*.69f,.026f,.006f,.065f);
                Part(u,y-.008f,z+.027f,span/count*.41f,.005f,.004f,.775f);
            }
        }

        void ColorPart(float x,float y,float z,float w,float h,float d,Vector3 tint)=>
            scene.Box(At(x,y,z),X,Y,Z,W*w,H*h,D*d,tint,11);

        void XpDisplay()
        {
            Shell(0,.218f,.482f,.245f,.141f,.014f,.077f,.051f);
            Part(0,.232f,.49f,.174f,.07f,.004f,.035f);
            if(on)Ink("6000XP",0,.232f,.493f,.125f,.018f,.335f);
            Ink("NORMAL",-.044f,.191f,.492f,.043f,.006f,.915f);
            Ink("FAULT",.044f,.191f,.492f,.039f,.006f,.915f);
            for(int i=0;i<4;i++){
                float x=(i-1.5f)*.045f;
                Pin(At(x,.17f,.493f),Z,.014f*W,.006f*D,.839f,16);
                Pin(At(x,.17f,.496f),Z,.0117f*W,.005f*D,.061f,16);
                Ink(i switch{0=>"RETURN",1=>"UP",2=>"DOWN",_=>"ENTER"},x,.155f,.492f,.035f,.005f,.962f);
                Part(x,.17f,.497f,.012f,.0018f,.002f,.946f);
                if(i!=2)Part(x,.17f,.497f,.002f,.008f,.002f,.946f);
            }
            Part(0,-.031f,.435f,.979f,.021f,.046f,.685f);
            for(int i=-1;i<=1;i++)Screw(i*.298f,-.03f,.467f,.0062f*Face);
            foreach(int sign in new[]{-1,1})
                Pin(At(sign*.566f,-.069f,-.092f),X*sign,.019f*W,.091f*W,.167f,16);
            Shell(-.529f,-.153f,-.078f,.089f,.079f,.32f,.151f,.109f);
            Part(-.529f,-.153f,.093f,.072f,.066f,.025f,.204f);
            Ink("WIFI",-.529f,-.147f,.109f,.069f,.012f,.957f);
            Pin(At(-.529f,-.167f,.112f),Z,.004f*W,.009f*D,.773f);
            for(int j=0;j<4;j++)Part(-.567f,-.168f+j*.011f,-.043f,.012f,.006f,.207f,.086f);
            ColorPart(.496f,-.13f,-.018f,.031f,.056f,.205f,new(.97f,.781f,.019f));
            ColorPart(.515f,-.13f,-.018f,.016f,.047f,.165f,new(.927f,.066f,.043f));
            ColorPart(.539f,-.13f,.006f,.057f,.016f,.069f,new(.988f,.759f,.054f));
            ColorPart(.539f,-.123f,.006f,.053f,.009f,.074f,new(.893f,.075f,.026f));
        }

        void XpBay()
        {
            // 6000XP service face. Stepped black shroud around the communication
            // sockets, battery disconnect and paired LOAD, GRID and GEN switches.
            Part(0,-.124f,.256f,.837f,.167f,.146f,.084f);
            Part(-.317f,-.241f,.256f,.203f,.068f,.146f,.084f);
            Part(-.022f,-.241f,.256f,.092f,.068f,.146f,.084f);
            Part(.365f,-.241f,.256f,.107f,.068f,.146f,.084f);
            foreach(int s in new[]{-1,1}){
                Screw(s*.389f,-.054f,.331f,.008f*Face);
                Screw(s*.405f,-.217f,.331f,.007f*Face);
            }
            ColorPart(-.073f,-.281f,.192f,.265f,.153f,.022f,new(.02f,.393f,.28f));
            ColorPart(-.307f,-.315f,.194f,.189f,.082f,.018f,new(.024f,.318f,.214f));
            RailOfPorts(-.351f,-.308f,.224f,.093f,3);
            Part(-.351f,-.308f,.245f,.031f,.017f,.013f,.036f);
            for(int i=0;i<8;i++)Part(-.3615f+i*.003f,-.311f,.252f,.0014f,.006f,.002f,.758f);
            Part(-.265f,-.336f,.214f,.094f,.017f,.019f,.174f);
            for(int i=0;i<10;i++)Pin(At(-.305f+i*.009f,-.336f,.231f),Z,Face*.0038f,.014f*D,.763f,6);
            Ink("BAT COM",-.351f,-.347f,.232f,.095f,.009f,.924f);
            Ink("BATTERY",-.13f,-.368f,.219f,.106f,.01f,.91f);
            Part(-.133f,-.257f,.244f,.086f,.095f,.086f,.112f);
            for(int j=-1;j<=1;j+=2){
                Part(-.133f+j*.02f,(mask&1)==0?-.252f:-.266f,.29f,.034f,.065f,.011f,.223f);
                Screw(-.133f+j*.02f,-.224f,.296f,.006f*Face);
            }
            Tag("+",-.177f,-.339f,.283f,.021f,.029f);
            Tag("-",.008f,-.339f,.283f,.021f,.029f);
            for(int j=0;j<3;j++){
                float x=.086f+j*.08f;
                float offset=(mask&(1<<(j==0?1:j+2)))==0?0:-.011f;
                Part(x,-.27f,.235f,.078f,.13f,.091f,.929f);
                ColorPart(x,-.236f,.283f,.072f,.003f,.006f,new(.018f,.429f,.656f));
                for(int p=-1;p<=1;p+=2){
                    Ink(p<0?"L1":"L2",x+p*.019f,-.249f,.284f,.028f,.012f);
                    Screw(x+p*.02f,-.219f,.291f,.0077f*Face);
                    Part(x+p*.019f,-.28f,.288f,.025f,.034f,.021f,.123f);
                    ColorPart(x+p*.019f,-.281f+offset,.307f,.022f,.028f,.036f,new(.039f,.427f,.898f));
                }
                ColorPart(x,-.29f+offset,.327f,.071f,.012f,.012f,new(.025f,.306f,.71f));
                Ink(j==0?"LOAD":j==1?"GRID":"GEN",x,-.358f,.228f,.061f,.011f,.97f);
            }
            Part(.347f,-.324f,.213f,.131f,.089f,.044f,.245f);
            Ink("1+ 1- 2+ 2-",.36f,-.339f,.237f,.123f,.01f,.979f);
            Ink("PV INPUT",.36f,-.355f,.237f,.123f,.01f,.979f);
            Ink("N",.12f,-.413f,.195f,.061f,.01f,.958f);
            Ink("PE",.32f,-.413f,.195f,.061f,.01f,.958f);
        }

        void Inverter()
        {
            if(spec.Style=="micro"){Micro();return;}
            bool small=spec.Id=="inv-eg4-6000xp",large=spec.Id=="inv-eg4-12000xp";
            if(small)cabinetScale=.87f;
            bool xp=small||large,eg4=spec.Id.StartsWith("inv-eg4-",StringComparison.Ordinal);
            bool charger=spec.Style=="inverter-charger",central=spec.Style=="central";
            float split=small?-.024f:large?-.157f:central?-.266f:charger?-.164f:-.133f;
            float upper=.5f-split,lower=1-upper;
            // Backplane, hanging rails, perimeter lips and front halves.
            Part(0,0,-.467f,.816f,.93f,.066f,.24f);
            foreach(int sign in new[]{-1,1}){
                Part(0,sign*.472f,-.458f,.675f,.056f,.073f,.49f);
                for(int i=-1;i<=1;i++)Pin(At(i*.29f,sign*.481f,-.417f),Z,.009f*Face,.007f*D,.085f);
            }
            Shell(0,0,-.207f,.972f,.965f,.472f,.238f);
            Shell(0,(.49f+split)/2,-.019f,.98f,upper-.018f,.834f,.215f);
            Shell(0,(.49f+split)/2,.412f,.995f,upper-.013f,.13f,charger?.395f:White,eg4?.059f:.109f);
            if(xp){
                int n=large?4:3;
                for(int i=0;i<n;i++)Fan(.43f-(i+.5f)*(upper-.117f)/n,Math.Min(.383f*D,H*(upper-.126f)/n*.422f));
                for(int i=0;i<28;i++)
                    Part(-.492f,split+.042f+(upper-.095f)*i/27,0,.009f,.007f,.748f,.056f);
                Pin(At(-.499f,split-.078f,0),-X,Face*.043f,W*.045f,.116f,16);
                Part(-.49f,split-.078f,0,.02f,.052f,.048f,.702f);
                Part(.487f,split-.121f,-.04f,.026f,.088f,.326f,.17f);
            }
            else {
                for(int i=0;i<17;i++)Part((i-8)*.056f,split+upper*.528f,-.47f,.015f,upper*.803f,.06f,.411f);
                for(int i=0;i<9;i++)Part(.493f,split+.059f+i*.019f,0,.006f,.009f,.5f,.1f);
            }
            if(central){
                Part(0,.18f,.479f,.008f,.6f,.008f,.244f);
                for(int side=-1;side<=1;side+=2)
                {
                    for(int i=0;i<16;i++)Part(side*.238f,.43f-i*.011f,.484f,.35f,.0058f,.016f,.236f);
                    Part(side*.047f,.046f,.49f,.018f,.113f,.019f,.117f);
                }
                Meter(-.235f,.117f,.489f,.3f,.101f,true);
            }
            else {
                if(eg4){
                    var badge=At(0,large?.309f:.389f,.488f);
                    Pin(badge-Z*.005f*D,Z,.091f*Face,.009f*D,.457f,32);
                    Pin(badge,Z,.084f*Face,.014f*D,.066f,32);
                    Legend("EG4",badge+Z*.001f*D,.054f*Face,.598f);
                }
                if(large){
                    Shell(0,.037f,.482f,.479f,.112f,.015f,.085f,.48f);
                    Meter(-.065f,.037f,.494f,.239f,.075f,false);
                    Pin(At(.108f,.037f,.497f),Z,.034f*Face,.01f*D,.557f);
                    Pin(At(.108f,.037f,.499f),Z,.023f*Face,.005f*D,.13f);
                }
                else if(charger){
                    Part(0,.277f,.481f,.89f,.031f,.008f,.795f);
                    for(int j=0;j<4;j++)for(int i=0;i<2;i++)Pin(At(-.17f+i*.22f,-.015f-j*.03f,.491f),Z,.009f*Face,.018f*D,i==1?Led:.177f);
                }
                else if(spec.Style=="string"){
                    Part(0,.14f,.482f,.654f,.03f,.012f,.167f);
                    for(int i=0;i<3;i++)Pin(At(-.209f+i*.051f,.139f,.493f),Z,.007f*Face,.008f*D,i==0?Led:.448f);
                }
                else if(small)XpDisplay();
                else Meter(0,.153f,.486f,.368f,.163f,true);
            }
            // The service panel comes off separately from the sealed power stage.
            float y=(split-.488f)/2;
            Shell(0,y,.105f,.938f,lower-.043f,.162f,small?.097f:.335f);
            Part(0,-.471f,.081f,.945f,.057f,.207f,small?.08f:.25f);
            foreach(int side in new[]{-1,1}){
                Part(side*(small?.493f:.477f),y,.218f,small?.012f:.023f,lower-.008f,.359f,small?.117f:.43f);
                Part(side*.477f,-.476f,.218f,.045f,.033f,.359f,small?.105f:.37f);
            }
            scene.EntryPlates(spec,center);
            if(!open){
                Shell(0,y,.469f,.997f,lower-.024f,.028f,charger?.328f:eg4&&!large?.098f:White,.072f);
                if(xp)Part(0,split-.009f,.487f,.923f,.009f,.012f,.369f);
                for(int i=-1;i<=1;i++){
                    Screw(.391f*i,-.46f,.492f,.009f*Face);
                    Screw(.391f*i,split-.038f,.492f,.009f*Face);
                }
                return;
            }
            if(spec.Ports.Length==0)return;
            if(small){cabinetScale=1;XpBay();}
            else if(large){
                RailOfPorts(-.176f,-.248f,.23f,.114f,3);
                Part(-.38f,-.221f,.237f,.176f,.09f,.091f,.51f);
                for(int i=0;i<8;i++)
                {
                    float x=-.1f+.326f*(i+.5f)/8;
                    Part(x,-.225f,.234f,.039f,.087f,.081f,.773f);
                    Part(x,-.24f,.29f,.03f,.018f,.031f,.221f);
                }
                for(int i=0;i<8;i++)Part(.273f+.0255f*i,-.264f,.23f,.022f,.044f,.047f,.196f);
                Part(-.174f,-.347f,.229f,.109f,.025f,.038f,.595f);
            }
            else {
                RailOfPorts(-.312f,split-lower*.251f,.23f,.18f,4);
                if(eg4){
                    Part(.046f,-.211f,.248f,.332f,.102f,.125f,.833f);
                    for(int i=0;i<4;i++)Part(-.076f+i*.08f,-.215f,.326f,.062f,.028f,.038f,.211f);
                }
                else {
                    Part(.112f,split-lower*.251f,.217f,.589f,.023f,.055f,.569f);
                    for(int i=0;i<4;i++)Part(-.09f+.05f*i,split-lower*.251f,.263f,.029f,.041f,.08f,.721f);
                }
            }
        }

        void Micro()
        {
            Part(0,0,-.418f,.765f,1,.16f,.684f);
            for(int i=-1;i<=1;i+=2)
            {
                Pin(At(i*.282f,.439f,-.326f),Z,.026f*Face,.016f*D,.065f);
                Part(i*.434f,-.046f,-.046f,.131f,.706f,.387f,.147f);
            }
            Shell(0,-.049f,-.033f,.784f,.858f,.62f,.128f,.095f);
            if(open)
            {
                Part(0,-.044f,.284f,.66f,.72f,.025f,.344f);
                for(int i=-2;i<=2;i++)Part(.114f*i,-.052f,.314f,.077f,.444f,.044f,.178f);
            }
            else{
                Shell(0,-.049f,.338f,.788f,.836f,.169f,.207f,.076f);
                for(int i=-6;i<=6;i++)Part(i*.053f,-.012f,.458f,.023f,.626f,.078f,.266f);
                Part(0,-.221f,.496f,.318f,.153f,.008f,.712f);
            }
            foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
                Screw(.329f*i,-.044f+.333f*j,open?.294f:.436f,.018f*Face);
        }

        void Battery()
        {
            if(spec.Style=="rack"){
                // LiFePower4 V2: side ears and pulls, two pairs of terminals,
                // low left disconnect, communication row and recessed power key.
                bool pylon=spec.Id.StartsWith("pylontech-",StringComparison.Ordinal);
                bool lp=spec.Id.StartsWith("eg4-lp4",StringComparison.Ordinal);
                Shell(0,0,-.067f,.916f,.959f,.86f,.178f,.048f);
                Shell(0,0,.371f,.955f,.997f,.025f,.132f,.042f);
                for(int j=-1;j<=1;j+=2)
                {
                    Part(.476f*j,0,.358f,.048f,.984f,.012f,.228f);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Pin(At(j*.478f,k*.357f,.369f),Z,.028f*Face,.01f*D,.063f);
                        Part(j*.421f,k*.329f,.433f,.035f,.096f,.1f,.314f);
                        Screw(j*.449f,k*.439f,.388f,.022f*Face);
                    }
                    var handle=At(.421f*j,0,.479f);
                    Pin(handle+Y*(.375f*H),Y,Math.Min(.041f*Face,.018f*D),.75f*H,.267f);
                }
                if(lp){
                    Legend("LIFEPOWER4",At(0,.184f,.385f),Math.Min(.144f*H,.047f*W),.925f);
                    Ink("EG4",0,.386f,.387f,.084f,.087f,.946f);
                    Ink("V2",.172f,.39f,.388f,.049f,.054f,.739f);
                    Ink("51.2V 100AH",0,.022f,.387f,.242f,.051f,.885f);
                    for(int j=-1;j<=1;j+=2)
                    {
                        Part(j*.304f,.183f,.385f,.151f,.317f,.006f,.261f);
                        Ink(j<0?"+   +":"-   -",j*.305f,.413f,.389f,.141f,.107f,.98f);
                        Part(j*.398f,0,.385f,.002f,.914f,.006f,.439f);
                        for(int k=-1;k<=1;k+=2)Screw(j*.39f,k*.43f,.391f,.014f*Face);
                    }
                    Ink("ON",-.308f,-.05f,.387f,.05f,.052f,.937f);
                    Ink("OFF",-.308f,-.414f,.387f,.053f,.048f,.937f);
                    Ink("CAN",-.17f,-.103f,.387f,.047f,.04f,.903f);
                    Ink("RS485",-.041f,-.103f,.387f,.076f,.04f,.903f);
                    Ink("SOC",.155f,-.113f,.387f,.076f,.044f,.903f);
                    Ink("POWER",.301f,-.404f,.387f,.08f,.05f,.903f);
                    Part(0,.312f,.385f,.218f,.012f,.002f,.495f);
                    Part(-.308f,-.233f,.396f,.103f,.267f,.033f,White);
                    Part(-.308f,on?-.208f:-.258f,.43f,.078f,.077f,.055f,.177f);
                }
                else if(!pylon)Meter(0,.135f,.414f,.311f,.429f,true);
                else Part(-.203f,.145f,.392f,.29f,.206f,.012f,White);
                for(int i=0;i<5;i++){
                    float x=-.17f+i*.052f;
                    Part(x,-.222f,.394f,.046f,.139f,.027f,.579f);
                    Part(x,-.225f,.411f,.035f,.107f,.011f,.055f);
                    for(int k=0;k<4;k++)Part(x+(k-1.5f)*.006f,-.251f,.418f,.003f,.016f,.003f,.74f);
                }
                for(int i=0;i<6;i++)Pin(At(.101f+i*.022f,-.221f,.393f),Z,.018f*Face,.012f*D,i<4?Led:.41f);
                Pin(At(.304f,-.23f,.404f),Z,.091f*Face,.029f*D,.459f);
                Pin(At(.304f,-.23f,.409f),Z,.068f*Face,.006f*D,.109f);
                return;
            }
            if(spec.Style=="stack"){
                // Metered modules sit between a plinth and a control head.
                Part(0,-.022f,-.163f,.93f,.941f,.621f,.193f);
                Part(0,-.476f,-.008f,.929f,.048f,.935f,.163f);
                int count=Math.Clamp((int)MathF.Round((spec.HeightMm-296)/233),1,12);
                for(int i=0;i<count;i++){
                    float h=.787f/count,y=-.452f+(i+.5f)*h;
                    Shell(0,y,0,1,h*.974f,.994f,White,.067f);
                    Part(0,y+h*.269f,.498f,.165f,h*.115f,.004f,.258f);
                }
                Shell(0,.419f,-.083f,.988f,.16f,.831f,.215f,.088f);
                Shell(-.108f,.419f,.41f,.778f,.16f,.165f,White,.09f);
                Part(.164f,.42f,.496f,.091f,.008f,.005f,Led);
                if(!open)Shell(.387f,.419f,.415f,.207f,.16f,.164f,.44f);
                return;
            }
            if(spec.Style is "post" or "upright"){
                Shell(0,-.089f,0,.961f,.821f,.947f,.278f,.054f);
                Shell(0,.363f,0,.994f,.099f,.998f,.141f);
                Part(0,.421f,0,.662f,.021f,.622f,.354f);
                for(int i=0;i<13;i++)Part((i-6)*.071f,-.079f,-.478f,.012f,.69f,.041f,.17f);
                Part(0,-.046f,.477f,.544f,.341f,.016f,selected?1:.792f);
                if(spec.Style=="upright")Meter(0,.194f,.488f,.296f,.121f,false);
                else for(int i=0;i<6;i++)Pin(At((i-2.5f)*.115f,.454f,-.162f),Y,.031f*Face,.043f*H,.138f);
                return;
            }
            if(spec.Id.StartsWith("eg4-wall-",StringComparison.Ordinal)){
                Shell(0,-.05f,-.121f,.989f,.888f,.757f,.198f);
                Shell(0,-.053f,.347f,.996f,.88f,.226f,White,.051f);
                Meter(0,.253f,.475f,.26f,.102f,true);
                Part(0,.421f,0,.928f,.061f,.883f,.252f);
                foreach(float x in new[]{-.044f,.044f})
                {
                    Part(x,.465f,-.184f,.053f,.028f,.092f,.543f);
                    Part(x,.481f,-.184f,.036f,.008f,.064f,.046f);
                    for(int j=0;j<5;j++)Part(x+(j-2)*.0053f,.486f,-.2f,.0026f,.002f,.017f,.832f);
                }
                if(!open)Part(0,.469f,.114f,.914f,.059f,.582f,.147f);
                return;
            }
            Shell(0,0,-.133f,.981f,.994f,.733f,.24f);
            Shell(0,.117f,.347f,.996f,.745f,.221f,White,.117f);
            Part(0,.175f,.463f,.351f,.021f,.015f,.154f);
            for(int i=0;i<5;i++)Part(.048f*(i-2),.175f,.477f,.039f,.011f,.015f,Led);
            Part(-.46f,-.366f,.298f,.056f,.235f,.145f,.433f);
            Part(.46f,-.366f,.298f,.056f,.235f,.145f,.433f);
            if(open)RailOfPorts(0,-.301f,.268f,.135f,3);
            else Shell(0,-.378f,.365f,.986f,.228f,.185f,.371f,.141f);
        }

        void Breaker()
        {
            bool marine=spec.Style=="marine",panel=spec.Style=="panel",molded=spec.Style=="molded";
            if(marine){
                Shell(0,0,-.415f,.994f,.998f,.153f,.23f,.146f);
                Shell(0,0,-.154f,.837f,.949f,.391f,.139f,.195f);
                foreach(int j in new[]{-1,1})Screw(.46f*j,0,-.319f,.031f*Face);
                var axle=At(-.23f,-.202f,.271f);
                Pin(axle,Z,.147f*Face,.241f*D,.235f,18);
                var axis=Vector3.Normalize(new Vector3(1,on?.17f:-.48f,0));
                scene.Box(axle+axis*(.218f*W),axis,Vector3.Cross(Z,axis),Z,.55f*W,.083f*H,.159f*D,new(.381f));
                Pin(At(.281f,-.118f,.296f),Z,.088f*Face,.29f*D,White);
                return;
            }
            bool pv=spec.Id.StartsWith("schneider-a9n616",StringComparison.Ordinal);
            int poles=pv?4:Math.Max(1,(spec.Ports.Length+1)/2);
            float tint=molded||panel?.205f:White;
            Part(0,0,-.247f,1,.438f,.46f,.217f);
            if(!panel){
                Part(0,.251f,-.446f,1,.326f,.105f,.384f);
                Part(0,-.258f,-.446f,1,.319f,.105f,.384f);
                Part(0,-.478f,-.349f,.512f,.043f,.102f,.117f);
            }
            for(int j=0;j<poles;j++){
                float x=(j+.5f)/poles-.5f;
                if(!panel)Part(x,0,-.134f,.982f/poles,.925f,.509f,tint*.8f);
                Part(x,0,.144f,.979f/poles,.468f,.394f,tint);
                Part(x,-.028f,.357f,.618f/poles,.221f,.038f,.092f);
                Part(x,.117f,.351f,.446f/poles,.029f,.029f,on?.972f:.146f);
                Ink(on?"I":"O",x,.117f,.368f,.318f/poles,.024f,on?.121f:.962f);
                Tag(pv?"PV":panel?"DC":spec.Ports.Any(p=>p.StartsWith("AC"))?"AC":"DC",x,.171f,.364f,.727f/poles,.058f);
                for(int k=0;k<3;k++)Part(x,.218f+k*.006f,.341f,.831f/poles,.0025f,.009f,.513f);
                for(int s=-1;s<=1;s+=2){
                    Part(x,.253f*s,.123f,.91f/poles,.029f,.011f,.437f);
                    if(!panel && (!pv || s<0))
                    {
                        string legend=pv?(j<2?"IN":"OUT"):(s==1?"IN":"OUT");
                        string terminal=spec.Ports.ElementAtOrDefault(pv || s>0?j:j+poles)??"";
                        if(terminal.EndsWith('+')||terminal.EndsWith('-'))legend+=terminal[^1];
                        Tag(legend,x,.444f*s,open?.139f:.384f,.736f/poles,.034f,true);
                    }
                }
                if(pv)Part(x,.34f,.141f,.61f/poles,.041f,.065f,.348f);
                if(!open && !panel)
                    foreach(int s in new[]{-1,1}){
                        Part(x,s*.354f,.358f,.972f/poles,.224f,.038f,tint*.92f);
                        Part(x,s*.25f,.234f,.972f/poles,.022f,.218f,tint*.71f);
                        Part(x,s*.341f,.38f,.69f/poles,.027f,.013f,.322f);
                    }
                if(panel)Part(x,0,-.345f,.978f/poles,.856f,.275f,.127f);
            }
            var direction=new Vector3(0,on?.5547f:-.5547f,.83205f);
            var hinge=At(0,-.014f,.37f);
            float reach=Math.Min(.102f*D,.079f*H);
            scene.Box(hinge+direction*reach*.5f,X,Vector3.Cross(direction,X),direction,.616f*W,.059f*H,reach,new(.23f));
            var tab=hinge+direction*reach;
            scene.Box(tab,X,Y,Z,.947f*W,.072f*H,.078f*D,new(selected?.41f:.147f));
            for(int i=-1;i<=1;i++)scene.Box(tab+new Vector3(0,.018f*i*H,.04f*D),X,Y,Z,.811f*W,.006f*H,.009f*D,new(.465f));
        }

        void Feed()
        {
            if(spec.Style=="portable-box"){
                // Recess behind the front terminals leaves a clear path to one gland.
                Shell(0,-.056f,-.158f,.995f,.876f,.676f,.279f,.083f);
                Shell(0,.086f,.237f,.981f,.568f,.114f,.481f,.082f);
                Part(.195f,-.343f,.237f,.59f,.29f,.114f,.481f);
                Part(-.464f,-.343f,.237f,.053f,.29f,.114f,.481f);
                scene.EntryPlates(spec,center);
                foreach(int side in new[]{-1,1}){
                    Part(side*.176f,.432f,0,.049f,.125f,.203f,.189f);
                    for(int j=-1;j<=1;j++)Screw(side*.444f,-.056f+j*.355f,.301f,.018f*Face);
                }
                Part(0,.47f,0,.387f,.06f,.228f,.176f);
                Meter(-.274f,.137f,.355f,.332f,.209f,false);
                Part(-.284f,-.087f,.35f,.163f,.174f,.087f,.797f);
                Part(-.284f,on?-.069f:-.105f,.423f,.112f,.048f,.078f,.179f);
                if(!open)Part(-.27f,-.343f,.479f,.341f,.286f,.036f,.276f);
                return;
            }
            bool combiner=spec.Style=="combiner";
            scene.EntryPlates(spec,center);
            Shell(0,0,-.147f,.996f,.986f,.684f,.49f,.076f);
            Part(0,0,.195f,.929f,.907f,.019f,.227f);
            foreach(int side in new[]{-1,1})
            {
                Part(side*.479f,0,.311f,.019f,.978f,.265f,.343f);
                Part(side*.479f,0,.444f,.021f,.977f,.018f,.735f);
                foreach(int end in new[]{-1,1})Screw(side*.441f,end*.389f,.22f,.011f*Face);
            }
            if(open){
                if(combiner){
                    int inputs=spec.Ports.Length-2;
                    float pitch=.9f/inputs;
                    Part(0,.032f,.219f,.914f,.084f,.022f,.716f);
                    for(int j=-1;j<=1;j+=2)
                    {
                        Part(0,.032f+.044f*j,.232f,.91f,.009f,.019f,.882f);
                        Part(.109f*j,-.186f,.218f,.095f,.14f,.022f,.581f);
                        Tag(j<0?"OUT +":"OUT -",.11f*j,-.337f,.23f,.146f,.046f);
                    }
                    for(int i=0;i<inputs;i++){
                        float x=(i+.5f)*pitch-.45f;
                        float w=Math.Min(.106f,.90f*pitch);
                        Part(x,.047f,.261f,w,.193f,.091f,.835f);
                        Part(x,.045f,.307f,w*.731f,.12f,.014f,.147f);
                        Part(x,.072f,.321f,w*.648f,.029f,.024f,.692f);
                        Part(x,-.033f,.314f,w*.495f,.009f,.017f,.461f);
                        Tag(spec.Ports[i],x,.311f,.221f,pitch*.958f,.063f);
                        Screw(x,.127f,.311f,Math.Min(.012f*Face,w*W*.131f));
                    }
                    Tag("PV COMBINER",0,-.102f,.225f,.448f,.056f,true);
                }
                else{
                    Part(0,-.067f,.209f,.794f,.102f,.016f,.557f);
                    Tag(spec.Id.ToUpperInvariant(),0,.239f,.231f,.699f,.102f,true);
                    for(int i=0;i<spec.Ports.Length;i++)
                        Tag(spec.Ports[i],DevicePort(spec,i).X,.067f,.222f,.684f/spec.Ports.Length,.08f);
                }
            }
            else{
                Shell(0,0,.4695f,.994f,.982f,.029f,White,.075f);
                Tag(combiner?"PV COMBINER":spec.Id.ToUpperInvariant(),0,.098f,.497f,.744f,.146f,true);
                for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2)Screw(j*.41f,k*.409f,.492f,.019f*Face);
            }
        }

        void DeviceTerminal(int i,ReadOnlySpan<Vector3> positions)
        {
            Vector3 local=positions[i],tip=center+size*local;
            float x=local.X,y=local.Y,z=local.Z;
            string name=spec.Ports[i];
            if(name.StartsWith("BMS"))return;
            if(spec.Style=="portable-box" && name.StartsWith("OUTLET",StringComparison.Ordinal))
            {
                // Raised NEMA face, vertical slots, T slot, earth recess and hinged cap.
                Shell(x,y,.347f,.228f,.298f,.11f,.125f,.178f);
                Part(x,y+.142f,.431f,.18f,.043f,.073f,.178f);
                if(!open){Shell(x,y,.449f,.224f,.271f,.072f,.16f,.331f);return;}
                Pin(tip,Z,.118f*H,.079f*D,.833f,20);
                Part(x-.029f,y+.023f,z+.003f,.014f,.064f,.011f,.054f);
                Part(x+.029f,y+.023f,z+.003f,.014f,.064f,.011f,.054f);
                Part(x-.04f,y+.024f,z+.003f,.031f,.017f,.012f,.054f);
                Pin(At(x,y-.061f,z+.011f),Z,.018f*H,.013f*D,.056f);
                return;
            }
            bool pack=spec.Kind==DeviceKind.Battery,breaker=spec.Kind==DeviceKind.Breaker;
            bool post=pack && (spec.Style is "post" or "upright" || spec.Id.StartsWith("eg4-wall-",StringComparison.Ordinal));
            bool marine=breaker && spec.Style=="marine", micro=spec.Style=="micro";
            bool fixedStud=breaker && spec.Style=="panel";
            bool battery=pack || marine || fixedStud || (!micro && name.StartsWith("BAT",StringComparison.Ordinal));
            bool pv=name.StartsWith("PV",StringComparison.Ordinal);
            float r=Face*(breaker?.153f:pack?.081f:.022f);
            if(battery)r=Math.Min(Math.Max(r,.027f*Face),.015f);
            // Keep sockets separated on narrow cases, split rows and alternate port templates.
            for(int j=0;j<spec.Ports.Length;j++)
            {
                if(i==j)continue;
                Vector3 delta=size*(positions[j]-local);
                r=Math.Min(r,.371f*MathF.Sqrt(delta.X*delta.X+delta.Y*delta.Y));
            }
            if(post)r=Math.Min(r,D*.111f);
            if(!open)
            {
                if(micro || pack && spec.Style=="rack" || fixedStud || marine || post && !spec.Id.StartsWith("eg4-wall-",StringComparison.Ordinal))
                {
                    var axis=post?Y:Z;
                    float coverDepth=(post?H:D)*(marine?.436f:fixedStud?.1f:post?.083f:.102f);
                    Pin(tip,axis,r*1.177f,coverDepth,.116f,14);
                    Pin(tip+axis*.002f*Face,axis,r*.72f,.003f*Face,.221f);
                }
                return;
            }
            if(battery)
            {
                var axis=post?Y:Z;
                float depth=post?(y-.407f)*H:(z-(pack?spec.Style=="rack"?.379f:spec.Style=="stack"?.325f:.228f:
                    marine?.035f:fixedStud?-.215f:.164f))*D;
                if(!pack && !breaker){
                    // Battery lugs sit on taller insulated blocks in the cable bay.
                    float lugWidth=spec.Id=="inv-eg4-6000xp"?.089f:spec.Id=="inv-eg4-12000xp"?.075f:.082f;
                    Part(x,y,.222f,Math.Min(lugWidth,2.7f*r/W),.064f,.086f,.746f);
                    Part(x,y-.032f,.274f,Math.Min(lugWidth*.74f,1.55f*r/W),.013f,.028f,.399f);
                }
                float length=Math.Min(.81f*depth,r*.64f);
                Pin(tip-axis*length,axis,r*1.154f,depth-length,.116f,14);
                Pin(tip-axis*(length*.705f),axis,r,length*.31f,.505f,14);
                Pin(tip-axis*(length*.461f),axis,r*.86f,length*.264f,.818f,14);
                Pin(tip,axis,r*.556f,length*.48f,.675f,6);
                Pin(tip+axis*r*.012f,axis,r*.243f,r*.02f,.261f,6);
                return;
            }
            if(pv || micro)
            {
                float baseZ=micro?.119f:spec.Kind==DeviceKind.Feed?.193f:.171f;
                float height=(z-baseZ)*D;
                Pin(tip-Z*(height*.42f),Z,r*1.202f,height*.59f,.335f,6);
                Pin(tip,Z,r,height*.448f,.122f,12);
                Pin(tip+Z*(.001f*D),Z,r*.616f,.003f*D,.052f,12);
                Pin(tip+Z*(.002f*D),Z,r*.293f,.003f*D,.776f,10);
                return;
            }
            float baseFace=breaker?.116f:spec.Kind==DeviceKind.Feed?spec.Style=="portable-box"?.176f:.194f:.171f;
            bool bus=spec.Kind==DeviceKind.Inverter && spec.Id.StartsWith("inv-eg4-",StringComparison.Ordinal) && name is "N" or "PE";
            float span=bus?Math.Min(.145f*W,6*r):2.39f*r;
            float ht=(z-baseFace)*D;
            scene.Box(tip-Z*(ht*.584f),X,Y,Z,span,2.39f*r,ht*.894f,new(bus?.69f:.787f));
            Pin(tip-Z*(ht*.101f),Z,r,ht*.12f,.139f,12);
            Pin(tip,Z,r*.718f,ht*.109f,.676f,12);
            scene.Box(tip+Z*(ht*.01f),X,Y,Z,r*.963f,r*.188f,ht*.026f,new(.117f));
            scene.Box(tip+Z*(ht*.01f),X,Y,Z,r*.188f,r*.963f,ht*.026f,new(.117f));
            if(bus)for(int j=-1;j<=1;j+=2)Pin(tip+X*(j*span*.324f),Z,.481f*r,ht*.21f,.253f,10);
        }

        public void Draw()
        {
            switch(spec.Kind)
            {
                case DeviceKind.Battery:Battery();break;
                case DeviceKind.Breaker:Breaker();break;
                case DeviceKind.Feed:Feed();break;
                default:Inverter();cabinetScale=1;break;
            }
            int count=spec.Ports.Length;
            Span<Vector3> ports=count<=64?stackalloc Vector3[count]:new Vector3[count];
            for(int i=0;i<count;i++)ports[i]=DevicePort(spec,i);
            for(int i=0;i<count;i++)DeviceTerminal(i,ports);
        }
    }
}
