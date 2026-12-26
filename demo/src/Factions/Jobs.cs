namespace SaltAndTimber.Systems;

/// <summary>
/// Work for players, made from what is really going on:
///   supply    the settlement is running out of something: bring it;
///   delivery  a friendly settlement needs what this one has to spare: carry it there (or just a parcel);
///   escort    traders wait at the gate for somebody to walk with them;
///   revenge   they were raided, or are at war: kill some of the ones who did it.
/// Jobs wait at their settlement (<see cref="At"/>) until somebody takes them (<see cref="Take"/>) or they run out.
/// The pay is put aside from the settlement's own money when the job is taken, so it is always there. A finished
/// job pays and raises reputation; one that fails or runs out gives the money back and costs some.
///
/// Whoever takes one is called by a name of the game's choosing: anything that stays the same when they join again.
/// The player's bag and purse belong to the game: <see cref="Result.Pay"/>, <see cref="Result.Gives"/> and
/// <see cref="Result.Takes"/> say what to move. The settlement's side is done here.
/// </summary>
public static class Jobs
{
    /// <summary>
    /// How a command went. Error says why not (nothing changed then). Pay: money for the player. Gives: goods the
    /// player gets to carry. Takes: goods the player hands over.
    /// </summary>
    public sealed record Result(string? Error = null, double Pay = 0, Dictionary<string, double>? Gives = null, Dictionary<string, double>? Takes = null);

    // ───────────────────────────────────────────────────────── looking

    /// <summary>work on offer at a settlement</summary>
    public static List<Job> At(Simulation sim, string settlement) => All(sim).Where(j => !j.Taken && j.Settlement == settlement).ToList();

    /// <summary>jobs a player has taken and not finished</summary>
    public static List<Job> Of(Simulation sim, string player) => All(sim).Where(j => j.Player == player).ToList();

    public static Job? Find(Simulation sim, string id) => sim.State.Jobs?.Find(j => j.Id == id);

    static List<Job> All(Simulation sim) => sim.State.Jobs ?? [];

    // ───────────────────────────────────────────────────────── taking and finishing

    /// <summary>the player takes a job: the pay is put aside, a delivery's goods are handed over, waiting traders set off</summary>
    public static Result Take(Simulation sim, string player, string id)
    {
        if (Find(sim, id) is not { } j || sim.Settlement(j.Settlement) is not { } s) return new("that job is gone");
        if (j.Taken) return new(j.Player == player ? "you already have that job" : "somebody else has that job");
        if (Player.HostileTo(sim, player, j.Faction)) return new("they will not work with you");
        Dictionary<string, double>? gives = null;
        if (j.Kind == "delivery" && j.Resource != null)
        {
            if (s.Get(j.Resource) < j.Amount) return new("they no longer have the goods");
            sim.AddStock(s, j.Resource, -j.Amount);
            gives = new() { [j.Resource] = j.Amount };
        }
        if (j.Kind == "escort")
        {
            if (sim.State.Groups.Find(g => g.Id == j.Group) is not { } g) return new("they left without you");
            g.WantsEscort = null;
            Groups.SetOff(sim, g);
        }
        j.Reward = Math.Min(j.Reward, Math.Floor(s.Get(sim.Pack.Currency)));
        sim.AddStock(s, sim.Pack.Currency, -j.Reward);
        j.Player = player;
        sim.Emit("job.taken", $"You took a job at {s.Name}. {j.Text}", About(j));
        return new(Gives: gives);
    }

    /// <summary>can the player hand this job in, and if not, why? (At which settlement: <see cref="HandInAt"/>)</summary>
    public static string? Missing(string player, Job j) => j.Player != player ? "you have not taken that job" : j.Kind switch
    {
        "escort" => "they have not arrived yet",
        "revenge" => j.Progress >= j.Amount ? null : $"{Text.Number(j.Amount - j.Progress)} more to go",
        _ => null,
    };

    /// <summary>the settlement where a job is handed in</summary>
    public static string HandInAt(Job j) => j.Kind == "delivery" ? j.Target! : j.Settlement;

