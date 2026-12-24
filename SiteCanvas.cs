using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vec=System.Windows.Vector;

namespace SolarEditor;

sealed class SiteCanvas : FrameworkElement
{
    public event Action<int>? Picked;
    public event Action<int,float,float>? Moved;

    // A snapshot in plan metres. The moving section has a separate origin until release.
    sealed class Section
    {
        public readonly int Id;
        public readonly Point Origin;
        public readonly Vec[] Rim;
        public readonly StreamGeometry Hull=new();
        public readonly List<(Vec A,Vec B)> Creases=[];
        public readonly Vec Label;
        public readonly bool Valley;
        public Section(Roof r)
        {
            Id=r.Id;Origin=new(r.X,r.Z);
            var east=r.East;var south=r.South;
            Vec Local(double x,double y)=>new(x*east.X+y*south.X,x*east.Z+y*south.Z);
            double w=r.Width/2,h=r.Depth/2;
            Rim=r.Style==RoofStyle.Outline?r.PlanOutline().Select(p=>Local(p.X,p.Y)).ToArray():
                [Local(-w,-h),Local(w,-h),Local(w,h),Local(-w,h)];
            using(var path=Hull.Open())
            {
                path.BeginFigure((Point)Rim[0],true,true);
                for(int i=1;i<Rim.Length;i++)path.LineTo((Point)Rim[i],true,false);
            }
            Hull.Freeze();
            // Put the number in a filled band even when the centre lies in a notch.
            if(r.Style==RoofStyle.Outline)Label=InsideLabel(Rim);
            Valley=r.Style==RoofStyle.Butterfly;
            if(r.Style==RoofStyle.Gable || Valley)Creases.Add((Local(-w,0),Local(w,0)));
            if(r.Style is RoofStyle.Hip or RoofStyle.Pyramid)
            {
                double a=r.Style==RoofStyle.Pyramid?0:Math.Max(w-h,0);
                double b=r.Style==RoofStyle.Pyramid?0:Math.Max(h-w,0);
                if(a+b>0)Creases.Add((Local(-a,-b),Local(a,b)));
                foreach(int sx in new[]{-1,1})
                foreach(int sy in new[]{-1,1})Creases.Add((Local(sx*w,sy*h),Local(sx*a,sy*b)));
            }
        }
        static Vec InsideLabel(Vec[] rim)
        {
            double best=0;
            Vec label=default;
            var levels=rim.Select(p=>p.Y).Distinct().Order().ToArray();
            var cuts=new List<double>();
            for(int j=1;j<levels.Length;j++)
            {
                double y=(levels[j]+levels[j-1])/2;
                cuts.Clear();
                var a=rim[^1];
                foreach(var b in rim)
                {
                    if((a.Y<y)!=(b.Y<y))cuts.Add(a.X+(b.X-a.X)*(y-a.Y)/(b.Y-a.Y));
                    a=b;
                }
                cuts.Sort();
                for(int i=1;i<cuts.Count;i+=2)
                {
                    double score=Math.Min(levels[j]-levels[j-1],cuts[i]-cuts[i-1]);
                    if(score>best){best=score;label=new((cuts[i]+cuts[i-1])/2,y);}
                }
            }
            return label;
        }
    }

    Section[] sections=[];
    Section? drag;
    int selected;
    bool panning,moving,fitPending=true;
    Point center,start,preview,panOrigin;
    double scale=32;
    const double MinScale=.01, MaxScale=700;
    static readonly Typeface Font=new("Segoe UI");
    static SolidColorBrush Gray(byte value)=>new(Color.FromRgb(value,value,value));

