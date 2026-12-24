using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using WPoint=System.Windows.Point;

namespace SolarEditor;

sealed partial class RoofPlan : FrameworkElement
{
    internal List<PlanPoint> Corners {get;private set;}=[];
    internal int Selected {get;private set;}=-1;
    internal bool Closed {get;private set;}
    internal double Snap=.25;
    internal int Ridge;
    internal float RidgeFraction=.5f;
    internal List<(int Id,PlanPoint[] Points)> ContextRoofs=[];
    internal void ShowContext(IEnumerable<Roof> roofs)
    {
        foreach(var roof in roofs)
        {
            float w=roof.Width/2,d=roof.Depth/2;
            PlanPoint[] corners=roof.Style==RoofStyle.Outline?roof.PlanOutline().ToArray():
                [new(-w,-d),new(w,-d),new(w,d),new(-w,d)];
            ContextRoofs.Add((roof.Id,corners.Select(p=>{
                var world=roof.Origin+roof.East*p.X+roof.South*p.Y;
                return new PlanPoint(world.X,world.Z);
            }).ToArray()));
        }
        InvalidateVisual();
    }
    internal event Action? Changed;
    readonly Stack<(PlanPoint[] points,int index,bool closed)> undo=[],redo=[];
    double scale=35;
    WPoint center;
    int drag=-1;
    bool moved,pan;
    WPoint? cursor;
    WPoint last;
    static SolidColorBrush ink=>UiTheme.Ink;
    static SolidColorBrush soft=>UiTheme.Muted;
    static SolidColorBrush sheet=>UiTheme.Dark?UiTheme.Canvas:UiTheme.Surface;
    static readonly Typeface font=new("Segoe UI");

