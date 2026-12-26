namespace SaltAndTimber.Systems;

/// <summary>
/// Things that travel: traders, raids and their trips home. Planning runs daily, movement in small steps. A group walks its path node to node; dangerous nodes may cost it people or cargo.
/// Games find groups in State.Groups and report fights through <see cref="ResolveGroup"/> and
/// <see cref="ResolveRaid"/>.
/// </summary>
public static class Groups
{
    /// <summary>what a defeated vegetable turns into</summary>
    const string Food = "food";

    // ───────────────────────────────────────────────────────── caravans

    /// <summary>
    /// Prices, spare goods and who trades with whom, remembered while one night's plans are made (every settlement
    /// looks at every other). A settlement's line is forgotten when its stock changes.
    /// </summary>
    sealed class Market(Simulation sim)
    {
        readonly Dictionary<Settlement, (double[] Price, double[] Spare)> lines = [];
        readonly Dictionary<(string, string), bool> trades = [];
        readonly List<ResourceDef> goods = sim.Pack.Resources;

        (double[] Price, double[] Spare) Line(Settlement s)
        {
            if (lines.TryGetValue(s, out var l)) return l;
            l = (new double[goods.Count], new double[goods.Count]);
            for (var i = 0; i < goods.Count; i++) { l.Price[i] = sim.Price(s, goods[i].Id); l.Spare[i] = sim.Surplus(s, goods[i].Id); }
            return lines[s] = l;
        }
        public double[] Prices(Settlement s) => Line(s).Price;
        public double[] Spare(Settlement s) => Line(s).Spare;
        public void Forget(Settlement s) => lines.Remove(s);
        public bool CanTrade(string a, string b)
        {
            if (!trades.TryGetValue((a, b), out var v)) trades[(a, b)] = v = sim.CanTrade(a, b);
            return v;
        }
    }

    /// <summary>settlements that already have a group of this kind out (a settlement plans once, for itself)</summary>
    static HashSet<string> Out(Simulation sim, string kind) => sim.State.Groups.Where(g => g.Kind == kind).Select(g => g.From).ToHashSet();

    public static void PlanCaravans(Simulation sim)
    {
        var R = sim.Rules;
        var market = new Market(sim);
        var away = Out(sim, "caravan");
        var goods = sim.Pack.Resources;
        foreach (var s in sim.State.Settlements)
        {
            var f = sim.Faction(s.Faction);
            if (f == null || f.IsMonstrous) continue;
            if (away.Contains(s.Id)) continue; // one at a time
            var b = sim.Behaviour(f);
            // the hungrier the settlement, the more likely it sends traders
            var want = MostWanted(sim, s);
            var urgency = want != null ? 0.5 : 0;
            var steer = Goals.Steering(sim, s.Faction);
            if (!sim.Rng.Chance((0.02 + b.Trade * R.TradeUrge) * steer.Trade + urgency)) continue;
            // nothing is urgent: traders look for what the faction is hoarding
            if (want == null && Goals.Of(sim, s.Faction) is { Type: "hoard" } hoard) want = hoard.Resource;

            var guards = Math.Max(1, Text.Round(Math.Min(s.Population * 0.06, 6)));
            var rides = Travel.Rides(sim, s, guards, "caravan");

            Settlement? bestT = null; double bestScore = 0; string? bestRes = null; Travel.Ride? by = null;
            var wi = want == null ? -1 : goods.FindIndex(r => r.Id == want);
            double[] ourPrice = market.Prices(s), ourSpare = market.Spare(s);
            foreach (var t in sim.State.Settlements)
            {
                if (ReferenceEquals(t, s) || !market.CanTrade(s.Faction, t.Faction)) continue;
                var (ride, h) = Travel.Reach(sim, rides, s.Node, t.Node);
                if (!double.IsFinite(h) || h > R.CaravanRangeHours) continue;
                double score = 0; string? res = null;
                if (wi >= 0) { var sp = market.Spare(t)[wi]; if (sp > 0) { score = sp * ourPrice[wi]; res = want; } }
                // otherwise: sell what we have the most of where it is worth more
                if (res == null)
                {
                    var theirPrice = market.Prices(t);
                    for (var i = 0; i < goods.Count; i++)
                    {
                        if (goods[i].Id == sim.Pack.Currency) continue;
                        var gain = (theirPrice[i] - ourPrice[i]) * Math.Min(ourSpare[i], 20);
                        if (gain > score) { score = gain; res = null; }
                    }
                }
                score /= 1 + h / R.FarHours;
                if (score > 0 && (bestT == null || score > bestScore)) { bestT = t; bestScore = score; bestRes = res; by = ride; }
            }
            if (bestT == null) continue;

            market.Forget(s); // what we pack is gone from here
            // pack goods to pay with: our surpluses, most valuable at the destination first
            var cargo = new Dictionary<string, double>();
            double value = 0;
            var budget = want != null && bestRes != null ? Math.Min(sim.Surplus(bestT, bestRes), R.OrderMax) * sim.Price(bestT, bestRes) : 60;
            var offers = sim.Pack.Resources
                .Select(r => (Id: r.Id, Sp: sim.Surplus(s, r.Id), P: sim.Price(bestT, r.Id)))
                .Where(o => o.Sp > 0 && o.Id != bestRes)
                .ToList();
            offers = [.. offers.OrderByDescending(o => o.P).ThenBy(o => o.Id, StringComparer.Ordinal)];
            var room = by?.Load ?? double.PositiveInfinity; // money weighs nothing
            foreach (var o in offers)
            {
                if (value >= budget) break;
                var n = Math.Min(o.Sp, Math.Ceiling((budget - value) / Math.Max(0.01, o.P)));
                if (o.Id != sim.Pack.Currency) { n = Math.Min(n, room); room -= Math.Max(0, n); }
                if (n <= 0) continue;
                cargo[o.Id] = n; value += n * o.P; sim.AddStock(s, o.Id, -n);
            }
            if (value <= 0) continue;
            var order = bestRes != null ? new Dictionary<string, double> { [bestRes] = Math.Max(1, Math.Floor(value / sim.Price(bestT, bestRes))) } : new Dictionary<string, double>();
            var g2 = Depart(sim, "caravan", s, bestT, guards, cargo, order, by);
            if (g2 == null) { foreach (var (r, n) in cargo) sim.AddStock(s, r, n); continue; }
            f.Stats!.CaravansSent++;
            // they load at dawn; some would like company and wait a little longer for it
            g2.WaitUntil = sim.State.Hour + 6 + sim.Rng.Int(0, 48) / 12.0;
            if (sim.Rng.Chance(R.EscortChance)) { g2.WantsEscort = true; g2.WaitUntil += R.EscortWaitHours; }
        }
    }

