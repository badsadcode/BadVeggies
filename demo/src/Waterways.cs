namespace BadVeggies.World;

/// <summary>
/// Finds where rain would run on finished ground, then gives the island its rivers, lakes and ponds: hollows with enough
/// rain fill up, and streams cut their beds from there down to the sea. No Godot types.
/// </summary>
public sealed class Waterways
{
    private const int N = Island.Size;
    private const float Spacing = Island.Spacing;
    /// <summary>Stands for "no fresh water near" in <see cref="Level"/>.</summary>
    public const float None = -1000;
    /// <summary>Square kilometres of rain that make a stream.</summary>
    private const float Spring = 0.16f;
    /// <summary>How far from the water a river shapes its valley, metres.</summary>
    private const float Valley = 44;

    /// <summary>Height of the water's surface, also a little way under the banks; <see cref="None"/> elsewhere.</summary>
    public float[] Level { get; } = new float[N * N];
    /// <summary>Metres a second along x and z.</summary>
    public float[] FlowX { get; } = new float[N * N];
    public float[] FlowZ { get; } = new float[N * N];
    /// <summary>Metres to the nearest river's edge, negative in it, 99 far away.</summary>
    public float[] Edge { get; } = new float[N * N];

    private readonly float[] _height, _filled = new float[N * N], _area = new float[N * N];
    private readonly int[] _target = new int[N * N], _order = new int[N * N], _lake = new int[N * N];
    private int _count;
    private readonly List<Lake> _lakes = [];
    private readonly List<River> _rivers = [];

    private sealed record Lake(float Level, List<int> Cells, float Deepest);
    private readonly record struct Bend(float X, float Z, float Level, float Half, float Deep, float Speed);
    private sealed record River(List<Bend> Bends);

    public IEnumerable<(float X, float Z, float Level, float Area, float Deepest)> Lakes =>
        _lakes.Select(l => ((float)l.Cells.Average(p => At(p % N)), (float)l.Cells.Average(p => At(p / N)), l.Level, l.Cells.Count * Spacing * Spacing, l.Deepest));
    public IEnumerable<IReadOnlyList<(float X, float Z, float Level, float Half)>> Rivers => _rivers.Select(r => r.Bends.Select(b => (b.X, b.Z, b.Level, b.Half)).ToList());

    /// <summary>Whether a sample lies in a lake or pond.</summary>
    public bool IsLake(int p) => _lake[p] > 0;

    private static float At(int i) => i * Spacing - Island.Width / 2;

    /// <param name="height">Changed: beds and valleys are cut into it.</param>
    /// <param name="climate">0 swamp to 1 parched. Parched ground gets little rain.</param>
    /// <param name="keep">Ground that has to stay as it is, by sample.</param>
    public Waterways(float[] height, float[] climate, Func<int, int, bool> keep)
    {
        _height = height;
        var kept = new bool[N * N];
        Parallel.For(0, N, j => { for (int i = 0; i < N; i++) kept[j * N + i] = keep(i, j); });
        Drain(climate, kept);
        Fill(kept);
        Trace();
        Carve(kept);
    }

    private static readonly int[] OffsetX = [1, -1, 0, 0, 1, 1, -1, -1], OffsetY = [0, 0, 1, -1, 1, -1, 1, -1];

    /// <summary>Floods the land from the sea, so every sample knows its way down, and sends the rain along it.</summary>
    private void Drain(float[] climate, bool[] kept)
    {
        var seen = new bool[N * N];
        var queue = new PriorityQueue<int, float>(N * 16);
        for (int p = 0; p < N * N; p++)
        {
            int i = p % N, j = p / N;
            bool edge = i == 0 || j == 0 || i == N - 1 || j == N - 1;
            _target[p] = p;
            _filled[p] = _height[p];
            if (kept[p]) { seen[p] = true; continue; } // streams have to go round it
            if (_height[p] >= 0 && !edge) continue;
            seen[p] = true;
            if (!edge && (_height[p - 1] >= 0 || _height[p + 1] >= 0 || _height[p - N] >= 0 || _height[p + N] >= 0)) queue.Enqueue(p, 0);
        }
        while (queue.TryDequeue(out int p, out _))
        {
            _order[_count++] = p;
            for (int k = 0; k < 8; k++)
            {
                int q = p + OffsetX[k] + OffsetY[k] * N;
                if (q < 0 || q >= N * N || seen[q]) continue;
                seen[q] = true;
                _target[q] = p;
                _filled[q] = Math.Max(_height[q], _filled[p] + 0.0002f);
                queue.Enqueue(q, _filled[q]);
            }
        }
        Parallel.For(0, _count, o =>
        {
            int p = _order[o];
            // Inside a hollow the way the flood came leads out of it; on slopes the steepest way is better.
            if (_height[p] < 0 || _filled[p] > _height[p]) return;
            float best = 0;
            for (int k = 0; k < 8; k++)
            {
                int q = p + OffsetX[k] + OffsetY[k] * N;
                if (kept[q]) continue;
                float drop = (_filled[p] - _filled[q]) / (k < 4 ? 1 : 1.41421f);
                if (drop > best) { best = drop; _target[p] = q; }
            }
        });
        for (int p = 0; p < N * N; p++) _area[p] = Spacing * Spacing * 1e-6f * Noise.Lerp(1.2f, 0.3f, Noise.Smooth(0.55f, 1, climate[p]));
        for (int o = _count - 1; o >= 0; o--) if (_target[_order[o]] is var q && q != _order[o]) _area[q] += _area[_order[o]];
    }