    /// <summary>
    /// The player hands a job in. The game checks first that the player is at <see cref="HandInAt"/> and has the
    /// goods of a supply or delivery job; it takes <see cref="Result.Takes"/> and gives <see cref="Result.Pay"/>.
    /// Escorts finish by themselves when the group arrives ("job.done", Data "pay").
    /// </summary>
    public static Result Complete(Simulation sim, string player, string id)
    {
        if (Find(sim, id) is not { } j) return new("that job is gone");
        return Missing(player, j) is { } why ? new(why) : Done(sim, j);
    }

    static Result Done(Simulation sim, Job j)
    {
        Dictionary<string, double>? takes = null;
        if (j.Kind is "supply" or "delivery" && j.Resource != null)
        {
            takes = new() { [j.Resource] = j.Amount };
            if (sim.Settlement(HandInAt(j)) is { } to) sim.AddStock(to, j.Resource, j.Amount);
        }
        Drop(sim, j);
        Player.Deed(sim, j.Player!, j.Faction, j.Rep, "did a job for them", "charity");
        if (j.Kind == "delivery" && sim.Settlement(j.Target!) is { } t && t.Faction != j.Faction) Player.Deed(sim, j.Player!, t.Faction, j.Rep / 2, "brought a delivery");
        var e = About(j);
        e.Data!["pay"] = j.Reward;
        sim.Emit("job.done", $"Job done: {j.Text}", e);
        return new(Pay: j.Reward, Takes: takes);
    }

    /// <summary>a player gives up a job of their own</summary>
    public static Result GiveUp(Simulation sim, string player, string id)
    {
        if (Find(sim, id)?.Player != player) return new("you have not taken that job");
        Fail(sim, id);
        return new();
    }

    /// <summary>a job can't be done any more, or was given up (the traders were left alone, say)</summary>
    public static void Fail(Simulation sim, string id, string why = "gave up")
    {
        if (Find(sim, id) is not { Taken: true } j) return;
        Refund(sim, j);
        Drop(sim, j);
        // keeping the goods is worse than not showing up
        var kept = j.Kind == "delivery" && j.Resource != null;
        Player.Deed(sim, j.Player!, j.Faction, kept ? -j.Rep : -j.Rep / 3, kept ? "walked off with their goods" : "let them down", kept ? "theft" : null);
        var e = About(j);
        e.Data!["why"] = why;
        sim.Emit("job.failed", $"Job failed ({why}): {j.Text}", e);
    }

    static void Drop(Simulation sim, Job j) { j.Closed = true; sim.State.Jobs!.Remove(j); }

    static void Refund(Simulation sim, Job j)
    {
        if (j.Taken && sim.Settlement(j.Settlement) is { } s) sim.AddStock(s, sim.Pack.Currency, j.Reward);
    }

    static SimEvent About(Job j) => new() { Player = j.Player, Settlement = j.Settlement, Group = j.Group, Factions = [j.Faction], Data = new() { ["job"] = j.Id, ["kind"] = j.Kind } };

    // ───────────────────────────────────────────────────────── what the world reports

    /// <summary>
    /// Players killed people of a faction together: their revenge jobs count them. The engine calls this itself for
    /// Groups.ResolveGroup (byPlayers), Groups.ResolveRaid (Players) and Player.Assault; a game calls it only for
    /// fights it never reported through those.
    /// </summary>
    public static void Killed(Simulation sim, IReadOnlyCollection<string> players, string faction, double n)
    {
        if (n <= 0) return;
        foreach (var j in All(sim)) if (j.Taken && players.Contains(j.Player!) && j.Kind == "revenge" && j.Target == faction) j.Progress = Math.Min(j.Amount, j.Progress + n);
    }

    /// <summary>traders reached the place they were going</summary>
    internal static void Arrived(Simulation sim, Group g)
    {
        if (All(sim).Find(j => j.Kind == "escort" && j.Group == g.Id) is not { } j) return;
        if (j.Taken) Done(sim, j); else Drop(sim, j);
    }

