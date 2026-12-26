namespace SaltAndTimber.Systems;

/// <summary>
/// What each faction wants right now . Goals are data in the theme pack
/// (<see cref="GoalDef"/>); a scenario can give a faction its own list (<see cref="Faction.Wants"/>). Once a day
/// progress is measured, finished goals are celebrated and new ones chosen. A goal steers: it makes raids, trade,
/// patrols and founding more or less likely (<see cref="Steering"/>) and points them at what it is about
/// (<see cref="Points"/>). A game reads <see cref="Faction.Goal"/>: its text, Have, Want and Progress.
///
/// The types the engine understands, and what Want counts:
///   hold      keep a settlement at a place for that many days
///   control   that share (0 … 1) of the world's production of a resource
///   revenge   that many dead on the side of a faction that raided them
///   expand    that many more settlements than they had
///   peace     that many days without being raided
///   routes    that many of their caravans arriving in a row, without losing one
///   hoard     that many units of a resource per head, over all their stores
/// </summary>
public static class Goals
{
    static readonly GoalSteer Steady = new();

    public static Goal? Of(Simulation sim, string faction) => sim.Faction(faction)?.Goal;

    public static GoalSteer Steering(Simulation sim, string faction) =>
        Of(sim, faction) is { } g && Def(sim, g.Id) is { } d ? d.Steer ?? Steady : Steady;

    static GoalDef? Def(Simulation sim, string id) => sim.Pack.Goals?.Find(d => d.Id == id);

    /// <summary>is this settlement what the faction's goal is about?</summary>
    public static bool Points(Simulation sim, string faction, Settlement t) => Of(sim, faction) is { } g && t.Faction != faction && g.Type switch
    {
        "hold" => t.Node == g.Node,
        "revenge" => t.Faction == g.Faction,
        "control" => Makes(sim, t.Kind, g.Resource) > 0,
        _ => false,
    };

    /// <summary>opinion lost between two factions because one wants what the other has (or wants them dead)</summary>
    public static double Sours(Simulation sim, Faction a, Faction b)
    {
        double One(Faction x, Faction y) => x.Goal is { } g && (
            (g.Type == "revenge" && g.Faction == y.Id) ||
            (g.Type == "hold" && sim.State.Settlements.Any(s => s.Node == g.Node && s.Faction == y.Id))) ? sim.Rules.GoalSours : 0;
        return One(a, b) + One(b, a);
    }

    /// <summary>units a worker of this kind of settlement makes per day</summary>
    public static double Makes(Simulation sim, string kind, string? res) =>
        res != null && sim.Kinds.TryGetValue(kind, out var k) && k.Produces != null && k.Produces.TryGetValue(res, out var n) ? n : 0;

    // ───────────────────────────────────────────────────────── every day

    public static void Run(Simulation sim)
    {
        if (sim.Pack.Goals == null) return;
        foreach (var f in sim.State.Factions.ToList())
        {
            if (f.IsMonstrous) continue;
            if (!f.IsAlive) { f.Goal = null; continue; }
            if (f.Goal is { } g)
            {
                Measure(sim, f, g, true);
                if (g.Progress >= 1) End(sim, f, g, true);
                else if (g.Until is double until && sim.State.Hour >= until) End(sim, f, g, false);
            }
            else if (sim.Rng.Chance(sim.Rules.GoalChanceDaily)) Choose(sim, f);
        }
    }

    static void End(Simulation sim, Faction f, Goal g, bool reached)
    {
        f.Goal = null;
        if (g.Wish is double w) f.NextWant = w + 1; // on to the next thing on their list
        foreach (var s in sim.SettlementsOf(f.Id)) s.Morale = Math.Max(0, Math.Min(100, s.Morale + (reached ? 8 : -4)));
        var d = Def(sim, g.Id)!;
        sim.Emit(reached ? "goal.reached" : "goal.failed", Fill(sim, f, g, (reached ? d.Done : d.Failed) ?? (reached ? "{faction} got what they wanted." : "{faction} have given up.")),
            new SimEvent { Node = g.Node, Factions = g.Faction != null ? [f.Id, g.Faction] : [f.Id], Data = new() { ["goal"] = g.Id, ["progress"] = g.Progress } });
    }

