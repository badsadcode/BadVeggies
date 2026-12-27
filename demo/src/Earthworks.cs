using System.Runtime.InteropServices;

namespace BadVeggies.World;

public enum Job { Dig, Raise, Flatten }

/// <summary>What one stroke did to the ground: how much higher each sample is than before.</summary>
public sealed class Change(int left, int top, int side, float[] by, float moved)
{
    public (int Left, int Top, int Side) Samples => (left, top, side);
    /// <summary>Cubic metres, dug or heaped up.</summary>
    public float Moved => moved;
    public float West => left * Earthworks.Step - Island.Width / 2;
    public float North => top * Earthworks.Step - Island.Width / 2;
    public float Size => (side - 1) * Earthworks.Step;

    public bool Covers(float x, float z) => x > West && z > North && x < West + Size && z < North + Size;

    /// <summary>How much the ground rose at a point.</summary>
    public float At(float x, float z)
    {
        if (!Covers(x, z)) return 0;
        float u = (x - West) / Earthworks.Step, v = (z - North) / Earthworks.Step;
        int i = Math.Min((int)u, side - 2), j = Math.Min((int)v, side - 2), p = j * side + i;
        return Noise.Lerp(Noise.Lerp(by[p], by[p + 1], u - i), Noise.Lerp(by[p + side], by[p + side + 1], u - i), v - j);
    }
}

/// <summary>
/// What people did to the ground: how much higher or lower it is than the island made it, and whether it is bare earth.
/// Kept apart from the island and only where somebody dug, in squares with a sample every half metre. No Godot types,
/// and a stroke depends on nothing but its arguments, so a server could run it. One thread writes, any may read.
/// </summary>
public sealed class Earthworks(Island wild)
{
    public const float Step = 0.5f, TileSize = 16;
    /// <summary>Nobody gets further than this from the first height of the ground. Caves count on it: they stay deeper.</summary>
    public const float Deepest = 5, Highest = 5;
    /// <summary>The steepest wall that holds, as a height per metre. Deeper holes have to be wider.</summary>
    public const float Steepest = 1.8f;
    public const int Quads = 32, Side = Quads + 1, Tiles = (int)(Island.Width / TileSize), MostTiles = 2048;
    private const int Last = Tiles * Quads;

    /// <summary>One square. Its outermost samples are those of its neighbours too.</summary>
    public sealed record Tile(int X, int Z, int Number, float[] By, float[] Bare);

    private readonly Tile?[] _tiles = new Tile?[Tiles * Tiles];
    private readonly List<Tile> _all = [];

    public IReadOnlyList<Tile> All => _all;

    public static float Radius(Job job) => job == Job.Flatten ? 2.3f : 1.7f;

    /// <summary>How much higher the ground is than it was at first.</summary>
    public float At(float x, float z) => _all.Count == 0 ? 0 : Sample(x, z, false);
    /// <summary>0 where it is as it was, 1 where nothing grows any more.</summary>
    public float BareAt(float x, float z) => _all.Count == 0 ? 0 : Sample(x, z, true);

    private float Sample(float x, float z, bool bare)
    {
        float u = (x + Island.Width / 2) / TileSize, v = (z + Island.Width / 2) / TileSize;
        if (!(u >= 0 && v >= 0 && u < Tiles && v < Tiles) || Volatile.Read(ref _tiles[(int)v * Tiles + (int)u]) is not { } tile) return 0;
        u = (u - tile.X) * Quads; v = (v - tile.Z) * Quads;
        int i = Math.Min((int)u, Quads - 1), j = Math.Min((int)v, Quads - 1), p = j * Side + i;
        float[] map = bare ? tile.Bare : tile.By;
        return Noise.Lerp(Noise.Lerp(map[p], map[p + 1], u - i), Noise.Lerp(map[p + Side], map[p + Side + 1], u - i), v - j);
    }