    public SiteCanvas()
    {
        Focusable=true;ClipToBounds=true;
        Loaded+=(_,_)=>UiTheme.Changed+=InvalidateVisual;
        Unloaded+=(_,_)=>{UiTheme.Changed-=InvalidateVisual;Cancel();};
    }
    public void SetRoofs(IReadOnlyList<Roof> roofs,int selectedId)
    {
        if(drag!=null || panning)Cancel();
        sections=roofs.Select(r=>new Section(r)).ToArray();
        selected=selectedId;
        if(fitPending && sections.Length>0)Fit();
        InvalidateVisual();
    }
    public void Fit()
    {
        Cancel();
        fitPending=ActualWidth<1 || ActualHeight<1;
        if(fitPending)return;
        var bounds=Rect.Empty;
        foreach(var s in sections)foreach(var v in s.Rim)bounds.Union(s.Origin+v);
        if(bounds.IsEmpty)bounds=new(-8,-6,16,12);
        center=bounds.TopLeft+(bounds.BottomRight-bounds.TopLeft)*.5;
        scale=Math.Clamp(.8*Math.Min(ActualWidth/Math.Max(.5,bounds.Width),ActualHeight/Math.Max(.5,bounds.Height)),MinScale,MaxScale);
        InvalidateVisual();
    }
    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        if(fitPending && sections.Length>0)Fit();
        InvalidateVisual();
    }
    Point Screen(Point world)=>new(ActualWidth*.5+(world.X-center.X)*scale,ActualHeight*.5+(world.Y-center.Y)*scale);
    Point World(Point screen)=>new(center.X+(screen.X-ActualWidth*.5)/scale,center.Y+(screen.Y-ActualHeight*.5)/scale);
    Section? Hit(Point point)
    {
        var world=World(point);
        bool Contains(Section s)=>s.Hull.FillContains((Point)(world-s.Origin),.00001,ToleranceType.Absolute);
        return sections.FirstOrDefault(s=>s.Id==selected && Contains(s))??sections.LastOrDefault(Contains);
    }

    Point Position(Section active,Vec delta,ModifierKeys keys)
    {
        bool axis=keys.HasFlag(ModifierKeys.Shift);
        bool x=!axis || Math.Abs(delta.X)>=Math.Abs(delta.Y),z=!axis || !x;
        Point raw=active.Origin+new Vec(x?delta.X:0,z?delta.Y:0);
        if(!keys.HasFlag(ModifierKeys.Control))return raw;
        static double Grid(double value)=>Math.Round(value*4,MidpointRounding.AwayFromZero)/4;
        Point grid=new(x?Grid(raw.X):raw.X,z?Grid(raw.Y):raw.Y);
        // Exact corner or edge contact takes priority over the quarter-metre centre grid.
        double limit=Math.Min(.3,9/scale),best=limit,bestCorner=limit;
        Point? corner=null;
        Point result=grid;
        foreach(var other in sections)
        {
            if(other.Id==active.Id)continue;
            var bounds=active.Hull.Bounds;
            bounds.Offset(raw.X-other.Origin.X,raw.Y-other.Origin.Y);
            bounds.Inflate(limit,limit);
            if(!bounds.IntersectsWith(other.Hull.Bounds))continue;
            for(int i=0;i<active.Rim.Length;i++)
            {
                var a=active.Rim[i];var b=active.Rim[(i+1)%active.Rim.Length];
                var tangent=b-a;double length=tangent.Length;
                if(length<1e-7)continue;
                tangent/=length;
                Vec normal=new(-tangent.Y,tangent.X);
                Vec allowed=new(x?normal.X:0,z?normal.Y:0);
                for(int j=0;j<other.Rim.Length;j++)
                {
                    var c=other.Origin+other.Rim[j];
                    var d=other.Origin+other.Rim[(j+1)%other.Rim.Length];
                    var offset=c-(raw+a);
                    if(offset.Length<bestCorner && (x || Math.Abs(offset.X)<.00001) && (z || Math.Abs(offset.Y)<.00001))
                    {
                        bestCorner=offset.Length;
                        corner=raw+new Vec(x?offset.X:0,z?offset.Y:0);
                    }
                    if(allowed.LengthSquared<.00001 || Math.Abs(normal*(d-c))>.00005)continue;
                    double s1=tangent*offset,s2=tangent*(d-(raw+a));
                    if(Math.Max(s1,s2)<0 || Math.Min(s1,s2)>length)continue;
                    double shift=Math.Abs(normal*offset)/allowed.Length;
                    if(shift>=best)continue;
                    best=shift;
                    result=grid+allowed*((normal*(c-(grid+a)))/allowed.LengthSquared);
                }
            }
        }
        return corner??result;
    }

    void Track(Point point,ModifierKeys keys)
    {
        if(panning)center=panOrigin-(point-start)/scale;
        else if(drag!=null)
        {
            if(!moving && (point-start).Length<3)return;
            moving=true;
            preview=Position(drag,(point-start)/scale,keys);
        }
        else return;
        InvalidateVisual();
    }
    void Cancel()
    {
        if(panning)center=panOrigin;
        panning=moving=false;drag=null;
        if(IsMouseCaptured)ReleaseMouseCapture();
        Cursor=Cursors.Arrow;
        InvalidateVisual();
    }
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if(e.ChangedButton==MouseButton.Right && IsMouseCaptured){Cancel();e.Handled=true;return;}
        if(IsMouseCaptured || e.ChangedButton is not (MouseButton.Left or MouseButton.Middle))return;
        Focus();e.Handled=true;
        start=e.GetPosition(this);
        if(e.ChangedButton==MouseButton.Middle)
        {
            panOrigin=center;panning=CaptureMouse();
            if(panning)Cursor=Cursors.ScrollAll;
            return;
        }
        var hit=Hit(start);
        if(hit==null)return;
        selected=hit.Id;
        // The owner may synchronously replace the snapshots when selection changes.
        Picked?.Invoke(hit.Id);
        var current=sections.FirstOrDefault(s=>s.Id==hit.Id);
        if(current!=null && selected==current.Id && CaptureMouse())
        {
            drag=current;preview=current.Origin;moving=false;Cursor=Cursors.SizeAll;
        }
        InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p=e.GetPosition(this);
        if(IsMouseCaptured){Track(p,Keyboard.Modifiers);e.Handled=true;}
        else Cursor=Hit(p)==null?Cursors.Arrow:Cursors.Hand;
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if(!IsMouseCaptured || e.ChangedButton!=(panning?MouseButton.Middle:MouseButton.Left))return;
        e.Handled=true;Track(e.GetPosition(this),Keyboard.Modifiers);
        var hit=drag;
        var end=preview;
        bool commit=moving && hit!=null && ((float)end.X!=hit.Origin.X || (float)end.Y!=hit.Origin.Y);
        panning=false;Cancel();
        if(commit)Moved?.Invoke(hit!.Id,(float)end.X,(float)end.Y);
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){Cancel();base.OnLostMouseCapture(e);}
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e){Cancel();base.OnLostKeyboardFocus(e);}
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if(e.Key==Key.Escape && IsMouseCaptured){Cancel();e.Handled=true;return;}
        if(!e.IsRepeat)Modifier(e.Key);
    }
    protected override void OnPreviewKeyUp(KeyEventArgs e)=>Modifier(e.Key);
    void Modifier(Key key)
    {
        if(drag!=null && key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl)
            Track(Mouse.GetPosition(this),Keyboard.Modifiers);
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        e.Handled=true;
        if(IsMouseCaptured)return;
        var p=e.GetPosition(this);var anchor=World(p);
        scale=Math.Clamp(scale*Math.Pow(1.16,e.Delta/120d),MinScale,MaxScale);
        center+=anchor-World(p);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        var canvas=UiTheme.Dark?UiTheme.Canvas:UiTheme.Surface;
        dc.DrawRectangle(canvas,null,new Rect(0,0,w,h));
        double grid=1;
        while(grid*scale<17)grid*=2;
        while(grid*scale>80 && grid>.25)grid*=.5;
        var origin=Screen(default);
        double step=scale*grid;
        var minor=new Pen(UiTheme.Dark?Gray(52):Gray(234),1);
        var axis=new Pen(UiTheme.Dark?Gray(123):Gray(181),1);
        for(double x=origin.X%step;x<w;x+=step)
            dc.DrawLine(Math.Abs(x-origin.X)<.01?axis:minor,new(x,0),new(x,h));
        for(double y=origin.Y%step;y<h;y+=step)
            dc.DrawLine(Math.Abs(y-origin.Y)<.01?axis:minor,new(0,y),new(w,y));
        void Caption(string value,Point at,bool inverted=false)
        {
            var text=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Font,
                12,inverted?canvas:UiTheme.Ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var top=at-new Vec(text.Width/2,text.Height/2);
            dc.DrawRoundedRectangle(inverted?UiTheme.Ink:canvas,null,new(top.X-4,top.Y-1,text.Width+8,text.Height+2),2,2);
            dc.DrawText(text,top);
        }
        var roofFill=UiTheme.Dark?UiTheme.Rule:Gray(223);
        var selectionFill=UiTheme.Dark?Gray(96):Gray(183);
        var roofEdge=UiTheme.Dark?UiTheme.Muted:Gray(99);
        var creaseColor=UiTheme.Dark?UiTheme.Muted:Gray(136);
        var selectedCrease=UiTheme.Dark?UiTheme.Ink:Gray(66);
        void Draw(Section s,bool active)
        {
            var pt=Screen(s==drag?preview:s.Origin);
            dc.PushTransform(new MatrixTransform(scale,0,0,scale,pt.X,pt.Y));
            var outline=new Pen(active?UiTheme.Ink:roofEdge,(active?2.2:1.2)/scale){LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(active?selectionFill:roofFill,outline,s.Hull);
            var crease=new Pen(active?selectedCrease:creaseColor,1/scale);
            if(s.Valley)crease.DashStyle=DashStyles.Dash;
            foreach(var (a,b) in s.Creases)dc.DrawLine(crease,(Point)a,(Point)b);
            dc.Pop();
            Caption(s.Id.ToString(),pt+s.Label*scale,active);
        }
        foreach(var s in sections)if(s.Id!=selected)Draw(s,false);
        foreach(var s in sections)if(s.Id==selected)Draw(s,true);
        Caption("N",new(w-24,16));
        var north=new Pen(UiTheme.Ink,1.7);
        dc.DrawLine(north,new(w-24,26),new(w-24,45));
        dc.DrawLine(north,new(w-24,26),new(w-29,34));
        dc.DrawLine(north,new(w-24,26),new(w-19,34));
        Caption($"Grid  {grid:0.##} m",new(50,h-18));
        if(moving)Caption($"X  {preview.X:0.###} m     Z  {preview.Y:0.###} m",new(w*.5,h-18),true);
    }
}
