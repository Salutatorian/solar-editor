#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Runtime.InteropServices;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
#if !WINDOWS
    internal async Task VerifyBoard()
    {
        if(Accepted)throw new Exception("Browsing equipment applied a new board.");
        session.Practice();Inspect();
        await Task.Delay(140);
        Motion(session.Projected(Board.Part(3).Center),false);
        if(!marks.Children.Contains(badge) || !badge.Text!.Contains("Battery breaker"))
            throw new Exception("Missing breaker hover hint.");
        LeaveBoard();
        if(marks.Children.Contains(badge))throw new Exception("Stale breaker hover hint.");
        var a=session.Projected(Board.Pin(new(5,"PV+")));var b=session.Projected(Board.Pin(new(4,"PV1+")));
        Down(a,0);Motion(b,false);Up(b,false);
        await Task.Delay(140);
        if(!Accepted || Board.Wires.Length!=1 || pixels==null || buffer==null ||
           !buffer.Where((value,i)=>i%4==2 && value>buffer[i-2]+40).Any())
            throw new Exception("Failed to render the practice board and connect a pair.");
        History(false);
        if(Board.Wires.Length!=0)throw new Exception("Equipment undo failed.");
        Console.WriteLine("Equipment window, lead drag, colour rendering and undo verified.");
        var appliances=Project.Read(File.ReadAllText(System.IO.Path.Combine(PortableApp.Samples,"Appliance practice.solar")));
        if(!session.Commit(appliances.Equipment!))throw new Exception(session.Message);
        PauseTime();
        await VerifyPowerTrace();
        foreach(string kind in new[]{SplitAir.Id,WindowAir.Id})
        {
            var d=Board.Parts.Single(p=>p.Model==kind);
            session.Select(d.Id);session.Fit(true);Inspect();
            async Task Remote(string label)
            {
                await Task.Delay(120);
                var key=pane.GetVisualDescendants().OfType<Button>().Single(b=>Equals(b.Content,label));
                if(!key.IsEnabled)throw new Exception("Remote disabled: "+label);
                key.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            }
            await Remote("−  Cooler");
            if(session.Selected?.Climate?.TargetF!=71 || session.Meter!.DeviceW[d.Id]<=0)
                throw new Exception("AC setpoint or input not updated.");
            await Remote("Fan only");
            if(session.Selected?.Climate?.Mode!=AirMode.Fan || session.Meter!.DeviceW[d.Id] is <=0 or >55)
                throw new Exception("Fan-only input not updated.");
            if(kind==SplitAir.Id)await Remote("Heat");
            await Remote("Turn off");
            if(session.Meter!.DeviceW[d.Id]!=0)throw new Exception("Turned-off unit still drawing power.");
        }
        Console.WriteLine("AC remotes verified.");
    }
