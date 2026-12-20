using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace SolarEditor;

partial class Studio
{
    enum Gesture { None, Orbit, Pan, MovePart, Wire }
    Gesture gesture;
    MouseButton heldButton;
    Point lastPoint;
    Point? wireRightClick;
    bool flightReady;
    readonly DispatcherTimer settle=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(155)};
    bool Interactive=>PreviewingSun || flying || gesture!=Gesture.None || settle.IsEnabled;

    void ApplyNavigationSettings(bool startInFlight)
    {
        LeaveFlight();
        EndGesture(false);
        flightReady=startInFlight;
        Status();
    }
    void SetupCad()
    {
        flightReady=prefs.StartInFlight;
        void ModifierChanged(object sender,KeyEventArgs e)
        {
            if(e.Key is not (Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift) || e.IsRepeat)return;
            var point=flying?Aim:Mouse.GetPosition(viewport);
            if(moving!=null)MoveHeld(point);
            else if(placing && (flying || viewport.IsMouseOver))PreviewAt(point);
        }
        PreviewKeyDown+=ModifierChanged;
        PreviewKeyUp+=ModifierChanged;
        settle.Tick+=(_,_)=>{settle.Stop();QueueDraw();};
        viewport.PreviewMouseDown+=(_,e)=>{
            if(tool==Tool.Wiring && e.ChangedButton==MouseButton.Right &&
                (flying || gesture==Gesture.Wire) && DisconnectAt(flying?Aim:e.GetPosition(viewport)))
            {e.Handled=true;return;}
            if(flying || e.ChangedButton is not (MouseButton.Right or MouseButton.Middle))return;
            e.Handled=true;
            if(gesture!=Gesture.None)return;
            flightReady=false;
            bool pan=e.ChangedButton==MouseButton.Middle || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            BeginGesture(pan?Gesture.Pan:Gesture.Orbit,e.ChangedButton,e.GetPosition(viewport));
        };
        viewport.PreviewMouseUp+=(_,e)=>{
            if(flying || gesture==Gesture.None || heldButton!=e.ChangedButton)return;
            e.Handled=true;
            DragTo(e.GetPosition(viewport));
            EndGesture(true);
        };
        viewport.MouseMove+=(_,e)=>{
            if(flying)return;
            var point=e.GetPosition(viewport);
            if(gesture!=Gesture.None)DragTo(point);
            else if(clampTool!=ClampTool.None && !flightReady)ClampHover(point);
            else if(placing && !flightReady)PreviewAt(point);
        };
        viewport.MouseLeave+=(_,_)=>{if(!flying){HidePreview();HideClampHover();}};
        viewport.PreviewMouseWheel+=(_,e)=>{
            e.Handled=true;
            if(HandlingWire && e.Delta!=0){WireWheel(e.Delta,flying?Aim:e.GetPosition(viewport));return;}
            if(flying || gesture!=Gesture.None || e.Delta==0)return;
            flightReady=false;
            surface.Focus();
            ZoomAt(e.GetPosition(viewport),e.Delta/120f);
            Status();
        };
        surface.MouseLeftButtonDown+=(_,e)=>{
            e.Handled=true;
            if(gesture!=Gesture.None)return;
            if(flying)
            {
                TickFlight();
                if(flying)Press(Aim);
                return;
            }
            if(flightReady){EnterFlight();return;}
            surface.Focus();
            var point=e.GetPosition(viewport);
            Press(point);
            if(moving!=null)BeginGesture(Gesture.MovePart,MouseButton.Left,point);
        };
        surface.MouseLeftButtonUp+=(_,e)=>{
            e.Handled=true;
            if(flying){if(HandlingWire){WireMove(Aim);EndWire(true);}else Release();}
        };
        surface.LostMouseCapture+=(_,_)=>{EndGesture(false);LeaveFlight(false);};
        Deactivated+=(_,_)=>{EndGesture(false);LeaveFlight(false);};
        Closing+=(_,_)=>{settle.Stop();EndGesture(false);LeaveFlight();};
    }
    void BeginGesture(Gesture next,MouseButton button,Point point)
    {
        surface.Focus();
        if(!surface.CaptureMouse()){CancelDrag();if(next==Gesture.Wire)ResetWire();return;}
        gesture=next;
        wireRightClick=next==Gesture.Orbit && tool==Tool.Wiring && button==MouseButton.Right?point:null;
        heldButton=button;
        lastPoint=point;
        surface.Cursor=next==Gesture.Orbit?Cursors.Hand:Cursors.SizeAll;
        HidePreview();
        Status();
    }
    void DragTo(Point point)
    {
        if(wireRightClick is Point start)
        {
            if((point-start).Length<4)return;
            wireRightClick=null;
        }
        var delta=new Vector2((float)(point.X-lastPoint.X),(float)(point.Y-lastPoint.Y));
        if(delta==Vector2.Zero)return;
        lastPoint=point;
        switch(gesture)
        {
            case Gesture.Orbit: project.Camera=Cad.Orbit(project.Camera,delta,prefs.RotateSensitivity);break;
            case Gesture.Pan: project.Camera=Cad.Pan(project.Camera,delta,(float)viewport.ActualHeight,prefs.PanSensitivity);break;
            case Gesture.MovePart: MoveHeld(point);return;
            case Gesture.Wire: WireMove(point);return;
            default:return;
        }
        QueueDraw();
    }
    void EndGesture(bool commit)
    {
        if(gesture==Gesture.None)return;
        bool move=gesture==Gesture.MovePart;
        bool wire=gesture==Gesture.Wire;
        var disconnect=wireRightClick;wireRightClick=null;
        gesture=Gesture.None;
        if(surface.IsMouseCaptured)surface.ReleaseMouseCapture();
        surface.Cursor=placing || clampTool!=ClampTool.None?Cursors.Cross:Cursors.Arrow;
        if(move){if(commit)Release();else CancelDrag();}
        if(wire)EndWire(commit);
        if(commit && disconnect is Point hit)DisconnectAt(hit);
        QueueDraw();
    }
    float HitDistance(Vector3 ray)
    {
        var eye=project.Camera.Eye;
        float best=float.PositiveInfinity;
        foreach(var roof in project.Roofs)
            foreach(var f in roof.Faces())best=Math.Min(best,f.Hit(eye,ray));
        foreach(var unit in project.Units)
            best=Math.Min(best,unit.Front(project.Surface(unit)).Hit(eye,ray));
        return best;
    }
    void ZoomAt(Point point,float steps)
    {
        var view=project.Camera;
        var zoom=Cad.Zoom(view,steps,prefs.ZoomSensitivity);
        var ray=Ray(point);
        float depth=HitDistance(ray);
        if(!float.IsFinite(depth))
            depth=view.Distance/Math.Max(.001f,Vector3.Dot(ray,(view.Target-view.Eye).Normalized()));
        // Move the eye along the cursor ray so the picked point stays under the pointer.
        var anchor=view.Eye+ray*depth;
        var p=Vector3.Lerp(view.Target,anchor,1-zoom.Distance/view.Distance);
        project.Camera=zoom with {X=p.X,Y=p.Y,Z=p.Z};
        settle.Stop();settle.Start();
        QueueDraw();
    }
    void RestoreOrbitPivot()
    {
        var view=project.Camera;
        var forward=(view.Target-view.Eye).Normalized();
        var hit=HitDistance(forward);
        if(!float.IsFinite(hit))return;
        var distance=Math.Clamp(hit,.25f,5000f);
        var p=view.Eye+forward*distance;
        project.Camera=view with {X=p.X,Y=p.Y,Z=p.Z,Distance=distance};
    }
}
