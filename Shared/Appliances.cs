namespace SolarEditor;

// Board loads use reference AC demand scenarios. Keep the number used by the meter
// next to its source and operating state, independent of the UI label.
static class Appliances
{
    static readonly (DeviceSpec Spec,float Watts)[] Models=[
        (new("airking-9212",DeviceKind.Feed,"Air King","9212 · 12 in floor fan",
            393.7f,419.1f,215.9f,"appliance",["PLUG"],"120 V · 85 W on high · 3 speeds",
            "https://www.airkinglimited.com/wp-content/uploads/2020/09/9212Spec1.pdf",
            "High speed selected. The other published speeds draw 76 W and 64 W.",
            Photo:"https://www.airkinglimited.com/wp-content/uploads/2020/09/9212_Enviro1000.jpg"),85),
        (new("panasonic-sn67ks",DeviceKind.Feed,"Panasonic","NN-SN67KS · countertop microwave",
            525,310,401,"appliance",["PLUG"],"120 V · 1,480 W input · 1,200 W cooking",
            "https://help.na.panasonic.com/answers/features-and-specifications-microwave-oven-nn-sn67ks/",
            "Full-power cooking. The manual shows the control panel on page 9.",
            Photo:"https://help.na.panasonic.com/wp-content/uploads/2023/02/NNSN65_SN66_SN67_F0003CA10AP_ENG.pdf#page=10"),1480),
        (new("mac-mini-m4",DeviceKind.Feed,"Apple","Mac mini · M4 desktop computer",
            127,50,127,"appliance",["PLUG"],"100–240 V · 65 W measured maximum",
            "https://support.apple.com/en-us/103253",
            "2024 M4 with 16 GB memory and 256 GB storage. Apple measured 4 W idle and 65 W under load. Display excluded.",
            Photo:"https://support.apple.com/en-us/121555"),65),
        (new("lectron-l1-j1772",DeviceKind.Feed,"Lectron","Level 1 Wi-Fi EV charger · J1772",
            220,360,100,"appliance",["PLUG"],"120 V · 12 A · 1,440 W charging scenario",
            "https://ev-lectron.com/products/lectron-portable-level-1-j1772-ev-charger-wifi-with-app-control-120v-12-amp-nema-5-15-16-ft-cord",
            "On represents a connected vehicle drawing 12 A at unity power factor. Control box, charging handle and folded lead are illustrative.",
            Estimated:true,Photo:"https://ev-lectron.com/cdn/shop/files/2_816228b6-2083-4e35-be71-038185020863_700x700.png?v=1796188446"),1440),
        (new("ev-240",DeviceKind.Feed,"Lectron","Explorer · Level 2 mobile EV charger · J1772",
            220,360,100,"appliance",["PLUG"],"NEMA 14-50P · 240 V · 24 A · 5,760 W",
            "https://ev-lectron.com/products/lectron-portable-level-1-2-j1772-ev-charger-adjustable-current-120v-240v-nema-5-15-14-51?variant=43113189605422",
            "Adjustable 12–24 A version. This preset uses the 240 V plug and a vehicle drawing 24 A at unity power factor. Display size is illustrative.",
            Estimated:true,Photo:"https://cdn.shopify.com/s/files/1/2948/6296/files/MainImage_b8ee25b4-bcb9-4834-be7a-6f18ba773fd0.jpg?v=1790719628"),5760),
        (new("rv-120",DeviceKind.Feed,"Simulation","TT-30 shore cord · test load",
            116,116,142,"appliance",["PLUG"],"NEMA TT-30P · 120 V · 10 A · 1,200 W",
            "https://leviton.com/products/7313-s00",
            "A simulated demand at the end of a shore cord. References document the connector family only.",
            Estimated:true,Photo:"https://leviton.com/products/830-e"),1200),
        (new("hamilton-41065",DeviceKind.Feed,"Hamilton Beach","41065 · 1 L electric kettle",
            228.6f,210.82f,180.34f,"appliance",["PLUG"],"1,500 W · gray and stainless steel",
            "https://hamiltonbeach.com/1-liter-electric-kettle-gray-and-stainless-41065",
            "Continuous heating while on. No water temperature or automatic shutoff simulation.",
            Photo:"https://hamiltonbeach.com/media/pdphero/41065-hero.jpg"),1500),
        (WindowAir.Spec,WindowAir.Watts),
        (SplitAir.Spec,SplitAir.Watts),
        (Workshop.Heater,Workshop.HeaterWatts),
        (Workshop.Tool,Workshop.ToolWatts),
        (new("startech-pac101146",DeviceKind.Feed,"StarTech.com","PAC101146 · 6 ft extension cord",
            45,45,88,"extension",["PLUG","OUTLET 1"],"NEMA 5-15P to 5-15R · 14 AWG · 125 V · 15 A max",
            "https://media.startech.com/cms/pdfs/pac101146_datasheet.pdf",
            "One female socket and one plug. Size estimates the molded end and cord bend. No independent load.",
            Estimated:true,Photo:"https://www.startech.com/en-us/products/pac101146"),0)
    ];
    public static IEnumerable<DeviceSpec> All=>Models.Select(m=>m.Spec);
    public static float Demand(BoardPart d)=>d.Model=="vornado-vh2" && (d.OffMask&1)!=0?750:Watts(d.Model);
    public static float Watts(string id)
    {
        foreach(var m in Models)if(m.Spec.Id==id)return m.Watts;
        return 0;
    }
}

