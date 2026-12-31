using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System.Runtime.InteropServices;

namespace SolarEditor;

enum Tool {Site,Mounts,Panels,Wiring,Sun,Stats}

internal sealed partial class PortableWindow:Window
{
    readonly StackPanel inspector=new(){Spacing=6,Margin=new Thickness(10)};
    readonly ScrollViewer scroll;
    readonly Image view=new(){Stretch=Stretch.Fill};
    readonly Canvas overlay=new(){IsHitTestVisible=false,ClipToBounds=true};
    readonly Grid viewport=new(){ClipToBounds=true,Background=UiTheme.Canvas,Focusable=true};
    readonly TextBlock status=new(){Margin=new Thickness(9,6),FontSize=13,Foreground=UiTheme.Muted,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly Button theme=new(){Content=UiTheme.ToggleText,FontSize=12,Margin=new Thickness(4,1),Padding=new Thickness(8,3)};
    readonly Dictionary<Tool,Button> buttons=[];
    readonly Stack<string> undo=[],redo=[];
    readonly SoftwareRenderer renderer=new();
    readonly DispatcherTimer settle=new(){Interval=TimeSpan.FromMilliseconds(160)};
    Project project=new();
    int selected,roofId=1,side;
    Tool tool;
    Unit? Selected=>project.Units.FirstOrDefault(u=>u.Id==selected);
    Roof? Active=>project.Roofs.FirstOrDefault(r=>r.Id==roofId);
    Module module=Module.Default;
    Rack rack=new();
    bool landscape,dirty,closing,shadows=true,hidden;
    float extension;
    string mode="select";
    string? file;
    Scene? mesh;
    int revision;
    bool painting;
    WriteableBitmap? bitmap;
    byte[] pixels=[];

    internal PortableWindow(string? open)
    {
        Width=1220;Height=810;MinWidth=800;MinHeight=550;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var frame=new DockPanel{Background=UiTheme.Surface};
        var bar=new WrapPanel{Margin=new Thickness(4)};
        Button ActionButton(string name,Action command)
        {
            var b=new Button{Content=name,Margin=new Thickness(1)};
            b.Click+=(_,_)=>{try{command();}catch(Exception ex){Notice(ex.Message);}};
            bar.Children.Add(b);return b;
        }
        ActionButton("New",async ()=>{if(await CanLeave())Start(NewScene());});
        ActionButton("Open…",Open);
        ActionButton("Save",async ()=>await Save(false));
        ActionButton("Save as…",async ()=>await Save(true));
        var samples=new MenuFlyout();
        if(Directory.Exists(PortableApp.Samples))
            foreach(var name in Directory.GetFiles(PortableApp.Samples,"*.solar").Order())
            {
                var choice=new MenuItem{Header=Path.GetFileNameWithoutExtension(name)};
                choice.Click+=async (_,_)=>{if(await CanLeave())Load(name,true);};
                samples.Items.Add(choice);
            }
        ActionButton("Examples",()=>{}).Flyout=samples;
        ActionButton("Undo",()=>History(false)); ActionButton("Redo",()=>History(true));
        foreach(var tab in Enum.GetValues<Tool>())
        {
            buttons[tab]=ActionButton(tab==Tool.Site?"Roof":tab.ToString(),()=>Switch(tab));
            if(tab==Tool.Wiring)
            {
                ActionButton("Equipment",()=>OpenBoard(false));
                ActionButton("Power simulation",()=>OpenBoard(true));
            }
        }
        ActionButton("Top",()=>{project.Camera=project.Camera with {Elevation=89.95f,Azimuth=0};Queue();});
        ActionButton("Fit all",FitAll);
        ActionButton("Shadows",()=>{shadows=!shadows;Queue();});
        ActionButton("Cutaway",()=>{hidden=!hidden;Refresh();});
        ActionButton("Fly",ToggleFly);
        var top=new Border{Child=bar,BorderBrush=UiTheme.Rule,BorderThickness=new Thickness(0,0,0,1)};
        DockPanel.SetDock(top,Dock.Top);frame.Children.Add(top);
        var bottom=new Border{Child=UpdateBar(),BorderBrush=UiTheme.Rule,BorderThickness=new Thickness(0,1,0,0)};
        DockPanel.SetDock(bottom,Dock.Bottom);frame.Children.Add(bottom);
        scroll=new ScrollViewer{Content=inspector,Width=314,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroll.Background=UiTheme.Paper;
        var sidebar=new Border{Child=scroll,BorderBrush=UiTheme.Rule,BorderThickness=new Thickness(1,0,0,0)};
        DockPanel.SetDock(sidebar,Dock.Right);frame.Children.Add(sidebar);
        viewport.Children.Add(view);viewport.Children.Add(guideLayer);viewport.Children.Add(overlay);frame.Children.Add(viewport);
        Content=frame;
        viewport.SizeChanged+=(_,_)=>Queue(true);
        settle.Tick+=(_,_)=>{settle.Stop();Queue();};
        SetupInput();
        Opened+=(_,_)=>{if(open==null || !Load(open,false))Start(NewScene());};
        Closing+=async (_,e)=>{
            if(!dirty || closing)return;
            e.Cancel=true;
            if(await CanLeave()){closing=true;Close();}
        };
        UiTheme.Changed+=ThemeChanged;
        Closed+=(_,_)=>{UiTheme.Changed-=ThemeChanged;settle.Stop();flyTimer.Stop();bitmap?.Dispose();bitmap=null;};
    }

    void ThemeChanged()
    {
        theme.Content=UiTheme.ToggleText;
        guideLayer.ThemeChanged();
        Queue();
    }

    Control UpdateBar()
    {
        var bar=new DockPanel();
        var updates=new Button{Content="Updates…",FontSize=12,Margin=new Thickness(4,1,6,1),Padding=new Thickness(8,3)};
        DockPanel.SetDock(updates,Dock.Right);
        theme.Click+=(_,_)=>UiTheme.Toggle();
        DockPanel.SetDock(theme,Dock.Right);
        bar.Children.Add(updates);bar.Children.Add(theme);bar.Children.Add(status);
        // The smoke runner creates a real window. It must neither read the
        // user's preference nor start a network request.
        if(Application.Current is not PortableApp ||
            Environment.GetCommandLineArgs().Any(arg=>arg is "--check" or "--smoke" or "--test"))
        {
            updates.IsEnabled=false;
            return bar;
        }

        var lifetime=new CancellationTokenSource();
        var cancel=lifetime.Token;
        Closed+=(_,_)=>{lifetime.Cancel();lifetime.Dispose();};
        bool enabled=ReleaseCheck.Automatic;
        var state=new TextBlock{Text="Check for a new version on GitHub.",TextWrapping=TextWrapping.Wrap};
        var automatic=new CheckBox{Content="Check GitHub at startup",IsChecked=enabled};
        var check=new Button{Content="Check now"};
        var downloads=new Button{Content="Open downloads"};
        var flyout=new Flyout{Placement=PlacementMode.TopEdgeAlignedRight,Content=new StackPanel
        {
            Width=262,Spacing=8,Children={
                new TextBlock{Text=$"Solar Editor {ReleaseCheck.Current}",FontWeight=FontWeight.SemiBold},
                state,automatic,
                new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Children={check,downloads}}}
        }};
        updates.Flyout=flyout;
        flyout.Opened+=(_,_)=>{if(flying)ToggleFly();};
        ToolTip.SetTip(downloads,ReleaseCheck.Downloads.ToString());
        automatic.IsCheckedChanged+=(_,_)=>{
            if(automatic.IsChecked==enabled)return;
            try {ReleaseCheck.Automatic=automatic.IsChecked==true;enabled=automatic.IsChecked==true;}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException)
            {
                automatic.IsChecked=enabled;
                state.Text="Couldn’t save the startup preference.";
            }
        };

        async Task Check()
        {
            if(!check.IsEnabled || cancel.IsCancellationRequested)return;
            check.IsEnabled=false;
            state.Text="Checking GitHub…";
            try
            {
                var latest=await ReleaseCheck.Latest(cancel);
                if(cancel.IsCancellationRequested)return;
                bool available=latest>ReleaseCheck.Current;
                updates.Content=available?$"Update {latest}…":"Updates…";
                state.Text=available?$"Version {latest} is available. Download the archive for your computer.":"You’re up to date.";
            }
            catch(Exception error) when(error is HttpRequestException or OperationCanceledException or
                InvalidDataException or System.Text.Json.JsonException)
            {
                if(!cancel.IsCancellationRequested)state.Text="Couldn’t check GitHub. Try again later.";
            }
            finally {if(!cancel.IsCancellationRequested)check.IsEnabled=true;}
        }
        check.Click+=async (_,_)=>await Check();
        downloads.Click+=async (_,_)=>{
            try {if(await Launcher.LaunchUriAsync(ReleaseCheck.Downloads))return;}
            catch(Exception){ /* No default browser available. */ }
            state.Text="Open "+ReleaseCheck.Downloads;
        };
        if(enabled)Opened+=async (_,_)=>await Check();
        return bar;
    }