    /// <summary>Wears the grass off without moving any earth.</summary>
    /// <param name="bare">For a place: 0 to 1.</param>
    public Change Wear(float x, float z, float reach, Func<float, float, float> bare)
    {
        int left = Math.Max((int)MathF.Floor((x - reach + Island.Width / 2) / Step), 1), top = Math.Max((int)MathF.Floor((z - reach + Island.Width / 2) / Step), 1);
        int side = Math.Min((int)MathF.Ceiling(reach * 2 / Step) + 1, Last - Math.Max(left, top));
        for (int j = top; j < top + side; j++)
            for (int i = left; i < left + side; i++)
            {
                float px = i * Step - Island.Width / 2, pz = j * Step - Island.Width / 2;
                if (bare(px, pz) is > 0.01f and var much) Write(i, j, At(px, pz), much);
            }
        return new Change(left, top, side, new float[side * side], 0);
    }

    /// <summary>One stroke of the spade.</summary>
    /// <param name="level">For <see cref="Job.Flatten"/>: the height it should get.</param>
    /// <param name="room">For a place: how freely it may be worked, 0 to 1, and how low it may get.</param>
    /// <param name="strength">How much earth a stroke moves, compared to a plain spade.</param>
    /// <returns>Null if nothing moved.</returns>
    public Change? Work(Job job, float x, float z, float level, Func<float, float, (float Freely, float Lowest)> room, float strength = 1)
    {
        float radius = Radius(job);
        int left = Math.Max((int)MathF.Floor((x - radius + Island.Width / 2) / Step), 1), top = Math.Max((int)MathF.Floor((z - radius + Island.Width / 2) / Step), 1);
        int side = (int)MathF.Ceiling(radius * 2 / Step) + 2;
        if (left + side >= Last || top + side >= Last) return null;
        // With a border of one sample that stays as it is.
        float[] first = new float[side * side], before = new float[side * side], after = new float[side * side], share = new float[side * side], loose = new float[side * side], floor = new float[side * side];
        for (int p = 0; p < before.Length; p++)
        {
            int i = p % side, j = p / side;
            float px = (left + i) * Step - Island.Width / 2, pz = (top + j) * Step - Island.Width / 2;
            first[p] = wild.HeightAt(px, pz);
            before[p] = after[p] = first[p] + At(px, pz);
            float away = MathF.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z));
            if (i == 0 || j == 0 || i == side - 1 || j == side - 1 || away >= radius) continue;
            var (freely, lowest) = room(px, pz);
            loose[p] = freely;
            floor[p] = Math.Min(Math.Max(first[p] - Deepest, lowest), before[p]); // it may lie lower already, and that is no reason to lift it
            float weight = share[p] = freely * (1 - Noise.Smooth(radius * 0.45f, radius, away));
            float wish = job switch
            {
                Job.Dig => before[p] - 0.55f * strength * weight,
                Job.Raise => before[p] + 0.45f * strength * weight,
                _ => before[p] + Math.Clamp(level - before[p], -0.6f, 0.6f) * Math.Min(weight * 1.6f * strength, 1),
            };
            wish = Math.Min(Math.Max(wish, floor[p]), first[p] + Highest);
            // A limit stops a stroke, it does not undo what is already there.
            bool down = job == Job.Dig || job == Job.Flatten && level < before[p];
            after[p] = wish < before[p] == down ? wish : before[p];
        }
        // Edges crumble a little, so that rims get round.
        if (job != Job.Flatten)
        {
            float[] sharp = (float[])after.Clone();
            for (int p = 0; p < after.Length; p++)
            {
                if (loose[p] <= 0) continue;
                float round = Noise.Lerp(sharp[p], (sharp[p - 1] + sharp[p + 1] + sharp[p - side] + sharp[p + side]) / 4, 0.45f * loose[p]);
                after[p] = job == Job.Dig ? Math.Min(sharp[p], Math.Max(round, floor[p])) : Math.Max(sharp[p], Math.Min(round, first[p] + Highest));
            }
        }
        // Walls that would not hold stay where they were.
        for (int pass = 0; pass < 6; pass++)
            for (int n = 0; n < after.Length; n++)
            {
                int p = pass % 2 == 0 ? n : after.Length - 1 - n, i = p % side, j = p / side;
                if (i == 0 || j == 0 || i == side - 1 || j == side - 1 || after[p] == before[p]) continue;
                float low = float.MinValue, high = float.MaxValue;
                for (int k = 0; k < 9; k++)
                {
                    if (k == 4) continue;
                    int dx = k % 3 - 1, dz = k / 3 - 1;
                    float next = after[p + dz * side + dx], most = Steepest * Step * (dx != 0 && dz != 0 ? 1.41421f : 1);
                    (low, high) = (Math.Max(low, next - most), Math.Min(high, next + most));
                }
                after[p] = after[p] < before[p] ? Math.Min(Math.Max(after[p], low), before[p]) : Math.Max(Math.Min(after[p], high), before[p]);
            }

        float moved = 0;
        for (int p = 0; p < after.Length; p++) moved += Math.Abs(after[p] - before[p]) * Step * Step;
        if (moved < 0.03f && job != Job.Flatten || moved < 0.01f) return null;
        var by = new float[side * side];
        for (int p = 0; p < after.Length; p++)
        {
            float bare = Math.Max(share[p] <= 0 ? 0 : Math.Min(share[p] * 1.7f, 1), after[p] == before[p] ? 0 : Noise.Smooth(0.02f, 0.2f, Math.Abs(after[p] - first[p])));
            if (after[p] == before[p] && bare == 0) continue;
            if (!Write(left + p % side, top + p / side, after[p] - first[p], bare)) continue;
            by[p] = after[p] - before[p];
        }
        return new Change(left, top, side, by, moved);
    }

    // ---------------------------------------------------------------- saving

    /// <summary>A change that touches every square, for whoever shows them.</summary>
    public static Change Everywhere => new(0, 0, Last + 1, [], 0);

    public List<SaveGame.EarthTile> Store() => [.. _all.Select(t => new SaveGame.EarthTile(t.X, t.Z, MemoryMarshal.AsBytes(t.By.AsSpan()).ToArray(), MemoryMarshal.AsBytes(t.Bare.AsSpan()).ToArray()))];

    /// <summary>Only on ground that nobody has touched yet.</summary>
    public void Restore(IEnumerable<SaveGame.EarthTile> tiles)
    {
        foreach (var saved in tiles)
        {
            if (saved.X < 0 || saved.Z < 0 || saved.X >= Tiles || saved.Z >= Tiles || Get(saved.X, saved.Z) is not { } tile) continue;
            MemoryMarshal.Cast<byte, float>(saved.By).CopyTo(tile.By);
            MemoryMarshal.Cast<byte, float>(saved.Bare).CopyTo(tile.Bare);
        }
    }

    /// <summary>Sets a sample in every square that shares it.</summary>
    private bool Write(int i, int j, float by, float bare)
    {
        int tx = i / Quads, tz = j / Quads, u = i % Quads, v = j % Quads;
        // All of them or none, or the squares would come apart.
        for (int k = 0; k < 4; k++) if (((k & 1) == 0 || u == 0) && ((k & 2) == 0 || v == 0) && Get(tx - (k & 1), tz - (k >> 1)) == null) return false;
        for (int k = 0; k < 4; k++)
        {
            if ((k & 1) != 0 && u != 0 || (k & 2) != 0 && v != 0) continue;
            var tile = Get(tx - (k & 1), tz - (k >> 1))!;
            int p = ((k & 2) != 0 ? Quads : v) * Side + ((k & 1) != 0 ? Quads : u);
            tile.By[p] = by;
            tile.Bare[p] = Math.Max(tile.Bare[p], bare);
        }
        return true;
    }

    private Tile? Get(int x, int z)
    {
        if (_tiles[z * Tiles + x] is { } known) return known;
        if (_all.Count >= MostTiles) return null;
        var tile = new Tile(x, z, _all.Count, new float[Side * Side], new float[Side * Side]);
        _all.Add(tile);
        Volatile.Write(ref _tiles[z * Tiles + x], tile);
        return tile;
    }
}
