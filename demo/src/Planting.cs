using Godot;
using static BadVeggies.World.Noise;

namespace BadVeggies.World;

/// <summary>A tree or bush of the island.</summary>
/// <param name="Spot">Its place in the planting grid, which identifies it.</param>
public sealed record Standing(Species Species, Transform3D Transform, (int, int) Spot, bool Bush);

/// <summary>
/// Decides what grows where. Every answer depends only on the position, so cells can be built in any order, on any
/// thread, and thrown away and rebuilt at will: nothing about hundreds of thousands of trees has to be stored.
/// </summary>
/// <param name="island">As it was before anybody dug.</param>
/// <param name="works">What people did to it since. Plants keep their places; only their heights follow, and bare earth stays bare.</param>
/// <param name="lodes">Trees keep off the ore, or nobody could dig it out.</param>
public sealed class Planting(Island island, Earthworks works, Settlement village, Landmarks landmarks, Lodes lodes, uint seed, float quality)
{
    public const float TreeCell = 64, GiantCell = 128, FarCell = 256, GroundCell = 32;
    public const float GroundRange = 130;
    public const float TreeSpacing = 5.4f;

    /// <summary>Which of the trees a field draws: ordinary ones and undergrowth, the giants, or all of them far away.</summary>
    public enum Layer { Near, Giants, Far }

    /// <summary>Up to where ordinary trees, and giants, are drawn as real meshes.</summary>
    public float NearTreeRange { get; } = 480 * quality;
    public float GiantRange { get; } = 1050 * quality;

    private readonly Dictionary<Biome, Flora> _floras = Flora.Load(quality);

    /// <summary>One of each forest tree.</summary>
    public IEnumerable<Species> TreeSpecies => _floras.Values.SelectMany(f => f.Low).Distinct();

    public CellContent? Trees(int cx, int cz, float cellSize, Layer layer)
    {
        var sorter = new Sorter();
        // The grid is shared by all cell sizes, so the far forest is made of exactly the same trees.
        int x0 = Mathf.CeilToInt(cx * cellSize / TreeSpacing), x1 = Mathf.CeilToInt((cx + 1) * cellSize / TreeSpacing);
        int z0 = Mathf.CeilToInt(cz * cellSize / TreeSpacing), z1 = Mathf.CeilToInt((cz + 1) * cellSize / TreeSpacing);
        for (int j = z0; j < z1; j++)
            for (int i = x0; i < x1; i++)
            {
                if (_felled.ContainsKey((i, j))) continue;
                var place = SiteAt(i, j);
                sorter.Lift = place is { } spot ? works.At(spot.X, spot.Z) : 0;
                if (PlantAt(i, j, place) is { } plant)
                {
                    if (plant.Bush ? layer == Layer.Near : layer == Layer.Far || plant.Species.Giant == (layer == Layer.Giants)) 
                    {
                        sorter.Add(plant.Species, plant.Transform);
                        if (layer != Layer.Far) foreach (var (vine, at) in VinesOn(plant)) sorter.Add(vine, at);
                    }
                    continue;
                }
                if (layer != Layer.Near || place is not { } site) continue;
                var (_, _, x, z, h, forest, size, sx, sz, slope, biome, wet) = site;
                var up = new Vector3(-sx, 1.5f, -sz).Normalized();
                if (!wet && h is > 2 and < 560 && slope < 0.6f && Noise.Random(i, j, seed + 9) < 0.004f + 0.035f * Smooth(0.2f, 0.7f, forest))
                    sorter.Add(Flora.Choose(_floras[biome].Fallen, size * 31 % 1), x, h - 0.06f, z, Lerp(0.75f, 1.3f, size), size * 60, up);
                else if (StoneOn(site) is { } stone) sorter.Add(stone.Rock, stone.At);
            }
        return sorter.Finish(layer == Layer.Near ? 30 : 75);
    }

