namespace SaltAndTimber.Systems;

/// <summary>
/// Daily economy: every settlement works, eats, rots, grows or starves.
///   produce:  workers × kind.produces (workers = population × workShare × morale factor)
///   forage:   if something essential ran out, workers scrounge for it
///   consume:  population × resource.perCapitaDaily
///   spoil, store (capped), then people: starving → morale falls and people die; fed → slow growth.
/// </summary>
public static class Economy
{
    public static void Run(Simulation sim)
    {
        var R = sim.Rules;
        foreach (var s in sim.State.Settlements.ToList())
        {
            sim.Kinds.TryGetValue(s.Kind, out var kind);
            var monstrous = sim.IsMonstrous(s.Faction);
            var workers = s.Population * R.WorkShare * (0.5 + s.Morale / 200);

            foreach (var (res, rate) in kind?.Produces ?? []) sim.AddStock(s, res, workers * rate);
            foreach (var (res, days) in s.Shortage.ToList()) if (days > 0 && sim.Resources[res].Essential == true) sim.AddStock(s, res, workers * R.ForageDaily);

            double starving = 0, missing = 0;
            bool unsalted = s.Shortage.GetValueOrDefault("salt") > 0;
            foreach (var def in sim.Pack.Resources)
            {
                var need = sim.DailyNeed(s, def.Id);
                if (need > 0)
                {
                    var have = s.Get(def.Id);
                    if (have >= need)
                    {
                        s.Stock[def.Id] = have - need;
                        s.Shortage[def.Id] = 0;
                    }
                    else
                    {
                        s.Stock[def.Id] = 0;
                        if (def.Essential == true || def.Missed == true)
                        {
                            s.Shortage[def.Id] = s.Shortage.GetValueOrDefault(def.Id) + 1;
                            if (def.Essential == true) starving = Math.Max(starving, s.Shortage[def.Id]);
                            else missing = Math.Max(missing, s.Shortage[def.Id]);
                        }
                    }
                }
                if (def.SpoilDaily is { } rot) s.Stock[def.Id] = s.Get(def.Id) * (1 - rot * (def.Salted == true && unsalted ? sim.Rules.UnsaltedSpoil : 1));
                if (kind?.StoragePerCapita is { } room) s.Stock[def.Id] = Math.Min(s.Get(def.Id), Math.Max(20, s.Population * room));
            }

            var housing = kind?.Housing ?? double.PositiveInfinity;
            if (starving > 0 && !monstrous)
            {
                s.Morale = Math.Max(0, s.Morale - 6 - 2 * starving);
                s.PopAcc -= s.Population * R.StarvationDaily * Math.Min(starving, 6);
                if (!Heard(sim, s, "famine"))
                    sim.Emit("famine", $"{s.Name} is running out of {Missing(sim, s)}.", new SimEvent { Settlement = s.Id, Factions = [s.Faction] });
            }
            else
            {
                if (missing >= 3 && !Heard(sim, s, "shortage")) sim.Emit("shortage", $"{s.Name} has been without {Missing(sim, s)} for days.", new SimEvent { Settlement = s.Id, Factions = [s.Faction] });
                // morale recovers toward 70, or toward gloom while something is missing; growth only when there is room and spirits are decent
                s.Morale += ((missing > 0 ? 35 : 70) - s.Morale) * 0.08;
                if (s.Population > housing) s.PopAcc -= (s.Population - housing) * R.CrowdingDaily;
                if (s.Population < housing && s.Morale > 40)
                {
                    var growth = s.Population * R.GrowthDaily;
                    // a fed place with empty beds draws people in from across the sea (and vegetables sprout best where there is room)
                    if (double.IsFinite(housing)) growth *= 1 + R.DrifterPull * (1 - s.Population / housing);
                    s.PopAcc += growth;
                }
            }

            // whole people only
            if (Math.Abs(s.PopAcc) >= 1)
            {
                var d = Math.Truncate(s.PopAcc);
                s.PopAcc -= d;
                s.Population = Math.Max(0, s.Population + d);
                if (d < 0 && sim.Faction(s.Faction) is { } f) f.Stats!.Deaths -= d;
            }
            var target = s.Population * sim.Fighters(s) * (kind?.Defense ?? 1);
            s.Defense += (target - s.Defense) * 0.1;

            if (s.Population <= 0) Abandon(sim, s.Id, "its last survivors are gone");
        }
    }

    /// <summary>people have told this about the place in the last two weeks; no need to say it again</summary>
    static bool Heard(Simulation sim, Settlement s, string type) =>
        sim.State.Chronicle.TryGetValue(s.Node, out var l) && l.Any(x => x.Type == type && sim.State.Hour - x.Hour < 24 * 14);

    static string Missing(Simulation sim, Settlement s)
    {
        var names = s.Shortage.Where(kv => kv.Value > 0).Select(kv => sim.Resources.TryGetValue(kv.Key, out var r) ? r.Name.ToLowerInvariant() : kv.Key).ToList();
        return names.Count > 0 ? string.Join(" and ", names) : "supplies";
    }

    /// <summary>remove a settlement; if that was the faction's last, the faction is gone</summary>
    public static void Abandon(Simulation sim, string id, string why)
    {
        var i = sim.State.Settlements.FindIndex(s => s.Id == id);
        if (i < 0) return;
        var s = sim.State.Settlements[i];
        sim.State.Settlements.RemoveAt(i);
        sim.Emit("settlement.abandoned", $"{s.Name} has been abandoned: {why}.", new SimEvent { Settlement = s.Id, Node = s.Node, Factions = [s.Faction] });
        CheckFaction(sim, s.Faction, s.Node);
    }

    /// <summary>
    /// if a faction has no settlement left (and nobody on the way to found one), it is gone. `node` is where it lost
    /// its last place and `fled` how many got away: they may come back one day.
    /// </summary>
    public static void CheckFaction(Simulation sim, string id, string? node = null, double fled = 0)
    {
        var f = sim.Faction(id);
        if (f != null && f.IsAlive && sim.SettlementsOf(id).Count == 0 && !sim.State.Groups.Any(g => g.Kind == "migrants" && g.Faction == id))
        {
            f.Alive = false;
            sim.State.Groups = sim.State.Groups.Where(g => g.Faction != id).ToList();
            sim.Emit("faction.destroyed", $"{f.Name} are no more.", new SimEvent { Factions = [id] });
            Founding.Scatter(sim, f, node, fled);
        }
    }
}
