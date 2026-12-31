#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
#endif
using static SolarEditor.StudyUi;
namespace SolarEditor;

enum DayMetric { Charge,Delivered,Requested,Solar,Stored,Grid,Room }

// Two linked series, one time cursor. Draw the background and curves only
// when the dimensions, test or metric change. Scrubbing moves three objects.
sealed class DayPlot : Canvas
{
    readonly Rectangle cursor=new(){Fill=UiTheme.Ink,Width=1,IsHitTestVisible=false};
    readonly Ellipse aDot=new(),bDot=new();
    DayComparison? data;
    DayMetric page;
    int at;
    double low,high,top,bottom,left,right;
    public Action<double>? Seek;
    readonly SolidColorBrush aColor=Sea,bColor=Gold;
    static double Value(DayPoint p,DayMetric metric)=>metric switch {
        DayMetric.Delivered=>p.DeliveredW*.001,DayMetric.Requested=>p.RequestedW*.001,
        DayMetric.Solar=>p.SolarW*.001,DayMetric.Stored=>p.StoredWh*.001,
        DayMetric.Grid=>p.GridW*.001,DayMetric.Room=>p.TemperatureF??0,_=>p.Charge*100
    };
    public DayPlot()
    {
        ClipToBounds=true;Background=UiTheme.Paper;Height=201;
        foreach(var marker in new[]{aDot,bDot})
        {
            marker.Width=marker.Height=9;marker.Stroke=UiTheme.Paper;marker.StrokeThickness=1.5;
        }
        aDot.Fill=aColor;bDot.Fill=bColor;
        SizeChanged+=(_,_)=>Paint();
        void Pick(double x)
        {
            if(data!=null && right>left)Seek?.Invoke(Math.Clamp((x-left)/(right-left),0,1)*86400);
        }
#if WINDOWS
        MouseLeftButtonDown+=(_,e)=>{CaptureMouse();Pick(e.GetPosition(this).X);e.Handled=true;};
        MouseLeftButtonUp+=(_,e)=>{if(IsMouseCaptured){ReleaseMouseCapture();e.Handled=true;}};
        MouseMove+=(_,e)=>{if(IsMouseCaptured)Pick(e.GetPosition(this).X);};
        Cursor=System.Windows.Input.Cursors.Cross;
#else
        PointerPressed+=(_,e)=>{e.Pointer.Capture(this);Pick(e.GetPosition(this).X);e.Handled=true;};
        PointerReleased+=(_,e)=>{if(e.Pointer.Captured==this)e.Pointer.Capture(null);};
        PointerMoved+=(_,e)=>{if(e.Pointer.Captured==this)Pick(e.GetPosition(this).X);};
        Cursor=new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Cross);
#endif
    }
    public void Chart(DayComparison day,DayMetric metric)
    {
        data=day;page=metric;
        at=Math.Min(at,day.A.Points.Length-1);
        Paint();
    }
    double X(double s)=>left+(right-left)*(s/86400);
    double Y(double value)=>bottom-(bottom-top)*((value-low)/(high-low));
    void Rect(double x,double y,double w,double h,SolidColorBrush fill)
    {
        if(w<=0 || h<=0)return;
        var block=new Rectangle{Fill=fill,Width=w,Height=h,IsHitTestVisible=false};
        SetLeft(block,x);SetTop(block,y);Children.Add(block);
    }
    void Text(string s,double x,double y,double w,TextAlignment align=TextAlignment.Center,SolidColorBrush? ink=null)
    {
        var t=Label(s,11,false,ink??UiTheme.Muted);
        t.TextAlignment=align;t.Width=w;t.IsHitTestVisible=false;
        SetLeft(t,x);SetTop(t,y);Children.Add(t);
    }
    void Paint()
    {
        Children.Clear();
#if WINDOWS
        double width=ActualWidth,height=ActualHeight;
#else
        double width=Bounds.Width,height=Bounds.Height;
#endif
        if(data==null || width<200 || height<125)return;
        left=69;right=width-28;top=15;bottom=height-55;
        var points=data.A.Points;
        var values=points.Concat(data.B.Points).Select(p=>Value(p,page));
        low=0;high=100;
        if(page==DayMetric.Room)
        {
            low=Math.Floor(values.Min())-1;
            high=low+4*Math.Max(1,Math.Ceiling((values.Max()+.5-low)/4));
        }
        else if(page!=DayMetric.Charge)
        {
            var max=values.Max();
            double step=max switch{<=.4=>.1,<=1=>.25,<=2=>.5,<=4=>1,<=8=>2,<=16=>4,_=>Math.Ceiling(max/4)};
            high=step*4;
        }
        // Night is determined by the actual local sun, not fixed wall times.
        var night=Tone("#101215","#DFE3EA");
        for(int i=0;i<points.Length-1;)
        {
            int k=i+1;
            while(k<points.Length-1 && points[k].Dark==points[i].Dark)k++;
            if(points[i].Dark)Rect(X(points[i].Second),top,X(points[k].Second)-X(points[i].Second),bottom-top,night);
            i=k;
        }
        for(int i=0;i<=4;i++)
        {
            double value=low+(high-low)*i/4,y=Y(value);
            string label=page switch{DayMetric.Charge=>$"{value:0}%",DayMetric.Stored=>$"{value:0.##} kWh",
                DayMetric.Room=>$"{value:0.#}°F",_=>$"{value:0.##} kW"};
            Text(label,0,y-7,left-10,TextAlignment.Right);Rect(left,y,right-left,1,UiTheme.Rule);
        }
        int stepH=width>=790?3:4;
        for(int h=0;h<=24;h+=stepH)
        {
            var x=X(h*3600);
            Rect(x,top,1,bottom-top,UiTheme.Rule);
            Text(data.A.At(h*3600).ToString("HH:mm"),x-24,bottom+33,48);
        }
        void Curve(DayResult r,SolidColorBrush pen,string name,double ordinate,bool dashed)
        {
            var path=new Polyline{Stroke=pen,StrokeThickness=2,IsHitTestVisible=false};
#if WINDOWS
            path.Points=new PointCollection();
            if(dashed)path.StrokeDashArray=new DoubleCollection{3,2};
#else
            if(dashed)path.StrokeDashArray=new Avalonia.Collections.AvaloniaList<double>{3,2};
#endif
            for(int i=0;i<r.Points.Length;i++)
            {
                var p=r.Points[i];
                double y=Y(Value(p,page));
                // A grid import is the mean for the preceding interval. Keep
                // its full width even for a short charge between two zeros.
                if(page==DayMetric.Grid && i>0)path.Points.Add(new Point(X(r.Points[i-1].Second),y));
                path.Points.Add(new Point(X(p.Second),y));
            }
            Children.Add(path);
            Text(name,14,ordinate-4,left-24,TextAlignment.Right,pen);
            Rect(left,ordinate,right-left,6,UiTheme.Rule);
            // Coalesce outages whose separation is smaller than a display pixel.
            double start=-1,end=-1;
            var alert=Tone("#F2847F","#AE3535");
            foreach(var gap in r.Gaps)
            {
                if(start<0 || X(gap.From)>end+1)
                {
                    if(start>=0)Rect(start,ordinate,Math.Max(1,end-start),6,alert);
                    start=Math.Clamp(X(gap.From),left,right-1);
                }
                end=Math.Min(right,X(gap.To));
            }
            if(start>=0)Rect(start,ordinate,Math.Max(1,end-start),6,alert);
        }
        Curve(data.A,aColor,"A",bottom+9,false);
        Curve(data.B,bColor,"B",bottom+21,true);
        SetTop(cursor,top-3);cursor.Height=bottom-top+33;
        Children.Add(cursor);Children.Add(aDot);Children.Add(bDot);
        Move(at);
    }
    public void Move(int index)
    {
        at=index;
        if(data==null || right<=left)return;
        var a=data.A.Points[index];var b=data.B.Points[index];
        double x=X(a.Second);
        SetLeft(cursor,x);
        SetLeft(aDot,x-4.5);SetLeft(bDot,x-4.5);
        SetTop(aDot,Y(Value(a,page))-4.5);SetTop(bDot,Y(Value(b,page))-4.5);
    }
}
