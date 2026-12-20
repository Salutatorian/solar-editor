using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;

namespace SolarEditor;

partial class Studio
{
    bool previewOpen;
    record PartInfo(string Use,string Example,string Url);
    static PartInfo PartReference(Support type)=>type switch
    {
        Support.CrossRail=>new("The upright slot joins the rail to the foot. The horizontal leg sits on the support.","IronRidge slotted L-foot","https://www.ironridge.com/component/ironridge-slotted-l-foot/"),
        Support.TPost=>new("A raised post carries the extrusion across its upper plate. The base connects to the structure.","Solar Elios T-foot","https://solarelios.com/t-foot-bracket/"),
        Support.FlashFoot=>new("A low foot over a flashing plate at a shingle roof attachment.","IronRidge FlashFoot2","https://www.ironridge.com/component/flashfoot2/"),
        Support.TileHook=>new("The hook reaches out from below the tile to carry the rail above it.","IronRidge tile hook","https://www.ironridge.com/component/all-tile-hook/"),
        Support.SeamClamp=>new("A roof attachment grips a raised metal seam. Panel clamps are separate parts.","S-5-U seam clamp","https://www.s-5.com/products/s-5-u-clamps/"),
        Support.MiniRail=>new("A short extrusion supports a module on a raised metal rib.","K2 MiniRail MK2","https://catalogue.k2-systems.com/mounting-systems/pitched-roof-systems/k2-minirail-mk2-system/"),
        Support.Ballast=>new("The frame carries weight on a protected flat roof surface.","Renusol CS+ ballast system","https://www.renusol.com/en/solar-panel-mounting/flat-roof/cs/"),
        Support.Tripod=>new("A braced triangle holds the module at an angle to the deck.","Renogy tilt frame","https://www.renogy.com/products/rv-tilt-mount-brackets"),
        Support.BalconyHook=>new("A bent hook wraps over the top of the balcony rail.","SIC Solar balcony hook","https://www.sic-solar.com/sus304-balcony-solar-mounting-bracket-hook_p216.html"),
        Support.GroundPost=>new("An upright transfers the rail load to a ground support.","IronRidge ground mount","https://www.ironridge.com/ground-based/"),
        Support.SunGoldFrame=>new("The front column changes height and its foot shifts along the ground. The reference frame has five positions from 20° to 40°.","SUNGOLDPOWER 1×2","https://sungoldpower.com/products/heavy-duty-adjustable-ground-mount-brackets-for-2-400w-590w-solar-panels"),
        Support.HingedTriangle=>new("The panel rail pivots at the front. A rear brace holds it above the base to form a triangle.","Renogy RV tilt bracket","https://www.renogy.com/products/rv-tilt-mount-brackets"),
        Support.SocketLegs=>new("An extending rear leg and a short front support pivot at the feet as the rail tilts.","SIC Solar SIC-FAL2","https://www.sic-solar.com/adjustable-legs-solar-tilt-roof-mount_p264.html"),
        Support.RibBracket=>new("The two sides straddle a trapezoidal rib on a metal sheet.","S-5! ProteaBracket","https://www.s-5.com/products/proteabracket/"),
        Support.CorrugatedSaddle=>new("The curved seat follows the rounded crest of a corrugated sheet.","S-5! CorruBracket","https://www.s-5.com/products/corrubracket-100t/"),
        Support.BondedBase=>new("The pedestal rests on a bonded pad above the roof surface.","Solar Stack guide","https://solarstack.com/wp-content/uploads/2022/08/Installation-Guide.pdf"),
        _=>new("A flashed vertical support lifts the rail above the roof.","ProSolar FastJack","https://www.prosolar.com/fastjack")
    };
    const string K2Guide="https://catalogue.k2-systems.com/media/24/55/50/SolidRail-Solarfastener-assembly-en.pdf";
    static readonly (string Part,string Label,PartInfo Info)[] RailParts=[
        ("Rail","Rail extrusion",new("A hollow aluminum profile supports the module. The top channel retains the sliding nut.","IronRidge rail family","https://www.ironridge.com/component/xr-rails/")),
        ("T-slot","T-slot fastener",new("The nut sits below the channel lips and receives the bolt from above.","K2 slot nut","https://catalogue.k2-systems.com/mk2-slot-nut-with-clip-aluminum/2000034")),
        ("Mid clamp","Spring mid clamp",new("Bridges two frames over a shared rail. Example gap 22 mm. The spring holds the plate open.","K2 OneMid · p. 13",K2Guide+"#page=13")),
        ("End clamp","Spring end clamp",new("The stepped plate grips one frame at an exposed row end.","K2 OneEnd · p. 12",K2Guide+"#page=12"))
    ];