    /// <summary>a raid by `by` killed people of `victim`: revenge is counted in those</summary>
    public static void Blood(Simulation sim, string by, string victim, double dead)
    {
        if (Of(sim, by) is { Type: "revenge" } g && g.Faction == victim) { g.Have += dead; g.Progress = Math.Min(1, g.Have / g.Want); }
    }

    /// <summary>a caravan of theirs arrived, or was lost</summary>
    public static void Road(Simulation sim, string faction, bool arrived)
    {
        if (Of(sim, faction) is { Type: "routes" } g) { g.Have = arrived ? g.Have + 1 : 0; g.Progress = Math.Min(1, g.Have / g.Want); }
    }

    // ───────────────────────────────────────────────────────── choosing

    static void Choose(Simulation sim, Faction f)
    {
        // what the scenario says they want comes first: one after the other, round and round, skipping what
        // can't be done now or already is
        var wants = f.Wants ?? [];
        for (var i = 0; i < wants.Count; i++)
        {
            var at = (int)((f.NextWant ?? 0) + i) % wants.Count;
            if (Def(sim, wants[at].Goal) is not { } d || Make(sim, f, d, wants[at]) is not { } g) continue;
            g.Wish = at;
            Start(sim, f, g);
            return;
        }
        // otherwise something generic that fits who they are and where they stand
        var options = new List<(Goal G, double W)>();
        foreach (var d in sim.Pack.Goals!)
        {
            if (d.Weight <= 0 || (d.Requires != null && !d.Requires.Any(f.Traits.Contains))) continue;
            if (Make(sim, f, d, null) is not { } g) continue;
            var w = d.Weight;
            foreach (var t in f.Traits) if (d.Likes != null && d.Likes.TryGetValue(t, out var m)) w *= m;
            options.Add((g, w));
        }
        var total = options.Sum(o => o.W);
        if (total <= 0) return;
        var r = sim.Rng.Next() * total;
        foreach (var (g, w) in options) { r -= w; if (r < 0) { Start(sim, f, g); return; } }
    }

    static void Start(Simulation sim, Faction f, Goal g)
    {
        f.Goal = g;
        sim.Emit("goal.new", g.Text, new SimEvent { Factions = g.Faction != null ? [f.Id, g.Faction] : [f.Id], Data = new() { ["goal"] = g.Id, ["node"] = g.Node, ["resource"] = g.Resource } });
    }

    /// <summary>a concrete goal from its definition (what place, which resource, who), or null when it makes no sense now</summary>
    static Goal? Make(Simulation sim, Faction f, GoalDef d, GoalWish? wish)
    {
        var mine = sim.SettlementsOf(f.Id);
        if (mine.Count == 0) return null;
        var g = new Goal { Id = d.Id, Type = d.Type, Since = sim.State.Hour, Until = d.Days is double days && days > 0 ? sim.State.Hour + days * 24 : null, Want = wish?.Amount ?? d.Amount };
        switch (d.Type)
        {
            case "hold": g.Node = wish?.Node ?? PlaceWorthHaving(sim, f, mine); if (g.Node == null || !sim.Graph.Nodes.ContainsKey(g.Node)) return null; break;
            case "control":
            case "hoard":
                g.Resource = wish?.Resource ?? d.Resource ?? ScarceGood(sim, f, d.Type);
                if (g.Resource == null || !sim.Resources.ContainsKey(g.Resource)) return null;
                break;
            case "revenge": g.Faction = wish?.Faction ?? WhoHurtUs(sim, f, mine); if (g.Faction == null || sim.Faction(g.Faction) is not { IsAlive: true }) return null; break;
            case "expand":
                // a wish says how many in all, a generic goal how many more
                if (wish?.Amount == null) g.Want = mine.Count + d.Amount;
                break;
            case "peace": break;
            case "routes": break;
            default: return null;
        }
        if (g.Want <= 0 ) return null;
        Measure(sim, f, g, false);
        if (g.Progress >= 1) return null;
        g.Text = Fill(sim, f, g, d.Text ?? "{faction}: " + d.Name);
        return g;
    }

