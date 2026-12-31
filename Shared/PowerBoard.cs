using System.Text.Json.Serialization;

namespace SolarEditor;

static class EquipmentCatalog
{
    public static readonly DeviceSpec[] All = InverterCatalog.All.Concat(Dihool.All).Concat(SixStringCombiner.All).Concat(HousePanel.All).Concat(ServicePanels.All).Concat(StorageCatalog.All).Concat(Examples()).Concat(Appliances.All.Select(d=>d with {Kind=DeviceKind.Appliance})).Concat(BatteryBays.All()).ToArray();
    static readonly Dictionary<string,DeviceSpec> index=All.ToDictionary(d=>d.Id);
    public static DeviceSpec Find(string key)=>key.StartsWith("way:",StringComparison.Ordinal)?Wireways.Spec(key):index.TryGetValue(key,out var item)?item:
        throw new InvalidDataException("Unknown equipment model: "+key);

    static IEnumerable<DeviceSpec> Examples()
    {
        DeviceSpec Generic(string id,DeviceKind kind,string name,float w,float h,float d,string style,params string[] ports)=>
            new(id,kind,"Generic",name,w,h,d,style,ports,"Illustrative hardware","","Simulated terminals and dimensions. No electrical rating.",true);
        yield return Generic("string",DeviceKind.Feed,"Solar string · remote pair",110,92,55,"feed","PV+","PV-");
        yield return new("distribution-4-meter",DeviceKind.Feed,"Generic","Portable distribution box · meter + 4 outlets",
            260,450,135,"metered-box",["AC IN L","AC IN N","AC IN PE","OUTLET 1","OUTLET 2","OUTLET 3","OUTLET 4"],
            "Handled enclosure · 4 covered outlets · visual meter","",
            "Based on a photo. Dimensions, input layout and controls are illustrative. Add a plug-in appliance to try an outlet. Outlet ratings are unverified. The meter shows simulated AC demand.",true);
        foreach(int n in new[]{2,3,4,6,8,12})
        {
            var ports=Enumerable.Range(1,n).SelectMany(i=>new[]{$"PV{i}+",$"PV{i}-"}).Concat(["DC OUT +","DC OUT -"]).ToArray();
            yield return Generic("combiner-"+n,DeviceKind.Feed,$"PV combiner · {n} in / 1 out",Math.Max(245,48*n+95),245,110,"combiner",ports);
        }
        yield return Generic("pv-isolator",DeviceKind.Breaker,"PV disconnect · 2 pole",55,93,72,"din","DC IN +","DC IN -","DC OUT +","DC OUT -");
        yield return Generic("battery-switch",DeviceKind.Breaker,"Battery disconnect · 2 pole",95,140,82,"din","DC IN +","DC IN -","DC OUT +","DC OUT -");
        foreach(string type in new[]{"Grid","Generator","Load"})
            yield return Generic(type.ToLowerInvariant(),DeviceKind.Feed,type+" · split phase",180,135,68,"feed","L1","L2","N","PE");
        yield return Generic("ac-load",DeviceKind.Feed,"Load · single phase",115,100,68,"feed","L","N","PE");
        yield return Generic("appliance",DeviceKind.Feed,"Plug-in appliance",140,100,68,"feed","PLUG");
    }
    public static readonly string[] Templates=["Catalog","PV + AC","Dual PV + AC","Hybrid + battery"];
    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string,int),DeviceSpec> layouts=new();
    public static DeviceSpec WithTemplate(DeviceSpec spec,int layout)
    {
        if(layout==0)return spec;
        if(spec.Kind!=DeviceKind.Inverter || spec.Ports.Length!=0 || layout is <1 or >3)
            throw new InvalidDataException("Invalid simulated interface.");
        return layouts.GetOrAdd((spec.Id,layout),static (_,input)=>CreateLayout(input.spec,input.layout),(spec,layout));
    }
    static DeviceSpec CreateLayout(DeviceSpec spec,int layout)
    {
        string[] ports=layout switch {
            1=>["PV1+","PV1-","AC OUT L","AC OUT N","PE"],
            2=>["PV1+","PV1-","PV2+","PV2-","AC OUT L","AC OUT N","PE"],
            _=>["BAT+","BAT-","AC IN L","AC IN N","AC OUT L","AC OUT N","PV1+","PV1-","PV2+","PV2-","PE"]};
        return spec with {Ports=ports,Estimated=true,Notes="User-selected simulation. No model-specific terminal map."};
    }
}

