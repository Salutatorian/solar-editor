using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SolarEditor;

partial class Scene
{
    // Keep world units for the tile and shingle shaders. Omit the site and its ground plane.
    public static Scene RoofSample(Roof roof)
    {
        var mesh=new Scene();
        mesh.SurfaceGeometry(roof);
        return mesh;
    }
}

partial class Studio
{
    static View FrameRoof(Scene mesh,float heading,float elevation,float aspect)
    {
        var low=new Vector3(float.MaxValue);
        var high=new Vector3(float.MinValue);
        foreach(var v in mesh.Vertices){low=Vector3.Min(low,v.Point);high=Vector3.Max(high,v.Point);}
        var target=(low+high)*.5f;
        var view=new View(heading,elevation,1,target.X,target.Y,target.Z);
        var back=Vector3.Normalize(view.Eye-target);
        var right=Vector3.Normalize(Vector3.Cross(Up,back));
        var vertical=Vector3.Cross(back,right);
        // Fit both projected edges. A close eave otherwise leaves the ridge too far below the top.
        float tanY=MathF.Tan(17*Rad)/1.17f,tanX=tanY*aspect;
        float left=0,rightEdge=0,top=0,bottom=0;
        foreach(var v in mesh.Vertices)
        {
            var offset=v.Point-target;
            float z=Vector3.Dot(offset,back);
            float x=Vector3.Dot(offset,right)/tanX,y=Vector3.Dot(offset,vertical)/tanY;
            left=Math.Max(left,z-x);rightEdge=Math.Max(rightEdge,z+x);
            bottom=Math.Max(bottom,z-y);top=Math.Max(top,z+y);
        }
        target+=right*((rightEdge-left)*tanX*.5f)+vertical*((top-bottom)*tanY*.5f);
        var distance=Math.Max(.25f,Math.Max(left+rightEdge,top+bottom)*.5f);
        return new(heading,elevation,distance,target.X,target.Y,target.Z);
    }

    Roof? PickRegionalRoof(Window? owner=null)
    {
        var all=RegionalRoofs.All;
        var dialog=new Window{Title="Regional roofs",Owner=owner??this,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,UseLayoutRounding=true,
            Width=Math.Min(860,SystemParameters.WorkArea.Width*.95),Height=Math.Min(570,SystemParameters.WorkArea.Height*.94),
            MinWidth=690,MinHeight=440,Background=White,Foreground=Ink,FontFamily=FontFamily,FontSize=13};
        var page=new DockPanel{Margin=new(13,11,13,10),Background=White};
        dialog.Content=page;
        var filters=new Grid{Margin=new(0,0,0,9)};
        DockIn(page,filters,Dock.Top);
        void FilterField(Control field,string name,double weight)
        {
            AutomationProperties.SetName(field,name);
            field.Margin=new(filters.Children.Count==0?0:7,0,0,0);
            field.MinHeight=29;
            Grid.SetColumn(field,filters.Children.Count);
            filters.ColumnDefinitions.Add(new(){Width=new(weight,GridUnitType.Star)});
            filters.Children.Add(field);
        }
        var search=Input("");
        FilterField(search,"Search roofs",2);
        var prompt=Text("Search places or roofs",12.5,false,Muted);
        prompt.Margin=new(6,0,4,0);prompt.IsHitTestVisible=false;
        ComboBox Filter(string name,IEnumerable<string> values,double weight)
        {
            var combo=Choice([name,..values.Distinct().Order()],0);
            FilterField(combo,name,weight);
            return combo;
        }
        string Material(RoofPreset p)=>Materials[(int)p.Template.Finish];
        var region=Filter("All regions",all.Select(p=>p.Region),1.55);
        var style=Filter("All profiles",all.Select(p=>p.Template.Style.ToString()),1.08);
        var material=Filter("All materials",all.Select(Material),1.23);
        filters.Children.Add(prompt);

        var actions=new DockPanel{Margin=new(0,9,0,0)};
        DockIn(page,actions,Dock.Bottom);
        var list=new ListBox{BorderThickness=new(1),BorderBrush=Rule,Background=Paper,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,SelectedValuePath="Tag"};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list,"Roof presets");
        RoofPreset? Current()=>list.SelectedValue as RoofPreset;
        void Accept(){if(Current()!=null)dialog.DialogResult=true;}
        var use=Btn("Use roof",Accept,true);use.IsDefault=true;use.MinWidth=97;
        var cancel=Btn("Cancel",dialog.Close);cancel.IsCancel=true;cancel.MinWidth=74;
        DockIn(actions,use,Dock.Right);DockIn(actions,cancel,Dock.Right);
        actions.Children.Add(Text("Illustrative dimensions. Edit them in Roof after placement.",12,false,Muted));