    /// <summary>what this settlement needs most, if anything is under its reserve: food for tomorrow comes before salt for next week, and ale comes last</summary>
    static string? MostWanted(Simulation sim, Settlement s)
    {
        string? best = null; var least = double.PositiveInfinity;
        foreach (var r in sim.Pack.Resources)
        {
            var need = sim.DailyNeed(s, r.Id);
            if (!(need is > 0 or < 0)) continue;
            var days = s.Get(r.Id) / need;
            if (days >= sim.Rules.ReserveDays) continue;
            var patience = r.Essential == true ? days : r.Missed == true ? days + 3 : days + 8;
            if (patience < least) { least = patience; best = r.Id; }
        }
        return best;
    }

    // ───────────────────────────────────────────────────────── raids

    public static void PlanRaids(Simulation sim)
    {
        var R = sim.Rules;
        var away = Out(sim, "raid");
        var own = sim.State.Settlements.CountBy(s => s.Faction).ToDictionary();
        var stances = new Dictionary<(string, string), (bool War, bool Hostile)>();
        foreach (var s in sim.State.Settlements)
        {
            var f = sim.Faction(s.Faction);
            if (f == null) continue;
            if (away.Contains(s.Id)) continue;
            var b = sim.Behaviour(f);
            var hungry = s.Shortage.Values.Any(d => d > 0) ? 0.25 : 0;
            if (!sim.Rng.Chance((b.Aggression * R.RaidUrge + hungry * b.Aggression) * Goals.Steering(sim, s.Faction).Raid / (1 + (own[s.Faction] - 1) * 0.4))) continue; // a big realm has more borders to watch
            var fighters = Math.Floor(s.Population * sim.Fighters(s) * 0.6);
            if (fighters < 3) continue;
            var rides = Travel.Rides(sim, s, fighters, "raid");

            var prey = Goals.Steering(sim, s.Faction).Prey == true;
            Settlement? bestT = null; double bestScore = 0; Travel.Ride? by = null;
            foreach (var t in sim.State.Settlements)
            {
                if (t.Faction == s.Faction) continue;
                if (!stances.TryGetValue((s.Faction, t.Faction), out var st)) stances[(s.Faction, t.Faction)] = st = (sim.AtWar(s.Faction, t.Faction), sim.Stance(s.Faction, t.Faction) == "hostile");
                var enemy = st.War || (prey && sim.Stance(s.Faction, t.Faction) != "alliance") || (hungry > 0 && b.Aggression > 0.6 && st.Hostile);
                if (!enemy) continue;
                if (sim.State.Hour - t.LastRaided < R.RaidCooldownHours) continue;
                var (ride, h) = Travel.Reach(sim, rides, s.Node, t.Node);
                if (!double.IsFinite(h) || h > R.RaidRangeHours) continue;
                double loot = 0;
                foreach (var (r, n) in t.Stock) loot += n * (sim.Resources.TryGetValue(r, out var rd) ? rd.BasePrice : 0);
                var odds = fighters / (fighters + t.Defense + 1);
                var score = (loot + 50) * odds * odds / (1 + h / R.FarHours);
                if (Goals.Points(sim, s.Faction, t)) score *= 3;
                if (odds > 0.35 && (bestT == null || score > bestScore)) { bestT = t; bestScore = score; by = ride; }
            }
            if (bestT == null) continue;
            var g = Depart(sim, "raid", s, bestT, fighters, [], null, by);
            if (g == null) continue;
            s.Defense = Math.Max(0, s.Defense - fighters * 0.5); // the war band leaves the walls thinner
            f.Stats!.RaidsLaunched++;
            sim.Emit("raid.depart", $"{f.Name} send a {sim.Pack.Term("raid").ToLowerInvariant()} from {s.Name} toward {bestT.Name}{Travel.How(sim, g)}.", new SimEvent { Settlement = s.Id, Group = g.Id, Factions = [s.Faction, bestT.Faction] });
        }
    }

