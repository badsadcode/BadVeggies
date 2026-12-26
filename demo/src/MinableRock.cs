// Copied from BadCaves (src/BadCaves.Core/MinableRock.cs), which is made for that. Change it there, not here.
using System.IO.Compression;
using System.Numerics;

namespace BadVeggies.World;

/// <summary>What a bite changed.</summary>
/// <param name="Blocks">Blocks that have to be drawn anew. Draw all of them before the next picture, or a seam opens.</param>
/// <param name="Volume">Rock that came off, in cubic metres.</param>
public sealed record Bite(IReadOnlyList<(int X, int Y, int Z)> Blocks, float Volume);

/// <summary>Triangles of one block, counter-clockwise as seen from the air. Colours are linear RGBA, red in the lowest byte. Tangents are for the normal map; the other direction is always normal x tangent.</summary>
public sealed record BlockMesh(Vector3[] Points, Vector3[] Normals, Vector3[] Tangents, Vector2[] Uvs, uint[] Colors, int[] Rock, int[] Floor);

/// <summary>
/// Rock and air around a cave, in blocks, and the surface between them. The generator uses it to make the cave, and a game to mine in it.
/// This file needs no other one: copy it into the game. docs/format.md describes the file it reads.
/// </summary>
/// <remarks>
/// Seams: samples lie on the borders between blocks, and a border counts as a layer of cells without thickness. A point of the surface
/// in such a cell lies exactly in the border, and depends on nothing but the samples there. So both sides get the same points.
/// </remarks>
public sealed class MinableRock
{
    /// <summary>Cells along a block, and metres between samples. 0.3125 is exact in binary, so both sides of a border calculate the same.</summary>
    public const int Cells = 16;
    public const float Cell = 0.3125f, Size = Cells * Cell;
    /// <summary>Samples between two columns of the limit.</summary>
    public const int Coarse = 4;
    private const uint Magic = 0x4B524342, Version = 1; // "BCRK"
    private const int Samples = Cells * Cells * Cells;

    public enum State : byte
    {
        /// <summary>Rock that never breaks.</summary>
        Fast,
        Rock, Air,
        /// <summary>Has samples of its own.</summary>
        Mixed,
    }

    private sealed class Block
    {
        public readonly sbyte[] Distance = new sbyte[Samples]; // centimetres; negative in rock
        public readonly byte[] Floor = new byte[Samples]; // 1 where the surface is earth
        public readonly byte[] Color = new byte[Samples * 3];
    }

    private readonly State[] _states;
    private readonly Block?[] _blocks;
    private readonly short[] _limit;
    private readonly int _wide, _deep;

    public (int X, int Y, int Z) Low { get; }
    public (int X, int Y, int Z) Many { get; }
    /// <summary>Colour of rock that nobody has seen yet, linear, three bytes.</summary>
    public (byte R, byte G, byte B) Fresh { get; set; }

    public MinableRock((int X, int Y, int Z) low, (int X, int Y, int Z) many)
    {
        (Low, Many) = (low, many);
        _states = new State[many.X * many.Y * many.Z];
        _blocks = new Block?[_states.Length];
        (_wide, _deep) = (many.X * Cells / Coarse + 1, many.Z * Cells / Coarse + 1);
        _limit = new short[_wide * _deep];
    }

    public IEnumerable<(int X, int Y, int Z)> Blocks { get { for (int i = 0; i < _states.Length; i++) yield return (Low.X + i % Many.X, Low.Y + i / Many.X % Many.Y, Low.Z + i / Many.X / Many.Y); } }
    public static (int X, int Y, int Z) BlockAt(Vector3 p) => ((int)MathF.Floor(p.X / Size), (int)MathF.Floor(p.Y / Size), (int)MathF.Floor(p.Z / Size));

    private int Index(int x, int y, int z)
    {
        (x, y, z) = (x - Low.X, y - Low.Y, z - Low.Z);
        return x < 0 || y < 0 || z < 0 || x >= Many.X || y >= Many.Y || z >= Many.Z ? -1 : (z * Many.Y + y) * Many.X + x;
    }

