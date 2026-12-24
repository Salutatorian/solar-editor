namespace SolarEditor;

// The two factory housings use the published W×H×D. Their vertical separation,
// line set and control placement are for the single movable board assembly.
static class SplitAir
{
    public const string Id="zone-air-9k";
    public const float Watts=692;
    public static readonly DeviceSpec Spec=new(Id,DeviceKind.Appliance,"Zone Air","ZDIY-MK1 · mini-split air conditioner",
        927.1f,942,304.8f,"appliance",["PLUG"],"9,000 BTU/h · 115 V · estimated 692 W cooling input",
        "https://zone-air.com/spec-sheets/zone-air-9k-btu-115v-mini-split-spec-sheet.pdf",
        "ZDIY-MK1-9I and 9O move together. Optional 6 ft cord. Cooling input estimated from EER2 13. Heating capacity 9,400 BTU/h. Demand and display are simulated.",
        Estimated:true,Photo:"https://zone-air.com/products/zone-9k-btu-115v-mini-split/");
    public static readonly Vector3 End=new(442,-337,143),Switch=new(365,309,41);
}

partial class Scene
{
    sealed partial class DeviceMesh
    {
        public void SplitSystem(AirControl climate)
        {
            var shell=new Vector3(.955f,.967f,.975f);
            var lip=new Vector3(.855f,.875f,.895f);
            var dark=new Vector3(.10f,.132f,.166f);
            var blue=new Vector3(.049f,.367f,.664f);
            // Sweep the rounded fascia along the wall unit. The recessed outlet
            // stays open between the two end caps when the vane swings down.
            void Fascia(float x,float half,Vector3 color,params (float Y,float Z)[] outline)
            {
                var end=half*X;
                var root=new Vector3(x,outline.Average(t=>t.Y),outline.Average(t=>t.Z));
                for(int i=0;i<outline.Length;i++)
                {
                    var p=outline[i];var q=outline[(i+1)%outline.Length];
                    var a=new Vector3(x,p.Y,p.Z);var b=new Vector3(x,q.Y,q.Z);
                    var n=Vector3.Normalize(Vector3.Cross(X,b-a));
                    scene.Quad(a-end,a+end,b+end,b-end,n,color,11);
                    scene.Quad(a+end,root+end,b+end,b+end,X,color,11);
                    scene.Quad(a-end,b-end,root-end,root-end,-X,color,11);
                }
            }
            Fascia(0,458,lip,(168,-145),(166.2f,-76),(176,-49),(204,-36),(281,-23),(447,-18),(471,-29),(471,-152.4f));
            Fascia(0,455,shell,(238,-25),(242,20),(248,34),(256,39),(295,41.275f),(378,41),(431,37),(450,33),(461,26),(467,15),(471,-23),(471,-42));
            foreach(int sign in new[]{-1,1})
            {
                Fascia(sign*444.55f,19,shell,(166.2f,-82),(173,-51),(201,-6),(236,24),(251,33),(304,37),(404,35),(444,29),(463,18),(469,-35),(469,-149),(171,-149));
                Slab(sign*426,214,1,5,44,36,lip);
            }
            Slab(0,470,-89,856,1.4f,93,dark);
            for(int j=-39;j<=39;j++)Slab(j*10.8f,470.5f,-89,2,1,94,lip);
            for(int j=0;j<3;j++)Slab(0,470.5f,-122+j*33,860,1,3,shell);
            Slab(0,217,-22,852,56,12,dark);
            for(int j=-18;j<=18;j++)Slab(j*23,218,-4,2,45,24,Steel);
            var (s,c)=MathF.SinCos(on?1.22f:.41f);
            var axis=c*Y+s*Z;
            scene.Box(new Vector3(0,186,1)+axis*28,X,axis,c*Z-s*Y,839,57,5,shell,11);
            Slab(0,242,25,847,2.4f,4,Steel);
            Legend("ZONE",new(0,275,41.3f),13,.32f);
            Slab(0,264,41,44,1.8f,1,blue);
            if(on)
            {
                AcSetpoint(climate.TargetF,new(304,310,41.86f),2.38f,new(.212f,.348f,.44f));
                Disc(new(329,319,42),2.26f,.85f,Graphite,12);
                Disc(new(329,319,42.2f),1.1f,.5f,shell,12);
                Legend("F",new(336.9f,315.1f,41.87f),11,.283f);
                Legend(climate.Mode.ToString().ToUpperInvariant(),new(304,285.2f,41.7f),8.4f,.31f);
            }
            var key=SplitAir.Switch;
            Disc(key+Z,12,2,lip);Disc(key+Z*1.5f,10,1,shell);
            Loop(key+2*Z,6,1,on?blue:Steel);
            Slab(key.X,key.Y+5,43.5f,2,9,1,on?blue:Steel);

            // Condenser. A square-to-round sheet metal pressing around the
            // opening leaves a real rotor cavity behind the raised wire guard.
            const float cx=-123,cy=-187;
            var fan=new Vector3(cx,cy,115);
            Slab(0,-196,-143,803,526,18,Steel);
            Slab(0,71,0,809.625f,14,292,shell);
            Slab(0,60,0,803,7,287,Steel);
            Slab(0,-432,-2,803,18,277,lip);
            Slab(-395,-185,-3,12,479,280,lip);
            Slab(396,-185,-3,13,479,280,lip);
            Slab(105,-185,-5,9,470,262,Aluminum);
            Slab(cx,cy,-79,525,470,66,dark);
            for(int j=-28;j<=28;j++)Slab(cx+j*8,cy,-44,2,454,3,new(.205f,.243f,.264f));
            for(int j=-12;j<=12;j++)Slab(-401.6f,cy+16*j,-25,2,10,181,dark);
            Slab(-364,cy,103,74,452,24,shell);
            Slab(100,cy,103,8,452,24,shell);
            Slab(-148,48,103,508,22,24,shell);
            Slab(-148,-418,103,508,14,24,shell);
            Vector3 Direction(int n){var (a,b)=MathF.SinCos(MathF.Tau*n/96);return b*X+a*Y;}
            Vector3 Edge(Vector3 v)=>fan+v*(224/MathF.Max(Math.Abs(v.X),Math.Abs(v.Y)));
            for(int i=0;i<96;i++)
            {
                var u=Direction(i);var v=Direction(i+1);
                var a=fan+212*u;var b=fan+212*v;
                scene.Quad(a,Edge(u),Edge(v),b,Z,shell,11);
                scene.Quad(a,b,b-Z*51,a-Z*51,-u,lip,11);
            }
            Loop(fan,215,4,lip);
            for(int i=0;i<19;i++)Loop(fan+Z*18,40+9.6f*i,1.75f,shell);
            for(int i=0;i<12;i++)
            {
                var radial=Direction(8*i+2);
                Cable(2.8f,lip,fan+radial*39+Z*20,fan+radial*206+Z*20,fan+radial*221);
            }
            Disc(fan+Z*26,49,48,lip,48);
            Disc(fan+Z*28,44,3,shell,48);
            Loop(fan+Z*28,37,1.5f,Aluminum);
            for(int i=0;i<4;i++)Disc(fan+Direction(i*24+12)*31+Z*30,3,2,Steel,10);

            // Controller bay, folded flanges, mounting feet and service valves.
            Slab(253,cy,108,294,474,28,shell);
            Slab(112,cy,123,2,472,2,Steel);
            Slab(386,cy,123,2,472,2,Steel);
            Slab(250,-49,123,194,79,3,lip);
            Slab(250,-49,125,191,76,2,shell);
            Legend("ZONE",new(251,-43,127),31,.225f);
            Slab(250,-71,127,120,4,1,blue);
            for(int i=0;i<6;i++)
            {
                Slab(249,-235-i*22,122,187,6,4,Steel);
                Slab(249,-232-i*22,125,189,5,7,lip);
            }
            foreach(float x in new[]{-389f,96,124,375})
            foreach(float y in new[]{32f,-405})
            {
                var p=new Vector3(x,y,x>110?125:118);
                Disc(p,4.6f,5,Steel,8);Slab(x,y,p.Z+.4f,5,1,1,Graphite);
            }
            foreach(int k in new[]{-1,1})
            {
                Slab(260*k,-452,-2,68,22,272,Steel);
                Slab(260*k,-467,-1,95,8,295,Aluminum);
                Slab(260*k,-457,93,42,6,54,Rubber);
            }
            Slab(415,-131,-17,27,197,143,lip);
            var brass=new Vector3(.75f,.56f,.29f);
            for(int i=0;i<2;i++)
            {
                float x=435+18*i,y=-303+i*42,z=-104+i*32;
                Cable(8,lip,new(376,196,z),new(x-15,147,z),new(x,108,z),new(x,y+21,z),new(x-15,y,z),new(394,y,z));
                scene.Beam(new(401,y,z),new(433,y,z),12,brass,6);
                scene.Beam(new(416,y,z),new(416,y,z+30),10,brass,6);
            }
            Cable(5,Rubber,new(400,-337,56),new(428,-337,56),new(440,-337,63),new(442,-337,83),SplitAir.End);
            scene.Beam(new(401,-337,56),new(424,-337,56),10,Graphite,12);
        }
    }
}
