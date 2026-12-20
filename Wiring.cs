using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
namespace SolarEditor;

partial class Studio
{
    int extensionChoice;
    float customFeet=4;
    static readonly float[] Feet=[0,1,3,6,10,15,25,50];
    void WirePanel()
    {
        Heading("Wiring","Drag plugs to connect. Drag a joint or cable to tuck it. Right-click to unplug.");
        ConnectorView();
        Label("Extension");
        var labels=Feet.Select(n=>n==0?"Panel leads only":$"{n} ft    /    {n*.3048f:0.###} m").Append("Custom length").ToArray();
        Add(Choice(labels,extensionChoice,i=>{extensionChoice=i;Refresh();}));
        if(extensionChoice==Feet.Length)
        {
            var field=Number("Custom length (ft)",customFeet);
            field.TextChanged+=(_,_)=>{
                if(float.TryParse(field.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var ft) && ft>=0 && ft<=10000)
                {customFeet=ft;wireStatus.Text="Extension "+Length(Extra);}
                else {customFeet=0;wireStatus.Text="Invalid length. No extension added.";}
            };
        }
        Hint("Scroll while dragging to adjust height. G adds a guide. Backspace or Delete removes it. Esc cancels.");
        wireStatus=Text("",12,true);wireStatus.TextWrapping=TextWrapping.Wrap;Add(wireStatus);
        if(project.Units.Any(u=>!u.Empty && (!u.Module.RearData.HasLengths || !u.Module.RearData.HasDrawing || !u.Module.RearData.HasPolarity)))
            Hint("Some rear details are estimated. Check each panel’s rear view before relying on reach.");
        if(power.Count<2)Hint("Place two panels to wire a string.");
        var next=project.Cables.ToDictionary(c=>c.Positive,c=>c.Negative);
        var ends=project.Cables.Select(c=>c.Negative).ToHashSet();
        var modules=project.Units.ToDictionary(u=>u.Id,u=>u.Module);
        foreach(int start in next.Keys.Where(id=>!ends.Contains(id)))
        {
            int id=start, count=1;
            float volts=modules[id].Volts;
            while(next.TryGetValue(id,out int end))
            {
                id=end;count++;volts+=modules[end].Volts;
            }
            Label($"String {start}− to {id}+");
            Hint($"{count} panels   ·   {volts:0.##} V summed rated Vmp");
        }
        Label($"Connections   /   {project.Cables.Count}");
        foreach(var cable in project.Cables)
        {
            var (run,available)=project.Reach(cable);
            var a=project.Units.First(u=>u.Id==cable.Positive);
            var b=project.Units.First(u=>u.Id==cable.Negative);
            var row=new DockPanel();
            DockIn(row,Btn("Remove",()=>Edit(()=>project.Unplug(cable))),Dock.Right);
            DockIn(row,Btn("Inspect",()=>FocusCable(cable)),Dock.Right);
            row.Children.Add(Text($"{a.Id}+   →   {b.Id}−",14,true));
            Add(row);
            if(cable.Tucks is {Count:>0})Add(Btn("Reset slack",()=>Edit(()=>project.Cables[project.Cables.IndexOf(cable)]=cable with {Tucks=null})));
            Hint($"Run {run:0.00} m   ·   Available {available:0.00} m\nExtension {cable.Extension/.3048f:0.##} ft");
        }
        Hint("DC output is the sum of available panel power. Wiring tests reach and polarity independently.");
    }
    void RenderOverlay()
    {
        overlay.Children.Clear();
        void Put(FrameworkElement el,Point at)
        {
            Canvas.SetLeft(el,at.X-el.Width/2);Canvas.SetTop(el,at.Y-el.Height/2);overlay.Children.Add(el);
        }
        var compass=new Canvas{Width=54,Height=54,IsHitTestVisible=false};
        var disk=new Ellipse{Width=54,Height=54,Fill=White,Stroke=Rule};
        compass.Children.Add(disk);
        var angle=project.Camera.Azimuth*Rad;
        float x=MathF.Sin(angle),y=-MathF.Cos(angle);
        var needle=new Polygon{Fill=Ink,Points=[new(27+13*x,27+13*y),new(27-8*x+5*y,27-8*y-5*x),
            new(27-4*x,27-4*y),new(27-8*x-5*y,27-8*y+5*x)]};
        compass.Children.Add(needle);
        var n=Text("N",10,true);Canvas.SetLeft(n,23+19*x);Canvas.SetTop(n,20+19*y);compass.Children.Add(n);
        Put(compass,new(46,viewport.ActualHeight-46));
        if(tool==Tool.Wiring)DrawLeads();
    }
}
