using System.Numerics;

namespace BadVeggies.Core;

/// <summary>Outline from the stalk to the far end. Cluster: many small round ones packed into a cone. Crystal: a sharp-edged shard that points outwards.
/// Eye: a ball with a dark pupil at the far end, in the colour of the tip.</summary>
public enum FruitShape { Round, Drop, Cone, Long, Cluster, Crystal, Eye }
/// <summary>
/// Crown: scattered over the foliage. Stem: along every stem. Tip: one on every stem's end, like an ear of wheat.
/// Ground: lying around the plant. Root: one under every stem, partly out of the soil.
/// </summary>
public enum FruitPlace { Crown, Stem, Tip, Ground, Root }

/// <param name="Start">The end with the stalk.</param>
/// <param name="Axis">From there to the far end.</param>
/// <param name="Shown">Share of the length that is above the soil; the rest isn't built.</param>
internal readonly record struct FruitSpot(Vector3 Start, Vector3 Axis, float Width, float Length, float Shown, ulong Key)
{
    public Vector3 Middle => Start + Axis * (Length / 2);
}

/// <summary>Where fruit, berries, ears and roots go. Shared by all styles. "Fruit" means anything you would harvest.</summary>
internal static class FruitPlacement
{
    /// <param name="crown">The foliage that was really built: far levels have fewer, larger clumps.</param>
    /// <param name="stems">Only these bear fruit; thinned-out stems must not leave theirs floating.</param>
    public static List<FruitSpot> Spots(PlantRecipe r, Skeleton skeleton, IReadOnlyCollection<Stem> stems, IReadOnlyList<Clump>? crown = null)
    {
        var spots = new List<FruitSpot>();
        if (r.FruitSize <= 0) return spots;
        crown ??= skeleton.Clumps;
        switch (r.FruitPlace)
        {
            case FruitPlace.Crown when crown.Count > 0:
                // More candidates than needed: some end up inside a neighbouring clump.
                for (int i = 0; i < r.FruitCount * 4 && spots.Count < r.FruitCount; i++)
                {
                    ulong key = Rng.Key(r.Seed, 910_000 + i);
                    var rng = new Rng(key);
                    var clump = crown[i % crown.Count];
                    bool shard = r.FruitShape == FruitShape.Crystal;
                    float y = shard ? rng.Range(-0.15f, 0.97f) : rng.Range(-0.75f, 0.6f), ring = MathF.Sqrt(1 - y * y), a = i * 2.39996323f;
                    var outward = new Vector3(ring * MathF.Cos(a), y, ring * MathF.Sin(a));
                    var at = clump.Center + outward * new Vector3(1, clump.Flatten * (y < 0 ? 0.75f : 1), 1) * clump.Radius * (r.Style == PlantStyle.Realistic && (shard || r.Foliage != FoliageKind.Bodies) ? 0.84f : 0.98f); // its leaves are looser
                    if (at.Y < r.FruitSize || crown.Any(c => c.Key != clump.Key && c.Depth(at) < 0.95f)) continue;
                    if (shard)
                    {
                        // Straight out, with its foot well inside: the body's surface is uneven.
                        var axis = Vector3.Normalize(outward + Vector3.UnitY * 0.25f + new Vector3(rng.Signed(), rng.Signed(), rng.Signed()) * 0.2f);
                        Add(at - axis * (r.FruitSize * 0.7f), axis, key, 1);
                        continue;
                    }
                    Add(at, Hang(outward, rng), key, 1);
                }
                break;
            case FruitPlace.Crown when r.Foliage == FoliageKind.Tiers:
                // Under the rim of each tier, or a cone would hide them.
                var tiers = Placement.Tiers(r, skeleton, r.ClumpCount);
                for (int i = 0; i < r.FruitCount; i++)
                {
                    ulong key = Rng.Key(r.Seed, 910_000 + i);
                    var rng = new Rng(key);
                    var tier = tiers[i % tiers.Count];
                    float a = i * 2.39996323f;
                    var outward = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                    Add(tier.Base + outward * (tier.Radius * rng.Range(0.82f, 0.94f)), Hang(outward, rng), key, 1);
                }
                break;
            case FruitPlace.Crown: // nothing to hang in: along the branches instead
            case FruitPlace.Stem:
                // Side strands of a vine are the first to be thinned out, so the main ones bear.
                int bearing = r.Vine != VineForm.None ? 0 : skeleton.Stems.Max(o => o.Level);
                foreach (var stem in stems.Where(s => s.Level == bearing))
                    for (int i = 0; i < r.FruitCount; i++)
                    {
                        ulong key = Rng.Key(stem.Key, 920_000 + i);
                        var rng = new Rng(key);
                        float t = float.Lerp(MathF.Max(r.BranchStart, 0.15f), 0.92f, (i + 0.5f + rng.Signed() * 0.25f) / r.FruitCount);
                        float a = i * 2.39996323f + stem.Root * 1.7f;
                        var (n, b) = Geo.Frame(stem.DirectionAt(t));
                        var outward = n * MathF.Cos(a) + b * MathF.Sin(a);
                        if (r.Vine != VineForm.None) outward = Vine.Outward(r, stem.PointAt(t), key);
                        Add(stem.PointAt(t) + outward * (stem.RadiusAt(t) + (r.Vine == VineForm.None ? 0 : r.LeafSize * (r.Vine is VineForm.Water or VineForm.Ground ? 0.12f : 0.42f))), Hang(outward, rng), key, 1);
                    }
                break;
            case FruitPlace.Tip:
                foreach (var stem in stems.Where(s => s.Level == skeleton.Stems.Max(o => o.Level) && PadPlacement.Blooms(r, s)))
                {
                    ulong key = Rng.Key(stem.Key, 930_000);
                    var axis = Geo.SafeNormalize(stem.DirectionAt(1) - Vector3.UnitY * (MathF.Max(r.FruitHang, 0) * 1.6f), Vector3.UnitX);
                    // Overlaps the stem a little: no gap if either is simplified.
                    Add(stem.Points[^1] - axis * (r.FruitSize * 0.15f), axis, key, 1);
                }
                break;
            case FruitPlace.Ground:
                float reach = skeleton.Stems.SelectMany(s => s.Points).Max(p => new Vector2(p.X, p.Z).Length()) + r.LeafSize * 0.3f;
                for (int i = 0; i < r.FruitCount; i++)
                {
                    ulong key = Rng.Key(r.Seed, 940_000 + i);
                    var rng = new Rng(key);
                    float a = i * 2.39996323f + r.Seed % 628 * 0.01f, away = MathF.Max(reach * rng.Range(0.6f, 0.95f), r.FruitSize * 0.7f);
                    var at = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * away;
                    float size = rng.Range(0.8f, 1.1f), width = r.FruitSize * size, length = width * r.FruitLength;
                    float turn = rng.Range(0, MathF.Tau);
                    // Long ones lie on their side, round and flat ones sit upright.
                    spots.Add(r.FruitLength > 1.15f
                        ? Lying(at + Vector3.UnitY * width * 0.48f, new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)))
                        : new(at + Vector3.UnitY * length * 0.98f, Vector3.Normalize(new Vector3(rng.Signed() * 0.15f, -1, rng.Signed() * 0.15f)), width, length, 1, key));

                    FruitSpot Lying(Vector3 middle, Vector3 axis) => new(middle - axis * length / 2, axis, width, length, 1, key);
                }
                break;
            case FruitPlace.Root:
                foreach (var stem in stems.Where(s => s.Level == 0))
                {
                    ulong key = Rng.Key(stem.Key, 950_000);
                    float size = new Rng(key).Range(0.85f, 1.1f), width = r.FruitSize * size, length = width * r.FruitLength;
                    spots.Add(new(stem.Points[0] + Vector3.UnitY * (length * r.FruitShown), -Vector3.UnitY, width, length, r.FruitShown, key));
                }
                break;
        }
        return spots;

        Vector3 Hang(Vector3 outward, Rng rng)
        {
            var side = Geo.SafeNormalize(outward with { Y = 0 }, Vector3.UnitX);
            float h = r.FruitHang;
            return Geo.SafeNormalize(side * (1.05f - MathF.Abs(h)) - Vector3.UnitY * h + new Vector3(rng.Signed(), 0, rng.Signed()) * 0.12f, -Vector3.UnitY);
        }

        void Add(Vector3 start, Vector3 axis, ulong key, float shown)
        {
            float width = r.FruitSize * new Rng(key ^ 0xF1).Range(0.85f, 1.1f);
            spots.Add(new(start, axis, width, width * r.FruitLength, shown, key));
        }
    }

    /// <summary>Half the width at <paramref name="t"/> (0 at the stalk, 1 at the far end), where 1 is the widest.</summary>
    public static float Profile(FruitShape shape, float t) => shape switch
    {
        FruitShape.Round or FruitShape.Eye => MathF.Sqrt(MathF.Max(1 - (2 * t - 1) * (2 * t - 1), 0)),
        FruitShape.Drop => MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow(t, 1.7f)), 0), 0.75f),
        FruitShape.Crystal => t < 0.62f ? 0.72f + 0.28f * t / 0.62f : MathF.Max((1 - t) / 0.38f, 0),
        FruitShape.Long => MathF.Sqrt(MathF.Max(1 - MathF.Pow(MathF.Abs(2 * t - 1), 3.5f), 0)) * (1 - 0.15f * t),
        _ => t < 0.12f ? MathF.Sqrt(MathF.Max(1 - (1 - t / 0.12f) * (1 - t / 0.12f), 0)) : MathF.Pow(MathF.Max((1 - t) / 0.88f, 0), 0.75f),
    };
}
