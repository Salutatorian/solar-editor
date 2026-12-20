namespace SolarEditor;

partial class Project
{
    // Resting geometry is a function of the current layout. It never owns a rack,
    // changes the panel's placement coordinates, or replaces its mounting preset.
    public Unit Resting(Unit unit) => Resting(unit, Units);

    static Unit Resting(Unit unit, List<Unit> candidates)
    {
        Unit At(float tilt, float lift) =>
            unit.RestTilt == tilt && unit.RestLift == lift ? unit : unit with { RestTilt = tilt, RestLift = lift };

        if (!unit.Loose) return At(0, 0);

        // Use the largest supported area to choose the orientation when spanning racks.
        // Start from the unrotated height, independent of where the panel rested last.
        List<Unit>? nearby = null;
        float bestArea = 0;
        float tilt = 0;
        int bestId = int.MaxValue;
        foreach (var rack in candidates)
        {
            if (!rack.HasMount || !rack.Empty && !Extrusion.Allowed(rack.Mount.Type) || rack.Id == unit.Id ||
                rack.RoofId != unit.RoofId || rack.Side != unit.Side) continue;

            var (left,right)=Extrusion.Bounds(rack);
            float overlapX = Math.Min(unit.X + unit.Width / 2, rack.X + right)
                           - Math.Max(unit.X - unit.Width / 2, rack.X + left);
            if (overlapX <= .0001f || Math.Abs(unit.Y - rack.Y) >= (unit.Height + rack.Footprint) / 2 - .0001f)
                continue;

            (nearby ??= []).Add(rack);
            float half = unit.Height * .5f * MathF.Cos(rack.Mount.Tilt * Rad);
            float overlapY = Math.Min(unit.Y + half, rack.Y + rack.Footprint / 2)
                           - Math.Max(unit.Y - half, rack.Y - rack.Footprint / 2);
            float area = overlapX * overlapY;
            if (overlapY > .0001f && (area > bestArea || area == bestArea && rack.Id < bestId))
            {
                bestArea = area;
                bestId = rack.Id;
                tilt = rack.Mount.Tilt;
            }
        }
        if (nearby == null) return At(0, 0);

        // Both planes are linear in the deck's Y coordinate. The greater difference
        // at either end of the overlap clears the full span, including a taller rack.
        float slope = MathF.Tan(tilt * Rad);
        float halfSpan = unit.Height * .5f * MathF.Cos(tilt * Rad);
        float halfRise = unit.Height * .5f * MathF.Abs(MathF.Sin(tilt * Rad));
        float lift = 0;
        foreach (var rack in nearby)
        {
            float start = Math.Max(unit.Y - halfSpan, rack.Y - rack.Footprint / 2);
            float end = Math.Min(unit.Y + halfSpan, rack.Y + rack.Footprint / 2);
            if (end <= start) continue;
            float rackSlope = MathF.Tan(rack.Mount.Tilt * Rad);
            float y = slope >= rackSlope ? end : start;
            float rackHeight = rack.Mount.Lift + rack.HalfRise - (y - rack.Y) * rackSlope;
            float requiredLift = rackHeight + (y - unit.Y) * slope - halfRise;
            lift = Math.Max(lift, requiredLift);
        }
        // Empty supports are picked at rail height. There is no artificial air
        // layer between the panel base and the extrusion.
        return At(tilt, lift);
    }

    public void RestPanels()
    {
        var racks = Units.FindAll(unit => unit.HasMount);
        for (int i = 0; i < Units.Count; i++)
        {
            var unit = Units[i];
            var placed = Resting(unit, racks);
            if (!ReferenceEquals(unit, placed)) Units[i] = placed;
        }
    }
}