    // ───────────────────────────────────────────────────────── patrols

    /// <summary>
    /// Fighters walking a loop: out to a place within <see cref="Rules.PatrolRangeHours"/> and home again. They carry
    /// nothing and fight nobody on their own; they are the faction being seen on its roads (what a game shows and the
    /// player meets). Only when <see cref="Rules.PatrolEveryHours"/> is set.
    /// </summary>
    public static void PlanPatrols(Simulation sim)
    {
        var R = sim.Rules;
        var away = Out(sim, "patrol");
        foreach (var s in sim.State.Settlements)
        {
            var f = sim.Faction(s.Faction);
            if (f == null || !f.IsAlive) continue;
            if (away.Contains(s.Id)) continue;
            var fighters = Math.Floor(s.Population * sim.Fighters(s) * 0.3);
            if (fighters < 2) continue;
            var b = sim.Behaviour(f);
            if (!sim.Rng.Chance(Math.Min(1, R.PatrolChance * (0.5 + b.Aggression) * Goals.Steering(sim, s.Faction).Patrol))) continue;
            var size = Math.Min(fighters, 6);
            var ride = Travel.Rides(sim, s, size, "patrol")?[0];
            var roads = ride?.Roads ?? sim.Land;
            var near = roads.Near(s.Node, R.PatrolRangeHours);
            if (near.Count == 0) continue;
            var turn = sim.Rng.Pick(near);
            // half the patrols go and look at the place they want to hold
            if (Goals.Of(sim, s.Faction) is { Type: "hold" } watch && near.Contains(watch.Node!) && sim.Rng.Chance(0.5)) turn = watch.Node!;
            if (ride?.Def != null && Travel.Reach(sim, [ride], s.Node, turn).By == null) { ride = null; roads = sim.Land; }
            var path = roads.Path(s.Node, turn);
            var back = roads.Path(turn, s.Node);
            if (path.Count < 2 || back.Count < 2) continue;
            var g = new Group
            {
                Id = sim.NewId("p"), Kind = "patrol", Faction = s.Faction, From = s.Id, To = s.Id,
                Path = [.. path, .. back.Skip(1)], Leg = 0, Progress = 0, Strength = size, Departed = sim.State.Hour,
            };
            Travel.Board(sim, s, g, ride);
            sim.State.Groups.Add(g);
            sim.Emit("patrol.depart", $"{f.Name} send a {sim.Pack.Term("patrol").ToLowerInvariant()} out of {s.Name}{Travel.How(sim, g)}.", new SimEvent { Settlement = s.Id, Group = g.Id, Factions = [s.Faction] });
        }
    }

