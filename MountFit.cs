namespace SolarEditor;

// The support is the entire modeled assembly. A missing adapter, roof profile or
// substrate cannot be inferred from a matching bolt length.
static class MountFit
{
    // Editable model dimensions, in metres. The presets represent attachment families.
    internal static readonly (string Name, Rack Mount)[] Catalog =
    [
        ("Cross rail · L-foot", new(Support.CrossRail)),
        ("T-mount · post", new(Support.TPost, .18f, 0, .09f)),
        ("Flashed foot", new(Support.FlashFoot, .16f, 0, .08f)),
        ("Tile hook", new(Support.TileHook, .2f, 0, .07f)),
        ("Standing seam clamp", new(Support.SeamClamp, .145f, 0, 0)),
        ("Mini rail", new(Support.MiniRail, .115f, 0, .035f)),
        ("Ballasted frame", new(Support.Ballast, .18f, 15, 0)),
        ("Triangular tilt frame", new(Support.Tripod, .2f, 20, .09f)),
        ("Balcony hook", new(Support.BalconyHook, .14f, -10, 0)),
        ("Ground post", new(Support.GroundPost, .6f, 25, .5f)),
        ("Trapezoidal rib bracket", new(Support.RibBracket,.14f,0,.025f,Bolt:.025f,Fixture:.005f,Diameter:.006f)),
        ("Corrugated saddle", new(Support.CorrugatedSaddle,.14f,0,.025f,Bolt:.025f,Fixture:.005f,Diameter:.006f)),
        ("Bonded pedestal", new(Support.BondedBase,.208f,0,0)),
        ("Flashed stanchion", new(Support.Stanchion,.25f,0,.08f)),
        ("SUNGOLD POWER · ground tilt",new(Support.SunGoldFrame,.45f,30,.09f,.5833f,.60f)),
        ("Hinged triangle · tilt legs",new(Support.HingedTriangle,.125f,24,.07f,.80f,.65f)),
        ("Telescoping swivel feet",new(Support.SocketLegs,.18f,15,.07f,.75f,.62f))
    ];

    public sealed record Option(string Name,Rack Mount,string? Reason);

    public static Option[] Options(Roof roof)
    {
        var preferred=roof.PreferredMount;
        if(preferred!=null && Issue(roof,preferred)!=null)preferred=null;
        var primary=preferred?.Type??roof.Style switch {
            RoofStyle.Ground=>Support.GroundPost,
            RoofStyle.Carport=>Support.CrossRail,
            RoofStyle.Balcony=>Support.BalconyHook,
            _=>roof.Cover.Rule switch {
                Finish.Concrete when roof.Pitch==0=>Support.Ballast,
                Finish.Tin when roof.Finish==Finish.Tin=>Support.RibBracket,
                _=>Support.CrossRail
            }
        };
        return Catalog.Select(item=>{
            var value=item.Mount;
            if(preferred?.Type==value.Type)value=preferred;
            else if(roof.Style==RoofStyle.Carport && value.Type==Support.CrossRail)
                value=value with {Lift=.12f,Depth=.025f,Bolt=.025f,Fixture=.012f};
            else if(roof.IsRoof && roof.Finish==Finish.Concrete && value.Drilled)
                value=value with {Depth=.065f,Fixture=.020f,Xpt=true};
            else if(value.Type==Support.MiniRail)
                value=value with {Depth=.025f,Fixture=.005f,Bolt=.025f,Diameter=.006f};
            return new Option(item.Name,value,Issue(roof,value));
        }).OrderBy(item=>item.Reason!=null?2:item.Mount.Type==primary?0:1).ToArray();
    }

    public static Rack? FirstMatch(Roof roof)=>Options(roof).FirstOrDefault(x=>x.Reason==null)?.Mount;

    public static string NoMatch(Roof r)=>r.Cover.Rule switch {
        null=>r.Cover.Note,
        Finish.Shingle=>"The modeled shingle attachments need a pitch of 9.47° to 45°.",
        Finish.Tpo=>"The membrane ballast model covers 0–5° only.",
        Finish.Tin when r.Finish==Finish.AluminiumRib=>"The aluminium mini rail needs at least 0.5 mm and 5–75° pitch.",
        _=>"No attachment in this library matches this surface."
    };