    private readonly Dictionary<string, Species[]> _stones = new[] { "granite_stone", "mossy_stone", "limestone_stone", "sandstone_stone", "red_stone" }.ToDictionary(n => n, n => Rocks.Load(n, quality, 200))
        .Concat(new[] { "granite_boulder", "mossy_boulder", "mossy_group", "leaning_rock", "shore_boulder", "slate_jagged", "limestone_boulder", "limestone_cluster", "basalt_boulder", "sandstone_boulder", "sandstone_group", "red_boulder" }
            .ToDictionary(n => n, n => Rocks.Load(n, quality, 450))).ToDictionary(p => p.Key, p => p.Value);

    /// <summary>The loose rock on a spot where nothing grows, if any.</summary>
    private (Species Rock, Transform3D At)? StoneOn(in Site site)
    {
        var (i, j, x, z, h, forest, size, _, _, slope, biome, wet) = site;
        float chance = 0.012f + 0.13f * Smooth(0.5f, 1.0f, slope) + 0.08f * Smooth(0.65f, 0.9f, island.Sample(island.Flow, x, z)) + (h < 4 ? 0.03f : 0);
        if (wet || biome == Biome.Wetlands || Noise.Random(i, j, seed + 6) >= chance) return null;
        float pick = Noise.Random(i, j, seed + 30);
        // Many small ones, few large ones.
        string name = h < 4 ? pick < 0.4f ? "granite_stone" : "shore_boulder"
            : h > 380 ? pick < 0.45f ? "granite_stone" : pick < 0.8f ? "granite_boulder" : "slate_jagged"
            : biome switch
            {
                Biome.Poland when forest < 0.25f => pick < 0.6f ? "granite_stone" : pick < 0.96f ? "granite_boulder" : "leaning_rock",
                Biome.Poland => pick < 0.55f ? "mossy_stone" : pick < 0.88f ? "mossy_boulder" : "mossy_group",
                Biome.Redwoods => pick < 0.5f ? "mossy_stone" : pick < 0.7f ? "mossy_boulder" : pick < 0.92f ? "basalt_boulder" : "mossy_group",
                Biome.Rainforest or Biome.Orient => pick < 0.55f ? "limestone_stone" : pick < 0.88f ? "limestone_boulder" : "limestone_cluster",
                Biome.Outback => pick < 0.6f ? "red_stone" : "red_boulder",
                _ => pick < 0.55f ? "sandstone_stone" : pick < 0.88f ? "sandstone_boulder" : "sandstone_group",
            };
        var kinds = _stones[name];
        var rock = kinds[(int)(size * 97) % kinds.Length];
        float scale = Lerp(0.65f, Species.LargestScale, size * size), steep = Math.Max(slope - Rocks.Body(rock).Slope * 0.8f, 0);
        // On ground steeper than it was made for it sits deeper, or its downhill side would hang in the air.
        return (rock, new Transform3D(new Basis(Vector3.Up, size * 60).Scaled(Vector3.One * scale), new Vector3(x, h - Math.Min(steep * rock.Width * 0.45f, rock.Height * 0.6f) * scale, z)));
    }

    /// <summary>Whether a place is in the mouth of a cave, or that many metres around it.</summary>
    public Func<float, float, float, bool> Mouth { get; set; } = (_, _, _) => false;
    /// <summary>What lies in the rivers.</summary>
    public RiverStones? InRivers { get; set; }

    /// <summary>Every loose rock within some metres of a point.</summary>
    public IEnumerable<(Species Rock, Transform3D At)> StonesAround(Vector3 point, float reach)
    {
        foreach (var stone in InRivers?.Around(point.X, point.Z, reach) ?? []) yield return (stone.Rock, stone.At);
        foreach (var patch in Around().OfType<CellContent>().SelectMany(c => c.Patches).Where(p => _stones.Values.Any(s => s.Contains(p.Species))))
            for (int i = 0; i < patch.Count; i++)
            {
                float[] t = patch.Transforms;
                int k = i * 12;
                if (new Vector2(t[k + 3] - point.X, t[k + 11] - point.Z).Length() > reach) continue;
                yield return (patch.Species, new Transform3D(new Vector3(t[k], t[k + 4], t[k + 8]), new Vector3(t[k + 1], t[k + 5], t[k + 9]), new Vector3(t[k + 2], t[k + 6], t[k + 10]), new Vector3(t[k + 3], t[k + 7], t[k + 11])));
            }

        IEnumerable<CellContent?> Around()
        {
            const float cell = TreeSpacing * 2;
            for (int z = Mathf.FloorToInt((point.Z - reach) / cell) - 1; z <= (point.Z + reach) / cell; z++)
                for (int x = Mathf.FloorToInt((point.X - reach) / cell) - 1; x <= (point.X + reach) / cell; x++) yield return Trees(x, z, cell, Layer.Near);
        }
    }

