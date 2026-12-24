namespace SolarEditor;

// The DHM1B-2P dimension table groups 160 through 400 A at 74 × 164 × 108 mm
// (H1 85 mm). Smaller and larger frames use different envelopes. The current
// selector is a label for this simulated family, not an overcurrent trip curve.
static class Dihool
{
    const string Reference="https://www.dihool.net/detail_DHM1B-2P-Electric-Linear-Actuator/2504_457";
    const string FamilyPhoto="https://www.dihool.net/upload/20240722/202407221634304681.jpg";
    public const float Clearance=.0095f; // jacket radius, reserving space for the strain relief
    public static IEnumerable<DeviceSpec> All
    {
        get
        {
            foreach(int amps in new[]{250,160,200,225,300,350,400})
                yield return new($"dihool-dhm1b-400-{amps}",DeviceKind.Breaker,"DIHOOL Electric",
                    $"DHM1B-400 · {amps} A DC · 2P",74,164,108,"dhm1b",
                    ["DC IN +","DC IN -","DC OUT +","DC OUT -"],
                    $"Battery · {amps} A · 2P · common handle",Reference,
                    "DHM1B-2P dimensions. The photo shows the positive mark on the right. Input direction, contacts and markings are simulated. Current labels do not set a trip curve.",
                    Estimated:true,Photo:FamilyPhoto);
        }
    }

    // Physical millimetres from the backboard, independent of lever state.
    internal static Vector3 Contact(int index)
    {
        if((uint)index>=4)throw new ArgumentOutOfRangeException(nameof(index));
        return new(index%2==0?18.5f:-18.5f,index<2?65:-65,52);
    }
    internal static readonly Vector3 Pivot=new(-17.25f,-.6f,79);
    internal static readonly Vector3 TripPoint=new(8.4f,-39.4f,86.65f);
    internal static float Angle(bool on,int mask)=>(mask&1)!=0?0:on?-.48f:.48f;
    internal static Vector3 Handle(bool on,int mask)=>Pivot+Vector3.Transform(Vector3.UnitZ*28.5f,
        Matrix4x4.CreateRotationX(Angle(on,mask)));
    public static Vector3 Switch(BoardPart p)=>new Vector3(p.X,p.Y,0)+Handle(p.On,p.OffMask)*.001f;
    internal static Vector3 Button(int mask)=>TripPoint-Vector3.UnitZ*((mask&1)!=0?1.8f:0f);
    public static Vector3 Trip(BoardPart p)=>new Vector3(p.X,p.Y,0)+Button(p.OffMask)*.001f;
}

partial class Scene
{
    public static Vector3 DihoolTerminal(DeviceSpec spec,Vector3 center,int index)=>
        center+.001f*(Dihool.Contact(index)-Vector3.UnitZ*(spec.DepthMm*.5f));

    public void DrawDihool(DeviceSpec spec,Vector3 center,bool open,bool selected,bool on,bool connected=false,int mask=0)=>
        new DeviceMesh(this,spec,center,open,selected,on).DhmCase(mask);

    sealed partial class DeviceMesh
    {
        static readonly Vector3 DhmBrass=new(.859f,.653f,.311f);
        static readonly Vector3 DhmOn=new(.811f,.103f,.079f);
        static readonly Vector3 DhmOff=new(.025f,.401f,.30f);

