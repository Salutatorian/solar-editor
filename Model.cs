global using System.IO;
global using System.Numerics;
global using System.Globalization;
global using static SolarEditor.Geo;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SolarEditor;

static class Geo
{
    public const float Rad = MathF.PI / 180;
    public static readonly Vector3 Up = Vector3.UnitY;
    public static Vector3 Bearing(float degrees) => new(MathF.Sin(degrees*Rad), 0, -MathF.Cos(degrees*Rad));
    public static int Next(IEnumerable<int> ids) => ids.DefaultIfEmpty().Max() + 1;
    public static string Length(float m) => m>0 && m<.01f?$"{m*1000:0.##} mm":$"{m:0.00} m  /  {m/0.3048f:0.0} ft";
}

partial record Module(string Name, string Tech, float Watts, float Volts, float Width, float Height,
              float Gamma, float Noct, bool Estimated, float Lead = 0.6f, string Brand = "", string Source = "", RearSpec? Rear=null)
{
    // Unspecified measurements keep the legacy model's depth. Catalog plan
    // dimensions alone do not establish a manufacturer's frame height.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public float? FrameMm {get;init;}
    [JsonIgnore] public float FrameDepth=>(FrameMm??44f)*.001f;
    public static readonly Module Default = new("Custom  •  430 W", "Mono-c-Si", 430, 32.4f, 1.134f, 1.762f, -.34f, 45, false);
    public static readonly List<Module> Catalog = Load();
    static List<Module> Load()
    {
        using var stream = typeof(Module).Assembly.GetManifestResourceStream("SolarEditor.Modules.tsv.gz")!;
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
        List<Module> catalog = [];
        while (reader.ReadLine() is string line)
        {
            var c = line.Split('\t');
            float F(int index) => float.Parse(c[index], CultureInfo.InvariantCulture);
            catalog.Add(new(c[0], c[1], F(2), F(3), F(4), F(5), F(6), F(7), c[8]=="1", Brand:c[9], Source:"SAM / CEC"));
        }
        var rear=RearSpec.Load();
        var assembly=typeof(Module).Assembly;
        foreach(string resource in assembly.GetManifestResourceNames().Where(r=>r.EndsWith(".tsv",StringComparison.Ordinal)))
        {
            if(resource.EndsWith(".Rear.tsv"))continue;
            using var source=new StreamReader(assembly.GetManifestResourceStream(resource)!);
            source.ReadLine();
            while(source.ReadLine() is string row)
            {
                if(string.IsNullOrWhiteSpace(row))continue;
                var parts=row.Split('\t');
                float F(int column)=>float.Parse(parts[column],CultureInfo.InvariantCulture);
                catalog.Add(new(parts[0],parts[6],F(2),F(3),F(4)/1000,F(5)/1000,-.34f,45,false,
                    Brand:parts[1],Source:parts[7],Rear:rear.GetValueOrDefault((parts[0],parts[7].Split('#')[0]))));
            }
        }
        return catalog;
    }
}

enum RoofStyle { Gable, Flat, Shed, Hip, Pyramid, Butterfly, Balcony, Ground, Carport, Outline }
// Persisted numeric IDs. Append new entries without renumbering existing projects.
enum Finish
{
    StandingSeam = 0,
    Shingle = 1,
    Tile = 2,
    Concrete = 3,
    Tin = 4,
    Timber = 5,
    Corrugated = 6,
    SnapLock = 7,
    DoubleLock = 8,
    AngleSeam = 9,
    BulbSeam = 10,
    ConcealedClip = 11,
    AluminiumRib = 12,
    Sandwich = 13,
    MetalTile = 14,
    StoneCoated = 15,
    FlatTile = 16,
    STile = 17,
    WTile = 18,
    BarrelTile = 19,
    PlainTile = 20,
    Slate = 21,
    StoneSlab = 22,
    FibreSlate = 23,
    FibreCement = 24,
    Polycarbonate = 25,
    Glass = 26,
    WoodShake = 27,
    WoodShingle = 28,
    SolarTile = 29,
    Tpo = 30,
    Epdm = 31,
    Pvc = 32,
    ModifiedBitumen = 33,
    BuiltUp = 34,
    Gravel = 35,
    Liquid = 36,
    Foam = 37,
    Green = 38,
    Thatch = 39,
    Palm = 40,
    Bamboo = 41,
    Earth = 42,
    Unknown = 43
}
enum Support { CrossRail, TPost, FlashFoot, TileHook, SeamClamp, MiniRail, Ballast, Tripod, BalconyHook, GroundPost, RibBracket, CorrugatedSaddle, BondedBase, Stanchion, SunGoldFrame, HingedTriangle, SocketLegs }

