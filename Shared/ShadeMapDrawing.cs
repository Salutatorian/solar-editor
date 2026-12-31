#if WINDOWS
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DrawingSurface=System.Windows.FrameworkElement;
#else
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using DrawingSurface=Avalonia.Controls.Control;
#endif

namespace SolarEditor;

// Both native editors draw the plan and histogram as single visuals. In
// particular, a large roof should not require thousands of focusable controls.
abstract class ShadeDrawing:DrawingSurface
{
    protected float W,H;
    public static SolidColorBrush Paint(int c)=>new(Color.FromRgb((byte)(c>>16),(byte)(c>>8),(byte)c));
    public static readonly SolidColorBrush[] Swatches=[
        Paint(0x439d9f),Paint(0x92d8c6),Paint(0xc4db95),Paint(0xf4c469),Paint(0xef8b52),Paint(0xb3494d),Paint(0x66717d)];
    public static readonly SolidColorBrush Available=Paint(0x459e9e),Lost=Paint(0xe89050);
    static readonly SolidColorBrush charcoal=Paint(0x101a21),white=Paint(0xffffff);
    public static readonly string[] Ranges=["0%","<3%","3–6%","6–12%","12–25%","≥25%","No light"];
    public static int Colour(double? percent)=>percent switch {null=>6,<=0=>0,<3=>1,<6=>2,<12=>3,<25=>4,_=>5};

    protected ShadeDrawing(){ClipToBounds=true;Focusable=true;}
    protected abstract void Draw(DrawingContext dc);
#if WINDOWS
    static readonly Typeface typeface=new("Segoe UI");
    protected override void OnRender(DrawingContext dc)
    {
        W=(float)ActualWidth;H=(float)ActualHeight;
        if(W>1 && H>1)Draw(dc);
    }
#else
    static readonly Typeface typeface=Typeface.Default;
    public override void Render(DrawingContext dc)
    {
        W=(float)Bounds.Width;H=(float)Bounds.Height;
        if(W>1 && H>1)Draw(dc);
    }
#endif

    protected void Label(DrawingContext dc,string text,float x,float y,double size,SolidColorBrush colour,
        bool backed=false,double align=.5)
    {
        var line=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,typeface,size,colour
#if WINDOWS
            ,VisualTreeHelper.GetDpi(this).PixelsPerDip
#endif
        );
        var at=new Point(x-align*line.Width,y-line.Height*.5);
        if(backed)dc.DrawRectangle(UiTheme.Surface,null,new Rect(at.X-4,at.Y-2,line.Width+8,line.Height+4));
        dc.DrawText(line,at);
    }

    protected static SolidColorBrush Lettering(int colour)=>colour>=5?white:charcoal;
    protected static Vector2 V(Point p)=>new((float)p.X,(float)p.Y);
}

sealed class ShadePlan:ShadeDrawing
{
    static Vector2 Plan(Vector3 p)=>new(p.X,p.Z);
    public static Vector2[] Outline(Face face)
    {
        Vector2 P(float x,float y)=>Plan(face.Point(x,y));
        if(face.Boundary!=null)return face.Boundary.Select(p=>P(p.X,p.Y)).ToArray();
        return [P(-face.Ridge/2,-face.H/2),P(face.Ridge/2,-face.H/2),P(face.W/2,face.H/2),P(-face.W/2,face.H/2)];
    }

    sealed class Shape(Face face,ShadePanel? panel=null)
    {
        public readonly Face Face=face;
        public readonly ShadePanel? Panel=panel;
        public readonly Vector2 Center=Plan(face.Center);
        public readonly Vector2 Axis=Plan(face.U);
        public readonly float Depth=face.H*MathF.Abs(face.N.Y);
        public readonly StreamGeometry Polygon=Build(face);
        static StreamGeometry Build(Face face)
        {
            var ring=Outline(face);
            var path=new StreamGeometry();
            using var g=path.Open();
#if WINDOWS
            g.BeginFigure(new(ring[0].X,ring[0].Y),true,true);
            foreach(var p in ring.AsSpan(1))g.LineTo(new(p.X,p.Y),true,false);
#else
            g.BeginFigure(new(ring[0].X,ring[0].Y),true);
            foreach(var p in ring.AsSpan(1))g.LineTo(new(p.X,p.Y));
            g.EndFigure(true);
#endif
            return path;
        }
        public bool Contains(Vector2 p,float tolerance)
        {
            var d=p-Center;
            return Math.Abs(Vector2.Dot(Axis,d))<=Math.Max(Face.W*.5f,tolerance)
                && Math.Abs(Axis.X*d.Y-Axis.Y*d.X)<=Math.Max(Depth*.5f,tolerance);
        }
        public bool Fits(float width,float height,float scale)=>
            Math.Abs(Axis.X)*width+Math.Abs(Axis.Y)*height<Face.W*scale &&
            Math.Abs(Axis.Y)*width+Math.Abs(Axis.X)*height<Depth*scale;
    }

