using Godot;

namespace BadVeggies.World;

/// <summary>A body of ore, most of it under the ground.</summary>
/// <param name="Radius">Metres around it, seen from above, that no tree may stand in.</param>
/// <param name="Hidden">Nothing of it shows until somebody digs.</param>
public sealed record Lode(string Mineral, Species Rock, Transform3D At, float Radius, bool Hidden);

/// <summary>Where the ore lies. Like <see cref="Landmarks"/>, all places are chosen once, from the ground as it was at first.</summary>
public sealed class Lodes
{
    public const float Cell = 256, Range = 900;
    private const float Spacing = 340;
    private readonly List<Lode> _all = [];
    private readonly Dictionary<string, Species[]> _rocks = [];
    private readonly ILookup<(int, int), Lode> _cells;

    /// <summary>What may lie under a biome. A name that comes twice is twice as common.</summary>
    private static string[] Kinds(Biome biome, float height) => height > 170 ? ["silver", "iron", "tin", "gold"] : biome switch
    {
        Biome.Poland => ["copper", "copper", "iron", "coal", "salt"],
        Biome.Redwoods => ["tin", "tin", "copper", "iron"],
        Biome.Desert => ["salt", "gold", "copper"],
        Biome.Savanna => ["copper", "iron", "gold"],
        Biome.Outback => ["iron", "iron", "gold"],
        Biome.Rainforest => ["gold", "tin", "coal"],
        Biome.Orient => ["tin", "coal", "silver"],
        _ => ["iron"], // out of the bog
    };

    public Lodes(Island island, Settlement village, Landmarks landmarks, uint seed, float quality)
    {
        // The first two lie within a walk of the village, so nobody has to search the whole island to begin.
        foreach (string first in new[] { "copper", "tin" })
            for (int k = 0; k < 400; k++)
            {
                float a = k * 2.4f + first.Length, away = 210 + k * 1.1f;
                float x = Settlement.X + MathF.Cos(a) * away, z = Settlement.Z + MathF.Sin(a) * away;
                if (island.Sample(island.Forest, x, z) < 0.25f && Put(first, x, z, Noise.Random(k, 0, seed + 800))) break; // out in the open, to be seen
            }
        int half = (int)(Island.Width / 2 / Spacing);
        for (int j = -half; j < half; j++)
            for (int i = -half; i < half; i++)
            {
                if (Noise.Random(i, j, seed + 801) > 0.6f) continue;
                // A few tries, because ore wants gentle ground without anything on it.
                for (uint t = 0; t < 5; t++)
                {
                    float x = (i + Noise.Random(i, j, seed + 810 + t)) * Spacing, z = (j + Noise.Random(i, j, seed + 820 + t)) * Spacing;
                    string[] kinds = Kinds(Biomes.At(x, z, seed), island.HeightAt(x, z));
                    if (Put(kinds[(int)(Noise.Random(i, j, seed + 802) * kinds.Length)], x, z, Noise.Random(i, j, seed + 803))) break;
                }
            }
        _cells = _all.ToLookup(l => Key(l.At.Origin.X, l.At.Origin.Z));

        bool Put(string mineral, float x, float z, float pick)
        {
            if (!_rocks.TryGetValue(mineral, out var rocks)) _rocks[mineral] = rocks = Rocks.Load(mineral + "_vein", quality, Range);
            var rock = rocks[(int)(pick * 97) % rocks.Length];
            float h = island.HeightAt(x, z), radius = rock.Width / 2, low = h;
            bool hidden = rock.Height < 0;
            if (h < 6) return false;
            if (village.Cleared(x, z) > 0 || new Vector2(x - Settlement.X, z - Settlement.Z).Length() < 190) return false;
            if (_all.Any(l => new Vector2(l.At.Origin.X - x, l.At.Origin.Z - z).Length() < 120) || landmarks.Around(x, z, radius + 3).Any()) return false;
            if (Viewpoints.All.Any(v => new Vector2(v.X - x, v.Z - z).Length() < 40)) return false;
            for (int k = 0; k < 12; k++)
            {
                float px = x + MathF.Cos(k * MathF.Tau / 12) * radius, pz = z + MathF.Sin(k * MathF.Tau / 12) * radius, there = island.HeightAt(px, pz);
                if (Math.Abs(there - h) > radius * (hidden ? 0.16f : 0.3f) || island.Waterways.LevelAt(px, pz) > there - 5) return false;
                low = Math.Min(low, there);
            }
            _all.Add(new Lode(mineral, rock, new Transform3D(new Basis(Vector3.Up, pick * 50), new Vector3(x, hidden ? low : h, z)), radius + 1.5f, hidden));
            return true;
        }
    }

    public IReadOnlyList<Lode> All => _all;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<Lode, bool> _hit = [];
    /// <summary>From now on somebody else shows it.</summary>
    public void Take(Lode lode) => _hit[lode] = true;

    public CellContent? Grow(int cx, int cz)
    {
        if (!_cells.Contains((cx, cz))) return null;
        var sorter = new Planting.Sorter();
        foreach (var l in _cells[(cx, cz)]) if (!_hit.ContainsKey(l)) sorter.Add(l.Rock, l.At);
        return sorter.Finish(6);
    }

    public bool Covers(float x, float z) => Around(x, z, 0).Any();

    public IEnumerable<Lode> Around(float x, float z, float reach)
    {
        const float widest = 12;
        var (left, top) = Key(x - reach - widest, z - reach - widest);
        var (right, bottom) = Key(x + reach + widest, z + reach + widest);
        for (int j = top; j <= bottom; j++)
            for (int i = left; i <= right; i++)
                foreach (var l in _cells[(i, j)])
                    if (new Vector2(l.At.Origin.X - x, l.At.Origin.Z - z).Length() < l.Radius + reach) yield return l;
    }

    private static (int, int) Key(float x, float z) => (Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
}