    /// <summary>every hour: what ran out, what can't be done any more</summary>
    public static void Tick(Simulation sim)
    {
        if (sim.State.Jobs is not { Count: > 0 } jobs) return;
        var groups = jobs.Any(j => j.Kind == "escort") ? sim.State.Groups.ToDictionary(g => g.Id) : [];
        foreach (var j in jobs.ToList())
        {
            if (j.Closed) continue; // a listener dealt with it meanwhile
            var gone = sim.Settlement(j.Settlement) is not { } s || s.Faction != j.Faction   // nobody left who asked for it
                || (j.Kind is "delivery" or "escort" && sim.Settlement(j.Target!) == null);
            if (gone)
            {
                Refund(sim, j);
                Drop(sim, j);
                if (j.Taken) sim.Emit("job.cancelled", $"Nobody is waiting for this any more: {j.Text}", About(j));
            }
            else if (j.Kind == "escort" && !j.Taken && groups.GetValueOrDefault(j.Group!)?.WantsEscort != true) Drop(sim, j); // they left without company
            else if (j.Kind == "escort" && !groups.ContainsKey(j.Group!))
            {
                Fail(sim, j.Id, "they never arrived");
            }
            else if (j.Kind == "revenge" && j.Taken && j.Progress < j.Amount && sim.Faction(j.Target!) is not { IsAlive: true }) j.Progress = j.Amount; // no more of them anywhere
            else if (sim.State.Hour >= j.Expires)
            {
                if (j.Taken) Fail(sim, j.Id, "too late"); else Drop(sim, j);
            }
        }
    }

    // ───────────────────────────────────────────────────────── posting

    /// <summary>daily: settlements put up new work</summary>
    public static void Post(Simulation sim)
    {
        var R = sim.Rules;
        var open = new Dictionary<string, List<Job>>();
        foreach (var j in sim.State.Jobs ??= [])
        {
            if (!open.TryGetValue(j.Settlement, out var l)) open[j.Settlement] = l = [];
            l.Add(j);
        }
        var waiting = new Dictionary<string, Group>();
        foreach (var g in sim.State.Groups) if (g.WantsEscort == true && g.WaitUntil > sim.State.Hour) waiting.TryAdd(g.From, g);
        foreach (var s in sim.State.Settlements)
        {
            var f = sim.Faction(s.Faction);
            if (f == null || f.IsMonstrous) continue;
            var mine = open.GetValueOrDefault(s.Id) ?? [];
            bool Has(string kind) => mine.Any(j => j.Kind == kind);
            void Add(Job? j) { if (j != null) { sim.State.Jobs!.Add(j); mine.Add(j); } }
            bool Room() => mine.Count < R.JobsPerSettlement;

            if (Room() && !Has("supply")) Add(Supply(sim, s));
            if (Room() && !Has("escort") && waiting.TryGetValue(s.Id, out var g)) Add(Escort(sim, s, g));
            if (Room() && !Has("revenge") && sim.Rng.Chance(R.JobChanceDaily)) Add(Revenge(sim, s));
            if (Room() && !Has("delivery") && sim.Rng.Chance(R.JobChanceDaily)) Add(Delivery(sim, s));
        }
    }

    /// <summary>bring what they are shortest of</summary>
    static Job? Supply(Simulation sim, Settlement s)
    {
        string? worst = null; double days = 4, need = 0;
        foreach (var r in sim.Pack.Resources)
        {
            var n = sim.DailyNeed(s, r.Id);
            if (n <= 0) continue;
            var d = s.Get(r.Id) / n;
            if (d < days) { days = d; worst = r.Id; need = n; }
        }
        if (worst == null) return null;
        // a load somebody can carry, and never more than they would use in a few days
        var amount = Math.Min(sim.Rng.Int(4, 10), Math.Max(1, Math.Ceiling(need * 6)));
        return New(sim, s, "supply", amount, amount * sim.Price(s, worst) * 1.4, 6, 3, j => j.Resource = worst);
    }

