using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SolarEditor;

internal sealed partial class PortableWindow
{
    // Cache the world-space guides until a project or tool change. Camera movement
    // only has to project them, without testing rail and frame contact again.
    ClampTracks? tracks;
    readonly List<(ClampSite Site,Vector3 Position)> markers=[];
    readonly List<(Vector3 From,Vector3 To)> rails=[];
    readonly GuideLayer guideLayer=new(){IsHitTestVisible=false,ClipToBounds=true};
    void BuildGuides()
    {
        markers.Clear();rails.Clear();tracks=null;
        if(mode is not ("mid" or "end" or "seat" or "remove"))return;
        tracks=new ClampTracks(project);
        if(mode is "seat" or "remove")
        {
            foreach(var c in project.Clamps)
                if(tracks.Resolve(c.Key) is ClampSite s && (mode=="remove" || !c.Seated && tracks.CanSeat(s)))
                    markers.Add((s,tracks.Head(s)));
            return;
        }
        bool mid=mode=="mid";
        foreach(var run in tracks.Runs)
        {
            if(!run.Fixed)
                foreach(var piece in tracks.Exposed(run))rails.Add((run.Point(piece.Start),run.Point(piece.End)));
            if(mid && run.System.Fixed())continue;
            foreach(var site in tracks.Guides(run,mid))
                if(tracks.PlacementIssue(site)==null)markers.Add((site,tracks.Marker(site)));
        }
        foreach(var site in tracks.Slots.Values)
            if(site.Key.Mid==mid && tracks.PlacementIssue(site)==null)markers.Add((site,tracks.Marker(site)));
    }
    void DrawGuides(View? camera=null)
    {
        guideLayer.Lines.Clear();guideLayer.Dots.Clear();
        var visible=new Rect(viewport.Bounds.Size);
        foreach(var line in rails)
            if(Screen(line.From,camera) is Point a && Screen(line.To,camera) is Point b)
                guideLayer.Lines.Add((a,b));
        foreach(var (site,pos) in markers)
            if(Screen(pos,camera) is Point p && visible.Contains(p))
                guideLayer.Dots.Add((p,mode!="remove",site));
        if(mode=="wire")
            foreach(var lead in Leads())
                if(Screen(lead.Point,camera) is Point p && visible.Contains(p))
                    guideLayer.Dots.Add((p,lead.Plus,null));
        guideLayer.InvalidateVisual();
        HoverClamp(gesture==Gesture.None && viewport.IsPointerOver?last:null);
    }

    (Point Position,bool Plus,ClampSite? Site) NearestMarker(Point p,bool exact=false)
    {
        (Point Position,bool Plus,ClampSite? Site) best=default;
        var nearest=13d;
        foreach(var dot in guideLayer.Dots)
        {
            if(dot.Site==null || exact && !tracks!.SystemFor(dot.Site.Key).Fixed())continue;
            double distance=Distance(dot.Position-p);
            if(distance<nearest){nearest=distance;best=dot;}
        }
        return best;
    }
    void HoverClamp(Point? p)
    {
        (Point Position,string Label)? shown=null;
        if(p.HasValue && mode is "mid" or "end" or "seat")
        {
            var marker=NearestMarker(p.Value);
            if(marker.Site is ClampSite site)
            {
                string label=tracks!.SystemFor(site.Key).Fixed()?"Frame bolt":site.Key.Mid?"Mid clamp":"End clamp";
                shown=(marker.Position,label);
            }
        }
        if(shown!=guideLayer.Hover){guideLayer.Hover=shown;guideLayer.InvalidateVisual();}
    }

    // A single drawing visual avoids creating a control tree for every dot on every frame.
    sealed class GuideLayer:Control
    {
        public readonly List<(Point From,Point To)> Lines=[];
        public readonly List<(Point Position,bool Plus,ClampSite? Site)> Dots=[];
        public (Point Position,string Label)? Hover;
        static readonly Pen rail=new(Brushes.White,1.5),edge=new(UiTheme.Ink);
        static FormattedText Caption(string text)=>new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            Typeface.Default,12,UiTheme.Ink);
        FormattedText plus=Caption("+"),minus=Caption("−");
        readonly Dictionary<string,FormattedText> labels=[];
        public void ThemeChanged()
        {
            plus=Caption("+");minus=Caption("−");labels.Clear();
            InvalidateVisual();
        }
        public override void Render(DrawingContext dc)
        {
            foreach(var (start,end) in Lines)dc.DrawLine(rail,start,end);
            foreach(var (p,positive,_) in Dots)
            {
                var sign=positive?plus:minus;
                dc.DrawEllipse(UiTheme.Surface,edge,p,8,8);
                dc.DrawText(sign,new Point(p.X-sign.Width/2,p.Y-sign.Height/2));
            }
            if(Hover is not { } hover)return;
            if(!labels.TryGetValue(hover.Label,out var text))labels[hover.Label]=text=Caption(hover.Label);
            var at=hover.Position;
            double w=text.Width+12,h=text.Height+6;
            double x=at.X+12+w<Bounds.Width?at.X+12:Math.Max(0,at.X-12-w);
            double y=Math.Clamp(at.Y-h/2,0,Math.Max(0,Bounds.Height-h));
            dc.DrawRectangle(UiTheme.Surface,edge,new Rect(x,y,w,h),3,3);
            dc.DrawText(text,new Point(x+6,y+3));
        }
    }
}
