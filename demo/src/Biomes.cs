namespace BadVeggies.World;

public enum Biome { Poland, Redwoods, Desert, Savanna, Rainforest, Outback, Wetlands, Orient }

/// <summary>
/// Which part of the world a place on the island borrows its plants from. Each biome claims the ground nearest to its
/// sites; noise bends the borders. No Godot types.
/// </summary>
public static class Biomes
{
    /// <param name="Trees">Multiplies the chance of trees.</param>
    /// <param name="Climate">0 swamp, 0.5 mild, 1 parched. Colours the ground.</param>
    private sealed record Site(Biome Biome, float X, float Z, float Trees, float Climate);

    private static readonly Site[] Sites =
    [
        new(Biome.Poland, 650, 350, 1, 0.5f), new(Biome.Poland, 1000, 1100, 1, 0.5f), new(Biome.Poland, -650, 700, 1, 0.5f), new(Biome.Poland, -200, -300, 1, 0.5f),
        new(Biome.Redwoods, -2300, -900, 0.75f, 0.45f), new(Biome.Redwoods, -1500, -2200, 0.75f, 0.45f), new(Biome.Redwoods, -300, -2500, 0.75f, 0.45f),
        new(Biome.Orient, 900, -2200, 0.85f, 0.45f), new(Biome.Orient, 1900, -1500, 0.85f, 0.45f),
        new(Biome.Wetlands, 3050, -450, 1, 0), new(Biome.Wetlands, 2650, -250, 1, 0),
        new(Biome.Outback, 2500, 800, 0.4f, 0.9f),
        new(Biome.Rainforest, 1900, 2000, 1, 0.35f), new(Biome.Rainforest, 800, 2300, 1, 0.35f), new(Biome.Rainforest, 100, 2600, 1, 0.35f),
        new(Biome.Savanna, -1500, 1700, 0.2f, 1), new(Biome.Savanna, -1000, 2500, 0.2f, 1), new(Biome.Savanna, -2200, 1200, 0.2f, 1),
        new(Biome.Desert, -2750, 250, 0.12f, 1),
    ];

    public static Biome At(float x, float z, uint seed)
    {
        Bend(ref x, ref z, seed);
        var nearest = Sites[0];
        float best = float.MaxValue;
        foreach (var site in Sites)
            if (Distance(site, x, z) is var d && d < best) (best, nearest) = (d, site);
        return nearest.Biome;
    }

    /// <summary>Tree density, climate and share of wetland, blended across borders.</summary>
    public static (float Trees, float Climate, float Wetland) Around(float x, float z, uint seed)
    {
        const float Border = 45;
        Bend(ref x, ref z, seed);
        float best = float.MaxValue, total = 0, trees = 0, climate = 0, wetland = 0;
        foreach (var site in Sites) best = Math.Min(best, Distance(site, x, z));
        foreach (var site in Sites)
        {
            float weight = MathF.Exp((best - Distance(site, x, z)) / Border);
            total += weight; trees += weight * site.Trees; climate += weight * site.Climate;
            if (site.Biome == Biome.Wetlands) wetland += weight;
        }
        return (trees / total, climate / total, wetland / total);
    }

    private static float Distance(Site site, float x, float z) => MathF.Sqrt((site.X - x) * (site.X - x) + (site.Z - z) * (site.Z - z));

    private static void Bend(ref float x, ref float z, uint seed)
    {
        float bx = Noise.Fbm(x / 600, z / 600, seed + 90, 3) * 330, bz = Noise.Fbm(x / 600, z / 600, seed + 91, 3) * 330;
        x += bx; z += bz;
    }
}
