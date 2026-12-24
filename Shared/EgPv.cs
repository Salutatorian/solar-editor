namespace SolarEditor;

partial class Scene
{
    // Approximate service-face coordinates traced from the two individual kPV references.
    // These are keyed by logical role rather than by the order of the drawn lugs.
    static Vector3 EgPvPort(DeviceSpec s,int i)
    {
        bool big=s.Id=="inv-eg4-18kpv";
        string label=s.Ports[i];
        if(label=="BMS")return big?new(-.216f,-.132f,.289f):new(-.189f,-.196f,.289f);
        if(label.StartsWith("PV",StringComparison.Ordinal))
            return new((big?-.371f:-.289f)+i*(big?.0208f:.0189f),big?-.271f:-.296f,.243f);
        if(label.StartsWith("BAT",StringComparison.Ordinal))
        {
            float x=label switch {"BAT+"=>big?-.065f:.068f,"BAT2+"=>-.01f,"BAT-"=>big?.045f:.122f,_=>.1f};
            return new(x,big?-.231f:-.219f,.283f);
        }
        if(label=="PE")return big?new(.031f,-.291f,.218f):new(-.023f,-.293f,.218f);
        if(label=="N")return big?new(.329f,-.291f,.218f):new(.289f,-.307f,.236f);
        float group=label.StartsWith("GEN",StringComparison.Ordinal)?(big?.183f:.202f):
            label.StartsWith("LOAD",StringComparison.Ordinal)?(big?.287f:.297f):(big?.404f:.399f);
        float gap=big?.027f:.023f;
        return new(group+(label.EndsWith("2",StringComparison.Ordinal)?gap:-gap),big?-.231f:-.271f,.268f);
    }

    public static Vector3 EgPvTerminal(DeviceSpec spec,Vector3 center,int index)=>
        center+DeviceSize(spec)*EgPvPort(spec,index);

    public void DrawEgPv(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,int offMask)=>
        new DeviceMesh(this,spec,center,open,selected,on).EgPv(offMask);