partial class Scene
{
    // Millimetres from the centre of each displayed envelope. The labelled plug
    // is picked at its appliance lead, with the movable plug drawn by BoardCables.
    static Vector3 CordEnd(string id,int index)=>id switch {
        WindowAir.Id=>WindowAir.End,
        SplitAir.Id=>SplitAir.End,
        "vornado-vh2"=>Workshop.HeaterEnd,
        "makita-bo4556"=>Workshop.ToolEnd,
        "airking-9212"=>new(134,-199,104),
        "panasonic-sn67ks"=>new(190,-146,200),
        "mac-mini-m4"=>new(43,-19,61),
        "lectron-l1-j1772" or "ev-240"=>new(-52,166,40),
        "rv-120"=>new(0,-46,62),
        "hamilton-41065"=>new(-16,-97,82),
        "startech-pac101146"=>index==0?new(14,-16,19):new(0,4,44),
        _=>throw new ArgumentException("Unknown appliance",nameof(id))
    };
    public static Vector3 ApplianceTerminal(DeviceSpec spec,Vector3 center,int index)=>
        center+CordEnd(spec.Id,index)*.001f;

    public void DrawAppliance(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,bool includeBlades=true,
        int mask=0,AirControl? climate=null)
    {
        int first=Vertices.Count;
        new DeviceMesh(this,spec,center,open,selected,on,mask).Appliance(climate);
        for(int i=first;i<Vertices.Count;i++){
            var a=Vertices[i];
            Vertices[i]=a with {Point=center+.001f*a.Point,Kind=11};
        }
        if(includeBlades && spec.Id=="airking-9212")FanBlades(center,0);
        if(includeBlades && spec.Id==SplitAir.Id)CondenserRotor(center,0);
    }

    // The rotor is the only animated fan part. One curved sheet is shared
    // across all three blades. Its vertices and normals rotate rigidly together.
    static class FanProfile
    {
        public const int Rows=13,Cols=7;
        public static readonly (Vector3 Point,Vector3 Normal)[] Blade=Build();
        static (Vector3,Vector3)[] Build()
        {
            static Vector3 Point(int row,int col)
            {
                float t=row/(Rows-1f),side=2*col/(Cols-1f)-1;
                var (s,c)=MathF.SinCos(.62f*t+side*(.48f-.17f*t));
                float radius=32+116*t-10*side*side*t*t;
                return .001f*new Vector3(c*radius,s*radius,14*side+12);
            }
            var blade=new (Vector3,Vector3)[Rows*Cols];
            for(int row=0;row<Rows;row++)
            for(int col=0;col<Cols;col++)
            {
                var radial=Point(row+1,col)-Point(row-1,col);
                var across=Point(row,col+1)-Point(row,col-1);
                blade[row*Cols+col]=(Point(row,col),Vector3.Normalize(Vector3.Cross(radial,across)));
            }
            return blade;
        }
    }