    /// <summary>One spot of the grid that all trees and bushes stand on.</summary>
    private readonly record struct Site(int I, int J, float X, float Z, float Height, float Forest, float Size, float SlopeX, float SlopeZ, float Slope, Biome Biome, bool Wet);

    private Site? SiteAt(int i, int j)
    {
        float x = (i + Noise.Random(i, j, seed) * 0.85f) * TreeSpacing, z = (j + Noise.Random(i, j, seed + 1) * 0.85f) * TreeSpacing;
        if (Math.Abs(x) > Island.Width / 2 - 8 || Math.Abs(z) > Island.Width / 2 - 8) return null;
        float h = island.HeightAt(x, z);
        if (h < -0.8f || Mouth(x, z, 4.5f) || lodes.Covers(x, z) || landmarks.Covers(x, z) || village.Cleared(x, z) > Noise.Random(i, j, seed + 14) * 0.9f + 0.02f) return null;
        var biome = BiomeAt(x, z, i, j, 60);
        if (h < 1.5f && biome != Biome.Wetlands) return null;
        var (sx, sz) = island.SlopeAt(x, z);
        return new Site(i, j, x, z, h, island.Sample(island.Forest, x, z), Noise.Random(i, j, seed + 3), sx, sz, MathF.Sqrt(sx * sx + sz * sz), biome, h - island.WaterAt(x, z) < 0.4f && h > 0 && island.WaterAt(x, z) > 0);
    }

    /// <summary>What stands on a spot: something the villagers planted, or whatever grows there by itself.</summary>
    private Standing? PlantAt(int i, int j, in Site? site) => (_planted ??= PlantVillage()).TryGetValue((i, j), out var planted) ? planted : site is { } wild ? PlantOn(wild) : null;

    private static readonly string[] FruitTrees = ["apple_tree", "plum_tree", "sour_cherry", "pear_tree"];
    /// <summary>What only villagers plant.</summary>
    private readonly Species[] _fruit = [.. FruitTrees.Select(n => PlantLibrary.Tree(n, quality)), .. new[] { "red_currant", "gooseberry" }.Select(n => PlantLibrary.Tree(n, quality * 1.5f, 240))];

    private Dictionary<(int, int), Standing>? _planted;

