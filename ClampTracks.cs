namespace SolarEditor;

// These are simulated interfaces. The same roof anchor may carry different rails.
// A profile follows the actual host rack, never the open attachment picker.
enum ClampSystem { XR, SeamRail, Mini, RibRail, CorrugatedRail, TFootRail, RoofTrac, Balcony,
    TiltRail, SunGold, Pedestal, FrameBolt, Tray }

static class ClampHardware
{
    public static ClampSystem SystemOf(Support type)=>type switch {
        Support.CrossRail or Support.FlashFoot or Support.TileHook or Support.GroundPost=>ClampSystem.XR,
        Support.TPost=>ClampSystem.TFootRail,
        Support.Stanchion=>ClampSystem.RoofTrac,
        Support.SeamClamp=>ClampSystem.SeamRail,
        Support.MiniRail=>ClampSystem.Mini,
        Support.RibBracket=>ClampSystem.RibRail,
        Support.CorrugatedSaddle=>ClampSystem.CorrugatedRail,
        Support.SunGoldFrame=>ClampSystem.SunGold,
        Support.SocketLegs=>ClampSystem.TiltRail,
        Support.BalconyHook=>ClampSystem.Balcony,
        Support.BondedBase=>ClampSystem.Pedestal,
        Support.Ballast=>ClampSystem.Tray,
        Support.Tripod or Support.HingedTriangle=>ClampSystem.FrameBolt,
        _=>throw new InvalidOperationException("Unknown module interface.")
    };
    public static bool Fixed(this ClampSystem type)=>type is ClampSystem.FrameBolt or ClampSystem.Tray;
    public static string Label(this ClampSystem type)=>type switch {
        ClampSystem.XR=>"XR-style rail",
        ClampSystem.SeamRail=>"Short rail on seam adapter",
        ClampSystem.Mini=>"Mini rail channel",
        ClampSystem.RibRail=>"Rail on rib bracket",
        ClampSystem.CorrugatedRail=>"Rail on saddle",
        ClampSystem.TFootRail=>"T-foot rail",
        ClampSystem.RoofTrac=>"RoofTrac-style rail",
        ClampSystem.Balcony=>"Balcony rail",
        ClampSystem.TiltRail=>"Tilt leg rail",
        ClampSystem.SunGold=>"Ground frame rail",
        ClampSystem.Pedestal=>"Pedestal head",
        ClampSystem.FrameBolt=>"Frame bolt",
        _=>"Tray fastener"
    };
    public static string Description(this ClampSystem type)=>type switch {
        ClampSystem.FrameBolt=>"Rear frame bolts only. Use the marked bracket holes.",
        ClampSystem.Tray=>"Tray fasteners only. Use the marked tray positions.",
        ClampSystem.Pedestal=>"Pedestal clips only. Use the marked mounting heads.",
        ClampSystem.SeamRail=>"Seam adapter with short rails. Use the exposed channels on either side.",
        ClampSystem.Mini=>"Short mini rails. The space between sections has no channel.",
        _=>type.Label()+"   ·   matching mid and end clamps"
    };
}

// X is distance in metres from the rack centre, measured along the extrusion.
// A fixed socket uses a zero-length interval. The visible rail and click target
// share their end coordinates so gaps in short rails cannot receive hardware.
record ClampRun(Unit Host, Face Plane, int Row,float Y,float Left,float Right,ClampSystem System)
{
    public const float Top=-.044f;
    public bool Fixed=>Left==Right;
    public Vector3 Point(float x)=>Plane.Point(x,Y,Top);
    public bool Contains(float x)=>x>=Left-.00003f && x<=Right+.00003f;
    public ClampSite At(float x,bool mid,int edge=0)
    {
        var key=new Clamp(Host.Id,Row,mid?0:edge!=0?edge:x<0?-1:1,Along:x);
        return new(key,Plane,x,Y,mid?ClampLayout.MidGap:0);
    }
}

