using Godot;

namespace BadVeggies.World;

/// <param name="Radius">Metres around it, seen from above, that nothing else may grow in.</param>
public sealed record Landmark(Species Species, Transform3D At, float Radius);

/// <summary>
/// The large rocks one finds the way by: tors, arches, buttes, karst towers, stacks in the sea. There are only a few
/// hundred, so all their places are chosen once, at the start.
/// </summary>
public sealed class Landmarks
{
    public const float Cell = 512;
    private const float Spacing = 125, Lookup = 32;
    private readonly Island _island;
    private readonly uint _seed;
    private readonly float _stretch;
    private readonly List<Landmark> _all = [];
    private readonly Dictionary<string, Species[]> _rocks = [];
    private readonly ILookup<(int, int), Landmark> _drawn, _found;

    /// <summary>What may stand in a biome. A name that comes twice is twice as common.</summary>
    private static string[] Kinds(Biome biome, float height, float forest) => height > 430 ? ["spire", "spire", "tor", "outcrop", "cairn"] : biome switch
    {
        Biome.Poland => forest > 0.5f ? ["outcrop", "outcrop", "tor"] : ["outcrop", "tor", "balanced_rock", "dolmen", "cairn", "standing_stone"],
        Biome.Redwoods => ["outcrop", "outcrop", "basalt_columns"],
        Biome.Desert => ["desert_arch", "desert_arch", "hoodoo", "hoodoo", "butte", "mushroom_rock"],
        Biome.Savanna => ["kopje", "kopje", "balanced_rock", "tor"],
        Biome.Outback => ["red_dome", "red_butte", "yardang", "balanced_rock"],
        Biome.Rainforest => ["karst_tower"],
        Biome.Orient => ["karst_tower", "outcrop"],
        _ => [],
    };

    public Landmarks(Island island, Settlement village, uint seed, float quality)
    {
        (_island, _seed, _stretch) = (island, seed, quality);
        int half = (int)(Island.Width / 2 / Spacing);
        for (int j = -half; j < half; j++)
            for (int i = -half; i < half; i++)
            {
                float x = (i + Random(i, j, 0)) * Spacing, z = (j + Random(i, j, 1)) * Spacing;
                // The village keeps its fields and its view, and no picture is taken from inside a rock.
                if (Math.Abs(x - Settlement.X) < 175 && Math.Abs(z - Settlement.Z) < 175) continue;
                if (Viewpoints.All.Any(v => new Vector2(v.X - x, v.Z - z).Length() < 45)) continue;
                float h = island.HeightAt(x, z), pick = Random(i, j, 2);
                // They come in crowds, with nothing for a while in between.
                float crowd = Noise.Smooth(-0.22f, 0.25f, Noise.Fbm(x / 520, z / 520, seed + 710, 2)) * 1.5f;
                var biome = Biomes.At(x, z, seed);
                if (h is > -5 and < -0.8f) { if (!Island.IsInlet(x, z) && biome != Biome.Wetlands && Random(i, j, 3) < 0.6f * crowd) InSea(biome, x, z, i, j, pick); }
                else if (h > 4 && Random(i, j, 3) < (biome is Biome.Poland or Biome.Redwoods ? 0.4f : 0.6f) * crowd) OnLand(Kinds(biome, h, island.Sample(island.Forest, x, z)), x, z, i, j, pick);
            }
        _drawn = _all.ToLookup(l => (Mathf.FloorToInt(l.At.Origin.X / Cell), Mathf.FloorToInt(l.At.Origin.Z / Cell)));
        _found = _all.SelectMany(l => Squares(l.At.Origin.X, l.At.Origin.Z, l.Radius).Select(key => (key, l))).ToLookup(p => p.key, p => p.l);
    }

    public IReadOnlyList<Landmark> All => _all;

    public CellContent? Grow(int cx, int cz)
    {
        if (!_drawn.Contains((cx, cz))) return null;
        var sorter = new Planting.Sorter();
        foreach (var l in _drawn[(cx, cz)]) sorter.Add(l.Species, l.At);
        return sorter.Finish(35);
    }

    /// <summary>Whether a landmark stands here.</summary>
    public bool Covers(float x, float z) => _found[(Mathf.FloorToInt(x / Lookup), Mathf.FloorToInt(z / Lookup))].Any(l => Away(l, x, z) < l.Radius);