    sealed partial class DeviceMesh
    {
        // Front fascia, gasketed access door, side catches and recessed display.
        // X/Y are fractions of width and height centered on the casing.
        public void EgPv(int offMask)
        {
            bool large=spec.Id=="inv-eg4-18kpv";
            float split=large?.003f:-.095f;
            float lidHeight=.486f+split;
            float lidY=split-lidHeight*.5f;
            float upperY=.5f*(.494f+split);
            Shell(0,0,-.172f,.944f,.987f,.649f,.081f,.025f);
            Part(0,0,-.49f,.894f,.89f,.02f,.096f);
            for(int k=-6;k<=6;k++)
                Part(.062f*k,upperY,-.483f,.035f,.462f,.028f,.189f);
            Shell(0,upperY,.245f,.95f,.49f-split,.414f,.119f,.031f);
            Shell(0,upperY,.448f,.956f,.488f-split,.049f,selected?.987f:.905f,.028f);
            // Four cover screws, disconnect rotary knob and side handles.
            foreach(int j in new[]{-1,1})
            {
                Screw(j*.235f,.479f,.48f,.009f*W);
                Screw(j*.459f,upperY,.48f,.009f*W);
                float hand=split+.194f;
                Part(j*.491f,hand,-.217f,.015f,.137f,.029f,.156f);
                foreach(int k in new[]{-1,1})Part(j*.478f,hand+k*.066f,-.217f,.034f,.011f,.037f,.154f);
                Part(j*.467f,lidY,.311f,.021f,lidHeight-.003f,.282f,.098f);
                Part(j*.454f,lidY,.441f,.006f,lidHeight-.022f,.026f,.26f);
            }
            PvRotary(split+.065f,(offMask&4)!=0);
            Part(-.481f,split-.136f,-.206f,.037f,.064f,.105f,.126f);
            for(int j=0;j<11;j++)
            {
                float y=split+.026f+j*.012f;
                foreach(int side in new[]{-1,1})
                    Part(side*.473f,y,-.306f,.005f,.005f,.209f,.051f);
            }
            Part(0,split,-.011f,.94f,.015f,.889f,.17f);
            Part(0,split,.43f,.922f,.017f,.036f,.622f);
            for(int i=-1;i<=1;i++)Screw(.395f*i,split,.45f,.006f*W);
            float logoY=large?.379f:.35f;
            Pin(At(0,logoY,.479f),Z,.102f*W,.008f*D,.587f,40);
            Pin(At(0,logoY,.483f),Z,.098f*W,.006f*D,.067f,40);
            FaceMark(logoY);
            float displayY=large?.16f:.083f;
            float h=large?.067f:.075f;
            Shell(0,displayY-.017f,.477f,.306f,2.23f*h,.018f,.072f,.046f);
            ColorPart(-.012f,displayY,.487f,.18f,h,.004f,on?new(.207f,.228f,.254f):new(.055f));
            for(int i=0;i<3;i++)
            {
                float y=displayY+h*(.37f-.36f*i);
                Pin(At(.091f,y,.49f),Z,.0028f*W,.006f*D,i==0?Led:.263f);
                Ink(i==0?"NORMAL":i==1?"WARNING":"FAULT",.119f,y,.489f,.043f,.006f,.89f);
            }
            for(int i=0;i<4;i++)
            {
                float x=-.012f+(i-1.5f)*.046f,y=large?.1064f:.023f;
                Pin(At(x,y,.491f),Z,.013f*W,.007f*D,.818f,16);
                Pin(At(x,y,.494f),Z,.011f*W,.004f*D,.076f,16);
                Ink(i==0?"RETURN":i==1?"UP":i==2?"DOWN":"ENTER",x,y-.25f*h,.49f,.039f,.005f,.918f);
                // Left, up, down and return arrows on the physical keys.
                var way=i switch{0=>-X,1=>Y,2=>-Y,_=>X};
                var across=Vector3.Cross(Z,way);
                var p=At(x,y,.495f);
                scene.Box(p,way,across,Z,W*.012f,W*.0016f,D*.002f,new(.948f));
                foreach(int side in new[]{-1,1}){
                    var axis=Vector3.Normalize(way+across*side);
                    scene.Box(p+W*(.003f*way-.0025f*across*side),axis,Vector3.Cross(Z,axis),Z,W*.007f,W*.0016f,D*.002f,new(.948f));
                }
            }
            // Backplate stops behind the through-hole panel. Keep the front
            // service space free from Z=.365 up to the door at Z=.455.
            Part(0,lidY,.153f,.936f,lidHeight-.003f,.064f,.103f);
            Part(0,-.49f,.064f,.928f,.018f,.242f,.09f);
            scene.EntryPlates(spec,center);
            int fasteners=large?3:2;
            for(int i=0;i<fasteners;i++)
            {
                float y=lidY+(.5f-i/(fasteners-1f))*lidHeight*.67f;
                Part(.484f,y,.389f,.03f,.033f,.085f,.085f);
                Part(.479f,y,.439f,.029f,.023f,.029f,.192f);
                Part(-.462f,y,.404f,.043f,.056f,.064f,.437f);
                Pin(At(-.479f,y+.029f,.443f),Y,W*.0085f,H*.058f,.597f);
                Screw(-.451f,y+.014f,.44f,W*.006f);
                Screw(-.451f,y-.014f,.44f,W*.006f);
            }
            if(!open){
                Shell(0,lidY,.474f,.95f,lidHeight-.009f,.038f,.098f,.039f);
                ModelBadge(lidY,large);
                if(large)Ink("LUXPOWER",-.343f,-.442f,.495f,.182f,.015f,.401f);
                return;
            }
            var left=Vector3.Normalize(new Vector3(-.934f,0,.357f));
            var facing=Vector3.Cross(Y,left);
            var pivot=At(-.479f,lidY,.452f);
            void Door(float x,float y,float depth,float w,float h,float d,float gray)=>
                scene.Box(pivot+left*(W*x)+Y*(H*y)+facing*(D*depth),left,Y,facing,w*W,h*H,d*D,new(gray));
            Door(.469f,0,-.012f,.938f,lidHeight-.012f,.029f,.099f);
            foreach(int j in new[]{-1,1}){
                Door(.469f+.445f*j,0,.014f,.025f,lidHeight-.037f,.032f,.054f);
                Door(.469f,j*(lidHeight/2-.022f),.014f,.91f,.011f,.032f,.053f);
                Door(.47f+.466f*j,0,.019f,.007f,lidHeight-.01f,.035f,.183f);
            }
            for(int i=0;i<fasteners;i++){
                float y=(.5f-i/(fasteners-1f))*lidHeight*.67f;
                Door(.033f,y,.022f,.066f,.054f,.019f,.5f);
                Door(.925f,y,.024f,.021f,.028f,.058f,.252f);
            }
            EgComponents(large,offMask);
        }

