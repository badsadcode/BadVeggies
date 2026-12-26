namespace SaltAndTimber;

/// <summary>Check that a scenario only uses what its pack defines.</summary>
public static class Validate
{
    public sealed record Result(List<string> Errors, List<string> Warnings);

    public static Result Scenario(ThemePack pack, Scenario sc)
    {
        var errors = new List<string>(); var warnings = new List<string>();
        if (sc.Pack != pack.Id) warnings.Add($"scenario was made for pack \"{sc.Pack}\", running with \"{pack.Id}\"");
        var nodes = sc.Nodes.Select(n => n.Id).ToHashSet();
        var factions = (sc.Factions ?? []).Select(f => f.Id).ToHashSet();
        var kinds = pack.SettlementKinds.Select(k => k.Id).ToHashSet();
        var res = pack.Resources.Select(r => r.Id).ToHashSet();
        var traits = pack.Traits.Select(t => t.Id).ToHashSet();
        void Dup(IEnumerable<string> ids, string what)
        {
            var seen = new HashSet<string>();
            foreach (var id in ids) { if (!seen.Add(id)) errors.Add($"duplicate {what} id \"{id}\""); }
        }
        Dup(sc.Nodes.Select(n => n.Id), "node");
        Dup((sc.Factions ?? []).Select(f => f.Id), "faction");
        Dup((sc.Settlements ?? []).Select(s => s.Id), "settlement");
        if (!res.Contains(pack.Currency)) errors.Add($"pack currency \"{pack.Currency}\" is not a resource");
        foreach (var e in sc.Edges)
        {
            if (!nodes.Contains(e.A) || !nodes.Contains(e.B)) errors.Add($"edge {e.A}–{e.B} uses an unknown node");
            if (!(e.Km > 0)) errors.Add($"edge {e.A}–{e.B} has no length: run the lab's routes");
            if (e.Road == "sea" && sc.Nodes.Any(n => (n.Id == e.A || n.Id == e.B) && n.Harbour == null && n.Sea != true)) errors.Add($"edge {e.A}–{e.B} goes by sea, but one end has no harbour");
        }
        foreach (var f in sc.Factions ?? [])
        {
            if (f.Names == null || f.Names.First.Count == 0) errors.Add($"faction {f.Id} has no names for its people");
            foreach (var k in f.Builds ?? []) if (!kinds.Contains(k)) errors.Add($"faction {f.Id} builds an unknown kind \"{k}\"");
            foreach (var g in f.Wants ?? []) if (pack.Goals?.Any(d => d.Id == g.Goal) != true) errors.Add($"faction {f.Id} wants an unknown goal \"{g.Goal}\"");
        }
        foreach (var r in pack.SettlementKinds.SelectMany(k => k.Produces?.Keys.ToList() ?? []).Concat(pack.Events.SelectMany(e => e.Effects).Where(x => x.Resource != null).Select(x => x.Resource!)).Concat((pack.Travel ?? []).SelectMany(v => v.Cost?.Keys.ToList() ?? [])).Distinct())
            if (!res.Contains(r)) errors.Add($"the pack uses an unknown resource \"{r}\"");
        foreach (var f in sc.Factions ?? []) foreach (var t in f.Traits) if (!traits.Contains(t)) warnings.Add($"faction {f.Id}: unknown trait \"{t}\" (ignored)");
        foreach (var s in sc.Settlements ?? [])
        {
            if (sc.Nodes.Any(n => n.Id == s.Node && n.Sea == true)) errors.Add($"settlement {s.Id} is in the middle of the sea");
            if (!nodes.Contains(s.Node)) errors.Add($"settlement {s.Id}: unknown node \"{s.Node}\"");
            if (!factions.Contains(s.Faction)) errors.Add($"settlement {s.Id}: unknown faction \"{s.Faction}\"");
            if (!kinds.Contains(s.Kind)) errors.Add($"settlement {s.Id}: unknown kind \"{s.Kind}\"");
            foreach (var r in s.Stock.Keys) if (!res.Contains(r)) errors.Add($"settlement {s.Id}: unknown resource \"{r}\"");
            if (!(s.Population >= 0)) errors.Add($"settlement {s.Id}: population must be >= 0");
        }
        foreach (var f in sc.Factions ?? []) if (!(sc.Settlements ?? []).Any(s => s.Faction == f.Id)) warnings.Add($"faction {f.Id} has no settlements (it will vanish on day 1)");
        return new(errors, warnings);
    }
}
