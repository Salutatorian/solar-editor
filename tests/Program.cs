using SolarEditor;
using System.Text.Json;
using System.Numerics;
using Key = System.Windows.Input.Key;

int count = 0;
void Check(bool success, string message)
{
    count++;
    if (!success) throw new Exception(message);
}
void Close(float actual, float expected, float tolerance, string label) =>
    Check(MathF.Abs(actual - expected) < tolerance, $"{label} got {actual}, expected {expected} +/-{tolerance}");
void Section(string name, Action run)
{
    run();
    Console.WriteLine($"Passed {name}");
}

Section("Bundled examples for standalone upgrades",()=>{
    var names=Studio.ExampleNames().ToArray();
    Check(names.Contains("Appliance practice") && names.Contains("Wiring practice"),"old and new examples bundled");
    foreach(var name in names)
    {
        var p=Studio.ReadExample(name);
        Check(p.Validate()==null && Project.Read(p.Snapshot()).Validate()==null,name+" loads and round trips");
        if(name!="Appliance practice")continue;
        var board=p.Equipment! with {Variations=false};
        Check(EnergySimulation.Step(p,board,0).LoadW==3052,"all four appliance loads");
        var heater=board.Parts.Single(d=>d.Model=="vornado-vh2");
        var low=board.Replace(heater with{OffMask=1});
        Check(EnergySimulation.Step(p,low,0).LoadW==2302,"low heat reduces total power by 750 W");
        Check(Studio.ReadExample(name).Equipment!.Part(heater.Id).OffMask==0,"example source is immutable");
    }
});

Section("Toolbar order",()=> {
    Check(Enum.GetValues<Tool>().SequenceEqual(new[]{Tool.Site,Tool.Mounts,Tool.Panels,Tool.Wiring,Tool.Sun,Tool.Stats}),
        "Mounts precedes Panels in the editor");
});

Section("Delete and Backspace aliases",()=>{
    Check(Studio.RemovalKey(Key.Delete),"forward delete");
    Check(Studio.RemovalKey(Key.Back),"backspace");
    Check(!Studio.RemovalKey(Key.Escape) && !Studio.RemovalKey(Key.D) && !Studio.RemovalKey(Key.Return),"other keys do not delete");
});

Section("Flight",()=>{
 var start=new View(0,0,10,0,0,-10);
 var zero=System.Numerics.Vector2.Zero;
 var steady=System.Numerics.Vector3.Zero;
 var forward=Flight.Step(start,new(0,0,1),zero,4,.1f);
 Close(forward.Eye.Z,-4,.0001f,"W");
 Close(Flight.Step(start,new(1,0,0),zero,4,.1f).Eye.X,4,.0001f,"D");
 Close(Flight.Step(start,new(0,1,0),zero,4,.1f).Eye.Y,4,.0001f,"Space");
 Close(Flight.Step(start,new(0,-1,0),zero,4,.1f).Eye.Y,-4,.0001f,"C");
 var look=Flight.Step(start,steady,new(900,0),4,.1f);
 Close(look.Eye.Length(),0,.00001f,"fixed eye");
 Close(Flight.Step(look,new(0,0,1),zero,4,.1f).Eye.X,4,.0001f,"move after mouse right");
 var up=Flight.Step(start,steady,new(0,-3000),4,.1f);
 Check(up.Target.Y>1.99f,"mouse up");
 Close(Flight.Step(start,new(1,0,1),zero,4,.1f).Eye.Length(),4,.0001f,"diagonal speed");
 var back=Flight.Step(forward,new(0,0,-1),zero,4,.1f);
 Close(back.Eye.Length(),0,.0001f,"S");
 var left=Flight.Step(start,new(-1,0,0),zero,4,.1f);
 Close(left.Eye.X,-4,.0001f,"A");
});
Section("Exact key up",()=>{
    foreach(var key in new[]{System.Windows.Input.Key.W,System.Windows.Input.Key.Space,System.Windows.Input.Key.C,System.Windows.Input.Key.A,System.Windows.Input.Key.D,System.Windows.Input.Key.S}){
        foreach(var ms in new[]{1,5,11,23,45,77,150}) {
            var input=new FlightInput();
            var down=input.Change(key,true,5000,false);
            Check(down.Distance==0,"no initial movement");
            float sum=0;
            for(int t=7;t<ms;t+=7)sum+=input.Advance(5000+t,false).Distance;
            sum+=input.Change(key,false,5000+ms,false).Distance;
            Close(sum,.0045f*ms,.00001f,"hold duration");
            Check(!input.Active,"all directions released");
            for(int i=0;i<30;i++)Check(input.Advance(5500+i*15,false).Distance==0,"drift");
        }
    }
});
Section("Held keys and elapsed event time", () =>
{
    var input = new FlightInput();
    var start = new View(0, 0, 2, 0, 0, -2);
    var camera = start;
    void Apply(Travel motion)
    {
        if (motion.Axes != Vector3.Zero)
            camera = Flight.Step(camera, motion.Axes, Vector2.Zero, motion.Distance, .12f);
    }
    void KeyAt(Key key, bool down, int time) => Apply(input.Change(key, down, time, false));
    void AssertEye(Vector3 expected, string label) =>
        Close(Vector3.Distance(camera.Eye, expected), 0, .00001f, label);

    // Intentionally omit timer ticks through a long frame. Key-up owns the trailing interval.
    KeyAt(Key.W, true, 1000);
    KeyAt(Key.W, true, 1050);
    KeyAt(Key.W, true, 1125);
    KeyAt(Key.W, false, 1200);
    AssertEye(new(0, 0, -.9f), "200 ms hold including auto-repeat");
    KeyAt(Key.W, false, 1350);
    Apply(input.Advance(2000, false));
    AssertEye(new(0, 0, -.9f), "duplicate release and idle tick");
    Check(!input.Active, "auto-repeat leaves no stuck keys");

    camera = start;
    KeyAt(Key.W, true, 3000);
    KeyAt(Key.D, true, 3100);
    AssertEye(new(0, 0, -.45f), "forward before overlap");
    Apply(input.Advance(3130, false));
    KeyAt(Key.D, true, 3180);
    KeyAt(Key.W, false, 3200);
    float diagonal = .45f / MathF.Sqrt(2);
    AssertEye(new(diagonal, 0, -.45f - diagonal), "normalized diagonal until first release");
    Check(input.Active && input.Held.Single() == Key.D, "remaining key stays active");
    KeyAt(Key.D, false, 3350);
    AssertEye(new(diagonal + .675f, 0, -.45f - diagonal), "only D after W release");
    Check(!input.Active && input.Advance(4500, false) == default, "no motion after overlap ends");

    camera = start;
    KeyAt(Key.Space, true, 5000);
    KeyAt(Key.C, true, 5000);
    Apply(input.Advance(5100, false));
    KeyAt(Key.C, false, 5200);
    AssertEye(start.Eye, "simultaneous opposite inputs cancel");
    KeyAt(Key.Space, false, 5300);
    AssertEye(new(0, .45f, 0), "only the uncancelled vertical interval counts");
    KeyAt(Key.A, true, 5500);
    input.Clear();
    Check(!input.Active && input.Advance(7500, false) == default, "capture loss clears movement");
    KeyAt(Key.S, true, 8000);
    KeyAt(Key.S, false, 8010);
    AssertEye(new(0, .45f, .045f), "fresh input after clear excludes idle time");
});
Section("CAD orbit and zoom", () =>
{
    var view = new View(45, 24, 17, 4, -3, 9);
    var drag = new Vector2(17, -13);
    var orbit = Cad.Orbit(view, drag, 1);
    var faster = Cad.Orbit(view, drag, 2);
    Check(orbit.Target == view.Target && faster.Target == view.Target, "orbit preserves pivot");
    Close(Vector3.Distance(orbit.Eye, view.Target), view.Distance, .0001f, "orbit radius");
    Check(orbit.Azimuth < view.Azimuth && orbit.Elevation < view.Elevation, "orbit right and up");
    Close(faster.Azimuth - view.Azimuth, 2 * (orbit.Azimuth - view.Azimuth), .0001f, "yaw sensitivity");
    Close(faster.Elevation - view.Elevation, 2 * (orbit.Elevation - view.Elevation), .0001f, "pitch sensitivity");
    Close(Vector3.Distance(Cad.Orbit(orbit, -drag, 1).Eye, view.Eye), 0, .0001f, "reverse orbit");
    foreach (int direction in new[] { -1, 1 })
    {
        var pole = Cad.Orbit(view, new Vector2(0, direction * 10000), 2);
        Check(Math.Abs(pole.Elevation) < 90 && float.IsFinite(pole.Matrix(1).M11), "pole stays projectable");
    }

    var zoomIn = Cad.Zoom(view, 1, 1);
    var zoomOut = Cad.Zoom(view, -1, 1);
    Check(zoomIn.Distance < view.Distance && zoomOut.Distance > view.Distance, "wheel direction");
    Check(zoomIn.Target == view.Target && zoomIn.Azimuth == view.Azimuth &&
          zoomIn.Elevation == view.Elevation, "zoom keeps pivot and orientation");
    Check(Cad.Zoom(view, 1, 2).Distance < zoomIn.Distance &&
          Cad.Zoom(view, -1, 2).Distance > zoomOut.Distance, "wheel sensitivity in both directions");
    Close(Cad.Zoom(view, 0, 2).Distance, view.Distance, .00001f, "zero wheel delta");
    Close(Cad.Zoom(zoomIn, -1, 1).Distance, view.Distance, .00001f, "reverse wheel step");
    Close(Cad.Zoom(view, .5f, 2).Distance, zoomIn.Distance, .00001f, "fractional wheel delta");
    Close(Cad.Zoom(view with { Distance = .25f }, 1, 1).Distance, .25f, .00001f, "near zoom limit");
    Close(Cad.Zoom(view with { Distance = 5000 }, -1, 1).Distance, 5000, .0001f, "far zoom limit");
});
Section("CAD pan in screen pixels", () =>
{
    var drag = new Vector2(64, -29);
    foreach (var view in new[] { new View(0, 0, 10), new View(117, 51, 25, 4, 3, 8) })
    foreach (float height in new[] { 540f, 1080f })
    foreach (float sensitivity in new[] { .5f, 1f, 2f })
    {
        float width = height * 16 / 9;
        var moved = Cad.Pan(view, drag, height, sensitivity);
        Check(moved.Distance == view.Distance && moved.Azimuth == view.Azimuth &&
              moved.Elevation == view.Elevation, "pan preserves distance and orientation");
        // Project the original pivot in the new camera to check both signs and FOV scaling.
        var clip = Vector4.Transform(new Vector4(view.Target, 1), moved.Matrix(width / height));
        Close(clip.X / clip.W * width / 2, drag.X * sensitivity, .002f, "pan horizontal pixels");
        Close(-clip.Y / clip.W * height / 2, drag.Y * sensitivity, .002f, "pan vertical pixels");
        Close(clip.W, view.Distance, .0001f, "no movement along the view axis");
    }
});
Section("Camera preferences migration", () =>
{
    const string oldJson = """{"Grid":false,"Quality":true,"Snap":false,"Recent":["Ridge.solar","Deck.solar"]}""";
    var migrated = JsonSerializer.Deserialize<Preferences>(oldJson)!;
    Check(!migrated.Grid && migrated.Quality && !migrated.Snap, "legacy editor settings preserved");
    Check(migrated.Recent is ["Ridge.solar", "Deck.solar"], "recent files preserve order");
    Check(migrated.DarkMode && new Preferences().DarkMode, "dark mode defaults for legacy and new settings");
    Check(!migrated.StartInFlight && !new Preferences().StartInFlight, "CAD default for legacy and new settings");
    Check(migrated.RotateSensitivity == 1 && migrated.PanSensitivity == 1 && migrated.ZoomSensitivity == 1 &&
          migrated.LookSensitivity == 1 && migrated.FlySpeed == 1, "legacy camera control defaults");
    var custom = migrated with
    {
        DarkMode = false, StartInFlight = true, RotateSensitivity = 1.25f, PanSensitivity = .75f,
        ZoomSensitivity = 1.5f, LookSensitivity = .5f, FlySpeed = 2f
    };
    var restored = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(custom))!;
    Check(!restored.DarkMode, "light mode survives restart");
    Check(restored.StartInFlight && restored.RotateSensitivity == custom.RotateSensitivity &&
          restored.PanSensitivity == custom.PanSensitivity && restored.ZoomSensitivity == custom.ZoomSensitivity &&
          restored.LookSensitivity == custom.LookSensitivity && restored.FlySpeed == custom.FlySpeed,
          "independent camera controls persist");
    var invalid = custom with
    {
        RotateSensitivity = 0, PanSensitivity = float.NaN, ZoomSensitivity = 100,
        LookSensitivity = float.PositiveInfinity, FlySpeed = 100
    };
    var safe = invalid.Normalized();
    Check(safe.RotateSensitivity == .1f && safe.PanSensitivity == 1 && safe.LookSensitivity == 1 &&
          safe.ZoomSensitivity == Preferences.MaxSensitivity && safe.FlySpeed == Preferences.MaxFlySpeed,
          "out-of-range camera controls are normalized independently");
    var view = new View(15, 5, 2);
    var look = Flight.Step(view, Vector3.Zero, new Vector2(50, -25), 0, .12f * restored.LookSensitivity);
    Close(look.Azimuth, 12, .0001f, "look sensitivity applies to yaw");
    Close(look.Elevation, 3.5f, .0001f, "look sensitivity applies to pitch");
    Close(Vector3.Distance(look.Eye, view.Eye), 0, .0001f, "fly look preserves eye");
});

