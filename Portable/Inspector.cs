using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;

namespace SolarEditor;

internal sealed partial class PortableWindow : Window
{
    int inspectorRevision;
    void BuildInspector()
    {
        inspectorRevision++;
        inspector.Children.Clear();
        inspector.Spacing=5;
        if(mode!="select")
        {
            string action=mode switch {
                "rack"=>"Placing racks", "panel"=>"Placing bare panels", "mid"=>"Adding mid clamps",
                "end"=>"Adding ends or bolts", "seat"=>"Seating hardware", "remove"=>"Removing hardware",
                "wire"=>"Connecting leads", _=>mode };
            IRow(IText(action,true),IButton("Done",()=>Begin("select")));
        }
        switch(tool)
        {
            case Tool.Site: InspectorSite(); break;
            case Tool.Mounts: InspectorMounts(); break;
            case Tool.Panels: InspectorPanels(); break;
            case Tool.Wiring: InspectorWiring(); break;
            case Tool.Sun: InspectorSun(); break;
            case Tool.Stats: InspectorStats(); break;
        }
    }

    void IAdd(Control control)=>inspector.Children.Add(control);
    static TextBlock IText(string text,bool strong=false)=>new(){
        Text=text,FontSize=strong?14:12.5,FontWeight=strong?FontWeight.SemiBold:FontWeight.Normal,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,
        Foreground=strong?Brushes.Black:Brushes.DimGray,Margin=new Thickness(0,strong?6:1,0,2)
    };
    void ITitle(string text)=>IAdd(IText(text,true));
    void INote(string text)=>IAdd(IText(text));
    Button IButton(string text,Action? action=null)
    {
        var b=new Button{Content=text,HorizontalAlignment=HorizontalAlignment.Stretch,
            HorizontalContentAlignment=HorizontalAlignment.Center,FontSize=13,Padding=new Thickness(5,5)};
        if(action!=null)b.Click+=(_,_)=>{try{action();}catch(Exception error){Notice(error.Message);}};
        return b;
    }
    void IRow(Control a,Control b,string widths="*,*")
    {
        var row=new Grid{ColumnDefinitions=new ColumnDefinitions(widths)};
        a.Margin=new Thickness(0,0,3,0);
        b.Margin=new Thickness(3,0,0,0);
        row.Children.Add(a);Grid.SetColumn(b,1);row.Children.Add(b);IAdd(row);
    }
    static ComboBox IList(string[] items,int index)=>new(){
        ItemsSource=items,SelectedIndex=index,FontSize=13,HorizontalAlignment=HorizontalAlignment.Stretch,
        MaxDropDownHeight=320
    };
    static string INum(float n)=>n.ToString("G",CultureInfo.InvariantCulture);
    TextBox IField(string label,string value)
    {
        var box=new TextBox{Text=value,Tag=label,FontSize=13,Padding=new Thickness(7,4)};
        IRow(IText(label),box,"*,112");
        return box;
    }
    TextBox IField(string label,float value)=>IField(label,INum(value));
    static float IRead(TextBox box,float min,float max)
    {
        if((float.TryParse(box.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n) ||
            float.TryParse(box.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out n)) &&
            float.IsFinite(n) && n>=min && n<=max)return n;
        box.Focus();box.SelectAll();
        throw new InvalidOperationException($"Enter {min} to {max} for {box.Tag}.");
    }
    void IChangeUnit(Unit u)
    {
        Edit(()=>{
            project.Units[project.Units.FindIndex(old=>old.Id==u.Id)]=u;
            module=u.Module;landscape=u.Landscape;
            if(u.HasMount)rack=u.Mount;
            mode="select";
        });
    }
    void IPosition(Unit u)
    {
        ITitle("Position on face");
        var x=IField("Across (m)",u.X);
        var y=IField("Down (m)",u.Y);
        IRow(IButton("Move",()=>{
            if(u.Locked){Notice("Unlock this item before moving it.");return;}
            IChangeUnit(u with {X=IRead(x,-3000,3000),Y=IRead(y,-3000,3000)});
        }),IButton(u.Locked?"Unlock":"Lock",()=>IChangeUnit(u with {Locked=!u.Locked})));
        IAdd(IButton(u.Empty?"Delete rack":u.HasMount?"Delete panel and rack":"Delete panel",DeleteSelected));
    }