    // The split system's fan-only mode drives the indoor blower. Leave the
    // outdoor rotor in the grille even when another appliance is animating.
    public void DrawFanBlades(BoardPart part,float angle)
    {
        if(part.Model==SplitAir.Id)CondenserRotor(part.Center,
            part.On && AirControl.For(part).Delta()>0?angle:0);
        else FanBlades(part.Center,angle);
    }
    void CondenserRotor(Vector3 center,float angle)=>
        FanBlades(center+new Vector3(-.123f,-.217f,.074f),angle,1.4f,new(.28f,.31f,.34f));
    void FanBlades(Vector3 center,float angle,float scale=1,Vector3? paint=null)
    {
        const int rows=FanProfile.Rows,cols=FanProfile.Cols;
        var hub=center+Vector3.UnitY*.03f;
        Vertices.EnsureCapacity(Vertices.Count+3*rows*cols);
        Indices.EnsureCapacity(Indices.Count+18*(rows-1)*(cols-1));
        for(int blade=0;blade<3;blade++)
        {
            int start=Vertices.Count;
            var rotation=Matrix4x4.CreateRotationZ(angle+blade*MathF.Tau/3);
            foreach(var (point,normal) in FanProfile.Blade)
                Vertices.Add(new(hub+Vector3.Transform(point*scale,rotation),Vector3.TransformNormal(normal,rotation),
                    paint??new(.56f,.58f,.6f),default,11));
            for(int row=0;row<rows-1;row++)
            for(int col=0;col<cols-1;col++)
            {
                int a=start+row*cols+col,b=a+cols;
                Indices.Add(a);Indices.Add(b);Indices.Add(b+1);
                Indices.Add(a);Indices.Add(b+1);Indices.Add(a+1);
            }
        }
    }

    sealed partial class DeviceMesh
    {
        static readonly Vector3 Rubber=new(.075f,.08f,.093f),Graphite=new(.145f,.153f,.166f),
            Aluminum=new(.79f,.805f,.82f),Steel=new(.56f,.58f,.6f),Ivory=new(.95f,.948f,.926f),
            Aqua=new(.09f,.83f,.87f);

        void Slab(float x,float y,float z,float w,float h,float d,Vector3 paint)=>
            scene.Box(new(x,y,z),X,Y,Z,w,h,d,paint,11);
        void Disc(Vector3 tip,float r,float length,Vector3 paint,int sides=24)=>
            scene.Beam(tip-Z*length,tip,r,paint,sides);
        void Cable(float r,Vector3 paint,params Vector3[] path)=>scene.WireTube(path,r,12,paint);
        void Loop(Vector3 center,float radius,float wire,Vector3 paint)
        {
            var path=new Vector3[49];
            for(int i=0;i<48;i++){
                var (s,c)=MathF.SinCos(MathF.Tau*i/48);
                path[i]=center+radius*(c*X+s*Y);
            }
            path[48]=path[0];
            scene.WireTube(path,wire,6,paint);
        }

        public void Appliance(AirControl? climate)
        {
            switch(spec.Id){
                case WindowAir.Id:WindowUnit(climate??new());break;
                case SplitAir.Id:SplitSystem(climate??new());break;
                case "vornado-vh2":SpaceHeater();break;
                case "makita-bo4556":PowerTool();break;
                case "airking-9212":FloorFan();break;
                case "panasonic-sn67ks":Microwave();break;
                case "mac-mini-m4":DesktopComputer();break;
                case "lectron-l1-j1772":case "ev-240":Charger();break;
                case "rv-120":
                    // Old projects can retain a shore-power cord and its simulated load.
                    // Only the molded end and the cord are visible.
                    Loop(new(0,0,11),47,8,Rubber);
                    Cable(8,Rubber,new(47,0,11),new(48,-22,12),new(34,-44,14),new(16,-47,14),new(0,-46,28),CordEnd("rv-120",0));
                    Disc(new(0,0,65),28,45,Graphite,36);
                    Disc(new(0,0,68),25,3,Rubber,36);
                    Disc(new(0,0,69),5,1,on?new(.31f,.81f,.33f):Graphite,16);
                    break;
                case "hamilton-41065":WaterKettle();break;
                case "startech-pac101146":Extension();break;
            }
            var end=CordEnd(spec.Id,0);
            float r=spec.Id switch {"mac-mini-m4"=>3,"ev-240"=>10.5f,"rv-120"=>9,_=>5};
            Disc(end,r,15,Rubber,14);
            for(int i=1;i<=3;i++)Disc(end-Z*(i*3),r+.8f,1.4f,Graphite,14);
        }