        public void DhmCase(int mask)
        {
            bool tripped=(mask&1)!=0;
            float enamel=selected?.988f:.917f;

            // Dark phenolic rear case, rim and rebate between the mold halves.
            Housing(0,0,16.9f,74,162.2f,33.8f,.086f,2.4f);
            Housing(0,0,32.75f,73.9f,161.7f,3.5f,.137f,1.8f);
            Housing(0,0,34.8f,73.8f,161.5f,1.1f,.049f,1.5f);
            foreach(int j in new[]{-1,1})
            {
                Housing(0,j*80.5f,17,71.6f,3,31,.128f,.9f);
                Pad(0,j*80.85f,17.5f,1,2.2f,33,.057f);
                Pad(j*36.7f,0,29.9f,.4f,154,1.2f,.057f);
                Pad(j*36.7f,0,8,.43f,156,1.1f,.147f);
            }
            // White service cover with a continuous face and recessed shoulder screws.
            Housing(0,0,50.9f,73.94f,119.9f,31.9f,enamel*.913f,1.6f);
            Housing(0,0,65.8f,73.85f,96.6f,33.1f,enamel*.972f,1.8f);
            Housing(0,0,82.42f,73.82f,97,2.4f,enamel,1.36f);
            foreach(int j in new[]{-1,1})
            {
                Housing(0,j*54.25f,66,57.7f,11.3f,5.65f,enamel,1.3f);
                foreach(int side in new[]{-1,1})
                {
                    float x=side*32.76f;
                    Stud(x,j*52.5f,67.25f,3.97f,1.1f,.515f);
                    DhmFastener(x,j*52.5f,68.75f,3.17f);
                }
                // Narrow recessed hold-down between the two isolated chambers.
                Housing(0,j*70.8f,47.7f,11.7f,22,25,enamel*.913f,1.6f);
                Housing(0,j*70.7f,62.39f,7.16f,17,4.77f,.296f,3.6f);
                Stud(0,j*66.88f,64.94f,2.77f,.35f,.064f,16);
                DhmFastener(0,j*74.65f,66.37f,2.7f);
                Housing(0,j*61.4f,64.1f,9,3.5f,8.5f,enamel,1.15f);
                Housing(0,j*80.6f,63.3f,9.4f,2.5f,8.8f,enamel,1.04f);
            }
            for(int i=0;i<4;i++)DhmChannel(i,enamel);
            DhmLabel();
            DhmHandle(tripped,mask);
        }

        void DhmFastener(float x,float y,float z,float radius)
        {
            int first=scene.Vertices.Count;
            Stud(x,y,z-.56f,radius,1.96f,.74f);
            Stud(x,y,z,.8f*radius,.74f,.94f,12);
            for(int i=first;i<scene.Vertices.Count;i++)
            {
                var v=scene.Vertices[i];
                scene.Vertices[i]=v with {Color=v.Color*new Vector3(1,.831f,.508f),Kind=11};
            }
            var u=new Vector3(.884f,.468f,0);var v2=Vector3.Cross(Z,u);
            var p=Body(x,y,z+.06f);
            scene.Box(p,u,v2,Z,radius*.00122f,radius*.00027f,.00018f,new(.108f));
            scene.Box(p,u,v2,Z,radius*.00028f,radius*.00123f,.00018f,new(.091f));
        }