Section("Mounting hardware previews", () =>
{
    void ValidatePreview(Scene scene, string label)
    {
        var vertices = scene.Vertices;
        var indices = scene.Indices;
        Check(vertices.Count > 0 && indices.Count > 0 && indices.Count % 3 == 0, label + " triangle mesh");
        Check(indices.All(i => i >= 0 && i < vertices.Count), label + " index bounds");
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var vertex in vertices)
        {
            if(!float.IsFinite(vertex.Point.LengthSquared()) || !float.IsFinite(vertex.Normal.LengthSquared()))Check(false,
                label + " finite geometry");
            min = Vector3.Min(min, vertex.Point);
            max = Vector3.Max(max, vertex.Point);
        }
        var size = max - min;
        Check(size.X > 1e-6f && size.Y > 1e-6f && size.Z > 1e-6f && float.IsFinite(size.LengthSquared()),
            label + " nondegenerate bounds");
    }

    foreach (var support in Enum.GetValues<Support>())
    {
        var rack = new Rack(support);
        var bare = new Scene();
        var installed = new Scene();
        bare.AttachmentGeometry(rack, false);
        installed.AttachmentGeometry(rack, true);
        ValidatePreview(bare, support + " bare");
        ValidatePreview(installed, support + " installed");
        Check(!installed.Vertices.SequenceEqual(bare.Vertices) && installed.Vertices.Min(v=>v.Point.Y)<=bare.Vertices.Max(v=>v.Point.Y), support + " changes the visible mounting context");
    }

    foreach (string part in new[] { "Rail", "T-slot", "Mid clamp", "End clamp" })
    {
        var bare = new Scene();
        var installed = new Scene();
        bare.RailGeometry(part, false, 0f);
        installed.RailGeometry(part, true, 0f);
        ValidatePreview(bare, part + " bare");
        ValidatePreview(installed, part + " installed");
        Check(installed.Indices.Count > bare.Indices.Count, part + " installation adds geometry");
        if (part is "Mid clamp" or "End clamp")
        {
            var closed = new Scene();
            closed.RailGeometry(part, true, 1f);
            ValidatePreview(closed, part + " closed");
            Check(installed.Vertices.Zip(closed.Vertices).Any(pair =>
                Vector3.DistanceSquared(pair.First.Point, pair.Second.Point) > 1e-12f),
                part + " closure moves geometry");
        }
    }
});

Section("Manual clamp layout", () =>
{
    var roof = Roof.Create(1, RoofStyle.Gable) with { Finish=Finish.Tin, Heading = 121, X = 25, Z = -7 };
    var project = new Project { Roofs = [roof, roof with { Id = 2, X = 45 }] };
    var left = new Unit(9, 1, 0, -1, 0, Module.Default, new Rack(Support.MiniRail, Tilt: 17));
    var right = left with { Id = 3, X = left.X + left.Width + .035f };
    List<ClampSite> Slots(params Unit[] units)
    {
        project.Units = units.ToList();
        return ClampLayout.Sites(project);
    }

    Check(Slots().Count == 0, "blank scene");
    var bareLeft = left with { HasMount = false };
    var bareRight = right with { HasMount = false };
    Check(Slots(bareLeft, bareRight).Count == 0, "bare panels have no clamp sites");
    Check(Slots(left with { Empty = true }).Count == 0, "empty rack has no frame to clamp");
    var leftEnds = Slots(left, bareRight);
    Check(leftEnds.Count == 2 && leftEnds.All(s => !s.Key.Mid && s.Key.UnitId == left.Id && s.Key.Edge == -1),
        "unmounted neighbor blocks right overhang without sharing it");
    var rightEnds = Slots(bareLeft, right);
    Check(rightEnds.Count == 2 && rightEnds.All(s => !s.Key.Mid && s.Key.UnitId == right.Id && s.Key.Edge == 1),
        "unmounted neighbor blocks left overhang without sharing it");
    Check(Slots(left, bareRight with { X = left.X + left.Width + .075f }).Count == 4,
        "bare panel has no opposing rail overhang");
    var single = Slots(left, right with { Empty = true });
    Check(single.Count == 4 && single.All(s => !s.Key.Mid && s.Key.UnitId == left.Id),
        "only fitted panels accept clamps");
    Check(single.All(s => Math.Abs(s.X - s.Key.Edge * (left.Width / 2 + .013f)) < .00001f),
        "end bolt centers outside frame");
    foreach (float gap in new[] { .012f, .035f, .04f })
    {
        var slots = Slots(right with { X = left.X + left.Width + gap }, left);
        Check(slots.Count == 6 && slots.Select(s => s.Key).Distinct().Count() == 6,
            "two shared joints and four outside ends");
        for (int row = 0; row < 2; row++)
        {
            var mid = slots.Single(s => s.Key == new Clamp(left.Id, row, 1, right.Id));
            var frame = left.Plane(project.Surface(left));
            var expected = frame.Point((left.Width + gap) / 2, (row - .5f) * left.Height * left.Mount.RailGap, .008f);
            Check(Math.Abs(mid.Gap - gap) < .00001f && Vector3.Distance(mid.Center, expected) < .00001f,
                "midpoint on tilted rail independent of ID and list order");
        }
    }
    foreach (var mismatch in new[] {
        right with { X = left.X + left.Width + .011f },
        right with { X = left.X + left.Width + .041f },
        right with { X = left.X + left.Width + .075f },
        right with { Y = .01f },
        right with { Mount = right.Mount with { Lift = .16f } },
        right with { Mount = right.Mount with { Tilt = 18 } },
        right with { Mount = right.Mount with { RailGap = .65f } }
    })
    {
        var slots = Slots(left, mismatch);
        Check(slots.Count == 4 && slots.All(s => !s.Key.Mid && s.Key.Edge == (s.Key.UnitId == left.Id ? -1 : 1)),
            "mismatch blocks facing ends without creating a shared clamp");
    }
    Check(Slots(left, right with { Side = 1 }).Count == 8, "independent roof faces");
    Check(Slots(left, right with { RoofId = 2 }).Count == 8, "independent buildings");
    Check(Slots(left, right with { X = left.X + left.Width + .10f }).Count == 8, "separate rail overhangs");
    Check(Slots(left, right with { Y = left.Footprint + .05f }).Count == 8, "independent panel runs");
    var flat = left with { Mount = new Rack(Support.SeamClamp) };
    var taller = right with { Module = right.Module with { Height = 2 }, Mount = flat.Mount };
    float offset = (taller.Height - flat.Height) * flat.Mount.RailGap / 2;
    var oneRow = Slots(flat, taller with { Y = offset });
    Check(oneRow.Count == 5 && oneRow.Single(s => s.Key.Mid).Key.Row == 0,
        "only the matching world-space row spans unlike frame heights");
    var middle = right with { Id = 6 };
    var last = right with { X = middle.X + middle.Width + .035f };
    var chain = Slots(last, left, middle);
    Check(chain.Count == 8 && chain.Count(s => s.Key.Mid) == 4 &&
          chain.All(s => s.Key.Mid || s.Key.UnitId != middle.Id), "three-panel row has only outer ends");
    Check(project.Clamps.Count == 0, "calculating available sites never installs a clamp");
    var key = chain.First(s => s.Key.Mid).Key;
    project.Clamps.Add(new InstalledClamp(key, true));
    Check(ClampLayout.Sites(project).Any(s => s.Key == key), "occupied sites stay addressable");
    Check(Project.Read(project.Snapshot()).Clamps.Single() == new InstalledClamp(key, true),
        "selected clamp and seated state survive a save");
    project.Clamps.Add(new InstalledClamp(key));
    Check(project.Validate() != null, "duplicate position rejected");
    project.Clamps.RemoveAt(1);
    project.Units.RemoveAll(unit => unit.Id == key.NeighborId);
    Check(project.Validate() != null, "joint requires both frames");
});

Section("Manual attachment tracks",()=>
{
    foreach(var preset in MountFit.Catalog)
    {
        var rack=preset.Mount;
        var roof=(from shape in Enum.GetValues<RoofStyle>() from finish in Enum.GetValues<Finish>()
            let r=Roof.Create(1,shape) with {Finish=finish,Thickness=RoofCover.For(finish).LayerMm/1000}
            where MountFit.Issue(r,rack)==null select r).First();
        var unit=new Unit(7,1,0,0,0,Module.Default,rack,Landscape:roof.Style==RoofStyle.Balcony,Empty:true);
        var p=new Project{Roofs=[roof],Units=[unit]};
        var layout=new ClampTracks(p);
        var group=ClampHardware.SystemOf(rack.Type);
        bool split=rack.Type is Support.SeamClamp or Support.MiniRail;
        Check(layout.Runs.Count==(split || group.Fixed() || group==ClampSystem.Pedestal?4:2),preset.Name+" segments");
        Check(p.Clamps.Count==0,preset.Name+" never auto-clamp");
        foreach(var run in layout.Runs)
        {
            float x=run.Fixed?run.Left:.33f*run.Left+.67f*run.Right;
            var site=run.At(x,false);
            Check(layout.Resolve(site.Key)!=null,preset.Name+" addressable");
            p.Clamps=[new(site.Key,false,group)];
            Check(p.Validate()==null,preset.Name+" empty hardware "+p.Validate());
            Check(Project.Read(p.Snapshot()).Clamps.SequenceEqual(p.Clamps),preset.Name+" exact position saved");
            p.Clamps=[new(site.Key,true,group)];
            Check(p.Validate()!=null,preset.Name+" no seat without frame");
            p.Clamps=[new(site.Key,false,group),new(site.Key,false,group)];
            Check(p.Validate()!=null,preset.Name+" occupied");
            p.Clamps=[new(site.Key,false,group==ClampSystem.Mini?ClampSystem.XR:ClampSystem.Mini)];
            Check(p.Validate()!=null,preset.Name+" clamp must match channel");
            p.Clamps=[new(run.At(x,true).Key,false,group)];
            Check((p.Validate()==null)==!group.Fixed(),preset.Name+" T clamp guard");
            p.Clamps=[new(run.At(run.Right+.15f,false).Key,false,group)];
            Check(p.Validate()!=null,preset.Name+" invalid offset");
            p.Clamps.Clear();
        }
        if(split)
        {
            Check(layout.Resolve(new(7,0,0,Along:0))==null,preset.Name+" gap remains clear");
            Check(layout.Runs.All(r=>r.Left<r.Right),preset.Name+" finite rail");
        }
        var first=layout.Runs[0];
        var key=first.At(first.Fixed?first.Left:-unit.Width/2-.013f,false).Key;
        p.Clamps=[new(key,false,group)];
        p.Units[0]=unit with {Empty=false};
        Check(p.Validate()==null,preset.Name+" fitting retains end "+p.Validate());
        p.Clamps[0]=new(key,true,group);
        Check(p.Validate()==null,preset.Name+" fitted seat "+p.Validate());
        p.Units[0]=p.Units[0] with {X=.17f};
        Check(p.Validate()==null,preset.Name+" moves with support");
        var scene=new Scene(p,0,0,false,false,false);
        Check(scene.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())),preset.Name+" hardware drawn");
        p.Units.Clear();
        Check(p.Validate()!=null,preset.Name+" no orphan fasteners");
    }
    var seam=Roof.Create(1,RoofStyle.Gable);
    var host=new Unit(1,1,0,0,0,Module.Default,new Rack(Support.SeamClamp),Empty:true);
    var loose=host with {Id=2,Empty=false,HasMount=false,X=-.095f};
    var scene1=new Project{Roofs=[seam],Units=[host,loose]};
    scene1.RestPanels();
    var track=new ClampTracks(scene1);
    var right=track.Runs.Single(r=>r.Row==0 && r.Left>0);
    var guide=track.Guides(right,false).Single();
    Check(track.CanSeat(guide),"free panel edge can take end clamp");
    scene1.Clamps=[new(guide.Key,true,ClampSystem.SeamRail)];
    Check(scene1.Validate()==null,"loose panel held at actual edge");
    scene1.Units[1]=scene1.Units[1] with {X=-.22f};
    Check(scene1.Validate()!=null,"seated frame cannot slide away");
    scene1.Clamps=[new(guide.Key,false,ClampSystem.SeamRail)];
    Check(scene1.Validate()==null,"loose clamp stays behind");
    scene1.Clamps=[new(right.At(.51f,true).Key,false,ClampSystem.SeamRail)];
    Check(scene1.Validate()==null,"mid clamp can wait on bare rail");
    scene1.Clamps.Add(new(right.At(.53f,false).Key,false,ClampSystem.SeamRail));
    Check(scene1.Validate()!=null,"overlapping clamps blocked");
    scene1.Clamps=[new(right.At(.51f,true).Key,true,ClampSystem.SeamRail)];
    Check(scene1.Validate()!=null,"mid does not seat on one frame");
    scene1.Units=[host with {Empty=false},host with {Id=3,Empty=false,X=host.Width+.035f}];
    var shared=new ClampTracks(scene1);
    var firstGap=shared.Slots.Values.First(s=>s.Key.Mid);
    var onRail=new Clamp(1,firstGap.Key.Row,0,Along:firstGap.X);
    scene1.Clamps=[new(onRail,true,ClampSystem.SeamRail)];
    Check(scene1.Validate()==null,"mid seats between aligned panels");
    Check(onRail.Transfer(1,8).UnitId==8 && firstGap.Key.Transfer(3,12).NeighborId==12,"fit remaps rail identity");
});

