using Godot;
using static BadVeggies.World.Noise;

namespace BadVeggies.World;

/// <summary>
/// Decides what grows where. Every answer depends only on the position, so cells can be built in any order, on any
/// thread, and thrown away and rebuilt at will: nothing about hundreds of thousands of trees has to be stored.
/// </summary>
public sealed class Planting(Island island, uint seed, float quality)
{
    public const float TreeCell = 64, FarCell = 256, GroundCell = 32;
    public const float GroundRange = 130;
    private const float TreeSpacing = 5.4f;

    private readonly Species[] _oaks = [PlantLibrary.Tree("oak_a", quality), PlantLibrary.Tree("oak_b", quality)];
    private readonly Species[] _pines = [PlantLibrary.Tree("pine_a", quality), PlantLibrary.Tree("pine_b", quality), PlantLibrary.Tree("pine_c", quality)];
    private readonly Species _birch = PlantLibrary.Tree("birch_a", quality), _goldenBirch = PlantLibrary.Tree("birch_gold", quality);
    private readonly Species _bush = PlantLibrary.Tree("bush_a", quality * 1.5f, 320);
    private readonly Species _grass = PlantLibrary.GroundCover("grass", quality * 3.2f, GroundRange, 0.9f);
    private readonly Species _fern = PlantLibrary.GroundCover("fern", quality * 3, GroundRange * 0.8f, 0.35f);
    private readonly Species[] _flowers = [.. new[] { "daisy", "cornflower", "poppy" }.Select(n => PlantLibrary.GroundCover(n, quality * 3, GroundRange * 0.75f, 0))];

    /// <summary>Up to where trees are drawn as real meshes.</summary>
    public float NearTreeRange { get; } = 480 * quality;

    public CellContent? Trees(int cx, int cz, float cellSize, bool withUndergrowth, IReadOnlyList<Species>? rocks = null)
    {
        var sorter = new Sorter();
        // The grid is shared by all cell sizes, so the far forest is made of exactly the same trees.
        int x0 = Mathf.CeilToInt(cx * cellSize / TreeSpacing), x1 = Mathf.CeilToInt((cx + 1) * cellSize / TreeSpacing);
        int z0 = Mathf.CeilToInt(cz * cellSize / TreeSpacing), z1 = Mathf.CeilToInt((cz + 1) * cellSize / TreeSpacing);
        for (int j = z0; j < z1; j++)
            for (int i = x0; i < x1; i++)
            {
                float x = (i + Noise.Random(i, j, seed) * 0.85f) * TreeSpacing, z = (j + Noise.Random(i, j, seed + 1) * 0.85f) * TreeSpacing;
                if (Math.Abs(x) > Island.Width / 2 - 8 || Math.Abs(z) > Island.Width / 2 - 8) continue;
                float h = island.HeightAt(x, z);
                if (h < 1.5f) continue;
                float forest = island.Sample(island.Forest, x, z), pick = Noise.Random(i, j, seed + 2), size = Noise.Random(i, j, seed + 3);
                var (sx, sz) = island.SlopeAt(x, z);
                float slope = MathF.Sqrt(sx * sx + sz * sz);
                var tree = pick < forest * 0.9f ? TreeFor(x, z, h, forest, Noise.Random(i, j, seed + 4)) : null;
                // Oak crowns are twice as wide as the grid. Thinned out, they let pools of light through.
                if (tree != null && _oaks.Contains(tree) && Noise.Random(i, j, seed + 8) > 0.42f) tree = null;
                if (tree != null)
                    sorter.Add(tree, x, h - 0.15f - slope * 0.5f, z, Lerp(0.72f, 1.3f, size * size * 0.5f + size * 0.5f), size * 40, Vector3.Up);
                else if (forest < 0.05f && pick > 0.9965f && h is > 5 and < 260 && slope < 0.4f) // lone meadow trees grow broad
                    sorter.Add(_oaks[size > 0.5f ? 1 : 0], x, h - 0.2f - slope * 0.5f, z, Lerp(1, 1.35f, size), size * 40, Vector3.Up);
                else if (withUndergrowth && h is > 4 and < 520 && slope < 0.85f && Noise.Random(i, j, seed + 5) < 0.02f + 0.3f * Smooth(0.02f, 0.3f, forest) * (1 - forest))
                    sorter.Add(_bush, x, h - 0.1f - slope * 0.4f, z, Lerp(0.6f, 1.35f, size), size * 50, Vector3.Up);
                else if (withUndergrowth && rocks != null)
                {
                    float chance = 0.004f + 0.10f * Smooth(0.5f, 1.0f, slope) + 0.05f * Smooth(0.65f, 0.9f, island.Sample(island.Flow, x, z)) + (h < 4 ? 0.02f : 0);
                    if (Noise.Random(i, j, seed + 6) < chance)
                        sorter.Add(rocks[(int)(size * 97) % rocks.Count], x, h - 0.2f, z, 0.35f + 2.6f * MathF.Pow(size, 5) + size * 0.7f, size * 60, new Vector3(-sx, 1.5f, -sz).Normalized());
                }
            }
        return sorter.Finish(30);
    }