// Positions are measured in the host rail's local frame, in metres.
readonly record struct FrameContact(bool Covered,float LeftGap,float RightGap,
    float LeftTop,float RightTop,int LeftId,int RightId)
{
    public bool Left=>float.IsFinite(LeftGap);
    public bool Right=>float.IsFinite(RightGap);
    public float Gap=>LeftGap+RightGap;
    public bool Uneven=>Left && Right && Math.Abs(LeftTop-RightTop)>.0001f;
    public float Surface=>Left && Right?Math.Max(LeftTop,RightTop):Left?LeftTop:Right?RightTop:0;
    public float BoltBase(bool seated)=>Surface+(seated?.010f:.014f);
}

sealed class ClampTracks
{
    readonly Project project;
    public readonly Dictionary<Clamp,ClampSite> Slots;
    public readonly List<ClampRun> Runs=[];
    public readonly Dictionary<(int,int,int),float> Extensions=[];
    readonly Dictionary<int,Unit> units;
    readonly ILookup<(int,int),ClampRun> byRow;
    readonly ILookup<(int,int),Unit> panels;
    public ClampTracks(Project site)
    {
        project=site;
        units=site.Units.ToDictionary(u=>u.Id);
        panels=site.Units.Where(u=>!u.Empty).ToLookup(u=>(u.RoofId,u.Side));
        Slots=ClampLayout.Sites(site).ToDictionary(x=>x.Key);
        foreach(var slot in Slots.Values)
        {
            var k=slot.Key;
            Extensions[(k.UnitId,k.Row,k.Edge)]=k.Mid?slot.Gap/2:.05f;
            if(k.Mid)Extensions[(k.NeighborId,k.Row,-1)]=slot.Gap/2;
        }
        var hosts=site.Units.Where(u=>u.HasMount).ToLookup(u=>(u.RoofId,u.Side));
        foreach(var deck in site.Roofs.SelectMany(r=>r.Faces()))
        {
            var group=hosts[(deck.Roof.Id,deck.Index)].ToArray();
            foreach(var u in group)
            {
                var f=u.Plane(deck);
                var type=ClampHardware.SystemOf(u.Mount.Type);
                for(int row=0;row<2;row++)
                {
                    float y=(row==0?-.5f:.5f)*f.H*u.Mount.RailGap;
                    float Limit(int side)
                    {
                        var id=(u.Id,row,side);
                        if(!u.Empty && Extensions.TryGetValue(id,out var existing))return existing;
                        float extension=.05f;
                        foreach(var other in group)
                        {
                            if(other.Id==u.Id || Math.Abs(other.Y-u.Y)>(u.Footprint+other.Footprint)/2)continue;
                            float gap=(other.X-u.X)*side-(other.Width+u.Width)/2;
                            if(gap>=-.00003f)extension=Math.Min(extension,Math.Max(0,gap/2));
                        }
                        return Extensions[id]=extension;
                    }
                    float left=-f.W/2-Limit(-1),right=f.W/2+Limit(1);
                    void Add(float a,float b)=>Runs.Add(new(u,f,row,y,a,b,type));
                    if(u.Mount.Rail is Extrusion rail && Extrusion.Allowed(u.Mount.Type))
                    {
                        if(rail.Length>0)(left,right)=Extrusion.Bounds(u);
                        else {left+=rail.Offset;right+=rail.Offset;}
                        foreach(var piece in rail.Pieces(left,right))Add(piece.Left,piece.Right);
                    }
                    else if(type is ClampSystem.Mini or ClampSystem.SeamRail)
                    {
                        Add(left,-InnerEdge(f,deck,u.Mount,-1,y));
                        Add(InnerEdge(f,deck,u.Mount,1,y),right);
                    }
                    else if(type.Fixed() || type==ClampSystem.Pedestal)
                    {
                        for(int edge=-1;edge<=1;edge+=2)
                        {
                            float x=type==ClampSystem.Pedestal?PedestalX(f,Extensions,u.Id,row,edge):edge*f.W*u.Mount.Span/2;
                            Add(x,x);
                        }
                    }
                    else Add(left,right);
                }
            }
        }
        byRow=Runs.ToLookup(x=>(x.Host.Id,x.Row));
    }

