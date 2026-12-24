namespace SolarEditor;

// LW8016ER. LG's U.S. sheet lists the cabinet in fractional inches and input
// power separately from thermal capacity. Board energy uses that input power.
static class WindowAir
{
    public const string Id="lg-lw8016er";
    public const float Watts=660;
    public static readonly DeviceSpec Spec=new(Id,DeviceKind.Appliance,"LG","LW8016ER · window air conditioner",
        19.5625f*25.4f,12.375f*25.4f,19.375f*25.4f,"appliance",["PLUG"],
        "115 V · 660 W cooling input · 8,000 BTU/h",
        "https://www.lg.com/us/support/products/documents/SpecSheet_LW8016ER.pdf",
        "Rated cooling input. The front display shows the selected temperature in °F. Thermostat cycles are illustrative. Compressor starting current is not simulated.",
        Photo:"https://www.lg.com/content/dam/channel/wcms/ca_en/images/air-conditioners/lw8016er_aswahdc_enci_ca_en_c/gallery/large01.jpg");

    // Local millimetres from the cabinet centre. The cord exits on the control side.
    public static readonly Vector3 End=new(235,-145,246);
    public static readonly Vector3 Switch=new(217,84,239.8f);
    public static readonly Vector3 Colder=new(203.7f,105,239.8f),Warmer=new(220.3f,105,239.8f);
    public static readonly Vector3 Mode=new(139.4f,84,239.8f),Fan=new(189.2f,84,239.8f);
}

partial class Scene
{
    sealed partial class DeviceMesh
    {
        // The chassis, fascia and lead share the unscaled local millimetres used
        // by Appliance(). DrawAppliance applies the world transform exactly once.
        static readonly Vector3 AcPlastic=new(.823f,.825f,.84f);
        static readonly Vector3 AcCabinet=new(.794f,.8f,.816f);
        static readonly Vector3 AcTrim=new(.674f,.687f,.703f);

        public void WindowUnit(AirControl climate)
        {
            AcChassis();
            // Shadow gap around the removable indoor fascia.
            AcPlate(0,0,178,495,311,5,7,new(.429f,.445f,.463f));
            AcPlate(0,0,201,496.8f,314.2f,24,7,AcPlastic);
            AcIntake();
            AcDischarge();
            AcKeys(climate);
            AcBadge();

            // A deeply recessed lead channel on the bottom-right cheek. The
            // common cord fitting and moving plug attach to the end of this boot.
            AcPlate(235,-145,219,19,18,19,5,Graphite);
            Cable(4.4f,Rubber,new(235,-145,215),WindowAir.End-Z*10);
            Disc(WindowAir.End-Z*19,7.2f,8,Rubber,18);
            Disc(WindowAir.End-Z*17,6.25f,3,Graphite,18);
        }

        // A rounded, bevelled faceplate. z is the face, not the centre. Optional
        // cutouts are real continuous inner walls with a chamfer on the front.
        void AcPlate(float x,float y,float z,float w,float h,float depth,float radius,Vector3 paint,
            float openingW=0,float openingH=0,float openingRadius=0)
        {
            const int n=16;
            var front=new Vector3(x,y,z);
            float edge=Math.Min(depth*.27f,radius*.34f);
            Span<Vector3> outer=stackalloc Vector3[n];
            Span<Vector3> inner=stackalloc Vector3[n];
            Span<Vector3> norm=stackalloc Vector3[n];
            for(int i=0;i<n;i++)
            {
                float sx=i/4 is 0 or 3?1:-1,sy=i/4<2?1:-1;
                var (s,c)=MathF.SinCos((i/4+i%4/3f)*MathF.PI*.5f);
                norm[i]=new(c,s,0);
                outer[i]=new Vector3(sx*(w*.5f-radius),sy*(h*.5f-radius),0)+norm[i]*radius;
                inner[i]=new Vector3(sx*(openingW*.5f-openingRadius),sy*(openingH*.5f-openingRadius),0)+norm[i]*openingRadius;
            }
            var back=front-Z*depth;
            for(int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                var normal=Vector3.Normalize(norm[i]+norm[j]);
                var a=front+outer[i]-Z*edge;var b=front+outer[j]-Z*edge;
                var u=front+outer[i]-norm[i]*edge;var v=front+outer[j]-norm[j]*edge;
                scene.Quad(back+outer[i],back+outer[j],b,a,normal,paint*.974f);
                scene.Quad(a,b,v,u,Vector3.Normalize(normal+Z),paint);
                if(openingW<=0)continue;
                var p=front+inner[i]+norm[i]*edge;var q=front+inner[j]+norm[j]*edge;
                var l=front+inner[i]-Z*edge;var r=front+inner[j]-Z*edge;
                scene.Quad(u,v,q,p,Z,paint);
                scene.Quad(p,q,r,l,Vector3.Normalize(Z-normal),paint*.94f);
                scene.Quad(l,r,back+inner[j],back+inner[i],-normal,paint*.79f);
                scene.Quad(back+inner[i],back+inner[j],back+outer[j],back+outer[i],-Z,paint*.85f);
            }
            if(openingW>0)return;
            Cap(back,outer,-Z,paint*.84f,true);
            for(int i=0;i<n;i++)outer[i]-=norm[i]*edge;
            Cap(front,outer,Z,paint);
        }