        void DhmChannel(int i,float enamel)
        {
            var jack=Dihool.Contact(i);
            float x=jack.X,s=Math.Sign(jack.Y);
            // A 23.6 mm clear passage surrounds the axial conductor at Z=52.
            // All molded cheeks and the hex screw stay outside the sleeve even
            // with all four wires attached. U-shaped guards lift for inspection.
            Pad(x,s*70.5f,36,24.9f,21.8f,2,.105f);
            foreach(int side in new[]{-1,1})
            {
                float a=x+side*14.96f;
                Housing(a,s*70.64f,49.95f,6.0f,21.6f,29.3f,enamel*.948f,1.29f);
                float lipEdge=open?10.49f:7.94f;
                float lipOuter=side*x<0?14.87f:18.335f;
                Housing(x+side*(lipOuter+lipEdge)/2,s*70.1f,66.33f,lipOuter-lipEdge,22.2f,4.7f,enamel,1.27f);
                if(!open)
                {
                    Pad(x+side*8.17f,s*72.14f,65.9f,.48f,15,3.7f,enamel*.841f);
                    for(int k=-1;k<=1;k+=2)
                        Pad(x+side*12.01f,s*74,49.1f+k*5,.37f,10.8f,1.2f,enamel*.9f);
                }
            }
            // The clamp shoe contacts the end of the conductor at the same point
            // used for picking. The recessed screw remains clear of the wire path.
            Plate(x,s*62.1f,46.95f,17.1f,4.2f,19.55f,DhmBrass);
            Plate(x,s*68.7f,37.5f,15.8f,17.4f,1.6f,DhmBrass*.752f);
            Stud(x,s*71.5f,38.8f,6.1f,.6f,.493f,16);
            Stud(x,s*71.5f,39.48f,5.46f,.89f,.76f,6);
            Stud(x,s*71.5f,39.74f,3.1f,.43f,.093f,6);
            Stud(x,s*71.5f,39.81f,2.27f,.23f,.214f,6);
            var tip=Body(x,s*65,52);
            var edge=tip-Y*(s*.0008f);
            foreach(int k in new[]{-1,1})
            {
                var normal=Vector3.Normalize(Y*s+Z*(k*.2f));
                var ledge=edge+Z*(k*.004f);
                scene.Quad(ledge-X*.0079f,ledge,tip,tip-X*.0079f,normal,DhmBrass,11);
                scene.Quad(ledge,ledge+X*.0079f,tip+X*.0079f,tip,normal,DhmBrass,11);
            }
            // Molded pole numbers follow the reference's left-to-right 1/3,
            // 2/4 scheme. Polarity is the simulation's chosen arrangement.
            var number=(i switch{0=>"3",1=>"1",2=>"4",_=>"2"});
            Print(number,x+.18f,s*52.2f,68.97f,4.15f,.479f);
            Print(number,x,s*52.2f+.13f,69.13f,4.15f,.972f);
            Stud(x,s*57.23f,69.02f,1.95f,.33f,.14f,16);
            Stud(x,s*57.23f,69.15f,1.59f,.2f,.858f,16);
            Print(x>0?"+":"-",x,s*57.23f,69.27f,2.38f,.076f);
        }
        void DhmPrint(string text,float x,float y,float z,float width,float height,float gray=.096f)
        {
            // Condensed factory markings are printed directly on the housing.
            int begin=scene.Vertices.Count;
            var p=Body(x,y,z);
            Legend(text,p,height*Mm,gray);
            float xScale=width*7/(height*(text.Length*6-1));
            for(int j=begin;j<scene.Vertices.Count;j++)
            {
                var v=scene.Vertices[j];
                scene.Vertices[j]=v with {Point=v.Point with {X=p.X+(v.Point.X-p.X)*xScale}};
            }
        }

        void DhmLabel()
        {
            string current=spec.Id[(spec.Id.LastIndexOf('-')+1)..]+"A";
            Plate(0,36.5f,83.84f,63,6.6f,.39f,SafetyYellow);
            DhmPrint("RESET", -25.66f,36.5f,84.18f,8.4f,2.05f);
            DhmPrint("AFTER A TRIP PUSH THE HANDLE DOWN",4.8f,37.91f,84.18f,47.45f,1.87f);
            DhmPrint("THEN PUSH UP TO SWITCH ON",4.8f,35.23f,84.18f,37.5f,1.87f);

            // The photographed nameplate identifies the frame. Manufacturer
            // revisions disagree on interrupt and withstand ratings, so leave
            // those off the simulated print instead of asserting a certification.
            Housing(15,-.5f,83.89f,37,55,.52f,.727f,.68f);
            Housing(15,-.5f,84.17f,36.5f,54.6f,.34f,.896f,.43f);
            Pad(8,22,84.46f,21.55f,5.65f,.22f,.214f);
            DhmPrint("DIHOOL",8,22,84.71f,18.85f,3.57f,.976f);
            DhmPrint("ELECTRIC",25.74f,21.29f,84.56f,11.44f,1.92f);
            DhmPrint("DHM1B-400",15,16.03f,84.6f,30.5f,3.57f,.18f);
            Housing(8,10.16f,84.45f,21.95f,5.68f,.27f,.211f,.77f);
            DhmPrint(current,8,10.16f,84.7f,12.7f,3.73f,.986f);
            Housing(26.19f,10.16f,84.44f,8.16f,5.31f,.21f,.272f,.91f);
            Housing(26.19f,10.16f,84.59f,7.57f,4.83f,.2f,.897f,.725f);
            DhmPrint("DC",26.19f,10.16f,84.84f,5.6f,3.43f);
            Pad(15,6.17f,84.53f,34,.28f,.18f,.225f);
            string[] keys=["IN","POLES","TYPE","CURVE","FRAME","MOUNT"];
            string[] values=[current,"2P","DC MCCB","A","400","PANEL"];
            for(int j=0;j<keys.Length;j++)
            {
                float y=3.5f-j*3.73f;
                DhmPrint(keys[j],-.96f+keys[j].Length*.671f,y,84.51f,keys[j].Length*1.342f,1.98f,.223f);
                DhmPrint(values[j],30.4f-values[j].Length*.869f,y,84.51f,values[j].Length*1.738f,2.33f,.184f);
            }
            Pad(15,-18.07f,84.48f,34,.24f,.18f,.204f);
            DhmPrint("IEC 60947-2",15,-20.87f,84.54f,23.53f,2.17f,.259f);
            DhmPrint("DHM1B",6,-25.1f,84.52f,11.19f,1.94f,.325f);
            DhmPrint("DC   2P",24.16f,-25.1f,84.52f,12.1f,1.94f,.325f);

            var button=Dihool.TripPoint;
            Stud(button.X,button.Y,84.21f,3.61f,.76f,.262f,24);
            Stud(button.X,button.Y,84.47f,3.28f,.46f,.067f,24);
            Housing(20,button.Y,83.95f,10,4.4f,.56f,.768f,.46f);
            Housing(20,button.Y,84.21f,9.45f,3.96f,.25f,.942f,.33f);
            DhmPrint("TEST",20,button.Y,84.52f,7.64f,2.47f,.51f);
        }

