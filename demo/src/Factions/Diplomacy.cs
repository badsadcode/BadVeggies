namespace SaltAndTimber.Systems;

/// <summary>
/// Daily diplomacy. Each pair's opinion (-100 … 100) drifts toward
///   baseline(traits) + memory(incidents) + shared enemies − border friction,
/// and the stance follows the opinion with hysteresis. War also needs someone willing to fight.
/// </summary>
public static class Diplomacy
{
    static readonly string[] Order = ["war", "hostile", "neutral", "trade", "alliance"];

    public static void Run(Simulation sim)
    {
        var fs = sim.State.Factions.Where(f => f.IsAlive).ToList();
        // looked up once: who lives where, what is between whom, who fights whom (kept up to date below)
        var places = fs.ToDictionary(f => f.Id, f => new List<Settlement>());
        foreach (var s in sim.State.Settlements) if (places.TryGetValue(s.Faction, out var l)) l.Add(s);
        var between = new Dictionary<(string, string), List<Incident>>();
        foreach (var x in sim.State.Incidents)
        {
            var key = Text.Less(x.Actor, x.Target) ? (x.Actor, x.Target) : (x.Target, x.Actor);
            if (!between.TryGetValue(key, out var l)) between[key] = l = [];
            l.Add(x);
        }
        var war = new bool[fs.Count, fs.Count];
        for (var i = 0; i < fs.Count; i++) for (var j = i + 1; j < fs.Count; j++) war[i, j] = war[j, i] = sim.Stance(fs[i].Id, fs[j].Id) == "war";
        for (var i = 0; i < fs.Count; i++) for (var j = i + 1; j < fs.Count; j++)
        {
            var a = fs[i]; var b = fs[j];
            if (war[i, j] && MakePeace(sim, a, b, places)) { war[i, j] = war[j, i] = false; continue; }
            var k = SimState.RelKey(a.Id, b.Id);
            var target = sim.Baseline(a, b) + (between.TryGetValue(Text.Less(a.Id, b.Id) ? (a.Id, b.Id) : (b.Id, a.Id), out var deeds) ? sim.Faded(deeds) : 0);
            for (var c = 0; c < fs.Count; c++) if (c != i && c != j && war[i, c] && war[j, c]) target += 8;
            target -= Friction(sim, a, b, places[a.Id], places[b.Id]);
            target -= Goals.Sours(sim, a, b);
            target = Math.Max(-100, Math.Min(100, target));
            var cur = sim.State.Relations.TryGetValue(k, out var v) ? v : 0;
            var noise = (sim.Rng.Next() - 0.5) * 2;
            sim.State.Relations[k] = Math.Max(-100, Math.Min(100, cur + (target - cur) * sim.Rules.RelationDrift + noise));

            var before = sim.State.Stances.TryGetValue(k, out var st) ? st : "neutral";
            var after = StanceFor(sim, k, before);
            if (after != before)
            {
                sim.State.Stances[k] = after;
                war[i, j] = war[j, i] = after == "war";
                sim.Emit("stance", StanceText(a.Name, b.Name, before, after), new SimEvent { Factions = [a.Id, b.Id], Data = new() { ["from"] = before, ["to"] = after } });
            }
        }
    }