    Shape[] roofs=[],panels=[];
    ShadeMap? study;
    public string EmptyMessage="Preparing the map…";
    public event Action<int?>? Pick,Hover;
    public int? Selection;
    public int Hour=-1;
    Vector2 center,down,home;
    float scale=1;
    bool fit=true,held,dragged;
    int? hovering;
    Vector2 Mid=>new(W/2,H/2);
    Vector2 Screen(Vector2 p)=>Mid+(p-center)*scale;
    Vector2 World(Vector2 p)=>center+(p-Mid)/scale;
    public void Set(ShadeMap value,bool reset)
    {
        study=value;
        roofs=value.Roofs.OrderBy(f=>f.Center.Y).Select(f=>new Shape(f)).ToArray();
        panels=value.Panels.OrderBy(p=>p.Plane.Center.Y).Select(p=>new Shape(p.Plane,p)).ToArray();
        if(reset)fit=true;
        hovering=null;InvalidateVisual();
    }
    public void Fit(){fit=true;InvalidateVisual();}
    public void Locate()
    {
        var found=panels.FirstOrDefault(p=>p.Panel!.Id==Selection);
        if(found==null){Fit();return;}
        fit=false;center=found.Center;
        scale=Math.Clamp(.48f*Math.Min(W,H)/Math.Max(found.Depth,found.Face.W),.01f,3000);
        InvalidateVisual();
    }
    public void Zoom(float steps)=>Zoom(Mid,steps);
    void Zoom(Vector2 p,float steps)
    {
        fit=false;
        var point=World(p);
        scale=Math.Clamp(scale*MathF.Pow(1.18f,steps),.01f,3000);
        center+=point-World(p);InvalidateVisual();
    }
    int? At(Vector2 point)
    {
        var world=World(point);
        for(int i=panels.Length-1;i>=0;i--)
            if(panels[i].Contains(world,3/scale))return panels[i].Panel!.Id;
        return null;
    }
    void Down(Vector2 p)
    {
        Focus();down=p;home=center;dragged=false;held=true;
    }
    void Move(Vector2 p)
    {
        if(held)
        {
            if(!dragged && Vector2.DistanceSquared(p,down)<9)return;
            dragged=true;fit=false;center=home+(down-p)/scale;InvalidateVisual();
        }
        else SetHover(At(p));
    }
    void Release(Vector2 p)
    {
        if(held && !dragged)Pick?.Invoke(At(p));
        held=false;SetHover(At(p));
    }
    void SetHover(int? id)
    {
        if(hovering==id)return;
        hovering=id;Hover?.Invoke(id);InvalidateVisual();
    }
    public ShadePlan()
    {
#if WINDOWS
        MouseLeftButtonDown+=(_,e)=>{if(CaptureMouse())Down(V(e.GetPosition(this)));};
        MouseLeftButtonUp+=(_,e)=>{Release(V(e.GetPosition(this)));ReleaseMouseCapture();};
        MouseMove+=(_,e)=>Move(V(e.GetPosition(this)));
        MouseLeave+=(_,_)=>SetHover(null);
        LostMouseCapture+=(_,_)=>held=false;
        MouseWheel+=(_,e)=>{Zoom(V(e.GetPosition(this)),e.Delta/120f);e.Handled=true;};
#else
        PointerPressed+=(_,e)=>{
            if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
            e.Pointer.Capture(this);Down(V(e.GetPosition(this)));
        };
        PointerReleased+=(_,e)=>{Release(V(e.GetPosition(this)));e.Pointer.Capture(null);};
        PointerMoved+=(_,e)=>Move(V(e.GetPosition(this)));
        PointerExited+=(_,_)=>SetHover(null);
        PointerCaptureLost+=(_,_)=>held=false;
        PointerWheelChanged+=(_,e)=>{Zoom(V(e.GetPosition(this)),(float)e.Delta.Y);e.Handled=true;};
#endif
        KeyDown+=(_,e)=>{
            switch(e.Key)
            {
                case Key.F:Fit();break;
                case Key.Escape:Pick?.Invoke(null);break;
                case Key.Enter:Locate();break;
                case Key.Add:Zoom(1);break;
                case Key.Subtract:Zoom(-1);break;
                default:return;
            }
            e.Handled=true;
        };
    }