record Rack(Support Type = Support.CrossRail, float Lift = .145f, float Tilt = 0,
            float Depth = .065f, float Span = .68f, float RailGap = .60f,
            float Bolt = .085f, float Fixture = .030f, float Diameter = .008f, bool Xpt = false, float FootWidth=.1f, float FootLength=.08f)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Extrusion? Rail {get;init;}
    [JsonIgnore] public float Stack => Fixture+(Xpt?.010f:0);
    [JsonIgnore] public bool Drilled => Type is not (Support.Ballast or Support.SeamClamp or Support.BalconyHook or Support.BondedBase);
}

partial record Roof(int Id, RoofStyle Style, float X, float Z, float Width, float Depth, float Height,
            float Pitch, float Heading, Finish Finish, float Thickness=.0007f, Rack? PreferredMount=null, Carport? Frame=null,
            List<PlanPoint>? Outline=null)
{
    public static Roof Create(int id, RoofStyle style, float x = 0)
    {
        var r = new Roof(id,style,x,0,10,8,3,27,180,Finish.StandingSeam);
        return style switch {
            RoofStyle.Outline => FromOutline(id,[new(0,0),new(10,0),new(10,5),new(6,5),new(6,8),new(0,8)],
                14,3,Finish.StandingSeam,.0007f,x:x),
            RoofStyle.Carport => r with {Width=12,Depth=5.5f,Height=3,Pitch=7,Thickness=.008f,Finish=Finish.Tin},
            RoofStyle.Balcony => r with {Width=6, Depth=2, Height=3.5f, Pitch=0, Finish=Finish.Concrete, Thickness=.15f},
            RoofStyle.Flat => r with {Pitch=0, Finish=Finish.Concrete, Thickness=.15f},
            RoofStyle.Ground => r with {Height=0, Pitch=0, Finish=Finish.Concrete, Thickness=.15f},
            RoofStyle.Shed or RoofStyle.Butterfly => r with {Pitch=14},
            _ => r
        };
    }
    [JsonIgnore] public Vector3 Origin => new(X,Height,Z);
    [JsonIgnore] public Vector3 South => Bearing(Heading);
    [JsonIgnore] public Vector3 East => Vector3.Cross(Up,South);
    [JsonIgnore] public float Rise => MathF.Tan(Pitch*Rad) * (Style switch {
        RoofStyle.Shed or RoofStyle.Carport or RoofStyle.Outline => Depth, RoofStyle.Hip or RoofStyle.Pyramid => Math.Min(Width,Depth)/2,
        RoofStyle.Gable or RoofStyle.Butterfly => Depth/2, _ => 0 });
    public IEnumerable<Face> Faces()
    {
        var w = Width;
        var d = Depth;
        Face Slope(int i, Vector3 axis, Vector3 front, float width, float ridge, float outer, float inner)
        {
            var bottom = Origin + front*outer + Up*(Style==RoofStyle.Butterfly?Rise:0);
            var top = Origin + front*inner + Up*(Style==RoofStyle.Butterfly?0:Rise);
            return new(this,i,(top+bottom)*.5f,axis,Vector3.Normalize(bottom-top),width,(bottom-top).Length(),ridge);
        }
        switch (Style)
        {
            case RoofStyle.Balcony:
                yield return new(this,0,Origin+South*(d/2+.05f)+Up*.625f,East,-Up,w,1.25f,w);
                break;
            case RoofStyle.Flat: case RoofStyle.Ground:
                yield return new(this,0,Origin,East,South,w,d,w);
                break;
            case RoofStyle.Outline:
                var plane=Slope(0,East,South,w,w,d/2,-d/2);
                yield return plane with {Boundary=ScaledBoundary(w,plane.H)};
                break;
            case RoofStyle.Shed: case RoofStyle.Carport:
                yield return Slope(0,East,South,w,w,d/2,-d/2);
                break;
            case RoofStyle.Gable: case RoofStyle.Butterfly:
                yield return Slope(0,East,South,w,w,d/2,0);
                yield return Slope(1,-East,-South,w,w,d/2,0);
                break;
            default:
                float cut = Math.Min(w,d)/2;
                float rw = Style==RoofStyle.Pyramid?0:w-2*cut;
                float rd = Style==RoofStyle.Pyramid?0:d-2*cut;
                yield return Slope(0,East,South,w,rw,d/2,rd/2);
                yield return Slope(1,-East,-South,w,rw,d/2,rd/2);
                yield return Slope(2,-South,East,d,rd,w/2,rw/2);
                yield return Slope(3,South,-East,d,rd,w/2,rw/2);
                break;
        }
    }
}