    public IEnumerable<ClampRun> For(int host,int row)=>byRow[(host,row)];

    public static float PedestalX(Face f,Dictionary<(int,int,int),float> extensions,int id,int row,int edge)
    {
        var extra=extensions.GetValueOrDefault((id,row,edge));
        return edge*(f.W/2+(extra>0 && extra<.049f?extra:.013f));
    }
    public static float InnerEdge(Face f,Face deck,Rack mount,int side,float y)
    {
        float x=side*f.W*mount.Span/2;
        var local=deck.Local(f.Point(x,y,-.064f));
        float step=mount.Type==Support.SeamClamp?.445f:.19f;
        float pitch=deck.W/MathF.Ceiling(deck.W/step);
        local.X=pitch*MathF.Round((local.X+deck.W/2)/pitch)-deck.W/2;
        float center=f.Local(deck.Point(local.X,local.Y)).X;
        float reach=Math.Min(f.W/2-.001f,Math.Min(MathF.Abs(center),MathF.Abs(x)));
        return Math.Max(.0005f,reach-.07f);
    }

    public ClampSystem SystemFor(Clamp key)=>ClampHardware.SystemOf(units[key.UnitId].Mount.Type);
    public ClampSite? Resolve(Clamp k)
    {
        if(k.Along is not float x)return Slots.GetValueOrDefault(k);
        if(!float.IsFinite(x) || k.Edge is < -1 or > 1 || k.NeighborId!=0)return null;
        var run=byRow[(k.UnitId,k.Row)].FirstOrDefault(r=>r.Contains(x));
        if(run==null)return null;
        var site=new ClampSite(k,run.Plane,x,run.Y,k.Mid?ClampLayout.MidGap:0);
        if(!k.Mid)return site;
        var pair=Contact(site);
        return pair.Left && pair.Right?site with {Gap=pair.Gap}:site;
    }
    public string? InterfaceIssue(Clamp k)
    {
        var system=SystemFor(k);
        if(k.NeighborId!=0 && SystemFor(k with {UnitId=k.NeighborId})!=system)
            return "These two rail systems use different hardware.";
        if(system.Fixed() && (k.Mid || k.Along==null))return system.Description();
        if(system==ClampSystem.Pedestal && k.Along==null)return system.Description();
        return null;
    }

    // Project the real frames into this rail's coordinates. Empty rack envelopes
    // do not occupy the channel. Long rails may extend well beyond their host.
    IEnumerable<(Unit Panel,float Left,float Right,bool Matches)> Frames(ClampRun run)
    {
        var u=run.Host;
        var anchor=run.Plane.Point(0,run.Y);
        foreach(var panel in panels[(u.RoofId,u.Side)])
        {
            var center=panel.X-u.X;
            float left=center-panel.Width/2,right=center+panel.Width/2;
            if(left>run.Right+.05f || right<run.Left-.05f)continue;
            var f=panel.Plane(project.Surface(panel));
            if(Math.Abs(f.Local(anchor).Y)>f.H/2+.0001f ||
               Math.Abs(Vector3.Dot(f.Center-anchor,run.Plane.N))>.003f ||
               Vector3.Dot(f.N,run.Plane.N)<.99999f)continue;
            yield return (panel,left,right,!panel.HasMount || ClampHardware.SystemOf(panel.Mount.Type)==run.System);
        }
    }

