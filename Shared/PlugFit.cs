namespace SolarEditor;

// Appliance cords are modeled as complete assemblies, separate from pole-by-pole
// board wiring. A service outlet's connector family stays fixed when a cord moves.
static class PlugFit
{
    public static bool Service(DeviceSpec s)=>s.Style is "rv-service" or "house-service";
    public static bool Hinged(DeviceSpec s)=>Service(s) || s.Style=="metered-box";
    public static string Family(BoardPart device,string port)
    {
        if(port=="PLUG")return device.Model switch {"ev-240"=>"14-50","rv-120"=>"TT-30","vornado-vh2" or "makita-bo4556"=>"1-15",_=>"5-15"};
        if(device.Model==HousePanel.Large)return "14-50";
        if(device.Model==HousePanel.TSlot)return "5-20";
        if(Service(device.Spec))return port switch {"OUTLET 3"=>"TT-30","OUTLET 4"=>"14-50",_=>"5-20"};
        return "5-15";
    }
    public static string Label(BoardPart device,string name)
    {
        if(name!="PLUG" && !name.StartsWith("OUTLET "))return name;
        var family=Family(device,name);
        return $"{name}  ·  {family}{(name=="PLUG"?"P":"R")}  ·  {(family=="14-50"?240:120)} V";
    }
    public static bool DirectOnly(BoardPart p)=>p.Model is WindowAir.Id or SplitAir.Id or "vornado-vh2";
    public static bool Matches(BoardPart appliance,BoardPart outletDevice,string name)
    {
        if(!name.StartsWith("OUTLET ") || !outletDevice.Spec.Ports.Contains(name) ||
            !appliance.Spec.Ports.Contains("PLUG"))return false;
        string family=Family(appliance,"PLUG"),socket=Family(outletDevice,name);
        if(DirectOnly(appliance) && outletDevice.Spec.Style=="extension")return false;
        return family==socket || family=="5-15" && socket=="5-20" || family=="1-15" && (socket is "5-15" or "5-20");
    }
}
partial record PowerBoard
{
    public string? Cord(BoardWire w)
    {
        if(w.From.Name=="PLUG" || w.From.Name.StartsWith("OUTLET "))
            return PlugFit.Family(Part(w.From.Device),w.From.Name);
        if(w.To is Jack other && (other.Name=="PLUG" || other.Name.StartsWith("OUTLET ")))
            return PlugFit.Family(Part(other.Device),other.Name);
        return null;
    }
    // A rendered multi-core cord includes several insulated conductors and the
    // outer jacket. These silhouette choices do not calculate wire ampacity.
    public float Jacket(BoardWire w)
    {
        string? family=Cord(w);
        if(family==null)return w.Radius;
        float estimate=family switch {"14-50"=>.010f,"TT-30"=>.008f,_=>.0045f};
        return Math.Max(estimate,w.Radius*(family=="14-50"?2.2f:1.75f));
    }
}

partial class Scene
{
    // Loose plug tips use the local cable tangent. Once seated only the
    // molded grip and strain relief remain visible outside the receptacle.
    void DrawLargePlug(Vector3 tip,Vector3 d,bool four,bool loose,float radius)
    {
        var u=Vector3.Normalize(Vector3.Cross(Math.Abs(d.Y)<.95f?Up:Vector3.UnitX,d));
        var v=Vector3.Cross(d,u);
        float face=four?.032f:.027f;
        var brass=new Vector3(.902f,.716f,.377f);
        var rubber=new Vector3(.071f,.076f,.082f);
        var ribs=new Vector3(.128f,.135f,.143f);
        void Disc(float from,float to,float r,Vector3 color)=>Beam(tip+d*from,tip+d*to,r,color,32);
        Disc(0,.004f,face,rubber);Disc(.004f,.034f,face-.002f,ribs);
        for(int k=0;k<5;k++)Disc(.006f+.0053f*k,.008f+.0053f*k,face-.001f,rubber);
        Disc(.034f,.04f,face-.005f,rubber);
        Disc(.04f,.046f,.017f,ribs);
        Disc(.046f,.071f,Math.Max(.010f,radius),rubber);
        for(int k=0;k<4;k++)Disc(.047f+k*.006f,.05f+k*.006f,Math.Max(.012f,radius+.002f),ribs);
        if(!loose)return;
        Disc(-.001f,0,face-.004f,Black);
        foreach(float sign in new[]{-1f,1f})
        {
            var axis=four?u:Vector3.Normalize(u-v*sign);
            var root=tip+sign*u*(four?.014f:.010f)-v*(four?0:.006f);
            Box(root-d*.0105f,axis,Vector3.Cross(d,axis),d,.0023f,.009f,.022f,brass,11);
        }
        if(four)Box(tip-v*.014f-d*.0105f,u,v,d,.0024f,.009f,.022f,brass,11);
        var earth=tip+v*(four?.015f:.0105f);
        Beam(earth,earth-d*.025f,.0038f,brass,16);
    }
}
