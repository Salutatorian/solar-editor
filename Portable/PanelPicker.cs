using Avalonia.Controls;

namespace SolarEditor;

internal sealed partial class PortableWindow
{
    string inspectorQuery="";
    void InspectorPanels()
    {
        var unit=Selected;
        ITitle(unit==null?"Panel catalog":unit.Empty?$"Fit rack #{unit.Id}":$"Panel #{unit.Id}");
        var query=new TextBox{Text=inspectorQuery,Watermark="Brand, model, technology or watts",FontSize=13};
        var results=new ListBox{Height=116,FontSize=12};
        var count=IText("");
        IAdd(query);IAdd(count);IAdd(results);
        var source=unit?.Module??module;
        var title=IText(source.Name,true);
        var detail=IText("");
        IAdd(title);IAdd(detail);
        var orientation=IList(["Portrait","Landscape"],(unit?.Landscape??landscape)?1:0);
        IAdd(orientation);
        var watts=IField("Rated power (W)",source.Watts);
        var volts=IField("Voltage at MPP (V)",source.Volts);
        var width=IField("Width (m)",source.Width);
        var height=IField("Length (m)",source.Height);
        var depth=IField("Frame (mm)",source.FrameMm??44);
        ITitle("Rear connections");
        var plus=IField("Positive lead (m)",source.LengthOf(true));
        var minus=IField("Negative lead (m)",source.LengthOf(false));
        var boxes=IList(["1 junction box","2 junction boxes","3 junction boxes","4 edge boxes"],2);
        var polarity=IList(["Positive left · rear","Positive right · rear","Unknown · simulate left","Positive bottom · edge"],2);
        IAdd(boxes);IAdd(polarity);
        var rear=IText("");IAdd(rear);
        void Show(Module spec)
        {
            source=spec;
            title.Text=spec.Name;
            detail.Text=spec.Tech+(spec.Estimated?"   ·   Estimated dimensions":"")+
                (spec.FrameMm==null?"   ·   44 mm assumed":"");
            watts.Text=INum(spec.Watts);volts.Text=INum(spec.Volts);
            width.Text=INum(spec.Width);height.Text=INum(spec.Height);depth.Text=INum(spec.FrameMm??44);
            plus.Text=INum(spec.LengthOf(true));minus.Text=INum(spec.LengthOf(false));
            boxes.SelectedIndex=(spec.Rear?.Boxes??3)-1;
            polarity.SelectedIndex=spec.RearData.EdgeGroup?3:spec.Rear?.Side=="R"?1:spec.Rear?.Side=="L"?0:2;
            rear.Text=spec.RearData.Description;
        }
        boxes.SelectionChanged+=(_,_)=>{
            polarity.IsEnabled=boxes.SelectedIndex!=3;
            if(!polarity.IsEnabled)polarity.SelectedIndex=3;
            else if(polarity.SelectedIndex==3)polarity.SelectedIndex=2;
        };
        Show(source);
        Module[] matches=[];
        void Filter()
        {
            inspectorQuery=query.Text??"";
            var tokens=inspectorQuery.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            bool Match(Module m)=>tokens.All(t=>m.Name.Contains(t,StringComparison.OrdinalIgnoreCase) ||
                m.Brand.Contains(t,StringComparison.OrdinalIgnoreCase) || m.Tech.Contains(t,StringComparison.OrdinalIgnoreCase) ||
                INum(m.Watts).Equals(t.TrimEnd('w','W'),StringComparison.OrdinalIgnoreCase));
            matches=Module.Catalog.Where(Match).Take(151).ToArray();
            results.SelectedIndex=-1;
            results.ItemsSource=matches.Take(150).Select(m=>$"{m.Watts:0.#} W   ·   {m.Name}").ToArray();
            count.Text=matches.Length>150?$"First 150 shown   ·   {Module.Catalog.Count:N0} in catalog":$"{matches.Length} matching models";
        }
        results.SelectionChanged+=(_,_)=>{
            int i=results.SelectedIndex;
            if(i>=0 && i<matches.Length)Show(matches[i]);
        };
        query.TextChanged+=(_,_)=>Filter();
        Filter();
        IAdd(IButton("Use custom defaults",()=>{results.SelectedIndex=-1;Show(Module.Default);}));
        Module ReadPanel()
        {
            int n=boxes.SelectedIndex+1;
            if(n!=4 && polarity.SelectedIndex==3)throw new InvalidOperationException("Bottom polarity needs four edge boxes.");
            var positive=IRead(plus,0,1000);var negative=IRead(minus,0,1000);
            var frame=IRead(depth,5,150);
            var back=source.Rear;
            string chosenSide=polarity.SelectedIndex switch {0=>"L",1=>"R",3=>"B",_=>"?"};
            if(positive!=source.LengthOf(true)||negative!=source.LengthOf(false)||n!=(back?.Boxes??3)||
                chosenSide!=(source.RearData.EdgeGroup?"B":source.RearData.Side))
            {
                bool changed=n!=(back?.Boxes??3);
                back=source.RearData with {Boxes=changed?n:back?.Boxes,Side=chosenSide,
                    Plus=positive==source.LengthOf(true)?back?.Plus:positive,
                    Minus=negative==source.LengthOf(false)?back?.Minus:negative,
                    Row=changed?null:back?.Row,Inset=changed?null:back?.Inset,Edited=true,Note=""};
            }
            var spec=source with {Watts=IRead(watts,.01f,100000),Volts=IRead(volts,.01f,10000),
                Width=IRead(width,.05f,30),Height=IRead(height,.05f,30),FrameMm=frame==44 && source.FrameMm==null?null:frame,Rear=back};
            if(spec==source)return source;
            return spec with {Name=source.Name.StartsWith("Custom  •  ")?$"Custom  •  {spec.Watts:0.##} W":
                source.Name.EndsWith(" (edited)")?source.Name:source.Name+" (edited)",
                Estimated=source.Estimated && spec.Width==source.Width && spec.Height==source.Height};
        }
        if(unit!=null)
        {
            IAdd(IButton(unit.Empty?"Fit panel to rack":"Apply to panel",()=>
                IChangeUnit(unit with {Module=ReadPanel(),Landscape=orientation.SelectedIndex==1,Empty=false})));
            if(unit.Loose)
            {
                var support=project.Units.Where(r=>r.Empty && r.HasMount && r.RoofId==unit.RoofId && r.Side==unit.Side &&
                        Math.Abs(unit.X-r.X)<=r.Width/2 && Math.Abs(unit.Y-r.Y)<=r.Footprint/2)
                    .MinBy(r=>Math.Abs(r.X-unit.X)+Math.Abs(r.Y-unit.Y));
                if(support!=null)IAdd(IButton($"Center and fit to rack #{support.Id}",()=>{
                    var fit=unit with {Module=ReadPanel(),Landscape=orientation.SelectedIndex==1,
                        X=support.X,Y=support.Y,Mount=support.Mount,HasMount=true};
                    Edit(()=>{
                        project.Units.Remove(support);
                        project.Units[project.Units.IndexOf(unit)]=fit;
                        for(int i=0;i<project.Clamps.Count;i++){
                            var c=project.Clamps[i];
                            project.Clamps[i]=c with {Key=c.Key.Transfer(support.Id,unit.Id)};
                        }
                        rack=fit.Mount;module=fit.Module;landscape=fit.Landscape;mode="select";
                    });
                }));
            }
            IAdd(IButton(unit.HasMount?"Edit mount":"Add a mount",()=>Switch(Tool.Mounts)));
            if(unit.HasMount && !unit.Empty)
                IAdd(IButton("Separate panel and rack",()=>{
                    if(project.Clamps.Any(c=>c.Key.UnitId==unit.Id || c.Key.NeighborId==unit.Id))
                        throw new InvalidOperationException("Remove the clamps on this rack first.");
                    Edit(()=>{
                        project.Units[project.Units.IndexOf(unit)]=unit with {HasMount=false};
                        project.Units.Add(unit with {Id=Next(project.Units.Select(u=>u.Id)),Empty=true});
                    });
                }));
        }
        void Prepare(){module=ReadPanel();landscape=orientation.SelectedIndex==1;selected=0;}
        IRow(IButton("Place bare panel",()=>{Prepare();Begin("panel");}),IButton("Fill face",()=>{
            if(Active==null)throw new InvalidOperationException("Add a surface first.");
            Prepare();mode="select";
            var face=project.Surface(roofId,side);
            var template=new Unit(Next(project.Units.Select(u=>u.Id)),roofId,side,0,0,module,rack,landscape,HasMount:false);
            float dx=template.Width+ClampLayout.MidGap,dy=template.Height+.05f;
            int columns=(int)((face.W+ClampLayout.MidGap+.0001f)/dx),rows=(int)((face.H+.0501f)/dy),added=0;
            Edit(()=>{
                for(int j=0;j<rows;j++)
                for(int i=0;i<columns;i++)
                {
                    var item=template with {Id=template.Id+added,X=(i-(columns-1)*.5f)*dx,Y=(j-(rows-1)*.5f)*dy};
                    if(project.Fit(item)!=null)continue;
                    project.Units.Add(item);
                    if(++added==500)return;
                }
            });
            Notice($"Added {added} bare panels."+(added==500?" Fill again to continue.":""));
        }));
        INote("Ctrl centers a panel over a rack. Shift aligns it beside another panel. Fill adds bare panels.");
        if(unit!=null)IPosition(unit);
    }

