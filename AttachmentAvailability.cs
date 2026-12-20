using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SolarEditor;

partial class Studio
{
    static void Strike(TextBlock label)
    {
        label.Foreground=Paint("#757575");
        label.TextDecorations=TextDecorations.Strikethrough;
    }
    static void MarkBlocked(Control row,TextBlock label,string reason)
    {
        Strike(label);
        row.IsEnabled=false;
        row.ToolTip=reason;
        ToolTipService.SetShowOnDisabled(row,true);
        ToolTipService.SetInitialShowDelay(row,180);
        System.Windows.Automation.AutomationProperties.SetHelpText(row,"Blocked. "+reason);
    }

    // Actual project surfaces use the current rack dimensions. Hypothetical coverings
    // use their default layer thickness with the same support, including anchor type.
    void ShowSurfaces(Roof active,Rack mount,string name)
    {
        var dialog=SelectionWindow(this,"Where it fits",776,624);
        var page=new DockPanel{Margin=new(15)};
        dialog.Content=page;
        var close=Btn("Close",dialog.Close);close.IsCancel=true;
        var bottom=new DockPanel{Margin=new(0,8,0,0)};
        DockIn(bottom,close,Dock.Right);
        bottom.Children.Add(Text("Simulation only. Hover over a crossed-out surface for the reason.",12,false,Muted));
        DockIn(page,bottom,Dock.Bottom);
        var title=Text(name,16,true);DockIn(page,title,Dock.Top);
        var list=new StackPanel();
        page.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=list});
        void Section(string caption)
        {
            var label=Text(caption,13,true);
            label.Margin=new(0,12,0,5);list.Children.Add(label);
        }
        void SurfaceRows(IEnumerable<(string Name,string? Reason)> items,int columns)
        {
            var rows=new System.Windows.Controls.Primitives.UniformGrid{Columns=columns};
            foreach(var entry in items.OrderBy(x=>x.Reason!=null))
            {
                var line=new DockPanel{Margin=new(3,3,3,3)};
                bool match=entry.Reason==null;
                var symbol=Text(match?"✓":"×",13,true,match?Ink:Muted);symbol.Width=19;
                DockIn(line,symbol,Dock.Left);
                var text=Text(entry.Name,12.5,match);
                text.TextWrapping=TextWrapping.Wrap;line.Children.Add(text);
                if(!match)
                {
                    Strike(text);
                    line.ToolTip=entry.Reason;
                    ToolTipService.SetInitialShowDelay(line,180);
                }
                line.Background=match?Paper:White;
                System.Windows.Automation.AutomationProperties.SetName(line,entry.Name+(match?" · Match":" · Blocked. "+entry.Reason));
                rows.Children.Add(line);
            }
            list.Children.Add(rows);
        }
        Section("In this project");
        SurfaceRows(project.Roofs.Select(r=>($"{r.Style} {r.Id}   ·   {r.SurfaceName}"+(r.Id==active.Id?"   (selected)":""),MountFit.Issue(r,mount))),1);
        var template=active.IsRoof?active:Roof.Create(0,RoofStyle.Flat);
        Section($"Coverings   ·   {template.Style} at {template.Pitch:0.##}°   ·   default thicknesses");
        SurfaceRows(Enum.GetValues<Finish>().Select(id=>{
            var cover=RoofCover.For(id);
            var surface=template with {Finish=id,Thickness=cover.LayerMm/1000};
            return (cover.Name,MountFit.Issue(surface,mount));
        }),3);
        Section("Other structures");
        SurfaceRows(new[]{RoofStyle.Ground,RoofStyle.Carport,RoofStyle.Balcony}.Select(style=>{
            var surface=Roof.Create(0,style);
            return (surface.SurfaceName,MountFit.Issue(surface,mount));
        }),3);
        dialog.ShowDialog();
    }

    // Restrict a change only when it would invalidate an installed mount. A bare
    // panel, a saved preference or merely viewing a mount never locks the roof.
    Func<Finish,string?> CoverConflict(Roof? original,RoofStyle style,float pitch)
    {
        if(original==null)return _=>null;
        var installed=project.Units.Where(u=>u.HasMount && u.RoofId==original.Id)
                            .Select(u=>u.Mount).Distinct().ToArray();
        return id=>{
            if(original.Finish==id || installed.Length==0)return null;
            var next=original with {Finish=id,Style=style,Pitch=pitch,Thickness=RoofCover.For(id).LayerMm/1000};
            foreach(var rack in installed)
            {
                if(MountFit.Issue(next,rack) is not string reason)continue;
                var name=RackTypes.First(x=>x.Mount.Type==rack.Type).Name;
                return $"Installed {name}. {reason} Remove or replace the mount first.";
            }
            return null;
        };
    }
}
