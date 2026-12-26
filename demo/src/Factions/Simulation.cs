using SaltAndTimber.Systems;

namespace SaltAndTimber;

/// <summary>
/// Owns a <see cref="SimState"/> and advances it hour by hour.
/// <code>
///   var sim = Simulation.Create(pack, scenario);
///   sim.On("raid.result", e => Console.WriteLine(e.Text));
///   sim.Advance(24);                    // one day passes
///   var save = sim.Save();              // plain JSON-ready state
///   var again = Simulation.Load(pack, save);
/// </code>
/// Every five minutes: groups move. Every hour: jobs. Each day (at midnight): economy, diplomacy, trade, raids, random events,
/// people, player-reputation drift. Systems are plain static functions over the simulation.
/// </summary>
public sealed class Simulation
{
    public readonly ThemePack Pack;
    public readonly Rules Rules;
    public readonly SimState State;
    /// <summary>every route by land and sea, in the hours it takes without a vehicle</summary>
    public readonly Graph Graph;
    public Rng Rng;
    /// <summary>the routes of somebody without a boat</summary>
    public readonly Graph Land;
    /// <summary>the route network per vehicle, worked out when first needed (Systems/Travel.cs)</summary>
    internal readonly Dictionary<string, Graph> RoadsFor = [];

    public readonly Dictionary<string, ResourceDef> Resources = [];
    public readonly Dictionary<string, TraitDef> Traits = [];
    public readonly Dictionary<string, SettlementKindDef> Kinds = [];
    readonly Dictionary<string, List<Action<SimEvent>>> listeners = [];

    Simulation(ThemePack pack, SimState state)
    {
        Pack = pack;
        Rules = new Rules().Apply(pack.Rules).Apply(state.Scenario.Rules);
        State = state;
        Graph = new Graph(state.Scenario.Nodes, state.Scenario.Edges, e => e.Km / Rules.KmPerHour(e.Road == "sea" ? Rules.FerrySpeed : Rules.WalkSpeed));
        Land = new Graph(state.Scenario.Nodes, state.Scenario.Edges.Where(e => e.Road != "sea"), e => e.Km / Rules.KmPerHour(Rules.WalkSpeed));
        Rng = new Rng(state.Rng);
        foreach (var r in pack.Resources) Resources[r.Id] = r;
        foreach (var t in pack.Traits) Traits[t.Id] = t;
        foreach (var k in pack.SettlementKinds) Kinds[k.Id] = k;
    }

    /// <summary>a fresh world from a scenario; throws if the scenario doesn't fit the pack</summary>
    public static Simulation Create(ThemePack pack, Scenario scenario)
    {
        var problems = Validate.Scenario(pack, scenario);
        if (problems.Errors.Count > 0) throw new ArgumentException("invalid scenario:\n" + string.Join("\n", problems.Errors));
        var sc = Json.Clone(scenario);
        var rest = Json.Clone(scenario);
        rest.Factions = null; rest.Settlements = null; rest.Relations = null;
        var state = new SimState
        {
            Scenario = rest,
            Step = (long)((sc.StartHour ?? 0) * StepsPerHour),
            Rng = new Rng(sc.Seed).State,
            NextId = 1,
            Factions = (sc.Factions ?? []).Select(f =>
            {
                f.Behaviour = new Behaviour { Aggression = f.Behaviour?.Aggression ?? 0.3, Trade = f.Behaviour?.Trade ?? 0.5, Expansion = f.Behaviour?.Expansion ?? 0.3 };
                f.Wealth ??= 0;
                f.Stats = new FactionStats();
                f.Alive = true;
                return f;
            }).ToList(),
            Settlements = (sc.Settlements ?? []).Select(s => { s.PopAcc = 0; s.Shortage = []; s.LastRaided = -1e9; s.People = []; return s; }).ToList(),
        };
        var sim = new Simulation(pack, state);
        People.SeedPeople(sim);
        var fs = state.Factions;
        for (var i = 0; i < fs.Count; i++) for (var j = i + 1; j < fs.Count; j++)
            state.Relations[SimState.RelKey(fs[i].Id, fs[j].Id)] = sim.Baseline(fs[i], fs[j]);
        foreach (var r in sc.Relations ?? []) state.Relations[SimState.RelKey(r.A, r.B)] = r.Value;
        foreach (var k in state.Relations.Keys.ToList()) state.Stances[k] = Diplomacy.StanceFor(sim, k, "neutral", true);
        foreach (var s in state.Settlements)
            if (!(s.Defense is > 0 or < 0)) s.Defense = Text.Round(s.Population * (sim.Kinds.TryGetValue(s.Kind, out var kd) ? kd.Defense ?? 1 : 1) * sim.Fighters(s));
        Travel.Seed(sim);
        return sim;
    }

    public static Simulation Load(ThemePack pack, string saveJson) => Load(pack, Json.Read<SimState>(saveJson));

    public static Simulation Load(ThemePack pack, SimState save)
    {
        var state = Json.Clone(save);
        if (state.Format != "salt-and-timber-state") throw new ArgumentException("not a save of this game");
        var sim = new Simulation(pack, state);
        People.SeedPeople(sim);
        Travel.Seed(sim);
        return sim;
    }