    /// <summary>
    /// Wars end when both sides have had enough: sooner if somebody goes hungry, never while one of them is out for loot
    /// or revenge. The richer side pays, and what happened is not mentioned any more.
    /// </summary>
    static bool MakePeace(Simulation sim, Faction a, Faction b, Dictionary<string, List<Settlement>> places)
    {
        if (a.IsMonstrous || b.IsMonstrous || places[a.Id].Count == 0 || places[b.Id].Count == 0) return false;
        if (Goals.Steering(sim, a.Id).Prey == true || Goals.Steering(sim, b.Id).Prey == true || a.Goal is { Type: "revenge" } x && x.Faction == b.Id || b.Goal is { Type: "revenge" } y && y.Faction == a.Id) return false;
        var hungry = places[a.Id].Concat(places[b.Id]).Any(s => s.Shortage.Values.Any(d => d > 0));
        if (!sim.Rng.Chance(sim.Rules.PeaceChanceDaily * (hungry ? 2 : 1))) return false;

        double Silver(Faction f) => places[f.Id].Sum(s => s.Get(sim.Pack.Currency));
        var (pays, takes) = Silver(a) >= Silver(b) ? (a, b) : (b, a);
        double paid = 0;
        foreach (var s in places[pays.Id])
        {
            var n = Math.Floor(s.Get(sim.Pack.Currency) * sim.Rules.PeacePrice);
            sim.AddStock(s, sim.Pack.Currency, -n);
            paid += n;
        }
        var host = places[takes.Id].MaxBy(s => s.Population)!;
        sim.AddStock(host, sim.Pack.Currency, paid);
        sim.State.Incidents.RemoveAll(i => i.Amount < 0 && ((i.Actor == a.Id && i.Target == b.Id) || (i.Actor == b.Id && i.Target == a.Id)));
        var k = SimState.RelKey(a.Id, b.Id);
        sim.State.Relations[k] = 0;
        sim.State.Stances[k] = "neutral";
        sim.Emit("peace", $"{a.Name} and {b.Name} have made peace at {host.Name}. {(paid > 0 ? $"It cost {pays.Name} {Text.Number(paid)} {sim.Resources[sim.Pack.Currency].Name.ToLowerInvariant()}." : "Neither had any silver left to argue about.")}",
            new SimEvent { Settlement = host.Id, Factions = [a.Id, b.Id], Data = new() { ["pays"] = pays.Id, ["silver"] = paid } });
        return true;
    }

    /// <summary>border pressure between two factions, from how close their settlements sit</summary>
    static double Friction(Simulation sim, Faction a, Faction b, List<Settlement> ours, List<Settlement> theirs)
    {
        var R = sim.Rules;
        double close = 0;
        foreach (var s in ours)
        {
            var from = sim.Graph.From(s.Node);
            foreach (var t in theirs) if (from.TryGetValue(t.Node, out var h) && h <= R.FrictionHours) close += 1 - h / (R.FrictionHours + 1);
        }
        if (!(close is > 0 or < 0)) return 0;
        var pushy = 0.5 + sim.Behaviour(a).Expansion + sim.Behaviour(b).Expansion;
        return Math.Min(60, close * R.FrictionDaily * pushy * 20);
    }

    /// <summary>the stance a relation value implies, given the current one (hysteresis)</summary>
    public static string StanceFor(Simulation sim, string key, string current, bool initial = false)
    {
        var v = sim.State.Relations.TryGetValue(key, out var x) ? x : 0;
        var R = sim.Rules;
        var parts = key.Split('|');
        var fa = sim.Faction(parts[0]); var fb = sim.Faction(parts[1]);
        if ((fa?.IsMonstrous ?? false) || (fb?.IsMonstrous ?? false)) return "war";
        bool Pick(double enter, double leave, bool above, bool held) => above ? v >= (held && !initial ? leave : enter) : v <= (held && !initial ? leave : enter);
        var warlike = fa != null && fb != null ? Math.Max(sim.Behaviour(fa).Aggression, sim.Behaviour(fb).Aggression) > 0.3 : true;
        if (warlike && Pick(R.WarAt[0], R.WarAt[1], false, current == "war")) return "war";
        if (Pick(R.HostileAt[0], R.HostileAt[1], false, current == "hostile" || current == "war")) return "hostile";
        if (Pick(R.AllianceAt[0], R.AllianceAt[1], true, current == "alliance")) return "alliance";
        if (Pick(R.TradeAt[0], R.TradeAt[1], true, current == "trade" || current == "alliance")) return "trade";
        return "neutral";
    }

    static string StanceText(string a, string b, string from, string to)
    {
        var up = Array.IndexOf(Order, to) > Array.IndexOf(Order, from);
        return to switch
        {
            "war" => $"{a} and {b} are now at war.",
            "hostile" => up ? $"{a} and {b} have put their axes down, for now." : $"{a} and {b} are at each other's throats.",
            "neutral" => up ? $"{a} and {b} have cooled off." : $"{a} and {b} have stopped trading.",
            "trade" => up ? $"{a} and {b} have opened trade." : $"The alliance between {a} and {b} has cooled to plain trade.",
            _ => $"{a} and {b} are now allies.",
        };
    }
}