Section("Panel edge alignment and shared clamps",()=>{
    var roof=Roof.Create(1,RoofStyle.Gable);
    var spec=Module.Default with {Width=1.134f,Height=2.382f};
    var host=new Unit(1,1,0,-.79f,0,spec,MountFit.FirstMatch(roof)!,Empty:true);
    var spare=host with {Id=2,X=.79f};
    var first=host with {Id=3,X=-.885f,Empty=false,HasMount=false};
    var next=first with {Id=4};
    var p=new Project{Roofs=[roof],Units=[host,spare,first]};
    p.RestPanels();
    var candidate=p.Align(next,new(spare.X,0),false,out float? gap);
    Close(gap??-1,.022f,.00001f,"Shift places against frame, not empty rack");
    Close(candidate.X,first.X+first.Width+.022f,.00001f,"no skipped panel bay");
    Check(candidate.Loose && candidate.RestLift>0 && p.PlacementIssue(candidate)==null,"loose module spans adjacent supports");
    p.Units.Reverse();
    Check(p.Align(next,new(spare.X,0),false,out _)==candidate,"rack order independent");
    var wide=next with {Landscape=true};
    var flipped=p.Align(wide,new(-2.65f,0),false,out _);
    Close(first.X-flipped.X,(first.Width+wide.Width)/2+.022f,.00001f,"different widths, left side");
    p.Units.Add(next with {X=2.7f});
    Check(p.Align(p.Units[^1],new(spare.X,0),true,out _)==candidate,"Shift drag ignores self and empty rack");
    p.Units.RemoveAt(p.Units.Count-1);
    var away=p.Align(next,new(3.6f,0),false,out var none);
    Check(none==null && away.X==3.6f,"no teleport to distant rows");
    Check(p.Align(next with {Side=1},new(.41f,.23f),false,out _).X==.41f,"other face ignored");
    var layout=new ClampTracks(p);
    var support=layout.Runs.Single(r=>r.Host.Id==1 && r.Left>0 && r.Row==0);
    var staged=support.At(first.X-host.X+first.Width/2+.0175f,true);
    p.Clamps.Add(new(staged.Key,false,support.System));
    var aligned=p.Align(next,new(.3f,0),false,out gap);
    Close(gap??0,.035f,.00005f,"existing T sets spacing");
    p.Units.Add(aligned);p.RestPanels();
    layout=new ClampTracks(p);
    var resolved=layout.Resolve(staged.Key)!;
    Close(resolved.Gap,.035f,.00005f,"free cap uses actual frame gap");
    Check(layout.CanSeat(resolved),"preplaced T has both edges");
    p.Clamps[0]=p.Clamps[0] with {Seated=true};
    Check(Project.Read(p.Snapshot()).Validate()==null,"persist staged and seated shared clamp");
    p.Clamps.Clear();
    foreach(var mm in new[]{12,22,35,40})
    {
        p.Units[^1]=aligned with {X=first.X+first.Width+mm*.001f};
        p.RestPanels();layout=new ClampTracks(p);
        var joint=layout.Guides(support,true).Single(g=>layout.CanSeat(g));
        Close(joint.X,first.X-host.X+first.Width/2+mm*.0005f,.00003f,"guide at true midpoint");
        Check(!layout.Guides(support,false).Any(),"no inward end markers at shared gap");
        Check(layout.PlacementIssue(joint)==null,"supported joint selectable");
    }
    p.Units.RemoveAt(p.Units.Count-1);
    p.Clamps=[new(support.At(first.X-host.X+first.Width/2+.013f,false).Key,true,support.System)];
    candidate=p.Align(next,new(.32f,0),false,out gap);
    Check(gap>.042f && p.PlacementIssue(candidate)==null,"preserve end clamp instead of auto-converting");
    p.Clamps.Clear();
    p.Units=[host with {Empty=false},spare with {X=host.X+host.Width+.022f}];
    candidate=p.Align(next,new(spare.X,0),false,out _);
    p.Units.Add(candidate);p.RestPanels();
    layout=new ClampTracks(p);
    var mixed=layout.Runs.SelectMany(r=>layout.Guides(r,true)).Where(layout.CanSeat).ToList();
    Check(mixed.Count>0 && mixed.All(c=>layout.PlacementIssue(c)==null),"one fitted and one independent panel");
    p.Units=[host with {Empty=false}];
    var end=new Clamp(1,0,1);
    p.Clamps=[new(end,true,ClampSystem.SeamRail)];
    var neighbor=host with {Id=5,Empty=false,X=host.X+host.Width+.022f};
    Check(p.PlacementIssue(neighbor)!=null,"occupied fitted end blocks preview");
    var clear=p.Align(neighbor,new(neighbor.X,0),false,out gap);
    Check(gap>=.0999f && p.PlacementIssue(clear)==null,"end overhang preserved");
    Check(p.Fit(first with {X=host.X})!=null,"actual panel overlap blocked");
});

Section("Continuous rail, cut stock and row coverage",()=>{
    var roof=Roof.Create(1,RoofStyle.Gable);
    var baseUnit=new Unit(1,1,0,-.79f,0,Module.Default,MountFit.FirstMatch(roof)!,Empty:true);
    var p=new Project{Roofs=[roof],Units=[baseUnit,baseUnit with {Id=2,X=.79f}]};
    var initial=p.Snapshot();
    Check(new ClampTracks(p).Runs.Count==8,"original short sections retained");
    var members=Extrusion.Row(p,baseUnit);
    Extrusion.Apply(p,members,new());
    Check(p.Validate()==null,"row span validates");
    var layout=new ClampTracks(p);
    var row=layout.Runs.Where(r=>r.Row==0).OrderBy(r=>r.Host.X).ToList();
    Check(row.Count==2 && row[0].Left<0 && row[0].Right>0,"both hosts use full channels");
    Close(Vector3.Distance(row[0].Point(row[0].Right),row[1].Point(row[1].Left)),0,.00003f,"row unbroken");
    Check(layout.PlacementIssue(row[0].At(row[0].Right,true))==null,"T supported at row boundary");
    var extended=baseUnit with {Id=3,X=0,Empty=false,HasMount=false,Module=Module.Default with {Width=.12f}};
    Check(p.Resting(extended).RestLift>0,"extended span supports panel between original envelopes");
    var loaded=Project.Read(p.Snapshot());
    Check(loaded.Snapshot()==p.Snapshot(),"save and reload extrusion");
    Extrusion.Apply(p,Extrusion.Row(p,p.Units[0]),new(3.1f,.05f,1.8288f));
    layout=new ClampTracks(p);
    var pieces=layout.Runs.Where(r=>r.Row==0).ToArray();
    Check(pieces.Length==3,"one stock break across two hosts");
    float joint=-1.5f+1.8288f;
    Check(!pieces.Any(r=>r.Contains(joint-r.Host.X)),"no clamp at a stock cut");
    var edge=pieces.First(r=>Math.Abs(r.Right+r.Host.X-joint)<.002f);
    Check(layout.PlacementIssue(edge.At(edge.Right-.001f,true))!=null,"nut cannot overhang cut");
    Close(pieces.Min(r=>r.Left+r.Host.X),-1.5f,.00003f,"asymmetric left cut");
    Close(pieces.Max(r=>r.Right+r.Host.X),1.6f,.00003f,"asymmetric right cut");
    Check(p.Validate()==null,"stock valid");
    var reopened=Extrusion.Combined(Extrusion.Row(loaded,loaded.Units[1]));
    Close(reopened!.Length,Extrusion.Span(members),.0001f,"open complete row from second rack");
    var trimmed=Extrusion.Combined(Extrusion.Row(p,p.Units[1]));
    Close(trimmed!.Offset,.05f,.0001f,"row trim preserves opposite end");
    Close(trimmed.Length,3.1f,.0001f,"complete row length");
    Close(trimmed.Stock,1.8288f,.0001f,"complete row stock");
    Check(new Scene(p,0,0,false,false,false).Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())),"real cut scene drawn");
    Extrusion.Apply(p,Extrusion.Row(p,p.Units[0]),null);
    Check(p.Snapshot()==initial,"reset restores original short tracks");
    var bad=baseUnit with {Mount=baseUnit.Mount with {Rail=new(.1f)}};
    Check(p.Fit(bad)!=null,"trim cannot lose foot");
    Check(p.Fit(baseUnit with {Mount=baseUnit.Mount with {Rail=new(30)}})!=null,"rail cannot leave deck");
    Check(!Extrusion.Allowed(Support.Tripod) && !Extrusion.Allowed(Support.BondedBase),"fixed brackets keep original points");
    p.Units=[baseUnit with {Mount=baseUnit.Mount with {Rail=new(3.2f)}}];
    var rail=new ClampTracks(p).Runs.First();
    p.Clamps=[new(rail.At(1.29f,true).Key,false,rail.System)];
    Check(p.Validate()==null,"loose T on extra length");
    Extrusion.Apply(p,[p.Units[0]],new(1.3f));
    Check(p.Validate()!=null,"cut cannot remove a clamp's channel");
    var bisected=baseUnit with {X=0,Mount=baseUnit.Mount with {Rail=new(2.9f,0,1.45f)}};
    var first=baseUnit with {Id=3,X=-baseUnit.Width/2-.011f,Empty=false,HasMount=false};
    p=new Project{Roofs=[roof],Units=[bisected,first]};
    p.RestPanels();
    var second=p.Align(first with {Id=4},new(.6f,0),false,out var gap);
    Check(gap>.022f && gap<=.0401f,"Shift avoids stock cut under nominal midpoint");
    p.Units.Add(second);p.RestPanels();layout=new ClampTracks(p);
    Check(layout.Runs.SelectMany(r=>layout.Guides(r,true)).Count(layout.CanSeat)==2,"both staggered seats available");
    p.Units=[baseUnit with {X=0,Empty=false}];
    var overhang=p.Align(first,new(baseUnit.Width+.022f,0),false,out _);
    Check(overhang.RestLift>0,"exposed overhang can support the edge of a loose panel");
    p.Units.Add(overhang);layout=new ClampTracks(p);
    Check(layout.Runs.SelectMany(r=>layout.Guides(r,true)).Any(layout.CanSeat),"loose to fitted overhang");
    var tiltRoof=Roof.Create(1,RoofStyle.Ground) with {Depth=20};
    var angled=baseUnit with {Mount=new Rack(Support.GroundPost,Lift:.55f,Tilt:25),X=0,Y=-2.4f};
    var step=angled.Footprint+.05f;
    p=new Project{Roofs=[tiltRoof],Units=[angled,angled with {Id=2,Y=angled.Y+step},first with {X=0,Y=angled.Y}]};
    p.RestPanels();
    var above=p.Align(first with {Id=4},new(.05f,angled.Y+step+.03f),false,out _);
    Close(above.Y,angled.Y+step,.00005f,"tilted panels keep projected row gap");
    Check(above.RestTilt==25,"second panel rests at correct tilt");
});

Section("Rendered jaw contact and frame thickness",()=>{
    var deck=Roof.Create(1,RoofStyle.Gable) with {Heading=153, X=18, Z=-8};
    var plane=deck.Faces().First();
    var support=MountFit.FirstMatch(deck)!;
    // Inspect the actual face vertices. A logical seat alone does not prove
    // that the metal parts meet in the renderer.
    float Height(Face f,Vertex v)=>Vector3.Dot(v.Point-f.Center,f.N);
    float gapMax=0;
    int measured=0;
    foreach(var module in Module.Catalog)
    {
        var u=new Unit(1,1,0,0,0,module,support,Landscape:measured%2==0);
        var f=u.Plane(plane);
        var mesh=new Scene();
        mesh.PanelFrame(u,f,false);
        var top=mesh.Vertices.Max(v=>Height(f,v));
        var bottom=mesh.Vertices.Min(v=>Height(f,v));
        Check(Math.Abs(top-u.FrontHeight)<.00002f && Math.Abs(bottom-ClampRun.Top)<.00002f,
            "rim and rail reference surfaces "+module.Name);
        measured++;
    }
    foreach(float mm in new[]{20,25,30,32,35,40,44,50,60})
    foreach(float tilt in new[]{-12f,0,24f})
    foreach(bool landscape in new[]{false,true})
    foreach(float spacing in new[]{.012f,.022f,.035f,.04f})
    {
        var first=new Unit(1,1,0,0,0,Module.Default with {FrameMm=mm},support with {Tilt=tilt,Lift=.38f},Landscape:landscape);
        var last=first with {Id=2,X=first.Width+spacing};
        var p=new Project{Roofs=[deck],Units=[first,last]};
        var tracks=new ClampTracks(p);
        foreach(var site in tracks.Slots.Values.Where(s=>s.Key.Row==0))
        {
            Check(tracks.CanSeat(site),"both end directions and mid clamp touch");
            var grip=tracks.Contact(site);
            foreach(bool seated in new[]{false,true})
            {
                var mesh=new Scene();
                mesh.LayoutClamp(site,seated,tracks.SystemFor(site.Key),grip);
                var f=site.Plane;
                // First wide downward-facing quad above the rail is the cap underside.
                var bottom=mesh.Vertices.Chunk(4).Single(q=>
                    Vector3.Dot(q[0].Normal,f.N)<-.9999f &&
                    Vector3.Distance(q[0].Point,q[1].Point)>.024f &&
                    Vector3.Distance(q[1].Point,q[2].Point)>.03f);
                float minX=bottom.Min(v=>f.Local(v.Point).X);
                float maxX=bottom.Max(v=>f.Local(v.Point).X);
                foreach(var panel in p.Units.Where(u=>u.Id==grip.LeftId || u.Id==grip.RightId))
                {
                    var shape=new Scene();var panelPlane=panel.Plane(plane);
                    shape.PanelFrame(panel,panelPlane,true);
                    var actualTop=shape.Vertices.Max(v=>Height(f,v));
                    float error=bottom.Max(v=>Math.Abs(Height(f,v)-actualTop));
                    gapMax=Math.Max(gapMax,error);
                    Check(error<.00002f,"clamp underside against actual rim");
                    float edge=f.Local(panelPlane.Center).X+(panel.Id==grip.LeftId?1:-1)*panel.Width/2;
                    Check(edge>minX+.005f && edge<maxX-.005f,"jaw spans the actual frame edge");
                }
            }
        }
    }
    var thin=new Unit(1,1,0,0,0,Module.Default with {FrameMm=30},support);
    var thick=thin with {Id=2,X=thin.Width+.022f,Module=thin.Module with {FrameMm=40}};
    var scene=new Project{Roofs=[deck],Units=[thin,thick]};
    var unequal=new ClampTracks(scene);
    var joint=unequal.Slots.Values.First(s=>s.Key.Mid);
    Check(unequal.Contact(joint).Uneven && !unequal.CanSeat(joint) && unequal.PlacementIssue(joint)!=null,
        "no false seat on unequal height frames");
    var loose=unequal.Resolve(new Clamp(1,joint.Key.Row,0,Along:joint.X))!;
    Check(!unequal.CanSeat(loose),"uneven arbitrary joint blocked too");
    Check(Project.Read(scene.Snapshot()).Units[1].Module.FrameMm==40,"saved panel depth");
    Console.WriteLine($"{measured:N0} frame meshes. Maximum jaw gap {gapMax*1000:0.00000} mm.");
});

