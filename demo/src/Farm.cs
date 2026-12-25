using Godot;
using static BadVeggies.World.Noise;

namespace BadVeggies.World;

/// <summary>
/// What the villagers grow: strips of grain and vegetables, kitchen gardens, sunflowers by the fences and creepers on the
/// walls. BadVillages exports the fields only as part of the ground picture, so they are read back from that: every opaque
/// patch is a field, the direction of its furrows gives the rows and the colour of a strip says what kind of crop it wants.
/// </summary>
public sealed class Farm
{
    public const float Cell = 16, Range = 240;

    private enum Soil { None, Grain, Bare, Pale, Dark }

    /// <param name="Row">Metres between rows.</param>
    /// <param name="Step">Metres between plants of a row.</param>
    private sealed record Crop(string Plant, float Row, float Step, float Post = 0);

    // Strips take turns through these lists, so everything on them turns up somewhere.
    private static readonly Dictionary<Soil, Crop[]> Rotation = new()
    {
        [Soil.Grain] = [new("wheat", 0.5f, 0.42f), new("rye", 0.55f, 0.45f), new("wheat", 0.5f, 0.42f), new("barley", 0.55f, 0.45f)],
        [Soil.Bare] = [new("potato", 0.9f, 0.55f), new("cabbage", 0.7f, 0.6f), new("sugar_beet", 0.6f, 0.5f), new("onion", 0.45f, 0.35f), new("beetroot", 0.55f, 0.42f), new("carrot", 0.5f, 0.4f)],
        [Soil.Pale] = [new("sunflower", 0.85f, 0.55f), new("grapevine", 2.1f, 1.25f, 1.45f), new("peas", 0.9f, 0.6f), new("strawberry", 0.8f, 0.5f), new("sunflower", 0.85f, 0.55f), new("hops", 2.2f, 1.7f, 2.75f), new("raspberry", 2, 1.2f)],
        [Soil.Dark] = [new("corn", 0.85f, 0.5f), new("potato", 0.9f, 0.55f), new("corn", 0.85f, 0.5f), new("pumpkin", 1.9f, 1.5f), new("red_cabbage", 0.7f, 0.6f), new("corn", 0.85f, 0.5f), new("sugar_beet", 0.6f, 0.5f)],
    };
    private static readonly Crop[] Garden =
    [
        new("tomato", 0, 0.65f), new("cabbage", 0, 0.5f), new("carrot", 0, 0.35f), new("lettuce", 0, 0.34f), new("onion", 0, 0.3f),
        new("strawberry", 0, 0.45f), new("leek", 0, 0.32f), new("red_cabbage", 0, 0.5f), new("beetroot", 0, 0.38f), new("peas", 0, 0.55f),
    ];

    private readonly Settlement _village;
    private readonly Island _island;
    private readonly uint _seed;
    private readonly float _quality;
    private readonly Dictionary<string, Species> _plants = [];
    private readonly Dictionary<(int, int), Planting.Sorter> _cells = [];
    private readonly Vector2[] _obstacles;
    private readonly (Vector2 Feet, Vector2 Back)[] _mown;