record Face(Roof Roof, int Index, Vector3 Center, Vector3 U, Vector3 V, float W, float H, float Ridge)
{
    // Only the roof itself is clipped. Panel planes sharing its Roof are rectangular.
    public Vector2[]? Boundary {get;init;}
    public readonly Vector3 N = Vector3.Cross(V,U);
    public Vector3 Point(float x,float y,float z=0) => Center+U*x+V*y+N*z;
    public Vector2 Local(Vector3 p) => new(Vector3.Dot(p-Center,U),Vector3.Dot(p-Center,V));
    public float Half(float y) => (Ridge+(W-Ridge)*(.5f+y/H))*.5f;
    public bool Contains(float x,float y,float w=0,float h=0) =>
        Math.Abs(y)+h/2<=H/2+.0001f && Math.Abs(x)+w/2<=Half(y-h/2)+.0001f &&
        (Boundary==null || PlanPolygon.Contains(Boundary,x,y,w,h));
    public float Hit(Vector3 origin,Vector3 ray,bool clip=true)
    {
        float dot = Vector3.Dot(ray,N);
        if (Math.Abs(dot)<.00001f) return float.PositiveInfinity;
        float t = Vector3.Dot(Center-origin,N)/dot;
        var point=Local(origin+ray*t);
        return t>.0001f && (!clip || Contains(point.X,point.Y)) ? t : float.PositiveInfinity;
    }
}

partial record Unit(int Id, int RoofId, int Side, float X, float Y, Module Module, Rack Mount,
            bool Landscape=false, bool Empty=false, bool Locked=false, bool HasMount=true)
{
    // Plane remains the common mount datum for rear hardware and cable origins.
    // Extrude the rim up from the bearing face, independently of its plan size.
    [JsonIgnore] public float FrontHeight=>ClampRun.Top+(Empty?0:Module.FrameDepth);
    public Face Front(Face roof)
    {
        var datum=Plane(roof);
        return datum with {Center=datum.Point(0,0,FrontHeight)};
    }
    [JsonIgnore] public float Width => Landscape?Module.Height:Module.Width;
    [JsonIgnore] public float Height => Landscape?Module.Width:Module.Height;
    [JsonIgnore] public bool Loose => !HasMount && !Empty;
    [JsonIgnore] public float RestTilt { get; init; }
    [JsonIgnore] public float RestLift { get; init; }
    [JsonIgnore] float Angle => (HasMount ? Mount.Tilt : RestTilt) * Rad;
    [JsonIgnore] public float Footprint => Height * MathF.Cos(Angle);
    [JsonIgnore] internal float HalfRise => Height * .5f * MathF.Abs(MathF.Sin(Angle));
    public Face Plane(Face roof)
    {
        float lift = Mount.Lift;
        if (!HasMount)
        {
            // Keep the junction box and leads clear of the roof even with an overhanging edge.
            float clearance = roof.Roof.Cover.Pattern switch
            {
                Finish.StandingSeam => .103f,
                Finish.Corrugated or Finish.Tin => .091f,
                _ => .071f
            };
            lift = Math.Max(clearance, RestLift);
        }
        var v=roof.V*MathF.Cos(Angle)-roof.N*MathF.Sin(Angle);
        var p=roof.Point(X,Y,lift+HalfRise);
        return new(roof.Roof,Side,p,roof.U,v,Width,Height,Width);
    }
}

record InstalledClamp(Clamp Key, bool Seated=false, [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] ClampSystem? System=null);
record Pin(int RoofId, int Side, float X, float Y);
partial record Cable(int Positive,int Negative,float Extension,List<Pin> Via);
record View(float Azimuth=38, float Elevation=37, float Distance=21, float X=0, float Y=3.25f, float Z=0)
{
    [JsonIgnore] public Vector3 Target=>new(X,Y,Z);
    [JsonIgnore] public Vector3 Eye => Target+Distance*(Bearing(180-Azimuth)*MathF.Cos(Elevation*Rad)+Up*MathF.Sin(Elevation*Rad));
    public Matrix4x4 Matrix(float aspect) => Matrix4x4.CreateLookAt(Eye,Target,Up) *
        Matrix4x4.CreatePerspectiveFieldOfView(34*Rad,aspect, Math.Clamp(Distance*.012f,.006f,5),Math.Max(1500,Distance*5));
}

