using Godot;

namespace BadVeggies.World;

/// <summary>
/// Triangles somebody can stand on and bump into. A person is an upright cylinder that never turns, so walls are a flat
/// problem: cut each triangle to the heights between knee and head, look at it from above, and step away from it.
/// </summary>
public sealed class Solids
{
    public const float Shoulder = 0.26f, Tall = 1.82f, Knee = 0.42f;
    private const float Cell = 0.5f;

    /// <param name="Low">Furniture: stops you however low it is, instead of being climbed like a stair.</param>
    private readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal, bool Low);

    private readonly Face[] _faces;
    private readonly int[][] _cells;
    private readonly Vector2 _corner;
    private readonly int _across, _down;

    public Solids(IEnumerable<(Vector3 A, Vector3 B, Vector3 C, bool Low)> triangles)
    {
        _faces = [.. triangles.Select(t => new Face(t.A, t.B, t.C, (t.C - t.A).Cross(t.B - t.A).Normalized(), t.Low)).Where(f => f.Normal != Vector3.Zero)];
        var min = _faces.Aggregate(Vector3.Inf, (m, f) => m.Min(f.A).Min(f.B).Min(f.C));
        var max = _faces.Aggregate(-Vector3.Inf, (m, f) => m.Max(f.A).Max(f.B).Max(f.C));
        const float margin = Shoulder + 0.05f;
        _corner = new Vector2(min.X - margin, min.Z - margin);
        (_across, _down) = ((int)((max.X + margin - _corner.X) / Cell) + 1, (int)((max.Z + margin - _corner.Y) / Cell) + 1);
        var cells = new List<int>[_across * _down];
        for (int i = 0; i < _faces.Length; i++)
        {
            var f = _faces[i];
            Vector3 low = f.A.Min(f.B).Min(f.C), high = f.A.Max(f.B).Max(f.C);
            for (int z = (int)((low.Z - margin - _corner.Y) / Cell); z <= (int)((high.Z + margin - _corner.Y) / Cell); z++)
                for (int x = (int)((low.X - margin - _corner.X) / Cell); x <= (int)((high.X + margin - _corner.X) / Cell); x++)
                    (cells[z * _across + x] ??= []).Add(i);
        }
        _cells = [.. cells.Select(c => c?.ToArray() ?? [])];
    }

    /// <summary>The twelve triangles of a box.</summary>
    public static IEnumerable<(Vector3, Vector3, Vector3, bool)> Box(Aabb box, Transform3D at, bool low)
    {
        Vector3 P(int i) => at * (box.Position + box.Size * new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1));
        foreach (var (a, b, c, d) in ((int, int, int, int)[])[(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
        {
            yield return (P(a), P(b), P(c), low);
            yield return (P(a), P(c), P(d), low);
        }
    }

    private int[] Near(Vector3 p)
    {
        float x = (p.X - _corner.X) / Cell, z = (p.Z - _corner.Y) / Cell;
        return x < 0 || z < 0 || x >= _across || z >= _down ? [] : _cells[(int)z * _across + (int)x];
    }

    /// <summary>The highest floor under someone's feet that they could step onto. Looked for a little to all sides, so nobody falls into a crack.</summary>
    public float Floor(Vector3 feet)
    {
        float best = float.NegativeInfinity;
        foreach (int i in Near(feet))
        {
            var f = _faces[i];
            if (Math.Abs(f.Normal.Y) < 0.5f) continue;
            float reach = feet.Y + (f.Low ? 0.08f : Knee);
            for (int k = 0; k < 5; k++)
            {
                var p = feet + k switch { 0 => Vector3.Zero, 1 => new(0.12f, 0, 0), 2 => new(-0.12f, 0, 0), 3 => new(0, 0, 0.12f), _ => new(0, 0, -0.12f) };
                if (Over(f, p) is { } y && y <= reach && y > best) best = y;
            }
        }
        return best;
    }

    /// <summary>The lowest thing above a point, or infinity.</summary>
    public float Ceiling(Vector3 from)
    {
        float best = float.PositiveInfinity;
        foreach (int i in Near(from)) if (Math.Abs(_faces[i].Normal.Y) > 0.2f && Over(_faces[i], from) is { } y && y > from.Y && y < best) best = y;
        return best;
    }

    /// <summary>How far it is to the first face along a look, if that is nearer than the reach.</summary>
    public float? Along(Vector3 from, Vector3 look, float reach)
    {
        float best = reach;
        var seen = new HashSet<int>();
        for (float t = 0; t <= best + 0.2f; t += 0.2f)
            foreach (int i in Near(from + look * t))
                if (seen.Add(i) && Geometry3D.RayIntersectsTriangle(from, look, _faces[i].A, _faces[i].B, _faces[i].C).Obj is Vector3 hit && from.DistanceTo(hit) is var away && away < best) best = away;
        return best < reach ? best : null;
    }

    /// <summary>Moves someone out of whatever they stand in.</summary>
    public Vector3 PushOut(Vector3 feet)
    {
        Span<Vector3> cut = stackalloc Vector3[8], spare = stackalloc Vector3[8];
        for (int round = 0; round < 4; round++)
        {
            Vector2 worst = default;
            foreach (int i in Near(feet))
            {
                var f = _faces[i];
                // Whatever can be stood on from here does not stop anyone.
                float low = feet.Y + (f.Low ? 0.1f : Knee + 0.02f), high = feet.Y + Tall;
                if (Math.Max(f.A.Y, Math.Max(f.B.Y, f.C.Y)) <= low || Math.Min(f.A.Y, Math.Min(f.B.Y, f.C.Y)) >= high) continue;
                (cut[0], cut[1], cut[2]) = (f.A, f.B, f.C);
                int n = Clip(cut, 3, spare, low, 1);
                n = Clip(spare, n, cut, high, -1);
                if (n == 0) continue;
                var away = Away(cut[..n], feet, f.Normal);
                if (away.LengthSquared() > worst.LengthSquared()) worst = away;
            }
            if (worst.LengthSquared() < 1e-8f) break;
            feet += new Vector3(worst.X, 0, worst.Y);
        }
        return feet;
    }

    /// <summary>How to step so that a shoulder's width lies between a person and a flat shape.</summary>
    private static Vector2 Away(ReadOnlySpan<Vector3> shape, Vector3 feet, Vector3 normal)
    {
        var p = new Vector2(feet.X, feet.Z);
        float nearest = float.MaxValue;
        bool left = false, right = false;
        var from = Vector2.Zero;
        for (int i = 0; i < shape.Length; i++)
        {
            Vector2 a = new(shape[i].X, shape[i].Z), b = shape[(i + 1) % shape.Length] is var q ? new(q.X, q.Z) : default;
            var side = b - a;
            float length = side.LengthSquared(), t = length < 1e-10f ? 0 : Math.Clamp((p - a).Dot(side) / length, 0, 1);
            var off = p - (a + side * t);
            if (off.LengthSquared() < nearest) (nearest, from) = (off.LengthSquared(), off);
            float turn = side.Cross(p - a);
            left |= turn > 1e-6f;
            right |= turn < -1e-6f;
        }
        nearest = MathF.Sqrt(nearest);
        var flat = new Vector2(normal.X, normal.Z);
        // Standing under a slope that comes down to the head, not next to a wall.
        if (left != right && Math.Abs(normal.Y) > 0.05f)
            return flat.LengthSquared() < 1e-4f ? Vector2.Zero : flat.Normalized() * (normal.Y > 0 ? -1 : 1) * Math.Min(nearest + Shoulder, 0.1f);
        if (nearest >= Shoulder) return Vector2.Zero;
        return nearest > 1e-4f ? from / nearest * (Shoulder - nearest) : flat.Normalized() * Shoulder;
    }

    private static int Clip(ReadOnlySpan<Vector3> shape, int n, Span<Vector3> result, float y, int sign)
    {
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = shape[i], b = shape[(i + 1) % n];
            float da = (a.Y - y) * sign, db = (b.Y - y) * sign;
            if (da >= 0) result[count++] = a;
            if (da >= 0 != db >= 0) result[count++] = a.Lerp(b, da / (da - db));
        }
        return count;
    }

    private static float? Over(in Face f, Vector3 p)
    {
        float d = (f.B.Z - f.C.Z) * (f.A.X - f.C.X) + (f.C.X - f.B.X) * (f.A.Z - f.C.Z);
        if (Math.Abs(d) < 1e-9f) return null;
        float a = ((f.B.Z - f.C.Z) * (p.X - f.C.X) + (f.C.X - f.B.X) * (p.Z - f.C.Z)) / d, b = ((f.C.Z - f.A.Z) * (p.X - f.C.X) + (f.A.X - f.C.X) * (p.Z - f.C.Z)) / d, c = 1 - a - b;
        return a < -1e-4f || b < -1e-4f || c < -1e-4f ? null : a * f.A.Y + b * f.B.Y + c * f.C.Y;
    }
}