Section("Series strings and cable inventory", () =>
{
    var site = new Project { Roofs = [Roof.Create(1, RoofStyle.Flat)] };
    int[] ids = [4, 2, 9, 7, 1, 11];
    Dictionary<int, Power> estimates = [];
    for (int i = 0; i < ids.Length; i++)
    {
        var spec = Module.Default with { Watts = 400 + 10 * i, Volts = 30 + i, Lead = .6f };
        site.Units.Add(new(ids[i], 1, 0, i * 1.25f - 3.125f, -1, spec, new()));
        estimates[ids[i]] = new(300 - 10 * i, 800, 1);
    }
    site.Units.Add(new(20, 1, 0, 0, 1, Module.Default, new(), Empty: true));
    var isolated = StringStats.Calculate(site, estimates);
    Check(isolated.StringCount == 0 && isolated.Unconnected.Count == 6, "bare rack excluded from unconnected count");
    site.Cables = [new(2, 9, .9144f, [new(1, 0, -1.25f, -1.4f)]), new(7, 1, 0, []), new(4, 2, .3048f, [])];
    Check(site.Validate() == null, "routed strings fit");
    var stats = StringStats.Calculate(site, estimates);
    Check(stats.StringCount == 2 && stats.ConnectedCount == 5 && stats.PanelCount == 6, "wired panel and chain counts");
    Check(stats.Unconnected.Single().Id == 11, "single free panel");
    var chain = stats.Strings[0];
    Check(chain.Panels.Select(u => u.Id).SequenceEqual(new[] { 4, 2, 9 }), "follow connectors independently of cable insertion order");
    Check(chain.OpenNegative == 4 && chain.OpenPositive == 9 && chain.PanelCount == 3, "series endpoints");
    Close(chain.Vmp, 93f, .0001f, "summed module Vmp");
    Close(chain.RatedWatts, 1230f, .0001f, "string watts");
    Close(chain.AvailableDcWatts!.Value, 870f, .0001f, "modeled DC distinct from rated power");
    Close(chain.CableMetres, 3.6192f, .0001f, "four connected leads plus two extensions");
    Close(chain.RouteMetres, site.Reach(site.Cables[0]).Required + site.Reach(site.Cables[2]).Required, .0001f, "guide distance");
    Close(stats.RatedWatts, 2550f, .0001f, "site capacity includes unconnected modules");
    Close(stats.AvailableDcWatts!.Value, 1650f, .0001f, "site DC includes unconnected modules");
    site.Cables.RemoveAt(0);
    estimates.Remove(4);
    var split = StringStats.Calculate(site, estimates);
    Check(split.ConnectedCount == 4 && split.Unconnected.Count == 2, "disconnect updates inventory");
    Check(split.Strings[0].AvailableDcWatts == null && split.Strings[1].AvailableDcWatts.HasValue, "missing estimate stays unknown");
});

