using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SolarEditor;

sealed class BoltSection : FrameworkElement
{
    readonly double thickness, boltLength, fixture, hole, diameter, minEmbed;
    readonly string material;

    public BoltSection(float thickness, float boltLength, float fixture, float hole, float diameter, float minEmbed, string material)
    {
        this.thickness = Math.Max(0, thickness);
        this.boltLength = Math.Max(0, boltLength);
        this.fixture = Math.Max(0, fixture);
        this.hole = Math.Max(0, hole);
        this.diameter = Math.Max(0, diameter);
        this.minEmbed = Math.Max(0, minEmbed);
        this.material = material;
        Height = 176;
        IsHitTestVisible = false;
        Loaded += (_, _) => UiTheme.Changed += InvalidateVisual;
        Unloaded += (_, _) => UiTheme.Changed -= InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        const double width = 256, centre = 128, head = 23, bottom = 135;
        double scale = Math.Min(ActualWidth / width, ActualHeight / 176);
        if (scale <= 0) return;
        dc.PushTransform(new TranslateTransform((ActualWidth - width * scale) / 2, 0));
        dc.PushTransform(new ScaleTransform(scale, scale));

        double penetration = Math.Max(0, boltLength - fixture);
        double embed = Math.Min(thickness, penetration);
        double range = Math.Max(1, Math.Max(thickness, Math.Max(penetration, hole)));
        // Expand thin layers while preserving coincident edges and the order of depths.
        double surface = head + (fixture == 0 ? 0 : Math.Clamp((bottom - head) * fixture / (range + fixture), 11, 32));
        double underside = surface + (bottom - surface) * thickness / range;
        if (thickness > 0) underside = Math.Max(underside, surface + 9);
        double Depth(double mm) => mm <= thickness
            ? surface + (underside - surface) * mm / Math.Max(.0001, thickness)
            : underside + (bottom - underside) * (mm - thickness) / (range - thickness);
        double tip = boltLength < fixture ? head + (surface - head) * boltLength / fixture : Depth(penetration);
        double bore = Depth(hole);
        double radius = Math.Clamp(.5 * diameter * (bottom - surface) / range, 4.5, 10);
        double clearance = radius + 3;

        var ink = new Pen(UiTheme.Ink, 1);
        var fine = new Pen(UiTheme.Muted, .8);
        var hatch = new Pen(UiTheme.Dark ? UiTheme.Rule : Brushes.Silver, .8);
        var highlight = new Pen(UiTheme.Dark ? UiTheme.Surface : Brushes.Gainsboro, .9);
        var hidden = new Pen(UiTheme.Dark ? UiTheme.Muted : Brushes.Gray, 1) { DashStyle = DashStyles.Dash };
        var bolt = UiTheme.Dark ? UiTheme.Muted : Brushes.DimGray;
        void Line(double x, double y, double x2, double y2, Pen pen) =>
            dc.DrawLine(pen, new Point(x, y), new Point(x2, y2));
        void Box(double x, double y, double w, double h, Brush fill, Pen? outline = null) =>
            dc.DrawRectangle(fill, outline, new Rect(x, y, w, h));
        string Mm(double value) => $"{value:0.##} mm";
        double pixels = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Text(string value, double x, double y, bool bold = false, double maxWidth = 68, int lines = 1)
        {
            var font = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            var text = new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                font, bold ? 11.5 : 11, bold ? UiTheme.Ink : UiTheme.Muted, pixels)
            {
                MaxTextWidth = maxWidth, MaxLineCount = lines, Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center
            };
            dc.DrawText(text, new Point(x - maxWidth / 2, y - text.Height / 2));
        }

