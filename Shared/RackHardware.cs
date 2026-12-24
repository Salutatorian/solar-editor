namespace SolarEditor;

partial class Scene
{
    // Detachable frame around a stack of existing, independently movable LL units.
    // The mounting plane is Z=0. The posts stop just behind the LL front ears.
    public void DrawRack(Vector3 center,int slots)
    {
        if(slots is <3 or >6)throw new ArgumentOutOfRangeException(nameof(slots));
        var X=Vector3.UnitX;var Y=Vector3.UnitY;var Z=Vector3.UnitZ;
        float half=(slots*175+60)*.5f;
        Vector3 P(float x,float y,float z)=>center+.001f*new Vector3(x,y,z);
        void Fold(float x,float y,float z,float w,float h,float d,float shade)=>
            Box(P(x,y,z),X,Y,Z,w*.001f,h*.001f,d*.001f,new(shade));
        void Captive(float x,float y,float z)
        {
            Beam(P(x,y,z-.3f),P(x,y,z+1.4f),.006f,new(.085f),12);
            Beam(P(x,y,z+1.2f),P(x,y,z+4.1f),.0049f,new(.623f),6);
            Fold(x,y,z+4.2f,5.2f,1,.5f,.105f);
        }
        foreach(int side in new[]{-1,1})
        {
            foreach(int end in new[]{-1,1})
            {
                // Continuous formed caps, return flanges and slotted vents.
                float top=end*(half-13);
                if(side<0){
                    Fold(0,top,13,560,26,26,.101f);
                    Fold(0,top,471.5f,560,26,27,.137f);
                    Fold(0,top+end*11.5f,241,560,3,448,.207f);
                }
                Fold(side*266,top,244,28,26,434,.158f);
                Captive(side*265,top,485.3f);
                for(int k=0;k<9;k++)Fold(side*(22+k*24),top,485.25f,15,5,.79f,.036f);
            }
            float height=2*half-52;
            // Front and rear corner posts with an unobstructed center.
            Fold(side*266,0,469,28,height,38,.135f);
            Fold(side*269,0,17,22,height,34,.119f);
            // Open sides, with folded return edges and narrow bracing.
            Fold(side*278,0,45,4,height,28,.084f);
            Fold(side*278,0,436,4,height,28,.084f);
            var axis=Vector3.Normalize(new Vector3(0,height-60,370));
            Box(P(275*side,0,242),X,axis,Vector3.Cross(X,axis),.004f,.001f*MathF.Sqrt((height-60)*(height-60)+370*370),.019f,new(.161f));
            Fold(side*235,0,380,26,height,8,.217f);
            Fold(side*245,0,365,6,height,30,.111f);
            Fold(side*247,0,21,45,height,9,.198f);
            for(int bay=0;bay<slots;bay++)
            {
                float y=175*((slots-1)*.5f-bay);
                Fold(side*224,y-80.5f,195,55,6,377,.359f);
                Fold(side*225,y-67,193,5,22,368,.285f);
                Fold(side*207,y-84.5f,195,17,2,372,.185f);
                Fold(side*250,y-80,244,32,13,441,.139f);
                for(int j=-2;j<=2;j++)
                {
                    float v=y+33*j;
                    Fold(side*231,v,383.8f,9,12,.45f,.037f);
                    Fold(side*266,v,488.2f,12,12,.5f,.065f);
                    Fold(side*266,v-5.4f,488.5f,11,1,.4f,.35f);
                }
                Captive(side*244,y-81,384);
            }
        }
    }

    // These preserve the established project coordinates, including for existing
    // conductors. The panel breaker exposes its studs through inspection windows.
    public static Vector3 ProtectionTerminal(DeviceSpec spec,Vector3 center,int index)
    {
        if((uint)index>=(uint)spec.Ports.Length)throw new ArgumentOutOfRangeException(nameof(index));
        Vector3 unit=spec.Id.StartsWith("schneider-a9n616",StringComparison.Ordinal)
            ?new((index+.5f)/4-.5f,-.379f,.196f)
            :new(0,index==0?.356f:-.356f,-.16f);
        return center+unit*DeviceSize(spec);
    }