    static string Fill(Simulation sim, Faction f, Goal g, string text) => text
            .Replace("{faction}", f.Name).Replace("{place}", g.Node == null ? "" : sim.Graph.Nodes[g.Node].Name)
            .Replace("{resource}", g.Resource == null ? "" : sim.Resources[g.Resource].Name.ToLowerInvariant())
            .Replace("{target}", g.Faction == null ? "" : sim.Faction(g.Faction)!.Name).Replace("{amount}", Text.Number(g.Want));

    /// <summary>a place in reach that isn't ours: empty, or held by someone we don't trade with</summary>
    static string? PlaceWorthHaving(Simulation sim, Faction f, List<Settlement> mine)
    {
        var holders = new Dictionary<string, string>();
        foreach (var s in sim.State.Settlements) holders[s.Node] = s.Faction;
        var reach = mine.SelectMany(s => sim.Graph.Near(s.Node, sim.Rules.RaidRangeHours / 2)).Distinct()
            .Where(n => holders.TryGetValue(n, out var who) ? who != f.Id && sim.Stance(f.Id, who) is "hostile" or "war" : true)
            .OrderBy(n => n, StringComparer.Ordinal).ToList();
        return reach.Count == 0 ? null : sim.Rng.Pick(reach);
    }

    /// <summary>to control: something we make too little of; to hoard: something worth having that isn't eaten</summary>
    static string? ScarceGood(Simulation sim, Faction f, string type)
    {
        var goods = sim.Pack.Resources.Where(r => type == "hoard" ? r.Essential != true && r.Id != sim.Pack.Currency : r.Id != sim.Pack.Currency && sim.State.Settlements.Any(s => Makes(sim, s.Kind, r.Id) > 0)).ToList();
        return goods.Count == 0 ? null : sim.Rng.Pick(goods).Id;
    }

    static string? WhoHurtUs(Simulation sim, Faction f, List<Settlement> mine)
    {
        for (var i = sim.State.Incidents.Count - 1; i >= 0; i--)
        {
            var x = sim.State.Incidents[i];
            if (x.Actor != f.Id || x.Reason is not ("raided" or "drove us from our home")) continue;
            if (sim.Faction(x.Target) is not { IsAlive: true }) continue;
            var theirs = sim.SettlementsOf(x.Target);
            if (mine.Any(m => theirs.Any(t => sim.Graph.Hours(m.Node, t.Node) <= sim.Rules.RaidRangeHours))) return x.Target;
        }
        return null;
    }

    // ───────────────────────────────────────────────────────── progress

    /// <summary>update Have and Progress</summary>
    static void Measure(Simulation sim, Faction f, Goal g, bool dayPassed)
    {
        switch (g.Type)
        {
            case "hold":
                if (!dayPassed) break;
                g.Have = sim.State.Settlements.Any(s => s.Node == g.Node && s.Faction == f.Id) ? g.Have + 1 : 0;
                break;
            case "control":
                double all = 0, ours = 0;
                foreach (var s in sim.State.Settlements)
                {
                    var n = s.Population * Makes(sim, s.Kind, g.Resource);
                    all += n; if (s.Faction == f.Id) ours += n;
                }
                g.Have = all > 0 ? ours / all : 0;
                break;
            case "revenge":
                // if they are gone, however that came about, the debt is paid
                if (sim.Faction(g.Faction!) is not { IsAlive: true }) g.Have = Math.Max(g.Have, g.Want);
                break;
            case "expand": g.Have = sim.SettlementsOf(f.Id).Count; break;
            case "peace":
                var quiet = g.Since;
                foreach (var s in sim.State.Settlements) if (s.Faction == f.Id) quiet = Math.Max(quiet, s.LastRaided);
                g.Have = Math.Floor((sim.State.Hour - quiet) / 24);
                break;
            case "hoard":
                double have = 0, people = 0;
                foreach (var s in sim.State.Settlements) if (s.Faction == f.Id) { have += s.Get(g.Resource!); people += s.Population; }
                g.Have = people > 0 ? Text.Round(have / people * 100) / 100 : 0;
                break;
        }
        g.Progress = Math.Max(0, Math.Min(1, g.Have / g.Want));
    }
}
