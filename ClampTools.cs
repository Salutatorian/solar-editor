using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace SolarEditor;

enum ClampTool { None, Mid, End, Bolt, Seat, Move, Remove }

partial class Studio
{
    ClampTool clampTool;
    ClampTracks? tracks;
    Clamp? relocating;
    // Geometry is fixed for the lifetime of a clamp tool layout. Camera
    // motion only changes the projection, shared by drawing and picking.
    readonly List<(ClampSite Site,Vector3 Point)> candidates=[];
    readonly List<(ClampRun Run,(float Start,float End)[] Exposed)> rails=[];
    readonly List<(ClampSite Site,Point Location)> projectedSites=[];
    View? clampProjectionView;
    Size clampProjectionSize;
    Face[] clampRoofs=[];
    readonly System.Windows.Shapes.Ellipse clampGhost=new(){Width=17,Height=17,Stroke=Ink,
        StrokeThickness=2,Fill=White,IsHitTestVisible=false};
    string ClampInstruction=>clampTool switch{
        ClampTool.Mid=>"Click an exposed rail for a T / mid clamp   |   Esc done",
        ClampTool.End=>"Click an exposed rail for an end clamp   |   Esc done",
        ClampTool.Bolt=>"Click a marked frame or tray fixing   |   Esc done",
        ClampTool.Move when relocating!=null=>"Click the new position on a matching rail   |   Esc cancel",
        ClampTool.Move=>"Choose a loose fastener to move   |   Esc done",
        ClampTool.Seat=>"Choose a marked fastener with frame contact   |   Esc done",
        _=>"Click a marked fastener to remove it   |   Esc done"
    };
    bool Adding=>clampTool is ClampTool.Mid or ClampTool.End or ClampTool.Bolt || clampTool==ClampTool.Move && relocating!=null;
    bool MidTool=>clampTool==ClampTool.Mid || clampTool==ClampTool.Move && relocating?.Mid==true;
    void StartClamp(ClampTool action)
    {
        clampTool=action;relocating=null;
        placing=false;surface.Focus();Refresh();
    }
    void ClampControls()
    {
        var installed=project.Clamps.ToDictionary(c=>c.Key);
        var unsupported=project.UnsupportedMounts().Select(x=>x.Id).ToHashSet();
        bool Allowed(Clamp key)=>!unsupported.Contains(key.UnitId) && !unsupported.Contains(key.NeighborId);
        if(clampTool!=ClampTool.Move || relocating!=null && (!installed.TryGetValue(relocating,out var held) || held.Seated))relocating=null;
        HideClampLabel();
        rails.Clear();candidates.Clear();projectedSites.Clear();clampProjectionView=null;tracks=null;
        if(clampTool!=ClampTool.None)
        {
            var layout=tracks=new ClampTracks(project);
            clampRoofs=project.Roofs.SelectMany(r=>r.Faces()).ToArray();
            void AddCandidate(ClampSite site)=>candidates.Add((site,Adding?layout.Marker(site):layout.Head(site)));
            if(Adding)
            {
                var required=relocating==null?(ClampSystem?)null:layout.SystemFor(relocating);
                bool bolts=clampTool==ClampTool.Bolt || required?.Fixed()==true;
                bool Uses(ClampSystem system)=>system.Fixed()==bolts && (!required.HasValue || required==system);
                var marked=new HashSet<(int,int,int,int,int)>();
                foreach(var run in layout.Runs.Where(r=>Uses(r.System) && !unsupported.Contains(r.Host.Id)))
                {
                    rails.Add((run,run.Fixed?[]:layout.Exposed(run).ToArray()));
                    foreach(var guide in layout.Guides(run,MidTool))
                    {
                        if(layout.PlacementIssue(guide,relocating)!=null)continue;
                        // The two support portions of a row can meet exactly at one T.
                        var center=guide.Center*1000;
                        if(marked.Add((run.Host.RoofId,run.Host.Side,(int)Math.Round(center.X),
                            (int)Math.Round(center.Y),(int)Math.Round(center.Z))))AddCandidate(guide);
                    }
                }
                if(!bolts)
                    foreach(var site in layout.Slots.Values)
                        if(Allowed(site.Key) && site.Key.Mid==MidTool && Uses(layout.SystemFor(site.Key)) &&
                            layout.PlacementIssue(site,relocating)==null)AddCandidate(site);
            }
            else
            {
                foreach(var part in installed.Values)
                {
                    if(layout.Resolve(part.Key) is not ClampSite site)continue;
                    if(clampTool==ClampTool.Remove || (!part.Seated && Allowed(part.Key) &&
                        (clampTool==ClampTool.Move || layout.CanSeat(site))))AddCandidate(site);
                }
            }
        }
        var hosts=project.Units.Where(u=>u.HasMount && !unsupported.Contains(u.Id)).ToArray();
        int loose=installed.Values.Count(c=>!c.Seated);
        bool bolt=hosts.Any(u=>ClampHardware.SystemOf(u.Mount.Type).Fixed());
        bool clamps=hosts.Any(u=>!ClampHardware.SystemOf(u.Mount.Type).Fixed());
        Label($"Panel clamps   ·   {installed.Count} placed   ·   {loose} loose");
        Button ActionButton(string name,ClampTool action,bool enabled=true)
        {
            var b=Btn(name,()=>StartClamp(action==clampTool?ClampTool.None:action),action==clampTool);
            b.IsEnabled=enabled||clampTool==action;
            if(action==clampTool){b.Background=Accent;b.Foreground=White;}
            return b;
        }
        Row(ActionButton("Add mid clamp",ClampTool.Mid,clamps),ActionButton("Add end clamp",ClampTool.End,clamps));
        if(bolt || clampTool==ClampTool.Bolt)Add(ActionButton("Add frame bolt",ClampTool.Bolt,bolt));
        if(!clamps && !bolt)Hint("Place a rack first. A panel is optional.");
        else if(!clamps)Hint("These supports use rear fasteners. Choose Add frame bolt.");
        Row(ActionButton("Seat clamp",ClampTool.Seat,loose>0),ActionButton("Remove clamp",ClampTool.Remove,installed.Count>0));
        if(loose>0 || clampTool==ClampTool.Move)Add(ActionButton("Move loose clamp",ClampTool.Move,loose>0));
        if(clampTool==ClampTool.None)
        {
            if(loose>0)Hint("Loose clamps rest on the frame. Use Seat clamp to tighten and lock.");
            return;
        }
        if(Adding)
        {
            if(rails.Count==0)Hint("No matching hardware here. Choose a different tool or add a compatible support.");
            else if(rails.All(r=>r.Run.Fixed))Hint("Click a marked fixing. The point must be free.");
            else Hint((MidTool?"T / mid clamp. ":"End clamp. ")+"Click anywhere on exposed rail. Circles mark suggested positions. Hold Ctrl for exact placement.");
        }
        else if(candidates.Count>0)Hint($"{candidates.Count} available. {ClampInstruction}");
        else Hint(clampTool==ClampTool.Seat?"For seating, align an end clamp beside one frame or a mid clamp between two. Frame bolts need a fitted module.":"No matching fasteners.");
        Add(Btn("Done",()=>StartClamp(ClampTool.None)));
    }

