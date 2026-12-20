using System.Numerics;

namespace SolarEditor;

static class LeadPhysics
{
    public static Vector3 Limit(Vector3 origin, Vector3 desired, float length)
    {
        if (length <= 0 || !float.IsFinite(length)) return origin;
        Vector3 delta = desired - origin;
        float span = delta.Length();
        if (!float.IsFinite(span)) return origin;
        if (span <= length) return desired;
        return origin + delta * (length / span);
    }

    const int Segments = 32;
    static readonly Vector2[] Bend = Enumerable.Range(0, Segments + 1).Select(i =>
    {
        float a = MathF.PI * i / Segments;
        return new Vector2(MathF.Sin(a), -.5f * MathF.Sin(2 * a));
    }).ToArray();

    public static List<Vector3> Hang(Vector3 origin, Vector3 tip, float length, Face? deck = null)
    {
        Vector3 n = deck == null ? Vector3.UnitY : Vector3.Normalize(deck.N);
        Vector3 floor = deck?.Center ?? default;
        float Height(Vector3 p) => Vector3.Dot(p - floor, n);
        if (deck != null)
        {
            // Projection onto a half-space can only shorten the requested span.
            origin -= n * Math.Min(0, Height(origin));
            tip -= n * Math.Min(0, Height(tip));
        }
        tip = Limit(origin, tip, length);
        var delta = tip - origin;
        float span = delta.Length();
        if (!float.IsFinite(length) || length - span < 1e-6f) return [origin, tip];

        // Free catenary, evaluated at equal arc lengths under world gravity. Solve
        // sinh(u)/u = sqrt(L²-dy²)/dx. The effective horizontal span keeps the
        // bottom of a nearly vertical fold rounded instead of doubling back on itself.
        Vector3 horizontal = new(delta.X, 0, delta.Z);
        double dy = delta.Y, L = length;
        double q = Math.Sqrt((L - dy) * (L + dy));
        double width = Math.Max(horizontal.Length(), .22 * q);
        double low = 0, high = 4;
        for (int i = 0; i < 25; ++i)
        {
            double u = (low + high) * .5;
            if (width * Math.Sinh(u) < q * u) low = u;
            else high = u;
        }
        double a = width / (2 * high);
        double vertex = (L - dy / Math.Tanh(high)) * .5;
        double y0 = Math.Sqrt(vertex * vertex + a * a), x0 = Math.Asinh(vertex / a);
        float clearance = deck == null ? 0 : Math.Max(0, Math.Min(.0045f, Math.Min(Height(origin), Height(tip))));
        Span<Vector3> path = stackalloc Vector3[Segments + 1];
        path[0] = origin;
        path[Segments] = tip;
        bool landed = false;
        for (int i = 1; i < Segments; ++i)
        {
            double s = L * i / Segments - vertex;
            float t = (float)((Math.Asinh(s / a) + x0) / (2 * high));
            float y = (float)(Math.Sqrt(s * s + a * a) - y0);
            Vector3 p = origin + horizontal * t + Vector3.UnitY * y;
            if (deck != null && Height(p) < clearance)
            {
                p += (clearance - Height(p)) * n;
                landed = true;
            }
            path[i] = p;
        }
        if (landed)
        {
            // Smooth the transition into contact while keeping the curve in the half-space.
            var previous = path[0];
            for (int i = 1; i < Segments; ++i)
            {
                var current = path[i];
                path[i] = .5f * current + .25f * (previous + path[i + 1]);
                previous = current;
            }
        }

        // Contact redirects the remaining length across the roof. For short spans
        // widen this arc into a loop so both descending legs remain distinguishable.
        var along = delta - n * Vector3.Dot(n, delta);
        float reach = along.Length();
        var forward = reach > 1e-6f ? along / reach : deck?.U ?? Vector3.UnitX;
        var sideways = Vector3.Normalize(Vector3.Cross(n, forward));
        float loop = Math.Clamp(1 - 2 * reach / length, 0, 1);
        Span<Vector3> offsets = stackalloc Vector3[Segments + 1];
        offsets[0] = offsets[Segments] = Vector3.Zero;
        for (int i = 1; i < Segments; ++i)
            offsets[i] = sideways * Bend[i].X + forward * (loop * Bend[i].Y);

        // Solve for the rendered polyline's actual length, including discretization.
        // Its length is convex in bend amplitude, with zero in the admissible interval.
        float lo = 0, hi = length;
        for (int j = 0; j < 22; ++j)
        {
            float amplitude = (lo + hi) * .5f;
            double total = 0;
            Vector3 previous = origin;
            for (int i = 1; i <= Segments; ++i)
            {
                Vector3 point = path[i] + amplitude * offsets[i];
                total += Vector3.Distance(point, previous);
                previous = point;
            }
            if (total > length) hi = amplitude;
            else lo = amplitude;
        }
        var result = new List<Vector3>(Segments + 1) { origin };
        for (int i = 1; i < Segments; ++i) result.Add(path[i] + lo * offsets[i]);
        result.Add(tip);
        return result;
    }
}