partial record BoardPart(int Id,string Model,float X,float Y,bool Open=false,bool On=false,int Layout=0,int StringStart=0,int OffMask=0,int Rack=0,int Slot=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AirControl? Climate {get;init;}
    // Use the same catalog roles for labelling and terminal compatibility.
    public string BreakerRole()=>Model switch
    {
        "battery-switch"=>"Battery",
        _ when Model.StartsWith("dihool-")=>"Battery",
        "pv-isolator"=>"PV",
        _ when Model.StartsWith("midnite-mnedc") || Model.StartsWith("blue-sea-")=>"Battery",
        _ when Model.StartsWith("midnite-mnepv") || Model.StartsWith("schneider-a9n616")=>"PV",
        _ when Model.StartsWith("schneider-a9f")=>"AC",
        _=>""
    };
    public string HoverName()=>Model switch
    {
        "load"=>"Load · split-phase circuits or appliances",
        "ac-load"=>"Load · single-phase circuits or appliances",
        "battery-switch" or "pv-isolator"=>BreakerRole()+" disconnect · 2 pole",
        _ when Spec.Kind==DeviceKind.Breaker=>(BreakerRole()+" breaker").TrimStart()+" · "+Spec.Model,
        _=>Spec.Brand=="Generic"?Spec.Model:Spec.Brand+" "+Spec.Model
    };
    [JsonIgnore] public DeviceSpec Spec=>EquipmentCatalog.WithTemplate(EquipmentCatalog.Find(Model),Layout);
    [JsonIgnore] public Vector3 Center=>new(X,Y,Spec.DepthMm*.0005f);
    public Vector3 Pin(string name)
    {
        int i=Array.IndexOf(Spec.Ports,name);
        if(i<0)throw new InvalidDataException("Unknown device terminal.");
        return Scene.TerminalPoint(Spec,Center,i);
    }
    public bool Fits(float w,float h)=>MathF.Abs(X)+Spec.WidthMm*.0005f<=w*.5f+.0001f &&
        MathF.Abs(Y)+Spec.HeightMm*.0005f<=h*.5f+.0001f;
    public bool Overlaps(BoardPart b)=>Id!=b.Id && Rack!=b.Id && b.Rack!=Id && MathF.Abs(X-b.X)<(Spec.WidthMm+b.Spec.WidthMm)*.0005f-.0001f &&
        MathF.Abs(Y-b.Y)<(Spec.HeightMm+b.Spec.HeightMm)*.0005f-.0001f;
}
readonly record struct Jack(int Device,string Name);
readonly record struct Bend(float X,float Y,float Z)
{
    [JsonIgnore] public Vector3 Point=>new(X,Y,Z);
    public static Bend At(Vector3 v)=>new(v.X,v.Y,v.Z);
}
record BoardWire(Jack From,Jack? To,Bend Tip,Bend[] Via,float Area,float Limit=0,int Way=0,int BeforeWay=-1)
{
    [JsonIgnore] public int Split=>BeforeWay<0?Via.Length:Math.Min(BeforeWay,Via.Length);
    [JsonIgnore] public float Radius=>.001f*(MathF.Sqrt(Area/MathF.PI)+1.25f);
    public bool Has(Jack jack)=>From==jack || To==jack;
    public BoardWire Reverse()=>To is Jack to?this with {From=to,To=From,Via=Via.Reverse().ToArray(),Way=-Way,BeforeWay=Way==0?-1:Via.Length-Split}:this;
}
record BoardMount(float Width=2.4f,float Height=1.5f,float East=0,float Level=1.65f,float South=0,float Heading=180,int RoofId=0,int Edge=0)
{
    public (Vector3 Origin,Vector3 Normal) Pose(Project project)
    {
        if(RoofId!=0 && project.Roofs.Find(r=>r.Id==RoofId) is Roof roof)
        {
            var edges=Perimeter(roof);
            var (a,b)=edges[Edge%edges.Count];
            var outward=Vector3.Cross(b-a,Up).Normalized();
            var center=(a+b)*.5f;
            center.Y=Math.Max(Height/2+.02f,roof.Height-roof.Thickness-Height/2-.06f);
            return (center+outward*.022f,outward);
        }
        return(new(East,Level,South),Bearing(Heading));
    }
    public static List<(Vector3,Vector3)> Perimeter(Roof r)
    {
        var path=r.Outline is {Count:>2} ?
            r.PlanOutline().Select(v=>r.Origin+r.East*v.X+r.South*v.Y).ToList() :
            new List<Vector3>{r.Origin-r.East*r.Width/2+r.South*r.Depth/2,r.Origin+r.East*r.Width/2+r.South*r.Depth/2,
              r.Origin+r.East*r.Width/2-r.South*r.Depth/2,r.Origin-r.East*r.Width/2-r.South*r.Depth/2};
        float winding=0;
        for(int i=0;i<path.Count;i++)winding+=Vector3.Cross(path[i]-r.Origin,path[(i+1)%path.Count]-r.Origin).Y;
        if(winding<0)path.Reverse();
        var edges=new List<(Vector3,Vector3)>();
        for(int i=0;i<path.Count;i++)edges.Add((path[i],path[(i+1)%path.Count]));
        return edges;
    }
}