    /// <summary>Decides which hollows hold water. The others get drained when a stream cuts through their rim.</summary>
    private void Fill(bool[] kept)
    {
        var stack = new Stack<int>();
        var seen = new bool[N * N];
        for (int s = 0; s < N * N; s++)
        {
            if (seen[s] || kept[s] || _height[s] < 0 || _filled[s] - _height[s] < 0.05f) continue;
            var cells = new List<int>();
            float deepest = 0, level = float.MaxValue, rain = 0;
            bool dammed = false;
            seen[s] = true;
            stack.Push(s);
            while (stack.TryPop(out int p))
            {
                cells.Add(p);
                deepest = Math.Max(deepest, _filled[p] - _height[p]);
                level = Math.Min(level, _filled[p]);
                rain = Math.Max(rain, _area[p]);
                for (int k = 0; k < 8; k++)
                {
                    int q = p + OffsetX[k] + OffsetY[k] * N;
                    dammed |= kept[q]; // it only looks like a hollow because the village is in the way
                    if (seen[q] || kept[q] || _height[q] < 0 || _filled[q] - _height[q] < 0.05f) continue;
                    seen[q] = true;
                    stack.Push(q);
                }
            }
            float area = cells.Count * Spacing * Spacing;
            if (dammed || deepest < 1.1f || area < 420 || level < 1 || rain * 1e6f < area * 2.2f) continue;
            _lakes.Add(new Lake(level - 0.2f, cells, deepest));
            foreach (int p in cells) if (_height[p] < level - 0.2f) _lake[p] = _lakes.Count;
        }
    }

    /// <summary>Follows every stream from where it starts, the largest first, and decides how high its water stands.</summary>
    private void Trace()
    {
        // The largest inflow of each sample continues the river; all others are tributaries that end in it.
        var main = new int[N * N];
        Array.Fill(main, -1);
        bool Runs(int p) => _area[p] >= Spring && _height[p] >= 0;
        for (int o = 0; o < _count; o++)
        {
            int p = _order[o], q = _target[p];
            if (p != q && Runs(p) && (main[q] < 0 || _area[p] > _area[main[q]])) main[q] = p;
        }
        var ends = new List<int>();
        for (int o = 0; o < _count; o++) if (_order[o] is var p && Runs(p) && (!Runs(_target[p]) || main[_target[p]] != p)) ends.Add(p);
        var surface = new Dictionary<int, (float X, float Z, float Level)>(); // of samples that already have a river
        foreach (int end in ends.OrderByDescending(p => _area[p]))
        {
            var path = new List<int> { _target[end] };
            for (int p = end; p >= 0; p = main[p]) path.Add(p);
            path.Reverse(); // now from the spring down
            if (path.Count < 14) continue;
            Run(path, surface);
        }
    }

