namespace SolarEditor;

partial class Scene
{
    // Model-space millimetres. Locations approximate the photographed LL fascia.
    // The two terminal banks are staggered. Stud centres drive the pick points too.
    static Vector3 LLScale(DeviceSpec s)=>DeviceSize(s)/new Vector3(482.6f,155,450);
    static Vector3 LLStud(int i)=>new(i<2?-202:202,(i<2?3:18)-16*(i%2),204);
    public static Vector3 LLTerminal(DeviceSpec spec,Vector3 center,int index)=>center+LLScale(spec)*(index<4?LLStud(index):new Vector3(-205,index==4?38:-30,186));

    public void DrawLL(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,bool connected,int mask=0)
    {
        int first=Vertices.Count;
        var x=Vector3.UnitX;var y=Vector3.UnitY;var z=Vector3.UnitZ;
        Vector3 black=new(.057f),paint=new(selected?.144f:.116f),edge=new(.195f),nickel=new(.8f),
            yellow=new(1,.833f,.008f),blue=new(.026f,.464f,.795f),red=new(.95f,.124f,.087f),
            white=new(.967f),green=new(.21f,.907f,.337f);
        var print=new DeviceMesh(this,spec,center,open,selected,on);
        void Plate(float u,float v,float face,float w,float h,float d,Vector3 color)=>
            Box(new(u,v,face-d*.5f),x,y,z,w,h,d,color);
        void Disc(float u,float v,float face,float r,float d,Vector3 color,int sides=16)=>
            Beam(new(u,v,face-d),new(u,v,face),r,color,sides);
        void Screw(float u,float v,float face)
        {
            Disc(u,v,face,5,1.7f,black);
            Disc(u,v,face+.5f,3.8f,1,nickel,8);
            Disc(u,v,face+1,2,.7f,edge,6);
            Plate(u,v,face+1.2f,4,.85f,.5f,black);
        }
        // Use the equipment font in one of three planes. The top mark is read
        // from the front of the rack. The communication labels run downwards.
        void Label(string text,float u,float v,float face,float h,float gray=1,bool down=false)
        {
            int k=Vertices.Count;
            print.Legend(text,Vector3.Zero,h,gray);
            for(int j=k;j<Vertices.Count;j++)
            {
                var a=Vertices[j];var p=a.Point;
                Vertices[j]=a with {Point=new Vector3(u,v,face)+(down?new Vector3(p.Y,-p.X,0):p)};
            }
        }
        void Logo(Vector3 origin,bool top,float radius)
        {
            var up=top?-z:y;var normal=top?y:z;
            Vector3 P(float a,float b)=>origin+radius*(x*a+up*b);
            Vector3 Arc(int i){var (s,c)=MathF.SinCos(i*MathF.Tau/64);return x*c+up*s;}
            for(int i=0;i<64;i++)
            {
                var a=Arc(i)*radius;var b=Arc(i+1)*radius;
                Quad(origin+a,origin+b,origin+b*.932f,origin+a*.932f,normal,yellow);
            }
            // Wide squared lettering, including the short dropped 4.
            void Bar(float a,float b,float w,float h)=>Quad(P(a,b),P(a+w,b),P(a+w,b+h),P(a,b+h),normal,yellow);
            Bar(-.8f,-.27f,.13f,.59f);
            foreach(float b in new[]{-.27f,-.036f,.192f})Bar(-.79f,b,.428f,.128f);
            Bar(-.261f,-.27f,.132f,.59f);
            Bar(-.261f,.192f,.464f,.128f);Bar(-.261f,-.27f,.464f,.128f);
            Bar(.081f,-.27f,.122f,.354f);Bar(-.023f,-.042f,.21f,.126f);
            Bar(.324f,-.249f,.127f,.364f);Bar(.33f,-.249f,.389f,.134f);Bar(.615f,-.444f,.128f,.56f);
            if(!top)foreach(var a in new[]{1.075f,1.588f}){
                Bar(a,-.327f,.146f,.61f);Bar(a,-.327f,.431f,.146f);
            }
        }
        Plate(0,0,166,441,150,391,paint);
        Plate(0,76,166,441,2,391,new(.207f));
        Logo(new(0,77.35f,-29),true,129);
        Plate(0,0,179,440,151,13,paint);
        Plate(0,0,181,384,150,2,new(.09f));
        foreach(int side in new[]{-1,1})
        {
            // Slotted rack ears and swept tubular handles.
            float ear=side*231;
            foreach(int edgeSide in new[]{-1,1})Plate(ear+edgeSide*7.1f,0,170,5.8f,149,4,paint);
            foreach(var (v,h) in new[]{(-71,7),(-47,17),(0,12),(47,17),(71,7)})
                Plate(ear,v,170,9,h,4,paint);
            var grip=new Vector3[16];
            foreach(int sign in new[]{-1,1}){
                float v=sign*50;
                Disc(ear,v,176,7,6,black);
                grip[sign<0?0:15]=new(ear,v,173);
                for(int i=0;i<=6;i++){
                    var (a,b)=MathF.SinCos(MathF.PI*i/12);
                    grip[sign<0?1+i:14-i]=new(ear,sign*(40+10*b),210+10*a);
                }
                Screw(side*207,sign*68,180);
            }
            WireTube(grip,4.5f,20,new(.645f));
            for(int j=0;j<13;j++)Plate(side*(78+j*9.15f),-52,187,6.8f,50,6,new(.119f));
        }
        for(int i=-20;i<=20;i++)Plate(i*9,70,187,6,12,6,paint);
        foreach(int i in new[]{-1,1})Screw(i*66,69,188);
        for(int i=0;i<4;i++)
        {
            var p=LLStud(i);float u=p.X,v=p.Y;
            bool pos=i<2;
            Plate(u,v,189,25,16,10,black);
            Plate(u,v,193,20,16,4,new(.729f,.658f,.518f));
            Disc(u,v,196,7,3,nickel);
            Disc(u,v,202,6,6,new(.66f),6);
            Disc(u,v,p.Z-.2f,4,2,nickel,12);
            Disc(u,v,p.Z,2,.25f,edge,6);
            if(!open && !connected){
                Disc(u,v,209,7.75f,16,pos?red:black);
                Disc(u,v,210,6.8f,1,pos?red:edge);
            }
            float tag=pos?-181:181;
            Disc(tag,v,183,5,2,pos?red:white);
            Plate(tag,v,183.4f,6,1.3f,.5f,pos?white:black);
            if(pos)Plate(tag,v,183.4f,1.3f,6,.5f,white);
        }
        Logo(new(-12,40,181.4f),false,20);
        Label("CAN RS485",-184,39,182,3.3f,1,true);
        Label("BATTERY COMM",-184,-52,188,3.2f,1,true);
        foreach(int sign in new[]{-1,1}){
            float v=sign*34+4;
            Plate(-205,v,185,27,10,6,edge);
            Plate(-205,v,185.5f,22,7,1,black);
            for(int j=0;j<8;j++)Plate(-212+j*2,v-1,186,.85f,2,1,nickel);
        }
        Screw(201,-31,181);
        Disc(183,-33,188,5,2,nickel);
        Disc(183,-33,188.5f,4.5f,1,black);
        Plate(183,-31.5f,189,.65f,3,.6f,white);
        for(int i=0;i<3;i++)Plate(183,-33-i*1.15f,189,6-i*1.7f,.5f,.6f,white);
        Disc(-143,37,184,8.5f,3,nickel);
        Disc(-143,37,186,6,2,edge);
        Disc(-143,37,187,4.8f,1,on?green:nickel);
        Label("ON-OFF",-120,37,182,3);
        Plate(-142,-24,188,15,94,7,black);
        foreach(var (v,name) in new[]{(13,"RESET"),(-1,"RUN"),(-11,"ALM"),(-33,"SOC"),(-59,"ID")})
            Label(name,-123,v,188.6f,3);
        foreach(int v in new[]{13,-1,-11,-25,-31,-37,-43})Disc(-142,v,189,1.8f,2,
            v==13?edge:v==-11?new(.32f,.063f,.043f):on?green:new(.078f,.247f,.149f),10);
        Plate(-142,-59,189,10,17,1,blue);
        for(int i=0;i<6;i++)Plate(-142+i%2*2-1,-53-i*2.35f,190,5,1.3f,1,white);

        // The four-key LCD shows the model, state and a schematic battery icon.
        Plate(0,-15,185,94,63,4,black);
        Plate(0,-11,186,61,45,1,new(.022f,.052f,.104f));
        foreach(int v in new[]{8,-30})Plate(0,v,186.4f,57,6,.5f,on?blue:new(.057f,.153f,.22f));
        Label("LFP-51.2V100AH",0,8,186.8f,3,on?1:.44f);
        Label(on?"STANDBY":"OFF",-11,-3,186.8f,3,on?1:.43f);
        if(on){
            Label("51.2 V",-11,-14,186.8f,3.5f);
            Label("EG4 LL",0,-30,186.8f,3);
            Plate(18,-11,187,12,16,1,green);
            Plate(18,-2,187,5,2,1,nickel);
            Plate(18,-7,187.3f,10,6,.5f,edge);
        }
        for(int j=0;j<4;j++){
            Disc(-21+j*14,-39,186,3,1,edge);
            Disc(-21+j*14,-39,187,2,1,black);
        }
        Plate(111,13,185,46,47,4,white);
        Plate(111,6,185.6f,45,.85f,1,edge);
        Plate(99,20,186,16,24,1,edge);
        Plate((mask&1)==0?103:95,20,193,7,20,7,blue);
        Label("OFF",74,13,182,4);
        Label("ON",148,13,182,4);
        Label("DC",121,20,186,4,.32f);
        Label("51.2V 100AH",113,-20,182,4.5f);
        Label("5120WH",154,-20,182,4.5f);

        var scale=LLScale(spec);
        for(int i=first;i<Vertices.Count;i++){
            var a=Vertices[i];
            Vertices[i]=a with {Point=center+a.Point*scale,Normal=Vector3.Normalize(a.Normal/scale),Kind=11};
        }
    }
}