Section("Loose panels over independent racks", () =>
{
    var roof = Roof.Create(1, RoofStyle.Gable) with { Finish=Finish.Timber, Heading = 128, X = 17, Z = -4 };
    var rack = new Unit(1, 1, 0, -.22f, .12f, Module.Default, new Rack(Lift: .28f, Tilt: 19), Empty: true);
    var panel = new Unit(2, 1, 0, .137f, .039f, Module.Default, new Rack(Tilt: -7), HasMount: false);
    var site = new Project { Roofs = [roof], Units = [rack] };
    var face = site.Surface(panel);
    var baseline = panel.Plane(face);
    var preview = site.Resting(panel);
    Check(site.Fit(panel) == null && site.Units.Count == 1, "preview fits without inserting a panel");
    Check(preview.X == panel.X && preview.Y == panel.Y && preview.Mount == panel.Mount &&
          preview.Id == panel.Id && !preview.HasMount && !preview.Empty, "free position and preset preserved");
    Check(site.Fit(panel with { HasMount = true }) != null, "attached module still collides with rack");
    Check(site.Fit(rack with { Id = 7 }) != null, "overlapping racks rejected");
    site.Units.Add(panel);
    string saved = site.Snapshot();
    site.RestPanels();
    var loose = site.Units[1];
    Check(site.Units.Count == 2 && site.Units[0] == rack && loose == preview && site.Validate() == null,
        "loose module and rack stay separate");
    var support = rack.Plane(face);
    var resting = loose.Plane(face);
    float above = Vector3.Dot(resting.Center - support.Center, support.N);
    Check(Math.Abs(above)<.00001f && Vector3.Dot(support.N, resting.N) > .99999f,
        "offset module sits flush and parallel to the sloped rack");
    Check(Vector2.Distance(face.Local(resting.Center), new Vector2(panel.X, panel.Y)) < .00001f,
        "rack does not snap horizontal coordinates");
    Check(Math.Abs(loose.Footprint - rack.Footprint) < .00001f, "resting footprint follows rack angle");
    Check(site.Fit(rack) == null, "reverse overlap order is valid");
    Check(site.Fit(loose with { Id = 7 }) != null, "stacking loose modules rejected");
    Check(site.Fit(loose with { X = roof.Width }) != null, "deck edge still enforced");
    Check(ClampLayout.Sites(site).Count == 0, "loose panel does not acquire clamp sites");
    Check(site.Snapshot() == saved, "derived pose is transient");
    var restored = Project.Read(saved);
    Check(restored.Snapshot() == saved && restored.Units[1] == loose, "restore recalculates panel pose");
    site.RestPanels();
    Check(site.Units[1] == loose, "repeated resting never accumulates clearance");
    var onOtherFace = site.Resting(loose with { Side = 1 });
    Check(onOtherFace.RestLift == 0 && onOtherFace.RestTilt == 0, "only the same surface supports the panel");
    site.Units[0] = rack with { Mount = new Rack(Lift: .35f, Tilt: -12) };
    site.RestPanels();
    Check(site.Units[1].RestTilt == -12 && site.Units[1].X == panel.X && site.Units[1].Y == panel.Y,
        "changing rack tilt recomputes support in place");
    site.Units[0] = rack with { X = 3 };
    site.RestPanels();
    Check(site.Units[1].Plane(face) == baseline, "moving the rack away restores bare roof clearance");
    site.Units[0] = rack;
    site.RestPanels();
    site.Units.RemoveAt(0);
    site.RestPanels();
    Check(site.Units.Single() == panel, "rack removal leaves an independent bare panel");
    var low = rack with { X = -.46f, Mount = new Rack(Lift: .16f) };
    var high = rack with { Id = 3, X = .74f, Mount = new Rack(Lift: .32f) };
    site.Units.AddRange([low, high]);
    site.RestPanels();
    var spanning = site.Units[0];
    Check(site.Validate() == null && spanning.RestLift >= high.Mount.Lift,
        "panel spanning two racks clears the taller one");
    site.Units.Reverse();
    site.RestPanels();
    Check(site.Units[^1] == spanning, "support geometry is independent of insertion order");
});
Section("Rear data, polarity, lead lengths and rotation", () =>
{
    var panelLibrary=Module.Catalog;
    var source=panelLibrary.Where(m=>m.Source!="SAM / CEC").ToList();
    Check(panelLibrary.Count==22244 && source.Count==567, "catalog row count");
    Check(source.All(m=>m.Rear!=null) && panelLibrary.All(m=>m.Source!="SAM / CEC" || m.Rear==null), "rear source join");
    Check(source.Count(m=>m.RearData.HasDrawing)==507 && source.Count(m=>m.RearData.HasLengths)==559 &&
          source.Count(m=>m.RearData.HasPolarity)==265, "rear coverage");
    var deck=Roof.Create(1,RoofStyle.Flat).Faces().First();
    foreach(var spec in source)
    {
        foreach(bool horizontal in new[]{false,true})
        {
            var unit=new Unit(1,1,0,0,0,spec,new(),Landscape:horizontal,HasMount:false);
            var panel=unit.Plane(deck);
            foreach(bool positive in new[]{false,true})
            {
                var root=unit.Port(panel,positive);
                var tip=unit.FreeTip(panel,positive,deck);
                Check(Vector3.Distance(root,tip)<=spec.LengthOf(positive)+1e-5f, "loose tip reach "+spec.Name);
            }
            var diff=unit.Port(panel,true)-unit.Port(panel,false);
            var rearRight=unit.Module.RearData.EdgeGroup?(horizontal?-panel.U:panel.V):(horizontal?-panel.V:-panel.U);
            Check((Vector3.Dot(diff,rearRight)>0)==(spec.RearData.Side is "R" or "B"),"rear orientation "+spec.Name);
        }
    }
    Module Part(string name)=>source.Single(m=>m.Name==name);
    var ql6=Part("JinkoSolar JKM650N-66QL6-BDX");
    Check(ql6.RearData is {Boxes:2,Plus:.5f,Minus:.4f,HasPolarity:false},"model-specific QL6");
    Check(Part("JinkoSolar JKM570N-72HL4-BDV").RearData is {Boxes:3,Plus:1.4f,Minus:1.4f},"HL4");
    Check(Part("First Solar Series 6 FS-6460A").RearData is {Minus:0,Plus:.72f},"fixed negative connection");
    Check(Part("REC Group REC450AA PURE-RX").RearData is {Boxes:4,Side:"B"},"vertical edge");
    Check(!Part("AXITEC AC-450TGB/96BB").RearData.HasLengths,"conflicting length remains unknown");
    Check(Part("Mission Solar Energy MSE425SX9Z").RearData is {Boxes:1,Row:.067f,Inset:.52f},"single high box");
    Check(JsonSerializer.Deserialize<Module>(JsonSerializer.Serialize(ql6))==ql6, "save and reopen unequal lead lengths");
});
Section("Wiring preview agrees with drop", () =>
{
    var first = Roof.Create(1, RoofStyle.Flat);
    var second = Roof.Create(2, RoofStyle.Flat, 11);
    var a = new Unit(1,1,0,0,0,Module.Default,new(),HasMount:false);
    var b = a with { Id=2, RoofId=2 };
    var site = new Project { Roofs=[first,second], Units=[a,b] };
    var span=new Cable(1,2,50*.3048f,[]);
    Check(site.ConnectionIssue(span)==null,"long extension between separate roofs");
    var path=site.WirePath(span);
    Check(path.Min(p=>p.Y)>=first.Height-.00001f,"sag stays above both decks");
    Check(site.Joints(span,path).Count()==2,"extension has two visible connectors");
    site.Cables.Add(span);
    Check(site.Validate()==null,"drop agrees with preview");
    var loop=new Cable(2,1,50*.3048f,[]);
    Check(site.ConnectionIssue(loop)?.Contains("same string")==true,"closed loop preview");
    site.Cables.Clear();
    site.Roofs=[Roof.Create(1,RoofStyle.Gable)];
    site.Units[1]=b with {RoofId=1,Side=1};
    var ridge=span with {Extension=3.2f};
    Check(site.ConnectionIssue(ridge)?.Contains("crosses a roof")==true,"obstructed preview");
    var routed=ridge with {Via=[new Pin(1,0,0,-site.Surface(a).H/2)]};
    Check(site.ConnectionIssue(routed)?.Contains("short")==true,"guide consumes extra cable");
    routed=routed with {Extension=3.5f};
    Check(site.ConnectionIssue(routed)==null,"valid ridge guide "+site.ConnectionIssue(routed));
    site.Cables.Add(routed);
    Check(site.Validate()==null,"valid guided drop");
    Check(Project.Read(site.Snapshot()).Cables.Single().Via.Count==1,"guided connection reload");
});
Section("Update metadata and download guardrails", () =>
{
    const string repo="example/SolarEditor", version="v9999.0.0";
    var asset=GitHubUpdates.Asset;
    var digest="sha256:"+new string('a',64);
    UpdateRelease? Parse(string tag=version,bool draft=false,bool prerelease=false,string? hash=null,string? url=null,string? file=null)=>
        GitHubUpdates.ParseRelease(JsonSerializer.SerializeToElement(new{tag_name=tag,draft,prerelease,
            assets=new[]{new{name=file??asset,state="uploaded",id=5,size=10240,digest=hash??digest,
                browser_download_url=url??$"https://github.com/{repo}/releases/download/{tag}/{asset}"}}}),repo);
    void Invalid(Action test)
    {
        try {test();} catch(System.IO.InvalidDataException) {Check(true,"rejected");return;}
        Check(false,"invalid release accepted");
    }
    Check(GitHubUpdates.ValidRepository(repo) && Parse()?.AssetId==5,"stable release");
    Check(Parse("v0.0.0")==null,"ignore outdated");
    foreach(var bad in new[]{"owner/..","//","x//","x/y/","-x/y","x/y\n","a/b%20","a/b#","a/b?","a/b@"})
        Check(!GitHubUpdates.ValidRepository(bad),bad);
    foreach(var bad in new[]{"http://release-assets.githubusercontent.com/f","https://objects.githubusercontent.com.test/f","https://objects.githubusercontent.com@x/f","https://release-assets.githubusercontent.com:8443/f"})
        Check(!GitHubUpdates.AssetHost(new Uri(bad)),bad);
    foreach(var bad in new[]{"v1.0.0-rc","v1.1","v1.2.3.4","1.0.01","1.2.3+sha","v-1.0.0"})Invalid(()=>Parse(bad));
    Invalid(()=>Parse(draft:true));Invalid(()=>Parse(prerelease:true));
    Invalid(()=>Parse(hash:"sha1:"+digest));Invalid(()=>Parse(url:"https://example.com"));Invalid(()=>Parse(file:"Other.exe"));
});
Section("Swept rubber cable mesh", () =>
{
    var mesh = new Scene();
    const float radius = .004f;
    var o = Vector3.Zero;
    mesh.WireTube([], radius);
    mesh.WireTube([o, o, o], radius);
    mesh.WireTube([o, Vector3.UnitY], 0);
    Check(mesh.Vertices.Count == 0 && mesh.Indices.Count == 0, "no degenerate cable geometry");

    void Verify(IReadOnlyList<Vector3> path)
    {
        int offset = mesh.Vertices.Count, begin = mesh.Indices.Count;
        mesh.WireTube(path, radius);
        var points = mesh.Vertices.Skip(offset).ToArray();
        Check(points.Length >= 44 && points.All(v => v.Kind == 10 && v.Color.X == v.Color.Y &&
            v.Color.Y == v.Color.Z && v.Color.X < .3f && float.IsFinite(v.Point.LengthSquared()) &&
            MathF.Abs(v.Normal.Length() - 1) < .0001f), "rubber material and unit normals");
        Check(points.Any(v => v.Point == path[0]) && points.Any(v => v.Point == path[^1]), "both end caps");
        Check(mesh.Indices.Skip(begin).All(i => i >= offset && i < mesh.Vertices.Count), "isolated index range");
        var edges = new Dictionary<(Vector3,Vector3),int>();
        void Edge(Vector3 a, Vector3 b) => edges[(a,b)] = edges.GetValueOrDefault((a,b)) + 1;
        bool outward = true;
        for (int i = begin; i < mesh.Indices.Count; i += 3)
        {
            var a = mesh.Vertices[mesh.Indices[i]];
            var b = mesh.Vertices[mesh.Indices[i+1]];
            var c = mesh.Vertices[mesh.Indices[i+2]];
            var cross = Vector3.Cross(b.Point - a.Point, c.Point - a.Point);
            outward &= Vector3.Dot(cross, a.Normal + b.Normal + c.Normal) > 0;
            Edge(a.Point, b.Point); Edge(b.Point, c.Point); Edge(c.Point, a.Point);
        }
        Check(outward, "outward nondegenerate triangles");
        Check(edges.All(e => e.Value == 1 && edges.ContainsKey((e.Key.Item2,e.Key.Item1))), "watertight rim and joints");
    }
    Verify([o,o,Vector3.UnitY,Vector3.UnitY]);
    Check(mesh.Indices.Count == 120, "straight run with ten sides and two caps");
    Check(mesh.Vertices.Take(11).All(v => Math.Abs(v.Normal.Y) < .00001f &&
        Vector3.Distance(v.Point, v.Normal * radius) < .00001f), "radial normals and constant wire gauge");
    Verify([o,Vector3.UnitX,Vector3.UnitX,Vector3.One,Vector3.One + Vector3.UnitZ]);
    Verify(LeadPhysics.Hang(o, new Vector3(.2f,-.8f,.13f), 1.3f));
    Verify(LeadPhysics.Hang(o, -Vector3.UnitY, 1.7f));
    var fold = new Scene();
    fold.WireTube([o, Vector3.UnitZ, o], radius);
    Check(fold.Vertices.Count > 0 && fold.Vertices.All(v => float.IsFinite(v.Normal.X + v.Normal.Y + v.Normal.Z)),
        "reversal has finite normals");
});
Section("Mating solar hardware and insulated leads",()=>
{
    foreach(bool pin in new[]{true,false})
    foreach(bool joined in new[]{true,false})
    foreach(var forward in new[]{Vector3.UnitX,Vector3.UnitY,Vector3.Normalize(new Vector3(2,-3,1))})
    {
        var mesh=new Scene();
        var tip=new Vector3(1,2,3);
        mesh.SolarPlug(tip,forward,Vector3.UnitY,pin,joined);
        Check(mesh.Indices.Count>3000 && mesh.Indices.All(i=>i>=0 && i<mesh.Vertices.Count),"connector geometry");
        Check(mesh.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared()) && Math.Abs(v.Normal.Length()-1)<.001f),"finite shell normals");
        float Depth(Vertex v)=>Vector3.Dot(v.Point-tip,forward);
        Close(mesh.Vertices.Where(v=>v.Kind!=11).Min(Depth),-.05f,.000002f,"cable gland location");
        Check(mesh.Vertices.Any(v=>v.Kind==9)==!joined,"metal contact enclosed when mated");
        if(!joined)
        {
            Close(mesh.Vertices.Max(Depth),pin?0:.021f,.000002f,"recessed pin vs projecting insulated nose");
            Check(mesh.Vertices.Where(v=>v.Kind==9).Max(Depth)<(pin?0:.021f),"contact is recessed");
        }
    }
    var demo=new Project{Roofs=[Roof.Create(1,RoofStyle.Shed)],Units=[
        new(1,1,0,-.61f,0,Module.Default,new(),HasMount:false),new(2,1,0,.61f,0,Module.Default,new(),HasMount:false)]};
    var deck=demo.Surface(demo.Units[0]);
    foreach(var u in demo.Units)
    foreach(bool sign in new[]{true,false})
    {
        var f=u.Plane(deck);
        var root=u.Port(f,sign);
        var end=u.FreeTip(f,sign,deck);
        var len=u.Module.LengthOf(sign);
        var pose=Scene.LoosePose(root,end,u.Outward(f,sign),deck.N,sign,len,1);
        var mesh=new Scene();
        mesh.LooseWire(pose,root,len,deck,true,owner:u);
        Check(mesh.Vertices.Any(v=>v.Kind==10 && Vector3.Distance(v.Point,pose.Gland)<.001f),"jacket meets the gland");
        Check(mesh.Vertices.Any(v=>v.Kind==9),"open plug shows a contact");
        Check(Vector3.Distance(root,end)<=len+.00001f && end==pose.Tip,"fixed tip and reach");
    }
    foreach(float extension in new[]{0f,.9144f})
    {
        var c=new Cable(1,2,extension,[]);
        var mesh=new Scene();mesh.CableAssembly(demo,c,true,1);
        Check(mesh.Vertices.Count(v=>v.Kind==8)>(extension>0?8500:4200),"connected shells");
        Check(mesh.Vertices.Any(v=>v.Kind==10) && !mesh.Vertices.Any(v=>v.Kind==9),"rubber cable with enclosed contacts");
        Check(mesh.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())),"finite assembly");
    }
});
Section("Connected joint reach and roof constraints", () =>
{
    var o = Vector3.Zero;
    var x = Vector3.UnitX;
    var y = Vector3.UnitY;
    var z = Vector3.UnitZ;
    var flat = Roof.Create(1, RoofStyle.Ground).Faces().First();
    var slope = Roof.Create(2, RoofStyle.Gable).Faces().First();
    void Expected(Vector3 actual, Vector3 expected, string label) =>
        Close(Vector3.Distance(actual, expected), 0, .00001f, label);
    Expected(JointLimits.Constrain(z, o, -x, 2, x, 2), z, "free motion");
    Expected(JointLimits.Constrain(y, o, o, 0, x, 1), o, "first lead pinned");
    Expected(JointLimits.Constrain(y, o, x, 1, o, 0), o, "second lead pinned");
    Expected(JointLimits.Constrain(4*y, o, o, 1, o, 2), y, "concentric balls");
    Expected(JointLimits.Constrain(4*y, o, -x, 1, x, 1), o, "external tangency");
    Expected(JointLimits.Constrain(4*y, o, -.6f*x, 1, .6f*x, 1), .8f*y, "both leads tight");
    Expected(JointLimits.Constrain(z-3*y, o, -x, 2, x, 2, flat), z, "roof only");
    Expected(JointLimits.Constrain(2*x-y, o, .6f*y, 1, o, 5, flat), .8f*x, "roof and one lead");
    Expected(JointLimits.Constrain(2*z-2*y, o, -.6f*x+.4f*y, 1, .6f*x+.4f*y, 1, flat),
        MathF.Sqrt(.48f)*z, "roof and both leads tight");
    Expected(JointLimits.Constrain(2*z-2*y, o, -y, 1, o, 4, flat), o, "roof tangency");
    Expected(JointLimits.Constrain(slope.Center + slope.U - slope.N, slope.Center,
        slope.Center, 3, slope.Center, 4, slope), slope.Center + slope.U, "pitched roof");

    var random = new Random(1329);
    float R() => random.NextSingle();
    Vector3 Offset() => new(2*R()-1, 2*R()-1, 2*R()-1);
    for (int i = 0; i < 6000; ++i)
    {
        Face? deck = (i % 3) switch { 0 => null, 1 => flat, _ => slope };
        var current = deck?.Point(R(), R(), .02f+R()) ?? Offset();
        var a = current + Offset();
        var b = current + Offset();
        float ra = Vector3.Distance(a,current) + .001f + R();
        float rb = Vector3.Distance(b,current) + .001f + R();
        var desired = current + 5*Offset();
        var p = JointLimits.Constrain(desired,current,a,ra,b,rb,deck);
        if (!(Vector3.Distance(p,a) <= ra && Vector3.Distance(p,b) <= rb) ||
            deck != null && Vector3.Dot(p-deck.Center,deck.N) < 0)
            throw new Exception("Infeasible connector at " + i);
        if (Vector3.Dot(desired-p, current-p) > .0001f ||
            Vector3.Distance(p,JointLimits.Constrain(desired,current,b,rb,a,ra,deck)) > .0001f)
            throw new Exception("Projection or lead symmetry failed at " + i);
    }
});
Section("Loose plugs move with the module", () =>
{
    var roof=Roof.Create(1,RoofStyle.Flat);
    var deck=roof.Faces().Single();
    var spec=Module.Default with { Rear=new RearSpec(3,.5f,.18f,"R",.60f,.21f) };
    var unit=new Unit(1,1,0,0,0,spec,new Rack());
    var site=new Project { Roofs=[roof], Units=[unit] };
    string legacy=site.Snapshot();
    Check(!legacy.Contains("PositiveTip") && !legacy.Contains("NegativeTip") &&
        Project.Read(legacy).Snapshot()==legacy,"unparked saves retain the old format");
    var plane=unit.Plane(deck);
    var positive=unit.Port(plane,true)+plane.U*.16f+plane.V*.09f+plane.N*.021f;
    var negative=unit.Port(plane,false)-plane.U*.08f;
    var parked=unit.WithFreeTip(deck,true,positive).WithFreeTip(deck,false,negative);
    site.Units[0]=parked;
    var saved=site.Snapshot();
    var restored=Project.Read(saved).Units.Single();
    Check(restored==parked && Vector3.Distance(positive,restored.FreeTip(plane,true,deck))<1e-5f &&
        Vector3.Distance(negative,restored.FreeTip(plane,false,deck))<1e-5f,"both independent plug offsets survive JSON");
    var clear=restored.ClearFreeTip(true);
    Check(clear.FreeTip(plane,true,deck)==unit.FreeTip(plane,true,deck) &&
        clear.ClearFreeTip(false)==unit && Vector3.Distance(negative,clear.FreeTip(plane,false,deck))<1e-5f,
        "reset one plug without moving its opposite");
    var slope=(Roof.Create(1,RoofStyle.Shed) with { Heading=43,Pitch=24 }).Faces().Single();
    var rotated=restored with { Landscape=true,X=1.3f,Y=-.2f,Mount=new Rack(Tilt:12) };
    var p=rotated.Plane(slope);
    var expected=rotated.Port(p,true)+p.V*.16f-p.U*.09f+p.N*.021f;
    Check(Vector3.Distance(expected,rotated.FreeTip(p,true,slope))<1e-5f,
        "local offset follows translation, roof heading, pitch, tilt and landscape rotation");
    var second=rotated.WithFreeTip(slope,true,expected) with { Landscape=false };
    var portrait=second.Plane(slope);
    expected=second.Port(portrait,true)+portrait.U*.16f+portrait.V*.09f+portrait.N*.021f;
    Check(Vector3.Distance(expected,second.FreeTip(portrait,true,slope))<1e-5f,"save in landscape and restore to portrait");
    var bare=unit with { HasMount=false };
    var face=bare.Plane(deck);
    var root=bare.Port(face,false);
    var far=bare.WithFreeTip(deck,false,root+face.U*30-deck.N*2);
    var tip=far.FreeTip(face,false,deck);
    Close(Vector3.Distance(root,tip),.21f,.00001f,"factory lead reach with low cable exit");
    Check(Vector3.Dot(tip-deck.Center,deck.N)>=.01399f,"parked loose plug clears deck");
    var shortLead=parked with { Module=spec with { Rear=spec.Rear! with { Plus=.02f,Minus=0 } } };
    Close(Vector3.Distance(shortLead.Port(plane,true),shortLead.FreeTip(plane,true,deck)),.02f,.00001f,
        "stored offset respects a shorter replacement lead");
    var fixedEnd=shortLead.WithFreeTip(deck,false,negative);
    Check(fixedEnd.FreeTip(plane,false,deck)==fixedEnd.Port(plane,false),"zero-length bulkhead stays anchored");
});
Section("Positive socket sleeves", () =>
{
    var deck=Roof.Create(1,RoofStyle.Flat).Faces().First();
    var x=deck.U;
    var root=deck.Center+deck.N*.15f;
    foreach(bool detail in new[]{false,true})
    foreach(bool plus in new[]{false,true})
    foreach(bool extension in new[]{false,true})
    {
        var mesh=new Scene();
        var plug=new PlugPose(root+x*.8f,x,plus,1);
        mesh.LooseWire(plug,root,.8f,deck,detail,extension?.30f:-1);
        var red=mesh.Vertices.Where(v=>v.Kind==11).ToArray();
        Check(red.All(v=>v.Color.X>.7f && v.Color.Y<.1f && v.Color.Z<.1f),"sleeve colour");
        Check(mesh.Vertices.Where(v=>v.Kind==10).All(v=>v.Color.X==v.Color.Y && v.Color.Y==v.Color.Z),"black jacket");
        float At(Vertex v)=>Vector3.Dot(v.Point-root,x);
        bool Tip(Vertex v)=>Math.Abs(At(v)-.745f)<.005f;
        bool Joint(Vertex v)=>Math.Abs(At(v)-(plus?.245f:.355f))<.005f;
        Check(red.Any(Tip)==plus && red.Any(Joint)==extension &&
              red.All(v=>plus && Tip(v) || extension && Joint(v)),"positive sockets only, either drag direction");
    }
    foreach(bool joined in new[]{false,true})
    {
        var bands=Scene.Couplers(joined).Vertices.Where(v=>v.Kind==11).ToArray();
        Check(bands.Length>0 && bands.All(v=>v.Point.X<0),"only socket side marked in inspector");
    }
    var fixedPort=new Scene();
    fixedPort.LooseWire(new(root,x,true,1),root,0,deck,true);
    Check(!fixedPort.Vertices.Any(v=>v.Kind==11),"fixed port has no jacket to mark");
    var site=new Project{Roofs=[deck.Roof],Units=[
        new(1,1,0,-.61f,0,Module.Default,new(),HasMount:false),
        new(2,1,0,.61f,0,Module.Default,new(),HasMount:false)]};
    foreach(float extra in new[]{0f,.9144f})
    {
        var c=new Cable(1,2,extra,[]);
        var path=site.WirePath(c);
        var mesh=new Scene();
        mesh.CableAssembly(site,c,true,1);
        var bands=mesh.Vertices.Where(v=>v.Kind==11).ToArray();
        var joints=site.Joints(c,path).ToArray();
        Check(joints.Length==(extra>0?2:1) && joints.All(j=>bands.Any(v=>
            Math.Abs(Vector3.Distance(v.Point,j.Center)-.055f)<.015f)),"band behind each positive gland");
        Check(path.SequenceEqual(site.WirePath(c)),"marker does not change cable path");
    }
});
Section("Local solar clock and daylight saving", () =>
{
    foreach (var (text,hour,minute) in new[] { ("9:00",9,0), ("09:15",9,15), ("1300",13,0),
        ("0000",0,0), ("2359",23,59), (" 17:00 ",17,0) })
        Check(Sky.TryClock(text,out var parsed) && parsed == new TimeOnly(hour,minute), "parse " + text);
    foreach (var bad in new[] { "2400", "7:3", "12:60", "abcd", "", "-100", "13:00:00" })
        Check(!Sky.TryClock(bad, out _), "reject " + bad);
    var equator = new Sky(Latitude:0,Longitude:0,Offset:0);
    var day = new DateTime(2026,3,20);
    var morning = equator.AtLocal(day.AddHours(9));
    var afternoon = morning.AtLocal(day.AddHours(15));
    Check(morning.Mode == Mode.Location && morning.At().Sun.X > 0 && afternoon.At().Sun.X < 0,
        "east in morning, west in afternoon");
    Check(morning.Time.Hour == 9 && afternoon.Time.Hour == 15 && afternoon.At().Ghi > 0, "immutable clock");
    Check(equator.AtLocal(day).At() is { Dni:0, Dhi:0, Ghi:0 }, "night has no irradiance");
    var weather = equator with { Mode=Mode.Weather, WeatherTime=day, LiveDirect=800, LiveDiffuse=50,
        LiveGlobal=700, LiveTemperature=18, WeatherOffset=0, Offset=5.75f };
    Check(weather.At() is { Dni:0, Dhi:0, Ghi:0, Temp:18 }, "night overrides stale weather radiation");
    var manual = weather.AtUtc(day.AddHours(3.25));
    Check(manual.Time.Hour==9 && manual.Time.Minute==0 && manual.Offset==5.75f && manual.WeatherOffset==0,
        "fixed offset distinct from weather snapshot");
    var ny = new Sky(Zone:"Eastern Standard Time", Offset:-5, Latitude:40.7f, Longitude:-74);
    Check(ny.AtLocal(new DateTime(2026,1,15,13,0,0)).Offset==-5 &&
        ny.AtLocal(new DateTime(2026,7,15,13,0,0)).Offset==-4, "seasonal UTC offsets");
    bool skipped = false;
    try { ny.AtLocal(new DateTime(2026,3,8,2,30,0)); } catch (InvalidOperationException) { skipped = true; }
    Check(skipped,"spring gap rejected");
    var utc = new DateTime(2026,11,1,5,30,0,DateTimeKind.Utc);
    var first = ny.AtUtc(utc);
    var second = ny.AtUtc(utc.AddHours(1));
    Check(first.Time == second.Time && first.Time.Hour==1 && first.Offset==-4 && second.Offset==-5 &&
        first.AtLocal(first.Time).Offset==-4,"both repeated-hour occurrences");
});
Section("Attachment matrix across surfaces and finishes", () =>
{
    int choices=0;
    List<string> table=["Surface,Covering,Pitch_degrees,Thickness_mm,Attachment,Result,Reason"];
    foreach(var style in Enum.GetValues<RoofStyle>())
    foreach(var material in Enum.GetValues<Finish>())
    {
        var roof=Roof.Create(1,style) with {Finish=material,Thickness=RoofCover.For(material).LayerMm/1000};
        Check(roof.Cover.Name!="Other or unknown" || material==Finish.Unknown,"cover recorded "+material);
        bool flat=style==RoofStyle.Flat;
        HashSet<Support> allowed=style switch
        {
            RoofStyle.Carport=>[Support.CrossRail],
            RoofStyle.Balcony=>[Support.BalconyHook],
            RoofStyle.Ground=>[Support.Tripod,Support.GroundPost,Support.SunGoldFrame,
                Support.Ballast,Support.HingedTriangle,Support.SocketLegs],
            _=>material switch {
                Finish.Shingle when flat=>[],
                Finish.Shingle=>[Support.FlashFoot,Support.Stanchion],
                Finish.Tile or Finish.FlatTile or Finish.STile or Finish.WTile=>[Support.TileHook],
                Finish.Corrugated=>[Support.CorrugatedSaddle],
                Finish.Tin when flat=>[Support.RibBracket],
                Finish.Tin=>[Support.MiniRail,Support.RibBracket],
                Finish.StandingSeam or Finish.DoubleLock or Finish.AngleSeam or Finish.SnapLock=>[Support.SeamClamp],
                Finish.AluminiumRib when !flat=>[Support.MiniRail],
                Finish.Epdm or Finish.Pvc or Finish.Tpo or Finish.BuiltUp or Finish.ModifiedBitumen when flat=>[Support.Ballast],
                Finish.Concrete when flat=>[Support.CrossRail,Support.BondedBase,Support.Ballast,
                    Support.Tripod,Support.SocketLegs,Support.HingedTriangle],
                Finish.Timber when flat=>[Support.CrossRail,Support.TPost,Support.Tripod,Support.SocketLegs,Support.HingedTriangle],
                Finish.Concrete=>[Support.CrossRail],
                Finish.Timber=>[Support.CrossRail,Support.TPost],
                _=>[]
            }
        };
        var site=new Project{Roofs=[roof]};
        var ratings=MountFit.Options(roof);
        Check(ratings.Length==17 && ratings.Select(x=>x.Mount.Type).Distinct().Count()==17,"all attachment choices");
        Check(ratings.Where(x=>x.Reason==null).Select(x=>x.Mount.Type).ToHashSet().SetEquals(allowed),$"picker for {style} {material}");
        Check(ratings.Take(allowed.Count).All(x=>x.Reason==null),"matches first");
        Check(MountFit.FirstMatch(roof)?.Type==ratings.FirstOrDefault(x=>x.Reason==null)?.Mount.Type,"default recommendation");
        Check(Project.Read(site.Snapshot()).Roofs.Single().Finish==material,"cover persists");
        foreach(var type in Enum.GetValues<Support>())
        {
            var rack=new Rack(type,Tilt:MountFit.Adjustable(type)?30:0);
            var u=new Unit(1,1,0,0,0,Module.Default,rack,Landscape:style==RoofStyle.Balcony,Empty:true);
            var issue=MountFit.Issue(roof,rack);
            var expected=allowed.Contains(type);
            choices++;
            var label=$"{style} {material} {type}";
            var option=ratings.Single(x=>x.Mount.Type==type);
            table.Add(FormattableString.Invariant($"{style},\"{roof.Cover.Name}\",{roof.Pitch},{roof.Thickness*1000:0.###},\"{option.Name}\",{(expected?"Modeled":"Blocked")},\"{issue}\""));
            Check((issue==null)==expected,label+" suitability");
            Check((site.Fit(u)==null)==expected,label+" rack placement");
            Check((site.Fit(u with {Empty=false})==null)==expected,label+" combined placement");
            Check(site.Fit(u with {Empty=false,HasMount=false})==null,label+" bare panel remains free");
            site.Units=[u];
            Check((site.Validate()==null)==expected,label+" save validation");
        }
    }
    Check(choices==17*10*44,"all 17 attachments on 10 surfaces and 44 coverings");
    var deck=Roof.Create(1,RoofStyle.Shed);
    foreach(var (material,pitch,mm,valid) in new[]{
        (Finish.Tin,5f,.4f,true),(Finish.Tin,75f,.4f,true),(Finish.Tin,4.99f,.9f,false),
        (Finish.Tin,75.1f,.9f,false),(Finish.Tin,14f,.39f,false),(Finish.AluminiumRib,12f,.49f,false),
        (Finish.AluminiumRib,12f,.5f,true),(Finish.Sandwich,12f,100f,false)})
        Check((MountFit.Issue(deck with {Pitch=pitch,Finish=material,Thickness=mm/1000},new Rack(Support.MiniRail))==null)==valid,"sheet limits");
    foreach(float pitch in new[]{0,5,5.01f,10})
        Check((MountFit.FirstMatch(deck with {Pitch=pitch,Finish=Finish.Tpo})?.Type==Support.Ballast)==(pitch<=5),"membrane slope");
    foreach(float pitch in new[]{0,9,9.46f,9.47f,30,45,45.01f})
        Check((MountFit.FirstMatch(deck with {Pitch=pitch,Finish=Finish.Shingle})!=null)==(pitch is >=9.47f and <=45),"shingle slope");
    Check(MountFit.FirstMatch(deck with {PreferredMount=new Rack(Support.CrossRail)})?.Type==Support.SeamClamp,"ignore stale L-foot");
    Check(MountFit.FirstMatch(deck with {Finish=Finish.Tin,PreferredMount=new Rack(Support.MiniRail)})?.Type==Support.MiniRail,"keep valid mini rail");
    Check(MountFit.FirstMatch(deck with {Finish=Finish.Tin,Thickness=.0003f,PreferredMount=new Rack(Support.MiniRail)})?.Type==Support.RibBracket,"fallback for a thin sheet");
    foreach(var id in Enum.GetValues<Finish>())
    {
        var mesh=Scene.RoofSample(deck with {Finish=id});
        Check(mesh.Vertices.Count>0 && mesh.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared()+v.Normal.LengthSquared())),"cover geometry "+id);
    }
    if(Environment.GetEnvironmentVariable("SOLAR_MATRIX_CSV") is string file)
        System.IO.File.WriteAllLines(file,table,System.Text.Encoding.UTF8);
    var ground=Roof.Create(1,RoofStyle.Ground);
    var old=new Project{Roofs=[Roof.Create(1,RoofStyle.Gable)],
        Units=[new(1,1,0,0,0,Module.Default,new Rack(Support.Tripod,Tilt:20))]};
    var loaded=Project.Read(old.Snapshot());
    var retained=loaded.UnsupportedMounts();
    Check(retained.Count==1 && loaded.Validate(retained)==null,"old mismatch opens for repair");
    var installed=loaded.Units[0];
    loaded.Units[0]=installed with {Landscape=!installed.Landscape};
    Check(loaded.Validate(retained)!=null,"legacy rotation rejected");
    loaded.Units[0]=installed with {Module=installed.Module with {Width=.87f}};
    Check(loaded.Validate(retained)!=null,"legacy resize rejected");
    loaded.Units[0]=installed;
    loaded.Clamps.Add(new(ClampLayout.Sites(loaded).First().Key));
    Check(loaded.Validate(retained)!=null,"new clamp on unsupported legacy rack rejected");
    var withClamp=loaded.UnsupportedMounts();
    Check(loaded.Validate(withClamp)==null,"existing clamp preserved");
    loaded.Clamps.Clear();
    Check(loaded.Validate(withClamp)==null,"old clamp removable");
    loaded.Units[0]=loaded.Units[0] with {Empty=true};
    var oldRack=loaded.UnsupportedMounts();
    loaded.Units[0]=loaded.Units[0] with {Empty=false};
    Check(loaded.Validate(oldRack)!=null,"old incompatible rack cannot be fitted");
    loaded.Units.Add(loaded.Units[0] with {Id=2,X=2});
    Check(loaded.Validate(retained)!=null,"older projects cannot bypass new checks");
    foreach(int degree in new[]{19,20,21,25,30,35,40,41})
    {
        var rack=new Rack(Support.SunGoldFrame,.45f,degree);
        bool detent=degree>=20 && degree<=40 && degree%5==0;
        Check((MountFit.Issue(ground,rack)==null)==detent,"frame detent "+degree);
        if(!detent)continue;
        var sample=new Project{Roofs=[ground],Units=[new(1,1,0,0,0,Module.Default,rack,Empty:true)]};
        var reopen=Project.Read(sample.Snapshot());
        Check(reopen.Units[0].Mount==rack && reopen.Clamps.Count==0,"unclamped rack reopens "+degree);
        var lower=new Scene();lower.AttachmentGeometry(rack,false);
        var raised=new Scene();raised.AttachmentGeometry(rack with {Lift=.69f},false);
        Check(!lower.Vertices.SequenceEqual(raised.Vertices),"adjustable post height");
    }
});

