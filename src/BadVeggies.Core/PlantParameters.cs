namespace BadVeggies.Core;

/// <summary>One adjustable number. The UI, randomizer and locks are all driven by this table.</summary>
public sealed record PlantParameter(
    string Key, string Label, string Group, float Min, float Max, float Step,
    Func<PlantRecipe, float> Get, Action<PlantRecipe, float> Set, Func<PlantRecipe, bool> AppliesTo)
{
    public void SetClamped(PlantRecipe recipe, float value) =>
        Set(recipe, Math.Clamp(MathF.Round(value / Step) * Step, Min, Max));
}

public static class PlantParameters
{
    private static bool Always(PlantRecipe _) => true;
    /// <summary>Nothing but wood: dead trees, stumps, logs, cacti.</summary>
    public static bool IsBare(PlantRecipe r) => r.StemForm == StemForm.Tube && r.Foliage == FoliageKind.None && r.FlowerSize == 0;
    private static bool Stilts(PlantRecipe r) => r.StemForm == StemForm.Tube && r.StiltRoots > 0;
    private static bool Branches(PlantRecipe r) => r.BranchLevels > 0;
    private static bool Clumps(PlantRecipe r) => r.Foliage is FoliageKind.Clumps or FoliageKind.Tiers;
    private static bool Leaves(PlantRecipe r) => r.Foliage is FoliageKind.Leaves or FoliageKind.Fronds;
    private static bool Cards(PlantRecipe r) => Clumps(r) && r.Style == PlantStyle.Stylized
        || r.Foliage == FoliageKind.Tiers && r.Style == PlantStyle.Retro;

    /// <summary>Whether <see cref="PlantRecipe.ConiferForm"/> makes a difference.</summary>
    public static bool HasConiferForms(PlantRecipe r) =>
        r.Foliage == FoliageKind.Tiers && r.Style == PlantStyle.Stylized && r.LeafShape == LeafShape.Needle;