    async void OpenBoard(bool showPower)
    {
        if(flying)ToggleFly();
        var window=new BoardWindow(project,roofId,showPower);
        await window.ShowDialog(this);
        if(window.Accepted)Edit(()=>project.SetEquipment(window.Removed?null:window.Board));
    }
    static Project NewScene()=>new(){Name="Untitled",Roofs=[Roof.Create(1,RoofStyle.Gable)]};
    void Start(Project next,string? path=null)
    {
        file=path;project=next;dirty=false;selected=side=0;roofId=next.Roofs.FirstOrDefault()?.Id??0;
        undo.Clear();redo.Clear();mode="select";hidden=false;tool=Tool.Site;
        var first=next.Units.FirstOrDefault(u=>!u.Empty);
        module=first?.Module??Module.Default;landscape=first?.Landscape??false;
        rack=Active==null?new():MountFit.FirstMatch(Active)??new();
        Refresh();
    }
    bool Load(string path,bool template)
    {
        try { Start(Project.Read(File.ReadAllText(path)),template?null:path);return true; }
        catch(Exception e){Notice(e.Message);return false;}
    }
    static readonly FilePickerFileType SolarFile=new("Solar Editor"){Patterns=["*.solar"]};
    async void Open()
    {
        try {
            if(!await CanLeave())return;
            var chosen=await StorageProvider.OpenFilePickerAsync(new(){Title="Open project",FileTypeFilter=[SolarFile]});
            if(chosen.FirstOrDefault()?.TryGetLocalPath() is string path)Load(path,false);
        }catch(Exception ex){Notice(ex.Message);}
    }
    async Task<bool> Save(bool copy)
    {
        try{
            string? dest=file;
            if(dest==null || copy)
            {
                var chosen=await StorageProvider.SaveFilePickerAsync(new(){Title="Save project",FileTypeChoices=[SolarFile],
                    DefaultExtension="solar",SuggestedFileName=project.Name+".solar",ShowOverwritePrompt=true});
                if(chosen?.TryGetLocalPath() is not string path)return false;
                dest=path;
            }
            var original=project.Name;
            project.Name=Path.GetFileNameWithoutExtension(dest);
            try{Project.AtomicSave(dest,project.Snapshot());}
            catch{project.Name=original;throw;}
            file=dest;dirty=false;Caption();Notice("Saved "+project.Name);return true;
        }catch(Exception ex){Notice(ex.Message);return false;}
    }
    async Task<bool> CanLeave()
    {
        if(!dirty)return true;
        var dlg=new Window{Title="Unsaved project",Width=390,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,CanResize=false};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
        foreach(var label in new[]{"Save","Discard","Cancel"})
        {
            var b=new Button{Content=label};b.Click+=(_,_)=>dlg.Close(label);actions.Children.Add(b);
        }
        dlg.Content=new StackPanel{Spacing=12,Margin=new Thickness(18),Children={
            new TextBlock{Text="Save changes to "+project.Name+"?",TextWrapping=TextWrapping.Wrap},actions}};
        var answer=await dlg.ShowDialog<string?>(this);
        return answer=="Discard" || answer=="Save" && await Save(false);
    }
    void Notice(string text){status.Text=text;ToolTip.SetTip(status,text);}
    void Caption()=>Title=project.Name+(dirty?" *":"")+" — Solar Editor";
    void Edit(Action mutate)
    {
        var before=project.Snapshot();
        var mount=project.FreeBoardPose();
        var prior=project.UnsupportedMounts();
        try
        {
            mutate();project.ReconcileEquipment(mount);project.RestPanels();
            if(project.Validate(prior) is string problem)throw new InvalidOperationException(problem);
            if(before!=project.Snapshot()){undo.Push(before);redo.Clear();dirty=true;}
            Refresh();
        }
        catch(Exception ex){project=Project.Read(before);Refresh();Notice(ex.Message);}
    }
    void History(bool forward)
    {
        var src=forward?redo:undo;
        if(!src.TryPop(out var prior))return;
        (forward?undo:redo).Push(project.Snapshot());
        var name=project.Name;
        project=Project.Read(prior);project.Name=name;dirty=true;mode="select";Refresh();
    }
    void Switch(Tool value)
    {
        tool=value;mode=tool==Tool.Wiring?"wire":"select";hidden=false;
        if(tool==Tool.Site)selected=0;
        scroll.Offset=default;Refresh();
    }
    void Begin(string action)
    {
        mode=action;selected=0;viewport.Focus();Refresh();
    }
    void Refresh()
    {
        decks=null;fronts=null;freeLeads=null;
        overlay.Children.Clear();
        BuildGuides();DrawGuides();
        if(Active==null){roofId=project.Roofs.FirstOrDefault()?.Id??0;side=0;}
        if(Active!=null && !Active.Faces().Any(f=>f.Index==side))side=0;
        if(Selected==null)selected=0;
        Caption();
        foreach(var (key,b) in buttons)b.FontWeight=key==tool?FontWeight.Bold:FontWeight.Normal;
        BuildInspector();
        Notice(mode switch{
            "panel" or "rack"=>"Click to place   ·   Shift aligns   ·   Ctrl snaps   ·   Esc finishes",
            "mid" or "end"=>"Click an exposed rail or a marker. Use Seat clamp to tighten.",
            "seat" or "remove"=>"Click a marked fastener. Esc finishes.",
            "wire"=>"Drag a plug to another plug. Right-click a cable to disconnect.",
            _=>CadHint});
        mesh=null;Queue();
    }
    void DeleteSelected()
    {
        if(Selected is Unit u)
        {
            if(u.Locked){Notice("Unlock the selection first.");return;}
            Edit(()=>{
                project.Cables.RemoveAll(c=>c.Positive==u.Id || c.Negative==u.Id);
                project.Clamps.RemoveAll(c=>c.Key.UnitId==u.Id || c.Key.NeighborId==u.Id);
                project.Units.Remove(u);selected=0;
            });
        }
        else if(tool==Tool.Site && Active is Roof roof)
        {
            if(project.Units.Any(u=>u.RoofId==roof.Id) || project.Cables.Any(c=>c.Via.Any(pin=>pin.RoofId==roof.Id)))
            {Notice("Remove the hardware and wiring on this roof first.");return;}
            Edit(()=>project.Roofs.Remove(roof));
        }
    }
    void FitAll()
    {
        var corners=project.Roofs.SelectMany(r=>r.Faces()).SelectMany(f=>new[]{f.Point(-f.W/2,-f.H/2),f.Point(f.W/2,f.H/2),
            f.Point(-f.W/2,f.H/2),f.Point(f.W/2,-f.H/2)}).Concat(project.Equipment?.Corners(project)??[]).ToArray();
        if(corners.Length==0)return;
        var a=corners.Aggregate(Vector3.Min);var b=corners.Aggregate(Vector3.Max);
        var c=(a+b)/2;
        project.Camera=new(20,48,Math.Clamp((b-a).Length()*1.75f/Math.Min(1,Aspect),1,4900),c.X,c.Y,c.Z);Queue();
    }
    void Queue(bool quick=false)
    {
        revision++;
        if(quick){settle.Stop();settle.Start();}
        if(!painting && IsVisible && viewport.Bounds.Width>=2 && viewport.Bounds.Height>=2)RenderView();
    }
    async void RenderView()
    {
        painting=true;
        try{
            while(IsVisible){
                int current=revision;
                var size=viewport.Bounds.Size;
                if(size.Width<2 || size.Height<2)break;
                double scale=Math.Min(1, Math.Min((settle.IsEnabled?740:1700)/size.Width,1600/size.Height));
                int w=Math.Max(2,(int)(size.Width*scale)),h=Math.Max(2,(int)(size.Height*scale));
                var frame=mesh??=MakeScene();
                var camera=new Project{Camera=project.Camera,Sun=project.Sun};
                bool cast=shadows && !settle.IsEnabled;
                var bytes=await Task.Run(()=>renderer.Draw(frame,camera,w,h,cast,pixels));
                pixels=bytes;
                if(!IsVisible)break;
                if(!ReferenceEquals(frame,mesh))continue;
                if(bitmap==null || bitmap.PixelSize!=new PixelSize(w,h))
                {
                    var old=bitmap;
                    view.Source=bitmap=new WriteableBitmap(new PixelSize(w,h),new Avalonia.Vector(96,96),PixelFormat.Bgra8888,AlphaFormat.Opaque);
                    old?.Dispose();
                }
                using(var locked=bitmap.Lock())
                {
                    if(locked.RowBytes==w*4)Marshal.Copy(bytes,0,locked.Address,w*h*4);
                    else for(int y=0;y<h;y++)Marshal.Copy(bytes,y*w*4,locked.Address+y*locked.RowBytes,w*4);
                }
                view.InvalidateVisual();DrawGuides(camera.Camera);
                if(current==revision)break;
            }
        }catch(Exception e){Notice(e.Message);Console.Error.WriteLine(e);}
        finally{painting=false;}
    }
    Scene MakeScene()
    {
        bool wires=tool==Tool.Wiring;
        var frame=new Scene(project,selected,tool==Tool.Site?roofId:0,hidden||wires,wires,true,side);
        if(wires){
            foreach(var cable in project.Cables)frame.CableAssembly(project,cable,true,1);
            foreach(var lead in Leads()){
                var u=lead.Panel;
                var deck=project.Surface(u);var face=u.Plane(deck);
                var pose=Scene.LoosePose(lead.Root,lead.Point,u.Outward(face,lead.Plus),deck.N,lead.Plus,u.Module.LengthOf(lead.Plus),1);
                frame.LooseWire(pose,lead.Root,u.Module.LengthOf(lead.Plus),deck,true,owner:u);
            }
        }
        return frame;
    }
    void VerifyNavigation()
    {
        Start(new Project{Roofs=[Roof.Create(1,RoofStyle.Flat)]});
        var center=Screen(Decks[0].Center)!.Value;
        var at=center+new Point(36,12);
        var start=project.Camera;
        Press(center,MouseButton.Left,0);Release(at,0);
        if(project.Camera.Target==start.Target || project.Camera.Distance!=start.Distance ||
            project.Camera.Azimuth!=start.Azimuth || dirty)throw new Exception("Empty left drag must only pan");
        var panned=project.Camera;
        Press(center,MouseButton.Right,0);Release(at,0);
        if(project.Camera.Azimuth==panned.Azimuth || project.Camera.Target!=panned.Target)
            throw new Exception("Right drag must orbit");
        var before=project.Camera;
        Press(at,MouseButton.Middle,0);Release(at-new Point(0,100),0);
        if(project.Camera.Distance!=Cad.Zoom(before,2,1).Distance || Screen(zoomAnchor) is not Point anchored || Distance(anchored-at)>.05)
            throw new Exception("Middle drag must zoom at the original cursor position");
        ZoomAt(ZoomTarget(at),-2);
        if(Vector3.Distance(before.Eye,project.Camera.Eye)>.001f)throw new Exception("Inconsistent wheel and drag zoom");
        Switch(Tool.Panels);Begin("panel");
        Press(center,MouseButton.Left,0);DragTo(at,0);Release(center,0);
        if(project.Units.Count!=0 || dirty)throw new Exception("Pan placed a panel after returning to the start");
        Press(center,MouseButton.Left,0);Release(center,0);
        if(project.Units.Count!=1)throw new Exception("Click failed to place a panel");
        Begin("select");
        var item=project.Units.Single();
        var hit=Screen(item.Front(project.Surface(item)).Center)!.Value;
        var camera=project.Camera;
        Press(hit,MouseButton.Left,0);Release(hit+new Point(24,0),0);
        if(project.Units.Single()==item || project.Camera!=camera)throw new Exception("Part drag panned or failed to move");
    }