    /// <summary>
    /// The game takes a group over (it is near the player, drawn as people walking) or hands it back. While held the
    /// simulation doesn't move it; the game sets <see cref="Group.Leg"/> and <see cref="Group.Progress"/> as it walks.
    /// </summary>
    public static void Hold(Simulation sim, string groupId, bool held)
    {
        var g = sim.State.Groups.Find(x => x.Id == groupId);
        if (g != null) g.Held = held ? true : null;
    }

    // ───────────────────────────────────────────────────────── movement

    static Group? Depart(Simulation sim, string kind, Settlement from, Settlement to, double strength, Dictionary<string, double> cargo, Dictionary<string, double>? order = null, Travel.Ride? by = null)
    {
        var path = (by?.Roads ?? sim.Land).Path(from.Node, to.Node);
        if (path.Count < 1) return null;
        var g = new Group
        {
            Id = sim.NewId(kind[..1]), Kind = kind, Faction = from.Faction, From = from.Id, To = to.Id,
            Path = path, Leg = 0, Progress = 0, Strength = strength, Cargo = cargo, Order = order, Departed = sim.State.Hour,
        };
        Travel.Board(sim, from, g, by);
        sim.State.Groups.Add(g);
        return g;
    }

    /// <summary>done waiting: traders leave home, or start back</summary>
    internal static void SetOff(Simulation sim, Group g)
    {
        g.WaitUntil = null; g.WantsEscort = null;
        if (g.Kind != "caravan" || g.Returning == true || sim.Settlement(g.From) is not { } from || sim.Settlement(g.To) is not { } to) return;
        sim.Emit("caravan.depart", $"{What(sim, g)} leaves {from.Name} for {to.Name}{Travel.How(sim, g)}.", new SimEvent { Settlement = from.Id, Group = g.Id, Factions = [from.Faction, to.Faction] });
    }

    /// <summary>"A wagon train", "A trading ship"</summary>
    static string What(Simulation sim, Group g) => Travel.Of(sim, g)?.Traders ?? $"A {sim.Pack.Term("caravan").ToLowerInvariant()}";

    /// <summary>where a group is right now: two node ids and how far along (0 … 1)</summary>
    public static (string A, string B, double T) Position(Group g) =>
        (g.Path[g.L], g.Path[Math.Min(g.L + 1, g.Path.Count - 1)], g.Progress);

    public static void MoveGroups(Simulation sim)
    {
        foreach (var g in sim.State.Groups.ToList())
        {
            if (g.WaitingSince is double since)
            {
                // a raid the game is playing out in detail; if nobody resolves it in time, the dice do
                if (sim.State.Hour - since >= sim.Rules.FocusTimeoutHours) ResolveRaid(sim, g.Id);
                continue;
            }
            if (g.Held == true) continue;
            if (g.WaitUntil is double wait)
            {
                if (sim.State.Hour < wait) continue;
                SetOff(sim, g);
            }
            if (g.L >= g.Path.Count - 1) { Arrive(sim, g); continue; }
            // a step may take somebody past a place
            double? left = 1.0 / Simulation.StepsPerHour;
            while ((left = Travel.Drive(sim, g, left.Value)) != null && Passed(sim, g) && left > 1e-9) { }
        }
    }

    /// <summary>a group has reached the next place on its path: trouble, perhaps, or the end. True if it goes on.</summary>
    static bool Passed(Simulation sim, Group g)
    {
        sim.Graph.Nodes.TryGetValue(g.Path[g.L], out var node);
        var danger = Math.Max(node?.Danger ?? 0, sim.Graph.Edge(g.Path[g.L - 1], g.Path[g.L])?.Danger ?? 0);
        if (danger > 0 && sim.Rng.Chance(danger * sim.Rules.WildernessLoss * (g.Kind == "raid" ? 0.5 : 1) * 4 * (Travel.Of(sim, g)?.Risk ?? 1)))
        {
            // the road takes its toll: a fight, a collapse, a wrong turn
            var lost = Math.Max(1, Text.Round(g.Strength * sim.Rng.Range(0.2, 0.6)));
            Casualties(sim, g, lost);
            foreach (var r in g.Cargo.Keys.ToList()) g.Cargo[r] = Math.Floor(g.Cargo[r] * sim.Rng.Range(0.4, 0.9));
            if (g.Strength <= 0) { Lose(sim, g, sim.Graph.Edge(g.Path[g.L - 1], g.Path[g.L])?.Road == "sea" ? $"at sea near {node?.Name}" : $"on the road near {node?.Name}"); return false; }
        }
        if (g.L < g.Path.Count - 1) return true;
        Arrive(sim, g);
        return false;
    }

