using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SolarEditor;

partial class Scene
{
    public static Scene Couplers(bool joined)
    {
        var mesh=new Scene();
        // A turntable example using the same components as the site.
        // Splay the free ends towards the viewer to expose both contacts.
        foreach(int side in new[]{-1,1})
        {
            var axis=joined?-side*Vector3.UnitX:Vector3.Normalize(new Vector3(-side,0,.6f));
            var end=joined?Vector3.Zero:new Vector3(side*.022f,0,.012f);
            mesh.SolarPlug(end,axis,Vector3.UnitY,side==1,joined);
            var gland=end-axis*.05f;
            mesh.WireTube([gland+axis*.0004f,gland-axis*.012f,gland-axis*.022f-Vector3.UnitY*.0009f,
                gland-axis*.036f-Vector3.UnitY*.004f,gland-axis*.061f-Vector3.UnitY*.018f,
                gland-axis*.10f-Vector3.UnitY*.051f],.0035f,20);
        }
        return mesh;
    }
}

partial class Studio
{
    private void ConnectorView()
    {
        var img=new Image{Name="CouplerPreview",Stretch=Stretch.Fill,IsHitTestVisible=false};
        var host=new Grid{Background=Paper,Height=125,Margin=new(1,1,1,1),ClipToBounds=true,Cursor=Cursors.Hand,
            ToolTip="MC4-style pair   ·   + socket and − pin in this simulation\nDrag to rotate   ·   Wheel to zoom   ·   Double-click to fit"};
        host.Children.Add(img);
        var joined=new CheckBox{Content="Show joined",Margin=new(1,4,1,3)};
        var signs=new CheckBox{Content="Polarity marks",IsChecked=showSigns,Margin=new(1,4,1,3)};
        signs.Click+=(_,_)=>{showSigns=signs.IsChecked==true;QueueDraw();};
        Add(host);
        var legend=Text("+  Socket contact         −  Pin contact",12,false,Muted);
        legend.HorizontalAlignment=HorizontalAlignment.Center;
        legend.Margin=new(0,1,0,1);Add(legend);
        Row(joined,signs);
        Row(Btn("Find plugs",FocusPlugs),Btn("String statistics",()=>Switch(Tool.Stats)));
        bool active=false,pending=false;
        float zoom=1;
        var view=new View(1,27,.15f,0,0,0);
        Scene? looseMesh=null,joinedMesh=null;
        void Queue()
        {
            if(pending)return;
            pending=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{
                pending=false;
                if(!host.IsVisible || host.ActualWidth<5 || host.ActualHeight<5 || tool!=Tool.Wiring)return;
                var dpi=VisualTreeHelper.GetDpi(host);
                var mesh=active?(joinedMesh??=Scene.Couplers(true)):(looseMesh??=Scene.Couplers(false));
                float aspect=(float)(host.ActualWidth/host.ActualHeight);
                var d=Math.Max(.086f,(active?.130f:.160f)/(Math.Max(1,aspect)*.6115f))*zoom;
                img.Source=renderer.DrawAttachment(mesh,view with {Distance=d},(int)(dpi.DpiScaleX*host.ActualWidth),(int)(dpi.DpiScaleY*host.ActualHeight));
            });
        }
        void Update(bool mated)
        {
            if(active==mated)return;
            active=mated;Queue();
        }
        joined.Click+=(_,_)=>Update(joined.IsChecked==true);
        couplingPreview=mate=>Update(mate || (dragged==null && joined.IsChecked==true));
        Point last=default;
        host.Loaded+=(_,_)=>{UiTheme.Changed+=Queue;Queue();};
        host.Unloaded+=(_,_)=>UiTheme.Changed-=Queue;
        host.SizeChanged+=(_,_)=>Queue();
        host.IsVisibleChanged+=(_,_)=>Queue();
        host.MouseDown+=(_,e)=>{
            if(e.ChangedButton is not (MouseButton.Left or MouseButton.Right))return;
            e.Handled=true;
            if(e.ClickCount==2){view=new(1,27,.15f,0,0,0);zoom=1;Queue();return;}
            last=e.GetPosition(host);host.CaptureMouse();
        };
        host.MouseMove+=(_,e)=>{
            if(!host.IsMouseCaptured)return;
            var point=e.GetPosition(host);
            view=Cad.Orbit(view,new((float)(point.X-last.X),(float)(point.Y-last.Y)),2*prefs.RotateSensitivity);
            last=point;Queue();
        };
        host.MouseUp+=(_,e)=>{if(host.IsMouseCaptured){host.ReleaseMouseCapture();e.Handled=true;}};
        host.PreviewMouseWheel+=(_,e)=>{
            zoom=Math.Clamp(zoom*MathF.Pow(1.16f,-e.Delta/120f*prefs.ZoomSensitivity),.32f,2.5f);
            e.Handled=true;Queue();
        };
    }
}