        void AcIntake()
        {
            // The dark filter sits behind the grille. A white duct occupies
            // the last 48 mm on the control side, visible through the slots.
            Slab(-24,-51,205,429,171,8,new(.059f,.066f,.083f));
            for(int i=0;i<69;i++)
                Slab(-234+6.2f*i,-51,209.2f,.84f,169,.55f,new(.109f,.121f,.138f));
            Slab(214,-51,206,50,171,10,AcCabinet*.92f);
            for(int j=-1;j<=1;j++)Slab(j*116,-51,233.4f,3.08f,168,7.2f,AcCabinet*.87f);
            AcPlate(0,-51,242.3f,496,172.8f,40,2.2f,AcPlastic,472,166.4f,2.25f);
            AcPlate(0,38.7f,242.25f,496,11.3f,40,2.3f,AcPlastic);
            AcPlate(-11.8f,-146.26f,242.27f,472.4f,20.7f,40,3.3f,AcPlastic);
            AcPlate(245.1f,-146,241.8f,5.8f,19.5f,40,2.2f,AcPlastic);
            // Twelve openings and eleven independent radiused webs. The leading
            // edges follow a shallow crown rather than a flat black decal.
            for(int j=-5;j<=5;j++)
            {
                float y=-51+j*14.01f;
                float z=242.5f-.047f*j*j;
                AcPlate(0,y,z,473,5.94f,z-234,1.2f,AcPlastic);
            }
        }

        void AcDischarge()
        {
            Slab(-61,109,203,353,78,3,new(.037f,.042f,.055f));
            // Two banks of vertical directional vanes behind the tilting grille.
            for(int side=-1;side<=1;side+=2)
            {
                var axis=Vector3.Normalize(Z-X*(side*.23f));
                for(int i=0;i<9;i++)
                    scene.Box(new(-61+side*(9+i*18.8f),109,214),Vector3.Cross(Y,axis),Y,axis,1.9f,64,18,new(.107f,.121f,.138f));
            }
            Slab(-61,109,225.5f,4.45f,70,8,AcCabinet);
            AcPlate(-64,109,241,368,95.4f,39,6,AcPlastic,346,69,5.25f);
            var across=new Vector3(0,.98503f,-.17238f);
            var flow=Vector3.Cross(X,across);
            var pivot=new Vector3(-61,109,231.1f);
            for(int j=0;j<4;j++)
            {
                var p=pivot+across*((j-1.5f)*14.1f);
                bool notch=j==3;
                scene.Box(p-X*(notch?5:0),X,across,flow,notch?329:339,2.62f,17.8f,AcPlastic);
                scene.Box(p+flow*8.91f-X*(notch?5:0),X,across,flow,notch?329:339,2.2f,.46f,AcPlastic);
            }
            for(int col=-2;col<=2;col++)
            {
                var p=pivot+X*(84.3f*col);
                if(col==2){
                    scene.Box(p-across*7,X,across,flow,3,30,16.3f,AcPlastic);
                    scene.Box(p-X*10+across*14,X,across,flow,3,15,16.3f,AcPlastic);
                }else scene.Box(p,X,across,flow,3.3f,44.7f,16.3f,AcPlastic);
            }
        }

        // Both displays show the Fahrenheit setpoint. LED order: upper bar,
        // top left/right pair, centre bar, bottom left/right pair, lower bar.
        void AcSetpoint(int targetF,Vector3 center,float scale,Vector3 lit,Vector3? inactive=null)
        {
            ReadOnlySpan<byte> digits=[
                0b1110111,0b0100100,0b1011101,0b1101101,0b0101110,
                0b1101011,0b1111011,0b0100101,0b1111111,0b1101111];
            int value=Math.Clamp(targetF,0,99);
            for(int digit=0;digit<2;digit++)
            {
                int mask=digits[digit==0?value/10:value%10];
                for(int k=0;k<7;k++)
                {
                    var tint=on && (mask&(1<<k))!=0?lit:inactive;
                    if(tint==null)continue;
                    bool flat=k%3==0;
                    float y=flat?5-k*5/3f:k<3?2.5f:-2.5f;
                    float x=(digit==0?-4.8f:4.8f)+(flat?0:k%3==1?-3.02f:3.02f)+y*.07f;
                    Slab(center.X+x*scale,center.Y+y*scale,center.Z,
                        (flat?5.53f:1.12f)*scale,(flat?1.1f:4.26f)*scale,1,tint.Value);
                }
            }
        }