Section("Constrained joints, tucked bends and fixed sockets", () =>
{
    var roof=Roof.Create(1,RoofStyle.Flat);
    var deck=roof.Faces().Single();
    var a=new Unit(1,1,0,-.61f,0,Module.Default,new Rack());
    var b=a with {Id=2,X=.61f};
    var site=new Project{Roofs=[roof],Units=[a,b]};
    var c=new Cable(1,2,0,[]);
    var path=site.WirePath(c);
    var before=site.Joints(c,path).Single().Center;
    var target=(path[0]+path[^1])*.5f+deck.V*.08f;
    var moved=site.MoveGrip(new(c,.6f,before,0),target,out var limited);
    Check(!limited && site.RouteIssue(moved)==null,"available slack can be moved");
    site.Join(moved);
    var joint=site.Joints(moved,site.WirePath(moved)).Single().Center;
    Close(Vector3.Distance(joint,target),0,.0001f,"connector stays at requested position");
    var far=site.MoveGrip(new(moved,.6f,joint,0),joint+deck.U*30,out limited);
    Check(limited && site.RouteIssue(far)==null,"pulling past reach clamps both ends");
    var bend=(joint+path[0])*.5f+deck.V*.04f;
    var tucked=site.MoveGrip(new(moved,.3f,bend,-1),bend,out _);
    site.Cables[0]=tucked;
    Check(site.Validate()==null && tucked.Tucks?.Count==2,"independent bend added");
    var restored=Project.Read(site.Snapshot());
    var wire=restored.Cables.Single();
    Check(restored.Stops(wire).Any(s=>Vector3.Distance(s.Position,bend)<.0001f),"tucked bend survives reopen");
    restored.Unplug(wire);
    Check(restored.Cables.Count==0,"unplug");
    var loose=Project.Read(restored.Snapshot());
    foreach(var unit in loose.Units)
    {
        var tip=unit.FreeTip(unit.Plane(deck),unit.Id==1,deck);
        Check(Vector3.Distance(tip,joint)<.04f,"unplug stays near mating point after reopen");
    }
    var module=Module.Default with {Width=1.216f,Height=2.3f,Rear=new RearSpec(2,.555f,.095f,"R",.5f,0)};
    site.Units=[a with {X=-.63f,Module=module},b with {X=.63f,Module=module}];
    var ext=new Cable(2,1,15.24f,[]);
    site.Cables=[ext];
    var run=site.WirePath(ext);
    var both=site.Joints(ext,run).ToArray();
    Check(site.Validate()==null && both.Length==2 && both[^1].Center==run[^1],"50 ft extension includes fixed end");
    site.Unplug(ext);
    Check(site.Units[0].NegativeTip==null,"bulkhead remains fixed");
});
Section("Concave roof outlines",()=>
{
    PlanPoint[] u=[new(10,12),new(20,12),new(20,20),new(18,20),new(18,15),new(17,15),new(17,20),new(10,20)];
    Check(Roof.OutlineIssue([new(0,0),new(3,3),new(0,3),new(3,0)])!=null,"bow tie");
    Check(Roof.OutlineIssue([new(0,0),new(3,0),new(1,0),new(2,2)])!=null,"backtracking");
    Check(Roof.OutlineIssue([new(0,0),new(2,0),new(2,2),new(1,0),new(0,2)])!=null,"touching edge");
    Check(Roof.OutlineIssue([new(float.NaN,0),new(2,0),new(1,2)])!=null,"non-finite vertex");
    foreach(float pitch in new[]{0f,34f})
    foreach(bool reverse in new[]{false,true})
    {
        var points=reverse?u.Reverse().ToList():u.ToList();
        points.Add(points[0]);
        var roof=Roof.FromOutline(5,points,pitch,3,Finish.Concrete,.15f,118,7,9);
        Check(roof.Width==10 && roof.Depth==8 && roof.PlanOutline().Count==8,"normalize one closing point");
        var face=roof.Faces().Single();
        var notch=face.Point(2.5f,1);
        Check(!face.Contains(2.5f,1) && !float.IsFinite(face.Hit(notch+face.N,-face.N)),"cutout picks and shadows");
        Check(float.IsFinite(face.Hit(face.Point(0,1)+face.N,-face.N)),"solid area hit");
        Check(face.Contains(1,1) && face.Contains(4,1) && !face.Contains(1,1,6,1),"notch inside footprint despite valid centre and corners");
        Check(face.Contains(1,1,2,1),"edge contact allowed");
        var site=new Project{Roofs=[roof]};
        var unit=new Unit(1,5,0,1,1,Module.Default with {Width=6,Height=1},new());
        Check(site.Fit(unit)!=null && site.Fit(unit with { Y=-2.5f })==null,"reject bridge in project fit");
        Check(unit.Plane(face).Contains(2.5f,0),"module plane remains rectangular");
        var resized=roof with {Width=20,Depth=12};
        Check(!resized.Faces().Single().Contains(5,1) && resized.PlanOutline().Max(p=>p.X)==10,"resized opening");
        Check(!Project.Read(site.Snapshot()).Roofs.Single().Faces().Single().Contains(2.5f,1),"opening survives save");
    }
});
Section("Regional presets",()=>
{
    var library=RegionalRoofs.All;
    Check(library.Length>=20 && library.Select(p=>p.Region).Distinct().Count()>=8,"regional coverage");
    Check(library.Any(p=>p.Place.Contains("Saipan")),"Marianas example");
    foreach(var item in library)
    {
        var sample=item.Template;
        var project=new Project{Roofs=[sample with {Id=1}]};
        Check(sample.X==0 && sample.Z==0 && sample.PreferredMount==null && project.Validate()==null,item.Place+" independent template");
        Check(Project.Read(project.Snapshot()).Snapshot()==project.Snapshot(),item.Place+" round trip");
        var mesh=Scene.RoofSample(sample);
        Check(mesh.Vertices.Count>0 && mesh.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared()+v.Normal.LengthSquared())),item.Place+" mesh");
        Check(sample.Faces().Any(f=>f.Contains(0,0,.85f,1.4f)),item.Place+" usable face");
    }
});
Section("Pitched outline ridge and split islands",()=>
{
    PlanPoint[] corners=[new(0,0),new(10,0),new(10,8),new(7,8),new(7,2),new(4,2),new(4,6),new(0,6)];
    foreach(bool reversed in new[]{false,true})
    foreach(var (alongDepth,fraction,count) in new[]{(true,.35f,2),(true,.4f,2),(false,.5f,3),(false,.25f,3),(false,.2f,2)})
    {
        var source=Roof.FromOutline(11,reversed?corners.Reverse():corners,9,3,Finish.Tile,.072f,127,18,-13)
            with {Width=12,Depth=10};
        var parts=RoofRidge.Split(source,22,alongDepth,fraction,21);
        Check(parts.Count==count && parts[0].Id==11 && parts[1].Id==22 &&
            parts.Select(r=>r.Id).Distinct().Count()==count,"isolated sections have unique IDs");
        var run=alongDepth?source.Width:source.Depth;
        float height=source.Height+run*Math.Max(fraction,1-fraction)*MathF.Tan(21*MathF.PI/180);
        var perpendicular=alongDepth?source.East:source.South;
        foreach(var part in parts)
        {
            var face=part.Faces().Single();
            Check(part.Style==RoofStyle.Outline && part.Height==source.Height &&
                part.Finish==source.Finish && part.Thickness==source.Thickness,"eaves and material preserved");
            var top=face.Point(0,-face.H/2);
            Close(top.Y,height,.0001f,"common ridge height");
            Close(Vector3.Dot(top-source.Origin,perpendicular),run*(fraction-.5f),.0001f,"ridge position");
        }
        var saved=new Project{Roofs=parts};
        var loaded=Project.Read(Project.Read(saved.Snapshot()).Snapshot());
        var planes=loaded.Roofs.SelectMany(r=>r.Faces()).ToList();
        var original=source.Faces().Single();
        bool same=true;
        for(int i=0;i<43;i++)
        for(int j=0;j<37;j++)
        {
            var p=source.Origin+source.East*(source.Width*((i+.37f)/43-.5f))
                +source.South*(source.Depth*((j+.67f)/37-.5f))+Vector3.UnitY*40;
            int hits=planes.Count(f=>float.IsFinite(f.Hit(p,-Vector3.UnitY)));
            same&=hits==(float.IsFinite(original.Hit(p,-Vector3.UnitY))?1:0);
        }
        Check(same,"same rotated footprint after two save/load cycles");
    }
    var sample=Roof.Create(17,RoofStyle.Outline);
    foreach(var (fraction,pitch) in new[]{(.02f,21f),(.1f,75f),(float.NaN,30f)})
    {
        bool rejected=false;
        try{RoofRidge.Split(sample,18,false,fraction,pitch);}
        catch(InvalidOperationException){rejected=true;}
        Check(rejected,"invalid or too steep split");
    }
});
Section("Local roof image decoding", () =>
{
    string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
    try
    {
        var source = System.Windows.Media.Imaging.BitmapSource.Create(3, 1, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null,
            new byte[] { 0,0,0,0, 0,0,0,255, 0,0,255,255 }, 12);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(source));
        using (var stream = System.IO.File.Create(file)) encoder.Save(stream);
        var image = RoofPlan.DecodeTrace(file);
        using var exclusive = System.IO.File.Open(file, System.IO.FileMode.Open,
            System.IO.FileAccess.ReadWrite, System.IO.FileShare.None);
        Check(image.IsFrozen && image.Format == System.Windows.Media.PixelFormats.Gray8 && exclusive.Length > 0,
            "underlay pixels are detached from the source file");
        byte[] gray = new byte[3];
        image.CopyPixels(gray, 3, 0);
        Check(gray.SequenceEqual(new byte[] { 255,0,54 }), "transparency becomes white and linework stays dark");
    }
    finally { System.IO.File.Delete(file); }
});
Section("Cable limits, deck clearance and slack",VerifyWirePhysics);
Section("High-resolution navigation",()=>{
    var input=new FlightInput();
    input.Change(Key.W,true,10.25,false);
    Close(input.Advance(11.75,false).Distance,.00675f,1e-6f,"fractional movement");
    Close(input.Change(Key.W,false,12.25,false).Distance,.00225f,1e-6f,"fractional release");
    Check(input.Advance(1000,false)==default,"released camera stops");
    Check(FlightTime.Event(100,0,0)==100 && FlightTime.Event(100,40,0)==60,"delayed key time");
    Check(FlightTime.Event(100,int.MinValue+19,int.MaxValue-20)==60,"message clock wrap");
    Check(!Studio.StartsDrag(new(1,1),new(3,3)) && Studio.StartsDrag(new(1,1),new(5,1)),"click vs drag");
});
Section("Equipment catalog, covers and terminals",()=>{
    var catalog=EquipmentCatalog.All;
    Check(catalog.Length>2400 && catalog.Select(x=>x.Id).Distinct().Count()==catalog.Length,"catalog IDs");
    foreach(var d in catalog)
    {
        Check(d.WidthMm>0 && d.HeightMm>0 && d.DepthMm>0,"positive dimensions");
        Check(d.Ports.Length==d.Ports.Distinct().Count() && (d.Ports.Length>0 || d.Estimated),"terminal labels");
        if(d.Ports.Length==0)continue;
        var spots=new HashSet<Vector3>();
        for(int i=0;i<d.Ports.Length;i++)
        {
            var point=Scene.TerminalPoint(d,Vector3.Zero,i);
            Check(spots.Add(point) && float.IsFinite(point.LengthSquared()),"unique terminals "+d.Id);
        }
        foreach(bool open in new[]{true,false})
        {
            var scene=new Scene();scene.DrawDevice(d,Vector3.Zero,open,false,open);
            Check(scene.Vertices.Count>0 && scene.Indices.All(i=>i>=0 && i<scene.Vertices.Count),"equipment mesh "+d.Id);
        }
    }
    Check(EquipmentCatalog.Find("eg4-lp4-48-v2").Ports.SequenceEqual(["BAT+","BAT2+","BAT-","BAT2-","BMS IN","BMS OUT"]),
        "dual battery contacts and logical data link");
    Check(EquipmentCatalog.Find("inv-eg4-6000xp").Ports.Contains("PV2-"),"two independent PV inputs");
});
Section("Equipment hover identification",()=>{
    var ui=new BoardSession(new Project());ui.Practice();
    string? Body(int id)
    {
        var d=ui.Board.Part(id);
        return ui.HoverLabel(ui.Projected(d.Center+Vector3.UnitZ*d.Spec.DepthMm*.0005f));
    }
    Check(Body(3)?.Contains("Battery breaker")==true,"practice battery switch label");
    Check(Body(6)?.Contains("PV disconnect")==true,"practice PV switch label");
    Check(Body(7)?.Contains("split-phase circuits")==true,"load explained");
    Check(ui.HoverLabel(new(2,2))==null && ui.HoverLabel(new(-100,-100))==null,"no empty space labels");
    var jack=ui.Projected(ui.Board.Part(3).Pin("DC IN +"));
    Check(ui.HoverLabel(jack)?.Contains("DC IN +")==true,"name preserves terminal details");
    foreach(var spec in EquipmentCatalog.All.Where(s=>s.Kind==DeviceKind.Breaker))
    {
        var d=new BoardPart(1,spec.Id,0,0);
        var site=new Project();
        site.SetEquipment(new(new(),[d],[]));
        var view=new BoardSession(site);
        view.Select(1);view.Fit(true);
        var role=spec.Id switch {
            "pv-isolator"=>"PV disconnect","battery-switch"=>"Battery disconnect",
            _ when spec.Specs.StartsWith("PV")=>"PV breaker",
            _ when spec.Specs.StartsWith("Battery")=>"Battery breaker",
            _=>"AC breaker"};
        foreach(float angle in new[]{-55f,0f,55f})
        {
            view.Camera=view.Camera with {Azimuth=angle};
            var pt=d.Center+new Vector3(Math.Sign(angle)*spec.WidthMm*.0005f,0,angle==0?spec.DepthMm*.0005f:0);
            var pos=view.Projected(pt);
            Check(view.HoverLabel(pos)?.Contains(role)==true,"face and sides of "+spec.Id+" "+angle);
            view.Down(pos,2);Check(view.HoverLabel(pos)==null,"hide while orbiting");view.Cancel();
        }
    }
});
Section("Board routing, wire limits, saved edits and roof references",()=>{
    var r=Roof.Create(8,RoofStyle.Gable);
    var p=new Project{Roofs=[r]};
    var s=new BoardSession(p,8);
    s.Practice();
    Check(s.Board.Parts.Length==7 && s.Board.Wires.Length==0,"empty EG4 wiring practice");
    var (origin,normal)=s.Board.Mount.Pose(p);
    Check(Vector3.Dot(normal,r.South)>.999f && origin.Y<r.Height,"eave snap");
    Vector2 At(Jack a)=>s.Projected(s.Board.Pin(a));
    void Move(Vector2 a,Vector2 b,int button=0)
    {
        s.Down(a,button);s.Move(b,false);s.Up(b,false);
    }
    Jack plus=new(5,"PV+"), input=new(4,"PV1+");
    Move(At(plus),At(new(4,"PV1-")));
    Check(s.Board.Wires.Length==0,"polarity mismatch");
    Move(At(plus),At(new(1,"BAT+")));
    Check(s.Board.Wires.Length==0,"PV and battery isolated");
    Move(At(plus),At(new(7,"L1")));
    Check(s.Board.Wires.Length==0,"DC and AC isolated");
    s.Limit=.3048f;s.Down(At(plus),0);
    var far=At(new(1,"PV2+"));s.Move(far,false);
    Check(s.Visible.Wires.Length==1 && Project.PolylineLength(s.Visible.Path(s.Visible.Wires[0]))<=.305f,"visible limit");
    s.Up(far,false);Check(s.Board.Wires.Length==0,"no unreachable drop");
    Move(At(plus),At(input));
    Check(s.Board.At(plus)?.To==input,"one foot reaches adjacent combiner");
    s.Limit=0;s.Area=7;s.ChangeWire();
    var cable=s.Board.Wires.Single();
    var center=s.Projected(s.Board.Path(cable)[9]);
    Move(center,center+new Vector2(-52,-5));
    Check(s.Board.Wires[0].Via.Length==1,"move cable jacket");
    var loose=At(input)+new Vector2(92,-50);
    Move(At(input),loose);
    Check(s.Board.Wires.Single().To==null,"unplug one end");
    Move(s.Projected(s.Board.Path(s.Board.Wires[0])[^1]),At(input));
    Check(s.Board.Wires[0].To==input && s.Board.Wires[0].Via.Length==1,"reconnect loose end");
    Move(At(input),At(input),2);
    Check(s.Board.Wires.Length==0,"disconnect on right click");
    s.History(false);Check(s.Board.Wires.Length==1,"undo disconnect");
    s.History(true);Check(s.Board.Wires.Length==0,"redo disconnect");
    s.History(false);
    Check(!s.Commit(s.Board with {Wires=[s.Board.Wires[0],s.Board.Wires[0]]}),"duplicate socket refused");
    p.SetEquipment(s.Board);
    var loaded=Project.Read(p.Snapshot());
    Check(loaded.Version==2 && loaded.Equipment!.Wires.Single().Area==7 && loaded.Equipment.Wires.Single().Via.Length==1,"saved board");
    var oldPose=loaded.FreeBoardPose();
    loaded.Roofs.Clear();loaded.ReconcileEquipment(oldPose);loaded.Roofs.Add(r with {X=16});
    Check(loaded.Equipment!.Mount.RoofId==0 && Vector3.Distance(loaded.Equipment.Mount.Pose(loaded).Origin,origin)<.001f,"roof id reuse");
    loaded.SetEquipment(null);Check(Project.Read(loaded.Snapshot()).Version==1,"legacy version after removal");
});
Section("Distribution box and EG4 LL",()=>{
    var board=new PowerBoard(new(),[new(1,"distribution-4-meter",-.4f,.12f,true),new(2,"appliance",-.8f,-.03f,true),
        new(3,"eg4-ll-48",.35f,-.5f,true),new(4,"inv-eg4-6000xp",.35f,.14f,true)],[]);
    Check(board.Issue()==null,"photo models fit");
    Check(board.PairIssue(new(1,"AC IN L"),new(4,"GEN L1"))!=null,"not a generator source");
    Check(board.PairIssue(new(1,"AC IN L"),new(4,"LOAD L1"))==null,"AC load role");
    Check(board.PairIssue(new(1,"OUTLET 1"),new(3,"BAT+"))!=null,"DC cannot enter outlet");
    Check(board.PairIssue(new(1,"AC IN L"),new(2,"PLUG"))!=null,"appliance must use outlet");
    foreach(string name in new[]{"AC IN L","AC IN N","AC IN PE"})
    {
        var lead=new BoardWire(new(1,name),null,new(-.40f,-.44f,.1f),[],6);
        var path=board.Path(lead);
        float delta=name=="AC IN L"?-.011f:name=="AC IN PE"?.011f:0;
        Check(path.Any(p=>Vector3.Distance(p,new(-.4f+delta,-.105f,.076f))<1e-5f),"cable through gland");
        Check((board with {Wires=[lead]}).Issue()==null,"input lead");
        Check((board with {Wires=[lead with {Area=500}]}).Issue()!=null,"oversized gland jacket");
    }
    for(int n=1;n<=4;n++)
    {
        var wire=new BoardWire(new(2,"PLUG"),new(1,"OUTLET "+n),default,[],4);
        var routed=board.Replace(board.Part(1) with {Open=false}) with {Wires=[wire]};
        Check(routed.Issue()==null,"numbered covered outlet");
        var testSite=new Project();
        testSite.SetEquipment(routed);
        var controls=new BoardSession(testSite);
        controls.Select(1);controls.Fit(true);
        var seat=controls.Projected(routed.Pin(wire.To!.Value));
        Check(controls.Pick(seat)==wire.To && controls.Pins().Count(e=>e.Port.Device==1)==1,"closed meter exposes occupied plug only");
        controls.Down(seat,2);controls.Up(seat,false);
        Check(controls.Board.Wires.Length==0,"unplug from closed outlet");
        controls.History(false);
        controls.Down(seat,0);
        Check(controls.Routing,"regrip inserted plug");
        controls.Cancel();
        var scene=new Scene();scene.BoardGeometry(routed);
        Check(scene.Vertices.All(v=>float.IsFinite(v.Point.LengthSquared())),"covered outlet mesh");
        var project=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)]};
        project.SetEquipment(routed);
        Check(Project.Read(project.Snapshot()).Equipment!.Wires.Single().To==wire.To,"outlet restored");
    }
    var ll=board.Part(3);
    foreach(string sign in new[]{"+","-"})
    {
        var a=ll.Pin("BAT"+sign);var b=ll.Pin("BAT2"+sign);
        Check(a.X==b.X && a.Y>b.Y && (sign=="+"?a.X<ll.X:a.X>ll.X),"LL staggered studs");
    }
});