    internal async Task Verify()
    {
        VerifyNavigation();
        if(!Load(Path.Combine(PortableApp.Samples,"Wiring practice.solar"),true))throw new Exception(status.Text);
        var equipment=new BoardWindow(project,1);
        if(OperatingSystem.IsWindows())
        {
            equipment.WindowStartupLocation=WindowStartupLocation.Manual;
            equipment.Position=new PixelPoint(-4200,-3000);
            equipment.ShowActivated=false;equipment.ShowInTaskbar=false;
        }
        var dialog=equipment.ShowDialog(this);
        await Task.Delay(160);
        if(Icon==null || equipment.Icon==null)throw new Exception("Missing editor or equipment icon.");
        // Exercise the shared switch while the main editor is behind Equipment.
        // A theme change must preserve the inspector and any text the user typed.
        var firstField=inspector.Children[0];
        foreach(bool dark in new[]{false,true})
        {
            UiTheme.Toggle();
            var expected=dark?Avalonia.Styling.ThemeVariant.Dark:Avalonia.Styling.ThemeVariant.Light;
            if(UiTheme.Dark!=dark || ActualThemeVariant!=expected || equipment.ActualThemeVariant!=expected ||
               !Equals(theme.Content,UiTheme.ToggleText) || inspector.Children[0]!=firstField ||
               viewport.Background!=UiTheme.Canvas || UiTheme.Canvas.Color!=Color.Parse(dark?"#202226":"#DEDEDE"))
                throw new Exception("The theme did not update both open windows in place.");
        }
        await equipment.VerifyBoard();
        equipment.Close();
        await dialog;
        await VerifyStudies();
        Switch(Tool.Wiring);
        Point Tip(int id,bool plus)=>Screen(Leads().Single(l=>l.Panel.Id==id && l.Plus==plus).Point)!.Value;
        var from=Tip(2,true);var to=Tip(3,false);
        var eye=project.Camera;
        Press(from,MouseButton.Left,0);DragTo(to,0);Release(to,0);
        if(project.Camera!=eye || project.Cables.Count!=2)throw new Exception("Plug drag failed or panned the camera");
        var cable=project.Cables.Last();
        var joint=Screen(project.Joints(cable,project.WirePath(cable)).First().Center)!.Value;
        Press(joint,MouseButton.Right,0);DragTo(joint+new Point(10,0),0);Release(joint,0);
        if(project.Cables.Count!=2)throw new Exception("Orbit disconnected a cable");
        Press(joint,MouseButton.Right,0);Release(joint,0);
        if(project.Cables.Count!=1)throw new Exception("Right click failed to disconnect");
        if(!Load(Path.Combine(PortableApp.Samples,"Adjustable frames.solar"),true))throw new Exception(status.Text);
        Switch(Tool.Mounts);Begin("end");
        foreach(var label in new[]{"End clamp","Frame bolt"})
        {
            var point=guideLayer.Dots.First(d=>tracks!.SystemFor(d.Site!.Key).Fixed()==(label=="Frame bolt")).Position;
            HoverClamp(point);
            if(guideLayer.Hover?.Label!=label)throw new Exception("Incorrect fastener label");
        }
        foreach(var sample in Directory.GetFiles(PortableApp.Samples,"*.solar")){
            if(!Load(sample,true))throw new Exception(status.Text);
            foreach(var tab in Enum.GetValues<Tool>()){Switch(tab);MakeScene();}
        }
        var scene=Project.Read(File.ReadAllText(Path.Combine(PortableApp.Samples,"Rail practice.solar")));
        Start(scene);Switch(Tool.Panels);
        var next=scene.Align(scene.Units.Last() with {Id=4},new(.65f,.02f),false,out _);
        Edit(()=>project.Units.Add(next));
        if(project.Units.Count!=4)throw new Exception("Could not align adjacent module");
        History(false);History(true);Switch(Tool.Mounts);
        Begin("mid");
        var dot=guideLayer.Dots.First(d=>d.Site!=null && tracks!.CanSeat(d.Site));
        HoverClamp(dot.Position);
        if(guideLayer.Hover?.Label!="Mid clamp")throw new Exception("Missing clamp label");
        HoverClamp(null);
        if(guideLayer.Hover!=null)throw new Exception("Stale clamp label");
        Press(dot.Position,MouseButton.Left,0);
        DragTo(dot.Position+new Point(30,20),0);Release(dot.Position,0);
        if(project.Clamps.Count!=0)throw new Exception("Pan placed an unintended clamp");
        Press(dot.Position,MouseButton.Left,0);Release(dot.Position,0);
        if(project.Clamps.Count!=1 || project.Clamps[0].Seated)throw new Exception("Click did not place a loose clamp");
        Begin("seat");
        var head=guideLayer.Dots.First().Position;
        Press(head,MouseButton.Left,0);Release(head,0);
        if(project.Clamps.Count!=1 || !project.Clamps[0].Seated)throw new Exception("No seated clamp");
        for(int i=0;i<200 && painting;i++)await Task.Delay(100);
        if(bitmap==null || painting)throw new Exception("No rendered viewport");
        dirty=false;Console.WriteLine("Window, inspector, examples, alignment, undo, hover, clamps, pan, orbit, zoom, part drag, wiring and viewport verified.");
    }
}