    private void Run(List<int> path, Dictionary<int, (float X, float Z, float Level)> surface)
    {
        int n = path.Count;
        float mouth = 0;
        var (xs, zs) = (path.Select(p => At(p % N)).ToArray(), path.Select(p => At(p / N)).ToArray());
        if (surface.TryGetValue(path[^1], out var parent)) (xs[^1], zs[^1], mouth) = parent;
        else if (_lake[path[^1]] is > 0 and var into) mouth = _lakes[into - 1].Level;
        // Steps of a grid become curves.
        for (int pass = 0; pass < 14; pass++) { xs = Relax(xs); zs = Relax(zs); }
        // On gentle ground water wanders, wider the more of it there is. Steep streams go straight down.
        var (bentX, bentZ) = ((float[])xs.Clone(), (float[])zs.Clone());
        for (int k = 1; k < n - 1; k++)
        {
            float dx = xs[k + 1] - xs[k - 1], dz = zs[k + 1] - zs[k - 1], length = Math.Max(MathF.Sqrt(dx * dx + dz * dz), 0.01f);
            float fall = (_filled[path[Math.Max(k - 12, 0)]] - _filled[path[Math.Min(k + 12, n - 1)]]) / (24 * Spacing * 1.2f), flow = MathF.Sqrt(_area[path[k]]);
            float sway = (12 + 16 * flow) * (1 - 0.8f * Noise.Smooth(0.03f, 0.25f, fall)) * Noise.Smooth(0, 16, Math.Min(k, n - 1 - k)) * (_lake[path[k]] > 0 ? 0.3f : 1);
            float side = sway * Math.Clamp(Noise.Fbm(xs[k] / (70 + 50 * flow), zs[k] / (70 + 50 * flow), 317, 2) * 2.4f, -1, 1);
            (bentX[k], bentZ[k]) = (xs[k] - dz / length * side, zs[k] + dx / length * side);
        }
        (xs, zs) = (Relax(Relax(bentX)), Relax(Relax(bentZ)));

        // No stream drops below the next lake on its way.
        var least = new float[n];
        for (int k = n - 1; k >= 0; k--) least[k] = _lake[path[k]] is > 0 and var l ? Math.Max(_lakes[l - 1].Level, mouth) : k < n - 1 ? least[k + 1] : mouth;
        var level = new float[n];
        float now = float.MaxValue;
        for (int k = 0; k < n; k++)
        {
            int lake = _lake[path[k]];
            float ground = Math.Min(Sample(_height, xs[k], zs[k]), _height[path[k]]), flow = MathF.Sqrt(_area[path[k]]);
            now = lake > 0 ? Math.Min(now, _lakes[lake - 1].Level) : Math.Min(now, ground - 0.35f - 0.25f * flow);
            level[k] = now = Math.Max(now, least[k]);
        }
        // A pool here, a rapid there, but no steps: the water never climbs, whatever the smoothing does.
        var even = (float[])level.Clone();
        for (int pass = 0; pass < 6; pass++) even = Relax(even);
        for (int k = 0; k < n; k++) if (_lake[path[k]] > 0) even[k] = level[k];
        for (int k = n - 2; k >= 0; k--) even[k] = Math.Max(even[k], even[k + 1]);

        var bends = new List<Bend>();
        for (int k = 0; k < n; k++)
        {
            float flow = MathF.Sqrt(_area[path[k]]), fall = (even[Math.Max(k - 3, 0)] - even[Math.Min(k + 3, n - 1)]) / (6 * Spacing * 1.2f);
            float young = Noise.Smooth(-6, 10, k), steep = Noise.Smooth(0.04f, 0.4f, fall);
            float half = Math.Max(2.3f + 4.3f * flow, 3.4f) * Noise.Lerp(1, 0.75f, steep) * Noise.Lerp(0.8f, 1, young);
            // Wide and slow, narrow and quick.
            half *= 1 + 0.22f * Noise.Fbm(xs[k] / 60, zs[k] / 60, 311, 2) * (1 - steep);
            half = Math.Max(half, 3.1f);
            bends.Add(new Bend(xs[k], zs[k], even[k], half, (0.65f + 0.6f * flow) * Noise.Lerp(1, 0.6f, steep), Math.Min(0.35f + 7 * MathF.Sqrt(Math.Max(fall, 0)), 5)));
            surface.TryAdd(path[k], (xs[k], zs[k], even[k]));
        }
        _rivers.Add(new River(bends));

        static float[] Relax(float[] v)
        {
            var r = (float[])v.Clone();
            for (int k = 1; k < v.Length - 1; k++) r[k] = v[k] * 0.5f + (v[k - 1] + v[k + 1]) * 0.25f;
            return r;
        }
    }

