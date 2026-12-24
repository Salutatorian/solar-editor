using System.Numerics;

namespace SolarEditor;

partial class Scene
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Vector2[]> WireCircles = new();

    public void WireTube(IReadOnlyList<Vector3> path, float radius, int sides = 10, Vector3? jacket = null)
    {
        if (path.Count < 2 || !float.IsFinite(radius) || radius <= 0) return;
        sides = Math.Clamp(sides, 3, 64);
        Span<Vector3> points = path.Count <= 128 ? stackalloc Vector3[path.Count] : new Vector3[path.Count];
        int count = 0;
        for (int i = 0; i < path.Count; ++i)
        {
            var p = path[i];
            if (!float.IsFinite(p.LengthSquared())) return;
            if (count == 0 || Vector3.DistanceSquared(points[count - 1], p) > 1e-14f)
                points[count++] = p;
        }
        if (count < 2) return;

        var circle = WireCircles.GetOrAdd(sides, static n =>
        {
            var samples = new Vector2[n + 1];
            for (int j = 0; j < n; ++j)
            {
                var (sin, cos) = MathF.SinCos(j * MathF.Tau / n);
                samples[j] = new(cos, sin);
            }
            samples[n] = samples[0]; // Exact seam positions with separate texture coordinates.
            return samples;
        });
        Vector3 rubber = jacket ?? new(.10f);
        int material = jacket.HasValue ? 11 : 10;
        int stride = sides + 1, previous = -1;
        float distance = 0;
        Vector3 last = default, tangent = default, u = default;
        Vertices.EnsureCapacity(Vertices.Count + (count + 2) * stride);
        Indices.EnsureCapacity(Indices.Count + 6 * count * sides);

        void Ring(Vector3 center, Vector3 direction)
        {
            int start = Vertices.Count;
            if (previous < 0)
            {
                var reference = Math.Abs(direction.Y) < .9f ? Vector3.UnitY : Vector3.UnitX;
                u = Vector3.Normalize(Vector3.Cross(direction, reference));
            }
            else
            {
                // Parallel transport by the shortest rotation between consecutive tangents.
                var sum = tangent + direction;
                float denominator = Vector3.Dot(sum, sum);
                if (denominator > 1e-8f) u -= sum * (2 * Vector3.Dot(u, sum) / denominator);
                u = Vector3.Normalize(u - direction * Vector3.Dot(direction, u));
                distance += Vector3.Distance(center, last);
            }
            var v = Vector3.Cross(direction, u);
            for (int j = 0; j <= sides; ++j)
            {
                Vector3 radial = u * circle[j].X + v * circle[j].Y;
                Vertices.Add(new(center + radial * radius, radial, rubber, new((float)j / sides, distance), material));
                if (previous < 0 || j == 0) continue;
                int a = previous + j, b = start + j;
                Indices.Add(a - 1); Indices.Add(a); Indices.Add(b);
                Indices.Add(a - 1); Indices.Add(b); Indices.Add(b - 1);
            }
            previous = start;
            tangent = direction;
            last = center;
        }

        void Cap(int ring, Vector3 center, Vector3 direction, bool start)
        {
            // Duplicate the rim for a sharp transition from radial to axial normals.
            int hub = Vertices.Count;
            var normal = start ? -direction : direction;
            Vertices.Add(new(center, normal, rubber, new(.5f), material));
            for (int j = 0; j < sides; ++j)
            {
                Vertices.Add(new(Vertices[ring + j].Point, normal, rubber, new Vector2(.5f) + .5f * circle[j], material));
                int a = hub + 1 + j, b = hub + 1 + (j + 1) % sides;
                Indices.Add(hub); Indices.Add(start ? b : a); Indices.Add(start ? a : b);
            }
        }

        Vector3 incoming = Vector3.Normalize(points[1] - points[0]);
        Ring(points[0], incoming);
        Cap(previous, points[0], incoming, true);
        for (int i = 1; i < count - 1; ++i)
        {
            var p = points[i];
            var outgoing = Vector3.Normalize(points[i + 1] - p);
            float cosTurn = Math.Clamp(Vector3.Dot(incoming, outgoing), -1, 1);
            if (cosTurn < -.9999f)
            {
                // A retraced segment has no unique bend plane. Close both ends of the fold.
                Ring(p, incoming);
                Cap(previous, p, incoming, false);
                previous = -1;
                Ring(p, outgoing);
                Cap(previous, p, outgoing, true);
            }
            else if (cosTurn < .92f)
            {
                // Round abrupt guide turns. Adjacent bends each consume less than half a span.
                float turn = MathF.Acos(cosTurn);
                float halfTan = MathF.Tan(turn * .5f);
                float trim = Math.Min(3 * radius * halfTan, .45f * Math.Min(
                    Vector3.Distance(p, points[i - 1]), Vector3.Distance(p, points[i + 1])));
                float bendRadius = trim / halfTan;
                if (bendRadius > radius * 1.05f)
                {
                    var toward = Vector3.Normalize(outgoing - incoming * cosTurn);
                    var entry = p - incoming * trim;
                    Ring(entry, incoming);
                    int steps = (int)MathF.Ceiling(turn / (MathF.PI / 12));
                    for (int j = 1; j < steps; ++j)
                    {
                        var (sin, cos) = MathF.SinCos(turn * j / steps);
                        Ring(entry + bendRadius * (incoming * sin + toward * (1 - cos)), incoming * cos + toward * sin);
                    }
                    Ring(p + outgoing * trim, outgoing);
                }
                else Ring(p, Vector3.Normalize(incoming + outgoing));
            }
            else Ring(p, Vector3.Normalize(incoming + outgoing));
            incoming = outgoing;
        }
        Ring(points[count - 1], incoming);
        Cap(previous, points[count - 1], incoming, false);
    }
}
