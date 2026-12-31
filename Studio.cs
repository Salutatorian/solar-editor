using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Text.Json;

namespace SolarEditor;

record Preferences(bool Grid=true,bool Quality=true,bool Snap=true,List<string>? Recent=null,
    bool StartInFlight=false, float RotateSensitivity=1f, float PanSensitivity=1f,
    float ZoomSensitivity=1f, float LookSensitivity=1f, float FlySpeed=1f, bool Shadows=true, bool DarkMode=true)
{
    public const float MaxSensitivity=4f, MaxFlySpeed=8f;

    public Preferences Normalized()
    {
        static float Bound(float value, float max) => float.IsFinite(value) ? Math.Clamp(value, .1f, max) : 1f;
        return this with
        {
            RotateSensitivity=Bound(RotateSensitivity, MaxSensitivity),
            PanSensitivity=Bound(PanSensitivity, MaxSensitivity),
            ZoomSensitivity=Bound(ZoomSensitivity, MaxSensitivity),
            LookSensitivity=Bound(LookSensitivity, MaxSensitivity),
            FlySpeed=Bound(FlySpeed, MaxFlySpeed)
        };
    }
}
enum Tool { Site, Mounts, Panels, Wiring, Sun, Stats }

partial class Studio : Window
{
    static readonly Brush Ink=UiTheme.Ink, Muted=UiTheme.Muted, Rule=UiTheme.Rule,
        Accent=UiTheme.Accent, Paper=UiTheme.Paper, White=UiTheme.Surface;
    static Brush Paint(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SolarEditor");
    static readonly string Config=Path.Combine(Data,"settings.json");
    const string Files="Solar Editor project (*.solar)|*.solar";
    readonly Renderer renderer;
    readonly Image surface=new(){Stretch=Stretch.Fill,Focusable=true};
    readonly Canvas overlay=new(){ClipToBounds=true};
    readonly Grid viewport=new(){ClipToBounds=true,Background=Paper};
    readonly StackPanel inspector=new(){Margin=new(10,8,10,15)};
    readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly TextBlock status=Text("",12), footer=Text("",12);
    readonly MenuItem recent=new(){Header="Open recent"};
    readonly Dictionary<Tool,Button> tabs=new();
    readonly DispatcherTimer toast=new(){Interval=TimeSpan.FromSeconds(6)};
    readonly Stack<string> undo=new(), redo=new();
    readonly List<Pin> guides=[];
    Preferences prefs=new();
    Project project=new();
    string? path;
    bool dirty;
    Tool tool;
    int roofId=1,side,selected;
    bool placing,rackOnly,landscape,cutaway,includeMount;
    Module module=Module.Default;
    Rack rack=new();
    Dictionary<int,Power> power=[];
    Unit? Selected=>project.Units.Find(u=>u.Id==selected);
    Roof? Active=>project.Roofs.Find(r=>r.Id==roofId);
    MenuItem? back,forward;

    [STAThread]
    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(HandleUpdate(args))return 0;
        var app=new Application();
        try
        {
            var studio=new Studio();
            if(args.Length>0 && File.Exists(args[0])) studio.LoadProject(args[0]);
            if(args.Contains("--equipment"))
            {
                void ShowEquipment(object? sender,EventArgs e)
                {
                    studio.ContentRendered-=ShowEquipment;
                    studio.Dispatcher.BeginInvoke(studio.OpenBoard);
                }
                studio.ContentRendered+=ShowEquipment;
            }
            return app.Run(studio);
        }
        catch(Exception ex)
        {
            MessageBox.Show(ex.GetBaseException().Message,"Solar Editor • startup",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
    public Studio()
    {
        Directory.CreateDirectory(Data);
        if (File.Exists(Config))
        {
            try { prefs=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(Config))?.Normalized() ?? new(); }
            catch(Exception ex) when(ex is JsonException or IOException or UnauthorizedAccessException) { prefs=new(); }
        }
        UiTheme.Apply(prefs.DarkMode);
        Width=Math.Min(1460,SystemParameters.WorkArea.Width*.94);
        Height=Math.Min(920,SystemParameters.WorkArea.Height*.94);
        MinWidth=920; MinHeight=590;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new("Segoe UI");
        FontSize=13; Foreground=Ink; Background=White; UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        renderer=new();
        scroll.Content=inspector;
        viewport.SizeChanged+=(_,_)=>QueueDraw();
        SetupFlight();
        PreviewKeyDown+=Keys;
        Closing+=(_,e)=>e.Cancel=!CanLeave();
        Closed+=(_,_)=>{StopFrames();renderer.Dispose();};
        toast.Tick+=(_,_)=>{toast.Stop();Status();};
        LayoutEditor();
        NewProject();
    }
    static TextBlock Text(string value,double size=13,bool bold=false,Brush? color=null)=>new(){
        Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        Foreground=color??Ink,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static void DockIn(DockPanel panel,UIElement el,Dock dock)
    {DockPanel.SetDock(el,dock);panel.Children.Add(el);}
    static StackPanel Horizontal(params UIElement[] items)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var item in items)row.Children.Add(item);
        return row;
    }
    Button Btn(string label,Action click,bool primary=false)
    {
        var button=new Button{Content=label,FontSize=12.5,FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=Ink,MinHeight=26,Padding=new(6,3,6,3),Margin=new(2,2,2,2),VerticalAlignment=VerticalAlignment.Center,
            HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Center};
        button.Click+=(_,_)=>Attempt(click);
        return button;
    }
    void Attempt(Action action)
    {
        try {action();}
        catch(Exception ex)
        {
            Notice(ex.Message);
        }
    }
    void Add(UIElement element)=>inspector.Children.Add(element);
    void Row(params UIElement[] elements)
    {
        var row=new UniformGrid{Rows=1,Columns=elements.Length};
        foreach(var item in elements)row.Children.Add(item);
        Add(row);
    }
    void Heading(string value,string subtitle="")
    {
        var t=Text(value,14,true);t.Margin=new(0,0,0,5);Add(t);
        if(subtitle!="") Hint(subtitle);
    }
    void Label(string value)
    {
        var t=Text(value,13,true);t.TextWrapping=TextWrapping.Wrap;t.Margin=new(0,6,0,2);Add(t);
    }
    void Hint(string value)
    {
        var t=Text(value,12,false,Muted);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=16;t.Margin=new(0,1,0,5);Add(t);
    }
    TextBox Input(string value)
    {
        var box=new TextBox{Text=value,Padding=new(4,2,4,2),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,
            Background=White,BorderBrush=Rule,BorderThickness=new(1),MinHeight=24,Margin=new(1,2,1,2)};
        box.GotKeyboardFocus+=(_,_)=>box.SelectAll();
        return box;
    }
    TextBox Number(string label,float value)
    {
        var box=Input(value.ToString("0.#####"));box.Width=86;box.Tag=label;
        var row=new DockPanel();DockIn(row,box,Dock.Right);
        var name=Text(label,12.5);name.TextWrapping=TextWrapping.Wrap;
        row.Children.Add(name);Add(row);
        return box;
    }
    float Read(TextBox value,float min,float max)
    {
        if(float.TryParse(value.Text.Trim().Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out float v) &&
           float.IsFinite(v) && v>=min && v<=max)return v;
        throw new InvalidOperationException($"{value.Tag??"Value"} must be between {min} and {max}.");
    }
    ComboBox Choice(string[] labels,int index,Action<int>? change=null)
    {
        var c=new ComboBox{ItemsSource=labels,SelectedIndex=index,MinHeight=25,Margin=new(1,2,1,3),
            VerticalContentAlignment=VerticalAlignment.Center,Padding=new(5,2,5,2),Background=Paper,BorderBrush=Rule};
        if(change!=null)c.SelectionChanged+=(_,_)=>{if(c.SelectedIndex>=0)Attempt(()=>change(c.SelectedIndex));};
        return c;
    }
    void Notice(string message)
    {
        toast.Stop(); status.Text=message;status.ToolTip=message;
        status.Foreground=Ink;status.FontWeight=FontWeights.SemiBold;toast.Start();
    }
    void Status()
    {
        status.Text=clampTool!=ClampTool.None?ClampInstruction:
            flightReady?"Click to fly   |   Esc for CAD":
            tool==Tool.Wiring?"Drag to connect   |   Right-click to disconnect   |   G guide   |   Esc cancel":
            !flying?placing?"Click to place   |   Shift align   |   Ctrl snap   |   Esc cancel":
            Selected!=null?"Drag freely   |   Shift align / axis   |   Ctrl snap   |   L lock   |   Tab to fly":
            "CAD    Left drag to pan   |   Right drag to rotate   |   Wheel or middle drag to zoom   |   Tab to fly":
            placing?"Click to place   |   Shift align   |   Ctrl snap   |   Esc for CAD":
            Selected!=null?"Hold click to move   |   Shift align / axis   |   L lock   |   Esc for CAD":
            "WASD fly   |   Space up   |   C down   |   Shift fast   |   Esc for CAD";
        status.FontWeight=FontWeights.Normal;status.Foreground=Muted;status.ToolTip=status.Text;
    }
    void SavePrefs()=>Project.AtomicSave(Config,JsonSerializer.Serialize(prefs));
    void Remember(string file)
    {
        prefs=prefs with {Recent=new[]{file}.Concat(prefs.Recent??[]).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList()};
        UpdateRecent();
        SavePrefs();
    }
    bool CanLeave()
    {
        LeaveFlight();
        if(!dirty)return true;
        var answer=UiTheme.Ask(this,$"Save changes to {project.Name}?","Solar Editor",MessageBoxButton.YesNoCancel);
        return answer==MessageBoxResult.No || (answer==MessageBoxResult.Yes && Save());
    }
    bool Save(bool copy=false)
    {
        string? file=path;
        if(file==null || copy)
        {
            var dialog=new SaveFileDialog{FileName=project.Name,Filter=Files,DefaultExt=".solar"};
            if(dialog.ShowDialog(this)!=true)return false;
            file=dialog.FileName;
        }
        try
        {
            string original=project.Name;
            project.Name=Path.GetFileNameWithoutExtension(file);
            try {Project.AtomicSave(file,project.Snapshot());}
            catch {project.Name=original;throw;}
            path=file;dirty=false;Remember(file);UpdateTitle();Notice("Saved   ·   "+file);
            return true;
        }
        catch(Exception e){UiTheme.Ask(this,e.Message,"Could not save project");return false;}
    }
    void Open()
    {
        var d=new OpenFileDialog{Filter=Files};
        if(d.ShowDialog(this)==true)LoadProject(d.FileName);
    }
    void LoadProject(string file)
    {
        var loaded=Project.Read(File.ReadAllText(file));
        if(CanLeave()){Remember(file);Start(loaded,file);}
    }
    internal static IEnumerable<string> ExampleNames() => typeof(Studio).Assembly.GetManifestResourceNames()
        .Where(n=>n.StartsWith("Practice.",StringComparison.Ordinal) && n.EndsWith(".solar",StringComparison.Ordinal))
        .Select(n=>n["Practice.".Length..^".solar".Length]).Order(StringComparer.Ordinal);
    internal static Project ReadExample(string name)
    {
        using var file=typeof(Studio).Assembly.GetManifestResourceStream($"Practice.{name}.solar")
            ??throw new FileNotFoundException("The bundled example is unavailable.");
        using var reader=new StreamReader(file);
        return Project.Read(reader.ReadToEnd());
    }
    void OpenExample(string name)
    {
        var sample=ReadExample(name);
        if(!CanLeave())return;
        Start(sample,null);
        if(sample.Equipment!=null)OpenBoard();
    }
    void Settings()
    {
        var dialog=new Window
        {
            Title="Settings", Owner=this, Width=426, SizeToContent=SizeToContent.Height,
            MaxHeight=SystemParameters.WorkArea.Height*.94, WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false, FontFamily=FontFamily, FontSize=13,
            Background=White, Foreground=Ink, UseLayoutRounding=true
        };
        var page=new DockPanel { Margin=new(18,14,18,16) };
        var body=new StackPanel();
        body.Children.Add(Text("Appearance and viewport",15,true));
        CheckBox Setting(string name,bool value)
        {
            var check=new CheckBox { Content=name, IsChecked=value, Margin=new(0,7,0,0) };
            body.Children.Add(check);
            return check;
        }
        var dark=Setting("Dark mode",UiTheme.Dark);
        var grid=Setting("Show one-metre ground grid",prefs.Grid);
        var snap=Setting("Snap to 5 cm grid while holding Ctrl",prefs.Snap);
        var quality=Setting("High quality edges and reflections",prefs.Quality);
        var shadows=Setting("Cast sun shadows",prefs.Shadows);

        body.Children.Add(new Border { Height=1, Background=Rule, Margin=new(0,15,0,10) });
        body.Children.Add(Text("Navigation",15,true));
        var mode=Choice(["CAD","Flight"], prefs.StartInFlight ? 1 : 0);
        System.Windows.Automation.AutomationProperties.SetName(mode,"Startup mode");
        var startup=new DockPanel { Margin=new(0,6,0,0) };
        var caption=Text("Startup mode");
        caption.Width=117;
        DockIn(startup,caption,Dock.Left);
        startup.Children.Add(mode);
        body.Children.Add(startup);
        var hint=Text("In Flight, click the viewport to fly. Press Esc for the cursor.",12,false,Muted);
        hint.TextWrapping=TextWrapping.Wrap;
        hint.Margin=new(0,3,0,9);
        body.Children.Add(hint);

        Slider Sensitivity(string name, float value, float maximum=Preferences.MaxSensitivity)
        {
            var row=new DockPanel { Margin=new(0,3,0,3) };
            var label=Text(name);
            label.Width=117;
            DockIn(row,label,Dock.Left);
            var readout=Text("",13,true);
            readout.Width=50;
            readout.TextAlignment=TextAlignment.Right;
            DockIn(row,readout,Dock.Right);
            var slider=new Slider
            {
                Minimum=.1, Maximum=maximum, Value=value, SmallChange=.1, LargeChange=.5,
                TickFrequency=.1, IsSnapToTickEnabled=true, IsMoveToPointEnabled=true,
                Foreground=Ink, Background=Rule, VerticalAlignment=VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetName(slider,name);
            void ShowValue() => readout.Text=$"{slider.Value:0.0}×";
            slider.ValueChanged+=(_,_)=>ShowValue();
            ShowValue();
            row.Children.Add(slider);
            body.Children.Add(row);
            return slider;
        }
        var rotate=Sensitivity("CAD rotation",prefs.RotateSensitivity);
        var pan=Sensitivity("CAD pan",prefs.PanSensitivity);
        var zoom=Sensitivity("Wheel zoom",prefs.ZoomSensitivity);
        var look=Sensitivity("Flight look",prefs.LookSensitivity);
        var speed=Sensitivity("Flight speed",prefs.FlySpeed,Preferences.MaxFlySpeed);
        var restore=Btn("Restore control defaults",()=>
        {
            mode.SelectedIndex=0;
            foreach(var control in new[] { rotate, pan, zoom, look, speed }) control.Value=1;
        });
        var cancel=Btn("Cancel",()=>dialog.Close());
        cancel.IsCancel=true;
        var apply=Btn("Apply settings",()=>
        {
            var previous=prefs;
            prefs=(previous with
            {
                DarkMode=dark.IsChecked==true, Grid=grid.IsChecked==true, Snap=snap.IsChecked==true, Quality=quality.IsChecked==true,Shadows=shadows.IsChecked==true,
                StartInFlight=mode.SelectedIndex==1, RotateSensitivity=(float)rotate.Value,
                PanSensitivity=(float)pan.Value, ZoomSensitivity=(float)zoom.Value,
                LookSensitivity=(float)look.Value, FlySpeed=(float)speed.Value
            }).Normalized();
            try { SavePrefs(); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {
                prefs=previous;
                UiTheme.Ask(dialog,ex.Message,"Could not save settings",MessageBoxButton.OK,MessageBoxImage.Error);
                return;
            }
            dialog.Close();
            if(previous.DarkMode!=prefs.DarkMode)UiTheme.Apply(prefs.DarkMode);
            if(previous.StartInFlight!=prefs.StartInFlight) ApplyNavigationSettings(prefs.StartInFlight);
            Rebuild();
        },true);
        dialog.KeyDown+=(_,e)=>{
            if(e.Key==Key.Enter && !e.Handled && !mode.IsDropDownOpen)
            {
                e.Handled=true;
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
        };
        var actions=new DockPanel { Margin=new(0,14,0,0), LastChildFill=false };
        DockIn(actions,restore,Dock.Left);
        DockIn(actions,apply,Dock.Right);
        DockIn(actions,cancel,Dock.Right);
        DockIn(page,actions,Dock.Bottom);
        page.Children.Add(new ScrollViewer { Content=body, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        dialog.Content=page;
        dialog.ShowDialog();
    }
    void OpenBoard()=>OpenEquipment(false);
    void OpenEquipment(bool showPower)
    {
        LeaveFlight();EndGesture(false);
        var window=new BoardWindow(project,roofId,renderer,showPower){Owner=this};
        previewOpen=true;
        try {window.ShowDialog();}
        finally {previewOpen=false;Rebuild();}
        if(window.Accepted)Edit(()=>project.SetEquipment(window.Removed?null:window.Board));
    }
    void NewProject()
    {
        if(!CanLeave())return;
        var roof=Roof.Create(1,RoofStyle.Gable);
        Start(new Project{Name="Untitled",Roofs=[roof]},null);
    }
    void Start(Project p,string? file)
    {
        path=file;dirty=false;undo.Clear();redo.Clear();tracing=null;
        project=p;roofId=p.Roofs.FirstOrDefault()?.Id??0;side=0;selected=0;tool=Tool.Site;
        rack=new();module=Module.Default;placing=false;landscape=false;cutaway=false;rackOnly=false;includeMount=false;clampTool=ClampTool.None;skyReturn=null;ResetWire();
        if(Active is Roof r)Defaults(r);
        if(p.Units.FirstOrDefault(u=>!u.Empty) is Unit sample &&
           p.Units.All(u=>u.Empty || u.Module==sample.Module && u.Landscape==sample.Landscape))
        {
            module=sample.Module;landscape=sample.Landscape;
        }
        scroll.ScrollToTop();Refresh();
        int conflicts=project.UnsupportedMounts().Count;
        if(conflicts>0)Notice($"{conflicts} existing mount(s) need review. See Roof for details.");
    }
    MenuItem Command(MenuItem group,string name,Action action,string shortcut="")
    {
        var item=new MenuItem{Header=name,InputGestureText=shortcut};
        item.Click+=(_,_)=>Attempt(action);
        group.Items.Add(item);
        return item;
    }
    void UpdateRecent()
    {
        recent.Items.Clear();
        foreach(string file in (prefs.Recent??[]).Where(File.Exists))
            Command(recent,Path.GetFileName(file).Replace("_","__"),()=>LoadProject(file)).ToolTip=file;
        recent.IsEnabled=recent.Items.Count>0;
    }
    // Fluent adds ten units on every side of each top-level menu header.
    // Keep the command bar compact while letting larger text size it naturally.
    sealed class MenuHeading : MenuItem
    {
        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if(GetTemplateChild("HeaderPresenter") is ContentPresenter header &&
               VisualTreeHelper.GetParent(header) is Grid row && row.Margin==new Thickness(10))
                row.Margin=new Thickness(0);
        }
    }
    void LayoutEditor()
    {
        var page=new DockPanel{Background=Paper};
        var menus=new Menu{Background=White,Padding=new(2),FontSize=12.5};
        var file=new MenuHeading{Header="_File"};
        Command(file,"_New",NewProject,"Ctrl+N");
        Command(file,"_Open…",Open,"Ctrl+O");file.Items.Add(recent);UpdateRecent();
        var samples=new MenuItem{Header="_Examples"};
        foreach(string name in ExampleNames())Command(samples,name.Replace("_","__"),()=>OpenExample(name));
        file.Items.Add(samples);
        file.Items.Add(new Separator());
        Command(file,"_Save",()=>Save(),"Ctrl+S");Command(file,"Save _as…",()=>Save(true),"Ctrl+Shift+S");
        file.Items.Add(new Separator());Command(file,"E_xit",Close,"Alt+F4");
        menus.Items.Add(file);
        var edit=new MenuHeading{Header="_Edit"};
        back=Command(edit,"Undo",()=>History(false),"Ctrl+Z");
        forward=Command(edit,"Redo",()=>History(true),"Ctrl+Y");
        Command(edit,"Duplicate",Duplicate,"Ctrl+D");
        Command(edit,"Lock / unlock position",ToggleLock,"L");
        Command(edit,"Rotate panel",RotateUnit,"R");
        Command(edit,"Delete selected",DeleteSelected,"Backspace / Del");
        edit.Items.Add(new Separator());Command(edit,"Settings…",Settings);menus.Items.Add(edit);
        var view=new MenuHeading{Header="_View"};
        Command(view,"Fit all",()=>FocusSite(true));Command(view,"Focus selection",()=>FocusSite(false),"F");
        Command(view,"Top",TopView);Command(view,"Front",FrontView);
        Command(view,"Face on",()=>{if(Active!=null)FaceView(project.Surface(roofId,side));});
        Command(view,"Fly",()=>Dispatcher.BeginInvoke(new Action(EnterFlight)),"Tab");
        Command(view,"Show / hide properties",TogglePane);
        var themeItem=Command(view,"Dark mode",UiTheme.Toggle);
        themeItem.IsCheckable=true;themeItem.IsChecked=UiTheme.Dark;
        menus.Items.Add(view);
        foreach(MenuItem group in menus.Items)
        {
            group.MinHeight=24;group.Margin=new(0);group.Padding=new(5,0,5,0);
        }
        DockIn(page,menus,Dock.Top);
        DockIn(page,new Border{Height=1,Background=Rule},Dock.Top);
        var bar=new DockPanel{Margin=new(5,3,5,3)};
        void SimpleTool(string icon,string text,Action action)
        {
            var b=Btn(icon,action);
            b.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");b.FontSize=15;b.Width=30;
            b.ToolTip=text;b.Margin=new(1,0,1,0);
            System.Windows.Automation.AutomationProperties.SetName(b,text);
            b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            DockIn(bar,b,Dock.Left);
        }
        SimpleTool("\uE7C3","New (Ctrl+N)",NewProject);
        SimpleTool("\uE8E5","Open (Ctrl+O)",Open);
        SimpleTool("\uE74E","Save (Ctrl+S)",()=>Save());
        SimpleTool("\uE7A7","Undo (Ctrl+Z)",()=>History(false));
        SimpleTool("\uE7A6","Redo (Ctrl+Y)",()=>History(true));
        DockIn(bar,new Border{Width=1,Background=Rule,Margin=new(6,1,6,1)},Dock.Left);
        foreach(Tool mode in Enum.GetValues<Tool>())
        {
            var b=Btn(mode==Tool.Site?"Roof":mode.ToString(),()=>{});
            b.Padding=new(13,3,13,3);b.Margin=new(1,1,1,1);
            b.Click+=(_,_)=>{scroll.Visibility=Visibility.Visible;Switch(mode);};
            tabs.Add(mode,b);DockIn(bar,b,Dock.Left);
            if(mode==Tool.Wiring)
            {
                DockIn(bar,Btn("Equipment",OpenBoard),Dock.Left);
                var simulation=Btn("Power simulation",()=>OpenEquipment(true));
                simulation.ToolTip="Go directly to the power controls in Equipment.";
                DockIn(bar,simulation,Dock.Left);
            }
        }
        var fly=Btn("Fly",EnterFlight);
        fly.ToolTip="Fly with WASD and the mouse (Tab). Press Esc or Tab for CAD.";
        var views=Horizontal(fly,Btn("Top",TopView),Btn("Front",FrontView),Btn("Fit all",()=>FocusSite(true)));
        views.HorizontalAlignment=HorizontalAlignment.Right;bar.Children.Add(views);
        bar.SizeChanged+=(_,e)=>{
            if(!e.WidthChanged)return;
            double pad=e.NewSize.Width<1000?6:13;
            foreach(var tab in tabs.Values)tab.Padding=new(pad,3,pad,3);
        };
        DockIn(page,bar,Dock.Top);
        DockIn(page,new Border{Height=1,Background=Rule},Dock.Top);
        var bottom=new DockPanel{Height=25,Margin=new(9,0,9,0)};
        DockIn(bottom,UpdateControl(),Dock.Right);
        var theme=Btn(UiTheme.ToggleText,UiTheme.Toggle);
        theme.MinHeight=21;theme.Padding=new(7,1,7,1);theme.Margin=new(4,0,2,0);theme.FontSize=12;
        DockIn(bottom,theme,Dock.Right);
        void PaletteChanged()
        {
            themeItem.IsChecked=UiTheme.Dark;
            theme.Content=UiTheme.ToggleText;
            QueueDraw();
            if(prefs.DarkMode==UiTheme.Dark)return;
            prefs=prefs with {DarkMode=UiTheme.Dark};
            try{SavePrefs();}
            catch(Exception e) when(e is UnauthorizedAccessException or IOException){Notice("Theme changed for this session only. "+e.Message);}
        }
        UiTheme.Changed+=PaletteChanged;
        Closed+=(_,_)=>UiTheme.Changed-=PaletteChanged;
        DockIn(bottom,footer,Dock.Right);bottom.Children.Add(status);DockIn(page,bottom,Dock.Bottom);
        DockIn(page,new Border{Height=1,Background=Rule},Dock.Bottom);
        scroll.Width=292;scroll.Background=Paper;
        DockIn(page,scroll,Dock.Right);DockIn(page,new Border{Width=1,Background=Rule},Dock.Right);
        viewport.Children.Add(surface);viewport.Children.Add(overlay);
        page.Children.Add(viewport);Content=page;
    }
    void TogglePane()=>scroll.Visibility=scroll.IsVisible?Visibility.Collapsed:Visibility.Visible;
    void UpdateTitle()
    {
        Title=project.Name+(dirty?" *":"")+" - Solar Editor";
        if(back!=null)back.IsEnabled=undo.Count>0;
        if(forward!=null)forward.IsEnabled=redo.Count>0;
    }
    void Switch(Tool next)
    {
        if(tool!=next) { placing=false;cutaway=false;clampTool=ClampTool.None;ResetWire(); }
        tool=next;
        if(next==Tool.Site)selected=0;
        scroll.ScrollToTop();Refresh();
    }
    void Refresh()
    {
        if(Active==null){roofId=project.Roofs.FirstOrDefault()?.Id??0;side=0;if(Active is Roof first)Defaults(first);}
        if(Active is Roof current && MountFit.Issue(current,rack)!=null)
        {
            var fallback=MountFit.FirstMatch(current);
            if(fallback!=null)rack=fallback;
            else includeMount=false;
        }
        if(Selected==null)selected=0;
        if(Active!=null && !Active.Faces().Any(f=>f.Index==side))side=0;
        power=Solar.Estimate(project);
        UpdateTitle();toast.Stop();Status();
        HidePreview();
        foreach(var (id,b) in tabs)
        {
            b.Background=id==tool?UiTheme.Tab:Brushes.Transparent;
            b.BorderBrush=id==tool?Brushes.Gray:Brushes.Transparent;
            b.FontWeight=id==tool?FontWeights.SemiBold:FontWeights.Normal;
        }
        inspector.Children.Clear();
        switch(tool)
        {
            case Tool.Site: SitePanel();break;
            case Tool.Panels: PartsPanel();break;
            case Tool.Mounts: MountPanel();break;
            case Tool.Wiring: WirePanel();break;
            case Tool.Sun: SunPanel();break;
            case Tool.Stats: StatsPanel();break;
        }
        string mode=project.Sun.Mode switch{
            Mode.Custom=>"Custom",Mode.Unlimited=>"Unlimited",Mode.Location=>"Clear sky",
            _=>project.Sun.WeatherTime is DateTime time?$"Weather {time:HH:mm}":"Clear sky (weather pending)"};
        var capacity=project.Units.Where(u=>!u.Empty).Sum(u=>u.Module.Watts);
        footer.Text=$"   {power.Count} panels   |   {capacity/1000:0.##} kWp   |   {power.Values.Sum(v=>v.Watts)/1000:0.###} kW DC est.   |   {mode}   {project.Sun.At().Ghi:0} W/m²";
        surface.Cursor=placing || clampTool!=ClampTool.None?Cursors.Cross:Cursors.Arrow;
        Rebuild();
    }
}
