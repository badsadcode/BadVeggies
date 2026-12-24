using Godot;

namespace BadVeggies.World;

/// <summary>Finds what a ray hits first among a few thousand triangles. Only used while loading, to work out the light in rooms.</summary>
public sealed class Rays
{
    private readonly record struct Box(Vector3 Min, Vector3 Max, int From, int Count, int Right);
    private readonly Vector3[] _a, _ab, _ac;
    private readonly List<Box> _boxes = [];

    public Rays(IReadOnlyList<(Vector3 A, Vector3 B, Vector3 C)> triangles)
    {
        int[] order = [.. Enumerable.Range(0, triangles.Count)];
        var middle = triangles.Select(t => (t.A + t.B + t.C) / 3).ToArray();
        Split(0, order.Length);
        _a = [.. order.Select(i => triangles[i].A)];
        _ab = [.. order.Select(i => triangles[i].B - triangles[i].A)];
        _ac = [.. order.Select(i => triangles[i].C - triangles[i].A)];

        void Split(int from, int count)
        {
            Vector3 min = Vector3.Inf, max = -Vector3.Inf;
            foreach (int i in order.AsSpan(from, count))
            {
                var (a, b, c) = triangles[i];
                (min, max) = (min.Min(a).Min(b).Min(c), max.Max(a).Max(b).Max(c));
            }
            int here = _boxes.Count;
            _boxes.Add(new Box(min, max, from, count, 0));
            if (count <= 4) return;
            int axis = (int)(max - min).MaxAxisIndex();
            Array.Sort(order, from, count, Comparer<int>.Create((i, j) => middle[i][axis].CompareTo(middle[j][axis])));
            Split(from, count / 2);
            _boxes[here] = new Box(min, max, from, 0, _boxes.Count);
            Split(from + count / 2, count - count / 2);
        }
    }

    /// <summary>Metres to the first hit, or infinity.</summary>
    public float Hit(Vector3 origin, Vector3 direction, float limit = float.PositiveInfinity)
    {
        Span<int> stack = stackalloc int[64];
        int depth = 0;
        stack[depth++] = 0;
        var inverse = new Vector3(1 / direction.X, 1 / direction.Y, 1 / direction.Z);
        while (depth > 0)
        {
            int at = stack[--depth];
            var box = _boxes[at];
            Vector3 one = (box.Min - origin) * inverse, two = (box.Max - origin) * inverse, near = one.Min(two), far = one.Max(two);
            if (Math.Max(Math.Max(near.X, near.Y), Math.Max(near.Z, 0)) > Math.Min(Math.Min(far.X, far.Y), Math.Min(far.Z, limit))) continue;
            if (box.Count == 0) { stack[depth++] = box.Right; stack[depth++] = at + 1; continue; }
            for (int i = box.From; i < box.From + box.Count; i++)
            {
                var p = direction.Cross(_ac[i]);
                float d = _ab[i].Dot(p);
                if (Math.Abs(d) < 1e-9f) continue;
                var t = origin - _a[i];
                float u = t.Dot(p) / d;
                if (u is < 0 or > 1) continue;
                var q = t.Cross(_ab[i]);
                float v = direction.Dot(q) / d, away = _ac[i].Dot(q) / d;
                if (v >= 0 && u + v <= 1 && away > 1e-4f && away < limit) limit = away;
            }
        }
        return limit;
    }
}