    void FitSite()
    {
        Vector2 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
        foreach(var shape in roofs.Concat(panels))
        foreach(var p in Outline(shape.Face)){min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
        if(!float.IsFinite(min.X))return;
        center=(min+max)/2;
        var size=Vector2.Max(max-min,new Vector2(.5f));
        scale=Math.Clamp(Math.Min((W-88)/size.X,(H-64)/size.Y),.01f,3000);
    }
    protected override void Draw(DrawingContext dc)
    {
        var background=UiTheme.Dark?UiTheme.Canvas:UiTheme.Surface;
        dc.DrawRectangle(background,null,new Rect(0,0,W,H));
        if(study==null || panels.Length==0)
        {
            Label(dc,study==null?EmptyMessage:"Add a panel or open the shaded example.",W/2,H/2,14,UiTheme.Muted);
            return;
        }
        if(fit)FitSite();
        var origin=Screen(default);
        float grid=1;
        while(grid*scale<28)grid*=2;
        while(grid*scale>72)grid*=.5f;
        float step=grid*scale;
        var gridPen=new Pen(Paint(UiTheme.Dark?0x2b2e32:0xeeeff1),1);
        for(float x=origin.X%step;x<W;x+=step)dc.DrawLine(gridPen,new(x,0),new(x,H));
        for(float y=origin.Y%step;y<H;y+=step)dc.DrawLine(gridPen,new(0,y),new(W,y));
        var roof=Paint(UiTheme.Dark?0x40464d:0xdce1e5);
        var roofEdge=new Pen(Paint(UiTheme.Dark?0x848f9b:0x86919a),1.25/scale);
        var outlines=new Pen(Paint(0x17212a),1.3/scale);
        var glow=new Pen(Brushes.White,4.5/scale);
        bool Visible(Shape s)
        {
            var p=Screen(s.Center);
            float extent=(s.Face.W+s.Depth)*.5f*scale;
            return p.X+extent>=0 && p.X-extent<=W && p.Y+extent>=0 && p.Y-extent<=H;
        }
        int Tint(Shape shape)=>Colour(study.Bypassed?null:shape.Panel!.Dc[Hour].LossPercent);
#if WINDOWS
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,origin.X,origin.Y));
#else
        using(var matrix=dc.PushTransform(new Matrix(scale,0,0,scale,origin.X,origin.Y)))
#endif
        {
            foreach(var shape in roofs)dc.DrawGeometry(roof,roofEdge,shape.Polygon);
            void Panel(Shape shape)
            {
                var fill=Swatches[Tint(shape)];
                bool active=Selection==shape.Panel!.Id,over=hovering==shape.Panel.Id;
                if(shape.Depth*scale<3)
                {
                    // An edge-on balcony panel collapses to a line in plan.
                    var offset=shape.Axis*shape.Face.W*.5f;
                    var a=shape.Center-offset;var b=shape.Center+offset;
                    if(active || over)dc.DrawLine(new Pen(Brushes.White,10/scale),new(a.X,a.Y),new(b.X,b.Y));
                    dc.DrawLine(new Pen(fill,6/scale),new(a.X,a.Y),new(b.X,b.Y));
                    return;
                }
                if(active || over)dc.DrawGeometry(null,glow,shape.Polygon);
                dc.DrawGeometry(fill,active?new Pen(Brushes.Black,2/scale):outlines,shape.Polygon);
            }
            foreach(var shape in panels)if(Visible(shape) && shape.Panel!.Id!=Selection)Panel(shape);
            foreach(var shape in panels)if(Visible(shape) && shape.Panel!.Id==Selection)Panel(shape);
        }
#if WINDOWS
        dc.Pop();
#endif
        foreach(var shape in roofs)
        {
            if(shape.Face.Index!=0 || !Visible(shape) || panels.Any(p=>p.Face.Roof.Id==shape.Face.Roof.Id))continue;
            if(!shape.Face.Contains(0,0) || !shape.Fits(76,44,scale))continue;
            var c=Screen(shape.Center);
            Label(dc,$"Roof #{shape.Face.Roof.Id}",c.X,c.Y-9,12,UiTheme.Ink);
            Label(dc,$"{shape.Face.Roof.Height:0.#} m",c.X,c.Y+9,12,UiTheme.Muted);
        }
        foreach(var shape in panels)
        {
            if(!Visible(shape))continue;
            var panel=shape.Panel!;
            var c=Screen(shape.Center);
            var energy=panel.Dc[Hour];
            string id=$"#{panel.Id}";
            string loss=study.Bypassed?"—":ShadeMapWindow.Percent(energy);
            var ink=Lettering(Tint(shape));
            if(shape.Fits(Math.Max(id.Length,loss.Length)*7+5,36,scale))
            {
                string wh=ShadeMapWindow.Energy(energy.LossWh);
                bool full=shape.Fits(wh.Length*7+6,55,scale) && !study.Bypassed && energy.UnshadedWh>0;
                Label(dc,id,c.X,c.Y-(full?17:8),12,ink);
                Label(dc,loss,c.X,c.Y+(full?0:8),12.5,ink);
                if(full)Label(dc,wh,c.X,c.Y+17,11.5,ink);
            }
            else if(shape.Fits(id.Length*6.5f+3,18,scale))Label(dc,id,c.X,c.Y,11.5,ink);
        }
        var axis=new Pen(UiTheme.Ink,1.7);
        float right=W-24;
        Label(dc,"N",right,17,12,UiTheme.Ink,true);
        dc.DrawLine(axis,new(right,29),new(right,47));
        dc.DrawLine(axis,new(right,29),new(right-5,37));
        dc.DrawLine(axis,new(right,29),new(right+5,37));
        float bar=step*2;
        Label(dc,$"{2*grid:0.###} m",18+bar*.5f,H-28,11.5,UiTheme.Ink,true);
        dc.DrawLine(axis,new(18,H-14),new(18+bar,H-14));
        dc.DrawLine(axis,new(18,H-20),new(18,H-14));
        dc.DrawLine(axis,new(18+bar,H-20),new(18+bar,H-14));
    }
}

