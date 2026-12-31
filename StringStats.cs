using System.Windows;
using System.Windows.Controls;

namespace SolarEditor;

partial class Studio
{
    void StatsPanel()
    {
        var stats = StringStats.Calculate(project, power);
        static string Watts(float? value) => value is float w ? $"{w:#,0.##} W" : "—";
        void Metric(string label, string value)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            DockIn(row, Text(value, 12.5, true), Dock.Right);
            row.Children.Add(Text(label, 12.5, false, Muted));
            Add(row);
        }
        void PanelList(string title, IReadOnlyList<Unit> panels)
        {
            var fold = new Expander { Header = title, FontSize = 12, Margin = new Thickness(0, 4, 0, 3) };
            fold.Expanded += (_, _) =>
            {
                if (fold.Content != null) return;
                var body = new StackPanel { Margin = new Thickness(7, 2, 0, 0) };
                foreach (var unit in panels)
                {
                    var model = Text($"#{unit.Id}   {unit.Module.Name}", 12, true);
                    model.Margin = new Thickness(0, 4, 0, 1);
                    model.ToolTip = unit.Module.Name;
                    body.Children.Add(model);
                    string available = Watts(power.GetValueOrDefault(unit.Id)?.Watts);
                    var detail = Text($"{unit.Module.Volts:0.##} Vmp  ·  {Watts(unit.Module.Watts)}  ·  {available} DC", 11.5, false, Muted);
                    detail.TextWrapping = TextWrapping.Wrap;
                    body.Children.Add(detail);
                }
                fold.Content = body;
            };
            Add(fold);
        }

        Heading("String statistics");
        Metric("Strings", stats.StringCount.ToString());
        Metric("Panels", stats.PanelCount.ToString());
        Metric("Connected", stats.ConnectedCount.ToString());
        Metric("Unconnected", stats.Unconnected.Count.ToString());
        Metric("Total rated power", Watts(stats.RatedWatts));
        Metric("Available panel DC", Watts(stats.AvailableDcWatts));
        Hint("Available DC sums individual panel estimates before string and inverter losses.");
        Add(Btn("Shade map", () => ShadeMapWindow.Open(this, () => project)));
        Add(Btn("Edit wiring", () => Switch(Tool.Wiring)));
        if (stats.StringCount == 0) Hint("Connect two panels to create a series string.");

        int number = 0;
        foreach (var chain in stats.Strings)
        {
            Add(new Border { Height = 1, Background = Rule, Margin = new Thickness(0, 7, 0, 3) });
            Label($"String {++number}   ·   {chain.PanelCount} panels");
            Metric("Open terminals", $"#{chain.OpenNegative}−   →   #{chain.OpenPositive}+");
            Metric("Summed rated Vmp", $"{chain.Vmp:#,0.##} V");
            Metric("Rated power", Watts(chain.RatedWatts));
            Metric("Available panel DC", Watts(chain.AvailableDcWatts));
            Metric("Connected cable", $"{chain.CableMetres:0.##} m");
            Hint($"{chain.LeadMetres:0.##} m leads + {chain.ExtensionMetres:0.##} m extensions\nRouted distance   {chain.RouteMetres:0.##} m");
            PanelList("Panels in series order", chain.Panels);
        }
        if (stats.Unconnected.Count > 0)
            PanelList($"Unconnected panels ({stats.Unconnected.Count})", stats.Unconnected);
    }
}
