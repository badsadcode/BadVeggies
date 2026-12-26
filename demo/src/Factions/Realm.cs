namespace SaltAndTimber;

/// <summary>
/// Reads the world of the game: factions/pack.json (goods, ships, goals, luck), factions/world.json (places, factions)
/// and factions/routes.json (how to get from place to place; made by factions/lab from the island itself).
/// </summary>
public static class Realm
{
    /// <summary>What routes.json holds.</summary>
    public sealed class Route
    {
        public string A { get; set; } = "";
        public string B { get; set; } = "";
        public double Km { get; set; }
        public double[] Way { get; set; } = [];
    }

    /// <param name="read">Gives the text of one of the three files.</param>
    public static (ThemePack Pack, Scenario World) Load(Func<string, string> read, string? seed = null)
    {
        var world = Json.Read<Scenario>(read("world.json"));
        var routes = Json.Read<List<Route>>(read("routes.json")).ToDictionary(r => (r.A, r.B));
        foreach (var e in world.Edges)
            if (routes.TryGetValue((e.A, e.B), out var r)) (e.Km, e.Way) = (r.Km, r.Way);
        if (seed != null) world.Seed = seed;
        return (Json.Read<ThemePack>(read("pack.json")), world);
    }
}