    /// <summary>a deep copy of the state, ready to serialise</summary>
    public SimState Save() { State.Rng = Rng.State; return Json.Clone(State); }
    public string SaveJson() { State.Rng = Rng.State; return Json.Write(State); }

    // ───────────────────────────────────────────────────────── time

    public double Hour => State.Hour;
    public double Day => Math.Floor(State.Hour / 24);

    /// <summary>
    /// The world moves in steps of five minutes, 12.5 seconds for a player when a day takes an hour. In that time a longship makes a hundred metres.
    /// </summary>
    public const int StepsPerHour = 12;

    public void Advance(double hours)
    {
        for (long i = (long)Math.Round(hours * StepsPerHour); i > 0; i--) Step();
    }

    /// <summary>five minutes pass</summary>
    public void Step()
    {
        State.Step++;
        Groups.MoveGroups(this);
        if (State.Step % StepsPerHour != 0) return;
        Jobs.Tick(this);
        if (State.Step % (24 * StepsPerHour) == 0)
        {
            Economy.Run(this);
            Diplomacy.Run(this);
            Goals.Run(this);
            Travel.Run(this);
            Groups.PlanCaravans(this);
            Groups.PlanRaids(this);
            Founding.Run(this);
            Events.Run(this);
            People.Run(this);
            Player.DriftRep(this);
            Jobs.Post(this);
            Chronicle.PruneTraces(this);
            PruneIncidents();
        }
        if (Rules.PatrolEveryHours > 0 && State.Hour % Rules.PatrolEveryHours == 0) Groups.PlanPatrols(this);
    }

    // ───────────────────────────────────────────────────────── lookups

    // where each id was last seen in its list: checked on every use, so the lists can change freely
    readonly Dictionary<string, int> factionAt = [], settlementAt = [];

    public Faction? Faction(string id)
    {
        var l = State.Factions;
        if (factionAt.TryGetValue(id, out var i) && i < l.Count && l[i].Id == id) return l[i];
        i = l.FindIndex(f => f.Id == id);
        if (i < 0) return null;
        factionAt[id] = i;
        return l[i];
    }

    public Settlement? Settlement(string id)
    {
        var l = State.Settlements;
        if (settlementAt.TryGetValue(id, out var i) && i < l.Count && l[i].Id == id) return l[i];
        i = l.FindIndex(s => s.Id == id);
        if (i < 0) return null;
        settlementAt[id] = i;
        return l[i];
    }

    public List<Settlement> SettlementsOf(string faction) => State.Settlements.Where(s => s.Faction == faction).ToList();
    public List<Settlement> SettlementsAt(string node) => State.Settlements.Where(s => s.Node == node).ToList();

    public double Relation(string a, string b) => a == b ? 100 : State.Relations.TryGetValue(SimState.RelKey(a, b), out var v) ? v : 0;
    public string Stance(string a, string b) => a == b ? "alliance" : State.Stances.TryGetValue(SimState.RelKey(a, b), out var s) ? s : "neutral";

    /// <summary>factions that will shoot each other's people on sight</summary>
    public bool AtWar(string a, string b) { var s = Stance(a, b); return s == "war" || (s == "hostile" && (IsMonstrous(a) || IsMonstrous(b))); }

    public bool CanTrade(string a, string b)
    {
        if (a == b) return true;
        if (IsMonstrous(a) || IsMonstrous(b)) return false;
        var s = Stance(a, b);
        return s != "war" && s != "hostile";
    }

    public bool IsMonstrous(string id) => Faction(id)?.IsMonstrous ?? false;

    // ───────────────────────────────────────────────────────── level of detail

    /// <summary>
    /// Which places the game is simulating in detail (where players are). Raids reaching a focused
    /// place wait for the game ("raid.arrive" → <see cref="Groups.ResolveRaid"/>) instead of dice.
    /// </summary>
    public void SetFocus(IEnumerable<string> nodes) => State.Focus = nodes.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
    public bool IsFocused(string node) => State.Focus.Contains(node);

    /// <summary>opinion two factions "naturally" have of each other, from their traits alone</summary>
    public double Baseline(Faction a, Faction b)
    {
        if (a.IsMonstrous || b.IsMonstrous) return -100;
        double v = 0;
        foreach (var (x, y) in new[] { (a, b), (b, a) })
            foreach (var t in x.Traits)
            {
                if (!Traits.TryGetValue(t, out var def)) continue;
                foreach (var u in y.Traits) v += (def.Opinions != null && def.Opinions.TryGetValue(u, out var o) ? o : 0) / 2;
                if ((def.Kinship is > 0 or < 0) && y.Traits.Contains(t)) v += def.Kinship!.Value / 2;
            }
        return Math.Max(-100, Math.Min(100, v));
    }