    public State this[int x, int y, int z]
    {
        get { int i = Index(x, y, z); return i < 0 ? State.Fast : _states[i]; }
        set { int i = Index(x, y, z); _states[i] = value; if (value == State.Mixed) _blocks[i] ??= new(); else _blocks[i] = null; }
    }

    // ---------------------------------------------------------------- samples. Sample (i, j, k) lies at (i, j, k) * Cell.

    private static int In(int i, int j, int k) => ((k & Cells - 1) * Cells + (j & Cells - 1)) * Cells + (i & Cells - 1);

    /// <summary>Distance to the surface in centimetres: negative in rock, positive in air, never zero.</summary>
    public sbyte Distance(int i, int j, int k)
    {
        int b = Index(i >> 4, j >> 4, k >> 4);
        return b < 0 ? (sbyte)-127 : _blocks[b] is { } block ? block.Distance[In(i, j, k)] : _states[b] == State.Air ? (sbyte)127 : (sbyte)-127;
    }

    public void Set(int i, int j, int k, sbyte distance) => Own(i, j, k).Distance[In(i, j, k)] = distance;

    public void Paint(int i, int j, int k, bool floor, byte r, byte g, byte b)
    {
        var block = Own(i, j, k);
        int at = In(i, j, k);
        block.Floor[at] = floor ? (byte)1 : (byte)0;
        (block.Color[at * 3], block.Color[at * 3 + 1], block.Color[at * 3 + 2]) = (r, g, b);
    }

    /// <summary>The block of a sample. Plain rock or air gets samples of its own first.</summary>
    private Block Own(int i, int j, int k)
    {
        int b = Index(i >> 4, j >> 4, k >> 4);
        if (_blocks[b] is { } known) return known;
        var made = _blocks[b] = new();
        Array.Fill(made.Distance, _states[b] == State.Air ? (sbyte)127 : (sbyte)-127);
        for (int n = 0; n < Samples; n++) (made.Color[n * 3], made.Color[n * 3 + 1], made.Color[n * 3 + 2]) = Fresh;
        _states[b] = State.Mixed;
        return made;
    }

    /// <summary>Mining is allowed below this height. Columns lie <see cref="Coarse"/> samples apart; the lowest of the four around counts.</summary>
    public float Limit(float x, float z)
    {
        int i = Math.Clamp((int)MathF.Floor((x / Cell - Low.X * Cells) / Coarse), 0, _wide - 2), k = Math.Clamp((int)MathF.Floor((z / Cell - Low.Z * Cells) / Coarse), 0, _deep - 2), at = k * _wide + i;
        return Math.Min(Math.Min(_limit[at], _limit[at + 1]), Math.Min(_limit[at + _wide], _limit[at + _wide + 1])) * 0.01f;
    }

    public void SetLimits(Func<float, float, float> highest)
    {
        for (int k = 0; k < _deep; k++)
            for (int i = 0; i < _wide; i++) _limit[k * _wide + i] = (short)Math.Clamp(MathF.Floor(highest((Low.X * Cells + i * Coarse) * Cell, (Low.Z * Cells + k * Coarse) * Cell) * 100), short.MinValue, short.MaxValue);
    }

    private float Blend(Vector3 p, Func<int, int, int, float> value)
    {
        p /= Cell;
        int i = (int)MathF.Floor(p.X), j = (int)MathF.Floor(p.Y), k = (int)MathF.Floor(p.Z);
        float u = p.X - i, v = p.Y - j, w = p.Z - k, sum = 0;
        for (int c = 0; c < 8; c++)
        {
            float share = ((c & 1) == 0 ? 1 - u : u) * ((c & 2) == 0 ? 1 - v : v) * ((c & 4) == 0 ? 1 - w : w);
            if (share > 0) sum += share * value(i + (c & 1), j + (c >> 1 & 1), k + (c >> 2));
        }
        return sum;
    }

    /// <summary>Distance to the surface in metres, up to 1.27: negative in rock.</summary>
    public float At(Vector3 p) => Blend(p, (i, j, k) => Distance(i, j, k)) * 0.01f;

    /// <summary>Whether there is still rock where something hangs or stands.</summary>
    public bool Holds(Vector3 anchor) => At(anchor) < 0;

    // ---------------------------------------------------------------- mining