        void AcKeys(AirControl climate)
        {
            // Recessed keypad with a tinted seven-segment window. An unlit unit
            // keeps the printed functions and the faint inactive segment masks.
            AcPlate(184,109,241,128,95.4f,39,5.9f,AcPlastic,117.8f,70,4.4f);
            Slab(184,109,217,119,76,36,new(.764f,.77f,.795f));
            AcPlate(202,126,236.3f,54,16,1.55f,2.15f,new(.038f,.045f,.058f));
            var fan=climate.Fan==AirFan.Auto?AirFan.High:climate.Fan;
            void FanLabel(AirFan speed,string label,float y)
            {
                bool active=on && fan==speed;
                Legend(label,new(185.7f,y,236.8f),2.1f,active?.99f:.57f);
                Disc(new(177.7f,y,236.84f),.79f,.69f,active?Aqua:Graphite,8);
            }
            FanLabel(AirFan.Low,"F1 LOW",129.5f);
            FanLabel(AirFan.Medium,"F2 MED",126);
            FanLabel(AirFan.High,"F3 HIGH",122.5f);
            Legend("F",new(224,129.1f,236.8f),3.34f,.93f);
            Disc(new(221.4f,130.6f,236.8f),.71f,.7f,AcCabinet,8);
            Disc(new(221.4f,130.6f,237),.36f,.35f,Rubber,8);

            AcSetpoint(climate.TargetF,new(205.8f,126,236.74f),1,new(.52f,.933f,1),new(.097f,.108f,.122f));

            void InkAt(string caption,float x,float y,float height=2.8f)=>
                Legend(caption,new(x,y,235.4f),height,.218f);
            void Indicator(float x,float y,bool lit)=>
                Disc(new(x,y,235.51f),1.03f,.64f,on&&lit?new(.06f,.663f,.322f):Graphite,10);

            InkAt("COOL",137,130);
            InkAt("ENERGY",135.4f,121.5f,2.22f);
            InkAt("SAVER",136.2f,118,2.22f);
            InkAt("FAN",138,110);
            InkAt("DRY",138,100);
            Indicator(144,130,climate.Mode==AirMode.Cool);
            Indicator(144,120,false);
            Indicator(144,110,climate.Mode==AirMode.Fan);
            Indicator(144,100,false);
            InkAt("CLEAN",161.7f,132,2.43f);
            InkAt("FILTER",161.7f,128,2.43f);
            InkAt("TIMER",161.6f,100,2.58f);
            Indicator(169.45f,130,false);
            Indicator(169.45f,100,false);
            InkAt("FILTER RESET",214,114.5f,1.89f);

            void Key(float x,float y,float w)
            {
                AcPlate(x,y,237.1f,w,14.9f,2.36f,1.92f,AcTrim);
                AcPlate(x,y,239.55f,w-.94f,14.05f,2.67f,1.86f,AcPlastic);
            }
            Key(202,105,54);
            Legend("TEMP",new(187.1f,105,239.8f),3.85f,.159f);
            foreach(int side in new[]{-1,1})
            {
                var apex=(side<0?WindowAir.Colder:WindowAir.Warmer)+Y*(side*1.51f);
                for(int j=-1;j<=1;j+=2)
                    scene.Beam(apex,apex+new Vector3(j*3.44f,-side*3.28f,0),.54f,Graphite,6);
            }
            Key(164.5f,84,74.6f);
            Slab(152,84,239.73f,.47f,10,.32f,Steel);
            Slab(177,84,239.73f,.47f,10,.32f,Steel);
            Legend("MODE",WindowAir.Mode,4.16f,.163f);
            Legend("TIMER",new(164.5f,84,239.8f),3.94f,.163f);
            Legend("FAN",WindowAir.Fan+Y*2.4f,3.7f,.163f);
            Legend("SPEED",WindowAir.Fan-Y*2.4f,3.55f,.163f);
            Key(WindowAir.Switch.X,WindowAir.Switch.Y,26.14f);
            Legend("POWER",WindowAir.Switch,4.03f,.145f);
        }

