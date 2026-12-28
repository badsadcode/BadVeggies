using System.Numerics;

namespace BadVeggies.Core;

public sealed class Stem
{
    /// <summary>0 for a trunk, 1 and up for branches, <see cref="Stilt"/> for a root above the ground.</summary>
    public required int Level { get; init; }
    public const int Stilt = -1;
    public required int Root { get; init; }
    public required ulong Key { get; init; }
    public required Vector3[] Points { get; init; }
    public required float[] Radii { get; init; }
    public required float Length { get; init; }
    /// <summary>Ends in a cut or break that shows the wood inside, instead of a tip.</summary>
    public bool OpenEnd { get; init; }
    /// <summary>The base shows too: a log.</summary>
    public bool OpenBase { get; init; }

    public Vector3 PointAt(float t) => Sample(t, out int i, out float f) ? Vector3.Lerp(Points[i], Points[i + 1], f) : Points[^1];
    public float RadiusAt(float t) => Sample(t, out int i, out float f) ? float.Lerp(Radii[i], Radii[i + 1], f) : Radii[^1];
    public Vector3 DirectionAt(float t)
    {
        if (!Sample(t, out int i, out _)) i = Points.Length - 2;
        return Vector3.Normalize(Points[i + 1] - Points[i]);
    }

    private bool Sample(float t, out int index, out float fraction)
    {
        float x = Math.Clamp(t, 0, 1) * (Points.Length - 1);
        index = (int)x;
        fraction = x - index;
        return index < Points.Length - 1;
    }
}

/// <summary>An ellipsoid of foliage. Every style fills the same clumps, so silhouettes match across styles.</summary>
public readonly record struct Clump(Vector3 Center, float Radius, float Flatten, ulong Key)
{
    /// <summary>0 at the centre, 1 on the surface.</summary>
    public float Depth(Vector3 p)
    {
        var d = p - Center;
        d.Y /= Flatten;
        return d.Length() / Radius;
    }

    /// <summary>Does a ray hit this clump, shrunk to <paramref name="scale"/>?</summary>
    public bool Blocks(Vector3 origin, Vector3 direction, float scale)
    {
        var o = origin - Center;
        o.Y /= Flatten;
        direction.Y /= Flatten;
        float r = Radius * scale, a = direction.LengthSquared(), b = Vector3.Dot(o, direction), c = o.LengthSquared() - r * r;
        return c <= 0 || b < 0 && b * b >= a * c;
    }
}

/// <summary>The plant before any triangles exist. Independent of budget and style, so LODs line up.</summary>
public sealed class Skeleton
{
    private const float GoldenAngle = 2.39996323f;

    public List<Stem> Stems { get; } = [];
    public List<Clump> Clumps { get; } = [];
    /// <summary>Mushroom caps or pitchers, largest first.</summary>
    internal List<Cup> Cups { get; private set; } = [];

    public static Skeleton Grow(PlantRecipe r)
    {
        var s = new Skeleton();
        if (r.Vine != VineForm.None) { Vine.Grow(r, s.Stems); return s; }
        for (int i = 0; i < r.StemCount; i++)
        {
            ulong key = Rng.Key(r.Seed, i);
            var rng = new Rng(key);
            float spread = r.StemCount == 1 ? 0 : MathF.Sqrt((i + 0.5f) / r.StemCount);
            float azimuth = i * GoldenAngle + rng.Signed() * 0.5f + r.Seed % 628 * 0.01f;
            var outward = new Vector3(MathF.Cos(azimuth), 0, MathF.Sin(azimuth));
            float lean = float.DegreesToRadians(r.Lean) * (r.StemCount == 1 ? 1 : 0.25f + 0.75f * spread) * rng.Range(0.8f, 1.2f);
            var dir = Vector3.Normalize(Vector3.UnitY * MathF.Cos(lean) + outward * MathF.Sin(lean));
            float length = r.Height * (1 - rng.Value() * r.HeightVariation);
            int trunk = s.Stems.Count;
            s.AddStem(r, rng, key, 0, i, outward * (spread * r.BaseSpread), dir, length, r.StemRadius);
            if (r.StemForm == StemForm.Tube) s.AddStilts(r, s.Stems[trunk]);
        }
        if (r.Foliage == FoliageKind.Clumps) s.PlaceClumps(r);
        if (r.Foliage == FoliageKind.Bodies)
            foreach (var stem in s.Stems.Where(o => o.Level == r.BranchLevels))
                s.Clumps.Add(new Clump(stem.Points[^1], r.ClumpSize * new Rng(stem.Key ^ 0xB0D).Range(0.75f, 1.15f), r.ClumpFlatten, stem.Key));
        if (PlantParameters.HasCups(r)) s.Cups = Cup.Grow(r, s.Stems);
        if (r.Fallen > 0 && PlantParameters.IsBare(r)) s.Fell();
        return s;
    }