partial class Project
{
    public int Version {get;set;}=1;
    public string Name {get;set;}="Untitled site";
    public List<Roof> Roofs {get;set;}=[];
    public List<Unit> Units {get;set;}=[];
    public List<InstalledClamp> Clamps {get;set;}=[];
    public List<Cable> Cables {get;set;}=[];
    public Sky Sun {get;set;}=new();
    public View Camera {get;set;}=new();
    public Face Surface(int id,int side) => Roofs.First(r=>r.Id==id).Faces().First(f=>f.Index==side);
    public Face Surface(Unit u)=>Surface(u.RoofId,u.Side);
    public Vector3 Position(Pin pin)=>Surface(pin.RoofId,pin.Side).Point(pin.X,pin.Y,.055f);
    public List<Vector3> Route(Cable cable)=>Stops(cable).Select(x=>x.Position).ToList();
    public (float Required,float Available) Reach(Cable cable)=>(PolylineLength(Route(cable)),Ends(cable).Total);
    public string? Fit(Unit u,bool checkMount=true)
    {
        if (u.Loose) u = Resting(u);
        var face=Surface(u);
        if(checkMount && u.HasMount && MountFit.Issue(face.Roof,u.Mount) is string conflict)return conflict;
        if (!face.Contains(u.X,u.Y,u.Width,u.Footprint)) return "Outside the roof edge. Try another position or orientation.";
        if (u.HasMount && u.Mount.Rail?.Issue(u,face) is string railIssue) return railIssue;
        if (Units.Any(b=>b.Id!=u.Id && b.RoofId==u.RoofId && b.Side==u.Side &&
            !(u.Loose && b.Empty && b.HasMount || b.Loose && u.Empty && u.HasMount) &&
            Math.Abs(b.X-u.X)<(b.Width+u.Width)*.5f-.0001f && Math.Abs(b.Y-u.Y)<(b.Footprint+u.Footprint)*.5f-.0001f))
            return "This position overlaps another module or rack.";
        return null;
    }
    public string? Validate(LegacyMounts? existing=null,bool loading=false)
    {
        if (Equipment?.Issue() is string boardIssue)return boardIssue;
        if (Version!=(Equipment==null?1:2) || string.IsNullOrWhiteSpace(Name) || !Enum.IsDefined(Sun.Mode) ||
            Camera.Distance is <.25f or >5000 || Math.Abs(Camera.Elevation)>89.99f)
            return "Unsupported project settings.";
        if (Roofs.Select(r=>r.Id).Distinct().Count()!=Roofs.Count || Units.Select(u=>u.Id).Distinct().Count()!=Units.Count)
            return "Duplicate object identifier.";
        foreach(var roof in Roofs)
        {
            if (roof.Width is <.5f or >500 || roof.Depth is <.5f or >500 || roof.Pitch is <0 or >80 || roof.Thickness is <.0001f or >3 || roof.PreferredMount is Rack pref && !Enum.IsDefined(pref.Type) || !Enum.IsDefined(roof.Finish) || !Enum.IsDefined(roof.Style)) return "Invalid roof dimensions.";
            if (roof.Style==RoofStyle.Outline && Roof.OutlineIssue(roof.Outline) is string issue)return issue;
        }
        if (Sun.Direct<0 || Sun.Diffuse<0 || Sun.Elevation is <0 or >90 || Sun.Latitude is <-90 or >90 ||
            Sun.Longitude is <-180 or >180 || Sun.Offset is <-14 or >14) return "Invalid sun or location.";
        var faces=Roofs.SelectMany(r=>r.Faces()).ToArray();
        foreach(var u in Units)
        {
            if(u.Empty && !u.HasMount)return "An empty rack needs a mount.";
            if(u.Module.FrameMm is float depth && (!float.IsFinite(depth) || depth is <5 or >150))
                return "Frame thickness must be between 5 and 150 mm.";
            if(!faces.Any(f=>f.Roof.Id==u.RoofId && f.Index==u.Side))
                return "Move or remove panels from the affected roof face first.";
            if(u.Module.Rear is RearSpec j && (j.Boxes is <1 or >4 || j.Row is <0 or >1 || (j.Inset<0 || j.Inset>(j.Boxes==1?1:.5f)) ||
                j.Plus is <0 or >1000 || j.Minus is <0 or >1000 || j.Side is not ("?" or "L" or "R" or "B") || (j.Side=="B" && !j.EdgeGroup)))return "Invalid rear layout.";
            if (u.Width is <.05f or >30 || u.Height is <.05f or >30 || Math.Abs(u.Mount.Tilt)>85 ||
                u.Mount.Lift is <0 or >10 || u.Mount.Span is <=0 or >1 || u.Mount.RailGap is <=0 or >1 ||
                u.Mount.FootWidth<=0 || u.Mount.FootLength<=0 || u.Module.Lead<0 || u.Mount.Bolt is <.001f or >2 || u.Mount.Diameter is <.001f or >.1f ||
                u.Mount.Fixture is <0 or >1 || u.Mount.Depth is <0 or >10 || !Enum.IsDefined(u.Mount.Type)) return "Invalid module or rack.";
            bool check=!loading && (existing==null || existing.Count==0 || !existing.Contains(MountKey(u,Surface(u).Roof)));
            if (Fit(u,check) is string message) return $"Module {u.Id} • {message}";
        }
        if(Clamps==null)return "Missing clamp data.";
        if(Clamps.Count!=0)
        {
            if(!loading && existing is {Count:>0})
            {
                var unsupported=UnsupportedMounts().Select(x=>x.Id).ToHashSet();
                if(Clamps.Any(c=>c!=null && !existing.ExistingClamps.Contains(c) &&
                    (unsupported.Contains(c.Key.UnitId) || unsupported.Contains(c.Key.NeighborId))))
                    return "Replace the unsupported attachment before adding or seating a clamp.";
            }
            if(new ClampTracks(this).Validate() is string problem)return problem;
        }
        var next=new Dictionary<int,int>();
        var usedNegative=new HashSet<int>();
        foreach(var c in Cables)
        {
            if(CableIssue(c,faces,next,usedNegative) is string issue)return issue;
            next.Add(c.Positive,c.Negative);
            usedNegative.Add(c.Negative);
        }
        return null;
    }
    public string? ConnectionIssue(Cable wire)=>CableIssue(wire,Roofs.SelectMany(r=>r.Faces()).ToArray(),
        Cables.ToDictionary(c=>c.Positive,c=>c.Negative),Cables.Select(c=>c.Negative).ToHashSet());