    bool InView(Face plane,Vector3 point,out Point screen)
    {
        screen=default;
        if(Screen(point) is not Point pt || pt.X<0 || pt.Y<0 || pt.X>viewport.ActualWidth || pt.Y>viewport.ActualHeight)return false;
        var eye=project.Camera.Eye;
        var ray=point-eye;
        if(Vector3.Dot(plane.N,ray)>=0)return false;
        foreach(var f in clampRoofs)if(f.Hit(eye,ray)<.99999f)return false;
        screen=pt;return true;
    }
    List<(ClampSite Site,Point Location)> VisibleSites()
    {
        if(clampProjectionView==project.Camera && clampProjectionSize==viewport.RenderSize)return projectedSites;
        clampProjectionView=project.Camera;
        clampProjectionSize=viewport.RenderSize;
        projectedSites.Clear();
        foreach(var (site,point) in candidates)
            if(InView(site.Plane,point,out var pt))projectedSites.Add((site,pt));
        return projectedSites;
    }
    readonly Pen guideRim=GuidePen(Brushes.White,2),guideStroke=GuidePen(Brushes.Black,1.5),guideDash=GuidePen(Brushes.Black,1,DashStyles.Dash);
    void DrawClampSites()
    {
        using var dc=guidesLayer.Open();
        foreach(var (run,sections) in rails)
        {
            if(sections.Length==0)continue;
            if(!InView(run.Plane,run.Point((run.Left+run.Right)/2),out _) &&
                !InView(run.Plane,run.Point(run.Left),out _) && !InView(run.Plane,run.Point(run.Right),out _))continue;
            foreach(var section in sections)
            {
                if(Screen(run.Point(section.Start)) is not Point a || Screen(run.Point(section.End)) is not Point b)continue;
                dc.DrawLine(guideRim,a,b);dc.DrawLine(guideDash,a,b);
            }
        }
        foreach(var (_,p) in VisibleSites())
        {
            dc.DrawEllipse(Brushes.White,guideRim,p,6,6);
            dc.DrawEllipse(null,guideStroke,p,6,6);
            dc.DrawLine(guideStroke,p+new System.Windows.Vector(-3,0),p+new System.Windows.Vector(3,0));
            if(clampTool!=ClampTool.Remove)dc.DrawLine(guideStroke,p+new System.Windows.Vector(0,-3),p+new System.Windows.Vector(0,3));
        }
    }
    ClampSite? PickClamp(Point pointer,bool exact,out string? reason,out Point? marker)
    {
        reason=null;marker=null;
        if(tracks==null)return null;
        ClampSite? target=null;double distance=11;
        if(!Adding || !exact || rails.Any(r=>r.Run.Fixed))
        {
            foreach(var (site,at) in VisibleSites())
            {
                if(Adding && exact && !tracks.SystemFor(site.Key).Fixed() && tracks.SystemFor(site.Key)!=ClampSystem.Pedestal)continue;
                var d=(pointer-at).Length;
                if(d<distance){distance=d;target=site;marker=at;}
            }
        }
        if(target!=null || !Adding)return target;
        var ray=Ray(pointer);var eye=project.Camera.Eye;
        float best=float.PositiveInfinity;
        foreach(var (run,_) in rails)
        {
            if(run.Fixed)continue;
            float den=Vector3.Dot(run.Plane.N,ray);
            if(den>=-.00001f)continue;
            float depth=Vector3.Dot(run.Point(0)-eye,run.Plane.N)/den;
            if(depth<=0 || depth>=best)continue;
            var local=run.Plane.Local(eye+ray*depth);
            if(!run.Contains(local.X))continue;
            var center=run.Point(local.X);
            if(!InView(run.Plane,center,out var at))continue;
            if(Math.Abs(local.Y-run.Y)>.0225f && (pointer-at).Length>6)continue;
            best=depth;
            var hit=run.At(local.X,MidTool);
            if(!MidTool)
            {
                var contact=tracks.Contact(hit);
                if(contact.Left || contact.Right)hit=run.At(local.X,false,contact.Left?1:-1);
            }
            reason=tracks.PlacementIssue(hit,relocating);
            target=reason==null?hit:null;
        }
        return target;
    }

