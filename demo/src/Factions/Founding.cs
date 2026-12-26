namespace SaltAndTimber.Systems;

/// <summary>
/// How the world grows back . Daily, after the raids:
///   colonists  a thriving settlement sends part of its people to an empty place, or to resettle a ruin;
///   refugees   when a settlement is captured, some of its people flee to their own, or scatter;
///   returns    the scattered people of a destroyed faction gather again and found a new small one.
/// People on the move are a group of kind "migrants". They left their old home for good, so they count nowhere
/// else: <see cref="Group.Strength"/> is how many they are and <see cref="Group.Cargo"/> what they carry.
/// </summary>
public static class Founding
{
    public static void Run(Simulation sim)
    {
        var taken = Taken(sim);
        SendColonists(sim, taken);
        Returns(sim, taken);
    }

    /// <summary>places where somebody lives, or where migrants are already heading</summary>
    static HashSet<string> Taken(Simulation sim)
    {
        var taken = sim.State.Settlements.Select(s => s.Node).ToHashSet();
        foreach (var g in sim.State.Groups) if (g.Kind == "migrants") taken.Add(g.Path[^1]);
        return taken;
    }

    // ───────────────────────────────────────────────────────── colonists

    static void SendColonists(Simulation sim, HashSet<string> taken)
    {
        var R = sim.Rules;
        var own = new Dictionary<string, int>();
        foreach (var s in sim.State.Settlements) own[s.Faction] = own.GetValueOrDefault(s.Faction) + 1;
        var away = sim.State.Groups.Where(g => g.Kind == "migrants").Select(g => g.From).ToHashSet();
        foreach (var s in sim.State.Settlements)
        {
            if (s.Population < R.ColonyMinPopulation || s.Morale < 50 || away.Contains(s.Id)) continue;
            var f = sim.Faction(s.Faction);
            if (f == null || !WellFed(sim, s)) continue; // vegetables spread too
            if (f.IsMonstrous && own[f.Id] >= R.MonstrousMax) continue;
            // the fuller the country around, the fewer people see a reason to leave
            var (free, room) = Room(sim, s.Node, taken, f.IsMonstrous);
            if (room <= 0) continue;
            // and the more a faction already holds, the more it has to do at home
            var stretched = 1 + own[f.Id] / 4.0;
            if (!sim.Rng.Chance(R.ColonyChanceDaily * (0.5 + sim.Behaviour(f).Expansion) * room / stretched * Goals.Steering(sim, f.Id).Found)) continue;
            var goal = Goals.Of(sim, f.Id);

            string? site = null; double best = 0;
            foreach (var n in free)
            {
                var score = (1 - 0.5 * (sim.Graph.Nodes[n].Danger ?? 0)) / (1 + 10 * sim.Graph.Hours(s.Node, n) / R.FarHours) * sim.Rng.Range(0.7, 1.3);
                if (goal?.Type == "hold" && goal.Node == n) score *= 5;
                if (score > best) { best = score; site = n; }
            }
            if (site == null) continue;
            var people = Math.Floor(s.Population * R.ColonyShare);
            if (people < 4) continue;
            var cargo = new Dictionary<string, double>();
            foreach (var (r, n) in s.Stock.ToList())
            {
                var k = Math.Floor(n * R.ColonyShare);
                if (k > 0) { cargo[r] = k; sim.AddStock(s, r, -k); }
            }
            s.Population -= people;
            taken.Add(site);
            var g = Send(sim, s.Faction, s.Id, "", (f.IsMonstrous ? sim.Land : sim.Graph).Path(s.Node, site), people, cargo); // no captain takes vegetables on board
            if (Travel.Reach(sim, Travel.Rides(sim, s, people, "migrants"), s.Node, site).By is { } ride)
            {
                g.Path = ride.Roads.Path(s.Node, site);
                Travel.Board(sim, s, g, ride);
            }
            sim.Emit("migrants.depart", $"{Text.Number(people)} {(f.IsMonstrous ? "vegetables" : "people")} leave {s.Name}{Travel.How(sim, g)} to settle {sim.Graph.Nodes[site].Name}.", new SimEvent { Settlement = s.Id, Group = g.Id, Factions = [s.Faction], Data = new() { ["node"] = site, ["people"] = people } });
        }
    }

