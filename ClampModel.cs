using System.Text.Json.Serialization;

namespace SolarEditor;

record Clamp(int UnitId, int Row, int Edge, int NeighborId = 0, [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? Along=null)
{
    [JsonIgnore] public bool Mid => NeighborId != 0 || Edge==0;
    public Clamp Transfer(int from,int to)=>this with {UnitId=UnitId==from?to:UnitId,NeighborId=NeighborId==from?to:NeighborId};
}

record ClampSite(Clamp Key, Face Plane, float X, float Y, float Gap)
{
    public Vector3 Center => Plane.Point(X, Y, .008f);
}

static class ClampLayout
{
    public const float EndOffset = .013f;
    public const float MidGap = .022f;
    const float RailExtension = .050f;
    const float RailHalfWidth = .0225f;
    public const float MinGap = .012f;
    public const float MaxGap = .040f;
    // Allow float rounding on the largest 500 m decks.
    const float GapTolerance = .00003f;
    const float AlignmentTolerance = .001f;

    readonly record struct Panel(Unit Unit, Face Plane)
    {
        public float Left => Unit.X - Plane.W / 2;
        public float Right => Unit.X + Plane.W / 2;
        public float RowY(int row) => (row == 0 ? -.5f : .5f) * Plane.H * Unit.Mount.RailGap;

        public bool SharesRail(Panel right, int row, float gap)
        {
            if (!Unit.HasMount || !right.Unit.HasMount) return false;
            if (gap < MinGap - GapTolerance || gap > MaxGap + GapTolerance) return false;
            if (Math.Abs(Unit.Mount.Tilt - right.Unit.Mount.Tilt) > .001f) return false;
            // Coincident frame surfaces and actual rail rows matter, even for unlike frame sizes.
            var here = Plane.Point(Plane.W / 2 + gap, RowY(row));
            var there = right.Plane.Point(-right.Plane.W / 2, right.RowY(row));
            return Vector3.DistanceSquared(here, there) <= AlignmentTolerance * AlignmentTolerance;
        }

        public bool EndBlocked(int row, Panel other, float gap)
        {
            if (!Unit.HasMount) return false;
            // Reserve the rail overhang against a nearby frame and both overhangs
            // where the facing rails would occupy the same strip of deck.
            float offset = Unit.Y + (row == 0 ? -.5f : .5f) * Unit.Footprint * Unit.Mount.RailGap - other.Unit.Y;
            if (gap < RailExtension - GapTolerance && Math.Abs(offset) < other.Unit.Footprint / 2 + RailHalfWidth)
                return true;
            if (!other.Unit.HasMount) return false;
            float otherRow = other.Unit.Footprint * other.Unit.Mount.RailGap / 2;
            return Math.Abs(Math.Abs(offset) - otherRow) < 2 * RailHalfWidth;
        }
    }

    public static List<ClampSite> Sites(Project p)
    {
        var sites = new List<ClampSite>();
        var panelsByFace = p.Units.Where(u => !u.Empty).ToLookup(u => (u.RoofId, u.Side));
        foreach (var deck in p.Roofs.SelectMany(roof => roof.Faces()))
        {
            var panels = panelsByFace[(deck.Roof.Id, deck.Index)]
                .Select(unit => new Panel(unit, unit.Plane(deck))).OrderBy(panel => panel.Left).ToArray();
            var blocked = new HashSet<Clamp>();
            for (int i = 0; i < panels.Length; i++)
            {
                var left = panels[i];
                for (int j = i + 1; j < panels.Length; j++)
                {
                    var right = panels[j];
                    float gap = right.Left - left.Right;
                    if (gap >= 2 * RailExtension - GapTolerance) break;
                    // Panels on different runs can overlap along the rail axis.
                    if (gap < -.0001f) continue;
                    for (int row = 0; row < 2; row++)
                    {
                        if (left.EndBlocked(row, right, gap)) blocked.Add(new(left.Unit.Id, row, 1));
                        if (right.EndBlocked(row, left, gap)) blocked.Add(new(right.Unit.Id, row, -1));
                        if (!left.SharesRail(right, row, gap)) continue;
                        var key = new Clamp(left.Unit.Id, row, 1, right.Unit.Id);
                        sites.Add(new(key, left.Plane, (left.Plane.W + gap) / 2, left.RowY(row), gap));
                    }
                }
            }

            foreach (var panel in panels.Where(panel => panel.Unit.HasMount))
            for (int row = 0; row < 2; row++)
            for (int edge = -1; edge <= 1; edge += 2)
            {
                var key = new Clamp(panel.Unit.Id, row, edge);
                if (!blocked.Contains(key))
                    sites.Add(new(key, panel.Plane, edge * (panel.Plane.W / 2 + EndOffset), panel.RowY(row), 0));
            }
        }
        return sites;
    }
}