        void PvRotary(float y,bool off)
        {
            // On the left side of the enclosure, independent of the service door.
            // Both the grip and its red index turn through one quarter revolution.
            var axle=At(-.484f,y,.17f);
            Pin(axle,-X,W*.043f,W*.013f,.103f,28);
            Pin(axle-X*(W*.001f),-X,W*.036f,W*.002f,.33f,24);
            Pin(axle-X*(W*.003f),-X,W*.0335f,W*.003f,.098f,24);
            var along=off?Z:Y;
            var across=Vector3.Cross(-X,along);
            var grip=axle-X*(W*.009f);
            scene.Box(grip,-X,along,across,W*.011f,W*.074f,W*.022f,new(.196f));
            scene.Box(grip-X*(W*.002f),-X,along,across,W*.009f,W*.065f,W*.016f,new(.066f));
            scene.Box(grip+along*(W*.029f),-X,along,across,W*.013f,W*.013f,W*.023f,new(.959f,.108f,.039f),11);
            scene.Box(grip-X*(W*.0066f),-X,along,across,W*.001f,W*.031f,W*.0028f,new(.87f));
            for(int j=0;j<2;j++){
                var direction=j==0?Y:Z;
                var tangent=Vector3.Cross(-X,direction);
                scene.Box(axle+direction*(W*.039f)-X*(W*.0008f),-X,direction,tangent,
                    W*.002f,W*.005f,W*.003f,new(.91f));
            }
        }

        // Stencil on the recessed medallion. The lowered 4 is slightly smaller.
        void FaceMark(float y)
        {
            Vector3 Q(float a,float b)=>At(a,y+b*W/H,.486f);
            void Bar(float a,float b,float w,float h)
            {
                scene.Quad(Q(a,b),Q(a+w,b),Q(a+w,b+h),Q(a,b+h),Z,new(.625f));
            }
            Bar(-.08f,-.026f,.013f,.059f);
            for(int j=0;j<3;j++)Bar(-.08f,-.026f+.023f*j,j==1?.035f:.043f,.013f);
            Bar(-.025f,-.026f,.013f,.059f);
            Bar(-.025f,.02f,.046f,.013f);
            Bar(-.025f,-.026f,.046f,.013f);
            Bar(.008f,-.026f,.013f,.032f);
            Bar(.001f,-.007f,.02f,.013f);
            Bar(.032f,-.021f,.013f,.04f);
            Bar(.032f,-.021f,.048f,.013f);
            Bar(.061f,-.037f,.013f,.056f);
        }