        void FloorFan()
        {
            var hub=Y*30;
            Disc(hub+Z*31,38,113,Graphite);
            Disc(hub-Z*80,36,23,Rubber);
            for(int side=-1;side<=1;side+=2){
                var axis=Z*side;
                Loop(hub+axis*25,168,4,Graphite);
                for(int ring=0;ring<5;ring++)Loop(hub+axis*(69-6*ring),48+27*ring,1.25f,Graphite);
                for(int i=0;i<54;i++){
                    var (s,c)=MathF.SinCos(i*MathF.Tau/54);
                    var radial=X*c+Y*s;
                    var p=hub+radial*30+axis*73;var q=hub+radial*155+axis*45;
                    scene.Beam(p,q,1.1f,Graphite,5);
                    scene.Beam(q,hub+radial*168+axis*25,1.12f,Graphite,5);
                }
                scene.Beam(hub+X*(165*side),hub+X*(196*side),11,Rubber);
                Cable(8,Graphite,new(185*side,30,0),new(185*side,-177,0),
                    new(182*side,-190,0),new(170*side,-200,0),new(145*side,-200,0));
                Cable(7,Graphite,new(144*side,-198,-98),new(170*side,-198,-83),
                    new(170*side,-198,82),new(144*side,-198,95));
                Disc(new(182*side,30,15),9,12,Steel);
            }
            foreach(int z in new[]{-98,95})scene.Beam(new(-144,-198,z),new(144,-198,z),7,Graphite);
            scene.Beam(new(-145,-200,0),new(145,-200,0),8,Graphite);
            Disc(hub+Z*76,34,7,Steel);
            Disc(hub+Z*78,32,4,Graphite);
            Legend("AIR",hub+new Vector3(0,6,79),9,.98f);
            Legend("KING",hub+new Vector3(0,-6,79),9,.98f);
            Cable(3.6f,Rubber,new(26,8,-98),new(101,-104,-94),new(134,-183,-90),new(134,-199,-67),new(134,-199,92));
        }

        void Microwave()
        {
            Slab(0,6,-14,523,297,371,Steel);
            Slab(0,6,175,524,298,14,Rubber);
            for(int j=0;j<22;j++)Slab(-186+13*j,154.6f,-137,6,0.6f,55,Rubber);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Slab(i*228,-147,j*153,32,16,34,Graphite);
            Slab(-51,6,189,420,296,18,Aluminum);
            Slab(-51,6,199,403,242,2,Rubber);
            // Gradient under the perforated screen. The lamp illuminates the
            // turntable only in the active state. Keep all layers opaque.
            for(int i=-31;i<=31;i++){
                float glow=1-i*i/1024f;
                var shade=on?new Vector3(.14f,.111f,.083f)+glow*new Vector3(.26f,.14f,.039f):
                    new Vector3(.096f,.107f,.123f)+glow*new Vector3(.05f);
                Slab(-51,4+i*3,200,338,3.01f,.5f,shade);
                Slab(-51,4+i*3,200.38f,338,.63f,.11f,Rubber);
            }
            if(on){
                for(int j=0;j<64;j++){
                    Vector3 Rim(int i){
                        var (s,c)=MathF.SinCos(MathF.Tau*i/64);
                        return new(-51+122*c,-55+13*s,200.32f);
                    }
                    var p=Rim(j);var q=Rim(j+1);
                    var tint=new Vector3(.48f,.345f,.231f);
                    scene.Quad(p,q,q-Y*2,p-Y*2,Z,tint);
                }
            }
            Legend("PANASONIC",new(-51,140,198.5f),9,.13f);
            Legend("INVERTER",new(-51,-127,198.5f),7,.155f);

            Slab(212,25,189,96,254,16,Rubber);
            Slab(212,121,198,83,29,2,new(.041f,.072f,.078f));
            if(on){
                Legend("1 00",new(212,121,199.55f),13,.94f);
                foreach(int dy in new[]{-3,3})Disc(new(206,121+dy,199.6f),.96f,.6f,Aqua);
            }
            Legend("GENIUS SENSOR",new(212,98,198),4,.88f);
            void PadKey(string text,float u,float v,float width,float h)
            {
                Slab(u,v,197.5f,width,14,1,Graphite);
                Legend(text,new(u,v,198.3f),h,.96f);
            }
            string[] presets=["SENSOR","POWER","POP","COFFEE","DEFROST","FROZEN"];
            for(int i=0;i<6;i++)PadKey(presets[i],182+i%3*30,82-i/3*16,28,3.6f);
            for(int i=0;i<9;i++)PadKey((i+1).ToString(),182+i%3*30,46-i/3*17,28,7);
            PadKey("TIMER",182,-5,28,4);PadKey("0",212,-5,28,7);PadKey("CLOCK",242,-5,28,4);
            PadKey("ADD TIME",190,-24,42,4);PadKey("QUICK 30",234,-24,42,4);
            PadKey("STOP",190,-44,42,5);PadKey("START",234,-44,42,5);
            Legend("NN-SN67KS",new(212,-85,198),4,.94f);
            Slab(212,-122,189,96,38,18,Aluminum);
            Slab(212,-137,198,84,2,2,Steel);
            Cable(4,Rubber,new(189,-140,-169),new(190,-146,-157),new(190,-146,189));
        }

