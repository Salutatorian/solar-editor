using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace SolarEditor;

partial class Studio
{
    enum Gesture { None, Click, Orbit, Pan, Zoom, MovePart, Wire }
    Gesture gesture;
    MouseButton heldButton;
    Point lastPoint;
    Vector3 zoomAnchor;
    ModifierKeys clickKeys;
    Face[]? zoomPlanes;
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
            var next=e.ChangedButton==MouseButton.Middle ? Gesture.Zoom :
                Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?Gesture.Pan:Gesture.Orbit;
            BeginGesture(next,e.ChangedButton,e.GetPosition(viewport));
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
            if(flightReady){flightReady=false;Status();}
            surface.Focus();
            ZoomAt(ZoomTarget(e.GetPosition(viewport)),e.Delta/120f);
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
            // Cables own the drag only if the press hits a real plug or cable.
            if(tool==Tool.Wiring && BeginWire(point))return;
            BeginGesture(Gesture.Click,MouseButton.Left,point);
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
        if(next==Gesture.Click){clickKeys=Keyboard.Modifiers;return;}
        if(next==Gesture.Zoom)zoomAnchor=ZoomTarget(point);
        surface.Cursor=next==Gesture.Orbit?Cursors.Hand:next==Gesture.Zoom?Cursors.SizeNS:Cursors.SizeAll;
        HidePreview();
        HideClampHover();
        Status();
    }
    internal static bool StartsDrag(Point start,Point end)=>(end-start).LengthSquared>=16;
    void DragTo(Point point)
    {
        if(gesture==Gesture.Click)
        {
            if(!StartsDrag(lastPoint,point))return;
            // Keep the original grab point. Empty surface drags never change selection
            // or commit a pending rack, module or clamp.
            if(!placing && clampTool==ClampTool.None && tool is Tool.Panels or Tool.Mounts && Selected!=null)
                Press(lastPoint,dragOnly:true);
            gesture=moving!=null?Gesture.MovePart:Gesture.Pan;
            surface.Cursor=Cursors.SizeAll;
            HidePreview();
            HideClampHover();
        }
        if(wireRightClick is Point start)
        {
            if(!StartsDrag(start,point))return;
            wireRightClick=null;
        }
        var delta=new Vector2((float)(point.X-lastPoint.X),(float)(point.Y-lastPoint.Y));
        if(delta==Vector2.Zero)return;
        lastPoint=point;
        switch(gesture)
        {
            case Gesture.Orbit: project.Camera=Cad.Orbit(project.Camera,delta,prefs.RotateSensitivity);break;
            case Gesture.Pan: project.Camera=Cad.Pan(project.Camera,delta,(float)viewport.ActualHeight,prefs.PanSensitivity);break;
            case Gesture.Zoom: if(delta.Y!=0)ZoomAt(zoomAnchor,-delta.Y/50);return;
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
        bool click=gesture==Gesture.Click;
        var disconnect=wireRightClick;wireRightClick=null;
        gesture=Gesture.None;
        if(surface.IsMouseCaptured)surface.ReleaseMouseCapture();
        surface.Cursor=placing || clampTool!=ClampTool.None?Cursors.Cross:Cursors.Arrow;
        if(move){if(commit)Release();else CancelDrag();}
        if(wire)EndWire(commit);
        if(commit && disconnect is Point hit)DisconnectAt(hit);
        if(click && commit)
        {
            if(tool==Tool.Wiring)Notice("Drag a plug, connector or cable. Right-click to disconnect.");
            else Press(lastPoint,clickModifiers:clickKeys);
        }
        QueueDraw();
    }
    Face[] ZoomPlanes()
    {
        var planes=project.Roofs.SelectMany(r=>r.Faces()).ToList();
        var byFace=planes.ToDictionary(f=>(f.Roof.Id,f.Index));
        foreach(var unit in project.Units)
            planes.Add(unit.Front(byFace[(unit.RoofId,unit.Side)]));
        return planes.ToArray();
    }
    float HitDistance(Vector3 ray)
    {
        var eye=project.Camera.Eye;
        float best=float.PositiveInfinity;
        foreach(var face in zoomPlanes??=ZoomPlanes())best=Math.Min(best,face.Hit(eye,ray));
        return best;
    }
    Vector3 ZoomTarget(Point point)
    {
        var view=project.Camera;
        var ray=Ray(point);
        float depth=HitDistance(ray);
        if(!float.IsFinite(depth))
            depth=view.Distance/Math.Max(.001f,Vector3.Dot(ray,(view.Target-view.Eye).Normalized()));
        return view.Eye+ray*depth;
    }
    void ZoomAt(Vector3 anchor,float steps)
    {
        var view=project.Camera;
        var zoom=Cad.Zoom(view,steps,prefs.ZoomSensitivity);
        var p=Vector3.Lerp(view.Target,anchor,1-zoom.Distance/view.Distance);
        project.Camera=zoom with {X=p.X,Y=p.Y,Z=p.Z};
        if(gesture!=Gesture.Zoom){settle.Stop();settle.Start();}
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
