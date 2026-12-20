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
    readonly Grid viewport=new(){ClipToBounds=true,Background=Brushes.Gainsboro,Focusable=true};
    readonly TextBlock status=new(){Margin=new Thickness(9,6),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis};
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

    internal PortableWindow(string? open)
    {
        Width=1220;Height=810;MinWidth=800;MinHeight=550;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var frame=new DockPanel();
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
        foreach(var tab in Enum.GetValues<Tool>())buttons[tab]=ActionButton(tab==Tool.Site?"Roof":tab.ToString(),()=>Switch(tab));
        ActionButton("Top",()=>{project.Camera=project.Camera with {Elevation=89.95f,Azimuth=0};Queue();});
        ActionButton("Fit all",FitAll);
        ActionButton("Shadows",()=>{shadows=!shadows;Queue();});
        ActionButton("Cutaway",()=>{hidden=!hidden;Refresh();});
        ActionButton("Fly",ToggleFly);
        DockPanel.SetDock(bar,Dock.Top);frame.Children.Add(bar);
        DockPanel.SetDock(status,Dock.Bottom);frame.Children.Add(status);
        scroll=new ScrollViewer{Content=inspector,Width=314,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        DockPanel.SetDock(scroll,Dock.Right);frame.Children.Add(scroll);
        viewport.Children.Add(view);viewport.Children.Add(overlay);frame.Children.Add(viewport);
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
        Closed+=(_,_)=>{settle.Stop();flyTimer.Stop();bitmap?.Dispose();bitmap=null;};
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
        var prior=project.UnsupportedMounts();
        try
        {
            mutate();project.RestPanels();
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
            _=>"Right drag to orbit   ·   Middle drag to pan   ·   Wheel to zoom   ·   Delete to remove"});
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
            f.Point(-f.W/2,f.H/2),f.Point(f.W/2,-f.H/2)}).ToArray();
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
                var bytes=await Task.Run(()=>renderer.Draw(frame,camera,w,h,cast));
                if(!IsVisible)break;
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
                view.InvalidateVisual();DrawGuides();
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
    internal async Task Verify()
    {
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
        var tracks=new ClampTracks(project);
        var mid=tracks.Runs.SelectMany(r=>tracks.Guides(r,true)).First(tracks.CanSeat);
        Edit(()=>project.Clamps.Add(new(mid.Key,true,tracks.SystemFor(mid.Key))));
        if(project.Clamps.Count!=1)throw new Exception("No seated clamp");
        for(int i=0;i<200 && painting;i++)await Task.Delay(100);
        if(bitmap==null || painting)throw new Exception("No rendered viewport");
        dirty=false;Console.WriteLine("Window, inspector, examples, alignment, undo, clamp and viewport verified.");
    }
}