    /// <summary>behaviour after traits are applied, clamped 0 … 1</summary>
    public (double Aggression, double Trade, double Expansion) Behaviour(Faction f)
    {
        double ag = f.Behaviour?.Aggression ?? 0, tr = f.Behaviour?.Trade ?? 0, ex = f.Behaviour?.Expansion ?? 0;
        foreach (var t in f.Traits)
        {
            if (!Traits.TryGetValue(t, out var d)) continue;
            ag += d.Aggression ?? 0; tr += d.Trade ?? 0; ex += d.Expansion ?? 0;
        }
        static double C(double x) => Math.Max(0, Math.Min(1, x));
        return (C(ag), C(tr), C(ex));
    }

    // ───────────────────────────────────────────────────────── economy queries

    /// <summary>units per day the settlement eats or uses of a resource</summary>
    public double DailyNeed(Settlement s, string res)
    {
        if (IsMonstrous(s.Faction)) return 0;
        return s.Population * (Resources.TryGetValue(res, out var d) ? d.PerCapitaDaily ?? 0 : 0);
    }

    /// <summary>share of the people here who can fight</summary>
    public double Fighters(Settlement s) => Kinds.TryGetValue(s.Kind, out var k) && k.Fighters is double share ? share : Rules.FightShare;

    /// <summary>what the settlement thinks one unit is worth right now, in currency</summary>
    public double Price(Settlement s, string res)
    {
        if (!Resources.TryGetValue(res, out var def)) return 0;
        if (res == Pack.Currency) return 1;
        var need = DailyNeed(s, res);
        var want = need > 0 ? need * Rules.ReserveDays : Math.Max(2, s.Population * 0.1);
        var have = s.Get(res);
        var ratio = (want + 3) / (have + 3);
        var f = Math.Pow(ratio, Rules.PriceElasticity);
        return def.BasePrice * Math.Max(Rules.PriceMin, Math.Min(Rules.PriceMax, f));
    }

    /// <summary>spare units beyond the settlement's reserve</summary>
    public double Surplus(Settlement s, string res)
    {
        var keep = DailyNeed(s, res) * Rules.ReserveDays;
        var nominal = DailyNeed(s, res) > 0 ? 0 : Math.Max(2, s.Population * 0.1);
        return Math.Max(0, Math.Floor(s.Get(res) - keep - nominal));
    }

    // ───────────────────────────────────────────────────────── mutation helpers

    public string NewId(string prefix) => $"{prefix}{Text.Number(State.NextId++)}";

    public void AddStock(Settlement s, string res, double amount) => s.Stock[res] = Math.Max(0, s.Get(res) + amount);

    /// <summary>remember a deed; it moves opinion now and fades over time</summary>
    public void Incident(string actor, string target, double amount, string reason)
    {
        if (actor == target) return;
        State.Incidents.Add(new Incident { Hour = State.Hour, Actor = actor, Target = target, Amount = amount, Reason = reason });
        var k = SimState.RelKey(actor, target);
        State.Relations[k] = Math.Max(-100, Math.Min(100, (State.Relations.TryGetValue(k, out var v) ? v : 0) + amount));
    }

    /// <summary>sum of remembered deeds between two factions, faded by age</summary>
    public double Memory(string a, string b) =>
        Faded(State.Incidents.Where(i => (i.Actor == a && i.Target == b) || (i.Actor == b && i.Target == a)));

    /// <summary>the same for incidents already known to be between the two</summary>
    internal double Faded(IEnumerable<Incident> between)
    {
        var half = Rules.IncidentHalfLifeDays * 24;
        double v = 0;
        foreach (var i in between) v += i.Amount * Math.Pow(0.5, (State.Hour - i.Hour) / half);
        return Math.Max(-60, Math.Min(40, v));
    }

    void PruneIncidents()
    {
        var half = Rules.IncidentHalfLifeDays * 24;
        State.Incidents = State.Incidents.Where(i => Math.Abs(i.Amount) * Math.Pow(0.5, (State.Hour - i.Hour) / half) > 0.5).ToList();
    }

    // ───────────────────────────────────────────────────────── events

    /// <summary>listen to one event type, or "*" for all; returns a function that stops listening</summary>
    public Action On(string type, Action<SimEvent> fn)
    {
        if (!listeners.TryGetValue(type, out var list)) listeners[type] = list = [];
        list.Add(fn);
        return () => list.Remove(fn);
    }

    /// <summary>"Lipowo drove off The Northmen" reads better without the capital</summary>
    static readonly System.Text.RegularExpressions.Regex InSentence = new(@"(?<=[\p{L}\p{N},;:)] )The ");

    public void Emit(string type, string text, SimEvent? extra = null)
    {
        var e = extra ?? new SimEvent();
        e.Hour = State.Hour; e.Type = type; e.Text = InSentence.Replace(text, "the ");
        State.Log.Add(e);
        SaltAndTimber.Chronicle.Record(this, e);
        if (State.Log.Count > Rules.LogLimit) State.Log.RemoveRange(0, State.Log.Count - (int)Rules.LogLimit);
        foreach (var fn in listeners.TryGetValue(type, out var l) ? l.ToList() : []) fn(e);
        foreach (var fn in listeners.TryGetValue("*", out var all) ? all.ToList() : []) fn(e);
    }
}