        void DesktopComputer()
        {
            // Radiused aluminium extrusion. The rear ports and intake ring remain visible on orbit.
            scene.Beam(new(0,-25,0),new(0,-17,0),51,Rubber,48);
            const int n=44;
            Span<Vector3> corners=stackalloc Vector3[n];
            for(int i=0;i<n;i++){
                var (s,c)=MathF.SinCos((i/11+i%11/10f)*MathF.PI*.5f);
                corners[i]=new((i/11 is 0 or 3?49:-49)+c*14.4f,24.8f,
                    (i/11<2?49:-49)+s*14.4f);
            }
            for(int j=0;j<n;j++){
                var a=corners[j];var b=corners[(j+1)%n];
                scene.Quad(a,b,b-Y*43,a-Y*43,Vector3.Normalize(Vector3.Cross(Y,b-a)),Aluminum);
            }
            for(int i=0;i<n;i++)corners[i].Y=0;
            Cap(Y*24.8f,corners,Y,Aluminum,true);
            Cap(-Y*18.2f,corners,-Y,Steel);
            foreach(float x in new[]{-38,-21}){
                Slab(x,2,63.44f,9,3.7f,.1f,Rubber);
                Slab(x,2,63.48f,6,.65f,.04f,Steel);
            }
            Disc(new(38,2,63.49f),2.1f,.2f,Rubber);
            Disc(new(20,2,63.49f),.86f,.2f,on?Ivory:Graphite);
            // Dark inset on the lid. The arc on the right forms the bite.
            ReadOnlySpan<Vector2> contour=[new(0,10),new(-6,12),new(-11,10),new(-14,6),new(-15,0),
                new(-13,-7),new(-9,-14),new(-6,-16),new(0,-14),new(6,-16),new(10,-13),new(14,-6),
                new(10,-3),new(9,1),new(10,5),new(13,8),new(9,11),new(5,12)];
            static Vector3 LogoAt(Vector2 p)=>new(p.X,24.91f,-p.Y);
            for(int i=0;i<contour.Length;i++){
                var hub=LogoAt(default);
                scene.Quad(hub,LogoAt(contour[i]),LogoAt(contour[(i+1)%contour.Length]),hub,Y,Graphite);
            }
            scene.Quad(LogoAt(new(0,12)),LogoAt(new(5,14)),LogoAt(new(7,20)),LogoAt(new(2,17)),Y,Graphite);
            Slab(0,1,-63.43f,96,20,.1f,Rubber);
            Slab(-29,1,-63.49f,14,6,.02f,Steel);
            Slab(-8,1,-63.49f,15,12,.02f,Steel);
            for(int i=0;i<3;i++)Slab(12+13*i,1,-63.49f,9,3.5f,.02f,Aluminum);
            Cable(2.65f,Rubber,new(41,-6,-60),new(43,-19,-53),new(43,-19,49));
        }