    /// <summary>Turns the trees of the village into ours, so they get a crown worth the name and can be chopped.</summary>
    private Dictionary<(int, int), Standing> PlantVillage()
    {
        var species = _floras.Values.SelectMany(f => f.Low.Concat(f.Bushes)).Concat(_fruit).DistinctBy(s => s.Name).ToDictionary(s => s.Name);
        var result = new Dictionary<(int, int), Standing>();
        foreach (var (kind, at) in village.Trees)
        {
            var (x, z) = (at.Origin.X, at.Origin.Z);
            // Beyond the last fence the island's own forest takes over.
            if (village.Cleared(x, z) < 0.5f || village.Worn(x, z) > 0.5f) continue;
            var spot = (Mathf.FloorToInt(x / TreeSpacing), Mathf.FloorToInt(z / TreeSpacing));
            float random = Noise.Random(spot.Item1, spot.Item2, seed + 15), scale = at.Basis.Column1.Length();
            var tree = species[kind switch
            {
                "Bush" => random < 0.3f ? "bush_a" : random < 0.5f ? "red_currant" : random < 0.7f ? "gooseberry" : random < 0.85f ? "raspberry" : "elderberry",
                "TreeFruit" => FruitTrees[(int)(random * FruitTrees.Length)],
                "TreeBirch" => "birch_a",
                "TreeConifer" => random < 0.5f ? "scots_pine" : "birch_a",
                "TreePoplar" => "birch_gold",
                _ => random < 0.6f ? "linden" : "oak_a",
            }];
            if (kind == "TreeFruit") scale *= 0.85f;
            // Crowns may touch a roof but not grow through it.
            if (village.ToWall(x, z) < tree.Width * scale * 0.42f) continue;
            var place = new Transform3D(new Basis(Vector3.Up, random * 40).Scaled(Vector3.One * scale), new Vector3(x, island.HeightAt(x, z) - 0.15f, z));
            result.TryAdd(spot, new Standing(tree, place, spot, kind == "Bush"));
        }
        // An orchard on the open slope west of the road, a kind of fruit to every row.
        Vector2 along = new(0.75f, 0.66f), across = new(-0.66f, 0.75f);
        for (int row = 0; row < 4; row++)
            for (int n = 0; n < 6; n++)
            {
                var at = new Vector2(Settlement.X - 69, Settlement.Z - 48) + along * ((n - 2.5f) * 5.6f) + across * ((row - 1.5f) * 5.8f);
                var spot = (Mathf.FloorToInt(at.X / TreeSpacing), Mathf.FloorToInt(at.Y / TreeSpacing));
                float random = Noise.Random(row, n, seed + 16);
                if (village.Cleared(at.X, at.Y) < 0.5f || village.Worn(at.X, at.Y) > 0.3f || village.ToWall(at.X, at.Y) < 4 || random < 0.06f) continue;
                result[spot] = new Standing(species[FruitTrees[row]], new Transform3D(new Basis(Vector3.Up, random * 40).Scaled(Vector3.One * Lerp(0.65f, 0.85f, random)), new Vector3(at.X, island.HeightAt(at.X, at.Y) - 0.12f, at.Y)), spot, false);
            }
        return result;
    }

    /// <summary>The tree or bush that grows on a spot by itself, if any.</summary>
    private Standing? PlantOn(in Site site)
    {
        var (i, j, x, z, h, forest, size, _, _, slope, biome, wet) = site;
        if (wet) return null; // only stones lie in rivers
        var flora = _floras[biome];
        float pick = Noise.Random(i, j, seed + 2);
        var tree = pick < forest * 0.9f ? TreeFor(flora, x, z, h, forest, i, j) : null;
        // Wide crowns need more room than the grid gives. Thinned out, they let pools of light through.
        if (tree != null && Noise.Random(i, j, seed + 8) > 88 / (tree.Width * tree.Width)) tree = null;
        float grown = Lerp(0.72f, 1.3f, size * size * 0.5f + size * 0.5f);
        if (tree == null && flora.Shore != null && h is > 1.9f and < 7 && slope < 0.3f && pick > 0.86f) tree = flora.Shore;
        if (tree == null && forest < 0.05f && pick > 0.9965f && h is > 5 and < 260 && slope < 0.4f) // lone meadow trees grow broad
            (tree, grown) = (Flora.Choose(flora.Lone, size), Lerp(1, 1.35f, size));
        if (tree != null) return new Standing(tree, Upright(h - 0.15f - slope * Math.Max(0.5f, tree.Height * 0.045f), grown, size * 40), (i, j), false);

        float bushes = (0.02f + 0.3f * Smooth(0.02f, 0.3f, forest) * (1 - forest * flora.Shade)) * flora.Bushiness;
        if (h is > 0.4f and < 520 && slope < 0.85f && Noise.Random(i, j, seed + 5) < bushes)
            return new Standing(Flora.Choose(flora.Bushes, Drift(x, z, 45, 66, i, j)), Upright(h - 0.1f - slope * 0.4f, Lerp(0.6f, 1.35f, size), size * 50), (i, j), true);
        return null;

        Transform3D Upright(float y, float scale, float turn) => new(new Basis(Vector3.Up, turn).Scaled(Vector3.One * scale), new Vector3(x, y, z));
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), bool> _felled = [];
    public bool Felled((int, int) spot) => _felled.ContainsKey(spot);
    /// <summary>What grew on a spot at the start, whether it still stands or not.</summary>
    public Standing? First((int I, int J) spot) => PlantAt(spot.I, spot.J, SiteAt(spot.I, spot.J));
    public List<int> Store() => [.. _felled.Keys.Order().SelectMany(s => new[] { s.Item1, s.Item2 })];
    /// <summary>Before anything is drawn.</summary>
    public void Restore(List<int> spots) { for (int i = 0; i + 1 < spots.Count; i += 2) _felled[(spots[i], spots[i + 1])] = true; }