    public FrameContact Contact(ClampSite site)
    {
        var host=units[site.Key.UnitId];
        var probe=new ClampRun(host,site.Plane,site.Key.Row,site.Y,site.X,site.X,SystemFor(site.Key));
        float left=float.PositiveInfinity,right=float.PositiveInfinity;
        float leftTop=0,rightTop=0;
        int leftId=0,rightId=0;
        bool covered=false;
        var origin=site.Plane.Point(site.X,site.Y);
        foreach(var frame in Frames(probe))
        {
            float gap=Math.Max(site.X-frame.Right,frame.Left-site.X);
            if(gap<.0059f)covered=true;
            if(!frame.Matches || gap<.0059f || gap>(site.Key.Mid?.0201f:.016f))continue;
            var rim=frame.Panel.Front(project.Surface(frame.Panel));
            float height=Vector3.Dot(rim.Center-origin,rim.N)/Vector3.Dot(site.Plane.N,rim.N);
            if(site.X>frame.Right && gap<left)
            {left=gap;leftTop=height;leftId=frame.Panel.Id;}
            if(site.X<frame.Left && gap<right)
            {right=gap;rightTop=height;rightId=frame.Panel.Id;}
        }
        return new(covered,left,right,leftTop,rightTop,leftId,rightId);
    }

    public bool Gripped(int panelId)
    {
        foreach(var installed in project.Clamps)
        {
            if(!installed.Seated || Resolve(installed.Key) is not ClampSite site)continue;
            var grip=Contact(site);
            if(grip.LeftId==panelId || grip.RightId==panelId)return true;
        }
        return false;
    }
    public Vector3 Head(ClampSite site)
    {
        if(SystemFor(site.Key).Fixed())return site.Center;
        bool seated=project.Clamps.Any(c=>c.Key==site.Key && c.Seated);
        return site.Plane.Point(site.X,site.Y,Contact(site).BoltBase(seated)+.0073f);
    }
    public Vector3 Marker(ClampSite site)
    {
        if(SystemFor(site.Key).Fixed())return site.Center;
        var contact=Contact(site);
        return site.Plane.Point(site.X,site.Y,contact.Left || contact.Right?contact.Surface:ClampRun.Top);
    }

    // A T nut may straddle a modeling boundary between touching lengths on the
    // same line, but cannot bridge missing material, a stock cut or a step.
    internal bool Supported(ClampSite site)
    {
        var k=site.Key;
        var system=SystemFor(k);
        if(system.Fixed() || system==ClampSystem.Pedestal)return true;
        float half=system is ClampSystem.XR or ClampSystem.SeamRail?.006f:.011f;
        var run=byRow[(k.UnitId,k.Row)].FirstOrDefault(r=>r.Contains(site.X));
        if(run==null)return false;
        float left=site.X-half,right=site.X+half;
        if(run.Contains(left) && run.Contains(right))return true;
        foreach(var next in Runs)
        {
            if(next.Host.Id==k.UnitId || next.System!=system || next.Host.RoofId!=run.Host.RoofId ||
               next.Host.Side!=run.Host.Side || Vector3.Dot(next.Plane.N,run.Plane.N)<.99999f)continue;
            float x=next.Host.X-run.Host.X;
            if(next.Left+x>run.Right+.00003f || next.Right+x<run.Left-.00003f)continue;
            if(Vector3.DistanceSquared(run.Point(x),next.Point(0))>.000001f)continue;
            if(Math.Min(next.Left+x,run.Left)<=left+.00003f && Math.Max(next.Right+x,run.Right)>=right-.00003f)return true;
        }
        return false;
    }

    public IEnumerable<(float Start,float End)> Exposed(ClampRun run)
    {
        // Clip the guide itself to the free part of the channel. The panel plane
        // may be displaced from its supporting rack while the user is arranging it.
        var cuts=Frames(run).Select(f=>(Start:f.Left,End:f.Right));
        var start=run.Left;
        foreach(var cut in cuts.OrderBy(x=>x.Start))
        {
            if(cut.End<=start)continue;
            if(cut.Start>=run.Right)break;
            if(cut.Start>start)yield return (start,cut.Start);
            start=Math.Max(start,cut.End);
            if(start>=run.Right)yield break;
        }
        if(start<run.Right)yield return (start,run.Right);
    }