        void ModelBadge(float y,bool big)
        {
            // Broad geometric 12K/18K stencil with smaller baseline PV.
            float size=W*(big?.144f:.155f);
            var p=At(-.076f,y+.013f,.496f);
            var shade=new Vector3(.335f);
            Vector3 Q(float x,float v)=>p+size*(X*x+Y*v);
            void Bar(float a,float b,float c,float d,float w)
            {
                var start=Q(a,b);var end=Q(c,d);
                var edge=Vector3.Cross(Z,Vector3.Normalize(end-start))*w*size*.5f;
                scene.Quad(start-edge,end-edge,end+edge,start+edge,Z,shade);
            }
            Bar(-1.01f,.5f,-1.01f,-.5f,.221f);
            Bar(-1.25f,.253f,-1.04f,.431f,.172f);
            if(big)
            {
                for(int row=-1;row<=1;row+=2)
                {
                    Vector3 Arc(int n,float r)
                    {
                        var (s,c)=MathF.SinCos(n*MathF.PI/12);
                        return Q(-.332f+c*r,.236f*row+.791f*s*r);
                    }
                    for(int k=0;k<24;k++)
                        scene.Quad(Arc(k,.344f),Arc(k+1,.344f),Arc(k+1,.131f),Arc(k,.131f),Z,shade);
                }
            }
            else
            {
                for(int j=-1;j<=1;j++)Bar(-.701f,.396f*j,.013f,.396f*j,.208f);
                Bar(-.093f,.416f,-.093f,0,.212f);
                Bar(-.595f,0,-.595f,-.416f,.212f);
            }
            Bar(.334f,.5f,.334f,-.5f,.23f);
            Bar(.37f,-.105f,.862f,.458f,.209f);
            Bar(.512f,.077f,.872f,-.451f,.223f);
            Bar(1.066f,-.233f,1.066f,-.724f,.117f);
            Bar(1.066f,-.286f,1.343f,-.286f,.106f);
            Bar(1.066f,-.468f,1.343f,-.468f,.101f);
            Bar(1.318f,-.258f,1.318f,-.483f,.111f);
            Bar(1.46f,-.257f,1.619f,-.706f,.109f);
            Bar(1.78f,-.257f,1.619f,-.706f,.109f);
        }

