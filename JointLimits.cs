using System.Numerics;

namespace SolarEditor;

internal static class JointLimits
{
    // Evaluate the common rim in double precision, especially near tangency.
    readonly record struct V(double X, double Y, double Z)
    {
        public V(Vector3 p) : this(p.X, p.Y, p.Z) { }
        public Vector3 Single => new((float)X, (float)Y, (float)Z);
        public double Dot(V p) => X * p.X + Y * p.Y + Z * p.Z;
        public double Squared => Dot(this);
        public static V operator +(V p, V q) => new(p.X + q.X, p.Y + q.Y, p.Z + q.Z);
        public static V operator -(V p, V q) => new(p.X - q.X, p.Y - q.Y, p.Z - q.Z);
        public static V operator *(V p, double k) => new(p.X * k, p.Y * k, p.Z * k);
    }

    static V Ball(V q, V center, double radius)
    {
        var delta = q - center;
        return delta.Squared <= radius * radius ? q : center + delta * (radius / Math.Sqrt(delta.Squared));
    }

    // Applies both to spheres in space and to disks in a common plane.
    static V Lens(V q, V a, double ra, V b, double rb)
    {
        var pa = Ball(q, a, ra);
        if ((pa - b).Squared <= rb * rb) return pa;
        var pb = Ball(q, b, rb);
        if ((pb - a).Squared <= ra * ra) return pb;

        // Neither single-constraint optimum works, so both lengths are tight.
        var ab = b - a;
        double distance = Math.Sqrt(ab.Squared);
        if (distance <= Math.Abs(ra - rb)) return ra <= rb ? pa : pb;
        var axis = ab * (1 / distance);
        double x = .5 * (distance + (ra - rb) * (ra + rb) / distance);
        var center = a + axis * x;
        if (distance >= ra + rb) return center;
        double radiusSquared = Math.Max(0, (ra - x) * (ra + x));
        var radial = q - center;
        radial -= axis * radial.Dot(axis);
        return radial.Squared == 0 ? center : center + radial * Math.Sqrt(radiusSquared / radial.Squared);
    }

    public static Vector3 Constrain(Vector3 desired, Vector3 current, Vector3 a, float lengthA,
        Vector3 b, float lengthB, Face? deck = null)
    {
        if (lengthA < 0 || lengthB < 0 || !float.IsFinite(lengthA) || !float.IsFinite(lengthB)) return current;
        if (lengthA == 0) return a;
        if (lengthB == 0) return b;

        V q = new(desired), ca = new(a), cb = new(b);
        if (!double.IsFinite(q.Squared)) return current;
        double ra = lengthA, rb = lengthB;
        V origin = new(deck?.Center ?? default), normal = new(deck?.N ?? default);
        if (normal.Squared > 0) normal *= 1 / Math.Sqrt(normal.Squared);
        double Height(V p) => (p - origin).Dot(normal);
        bool Feasible(Vector3 point)
        {
            V p = new(point);
            return (p - ca).Squared <= ra * ra && (p - cb).Squared <= rb * rb &&
                Vector3.Distance(point, a) <= lengthA && Vector3.Distance(point, b) <= lengthB &&
                (deck == null || Height(p) >= 0 && Vector3.Dot(point - deck.Center, deck.N) >= 0);
        }

        if (Feasible(desired)) return desired;
        var result = Lens(q, ca, ra, cb, rb);
        if (deck != null && Height(result) < 0)
        {
            // By convexity the constrained optimum must be on the roof. Slice
            // both spheres there and project onto the intersection of the two disks.
            double ha = Height(ca), hb = Height(cb);
            if (Math.Abs(ha) > ra || Math.Abs(hb) > rb) return current;
            result = Lens(q - normal * Height(q),
                ca - normal * ha, Math.Sqrt((ra - ha) * (ra + ha)),
                cb - normal * hb, Math.Sqrt((rb - hb) * (rb + hb)));
        }

        var rounded = result.Single;
        if (Feasible(rounded)) return rounded;

        // Rounding a boundary point to float can stretch one lead. Find the
        // nearest safe rounding first, even for a tangential drag along the roof.
        static float Step(float value, int direction) => direction switch
        {
            -1 => MathF.BitDecrement(value), 1 => MathF.BitIncrement(value), _ => value
        };
        Vector3 best = current;
        double error = double.PositiveInfinity;
        for (int x = -1; x <= 1; ++x)
        for (int y = -1; y <= 1; ++y)
        for (int z = -1; z <= 1; ++z)
        {
            Vector3 p = new(Step(rounded.X, x), Step(rounded.Y, y), Step(rounded.Z, z));
            double d = (new V(p) - result).Squared;
            if (d < error && Feasible(p)) { best = p; error = d; }
        }
        if (double.IsFinite(error)) return best;

        // At extremely thin intersections retreat toward the known feasible point.
        V start = new(current);
        double lo = 0, hi = 1;
        for (int i = 0; i < 32; ++i)
        {
            double mid = (lo + hi) / 2;
            var p = (start + (result - start) * mid).Single;
            if (Feasible(p)) { lo = mid; best = p; }
            else hi = mid;
        }
        return best;
    }
}