        var content=new Grid();
        content.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        content.ColumnDefinitions.Add(new(){Width=new(1.87,GridUnitType.Star)});
        page.Children.Add(content);
        content.Children.Add(list);
        var detail=new DockPanel{Margin=new(15,0,0,0)};
        Grid.SetColumn(detail,1);content.Children.Add(detail);
        var title=Text("",19,true);
        var location=Text("",13,false,Muted);location.Margin=new(0,2,0,9);
        DockIn(detail,title,Dock.Top);DockIn(detail,location,Dock.Top);
        var note=Text("",12.5,false,Muted);note.TextWrapping=TextWrapping.Wrap;
        note.Margin=new(0,4,0,0);
        var specs=Text("",13,true);specs.Margin=new(0,9,0,0);specs.TextWrapping=TextWrapping.Wrap;
        DockIn(detail,note,Dock.Bottom);DockIn(detail,specs,Dock.Bottom);
        var stage=new Grid{ClipToBounds=true,Cursor=Cursors.Hand,Background=Paint("#DEDEDE")};
        detail.Children.Add(stage);
        var image=new Image{Name="RoofPreview",Stretch=Stretch.Fill,IsHitTestVisible=false,Margin=new(0,0,0,15)};
        stage.Children.Add(image);
        var guide=Text("Drag to rotate   ·   Double-click to reset",12,false,Muted);
        guide.VerticalAlignment=VerticalAlignment.Bottom;guide.HorizontalAlignment=HorizontalAlignment.Center;
        guide.Margin=new(0,0,0,7);guide.IsHitTestVisible=false;
        stage.Children.Add(guide);

        Point start=default;
        Scene? mesh=null;
        var view=new View();
        bool pending=false;
        void Draw()
        {
            if(pending)return;
            pending=true;
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{
                pending=false;
                double height=stage.ActualHeight-image.Margin.Bottom;
                if(!stage.IsVisible || mesh==null || stage.ActualWidth<2 || height<2)return;
                var dpi=VisualTreeHelper.GetDpi(stage);
                int w=(int)Math.Round(stage.ActualWidth*dpi.DpiScaleX),h=(int)Math.Round(height*dpi.DpiScaleY);
                view=FrameRoof(mesh,view.Azimuth,view.Elevation,w/(float)h);
                image.Source=renderer.DrawAttachment(mesh,view,w,h);
            });
        }
        void ResetView()
        {
            if(Current() is RoofPreset p)view=new(214-p.Template.Heading,31);
            Draw();
        }
        stage.SizeChanged+=(_,_)=>Draw();
        stage.MouseDown+=(_,e)=>{
            if(mesh==null || e.ChangedButton is not (MouseButton.Left or MouseButton.Right))return;
            e.Handled=true;
            if(e.ClickCount==2){ResetView();return;}
            start=e.GetPosition(stage);
            stage.CaptureMouse();
        };
        stage.MouseMove+=(_,e)=>{
            if(!stage.IsMouseCaptured)return;
            var next=e.GetPosition(stage);
            view=Cad.Orbit(view,new((float)(next.X-start.X),(float)(next.Y-start.Y)),prefs.RotateSensitivity);
            start=next;Draw();
        };
        stage.MouseUp+=(_,_)=>stage.ReleaseMouseCapture();

        void ShowSelection()
        {
            var preset=Current();
            use.IsEnabled=preset!=null;
            guide.Visibility=preset==null?Visibility.Collapsed:Visibility.Visible;
            if(preset==null)
            {
                mesh=null;image.Source=null;
                title.Text="No roofs found";location.Text="Try a different place or change the filters.";
                specs.Text=note.Text="";
                return;
            }
            var roof=preset.Template;
            title.Text=preset.Title;title.ToolTip=preset.Title;
            location.Text=$"{preset.Place}   ·   {preset.Region}";
            specs.Text=$"{roof.Style}   ·   {Material(preset)}   ·   {roof.Width:0.##} × {roof.Depth:0.##} m   ·   {roof.Pitch:0.#}° pitch";
            note.Text=preset.Note+"\nMounts   "+MountInfo(roof);
            mesh=Scene.RoofSample(roof);
            ResetView();
        }

        bool updating=false;
        void RefreshList()
        {
            var previous=Current();
            updating=true;
            list.Items.Clear();
            prompt.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            var terms=search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            foreach(var p in all)
            {
                if(region.SelectedIndex>0 && p.Region!=(string)region.SelectedItem ||
                   style.SelectedIndex>0 && p.Template.Style.ToString()!=(string)style.SelectedItem ||
                   material.SelectedIndex>0 && Material(p)!=(string)material.SelectedItem)continue;
                var words=$"{p.Place} {p.Title} {p.Region} {p.Template.Style} {Material(p)} {p.Template.Finish} {p.Note}";
                if(!terms.All(t=>CultureInfo.InvariantCulture.CompareInfo.IndexOf(words,t,
                    CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0))continue;
                var row=new StackPanel{Margin=new(7,5,7,5)};
                row.Children.Add(Text(p.Place,13,true));
                row.Children.Add(Text(p.Title,12,false,Muted));
                var item=new ListBoxItem{Tag=p,Content=row,ToolTip=$"{p.Place} · {p.Title}",
                    HorizontalContentAlignment=HorizontalAlignment.Stretch};
                AutomationProperties.SetName(item,$"{p.Place}, {p.Title}");
                item.MouseDoubleClick+=(_,e)=>{if(e.ChangedButton==MouseButton.Left)Accept();};
                list.Items.Add(item);
                if(p==previous)list.SelectedItem=item;
            }
            if(list.SelectedIndex<0 && list.Items.Count>0)list.SelectedIndex=0;
            if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
            updating=false;
            ShowSelection();
        }
        list.SelectionChanged+=(_,_)=>{if(!updating)ShowSelection();};
        search.TextChanged+=(_,_)=>RefreshList();
        foreach(var option in new[]{region,style,material})option.SelectionChanged+=(_,_)=>RefreshList();
        dialog.Loaded+=(_,_)=>{search.Focus();Draw();};
        RefreshList();
        return dialog.ShowDialog()==true?Current()?.Template:null;
    }
}