        void EgComponents(bool big,int offMask)
        {
            // The 18kPV has a second paired set of battery lugs and a large
            // black LOAD disconnect. The 12kPV uses linked blue DIN handles.
            float rx=big?-.271f:-.244f,ry=big?-.116f:-.192f;
            float boardW=big?.227f:.205f,h=big?.108f:.096f;
            Part(rx,ry,.192f,boardW+.031f,h+.041f,.017f,.064f);
            ColorPart(rx,ry,.206f,boardW,h,.016f,new(.042f,.372f,.233f));
            foreach(int a in new[]{-1,1})foreach(int b in new[]{-1,1})
                Screw(rx+a*(boardW*.5f-.01f),ry+b*(h*.5f-.009f),.223f,.0054f*W);
            for(int k=0;k<8;k++)
            {
                float x=rx-.08f+k*.008f;
                ColorPart(x,ry+.026f,.226f,.005f,.012f,.022f,new(.953f,.644f,.157f));
                ColorPart(x,ry-.037f,.223f,.006f,.01f,.019f,new(.209f,.611f,.362f));
            }
            Part(rx-.052f,ry-.007f,.221f,.045f,.029f,.018f,.071f);
            for(int i=0;i<6;i++)foreach(int j in new[]{-1,1})
                Part(rx-.067f+i*.006f,ry-.007f+j*.017f,.227f,.002f,.006f,.009f,.71f);
            for(int i=0;i<7;i++)
                ColorPart(rx-.064f+.021f*i,ry-h*.5f-.004f,.221f,.019f,.013f,.026f,new(.223f,.527f,.294f));
            foreach(int j in new[]{-1,1}){
                float x=rx+.025f+(j+1)*.016f;
                Part(x,ry+.021f,.246f,.031f,.021f,.065f,.487f);
                Part(x,ry+.021f,.281f,.025f,.014f,.007f,.043f);
            }
            // Paired communication jacks, status LED and signal terminal strip.
            float jackX=(big?-.216f:-.189f)-.04f,jackY=big?-.132f:-.196f;
            Part(jackX,jackY,.249f,.037f,.026f,.081f,.515f);
            Part(jackX,jackY,.288f,.031f,.021f,.004f,.061f);
            for(int j=0;j<6;j++)ColorPart(jackX-.011f+j*.0044f,jackY-.006f,.292f,.002f,.005f,.003f,new(.865f,.684f,.307f));
            ColorPart(rx-.003f,ry+.019f,.239f,.008f,.013f,.022f,new(.79f,.067f,.087f));
            for(int j=0;j<4;j++)
            {
                Pin(At(rx-.084f+j*.009f,ry-.012f,.231f),Z,.0036f*W,.017f*D,.667f,8);
                ColorPart(rx+.018f+j*.012f,ry+.038f,.229f,.008f,.006f,.016f,new(.582f,.585f,.356f));
            }
            Part(rx,ry-h*.5f-.016f,.214f,.137f,.01f,.04f,.484f);
            for(int k=0;k<8;k++)Part(rx-.054f+k*.015f,ry-h*.5f-.016f,.235f,.009f,.006f,.004f,.121f);
            // Internal signal leads from the left-hand cable harness.
            for(int j=0;j<3;j++){
                float t=j*.008f;
                var path=new[]{At(-.445f,ry+.032f-t,.213f),At(-.408f,ry+.032f-t,.228f),
                    At(rx-.11f,ry+.02f-t,.245f),At(rx-.087f,ry+.017f-t,.244f)};
                scene.WireTube(path,W*.0036f,8,j==0?new(.717f,.041f,.028f):new(.123f));
            }
            ColorPart(rx-.082f,ry+.011f,.238f,.017f,.019f,.033f,new(.75f,.099f,.052f));
            float breakerY=big?-.103f:-.187f;
            BlackBreaker(big?-.044f:-.023f,breakerY,big?4:3,(offMask&1)!=0,"BAT");
            if(big)
            {
                BlackBreaker(.218f,-.103f,4,(offMask&2)!=0,"LOAD");
                Part(.392f,-.084f,.221f,.115f,.102f,.071f,.054f);
                for(int i=0;i<2;i++)
                {
                    Part(.392f,-.058f-i*.049f,.265f,.091f,.044f,.034f,.183f);
                    for(int k=-1;k<=1;k++)Part(.392f+k*.018f,-.061f-i*.049f,.283f,.004f,.025f,.004f,.254f);
                }
            }
            else
            {
                // The 12kPV reference has two blue two-pole breakers. The
                // adjacent GRID pair is a terminal block without a toggle.
                BluePair(.202f,(offMask&16)!=0); // GEN
                BluePair(.297f,(offMask&2)!=0);  // LOAD
                for(int j=0;j<4;j++)
                {
                    var p=At(-.36f+j*.131f,-.391f,.19f);
                    float radius=j<2?.032f:.052f;
                    Pin(p,Z,W*radius,D*.008f,.248f,24);
                    Pin(p+Z*(D*.002f),Z,W*(radius-.003f),D*.004f,.076f,24);
                }
            }
            for(int i=0;i<spec.Ports.Length;i++)EgLug(i,big);
            Ink("PV INPUT",big?-.298f:-.223f,big?-.298f:-.314f,.217f,.131f,.009f,.932f);
        }

        void BluePair(float x,bool off)
        {
            float v=off?-.248f:-.232f;
            for(int pole=-1;pole<=1;pole+=2)
            {
                float u=x+pole*.023f;
                Part(u,-.233f,.222f,.045f,.072f,.065f,.939f);
                ColorPart(u,-.213f,.257f,.043f,.0025f,.007f,new(.051f,.502f,.716f));
                Part(u,-.240f,.263f,.029f,.033f,.017f,.146f);
                ColorPart(u,v,.29f,.026f,.021f,.05f,new(.114f,.502f,.888f));
                Ink(off?"O":"I",u,-.204f,.258f,.013f,.007f);
            }
            ColorPart(x,v,.316f,.087f,.01f,.014f,new(.053f,.34f,.744f));
        }

