using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SolarEditor;

partial class Studio
{
    // Shared by the main inspector and the outline editor. Only Apply commits a roof edit.
    void CoverControls(ComboBox picker,Action<UIElement> add,Func<RoofStyle> style,Func<float> pitch,Roof? original)
    {
        picker.Name="RoofCovering";
        picker.MaxDropDownHeight=330;
        var index=picker.SelectedIndex;
        picker.ItemsSource=null;
        foreach(var name in Materials)
        {
            var item=new ComboBoxItem{Content=Text(name,12.5),Tag=name};
            System.Windows.Automation.AutomationProperties.SetName(item,name);
            TextSearch.SetText(item,name);
            picker.Items.Add(item);
        }
        picker.SelectedIndex=index;
        picker.DropDownOpened+=(_,_)=>Attempt(()=>{
            var conflict=CoverConflict(original,style(),pitch());
            for(int i=0;i<picker.Items.Count;i++)
            {
                var item=(ComboBoxItem)picker.Items[i];
                var label=(TextBlock)item.Content;
                item.IsEnabled=true;item.ToolTip=null;label.Foreground=Ink;label.TextDecorations=null;
                System.Windows.Automation.AutomationProperties.SetHelpText(item,"");
                if(conflict((Finish)i) is string why)MarkBlocked(item,label,why);
            }
        });
        var row=new DockPanel();
        var browse=Btn("Browse…",()=>{
            var host=Window.GetWindow(picker)??this;
            var roof=Roof.Create(0,style()) with {Pitch=pitch()};
            if(FindCover(host,roof,(Finish)picker.SelectedIndex,CoverConflict(original,roof.Style,roof.Pitch)) is Finish result)
            {
                ((ComboBoxItem)picker.Items[(int)result]).IsEnabled=true;
                picker.SelectedIndex=(int)result;
            }
        });
        browse.Name="BrowseCoverings";browse.MinHeight=22;
        DockIn(row,browse,Dock.Right);
        row.Children.Add(Text("Covering",12.5,true));
        add(row);add(picker);
    }

    static Window SelectionWindow(Window owner,string title,double width,double height)=>new()
    {
        Owner=owner,Title=title,Background=White,WindowStartupLocation=WindowStartupLocation.CenterOwner,
        ShowInTaskbar=false,Width=Math.Min(width,SystemParameters.WorkArea.Width-30),
        Height=Math.Min(height,SystemParameters.WorkArea.Height-36),MinWidth=480,MinHeight=340,
        FontFamily=owner.FontFamily,FontSize=13
    };