    /// <summary>From now on nothing grows there. Whoever draws the spot already has to be told, see <see cref="PlantField.Hide"/>.</summary>
    /// Whatever hangs on the tree goes with it.
    public void Fell(Standing plant, IReadOnlyList<PlantField> drawn)
    {
        _felled[plant.Spot] = true;
        Vector3[] vines = [.. VinesOn(plant).Select(v => v.At.Origin)];
        foreach (var field in drawn)
        {
            field.Hide(plant.Transform.Origin);
            foreach (var vine in vines) field.Hide(plant.Transform.Origin, vine);
        }
    }

    /// <summary>Ivy on the trunk, lianas or moss on the branches.</summary>
    private IEnumerable<(Species Vine, Transform3D At)> VinesOn(Standing plant)
    {
        if (plant.Bush || plant.Species.Chopped is not { } parts) yield break;
        var (i, j) = plant.Spot;
        var root = plant.Transform.Origin;
        float scale = plant.Transform.Basis.Scale.Y;
        var flora = _floras[Biomes.At(root.X, root.Z, seed)];
        if (flora.Climber is { } ivy && parts.Leaves != null && plant.Species.Height * scale > ivy.Height * 1.9f
            && Noise.Random(i, j, seed + 26) < 0.05f + 0.6f * Smooth(0.05f, 0.35f, Fbm(root.X / 60, root.Z / 60, seed + 70, 2)))
        {
            var log = parts.Logs[0];
            float thick = log.Radius * scale * 1.12f / TrunkOfIvy;
            // Up the trunk, whichever way that leans.
            var up = plant.Transform.Basis * (log.Place * new Vector3(0, log.Length / 2, 0));
            if (thick < 2.2f)
                yield return (ivy, new Transform3D(new Basis(new Quaternion(Vector3.Up, up.Normalized())) * new Basis(Vector3.Up, i * 2.4f) * Basis.FromScale(new Vector3(thick, Lerp(0.75f, 1.25f, Noise.Random(i, j, seed + 27)), thick)), root));
        }
        // Palms have fronds, not branches.
        if (flora.Hanging is not { } hanging || plant.Species.Name is "queen_palm" or "coconut" or "tree_fern" || plant.Species.Perches is not { Count: > 0 } perches) yield break;
        int count = (int)(Noise.Random(i, j, seed + 28) * (flora.Hangings + 1));
        for (int k = 0; k < count; k++)
        {
            float a = Noise.Random(i * 31 + k, j, seed + 29);
            var from = plant.Transform * perches[(int)(a * perches.Count)];
            from.Y += 0.35f; // up into the leaves
            float size = Math.Min(Lerp(0.6f, 1.3f, a * 17 % 1), (from.Y - Math.Max(root.Y, 0) - 0.6f) / hanging.Height);
            if (size > 0.4f) yield return (hanging, new Transform3D(new Basis(Vector3.Up, a * 90).Scaled(Vector3.One * size), from + Vector3.Down * hanging.Height * 0.97f * size));
        }
    }

    /// <summary>The trunk that ivy_trunk was grown on, in metres.</summary>
    private const float TrunkOfIvy = 0.25f;

    /// <summary>Every tree and bush within some metres of a point.</summary>
    public IEnumerable<Standing> Around(Vector3 point, float reach)
    {
        for (int j = Mathf.FloorToInt((point.Z - reach) / TreeSpacing) - 1; j <= (point.Z + reach) / TreeSpacing; j++)
            for (int i = Mathf.FloorToInt((point.X - reach) / TreeSpacing) - 1; i <= (point.X + reach) / TreeSpacing; i++)
                if (!_felled.ContainsKey((i, j)) && PlantAt(i, j, SiteAt(i, j)) is { } plant
                    && new Vector2(plant.Transform.Origin.X - point.X, plant.Transform.Origin.Z - point.Z).Length() <= reach) yield return plant;
    }