    string? HardwarePreview(Rack current)
    {
        var dialog=new Window{Title="Mounts  ·  3D preview",Owner=this,Width=Math.Min(980,SystemParameters.WorkArea.Width*.95),
            Height=Math.Min(704,SystemParameters.WorkArea.Height*.94),MinWidth=720,MinHeight=490,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=White,FontFamily=FontFamily,FontSize=13,
            Foreground=Ink,UseLayoutRounding=true,ShowInTaskbar=false};
        var page=new DockPanel();
        var list=new ListBox{Width=216,Background=Paper,BorderThickness=new(0,0,1,0),BorderBrush=Rule,Padding=new(4)};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        DockIn(page,list,Dock.Left);
        var main=new DockPanel{Margin=new(13,10,13,12)};
        page.Children.Add(main);
        var title=Text("",15,true);
        var installed=new CheckBox{Content="Show in place",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new(6,0,10,0)};
        var head=new DockPanel{Margin=new(0,0,0,8)};
        var stage=new Grid{Background=Paper,Cursor=Cursors.Hand,Focusable=true,ClipToBounds=true};
        var image=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false};
        stage.Children.Add(image);
        var sample=new Project{Sun=new Sky(Azimuth:142,Elevation:52)};
        Scene? mesh=null;
        bool pendingDraw=false;
        float scale=1;
        Vector3 center=default;
        void Draw()
        {
            if(pendingDraw)return;
            pendingDraw=true;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{
                pendingDraw=false;
                if(!dialog.IsVisible || mesh==null || stage.ActualWidth<1 || stage.ActualHeight<1)return;
                var dpi=VisualTreeHelper.GetDpi(stage);
                int w=Math.Max(2,(int)(stage.ActualWidth*dpi.DpiScaleX)),h=Math.Max(2,(int)(stage.ActualHeight*dpi.DpiScaleY));
                image.Source=renderer.Draw(sample,w,h,prefs.Quality,false,true);
            });
        }
        void ResetCamera()
        {
            sample.Camera=new(37,23,2.24f,0,0,0);Draw();
        }
        DockIn(head,Btn("Fit",ResetCamera),Dock.Right);
        DockIn(head,installed,Dock.Right);head.Children.Add(title);
        DockIn(main,head,Dock.Top);
        var bottom=new StackPanel();
        DockIn(main,bottom,Dock.Bottom);
        main.Children.Add(stage);
        var hint=Text("Drag to rotate    ·    Wheel to zoom    ·    Middle drag to pan",12,false,Muted);
        hint.Margin=new(0,5,0,6);bottom.Children.Add(hint);
        var closeAmount=new Slider{Minimum=0,Maximum=1,Value=.15,Width=230,SmallChange=.04,LargeChange=.15,
            IsMoveToPointEnabled=true,Margin=new(9,0,9,0),VerticalAlignment=VerticalAlignment.Center};
        var movement=Horizontal(Text("Open"),closeAmount,Text("Seated"));
        bottom.Children.Add(movement);
        var note=Text("");note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,5,0,4);bottom.Children.Add(note);
        var reference=Text("",12,false,Muted);reference.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(reference);
        var actions=new DockPanel{Margin=new(0,8,0,0),LastChildFill=false};
        bottom.Children.Add(actions);
        string? result=null;
        PartInfo? info=null;
        var source=Btn("",()=>{if(info!=null)Process.Start(new ProcessStartInfo(info.Url){UseShellExecute=true});});
        var close=Btn("Close",dialog.Close);close.IsCancel=true;
        var use=Btn("Use attachment",()=>{
            result=list.SelectedValue as string;
            dialog.Close();
        },true);
        DockIn(actions,close,Dock.Right);DockIn(actions,use,Dock.Right);DockIn(actions,source,Dock.Left);
        dialog.Content=page;
        list.SelectedValuePath="Tag";
        void Group(string label)
        {
            list.Items.Add(new ListBoxItem{Content=label,Focusable=false,IsHitTestVisible=false,IsEnabled=false,
                FontWeight=FontWeights.SemiBold,Padding=new(6,7,2,4),Foreground=Muted});
        }
        void Item(string name,string key)
        {
            var entry=new ListBoxItem{Content=name,Tag=key,Padding=new(8,3,2,3)};
            var style=new Style(typeof(ListBoxItem));
            var active=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
            active.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
            style.Triggers.Add(active);
            entry.Style=style;
            list.Items.Add(entry);
        }
        Group("Rail and clamps");
        foreach(var item in RailParts)Item(item.Label,item.Part);
        var options=Active is Roof roof?MountFit.Options(roof):[];
        if(options.Any(x=>x.Reason==null))
        {
            Group("Matches this roof");
            foreach(var item in options.Where(x=>x.Reason==null))Item(item.Name,item.Name);
        }
        Group(options.Length>0?"Other attachments · view only":"Roof attachments");
        bool Frame(Support type)=>type is Support.Tripod or Support.GroundPost or Support.Ballast or Support.BalconyHook
            or Support.SunGoldFrame or Support.HingedTriangle or Support.SocketLegs;
        foreach(var item in RackTypes.Where(r=>!Frame(r.Mount.Type) && !options.Any(x=>x.Reason==null && x.Name==r.Name)))Item(item.Name,item.Name);
        Group(options.Length>0?"Other frames · view only":"Frames and supports");
        foreach(var item in RackTypes.Where(r=>Frame(r.Mount.Type) && !options.Any(x=>x.Reason==null && x.Name==r.Name)))Item(item.Name,item.Name);

        void UpdatePart(bool fit)
        {
            if(list.SelectedValue is not string part)return;
            bool clamp=part is "End clamp" or "Mid clamp";
            bool context=installed.IsChecked==true;
            mesh=new Scene();
            var index=Array.FindIndex(RackTypes,r=>r.Name==part);
            if(index>=0)
            {
                var preset=RackTypes[index].Mount;
                var rack=preset.Type==current.Type?current:preset;
                mesh.AttachmentGeometry(rack,context);
                info=PartReference(rack.Type);
                title.Text=part;
            }
            else
            {
                var selection=RailParts.First(t=>t.Part==part);
                title.Text=selection.Label;info=selection.Info;
                mesh.RailGeometry(part,context,(float)closeAmount.Value);
            }
            movement.Visibility=clamp||part=="T-slot"?Visibility.Visible:Visibility.Collapsed;
            use.Visibility=index>=0||clamp?Visibility.Visible:Visibility.Collapsed;
            use.Content=clamp?"Place "+part.ToLowerInvariant():"Use attachment";
            var blocked=options.FirstOrDefault(x=>x.Name==part)?.Reason;
            use.IsEnabled=blocked==null;
            note.Text=blocked==null?info.Use:"Blocked on this surface. "+blocked;
            reference.Text=clamp?
                $"Generic motion only. K2 SolidRail Solarfastener V9 · {(part=="Mid clamp"?"OneMid":"OneEnd")} reference only · 16 N·m. Check the exact system manual.":
                "Generic model. Open the product example to compare the actual hardware.";
            source.Content=info.Example+"  ↗";source.ToolTip=info.Url;
            if(fit)
            {
                var low=new Vector3(float.MaxValue);var high=new Vector3(float.MinValue);
                foreach(var v in mesh.Vertices){low=Vector3.Min(low,v.Point);high=Vector3.Max(high,v.Point);}
                center=(low+high)/2;
                scale=1/Math.Max(.0001f,(high-low).Length());
                ResetCamera();
            }
            for(int i=0;i<mesh.Vertices.Count;i++)
            {
                var vertex=mesh.Vertices[i];
                mesh.Vertices[i]=vertex with {Point=(vertex.Point-center)*scale};
            }
            renderer.Upload(mesh);Draw();
        }

        Point start=default;bool pan=false;
        stage.MouseDown+=(_,e)=>{
            start=e.GetPosition(stage);
            pan=e.ChangedButton==MouseButton.Middle || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            stage.Focus();stage.CaptureMouse();e.Handled=true;
        };
        stage.MouseMove+=(_,e)=>{
            if(!stage.IsMouseCaptured)return;
            var next=e.GetPosition(stage);
            var delta=new Vector2((float)(next.X-start.X),(float)(next.Y-start.Y));start=next;
            sample.Camera=pan?Cad.Pan(sample.Camera,delta,(float)stage.ActualHeight,prefs.PanSensitivity):
                Cad.Orbit(sample.Camera,delta,prefs.RotateSensitivity);
            Draw();
        };
        stage.MouseUp+=(_,_)=>stage.ReleaseMouseCapture();
        stage.MouseWheel+=(_,e)=>{sample.Camera=Cad.Zoom(sample.Camera,e.Delta/120f,prefs.ZoomSensitivity);Draw();e.Handled=true;};
        stage.SizeChanged+=(_,_)=>Draw();
        dialog.ContentRendered+=(_,_)=>Draw();
        list.SelectionChanged+=(_,_)=>UpdatePart(true);
        installed.Click+=(_,_)=>UpdatePart(true);
        closeAmount.ValueChanged+=(_,_)=>UpdatePart(false);
        previewOpen=true;
        try
        {
            list.SelectedValue=RackTypes.First(t=>t.Mount.Type==current.Type).Name;
            dialog.ShowDialog();
        }
        finally {previewOpen=false;Rebuild();}
        return result;
    }
}