partial record PowerBoard(BoardMount Mount,BoardPart[] Parts,BoardWire[] Wires)
{
    public IEnumerable<Vector3> Corners(Project site)
    {
        var (origin,normal)=Mount.Pose(site);
        var right=Vector3.Cross(Up,normal);
        float depth=Parts.Select(d=>d.Spec.DepthMm*.001f).DefaultIfEmpty().Max();
        foreach(float x in new[]{-.5f,.5f})foreach(float y in new[]{-.5f,.5f})
        {
            var edge=origin+right*(Mount.Width*x)+Up*(Mount.Height*y);
            yield return edge;
            yield return edge+normal*depth;
        }
    }
    public BoardPart Part(int id)=>Parts.FirstOrDefault(d=>d.Id==id)??throw new InvalidDataException("Missing device.");
    public Vector3 Pin(Jack port)=>Part(port.Device).Pin(port.Name);
    public BoardWire? At(Jack jack)=>Wires.FirstOrDefault(w=>w.Has(jack));
    public PowerBoard Replace(BoardPart item)=>this with {Parts=Parts.Select(p=>p.Id==item.Id?item:
        p.Rack==item.Id?BatteryBays.At(p,item,p.Slot):p).ToArray()};
    public PowerBoard Remove(int id)=>this with {Parts=Parts.Where(d=>d.Id!=id).Select(d=>d.Rack==id?d with {Rack=0,Slot=0}:
            d.PanelId==id?d with {PanelId=0,CircuitSlot=0}:d).ToArray(),
        Energy=Energy==null?null:Energy with {
            HouseTrips=HousePanel.ClearTrips(Energy,id),
            Cycles=Energy.WithoutCycle(id),
            StoredWh=Energy.StoredWh.Where(v=>v.Key!=id).ToDictionary(),
            Rooms=Energy.Rooms?.Where(v=>v.Key!=id).ToDictionary()},
        Wires=Wires.Where(w=>w.From.Device!=id && w.To?.Device!=id).Select(w=>Math.Abs(w.Way)==id?w with {Way=0,BeforeWay=-1}:w).ToArray()};

