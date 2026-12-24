using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// What a climbing plant holds on to. Wall: a flat wall whose face is at z = 0, the plant is in front of it (+Z).
/// Pole: a trunk or pillar around the Y axis. Ground: creeps outwards from the middle. Hanging: from the plant's height down.
/// </summary>
public enum VineForm { None, Wall, Pole, Ground, Hanging }

/// <summary>Strands that wander over a surface instead of standing on their own. Leaves lie on that surface too.</summary>
internal static class Vine
{
    private const int Steps = 14;

    public static void Grow(PlantRecipe r, List<Stem> stems)
    {
        for (int i = 0; i < r.StemCount; i++)
        {
            ulong key = Rng.Key(r.Seed, i);
            var rng = new Rng(key);
            float across = r.StemCount == 1 ? 0 : (i + 0.5f + rng.Signed() * 0.35f) / r.StemCount * 2 - 1;
            float length = r.Height * (1 - rng.Value() * r.HeightVariation), lean = float.DegreesToRadians(r.Lean);
            // On the flat map of the surface: x across, y along the main direction of growth.
            var (start, heading) = r.Vine switch
            {
                VineForm.Pole => (new Vector2((across + 1) / 2 * MathF.Tau * r.VineRadius, 0), lean * (i % 3 == 2 ? -0.6f : 1)),
                VineForm.Ground => (Vector2.Zero, (across + 1) * MathF.PI),
                VineForm.Hanging => (new Vector2(across * r.BaseSpread, 0), 0),
                _ => (new Vector2(across * r.BaseSpread * 0.6f, 0), across * lean + rng.Signed() * 0.15f),
            };
            Strand(r, rng, key, 0, i, start, heading, length, r.StemRadius, stems);
        }
    }

    private static void Strand(PlantRecipe r, Rng rng, ulong key, int level, int root, Vector2 at, float heading, float length, float radius, List<Stem> stems)
    {
        var map = new Vector2[Steps + 1];
        var points = new Vector3[Steps + 1];
        var radii = new float[Steps + 1];
        float turn = 0, home = heading, depth = rng.Signed();
        for (int i = 0; i <= Steps; i++)
        {
            float t = i / (float)Steps;
            radii[i] = radius * (1 - r.Taper * t);
            map[i] = at;
            points[i] = OnSurface(r, at, radii[i], depth);
            // Wanders, but remembers where it was going.
            turn = turn * 0.6f + rng.Signed() * r.Gnarl * (r.Vine == VineForm.Hanging ? 0.25f : 0.8f);
            heading += turn - (heading - home) * 0.3f;
            at += new Vector2(MathF.Sin(heading), MathF.Cos(heading)) * (length / Steps);
            if (r.Vine != VineForm.Ground) at.Y = Math.Clamp(at.Y, 0, r.Height);
        }
        stems.Add(new Stem { Level = level, Root = root, Key = key, Points = points, Radii = radii, Length = MathF.Max(Enumerable.Range(0, Steps).Sum(k => Vector3.Distance(points[k], points[k + 1])), 1e-4f) });
        if (level >= Math.Min(r.BranchLevels, 2)) return;
        for (int i = 0; i < r.BranchCount; i++)
        {
            ulong childKey = Rng.Key(key, 1000 + i);
            var c = new Rng(childKey);
            float t = float.Lerp(r.BranchStart, 0.95f, (i + 0.5f + c.Signed() * 0.3f) / r.BranchCount);
            int from = Math.Min((int)(t * Steps), Steps - 1);
            var way = map[from + 1] - map[from];
            float angle = way.LengthSquared() > 0 ? MathF.Atan2(way.X, way.Y) : home;
            angle += (i % 2 == 0 ? 1 : -1) * float.DegreesToRadians(r.BranchAngle) * c.Range(0.7f, 1.2f);
            Strand(r, c, childKey, level + 1, root, map[from], angle, length * r.BranchLength * c.Range(0.6f, 1.1f), radii[from] * 0.6f, stems);
        }
    }

    private static Vector3 OnSurface(PlantRecipe r, Vector2 at, float radius, float depth)
    {
        switch (r.Vine)
        {
            case VineForm.Pole:
                float a = at.X / MathF.Max(r.VineRadius, 1e-3f), away = r.VineRadius + radius * 0.6f;
                return new(MathF.Cos(a) * away, at.Y, MathF.Sin(a) * away);
            case VineForm.Ground: return new(at.X, radius * 0.6f, at.Y);
            case VineForm.Hanging: return new(at.X, r.Height - at.Y, depth * MathF.Min(r.BaseSpread, 0.2f) * 0.5f);
            default: return new(at.X, at.Y, radius * 0.6f);
        }
    }

    /// <summary>Away from whatever the plant clings to.</summary>
    public static Vector3 Outward(PlantRecipe r, Vector3 p, ulong key) => r.Vine switch
    {
        VineForm.Pole => Geo.SafeNormalize(p with { Y = 0 }, Vector3.UnitX),
        VineForm.Ground => Vector3.UnitY,
        VineForm.Hanging => Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, new Rng(key ^ 0x51DE).Range(0, MathF.Tau))),
        _ => Vector3.UnitZ,
    };

    /// <param name="Tip">Where the leaf points: along the strand and down.</param>
    public readonly record struct Spot(Vector3 Position, Vector3 Facing, Vector3 Tip, float Size, float Along, ulong Key);

    /// <summary>Leaves of all strands in random order, so that any prefix covers the whole plant.</summary>
    public static List<Spot> Leaves(PlantRecipe r, Skeleton skeleton)
    {
        var spots = new List<Spot>();
        foreach (var stem in skeleton.Stems)
        {
            // Side strands are shorter and carry fewer.
            int count = Math.Max((int)MathF.Round(r.LeafCount * MathF.Min(stem.Length / r.Height, 1)), 1);
            for (int i = 0; i < count; i++)
            {
                ulong key = Rng.Key(stem.Key, 3000 + i);
                var rng = new Rng(key);
                float t = Math.Clamp((i + 0.5f + rng.Signed() * 0.4f) / count, 0, 1);
                // Strands on the ground all start in the middle: evenly along them would be a heap there.
                if (r.Vine == VineForm.Ground && stem.Level == 0) t = MathF.Pow(t, 0.7f);
                var p = stem.PointAt(t);
                var outward = Outward(r, p, key);
                var along = stem.DirectionAt(t);
                var side = Vector3.Cross(along, outward) * (i % 2 == 0 ? 1 : -1);
                float size = r.LeafSize * rng.Range(0.75f, 1.15f) * (1 - 0.3f * t);
                p += side * (size * rng.Range(0, 0.4f)) + outward * (size * rng.Range(0.12f, 0.3f));
                var facing = Vector3.Normalize(outward + (r.Vine == VineForm.Ground ? 0.12f : 0.35f) * new Vector3(rng.Signed(), rng.Signed(), rng.Signed()));
                // Needles hang like threads, broad leaves stand off to the side.
                bool thread = r.Vine == VineForm.Hanging && r.LeafShape == LeafShape.Needle;
                var tip = side * (thread ? 0.15f : 0.6f) + along * 0.35f - Vector3.UnitY * (r.Vine == VineForm.Ground ? 0 : thread ? 1.5f : 0.7f);
                tip = Geo.SafeNormalize(tip - facing * Vector3.Dot(tip, facing), Geo.Frame(facing).N);
                spots.Add(new(p, facing, tip, size, t, key));
            }
        }
        spots.Sort((a, b) => a.Key.CompareTo(b.Key));
        return spots;
    }
}