        // Hatch the solid substrate and leave the drilled pocket unshaded.
        const double left = 88, right = 168;
        if (thickness > 0)
        {
            var slab = new Rect(left, surface, right - left, underside - surface);
            dc.DrawRectangle(UiTheme.Dark ? UiTheme.Canvas : Brushes.WhiteSmoke, ink, slab);
            dc.PushClip(new RectangleGeometry(slab));
            for (double x = left - slab.Height; x < right; x += 8)
                Line(x, underside, x + slab.Height, surface, hatch);
            dc.Pop();
        }
        if (hole > 0)
        {
            double end = Math.Min(underside, bore);
            Box(centre - clearance, surface - .5, clearance * 2, end - surface + 1, UiTheme.Surface);
            foreach (int sign in new[] { -1, 1 })
            {
                double edge = centre + sign * clearance;
                Line(edge, surface, edge, end, fine);
                if (bore > underside) Line(edge, underside, edge, bore, hidden);
            }
            Line(centre - clearance, bore, centre + clearance, bore, hole >= thickness ? hidden : ink);
        }
        if (fixture > 0)
        {
            Box(95, head, 66, surface - head, hatch.Brush, ink);
            Line(95, surface - 3, 161, surface - 3, fine);
        }

        double headRadius = radius * 1.65;
        Box(centre - headRadius, head - 12, headRadius * 2, 9, bolt, ink);
        Line(centre - radius, head - 12, centre - radius, head - 3, ink);
        Line(centre + radius, head - 12, centre + radius, head - 3, ink);
        Box(centre - headRadius - 3, head - 3, headRadius * 2 + 6, 3, UiTheme.Dark ? UiTheme.Rule : Brushes.LightGray, ink);
        if (tip > head)
        {
            double end = tip - Math.Min(5, (tip - head) * .2);
            Box(centre - radius, head, radius * 2, end - head, bolt, ink);
            var point = new StreamGeometry();
            using (var path = point.Open())
            {
                path.BeginFigure(new Point(centre - radius, end), true, true);
                path.LineTo(new Point(centre, tip), true, false);
                path.LineTo(new Point(centre + radius, end), true, false);
            }
            dc.DrawGeometry(bolt, ink, point);
            for (double t = head + 3; t <= end; t += 4)
            {
                Line(centre - radius - 1, t, centre + radius + 1, t - 2, ink);
                Line(centre - radius, t - 1.2, centre + radius, t - 3, highlight);
            }
        }

        void Dimension(double x, double y1, double y2, double near, double labelX, string name, double value)
        {
            double y = Math.Clamp((y1 + y2) / 2, 59, 81);
            Line(x, y1, near, y1, fine);
            Line(x, y2, near, y2, fine);
            Line(x, y1, x, y2, fine);
            Line(x - 2, y1 + 2, x + 2, y1 - 2, ink);
            Line(x - 2, y2 + 2, x + 2, y2 - 2, ink);
            if (y > y2 + 2) Line(x, y2, x, y, hidden);
            Line(x, y, x + Math.Sign(labelX - x) * 9, y, fine);
            Text(name, labelX, y - 7);
            Text(Mm(value), labelX, y + 7, true);
        }
        Dimension(78, head, tip, 94, 34, "Bolt", boltLength);
        Dimension(178, surface, bore, 162, 222, "Hole", hole);
        Text($"Ø {Mm(diameter)}", 34, 12, true);
        Line(66, 12, centre - headRadius - 1, 12, fine);
        Text("Stack", 222, 10);
        Text(Mm(fixture), 222, 24, true);
        Line(162, (head + surface) / 2, 186, 21, fine);

        Text(material, 34, 110, lines: 2);
        Text(Mm(thickness), 34, 132, true);
        Line(67, 120, 87, 120, fine);
        Line(87, 120, 87, underside, fine);
        double margin = thickness + fixture - boltLength;
        Text(margin < -.001 ? "Protrudes" : "Tip margin", 222, 112);
        Text(Mm(Math.Abs(margin)), 222, 126, true);
        Line(189, 120, 169, 120, fine);
        Line(169, 120, 169, tip, fine);
        Line(169, tip, centre + 2, tip, hidden);

        Line(0, 145, width, 145, hatch);
        Text($"Embedded  {Mm(embed)}", 64, 160, true, 126);
        Text(minEmbed>0?$"Reference  {Mm(minEmbed)}":"Layer section", 192, 160, false, 126);
        dc.Pop();
        dc.Pop();
    }
}
