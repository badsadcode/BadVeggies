using System.Runtime.InteropServices;

namespace BadVeggies.World;

/// <summary>
/// The shape of the world: heights plus what grows where. No Godot types and no global state, so it can be built on a
/// worker thread. Mountains come from simulated uplift and river erosion ("stream power"), refined from coarse to fine.
/// </summary>
public sealed class Island
{
    public const int Size = 2048;          // samples per side
    public const float Spacing = 4;        // metres between samples
    public const float Width = Size * Spacing;
    public const float SeaLevel = 0;
    private const float Peak = 980;
    private const int CacheVersion = 11;

    public float[] Height { get; private set; } = [];
    /// <summary>Water collected from uphill, 0 (ridge) to 1 (main valley floor).</summary>
    public float[] Flow { get; private set; } = [];
    /// <summary>How open the ground is to the sky, 0 (gully) to 1.</summary>
    public float[] Openness { get; private set; } = [];
    /// <summary>Chance of trees, 0 to 1.</summary>
    public float[] Forest { get; private set; } = [];
    /// <summary>0 swamp, 0.5 mild, 1 parched.</summary>
    public float[] Climate { get; private set; } = [];

    /// <summary>Distance to the waterline and how open the coast is.</summary>
    public Shore Shore { get; private set; } = null!;
    /// <summary>Rivers, lakes and ponds.</summary>
    public Waterways Waterways { get; private set; } = null!;

    /// <param name="keep">Ground that no river may touch, by sample.</param>
    public static Island LoadOrCreate(string cache, uint seed, Func<int, int, bool> keep, Action<string, float> progress)
    {
        var island = new Island();
        if (!File.Exists(cache) || !island.TryLoad(cache, seed))
        {
            island.Build(seed, progress);
            island.Save(cache, seed);
        }
        progress("Filling the rivers", 1);
        island.Waterways = new Waterways(island.Height, island.Climate, keep);
        island.Moisten();
        island.Shore = new Shore(island);
        return island;
    }

    // ---- Queries. World x and z are centred on the island; sample i sits at i * Spacing - Width / 2.

    /// <summary>The island as it was before anybody dug. What grows where depends on this one, or a hole would make trees come and go around it.</summary>
    public Island Wild { get; private set; } = null!;
    /// <summary>What people did to the ground since. Null in <see cref="Wild"/>.</summary>
    public Earthworks? Works { get; private set; }

    /// <summary>From now on the ground may be worked. The village has to be settled before.</summary>
    public void Open()
    {
        Wild = (Island)MemberwiseClone();
        Works = new Earthworks(Wild);
    }

    public float HeightAt(float x, float z) => Sample(Height, x, z) + (Works?.At(x, z) ?? 0);

    public float Sample(float[] map, float x, float z)
    {
        float u = Math.Clamp((x + Width / 2) / Spacing, 0, Size - 1.001f), v = Math.Clamp((z + Width / 2) / Spacing, 0, Size - 1.001f);
        int i = (int)u, j = (int)v;
        float fu = u - i, fv = v - j;
        int p = j * Size + i;
        return Noise.Lerp(Noise.Lerp(map[p], map[p + 1], fu), Noise.Lerp(map[p + Size], map[p + Size + 1], fu), fv);
    }

    /// <summary>Height of still water here: a river's or lake's in it and on its banks, the sea's everywhere else.</summary>
    public float WaterAt(float x, float z)
    {
        float level = Waterways.LevelAt(x, z);
        return level > 0.04f && level > HeightAt(x, z) - 0.6f ? level : SeaLevel;
    }

    /// <summary>How deep the water is; negative is how far above it the ground rises.</summary>
    public float DepthAt(float x, float z) => WaterAt(x, z) - HeightAt(x, z);

    /// <summary>Whether a rock stands in the way of a boat.</summary>
    public Func<float, float, bool> Blocked { get; set; } = (_, _) => false;

    /// <summary>The current of a river, metres a second along x and z.</summary>
    public (float X, float Z) CurrentAt(float x, float z) => WaterAt(x, z) > 0 ? (Sample(Waterways.FlowX, x, z), Sample(Waterways.FlowZ, x, z)) : (0, 0);

    /// <summary>Trees keep out of the rivers, and their banks turn to gravel.</summary>
    private void Moisten()
    {
        Parallel.For(0, Height.Length, p =>
        {
            float edge = Waterways.Edge[p];
            Forest[p] *= Noise.Smooth(1.5f, 6, edge);
            // The first trickle of a stream leaves the ground round it as it was.
            if (Waterways.Narrow.TryGetValue(p, out var little)) Flow[p] *= Noise.Smooth(1.2f, 5, little.Shown);
            Flow[p] = Math.Max(Flow[p], Waterways.Gravel[p]);
            if (Waterways.Level[p] < Height[p] - (edge < 11 ? 0 : 0.4f)) return;
            Forest[p] = 0;
            Flow[p] = Math.Max(Flow[p], 0.75f);
        });
    }