    public string? Issue()
    {
        if(Mount==null || Parts==null || Wires==null || Mount.Width is <.1f or >50 || Mount.Height is <.1f or >50 ||
           Mount.Edge<0 || Math.Abs(Mount.East)>3000 || Math.Abs(Mount.South)>3000 || Math.Abs(Mount.Level)>3000 ||
           Math.Abs(Mount.Heading)>3600)return "Check the board position and size.";
        var ids=new HashSet<int>();var feeds=new HashSet<int>();
        foreach(var part in Parts)
        {
            if(part==null || string.IsNullOrWhiteSpace(part.Model) || part.Id<=0 || !ids.Add(part.Id))return "Invalid device.";
            if(!part.Fits(Mount.Width,Mount.Height))return "Keep each device inside the board. Resize the board if needed.";
            if(part.Spec.Style=="dhm1b" && (part.OffMask>1 || part.OffMask==1 && part.On))return "Reset the tripped breaker before switching on.";
            if(part.OffMask is <0 or >31 || part.Rack==0 && part.Slot!=0)return "Invalid device settings.";
            if(part.Climate is { } remote && !remote.Valid(part))return "Invalid air conditioner settings.";
            if(part.Policy?.Issue(part) is string problem)return problem;
            if(part.Schedule is { } timer && (!ApplianceSchedule.Supports(part) || !timer.Valid()))
                return "Check the appliance schedule for invalid or overlapping times.";
            if(part.StringStart!=0 && (part.Model!="string" || !feeds.Add(part.StringStart)))return "That string already has a remote pair.";
        }
        if(HousePanel.Issue(this) is string panelIssue)return panelIssue;
        if(Energy!=null && (!double.IsFinite(Energy.ImportedWh) || Energy.ImportedWh<0 ||
           Energy.Cycles?.Any(pair=>!ids.Contains(pair.Key) || !BoardSession.IsHybrid(Part(pair.Key)) ||
              pair.Value.Members?.Any(i=>!ids.Contains(i) || Part(i).Spec.Kind!=DeviceKind.Battery)==true ||
              pair.Value.Refilling?.Any(i=>pair.Value.Members?.Contains(i)!=true)==true ||
              pair.Value.GridCall && InverterPolicy.For(Part(pair.Key)).Grid==GridMode.Off)==true))
            return "Invalid saved inverter cycle or grid energy.";
        if(Energy!=null && (Energy.StoredWh==null || Energy.Seconds is <0 or >3155760000 ||
            Energy.StoredWh.Any(p=>p.Value is <0 or >1e8 || !ids.Contains(p.Key)) || Energy.ProducedWh<0 || Energy.UsedWh<0))
            return "Invalid saved energy totals.";
        if(Energy?.Rooms is { } rooms)
        {
            var units=Parts.Where(AirControl.Supports).Select(p=>p.Id).ToHashSet();
            if(rooms.Any(r=>!units.Contains(r.Key) || !r.Value.Valid()))return "Invalid saved AC room state.";
        }
        foreach(var battery in Parts.Where(d=>d.Rack!=0)){
            var rack=Parts.FirstOrDefault(d=>d.Id==battery.Rack);
            if(rack==null || !BatteryBays.Eligible(battery) || battery.Slot<1 ||
                battery.Slot>BatteryBays.Count(rack) || BatteryBays.At(battery,rack,battery.Slot)!=battery)
                return "Choose an available bay in a matching rack.";
        }
        if(Parts.Any(p=>Parts.Any(p.Overlaps)))return "The enclosures overlap.";
        var busy=new HashSet<Jack>();
        var pairs=new Dictionary<Jack,Jack>();
        foreach(var wire in Wires)
        {
            if(wire==null || wire.Via==null || wire.Via.Length>512 || wire.Area is <.1f or >500 || wire.Limit is <0 or >500)
                return "Invalid cable size or length.";
            if(!busy.Add(wire.From) || wire.To is Jack end && !busy.Add(end))return "That socket already has a lead.";
            if(wire.To is Jack target && PairIssue(wire.From,target) is string issue)return issue;
            if(wire.To is Jack dest && Role(dest.Name) is "+" or "-")
            {
                // Both polarities routed between two paired interfaces must use
                // the same input. A single-pole breaker has no partner terminal.
                Jack Group(Jack pin)=>new(pin.Device,pin.Name[..^1].Trim());
                Jack a=Group(wire.From), b=Group(dest);
                bool Pair(Jack pin)=>Part(pin.Device).Spec.Ports.Any(name=>name.EndsWith('-') && name[..^1].Trim()==pin.Name);
                if(Pair(a) && Pair(b))
                {
                    if(pairs.TryGetValue(a,out var ap) && ap!=b || pairs.TryGetValue(b,out var bp) && bp!=a)
                        return "Keep the positive and negative on the same pair.";
                    pairs[a]=b;pairs[b]=a;
                }
            }
            foreach(var bend in wire.Via.Append(wire.Tip))
                if(Math.Abs(bend.X)>100 || Math.Abs(bend.Y)>100 || Math.Abs(bend.Z)>100)return "Cable point outside the workspace.";
            if(wire.Way!=0 && !Parts.Any(p=>p.Spec.Style=="wireway" && (wire.Way==p.Id || wire.Way==-p.Id)))
                return "Select a wireway on this board.";
            var run=Trace(wire);
            if(run.Error!=null)return run.Error;
            var path=run.Points;
            if(wire.Limit>0 && Project.PolylineLength(path)>wire.Limit+.0001f)return "Cable too short. Increase its cut length or reduce the route.";
        }
        return null;
    }