    void IActivate(Roof r,int face=0)
    {
        roofId=r.Id;side=face;selected=0;mode="select";
        rack=MountFit.FirstMatch(r)??rack;
    }
    void InspectorSite()
    {
        ITitle("Add a surface");
        var types=Enum.GetValues<RoofStyle>();
        var presets=RegionalRoofs.All;
        var picker=IList(types.Select(t=>t==RoofStyle.Outline?"L-shaped outline":t.ToString())
            .Concat(presets.Select(p=>$"{p.Place} · {p.Title}")).ToArray(),0);
        IAdd(picker);
        var example=IText("");example.IsVisible=false;IAdd(example);
        picker.SelectionChanged+=(_,_)=>{
            int n=picker.SelectedIndex-types.Length;
            example.IsVisible=n>=0;
            if(n>=0)example.Text=presets[n].Note;
        };
        IRow(IButton("Add surface",()=>{
            int n=picker.SelectedIndex;
            int id=Next(project.Roofs.Select(r=>r.Id));
            var fresh=n<types.Length?Roof.Create(id,types[n]):presets[n-types.Length].Template with {Id=id};
            static float Radius(Roof item)=>MathF.Sqrt(item.Width*item.Width+item.Depth*item.Depth)/2;
            if(project.Roofs.Count!=0)fresh=fresh with {X=project.Roofs.Max(r=>r.X+Radius(r))+Radius(fresh)+1};
            Edit(()=>{project.Roofs.Add(fresh);IActivate(fresh);});
            FitAll();
        }),IButton("Fit scene",FitAll));
        if(project.Roofs.Count==0)return;
        ITitle("Active surface");
        var surfaces=project.Roofs.ToArray();
        var active=Active??surfaces[0];
        var list=IList(surfaces.Select(r=>$"#{r.Id}  {r.Style}   ·   {r.Width:0.##} × {r.Depth:0.##} m").ToArray(),
            Array.FindIndex(surfaces,r=>r.Id==active.Id));
        IAdd(list);
        list.SelectionChanged+=(_,_)=>{
            if(list.SelectedIndex<0)return;
            IActivate(surfaces[list.SelectedIndex]);Refresh();
        };
        var faces=active.Faces().ToArray();
        if(faces.Length>1)
        {
            var view=IList(faces.Select(f=>$"Face {f.Index+1}   ·   {f.W:0.##} × {f.H:0.##} m").ToArray(),
                Math.Clamp(side,0,faces.Length-1));
            IAdd(view);
            view.SelectionChanged+=(_,_)=>{
                if(view.SelectedIndex<0)return;
                IActivate(active,view.SelectedIndex);Refresh();
            };
        }
        var width=IField("Width (m)",active.Width);
        var depth=IField("Depth (m)",active.Depth);
        var height=IField("Height (m)",active.Height);
        var pitch=active.Style is RoofStyle.Balcony or RoofStyle.Flat or RoofStyle.Ground?null:IField("Pitch (°)",active.Pitch);
        var heading=IField("Heading (°)",active.Heading);
        var east=IField("East (m)",active.X);
        var south=IField("South (m)",active.Z);
        var materials=Enum.GetValues<Finish>().OrderBy(f=>RoofCover.For(f).Group).ThenBy(f=>RoofCover.For(f).Name).ToArray();
        var cover=IList(materials.Select(f=>RoofCover.For(f).Name).ToArray(),Array.IndexOf(materials,active.Finish));
        TextBox? layer=null;
        if(active.IsRoof)
        {
            ITitle("Covering");IAdd(cover);
            layer=IField("Thickness (mm)",active.Thickness*1000);
            var note=IText(active.Cover.Note);IAdd(note);
            cover.SelectionChanged+=(_,_)=>{
                if(cover.SelectedIndex<0)return;
                var value=RoofCover.For(materials[cover.SelectedIndex]);
                layer.Text=INum(value.LayerMm);note.Text=value.Note;
            };
        }
        IAdd(IButton("Apply surface",()=>{
            var change=active with {
                Width=IRead(width,.5f,500),Depth=IRead(depth,.5f,500),Height=IRead(height,0,500),
                Pitch=pitch==null?0:IRead(pitch,0,80),Heading=IRead(heading,0,360),
                X=IRead(east,-10000,10000),Z=IRead(south,-10000,10000),
                Finish=materials[cover.SelectedIndex],Thickness=layer==null?active.Thickness:IRead(layer,.1f,3000)/1000
            };
            Edit(()=>{project.Roofs[project.Roofs.IndexOf(active)]=change;IActivate(change,side);});
        }));
        if(active.Style==RoofStyle.Carport)
        {
            ITitle("Carport frame");
            var frame=active.Frame??new Carport();
            var supports=IList(["Center T","Center Y","Edge posts"],(int)frame.Layout);IAdd(supports);
            var stall=IField("Stall width (m)",frame.StallWidth);
            var two=new CheckBox{Content="Double stalls",IsChecked=frame.DoubleStalls};IAdd(two);
            IAdd(IButton("Apply frame",()=>{
                var changed=frame with {Layout=(ColumnLayout)supports.SelectedIndex,StallWidth=IRead(stall,.5f,20),DoubleStalls=two.IsChecked==true};
                Edit(()=>project.Roofs[project.Roofs.IndexOf(active)]=active with {Frame=changed});
            }));
        }
        IRow(IButton("Mounts",()=>Switch(Tool.Mounts)),IButton("Panels",()=>Switch(Tool.Panels)));
        if(!project.Units.Any(u=>u.RoofId==active.Id))
            IAdd(IButton("Delete empty surface",DeleteSelected));
    }

