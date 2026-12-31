namespace SolarEditor;

sealed partial class BoardSession
{
    public EnergyReading? Meter;
    public readonly Dictionary<int,int> DisplayPages=[];
    public bool Switched { get;private set; }
    public int Lifting { get;private set; }
    public static bool IsHybrid(BoardPart p)=>p.Model is "inv-eg4-6000xp" or "inv-eg4-12kpv" or "inv-eg4-18kpv";
    public static bool HasSwitch(BoardPart p)=>p.Spec.Kind is DeviceKind.Inverter or DeviceKind.Battery or DeviceKind.Breaker ||
        PlugFit.Hinged(p.Spec) || HousePanel.IsPanel(p) || p.Spec.Style is "portable-box" or "appliance" or "pv-box" || p.Model is "load" or "ac-load" or "appliance";

    // Locations follow the actual face coordinates. A click operates the control.
    // A drag on the same spot still moves the enclosure.
    public record struct Control(int Device,int Bit,string Name,Vector3 At,float Radius,AirAction? Air=null,int EditSpace=0);
    public static IEnumerable<Control> Controls(BoardPart p)
    {
        var spec=p.Spec;
        Vector3 size=new Vector3(spec.WidthMm,spec.HeightMm,spec.DepthMm)*.001f;
        Control Key(int bit,string name,float x,float y,float z,float r)=>
            new(p.Id,bit,name,p.Center+new Vector3(x,y,z)*size,r);
        Control Mm(int bit,string name,float x,float y,float z,float r)=>
            new(p.Id,bit,name,new Vector3(p.X+x*.001f,p.Y+y*.001f,z*.001f),r);
        string[] keyNames=["Home","Previous page","Next page","Enter"];
        if(HousePanel.IsPanel(p))
        {
            if(!p.Interior)yield return new(p.Id,-7,p.Open?"Close panel door":"Open panel door",HousePanel.Latch(p),.021f);
            if(!p.Open)yield break;
            yield return new(p.Id,-1,"Main · 100 A  ·  "+(p.On?"On":"Off"),HousePanel.Switch(p,0),.018f);
            foreach(var c in p.Circuits??[])
                yield return new(p.Id,c.Slot-1,c.Label,HousePanel.Switch(p,c.Slot),.011f);
            yield break;
        }
        if(spec.Style=="eg4ll")
        {
            yield return Key(-1,"Battery power",-.296f,.239f,.416f,.011f);
            yield return Key(0,"Internal breaker",.206f,.129f,.43f,.014f);
            for(int i=0;i<4;i++)yield return Key(-2-i,keyNames[i],(i-1.5f)*.029f,-.252f,.418f,.006f);
        }
        if(IsHybrid(p))
        {
            bool xp=p.Model=="inv-eg4-6000xp",small=p.Model=="inv-eg4-12kpv";
            for(int i=0;i<4;i++)yield return Key(-2-i,keyNames[i],(xp?0:-.012f)+(i-1.5f)*(xp?.045f:.046f),xp?.17f:small?.023f:.1064f,.496f,.009f);
            if(xp)yield return Key(2,"PV disconnect",.524f,-.13f,.018f,.019f);
            else yield return Key(2,"PV disconnect",-.496f,small?-.03f:.068f,.17f,.022f);
            if(!p.Open)yield break;
            if(xp)
            {
                yield return Key(0,"Battery breaker",-.133f,-.255f,.295f,.022f);
                yield return Key(1,"Load breaker",.086f,-.29f,.33f,.016f);
                yield return Key(3,"Grid switch · no grid supply",.166f,-.29f,.33f,.016f);
                yield return Key(4,"Generator switch · no generator supply",.246f,-.29f,.33f,.016f);
            }
            else
            {
                yield return Key(0,"Battery breaker",small?-.023f:-.044f,small?-.187f:-.103f,.248f,.02f);
                if(small)yield return Key(4,"Generator switch · no generator supply",.202f,-.24f,.323f,.023f);
                yield return Key(1,"Load breaker",small?.297f:.218f,small?-.240f:-.103f,small?.323f:.247f,.024f);
            }
        }
        if(PlugFit.Service(spec) && p.Open)
        {
            for(int bit=-1;bit<4;bit++)yield return new Control(p.Id,bit,bit<0?"AC main":PlugFit.Label(p,"OUTLET "+(bit+1)),ServicePanels.Switch(p,bit),.011f);
        }
        if(spec.Style=="portable-box")yield return Key(-1,"AC main",-.284f,p.On?-.069f:-.105f,.423f,.012f);
        if(spec.Style=="metered-box" && p.Open)
        {
            yield return Mm(-1,"AC main",-28.5f,p.On?35:19,122,20e-3f);
            for(int i=0;i<4;i++)yield return Mm(i,"Outlet "+(i+1),10.5f+26*i,(p.OffMask&(1<<i))==0?35:19,120,.012f);
        }
        if(spec.Style=="pv-box")yield return new Control(p.Id,-7,p.Open?"Close combiner door":"Open combiner door",SixStringCombiner.Latch(p),.012f);
        if(spec.Style=="pv-box" && p.Open)
            yield return new Control(p.Id,-1,"PV combiner main",SixStringCombiner.Switch(p),.014f);
        if(spec.Style=="dhm1b")
        {
            yield return new Control(p.Id,-1,p.HoverName(),Dihool.Switch(p),.009f);
            yield return new Control(p.Id,-6,"Push to trip · both poles",Dihool.Trip(p),.005f);
            yield break;
        }
        if(spec.Kind==DeviceKind.Breaker)
        {
            if(p.Model.StartsWith("schneider-a9n616"))yield return Mm(-1,"PV breaker",0,p.On?-15:-26,72,.016f);
            else yield return Key(-1,p.HoverName(),0,0,.48f,.021f);
        }
        Control Local(int bit,string name,Vector3 at,float radius,AirAction? air=null)=>new(p.Id,bit,name,p.Center+.001f*at,radius,air);
        if(p.Model==WindowAir.Id)
        {
            yield return Local(-8,"Lower temperature",WindowAir.Colder,.0083f,AirAction.Colder);
            yield return Local(-9,"Raise temperature",WindowAir.Warmer,.0083f,AirAction.Warmer);
            yield return Local(-10,"Mode",WindowAir.Mode,.0124f,AirAction.Mode);
            yield return Local(-11,"Fan speed",WindowAir.Fan,.0124f,AirAction.Fan);
        }
        if(p.Model=="vornado-vh2")yield return Local(0,"Heat setting",Workshop.HeatSwitch,.013f);
        if(spec.Style=="appliance")yield return p.Model switch {
            WindowAir.Id=>Local(-1,"Window AC power",WindowAir.Switch,.013f),
            SplitAir.Id=>Local(-1,"Mini-split power",SplitAir.Switch,.017f),
            "vornado-vh2"=>Local(-1,"Heater power",Workshop.HeaterSwitch,.013f),
            "makita-bo4556"=>Local(-1,"Sander power",Workshop.ToolSwitch,.011f),
            "airking-9212"=>Mm(-1,"Fan power",0,30,186,.035f),
            "panasonic-sn67ks"=>Mm(-1,"Microwave power",234,-44,399,.024f),
            "mac-mini-m4"=>Mm(-1,"Computer power",20,2,127,.012f),
            "rv-120"=>Mm(-1,"TT-30 demand",0,0,69,.018f),
            "ev-240" or "lectron-l1-j1772"=>Mm(-1,"Vehicle demand",-52,23,81,.017f),
            "hamilton-41065"=>Mm(-1,"Kettle power",67,-70,90,.015f),
            _=>Key(-1,"Power",0,0,.45f,.02f)};
    }
    bool WindowPowered(BoardPart part)=>part.On && Meter?.Powered.Contains(part.Id)==true;