    public void DrawProtection(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,bool connected)
    {
        var device=new DeviceMesh(this,spec,center,open,selected,on);
        if(spec.Id.StartsWith("schneider-a9n616",StringComparison.Ordinal))
            device.PvBreaker();
        else device.BatteryDisconnect(connected);
    }

    sealed partial class DeviceMesh
    {
        // Acti9 C60PV-DC. Two independent paths occupy four DIN spaces.
        // The two top links have different depths so they cannot merge.
        public void PvBreaker()
        {
            var enamel=new Vector3(.887f,.91f,.922f);
            var graphite=new Vector3(.178f,.196f,.211f);
            var stripe=new Vector3(.027f,.668f,.309f);
            var bridge=new Vector3(.061f);
            const float top=32.5f;
            float boltY=-.379f*spec.HeightMm;
            float boltZ=.696f*spec.DepthMm;
            string model=spec.Id[10..].ToUpperInvariant();
            var fields=spec.Model.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            string rating=fields.FirstOrDefault(s=>s.Length>1 && s[0] is 'B' or 'C' && int.TryParse(s.AsSpan(1),out _))??"2P";
            // DIN clips behind the molded housings.
            foreach(int s in new[]{-1,1})
            {
                Housing(s*17.9f,-34,4,35.7f,42,8,.662f,2);
                Housing(s*17.9f,20,4,35.7f,23,8,.698f,2);
                Pad(s*18,-55,6,16,6,9,.201f);
                Pad(s*18,-56,11,10,1,2,.128f);
            }
            for(int i=0;i<4;i++)
            {
                float x=(i-1.5f)*18;
                Housing(x,-11,24,17.87f,87,39,selected?.948f:.833f,1.4f);
                Housing(x,-11,47,17.88f,48,27,selected?.975f:.91f,1.5f);
                Housing(x,19,41,17.86f,23,17,.858f,1.4f);
                Housing(x,-44,41,17.8f,22,14,.813f,1.3f);
                Stud(x,22,49.9f,5,2,.107f);
                Fastener(x,22,50.4f,4.3f);
                Pad(x,14,49.6f,13,.55f,.6f,.551f);
                Pad(x,-21,61,11,18,2,.111f);
                Plate(x,5.5f,60.6f,17.8f,1.6f,.38f,stripe);
                // Linked actuator with four visible tongues.
                Plate(x,on?-17.5f:-23.5f,65,9,10,8,graphite);
                Plate(x,on?-14.5f:-26.5f,70,10,7,5,graphite);
                Print(on?"I":"O",x,on?-27.2f:-14.5f,62.4f,2,.945f);
                Stud(x,boltY,boltZ-3.4f,5.6f,4.5f,.209f);
                Fastener(x,boltY,boltZ,4.55f);
                Print((i+1).ToString(),x,-40.1f,48.53f,2.4f);
                Pad(x,-55.9f,34,13,2.5f,15,.409f);
                if(!open)
                {
                    // The conductor exits downward at Z = 57.35 mm. The optional
                    // guard sits forward of it, supported by a folded top lip.
                    Pad(x,-36.1f,59,17.7f,1.5f,21,.737f);
                    Pad(x,-46,69,17.7f,21,2.5f,.851f);
                    Print((i+1).ToString(),x,-45.5f,70.6f,3,.139f);
                }
            }
            for(int i=-1;i<=1;i++)Pad(i*18,-55.6f,32,1.45f,21.5f,47,.851f);
            // Insulated U links with exposed collars at each socket.
            for(int i=0;i<2;i++){
                float cx=i==0?-9:9,z=i==0?20:33;
                float h=i==0?43.15f:39.6f;
                foreach(float k in new[]{-18f,18f})
                {
                    var p=Body(cx+k,top,z);
                    scene.Beam(p-Y*.003f,p+Y*.003f,.0059f,new(.515f),12);
                }
                var loop=new Vector3[19];
                loop[0]=Body(cx-18,top+1,z);
                for(int j=0;j<=16;j++){
                    var (s,c)=MathF.SinCos(j*MathF.PI/16);
                    loop[j+1]=Body(cx-c*18,h+s*18,z);
                }
                loop[^1]=Body(cx+18,top+1,z);
                scene.WireTube(loop,.0051f,12,bridge);
            }
            float g=on?-14.5f:-26.5f;
            Housing(0,g,73.4f,49,8,7.4f,.211f,1.75f);
            for(int j=-1;j<=1;j++)Pad(0,g+2*j,77.16f,46,.4f,.34f,.382f);
            Plate(-26,5.5f,60.9f,19,5.8f,.7f,enamel);
            int begin=scene.Vertices.Count;
            Print("SCHNEIDER",-26,6.65f,61.45f,2.17f);
            Print("ELECTRIC",-26,4,61.45f,1.7f);
            for(int i=begin;i<scene.Vertices.Count;i++)
                scene.Vertices[i]=scene.Vertices[i] with {Color=stripe,Kind=11};
            Print("C60PV-DC",-26,.25f,61.4f,2.2f);
            Print(model,-26,-3.4f,61.4f,1.7f);
            Print("800V DC",24,.1f,61.4f,2.2f);
            Print("2P",24,-4,61.4f,1.9f);
            Print(rating,-27,-32.1f,61.2f,2.6f);
        }

