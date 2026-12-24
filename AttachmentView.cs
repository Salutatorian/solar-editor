using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;

namespace SolarEditor;

partial class Studio
{
    bool showAssembly=true;

    void AttachmentView(Grid host,CheckBox context,Button example,TextBlock description,
                        ComboBox family,Func<Rack> readRack,IEnumerable<TextBox> fields,params ComboBox[] options)
    {
        var picture=new Image{Name="AttachmentImage",Stretch=Stretch.Fill,IsHitTestVisible=false};
        host.Children.Add(picture);
        host.Cursor=Cursors.Hand;
        host.ToolTip="Drag to rotate   ·   Double-click to fit";
        Scene? mesh=null;
        Rack? rendered=null;
        bool assembly=false,update=false,rebuild=false;
        var view=new View(35,22,2,0,0,0);
        Point start=default;

        void Fit(bool preserveAngle=false)
        {
            if(mesh==null)return;
            float az=rendered?.Type switch {Support.CrossRail or Support.FlashFoot=>31,Support.BalconyHook=>58,_=>37};
            var first=preserveAngle?view with {Distance=1}:new View(az,23,1,0,0,0);
            var back=first.Eye;
            var right=Vector3.Normalize(Vector3.Cross(Up,back));
            var vertical=Vector3.Cross(back,right);
            float tan=MathF.Tan(17*Rad);
            float aspect=(float)(host.ActualWidth/Math.Max(1,host.ActualHeight));
            float radius=.25f;
            foreach(var v in mesh.Vertices)
            {
                float half=Math.Max(Math.Abs(Vector3.Dot(v.Point,right))/Math.Max(.1f,aspect),Math.Abs(Vector3.Dot(v.Point,vertical)));
                radius=Math.Max(radius,Vector3.Dot(v.Point,back)+half*1.13f/tan);
            }
            view=first with {Distance=radius};
        }

        void LoadPart()
        {
            if(family.SelectedIndex<0)return;
            var basis=ChosenMount(family);
            Rack value;
            try { value=readRack(); }
            catch(InvalidOperationException){value=rendered?.Type==basis.Type?rendered:basis;}
            if(rendered==value && assembly==showAssembly)return;
            bool reset=rendered?.Type!=value.Type || assembly!=showAssembly;
            rendered=value;assembly=showAssembly;
            var entry=PartReference(value.Type);
            description.Text=entry.Use;
            example.Content="Source ↗";
            example.ToolTip=entry.Example+"\n"+entry.Url;
            var next=new Scene();
            next.AttachmentGeometry(value,assembly);
            var lower=new Vector3(float.MaxValue);
            var upper=new Vector3(float.MinValue);
            foreach(var v in next.Vertices)
            {
                lower=Vector3.Min(lower,v.Point);
                upper=Vector3.Max(upper,v.Point);
            }
            var center=(lower+upper)*.5f;
            float scale=1/Math.Max(.0001f,(upper-lower).Length());
            for(int i=0;i<next.Vertices.Count;i++)
            {
                var v=next.Vertices[i];
                next.Vertices[i]=v with {Point=(v.Point-center)*scale};
            }
            mesh=next;
            Fit(!reset);
        }
        void Queue(bool refresh=false)
        {
            rebuild|=refresh;
            if(update)return;
            update=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{
                update=false;
                if(!host.IsLoaded || !host.IsVisible || host.ActualWidth<2 || host.ActualHeight<2)return;
                if(rebuild){rebuild=false;LoadPart();}
                if(mesh==null)return;
                var dpi=VisualTreeHelper.GetDpi(host);
                int w=(int)Math.Round(host.ActualWidth*dpi.DpiScaleX);
                int h=(int)Math.Round(host.ActualHeight*dpi.DpiScaleY);
                picture.Source=renderer.DrawAttachment(mesh,view,w,h);
            });
        }
        example.Click+=(_,_)=>Attempt(()=>{
            var item=PartReference(ChosenMount(family).Type);
            Process.Start(new ProcessStartInfo(item.Url){UseShellExecute=true});
        });
        family.SelectionChanged+=(_,_)=>Queue(true);
        foreach(var field in fields)field.TextChanged+=(_,_)=>Queue(true);
        foreach(var option in options)option.SelectionChanged+=(_,_)=>Queue(true);
        context.Checked+=(_,_)=>{showAssembly=true;Queue(true);};
        context.Unchecked+=(_,_)=>{showAssembly=false;Queue(true);};
        void PaletteChanged()=>Queue();
        host.Loaded+=(_,_)=>{UiTheme.Changed+=PaletteChanged;Queue(true);};
        host.Unloaded+=(_,_)=>UiTheme.Changed-=PaletteChanged;
        host.IsVisibleChanged+=(_,_)=>Queue(true);
        host.SizeChanged+=(_,_)=>{Fit(true);Queue();};
        host.MouseDown+=(_,e)=>{
            if(e.ChangedButton is not (MouseButton.Left or MouseButton.Right))return;
            e.Handled=true;
            if(e.ClickCount==2){Fit();Queue();return;}
            start=e.GetPosition(host);host.CaptureMouse();
        };
        host.MouseMove+=(_,e)=>{
            if(!host.IsMouseCaptured)return;
            var point=e.GetPosition(host);
            var delta=new Vector2((float)(point.X-start.X),(float)(point.Y-start.Y));
            view=Cad.Orbit(view,delta,1.8f*prefs.RotateSensitivity);
            start=point;Queue();
        };
        host.MouseUp+=(_,e)=>{if(host.IsMouseCaptured){host.ReleaseMouseCapture();e.Handled=true;}};
        host.Unloaded+=(_,_)=>{if(host.IsMouseCaptured)host.ReleaseMouseCapture();};
    }
}