        void Charger()
        {
            // A compact hanging layout with a separate charging handle. The
            // coiled EV-side cord is illustrative and consumes no AC route length.
            bool explorer=spec.Id=="ev-240";
            Slab(-52,47,0,86,180,51,Rubber);
            Slab(-52,47,26,78,171,4,explorer?Steel:Graphite);
            Slab(-52,47,29,66,158,3,Rubber);
            Legend("LECTRON",new(-52,93,31),8,.93f);
            if(explorer){
                // The interchangeable AC lead is separate from the J1772 handle.
                Slab(-52,135,0,48,27,42,Graphite);
                Slab(-52,138,19,26,9,6,Steel);
                Legend("EXPLORER",new(-52,79,31),4.8f,.8f);
                Slab(-52,23,31,50,34,1,Graphite);
                Legend("240V",new(-52,-14,31),6,.89f);
            }else{
                Slab(-52,73,31,30,3,1,on?Aqua:Graphite);
                Slab(-52,23,31,22,26,1,Graphite);
            }
            if(on)Legend(explorer?"24A":"12A",new(-52,23,32),explorer?11:6,.95f);
            for(int k=0;k<3;k++)Disc(new(-67+k*15,54,32),3.3f,1.6f,on&&k<2?Aqua:Graphite);
            foreach(int d in new[]{-1,1})for(int j=0;j<6;j++)
                scene.Beam(new(-52,47+d*(90+4*j),0),new(-52,47+d*(93+4*j),0),14-j,Graphite);
            Cable(explorer?9:6,Graphite,new(-52,153,0),new(-52,166,5),new(-52,166,31));
            Cable(6,Rubber,new(-52,-57,0),new(-52,-85,-9),new(-42,-135,-9),new(-20,-160,-10));
            for(int i=0;i<3;i++)Loop(new(4,-88,i*14-16),78,6.4f,Rubber);
            Slab(-72,-88,2,25,23,54,Graphite);
            Slab(82,-88,2,25,23,54,Graphite);
            Cable(6,Rubber,new(82,-91,12),new(97,-27,20),new(84,15,20));
            var a=new Vector3(85,11,20);var b=new Vector3(61,98,0);
            scene.Beam(a,b,18,Graphite,20);
            scene.Beam(a,a+(b-a)*.65f,18.8f,Rubber,20);
            var axis=Vector3.Normalize(new Vector3(-.69f,0,.72f));
            var right=Vector3.Cross(Y,axis);
            var nose=new Vector3(24,103,32);
            scene.Beam(nose-78*axis,nose-27*axis,25,Graphite,24);
            scene.Beam(nose-27*axis,nose,20,Rubber,24);
            scene.Beam(nose,nose+axis,17,Steel,24);
            for(int i=0;i<5;i++){
                var (s,c)=MathF.SinCos(i*MathF.Tau/5-.5f*MathF.PI);
                var p=nose+(right*c+Y*s)*10;
                scene.Beam(p+axis,p+axis*2,i is 1 or 4?3:4.5f,Rubber,16);
                scene.Beam(p+axis*2,p+axis*2.4f,i is 1 or 4?1.5f:2.7f,Graphite,12);
            }
            scene.Box(nose+Y*27-axis*42,axis,Y,right,66,6,13,Graphite);
            scene.Box(nose+Y*22-axis*12,axis,Y,right,7,10,13,Steel);
        }

