using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace SolarEditor;

partial class Studio
{
    bool IsStarter=>path==null && !dirty && project.Roofs.Count==1 &&
        project.Units.Count==0 && project.Roofs[0]==Roof.Create(1,RoofStyle.Gable);

    void ApplyPlan(List<Roof> roofs,int current)
    {
        if(project.Roofs.SequenceEqual(roofs))
        {
            if(current!=roofId && roofs.Any(r=>r.Id==current))
            {
                roofId=current;selected=0;side=0;placing=false;
                Defaults(roofs.First(r=>r.Id==current));Refresh();
            }
            return;
        }
        Edit(()=>{
            project.Roofs=roofs;
            roofId=current;selected=0;side=0;placing=false;
            if(Active is Roof roof)Defaults(roof);
            skyReturn=null;
            FitCamera(true);
        });
    }

    void OpenSitePlan()
    {
        // Edits are provisional until Apply. The main window gets one undo record.
        var layout=project.Roofs.ToList();
        var active=roofId;
        var before=tracing;
        var dialog=new Window{Title="Site plan",Owner=this,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(988,SystemParameters.WorkArea.Width*.95),Height=Math.Min(690,SystemParameters.WorkArea.Height*.95),
            MinWidth=660,MinHeight=435,Background=White,Foreground=Ink,FontFamily=FontFamily};
        var body=new DockPanel{Margin=new(12)};
        dialog.Content=body;
        var canvas=new SiteCanvas{Name="SiteDrawing"};
        var top=new WrapPanel();
        DockIn(body,top,Dock.Top);
        var message=Text("",12);message.TextWrapping=TextWrapping.Wrap;
        var tip=Text("Drag a roof to move it. Shift holds an axis. Ctrl snaps to edges or the grid. Middle-drag pans. Wheel zooms.",12,false,Muted);
        tip.TextWrapping=TextWrapping.Wrap;tip.Margin=new(2,7,0,9);
        DockIn(body,tip,Dock.Top);
        var sidePanel=new StackPanel{Width=204,Margin=new(12,0,1,0)};
        var picker=Choice([], -1);
        sidePanel.Children.Add(picker);
        var description=Text("",12,false,Muted);description.TextWrapping=TextWrapping.Wrap;
        description.Margin=new(0,4,0,9);sidePanel.Children.Add(description);
        TextBox Field(string name)
        {
            var box=Input("");box.Width=83;box.Tag=name;
            var row=new DockPanel();DockIn(row,box,Dock.Right);
            row.Children.Add(Text(name,12.5));sidePanel.Children.Add(row);
            return box;
        }
        var east=Field("East (m)");
        var south=Field("South (m)");
        var height=Field("Elevation (m)");
        var pitch=Field("Pitch (°)");
        var bearing=Field("Bearing (°)");
        var fields=new[]{east,south,height,pitch,bearing};
        var history=new Stack<(List<Roof>,int)>();
        var ahead=new Stack<(List<Roof>,int)>();
        Roof? Current()=>layout.FirstOrDefault(r=>r.Id==active);
        bool populated=false;
        bool InUse(Roof r)=>project.Units.Any(u=>u.RoofId==r.Id) ||
            project.Cables.Any(c=>c.Via.Any(p=>p.RoofId==r.Id));
        var back=Btn("Undo",()=>{});
        var forwardButton=Btn("Redo",()=>{});
        var clone=Btn("Duplicate",()=>{});
        var remove=Btn("Remove section",()=>{});
        var reshape=Btn("Edit outline…",()=>{});
        var change=Btn("Update section",()=>{});
        back.Click+=(_,_)=>HistoryStep(false);
        forwardButton.Click+=(_,_)=>HistoryStep(true);
        clone.Click+=(_,_)=>{if(FinishFields() && Current() is Roof r)Place(r);};
        void RemoveSection()
        {
            if(Current() is not Roof r || InUse(r))return;
            Remember();
            layout.Remove(r);active=layout.FirstOrDefault()?.Id??0;RenderPlan();
        }
        remove.Click+=(_,_)=>RemoveSection();
        reshape.Click+=(_,_)=>{if(FinishFields() && Current() is Roof r)DrawSection(r);};
        change.Click+=(_,_)=>FinishFields();
        sidePanel.Children.Add(change);
        sidePanel.Children.Add(reshape);
        sidePanel.Children.Add(remove);
        var bottom=new DockPanel{Margin=new(0,9,0,0)};
        var accept=Btn("Apply site",()=>{
            if(!FinishFields())return;
            try
            {
                var test=new Project {Roofs=layout,Units=[..project.Units],Clamps=project.Clamps,
                    Cables=project.Cables,Sun=project.Sun,Camera=project.Camera};
                test.RestPanels();
                if(test.Validate(project.UnsupportedMounts()) is string issue){message.Text=issue;return;}
                dialog.DialogResult=true;
            }
            catch(Exception error){message.Text=error.Message;}
        },true);
        var cancel=Btn("Cancel",dialog.Close);cancel.IsCancel=true;
        DockIn(bottom,accept,Dock.Right);DockIn(bottom,cancel,Dock.Right);
        bottom.Children.Add(message);DockIn(body,bottom,Dock.Bottom);
        DockIn(body,new ScrollViewer{Content=sidePanel,Width=237,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Dock.Right);
        body.Children.Add(new Border{Child=canvas,BorderBrush=Rule,BorderThickness=new(1)});

        void Remember()
        {
            history.Push((layout.ToList(),active));
            ahead.Clear();
        }
        void HistoryStep(bool redo)
        {
            if(!(redo?ahead:history).TryPop(out var state))return;
            (redo?history:ahead).Push((layout.ToList(),active));
            (layout,active)=state;RenderPlan();
        }
        void RenderPlan()
        {
            populated=false;
            var roof=Current();
            picker.ItemsSource=layout.Select(r=>$"{r.Id}   {r.Style}").ToArray();
            picker.SelectedIndex=layout.FindIndex(r=>r.Id==active);
            picker.IsEnabled=layout.Count>0;
            back.IsEnabled=history.Count>0;
            forwardButton.IsEnabled=ahead.Count>0;
            change.IsEnabled=clone.IsEnabled=roof!=null;
            remove.IsEnabled=roof!=null && !InUse(roof);
            reshape.Visibility=roof?.Style==RoofStyle.Outline?Visibility.Visible:Visibility.Collapsed;
            foreach(var field in fields){field.Text="";field.IsEnabled=roof!=null;}
            description.Text="Choose Draw section or Roof examples.";
            if(roof!=null)
            {
                string Format(float v)=>v.ToString("G",CultureInfo.InvariantCulture);
                float[] values=[roof.X,roof.Z,roof.Height,roof.Pitch,roof.Heading];
                for(int i=0;i<values.Length;i++)fields[i].Text=Format(values[i]);
                pitch.IsEnabled=roof.Style is not (RoofStyle.Balcony or RoofStyle.Flat or RoofStyle.Ground);
                height.IsEnabled=roof.Style!=RoofStyle.Ground;
                description.Text=$"{Materials[(int)roof.Finish]}   ·   {roof.Width:0.##} × {roof.Depth:0.##} m";
                if(InUse(roof))description.Text+="\nRemove panels and guides before deleting this section.";
            }
            message.Text=$"{layout.Count} section{(layout.Count==1?"":"s")}   ·   Distances are measured in plan view.";
            canvas.SetRoofs(layout,active);
            populated=true;
        }
        bool FinishFields()
        {
            if(Current() is not Roof roof)return true;
            try
            {
                var edited=roof with {X=Read(east,-2000,2000),Z=Read(south,-2000,2000),
                    Height=Read(height,0,150),Pitch=Read(pitch,0,80),Heading=Read(bearing,0,360)};
                if(edited==roof)return true;
                if(edited.PreferredMount is Rack rack && MountFit.Issue(edited,rack)!=null)
                    edited=edited with {PreferredMount=null};
                Remember();layout[layout.IndexOf(roof)]=edited;RenderPlan();
                return true;
            }
            catch(InvalidOperationException ex){message.Text=ex.Message;return false;}
        }
        int NewId()=>Next(layout.Select(r=>r.Id));
        void Place(Roof source)
        {
            float Radius(Roof r)=>MathF.Sqrt(r.Width*r.Width+r.Depth*r.Depth)/2;
            float x=layout.Count==0?0:layout.Max(r=>r.X+Radius(r))+Radius(source)+1;
            Remember();
            active=NewId();
            layout.Add(source with {Id=active,X=x,Z=source.Z});
            RenderPlan();canvas.Fit();
        }
        void DrawSection(Roof? original)
        {
            var parts=DrawRoofPlan(original,NewId(),layout,dialog);
            if(parts==null)return;
            Remember();
            if(original!=null)layout.Remove(original);
            layout.AddRange(parts);active=parts[0].Id;
            RenderPlan();canvas.Fit();
        }
        top.Children.Add(Btn("Draw section…",()=>{if(FinishFields())DrawSection(null);},true));
        top.Children.Add(Btn("Roof examples…",()=>{if(FinishFields() && PickRegionalRoof(dialog) is Roof r)Place(r);}));
        top.Children.Add(clone);top.Children.Add(back);top.Children.Add(forwardButton);
        top.Children.Add(Btn("Fit",canvas.Fit));
        picker.SelectionChanged+=(_,_)=>{
            if(!populated || picker.SelectedIndex<0)return;
            int id=layout[picker.SelectedIndex].Id;
            if(FinishFields()){active=id;RenderPlan();}
            else {populated=false;picker.SelectedIndex=layout.FindIndex(r=>r.Id==active);populated=true;}
        };
        canvas.Picked+=id=>{
            if(id==active)return;
            if(!FinishFields()){canvas.SetRoofs(layout,active);return;}
            active=id;RenderPlan();
        };
        canvas.Moved+=(id,x,z)=>{
            if(!FinishFields() || Current() is not Roof roof || roof.Id!=id){canvas.SetRoofs(layout,active);return;}
            if(x==roof.X && z==roof.Z)return;
            Remember();
            layout[layout.IndexOf(roof)]=roof with {X=Math.Clamp(x,-2000,2000),Z=Math.Clamp(z,-2000,2000)};
            RenderPlan();
        };
        dialog.Loaded+=(_,_)=>{RenderPlan();canvas.Fit();};
        dialog.PreviewKeyDown+=(_,e)=>{
            if(Keyboard.FocusedElement is TextBox){if(e.Key==Key.Enter){FinishFields();e.Handled=true;}return;}
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key is Key.Z or Key.Y)
            {HistoryStep(e.Key==Key.Y);e.Handled=true;}
            else if(RemovalKey(e.Key) && Keyboard.FocusedElement is not ComboBox && e.OriginalSource is not (TextBox or ComboBox))
            {
                e.Handled=true;
                if(!e.IsRepeat && !canvas.IsMouseCaptured && remove.IsEnabled)RemoveSection();
            }
        };
        if(dialog.ShowDialog()==true)ApplyPlan(layout,active);
        else tracing=before;
    }
}
