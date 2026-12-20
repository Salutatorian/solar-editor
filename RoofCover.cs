using System.Text.Json.Serialization;

namespace SolarEditor;

// Pattern approximates appearance only. Rule is independent and null means no modeled mount.
internal record RoofCover(string Name,string Group,float LayerMm,Finish? Rule,Finish Pattern,string Note)
{
    static readonly Dictionary<Finish,RoofCover> Data=new()
    {
        [Finish.StandingSeam]=new("Standing seam","Metal",0.7f,Finish.StandingSeam,Finish.StandingSeam,"Check the seam shape against the clamp profile. A plain L-foot has no seam adapter."),
        [Finish.Shingle]=new("Asphalt shingle","Shingles",5f,Finish.Shingle,Finish.Shingle,"Check the flashing, roof pitch and supporting structure."),
        [Finish.Tile]=new("Clay or concrete tile","Tiles",15f,Finish.Tile,Finish.Tile,"Check the tile profile and the structure beneath the tile."),
        [Finish.Concrete]=new("Concrete slab","Decks",150f,Finish.Concrete,Finish.Concrete,"A bare slab is assumed. Select the actual covering if the slab has a membrane."),
        [Finish.Tin]=new("Ribbed steel","Metal",0.5f,Finish.Tin,Finish.Tin,"Trapezoidal sheet. Check rib dimensions, grade and sheet thickness."),
        [Finish.Timber]=new("Timber deck","Decks",25f,Finish.Timber,Finish.Timber,"Exposed deck only. Check the support below the foot."),
        [Finish.Corrugated]=new("Corrugated tin","Metal",0.5f,Finish.Corrugated,Finish.Corrugated,"Round waves need a matching saddle. Check wave spacing and sheet material."),
        [Finish.SnapLock]=new("Snap-lock seam","Metal",0.6f,Finish.StandingSeam,Finish.StandingSeam,"Match the clamp to the snap-lock fold and roof metal."),
        [Finish.DoubleLock]=new("Double-lock seam","Metal",0.7f,Finish.StandingSeam,Finish.StandingSeam,"Check the folded seam dimensions and clamp orientation."),
        [Finish.AngleSeam]=new("Single-fold seam","Metal",0.7f,Finish.StandingSeam,Finish.StandingSeam,"Check the horizontal fold and compatible clamp profile."),
        [Finish.BulbSeam]=new("Bulb seam","Metal",0.7f,null,Finish.StandingSeam,"A rounded bulb needs a dedicated clamp profile."),
        [Finish.ConcealedClip]=new("Concealed-fix steel","Metal",0.5f,null,Finish.Tin,"The concealed clip profile needs a matching rail adapter."),
        [Finish.AluminiumRib]=new("Ribbed aluminium","Metal",0.7f,Finish.Tin,Finish.Tin,"Trapezoidal profile. Check alloy, crest width, pitch and spacing."),
        [Finish.Sandwich]=new("Insulated metal panel","Metal",80f,null,Finish.Tin,"Outer skin and core are separate. Panel-specific fasteners are required."),
        [Finish.MetalTile]=new("Metal tile sheet","Metal",0.5f,null,Finish.Tile,"Pressed metal needs a profile-specific attachment."),
        [Finish.StoneCoated]=new("Stone-coated steel","Metal",0.5f,null,Finish.Tile,"The editor has no mount for this steel tile profile."),
        [Finish.FlatTile]=new("Flat interlocking tile","Tiles",16f,Finish.Tile,Finish.Tile,"Verify hook clearance and support for this flat tile profile."),
        [Finish.STile]=new("S-profile tile","Tiles",18f,Finish.Tile,Finish.Tile,"Check the S-profile hook and clearance under the overlap."),
        [Finish.WTile]=new("W-profile tile","Tiles",18f,Finish.Tile,Finish.Tile,"Check the W-profile hook and clearance under the overlap."),
        [Finish.BarrelTile]=new("Barrel tile","Tiles",20f,null,Finish.Tile,"Separate pan and cover tiles need a specific flashing and hook."),
        [Finish.PlainTile]=new("Plain double-lap tile","Tiles",12f,null,Finish.Tile,"A double-lap assembly needs a compatible plain-tile hook."),
        [Finish.Slate]=new("Natural slate","Tiles",7f,null,Finish.Shingle,"A slate flashing and fixing assembly is missing."),
        [Finish.StoneSlab]=new("Stone slab","Tiles",50f,null,Finish.Concrete,"Stone support and joint details are unknown."),
        [Finish.FibreSlate]=new("Fibre cement slate","Tiles",6f,null,Finish.Shingle,"Verify sheet composition and supports. No slate fixing is modeled."),
        [Finish.FibreCement]=new("Corrugated fibre cement","Sheets",6f,null,Finish.Corrugated,"A metal saddle cannot stand in for a fibre cement fixing."),
        [Finish.Polycarbonate]=new("Polycarbonate sheet","Sheets",2f,null,Finish.Corrugated,"No attachment to the supporting frame is modeled."),
        [Finish.Glass]=new("Glazed roof","Sheets",12f,null,Finish.Concrete,"The glazing support system is unknown."),
        [Finish.WoodShake]=new("Wood shake","Shingles",20f,null,Finish.Shingle,"The flashed foot is modeled for asphalt shingles only."),
        [Finish.WoodShingle]=new("Wood shingle","Shingles",10f,null,Finish.Shingle,"Wood shingles need a separate flashing detail."),
        [Finish.SolarTile]=new("Integrated solar tile","Shingles",12f,null,Finish.Shingle,"Integrated modules need a dedicated roof system."),
        [Finish.Tpo]=new("TPO membrane","Low slope",1.5f,Finish.Tpo,Finish.Concrete,"Check membrane protection, ballast loads and wind design."),
        [Finish.Epdm]=new("EPDM rubber","Low slope",1.5f,Finish.Tpo,Finish.Concrete,"Check pad chemistry, ballast loads and wind design."),
        [Finish.Pvc]=new("PVC membrane","Low slope",1.5f,Finish.Tpo,Finish.Concrete,"Check compatible separation pads, ballast loads and wind design."),
        [Finish.ModifiedBitumen]=new("Modified bitumen","Low slope",4f,Finish.Tpo,Finish.Concrete,"Check the surface, protection layer and ballast loads."),
        [Finish.BuiltUp]=new("Built-up roofing","Low slope",10f,Finish.Tpo,Finish.Concrete,"Check the surface and pads. Loose gravel is outside this model."),
        [Finish.Gravel]=new("Loose gravel roof","Low slope",40f,null,Finish.Concrete,"The editor cannot assess the loose surface or support layers."),
        [Finish.Liquid]=new("Liquid-applied coating","Low slope",2f,null,Finish.Concrete,"Coating compatibility and underlying deck are unknown."),
        [Finish.Foam]=new("Spray foam roof","Low slope",50f,null,Finish.Concrete,"The foam and supporting deck need a dedicated detail."),
        [Finish.Green]=new("Green roof","Low slope",120f,null,Finish.Concrete,"Vegetation, drainage and support layers need a dedicated mounting system."),
        [Finish.Thatch]=new("Reed or grass thatch","Traditional",250f,null,Finish.Concrete,"No support through thatch is modeled."),
        [Finish.Palm]=new("Palm-leaf roof","Traditional",100f,null,Finish.Concrete,"The support beneath the leaves is unknown."),
        [Finish.Bamboo]=new("Bamboo roof","Traditional",50f,null,Finish.Concrete,"The cane or bamboo structure needs a custom support."),
        [Finish.Earth]=new("Earth or mud roof","Traditional",150f,null,Finish.Concrete,"The roof build-up and bearing structure are unknown."),
        [Finish.Unknown]=new("Other or unknown","Other",10f,null,Finish.Concrete,"Identify the covering and structure before selecting a mount."),
    };
    public static RoofCover For(Finish id)=>Data.GetValueOrDefault(id)??Data[Finish.Unknown];
}

partial record Roof
{
    [JsonIgnore] public RoofCover Cover=>RoofCover.For(Finish);
    [JsonIgnore] public bool IsRoof=>Style is not (RoofStyle.Ground or RoofStyle.Carport or RoofStyle.Balcony);
    [JsonIgnore] public string SurfaceName=>IsRoof?$"{Cover.Name}  ·  {Pitch:0.##}°  ·  {Thickness*1000:0.##} mm":
        Style switch {RoofStyle.Ground=>"Ground",RoofStyle.Carport=>"Carport beams",_=>"Balcony railing"};
}
