using System.Numerics;

namespace BadVeggies.Core;

internal readonly record struct Tier(Vector3 Base, Vector3 Apex, float Radius, ulong Key);

/// <param name="Along">Position on the stem, 0..1.</param>
/// <param name="Order">Position among the stem's leaves, 0..1.</param>
internal readonly record struct LeafSpot(Vector3 Start, Vector3 Direction, float Length, float Along, float Order, float Tint);

/// <summary>Where conifer tiers and single leaves go. Shared by all styles, so they agree on the plant's shape.</summary>
internal static class Placement
{
    public static List<Tier> Tiers(PlantRecipe r, Skeleton skeleton, int count)
    {
        var trunk = skeleton.Stems[0];
        var tiers = new List<Tier>();
        float spacing = (0.9f - r.BranchStart) / count;
        for (int i = 0; i < count; i++)
        {
            float u = count == 1 ? 0 : i / (count - 1f);
            float t = r.BranchStart + spacing * i;
            ulong key = Rng.Key(r.Seed, 700_000 + i);
            var apex = i == count - 1
                ? trunk.Points[^1] + Vector3.UnitY * r.Height * 0.02f
                : trunk.PointAt(MathF.Min(t + spacing * (1 + r.ClumpFlatten), 1));
            tiers.Add(new(trunk.PointAt(t), apex, r.Height * r.BranchLength * (1 - 0.72f * u) * new Rng(key).Range(0.92f, 1.08f), key));
        }
        return tiers;
    }

    public static IEnumerable<LeafSpot> Leaves(PlantRecipe r, Stem stem, int count)
    {
        bool paired = r.LeafArrangement == LeafArrangement.Paired;
        for (int i = 0; i < count; i++)
        {
            var rng = new Rng(Rng.Key(stem.Key, 3000 + i));
            int slot = paired ? i / 2 : i, slots = paired ? (count + 1) / 2 : count;
            float u = (slot + 0.3f) / slots;
            float t = float.Lerp(r.BranchStart, paired ? 0.98f : 0.7f, u);
            float length = r.LeafSize * rng.Range(0.85f, 1.1f);
            Vector3 outward;
            if (paired)
            {
                var dir = stem.DirectionAt(t);
                var across = Geo.SafeNormalize(Vector3.Cross(dir, Vector3.UnitY), Vector3.UnitX);
                outward = Vector3.Normalize(across * (i % 2 == 0 ? 1 : -1) + dir * 0.45f);
                length *= 1.05f - 0.85f * u;
            }
            else
            {
                float a = i * 2.39996323f + stem.Root;
                outward = Vector3.Normalize(new Vector3(MathF.Cos(a), 0.65f, MathF.Sin(a)));
                length *= 1.1f - 0.5f * u;
            }
            yield return new(stem.PointAt(t), outward, length, t, u, rng.Range(0.92f, 1.08f));
        }
    }

    /// <summary>For a rosette that grows straight from the ground.</summary>
    public static Stem Ground(PlantRecipe r) => new()
    {
        Level = 0, Root = 0, Key = Rng.Key(r.Seed, 880_000), Length = 0.01f,
        Points = [Vector3.Zero, Vector3.UnitY * 0.01f], Radii = [0, 0],
    };

    public const int FrondSteps = 8;

    /// <summary>The centre lines of a rosette on the tip of <paramref name="stem"/>, youngest and most upright first.</summary>
    /// <param name="Order">0 for the youngest, 1 for the oldest.</param>
    public static IEnumerable<(Vector3[] Points, float Order, float Tint)> Fronds(PlantRecipe r, Stem stem, int count)
    {
        var axis = Vector3.Normalize(stem.DirectionAt(0.9f) + Vector3.UnitY * 0.5f);
        var (n, b) = Geo.Frame(axis);
        bool open = r.FruitSize > 0 && r.FruitPlace == FruitPlace.Tip; // room for a head in the middle
        for (int i = 0; i < count; i++)
        {
            var rng = new Rng(Rng.Key(stem.Key, 6000 + i));
            float order = (i + 0.5f) / count, azimuth = i * 2.39996323f + rng.Signed() * 0.25f;
            float rise = float.Lerp(open ? 0.95f : 1.4f, -0.45f, order) + rng.Signed() * 0.12f;
            var dir = (n * MathF.Cos(azimuth) + b * MathF.Sin(azimuth)) * MathF.Cos(rise) + axis * MathF.Sin(rise);
            float step = r.LeafSize * (1 - 0.3f * MathF.Pow(1 - order, 3)) * rng.Range(0.88f, 1.08f) / FrondSteps;
            var points = new Vector3[FrondSteps + 1];
            points[0] = stem.Points[^1];
            for (int k = 0; k < FrondSteps; k++)
            {
                points[k + 1] = points[k] + dir * step;
                if (points[k + 1].Y < 0) points[k + 1].Y = 0; // the lowest leaves of an aloe lie on the ground
                dir = Vector3.Normalize(dir - Vector3.UnitY * (r.FrondDroop * 0.42f * (k + 1) / FrondSteps));
            }
            yield return (points, order, rng.Range(0.9f, 1.08f));
        }
    }

    /// <summary>Evenly strided, so a thinned clump of grass keeps its footprint.</summary>
    public static bool Keep(int root, int kept, int total) => (root + 1) * kept / total != root * kept / total;
}
