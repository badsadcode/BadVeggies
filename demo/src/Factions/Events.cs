namespace SaltAndTimber.Systems;

/// <summary>Random events from the pack. Each settlement rolls once a day; effects are plain data.</summary>
public static class Events
{
    public static void Run(Simulation sim)
    {
        Rabbits(sim);
        foreach (var s in sim.State.Settlements.ToList())
        {
            if (!sim.Rng.Chance(sim.Rules.EventChanceDaily)) continue;
            var f = sim.Faction(s.Faction);
            var tags = new HashSet<string> { s.Kind };
            foreach (var t in f?.Traits ?? []) tags.Add(t);
            if (f?.IsMonstrous ?? false) tags.Add("monstrous");
            var pool = sim.Pack.Events.Where(e => e.Requires == null || e.Requires.Any(tags.Contains)).ToList();
            var ev = sim.Rng.Weighted(pool, e => e.Weight);
            if (ev != null) Apply(sim, s, ev);
        }
    }

    /// <summary>The bigger the Vegetable Kingdom, the easier it is to find. Keeps it from swallowing the island.</summary>
    static void Rabbits(Simulation sim)
    {
        foreach (var f in sim.State.Factions.Where(f => f.IsMonstrous && f.IsAlive).ToList())
        {
            var theirs = sim.SettlementsOf(f.Id);
            if (theirs.Count < 2 || !sim.Rng.Chance(sim.Rules.RabbitChanceDaily * (theirs.Count - 1))) continue;
            var s = theirs.MaxBy(s => s.Population)!;
            if (s.Population < sim.Rules.RabbitFeast) continue;
            var eaten = Math.Floor(s.Population * sim.Rules.RabbitShare);
            s.Population -= eaten; s.Defense *= 0.5; s.Morale = Math.Max(0, s.Morale - 25);
            f.Stats!.Deaths += eaten;
            sim.Emit("event", $"Rabbits! Hundreds of them came to {s.Name} in the night. {Text.Number(eaten)} of {f.Name} were not there for breakfast. They were breakfast.",
                new SimEvent { Settlement = s.Id, Node = s.Node, Factions = [f.Id], Data = new() { ["event"] = "rabbits" } });
        }
    }

    public static void Apply(Simulation sim, Settlement s, EventDef ev)
    {
        foreach (var fx in ev.Effects)
        {
            switch (fx.Type)
            {
                case "stock": sim.AddStock(s, fx.Resource!, fx.Amount); break;
                case "stockPct": sim.AddStock(s, fx.Resource!, s.Get(fx.Resource!) * fx.Pct); break;
                case "population": s.PopAcc += s.Population * fx.Pct; break;
                case "morale": s.Morale = Math.Max(0, Math.Min(100, s.Morale + fx.Amount)); break;
                case "defense": s.Defense = Math.Max(0, s.Defense + fx.Amount); break;
            }
        }
        var text = ev.Text.Replace("{settlement}", s.Name).Replace("{faction}", sim.Faction(s.Faction)?.Name ?? "").Replace("{leader}", s.People.Find(p => p.Alive && p.Role == 0) is { } p ? $"{p.Title} {p.Name}" : "Somebody");
        sim.Emit("event", text, new SimEvent { Settlement = s.Id, Node = s.Node, Factions = [s.Faction], Data = new() { ["event"] = ev.Id } });
    }
}
