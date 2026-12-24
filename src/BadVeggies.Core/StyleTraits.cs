namespace BadVeggies.Core;

/// <summary>How each art style builds geometry. Voxel has its own mesher, see <see cref="Voxelizer"/>.</summary>
/// <param name="Flat">One normal and colour per face.</param>
/// <param name="Chunky">Fewer, wider blades and leaves.</param>
/// <param name="Solid">Crowns are solid shapes instead of leaf cards.</param>
/// <param name="Pixelated">Crossed cards with a tiny, unfiltered texture.</param>
/// <param name="Outlined">Spends half the budget on an inside-out dark shell: an ink line that needs no shader.</param>
/// <param name="Realistic">Small leaves on twigs, coloured textures with a normal map.</param>
internal sealed record StyleTraits(bool Flat, bool Chunky, bool Solid, int MaxSides, int MaxTierSides, bool Pixelated = false, bool Outlined = false, bool Realistic = false)
{
    /// <summary>Triangles this style needs compared with the others, which the presets are made for.</summary>
    public static float Detail(PlantStyle style) => style == PlantStyle.Realistic ? 2.5f : 1;

    public static float FruitScale(PlantStyle style) => style == PlantStyle.Realistic ? 1 : 1.6f;

    public static StyleTraits Of(PlantStyle style) => style switch
    {
        PlantStyle.LowPoly => new(true, true, true, 6, 9),
        PlantStyle.Retro => new(false, true, false, 5, 5, Pixelated: true),
        PlantStyle.Toon => new(false, true, true, 8, 12, Outlined: true),
        PlantStyle.Realistic => new(false, false, false, 14, 6, Realistic: true),
        _ => new(false, false, false, 10, 5),
    };
}