    // The arrow keys are only 16.6 mm apart. Intersect the actual face so a
    // side view, or a zoomed-out click on Timer, cannot toggle a nearby switch.
    Control? WindowKeyAt(BoardPart part,Vector2 at)
    {
        float z=part.Center.Z+WindowAir.Switch.Z*.001f;
        if(Camera.Eye.Z<=z)return null;
        var hit=PointAt(at,z);
        foreach(var key in Controls(part))
            if(Math.Abs(hit.X-key.At.X)<=key.Radius && Math.Abs(hit.Y-key.At.Y)<=.00745f)
                return key.Air==null || WindowPowered(part)?key:null;
        return null;
    }
    public Control? SwitchAt(Vector2 at)
    {
        int id=CaseAt(at);
        if(id==0 && Visible.Parts.FirstOrDefault(p=>IsHybrid(p) && Controls(p).Any(k=>k.Bit==2 && Vector2.Distance(at,Projected(k.At))<11)) is BoardPart xp)id=xp.Id;
        if(id==0)return null;
        var part=Visible.Part(id);
        if(HousePanel.IsPanel(part))return HouseControlAt(part,at);
        if(part.Model==WindowAir.Id)return WindowKeyAt(part,at);
        Control? best=null;float near=float.PositiveInfinity;
        foreach(var key in Controls(part))
        {
            var pos=Projected(key.At);
            float radius=Math.Max(4,Vector2.Distance(pos,Projected(key.At+Vector3.UnitY*key.Radius)));
            var dist=Vector2.Distance(at,pos);
            if(dist<near && dist<=radius){near=dist;best=key;}
        }
        return best;
    }
    void Press(Control key)
    {
        if(key.EditSpace>0)
        {
            SelectHouseSlot(key.Device,key.EditSpace);
            return;
        }
        if(key.Air is AirAction change)
        {
            if(WindowPowered(Board.Part(key.Device)))
            {
                Select(key.Device);
                Switched=ChangeAir(key.Device,change);
            }
            return;
        }
        if(key.Bit==-7)
        {
            var p=Board.Part(key.Device);
            Select(p.Id);
            Switched=Commit(Board.Replace(p with {Open=!p.Open}));
            return;
        }
        if(key.Bit==-6)
        {
            var p=Board.Part(key.Device);
            Select(p.Id);
            if(p.On)Switched=Commit(Board.Replace(p with {On=false,OffMask=1}));
            Message=p.On?"Tripped · click the handle to reset to OFF.":"The battery breaker is already open.";
            return;
        }
        if(key.Bit>=-1){Switched=Toggle(key.Device,key.Bit);return;}
        Select(key.Device);
        int current=DisplayPages.GetValueOrDefault(key.Device);
        DisplayPages[key.Device]=key.Bit switch {-2=>0,-3=>(current+2)%3,_=>(current+1)%3};
        Switched=true;
    }
    Jack? OpenOutlet(Vector2 at)
    {
        if(draft?.From.Name!="PLUG")return null;
        float closest=float.PositiveInfinity;
        Jack? match=null;
        foreach(var p in Board.Parts.Where(p=>!p.Open && PlugFit.Hinged(p.Spec)))
        for(int n=1;n<=4;n++)
        {
            Jack outlet=new(p.Id,"OUTLET "+n);
            var pos=Board.Pin(outlet);
            float reach=Math.Max(11,Vector2.Distance(Projected(pos),Projected(pos+Vector3.UnitX*.027f)));
            float distance=Vector2.Distance(Projected(pos),at);
            if(distance<=reach && distance<closest)
            {
                closest=distance;
                match=outlet;
            }
        }
        if(match is Jack target && (Board.At(target)==null || Board.At(target)==draft) &&
            PlugFit.Matches(Board.Part(draft.From.Device),Board.Part(target.Device),target.Name))Lifting=target.Device;
        return match;
    }
}