Section("Cable entry bores in open and closed meshes",()=>{
    // Segment-triangle intersection through the rendered entry, including jacket edges.
    static bool Intersects(Vector3 a,Vector3 b,Vector3 p,Vector3 q,Vector3 r)
    {
        var ray=b-a;var e=q-p;var f=r-p;
        var h=Vector3.Cross(ray,f);float det=Vector3.Dot(e,h);
        if(Math.Abs(det)<1e-14f)return false;
        var delta=a-p;float u=Vector3.Dot(delta,h)/det;
        if(u<0||u>1)return false;
        var k=Vector3.Cross(delta,e);var v=Vector3.Dot(ray,k)/det;
        if(v<0||u+v>1)return false;
        float t=Vector3.Dot(f,k)/det;
        return t>0.0001f && t<.9999f;
    }
    foreach(var spec in EquipmentCatalog.All.Where(s=>CableEntry.For(s).Length>0))
    foreach(bool open in new[]{false,true})
    {
        var body=new BoardPart(1,spec.Id,0,0,open);
        var mesh=new Scene();mesh.DrawDevice(spec,body.Center,open,false,false,true);
        var indices=mesh.Indices;
        foreach(var slot in CableEntry.For(spec))
        {
            bool free=true;
            var w=new BoardWire(new(1,spec.Ports[slot.Port]),null,default,[],6);
            for(int k=0;k<9 && free;k++)
            {
                var (s,c)=MathF.SinCos(k*MathF.PI/4);
                var at=body.Center+slot.Lane+(k==0?Vector3.Zero:w.Radius*new Vector3(s,0,c));
                for(int i=0;i<indices.Count;i+=3)
                {
                    if(!Intersects(at-.0055f*slot.Axis,at+.006f*slot.Axis,mesh.Vertices[indices[i]].Point,
                        mesh.Vertices[indices[i+1]].Point,mesh.Vertices[indices[i+2]].Point))continue;
                    free=false;break;
                }
            }
            Check(free,"Open bore "+spec.Id+" "+slot.Port);
        }
    }
});

