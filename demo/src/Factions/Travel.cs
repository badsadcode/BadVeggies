namespace SaltAndTimber.Systems;

/// <summary>
/// How groups get around: on foot, or in whatever the pack defines (<see cref="TravelDef"/>: a cart, a longship).
/// Settlements own vehicles and replace lost ones; a group that takes some travels at their speed on each class of
/// road and carries more. Ships only go by sea and everything else only by land, so inland places trade through harbours.
/// A game sees it in <see cref="Group.Travel"/> and <see cref="Group.Vehicles"/>, and <see cref="Where"/>.
/// </summary>
public static class Travel
{
    /// <summary>one way a settlement could send a group right now (Def null: on foot)</summary>
    public sealed record Ride(TravelDef? Def, double Vehicles, double Load, Graph Roads);

    public static TravelDef? Def(Simulation sim, string? id) => id == null ? null : sim.Pack.Travel?.Find(t => t.Id == id);

    /// <summary>what a group travels in, or null when it walks</summary>
    public static TravelDef? Of(Simulation sim, Group g) => Def(sim, g.Travel);

    // ───────────────────────────────────────────────────────── distances

    /// <summary>the route network as this vehicle sees it, in its own hours</summary>
    static Graph Roads(Simulation sim, TravelDef? t)
    {
        if (t == null) return sim.Land;
        if (!sim.RoadsFor.TryGetValue(t.Id, out var g))
            sim.RoadsFor[t.Id] = g = new Graph(sim.State.Scenario.Nodes, sim.State.Scenario.Edges.Where(e => t.Speed.GetValueOrDefault(e.Road) > 0), e => e.Km / sim.Rules.KmPerHour(t.Speed[e.Road]));
        return g;
    }

    // ───────────────────────────────────────────────────────── choosing

    /// <summary>
    /// The ways this settlement can send so many people out on this kind of trip, on foot last.
    /// </summary>
    public static List<Ride> Rides(Simulation sim, Settlement s, double people, string kind)
    {
        var rides = new List<Ride>();
        if (!sim.IsMonstrous(s.Faction))
            foreach (var t in sim.Pack.Travel ?? [])
            {
                if (t.For != null && !t.For.Contains(kind)) continue;
                var n = Math.Ceiling(people / Math.Max(1, t.Seats));
                if (n <= 0 || (s.Vehicles?.GetValueOrDefault(t.Id) ?? 0) < n || !sim.Rng.Chance(t.Chance)) continue;
                rides.Add(new Ride(t, n, n * t.Load, Roads(sim, t)));
            }
        rides.Add(new Ride(null, 0, people * sim.Rules.WalkLoad, sim.Land));
        return rides;
    }

    /// <summary>the quickest of these rides to a place, and its hours (infinity: can't get there)</summary>
    public static (Ride? By, double Hours) Reach(Simulation sim, List<Ride> rides, string from, string to)
    {
        Ride? best = null; var hours = double.PositiveInfinity;
        foreach (var r in rides)
        {
            var h = r.Roads.Hours(from, to);
            if (h >= hours) continue;
            best = r; hours = h;
        }
        return (best, hours);
    }

    /// <summary>a departing group (its path already set) takes its vehicles from home</summary>
    public static void Board(Simulation sim, Settlement s, Group g, Ride? ride)
    {
        if (ride?.Def is not { } t) return;
        s.Vehicles![t.Id] -= ride.Vehicles;
        g.Travel = t.Id; g.Vehicles = ride.Vehicles;
    }

    /// <summary>a group is done: its vehicles stay here</summary>
    public static void Park(Simulation sim, Group g, Settlement s)
    {
        if (Of(sim, g) is not { } t) return;
        s.Vehicles ??= [];
        s.Vehicles[t.Id] = s.Vehicles.GetValueOrDefault(t.Id) + (g.Vehicles ?? 0);
        Walk(g);
    }

    static void Walk(Group g) { g.Travel = null; g.Vehicles = null; }

    /// <summary>the way from here to there for a group as it travels now (it leaves its vehicles if they can't get there)</summary>
    public static List<string> Path(Simulation sim, Group g, string from, string to)
    {
        if (Of(sim, g) is { } t)
        {
            var p = Roads(sim, t).Path(from, to);
            if (p.Count > 0) return p;
            Walk(g);
        }
        return sim.Graph.Path(from, to); // by land and, with somebody else's boat, by sea
    }

    /// <summary>how much this group can carry</summary>
    public static double Load(Simulation sim, Group g) =>
        Of(sim, g) is { } t ? (g.Vehicles ?? 0) * t.Load : g.Strength * sim.Rules.WalkLoad;

    /// <summary>" by car" for news texts ("" on foot)</summary>
    public static string How(Simulation sim, Group g) => Of(sim, g) is { } t ? " " + t.How : "";

    // ───────────────────────────────────────────────────────── on the road

    /// <summary>hours a leg takes a group as it travels now. Without a boat of its own it finds a passage (<see cref="Rules.FerrySpeed"/>).</summary>
    static double LegHours(Simulation sim, Group g, int leg)
    {
        var (a, b) = (g.Path[leg], g.Path[leg + 1]);
        return Of(sim, g) is { } t && Roads(sim, t).EdgeHours(a, b) is var h && double.IsFinite(h) ? h : sim.Graph.EdgeHours(a, b);
    }

    /// <summary>hours until a group reaches the end of its path, if nothing happens</summary>
    public static double HoursLeft(Simulation sim, Group g)
    {
        double h = 0;
        for (var i = g.L; i < g.Path.Count - 1; i++) h += LegHours(sim, g, i) * (i == g.L ? 1 - g.Progress : 1);
        return h;
    }