    /// <summary>Everything that comes within some metres of a point.</summary>
    public IEnumerable<Landmark> Around(float x, float z, float reach) => Squares(x, z, reach).SelectMany(key => _found[key]).Distinct().Where(l => Away(l, x, z) < l.Radius + reach);

    private static float Away(Landmark l, float x, float z) => new Vector2(l.At.Origin.X - x, l.At.Origin.Z - z).Length();

    private static IEnumerable<(int, int)> Squares(float x, float z, float reach)
    {
        for (int j = Mathf.FloorToInt((z - reach) / Lookup); j <= Mathf.FloorToInt((z + reach) / Lookup); j++)
            for (int i = Mathf.FloorToInt((x - reach) / Lookup); i <= Mathf.FloorToInt((x + reach) / Lookup); i++) yield return (i, j);
    }

    private float Random(int i, int j, uint channel) => Noise.Random(i, j, _seed + 700 + channel);
    private Species[] Rock(string name) => _rocks.TryGetValue(name, out var known) ? known : _rocks[name] = Rocks.Load(name, _stretch, float.PositiveInfinity);

    private void InSea(Biome biome, float x, float z, int i, int j, float pick)
    {
        bool karst = biome is Biome.Rainforest or Biome.Orient && Random(i, j, 4) < 0.75f;
        Put(karst ? "karst_tower" : Random(i, j, 4) < 0.25f ? "sea_arch" : "sea_stack", x, z, pick, 0.7f + 0.55f * Random(i, j, 5), dry: false);
        // Stacks are what is left of a cliff, so they come in rows.
        if (!karst && pick < 0.5f) Put("sea_stack", x + 17 * MathF.Cos(pick * 60), z + 17 * MathF.Sin(pick * 60), Random(i, j, 6), 0.62f, dry: false);
    }

    private void OnLand(string[] kinds, float x, float z, int i, int j, float pick)
    {
        if (kinds.Length == 0) return;
        string kind = kinds[(int)(Random(i, j, 4) * kinds.Length)];
        float size = kind == "karst_tower" ? Noise.Lerp(1, 1.35f, Random(i, j, 5)) : Noise.Lerp(0.75f, 1.3f, Random(i, j, 5));
        int count = kind switch { "standing_stone" => 9, "hoodoo" => 3 + (int)(pick * 4), "spire" or "karst_tower" => 1 + (int)(pick * 3.99f), _ => 1 };
        for (int k = 0; k < count; k++)
        {
            // Stones that people set stand in a circle, the others wherever.
            float a = kind == "standing_stone" ? k * MathF.Tau / count : k * 2.4f, away = kind switch { "standing_stone" => 7.5f, "hoodoo" => k * 3.4f, "karst_tower" => k * 13, _ => k * 8 };
            Put(kind, x + MathF.Cos(a) * away, z + MathF.Sin(a) * away, count == 1 ? pick : Random(i * 16 + k, j, 7), kind == "standing_stone" ? 0.85f + 0.3f * Random(i * 16 + k, j, 8) : size * (1 - 0.13f * Math.Min(k, 3)),
                kind == "standing_stone" ? -a : null);
        }
    }

    /// <param name="turn">Radians, or null for any.</param>
    private void Put(string name, float x, float z, float pick, float size, float? turn = null, bool dry = true)
    {
        size = Math.Clamp(size, 0.6f, Species.LargestScale);
        var kinds = Rock(name);
        var rock = kinds[(int)(pick * kinds.Length)];
        float h = _island.HeightAt(x, z), radius = rock.Width * size / 2;
        for (int k = 0; k < 8; k++)
        {
            float px = x + MathF.Cos(k * MathF.Tau / 8) * radius, pz = z + MathF.Sin(k * MathF.Tau / 8) * radius;
            if (Math.Abs(_island.HeightAt(px, pz) - h) > radius * Rocks.Body(rock).Slope) return;
            if (dry && _island.DepthAt(px, pz) > -0.4f) return;
        }
        if (_all.Any(l => Away(l, x, z) < (l.Radius + radius) * (l.Species.Name[..3] == name[..3] ? 0.75f : 1.2f))) return;
        _all.Add(new Landmark(rock, new Transform3D(new Basis(Vector3.Up, turn ?? pick * 97).Scaled(Vector3.One * size), new Vector3(x, h, z)), radius + 1));
    }
}