    private Species TreeFor(Flora flora, float x, float z, float h, float forest, int i, int j)
    {
        // Few trees stand dead in the valleys, many just below the tree line.
        if (Noise.Random(i, j, seed + 10) < 0.008f + 0.12f * Smooth(330, 520, h)) return Flora.Choose(flora.Dead, Noise.Random(i, j, seed + 11));
        float cold = Smooth(70, 260, h - flora.Warmth + Fbm(x / 340, z / 340, seed + 60, 3) * 190);
        if (Noise.Random(i, j, seed + 4) < cold * 0.96f) return Flora.Choose(flora.High, Drift(x, z, 160, 67, i, j));
        // Light-loving trees come first in each list and take the edges of the forest.
        return Flora.Choose(flora.Low, Drift(x, z, 210, 61, i, j) * Lerp(0.55f, 1, Smooth(0.1f, 0.7f, forest)));
    }

    /// <summary>0 to 1, alike for neighbours, so that plants of a kind stand together.</summary>
    private float Drift(float x, float z, float scale, uint channel, int i, int j) =>
        Smooth(-0.62f, 0.62f, Fbm(x / scale, z / scale, seed + channel, 2) * 1.25f + (Noise.Random(i, j, seed + channel + 20) - 0.5f) * 0.5f);

    /// <param name="mix">How many metres plants of two biomes mingle at the border.</param>
    private Biome BiomeAt(float x, float z, int i, int j, float mix) =>
        Biomes.At(x + (Noise.Random(i, j, seed + 12) - 0.5f) * 2 * mix, z + (Noise.Random(i, j, seed + 13) - 0.5f) * 2 * mix, seed);

    /// <summary>From here on nothing small grows in dug ground.</summary>
    public const float Bare = 0.3f;