    Finish? FindCover(Window owner,Roof template,Finish current,Func<Finish,string?> conflict)
    {
        var dialog=SelectionWindow(owner,"Roof coverings",690,530);
        var page=new DockPanel{Margin=new(15)};
        dialog.Content=page;
        var bar=new DockPanel{Margin=new(0,0,0,8)};
        var groups=Choice(["All families",..Enum.GetValues<Finish>().Select(x=>RoofCover.For(x).Group).Distinct().Order()],0);
        groups.Width=147;DockIn(bar,groups,Dock.Right);
        var label=Text("Find   ");DockIn(bar,label,Dock.Left);
        var query=Input("");query.Name="CoverSearch";bar.Children.Add(query);
        DockIn(page,bar,Dock.Top);
        var list=new ListBox{BorderBrush=Rule,Name="CoverResults",HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var bottom=new StackPanel{Margin=new(0,9,0,0)};
        var match=Text("",13,true);match.TextWrapping=TextWrapping.Wrap;
        var detail=Text("",12,false,Muted);detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new(0,3,0,8);
        bottom.Children.Add(match);bottom.Children.Add(detail);
        var buttons=new DockPanel();
        var apply=Btn("Use covering",()=>dialog.DialogResult=true,true);apply.IsDefault=true;
        var cancel=Btn("Cancel",dialog.Close);cancel.IsCancel=true;
        DockIn(buttons,apply,Dock.Right);DockIn(buttons,cancel,Dock.Right);
        buttons.Children.Add(Text("Preview uses the default layer thickness.",12,false,Muted));
        bottom.Children.Add(buttons);DockIn(page,bottom,Dock.Bottom);
        page.Children.Add(list);
        void Preview()
        {
            apply.IsEnabled=list.SelectedItem is ListBoxItem;
            if(list.SelectedItem is not ListBoxItem {Tag:Finish id}){match.Text=list.Items.Count==0?"No coverings found":"No match for the installed mounts";detail.Text=list.Items.Count==0?"Try a different search or family.":"Hover over a crossed-out covering for the reason.";return;}
            var c=RoofCover.For(id);
            var roof=template with {Finish=id,Thickness=c.LayerMm/1000};
            match.Text=roof.IsRoof?$"{roof.Pitch:0.##}°   ·   "+MountInfo(roof):MountInfo(roof);
            detail.Text=roof.IsRoof?(MountFit.FirstMatch(roof)==null?"":c.Note):"This structure uses its own support system.";
        }
        void Filter()
        {
            var selected=(list.SelectedItem as ListBoxItem)?.Tag as Finish? ?? current;
            list.Items.Clear();
            foreach(var id in Enum.GetValues<Finish>().OrderBy(x=>conflict(x)!=null).ThenBy(x=>RoofCover.For(x).Group).ThenBy(x=>RoofCover.For(x).Name))
            {
                var c=RoofCover.For(id);
                if(groups.SelectedIndex>0 && c.Group!=(string)groups.SelectedItem)continue;
                var alias=id switch {Finish.Tin=>"trapezoidal mabati",Finish.Corrugated=>"galvanized zinc metal",Finish.Tile=>"terracotta",
                    Finish.Shingle=>"composition",Finish.Tpo or Finish.Epdm or Finish.Pvc=>"membrane",Finish.AluminiumRib=>"aluminum trapezoidal",_=>""};
                if(!query.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(q=>
                        ($"{c.Name} {c.Group} {id} {alias}").Contains(q,StringComparison.OrdinalIgnoreCase)))continue;
                var line=new DockPanel();
                var size=Text($"{c.LayerMm:0.##} mm",12,false,Muted);size.Width=74;size.TextAlignment=TextAlignment.Right;
                DockIn(line,size,Dock.Right);
                var group=Text(c.Group,12,false,Muted);group.Width=102;DockIn(line,group,Dock.Left);
                var title=Text(c.Name);
                line.Children.Add(title);
                var item=new ListBoxItem{Content=line,Tag=id,Padding=new(6,4,10,4)};
                System.Windows.Automation.AutomationProperties.SetName(item,c.Name);
                if(conflict(id) is string why)MarkBlocked(item,title,why);
                list.Items.Add(item);
                if(selected==id)list.SelectedItem=item;
            }
            if(list.SelectedIndex<0)list.SelectedItem=list.Items.Cast<ListBoxItem>().FirstOrDefault(i=>i.IsEnabled);
            if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
            Preview();
        }
        list.SelectionChanged+=(_,_)=>Preview();
        list.MouseDoubleClick+=(_,e)=>{if(e.ChangedButton==MouseButton.Left && apply.IsEnabled && ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem)dialog.DialogResult=true;};
        groups.SelectionChanged+=(_,_)=>Filter();query.TextChanged+=(_,_)=>Filter();
        dialog.Loaded+=(_,_)=>{Filter();query.Focus();};
        return dialog.ShowDialog()==true && list.SelectedItem is ListBoxItem {Tag:Finish chosen}?chosen:null;
    }

    string? CompareMounts(Roof roof,MountFit.Option[] choices)
    {
        var dialog=SelectionWindow(this,"Compare attachments",860,638);
        var page=new DockPanel{Margin=new(15,12,15,10)};
        dialog.Content=page;
        var count=choices.Count(x=>x.Reason==null);
        var title=Text($"{roof.Style} {roof.Id}   /   Face {side+1}     ·     {roof.SurfaceName}",15,true);
        title.TextWrapping=TextWrapping.Wrap;
        DockIn(page,title,Dock.Top);
        var guide=Text($"{count} matching   ·   {choices.Length-count} blocked     |     Choose a match to preview it.",12,false,Muted);
        guide.Margin=new(0,4,0,10);DockIn(page,guide,Dock.Top);
        var bottom=new DockPanel{Margin=new(0,10,0,0)};
        var close=Btn("Close",dialog.Close);close.IsCancel=true;DockIn(bottom,close,Dock.Right);
        var note=Text("Simulation only. Check the product profile, supporting structure and site loads separately.",12,false,Muted);
        note.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(note);DockIn(page,bottom,Dock.Bottom);
        var rows=new StackPanel();
        page.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        string? result=null;
        foreach(var option in choices)
        {
            var allowed=option.Reason==null;
            var row=new DockPanel{Margin=new(4,1,4,1)};
            var name=Text(option.Name,12.5,allowed);name.Width=208;name.TextWrapping=TextWrapping.Wrap;
            if(!allowed)Strike(name);
            DockIn(row,name,Dock.Left);
            if(allowed)
            {
                var choose=Btn("Select",()=>{result=option.Name;dialog.Close();},true);
                choose.MinHeight=22;choose.Padding=new(6,0,6,0);
                System.Windows.Automation.AutomationProperties.SetName(choose,"Select "+option.Name);
                DockIn(row,choose,Dock.Right);
            }
            var state=Text(allowed?"Match":"Blocked",12,allowed,allowed?Ink:Muted);
            state.Width=66;DockIn(row,state,Dock.Left);
            var why=Text(option.Reason??PartReference(option.Mount.Type).Use,12,false,allowed?Ink:Muted);
            why.TextWrapping=TextWrapping.Wrap;row.Children.Add(why);
            rows.Children.Add(new Border{Child=row,MinHeight=26,Background=allowed?Paper:White,
                BorderBrush=Rule,BorderThickness=new(0,0,0,1)});
        }
        dialog.ShowDialog();
        return result;
    }
}