        void BlackBreaker(float x,float y,int poles,bool off,string name)
        {
            float pitch=.035f,w=poles*pitch;
            Part(x,y,.207f,w+.021f,.107f,.042f,.065f);
            for(int i=0;i<poles;i++)
            {
                float u=x+(i-(poles-1)*.5f)*pitch;
                Part(u,y,.229f,pitch*.964f,.078f,.029f,.106f);
                Part(u,y,.244f,pitch*.685f,.04f,.003f,.037f);
                Part(u,y+(off?-.008f:.008f),.248f,.014f,.021f,.01f,.195f);
                foreach(int j in new[]{-1,1})Screw(u,y+j*.032f,.247f,.0054f*W);
            }
            Part(x,y+(off?-.009f:.009f),.257f,w-.009f,.009f,.009f,.246f);
            Ink(name+" BREAKER",x,y-.046f,.231f,w,.008f,.911f);
        }

        void EgLug(int i,bool big)
        {
            string name=spec.Ports[i];
            var local=EgPvPort(spec,i);
            float x=local.X,y=local.Y,z=local.Z;
            var tip=At(x,y,z);
            if(name=="BMS")
            {
                Part(x,y,.249f,.039f,.026f,.081f,.515f);
                Part(x,y,.288f,.033f,.021f,.004f,.061f);
                Pin(tip,Z,W*.003f,D*.003f,.068f);
                for(int j=0;j<6;j++)ColorPart(x-.011f+j*.0044f,y-.006f,.292f,.002f,.005f,.003f,new(.865f,.684f,.307f));
                Ink("BMS",x,y-.018f,.228f,.037f,.007f,.955f);
                return;
            }
            bool bus=name is "PE" or "N";
            bool bat=name.StartsWith("BAT",StringComparison.Ordinal);
            bool pv=name.StartsWith("PV",StringComparison.Ordinal);
            float w=pv?(big?.02f:.0184f):bus?.143f:bat?.052f:big?.051f:.043f;
            float h=pv?.026f:bus?.015f:big?.062f:bat?.055f:.021f;
            float baseZ=pv?.196f:.182f;
            float dz=z-baseZ;
            Part(x,y-(bat||big&&!pv&&!bus?.017f:0),baseZ+.387f*dz,w,h,.8f*dz,
                pv||bus?.592f:bat||big||x>.353f?.156f:.839f);
            float r=W*(pv?.0066f:bus?.0092f:bat?.017f:big?.014f:.012f);
            Pin(tip-Z*(dz*D*.101f),Z,r,.133f*dz*D,.049f,12);
            Pin(tip,Z,r*.757f,dz*D*.133f,.753f,bat?6:12);
            Pin(tip+Z*(D*.001f),Z,r*.335f,D*.002f,.226f,6);
            if(pv)return;
            if(bus)
            {
                for(int s=-3;s<=3;s++)if(s!=0)Screw(x+s*.02f,y,z-.001f,.0061f*W);
                Ink(name,x,y-.018f,z,.056f,.009f,.873f);
                return;
            }
            if(bat){
                Ink(name.EndsWith('+')?"BAT+":"BAT-",x,y+.023f,.254f,.047f,.0088f,.953f);
                Part(x,y-.034f,z-.016f,.033f,.018f,.017f,.057f);
                Pin(At(x,y-.034f,z-.005f),Z,.0069f*W,.003f,.201f,8);
                return;
            }
            if(big){
                Part(x,y-.034f,z-.019f,.03f,.018f,.012f,.06f);
                Pin(At(x,y-.034f,z-.008f),Z,.0069f*W,.004f,.274f,8);
            }
            string[] pieces=name.Split(' ');
            bool first=name.EndsWith('1');
            float top=big?-.190f:-.169f;
            Ink(pieces[^1],x,top-.013f,.208f,.031f,.008f,.91f);
            if(first)Ink(pieces[0],x+(big?.027f:.023f),top,.206f,.064f,.012f,.926f);
        }
    }
}
