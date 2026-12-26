using System.Runtime.InteropServices;
using BadVeggies.World;

namespace BadVeggies.World
{
    /// <summary>The size of the island's maps. The real class needs Godot; Waterways needs only this of it.</summary>
    internal static class Island
    {
        public const int Size = 2048;
        public const float Spacing = 4, Width = Size * Spacing;
    }
}

namespace SaltAndTimber.Lab
{

/// <summary>Finds the way for every route in world.json over the real island: tracks that go round mountains and lakes, ships that stay in deep water.</summary>
public static class Routes
{
    private const int Cell = 8, N = (int)Island.Width / Cell; // metres, cells per side
    private const float Draught = 2.5f; // metres of water a ship wants under it

    /// <param name="cache">The island as the game keeps it: a version and a seed, then height, flow, openness, forest and climate.</param>
    public static List<Realm.Route> Find(string cache, Scenario world)
    {
        if (!File.Exists(cache)) throw new FileNotFoundException("Start the game once first: it builds the island", cache);
        using var file = File.OpenRead(cache);
        float[] Map(int number)
        {
            var map = new float[Island.Size * Island.Size];
            file.Position = 8 + 4L * Island.Size * Island.Size * number;
            file.ReadExactly(MemoryMarshal.AsBytes(map.AsSpan()));
            return map;
        }
        var ground = Map(0);
        var water = new Waterways(ground, Map(4), (_, _) => false);
        var height = new float[N * N];
        var fresh = new float[N * N];
        for (int p = 0; p < N * N; p++)
        {
            var (x, z) = At(p);
            height[p] = ground[(int)((z + Island.Width / 2) / Island.Spacing) * Island.Size + (int)((x + Island.Width / 2) / Island.Spacing)];
            fresh[p] = water.LevelAt(x, z) is > 0.04f and var level ? level - height[p] : 0;
        }
        float Land(int p) => height[p] < 0.6f ? float.PositiveInfinity : fresh[p] > 0.5f ? 10 : 1;
        float Sea(int p) => height[p] > -Draught ? float.PositiveInfinity : 1 + 4 / -height[p];

        var places = world.Nodes.ToDictionary(n => n.Id);
        var routes = new List<Realm.Route>();
        foreach (var e in world.Edges)
        {
            bool sea = e.Road == "sea";
            var cost = sea ? (Func<int, float>)Sea : Land;
            double[] Start(NodeDef n) => !sea ? [n.X, n.Z] : n.Harbour ?? (n.Sea == true ? [n.X, n.Z] : throw new ArgumentException($"{n.Name} has no harbour"));
            double[] from = Start(places[e.A]), to = Start(places[e.B]);
            foreach (var (name, at) in new[] { (places[e.A].Name, from), (places[e.B].Name, to) })
                if (float.IsInfinity(cost(Of(at))))
                {
                    var (x, z) = At(Enumerable.Range(0, N * N).Where(p => !float.IsInfinity(cost(p))).MinBy(p => Distance(At(p), ((float)at[0], (float)at[1]))));
                    throw new ArgumentException($"{name}: ({at[0]}, {at[1]}) is {(sea ? "not deep enough" : "in the water")}. The nearest place that would do is ({x}, {z})");
                }
            var way = Search(Of(from), Of(to), cost, sea ? null : height) ?? throw new ArgumentException($"There is no way from {places[e.A].Name} to {places[e.B].Name}");
            var line = Simplify([.. way.Select(At)], sea ? 10 : 5);
            line[0] = ((float)from[0], (float)from[1]); line[^1] = ((float)to[0], (float)to[1]);
            double length = 0;
            for (int i = 1; i < line.Count; i++) length += Distance(line[i - 1], line[i]);
            routes.Add(new() { A = e.A, B = e.B, Km = Math.Round(length / 1000, 3), Way = [.. line.SelectMany(p => new double[] { Math.Round(p.X), Math.Round(p.Z) })] });
        }
        return routes;
    }