    /// <summary>
    /// People of a travelling group die. A group's members are still
    /// counted in the population of the settlement they left, so each death is taken off there, once, when it happens.
    /// </summary>
    static double Casualties(Simulation sim, Group g, double dead, bool inStats = true)
    {
        dead = Math.Max(0, Math.Min(dead, g.Strength));
        g.Strength -= dead;
        if (inStats && sim.Faction(g.Faction) is { } f) f.Stats!.Deaths += dead;
        // if that was everyone, the daily economy finds the place empty and abandons it
        // (migrants left for good and count nowhere else)
        if (g.Kind != "migrants" && sim.Settlement(g.From) is { } home) home.Population = Math.Max(0, home.Population - dead);
        return dead;
    }

    static void Arrive(Simulation sim, Group g)
    {
        if (g.Kind == "migrants") { Founding.Arrive(sim, g); return; }
        var dest = sim.Settlement(g.To);
        if (g.Returning == true || dest == null)
        {
            var h = sim.Settlement(g.From);
            if (g.Returning != true && h != null) { TurnAround(sim, g, h); return; }
            Finish(sim, g, h);
            return;
        }
        if (g.Kind == "caravan") { Trade(sim, g, dest); return; }
        if (g.Kind == "raid")
        {
            if (dest.Faction == g.Faction) { TurnAround(sim, g, sim.Settlement(g.From)); return; } // others of ours were quicker
            if (sim.IsFocused(dest.Node))
            {
                // the player is here: hand the fight to the game instead of rolling dice
                g.WaitingSince = sim.State.Hour;
                var att = sim.Faction(g.Faction);
                sim.Emit("raid.arrive", $"{att?.Name ?? "Raiders"} are attacking {dest.Name}!", new SimEvent { Settlement = dest.Id, Node = dest.Node, Group = g.Id, Factions = [g.Faction, dest.Faction], Data = new() { ["strength"] = g.Strength } });
                return;
            }
            Raid(sim, g, dest);
            return;
        }
        Finish(sim, g, dest);
    }

    /// <summary>what actually happened when a game played a raid out in detail</summary>
    public sealed record RaidOutcome(bool AttackersWon, double AttackersKilled, double DefendersKilled, string? PlayerSide = null, IReadOnlyCollection<string>? Players = null);

    /// <summary>
    /// Resolve a raid waiting at a focused settlement: with an outcome, the game's version of events
    /// is applied; without one, the dice decide (as if nobody was watching).
    /// </summary>
    public static void ResolveRaid(Simulation sim, string groupId, RaidOutcome? outcome = null)
    {
        var g = sim.State.Groups.Find(x => x.Id == groupId);
        if (g == null) return;
        g.WaitingSince = null;
        var dest = sim.Settlement(g.To);
        if (dest == null) { TurnAround(sim, g, sim.Settlement(g.From)); return; }
        Raid(sim, g, dest, outcome);
    }

    static void TurnAround(Simulation sim, Group g, Settlement? toward)
    {
        if (toward == null) { Finish(sim, g, null); return; }
        var here = g.Path[g.L];
        g.Path = Travel.Path(sim, g, here, toward.Node);
        g.Leg = 0; g.Progress = 0; g.Returning = true;
        if (g.Path.Count <= 1) Finish(sim, g, toward);
    }

    static void Finish(Simulation sim, Group g, Settlement? at)
    {
        if (at != null && at.Faction == g.Faction)
        {
            foreach (var (r, n) in g.Cargo) sim.AddStock(at, r, n);
            Travel.Park(sim, g, at);
            if (g.Kind == "raid") at.Defense += g.Strength * 0.5;
        }
        sim.State.Groups = sim.State.Groups.Where(x => !ReferenceEquals(x, g)).ToList();
    }