#endif
    void SetupEvents()
    {
#if WINDOWS
        static Vector2 V(Point p)=>new((float)p.X,(float)p.Y);
        bool Shift()=>Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        stage.MouseDown+=(_,e)=>{
            if(session.Active){if(e.ChangedButton==MouseButton.Right)CancelDrag();return;}
            stage.Focus();
            var pt=V(e.GetPosition(stage));
            if(e.ClickCount==2 && e.ChangedButton==MouseButton.Left && ToggleAt(pt)){e.Handled=true;return;}
            if(!stage.CaptureMouse())return;
            Down(pt,e.ChangedButton==MouseButton.Middle?1:e.ChangedButton==MouseButton.Right?2:0);
            e.Handled=true;
        };
        stage.MouseMove+=(_,e)=>Motion(V(e.GetPosition(stage)),Shift());
        stage.MouseUp+=(_,e)=>{
            if(!session.Active)return;
            Up(V(e.GetPosition(stage)),Shift());
            stage.ReleaseMouseCapture();e.Handled=true;
        };
        stage.MouseLeave+=(_,_)=>LeaveBoard();
        stage.LostMouseCapture+=(_,_)=>{if(session.Active)CancelDrag();};
        stage.MouseWheel+=(_,e)=>{Scroll(V(e.GetPosition(stage)),e.Delta/120f);e.Handled=true;};
        PreviewKeyDown+=(_,e)=>{
            if(Keyboard.FocusedElement is TextBox)return;
            e.Handled=Keys(e.Key,Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        };
#else
        static Vector2 V(Point p)=>new((float)p.X,(float)p.Y);
        stage.PointerPressed+=(_,e)=>{
            var press=e.GetCurrentPoint(stage);
            if(session.Active){if(press.Properties.IsRightButtonPressed)CancelDrag();return;}
            var pt=V(press.Position);
            stage.Focus();
            if(e.ClickCount==2 && press.Properties.IsLeftButtonPressed && ToggleAt(pt)){e.Handled=true;return;}
            if(session.Active){held=e.Pointer;held.Capture(stage);}
            Down(pt,press.Properties.IsMiddleButtonPressed?1:press.Properties.IsRightButtonPressed?2:0);
            e.Handled=true;
        };
        stage.PointerMoved+=(_,e)=>Motion(V(e.GetPosition(stage)),e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        stage.PointerReleased+=(_,e)=>{
            if(!session.Active)return;
            Up(V(e.GetPosition(stage)),e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            held?.Capture(null);held=null;e.Handled=true;
        };
        stage.PointerExited+=(_,_)=>LeaveBoard();
        stage.PointerCaptureLost+=(_,_)=>{if(session.Active)CancelDrag();};
        stage.PointerWheelChanged+=(_,e)=>{Scroll(V(e.GetPosition(stage)),(float)e.Delta.Y);e.Handled=true;};
        KeyDown+=(_,e)=>{
            if(e.Source is TextBox || FocusManager?.GetFocusedElement() is TextBox)return;
            e.Handled=Keys(e.Key,(e.KeyModifiers&(KeyModifiers.Meta|KeyModifiers.Control))!=0);
        };
#endif
        Deactivated+=(_,_)=>{LeaveBoard();if(session.Active)CancelDrag();};
    }
    bool Keys(Key key,bool ctrl)
    {
        if(key==Key.Escape){if(session.Active)CancelDrag();else if(pinnedTrace!=0)EndTrace();else{session.Select(0);Inspect();}return true;}
        if(session.Active)return false;
        if(ctrl && key is Key.Z or Key.Y){History(key==Key.Y);return true;}
        if(key is Key.Delete or Key.Back){session.Delete();Inspect();return true;}
        if(key==Key.F){session.Fit(true);Queue();return true;}
        return false;
    }
    bool ToggleAt(Vector2 point)
    {
        if(session.Selected is not BoardPart part || session.Pick(point)!=null)return false;
        if(session.CaseAt(point)!=part.Id)return false;
        if(part.Spec.Kind==DeviceKind.BatteryRack || part.Spec.Style is "dhm1b" or "wall-outlet" || session.SwitchAt(point)!=null)return false;
        ToggleCover(part);return true;
    }
    void Down(Vector2 pt,int button)
    {
        pointer=pt;dragging=false;session.Down(pt,button);HideBadge();
        if(!session.Active){Inspect();
#if WINDOWS
            if(stage.IsMouseCaptured)stage.ReleaseMouseCapture();
#endif
        }
    }
    void Motion(Vector2 pt,bool snap)
    {
        pointer=pt;
        if(!session.Active){ShowBadge();return;}
        dragging=true;
        int previous=session.Lifting;
        session.Move(pt,snap);
        if(session.Lifting!=0 && previous!=session.Lifting && session.Visible.Part(session.Lifting).Open)AnimateLid(session.Lifting,true);
        else if(previous!=session.Lifting){lidTimer.Stop();hinged=0;cached=null;}
        if(session.Changing && !session.Routing)cached=null;
        Say();Queue();
    }
    void Scroll(Vector2 pt,float steps)
    {
        pointer=pt;session.Zoom(pt,steps);
        if(session.Changing && !session.Routing)cached=null;
        Say();Queue();
    }
    void Up(Vector2 pt,bool snap)
    {
        var before=Board;int part=session.Selection,wire=session.Wire,slot=session.HouseSlot;
        session.Up(pt,snap);
        if(hinged!=0 && lifting && !Board.Parts.Any(p=>p.Id==hinged && p.Open)){lidTimer.Stop();hinged=0;}
        if(session.Switched && session.Selected is BoardPart {Spec.Style:"pv-box" or HousePanel.Id} d && d.Open!=before.Part(d.Id).Open)AnimateLid(d.Id,d.Open);
        if(session.Switched && powerPage){keepScroll=true;Refresh();}
        else if(before!=Board || session.Selection!=part || wire!=session.Wire || slot!=session.HouseSlot || !dragging && session.Selected!=null)Inspect();
        else{cached=null;Say();Queue();}
        dragging=false;
    }
    void CancelDrag()
    {
        if(session.Lifting!=0){hinged=0;lidTimer.Stop();}
        session.Cancel();dragging=false;cached=null;Queue();status.Text=Tip;
#if WINDOWS
        if(stage.IsMouseCaptured)stage.ReleaseMouseCapture();
#else
        held?.Capture(null);held=null;
#endif
    }
    void Queue()
    {
        if(closed || queued)return;
        queued=true;
#if WINDOWS
        Dispatcher.BeginInvoke(DispatcherPriority.Input,Draw);
#else
        Dispatcher.UIThread.Post(Draw,DispatcherPriority.Input);
#endif
    }
    int fixedVertices,fixedIndices;
    PowerBoard? drawnBoard;
    Scene? animated;
    int liveVertices,liveIndices;
    float lastRotation;
    void Draw()
    {
        queued=false;
        if(closed || WorldWidth<2 || WorldHeight<2)return;
        if(cached==null)
        {
            cached=new Scene();
            cached.BoardGeometry(session.Visible,session.Selection,includeWires:false,hinged:hinged,fraction:lidFraction,meter:session.Meter,seated:seated);
            fixedVertices=cached.Vertices.Count;
            fixedIndices=cached.Indices.Count;
            drawnBoard=null;
        }
        if(!ReferenceEquals(session.Visible,drawnBoard))
        {
            drawnBoard=session.Visible;
#if WINDOWS
            animated=new Scene();
            animated.BoardCables(drawnBoard,session.Wire);
#else
            cached.Vertices.RemoveRange(fixedVertices,cached.Vertices.Count-fixedVertices);
            cached.Indices.RemoveRange(fixedIndices,cached.Indices.Count-fixedIndices);
            cached.BoardCables(drawnBoard,session.Wire);
            animated=cached;
#endif
            animated.BoardScreens(drawnBoard,session.Meter,session.DisplayPages);
            liveVertices=animated.Vertices.Count;liveIndices=animated.Indices.Count;
            lastRotation=float.NaN;
        }
        if(animated!=null && lastRotation!=fanAngle)
        {
            animated.Vertices.RemoveRange(liveVertices,animated.Vertices.Count-liveVertices);
            animated.Indices.RemoveRange(liveIndices,animated.Indices.Count-liveIndices);
            foreach(var fan in drawnBoard.Parts.Where(d=>d.Model is "airking-9212" or SplitAir.Id))
            {
                bool rotate=session.Meter is { } m && m.Powered.Contains(fan.Id) &&
                    (fan.Model!=SplitAir.Id || m.State.Room(fan).Running);
                animated.DrawFanBlades(fan,rotate?fanAngle:0);
            }
#if WINDOWS
            renderer.AttachmentCables(animated,float.IsNaN(lastRotation));
#endif
            lastRotation=fanAngle;
        }
#if WINDOWS
        var dpi=VisualTreeHelper.GetDpi(stage);
        int w=(int)(WorldWidth*dpi.DpiScaleX),h=(int)(WorldHeight*dpi.DpiScaleY);
        viewport.Source=renderer.DrawAttachment(cached,session.Camera,w,h,board:true,interactive:session.Active);
#else
        var scale=Math.Min(1,(session.Active?740:1600)/WorldWidth);
        int w=Math.Max(2,(int)(WorldWidth*scale)),h=Math.Max(2,(int)(WorldHeight*scale));
        buffer=renderer.Draw(cached,new Project{Camera=session.Camera},w,h,false,buffer,board:true);
        if(pixels?.PixelSize!=new PixelSize(w,h))
        {
            var previous=pixels;
            viewport.Source=pixels=new WriteableBitmap(new(w,h),new(96,96),PixelFormat.Bgra8888,AlphaFormat.Opaque);
            previous?.Dispose();
        }
        using(var frame=pixels.Lock())
        {
            if(frame.RowBytes==w*4)Marshal.Copy(buffer,0,frame.Address,w*h*4);
            else for(int y=0;y<h;y++)Marshal.Copy(buffer,y*w*4,frame.Address+y*frame.RowBytes,w*4);
        }
        viewport.InvalidateVisual();
#endif
        int count=0;
        void Mark(Vector2 p,bool occupied)
        {
            if(p.X<0 || p.Y<0 || p.X>WorldWidth || p.Y>WorldHeight)return;
            if(count>=sockets.Count)
            {
                var marker=new Ellipse{Width=7,Height=7,Stroke=Brushes.Black,StrokeThickness=1,IsHitTestVisible=false};
                sockets.Add(marker);marks.Children.Insert(0,marker);
            }
            var dot=sockets[count++];
            dot.Fill=occupied?Brushes.Black:Brushes.White;
            dot.Stroke=occupied?Brushes.White:Brushes.Black;
            Canvas.SetLeft(dot,p.X-3.5);Canvas.SetTop(dot,p.Y-3.5);
        }
        foreach(var (port,pt) in session.Pins())
            if(!port.Name.StartsWith("OUTLET ") || session.Routing)Mark(pt,session.Visible.At(port)!=null);
        foreach(var wire in session.Visible.Wires)
            if(wire.To==null)Mark(session.Projected(session.Visible.Path(wire)[^1]),false);
        while(sockets.Count>count){marks.Children.Remove(sockets[^1]);sockets.RemoveAt(sockets.Count-1);}
        PaintTrace();
        ShowBadge();
    }
    void LeaveBoard(){pointer=new(-100,-100);HideBadge();}
    void HideBadge(){if(marks.Children.Contains(badge))marks.Children.Remove(badge);}
    void ShowBadge()
    {
        if(session.HoverLabel(pointer) is not string name){HideBadge();return;}
        if(badge.Text!=name)badge.Text=name;
        if(!marks.Children.Contains(badge))marks.Children.Add(badge);
        badge.Measure(new Size(WorldWidth,WorldHeight));
        double w=badge.DesiredSize.Width,h=badge.DesiredSize.Height;
        double x=pointer.X+10+w<=WorldWidth?pointer.X+10:pointer.X-w-10;
        Canvas.SetLeft(badge,Math.Clamp(x,0,Math.Max(0,WorldWidth-w)));
        Canvas.SetTop(badge,pointer.Y>=h+9?pointer.Y-h-9:pointer.Y+10);
    }
}