    // Follow the positive through any single-pole PV devices before
    // comparing pairs. Legacy projects with mismatched jumpers can still
    // be opened and corrected, but cannot energize that path.
    public string? PvPairIssue()
    {
        if(!Parts.Any(d=>d.BreakerRole()=="PV" && !d.Spec.Ports.Contains("DC IN -")))return null;
        var sockets=new Dictionary<Jack,Jack>();
        foreach(var wire in Wires)
            if(wire.To is Jack tip){sockets[wire.From]=tip;sockets[tip]=wire.From;}
        foreach(var p in Parts.Where(d=>d.Model=="string" || d.Model.StartsWith("combiner-") ||
                d.BreakerRole()=="PV" && d.Spec.Ports.Contains("DC OUT -")))
        {
            string source=p.Model=="string"?"PV":"DC OUT ";
            var output=new Jack(p.Id,source+"+");
            for(int hop=0;hop<Parts.Length && sockets.TryGetValue(output,out var next);hop++)
            {
                var target=Part(next.Device);
                if(target.BreakerRole()=="PV" && !target.Spec.Ports.Contains("DC IN -"))
                {
                    output=new(target.Id,"DC OUT +");
                    continue;
                }
                var negative=new Jack(p.Id,source+"-");
                var mate=new Jack(next.Device,next.Name[..^1]+"-");
                if(sockets.TryGetValue(negative,out var actual) && actual!=mate ||
                   sockets.TryGetValue(mate,out var actualSource) && actualSource!=negative)
                    return "Keep the positive and negative on the same PV input, including across a single-pole breaker.";
                break;
            }
        }
        return null;
    }

    static string Role(string p)
    {
        if(p.StartsWith("BMS"))return "data";
        if(p.StartsWith("OUTLET ") || p=="PLUG")return "plug";
        if(p.EndsWith('+'))return "+";
        if(p.EndsWith('-') || p.EndsWith('−'))return "-";
        var pin=p.Split(' ')[^1];
        return pin switch { "L" or "L1" or "L2" or "L3"=>"line","GND" or "PE" or "EARTH"=>"earth",_=>pin };
    }
    public string? PairIssue(Jack a,Jack b)
    {
        if(a.Device==b.Device)return "Choose a different device.";
        var p=Part(a.Device);var q=Part(b.Device);
        if(!p.Spec.Ports.Contains(a.Name)||!q.Spec.Ports.Contains(b.Name))return "Unknown terminal.";
        var x=Role(a.Name);var y=Role(b.Name);
        if(x=="data" || y=="data")
            return x==y && ((a.Name=="BMS IN")!=(b.Name=="BMS IN"))?null:"Use a BMS link from the inverter or a pack output to a battery input.";
        if(x!=y)return "Mismatched terminals. Check AC, DC and polarity.";
        static string Phase(string pin)=>pin.Split(' ')[^1];
        if(x=="line" && Phase(a.Name)!="L" && Phase(b.Name)!="L" && Phase(a.Name)!=Phase(b.Name))
            return "The labeled phases do not match.";
        if(x=="plug" && a.Name.StartsWith("OUTLET")==b.Name.StartsWith("OUTLET"))return "Choose a matching plug and outlet.";
        if(x=="plug")
        {
            var plug=a.Name=="PLUG"?p:q;
            var box=a.Name=="PLUG"?q:p;
            var socket=a.Name=="PLUG"?b:a;
            if(PlugFit.DirectOnly(plug) && box.Spec.Style=="extension")return "This model requires a direct outlet in the simulation.";
            if(!PlugFit.Matches(plug,box,socket.Name))
                return $"Plug {PlugFit.Family(plug,"PLUG")}P does not fit {PlugFit.Family(box,socket.Name)}R. Choose a matching outlet.";
        }
        static bool Matches(BoardPart d,BoardPart inverter,string port)=>d.Model switch {
            "grid"=>port.StartsWith("GRID ") || port.StartsWith("AC IN ") ||
                port.StartsWith("AC OUT ") && !inverter.Spec.Ports.Any(n=>n.StartsWith("GRID ") ||
                    n.StartsWith("GEN ") || n.StartsWith("AC IN ") || n.StartsWith("LOAD ")),
            "generator"=>port.StartsWith("GEN ") || port.StartsWith("AC IN "),
            "load" or "ac-load" or "rv-service" or "house-service" or HousePanel.Id or "distribution-4-meter" or "daier-pop-4-20a-meter"=>
                port.StartsWith("LOAD ") || port.StartsWith("AC OUT ") || port.StartsWith("SMART LOAD "),
            _=>true
        };
        if(x=="line" && a.Name.StartsWith("AC IN ") && b.Name.StartsWith("AC IN "))
            return "Two AC inputs cannot supply each other.";
        if(x=="line" && (p.Spec.Kind==DeviceKind.Inverter && !Matches(q,p,a.Name) ||
            q.Spec.Kind==DeviceKind.Inverter && !Matches(p,q,b.Name)))return "Choose the matching grid, generator or load connection.";
        if(x is "+" or "-")
        {
            static int Circuit(BoardPart d,string name)=>name.StartsWith("BAT") || d.BreakerRole()=="Battery" ? 1 :
                name.StartsWith("PV") || d.Model.StartsWith("combiner-") || d.BreakerRole()=="PV" ? 2 : 0;
            static int Side(BoardPart d,string name)=>
                name.StartsWith("DC IN") || name.StartsWith("PV") && d.Model!="string" || name.StartsWith("BAT") && d.Spec.Kind==DeviceKind.Inverter ? -1 :
                name.StartsWith("DC OUT") || d.Model=="string" || d.Spec.Kind==DeviceKind.Battery ? 1 : 0;
            int left=Circuit(p,a.Name),right=Circuit(q,b.Name);
            if(left*right==2)return "Battery and PV ports are separate circuits.";
            // Only matching profiles can share the simulated parallel studs.
            if(p.Model==q.Model && p.Spec.Kind==DeviceKind.Battery && p.Spec.Ports.Contains("BMS IN"))return null;
            if(Side(p,a.Name)*Side(q,b.Name)>0)return "Choose opposite device roles, input and output.";
        }
        return null;
    }

}