    private void Carve(bool[] kept)
    {
        Array.Fill(Level, None);
        Array.Fill(Edge, 99);
        var deep = new float[N * N];
        var cap = new float[N * N]; // the highest a valley side may be
        Array.Fill(cap, float.MaxValue);
        var rim = new float[N * N];
        Array.Fill(rim, None);

        foreach (var river in _rivers)
            for (int k = 0; k + 1 < river.Bends.Count; k++)
            {
                Bend a = river.Bends[k], b = river.Bends[k + 1];
                float dx = b.X - a.X, dz = b.Z - a.Z, length = Math.Max(MathF.Sqrt(dx * dx + dz * dz), 0.01f), reach = Valley + a.Half;
                int i0 = Index(Math.Min(a.X, b.X) - reach), i1 = Index(Math.Max(a.X, b.X) + reach), j0 = Index(Math.Min(a.Z, b.Z) - reach), j1 = Index(Math.Max(a.Z, b.Z) + reach);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = At(i), z = At(j), t = Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / (length * length), 0, 1);
                        float ox = x - a.X - dx * t, oz = z - a.Z - dz * t, away = MathF.Sqrt(ox * ox + oz * oz), half = Noise.Lerp(a.Half, b.Half, t), edge = away - half;
                        if (edge > Valley) continue;
                        int p = j * N + i;
                        float level = Noise.Lerp(a.Level, b.Level, t);
                        if (edge > 0) cap[p] = Math.Min(cap[p], level + 0.05f + edge * (0.17f + 0.04f * edge));
                        if (edge >= Edge[p]) continue;
                        Edge[p] = edge;
                        float speed = Noise.Lerp(a.Speed, b.Speed, t) * Math.Clamp(1.15f - away / half * 0.8f, 0.1f, 1);
                        (FlowX[p], FlowZ[p]) = (dx / length * speed, dz / length * speed);
                        deep[p] = Noise.Lerp(a.Deep, b.Deep, t) * (1 - away * away / (half * half));
                        if (edge < 8) Level[p] = level;
                    }
            }

        foreach (var lake in _lakes)
            foreach (int p in lake.Cells)
                for (int j = -3; j <= 3; j++)
                    for (int i = -3; i <= 3; i++)
                        if (p + j * N + i is >= 0 and < N * N and var q) rim[q] = Math.Max(rim[q], lake.Level);

        Parallel.For(0, N * N, p =>
        {
            if (kept[p]) { Level[p] = None; return; }
            float h = _height[p], edge = Edge[p], water = Level[p];
            if (_lake[p] > 0)
            {
                float level = _lakes[_lake[p] - 1].Level;
                h = level - (level - h) * 1.35f - Noise.Smooth(0, 1.2f, level - h) * 0.3f;
                if (edge < 0) h = Math.Min(h, level - deep[p]);
                (Level[p], FlowX[p], FlowZ[p]) = (level, FlowX[p] * 0.12f, FlowZ[p] * 0.12f);
            }
            else
            {
                if (edge < 0) h = water - deep[p];
                else if (edge < Valley)
                {
                    h = Math.Min(h, cap[p]);
                    // Where a stream runs along a slope, its lower bank keeps it in.
                    if (edge < 8 && _height[p] > 0.3f) h = Math.Max(h, water + 0.4f * Math.Min(edge / 5, 1));
                }
                if (rim[p] > None)
                {
                    if (edge > 1.5f) h = Math.Max(h, rim[p] + 0.25f);
                    if (edge > 6 || water == None) Level[p] = rim[p];
                }
            }
            _height[p] = h;
        });

        static int Index(float x) => Math.Clamp((int)MathF.Round((x + Island.Width / 2) / Spacing), 1, N - 2);
    }

    /// <summary>The surface at a point, or <see cref="None"/>.</summary>
    public float LevelAt(float x, float z)
    {
        float u = Math.Clamp((x + Island.Width / 2) / Spacing, 0, N - 1.001f), v = Math.Clamp((z + Island.Width / 2) / Spacing, 0, N - 1.001f);
        int p = (int)v * N + (int)u;
        float a = Level[p], b = Level[p + 1], c = Level[p + N], d = Level[p + N + 1], fu = u % 1, fv = v % 1;
        if (a > None && b > None && c > None && d > None) return Noise.Lerp(Noise.Lerp(a, b, fu), Noise.Lerp(c, d, fu), fv);
        // At the end of the map of it, whatever is nearest.
        return fv < 0.5f ? fu < 0.5f ? a : b : fu < 0.5f ? c : d;
    }

    private static float Sample(float[] map, float x, float z)
    {
        float u = Math.Clamp((x + Island.Width / 2) / Spacing, 0, N - 1.001f), v = Math.Clamp((z + Island.Width / 2) / Spacing, 0, N - 1.001f);
        int p = (int)v * N + (int)u;
        float fu = u % 1, fv = v % 1;
        return Noise.Lerp(Noise.Lerp(map[p], map[p + 1], fu), Noise.Lerp(map[p + N], map[p + N + 1], fu), fv);
    }
}
