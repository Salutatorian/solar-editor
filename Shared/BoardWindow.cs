using System.Diagnostics;
#if WINDOWS
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
#else
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using FontWeights=Avalonia.Media.FontWeight;
using Avalonia.Platform;
using Avalonia.Threading;
using System.Runtime.InteropServices;
#endif

namespace SolarEditor;

sealed partial class BoardWindow:Window
{
    readonly BoardSession session;
    readonly Grid stage=new(){Background=UiTheme.Canvas,ClipToBounds=true,Focusable=true};
    readonly Canvas marks=new(){IsHitTestVisible=false,ClipToBounds=true};
    readonly Image viewport=new(){Stretch=Stretch.Fill};
    readonly StackPanel pane=new(){Margin=new Thickness(12,9,12,12)};
    readonly ScrollViewer scroll=new();
    readonly TextBlock status=new(){FontSize=12,Margin=new Thickness(9,6,9,6),TextWrapping=TextWrapping.Wrap};
    readonly TextBlock badge=new(){FontSize=12,Foreground=Brushes.White,Background=Brushes.Black,
        Padding=new Thickness(6,3,6,3),IsHitTestVisible=false};
    readonly List<Ellipse> sockets=[];
    readonly Button example;
    // Closing the window applies to the local project. Explicit discard is the
    // only action that should drop edits. The parent records one undo step.
    bool apply,discard;
    public bool Accepted=>!discard && (apply || session.Undo.Count>0 || session.EnergyChanged);
    public PowerBoard Board=>session.Board;
    public bool Removed {get;private set;}
    DeviceKind? library;
    bool serviceOnly,boardPage,queued,dragging,closed;
    string search="";
    Scene? cached;
    Vector2 pointer=new(-100,-100);
    float WorldWidth=>session.Width;
    float WorldHeight=>session.Height;
    const string Tip="Drag a case to move it. Double-click to open. Drag appliance plugs to outlets. Right-drag rotates. Wheel zooms.";
#if WINDOWS
    readonly Renderer renderer;
    public BoardWindow(Project project,int roofId,Renderer renderer,bool showPower=false)
#else
    readonly SoftwareRenderer renderer=new();
    WriteableBitmap? pixels;
    byte[]? buffer;
    IPointer? held;
    public BoardWindow(Project project,int roofId,bool showPower=false)
#endif
    {
#if WINDOWS
        this.renderer=renderer;
        Width=Math.Min(1430,SystemParameters.WorkArea.Width*.95);Height=Math.Min(900,SystemParameters.WorkArea.Height*.94);
        FontFamily=new FontFamily("Segoe UI");
#else
        Width=1260;Height=810;
#endif
        Title="Equipment  ·  "+project.Name+"    —    Close to apply to the project";Background=UiTheme.Surface;Foreground=UiTheme.Ink;FontSize=13;
        MinWidth=860;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        session=new(project,roofId);
        var body=new DockPanel{Background=UiTheme.Surface};
        var bar=new WrapPanel{Margin=new Thickness(4)};
        void Top(string label,Action action)=>bar.Children.Add(ButtonFor(label,action));
        Top("Board",()=>{powerPage=false;boardPage=true;library=null;Refresh(false);});
        Top("House & RV",()=>{serviceOnly=true;powerPage=false;library=DeviceKind.Feed;search="";boardPage=false;Refresh(false);});
        foreach(var kind in Enum.GetValues<DeviceKind>())
            Top(CategoryName(kind),()=>{serviceOnly=false;powerPage=false;library=kind;search="";boardPage=false;Refresh(false);});
        Top("Wireways",()=>{
            powerPage=false;session.Select(0);library=null;boardPage=false;refreshAir=null;refreshHouse=null;
            editingInverter=0;refreshInverter=null;pane.Children.Clear();
#if WINDOWS
            scroll.ScrollToTop();
#else
            scroll.Offset=default;
#endif
            WirewayForm(null);cached=null;Queue();
        });
        Top("Cables",()=>{session.Select(0);Inspect();});
        example=ButtonFor("EG4 practice",()=>{session.Practice();Inspect();});bar.Children.Add(example);
        Top("Undo",()=>History(false));Top("Redo",()=>History(true));
        Top("Fit all",()=>{session.Fit();Queue();});
        Top("Close-up",()=>{session.Fit(true);Queue();});
        Top("Apply",()=>Finish(false));Top("Discard",()=>{discard=true;Close();});
        DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);
        var bottom=new DockPanel();
        var theme=ButtonFor(UiTheme.ToggleText,UiTheme.Toggle);
        theme.Padding=new Thickness(7,2,7,2);theme.Margin=new Thickness(6,2,6,2);
        DockPanel.SetDock(theme,Dock.Right);bottom.Children.Add(theme);bottom.Children.Add(status);
        DockPanel.SetDock(bottom,Dock.Bottom);body.Children.Add(bottom);
        void PaletteChanged()
        {
            theme.Content=UiTheme.ToggleText;
            cached=null;Queue();
        }
        UiTheme.Changed+=PaletteChanged;
        // This header belongs to the window. Changing a tool rebuilds only the
        // scrolling inspector, including when Wireways opens its own form.
        var sidebar=new DockPanel{Width=310,Background=UiTheme.Paper};
        StudyUi.DockAt(sidebar,PowerHeader(),Dock.Top);
        scroll.Content=pane;scroll.Background=UiTheme.Paper;
        sidebar.Children.Add(scroll);
        DockPanel.SetDock(sidebar,Dock.Right);body.Children.Add(sidebar);
        stage.Children.Add(viewport);stage.Children.Add(marks);
        body.Children.Add(stage);Content=body;
        Closed+=(_,_)=>{
            UiTheme.Changed-=PaletteChanged;
            closed=true;PauseTime();lidTimer.Stop();
#if !WINDOWS
            pixels?.Dispose();
#endif
        };
        SetupEvents();SetupPower();
        bool initial=true;
        stage.SizeChanged+=(_,_)=>{
#if WINDOWS
            session.Width=(float)stage.ActualWidth;session.Height=(float)stage.ActualHeight;
#else
            session.Width=(float)stage.Bounds.Width;session.Height=(float)stage.Bounds.Height;
#endif
            if(WorldWidth<2||WorldHeight<2)return;
            if(initial){initial=false;session.Fit();}
            Queue();
        };
        if(Board.Parts.Length==0)library=DeviceKind.Inverter;
        else if((Board.Parts.FirstOrDefault(HousePanel.IsPanel) ?? Board.Parts.FirstOrDefault(p=>p.Spec.Style=="metered-box") ??
                 Board.Parts.FirstOrDefault(p=>p.Model=="inv-eg4-6000xp")) is BoardPart first)session.Select(first.Id);
        powerPage=showPower || Board.Energy!=null;
        if(powerPage){library=null;session.Select(0);}
        Refresh();
    }
    void Finish(bool remove)
    {
        if(!remove && Board.Issue() is string issue){status.Text=issue;return;}
        Removed=remove;apply=true;Close();
    }
    void Inspect()
    {
        editingInverter=0;powerPage=false;library=null;boardPage=false;Refresh();
    }
    void History(bool redo){PauseTime();session.History(redo);if(powerPage)Refresh();else Inspect();}
    void Refresh(bool geometry=true)
    {
        if(geometry)cached=null;
        meterRows.Clear();devicePower=null;refreshAir=null;refreshHouse=null;refreshInverter=null;
        if(boardPage || powerPage || library.HasValue || session.Selection!=editingInverter)editingInverter=0;
        example.IsEnabled=Board.Parts.Length==0;
        pane.Children.Clear();
#if WINDOWS
        if(!keepScroll)scroll.ScrollToTop();
#else
        if(!keepScroll)scroll.Offset=default;
#endif
        ReadPower();
        keepScroll=false;
        TraceControls();
        if(powerPage)PowerPane();
        else if(boardPage)BoardSettings();
        else if(library.HasValue)Library(library.Value);
        else if(editingInverter!=0 && session.Selected is BoardPart editing)InverterSettings(editing);
        else if(session.Selected is BoardPart d)DevicePane(d);
        else CablePane();
        Say();
        Queue();
    }
    void Say()=>status.Text=string.IsNullOrWhiteSpace(session.Message)?
        (powerPage?"Pause or run the simulation in any tab. Click a switch on the board or use the list. Choose a device and press F for a close-up.":Tip):session.Message;
    void Guard(Action run)
    {
        try{run();}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or IOException or FormatException or System.ComponentModel.Win32Exception)
        {status.Text=ex.Message;}
    }
    Button ButtonFor(string text,Action click)
    {
        var b=new Button{Content=text,FontSize=13,Margin=new Thickness(1),Padding=new Thickness(8,5,8,5),
            HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.Click+=(_,_)=>Guard(click);
        return b;
    }
    void ButtonRow(string text,Action click)=>pane.Children.Add(ButtonFor(text,click));
    void Pair(string left,Action a,string right,Action b)
    {
        var row=new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition());
        var end=ButtonFor(right,b);Grid.SetColumn(end,1);
        row.Children.Add(ButtonFor(left,a));row.Children.Add(end);pane.Children.Add(row);
    }
    static TextBlock Caption(string label,bool strong=false)=>new(){Text=label,TextWrapping=TextWrapping.Wrap,
        Foreground=strong?UiTheme.Ink:UiTheme.Muted,FontSize=strong?14:12.5,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
        Margin=new Thickness(2,strong?9:4,2,5)};
    void Heading(string text)=>pane.Children.Add(Caption(text,true));
    void Note(string text)=>pane.Children.Add(Caption(text));
    TextBox Entry(string label,string value)
    {
        var line=new DockPanel();
        var box=new TextBox{Text=value,Width=119,Margin=new Thickness(2),Padding=new Thickness(6,4,6,4)};
        DockPanel.SetDock(box,Dock.Right);line.Children.Add(box);
        var title=Caption(label);title.VerticalAlignment=VerticalAlignment.Center;
        line.Children.Add(title);pane.Children.Add(line);return box;
    }
    static float Number(TextBox box,float min=-3000,float max=3000)
    {
        if((float.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var value) ||
            float.TryParse(box.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out value)) &&
            float.IsFinite(value)&&value>=min&&value<=max)return value;
        throw new FormatException($"Use a value from {min} to {max}.");
    }
    ComboBox Choice(string[] names,int index)
    {
        var choice=new ComboBox{ItemsSource=names,SelectedIndex=index,Margin=new Thickness(2),
            HorizontalAlignment=HorizontalAlignment.Stretch,MaxDropDownHeight=330,FontSize=13};
        pane.Children.Add(choice);
        return choice;
    }
    void Description(DeviceSpec spec,bool title=true)
    {
        if(title)Heading(spec.Brand+"  "+spec.Model);
        Note($"{spec.WidthMm:0.#} × {spec.HeightMm:0.#} × {spec.DepthMm:0.#} mm   ·   W × H × D"+(spec.Estimated?"   ·   Estimated":""));
        Note(spec.Specs);
        Note(spec.Notes);
        static void Visit(string url)
        {
            if(Uri.TryCreate(url,UriKind.Absolute,out var abs) && abs.Scheme=="https")
                Process.Start(new ProcessStartInfo(abs.AbsoluteUri){UseShellExecute=true});
        }
        if(!string.IsNullOrWhiteSpace(spec.Source))
        {
            if(!string.IsNullOrWhiteSpace(spec.Photo))Pair("Reference",()=>Visit(spec.Source),"Photo",()=>Visit(spec.Photo!));
            else ButtonRow("Open source reference",()=>Visit(spec.Source));
        }
        Note("Illustrative geometry and terminals. This sandbox does not test real wiring safety or ratings.");
    }
    static string CategoryName(DeviceKind kind)=>kind switch {
        DeviceKind.Feed=>"Combiners & feeds",DeviceKind.Battery=>"Batteries",DeviceKind.BatteryRack=>"Racks",_=>kind+"s"};
    void Library(DeviceKind kind)
    {
        Heading(serviceOnly?"House & RV panels":CategoryName(kind));
        if(serviceOnly)Note("Build a 30-space house panel and link wall outlets to its circuits. The home sidecar and RV box have four fixed outlets each.");
        if(serviceOnly && Board.Parts.Length==0)ButtonRow("Try House panel practice",OpenHousePractice);
        var query=Entry("Search",search);
        var results=Caption("");
        pane.Children.Add(results);
        var list=new ListBox{Height=serviceOnly?226:185,FontSize=12.5,Margin=new Thickness(1)};
        pane.Children.Add(list);
        int cut=pane.Children.Count;
        DeviceSpec[] matches=[];
        void SelectModel()
        {
            // Avalonia can deliver a queued selection or text change from the
            // previous category after we have already rebuilt the inspector.
            if(!pane.Children.Contains(list))return;
            while(pane.Children.Count>cut)pane.Children.RemoveAt(cut);
            if(list.SelectedIndex<0 || list.SelectedIndex>=matches.Length)return;
            var model=matches[list.SelectedIndex];
            ComboBox? template=null,feed=null;
            if(model.Ports.Length==0 && kind==DeviceKind.Inverter)
            {
                Note("Terminal map unknown. Choose an optional simulated layout.");
                template=Choice(EquipmentCatalog.Templates,0);
            }
            if(model.Id=="string")feed=FeedChoice(0);
            ButtonRow("Add to board",()=>{
                int start=feed!=null && feed.SelectedIndex>0?session.Strings[feed.SelectedIndex-1].Start:0;
                if(session.Add(model,Math.Max(0,template?.SelectedIndex??0),start)){session.Fit(model.Id==HousePanel.Id);Inspect();}
                else Say();
            });
            Description(model);
        }
        list.SelectionChanged+=(_,_)=>SelectModel();
        void Filter()
        {
            if(!pane.Children.Contains(list))return;
            search=query.Text?.Trim()??"";
            var words=search.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            matches=EquipmentCatalog.All.Where(m=>m.Kind==kind && m.Id is not ("combiner-4" or "combiner-6") && (!serviceOnly || PlugFit.Service(m) || HousePanel.IsHouse(m)) && words.All(term=>
                (m.Brand+" "+m.Model+" "+m.Specs).Contains(term,StringComparison.OrdinalIgnoreCase))).ToArray();
            results.Text=$"{matches.Length:N0} matches";
            list.ItemsSource=matches.Select(d=>d.Brand+"   "+d.Model).ToArray();
            list.SelectedIndex=matches.Length==0?-1:0;
            SelectModel();
        }
        query.TextChanged+=(_,_)=>Filter();Filter();
        if(!serviceOnly && Board.Parts.Length==0)Note("Use EG4 practice for a board with seven movable parts. The cables are yours to add.");
    }
    ComboBox FeedChoice(int start)
    {
        Note("Invisible route from roof to board");
        return Choice(["Unassigned",..session.Strings.Select(s=>s.Label)],session.Strings.FindIndex(s=>s.Start==start)+1);
    }
    void WirewayForm(BoardPart? part)
    {
        bool vertical=part?.Model[4]=='V';
        var spec=part?.Spec;
        Heading(part==null?"New wireway":"Wireway size");
        Note("Drag a cable onto an open channel, or select the cable and choose Route via. Both ends need clearance.");
        var axis=Choice(["Horizontal","Vertical"],vertical?1:0);
        var width=Entry("Width (mm)",(spec==null?50.8f:vertical?spec.WidthMm:spec.HeightMm).ToString("0.###"));
        var depth=Entry("Depth (mm)",(spec?.DepthMm??50.8f).ToString("0.###"));
        var length=Entry("Length (mm)",(spec==null?400:vertical?spec.HeightMm:spec.WidthMm).ToString("0.###"));
        void Preset(float mm){width.Text=depth.Text=mm.ToString();}
        Pair("2 × 2 in",()=>Preset(50.8f),"4 × 4 in",()=>Preset(101.6f));
        Note("Custom section 20–600 mm, length 50–5000 mm. Dimensions describe the outer envelope.");
        ButtonRow(part==null?"Add wireway":"Resize wireway",()=>{
            string key=Wireways.Key(axis.SelectedIndex==1,Number(width,20,600),Number(depth,20,600),Number(length,50,5000));
            if(part==null)
            {
                if(!session.Add(Wireways.Spec(key))){Say();return;}
                session.Fit();
            }
            else if(!session.Commit(Board.Replace(part with {Model=key}))){Say();return;}
            Inspect();
        });
    }
    void DevicePane(BoardPart part)
    {
        var spec=part.Spec;
        Heading($"#{part.Id}   {spec.Brand} {spec.Model}");
        if(part.Model is "load" or "ac-load")
            Note(part.Model=="load"?"Simulated split-phase demand · 1,200 W":"Simulated single-phase demand · 600 W");
        void Update(BoardPart value){session.Commit(Board.Replace(value));Refresh();}
        if(spec.Kind!=DeviceKind.BatteryRack){
            bool cord=spec.Kind==DeviceKind.Appliance;
            if(spec.Style is "dhm1b" or "wall-outlet")ButtonRow("Focus",()=>{session.Fit(true);Queue();});
            else if(HousePanel.IsPanel(part))HouseCover(part);
            else Pair(cord?(part.Open?"Hide plug":"Show plug"):part.Open?"Close cover":"Open cover",()=>ToggleCover(part),"Focus",()=>{session.Fit(true);Queue();});
        }
        else ButtonRow("Focus",()=>{session.Fit(true);Queue();});
        SwitchPanel(part);
        if(spec.Style is "pv-box" or "combiner")
        {
            void ChangeCount(int n)
            {
                if(!session.ResizeCombiner(n)){Say();return;}
                session.Fit(true);Inspect();
            }
            Pair("4 strings",()=>ChangeCount(4),"6 strings",()=>ChangeCount(6));
            Note("Existing leads stay on their input numbers. Use the side latch to open the cabinet.");
        }
        if(part.Model=="string")
        {
            Note(session.Feed(part));
            var feed=FeedChoice(part.StringStart);
            ButtonRow("Assign string",()=>Update(part with {StringStart=feed.SelectedIndex>0?session.Strings[feed.SelectedIndex-1].Start:0}));
            Note("Only the local leads are drawn. Choose one foot under Cables for a short tail.");
        }
        var x=Entry("Across (m)",part.X.ToString("0.####"));
        var y=Entry("Up (m)",part.Y.ToString("0.####"));
        Pair("Move",()=>Update(BatteryBays.Place(Board,part with {X=Number(x),Y=Number(y)})),"Remove",()=>{session.Delete();Inspect();});
        if(spec.Style=="wireway")
        {
            WirewayForm(part);
            foreach(var (wire,i) in Board.Wires.Select((w,i)=>(w,i)).Where(k=>Math.Abs(k.w.Way)==part.Id))
                ButtonRow($"Cable {i+1}  ·  {wire.From.Name}",()=>{session.SelectWire(i);Inspect();});
        }
        else if((part.Open || spec.Style is "dhm1b" or "pv-box" or "wall-outlet") &&
            (!HousePanel.IsPanel(part) || part.Interior) && spec.Kind!=DeviceKind.BatteryRack)
        {
            Heading("Terminals");
            foreach(string name in spec.Ports)
            {
                var pin=new Jack(part.Id,name);
                var wire=Board.At(pin);
                var remote=wire==null?null:wire.From==pin?wire.To:wire.From;
                string label=wire==null?"free":remote is Jack tip?$"#{tip.Device} {tip.Name}":"loose";
                var title=PlugFit.Label(part,name);
                if(wire==null)Note(title+"    ·    "+label);
                else ButtonRow(title+"  →  "+label,()=>{session.SelectWire(Array.IndexOf(Board.Wires,wire));Inspect();});
            }
            if(spec.Ports.Length==0)Note("No documented pin map. Add a simulated layout from Inverters.");
        }
        Description(spec,false);
    }
    void CablePane()
    {
        int index=session.Wire;
        var current=index>=0?Board.Wires[index]:null;
        Heading(current==null?"New cable":$"Cable {index+1}   ·   {Project.PolylineLength(Board.Path(current)):0.000} m");
        Note("Drag appliance plugs to outlets. Drag between open terminals. Drop on empty space to park a loose end. Drag the jacket to shape a bend. Scroll during a drag to change depth.");
        if(current!=null && Board.Cord(current) is string family)
            Note($"{family} cord  ·  {Board.Jacket(current)*2000:0.#} mm illustrated outer diameter. Jacket size follows the plug family and conductor setting. No ampacity calculation.");
        var area=Entry("Conductor (mm²)",session.Area.ToString("0.###"));
        var choice=Choice(BoardSession.Sizes,Array.IndexOf(BoardSession.Gauges,session.Area));
        choice.SelectionChanged+=(_,_)=>{
            if(choice.SelectedIndex>=0)area.Text=BoardSession.Gauges[choice.SelectedIndex].ToString("0.###");
        };
        var limit=Entry("Cut length (m)",session.Limit.ToString("0.####"));
        Note("0 uses the routed length. Jacket thickness is illustrative.");
        Pair("Auto length",()=>limit.Text="0","One foot",()=>limit.Text="0.3048");
        ButtonRow(current==null?"Set new cable":"Apply to cable",()=>{
            float newArea=Number(area,.1f,500);
            session.Limit=Number(limit,0,500);
            session.Area=newArea;
            if(current!=null)session.ChangeWire();
            else session.Message=$"New leads · {session.Area} mm² · "+(session.Limit==0?"auto length":$"{session.Limit} m");
            Refresh();
        });
        if(current!=null)
        {
            var ways=Board.Parts.Where(p=>p.Spec.Style=="wireway").ToList();
            if(ways.Count>0)
            {
                Heading("Route via");
                var via=Choice(["Outside channels",..ways.Select(p=>$"#{p.Id}   {p.Spec.Model}")],
                    ways.FindIndex(p=>p.Id==Math.Abs(current.Way))+1);
                ButtonRow("Update route",()=>{session.RouteVia(via.SelectedIndex>0?ways[via.SelectedIndex-1].Id:0);Refresh();});
                Note("The cable enters one end and leaves the other. Open the cover to see inside.");
            }
            else Note("Use Wireways to add a covered channel.");
            Pair("Clear bends",()=>{session.Straighten();Refresh();},"Remove",()=>{session.Delete();Refresh();});
        }
        Heading($"Local cables   ·   {Board.Wires.Length}");
        foreach(var (wire,i) in Board.Wires.Select((w,i)=>(w,i)))
        {
            var dest=wire.To is Jack to?$"#{to.Device} {to.Name}":"free";
            ButtonRow($"#{wire.From.Device} {wire.From.Name}  →  {dest}",()=>{session.SelectWire(i);Inspect();});
        }
        Note("Right-click a cable to remove it. Undo restores it. Connections illustrate terminal roles only.");
        Heading("Equipment");
        foreach(var p in Board.Parts)
            ButtonRow($"#{p.Id}  {p.Spec.Model}",()=>{session.Select(p.Id);Inspect();});
    }
    void BoardSettings()
    {
        Heading("Mounting board");
        var m=Board.Mount;
        var width=Entry("Width (m)",m.Width.ToString("0.###"));
        var height=Entry("Height (m)",m.Height.ToString("0.###"));
        var roofs=session.Site.Roofs;
        var surface=Choice(["Free position",..roofs.Select(r=>$"Roof {r.Id}  ·  {r.Style}")],roofs.FindIndex(r=>r.Id==m.RoofId)+1);
        var edge=Choice([], -1);
        void Options()
        {
            int i=surface.SelectedIndex-1;
            int count=i<0?0:BoardMount.Perimeter(roofs[i]).Count;
            edge.ItemsSource=Enumerable.Range(1,count).Select(n=>$"Edge {n}").ToArray();
            edge.IsEnabled=count!=0;
            edge.SelectedIndex=count>0?m.Edge%count:-1;
        }
        surface.SelectionChanged+=(_,_)=>Options();Options();
        Note("A roof snaps the board just below its edge. Free position uses the coordinates below.");
        var east=Entry("East (m)",m.East.ToString());
        var up=Entry("Centre height (m)",m.Level.ToString());
        var south=Entry("South (m)",m.South.ToString());
        var heading=Entry("Facing (°)",m.Heading.ToString());
        ButtonRow("Update board",()=>{
            var changed=new BoardMount(Number(width,.1f,50),Number(height,.1f,50),Number(east),Number(up,0,3000),
                Number(south),Number(heading,0,360),surface.SelectedIndex>0?roofs[surface.SelectedIndex-1].Id:0,Math.Max(0,edge.SelectedIndex));
            if(session.Commit(Board with {Mount=changed})){session.Fit();Refresh();}else Say();
        });
        Note("Choose Apply to return to the site. Save the project to keep the board. Older editors cannot open projects containing equipment.");
        if(Board.Parts.Length==0)ButtonRow("Remove empty board from site",()=>Finish(true));
    }
}