    /// <summary>the empty places around a node, and how much room for newcomers that leaves (1 nobody there, 0 full)</summary>
    static (List<string> Free, double Room) Room(Simulation sim, string node, HashSet<string> taken, bool monstrous, double extra = 0)
    {
        var near = (monstrous ? sim.Land : sim.Graph).Near(node, sim.Rules.ColonyRangeHours);
        var free = near.Where(n => !taken.Contains(n)).ToList();
        if (free.Count == 0) return (free, 0);
        return (free, 1 - (1 - free.Count / (near.Count + 1.0)) / Math.Max(0.01, sim.Rules.ColonyFill + extra));
    }

    /// <summary>nothing essential is missing, and there is enough in store to share</summary>
    static bool WellFed(Simulation sim, Settlement s)
    {
        foreach (var d in s.Shortage.Values) if (d > 0) return false;
        foreach (var r in sim.Pack.Resources)
            if (r.Essential == true && s.Get(r.Id) < sim.DailyNeed(s, r.Id) * 4) return false;
        return true;
    }

    static Group Send(Simulation sim, string faction, string from, string to, List<string> path, double people, Dictionary<string, double> cargo)
    {
        var g = new Group { Id = sim.NewId("m"), Kind = "migrants", Faction = faction, From = from, To = to, Path = path, Strength = people, Cargo = cargo, Departed = sim.State.Hour };
        sim.State.Groups.Add(g);
        return g;
    }

    /// <summary>migrants reached the end of their path: settle, move in with their own, or look further</summary>
    public static void Arrive(Simulation sim, Group g)
    {
        var node = g.Path[^1];
        var there = sim.SettlementsAt(node).FirstOrDefault();
        if (there == null)
        {
            Remove(sim, g);
            var home = sim.Settlement(g.From);
            Travel.Park(sim, g, Settle(sim, sim.Faction(g.Faction)!, node, KindFor(sim, g.Faction, home?.Kind), g.Strength, g.Cargo));
            return;
        }
        if (there.Faction == g.Faction)
        {
            Remove(sim, g);
            there.Population += g.Strength;
            foreach (var (r, n) in g.Cargo) sim.AddStock(there, r, n);
            Travel.Park(sim, g, there);
            sim.Emit("migrants.arrive", $"{Text.Number(g.Strength)} people found a new home at {there.Name}.", new SimEvent { Settlement = there.Id, Node = node, Group = g.Id, Factions = [g.Faction] });
            return;
        }
        // somebody got here first: the nearest empty place, else the nearest of our own
        var taken = Taken(sim);
        var next = Nearest(sim, node, sim.Graph.Near(node, sim.Rules.ColonyRangeHours).Where(n => !taken.Contains(n)))
            ?? Nearest(sim, node, sim.SettlementsOf(g.Faction).Select(s => s.Node));
        if (next != null) { g.Path = Travel.Path(sim, g, node, next); g.Leg = 0; g.Progress = 0; return; }
        Remove(sim, g);
        Economy.CheckFaction(sim, g.Faction, node, g.Strength);
    }

    static string? Nearest(Simulation sim, string from, IEnumerable<string> nodes)
    {
        string? best = null; var bh = double.PositiveInfinity;
        foreach (var n in nodes)
        {
            var h = sim.Graph.Hours(from, n);
            if (h < bh || (h == bh && best != null && Text.Less(n, best))) { best = n; bh = h; }
        }
        return best;
    }

    static void Remove(Simulation sim, Group g) => sim.State.Groups = sim.State.Groups.Where(x => !ReferenceEquals(x, g)).ToList();

    // ───────────────────────────────────────────────────────── founding