    string? CableIssue(Cable c,Face[] faces,Dictionary<int,int> next,HashSet<int> usedNegative)
    {
        if (c.Extension<0 || c.Positive==c.Negative || next.ContainsKey(c.Positive) || usedNegative.Contains(c.Negative) ||
            !Units.Any(u=>u.Id==c.Positive && !u.Empty) || !Units.Any(u=>u.Id==c.Negative && !u.Empty))
            return "Invalid or occupied terminal.";
        int end=c.Negative;
        while(next.TryGetValue(end,out int node))end=node;
        if(end==c.Positive)return "That joins both ends of the same string. Choose a panel on another string.";
        if(c.Via==null || c.Via.Any(pt=>!faces.Any(f=>f.Roof.Id==pt.RoofId && f.Index==pt.Side && f.Contains(pt.X,pt.Y))))
            return "A cable guide is outside the roof.";
        return RouteIssue(c,faces);
    }
    public static bool CrossesRoof(List<Vector3> points,Face[] faces)
    {
        for(int i=1;i<points.Count;i++)
        {
            Vector3 delta=points[i]-points[i-1];
            if(delta.LengthSquared()<1e-9f)continue;
            foreach(var f in faces)if(f.Hit(points[i-1],delta)<.99999f)return true;
        }
        return false;
    }
    public string Snapshot()=>JsonSerializer.Serialize(this);
    public static Project Read(string data)
    {
        var project=JsonSerializer.Deserialize<Project>(data)??throw new InvalidDataException("Empty project.");
        project.RestPanels();
        if (project.Validate(loading:true) is string message) throw new InvalidDataException(message);
        project.ReconcileEquipment(null);
        return project;
    }
    public static void AtomicSave(string path,string content)
    {
        string temp=path+"."+Guid.NewGuid()+".tmp";
        try { File.WriteAllText(temp,content); File.Move(temp,path,true); }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
