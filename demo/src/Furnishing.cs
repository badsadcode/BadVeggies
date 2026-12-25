using Godot;

namespace BadVeggies.World;

/// <summary>What BadVillages says about a piece of furniture or anything else that stands about.</summary>
/// <param name="Uses">Places in it, in its own coordinates: seats, beds, fires.</param>
public sealed record Furnishing(string Type, Vector3 Size, IReadOnlyList<(string Kind, Vector3 At, Vector3 Facing)> Uses)
{
    public static Furnishing From(Godot.Collections.Dictionary prop) => new(prop["type"].AsString(), Three(prop["size"]),
        prop.TryGetValue("use", out var uses) ? [.. uses.AsGodotArray().Select(u => u.AsGodotDictionary()).Select(u => (u["kind"].AsString(), Three(u["at"]), u.TryGetValue("facing", out var facing) ? Three(facing) : Vector3.Back))] : []);

    private static Vector3 Three(Variant v) => v.AsFloat32Array() is var n ? new Vector3(n[0], n[1], n[2]) : default;
}