sealed class ShadeHours:ShadeDrawing
{
    public ShadeSeries? Series;
    public ShadeMap? Study;
    public int Hour=-1;
    public event Action<int>? Pick,Hover;
    int over=-1;
    const float Left=70,Right=13;
    int At(Point p)=>p.X<Left || p.X>=W-Right ? -1 : Math.Clamp((int)((p.X-Left)*24/(W-Left-Right)),0,23);
    void PointTo(int h)
    {
        if(over==h)return;
        over=h;Hover?.Invoke(h);InvalidateVisual();
    }
    public ShadeHours()
    {
        Height=114;Focusable=false;
#if WINDOWS
        MouseLeftButtonDown+=(_,e)=>Pick?.Invoke(At(e.GetPosition(this)));
        MouseMove+=(_,e)=>PointTo(At(e.GetPosition(this)));
        MouseLeave+=(_,_)=>PointTo(-1);
#else
        PointerPressed+=(_,e)=>Pick?.Invoke(At(e.GetPosition(this)));
        PointerMoved+=(_,e)=>PointTo(At(e.GetPosition(this)));
        PointerExited+=(_,_)=>PointTo(-1);
#endif
    }
    protected override void Draw(DrawingContext dc)
    {
        dc.DrawRectangle(UiTheme.Surface,null,new Rect(0,0,W,H));
        if(Study==null || Series==null || W<Left+Right+24)return;
        float bottom=H-24,span=bottom-10,slot=(W-Left-Right)/24;
        double high=Enumerable.Range(0,24).Max(h=>Math.Max(Series[h].AvailableWh,Series[h].UnshadedWh));
        var rule=new Pen(UiTheme.Rule,1);
        if(high>0)
        {
            Label(dc,ShadeMapWindow.Energy(high),Left-8,10,11,UiTheme.Muted,align:1);
            dc.DrawLine(rule,new(Left,10),new(W-Right,10));
        }
        Label(dc,"0",Left-8,bottom,11,UiTheme.Muted,align:1);
        for(int h=0;h<24;h++)
        {
            var values=Series[h];
            float x=Left+slot*h;
            if(h==Hour || h==over)dc.DrawRectangle(UiTheme.Canvas,h==Hour?new Pen(UiTheme.Ink,1):null,new Rect(x,7,slot,bottom-5));
            if(high>0)
            {
                double actual=values.AvailableWh/high*span,loss=values.LossWh/high*span;
                double bar=slot*.76;
                if(actual>0)dc.DrawRectangle(Available,null,new Rect(x+slot*.12,bottom-actual,bar,actual));
                if(loss>0)dc.DrawRectangle(Lost,null,new Rect(x+slot*.12,bottom-actual-loss,bar,loss));
            }
            if(h%3==0)Label(dc,Study.Fixed?$"+{h} h":Study.Hour(h).Time.ToString("HH:mm"),x+slot/2,H-11,11,UiTheme.Muted);
        }
        dc.DrawLine(rule,new(Left,bottom),new(W-Right,bottom));
    }
}
