using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace SolarEditor;

partial class Studio
{
    void PartsPanel()
    {
        var unit = Selected;
        string title = unit == null ? "Panels" : unit.Empty ? $"Rack {unit.Id}" : $"Panel {unit.Id}";
        string subtitle = unit?.Empty == true ? "Choose a panel for this rack." : "Module specifications";
        if (unit != null && power.TryGetValue(unit.Id, out var estimate))
            subtitle = $"{estimate.Watts:0.#} W DC   ·   {estimate.Irradiance:0} W/m²";
        Heading(title, subtitle);
        LockControl(unit);

        var source = module;
        var modelInfo = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        var techInfo = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 3, 0, 6)
        };
        Add(modelInfo);
        Add(techInfo);
        var actions = new UniformGrid { Columns = 2 };
        Add(actions);

        Label("Orientation");
        var orientation = Choice(["Portrait", "Landscape"], landscape ? 1 : 0);
        Add(orientation);
        var watts = Number("Rated power (W)", source.Watts);
        var volts = Number("Voltage at MPP (V)", source.Volts);
        var width = Number("Width (m)", source.Width);
        var height = Number("Length (m)", source.Height);
        var frameDepth = Number("Frame (mm)", source.FrameMm??44);
        frameDepth.ToolTip="Simulated frame thickness. 44 mm is the default where the depth is unknown.";
        var rear=RearFields(PausePlacement);

        void ShowModel(Module value)
        {
            source = value;
            modelInfo.Text = value.Name;
            techInfo.Text = value.Tech + (value.Estimated ? "   ·   Estimated dimensions" : "");
            watts.Text = value.Watts.ToString(CultureInfo.InvariantCulture);
            volts.Text = value.Volts.ToString(CultureInfo.InvariantCulture);
            width.Text = value.Width.ToString(CultureInfo.InvariantCulture);
            height.Text = value.Height.ToString(CultureInfo.InvariantCulture);
            frameDepth.Text = (value.FrameMm??44).ToString(CultureInfo.InvariantCulture);
            rear.Show(value);
        }

        ShowModel(source);
        var browse = Btn("Catalog", () =>
        {
            if (PickModule(source) is Module choice) ShowModel(choice);
        });
        browse.Margin = new Thickness(0, 0, 3, 0);
        var custom = Btn("Custom", () => ShowModel(Module.Default));
        custom.Margin = new Thickness(3, 0, 0, 0);
        actions.Children.Add(browse);
        actions.Children.Add(custom);

        Module ReadModel()
        {
            float thickness=Read(frameDepth,5,150);
            var spec = source with
            {
                Watts = Read(watts, .01f, 100000),
                Volts = Read(volts, .01f, 10000),
                Width = Read(width, .05f, 30),
                Height = Read(height, .05f, 30),
                FrameMm = thickness==44 && source.FrameMm==null?null:thickness,
                Rear = rear.Read()
            };
            if (spec == source) return spec;
            bool resized = spec.Width != source.Width || spec.Height != source.Height;
            string name = source.Name;
            if (name.StartsWith("Custom  •  ", StringComparison.Ordinal))
                name = $"Custom  •  {spec.Watts:0.##} W";
            else if (!name.EndsWith(" (edited)", StringComparison.Ordinal))
                name += " (edited)";
            return spec with { Name = name, Estimated = source.Estimated && !resized };
        }

        void UsePanel(bool fill)
        {
            module = ReadModel();
            landscape = orientation.SelectedIndex == 1;
            selected = 0;
            rackOnly = false;
            cutaway = false;
            placing = !fill;
            if (fill) Fill();
            else Refresh();
        }

        if (unit != null)
        {
            Add(Btn(unit.Empty ? "Fit panel to rack" : "Apply to panel", () =>
            {
                var updated = unit with { Module = ReadModel(), Landscape = orientation.SelectedIndex == 1, Empty = false };
                Edit(() =>
                {
                    project.Units[project.Units.IndexOf(unit)] = updated;
                    Select(updated.Id);
                    cutaway = false;
                    placing = false;
                    rackOnly = false;
                });
            }, true));
        }
        if(unit is {Loose:true} && RackUnder(unit,new(unit.X,unit.Y)) is Unit support)
            Add(Btn("Fit to rack "+support.Id,()=>FitLoose(unit,support),true));
        else if(unit is {Empty:false})
            Add(Btn(unit.HasMount?"Edit mount…":"Add mount…",()=>Switch(Tool.Mounts)));
        if(unit is {HasMount:true,Empty:false})
            Add(Btn("Separate panel and rack",()=>SeparateRack(unit)));
        var mountAllowed=Active is Roof roof && MountFit.Issue(roof,rack)==null;
        var together=new CheckBox{Content="Include mount with new panels",IsEnabled=mountAllowed,IsChecked=includeMount && mountAllowed,Margin=new(1,7,0,5)};
        together.Click+=(_,_)=>{includeMount=together.IsChecked==true;HidePreview();};
        Add(together);
        if(!mountAllowed && Active!=null)Hint("Bare panels only. "+MountFit.NoMatch(Active));
        else if(mountAllowed)Hint(RackTypes.First(x=>x.Mount.Type==rack.Type).Name+"  ·  "+Active!.SurfaceName);
        Row(Btn("Place panel", () => UsePanel(false), unit == null), Btn("Fill face", () => UsePanel(true)));
        Add(Btn("Save as custom model…",()=>{
            var chosen=SaveModule(ReadModel());
            if(chosen!=null)ShowModel(chosen);
        }));
        if (placing && !rackOnly)
        {
            foreach (var field in new[] { watts, volts, width, height, frameDepth })
                field.TextChanged += (_, _) => PausePlacement();
            orientation.SelectionChanged += (_, _) => PausePlacement();
        }
        if (unit == null && Active?.Style == RoofStyle.Balcony)
            Hint("Use landscape orientation for long panels on a balcony rail.");
        if (unit is {Empty:false,HasMount:true})
            Add(Btn("Remove panel, keep rack",()=>Edit(()=>{
                project.Cables.RemoveAll(c=>c.Positive==unit.Id||c.Negative==unit.Id);
                project.Clamps.RemoveAll(c=>(c.Seated || c.Key.Along==null) &&
                    (c.Key.UnitId==unit.Id||c.Key.NeighborId==unit.Id));
                project.Units[project.Units.IndexOf(unit)]=unit with {Empty=true};
            })));
        if (unit != null)
            Add(Btn(unit.Empty ? "Remove rack" : unit.HasMount?"Remove panel and rack":"Remove panel", Remove));
    }

    void PausePlacement()
    {
        if (!placing) return;
        placing = false;
        surface.Cursor = Cursors.Arrow;
        HidePreview();
        Notice("Choose Place again to use the revised settings.");
    }

    static string PersonalFile=>Path.Combine(Data,"panels.json");
    static List<Module> PersonalPanels() => File.Exists(PersonalFile)
        ? System.Text.Json.JsonSerializer.Deserialize<List<Module>>(File.ReadAllText(PersonalFile))??[]
        : [];

    Module? SaveModule(Module spec)
    {
        var dialog=new Window{Owner=this,Title="Custom panel",Width=340,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Paper};
        var fields=new StackPanel{Margin=new(12)};
        var brand=Input(spec.Brand);var name=Input("");
        fields.Children.Add(Text("Manufacturer"));fields.Children.Add(brand);
        fields.Children.Add(Text("Model"));fields.Children.Add(name);
        fields.Children.Add(Text($"{spec.Watts} W   {spec.Volts} V   {spec.Width*1000:0.#} × {spec.Height*1000:0.#} mm",12));
        var warning=Text("",12);fields.Children.Add(warning);
        Module? saved=null;
        var apply=Btn("Save to catalog",()=>{
            var make=brand.Text.Trim();
            var model=name.Text.Trim();
            if(make=="" || model==""){warning.Text="Enter a manufacturer and model.";return;}
            var panels=PersonalPanels();
            var item=spec with {Name=make+" "+model,Brand=make,Source="Personal"};
            if(panels.Any(m=>m.Name.Equals(item.Name,StringComparison.OrdinalIgnoreCase)) &&
                MessageBox.Show(dialog,"Replace this custom model?","Custom panel",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            panels.RemoveAll(m=>m.Name.Equals(item.Name,StringComparison.OrdinalIgnoreCase));
            panels.Add(item);
            Project.AtomicSave(PersonalFile,System.Text.Json.JsonSerializer.Serialize(panels));
            saved=item;dialog.DialogResult=true;
        },true);
        apply.IsDefault=true;
        fields.Children.Add(apply);dialog.Content=fields;
        dialog.ShowDialog();
        return saved;
    }

    Module? PickModule(Module initial)
    {
        var frame = new DockPanel { Margin = new Thickness(24) };
        var dialog = new Window
        {
            Owner = this, Title = "Panel catalog", WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(880, SystemParameters.WorkArea.Width * .94),
            Height = Math.Min(650, SystemParameters.WorkArea.Height * .92),
            MinWidth = 610, MinHeight = 420, ShowInTaskbar = false,
            Background = Brushes.White, Content = frame, FontFamily = FontFamily, FontSize = 13
        };
        var header = new StackPanel();
        DockPanel.SetDock(header, Dock.Top);
        frame.Children.Add(header);
        header.Children.Add(new TextBlock
        {
            Text = "Panel catalog", FontSize = 23, FontWeight = FontWeights.SemiBold
        });
        header.Children.Add(new TextBlock
        {
            Text = "Search by brand, model or rated watts", Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 10, 0, 4)
        });

        var filters = new DockPanel();
        var library=PersonalPanels().Concat(Module.Catalog.OrderBy(m=>m.Source=="SAM / CEC")).ToArray();
        var makes = library.Select(m => PanelBrands.Display(m.Brand))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var sunWattsMakes = makes.Where(PanelBrands.OnSunWatts).ToArray();
        var brands=Choice(["All manufacturers",..makes],0);
        brands.Width=211;brands.Margin=new(0,0,7,0);brands.MaxDropDownHeight=340;
        DockPanel.SetDock(brands,Dock.Left);filters.Children.Add(brands);
        var techs = library.Select(m => m.Tech).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        var technology = Choice(["All technologies", .. techs], 0);
        technology.Width = 192;
        technology.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(technology, Dock.Right);
        filters.Children.Add(technology);
        var search = Input("");
        filters.Children.Add(search);
        header.Children.Add(filters);

        var info = new DockPanel { Margin = new Thickness(0, 12, 0, 10) };
        var measured = new CheckBox { Content = "Listed dimensions only", VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(measured, Dock.Right);
        info.Children.Add(measured);
        var sources=Choice(["All sources","Manufacturer sheets","SAM / CEC","Personal","SunWatts brands","Listed lead lengths","Rear drawings","Layout + leads + polarity"],0);
        sources.Width=181;sources.Margin=new(0,0,15,0);
        DockPanel.SetDock(sources,Dock.Left);info.Children.Add(sources);
        var count = new TextBlock { Foreground = Brushes.DimGray };
        info.Children.Add(count);
        header.Children.Add(info);

        var results = new DataGrid
        {
            IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
            CanUserResizeRows = false, SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = Brushes.WhiteSmoke, Background = Brushes.White,
            BorderBrush = Brushes.Gainsboro, RowHeight = 30, ColumnHeaderHeight = 32
        };
        void Column(string title, string field, double width, string? format = null)
        {
            results.Columns.Add(new DataGridTextColumn
            {
                Header = title, Binding = new Binding(field) { StringFormat = format },
                Width = width == 0 ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(width),
                MinWidth = width == 0 ? 160 : 45
            });
        }
        Column("Manufacturer and model", nameof(Module.Name), 0);
        Column("W", nameof(Module.Watts), 63);
        Column("Vmp (V)", nameof(Module.Volts), 74);
        Column("Width (m)", nameof(Module.Width), 85, "{0:0.####}");
        Column("Length (m)", nameof(Module.Height), 91, "{0:0.####}");
        Column("Rear", nameof(Module.RearStatus), 96);
        Column("Technology", nameof(Module.Tech), 112);

        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0), MinHeight = 50 };
        DockPanel.SetDock(footer, Dock.Bottom);
        frame.Children.Add(footer);
        var accept = Btn("Use panel", () => dialog.DialogResult = true, true);
        var cancel = Btn("Cancel", () => dialog.DialogResult = false);
        cancel.IsCancel = true;
        foreach (var button in new[] { accept, cancel })
        {
            button.MinWidth = 95;
            button.Margin = new Thickness(8, 0, 0, 0);
            button.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(button, Dock.Right);
            footer.Children.Add(button);
        }
        var dataSheet=Btn("Datasheet",()=>{
            if(results.SelectedItem is Module part && part.Source.StartsWith("https://",StringComparison.Ordinal))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(part.Source){UseShellExecute=true});
        });
        DockPanel.SetDock(dataSheet,Dock.Right);footer.Children.Add(dataSheet);
        var details = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        footer.Children.Add(details);
        frame.Children.Add(results);

        void Filter()
        {
            var words = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string? queryBrand = PanelBrands.TakeBrand(ref words);
            string? selectedBrand = brands.SelectedIndex > 0 ? brands.SelectedItem as string : null;
            bool sunWatts = sources.SelectedIndex == 4;
            var terms = words
                .Select(term => (Text: term, Watts: float.TryParse(term.TrimEnd('W', 'w'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var rating) ? rating : float.NaN))
                .ToArray();
            string? tech = technology.SelectedIndex > 0 ? techs[technology.SelectedIndex - 1] : null;
            var current = results.SelectedItem as Module ?? initial;
            bool Matches(Module candidate)
            {
                string brand = PanelBrands.Display(candidate.Brand);
                if (sunWatts && !PanelBrands.OnSunWatts(brand)) return false;
                if (selectedBrand != null && !brand.Equals(selectedBrand, StringComparison.OrdinalIgnoreCase)) return false;
                if (queryBrand != null && brand != queryBrand) return false;
                if(sources.SelectedIndex==1 && !candidate.Source.StartsWith("https://"))return false;
                if(sources.SelectedIndex==2 && candidate.Source!="SAM / CEC")return false;
                if(sources.SelectedIndex==3 && candidate.Source!="Personal")return false;
                if(sources.SelectedIndex==5 && (!candidate.RearData.HasLengths || candidate.RearData.Edited))return false;
                if(sources.SelectedIndex==7 && candidate.RearStatus!="Sheet + drawing")return false;
                if(sources.SelectedIndex==6 && (!candidate.RearData.HasDrawing || candidate.RearData.Edited))return false;
                if (measured.IsChecked == true && candidate.Estimated) return false;
                if (tech != null && !candidate.Tech.Equals(tech, StringComparison.OrdinalIgnoreCase)) return false;
                foreach (var term in terms)
                    if (candidate.Watts != term.Watts && !candidate.Name.Contains(term.Text, StringComparison.OrdinalIgnoreCase)
                        && !brand.Contains(term.Text, StringComparison.OrdinalIgnoreCase))
                        return false;
                return true;
            }
            var matches = library.Where(Matches).ToList();
            results.ItemsSource = matches;
            count.Text = sunWatts
                ? $"{matches.Count:N0} entries  ·  {sunWattsMakes.Length} brands across all sources"
                : $"{matches.Count:N0} entries";
            results.SelectedItem = matches.Contains(current) ? current : matches.FirstOrDefault();
            if (results.SelectedItem != null) results.ScrollIntoView(results.SelectedItem);
            else details.Text = "No matches. Try fewer words or remove a filter.";
            accept.IsEnabled = results.SelectedItem != null;
        }
        results.SelectionChanged += (_, _) =>
        {
            var choice = results.SelectedItem as Module;
            accept.IsEnabled = choice != null;
            dataSheet.Visibility=choice?.Source.StartsWith("https://")==true?Visibility.Visible:Visibility.Collapsed;
            if (choice != null)
                details.Text = choice.Name + Environment.NewLine +
                    (choice.Estimated ? "Size estimated from module area" : "Dimensions from catalog") +
                    $"   ·   {choice.Watts:0.##} W   ·   {choice.Volts:0.##} V"+Environment.NewLine+
                    $"Rear {choice.RearStatus}  +{choice.LengthOf(true):0.###} m / −{choice.LengthOf(false):0.###} m. "+choice.RearData.Description;
        };
        results.MouseDoubleClick += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject node && ItemsControl.ContainerFromElement(results, node) is DataGridRow && accept.IsEnabled)
                dialog.DialogResult = true;
        };
        search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && accept.IsEnabled) dialog.DialogResult = true;
            if (e.Key == Key.Down) results.Focus();
        };
        search.TextChanged += (_, _) => Filter();
        technology.SelectionChanged += (_, _) => Filter();
        void BrandChanged(object sender, SelectionChangedEventArgs e) => Filter();
        brands.SelectionChanged += BrandChanged;
        sources.SelectionChanged += (_, _) =>
        {
            var previous = brands.SelectedItem as string;
            var options = sources.SelectedIndex == 4 ? sunWattsMakes : makes;
            brands.SelectionChanged -= BrandChanged;
            brands.ItemsSource = new[] { "All manufacturers" }.Concat(options).ToArray();
            brands.SelectedIndex = Array.IndexOf(options, previous) + 1;
            brands.SelectionChanged += BrandChanged;
            Filter();
        };
        measured.Click += (_, _) => Filter();
        dialog.Loaded += (_, _) => { Filter(); search.Focus(); };
        return dialog.ShowDialog() == true ? results.SelectedItem as Module : null;
    }

    static (string Name,Rack Mount)[] RackTypes=>MountFit.Catalog;
    static Rack ChosenMount(ComboBox picker)=>RackTypes.First(r=>r.Name==(string)picker.SelectedValue).Mount;

    static (float Width,float Length) FootprintMm(Support support)=>support switch
    {
        Support.SunGoldFrame or Support.HingedTriangle or Support.SocketLegs=>Scene.FrameFootprint(support),
        Support.RibBracket=>(72,91), Support.CorrugatedSaddle=>(61,44.45f), Support.BondedBase=>(127,203.2f),
        Support.Stanchion=>(230,300), Support.TPost=>(165,67), Support.TileHook=>(125,150),
        Support.FlashFoot=>(225,290), Support.SeamClamp=>(74,95), Support.Ballast=>(290,320),
        Support.GroundPost or Support.Tripod=>(160,170), _=>(106,85)
    };

    void MountPanel()
    {
        var unit=Selected;
        var roof=Active;
        if(roof==null)
        {
            Heading("Mounts","Add a roof or a support structure first.");
            Add(Btn("Roof",()=>Switch(Tool.Site)));return;
        }
        var choices=MountFit.Options(roof);
        var matches=choices.Where(c=>c.Reason==null).ToArray();
        var size=landscape?(module.Height,module.Width):(module.Width,module.Height);
        Heading(unit==null?$"Mounts   /   {roof.Style} {roof.Id}   ·   Face {side+1}":$"Mount {unit.Id}   /   {roof.Style} {roof.Id}   ·   Face {side+1}",roof.SurfaceName);
        LockControl(unit);
        var review=unit is {HasMount:true}?MountFit.Issue(roof,unit.Mount):null;
        if(review!=null)Hint("Installed mount needs review. "+review);
        if(matches.Length==0)
        {
            Label("No matching attachment");
            Hint(MountFit.NoMatch(roof));
            Row(Btn("Edit roof",()=>Switch(Tool.Site),true),Btn("Compare all…",()=>CompareMounts(roof,choices)));
            Hint("Bare panels are still available in Panels.");
            Add(Btn("3D preview…",()=>HardwarePreview(unit?.Mount??rack)));
            if(unit!=null)Add(Btn("Manage in Panels",()=>Switch(Tool.Panels)));
            if(project.Clamps.Count>0 || clampTool!=ClampTool.None)ClampControls();
            return;
        }
        var current=unit is {HasMount:true} && review==null?unit.Mount:rack;
        if(MountFit.Issue(roof,current)!=null)current=matches[0].Mount;
        var family=Choice([],0);
        family.ItemsSource=null;
        family.SelectedValuePath="Tag";
        family.MaxDropDownHeight=450;
        family.IsTextSearchEnabled=false;
        foreach(var item in choices)
        {
            var label=Text(item.Name,12.5,item.Reason==null);
            var row=new ComboBoxItem{Tag=item.Name,Content=label,Padding=new(6,3,5,3)};
            System.Windows.Automation.AutomationProperties.SetName(row,item.Name);
            if(item.Reason!=null)MarkBlocked(row,label,item.Reason);
            family.Items.Add(row);
        }
        family.SelectedIndex=Array.FindIndex(choices,x=>x.Mount.Type==current.Type);
        int lastAllowed=family.SelectedIndex;
        family.SelectionChanged+=(_,e)=>{
            if(family.SelectedItem is not ComboBoxItem {IsEnabled:true})
            {
                e.Handled=true;
                family.SelectedIndex=lastAllowed;
            }
            else lastAllowed=family.SelectedIndex;
        };
        family.Name="MatchingAttachments";
        var compare=Btn("Compare all…",()=>{
            var name=CompareMounts(roof,choices);
            if(name!=null)family.SelectedValue=name;
        });
        compare.ToolTip=$"{matches.Length} matching and {choices.Length-matches.Length} blocked";
        var heading=new DockPanel();
        DockIn(heading,compare,Dock.Right);
        var fits=Btn("Where it fits…",()=>{});
        DockIn(heading,fits,Dock.Right);
        foreach(var b in new[]{compare,fits}){b.FontSize=12;b.Padding=new(4,2,4,2);}
        heading.Children.Add(Text(matches.Length==1?"1 match":$"{matches.Length} matches",13,true));
        Add(heading);Add(family);
        if(roof.IsRoof)Hint(roof.Cover.Note);
        Extrusion? extrusion=current.Rail;
        var joined=unit is {HasMount:true}?Extrusion.Combined(Extrusion.Row(project,unit)):null;
        var editRail=Btn("Rail length / cut…",()=>{});
        var railReadout=Text("",12,false,Muted);
        railReadout.TextWrapping=TextWrapping.Wrap;
        var railBar=new DockPanel();
        DockIn(railBar,editRail,Dock.Left);
        railBar.Children.Add(railReadout);
        Add(railBar);
        void ShowRail()
        {
            bool allowed=Extrusion.Allowed(ChosenMount(family).Type);
            railBar.Visibility=allowed?Visibility.Visible:Visibility.Collapsed;
            railReadout.Text=extrusion switch {
                null=>ChosenMount(family).Type is Support.SeamClamp or Support.MiniRail?"Short sections":"Standard rails",
                {Length:0}=>"Continuous",
                _=>$"{extrusion.Length:0.####} m"+(extrusion.Stock>0?$" · {extrusion.Stock:0.####} m stock":" · one piece")
            };
            if(unit is not {HasMount:true})railReadout.Text="New · "+railReadout.Text;
            else if(joined!=null && unit.Mount.Type==ChosenMount(family).Type)
                railReadout.Text=$"Row · {joined.Length:0.####} m";
            editRail.IsEnabled=unit is not {HasMount:true,Locked:true};
        }
        ShowRail();
        var inspect = Btn(cutaway ? "Show panels" : "Hide panels", () =>
        {
            cutaway = !cutaway;
            Rebuild();
        });
        inspect.Click += (_, _) => inspect.Content = cutaway ? "Show panels" : "Hide panels";
        var showPreview=Btn("3D preview…",()=>{});
        Row(inspect,showPreview);
        var pictureHost=new Grid{Height=168,Background=Paper,ClipToBounds=true,Margin=new(1,1,1,0)};
        var photo=Btn("Photo",()=>{});
        photo.FontSize=11.5;photo.MinHeight=21;photo.Padding=new(4,0,4,0);
        var media=new UniformGrid{Rows=1,Height=168};
        media.Children.Add(pictureHost);
        SetupPhoto(photo,media,family);
        Add(media);
        var context=new CheckBox{Content="Show in place",IsChecked=showAssembly,FontSize=12,VerticalAlignment=VerticalAlignment.Center};
        var example=Btn("Product reference",()=>{});
        example.FontSize=11.5;example.MinHeight=21;example.Padding=new(3,1,3,1);example.Margin=new(2,1,0,1);
        example.Background=Brushes.Transparent;example.BorderBrush=Brushes.Transparent;
        var previewBar=new DockPanel{Margin=new(1,2,1,2)};
        DockIn(previewBar,context,Dock.Left);DockIn(previewBar,photo,Dock.Right);previewBar.Children.Add(example);
        Add(previewBar);
        var mountReference = Text("",12,false,Muted);
        mountReference.TextWrapping=TextWrapping.Wrap;
        Add(mountReference);
        var compatibility=Text("",12,true);
        compatibility.TextWrapping=TextWrapping.Wrap;
        compatibility.Margin=new(0,3,0,3);
        Add(compatibility);
        var lift = Number("Edge lift (m)", current.Lift);
        var heightSlide=new Slider{Minimum=.09,Maximum=1.5,TickFrequency=.005,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,ToolTip="Low edge height",Name="FrameHeight"};
        Add(heightSlide);
        var tilt = Number("Relative tilt (°)", current.Tilt);
        var tiltSlide=new Slider{IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,ToolTip="Frame tilt",Name="FrameTilt"};
        Add(tiltSlide);
        var heights=Text("",12,false,Muted);
        Add(heights);
        var attachmentActions=new StackPanel();
        Add(attachmentActions);
        var interfaceNote=Text("",12,false,Muted);
        interfaceNote.TextWrapping=TextWrapping.Wrap;
        interfaceNote.Margin=new(1,3,1,1);
        Add(interfaceNote);
        void ShowInterface()
        {
            var shown=ClampHardware.SystemOf(ChosenMount(family).Type);
            interfaceNote.Text=unit is not {HasMount:true} && project.Units.Any(u=>u.HasMount && u.RoofId==roof.Id) &&
                Extrusion.Allowed(ChosenMount(family).Type)?"Select an existing rack to edit its rails. Hide panels to reach a covered rack.":
                extrusion==null?shown.Description():"Rail channels accept matching mid and end clamps. Check the span and supports separately.";
        }
        ShowInterface();family.SelectionChanged+=(_,_)=>ShowInterface();
        ClampControls();
        var span = Number("Foot span (%)", current.Span * 100);
        var gap = Number("Rail spacing (%)", current.RailGap * 100);
        var footWidth=Number("Base width (mm)",100);
        var footLength=Number("Base length (mm)",80);

        var concrete = roof.Finish == Finish.Concrete && roof.Style is not (RoofStyle.Balcony or RoofStyle.Ground or RoofStyle.Carport);
        Label("Fastener");
        var options = Choice(["Custom bolt / screw", "Rawlplug R-XPT M8 · standard"], current.Xpt && concrete ? 1 : 0);
        Add(options);
        float[] sizes = [75, 80, 85, 95, 115, 140];
        var lengths = Choice(sizes.Select(n=>$"{n} mm   /   max. fixture {n-65} mm").ToArray(), 2);
        Add(lengths);
        var length = Number("Bolt length (mm)", current.Bolt*1000);
        var diameter = Number("Diameter (mm)", current.Diameter*1000);
        var fixture = Number("Fixture (mm)", current.Fixture*1000);
        var depth = Number("Hole depth (mm)", current.Depth*1000);
        var diagram = new Border();
        Add(diagram);
        var summary = Text("",12);
        summary.TextWrapping = TextWrapping.Wrap;
        summary.Margin = new Thickness(0,3,0,5);
        Add(summary);
        var inputs = new[]{length,diameter,fixture,depth};
        var fields = inputs.Select(b=>(FrameworkElement)b.Parent).ToArray();
        bool drilling() => ChosenMount(family).Drilled;
        bool reference() => concrete && drilling() && options.SelectedIndex==1;

        void Section()
        {
            var active = drilling();
            bool xpt=reference();
            options.Visibility=active && concrete?Visibility.Visible:Visibility.Collapsed;
            lengths.Visibility=xpt?Visibility.Visible:Visibility.Collapsed;
            foreach(var field in fields)field.Visibility=active?Visibility.Visible:Visibility.Collapsed;
            if(xpt)fields[0].Visibility=fields[1].Visibility=Visibility.Collapsed;
            diagram.Child=null;
            if(!active || roof==null)
            {
                summary.Text=active?"Add a roof to see the fastener section.":"No drilled fastener.";
                return;
            }
            try
            {
                float t=roof.Thickness*1000;
                float l=xpt?sizes[lengths.SelectedIndex]:Read(length,1,2000);
                float d=xpt?8:Read(diameter,1,100);
                float h=Read(depth,0,10000);
                float grip=Read(fixture,0,1000);
                float stack=grip+(xpt?10:0);
                float reach=l-stack;
                diagram.Child=new BoltSection(t,l,stack,h,d,xpt?55:0,Materials[(int)roof.Finish]);
                List<string> feedback=[];
                if(xpt)
                {
                    if(t<99.999f)feedback.Add("Below 100 mm reference slab thickness.");
                    if(h<65)feedback.Add($"Hole {65-h:0.#} mm short of reference.");
                    if(reach<55)feedback.Add($"Bolt {55-reach:0.#} mm short for this fixture.");
                    if(feedback.Count==0 && reach<=h && h<t)feedback.Add("Within reference dimensions.");
                    feedback.Add("Uncracked concrete · 10 mm nut allowance. Geometry only.");
                }
                else if(reach<=0)feedback.Add("Bolt does not enter the roof.");
                if(reach>h+.001f)feedback.Insert(0,$"Tip extends {reach-h:0.##} mm past the hole.");
                if(h>=t-.001f)feedback.Add("Hole passes through the layer.");
                if(roof.Cover.Rule is Finish.Tin or Finish.Corrugated or Finish.Shingle or Finish.Tile)
                    feedback.Add("Section shows the outer layer only.");
                summary.Text=string.Join(" ",feedback);
            }
            catch(InvalidOperationException){summary.Text="Enter dimensions in millimetres.";}
        }
        void SetPreset(Rack value)
        {
            lift.Text = value.Lift.ToString("0.####");
            tilt.Text = value.Tilt.ToString("0.####");
            depth.Text = (value.Depth*1000).ToString("0.###");
            var size=FootprintMm(value.Type);
            footWidth.Text=(value.FootWidth/.1f*size.Width).ToString("0.###");
            footLength.Text=(value.FootLength/.08f*size.Length).ToString("0.###");
            footLength.IsEnabled=footWidth.IsEnabled=value.Type!=Support.BalconyHook;
            span.Text = (value.Span * 100).ToString("0.###");
            gap.Text = (value.RailGap * 100).ToString("0.###");
            length.Text=(value.Bolt*1000).ToString("0.###");
            diameter.Text=(value.Diameter*1000).ToString("0.###");
            fixture.Text=(value.Fixture*1000).ToString("0.###");
            options.SelectedIndex=concrete && value.Xpt?1:0;
            int index=Array.FindIndex(sizes,n=>Math.Abs(n-value.Bolt*1000)<.01f);
            lengths.SelectedIndex=index<0?2:index;
            Section();
        }
        SetPreset(current);
        family.SelectionChanged += (_, _) =>
        {
            if(family.SelectedIndex<0)return;
            extrusion=choices[family.SelectedIndex].Mount.Rail;
            ShowRail();ShowInterface();
            SetPreset(choices[family.SelectedIndex].Mount);
            PausePlacement();
        };
        foreach(var input in inputs)input.TextChanged+=(_,_)=>{PausePlacement();Section();};
        foreach(var select in new[]{options,lengths})select.SelectionChanged+=(_,_)=>{PausePlacement();Section();};

        foreach(var input in new[]{lift,tilt,span,gap,footWidth,footLength})input.TextChanged+=(_,_)=>PausePlacement();
        Rack ReadRack()
        {
            var basis = ChosenMount(family);
            return basis with
            {
                Rail = extrusion,
                Lift = Read(lift, .09f, 10),
                Tilt = Read(tilt, MountFit.Angles(basis.Type).Low, MountFit.Angles(basis.Type).High),
                Depth = basis.Drilled ? Read(depth, 0, 10000)/1000 : 0,
                Span = Read(span, 5, 100) / 100,
                RailGap = Read(gap, 5, 100) / 100,
                Bolt = reference()?sizes[lengths.SelectedIndex]/1000:basis.Drilled?Read(length,1,2000)/1000:basis.Bolt,
                Fixture = basis.Drilled?Read(fixture,0,1000)/1000:0,
                Diameter = reference()?.008f:basis.Drilled?Read(diameter,1,100)/1000:basis.Diameter,
                Xpt=reference(),

                FootWidth=.1f*Read(footWidth,5,2000)/FootprintMm(basis.Type).Width,
                FootLength=.08f*Read(footLength,5,2000)/FootprintMm(basis.Type).Length
            };
        }
        editRail.Click+=(_,_)=>Attempt(()=>{
            var value=ReadRack();
            var host=unit is {HasMount:true}?unit:null;
            if(host!=null && host.Mount.Type!=value.Type)
            {Notice("Apply the attachment change before cutting its rails.");return;}
            Unit[] row=host==null?[]:Extrusion.Row(project,host);
            float single=(unit?.Width??size.Item1)+.1f;
            EditExtrusion(extrusion,single,row.Length>1?Extrusion.Span(row):null,joined,(spec,spanRow)=>{
                if(host!=null)
                {
                    if(spanRow && row.Any(u=>u.Locked)){Notice("Unlock the other racks before changing the row.");return;}
                    Edit(()=>{
                        Extrusion.Apply(project,spanRow?row:[host],spec);
                        Select(host.Id);
                    });
                    return;
                }
                extrusion=spec;
                rack=value with {Rail=spec};
                ShowRail();ShowInterface();HidePreview();
            });
        });
        AttachmentView(pictureHost,context,example,mountReference,family,ReadRack,
            [lift,tilt,span,gap,footWidth,footLength,length,diameter,fixture,depth],options,lengths);
        showPreview.Click+=(_,_)=>Attempt(PreviewMount);
        fits.Click+=(_,_)=>Attempt(()=>ShowSurfaces(roof,ReadRack(),(string)family.SelectedValue));
        void PreviewMount()
        {
            var choice=HardwarePreview(ReadRack());
            if(choice==null)return;
            if(choice is "Mid clamp" or "End clamp")
                StartClamp(choice=="Mid clamp"?ClampTool.Mid:ClampTool.End);
            else
            {
                if(matches.Any(x=>x.Name==choice))family.SelectedValue=choice;
            }
        }
        List<Button> placementActions=[];
        bool syncing=false;
        void FitFeedback()
        {
            if(syncing || family.SelectedIndex<0)return;
            syncing=true;
            var t=ChosenMount(family).Type;
            bool adjustable=MountFit.Adjustable(t);
            var range=MountFit.Angles(t);
            heightSlide.Visibility=tiltSlide.Visibility=heights.Visibility=adjustable?Visibility.Visible:Visibility.Collapsed;
            string? issue=null;
            try
            {
                tiltSlide.Maximum=range.High;tiltSlide.Minimum=range.Low;tiltSlide.TickFrequency=range.Step;
                tiltSlide.SmallChange=range.Step;tiltSlide.LargeChange=range.Step;
                var m=ReadRack();
                if(adjustable)
                {
                    heightSlide.Maximum=Math.Max(1.5,m.Lift);
                    heightSlide.Value=m.Lift;tiltSlide.Value=m.Tilt;
                    var h=unit?.Height??size.Item2;
                    heights.Text=$"High edge   {m.Lift+h*MathF.Sin(m.Tilt*Rad):0.###} m";
                }
                issue=roof==null?"Add a surface before placing hardware.":MountFit.Issue(roof,m);
            }
            catch(InvalidOperationException e){issue=e.Message;heights.Text="";}
            finally{syncing=false;}
            compatibility.Text=issue??"";
            compatibility.Visibility=issue==null?Visibility.Collapsed:Visibility.Visible;
            foreach(var b in placementActions)b.IsEnabled=issue==null;
        }
        heightSlide.ValueChanged+=(_,_)=>{if(!syncing)lift.Text=heightSlide.Value.ToString("0.####",CultureInfo.InvariantCulture);};
        tiltSlide.ValueChanged+=(_,e)=>{
            if(syncing || family.SelectedIndex<0)return;
            // Keep the rear pivot height through a tilt step when clearance allows.
            // Numeric entry still allows independent custom height and tilt.
            syncing=true;
            try
            {
                if(ChosenMount(family).Type==Support.SunGoldFrame &&
                    float.TryParse(lift.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var low) &&
                    float.TryParse(gap.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var pct))
                {
                    float distance=(unit?.Height??size.Item2)*(.5f+.0035f*pct);
                    float Rise(double angle)=>distance*MathF.Sin((float)angle*Rad)-.11975f*MathF.Cos((float)angle*Rad);
                    var height=Math.Clamp(low+Rise(e.OldValue)-Rise(e.NewValue),.09f,10f);
                    lift.Text=height.ToString("0.####",CultureInfo.InvariantCulture);
                }
                tilt.Text=e.NewValue.ToString("0.##",CultureInfo.InvariantCulture);
            }
            finally{syncing=false;}
            FitFeedback();
        };
        family.SelectionChanged+=(_,_)=>FitFeedback();
        foreach(var input in new[]{lift,tilt,span,gap,footWidth,footLength,length,diameter,fixture,depth})
            input.TextChanged+=(_,_)=>FitFeedback();
        foreach(var dropdown in new[]{options,lengths})dropdown.SelectionChanged+=(_,_)=>FitFeedback();
        Button PlaceButton(string name,Action action,bool primary=false)
        {
            var button=Btn(name,()=>{
                if(roof==null)return;
                if(MountFit.Issue(roof,ReadRack()) is string issue){Notice(issue);return;}
                action();
            },primary);
            placementActions.Add(button);
            return button;
        }
        if(unit==null && roof!=null)
            attachmentActions.Children.Add(PlaceButton("Use for new panels",()=>{
                var next=ReadRack();
                Edit(()=>{
                    project.Roofs[project.Roofs.IndexOf(roof)]=roof with {PreferredMount=next};
                    rack=next;placing=false;includeMount=true;clampTool=ClampTool.None;
                });
                Switch(Tool.Panels);
            },true));
        if (unit != null)
        {
            attachmentActions.Children.Add(PlaceButton(unit.HasMount?"Apply to selected mount":"Attach mount to panel", () =>
            {
                var updated = unit with { Mount = ReadRack(),HasMount=true };
                Edit(() =>
                {
                    project.Units[project.Units.IndexOf(unit)] = updated;
                    Select(updated.Id);
                    placing = false;
                });
            }, true));
        }

        if(unit is {Empty:false,HasMount:true})
            Add(Btn("Remove mount, keep panel",()=>Edit(()=>{
                project.Clamps.RemoveAll(c=>c.Key.UnitId==unit.Id||c.Key.NeighborId==unit.Id);
                project.Units[project.Units.IndexOf(unit)]=unit with {HasMount=false};
            })));
        void UseMount(bool empty)
        {
            rack = ReadRack();
            selected = 0;
            rackOnly = empty;
            includeMount=!empty;clampTool=ClampTool.None;
            placing = true;
            cutaway = empty;
            Refresh();
        }

        var place=new UniformGrid{Rows=1,Columns=2};
        place.Children.Add(PlaceButton("Place rack", () => UseMount(true), unit == null));
        place.Children.Add(PlaceButton("With panel", () => UseMount(false)));
        attachmentActions.Children.Add(place);
        FitFeedback();
        Hint($"{module.Name}   ·   {size.Item1:0.###} × {size.Item2:0.###} m");
        if (unit == null || unit.Empty) Hint("Select a bare rack in Panels to fit a module.");
        if (unit != null) Add(Btn(unit.Empty ? "Remove rack" : unit.HasMount?"Remove panel and rack":"Remove panel", Remove));
    }
}