    /// <summary>What is wrong with the routes as they are: ships over sand, tracks through the sea.</summary>
    public static IEnumerable<string> Problems(string cache, Scenario world)
    {
        var ground = new float[Island.Size * Island.Size];
        using (var file = File.OpenRead(cache)) { file.Position = 8; file.ReadExactly(MemoryMarshal.AsBytes(ground.AsSpan())); }
        foreach (var e in world.Edges)
        {
            float worst = 0;
            var way = e.Way ?? [];
            for (int i = 0; i + 3 < way.Length; i += 2)
                for (double t = 0; t <= 1; t += 0.02)
                {
                    double x = way[i] + t * (way[i + 2] - way[i]), z = way[i + 1] + t * (way[i + 3] - way[i + 1]);
                    float h = ground[(int)((z + Island.Width / 2) / Island.Spacing) * Island.Size + (int)((x + Island.Width / 2) / Island.Spacing)];
                    worst = Math.Max(worst, e.Road == "sea" ? h + 1.5f : -h);
                }
            if (way.Length < 4) yield return $"{e.A}-{e.B} has no way";
            if (worst > 0) yield return $"{e.A}-{e.B} is {worst:0.0} m too {(e.Road == "sea" ? "shallow" : "deep")} somewhere";
        }
    }

    private static (float X, float Z) At(int p) => ((p % N + 0.5f) * Cell - Island.Width / 2, (p / N + 0.5f) * Cell - Island.Width / 2);
    private static int Of(double[] at) => (int)((at[1] + Island.Width / 2) / Cell) * N + (int)((at[0] + Island.Width / 2) / Cell);
    private static double Distance((float X, float Z) a, (float X, float Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>A*. Steep steps cost more: a cart track climbs a hill sideways.</summary>
    private static List<int>? Search(int from, int to, Func<int, float> cost, float[]? height)
    {
        var best = new float[N * N];
        Array.Fill(best, float.PositiveInfinity);
        var before = new int[N * N];
        var queue = new PriorityQueue<int, (float, int)>();
        best[from] = 0; before[from] = -1;
        queue.Enqueue(from, (0, from));
        var goal = At(to);
        var done = new bool[N * N];
        while (queue.TryDequeue(out int p, out _))
        {
            if (p == to)
            {
                var way = new List<int>();
                for (int q = p; q >= 0; q = before[q]) way.Add(q);
                way.Reverse();
                return way;
            }
            if (done[p]) continue;
            done[p] = true;
            int x = p % N, y = p / N;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dy == 0) || x + dx < 0 || x + dx >= N || y + dy < 0 || y + dy >= N) continue;
                    int q = p + dy * N + dx;
                    float step = dx != 0 && dy != 0 ? Cell * 1.41421f : Cell, here = cost(q);
                    if (done[q] || float.IsInfinity(here)) continue;
                    if (height != null) { float slope = (height[q] - height[p]) / step; here += slope * slope * 60; }
                    float total = best[p] + step * here;
                    if (total >= best[q]) continue;
                    best[q] = total; before[q] = p;
                    queue.Enqueue(q, (total + (float)Distance(At(q), goal), q));
                }
        }
        return null;
    }

    /// <summary>Leaves out points that lie within so many metres of the line (Douglas-Peucker).</summary>
    private static List<(float X, float Z)> Simplify(List<(float X, float Z)> line, double within)
    {
        if (line.Count < 3) return line.Count == 1 ? [line[0], line[0]] : line;
        var (a, b) = (line[0], line[^1]);
        double length = Math.Max(1e-6, Distance(a, b)), worst = 0;
        int at = 0;
        for (int i = 1; i < line.Count - 1; i++)
        {
            var p = line[i];
            double t = Math.Clamp(((p.X - a.X) * (b.X - a.X) + (p.Z - a.Z) * (b.Z - a.Z)) / (length * length), 0, 1);
            double off = Distance(p, ((float)(a.X + t * (b.X - a.X)), (float)(a.Z + t * (b.Z - a.Z))));
            if (off > worst) (worst, at) = (off, i);
        }
        if (worst <= within) return [a, b];
        return [.. Simplify(line[..(at + 1)], within), .. Simplify(line[at..], within)[1..]];
    }
}
}
