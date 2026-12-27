using System.Text.Json;

namespace BadVeggies.World;

/// <summary>Something that can be built from planks, as data/furniture.json describes it. No Godot types.</summary>
/// <param name="Id">What saves call it. Its model is props/fit_Id.glb, in raw wood.</param>
/// <param name="Holds">Kilograms that go into it, 0 for what only stands there.</param>
public sealed record Design(string Id, string Name, int Planks, string About, float Holds = 0)
{
    /// <summary>"oak bench".</summary>
    public string Of(Wood wood) => $"{wood.Name} {Name}".ToLowerInvariant();
    public Dictionary<string, int> Price(Wood wood) => new() { [wood.Plank] = Planks };
}

public static class Designs
{
    public static IReadOnlyList<Design> All { get; private set; } = [];
    public static void Load(string json) => All = JsonSerializer.Deserialize<List<Design>>(json, SaltAndTimber.Json.Options)!;
    public static Design? Find(string id) => All.FirstOrDefault(d => d.Id == id);
}