    public IEnumerable<ClampSite> Guides(ClampRun run,bool mid)
    {
        if(run.Fixed){yield return run.At(run.Left,mid);yield break;}
        var unit=run.Host;
        var frames=Frames(run).OrderBy(f=>f.Left).ToArray();
        if(frames.Length==0 && unit.Empty)
        {
            for(int edge=-1;edge<=1;edge+=2)
            {
                float x=edge*(run.Plane.W/2+(mid?ClampLayout.MidGap/2:ClampLayout.EndOffset));
                if(run.Contains(x))yield return run.At(x,mid,edge);
            }
            yield break;
        }
        for(int i=0;i<frames.Length;i++)
        {
            var frame=frames[i];
            if(!frame.Matches)continue;
            for(int edge=-1;edge<=1;edge+=2)
            {
                var j=i+edge;
                float x=edge<0?frame.Left:frame.Right;
                if(j>=0 && j<frames.Length)
                {
                    var other=frames[j];
                    float gap=edge>0?other.Left-x:x-other.Right;
                    if(gap<=ClampLayout.MaxGap+.00003f)
                    {
                        if(!mid || edge<0 || !other.Matches || gap<ClampLayout.MinGap-.00003f)continue;
                        float center=x+gap/2;
                        if(!run.Contains(center))continue;
                        if(frame.Panel.HasMount && other.Panel.HasMount && Slots.ContainsKey(new(frame.Panel.Id,run.Row,1,other.Panel.Id)))continue;
                        var target=run.At(center,true) with {Gap=gap};
                        if(CanSeat(target))yield return target;
                        continue;
                    }
                }
                if(!unit.Empty && frame.Panel.Id==unit.Id)continue;
                x+=edge*(mid?ClampLayout.MidGap/2:ClampLayout.EndOffset);
                if(run.Contains(x))yield return run.At(x,mid,edge);
            }
        }
    }
    public bool CanSeat(ClampSite site)
    {
        if(InterfaceIssue(site.Key)!=null || !Supported(site))return false;
        if(SystemFor(site.Key).Fixed())return !units[site.Key.UnitId].Empty;
        var c=Contact(site);
        return !c.Covered && !c.Uneven && (site.Key.Mid?c.Left && c.Right:site.Key.Edge>0?c.Left && !c.Right:c.Right && !c.Left);
    }
    public string? PlacementIssue(ClampSite site,Clamp? ignore=null)
    {
        if(InterfaceIssue(site.Key) is string issue)return issue;
        if(!Supported(site))return "The fastener needs a continuous channel underneath it. Move it clear of the rail end or cut.";
        if(site.Key.Mid && Contact(site).Uneven)
            return "The two frame tops are at different heights. Match the frames or use separate end clamps.";
        if(site.Key.Along!=null && !SystemFor(site.Key).Fixed() && Contact(site).Covered)
            return "The panel covers that channel. Choose exposed rail beside the frame.";
        foreach(var item in project.Clamps)
        {
            if(item.Key==ignore || Resolve(item.Key) is not ClampSite other)continue;
            if(Vector3.DistanceSquared(site.Center,other.Center)<.042f*.042f)
                return "Another fastener already occupies that position.";
        }
        return null;
    }
    public string? Validate()
    {
        HashSet<Clamp> seen=[];
        foreach(var c in project.Clamps)
        {
            if(c?.Key is not Clamp k || !seen.Add(k) || Resolve(k) is not ClampSite slot)
                return "A clamp would lose its rail or frame contact. Move or remove it first.";
            // Older assemblies used only the fitted slot key. Preserve old projects.
            if(c.System==null && k.Along==null)
            {
                if(k.Mid && Contact(slot).Uneven)return "Match the two frame heights or remove the shared clamp.";
                if((units[k.UnitId].Mount.Rail!=null || k.NeighborId!=0 && units[k.NeighborId].Mount.Rail!=null) && !Supported(slot))
                    return "The cut would leave an existing clamp without a rail.";
                continue;
            }
            if(c.System!=SystemFor(k))return "Remove the existing fastener before changing rail systems.";
            if(PlacementIssue(slot,k) is string issue)return issue;
            if(c.Seated && !CanSeat(slot))return "The seated fastener needs frame contact. Remove it before moving the panel.";
        }
        return null;
    }
}
