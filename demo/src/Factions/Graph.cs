namespace SaltAndTimber;

/// <summary>The travel network: nodes and routes, with cached shortest paths (Dijkstra).</summary>
public sealed class Graph
{
    public readonly Dictionary<string, NodeDef> Nodes = [];
    readonly Dictionary<string, List<(string To, double Hours, EdgeDef Route)>> adj = [];
    readonly Dictionary<string, (Dictionary<string, double> Dist, Dictionary<string, string> Prev)> cache = [];

    public Graph(IEnumerable<NodeDef> nodes, IEnumerable<EdgeDef> edges, Func<EdgeDef, double> hours)
    {
        foreach (var n in nodes) { Nodes[n.Id] = n; adj[n.Id] = []; }
        foreach (var e in edges)
        {
            if (!Nodes.ContainsKey(e.A) || !Nodes.ContainsKey(e.B)) throw new ArgumentException($"edge {e.A}-{e.B}: unknown node");
            adj[e.A].Add((e.B, hours(e), e));
            adj[e.B].Add((e.A, hours(e), e));
        }
        // sorted neighbours keep every traversal deterministic (a stable sort)
        foreach (var k in adj.Keys.ToList()) adj[k] = adj[k].OrderBy(x => x.To, StringComparer.Ordinal).ToList();
    }

    readonly Dictionary<(string, double), List<string>> near = [];

    /// <summary>every other place on land within so many travel hours, sorted by id (worked out once)</summary>
    public List<string> Near(string from, double hours)
    {
        if (near.TryGetValue((from, hours), out var l)) return l;
        l = Tree(from).Dist.Where(kv => kv.Value <= hours && kv.Key != from && Nodes[kv.Key].Sea != true).Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
        return near[(from, hours)] = l;
    }

    /// <summary>the route between two neighbours, if there is one</summary>
    public EdgeDef? Edge(string a, string b)
    {
        if (adj.TryGetValue(a, out var list)) foreach (var e in list) if (e.To == b) return e.Route;
        return null;
    }

    public double EdgeHours(string a, string b)
    {
        if (!adj.TryGetValue(a, out var list)) return double.PositiveInfinity;
        foreach (var e in list) if (e.To == b) return e.Hours;
        return double.PositiveInfinity;
    }

    static readonly Comparer<(double D, string Id)> Nearest = Comparer<(double D, string Id)>.Create((x, y) => x.D != y.D ? x.D.CompareTo(y.D) : string.CompareOrdinal(x.Id, y.Id));

    (Dictionary<string, double> Dist, Dictionary<string, string> Prev) Tree(string from)
    {
        if (cache.TryGetValue(from, out var t)) return t;
        var dist = new Dictionary<string, double> { [from] = 0 };
        var prev = new Dictionary<string, string>();
        var done = new HashSet<string>();
        // Dijkstra; the nearest first, ties broken by id
        var queue = new PriorityQueue<string, (double D, string Id)>(Nearest);
        queue.Enqueue(from, (0, from));
        while (queue.TryDequeue(out var u, out var at))
        {
            if (!done.Add(u)) continue;
            var best = at.D;
            foreach (var e in adj.TryGetValue(u, out var l) ? l : [])
            {
                var nd = best + e.Hours;
                if (nd < (dist.TryGetValue(e.To, out var od) ? od : double.PositiveInfinity)) { dist[e.To] = nd; prev[e.To] = u; queue.Enqueue(e.To, (nd, e.To)); }
            }
        }
        t = (dist, prev);
        cache[from] = t;
        return t;
    }

    /// <summary>hours from one place to every other it can reach (read only)</summary>
    internal Dictionary<string, double> From(string a) => Tree(a).Dist;

    public double Hours(string a, string b) => Tree(a).Dist.TryGetValue(b, out var d) ? d : double.PositiveInfinity;

    public List<string> Path(string a, string b)
    {
        var (dist, prev) = Tree(a);
        if (!dist.ContainsKey(b)) return [];
        var output = new List<string> { b };
        while (output[^1] != a) output.Add(prev[output[^1]]);
        output.Reverse();
        return output;
    }
}
