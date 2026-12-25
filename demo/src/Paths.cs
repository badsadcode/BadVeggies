using System.Collections.Concurrent;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// How the villagers get about. Out of doors that is a map of half metre squares, where streets are quicker than grass and
/// walls, fences, trees and water are closed. Every house has its own finer one, felt out from the doorstep. All of it is
/// worked out in the background when somebody first asks.
/// </summary>
public sealed class Paths
{
    /// <summary>Indoors, metres from step to step.</summary>
    public const float Step = 0.15f;
    // The village and the bay it fishes in.
    private const float Cell = 0.5f, Left = 500, Top = 600;
    private const int Wide = 600, Deep = 760;

    private readonly Island _island;
    private readonly Settlement _village;
    private readonly Homes _homes;
    private readonly Footing _ground;
    private readonly (Interior Inside, Transform3D At)[] _houses;
    private readonly Lazy<float[]> _map;
    private readonly ConcurrentDictionary<int, Lazy<Dictionary<Vector3, Vector3?>>> _rooms = [];

    public Paths(Island island, Settlement village, Homes homes, Footing ground)
    {
        (_island, _village, _homes, _ground) = (island, village, homes, ground);
        _houses = [.. homes.All.Select(h => (h.Inside, h.At))];
        _map = new(Map);
    }

    /// <summary>The way from one spot to another, or null. Takes a while: not for the main thread.</summary>
    public List<Vector3>? Find(Spot from, Spot to)
    {
        var up = Doorstep(from);
        var down = Doorstep(to);
        if (up == null || down == null) return null;
        if (from.House == to.House && from.House >= 0)
        {
            // Both lead to the doorstep. They meet somewhere before.
            var there = down.Select((p, i) => (p, i)).ToDictionary(p => p.p, p => p.i);
            int turn = up.FindIndex(there.ContainsKey);
            down = down[..(there[up[turn]] + 1)];
            down.Reverse();
            return Straighten([.. up[..turn], .. down], IndoorsClear);
        }
        var between = Outdoors(up[^1], down[^1]);
        if (between == null) return null;
        down.Reverse();
        return [.. from.House >= 0 ? Straighten(up, IndoorsClear) : [], .. between, .. to.House >= 0 ? Straighten(down, IndoorsClear) : []];
    }

    /// <summary>From a spot to the open: the way out of a house, or just the spot itself.</summary>
    private List<Vector3>? Doorstep(Spot spot)
    {
        if (spot.House < 0) return [spot.Feet];
        var tree = _rooms.GetOrAdd(spot.House, h => new(() =>
        {
            var (inside, at) = _houses[h];
            return Flood(Threshold(inside, at), at, _homes, _island, _village, 1);
        })).Value;
        Vector3? near = null;
        float best = 1.6f;
        foreach (var p in tree.Keys)
        {
            float d = new Vector2(p.X - spot.Feet.X, p.Z - spot.Feet.Z).Length() + Math.Max(Math.Abs(p.Y - spot.Feet.Y) - 0.6f, 0) * 9;
            if (d < best) (best, near) = (d, p);
        }
        if (near == null) return null;
        List<Vector3> way = [near.Value];
        while (tree[way[^1]] is { } before) way.Add(before);
        return way;
    }

    /// <summary>A point in the open, straight in front of the door.</summary>
    public static Vector3 Threshold(Interior inside, Transform3D at)
    {
        var door = inside.Doors.Select(d => d.At * d.Leaf.GetCenter()).Aggregate((a, b) => a + b) / inside.Doors.Count;
        return at * new Vector3(door.X, 0, door.Z + 4.5f);
    }