        void WaterKettle()
        {
            // Turned stainless shell, flared pouring lip, removable jug and separate base.
            var axis=-16*X;
            void BodyRing(float low,float high,float r0,float r1,Vector3 color)
            {
                Vector3 Dir(int j){
                    var (s,c)=MathF.SinCos(j*MathF.Tau/48);
                    return X*c+Z*s;
                }
                for(int j=0;j<48;j++){
                    var a=Dir(j);var b=Dir(j+1);
                    var n=Vector3.Normalize((a+b)*.5f+Y*((r0-r1)/(high-low)));
                    scene.Quad(axis+a*r0+Y*low,axis+a*r1+Y*high,axis+b*r1+Y*high,axis+b*r0+Y*low,n,color);
                }
            }
            scene.Beam(axis-105*Y,axis-88*Y,78,Graphite,48);
            BodyRing(-87,-77,74,77,Graphite);
            BodyRing(-77,-61,77,76,Steel);
            BodyRing(-61,66,76,63,Aluminum);
            BodyRing(66,81,63,60,Steel);
            BodyRing(81,87,60,58,Graphite);
            scene.Beam(axis+87*Y,axis+92*Y,57,Graphite,48);
            scene.Beam(axis+92*Y,axis+100*Y,26,Rubber,32);
            var a=new Vector3(-75,71,24);var b=new Vector3(-75,71,-24);
            var c=new Vector3(-113,87,13);var d=new Vector3(-113,87,-13);
            var e=new Vector3(-82,18,0);
            scene.Quad(a,c,e,a,Z,Steel);scene.Quad(b,d,e,b,-Z,Steel);
            scene.Quad(a,b,d,c,Y,Rubber);
            scene.Quad(c,d,e,c,-X,Aluminum);
            Cable(13,Graphite,new(38,67,0),new(79,63,0),new(94,48,0),
                new(99,11,0),new(90,-43,0),new(70,-57,0),new(49,-59,0));
            Slab(76,70,0,20,6,18,Rubber);
            Slab(67,-70,0,27,8,21,on?IsolatorRed:Graphite);
            var level=new Vector3(0,1,-.102f).Normalized();
            var normal=Vector3.Cross(X,level);
            scene.Box(new(-16,11,69),X,level,normal,23,99,4,Graphite);
            scene.Box(new(-16,11,71),X,level,normal,17,93,1,new(.35f,.475f,.563f));
            for(int j=-3;j<=3;j++)Slab(-16,11+j*12,72-j*1.22f,10,1,1,Ivory);
            Legend("HAMILTON BEACH",new(-16,-54,76),4.7f,.16f);
        }

        void Extension()
        {
            // Single inline 5-15R. Fold the rear cord around underneath the
            // female body to keep both endpoints exposed in a front view.
            Disc(new(0,4,32),16.8f,46,Rubber,36);
            Disc(new(0,4,41),18,9,Graphite,36);
            Disc(new(0,4,43),16.6f,2,Rubber,36);
            for(int j=0;j<6;j++)Disc(new(0,4,29-j*6),17.5f,2.7f,Graphite);
            for(int j=0;j<5;j++)Disc(new(0,4,-13-j*3),13-j,3,Graphite);
            Cable(5.25f,Rubber,new(0,4,-24),new(0,4,-29),new(2,1,-34),
                new(6,-5,-37),new(11,-11,-34),new(14,-16,-27),CordEnd(spec.Id,0)-Z*10);
            // A raised annular rim seats the 17 mm radius molded plug at its
            // exact contact plane, leaving the three recessed openings visible.
            var seat=CordEnd(spec.Id,1);
            Vector3 Rim(int i){
                var (s,c)=MathF.SinCos(i*MathF.Tau/36);
                return X*c+Y*s;
            }
            for(int i=0;i<36;i++){
                var a=Rim(i);var b=Rim(i+1);
                var n=Vector3.Normalize(a+b);
                var u=seat+a*17.8f;var v=seat+b*17.8f;
                var p=seat+a*15;var q=seat+b*15;
                scene.Quad(u,v,q,p,Z,Rubber);
                scene.Quad(u-Z*3,v-Z*3,v,u,n,Graphite);
                scene.Quad(p,q,q-Z,p-Z,-n,Rubber);
            }
            foreach(int sign in new[]{-1,1}){
                float x=sign*6.35f;
                Slab(x,7,43.18f,3.7f,sign<0?9:8,.4f,Steel);
                Slab(x,7,43.54f,2.4f,sign<0?8:7,.45f,new(.018f));
            }
            Disc(new(0,-4,43.46f),3.72f,.5f,Steel);
            Disc(new(0,-4,43.75f),2.98f,.35f,new(.018f));
            Slab(0,-2.6f,43.8f,5.95f,2.9f,.26f,new(.018f));
            Legend("15A",new(0,16,43.25f),2.65f,.74f);
        }
    }
}
