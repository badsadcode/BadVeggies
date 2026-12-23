using System.Numerics;

namespace BadVeggies.Core;

public sealed class Stem
{
    public required int Level { get; init; }
    public required int Root { get; init; }
    public required ulong Key { get; init; }
    public required Vector3[] Points { get; init; }
    public required float[] Radii { get; init; }
    public required float Length { get; init; }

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

    public static Skeleton Grow(PlantRecipe r)
    {
        var s = new Skeleton();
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
            s.AddStem(r, rng, key, 0, i, outward * (spread * r.BaseSpread), dir, length, r.StemRadius);
        }
        if (r.Foliage == FoliageKind.Clumps) s.PlaceClumps(r);
        return s;
    }

    private void AddStem(PlantRecipe r, Rng rng, ulong key, int level, int root, Vector3 start, Vector3 dir, float length, float radius)
    {
        int segments = level == 0 ? 12 : 6;
        float step = length / segments;
        var points = new Vector3[segments + 1];
        var radii = new float[segments + 1];
        points[0] = start;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            radii[i] = radius * (1 - r.Taper * t);
            if (level == 0) radii[i] += radius * r.RootFlare * MathF.Pow(1 - t, 14);
            if (i == segments) break;
            var wobble = new Vector3(rng.Signed(), rng.Signed() * 0.5f, rng.Signed()) * (r.Gnarl * 0.45f);
            // Positive droop bends down, more so towards the tip; branches otherwise reach for light.
            float pull = -r.Droop * t * 0.45f + (level > 0 ? 0.1f : 0);
            if (i > 0) dir = Vector3.Normalize(dir + wobble + Vector3.UnitY * pull);
            points[i + 1] = points[i] + dir * step;
        }
        var stem = new Stem { Level = level, Root = root, Key = key, Points = points, Radii = radii, Length = length };
        Stems.Add(stem);

        if (level >= r.BranchLevels || r.Foliage == FoliageKind.Tiers) return;
        int count = level == 0 ? r.BranchCount : Math.Max(2, r.BranchCount / 2);
        float startT = level == 0 ? r.BranchStart : 0.35f;
        for (int i = 0; i < count; i++)
        {
            ulong childKey = Rng.Key(key, 1000 + i);
            var c = new Rng(childKey);
            float u = (i + 0.5f + c.Signed() * 0.3f) / count;
            float t = float.Lerp(startT, 0.95f, u);
            var parentDir = stem.DirectionAt(t);
            var (n, b) = Geo.Frame(parentDir);
            float azimuth = i * GoldenAngle + c.Signed() * 0.4f;
            float angle = float.DegreesToRadians(r.BranchAngle) * (1.15f - 0.5f * u);
            var side = n * MathF.Cos(azimuth) + b * MathF.Sin(azimuth);
            var childDir = Vector3.Normalize(parentDir * MathF.Cos(angle) + side * MathF.Sin(angle));
            float childLength = length * r.BranchLength * (level == 0 ? CrownWidth(r.Crown, u) : 0.85f) * c.Range(0.85f, 1.15f);
            AddStem(r, c, childKey, level + 1, root, stem.PointAt(t), childDir, childLength, stem.RadiusAt(t) * 0.55f);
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
            Clumps.Add(new Clump(center, radius, r.ClumpFlatten, key));
            int best = 0;
            for (int j = 0; j < anchors.Count; j++)
            {
                distance[j] = MathF.Min(distance[j], Vector3.Distance(anchors[j], anchors[next]));
                if (distance[j] > distance[best]) best = j;
            }
            next = best;
        }
    }
}