        public void BatteryDisconnect(bool occupied)
        {
            // MidNite's F-series panel body and single over-center toggle.
            bool heavy=spec.Id.EndsWith("250",StringComparison.Ordinal);
            string amps=heavy?"250":"175";
            float paint=selected?.197f:.132f;
            float y=.356f*spec.HeightMm,z=.34f*spec.DepthMm;
            Housing(0,0,8,38.1f,180.98f,16,paint,5.7f);
            Housing(0,0,29,37.9f,99,46,.112f,3);
            Housing(0,0,49,36.9f,93,9,paint,4);
            foreach(int j in new[]{-1,1})
            {
                // Leave the nut accessible along +Z to preserve saved cable exits.
                float py=j*y;
                Housing(0,j*84,20,35,11,18,.111f,2);
                Stud(0,py,z-7,11,6,.084f,20);
                Stud(0,py,z-6,9.8f,2,.637f,24);
                Stud(0,py,z-1,8.8f,5.5f,.673f,6);
                Stud(0,py,z,4.76f,2,.499f);
                if(!open&&!occupied)
                {
                    Housing(0,j*68,29,37.3f,41,28,paint,4.8f);
                    Pad(0,j*68,43,24,9,.34f,.178f);
                    Print(j>0?"LINE":"LOAD",0,j*68,43.5f,3.9f,.735f);
                }
                Pad(0,j*47.7f,50,33,1,5,.195f);
                Stud(0,j*35.71f,54.2f,5,3,.073f);
                Fastener(0,j*35.71f,55,3.76f);
                for(int k=-1;k<=1;k+=2) {
                    var p=Body(j*19,k*41,31);
                    Pin(p,X*j,.0045f,.002f,.099f,10);
                    Pin(p,X*j,.0026f,.003f,.389f,10);
                }
            }
            Housing(0,0,54,28,45,5,.066f,5);
            Pad(0,0,56.65f,19,40,.7f,.234f);
            Pad(0,0,57,13,35,1,.059f);
            Print("ON",0,26,54.1f,4,.956f);
            Print("OFF",0,-26,54.1f,4,.956f);
            var hinge=Body(0,0,55);
            Pin(hinge+X*.015f,X,.0055f,.03f,.183f);
            var dir=Vector3.Normalize(new Vector3(0,on?.574f:-.574f,.819f));
            var grip=hinge+dir*.019f;
            scene.Box(hinge+dir*.0095f,X,Vector3.Cross(dir,X),dir,.012f,.0067f,.019f,new(.213f));
            scene.Box(grip,X,Y,Z,.017f,.009f,.0078f,new(.111f));
            Legend(amps,grip+Z*.00425f,.0048f,.929f);
            Pad(0,-42.5f,53.9f,28,4,.7f,.745f);
            Print("MIDNITE SOLAR",0,-42.5f,54.5f,2.04f);
            Print("MNEDC"+amps,0,42.5f,54.1f,3.2f,.798f);
            foreach(int j in new[]{-1,1})Pad(15.4f*j,0,54,1.1f,58,1.6f,.211f);
        }
    }
}