    /// <summary>To add a slider, add a row.</summary>
    public static IReadOnlyList<PlantParameter> All { get; } =
    [
        new("voxels", "Blocks across", "Voxel", 8, 48, 1, r => r.VoxelDetail, (r, v) => r.VoxelDetail = (int)v, r => r.Style == PlantStyle.Voxel),
        new("outline", "Outline", "Toon", 0, 0.02f, 0.001f, r => r.OutlineWidth, (r, v) => r.OutlineWidth = v, r => r.Style == PlantStyle.Toon && Clumps(r)),

        new("height", "Height", "Shape", 0.1f, 100, 0.05f, r => r.Height, (r, v) => r.Height = v, Always),
        new("heightVar", "Height variation", "Shape", 0, 0.8f, 0.01f, r => r.HeightVariation, (r, v) => r.HeightVariation = v, r => r.StemCount > 1),
        new("stems", "Stems", "Shape", 1, 80, 1, r => r.StemCount, (r, v) => r.StemCount = (int)v, Always),
        new("radius", "Thickness", "Shape", 0.003f, 4, 0.001f, r => r.StemRadius, (r, v) => r.StemRadius = v, Always),
        new("taper", "Taper", "Shape", 0, 1, 0.01f, r => r.Taper, (r, v) => r.Taper = v, r => r.StemForm == StemForm.Tube),
        new("flare", "Root flare", "Shape", 0, 1.5f, 0.01f, r => r.RootFlare, (r, v) => r.RootFlare = v, r => r.StemForm == StemForm.Tube),
        new("spread", "Base spread", "Shape", 0, 2, 0.01f, r => r.BaseSpread, (r, v) => r.BaseSpread = v, r => r.StemCount > 1),
        new("lean", "Lean", "Shape", 0, 80, 1, r => r.Lean, (r, v) => r.Lean = v, Always),
        new("gnarl", "Gnarl", "Shape", 0, 1, 0.01f, r => r.Gnarl, (r, v) => r.Gnarl = v, Always),
        new("droop", "Droop", "Shape", -1, 2, 0.01f, r => r.Droop, (r, v) => r.Droop = v, Always),

        new("levels", "Branch levels", "Branches", 0, 2, 1, r => r.BranchLevels, (r, v) => r.BranchLevels = (int)v, r => r.Foliage != FoliageKind.Tiers),
        new("branches", "Branch count", "Branches", 1, 16, 1, r => r.BranchCount, (r, v) => r.BranchCount = (int)v, Branches),
        new("branchStart", "Crown start", "Branches", 0, 0.9f, 0.01f, r => r.BranchStart, (r, v) => r.BranchStart = v, r => Branches(r) || r.Foliage is FoliageKind.Tiers or FoliageKind.Leaves),
        new("branchAngle", "Branch angle", "Branches", 10, 110, 1, r => r.BranchAngle, (r, v) => r.BranchAngle = v, Branches),
        new("branchLength", "Crown width", "Branches", 0.05f, 1, 0.01f, r => r.BranchLength, (r, v) => r.BranchLength = v, r => Branches(r) || r.Foliage == FoliageKind.Tiers),

        new("clumps", "Clumps", "Foliage", 1, 40, 1, r => r.ClumpCount, (r, v) => r.ClumpCount = (int)v, Clumps),
        new("clumpSize", "Clump size", "Foliage", 0.05f, 8, 0.01f, r => r.ClumpSize, (r, v) => r.ClumpSize = v, r => r.Foliage == FoliageKind.Clumps),
        new("flatten", "Clump height", "Foliage", 0.3f, 1.3f, 0.01f, r => r.ClumpFlatten, (r, v) => r.ClumpFlatten = v, Clumps),
        new("density", "Leaf density", "Foliage", 0.05f, 1, 0.01f, r => r.Density, (r, v) => r.Density = v, Cards),
        new("leafSize", "Leaf size", "Foliage", 0.01f, 6, 0.01f, r => r.LeafSize, (r, v) => r.LeafSize = v, r => Cards(r) || Leaves(r)),
        new("leafCount", "Leaves per stem", "Foliage", 1, 80, 1, r => r.LeafCount, (r, v) => r.LeafCount = (int)v, Leaves),

        new("flowerSize", "Flower size", "Flowers", 0, 1, 0.01f, r => r.FlowerSize, (r, v) => r.FlowerSize = v, r => r.Foliage is FoliageKind.Leaves or FoliageKind.None),
        new("petals", "Petals", "Flowers", 3, 16, 1, r => r.PetalCount, (r, v) => r.PetalCount = (int)v, r => r.FlowerSize > 0 && r.Foliage is (FoliageKind.Leaves or FoliageKind.None)),

        new("colorVar", "Colour variation", "Colour", 0, 0.5f, 0.01f, r => r.ColorVariation, (r, v) => r.ColorVariation = v, Always),

        // Newer rows go last: a variation's seed then still changes the older ones the same way.
        new("bulge", "Bulge", "Shape", 0, 2, 0.01f, r => r.Bulge, (r, v) => r.Bulge = v, r => r.StemForm == StemForm.Tube),
        new("snap", "Broken off", "Dead wood", 0, 0.95f, 0.01f, r => r.Snap, (r, v) => r.Snap = v, IsBare),
        new("fallen", "Lying down", "Dead wood", 0, 1, 1, r => r.Fallen, (r, v) => r.Fallen = (int)v, IsBare),
        new("stilts", "Stilt roots", "Roots", 0, 16, 1, r => r.StiltRoots, (r, v) => r.StiltRoots = (int)v, r => r.StemForm == StemForm.Tube),
        new("stiltHeight", "Root height", "Roots", 0.02f, 0.6f, 0.01f, r => r.StiltHeight, (r, v) => r.StiltHeight = v, Stilts),
        new("stiltSpread", "Root spread", "Roots", 0.02f, 0.6f, 0.01f, r => r.StiltSpread, (r, v) => r.StiltSpread = v, Stilts),
        new("weep", "Weep", "Foliage", 0, 3, 0.01f, r => r.Weep, (r, v) => r.Weep = v, r => r.Foliage == FoliageKind.Clumps),
        new("frondWidth", "Frond width", "Foliage", 0.02f, 0.8f, 0.01f, r => r.FrondWidth, (r, v) => r.FrondWidth = v, r => r.Foliage == FoliageKind.Fronds),
        new("frondDroop", "Frond droop", "Foliage", 0, 2, 0.01f, r => r.FrondDroop, (r, v) => r.FrondDroop = v, r => r.Foliage == FoliageKind.Fronds),
    ];

    /// <summary>
    /// A sibling of <paramref name="source"/>: new seed, and every unlocked parameter nudged
    /// around its current value. Strength 0 only changes the seed.
    /// </summary>
    public static PlantRecipe Mutate(PlantRecipe source, float strength, ulong seed, IReadOnlySet<string>? locked = null)
    {
        var rng = new Rng(seed);
        var result = source.Clone();
        if (locked?.Contains("seed") != true) result.Seed = rng.Next() % 1_000_000;
        foreach (var p in All)
        {
            float amount = rng.Signed(); // always drawn, so a lock never changes the other parameters
            if (!p.AppliesTo(source) || p.Key is "levels" or "voxels" or "outline" || locked?.Contains(p.Key) == true) continue;
            float value = p.Get(source);
            // Relative, so grass blades don't suddenly become a metre thick.
            float reach = p.Min < 0 ? (p.Max - p.Min) * 0.3f : value;
            p.SetClamped(result, value + reach * amount * strength);
        }
        return result;
    }
}