        void AcBadge()
        {
            AcPlate(0,53.1f,243,495.8f,20.3f,40,2.24f,AcTrim*.85f);
            AcPlate(0,53.45f,244.97f,496.85f,19.8f,11.27f,2.04f,AcTrim);
            var center=new Vector3(-7.6f,53.6f,245.35f);
            var print=new Vector3(.246f,.249f,.269f);
            Disc(center,6.63f,.82f,print,28);
            Disc(center+new Vector3(-2.3f,1.96f,.2f),.9f,.47f,AcTrim,12);
            Slab(-7.6f,53.6f,245.42f,.71f,6,.39f,AcTrim);
            Slab(-6.79f,50.6f,245.42f,2.33f,.71f,.38f,AcTrim);
            Slab(-4.32f,53.6f,245.42f,3.67f,.71f,.38f,AcTrim);
            Vector3 Arc(float i){
                var (s,c)=MathF.SinCos(MathF.PI*(.26f+i*.0746667f));
                return center+X*(c*5.06f)+Y*(s*5.06f);
            }
            for(int i=0;i<23;i++){
                var a=Arc(i);var b=Arc(i+1);
                scene.Quad(a+Z*.11f,b+Z*.11f,b+(b-center)*.137f+Z*.11f,a+(a-center)*.137f+Z*.11f,Z,AcTrim);
            }
            Slab(1.88f,53.54f,245.29f,1.99f,8.83f,.66f,print);
            Slab(4.73f,50.01f,245.29f,5.03f,1.77f,.66f,print);
            for(int j=0;j<21;j++)
            {
                Vector3 Letter(int k,float r)
                {
                    var (s,c)=MathF.SinCos(MathF.PI*(.2667f+k*.08254f));
                    return new Vector3(12.11f+c*r,53.54f+s*r,245.6f);
                }
                scene.Quad(Letter(j,4.47f),Letter(j+1,4.47f),Letter(j+1,2.57f),Letter(j,2.57f),Z,print);
            }
            Slab(14.11f,53.28f,245.29f,4.42f,1.67f,.66f,print);
        }

        void AcChassis()
        {
            // Powder-coated body and folded edges. The side slots sit behind
            // individual stamped louvres, with a narrow vertical rib per side.
            AcPlate(0,0,176,489.6f,314.25f,409,6.2f,AcCabinet);
            Slab(0,-150.94f,-28,491.5f,11.5f,429,new(.765f,.782f,.811f));
            foreach(int side in new[]{-1,1})
            {
                var axis=X*side;
                Slab(side*245.26f,-146,-28,1.81f,16.34f,429,AcCabinet);
                Slab(side*245.22f,5,168,1.09f,294,6,AcTrim);
                Slab(side*245.11f,5,-229,1.01f,292,8,AcTrim);
                foreach(float z in new[]{-145.5f,-17.5f})
                {
                    Slab(side*244.92f,5,z,.55f,260.8f,116,new(.083f,.092f,.109f));
                    for(int i=0;i<31;i++){
                        var tilt=Vector3.Normalize(Y+axis*.44f);
                        float y=-123.43f+i*8.52f;
                        scene.Box(new(246.16f*side,y,z),Vector3.Cross(tilt,Z),tilt,Z,2.32f,4.36f,117,AcCabinet);
                    }
                }
                foreach(float z in new[]{-208,-76,125})
                {
                    var end=new Vector3(side*247.8f,-145,z);
                    scene.Beam(end-axis*1.9f,end,4.16f,Steel,12);
                    scene.Beam(end-axis*.1f,end+axis*.53f,3.29f,Aluminum,10);
                    foreach(float turn in new[]{-.38f,1.19f})
                    {
                        var (s,c)=MathF.SinCos(turn);
                        var along=new Vector3(0,s,c);
                        scene.Box(end+axis*.57f,axis,along,Vector3.Cross(axis,along),.052f,4.5f,.91f,Graphite);
                    }
                }
                // Low formed ribs on the base tray and rear brackets.
                Slab(side*194,-155.45f,-37,26,2.83f,391,AcTrim);
                Slab(side*239,0,-238.7f,14,308.1f,14.5f,AcCabinet);
            }

            // Rear condenser, with narrow aluminium fins, muted blue coating
            // and the protective welded grid standing slightly proud of them.
            Slab(0,0,-234.8f,475,297,7.2f,new(.105f,.145f,.187f));
            Slab(0,148,-238,477,15.6f,15.9f,AcCabinet);
            Slab(0,-148,-238,477,16.2f,15.9f,AcCabinet);
            for(int i=-66;i<=66;i++)
            {
                float x=3.45f*i;
                var a=new Vector3(x,-140,-238.5f);
                var b=new Vector3(x+.98f,-140,-240.2f);
                scene.Quad(a,a+Y*280,b+Y*280,b,new(-.8660254f,0,-.5f),new(.416f,.511f,.588f));
                scene.Quad(b,b+Y*280,b+Y*280+X*.93f,b+X*.93f,-Z,new(.552f,.612f,.683f));
            }
            for(int k=-8;k<=8;k++)
                scene.Beam(new(k*27.8f,-141,-241.8f),new(k*27.8f,141,-241.8f),1.42f,AcTrim,6);
            for(int k=-5;k<=5;k++)
                scene.Beam(new(-234,26.3f*k,-244.45f),new(234,26.3f*k,-244.45f),1.57f,AcCabinet,6);
        }
    }
}