    /// <summary>In the long inlet from the south, up to where it opens into the sea.</summary>
    public static bool IsInlet(float x, float z) => x * x + z * z < 2150 * 2150;

    /// <summary>Among the ponds of the swamp.</summary>
    public static bool IsSwamp(float x, float z) => (x - 2970) * (x - 2970) + (z + 430) * (z + 430) < 220 * 220;

    /// <summary>Whether water here is fresh: in a river or lake, in the inlet, or in a pond with land on all sides.</summary>
    public bool IsFresh(float x, float z)
    {
        if (IsInlet(x, z) || WaterAt(x, z) > 0) return true;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8;
            bool land = false;
            for (int r = 1; r <= 6 && !land; r++) land = HeightAt(x + MathF.Cos(a) * r * 16, z + MathF.Sin(a) * r * 16) > 0;
            if (!land) return false;
        }
        return true;
    }

    /// <summary>Height change per metre along x and z.</summary>
    public (float X, float Z) SlopeAt(float x, float z) =>
        ((HeightAt(x + Spacing, z) - HeightAt(x - Spacing, z)) / (2 * Spacing), (HeightAt(x, z + Spacing) - HeightAt(x, z - Spacing)) / (2 * Spacing));

    /// <summary>Takes in ground that was graded elsewhere: a square with one height per sample, whose borders still match the island.</summary>
    /// <param name="cleared">Where the forest has gone, 0 to 1.</param>
    public void Settle(float[] heights, float x, float z, Func<float, float, float> cleared)
    {
        int side = (int)MathF.Round(MathF.Sqrt(heights.Length)), half = (side - 1) / 2;
        int left = (int)MathF.Round((x + Width / 2) / Spacing) - half, top = (int)MathF.Round((z + Width / 2) / Spacing) - half;
        for (int i = 0; i < side; i++)
            foreach (int k in new[] { i, (side - 1) * side + i, i * side, i * side + side - 1 })
                if (Math.Abs(heights[k] - Height[(top + k / side) * Size + left + k % side]) > 0.1f)
                    throw new InvalidDataException("The village was graded for a different island. Cut a new village/land.r32 and run make-village.ps1.");
        for (int k = 0; k < heights.Length; k++)
        {
            int i = left + k % side, j = top + k / side, p = j * Size + i;
            Height[p] = heights[k];
            Forest[p] *= 1 - cleared(i * Spacing - Width / 2, j * Spacing - Width / 2);
        }
    }

    // ---- Building

    private void Build(uint seed, Action<string, float> progress)
    {
        int n = Size / 8;
        var height = new float[n * n];
        float[] area = [];
        int[] steps = [90, 30, 12, 5];
        for (int level = 0; level < steps.Length; level++)
        {
            float spacing = Width / n;
            var land = new float[n * n];
            var uplift = new float[n * n];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++) (land[j * n + i], uplift[j * n + i]) = Plan(i * spacing - Width / 2, j * spacing - Width / 2, seed);
            });
            for (int s = 0; s < steps[level]; s++)
            {
                progress("Eroding mountains", (level + (float)s / steps[level]) / steps.Length * 0.9f);
                area = Erode(height, land, uplift, n, spacing);
            }
            if (level < steps.Length - 1) { height = Upsample(height, n); n *= 2; }
        }

        progress("Shaping the coast", 0.92f);
        float scale = Math.Min(Peak / height.Max(), 1.75f);
        var low = Blur(height, n, 7);
        Height = new float[n * n];
        Flow = new float[n * n];
        var soft = Blur(height, n, 2);
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                int p = j * n + i;
                float x = i * Spacing - Width / 2, z = j * Spacing - Width / 2;
                var (land, uplift) = Plan(x, z, seed);
                // Rivers leave sediment in the lowlands, so the ground there is smooth.
                float gentle = 1 - Noise.Smooth(0.12f, 0.5f, uplift);
                float h = Noise.Lerp(soft[p], low[p], gentle) * scale;
                float rolling = Noise.Fbm(x / 260, z / 260, seed + 40, 4) * 13 + Noise.Fbm(x / 45, z / 45, seed + 41, 3) * 1.6f;
                h += rolling * Noise.Smooth(0.02f, 0.2f, land) * (0.35f + 0.65f * gentle);
                h += (Noise.Ridged(x / 90, z / 90, seed + 42, 4) - 0.4f) * 26 * Noise.Smooth(260, 620, h);
                float shore = Noise.Smooth(-0.004f, 0.09f, land);
                float beach = Noise.Lerp(land * 42, Math.Max(h, 0) + 1.2f, shore);
                Height[p] = land > 0 ? beach : Math.Max(land * 110, -60);
                Flow[p] = land > 0 ? Math.Clamp((MathF.Log10(area[p]) - 3.2f) / 3.6f, 0, 1) : 0;
            }
        });

        progress("Deciding where trees grow", 0.96f);
        var near = Blur(Height, n, 6);
        var far = Blur(Height, n, 24);
        Openness = new float[n * n];
        Forest = new float[n * n];
        Climate = new float[n * n];
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                int p = j * n + i;
                float h = Height[p];
                Openness[p] = Math.Clamp(1 - Math.Max(near[p] - h, 0) * 0.035f - Math.Max(far[p] - h, 0) * 0.006f, 0.25f, 1);
                float x = i * Spacing - Width / 2, z = j * Spacing - Width / 2;
                float dx = Height[j * n + Math.Min(i + 1, n - 1)] - Height[j * n + Math.Max(i - 1, 0)];
                float dz = Height[Math.Min(j + 1, n - 1) * n + i] - Height[Math.Max(j - 1, 0) * n + i];
                float slope = MathF.Sqrt(dx * dx + dz * dz) / (2 * Spacing);
                float woods = Noise.Fbm(x / 620, z / 620, seed + 50, 3) + Noise.Fbm(x / 90, z / 90, seed + 51, 3) * 0.35f;
                float treeLine = 520 + Noise.Fbm(x / 200, z / 200, seed + 52, 3) * 110;
                float f = Noise.Smooth(-0.13f, 0.08f, woods + Noise.Smooth(50, 200, h) * 0.3f);
                f *= Noise.Smooth(3.5f, 9, h) * (1 - Noise.Smooth(treeLine - 90, treeLine, h)) * (1 - Noise.Smooth(0.85f, 1.2f, slope));
                if (h > -5)
                {
                    var (trees, climate, wetland) = Biomes.Around(x, z, seed);
                    // Swamp trees stand right in the shallows.
                    float swamp = Noise.Smooth(-0.9f, 0, h) * (1 - Noise.Smooth(8, 16, h)) * Noise.Smooth(-0.3f, 0.1f, woods);
                    f = Noise.Lerp(f * trees, Math.Max(f, swamp), wetland);
                    Climate[p] = climate;
                }
                else Climate[p] = 0.5f;
                Forest[p] = f;
            }
        });
        progress("Island ready", 1);
    }

    /// <summary>The designer's sketch: positive land inside the coast, and how fast the ground is pushed up.</summary>
    private static (float Land, float Uplift) Plan(float x, float z, uint seed)
    {
        float wx = x + Noise.Fbm(x / 1500, z / 1500, seed, 5) * 900, wz = z + Noise.Fbm(x / 1500, z / 1500, seed + 9, 5) * 900;
        float radius = MathF.Sqrt(wx * wx + wz * wz * 1.15f) / (Width / 2);
        float land = 0.74f - radius;
        // A long inlet from the south leads into the mountains.
        float bend = MathF.Sin(wz / 900) * 260 - 250;
        float along = Noise.Smooth(-700, 900, wz);
        float inlet = (MathF.Abs(wx - bend) - Noise.Lerp(-170, 330, along)) / 1500;
        land = Math.Min(land, inlet + 0.02f);
        land = Math.Clamp(land, -0.6f, 0.6f);

        float north = Noise.Smooth(1500, -1300, wz + wx * 0.25f);
        float ridge = Noise.Ridged(wx / 2300, wz / 2300, seed + 20, 3);
        float mountains = north * Noise.Smooth(0.03f, 0.32f, land) * (0.35f + 0.9f * ridge);
        float hills = Noise.Smooth(0.45f, 0.8f, Noise.Ridged(wx / 1300, wz / 1300, seed + 30, 2)) * 0.2f;
        return (land, 0.045f + mountains + hills * Noise.Smooth(0.02f, 0.2f, land));
    }

    /// <summary>
    /// One implicit step of uplift against river erosion. A flood from the sea visits every cell from low to high,
    /// so each cell knows where its water goes and basins drain. Returns the upstream area of each cell.
    /// </summary>
    private static float[] Erode(float[] height, float[] land, float[] uplift, int n, float spacing)
    {
        const float Rate = 0.085f, Step = 28, AreaPower = 0.3f;
        var order = new int[n * n];
        var target = new int[n * n];
        var filled = new float[n * n];
        var seen = new bool[n * n];
        var queue = new PriorityQueue<int, float>(n * 8);
        int count = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int p = j * n + i;
                bool edge = i == 0 || j == 0 || i == n - 1 || j == n - 1;
                if (land[p] > 0 && !edge) continue;
                height[p] = 0; seen[p] = true; target[p] = p;
                // Only sea next to land has to start the flood.
                if (!edge && (land[p - 1] > 0 || land[p + 1] > 0 || land[p - n] > 0 || land[p + n] > 0)) queue.Enqueue(p, 0);
            }
        while (queue.TryDequeue(out int p, out _))
        {
            order[count++] = p;
            int i = p % n, j = p / n;
            for (int k = 0; k < 8; k++)
            {
                int q = p + OffsetX[k] + OffsetY[k] * n;
                if (i + OffsetX[k] is var qi && (qi < 0 || qi >= n) || j + OffsetY[k] is var qj && (qj < 0 || qj >= n) || seen[q]) continue;
                seen[q] = true;
                target[q] = p;
                filled[q] = Math.Max(height[q], filled[p] + 0.0005f);
                queue.Enqueue(q, filled[q]);
            }
        }
        // Prefer the steepest way down over the way the flood came in.
        Parallel.For(0, count, o =>
        {
            int p = order[o];
            if (land[p] <= 0) return;
            float best = 0;
            for (int k = 0; k < 8; k++)
            {
                int q = p + OffsetX[k] + OffsetY[k] * n;
                float drop = (filled[p] - filled[q]) / (k < 4 ? 1 : 1.41421f);
                if (drop > best) { best = drop; target[p] = q; }
            }
        });
        var area = new float[n * n];
        Array.Fill(area, spacing * spacing);
        for (int o = count - 1; o >= 0; o--) if (target[order[o]] != order[o]) area[target[order[o]]] += area[order[o]];
        for (int o = 0; o < count; o++)
        {
            int p = order[o], q = target[p];
            if (p == q || land[p] <= 0) continue;
            float distance = p - q is 1 or -1 || p - q == n || q - p == n ? spacing : spacing * 1.41421f;
            float k = Rate * MathF.Pow(area[p], AreaPower) * Step / distance;
            float h = (height[p] + Step * uplift[p] + k * height[q]) / (1 + k);
            // Loose ground slides off anything steeper. Only the high peaks are solid rock.
            height[p] = Math.Min(h, height[q] + distance * (0.36f + 0.5f * Noise.Smooth(60, 330, h)));
        }
        return area;
    }

    private static readonly int[] OffsetX = [1, -1, 0, 0, 1, 1, -1, -1], OffsetY = [0, 0, 1, -1, 1, -1, 1, -1];

    private static float[] Upsample(float[] source, int n)
    {
        int m = n * 2;
        var result = new float[m * m];
        Parallel.For(0, m, j =>
        {
            for (int i = 0; i < m; i++)
            {
                int a = i / 2, b = j / 2, a1 = Math.Min(a + (i & 1), n - 1), b1 = Math.Min(b + (j & 1), n - 1);
                result[j * m + i] = (source[b * n + a] + source[b * n + a1] + source[b1 * n + a] + source[b1 * n + a1]) / 4;
            }
        });
        return result;
    }

    /// <summary>Three box blurs in a row, close to a Gaussian.</summary>
    private static float[] Blur(float[] source, int n, int radius)
    {
        var a = (float[])source.Clone();
        var b = new float[n * n];
        for (int pass = 0; pass < 3; pass++)
        {
            Line(a, b, 1, n);
            Line(b, a, n, 1);
        }
        return a;

        void Line(float[] from, float[] to, int step, int stride) => Parallel.For(0, n, row =>
        {
            int start = row * stride;
            double sum = 0;
            for (int i = -radius; i <= radius; i++) sum += from[start + Math.Clamp(i, 0, n - 1) * step];
            for (int i = 0; i < n; i++)
            {
                to[start + i * step] = (float)(sum / (2 * radius + 1));
                sum += from[start + Math.Min(i + radius + 1, n - 1) * step] - from[start + Math.Max(i - radius, 0) * step];
            }
        });
    }

    // ---- Cache: building takes a while, loading does not.

    private float[][] Maps => [Height, Flow, Openness, Forest, Climate];

    private void Save(string path, uint seed)
    {
        using var file = new BinaryWriter(File.Create(path));
        file.Write(CacheVersion); file.Write(seed);
        foreach (var map in Maps) file.Write(MemoryMarshal.AsBytes(map.AsSpan()));
    }

    private bool TryLoad(string path, uint seed)
    {
        using var file = File.OpenRead(path);
        Span<byte> header = stackalloc byte[8];
        if (file.Length != 8 + 4L * Size * Size * Maps.Length) return false;
        file.ReadExactly(header);
        if (BitConverter.ToInt32(header) != CacheVersion || BitConverter.ToUInt32(header[4..]) != seed) return false;
        Height = new float[Size * Size]; Flow = new float[Size * Size]; Openness = new float[Size * Size]; Forest = new float[Size * Size]; Climate = new float[Size * Size];
        foreach (var map in Maps) file.ReadExactly(MemoryMarshal.AsBytes(map.AsSpan()));
        return true;
    }
}