    static void Lose(Simulation sim, Group g, string where)
    {
        var f = sim.Faction(g.Faction);
        if (f != null && g.Kind == "caravan") f.Stats!.CaravansLost++;
        if (g.Kind == "caravan") Goals.Road(sim, g.Faction, false);
        var word = sim.Pack.Term(g.Kind == "caravan" ? "caravan" : g.Kind == "patrol" ? "patrol" : g.Kind == "migrants" ? "migrants" : "raid");
        sim.Emit("caravan.lost", g.Kind == "migrants" ? $"People of {f?.Name ?? "?"} looking for a new home were lost {where}." : $"{(g.Kind == "caravan" ? What(sim, g) : $"A {word.ToLowerInvariant()}")} of {f?.Name ?? "?"} was lost {where}.", new SimEvent { Group = g.Id, Node = g.Path[g.L], Factions = [g.Faction], Data = new() { ["kind"] = g.Kind } });
        sim.State.Groups = sim.State.Groups.Where(x => !ReferenceEquals(x, g)).ToList();
        if (g.Kind == "migrants") Economy.CheckFaction(sim, g.Faction, g.Path[g.L]); // they may have been the last
    }

    // ───────────────────────────────────────────────────────── arrivals

    static void Trade(Simulation sim, Group g, Settlement dest)
    {
        Jobs.Arrived(sim, g); // safe as far as the gate: that was the job
        if (!sim.CanTrade(g.Faction, dest.Faction))
        {
            // things changed while we walked: the gates stay shut (or worse)
            if (sim.AtWar(g.Faction, dest.Faction))
            {
                foreach (var (r, n) in g.Cargo) sim.AddStock(dest, r, n);
                sim.Incident(dest.Faction, g.Faction, -15, "seized a caravan");
                Casualties(sim, g, g.Strength);
                Lose(sim, g, $"at the gates of {dest.Name}, goods seized");
                return;
            }
            TurnAround(sim, g, sim.Settlement(g.From));
            return;
        }
        // sell everything we carry at the destination's prices, then buy the order with the proceeds
        double credit = 0;
        foreach (var (r, n) in g.Cargo.ToList()) { credit += n * sim.Price(dest, r); sim.AddStock(dest, r, n); }
        var back = new Dictionary<string, double>();
        var room = Travel.Load(sim, g);
        foreach (var (r, n) in g.Order ?? [])
        {
            var p = sim.Price(dest, r);
            var k = Math.Min(Math.Min(n, Math.Floor(room)), Math.Min(sim.Surplus(dest, r), Math.Floor(credit / Math.Max(0.01, p))));
            if (k > 0) { room -= k; back[r] = k; credit -= k * p; sim.AddStock(dest, r, -k); }
        }
        // spend what's left on what is worth more at home than here, the best bargain first
        var home = sim.Settlement(g.From);
        double Gain(string r) => home == null ? 0 : sim.Price(home, r) / Math.Max(0.01, sim.Price(dest, r));
        foreach (var r in sim.Pack.Resources.Select(r => (Def: r, Gain: Gain(r.Id))).Where(x => x.Gain > 1).OrderByDescending(x => x.Gain).ThenBy(x => x.Def.Id, StringComparer.Ordinal).Select(x => x.Def))
        {
            if (credit < 1) break;
            var p = sim.Price(dest, r.Id);
            var k = Math.Min(sim.Surplus(dest, r.Id), Math.Min(Math.Floor(credit / Math.Max(0.01, p)), Math.Min(sim.Rules.ExtrasMax, Math.Floor(room))));
            if (k > 0 && r.Id != sim.Pack.Currency) { room -= k; back[r.Id] = (back.TryGetValue(r.Id, out var bv) ? bv : 0) + k; credit -= k * p; sim.AddStock(dest, r.Id, -k); }
        }
        if (credit >= 1 && !string.IsNullOrEmpty(sim.Pack.Currency)) back[sim.Pack.Currency] = (back.TryGetValue(sim.Pack.Currency, out var cv) ? cv : 0) + Math.Floor(credit);
        g.Cargo = back; g.Order = null;
        if (dest.Faction != g.Faction) sim.Incident(g.Faction, dest.Faction, sim.Rules.TradeGoodwill, "trade");
        Goals.Road(sim, g.Faction, true);
        sim.Emit("caravan.arrive", $"{What(sim, g)} from {sim.Settlement(g.From)?.Name ?? "?"} traded at {dest.Name}.", new SimEvent { Settlement = dest.Id, Group = g.Id, Factions = [g.Faction, dest.Faction] });
        TurnAround(sim, g, sim.Settlement(g.From));
        if (sim.State.Groups.Contains(g)) g.WaitUntil = sim.State.Hour + sim.Rules.MarketHours;
    }

