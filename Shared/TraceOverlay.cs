#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
#endif

namespace SolarEditor;

sealed partial class BoardWindow
{
    // Between the image and pin/hover marks. No hit targets over switches or
    // plugs. Re-project on view/geometry changes, not on every fan frame.
    readonly Canvas traceLayer=new(){IsHitTestVisible=false,ClipToBounds=true};
    (PowerTrace Trace,View Camera,BoardPart[] Parts,BoardWire[] Wires,float Width,float Height)? paintedTrace;

    void PaintTrace()
    {
        if(trace==null || session.Routing || pinnedTrace==0 && trace.Target!=session.Selection)
        {
            if(paintedTrace!=null){traceLayer.Children.Clear();paintedTrace=null;}
            return;
        }
        var b=session.Visible;
        var frame=(trace,session.Camera,b.Parts,b.Wires,WorldWidth,WorldHeight);
        if(paintedTrace==frame)return;
        paintedTrace=frame;
        if(!stage.Children.Contains(traceLayer))stage.Children.Insert(1,traceLayer);
        traceLayer.Children.Clear();
        void Cable(IEnumerable<Vector3> path,bool branch=false)
        {
            List<Point> run=[];
            void Draw()
            {
                if(run.Count<2)return;
                foreach(bool outline in new[]{true,false})
                {
                    var line=new Polyline{Points=[..run],Stroke=outline?routeInk:routeColor,
                        StrokeThickness=outline?5:2.5};
#if WINDOWS
                    line.StrokeLineJoin=PenLineJoin.Round;
#else
                    line.StrokeJoin=PenLineJoin.Round;
#endif
                    if(branch)line.StrokeDashArray=outline?[1.6,1]:[3.2,2];
                    traceLayer.Children.Add(line);
                }
            }
            foreach(var point in path)
            {
                var at=session.Projected(point);
                if(at==new Vector2(-5000,-5000)){Draw();run.Clear();continue;}
                run.Add(new(at.X,at.Y));
            }
            Draw();
        }
        foreach(int index in trace.Wires)Cable(b.Path(b.Wires[index]));
        if(trace.WallOutlet!=0)
        {
            var plate=b.Part(trace.WallOutlet);
            if(plate.PanelId!=0)
            {
                var panel=b.Part(plate.PanelId);
                bool tripped=session.Meter?.HouseTrips.Contains(new(panel.Id,plate.CircuitSlot))==true;
                string socket=trace.Hops.First(h=>h.Device==plate.Id).Socket??"OUTLET 1";
                Cable([plate.Pin(socket),HousePanel.Switch(panel,plate.CircuitSlot,tripped)],true);
            }
        }
        var occupied=new List<Rect>();
        if(trace.Stop is TraceStop fault)
        {
            var at=session.Projected(StopPoint(b,fault));
            if(at.X>=-12 && at.Y>=-12 && at.X<=WorldWidth+12 && at.Y<=WorldHeight+12)
            {
                foreach(bool rim in new[]{true,false})
                {
                    var ring=new Ellipse{Width=26,Height=26,Stroke=rim?routeInk:stopColor,StrokeThickness=rim?6:3};
                    Canvas.SetLeft(ring,at.X-13);Canvas.SetTop(ring,at.Y-13);
                    traceLayer.Children.Add(ring);
                }
                occupied.Add(new Rect(at.X-13,at.Y-13,26,26));
            }
        }
        int step=0;
        foreach(var hop in trace.Hops)
        {
            var p=b.Part(hop.Device);
            var badge=TraceNumber(++step,trace.Stop?.Device==p.Id);
            bool stop=trace.Stop?.Device==p.Id;
            if(stop && badge.Child is TextBlock label)label.Text+="  STOP";
            badge.Measure(new Size(WorldWidth,WorldHeight));
            var size=badge.DesiredSize;
            var center=new Vector3(p.X,p.Y,p.Spec.DepthMm*.001f);
            var x=Vector3.UnitX*(p.Spec.WidthMm*.0005f);
            var y=Vector3.UnitY*(p.Spec.HeightMm*.0005f);
            // Try the other corners before allowing labels to stack when a
            // breaker and a plug project to nearly the same screen position.
            foreach(var corner in new[]{center-x+y,center+x+y,center-x-y,center+x-y,center})
            {
                var pos=session.Projected(corner);
                if(pos.X<0 || pos.Y<0 || pos.X>WorldWidth || pos.Y>WorldHeight)continue;
                if(corner!=center)pos+=new Vector2(corner.X<center.X?-5:5,corner.Y<center.Y?5:-5);
                double left=Math.Clamp(pos.X-size.Width/2,0,Math.Max(0,WorldWidth-size.Width));
                double top=Math.Clamp(pos.Y-size.Height/2,0,Math.Max(0,WorldHeight-size.Height));
                var bounds=new Rect(left,top,size.Width,size.Height);
#if WINDOWS
                if(corner!=center && occupied.Any(rect=>rect.IntersectsWith(bounds)))continue;
#else
                if(corner!=center && occupied.Any(rect=>rect.Intersects(bounds)))continue;
#endif
                Canvas.SetLeft(badge,left);Canvas.SetTop(badge,top);
                traceLayer.Children.Add(badge);
                occupied.Add(bounds);
                break;
            }
        }
    }

    static Vector3 StopPoint(PowerBoard board,TraceStop fault)
    {
        if(fault.LooseWire>=0)return board.Path(board.Wires[fault.LooseWire])[^1];
        var d=board.Part(fault.Device);
        if(fault.Switch is int bit)
        {
            if(HousePanel.IsPanel(d))return HousePanel.Switch(d,bit,fault.Cause==TraceFault.Tripped);
            foreach(var key in BoardSession.Controls(d))if(key.Bit==bit)return key.At;
        }
        if(fault.Terminal is Jack pin)return board.Pin(pin);
        return new(d.X,d.Y,d.Spec.DepthMm*.001f);
    }
}