        void DhmHandle(bool tripped,int mask)
        {
            var button=Dihool.Button(mask);
            float top=button.Z;
            int first=scene.Vertices.Count;
            Stud(button.X,button.Y,top-.17f,3.1f,top-84.1f,.831f,24);
            Stud(button.X,button.Y,top,2.93f,.31f,.958f,24);
            for(int i=first;i<scene.Vertices.Count;i++){
                var v=scene.Vertices[i];
                scene.Vertices[i]=v with {Color=v.Color*new Vector3(.983f,.222f,.117f),Kind=11};
            }

            float x=Dihool.Pivot.X;
            Housing(x,-1.26f,84.26f,22.26f,50,1.37f,.68f,.95f);
            Housing(x,-1.26f,84.9f,21.66f,49.4f,.91f,.956f,.8f);
            Housing(x,-1.26f,85.47f,15.03f,36.92f,.84f,.227f,.94f);
            Housing(x,-1.26f,85.91f,14.15f,36.1f,.58f,.066f,.86f);
            DhmPrint("ON",x,20.15f,85.55f,7.2f,3.15f,.524f);
            DhmPrint("OFF",x,-22.08f,85.55f,8.1f,2.91f,.524f);
            if(!on||tripped){
                Plate(x,10.09f,86.43f,12.92f,11,.57f,DhmOff);
                DhmPrint("OFF",x,10.09f,86.89f,9.82f,3.61f,.932f);
            }
            if(on||tripped){
                Plate(x,-12.01f,86.43f,12.92f,11.17f,.57f,DhmOn);
                DhmPrint("ON",x,-12.01f,86.89f,8.19f,3.76f,.971f);
            }
            // A single rigid handle rotates both poles about a shared axle.
            // The trip detent is between the latched ON and OFF positions.
            var pivot=Dihool.Pivot;
            int moving=scene.Vertices.Count;
            Pad(x,pivot.Y,92.8f,12.71f,8.61f,16.8f,.114f);
            Housing(x,pivot.Y,102.9f,13.12f,9.48f,9.16f,.091f,1.16f);
            Housing(x,pivot.Y,107.38f,12.31f,8.82f,.23f,.156f,1.04f);
            for(int k=-1;k<=1;k++)Pad(x,pivot.Y+2.09f*k,107.59f,9.49f,.42f,.23f,.228f);
            foreach(int side in new[]{-1,1})
                for(int k=0;k<4;k++)
                    Pad(x,pivot.Y+side*4.71f,100.51f+k*1.62f,11.36f,.36f,.57f,.174f);
            Hinge(moving,Body(pivot.X,pivot.Y,pivot.Z),Matrix4x4.CreateRotationX(Dihool.Angle(on,mask)));
        }
    }
}
