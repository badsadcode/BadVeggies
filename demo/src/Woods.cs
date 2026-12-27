using System.Text.Json;

namespace BadVeggies.World;

/// <summary>A kind of wood, as data/woods.json describes it. No Godot types.</summary>
/// <param name="Plank">The item its planks are.</param>
/// <param name="Trees">The plants it comes from.</param>
/// <param name="Colour">Of fresh boards, and Grain of the lines in them.</param>
/// <param name="Hard">How many levels of skill it takes more to build equally well from it.</param>
public sealed record Wood(string Id, string Name, string Plank, string[] Trees, string Colour, string Grain, int Hard = 0);

public static class Woods
{
    private static readonly Dictionary<string, Wood> ByTree = [];
    public static IReadOnlyList<Wood> All { get; private set; } = [];

    /// <summary>After the items, because planks are items.</summary>
    public static void Load(string json)
    {
        All = JsonSerializer.Deserialize<List<Wood>>(json, SaltAndTimber.Json.Options)!;
        ByTree.Clear();
        foreach (var wood in All)
        {
            Items.Get(wood.Plank);
            foreach (string tree in wood.Trees) ByTree[tree] = wood;
        }
    }

    /// <summary>Null for palms, cacti and other things that make no planks.</summary>
    public static Wood? Of(string tree) => ByTree.GetValueOrDefault(tree);
}