Section("Wireway access, terminals, routing and bends",()=>{
    var site=new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)]};
    var s=new BoardSession(site);s.Practice();
    var board=s.Board;
    BoardWire Lead(int a,string p,int b,string q)=>new(new(a,p),new(b,q),default,[],6);
    Check(board.PairIssue(new(1,"LOAD L1"),new(7,"L2"))!=null,"phase mismatch");
    Check(board.PairIssue(new(1,"GEN L1"),new(7,"L1"))!=null,"generator vs load");
    Check(board.PairIssue(new(4,"PV1+"),new(1,"PV1+"))!=null,"two inputs");
    Check((board with {Wires=[Lead(5,"PV+",1,"PV1+"),Lead(5,"PV-",1,"PV2-")]}).Issue()!=null,"split PV pair");
    foreach(var spec in EquipmentCatalog.All.Where(m=>m.Kind==DeviceKind.Inverter && m.Ports.Length>0))
    {
        var grid=new PowerBoard(new(),[new(1,spec.Id,0,0,true),new(2,"grid",.8f,0,true)],[]);
        Check(spec.Ports.Any(port=>grid.PairIssue(new(1,port),new(2,"L1"))==null),"grid role "+spec.Id);
    }
    s.Select(5);s.Fit(true);
    var pin=s.Projected(board.Pin(new(5,"PV+")));var cursor=pin+new Vector2(-125,85);
    s.Down(pin,0);s.Move(cursor,false);s.Zoom(cursor,8);s.Up(cursor,false);
    Check(Vector2.Distance(s.Projected(s.Board.Wires.Single().Tip.Point),cursor)<.1f,"loose tip visible");
    var test=board with {Wires=[
        Lead(5,"PV+",4,"PV1+"),Lead(5,"PV-",4,"PV1-"),
        Lead(4,"DC OUT +",6,"DC IN +"),Lead(4,"DC OUT -",6,"DC IN -"),
        Lead(6,"DC OUT +",1,"PV1+"),Lead(6,"DC OUT -",1,"PV1-"),
        Lead(2,"BAT+",3,"DC IN +"),Lead(2,"BAT-",3,"DC IN -"),
        Lead(3,"DC OUT +",1,"BAT+"),Lead(3,"DC OUT -",1,"BAT-"),
        Lead(1,"LOAD L1",7,"L1"),Lead(1,"LOAD L2",7,"L2"),
        Lead(1,"N",7,"N"),Lead(1,"PE",7,"PE")]};
    Check(test.Issue()==null,"14 cable practice layout "+test.Issue());
    var closed=test.Replace(test.Part(1) with {Open=false});
    site.SetEquipment(closed);
    var check=new BoardSession(site);
    var hidden=check.Projected(closed.Pin(new(1,"PV1+")));
    check.Down(hidden,2);check.Up(hidden,false);
    Check(check.Board.Wires.Length==14,"closed inverter protects hidden lead");
    foreach(bool vertical in new[]{false,true})
    foreach(float side in new[]{50.8f,101.6f})
    {
        var duct=new BoardPart(8,Wireways.Key(vertical,side,side,400),vertical?-.765f:-.625f,0);
        var first=test.Wires[0] with {Via=[new(-.45f,.45f,.42f)],Way=8};
        var withWay=test with {Parts=[..test.Parts,duct],Wires=[first,..test.Wires.Skip(1)]};
        Check(withWay.Issue()==null,"valid wireway "+withWay.Issue());
        var run=withWay.Trace(first);
        Check(run.DuctStart>=0 && run.DuctEnd>run.DuctStart && run.Grips.Count==1,"two exits and bend");
        Check(run.Points.SequenceEqual(withWay.Path(first.Reverse()).AsEnumerable().Reverse()),"reversing preserves path");
        site.SetEquipment(withWay);
        var saved=site.Snapshot();Check(Project.Read(saved).Snapshot()==saved,"channel roundtrip");
        var ui=new BoardSession(site);
        var mid=ui.Projected((run.Points[run.DuctStart+1]+run.Points[run.DuctStart+2])*.5f);
        ui.Down(mid,0);Check(!ui.Routing,"closed trough prevents dragging");ui.Cancel();
        ui.Down(mid,2);ui.Up(mid,false);
        Check(ui.Board.Wires.Length==14,"closed trough prevents deleting");
        Check(ui.Board.Remove(8).Wires.All(w=>w.Way==0),"removing duct detaches cable");
    }
});
Section("Power simulation",EnergyTests.Run);
Section("Grid source and interrupted AC input paths",GridPathTests.Run);
Section("Battery recovery, AC transfer and energy balance",InverterRecoveryTests.Run);
Section("Power controls and data links",PowerInteractionTests.Run);
Section("Configurable house panel and branch protection",HousePanelTests.Run);
Section("Trace power and interrupted paths",PowerTraceTests.Run);
Section("Daily shade, reference roof and panel losses",ShadeMapTests.Run);
Section("Appliance schedules and 24-hour trials",DayTestTests.Run);
Console.WriteLine($"{count} editor checks passed.");

static void VerifyWirePhysics()
{
    var random = new Random(37);
    float R() => random.NextSingle();
    var faces = new Face?[] { null,
        Roof.Create(1, RoofStyle.Flat).Faces().First(),
        Roof.Create(2, RoofStyle.Gable).Faces().First(),
        Roof.Create(3, RoofStyle.Balcony).Faces().First() };
    float maxError = 0;
    foreach (var deck in faces)
    {
        for (int i = 0; i < 2000; i++)
        {
            var a = deck?.Point(2 * R(), 2 * R(), R()) ?? new Vector3(3, 5, 9);
            var b = deck?.Point(2 * R(), 2 * R(), R()) ?? new Vector3(4 * R(), 10 * R(), 16 * R());
            if (i % 8 == 0) b = a;
            if (i % 8 == 1) b = a + .5f * Vector3.UnitY;
            if (i % 8 == 2) b = a + 1e-6f * Vector3.UnitX;
            float len = i % 8 == 3 ? .00001f : R() * 10;
            var tip = LeadPhysics.Limit(a, b, len);
            var path = LeadPhysics.Hang(a,b,len,deck);
            if (path[0] != a || Vector3.Distance(path[^1], tip) > .00001f ||
                Vector3.Distance(a,tip) > len + .00001f)
                throw new Exception("Incorrect endpoint or reach");
            float actual = 0;
            for (int j = 1; j < path.Count; ++j)
            {
                actual += Vector3.Distance(path[j - 1],path[j]);
                if (deck != null && Vector3.Dot(path[j] - deck.Center,deck.N) < -.00001f)
                    throw new Exception("Cable below deck");
            }
            maxError = MathF.Max(maxError, MathF.Abs(actual-len));
            if (!float.IsFinite(actual) || MathF.Abs(actual - len) > .00002f)
                throw new Exception($"Length {actual} versus {len} at {i}, {deck?.N}");
        }
    }
    var mid = LeadPhysics.Hang(Vector3.Zero, Vector3.UnitX, 1.5f);
    if (mid[mid.Count/2].Y >= -.1f) throw new Exception("Missing gravity");
    if (LeadPhysics.Limit(Vector3.Zero, Vector3.UnitX, 0) != Vector3.Zero)
        throw new Exception("Zero length");
    Console.WriteLine($"8,000 wire cases passed, max error {maxError} m");
}