    /// <summary>Whether the rock at a place can break.</summary>
    public bool Breaks(Vector3 p) { var (x, y, z) = BlockAt(p); return this[x, y, z] != State.Fast && p.Y <= Limit(p.X, p.Z); }

    /// <summary>
    /// Takes a bite out of the rock. The same bites give the same cave in any order, so a game only has to save the bites.
    /// </summary>
    public Bite Dig(Vector3 at, float radius)
    {
        var changed = new HashSet<(int, int, int)>();
        int off = 0;
        float reach = radius + Cell * 2;
        int Low(float v) => (int)MathF.Ceiling((v - reach) / Cell);
        int High(float v) => (int)MathF.Floor((v + reach) / Cell);
        for (int k = Low(at.Z); k <= High(at.Z); k++)
            for (int i = Low(at.X); i <= High(at.X); i++)
            {
                float limit = Limit(i * Cell, k * Cell);
                for (int j = Low(at.Y); j <= High(at.Y); j++)
                {
                    var p = new Vector3(i, j, k) * Cell;
                    if (p.Y > limit || this[i >> 4, j >> 4, k >> 4] == State.Fast) continue;
                    // Not round, but as if pieces had come off.
                    float air = radius * (0.72f + 0.28f * Rough(p)) - Vector3.Distance(p, at);
                    int now = (int)Math.Clamp(MathF.Round(air * 100), -127, 127), old = Distance(i, j, k);
                    if (now == 0) now = 1; // exactly on the surface would make two cells share a point
                    if (now <= old) continue;
                    if (old < 0 && now >= 0) off++;
                    Set(i, j, k, (sbyte)now);
                    // Neighbours need the samples next to the border too, for their light.
                    for (int c = 0; c < 8; c++) changed.Add((i + ((c & 1) == 0 ? -2 : 1) >> 4, j + ((c & 2) == 0 ? -2 : 1) >> 4, k + ((c & 4) == 0 ? -2 : 1) >> 4));
                }
            }
        return new([.. changed.Where(b => Index(b.Item1, b.Item2, b.Item3) >= 0).Order()], off * Cell * Cell * Cell);
    }

    /// <summary>Smooth noise from 0 to 1, with a grain of half a metre.</summary>
    private static float Rough(Vector3 p)
    {
        p *= 2;
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        float u = p.X - x, v = p.Y - y, w = p.Z - z, sum = 0;
        for (int c = 0; c < 8; c++)
        {
            uint h = (uint)(x + (c & 1)) * 0x27D4EB2D ^ (uint)(y + (c >> 1 & 1)) * 0x165667B1 ^ (uint)(z + (c >> 2)) * 0x9E3779B1;
            h = (h ^ h >> 15) * 0x85EBCA6B; h ^= h >> 13;
            sum += ((c & 1) == 0 ? 1 - u : u) * ((c & 2) == 0 ? 1 - v : v) * ((c & 4) == 0 ? 1 - w : w) * (h & 0xFFFF) / 65535f;
        }
        return sum;
    }

    // ---------------------------------------------------------------- the surface

    private static readonly (int A, int B)[] Edges = [(0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7)];
    private static readonly int[][] Sides = [[4, 6, 8, 10], [5, 7, 9, 11], [0, 2, 8, 9], [1, 3, 10, 11], [0, 1, 4, 5], [2, 3, 6, 7]];
    private const int Layers = Cells + 2; // cells, with one layer more at each border