    readonly Border clampLabel=new(){
        Background=Ink,Padding=new Thickness(7,3,7,3),IsHitTestVisible=false,
        Child=Text("",12,true,White)
    };
    void HideClampLabel()
    {
        if(clampLabel.Parent!=null)overlay.Children.Remove(clampLabel);
    }
    void ShowClampLabel(Point at,ClampSystem system,bool mid)
    {
        var label=(TextBlock)clampLabel.Child;
        label.Text=system switch
        {
            ClampSystem.FrameBolt=>"Frame bolt",
            ClampSystem.Tray=>"Tray fastener",
            ClampSystem.Pedestal=>"Pedestal clip",
            _=>mid?"Mid clamp":"End clamp"
        };
        if(clampLabel.Parent==null)overlay.Children.Add(clampLabel);
        clampLabel.Measure(viewport.RenderSize);
        var size=clampLabel.DesiredSize;
        double x=at.X+13,y=at.Y-size.Height-10;
        if(x+size.Width>viewport.ActualWidth)x=at.X-size.Width-13;
        if(y<0)y=at.Y+10;
        Canvas.SetLeft(clampLabel,Math.Clamp(x,0,Math.Max(0,viewport.ActualWidth-size.Width)));
        Canvas.SetTop(clampLabel,Math.Clamp(y,0,Math.Max(0,viewport.ActualHeight-size.Height)));
    }
    void HideClampHover()
    {
        HideClampLabel();
        if(overlay.Children.Contains(clampGhost))overlay.Children.Remove(clampGhost);
        if(clampTool!=ClampTool.None)Status();
    }
    void ClampHover(Point point)
    {
        var hit=PickClamp(point,Keyboard.Modifiers.HasFlag(ModifierKeys.Control),out var reason,out var marker);
        if(hit==null || tracks==null){HideClampHover();if(reason!=null)status.Text=reason;return;}
        var system=tracks.SystemFor(hit.Key);
        // The snap radius is larger than the glyph. Only label the actual
        // plus, never the surrounding snap area or arbitrary rail positions.
        if(marker is Point p && (point-p).LengthSquared<=49 && clampTool!=ClampTool.Remove && !Interactive && !flightReady)
            ShowClampLabel(p,system,hit.Key.Mid);
        else HideClampLabel();
        var at=marker??Screen(Adding?tracks.Marker(hit):tracks.Head(hit));
        if(at==null){HideClampHover();return;}
        clampGhost.Fill=Brushes.Transparent;
        if(!overlay.Children.Contains(clampGhost))overlay.Children.Add(clampGhost);
        Canvas.SetLeft(clampGhost,at.Value.X-8.5);Canvas.SetTop(clampGhost,at.Value.Y-8.5);
        var part=system.Fixed()?"":hit.Key.Mid?"   ·   T / mid clamp":"   ·   End clamp";
        status.Text=system.Label()+part+$"   ·   Rack {hit.Key.UnitId}   ·   {hit.X*1000:0.#} mm from centre";
    }
    void UseClampAt(Point pointer,ModifierKeys? clickModifiers=null)
    {
        var target=PickClamp(pointer,(clickModifiers??Keyboard.Modifiers).HasFlag(ModifierKeys.Control),out var reason,out _);
        if(target==null || tracks==null){Notice(reason??(Adding?"Choose a free channel or a marked fixing on a compatible support.":"Click a marked fastener."));return;}
        var key=target.Key;
        var existing=project.Clamps.FindIndex(c=>c.Key==key);
        if(clampTool==ClampTool.Move && relocating==null)
        {
            relocating=key;Refresh();return;
        }
        var system=tracks.SystemFor(key);
        var old=relocating;
        relocating=null;
        Edit(()=>{
            if(clampTool==ClampTool.Remove && existing>=0)project.Clamps.RemoveAt(existing);
            else if(clampTool==ClampTool.Seat && existing>=0)project.Clamps[existing]=new(key,true,system);
            else if(old!=null)
            {
                var index=project.Clamps.FindIndex(c=>c.Key==old);
                if(index>=0)project.Clamps[index]=new(key,false,system);
            }
            else if(existing<0 && clampTool is ClampTool.Mid or ClampTool.End or ClampTool.Bolt)
                project.Clamps.Add(new(key,false,system));
        });
    }
}