partial class Project
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PowerBoard? Equipment {get;set;}
    // Version 2 readers silently ignore new JSON properties. Prevent them
    // from running a scheduled appliance 24/7 or losing branch state on save.
    // Inverter policies and active recovery must survive a round trip. Earlier
    // readers reject v4 rather than silently erasing those controls.
    static bool NewPackLinks(PowerBoard board)
    {
        // A pre-v4 project can have the old DC pairs on these packs. Upgrade
        // only once a new data jack or parallel jumper is actually in use.
        var packs=board.Parts.Where(p=>p.Spec.Kind==DeviceKind.Battery &&
            p.Spec.Style!="eg4ll" && p.Spec.Ports.Contains("BMS IN")).Select(p=>p.Id).ToHashSet();
        bool UsesData(Jack j)=>packs.Contains(j.Device) && j.Name.StartsWith("BMS");
        return packs.Count>0 && board.Wires.Any(w=>UsesData(w.From) || w.To is Jack to &&
            (UsesData(to) || packs.Contains(to.Device) && packs.Contains(w.From.Device)));
    }
    int RequiredVersion()=>Equipment==null?1:
        Equipment.Parts.Any(p=>p.Policy!=null) || Equipment.Energy is {ImportedWh:>0} or {Cycles.Count:>0} ||
        NewPackLinks(Equipment)?4:
        Equipment.Parts.Any(p=>
        p.Schedule!=null || HousePanel.IsPanel(p) || HousePanel.IsOutlet(p))?3:2;
    public void SetEquipment(PowerBoard? board)
    {
        Equipment=board;
        Version=RequiredVersion();
    }
    public BoardMount? FreeBoardPose()
    {
        if(Equipment?.Mount is not BoardMount mount || mount.RoofId==0)return null;
        var (origin,normal)=mount.Pose(this);
        return mount with {RoofId=0,Edge=0,East=origin.X,South=origin.Z,Level=origin.Y,
            Heading=(MathF.Atan2(normal.X,-normal.Z)/Rad+360)%360};
    }
    // Do this inside the edit transaction. A deleted ID can otherwise be reused
    // by an unrelated roof or panel in the very next command.
    public void ReconcileEquipment(BoardMount? previous)
    {
        if(Equipment is not PowerBoard board)return;
        var m=board.Mount;
        if(m.RoofId!=0 && !Roofs.Any(r=>r.Id==m.RoofId))
            m=previous??(m with {RoofId=0,Edge=0});
        var starts=Units.Where(u=>!u.Empty).Select(u=>u.Id).ToHashSet();
        starts.ExceptWith(Cables.Select(c=>c.Negative));
        Equipment=board with {Mount=m,Parts=board.Parts.Select(d=>d.StringStart==0 || starts.Contains(d.StringStart)
            ?d:d with {StringStart=0}).ToArray()};
    }
}