    /// <summary>
    /// The surface in one block: a point in every cell through which it passes, and four corners around every step between two samples
    /// that it crosses. Four corners a, b, c, d are the triangles a b c and a c d. A second list says which of them are floor.
    /// </summary>
    public (List<Vector3> Points, List<int> Corners, List<bool> Floor) Surface((int X, int Y, int Z) block)
    {
        var points = new List<Vector3>();
        var corners = new List<int>();
        var floor = new List<bool>();
        if (this[block.X, block.Y, block.Z] != State.Mixed && !Touched(block)) return (points, corners, floor);
        int ox = block.X * Cells, oy = block.Y * Cells, oz = block.Z * Cells;
        const int n = Cells + 1;
        var v = new sbyte[n * n * n];
        for (int k = 0, at = 0; k < n; k++) for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) v[at++] = Distance(ox + i, oy + j, oz + k);
        // Cell c lies between the samples c - 1 and c; the first and the last cell are the borders, where both are the same.
        static int From(int c) => Math.Max(c - 1, 0);
        static int To(int c) => Math.Min(c, Cells);
        var of = new int[Layers * Layers * Layers]; // where the points of a cell start, 12 for each: one for each edge
        var edges = new List<int> { 0 };
        Span<int> e8 = stackalloc int[8], parent = stackalloc int[12];
        Span<Vector3> corner = stackalloc Vector3[8];
        for (int ck = 0; ck < Layers; ck++)
            for (int cj = 0; cj < Layers; cj++)
                for (int ci = 0; ci < Layers; ci++)
                {
                    int air = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        e8[c] = v[(((c & 4) == 0 ? From(ck) : To(ck)) * n + ((c & 2) == 0 ? From(cj) : To(cj))) * n + ((c & 1) == 0 ? From(ci) : To(ci))];
                        if (e8[c] >= 0) air++;
                    }
                    if (air is 0 or 8) continue;
                    for (int c = 0; c < 8; c++) corner[c] = new(ox + ((c & 1) == 0 ? From(ci) : To(ci)), oy + ((c & 2) == 0 ? From(cj) : To(cj)), oz + ((c & 4) == 0 ? From(ck) : To(ck)));
                    // Two sheets that pass through one cell get a point each.
                    for (int e = 0; e < 12; e++) parent[e] = e8[Edges[e].A] < 0 != e8[Edges[e].B] < 0 ? e : -1;
                    foreach (var side in Sides)
                    {
                        int first = -1;
                        foreach (int e in side)
                        {
                            if (parent[e] < 0) continue;
                            int root = Root(parent, e);
                            if (first < 0) first = root; else if (root != first) parent[root] = first;
                        }
                    }
                    int start = edges.Count;
                    of[(ck * Layers + cj) * Layers + ci] = start;
                    for (int e = 0; e < 12; e++) edges.Add(-1);
                    for (int e = 0; e < 12; e++)
                    {
                        if (parent[e] < 0 || edges[start + e] >= 0) continue;
                        int group = Root(parent, e), count = 0;
                        var sum = Vector3.Zero;
                        for (int o = e; o < 12; o++)
                        {
                            if (parent[o] < 0 || Root(parent, o) != group) continue;
                            edges[start + o] = points.Count;
                            var (a, b) = Edges[o];
                            sum += corner[a] + (corner[b] - corner[a]) * (e8[a] / (float)(e8[a] - e8[b]));
                            count++;
                        }
                        points.Add(sum / count * Cell);
                    }
                }

        for (int k = 0; k < n; k++)
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int here = v[(k * n + j) * n + i];
                    if (i < Cells) Across(1, 0, 0, P(i + 1, j, k, 3), P(i + 1, j + 1, k, 2), P(i + 1, j + 1, k + 1, 0), P(i + 1, j, k + 1, 1));
                    if (j < Cells) Across(0, 1, 0, P(i, j + 1, k, 7), P(i, j + 1, k + 1, 5), P(i + 1, j + 1, k + 1, 4), P(i + 1, j + 1, k, 6));
                    if (k < Cells) Across(0, 0, 1, P(i, j, k + 1, 11), P(i + 1, j, k + 1, 10), P(i + 1, j + 1, k + 1, 8), P(i, j + 1, k + 1, 9));

                    void Across(int di, int dj, int dk, int a, int b, int c, int d)
                    {
                        int there = v[((k + dk) * n + j + dj) * n + i + di];
                        if (here < 0 == there < 0) return;
                        if (here >= 0) (b, d) = (d, b);
                        // The shorter diagonal.
                        if (Vector3.DistanceSquared(points[a], points[c]) <= Vector3.DistanceSquared(points[b], points[d])) { corners.Add(a); corners.Add(b); corners.Add(c); corners.Add(d); }
                        else { corners.Add(b); corners.Add(c); corners.Add(d); corners.Add(a); }
                        floor.Add(here < 0 ? IsFloor(ox + i, oy + j, oz + k) : IsFloor(ox + i + di, oy + j + dj, oz + k + dk));
                    }
                }
        return (points, corners, floor);

        // Which cell: sample i lies between the cells i and i + 1.
        int P(int ci, int cj, int ck, int edge) { int at = of[(ck * Layers + cj) * Layers + ci]; return at == 0 ? -1 : edges[at + edge]; }
        static int Root(Span<int> parent, int i) { while (parent[i] != i) i = parent[i]; return i; }
    }

    /// <summary>The far borders of a block belong to its neighbours.</summary>
    private bool Touched((int X, int Y, int Z) b)
    {
        for (int c = 1; c < 8; c++) if (this[b.X + (c & 1), b.Y + (c >> 1 & 1), b.Z + (c >> 2)] is State.Mixed or State.Air) return true;
        return this[b.X, b.Y, b.Z] == State.Air;
    }

    public bool IsFloor(int i, int j, int k) { int b = Index(i >> 4, j >> 4, k >> 4); return b >= 0 && _blocks[b] is { } block && block.Floor[In(i, j, k)] != 0; }

    /// <summary>Direction into the air, and colour, at a place on the surface. Depends on the place only, so both sides of a border agree.</summary>
    public (Vector3 Normal, uint Color) Look(Vector3 p)
    {
        p /= Cell;
        int i = (int)MathF.Floor(p.X), j = (int)MathF.Floor(p.Y), k = (int)MathF.Floor(p.Z);
        float u = p.X - i, v = p.Y - j, w = p.Z - k;
        Vector3 normal = default, color = default;
        float weight = 0;
        for (int c = 0; c < 8; c++)
        {
            float share = ((c & 1) == 0 ? 1 - u : u) * ((c & 2) == 0 ? 1 - v : v) * ((c & 4) == 0 ? 1 - w : w);
            if (share <= 0) continue;
            int a = i + (c & 1), b = j + (c >> 1 & 1), d = k + (c >> 2);
            normal += share * new Vector3(Distance(a + 1, b, d) - Distance(a - 1, b, d), Distance(a, b + 1, d) - Distance(a, b - 1, d), Distance(a, b, d + 1) - Distance(a, b, d - 1));
            // Only rock has a colour.
            if (Distance(a, b, d) >= 0) continue;
            int at = Index(a >> 4, b >> 4, d >> 4);
            color += share * (at >= 0 && _blocks[at] is { } block ? new Vector3(block.Color[In(a, b, d) * 3], block.Color[In(a, b, d) * 3 + 1], block.Color[In(a, b, d) * 3 + 2]) : new Vector3(Fresh.R, Fresh.G, Fresh.B));
            weight += share;
        }
        color = weight > 0 ? color / weight : new Vector3(Fresh.R, Fresh.G, Fresh.B);
        return (normal.LengthSquared() < 1e-6f ? Vector3.UnitY : Vector3.Normalize(normal), (uint)(color.X + 0.5f) | (uint)(color.Y + 0.5f) << 8 | (uint)(color.Z + 0.5f) << 16 | 0xFF000000);
    }

    /// <summary>What a game draws for a block, with the same pictures as the finished cave. Empty if there is no surface in it.</summary>
    /// <param name="flat">For the low-poly style: every triangle has its own light.</param>
    public BlockMesh Mesh((int X, int Y, int Z) block, bool flat = false)
    {
        var (points, corners, floor) = Surface(block);
        var look = new (Vector3 Normal, uint Color)[points.Count];
        for (int i = 0; i < look.Length; i++) look[i] = Look(points[i]);
        List<Vector3> at = [], normals = [], tangents = [];
        List<Vector2> uvs = [];
        List<uint> colors = [];
        List<int> rock = [], earth = [];
        var known = new Dictionary<(int, int), int>();
        for (int q = 0; q < floor.Count; q++)
        {
            int a = corners[q * 4], b = corners[q * 4 + 1], c = corners[q * 4 + 2], d = corners[q * 4 + 3];
            var cross = Vector3.Cross(points[c] - points[a], points[d] - points[b]);
            var size = Vector3.Abs(cross) * new Vector3(1, floor[q] ? 9 : 0.8f, 1);
            int side = size.Y >= size.X && size.Y >= size.Z ? 1 : size.X >= size.Z ? 0 : 2;
            int kind = side * 4 + (cross[side] > 0 ? 2 : 0) + (floor[q] ? 1 : 0);
            Triangle(a, b, c); Triangle(a, c, d);

            void Triangle(int i, int j, int k)
            {
                var own = Vector3.Cross(points[j] - points[i], points[k] - points[i]);
                if (own.LengthSquared() < 1e-12f) return;
                own = Vector3.Normalize(own);
                var to = floor[q] ? earth : rock;
                to.Add(Put(i)); to.Add(Put(j)); to.Add(Put(k));

                int Put(int v)
                {
                    if (!flat && known.TryGetValue((v, kind), out int has)) return has;
                    var p = points[v];
                    var normal = flat ? own : look[v].Normal;
                    // The way in which the picture goes to the right.
                    var right = side == 0 ? new Vector3(0, 0, cross.X > 0 ? -1 : 1) : new Vector3(side == 1 || cross.Z > 0 ? 1 : -1, 0, 0);
                    right -= normal * Vector3.Dot(normal, right);
                    tangents.Add(right.LengthSquared() > 1e-6f ? Vector3.Normalize(right) : Vector3.Normalize(Vector3.Cross(normal, new(normal.Y, normal.Z, -normal.X))));
                    at.Add(p); normals.Add(normal); colors.Add(look[v].Color);
                    // Seen from its own side, one picture for 3.2 m of rock or 2.6 m of floor.
                    uvs.Add(side switch { 0 => new Vector2(cross.X > 0 ? -p.Z : p.Z, -p.Y), 1 => new Vector2(p.X, cross.Y > 0 ? p.Z : -p.Z), _ => new Vector2(cross.Z > 0 ? p.X : -p.X, -p.Y) } / (floor[q] ? 2.6f : 3.2f));
                    return known[(v, kind)] = at.Count - 1;
                }
            }
        }
        return new([.. at], [.. normals], [.. tangents], [.. uvs], [.. colors], [.. rock], [.. earth]);
    }

    // ---------------------------------------------------------------- the file

    public void Write(Stream to)
    {
        using var zip = new GZipStream(to, CompressionLevel.Optimal, true);
        using var w = new BinaryWriter(zip);
        w.Write(Magic); w.Write(Version); w.Write(Cells); w.Write(Coarse); w.Write(Cell);
        w.Write(Low.X); w.Write(Low.Y); w.Write(Low.Z); w.Write(Many.X); w.Write(Many.Y); w.Write(Many.Z);
        w.Write(Fresh.R); w.Write(Fresh.G); w.Write(Fresh.B); w.Write((byte)0);
        foreach (short l in _limit) w.Write(l);
        foreach (var s in _states) w.Write((byte)s);
        foreach (var b in _blocks)
        {
            if (b is null) continue;
            foreach (sbyte d in b.Distance) w.Write(d);
            w.Write(b.Floor); w.Write(b.Color);
        }
    }

    public static MinableRock Read(Stream from)
    {
        using var zip = new GZipStream(from, CompressionMode.Decompress, true);
        using var r = new BinaryReader(zip);
        if (r.ReadUInt32() != Magic || r.ReadUInt32() != Version || r.ReadInt32() != Cells || r.ReadInt32() != Coarse || r.ReadSingle() != Cell) throw new FormatException("This is no rock file of BadCaves, or one of another version.");
        var rock = new MinableRock((r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), (r.ReadInt32(), r.ReadInt32(), r.ReadInt32())) { Fresh = (r.ReadByte(), r.ReadByte(), r.ReadByte()) };
        r.ReadByte();
        for (int i = 0; i < rock._limit.Length; i++) rock._limit[i] = r.ReadInt16();
        for (int i = 0; i < rock._states.Length; i++) rock._states[i] = (State)r.ReadByte();
        for (int i = 0; i < rock._blocks.Length; i++)
        {
            if (rock._states[i] != State.Mixed) continue;
            var b = rock._blocks[i] = new();
            for (int n = 0; n < Samples; n++) b.Distance[n] = r.ReadSByte();
            r.ReadBytes(Samples).CopyTo(b.Floor, 0); r.ReadBytes(Samples * 3).CopyTo(b.Color, 0);
        }
        return rock;
    }
}