    public static bool Adjustable(Support t)=>t is Support.SunGoldFrame or Support.HingedTriangle or Support.SocketLegs;
    public static (float Low,float High,int Step) Angles(Support t)=>t switch {
        Support.SunGoldFrame=>(20,40,5),
        Support.HingedTriangle=>(5,60,1),
        Support.SocketLegs=>(0,45,1),
        _=>(-85,85,1)
    };
    public static string? Issue(Roof r,Rack mount)
    {
        var t=mount.Type;
        bool ground=r.Style==RoofStyle.Ground;
        bool flat=r.Style is RoofStyle.Flat or RoofStyle.Outline && r.Pitch==0;
        bool roof=r.IsRoof;
        var material=r.Cover.Rule;
        if(roof && material==null)return r.Cover.Note;
        bool deck=r.Finish is Finish.Concrete or Finish.Timber;
        string? surface=t switch
        {
            Support.CrossRail when r.Style==RoofStyle.Carport || roof && deck=>null,
            Support.CrossRail when roof && material==Finish.StandingSeam=>"This L-foot lacks a seam adapter. Use the seam clamp.",
            Support.CrossRail=>"Requires exposed timber, a concrete slab or carport beams.",
            Support.TPost when roof && r.Finish==Finish.Timber=>null,
            Support.TPost=>"Use this T-foot on a timber deck.",
            Support.TileHook when roof && material==Finish.Tile=>null,
            Support.TileHook=>"Tile hooks need a tiled roof.",
            Support.FlashFoot when roof && r.Finish==Finish.Shingle && r.Pitch is >=9.47f and <=45=>null,
            Support.FlashFoot=>"This flashed foot needs shingles and 9.47–45° pitch.",
            Support.Stanchion when roof && r.Finish==Finish.Shingle && r.Pitch is >=9.47f and <=45=>null,
            Support.Stanchion=>"This stanchion is modeled for shingles at 9.47–45°.",
            Support.SeamClamp when roof && material==Finish.StandingSeam=>null,
            Support.SeamClamp=>"This clamp needs a raised standing seam.",
            Support.MiniRail when roof && r.Finish==Finish.AluminiumRib && (r.Pitch is <5 or >75 || r.Thickness<.0005f)=>
                "Mini rail needs ribbed aluminium at least 0.5 mm thick and 5–75° pitch.",
            Support.MiniRail when roof && r.Finish==Finish.Tin && (r.Pitch is <5 or >75 || r.Thickness<.0004f)=>
                "Mini rail needs ribbed steel at least 0.4 mm thick and 5–75° pitch.",
            Support.MiniRail when roof && material==Finish.Tin=>null,
            Support.RibBracket when roof && r.Finish==Finish.Tin=>null,
            Support.MiniRail=>"Requires trapezoidal steel or aluminium sheeting.",
            Support.RibBracket=>"Requires trapezoidal ribbed steel in this model.",
            Support.CorrugatedSaddle when roof && r.Finish==Finish.Corrugated=>null,
            Support.CorrugatedSaddle=>"This saddle needs rounded corrugated tin.",
            Support.Ballast when roof && material==Finish.Tpo && r.Pitch<=5=>null,
            Support.Ballast when roof && material==Finish.Tpo=>"The membrane ballast model covers 0–5° only.",
            Support.Ballast when ground || flat && r.Finish==Finish.Concrete=>null,
            Support.Ballast=>"Needs level ground, flat concrete or a supported low-slope membrane.",
            Support.BondedBase when flat && r.Finish==Finish.Concrete=>null,
            Support.BondedBase=>"The bonded base in this model needs a flat concrete deck.",
            Support.Tripod or Support.HingedTriangle or Support.SocketLegs when ground || flat && deck=>null,
            Support.Tripod or Support.HingedTriangle or Support.SocketLegs=>
                "Tilt legs need a flat concrete or timber deck, or level ground.",
            Support.GroundPost or Support.SunGoldFrame when ground=>null,
            Support.GroundPost or Support.SunGoldFrame=>"Choose Ground for this frame.",
            Support.BalconyHook when r.Style==RoofStyle.Balcony=>null,
            Support.BalconyHook=>"This hook needs a balcony railing.",
            _=>"Unknown attachment."
        };
        if(surface!=null)return surface;
        if(mount.Xpt && (!roof || r.Finish!=Finish.Concrete || !mount.Drilled))
            return "The R-XPT preset needs a drilled concrete roof attachment.";
        var range=Angles(t);
        if(mount.Tilt<range.Low || mount.Tilt>range.High)
            return $"Choose a tilt from {range.Low}° to {range.High}°.";
        if(t==Support.SunGoldFrame && mount.Tilt%5!=0)
            return "Choose 20°, 25°, 30°, 35° or 40° for the ground frame.";
        return null;
    }
}

partial class Project
{
    // Preserve old designs for inspection. Only unchanged existing combinations
    // are grandfathered. A new placement or a support change must pass the rules.
    internal readonly record struct ExceptionKey(int Id,int RoofId,RoofStyle Style,Finish Material,float Pitch,float Thickness,Rack Rack,bool Empty,float Width,float Height,bool Landscape,int Side);
    internal ExceptionKey MountKey(Unit u, Roof r)=>new(u.Id,r.Id,r.Style,r.Finish,r.Pitch,r.Thickness,u.Mount,u.Empty,u.Width,u.Height,u.Landscape,u.Side);
    internal sealed class LegacyMounts : HashSet<ExceptionKey>
    {
        public HashSet<InstalledClamp> ExistingClamps {get;}=[];
    }
    internal LegacyMounts UnsupportedMounts()
    {
        var roofs=Roofs.ToDictionary(r=>r.Id);
        LegacyMounts result=new();
        foreach(var u in Units)
            if(u.HasMount && roofs.TryGetValue(u.RoofId,out var r) && MountFit.Issue(r,u.Mount)!=null)
                result.Add(MountKey(u,r));
        if(result.Count>0)result.ExistingClamps.UnionWith(Clamps);
        return result;
    }
}