    /// <summary>Everywhere someone gets to from a spot in small steps, and from where they came.</summary>
    /// <param name="open">How far to take the doors for open, instead of how far they are.</param>
    public static Dictionary<Vector3, Vector3?> Flood(Vector3 start, Transform3D house, Homes homes, Island island, Settlement village, float? open = null)
    {
        start.Y = Math.Max(island.HeightAt(start.X, start.Z), homes.Floor(start));
        var from = new Dictionary<Vector3, Vector3?> { [start] = null };
        var taken = new HashSet<Vector2I> { default };
        var queue = new Queue<(Vector3 Feet, Vector2I Cell)>([(start, default)]);
        while (queue.TryDequeue(out var here))
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                var cell = here.Cell + new Vector2I(x, z);
                if (taken.Contains(cell)) continue;
                var goal = new Vector3(start.X + cell.X * Step, here.Feet.Y, start.Z + cell.Y * Step);
                if (new Vector2(goal.X - house.Origin.X, goal.Z - house.Origin.Z).Length() > 11) continue;
                var feet = homes.PushOut(village.KeepOut(goal), open);
                if (new Vector2(feet.X - goal.X, feet.Z - goal.Z).Length() > 0.03f) continue;
                feet.Y = Math.Max(island.HeightAt(feet.X, feet.Z), homes.Floor(feet));
                if (feet.Y - here.Feet.Y is > Solids.Knee or < -0.8f) continue;
                taken.Add(cell);
                from[feet] = here.Feet;
                queue.Enqueue((feet, cell));
            }
        return from;
    }

    // ---------------------------------------------------------------- out of doors

    /// <summary>How slow every square is, or infinity.</summary>
    private float[] Map()
    {
        for (float z = Top; z <= Top + Deep * Cell + 32; z += 32)
            for (float x = Left; x <= Left + Wide * Cell + 32; x += 32) _ground.Learn(x, z);
        var gates = _village.Objects.GetValueOrDefault("GatePicket") ?? [];
        var beds = _village.Objects.GetValueOrDefault("Crops") ?? [];
        var map = new float[Wide * Deep];
        Parallel.For(0, Deep, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
        {
            for (int i = 0; i < Wide; i++)
            {
                var (x, z) = (Left + (i + 0.5f) * Cell, Top + (j + 0.5f) * Cell);
                map[j * Wide + i] = Slowness(x, z);
            }
        });
        foreach (var gate in gates)
            for (int k = 0; k < 51; k++) // they stand open, but the fence next to them takes up the squares
                if (Index(gate * new Vector3((k % 3 - 1) * 0.3f, 0, (k / 3 - 8) * 0.2f)) is { } i) map[i] = 1;
        foreach (var bed in beds)
            for (int k = 0; k < 25; k++)
                if (Index(bed.Origin + new Vector3(k % 5 - 2, 0, k / 5 - 2) * Cell) is { } i) map[i] = Math.Max(map[i], 5);
        return map;

        float Slowness(float x, float z)
        {
            if (_island.WaterAt(x, z) - _island.HeightAt(x, z) > 0.1f) return float.PositiveInfinity;
            var (sx, sz) = _island.SlopeAt(x, z);
            float steep = MathF.Sqrt(sx * sx + sz * sz);
            if (steep > 0.85f || _village.ToWall(x, z) < 0.4f || _ground.Bump(x, z, 0.3f) != null) return float.PositiveInfinity;
            return 1 + 1.3f * (1 - _village.Worn(x, z)) + steep * 1.5f;
        }
    }

    private static int? Index(Vector3 p)
    {
        int i = Mathf.FloorToInt((p.X - Left) / Cell), j = Mathf.FloorToInt((p.Z - Top) / Cell);
        return i < 0 || j < 0 || i >= Wide || j >= Deep ? null : j * Wide + i;
    }

    private Vector3 Middle(int i) => new Vector3(Left + (i % Wide + 0.5f) * Cell, 0, Top + (i / Wide + 0.5f) * Cell) is var p ? p with { Y = _island.HeightAt(p.X, p.Z) } : default;

    /// <summary>The nearest open square to a point.</summary>
    private int? Open(Vector3 p)
    {
        int? best = null;
        float near = 3.2f;
        for (float dz = -3; dz <= 3; dz += Cell)
            for (float dx = -3; dx <= 3; dx += Cell)
                if (Index(p + new Vector3(dx, 0, dz)) is { } i && float.IsFinite(_map.Value[i]) && Middle(i) is var m && new Vector2(m.X - p.X, m.Z - p.Z).Length() is var d && d < near) (near, best) = (d, i);
        return best;
    }

    private List<Vector3>? Outdoors(Vector3 from, Vector3 to)
    {
        var map = _map.Value;
        if (Open(from) is not { } start || Open(to) is not { } goal) return null;
        var reached = new Dictionary<int, (float Cost, int Before)> { [start] = (0, -1) };
        var done = new HashSet<int>();
        var queue = new PriorityQueue<int, float>();
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out int here, out _))
        {
            if (!done.Add(here)) continue;
            if (here == goal) break;
            float cost = reached[here].Cost;
            int x = here % Wide, z = here / Wide;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0 || x + dx < 0 || z + dz < 0 || x + dx >= Wide || z + dz >= Deep) continue;
                    int next = here + dz * Wide + dx;
                    if (float.IsInfinity(map[next]) || done.Contains(next)) continue;
                    if (dx != 0 && dz != 0 && (float.IsInfinity(map[here + dx]) || float.IsInfinity(map[here + dz * Wide]))) continue; // not through a corner
                    float there = cost + (dx != 0 && dz != 0 ? 1.414f : 1) * (map[here] + map[next]) / 2;
                    if (reached.TryGetValue(next, out var old) && old.Cost <= there) continue;
                    reached[next] = (there, here);
                    queue.Enqueue(next, there + new Vector2(next % Wide - goal % Wide, next / Wide - goal / Wide).Length());
                }
        }
        if (!done.Contains(goal)) return null;
        List<Vector3> way = [];
        for (int i = goal; i >= 0; i = reached[i].Before) way.Add(Middle(i));
        way.Reverse();
        return Straighten(way, (a, b) =>
        {
            // Not off the street to save a corner.
            float worst = Math.Max(map[Index(a)!.Value], map[Index(b)!.Value]) + 0.35f, length = a.DistanceTo(b);
            if (length > 12) return false;
            for (float d = 0; d < length; d += Cell / 2) if (Index(a.Lerp(b, d / length)) is not { } i || map[i] > worst) return false;
            return true;
        });
    }

    // ---------------------------------------------------------------- straight lines

    private static List<Vector3> Straighten(List<Vector3> way, Func<Vector3, Vector3, bool> clear)
    {
        List<Vector3> kept = [way[0]];
        for (int at = 0; at < way.Count - 1;)
        {
            int next = at + 1;
            for (int stride = 2; at + stride < way.Count && clear(way[at], way[at + stride]); stride++) next = at + stride;
            kept.Add(way[at = next]);
        }
        return kept;
    }

    private bool IndoorsClear(Vector3 a, Vector3 b)
    {
        if (Math.Abs(a.Y - b.Y) > 0.1f) return false; // steps are taken one by one
        float length = a.DistanceTo(b);
        for (float d = Step; d < length; d += Step)
        {
            var p = a.Lerp(b, d / length);
            var feet = _homes.PushOut(p, 1);
            if (new Vector2(feet.X - p.X, feet.Z - p.Z).Length() > 0.03f) return false;
        }
        return true;
    }
}