    static void Raid(Simulation sim, Group g, Settlement dest, RaidOutcome? forced = null)
    {
        var R = sim.Rules;
        var att = sim.Faction(g.Faction); var def = sim.Faction(dest.Faction);
        var attack = g.Strength * sim.Rng.Range(0.7, 1.3);
        var defend = (dest.Defense + 1) * sim.Rng.Range(0.8, 1.25) * (0.7 + dest.Morale / 200);
        if (forced != null) { attack = forced.AttackersWon ? 2 : 1; defend = forced.AttackersWon ? 1 : 2; }
        dest.LastRaided = sim.State.Hour;
        if (def != null) def.Stats!.RaidsSuffered++;
        if (forced?.PlayerSide == "defenders") Jobs.Killed(sim, forced.Players ?? [], g.Faction, Math.Min(g.Strength, forced.AttackersKilled));
        else if (forced?.PlayerSide == "attackers") Jobs.Killed(sim, forced.Players ?? [], dest.Faction, forced.DefendersKilled);
        sim.Incident(dest.Faction, g.Faction, -20, "raided");

        if (attack > defend)
        {
            // raiders win: kill some defenders, carry off loot, maybe take the place
            var killed = forced != null ? forced.DefendersKilled : Math.Max(1, Text.Round(dest.Population * sim.Rng.Range(0.03, 0.12)));
            dest.Population = Math.Max(0, dest.Population - killed);
            if (def != null) def.Stats!.Deaths += killed;
            dest.Defense *= 0.5;
            dest.Morale = Math.Max(0, dest.Morale - 20);
            var loot = new Dictionary<string, double>();
            // they take a share of everything, or as much of it as they can carry
            var share = R.LootShare * (att?.IsMonstrous == true ? R.MonstrousLoot : 1);
            share *= Math.Min(1, Travel.Load(sim, g) / Math.Max(1, dest.Stock.Sum(kv => kv.Key == sim.Pack.Currency ? 0 : kv.Value) * share));
            foreach (var (r, n) in dest.Stock.ToList())
            {
                var k = Math.Floor(n * share);
                if (k > 0) { loot[r] = k; dest.Stock[r] = n - k; }
            }
            g.Cargo = loot;
            var left = forced != null ? Math.Max(1, g.Strength - forced.AttackersKilled) : Math.Max(1, Text.Round(g.Strength * sim.Rng.Range(0.7, 0.95)));
            Casualties(sim, g, g.Strength - left);
            People.KillNotables(sim, dest, killed, $"when {att?.Name ?? "raiders"} broke into {dest.Name}");
            var expansion = att != null ? sim.Behaviour(att).Expansion : 0;
            Goals.Blood(sim, g.Faction, dest.Faction, killed);
            var crushing = attack > defend * 2.5 && dest.Population < g.Strength * 3;
            // they came for the place itself: they need less of a rout to stay
            if (Goals.Of(sim, g.Faction) is { Type: "hold" or "control" or "expand" } aim && (aim.Type == "expand" || Goals.Points(sim, g.Faction, dest)))
            {
                crushing = attack > defend * 1.5 && dest.Population < g.Strength * 5;
                expansion = Math.Min(1, expansion + 0.4);
            }
            if (crushing && att != null && !(att.IsMonstrous && sim.SettlementsOf(att.Id).Count >= R.MonstrousMax) && sim.Rng.Chance(expansion))
            {
                var oldFaction = dest.Faction;
                var soup = def!.IsMonstrous ? " There is soup for everyone." : "";
                var fled = def.IsMonstrous ? 0 : Founding.Flee(sim, dest, oldFaction, att.IsMonstrous ? 1 : sim.Rules.FleeShare);
                dest.Faction = g.Faction;
                if (def.IsMonstrous) { sim.AddStock(dest, Food, dest.Population * R.SoupPerHead); dest.Population = 0; }
                // people and vegetables don't live together: whoever is left makes room, and the place is rebuilt
                if (def.IsMonstrous || att.IsMonstrous) { dest.People.Clear(); dest.Kind = Founding.KindFor(sim, g.Faction, dest.Kind); }
                // the old leadership is dead or gone; the conquerors bring their own
                foreach (var p in dest.People) if (p.Alive && p.Role == 0) { p.Alive = false; p.Died = sim.State.Hour; p.Fate = $"deposed when {att.Name} took {dest.Name}"; }
                dest.People.Add(People.NewPerson(sim, dest, 0));
                dest.Defense = g.Strength;
                dest.Morale = 30;
                if (sim.Settlement(g.From) is { } from)
                {
                    // the war band stays as the garrison: they live here now, not at home
                    var stay = Math.Min(g.Strength, from.Population);
                    from.Population -= stay; dest.Population += stay;
                }
                foreach (var (r, n) in g.Cargo) sim.AddStock(dest, r, n);
                Travel.Park(sim, g, dest);
                sim.State.Groups = sim.State.Groups.Where(x => !ReferenceEquals(x, g)).ToList();
                sim.Emit("settlement.captured", $"{att.Name} have taken {dest.Name} from {def.Name}!{soup}", new SimEvent { Settlement = dest.Id, Node = dest.Node, Factions = [g.Faction, oldFaction] });
                Economy.CheckFaction(sim, oldFaction, dest.Node, fled);
                return;
            }
            sim.Emit("raid.result", $"{att?.Name ?? "Raiders"} raided {dest.Name}: {Text.Number(killed)} dead, supplies stolen.", new SimEvent { Settlement = dest.Id, Node = dest.Node, Group = g.Id, Factions = [g.Faction, dest.Faction], Data = new() { ["won"] = true, ["killed"] = killed } });
            if (dest.Population <= 0)
            {
                sim.State.Settlements = sim.State.Settlements.Where(x => !ReferenceEquals(x, dest)).ToList();
                sim.Emit("settlement.abandoned", $"{dest.Name} is a ruin now.", new SimEvent { Settlement = dest.Id, Node = dest.Node, Factions = [dest.Faction] });
                Economy.CheckFaction(sim, dest.Faction, dest.Node);
            }
        }
        else
        {
            var lost = forced != null ? forced.AttackersKilled : Math.Max(1, Text.Round(g.Strength * sim.Rng.Range(0.3, 0.7)));
            lost = Casualties(sim, g, lost, inStats: false);
            if (forced != null && (forced.DefendersKilled is > 0 or < 0))
            {
                dest.Population = Math.Max(0, dest.Population - forced.DefendersKilled);
                if (def != null) def.Stats!.Deaths += forced.DefendersKilled;
                People.KillNotables(sim, dest, forced.DefendersKilled, $"defending {dest.Name}");
            }
            dest.Defense = Math.Max(1, dest.Defense * 0.85);
            dest.Morale = Math.Min(100, dest.Morale + 5);
            if (att != null) att.Stats!.Deaths += lost;
            var helped = forced?.PlayerSide == "defenders" ? ", with a stranger fighting at the gate" : "";
            var pot = att?.IsMonstrous == true ? " There will be soup tonight." : "";
            if (pot != "") sim.AddStock(dest, Food, lost * R.SoupPerHead);
            sim.Emit("raid.result", $"{dest.Name} drove off {att?.Name ?? "raiders"} ({Text.Number(lost)} attackers fell){helped}.{pot}", new SimEvent { Settlement = dest.Id, Node = dest.Node, Group = g.Id, Factions = [g.Faction, dest.Faction], Data = new() { ["won"] = false, ["killed"] = lost, ["player"] = forced?.PlayerSide } });
            if (g.Strength <= 0) { sim.State.Groups = sim.State.Groups.Where(x => !ReferenceEquals(x, g)).ToList(); return; }
        }
        TurnAround(sim, g, sim.Settlement(g.From));
        if (sim.State.Groups.Contains(g)) g.WaitUntil = sim.State.Hour + R.PlunderHours;
    }

    /// <summary>
    /// The game resolved an encounter with a group itself (ambush, escort…): the world remembers. `killed` is who
    /// died; a group that is `destroyed` with people left over has scattered (they find their own way home).
    /// </summary>
    public static void ResolveGroup(Simulation sim, string groupId, double killed, Dictionary<string, double>? lootTaken = null, bool destroyed = false, IReadOnlyCollection<string>? byPlayers = null)
    {
        var g = sim.State.Groups.Find(x => x.Id == groupId);
        if (g == null) return;
        if (byPlayers != null) Jobs.Killed(sim, byPlayers, g.Faction, Math.Min(killed, g.Strength));
        killed = Casualties(sim, g, killed, inStats: false);
        foreach (var (r, n) in lootTaken ?? []) g.Cargo[r] = Math.Max(0, (g.Cargo.TryGetValue(r, out var c) ? c : 0) - n);
        if (sim.Faction(g.Faction) is { } f) f.Stats!.Deaths += killed;
        if (destroyed || g.Strength <= 0) Lose(sim, g, byPlayers != null ? "to an ambush" : "in a fight");
    }
}
