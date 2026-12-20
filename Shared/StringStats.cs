namespace SolarEditor;

record SeriesString(IReadOnlyList<Unit> Panels, float Vmp, float RatedWatts, float? AvailableDcWatts,
    float RouteMetres, float LeadMetres, float ExtensionMetres)
{
    public int PanelCount => Panels.Count;
    public int OpenNegative => Panels[0].Id;
    public int OpenPositive => Panels[^1].Id;
    public float CableMetres => LeadMetres + ExtensionMetres;
}

record StringStats(IReadOnlyList<SeriesString> Strings, IReadOnlyList<Unit> Unconnected,
    float RatedWatts, float? AvailableDcWatts)
{
    public int StringCount => Strings.Count;
    public int ConnectedCount => Strings.Sum(s => s.PanelCount);
    public int PanelCount => ConnectedCount + Unconnected.Count;

    public static StringStats Calculate(Project project, IReadOnlyDictionary<int, Power> power)
    {
        var panels = project.Units.Where(u => !u.Empty).ToDictionary(u => u.Id);
        var outgoing = project.Cables.ToDictionary(c => c.Positive);
        var incoming = project.Cables.Select(c => c.Negative).ToHashSet();
        var visited = new HashSet<int>();
        var strings = new List<SeriesString>();

        float? Available(IEnumerable<Unit> units)
        {
            float total = 0;
            foreach (var unit in units)
            {
                if (!power.TryGetValue(unit.Id, out var estimate)) return null;
                total += estimate.Watts;
            }
            return total;
        }

        // Follow each positive-to-negative connection starting at a free negative lead.
        // Traverse by panel ID so cable insertion order has no effect on string numbering.
        foreach (int start in outgoing.Keys.Where(id => !incoming.Contains(id)).Order())
        {
            var chain = new List<Unit>();
            float route = 0, leads = 0, extensions = 0;
            int id = start;
            while (true)
            {
                if (!visited.Add(id) || !panels.TryGetValue(id, out var unit))
                    throw new InvalidDataException("A string reuses a panel or references a missing panel.");
                chain.Add(unit);
                if (!outgoing.TryGetValue(id, out var cable)) break;
                var reach = project.Reach(cable);
                route += reach.Required;
                leads += unit.Module.LengthOf(true) + panels[cable.Negative].Module.LengthOf(false);
                extensions += cable.Extension;
                id = cable.Negative;
            }
            strings.Add(new(chain, chain.Sum(u => u.Module.Volts), chain.Sum(u => u.Module.Watts),
                Available(chain), route, leads, extensions));
        }
        if (visited.Count != project.Cables.Count + strings.Count)
            throw new InvalidDataException("A string has no open ends.");
        var loose = panels.Values.Where(p => !visited.Contains(p.Id)).OrderBy(p => p.Id).ToList();
        return new(strings, loose, panels.Values.Sum(p => p.Module.Watts), Available(panels.Values));
    }
}