    /// <summary>a new settlement at an empty place (a game may call this too). Quiet: the caller tells people about it.</summary>
    public static Settlement Settle(Simulation sim, Faction f, string node, string kind, double people, Dictionary<string, double> stock, bool quiet = false)
    {
        var place = sim.Graph.Nodes[node];
        sim.Kinds.TryGetValue(kind, out var k);
        string id;
        do id = sim.NewId("s"); while (sim.Settlement(id) != null);
        var s = new Settlement
        {
            Id = id, Name = place.Name, Faction = f.Id, Node = node, Kind = kind, Population = people, Stock = stock.ToDictionary(kv => kv.Key, kv => kv.Value),
            Defense = Text.Round(people * (k?.Defense ?? 1) * (k?.Fighters ?? sim.Rules.FightShare)),
            Vehicles = [],
        };
        sim.State.Settlements.Add(s);
        People.SeedPeople(sim);
        var ruin = sim.State.Traces.RemoveAll(t => t.Node == node && t.Kind == "abandoned") > 0;
        if (!quiet) sim.Emit("settlement.founded", ruin ? $"{f.Name} have moved into the ruins of {s.Name}." : $"{f.Name} have founded a settlement at {s.Name}.",
            new SimEvent { Settlement = s.Id, Node = node, Factions = [f.Id], Data = new() { ["people"] = people, ["resettled"] = ruin } });
        return s;
    }

    /// <summary>what this faction builds: one of the kinds it says, else more of the same</summary>
    internal static string KindFor(Simulation sim, string faction, string? like)
    {
        var f = sim.Faction(faction);
        var kinds = (f?.Builds ?? []).Where(sim.Kinds.ContainsKey).ToList();
        // after the control of something: build what makes it
        if (Goals.Of(sim, faction) is { Type: "control" } g && kinds.Where(k => Goals.Makes(sim, k, g.Resource) > 0).OrderByDescending(k => Goals.Makes(sim, k, g.Resource)).FirstOrDefault() is { } maker) return maker;
        if (kinds.Count > 0) return sim.Rng.Pick(kinds);
        return like ?? sim.SettlementsOf(faction).FirstOrDefault()?.Kind ?? sim.Pack.SettlementKinds[0].Id;
    }

    // ───────────────────────────────────────────────────────── refugees and returns

    /// <summary>
    /// A settlement has been captured: some of its people get away. They walk to the nearest settlement of their
    /// own; if there is none, the number is returned (they scatter, see <see cref="Scatter"/>).
    /// </summary>
    public static double Flee(Simulation sim, Settlement lost, string faction, double share)
    {
        var people = Math.Floor(lost.Population * share);
        if (people < 1) return 0;
        lost.Population -= people;
        var to = Nearest(sim, lost.Node, sim.SettlementsOf(faction).Where(s => !ReferenceEquals(s, lost)).Select(s => s.Node));
        if (to == null || !double.IsFinite(sim.Graph.Hours(lost.Node, to))) return people;
        var g = Send(sim, faction, lost.Id, sim.SettlementsAt(to)[0].Id, sim.Graph.Path(lost.Node, to), people, []);
        sim.Emit("migrants.depart", $"{Text.Number(people)} people fled from {lost.Name}.", new SimEvent { Settlement = lost.Id, Node = lost.Node, Group = g.Id, Factions = [faction], Data = new() { ["node"] = to, ["people"] = people } });
        return 0;
    }

    /// <summary>a faction lost its last settlement: whoever got away (never fewer than a handful) may come back one day</summary>
    public static void Scatter(Simulation sim, Faction f, string? node, double people)
    {
        if (node == null) return; // even vegetables: there is always a seed left in the ground
        // who did it: the last faction that raided them, if anyone did lately
        var by = sim.State.Incidents.LastOrDefault(i => i.Actor == f.Id && i.Reason == "raided" && sim.State.Hour - i.Hour < 24 * 30)?.Target;
        // a comeback that didn't last takes the heart out of people: the next one takes twice as long
        var tired = f.Returned is double r && sim.State.Hour - r < 24 * 365;
        (sim.State.Exiles ??= []).Add(new Exiles
        {
            Faction = f.Id, Node = node, People = Math.Max(people, f.IsMonstrous ? sim.Rules.SeedlingsMin : sim.Rules.SurvivorsMin), Since = sim.State.Hour, By = by,
            Until = sim.State.Hour + sim.Rules.ReturnAfterDays * 24 * (tired ? 2 : 1),
        });
    }

