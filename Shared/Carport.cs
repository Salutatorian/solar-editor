namespace SolarEditor;

enum ColumnLayout { CentreT, CentreY, Edges }

record ExtraBeam(bool DownSlope, float X, float Y, float Drop, float Length, float Width, float Depth);

record Carport(ColumnLayout Layout = ColumnLayout.CentreY, bool DoubleStalls = true,
    float StallWidth = 2.7f, float LeftInset = .6f, float RightInset = .6f, float RowOffset = 0,
    float EdgeInset = .45f, float PostWidth = .21f, float BeamWidth = .17f, float BeamDepth = .29f,
    float PurlinDepth = .105f, float PurlinPitch = 1.15f, ExtraBeam[]? Beams = null)
{
    // Preserve both end setbacks and distribute whole parking bays between them.
    public (float First, float Step, int Count) Bays(float width)
    {
        float left = Math.Clamp(LeftInset, 0, width * .45f);
        float right = Math.Clamp(RightInset, 0, width * .45f);
        float run = width - left - right;
        float target = Math.Max(.5f, StallWidth) * (DoubleStalls ? 2 : 1);
        int count = Math.Max(1, (int)MathF.Ceiling(run / target - .0001f));
        return (left - width / 2, run / count, count);
    }

    public (float First, float Step, int Count) Rails(float length)
    {
        float run = length - Math.Min(.16f, length * .2f);
        int count = Math.Max(1, (int)MathF.Ceiling(run / Math.Max(.12f, PurlinPitch)));
        return (-run / 2, run / count, count);
    }
}

partial class Scene
{
    static readonly Vector3 Steel = new(.44f), Galvanized = new(.72f), EndCap = new(.29f);

    void CarportMember(Face f, ExtraBeam b)
    {
        var along = b.DownSlope ? f.V : f.U;
        var across = b.DownSlope ? f.U : f.V;
        var centre = f.Point(b.X, b.Y, -b.Drop - b.Depth / 2);
        float flange = Math.Min(b.Depth * .15f, Math.Clamp(b.Width * .08f, .004f, .025f));
        Box(centre, along, across, f.N, b.Length, flange * .8f, b.Depth - 2 * flange, Steel);
        for (int i = 0; i < 2; i++)
        {
            var rim = centre + f.N * (Sign(i) * (b.Depth - flange) / 2);
            Box(rim, along, across, f.N, b.Length, b.Width, flange, Galvanized);
            var cap = centre + along * (Sign(i) * b.Length / 2);
            Box(cap, along, across, f.N, .008f, b.Width, b.Depth, EndCap);
        }
    }

    void CarportGeometry(Roof r)
    {
        var frame = r.Frame ?? new Carport();
        var f = r.Faces().First();
        var bays = frame.Bays(f.W);
        var rails = frame.Rails(f.H);
        float depth = frame.PurlinDepth + frame.BeamDepth;
        float post = frame.PostWidth;
        float edge = f.H / 2 - Math.Clamp(frame.EdgeInset, 0, f.H * .45f);
        float row = Math.Clamp(frame.RowOffset, -f.H * .45f, f.H * .45f);

        void Column(float x, float y)
        {
            var top = f.Point(x, y, -depth);
            var foot = top - Up * top.Y;
            float baseWidth = post * 1.8f;
            float pad = Math.Clamp(top.Y * .06f, .02f, .16f);
            Box(foot + Up * (pad / 2), r.East, r.South, Up, baseWidth + .14f, baseWidth + .14f, pad, Concrete);
            Box(foot + Up * (pad + .012f), r.East, r.South, Up, baseWidth, baseWidth, .024f, EndCap);
            for (int i = 0; i < 4; i++)
            {
                var anchor = foot + Up * (pad + .024f) + (r.East * Sign(i % 2) + r.South * Sign(i / 2)) * (baseWidth * .37f);
                Beam(anchor, anchor + Up * .027f, .018f, Galvanized, 6);
            }
            float start = pad + .024f;
            float height = Math.Max(.01f, top.Y - start - .01f);
            Box(foot + Up * (start + height / 2), r.East, r.South, Up, post, post, height, Steel);
            Block(f, x, y, -depth - .012f, Math.Max(post, frame.BeamWidth) + .085f, post + .16f, .024f, EndCap);
            if (frame.Layout != ColumnLayout.CentreY) return;

            // Each brace terminates on the actual slope, including offset columns.
            for (int i = 0; i < 2; i++)
            {
                float endY = y + (Sign(i) * f.H / 2 - y) * .67f;
                var end = f.Point(x, endY, -depth);
                var root = top - Up * Math.Min(height * .55f, Math.Max(.72f, Math.Abs(endY - y) * .6f));
                var axis = Vector3.Normalize(end - root);
                float side = Math.Min(frame.BeamWidth * .8f, post * .62f);
                Box((end + root) / 2, f.U, axis, Vector3.Cross(axis, f.U), side, Vector3.Distance(root, end), side, Steel);
                Block(f, x, endY, -depth - .01f, frame.BeamWidth + .02f, side * 1.8f, .02f, EndCap);
            }
        }

        for (int i = 0; i <= bays.Count; i++)
        {
            float x = bays.First + bays.Step * i;
            CarportMember(f, new(true, x, 0, frame.PurlinDepth, f.H, frame.BeamWidth, frame.BeamDepth));
            if (frame.Layout == ColumnLayout.Edges)
            {
                Column(x, -edge);
                Column(x, edge);
            }
            else Column(x, row);
        }
        for (int i = 0; i <= rails.Count; i++)
            CarportMember(f, new(false, 0, rails.First + rails.Step * i, 0, f.W, .088f, frame.PurlinDepth));
        foreach (var beam in frame.Beams ?? []) CarportMember(f, beam);
    }

    void CarportFoot(Face deck, Vector2 local)
    {
        var rails = (deck.Roof.Frame ?? new Carport()).Rails(deck.H);
        float index = Math.Clamp(MathF.Round((local.Y - rails.First) / rails.Step), 0, rails.Count);
        float nearest = rails.First + index * rails.Step;
        float gap = Math.Abs(local.Y - nearest);
        if (gap <= .035f) return;
        float middle = (local.Y + nearest) / 2;
        Block(deck, local.X, middle, -.007f, .085f, gap + .065f, .014f, Galvanized);
        Block(deck, local.X, middle, -.032f, .015f, gap + .03f, .038f, Steel);
        Block(deck, local.X, nearest, .005f, .094f, .055f, .01f, EndCap);
    }
}