    /// <summary>carry goods to a friend who is short of them, or a parcel if nobody is</summary>
    static Job? Delivery(Simulation sim, Settlement s)
    {
        var friends = sim.State.Settlements.Where(t => !ReferenceEquals(t, s) && sim.Graph.Hours(s.Node, t.Node) <= sim.Rules.JobRangeHours
            && (t.Faction == s.Faction || sim.Stance(s.Faction, t.Faction) is "alliance" or "trade")).ToList();
        if (friends.Count == 0) return null;
        Settlement? to = null; string? res = null; var days = 3.0;
        var spare = sim.Pack.Resources.Where(r => sim.Surplus(s, r.Id) >= 5).ToList();
        foreach (var t in friends)
            foreach (var r in spare)
            {
                var n = sim.DailyNeed(t, r.Id);
                if (n <= 0) continue;
                var d = t.Get(r.Id) / n;
                if (d < days) { days = d; to = t; res = r.Id; }
            }
        to ??= sim.Rng.Pick(friends);
        var amount = res == null ? 1 : Math.Min(sim.Surplus(s, res), sim.Rng.Int(5, 12));
        var hours = sim.Graph.Hours(s.Node, to.Node);
        return New(sim, s, "delivery", amount, 12 + hours / 3, 5, 3 + hours / 12, j => { j.Target = to.Id; j.Resource = res; });
    }

    /// <summary>kill some of those who raided them, or of those they are at war with</summary>
    static Job? Revenge(Simulation sim, Settlement s)
    {
        string? who = null;
        if (sim.State.Hour - s.LastRaided < 24 * 14)
            who = sim.State.Incidents.LastOrDefault(i => i.Actor == s.Faction && i.Reason == "raided" && sim.Faction(i.Target) is { IsAlive: true })?.Target;
        if (who == null)
        {
            var near = sim.State.Settlements.Where(t => sim.Graph.Hours(s.Node, t.Node) <= sim.Rules.JobRangeHours && sim.AtWar(s.Faction, t.Faction)).Select(t => t.Faction).Distinct().ToList();
            if (near.Count == 0) return null;
            who = sim.Rng.Pick(near);
        }
        var monsters = sim.IsMonstrous(who);
        var n = monsters ? sim.Rng.Int(4, 8) : sim.Rng.Int(2, 4);
        return New(sim, s, "revenge", n, n * (monsters ? 8 : 15), 8, 6, j => j.Target = who);
    }

    /// <summary>walk with traders who are waiting for company</summary>
    static Job? Escort(Simulation sim, Settlement s, Group g)
    {
        var hours = Travel.HoursLeft(sim, g);
        return New(sim, s, "escort", 1, 10 + hours / 3 + g.Cargo.Sum(c => c.Value * (sim.Resources.TryGetValue(c.Key, out var r) ? r.BasePrice : 0)) * 0.1, 7, 3 + hours / 12, j => { j.Group = g.Id; j.Target = g.To; });
    }

    /// <summary>a job they can pay for: at most a quarter of what's in the chest, and no job without pay</summary>
    static Job? New(Simulation sim, Settlement s, string kind, double amount, double reward, double rep, double days, Action<Job> details)
    {
        reward = Math.Min(Text.Round(reward), Math.Floor(s.Get(sim.Pack.Currency) / 4));
        if (reward < 1) return null;
        var j = new Job
        {
            Id = sim.NewId("j"), Kind = kind, Settlement = s.Id, Faction = s.Faction, Amount = amount, Reward = reward, Rep = rep,
            Posted = sim.State.Hour, Expires = sim.State.Hour + Math.Ceiling(days * 24),
        };
        details(j);
        // a parcel is a delivery of nothing in particular
        var key = kind == "delivery" && j.Resource == null ? "parcel" : kind;
        var text = sim.Pack.Jobs != null && sim.Pack.Jobs.TryGetValue(key, out var own) ? own : DefaultTexts[key];
        j.Text = text.Replace("{settlement}", s.Name).Replace("{amount}", Text.Number(amount))
            .Replace("{resource}", j.Resource != null && sim.Resources.TryGetValue(j.Resource, out var rd) ? rd.Name.ToLowerInvariant() : "")
            .Replace("{target}", (kind == "revenge" ? sim.Faction(j.Target!)?.Name : sim.Settlement(j.Target ?? "")?.Name) ?? "");
        return j;
    }

    static readonly Dictionary<string, string> DefaultTexts = new()
    {
        ["supply"] = "Bring {amount} {resource} to {settlement}. They are running out.",
        ["delivery"] = "Carry {amount} {resource} from {settlement} to {target}.",
        ["parcel"] = "Carry a sealed parcel from {settlement} to {target}.",
        ["escort"] = "See the traders of {settlement} safely to {target}.",
        ["revenge"] = "Kill {amount} of {target} for {settlement}.",
    };
}