    static void Returns(Simulation sim, HashSet<string> taken)
    {
        var R = sim.Rules;
        if (sim.State.Exiles == null) return;
        foreach (var x in sim.State.Exiles.ToList())
        {
            if (sim.State.Hour < x.Until || !sim.Rng.Chance(R.ReturnChanceDaily)) continue;
            // people with nowhere to go squeeze in where a colony would not bother
            var (free, room) = Room(sim, x.Node, taken, sim.IsMonstrous(x.Faction), extra: 0.15);
            if (room <= 0) continue;
            if (!taken.Contains(x.Node)) free.Add(x.Node);
            // close to home, but not on the doorstep of those who drove them out
            var feared = x.By == null ? [] : sim.SettlementsOf(x.By).Select(s => s.Node).ToList();
            double Fear(string n) => feared.Any(b => sim.Graph.Hours(b, n) < R.RaidRangeHours / 3) ? 1 : 0;
            var sites = free.OrderBy(Fear).ThenBy(n => sim.Graph.Hours(x.Node, n)).ThenBy(n => n, StringComparer.Ordinal).Take(5).ToList();
            var site = sim.Rng.Pick(sites);
            sim.State.Exiles.Remove(x);
            taken.Add(site);
            var f = Reborn(sim, sim.Faction(x.Faction)!, x.By);
            var stock = new Dictionary<string, double>();
            foreach (var r in sim.Pack.Resources)
            {
                var n = Text.Round(x.People * (r.PerCapitaDaily ?? 0) * 12);
                if (n > 0) stock[r.Id] = n;
            }
            var s = Settle(sim, f, site, KindFor(sim, f.Id, null), x.People, stock, quiet: true);
            sim.Emit("faction.returned", f.IsMonstrous ? $"Something green is moving in the ground at {s.Name}. {f.Name} are back." : $"The last of {sim.Faction(x.Faction)!.Name} have gathered at {s.Name}{(f.Id == x.Faction ? "" : $" and call themselves {f.Name}")}.",
                new SimEvent { Settlement = s.Id, Node = site, Factions = [f.Id], Data = new() { ["from"] = x.Faction } });
        }
    }

    /// <summary>
    /// The faction the survivors make. The first time it is a new one that remembers where it came from
    /// (<see cref="Faction.Origin"/>); if that one falls too, the same one rises again, so the list stays short.
    /// </summary>
    static Faction Reborn(Simulation sim, Faction old, string? by)
    {
        var f = old;
        if (old.Origin == null && !old.IsMonstrous)
        {
            f = Json.Clone(old);
            do f.Id = sim.NewId("f"); while (sim.Faction(f.Id) != null);
            f.Origin = old.Id;
            f.Name = (sim.Pack.Terms.TryGetValue("returned", out var t) ? t : "New {faction}").Replace("{faction}", old.Name);
            f.Stats = new FactionStats();
            f.Goal = null;
            f.Welcome = old.Welcome / 2;
            foreach (var (p, rep) in old.Players) f.Players[p] = rep / 2;
            sim.State.Factions.Add(f);
        }
        f.Alive = true;
        f.Returned = sim.State.Hour;
        foreach (var o in sim.State.Factions)
        {
            if (ReferenceEquals(o, f)) continue;
            // half what people thought of the old ones, half a fresh start
            var k = SimState.RelKey(f.Id, o.Id);
            sim.State.Relations[k] = o.Id == old.Id ? 0 : (sim.Relation(old.Id, o.Id) + sim.Baseline(f, o)) / 2;
            sim.State.Stances[k] = Diplomacy.StanceFor(sim, k, "neutral", true);
        }
        if (by != null && by != f.Id && sim.Faction(by) != null) sim.Incident(f.Id, by, -25, "drove us from our home");
        return f;
    }
}