    internal RoofPlan()
    {
        Focusable=true;
        ClipToBounds=true;
        Cursor=Cursors.Cross;
        Loaded+=(_,_)=>UiTheme.Changed+=InvalidateVisual;
        Unloaded+=(_,_)=>UiTheme.Changed-=InvalidateVisual;
    }
    WPoint Screen(PlanPoint p)=>new(ActualWidth/2+(p.X-center.X)*scale,ActualHeight/2+(p.Y-center.Y)*scale);
    WPoint World(WPoint p)=>new((p.X-ActualWidth/2)/scale+center.X,(p.Y-ActualHeight/2)/scale+center.Y);
    PlanPoint Position(WPoint pointer)
    {
        var point=World(pointer);
        double Round(double n)=>Snap>0 && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
            ?Math.Round(n/Snap)*Snap:Math.Round(n,3);
        var p=new PlanPoint((float)Round(point.X),(float)Round(point.Y));
        if(Corners.Count==0 || !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return p;
        var from=drag<0?Corners[^1]:Corners[(drag+Corners.Count-1)%Corners.Count];
        return Math.Abs(p.X-from.X)>Math.Abs(p.Y-from.Y)?new(p.X,from.Y):new(from.X,p.Y);
    }
    (PlanPoint[],int,bool) State()=>(Corners.ToArray(),Selected,Closed);
    void Remember(){undo.Push(State());redo.Clear();}
    void Update(){InvalidateVisual();Changed?.Invoke();}
    internal void History(bool forward)
    {
        if(IsMouseCaptured)return;
        var source=forward?redo:undo;
        if(!source.TryPop(out var prev))return;
        (forward?undo:redo).Push(State());
        Corners=[..prev.points];Selected=prev.index;Closed=prev.closed;Update();
    }
    internal void SetShape(IEnumerable<PlanPoint> points,bool record=true)
    {
        if(record)Remember();
        Corners=[..points];Selected=Corners.Count>0?0:-1;Closed=Corners.Count>=3;
        Fit();Update();
    }
    internal void Fit()
    {
        if(Corners.Count<2 && FitTrace())return;
        var all=Corners.Concat(ContextRoofs.SelectMany(c=>c.Points)).ToArray();
        var x=all.Select(p=>(double)p.X).DefaultIfEmpty(0);
        var y=all.Select(p=>(double)p.Y).DefaultIfEmpty(0);
        center=new((x.Min()+x.Max())*.5,(y.Min()+y.Max())*.5);
        double w=Math.Max(1,x.Max()-x.Min()),h=Math.Max(1,y.Max()-y.Min());
        if(all.Length<2){w=15;h=11;}
        if(ContextRoofs.Count!=0){w*=1.5;h*=1.5;}
        scale=Math.Clamp(.76*Math.Min(ActualWidth/w,ActualHeight/h),.25,350);
        InvalidateVisual();
    }
    internal void SetCorner(PlanPoint p)
    {
        if(Selected<0 || p==Corners[Selected])return;
        Remember();Corners[Selected]=p;Update();
    }
    internal void Remove()
    {
        if(Selected<0)return;
        Remember();Corners.RemoveAt(Selected);Selected=Math.Min(Selected,Corners.Count-1);
        if(Corners.Count<3)Closed=false;
        Update();
    }
    internal void CloseLoop()
    {
        if(Closed || Corners.Count<3)return;
        Remember();Closed=true;Update();
    }
    internal string? Issue=>Corners.Count<3?"Place at least three corners.":Roof.OutlineIssue(Corners);
    internal double Area=>Math.Abs(Corners.Select((p,i)=>{
        var b=Corners[(i+1)%Corners.Count];return (double)p.X*b.Y-(double)p.Y*b.X;
    }).Sum()*.5);
    int VertexAt(WPoint point)=>Corners.FindIndex(p=>(Screen(p)-point).Length<=9);
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();e.Handled=true;
        if(TraceClick(e))return;
        var p=e.GetPosition(this);
        if(e.ChangedButton==MouseButton.Right){History(false);return;}
        if(e.ChangedButton==MouseButton.Middle){last=p;pan=CaptureMouse();Cursor=Cursors.ScrollAll;return;}
        if(e.ChangedButton!=MouseButton.Left)return;
        var index=VertexAt(p);
        if(index==0 && !Closed && Corners.Count>=3){CloseLoop();return;}
        if(index>=0)
        {
            Selected=index;
            if(CaptureMouse()){drag=index;moved=false;last=p;}
            Update();return;
        }
        var next=Position(p);
        if(!Closed)
        {
            if(Corners.Count>0 && next==Corners[^1])return;
            Remember();Corners.Add(next);Selected=Corners.Count-1;Update();return;
        }
        for(int i=0;i<Corners.Count;i++)
        {
            var a=Screen(Corners[i]);var d=Screen(Corners[(i+1)%Corners.Count])-a;
            double t=System.Windows.Vector.Multiply(p-a,d)/Math.Max(.0001,d.LengthSquared);
            if(t<=0 || t>=1 || (p-(a+d*t)).Length>7)continue;
            var q=World(a+d*t);
            Remember();Selected=i+1;
            Corners.Insert(Selected,new((float)q.X,(float)q.Y));
            if(CaptureMouse()){drag=Selected;moved=true;}
            Update();return;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p=e.GetPosition(this);cursor=p;
        if(pan){center-=(p-last)/scale;last=p;InvalidateVisual();return;}
        if(drag>=0)
        {
            if(!moved && (p-last).Length<2)return;
            if(!moved){Remember();moved=true;}
            Corners[drag]=Position(p);Update();return;
        }
        Cursor=VertexAt(p)>=0?Cursors.SizeAll:Cursors.Cross;
        if(!Closed)InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if(IsMouseCaptured)ReleaseMouseCapture();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){pan=false;drag=-1;Cursor=Cursors.Cross;InvalidateVisual();}
    protected override void OnMouseLeave(MouseEventArgs e){cursor=null;InvalidateVisual();}
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var p=e.GetPosition(this);
        var anchor=World(p);
        scale=Math.Clamp(scale*Math.Pow(1.16,e.Delta/120.0),.25,400);
        center+=anchor-World(p);e.Handled=true;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        var w=ActualWidth;var h=ActualHeight;
        dc.DrawRectangle(sheet,null,new Rect(0,0,w,h));
        DrawTrace(dc);
        double grid=1;
        while(scale*grid<27)grid*=2;
        while(scale*grid>94)grid/=2;
        var origin=Screen(new(0,0));
        bool tracing=HasTrace && !traceHidden;
        SolidColorBrush Tint(byte alpha)=>new(Color.FromArgb(alpha,ink.Color.R,ink.Color.G,ink.Color.B));
        var minor=new Pen(Tint(tracing?(byte)40:(byte)22),1);
        var axis=new Pen(Tint(tracing?(byte)124:(byte)92),1);
        var contextFill=Tint(25);
        // A contrasting keyline keeps fine strokes visible on light and dark parts of a plan.
        var backing=tracing?new Pen(sheet,4){LineJoin=PenLineJoin.Round}:null;
        double step=scale*grid;
        for(double i=origin.X%step;i<w;i+=step)
            dc.DrawLine(Math.Abs(i-origin.X)<.01?axis:minor,new(i,0),new(i,h));
        for(double i=origin.Y%step;i<h;i+=step)
            dc.DrawLine(Math.Abs(i-origin.Y)<.01?axis:minor,new(0,i),new(w,i));
        void Caption(string text,WPoint pt,Brush color)
        {
            var line=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,
                12,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var top=pt-new System.Windows.Vector(line.Width*.5,line.Height*.5);
            dc.DrawRectangle(sheet,null,new(top.X-3,top.Y-1,line.Width+6,line.Height+2));
            dc.DrawText(line,top);
        }
        foreach(var (id,corners) in ContextRoofs)
        {
            if(corners.Length<3)continue;
            var background=new StreamGeometry();
            using(var shape=background.Open())
            {
                shape.BeginFigure(Screen(corners[0]),true,true);
                shape.PolyLineTo(corners.Skip(1).Select(Screen).ToArray(),true,false);
            }
            if(backing!=null)dc.DrawGeometry(null,backing,background);
            dc.DrawGeometry(contextFill,new(soft,1.3),background);
            Caption($"Roof {id}",Screen(new(corners.Average(p=>p.X),corners.Average(p=>p.Y))),soft);
        }
        if(Corners.Count>0)
        {
            var outline=new StreamGeometry();
            using(var path=outline.Open())
            {
                path.BeginFigure(Screen(Corners[0]),Closed,Closed);
                path.PolyLineTo(Corners.Skip(1).Select(Screen).ToArray(),true,false);
            }
            if(backing!=null)dc.DrawGeometry(null,backing,outline);
            dc.DrawGeometry(Closed?Tint(39):null,new(ink,2),outline);
            if(Ridge>0 && Corners.Count>=3)
            {
                var minX=Corners.Min(p=>p.X);var minY=Corners.Min(p=>p.Y);
                var maxX=Corners.Max(p=>p.X);var maxY=Corners.Max(p=>p.Y);
                float px=minX+(maxX-minX)*RidgeFraction,py=minY+(maxY-minY)*RidgeFraction;
                var area=new StreamGeometry();
                using(var region=area.Open())
                {
                    region.BeginFigure(Screen(Corners[0]),true,true);
                    region.PolyLineTo(Corners.Skip(1).Select(Screen).ToArray(),true,false);
                }
                dc.PushClip(area);
                var a=Screen(Ridge==1?new(minX,py):new(px,minY));
                var b=Screen(Ridge==1?new(maxX,py):new(px,maxY));
                if(backing!=null)dc.DrawLine(backing,a,b);
                dc.DrawLine(new Pen(ink,2){DashStyle=DashStyles.Dash},a,b);
                dc.Pop();
            }
            void Dimension(WPoint a,WPoint b)
            {
                var d=b-a;
                if(d.Length<54)return;
                var middle=a+d*.5;
                var offset=new System.Windows.Vector(-d.Y,d.X)/d.Length*14;
                Caption($"{d.Length/scale:0.###} m",middle+offset,ink);
            }
            for(int i=0;i<(Closed?Corners.Count:Corners.Count-1);i++)
                Dimension(Screen(Corners[i]),Screen(Corners[(i+1)%Corners.Count]));
            if(!Closed && !CalibratingTrace && cursor is WPoint mouse && drag<0 && !pan)
            {
                var from=Screen(Corners[^1]);
                var toward=VertexAt(mouse)==0?Screen(Corners[0]):Screen(Position(mouse));
                if(backing!=null)dc.DrawLine(backing,from,toward);
                dc.DrawLine(new(soft,1.5){DashStyle=DashStyles.Dash},from,toward);
                Dimension(from,toward);
            }
            for(int i=0;i<Corners.Count;i++)
            {
                var p=Screen(Corners[i]);
                if(backing!=null)dc.DrawEllipse(null,backing,p,5,5);
                dc.DrawEllipse(i==Selected?ink:sheet,new(ink,1.5),p,5,5);
                if(i==0 && !Closed)dc.DrawEllipse(null,new(ink,1),p,9,9);
            }
        }
        Caption($"Grid   {grid:0.###} m",new(50,h-17),soft);
        DrawTraceGuide(dc);
    }
}