    void InspectorMounts()
    {
        if(Active is not Roof roof){IAdd(IButton("Add a surface",()=>Switch(Tool.Site)));return;}
        var unit=Selected;
        ITitle(unit==null?"Mounts":$"Mount for #{unit.Id}");
        INote($"#{roof.Id}   ·   {roof.SurfaceName}");
        var all=MountFit.Options(roof);
        var choices=all.Where(o=>o.Reason==null).ToArray();
        if(choices.Length==0)
        {
            INote(MountFit.NoMatch(roof));
            IAdd(IButton("Edit surface",()=>Switch(Tool.Site)));
            if(unit!=null)IPosition(unit);
            return;
        }
        int index=Math.Max(0,Array.FindIndex(choices,o=>o.Mount.Type==rack.Type));
        var edit=rack.Type==choices[index].Mount.Type && MountFit.Issue(roof,rack)==null?rack:choices[index].Mount;
        var mounts=IList(choices.Select(o=>o.Name).ToArray(),index);IAdd(mounts);
        mounts.SelectionChanged+=(_,_)=>{
            if(mounts.SelectedIndex<0)return;
            rack=choices[mounts.SelectedIndex].Mount;mode="select";BuildInspector();
        };
        INote($"{choices.Length} compatible {(choices.Length==1?"preset":"presets")}   ·   {ClampHardware.SystemOf(edit.Type).Label()}");
        var lift=IField("Edge clearance (m)",edit.Lift);
        var tilt=IField("Tilt (°)",edit.Tilt);
        var range=MountFit.Angles(edit.Type);
        if(MountFit.Adjustable(edit.Type))INote($"{range.Low}° to {range.High}° in {range.Step}° steps");
        var span=IField("Foot span (%)",MathF.Round(edit.Span*100,4));
        var rows=IField("Rail spacing (%)",MathF.Round(edit.RailGap*100,4));
        var fw=IField("Base width (mm)",edit.FootWidth*1000);
        var fl=IField("Base length (mm)",edit.FootLength*1000);
        var bolt=edit.Drilled?IField("Bolt length (mm)",edit.Bolt*1000):null;
        var bore=edit.Drilled?IField("Hole depth (mm)",edit.Depth*1000):null;
        TextBox? length=null,offset=null,stock=null;
        if(Extrusion.Allowed(edit.Type))
        {
            ITitle("Rail extrusion");
            var cut=edit.Rail??new Extrusion();
            length=IField("Length (m)",cut.Length);
            offset=IField("Offset (m)",cut.Offset);
            stock=IField("Stock length (m)",cut.Stock);
            INote("Use 0 for automatic length or continuous stock. Positive offsets shift right.");
        }
        Rack ReadMount()
        {
            var value=edit with {Lift=IRead(lift,0,10),Tilt=IRead(tilt,range.Low,range.High),
                Span=IRead(span,.01f,100)/100,RailGap=IRead(rows,.01f,100)/100,
                FootWidth=IRead(fw,1,3000)/1000,FootLength=IRead(fl,1,3000)/1000,
                Bolt=bolt==null?edit.Bolt:IRead(bolt,1,2000)/1000,Depth=bore==null?edit.Depth:IRead(bore,0,10000)/1000};
            if(length!=null)
            {
                var cut=new Extrusion(IRead(length,0,500),IRead(offset!,-250,250),IRead(stock!,0,500),edit.Rail?.LeadIn??0);
                if(cut.Length is >0 and <.05f || cut.Stock is >0 and <.05f)
                    throw new InvalidOperationException("Use at least 0.05 m for a cut or stock length.");
                value=value with {Rail=cut.Length==0 && cut.Offset==0 && cut.Stock==0?null:cut};
            }
            if(MountFit.Issue(roof,value) is string issue)throw new InvalidOperationException(issue);
            return value;
        }
        if(unit!=null)
        {
            IAdd(IButton(unit.HasMount?"Apply to rack":"Attach mount",()=>IChangeUnit(unit with {Mount=ReadMount(),HasMount=true})));
            if(unit.HasMount && unit.Mount.Type==edit.Type && length!=null)
            {
                var row=Extrusion.Row(project,unit);
                if(row.Length>1)
                {
                    var combined=Extrusion.Combined(row);
                    INote($"Aligned row   ·   {row.Length} racks   ·   {Extrusion.Span(row):0.###} m span");
                    var total=IField("Whole row (m)",combined?.Length??Extrusion.Span(row));
                    var shift=IField("Row offset (m)",combined?.Offset??0);
                    IAdd(IButton("Apply row with stock length",()=>{
                        var spec=new Extrusion(IRead(total,.05f,500),IRead(shift,-250,250),IRead(stock!,0,500));
                        Edit(()=>{Extrusion.Apply(project,row,spec);rack=project.Units.First(u=>u.Id==unit.Id).Mount;});
                    }));
                }
            }
        }
        IAdd(IButton("Place empty rack",()=>{
            var spec=ReadMount();
            rack=spec.Rail==null?spec:spec with {Rail=spec.Rail with {LeadIn=0}};
            selected=0;Begin("rack");
        }));
        if(unit is {Empty:true})IAdd(IButton("Choose panel for rack",()=>Switch(Tool.Panels)));
        ITitle("Panel clamps");
        INote($"{project.Clamps.Count} placed   ·   {project.Clamps.Count(c=>!c.Seated)} loose");
        IRow(IButton("T / mid",()=>Begin("mid")),IButton("End / bolt",()=>Begin("end")));
        IRow(IButton("Seat",()=>Begin("seat")),IButton("Remove",()=>Begin("remove")));
        INote("Place a mid clamp between two frames or an end clamp beside one. Use End / bolt for fixed holes.");
        if(unit!=null)IPosition(unit);
    }
}
