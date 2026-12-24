using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace SolarEditor;

// Integrate only the interval for which the previous key combination was held.
// The timestamp on a WPF key event is the original Windows message time.
readonly record struct Travel(Vector3 Axes,float Distance);

static class FlightTime
{
    static readonly long start=Stopwatch.GetTimestamp();
    public static double Now=>Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    // Key messages have coarse timestamps. Use high-resolution dispatch times for
    // fresh events, preserving the original age when a busy UI queued an edge.
    public static double Event(int stamp)=>Event(Now,Environment.TickCount,stamp);
    internal static double Event(double now,int ticks,int stamp)
    {
        int age=unchecked(ticks-stamp);
        return age>16?now-age:now;
    }
}

sealed class FlightInput
{
    readonly HashSet<Key> held=[];
    double last;
    public bool Active=>held.Count!=0;
    public IEnumerable<Key> Held=>held;
    public void Clear()=>held.Clear();
    public Travel Advance(double now,bool sprint)
    {
        double elapsed=now-last;
        if(elapsed<=0 || !Active)return default;
        last=now;
        int Down(Key key)=>held.Contains(key)?1:0;
        var axes=new Vector3(Down(Key.D)-Down(Key.A),Down(Key.Space)-Down(Key.C),Down(Key.W)-Down(Key.S));
        float speed=sprint?13:4.5f;
        return new Travel(axes,speed*(float)(elapsed/1000));
    }
    public Travel Change(Key key,bool down,double time,bool sprint)
    {
        if(held.Contains(key)==down)return default;
        if(!Active)last=time;
        var delta=Advance(time,sprint);
        if(down)held.Add(key);
        else held.Remove(key);
        return delta;
    }
}

partial class Studio
{
    [StructLayout(LayoutKind.Sequential)]
    struct CursorPoint {public int X,Y;}
    [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    readonly FlightInput input=new();
    bool flying,flightMoved;
    bool Sprint=>Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && moving==null && !placing;
    static bool IsDirection(Key key)=>key is Key.W or Key.A or Key.S or Key.D or Key.C or Key.Space;
    CursorPoint returnPoint,anchor;
    Point Aim=>new(viewport.ActualWidth/2,viewport.ActualHeight/2);
    readonly Canvas reticle=new(){IsHitTestVisible=false,Width=21,Height=21,HorizontalAlignment=HorizontalAlignment.Center,
        VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
    void SetupFlight()
    {
        foreach(int weight in new[]{3,1})
        {
            var color=weight==3?White:Ink;
            reticle.Children.Add(new Line{X1=2,X2=19,Y1=10.5,Y2=10.5,Stroke=color,StrokeThickness=weight});
            reticle.Children.Add(new Line{Y1=2,Y2=19,X1=10.5,X2=10.5,Stroke=color,StrokeThickness=weight});
        }
        viewport.Children.Add(reticle);
        PreviewKeyUp+=(_,e)=>{
            if(!flying || !IsDirection(e.Key))return;
            MoveCamera(input.Change(e.Key,false,FlightTime.Event(e.Timestamp),Sprint),Vector2.Zero);
            e.Handled=true;
        };
        SetupCad();
        LocationChanged+=(_,_)=>LeaveFlight(false);
        SizeChanged+=(_,_)=>LeaveFlight(false);
    }
    void EnterFlight()
    {
        if(flying||!IsActive||!IsLoaded||viewport.ActualWidth<2)return;
        EndGesture(false);
        var center=viewport.PointToScreen(Aim);
        if(!GetCursorPos(out returnPoint))return;
        anchor=new(){X=(int)Math.Round(center.X),Y=(int)Math.Round(center.Y)};
        surface.Focus();
        if(!surface.CaptureMouse())return;
        flightReady=false;
        flightMoved=false;
        flying=true;
        overlay.IsHitTestVisible=false;
        reticle.Visibility=Visibility.Visible;
        Mouse.OverrideCursor=Cursors.None;
        if(!SetCursorPos(anchor.X,anchor.Y)){LeaveFlight(false);return;}
        input.Clear();
        CompositionTarget.Rendering+=FlightFrame;
        Status();QueueDraw();
    }
    void FlightFrame(object? sender,EventArgs args)=>TickFlight();
    void LeaveFlight(bool restore=true)
    {
        if(!flying)return;
        flying=false;
        CompositionTarget.Rendering-=FlightFrame;
        input.Clear();
        CancelDrag();
        EndWire(false);
        Mouse.OverrideCursor=null;
        overlay.IsHitTestVisible=true;
        reticle.Visibility=Visibility.Collapsed;
        if(surface.IsMouseCaptured)surface.ReleaseMouseCapture();
        if(restore && IsActive)SetCursorPos(returnPoint.X,returnPoint.Y);
        if(flightMoved)RestoreOrbitPivot();
        HidePreview();Status();QueueDraw();
    }
    void TickFlight()
    {
        if(!flying)return;
        if(!IsActive || !surface.IsMouseCaptured || !GetCursorPos(out var pos))
        {LeaveFlight(false);return;}
        var look=new Vector2(pos.X-anchor.X,pos.Y-anchor.Y);
        if(look!=Vector2.Zero && !SetCursorPos(anchor.X,anchor.Y)){LeaveFlight(false);return;}
        // A physical release can precede dispatch of WM_KEYUP while a frame is drawing.
        // Wait for the event's own timestamp instead of moving through that gap.
        Travel delta=default;
        if(input.Active && input.Held.All(k=>GetAsyncKeyState(KeyInterop.VirtualKeyFromKey(k))<0))
            delta=input.Advance(FlightTime.Now,Sprint);
        MoveCamera(delta,look);
    }
    void MoveCamera(Travel delta,Vector2 look)
    {
        if(delta.Axes==Vector3.Zero && look==Vector2.Zero)return;
        flightMoved=true;
        project.Camera=Flight.Step(project.Camera,delta.Axes,look,delta.Distance*prefs.FlySpeed,.12f*prefs.LookSensitivity);
        if(moving!=null)MoveHeld(Aim);
        if(HandlingWire)WireMove(Aim);
        QueueDraw();
    }

}