    private Species TreeFor(float x, float z, float h, float forest, float pick)
    {
        float cold = Smooth(70, 260, h + Fbm(x / 340, z / 340, seed + 60, 3) * 190);
        float birches = Smooth(0.05f, 0.35f, Fbm(x / 210, z / 210, seed + 61, 3)) * 0.75f + (1 - forest) * 0.3f;
        if (pick < cold * 0.96f) return _pines[(int)(pick * 9973) % 3];
        pick = Noise.Random((int)(x * 8), (int)(z * 8), seed + 7);
        if (pick < birches) return Fbm(x / 120, z / 120, seed + 62, 3) + (pick - 0.4f) * 0.5f > 0.05f ? _goldenBirch : _birch;
        return pick > 0.9f ? _pines[1] : _oaks[(int)(pick * 9973) % 2];
    }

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
                if (h is < 2.4f or > 600) continue;
                var (sx, sz) = island.SlopeAt(x, z);
                float slope = MathF.Sqrt(sx * sx + sz * sz), forest = island.Sample(island.Forest, x, z), flow = island.Sample(island.Flow, x, z);
                float pick = Noise.Random(gi, gj, seed + 22), size = Noise.Random(gi, gj, seed + 23), kind = Noise.Random(gi, gj, seed + 24);
                float fine = Fbm(x / 7, z / 7, seed + 63, 2);
                float open = (1 - Smooth(0.45f, 0.95f, forest + fine * 0.5f) * 0.8f) * (1 - Smooth(0.6f, 0.85f, slope + fine * 0.2f)) * (1 - Smooth(0.66f, 0.8f, flow)) * Smooth(2.4f, 5, h) * (1 - Smooth(380, 600, h) * 0.8f);
                var normal = new Vector3(-sx, 1.6f, -sz).Normalized();
                float drift = Fbm(x / 38, z / 38, seed + 64, 3);
                if (forest > 0.3f && kind < 0.17f * Smooth(-0.1f, 0.25f, drift) + 0.02f && slope < 0.8f)
                    sorter.Add(_fern, x, h - 0.04f, z, Lerp(0.7f, 1.35f, size), size * 70, normal);
                else if (pick < open)
                {
                    float bloom = Smooth(0.08f, 0.4f, drift) * (1 - forest) * 0.3f;
                    if (kind < bloom) sorter.Add(_flowers[Fbm(x / 60, z / 60, seed + 65, 2) + (size - 0.5f) * 0.35f is var f && f < -0.08f ? 1 : f < 0.14f ? 0 : 2], x, h - 0.03f, z, Lerp(0.8f, 1.3f, size), size * 70, normal);
                    else sorter.Add(_grass, x, h - 0.05f, z, Lerp(0.75f, 1.35f, size) * (1 + drift * 0.45f), size * 70, normal);
                }
            }
        return sorter.Finish(2);
    }

    /// <summary>Collects plants by species.</summary>
    private sealed class Sorter
    {
        private readonly Dictionary<Species, List<float>> _lists = [];
        private float _low = float.MaxValue, _high = float.MinValue;

        public void Add(Species species, float x, float y, float z, float scale, float turn, Vector3 up)
        {
            if (!_lists.TryGetValue(species, out var list)) _lists[species] = list = [];
            var basis = new Basis(new Quaternion(Vector3.Up, up)) * new Basis(Vector3.Up, turn);
            var (a, b, c) = (basis.Column0 * scale, basis.Column1 * scale, basis.Column2 * scale);
            list.AddRange([a.X, b.X, c.X, x, a.Y, b.Y, c.Y, y, a.Z, b.Z, c.Z, z]);
            _low = Math.Min(_low, y); _high = Math.Max(_high, y);
        }

        public CellContent? Finish(float headroom) =>
            _lists.Count == 0 ? null : new CellContent([.. _lists.Select(p => new Patch(p.Key, [.. p.Value]))], _low, _high + headroom);
    }
}