    void InspectorWiring()
    {
        ITitle("Connect panels");
        INote("Drag a positive lead to a negative lead on another panel. The red sleeve marks positive.");
        var extra=IField("Extension (m)",extension);
        var lengths=IList(["Custom","No extension","3 ft","6 ft","10 ft","15 ft","25 ft","50 ft"],0);
        lengths.SelectionChanged+=(_,_)=>{
            if(lengths.SelectedIndex>0)extra.Text=INum(new[]{0,0,3,6,10,15,25,50}[lengths.SelectedIndex]*.3048f);
        };
        IAdd(lengths);
        IRow(IButton("Connect",()=>{extension=IRead(extra,0,1000);Begin("wire");}),IButton("String stats",()=>Switch(Tool.Stats)));
        if(Selected is Unit {Empty:false} u)
            INote($"Panel #{u.Id}   ·   + {u.Module.LengthOf(true):0.###} m   ·   − {u.Module.LengthOf(false):0.###} m");
        ITitle($"Connections   ·   {project.Cables.Count}");
        if(project.Cables.Count==0){INote("Add at least two panels to create a string.");return;}
        var links=project.Cables.ToArray();
        var list=IList(links.Select(c=>$"#{c.Positive} +   →   #{c.Negative} −").ToArray(),0);
        IAdd(list);
        var info=IText("");IAdd(info);
        void Describe()
        {
            if(list.SelectedIndex<0)return;
            var cable=links[list.SelectedIndex];var reach=project.Reach(cable);
            info.Text=$"Route {reach.Required:0.###} m   ·   Available {reach.Available:0.###} m\nExtension {cable.Extension:0.###} m";
        }
        list.SelectionChanged+=(_,_)=>Describe();Describe();
        IRow(IButton("Set extension",()=>{
            var value=IRead(extra,0,1000);
            Edit(()=>project.Cables[list.SelectedIndex]=links[list.SelectedIndex] with {Extension=value});
        }),IButton("Disconnect",()=>Edit(()=>project.Cables.Remove(links[list.SelectedIndex]))));
    }
}