    public Farm(Settlement village, Island island, uint seed, float quality)
    {
        (_village, _island, _seed, _quality) = (village, island, seed, quality);
        _obstacles = [.. village.Objects.Where(o => o.Key is "Haystack" or "Cart" or "Barrel" or "Trough").SelectMany(o => o.Value).Select(t => new Vector2(t.Origin.X, t.Origin.Z))];
        _mown = [.. Cast.Everyone.SelectMany(r => r.Day).SelectMany(d => d.Doings).Where(d => d.Clip == "scythe_mow" && d.Place[0] == '@').Distinct().Select(d =>
        {
            float[] n = [.. d.Place[1..].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture))];
            float yaw = Mathf.DegToRad(n[2]);
            return (new Vector2(n[0], n[1]), -new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)));
        })];
        PlantFields();
        PlantGardens();
        PlantWalls();
    }

    public CellContent? Grow(int cx, int cz) => _cells.TryGetValue((cx, cz), out var cell) ? cell.Finish(4) : null;

    /// <summary>Everything within some metres that can be picked, as seen from above.</summary>
    public IEnumerable<Picker.Ripe> Around(Vector3 point, float reach)
    {
        for (int cz = Mathf.FloorToInt((point.Z - reach) / Cell); cz <= Mathf.FloorToInt((point.Z + reach) / Cell); cz++)
            for (int cx = Mathf.FloorToInt((point.X - reach) / Cell); cx <= Mathf.FloorToInt((point.X + reach) / Cell); cx++)
            {
                if (!_cells.TryGetValue((cx, cz), out var cell)) continue;
                foreach (var (plant, t) in cell.Lists)
                {
                    if (plant.Harvest == null) continue;
                    for (int i = 0; i < t.Count; i += 12)
                        if (new Vector2(t[i + 3] - point.X, t[i + 11] - point.Z).LengthSquared() <= reach * reach)
                            yield return new(plant, new Transform3D(new Vector3(t[i], t[i + 4], t[i + 8]), new Vector3(t[i + 1], t[i + 5], t[i + 9]), new Vector3(t[i + 2], t[i + 6], t[i + 10]), new Vector3(t[i + 3], t[i + 7], t[i + 11])));
                }
            }
    }

    private void Add(Species plant, Transform3D at)
    {
        var key = (Mathf.FloorToInt(at.Origin.X / Cell), Mathf.FloorToInt(at.Origin.Z / Cell));
        if (!_cells.TryGetValue(key, out var cell)) _cells[key] = cell = new Planting.Sorter();
        cell.Add(plant, at);
    }

    private Species Plant(string name) => _plants.TryGetValue(name, out var plant) ? plant : _plants[name] = name switch
    {
        "post" => Post(),
        "ivy_wall" or "virginia_creeper" or "climbing_rose" => PlantLibrary.Tree(name, _quality * 2, 320, 0.25f),
        "hops" => PlantLibrary.Tree(name, _quality * 2, Range, 0.3f),
        "grapevine" or "raspberry" => PlantLibrary.Tree(name, _quality * 2, Range, 0.7f),
        _ => PlantLibrary.GroundCover(name, _quality * 3, Range, 0),
    };

    /// <summary>A fence post of the village, to stretch into whatever vines need to climb.</summary>
    private Species Post()
    {
        var root = GD.Load<PackedScene>("res://village/PostRail_LOD0.glb").Instantiate();
        var source = root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0];
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/building.gdshader") };
        material.SetShaderParameter("atlas", _village.Atlas);
        material.SetShaderParameter("atlas_normal", _village.AtlasNormal);
        material.SetShaderParameter("shown_from", 0);
        material.SetShaderParameter("shown_to", Range * 0.7f);
        var post = new Species("post", [new Level(source.Mesh, material, 0, Range * 0.7f, RenderingServer.ShadowCastingSetting.On)], Range, 1.15f, 0.14f);
        root.Free();
        return post;
    }

    private void PlantFields()
    {
        var turn = new Dictionary<Soil, int>();
        foreach (var strip in Strips())
        {
            int count = turn.GetValueOrDefault(strip.Soil);
            turn[strip.Soil] = count + 1;
            var crop = Rotation[strip.Soil][count % Rotation[strip.Soil].Length];
            var plant = Plant(crop.Plant);
            int rows = Math.Max((int)((strip.To - strip.From - 0.3f) / crop.Row), 1), steps = (int)((strip.End - strip.Start) / crop.Step);
            float first = (strip.From + strip.To - (rows - 1) * crop.Row) / 2, facing = -MathF.Atan2(strip.Along.Y, strip.Along.X);
            for (int r = 0; r < rows; r++)
                for (int s = 0; s <= steps; s++)
                {
                    float a = Noise.Random(s, r, _seed + 300 + (uint)count), b = Noise.Random(s, r, _seed + 340 + (uint)count), c = Noise.Random(s, r, _seed + 380 + (uint)count);
                    if (c < 0.03f) continue; // some always fail
                    var at = strip.Along * (strip.Start + (s + 0.3f + a * 0.4f) * crop.Step) + strip.Across * (first + r * crop.Row + (b - 0.5f) * 0.1f);
                    if (SoilAt(at) == Soil.None || _obstacles.Any(o => o.DistanceSquaredTo(at) < 3.2f) || Mown(at)) continue;
                    // Vines lean along their wire; everything else may face anywhere.
                    float yaw = crop.Plant == "grapevine" ? facing + (a < 0.5f ? 0 : MathF.PI) : c * 90;
                    Stand(plant, at, yaw, Vector3.One * Lerp(0.85f, 1.15f, b));
                    if (crop.Post > 0 && (crop.Plant == "hops" || s % 3 == 0)) Stand(Plant("post"), at, facing, new Vector3(0.7f, crop.Post / 1.15f, 0.7f));
                }
        }
    }

    /// <summary>As far as a scythe reaches around whoever mows there, and behind them where they came from.</summary>
    private bool Mown(Vector2 at) => _mown.Any(m => at.DistanceSquaredTo(m.Feet + m.Back * Math.Clamp((at - m.Feet).Dot(m.Back), 0, 4)) < 1.5f * 1.5f);

    private void Stand(Species plant, Vector2 at, float yaw, Vector3 scale) =>
        Add(plant, new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(scale), new Vector3(at.X, _island.HeightAt(at.X, at.Y) - 0.03f, at.Y)));

    /// <summary>The beds of BadVillages come as rows two metres long. Each row grows one vegetable.</summary>
    private void PlantGardens()
    {
        foreach (var row in _village.Objects.GetValueOrDefault("Crops") ?? [])
        {
            Vector3 along = row.Basis.Column0.Normalized(), across = row.Basis.Column2.Normalized();
            var crop = Garden[(int)(Noise.Random(Mathf.RoundToInt(row.Origin.Dot(across) / 0.3f), 0, _seed + 310) * Garden.Length)];
            for (float t = -1 + crop.Step / 2; t < 1; t += crop.Step)
            {
                var p = row.Origin + along * t;
                float a = Noise.Random(Mathf.RoundToInt(p.X * 20), Mathf.RoundToInt(p.Z * 20), _seed + 311);
                Stand(Plant(crop.Plant), new Vector2(p.X, p.Z), a * 70, Vector3.One * Lerp(0.7f, 0.95f, a));
            }
        }
        // Sunflowers look over some of the garden fences.
        int fence = 0;
        foreach (var piece in _village.Objects.GetValueOrDefault("FencePicket") ?? [])
        {
            if (Noise.Random(fence++ / 3, 0, _seed + 312) > 0.16f) continue;
            for (int i = 0; i < 4; i++)
            {
                float a = Noise.Random(fence, i, _seed + 313);
                var p = piece.Origin + piece.Basis.Column0 * (-0.75f + i * 0.5f + a * 0.2f) + piece.Basis.Column2 * (0.35f + a * 0.3f);
                if (_village.Worn(p.X, p.Z) < 0.3f) Stand(Plant("sunflower"), new Vector2(p.X, p.Z), a * 70, Vector3.One * Lerp(0.9f, 1.25f, a));
            }
        }
    }

    /// <summary>Roses on houses, creeper on barns, ivy on the chapel: always on a wall without a door.</summary>
    private void PlantWalls()
    {
        int n = 0;
        foreach (var (kind, centre, half, turn) in _village.Walls)
        {
            float pick = Noise.Random(n++, 0, _seed + 320);
            string? vine = kind switch { "Chapel" => "ivy_wall", "Barn" => pick < 0.6f ? "virginia_creeper" : "ivy_wall", "House" => pick < 0.55f ? "climbing_rose" : null, _ => null };
            if (vine == null) continue;
            // Buildings have their door on +Z, so a vine there would be in the way.
            float side = kind == "Chapel" ? MathF.PI : pick * 10 % 1 < 0.5f ? MathF.PI / 2 : -MathF.PI / 2;
            float reach = (kind == "Chapel" ? half.Y : half.X) + 0.06f, width = kind == "Chapel" ? half.X : half.Y;
            var facing = new Basis(Vector3.Up, turn + side);
            var plant = Plant(vine);
            float scale = Math.Min(1.1f, width * 1.8f / plant.Width);
            var p = new Vector3(centre.X, 0, centre.Y) + facing.Column2 * reach;
            Add(plant, new Transform3D(facing * Basis.FromScale(new Vector3(scale, scale, 1)), new Vector3(p.X, _island.HeightAt(p.X, p.Z) - 0.05f, p.Z)));
        }
    }

    /// <summary>One crop's share of a field. All numbers are metres along the two axes.</summary>
    private readonly record struct Strip(Soil Soil, Vector2 Along, Vector2 Across, float Start, float End, float From, float To);

    private Soil SoilAt(Vector2 at)
    {
        var (pixels, side) = _village.Picture;
        int x = (int)(((at.X - Settlement.X) / _village.Size + 0.5f) * side), y = (int)(((at.Y - Settlement.Z) / _village.Size + 0.5f) * side);
        return x < 0 || y < 0 || x >= side || y >= side || pixels[(y * side + x) * 4 + 3] < 240 ? Soil.None : Soil.Bare;
    }

    private IEnumerable<Strip> Strips()
    {
        const int skip = 2;         // half the resolution is plenty
        const float bin = 0.25f;    // metres
        var (pixels, full) = _village.Picture;
        int side = full / skip;
        float metres = _village.Size / side;
        var seen = new bool[side * side];
        for (int start = 0; start < seen.Length; start++)
        {
            if (seen[start] || !Opaque(start)) continue;
            var field = new List<int> { start };
            seen[start] = true;
            for (int k = 0; k < field.Count; k++)
                foreach (int next in (ReadOnlySpan<int>)[field[k] - 1, field[k] + 1, field[k] - side, field[k] + side])
                    if (next >= 0 && next < seen.Length && !seen[next] && Opaque(next)) { seen[next] = true; field.Add(next); }
            if (field.Count * metres * metres < 100) continue;

            // Furrows are lines of one colour, so brightness changes most across them.
            double xx = 0, xy = 0, yy = 0;
            foreach (int p in field)
            {
                if (p % side is 0 || p % side == side - 1 || p < side || p >= seen.Length - side || !Opaque(p - 1) || !Opaque(p + 1) || !Opaque(p - side) || !Opaque(p + side)) continue;
                double dx = Light(p + 1) - Light(p - 1), dy = Light(p + side) - Light(p - side);
                xx += dx * dx; xy += dx * dy; yy += dy * dy;
            }
            double spread = Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy);
            if (spread < 0.4 * (xx + yy)) continue; // no furrows, so it is a road
            float angle = (float)(0.5 * Math.Atan2(2 * xy, xx - yy));
            Vector2 across = new(MathF.Cos(angle), MathF.Sin(angle)), along = new(-across.Y, across.X);

            var places = field.Select(p => new Vector2((p % side + 0.5f) * metres - _village.Size / 2 + Settlement.X, (p / side + 0.5f) * metres - _village.Size / 2 + Settlement.Z)).ToArray();
            float low = places.Min(p => p.Dot(across)), first = places.Min(p => p.Dot(along)), last = places.Max(p => p.Dot(along));
            var sums = new Dictionary<int, (Vector3 Colour, int Count)>();
            for (int k = 0; k < places.Length; k++)
            {
                int b = (int)((places[k].Dot(across) - low) / bin), o = Offset(field[k]);
                var (colour, count) = sums.GetValueOrDefault(b);
                sums[b] = (colour + new Vector3(pixels[o], pixels[o + 1], pixels[o + 2]), count + 1);
            }
            int bins = sums.Keys.Max() + 1;
            for (int b = 0; b < bins;)
            {
                var soil = Kind(b);
                int from = b;
                while (b < bins && Kind(b) == soil) b++;
                // Narrower ones are the balks between two strips.
                if (soil != Soil.None && (b - from) * bin > 1.6f) yield return new Strip(soil, along, across, first, last, low + from * bin, low + b * bin);
            }

            Soil Kind(int b)
            {
                if (!sums.TryGetValue(b, out var sum) || sum.Count * metres * metres < 1) return Soil.None;
                var c = sum.Colour / sum.Count;
                return c.X > 172 ? Soil.Grain : c.Y > c.X * 0.92f ? c.Y < 125 ? Soil.Dark : Soil.Pale : c.X < 130 ? Soil.Bare : Soil.None;
            }
        }

        int Offset(int p) => (p / side * skip * full + p % side * skip) * 4;
        bool Opaque(int p) => pixels[Offset(p) + 3] >= 240;
        double Light(int p) => Offset(p) is var o ? pixels[o] + pixels[o + 1] + pixels[o + 2] : 0;
    }
}