    /// <summary>where a group is on the island and which way it is heading, in metres</summary>
    public static (double X, double Z, double HeadingX, double HeadingZ) Where(Simulation sim, Group g)
    {
        var a = sim.Graph.Nodes[g.Path[g.L]];
        if (g.L >= g.Path.Count - 1 || sim.Graph.Edge(a.Id, g.Path[g.L + 1]) is not { Way: { Length: >= 4 } way } e) return (a.X, a.Z, 0, 1);
        double at = (e.A == a.Id ? g.Progress : 1 - g.Progress) * e.Km * 1000, sign = e.A == a.Id ? 1 : -1;
        for (var i = 0; ; i += 2)
        {
            double dx = way[i + 2] - way[i], dz = way[i + 3] - way[i + 1], length = Math.Sqrt(dx * dx + dz * dz);
            if (at <= length || i + 5 >= way.Length)
            {
                var t = length > 0 ? Math.Min(1, at / length) : 0;
                return (way[i] + dx * t, way[i + 1] + dz * t, sign * dx / Math.Max(length, 1e-9), sign * dz / Math.Max(length, 1e-9));
            }
            at -= length;
        }
    }

    /// <summary>whether a group will be on the move in the step after this one, for drawing it between two steps</summary>
    public static bool Moves(Simulation sim, Group g) => g.WaitingSince == null && g.Held != true && g.L < g.Path.Count - 1 && !(g.WaitUntil > (sim.State.Step + 1) / (double)Simulation.StepsPerHour);

    /// <summary>the whole way of a group that goes by sea, in metres: x, z, x, z, …; null if some of it is on land</summary>
    public static double[]? Voyage(Simulation sim, Group g)
    {
        if (Of(sim, g)?.Speed.ContainsKey("sea") != true) return null;
        var points = new List<double>();
        for (var i = 0; i + 1 < g.Path.Count; i++)
        {
            if (sim.Graph.Edge(g.Path[i], g.Path[i + 1]) is not { Way: { Length: >= 4 } way, Road: "sea" } e) return null;
            for (var p = 0; p < way.Length; p += 2)
            {
                var at = e.A == g.Path[i] ? p : way.Length - 2 - p;
                if (points.Count == 0 || p > 0) { points.Add(way[at]); points.Add(way[at + 1]); }
            }
        }
        return [.. points];
    }

    /// <summary>metres a group has covered of its whole way</summary>
    public static double Covered(Simulation sim, Group g)
    {
        double km = 0;
        for (var i = 0; i < g.L && i + 1 < g.Path.Count; i++) km += sim.Graph.Edge(g.Path[i], g.Path[i + 1])!.Km;
        return 1000 * (km + (g.L + 1 < g.Path.Count ? g.Progress * sim.Graph.Edge(g.Path[g.L], g.Path[g.L + 1])!.Km : 0));
    }

    /// <summary>
    /// Go on along the current leg for at most `budget` hours. Returns the hours left over when the next place was
    /// reached, or null when they ran out on the way.
    /// </summary>
    public static double? Drive(Simulation sim, Group g, double budget)
    {
        var hours = LegHours(sim, g, g.L);
        if (!double.IsFinite(hours)) return null;
        var need = (1 - g.Progress) * hours;
        if (budget < need - 1e-9) { g.Progress += budget / hours; return null; }
        g.Leg++; g.Progress = 0;
        return budget - need;
    }

    // ───────────────────────────────────────────────────────── ownership

    /// <summary>the vehicles a settlement would like to own</summary>
    static double Wants(Simulation sim, Settlement s, TravelDef t) =>
        t.PerPeople <= 0 || (t.Speed.ContainsKey("sea") && sim.Graph.Nodes[s.Node].Harbour == null) || (t.Builders != null && !t.Builders.Any(sim.Faction(s.Faction)!.Traits.Contains)) ? 0 : Math.Ceiling(s.Population / t.PerPeople);

    /// <summary>a settlement nobody has said anything about starts with what its size suggests</summary>
    public static void Seed(Simulation sim)
    {
        if (sim.Pack.Travel == null) return;
        foreach (var s in sim.State.Settlements)
            if (s.Vehicles == null && !sim.IsMonstrous(s.Faction)) s.Vehicles = sim.Pack.Travel.ToDictionary(t => t.Id, t => Wants(sim, s, t));
    }

    /// <summary>daily: lost vehicles are replaced, slowly and for a price</summary>
    public static void Run(Simulation sim)
    {
        if (sim.Pack.Travel == null) return;
        var away = new Dictionary<(string, string), double>();
        foreach (var g in sim.State.Groups)
            if (g.Travel != null && g.Kind != "migrants") away[(g.From, g.Travel)] = away.GetValueOrDefault((g.From, g.Travel)) + (g.Vehicles ?? 0);
        foreach (var s in sim.State.Settlements)
        {
            if (sim.IsMonstrous(s.Faction)) continue;
            s.Vehicles ??= [];
            foreach (var t in sim.Pack.Travel)
            {
                if (s.Vehicles.GetValueOrDefault(t.Id) + away.GetValueOrDefault((s.Id, t.Id)) >= Wants(sim, s, t)) continue;
                if (t.Cost != null && t.Cost.Any(c => s.Get(c.Key) < c.Value)) continue;
                if (!sim.Rng.Chance(1 / Math.Max(1, t.BuildDays))) continue;
                foreach (var (r, n) in t.Cost ?? []) sim.AddStock(s, r, -n);
                s.Vehicles[t.Id] = s.Vehicles.GetValueOrDefault(t.Id) + 1;
            }
        }
    }
}