    /// <summary>Roughly how big the finished plant is.</summary>
    internal (Vector3 Min, Vector3 Max) Bounds(PlantRecipe r)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        if (r.Foliage == FoliageKind.Pads && r.LeafCount > 0) { Include(Vector3.Zero, r.BaseSpread + r.LeafSize / 2); max.Y = 0; }
        float leaves = r.Foliage is FoliageKind.Leaves or FoliageKind.Fronds or FoliageKind.Vine ? r.LeafSize * 0.7f : r.Foliage == FoliageKind.Tiers ? r.Height * r.BranchLength : 0;
        foreach (var s in Stems) foreach (var p in s.Points) Include(p, leaves);
        foreach (var c in Clumps) Include(c.Center, c.Radius);
        foreach (var c in Cups) Include(c.Middle, c.Reach);
        return (min with { Y = 0 }, max);

        void Include(Vector3 p, float radius) { min = Vector3.Min(min, p - new Vector3(radius)); max = Vector3.Max(max, p + new Vector3(radius)); }
    }

    private void AddStem(PlantRecipe r, Rng rng, ulong key, int level, int root, Vector3 start, Vector3 dir, float length, float radius)
    {
        bool curls = r.TipCurl > 0 && level == r.BranchLevels, coils = r.Coil > 0 && level == 0;
        int segments = level == 0 ? 12 : 6;
        if (coils) segments = Math.Max(segments, (int)(r.CoilTurns * 12));
        if (curls) segments = Math.Max(segments, 12 + (int)(r.TipCurl * 6));
        float step = length / segments;
        var points = new Vector3[segments + 1];
        var radii = new float[segments + 1];
        // Tentacles lean so much that their round foot would show: sink it in.
        points[0] = level == 0 && PlantParameters.HasCurls(r) ? start - dir * radius : start;
        var curl = Geo.SafeNormalize(dir with { Y = 0 }, new Vector3(MathF.Cos(root * GoldenAngle), 0, MathF.Sin(root * GoldenAngle)));
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            radii[i] = radius * (1 - r.Taper * t);
            if (level == 0) radii[i] += radius * (r.RootFlare * MathF.Pow(1 - t, 14) + r.Bulge * MathF.Sin(MathF.PI * MathF.Pow(t, 0.7f)));
            if (i == segments) break;
            var wobble = new Vector3(rng.Signed(), rng.Signed() * 0.5f, rng.Signed()) * (r.Gnarl * 0.45f);
            wobble.Z *= 1 - r.Planar;
            // Positive droop bends down, more so towards the tip; branches otherwise reach for light.
            float pull = -r.Droop * t * 0.45f + (level > 0 ? 0.1f : 0);
            if (i > 0) dir = Vector3.Normalize(dir + wobble + Vector3.UnitY * pull + Vector3.UnitX * (r.Current * t * 0.6f));
            if (curls && t > 0.4f)
            {
                // Tighter and tighter, always outwards: the first direction it leaned in.
                var axis = Geo.SafeNormalize(Vector3.Cross(Vector3.UnitY, curl), Vector3.UnitX);
                float along = (t - 0.4f) / 0.6f;
                dir = Vector3.Transform(dir, Quaternion.CreateFromAxisAngle(axis, r.TipCurl * MathF.Tau * along * 2 / (segments * 0.6f)));
            }
            points[i + 1] = points[i] + dir * step;
            // What rolls up near the ground stays above it.
            if (curls) points[i + 1].Y = MathF.Max(points[i + 1].Y, radius * 0.6f);
        }
        if (coils)
        {
            // Leaves the ground upright, and ends in the middle again.
            float phase = rng.Range(0, MathF.Tau);
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments, a = phase + t * r.CoilTurns * MathF.Tau;
                float rise = MathF.Min(t * 3.5f, 1), wide = r.Coil * length * rise * rise * (3 - 2 * rise) * (1 - 0.55f * t);
                points[i] += new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * wide;
            }
            length = Enumerable.Range(0, segments).Sum(i => Vector3.Distance(points[i], points[i + 1]));
            step = length / segments;
            dir = Vector3.Normalize(points[^1] - points[^2]);
        }
        bool bare = PlantParameters.IsBare(r), broken = bare && level == 0 && r.Snap > 0;
        if (broken)
        {
            float kept = (1 - r.Snap) * segments;
            int whole = Math.Min((int)kept, segments - 1);
            var end = Vector3.Lerp(points[whole], points[whole + 1], kept - whole);
            float endRadius = float.Lerp(radii[whole], radii[whole + 1], kept - whole);
            // The last point closes the end; almost flat, so the simplifier keeps the ring before it.
            points = [.. points[..(whole + 1)], end, end + dir * (endRadius * 0.05f + 1e-4f)];
            radii = [.. radii[..(whole + 1)], endRadius, 0];
            if (kept - whole < 0.05f && whole > 0) { points = [.. points[..whole], .. points[(whole + 1)..]]; radii = [.. radii[..whole], .. radii[(whole + 1)..]]; }
        }
        else if (bare || r.StemForm == StemForm.Tube && (r.Foliage == FoliageKind.Fronds || PlantParameters.HasCups(r)))
        {
            // Nothing hides these ends, so they are round instead of running out into a needle.
            float cap = MathF.Max(MathF.Min(step * 0.9f, radii[^1]), step * 0.02f); // a full taper leaves no radius
            points[^1] -= dir * cap;
            points = [.. points, points[^1] + dir * (cap * 0.65f), points[^1] + dir * cap];
            radii = [.. radii, radii[^1] * 0.75f, 0];
        }
        var stem = new Stem { Level = level, Root = root, Key = key, Points = points, Radii = radii, Length = length, OpenEnd = broken, OpenBase = bare && level == 0 && r.Fallen > 0 };
        Stems.Add(stem);

        if (level >= r.BranchLevels || r.Foliage == FoliageKind.Tiers) return;
        int count = level == 0 ? r.BranchCount : Math.Max(2, r.BranchCount / 2);
        float startT = level == 0 ? r.BranchStart : 0.35f;
        for (int i = 0; i < count; i++)
        {
            ulong childKey = Rng.Key(key, 1000 + i);
            var c = new Rng(childKey);
            float u = (i + 0.5f + c.Signed() * 0.3f) / count;
            // Caps need room above the next one.
            float t = float.Lerp(startT, r.Foliage == FoliageKind.Caps ? 0.62f : 0.95f, u);
            if (broken)
            {
                if (t > 1 - r.Snap) continue;
                t /= 1 - r.Snap;
            }
            var parentDir = stem.DirectionAt(t);
            var (n, b) = Geo.Frame(parentDir);
            float azimuth = i * GoldenAngle + c.Signed() * 0.4f;
            float angle = float.DegreesToRadians(r.BranchAngle) * (1.15f - 0.5f * u);
            var side = n * MathF.Cos(azimuth) + b * MathF.Sin(azimuth);
            if (r.Planar > 0) side = Geo.SafeNormalize(Vector3.Lerp(side, Geo.SafeNormalize(Vector3.Cross(parentDir, Vector3.UnitZ), Vector3.UnitX) * (i % 2 == 0 ? 1 : -1), r.Planar), side);
            var childDir = Vector3.Normalize(parentDir * MathF.Cos(angle) + side * MathF.Sin(angle));
            float childLength = length * r.BranchLength * (level == 0 ? CrownWidth(r.Crown, u) : 0.85f) * c.Range(0.85f, 1.15f);
            if (r.Crown == CrownShape.Flat)
            {
                if (level == 0)
                {
                    // Spread over a disc just under the top; the highest branches fill its middle.
                    var target = side with { Y = 0 };
                    target = Geo.SafeNormalize(target, Vector3.UnitX) * (length * r.BranchLength * MathF.Sqrt(1 - 0.85f * u) * c.Range(0.85f, 1.1f));
                    var reach = stem.Points[0] + target + Vector3.UnitY * (length * 0.93f) - stem.PointAt(t);
                    (childDir, childLength) = (Vector3.Normalize(reach), reach.Length());
                }
                else childDir = Vector3.Normalize(childDir with { Y = childDir.Y * 0.25f });
            }
            AddStem(r, c, childKey, level + 1, root, stem.PointAt(t), childDir, childLength, stem.RadiusAt(t) * 0.55f);
        }
    }

    /// <summary>Tips the plant over onto its side. Branches that would end up underground broke off in the fall.</summary>
    private void Fell()
    {
        for (int i = 0; i < Stems.Count; i++)
        {
            var points = Stems[i].Points;
            for (int k = 0; k < points.Length; k++) points[k] = new Vector3(points[k].Y, -points[k].X, points[k].Z);
        }
        // Resting on the lowest point of the trunk, centred on the pivot.
        float low = float.MaxValue;
        var trunk = Stems[0];
        for (int k = 0; k < trunk.Points.Length; k++) low = MathF.Min(low, trunk.Points[k].Y - trunk.Radii[k] * 0.93f);
        var shift = new Vector3(-(trunk.Points[0].X + trunk.Points[^1].X) / 2, -low, 0);
        foreach (var stem in Stems) for (int k = 0; k < stem.Points.Length; k++) stem.Points[k] += shift;
        Stems.RemoveAll(s => s.Level != 0 && s.Points.Any(p => p.Y < 0));
    }

    private void AddStilts(PlantRecipe r, Stem trunk)
    {
        const int segments = 6;
        for (int i = 0; i < r.StiltRoots; i++)
        {
            ulong key = Rng.Key(trunk.Key, 9000 + i);
            var rng = new Rng(key);
            float azimuth = MathF.Tau * (i + rng.Signed() * 0.3f) / r.StiltRoots;
            float t = r.StiltHeight * rng.Range(0.55f, 1), reach = r.Height * r.StiltSpread * rng.Range(0.7f, 1.1f);
            var start = trunk.PointAt(t);
            var end = trunk.Points[0] + new Vector3(MathF.Cos(azimuth), 0, MathF.Sin(azimuth)) * (trunk.Radii[0] + reach);
            var points = new Vector3[segments + 1];
            var radii = new float[segments + 1];
            for (int k = 0; k <= segments; k++)
            {
                // A quarter of an ellipse: leaves the trunk flat and meets the ground upright.
                float a = MathF.PI / 2 * k / segments;
                points[k] = Vector3.Lerp(start, end, MathF.Sin(a)) with { Y = float.Lerp(end.Y, start.Y, MathF.Cos(a)) };
                radii[k] = trunk.RadiusAt(t) * float.Lerp(0.4f, 0.22f, k / (float)segments);
            }
            float length = Enumerable.Range(0, segments).Sum(k => Vector3.Distance(points[k], points[k + 1]));
            Stems.Add(new Stem { Level = Stem.Stilt, Root = trunk.Root, Key = key, Points = points, Radii = radii, Length = length });
        }
    }

    private static float CrownWidth(CrownShape shape, float u) => shape switch
    {
        CrownShape.Round => MathF.Sin(MathF.PI * (0.25f + 0.6f * u)),
        CrownShape.Cone => 1.05f - 0.85f * u,
        CrownShape.Umbrella => 0.35f + 0.75f * u,
        _ => 0.7f,
    };

    /// <summary>
    /// Farthest-point sampling over branch tips. The order matters: any prefix of the list is
    /// still spread over the whole crown, which is exactly what a lower LOD needs.
    /// </summary>
    private void PlaceClumps(PlantRecipe r)
    {
        var anchors = new List<Vector3>();
        foreach (var stem in Stems)
        {
            if (stem.Level == Stem.Stilt) continue;
            if (stem.Level == 0) anchors.Add(stem.Points[^1]);
            else { anchors.Add(stem.PointAt(0.95f)); anchors.Add(stem.PointAt(0.6f)); }
        }
        var distance = new float[anchors.Count];
        Array.Fill(distance, float.MaxValue);
        int next = 0;
        for (int i = 1; i < anchors.Count; i++) if (anchors[i].Y > anchors[next].Y) next = i;

        for (int i = 0; i < r.ClumpCount; i++)
        {
            if (distance[next] < r.ClumpSize * 0.25f) break; // would be buried in a neighbour
            ulong key = Rng.Key(r.Seed, 500_000 + i);
            var center = anchors[next];
            float radius = r.ClumpSize * new Rng(key).Range(0.8f, 1.15f);
            center.Y = MathF.Max(center.Y, radius * r.ClumpFlatten * 0.8f);
            Clumps.Add(r.Weep > 0 ? Hang(center, radius, key) : new Clump(center, radius, r.ClumpFlatten, key));
            int best = 0;
            for (int j = 0; j < anchors.Count; j++)
            {
                distance[j] = MathF.Min(distance[j], Vector3.Distance(anchors[j], anchors[next]));
                if (distance[j] > distance[best]) best = j;
            }
            next = best;
        }

        // Keeps its top where it was and grows downwards, but never onto the ground.
        Clump Hang(Vector3 center, float radius, ulong key)
        {
            var trunk = Stems[0].PointAt(1);
            float outer = MathF.Min(new Vector2(center.X - trunk.X, center.Z - trunk.Z).Length() / MathF.Max(r.ClumpSize * 2, 1e-3f), 1);
            float top = center.Y + radius * r.ClumpFlatten;
            float flatten = r.ClumpFlatten * (1 + r.Weep * (0.35f + 0.65f * outer) * new Rng(key ^ 0x3EE9).Range(0.75f, 1.1f));
            flatten = MathF.Max(MathF.Min(flatten, (top - r.Height * 0.07f) / (2 * radius)), MathF.Min(r.ClumpFlatten, 0.3f));
            return new Clump(center with { Y = top - radius * flatten }, radius, flatten, key);
        }
    }
}