partial class Studio
{
    RoofPlan? tracing;
    List<Roof>? DrawRoofPlan(Roof? original,int nextId,IReadOnlyList<Roof> context,Window? owner=null)
    {
        var seed=original??Roof.Create(nextId,RoofStyle.Flat);
        var dialog=new Window{Title="Draw roof",Owner=owner??this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(944,SystemParameters.WorkArea.Width*.94),Height=Math.Min(680,SystemParameters.WorkArea.Height*.94),
            MinWidth=640,MinHeight=440,Background=White,Foreground=Ink,FontFamily=FontFamily,ShowInTaskbar=false};
        var view=new DockPanel{Margin=new(12)};
        dialog.Content=view;
        var plan=new RoofPlan{Name="OutlinePlan"};
        if(original==null)plan.ShowContext(context);
        bool canSplit=original==null || !project.Units.Any(u=>u.RoofId==seed.Id)
            && !project.Cables.Any(c=>c.Via.Any(v=>v.RoofId==seed.Id));
        var shape=Choice(["Single plane","Ridge across","Ridge down"],0);
        shape.IsEnabled=canSplit;
        if(!canSplit)shape.ToolTip="Remove the panels, mounts and guides before splitting a roof.";
        var offset=new Slider{Minimum=5,Maximum=95,Value=50,TickFrequency=1,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,Margin=new(0,2,0,4),Name="RidgeOffset"};
        var ridgeLabel=Text("",12);
        var note=Text("",12,false,Muted);
        note.TextWrapping=TextWrapping.Wrap;
        var message=Text("",12);
        var x=Input("");var y=Input("");
        var pitch=Input(seed.Pitch.ToString("0.###"));
        var height=Input(seed.Height.ToString("0.###"));
        var material=Choice(Materials,(int)seed.Finish);
        var snap=Choice(["Free","0.1 m","0.25 m","0.5 m","1 m"],2,i=>plan.Snap=new[]{0,.1,.25,.5,1}[i]);
        snap.Width=87;
        void Shape(params PlanPoint[] corners)
        {
            if(original==null && context.Count>0 && corners.Length>0 && !plan.HasTrace)
            {
                float right=plan.ContextRoofs.SelectMany(c=>c.Points).Max(p=>p.X);
                var offset=right+1-corners.Min(p=>p.X);
                corners=corners.Select(p=>new PlanPoint(p.X+offset,p.Y)).ToArray();
            }
            plan.SetShape(corners);
        }
        var top=new WrapPanel();
        foreach(var action in new UIElement[]{Btn("Clear",()=>Shape()),
            Btn("Rectangle",()=>Shape(new(-5,-4),new(5,-4),new(5,4),new(-5,4))),
            Btn("L shape",()=>Shape(new(-6,-4),new(6,-4),new(6,0),new(1,0),new(1,4),new(-6,4))),
            Btn("U shape",()=>Shape(new(-6,-4),new(6,-4),new(6,4),new(2,4),new(2,0),new(-2,0),new(-2,4),new(-6,4))),
            Btn("Undo",()=>plan.History(false)),Btn("Redo",()=>plan.History(true)),Btn("Fit",plan.Fit),Text("    Snap   "),snap})top.Children.Add(action);
        var trace=Btn("Underlay…",()=>{});
        trace.Click+=(_,_)=>{var menu=plan.TraceMenu();menu.PlacementTarget=trace;menu.IsOpen=true;};
        top.Children.Add(trace);
        DockIn(view,top,Dock.Top);
        var instructions=Text("Click corners, then click the first to close. Drag a corner or a closed edge to reshape. Shift aligns. Ctrl moves freely.",12,false,Muted);
        instructions.Margin=new(4,6,0,10);instructions.TextWrapping=TextWrapping.Wrap;
        DockIn(view,instructions,Dock.Top);
        var bottom=new DockPanel{Margin=new(0,9,0,0)};
        List<Roof>? result=null;
        var accept=Btn(original==null?"Add roof":"Apply outline",()=>{
            try
            {
                if(plan.Issue is string error){message.Text=error;return;}
                var finish=(Finish)material.SelectedIndex;
                var m=Roof.FromOutline(seed.Id,plan.Corners,Read(pitch,0,80),Read(height,0,150),
                    finish,finish==seed.Finish?seed.Thickness:LayerSize[(int)finish]/1000,seed.Heading,seed.X,seed.Z);
                if(seed.PreferredMount is Rack rack && MountFit.Issue(m,rack)==null)m=m with {PreferredMount=rack};
                if(original==null)
                {
                    var x0=(plan.Corners.Min(c=>c.X)+plan.Corners.Max(c=>c.X))*.5f;
                    var z0=(plan.Corners.Min(c=>c.Y)+plan.Corners.Max(c=>c.Y))*.5f;
                    m=m with {X=x0,Z=z0};
                }
                result=plan.Ridge==0?[m]:RoofRidge.Split(m,original==null?nextId+1:nextId,plan.Ridge==2,plan.RidgeFraction,m.Pitch);
                if(original==null)
                {
                    tracing=null;
                    if(plan.HasTrace){tracing=new();tracing.CopyTraceFrom(plan);}
                }
                dialog.DialogResult=true;
            }
            catch(Exception ex){message.Text=ex.Message;}
        },true);
        var cancel=Btn("Cancel",()=>dialog.Close());cancel.IsCancel=true;
        DockIn(bottom,accept,Dock.Right);DockIn(bottom,cancel,Dock.Right);
        message.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(message);
        DockIn(view,bottom,Dock.Bottom);
        var sidePanel=new StackPanel{Width=171,Margin=new(11,0,1,0)};
        DockIn(view,new ScrollViewer{Content=sidePanel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Width=204},Dock.Right);
        void SectionTitle(string value)
        {
            var label=Text(value,12.5,true);
            label.Margin=new(1,8,0,3);sidePanel.Children.Add(label);
        }
        void Field(string label,TextBox entry)
        {
            entry.Tag=label;entry.Width=80;
            var line=new DockPanel();
            DockIn(line,entry,Dock.Right);line.Children.Add(Text(label,12));
            sidePanel.Children.Add(line);
        }
        CoverControls(material,x=>sidePanel.Children.Add(x),()=>RoofStyle.Outline,()=>Read(pitch,0,80),original);
        sidePanel.Children.Add(shape);sidePanel.Children.Add(ridgeLabel);sidePanel.Children.Add(offset);
        void Ridge()
        {
            plan.Ridge=shape.SelectedIndex;
            plan.RidgeFraction=(float)offset.Value/100;
            offset.Visibility=ridgeLabel.Visibility=plan.Ridge==0?Visibility.Collapsed:Visibility.Visible;
            ridgeLabel.Text=$"Ridge   {offset.Value:0}% from {(plan.Ridge==2?"left":"top")}";
            if(plan.Ridge!=0 && pitch.Text=="0")pitch.Text="22";
            plan.InvalidateVisual();
        }
        shape.SelectionChanged+=(_,_)=>Ridge();
        offset.ValueChanged+=(_,_)=>Ridge();
        Ridge();
        Field("Pitch (°)",pitch);Field("Height (m)",height);
        var corner=Text("Corner",12.5,true);
        corner.Margin=new(1,14,0,4);sidePanel.Children.Add(corner);
        Field("Right (m)",x);Field("Down (m)",y);
        var move=Btn("Move corner",()=>{
            try{plan.SetCorner(new(Read(x,-1000,1000),Read(y,-1000,1000)));}
            catch(InvalidOperationException ex){message.Text=ex.Message;}
        });
        var remove=Btn("Delete corner",plan.Remove);
        sidePanel.Children.Add(move);sidePanel.Children.Add(remove);
        var close=Btn("Close outline",plan.CloseLoop);sidePanel.Children.Add(close);
        SectionTitle("Plan dimensions");sidePanel.Children.Add(note);
        var help=Text(!canSplit?"Remove equipment and guides to add a ridge.":original!=null?
            "Edits keep the same roof center.":"Wheel zooms. Middle-drag pans. A ridge creates independent faces with equal eave heights.",12,false,Muted);
        help.TextWrapping=TextWrapping.Wrap;help.Margin=new(0,14,0,0);sidePanel.Children.Add(help);
        view.Children.Add(new Border{Child=plan,BorderBrush=Rule,BorderThickness=new(1)});
        plan.Changed+=()=>{
            var points=plan.Corners;
            int i=plan.Selected;
            corner.Text=i<0?"Corner":$"Corner {i+1} of {points.Count}";
            x.Text=i<0?"":points[i].X.ToString("0.###");
            y.Text=i<0?"":points[i].Y.ToString("0.###");
            x.IsEnabled=y.IsEnabled=move.IsEnabled=remove.IsEnabled=i>=0;
            close.IsEnabled=!plan.Closed && points.Count>=3;
            note.Text=points.Count<2?"—":$"{points.Max(p=>p.X)-points.Min(p=>p.X):0.###} × {points.Max(p=>p.Y)-points.Min(p=>p.Y):0.###} m\n{plan.Area:0.##} m² footprint";
            message.Text=plan.Issue??(plan.Closed?"Drag a corner to edit its position.":"Adding the roof will close the last edge.");
            accept.IsEnabled=plan.Issue==null;
        };
        dialog.Loaded+=(_,_)=>{
            plan.SetShape(original?.PlanOutline()??[],false);
            if(original==null && tracing!=null)plan.CopyTraceFrom(tracing);
            plan.Focus();
        };
        dialog.PreviewKeyDown+=(_,e)=>{
            if(plan.CalibratingTrace || Keyboard.FocusedElement is TextBox)return;
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key is Key.Z or Key.Y)
                plan.History(e.Key==Key.Y);
            else if(RemovalKey(e.Key) && Keyboard.FocusedElement is not ComboBox && e.OriginalSource is not (TextBox or ComboBox))
            {
                if(!e.IsRepeat && !plan.IsMouseCaptured)plan.Remove();
            }
            else if(e.Key==Key.Enter && !plan.Closed)plan.CloseLoop();
            else return;
            e.Handled=true;
        };
        return dialog.ShowDialog()==true?result:null;
    }
}