    public CellContent? Ground(int cx, int cz)
    {
        const float spacing = 0.72f;
        var sorter = new Sorter();
        int n = (int)(GroundCell / spacing);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int gi = cx * n + i, gj = cz * n + j;
                float x = cx * GroundCell + (i + Noise.Random(gi, gj, seed + 20)) * GroundCell / n, z = cz * GroundCell + (j + Noise.Random(gi, gj, seed + 21)) * GroundCell / n;
                if (Math.Abs(x) > Island.Width / 2 - 8 || Math.Abs(z) > Island.Width / 2 - 8) continue;
                float h = island.HeightAt(x, z);
                if (works.BareAt(x, z) > Bare || Mouth(x, z, 1)) continue;
                sorter.Lift = works.At(x, z);
                if (village.Worn(x, z) > 0.25f + 0.4f * Noise.Random(gi, gj, seed + 25)) continue;
                if (h is < -0.5f or > 600) continue;
                var biome = BiomeAt(x, z, gi, gj, 15);
                if (h < 2.4f && biome != Biome.Wetlands || island.WaterAt(x, z) is > 0 and var water && h < water + 0.15f && (island.Waterways.BesideTrickle(x, z) ?? 0) < 0.25f + 0.9f * Noise.Random(gi, gj, seed + 26)) continue;
                var flora = _floras[biome];
                var (sx, sz) = island.SlopeAt(x, z);
                float slope = MathF.Sqrt(sx * sx + sz * sz), forest = island.Sample(island.Forest, x, z), flow = island.Sample(island.Flow, x, z);
                float pick = Noise.Random(gi, gj, seed + 22), size = Noise.Random(gi, gj, seed + 23), kind = Noise.Random(gi, gj, seed + 24);
                float fine = Fbm(x / 7, z / 7, seed + 63, 2);
                float open = (1 - Smooth(0.45f, 0.95f, forest + fine * 0.5f) * 0.8f) * (1 - Smooth(0.6f, 0.85f, slope + fine * 0.2f)) * (1 - Smooth(0.66f, 0.8f, flow)) * Smooth(2.4f, 5, h) * (1 - Smooth(380, 600, h) * 0.8f);
                var normal = new Vector3(-sx, 1.6f, -sz).Normalized();
                float drift = Fbm(x / 38, z / 38, seed + 64, 3);
                if (biome == Biome.Wetlands && h < 5)
                {
                    // Reed beds along the water, gaps of mud between them.
                    float bed = Smooth(0.0f, 0.3f, drift + fine * 0.25f) * (1 - Smooth(2.5f, 5, h)) * 0.3f;
                    if (pick < bed) sorter.Add(Flora.Choose(flora.Special, kind * 0.35f + Smooth(-0.3f, 0.3f, Fbm(x / 70, z / 70, seed + 65, 2)) * 0.65f), x, h - 0.05f, z, Lerp(0.7f, 1.25f, size), size * 70, Vector3.Up);
                    else if (h > 1.2f && pick < open + 0.25f) sorter.Add(flora.Grass, x, h - 0.05f, z, Lerp(0.75f, 1.35f, size), size * 70, normal);
                }
                else if (flora.Creeper != null && forest > 0.45f && slope < 0.5f && pick < 0.3f * Smooth(0.08f, 0.3f, Fbm(x / 24, z / 24, seed + 69, 2)))
                    sorter.Add(flora.Creeper, x, h + 0.03f, z, Lerp(0.6f, 1.1f, size), size * 70, normal);
                else if (forest > 0.3f && kind < (0.17f * Smooth(-0.1f, 0.25f, drift) + 0.02f) * flora.Ferns && slope < 0.8f)
                    sorter.Add(flora.Fern, x, h - 0.04f, z, Lerp(0.7f, 1.35f, size), size * 70, normal);
                else if (pick < open * flora.Lushness)
                {
                    float bloom = Smooth(0.08f, 0.4f, drift) * (1 - forest) * 0.3f, special = Smooth(0.12f, 0.35f, Fbm(x / 55, z / 55, seed + 68, 3)) * flora.SpecialShare * Smooth(3, 12, h);
                    if (kind > 1 - special) sorter.Add(Flora.Choose(flora.Special, size), x, h - 0.03f, z, Lerp(0.8f, 1.35f, size), size * 70, normal);
                    else if (kind < bloom && flora.Flowers.Count > 0) sorter.Add(Flora.Choose(flora.Flowers, Smooth(-0.35f, 0.35f, Fbm(x / 60, z / 60, seed + 65, 2) + (size - 0.5f) * 0.35f)), x, h - 0.03f, z, Lerp(0.8f, 1.3f, size), size * 70, normal);
                    else sorter.Add(flora.Grass, x, h - 0.05f, z, Lerp(0.75f, 1.35f, size) * (1 + drift * 0.45f) * (1 - 0.45f * village.Cleared(x, z)), size * 70, normal); // geese and scythes keep it short
                }
            }
        return sorter.Finish(3);
    }

    /// <summary>Collects plants by species.</summary>
    internal sealed class Sorter
    {
        private readonly Dictionary<Species, List<float>> _lists = [];
        public IEnumerable<KeyValuePair<Species, List<float>>> Lists => _lists;
        private float _low = float.MaxValue, _high = float.MinValue;
        /// <summary>Added to the height of everything from now on.</summary>
        public float Lift { get; set; }

        public void Add(Species species, float x, float y, float z, float scale, float turn, Vector3 up)
        {
            var basis = new Basis(new Quaternion(Vector3.Up, up)) * new Basis(Vector3.Up, turn);
            var (a, b, c) = (basis.Column0 * scale, basis.Column1 * scale, basis.Column2 * scale);
            Add(species, new Transform3D(a, b, c, new Vector3(x, y, z)));
        }

        public void Add(Species species, Transform3D at)
        {
            if (!_lists.TryGetValue(species, out var list)) _lists[species] = list = [];
            Vector3 a = at.Basis.Column0, b = at.Basis.Column1, c = at.Basis.Column2, o = at.Origin + Vector3.Up * Lift;
            list.AddRange([a.X, b.X, c.X, o.X, a.Y, b.Y, c.Y, o.Y, a.Z, b.Z, c.Z, o.Z]);
            _low = Math.Min(_low, o.Y); _high = Math.Max(_high, o.Y);
        }

        public CellContent? Finish(float headroom) =>
            _lists.Count == 0 ? null : new CellContent([.. _lists.Select(p => new Patch(p.Key, [.. p.Value]))], _low, _high + headroom);
    }
}
