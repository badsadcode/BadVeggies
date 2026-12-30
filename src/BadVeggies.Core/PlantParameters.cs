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
    /// <summary>Vines follow a surface, so nothing that shapes a standing stem applies to them.</summary>
    private static bool OwnStem(PlantRecipe r) => r.Vine == VineForm.None;

    /// <summary>Whether a current can bend it: grasses, and strands that grow under water.</summary>
    private static bool InWater(PlantRecipe r) => r.Vine == VineForm.Water || r.StemForm == StemForm.Ribbon;

    public static bool HasFruit(PlantRecipe r) => r.FruitSize > 0 && !IsBare(r);
    public static bool HasFlowers(PlantRecipe r) => r.FlowerSize > 0 && CanFlower(r);
    private static bool CanFlower(PlantRecipe r) => r.Foliage is FoliageKind.Leaves or FoliageKind.None or FoliageKind.Pads;
    /// <summary>Mushroom caps or pitchers.</summary>
    public static bool HasCups(PlantRecipe r) => r.Foliage is FoliageKind.Caps or FoliageKind.Pitchers;
    /// <summary>Whether <see cref="PlantRecipe.GlowTips"/> has anything to light up.</summary>
    private static bool HasTips(PlantRecipe r) => r.Vine == VineForm.None && (r.StemForm == StemForm.Ribbon || r.Foliage is FoliageKind.Leaves or FoliageKind.Fronds || HasCurls(r)) || HasCups(r) || HasPads(r);
    /// <summary>Leaves on the water that are shapes of their own, not one painted sheet.</summary>
    internal static bool HasPads(PlantRecipe r) => r.Foliage == FoliageKind.Pads && !PadPlacement.IsMat(r);
    /// <summary>Whether the ends of bare stems roll up, and can glow.</summary>
    public static bool HasCurls(PlantRecipe r) => r.TipCurl > 0 && IsBare(r) && r.Snap == 0;
    public static bool Glows(PlantRecipe r) => r.Glow > 0 && (r.GlowTips > 0 && HasTips(r) || r.GlowInside > 0 && HasCups(r) || r.GlowSpots > 0 && HasSpots(r)
        || r.GlowFlowers > 0 && HasFlowers(r) || r.GlowFruit > 0 && HasFruit(r) || r.GlowVeins > 0 && r.Bark == BarkKind.Veined && r.StemForm == StemForm.Tube);
    private static bool HasSpots(PlantRecipe r) => HasCups(r) && r.SpotCount > 0;
    private static bool Stilts(PlantRecipe r) => r.StemForm == StemForm.Tube && r.StiltRoots > 0;
    private static bool Branches(PlantRecipe r) => r.BranchLevels > 0;
    private static bool Clumps(PlantRecipe r) => r.Foliage is FoliageKind.Clumps or FoliageKind.Tiers;
    private static bool Leaves(PlantRecipe r) => r.Foliage is FoliageKind.Leaves or FoliageKind.Fronds or FoliageKind.Vine or FoliageKind.Pads or FoliageKind.Pitchers;
    private static bool Cards(PlantRecipe r) => Clumps(r) && r.Style is (PlantStyle.Stylized or PlantStyle.Realistic)
        || r.Foliage == FoliageKind.Tiers && r.Style == PlantStyle.Retro;

    /// <summary>Whether <see cref="PlantRecipe.ConiferForm"/> makes a difference.</summary>
    public static bool HasConiferForms(PlantRecipe r) =>
        r.Foliage == FoliageKind.Tiers && r.Style is (PlantStyle.Stylized or PlantStyle.Realistic) && r.LeafShape == LeafShape.Needle;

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
        new("flare", "Root flare", "Shape", 0, 1.5f, 0.01f, r => r.RootFlare, (r, v) => r.RootFlare = v, r => r.StemForm == StemForm.Tube && OwnStem(r)),
        new("spread", "Base spread", "Shape", 0, 2, 0.01f, r => r.BaseSpread, (r, v) => r.BaseSpread = v, r => r.StemCount > 1),
        new("lean", "Lean", "Shape", 0, 80, 1, r => r.Lean, (r, v) => r.Lean = v, Always),
        new("gnarl", "Gnarl", "Shape", 0, 1, 0.01f, r => r.Gnarl, (r, v) => r.Gnarl = v, Always),
        new("droop", "Droop", "Shape", -1, 2, 0.01f, r => r.Droop, (r, v) => r.Droop = v, OwnStem),

        new("levels", "Branch levels", "Branches", 0, 2, 1, r => r.BranchLevels, (r, v) => r.BranchLevels = (int)v, r => r.Foliage != FoliageKind.Tiers),
        new("branches", "Branch count", "Branches", 1, 16, 1, r => r.BranchCount, (r, v) => r.BranchCount = (int)v, Branches),
        new("branchStart", "Crown start", "Branches", 0, 0.9f, 0.01f, r => r.BranchStart, (r, v) => r.BranchStart = v, r => Branches(r) || r.Foliage is FoliageKind.Tiers or FoliageKind.Leaves),
        new("branchAngle", "Branch angle", "Branches", 10, 110, 1, r => r.BranchAngle, (r, v) => r.BranchAngle = v, Branches),
        new("branchLength", "Crown width", "Branches", 0.05f, 1, 0.01f, r => r.BranchLength, (r, v) => r.BranchLength = v, r => Branches(r) || r.Foliage == FoliageKind.Tiers),

        new("clumps", "Clumps", "Foliage", 1, 40, 1, r => r.ClumpCount, (r, v) => r.ClumpCount = (int)v, Clumps),
        new("clumpSize", "Clump size", "Foliage", 0.05f, 8, 0.01f, r => r.ClumpSize, (r, v) => r.ClumpSize = v, r => r.Foliage is FoliageKind.Clumps or FoliageKind.Bodies || HasCups(r)),
        new("flatten", "Clump height", "Foliage", 0.05f, 1.5f, 0.01f, r => r.ClumpFlatten, (r, v) => r.ClumpFlatten = v, r => Clumps(r) || r.Foliage == FoliageKind.Bodies),
        new("density", "Leaf density", "Foliage", 0.05f, 1, 0.01f, r => r.Density, (r, v) => r.Density = v, Cards),
        new("leafSize", "Leaf size", "Foliage", 0.01f, 6, 0.01f, r => r.LeafSize, (r, v) => r.LeafSize = v, r => Cards(r) || Leaves(r)),
        new("leafCount", "Leaves per stem", "Foliage", 1, 80, 1, r => r.LeafCount, (r, v) => r.LeafCount = (int)v, Leaves),

        new("flowerSize", "Flower size", "Flowers", 0, 1, 0.01f, r => r.FlowerSize, (r, v) => r.FlowerSize = v, CanFlower),
        new("petals", "Petals", "Flowers", 3, 16, 1, r => r.PetalCount, (r, v) => r.PetalCount = (int)v, HasFlowers),

        new("colorVar", "Colour variation", "Colour", 0, 0.5f, 0.01f, r => r.ColorVariation, (r, v) => r.ColorVariation = v, Always),

        // Newer rows go last: a variation's seed then still changes the older ones the same way.
        new("bulge", "Bulge", "Shape", 0, 2, 0.01f, r => r.Bulge, (r, v) => r.Bulge = v, r => r.StemForm == StemForm.Tube && OwnStem(r)),
        new("snap", "Broken off", "Dead wood", 0, 0.95f, 0.01f, r => r.Snap, (r, v) => r.Snap = v, IsBare),
        new("fallen", "Lying down", "Dead wood", 0, 1, 1, r => r.Fallen, (r, v) => r.Fallen = (int)v, IsBare),
        new("stilts", "Stilt roots", "Roots", 0, 16, 1, r => r.StiltRoots, (r, v) => r.StiltRoots = (int)v, r => r.StemForm == StemForm.Tube),
        new("stiltHeight", "Root height", "Roots", 0.02f, 0.6f, 0.01f, r => r.StiltHeight, (r, v) => r.StiltHeight = v, Stilts),
        new("stiltSpread", "Root spread", "Roots", 0.02f, 0.6f, 0.01f, r => r.StiltSpread, (r, v) => r.StiltSpread = v, Stilts),
        new("weep", "Weep", "Foliage", 0, 3, 0.01f, r => r.Weep, (r, v) => r.Weep = v, r => r.Foliage == FoliageKind.Clumps),
        new("frondWidth", "Frond width", "Foliage", 0.02f, 0.8f, 0.01f, r => r.FrondWidth, (r, v) => r.FrondWidth = v, r => r.Foliage is FoliageKind.Fronds or FoliageKind.Pitchers || r.Vine == VineForm.Water),
        new("frondDroop", "Frond droop", "Foliage", 0, 2, 0.01f, r => r.FrondDroop, (r, v) => r.FrondDroop = v, r => r.Foliage is FoliageKind.Fronds or FoliageKind.Pitchers),
        new("vineRadius", "Pillar radius", "Shape", 0.03f, 3, 0.01f, r => r.VineRadius, (r, v) => r.VineRadius = v, r => r.Vine == VineForm.Pole),
        new("heart", "Flower heart", "Flowers", 0.1f, 0.8f, 0.01f, r => r.HeartSize, (r, v) => r.HeartSize = v, HasFlowers),
        new("flowerTilt", "Flower tilt", "Flowers", 0, 1, 0.01f, r => r.FlowerTilt, (r, v) => r.FlowerTilt = v, HasFlowers),
        new("fruitSize", "Fruit size", "Fruit", 0, 1, 0.001f, r => r.FruitSize, (r, v) => r.FruitSize = v, r => !IsBare(r)),
        new("fruitLength", "Fruit length", "Fruit", 0.3f, 12, 0.05f, r => r.FruitLength, (r, v) => r.FruitLength = v, HasFruit),
        new("fruitCount", "Fruit count", "Fruit", 1, 120, 1, r => r.FruitCount, (r, v) => r.FruitCount = (int)v, r => HasFruit(r) && r.FruitPlace is not (FruitPlace.Tip or FruitPlace.Root)),
        new("fruitHang", "Hang", "Fruit", -1, 1, 0.05f, r => r.FruitHang, (r, v) => r.FruitHang = v, r => HasFruit(r) && r.FruitPlace is not (FruitPlace.Ground or FruitPlace.Root)),
        new("fruitCap", "Cap leaves", "Fruit", -3, 3, 0.05f, r => r.FruitCap, (r, v) => r.FruitCap = v, HasFruit),
        new("fruitRibs", "Ribs", "Fruit", 0, 1, 0.01f, r => r.FruitRibs, (r, v) => r.FruitRibs = v, r => HasFruit(r) && r.FruitShape != FruitShape.Cluster),
        new("fruitShown", "Out of the soil", "Fruit", 0.05f, 1, 0.01f, r => r.FruitShown, (r, v) => r.FruitShown = v, r => HasFruit(r) && r.FruitPlace == FruitPlace.Root),
        new("current", "Current", "Water", 0, 1, 0.01f, r => r.Current, (r, v) => r.Current = v, InWater),
        new("padRim", "Leaf rim", "Water", 0, 0.3f, 0.01f, r => r.PadRim, (r, v) => r.PadRim = v, r => r.Foliage == FoliageKind.Pads),
        new("stiff", "Rigid", "Water", 0, 1, 1, r => r.Stiff, (r, v) => r.Stiff = (int)v, r => r.Stiff > 0 || r.Foliage == FoliageKind.Bodies || IsBare(r)),
        new("planar", "Flat fan", "Branches", 0, 1, 0.01f, r => r.Planar, (r, v) => r.Planar = v, Branches),
        new("flowerCup", "Flower cup", "Flowers", 0, 1, 0.01f, r => r.FlowerCup, (r, v) => r.FlowerCup = v, HasFlowers),
        new("blooms", "Blooming stems", "Flowers", 0, 80, 1, r => r.BloomCount, (r, v) => r.BloomCount = (int)v, r => r.StemCount > 1 && (HasFlowers(r) || HasFruit(r) && r.FruitPlace == FruitPlace.Tip)),
        new("cupHeight", "Cup height", "Cups", 0.1f, 6, 0.05f, r => r.CupHeight, (r, v) => r.CupHeight = v, HasCups),
        new("rimCurl", "Rim curl", "Cups", -1, 1, 0.01f, r => r.RimCurl, (r, v) => r.RimCurl = v, HasCups),
        new("spots", "Spots", "Cups", 0, 60, 1, r => r.SpotCount, (r, v) => r.SpotCount = (int)v, HasCups),
        new("strands", "Strands", "Cups", 0, 60, 1, r => r.StrandCount, (r, v) => r.StrandCount = (int)v, r => r.Foliage == FoliageKind.Caps),
        new("strandLength", "Strand length", "Cups", 0.05f, 3, 0.01f, r => r.StrandLength, (r, v) => r.StrandLength = v, r => r.Foliage == FoliageKind.Caps && r.StrandCount > 0),
        new("teeth", "Teeth", "Cups", 0, 40, 1, r => r.ToothCount, (r, v) => r.ToothCount = (int)v, r => r.Foliage == FoliageKind.Pitchers),
        new("glow", "Strength", "Glow", 0, 4, 0.05f, r => r.Glow, (r, v) => r.Glow = v, r => !IsBare(r) || r.Bark == BarkKind.Veined),
        new("glowTips", "Tips", "Glow", 0, 1, 0.01f, r => r.GlowTips, (r, v) => r.GlowTips = v, r => r.Glow > 0 && HasTips(r)),
        new("glowInside", "Inside", "Glow", 0, 1, 0.01f, r => r.GlowInside, (r, v) => r.GlowInside = v, r => r.Glow > 0 && HasCups(r)),
        new("glowSpots", "Spots", "Glow", 0, 1, 0.01f, r => r.GlowSpots, (r, v) => r.GlowSpots = v, r => r.Glow > 0 && HasSpots(r)),
        new("glowFruit", "Fruit", "Glow", 0, 1, 0.01f, r => r.GlowFruit, (r, v) => r.GlowFruit = v, r => r.Glow > 0 && HasFruit(r)),
        new("glowVeins", "Veins", "Glow", 0, 1, 0.01f, r => r.GlowVeins, (r, v) => r.GlowVeins = v, r => r.Glow > 0 && r.Bark == BarkKind.Veined && r.StemForm == StemForm.Tube),
        new("coil", "Corkscrew", "Shape", 0, 0.4f, 0.01f, r => r.Coil, (r, v) => r.Coil = v, OwnStem),
        new("coilTurns", "Corkscrew turns", "Shape", 0.25f, 5, 0.05f, r => r.CoilTurns, (r, v) => r.CoilTurns = v, r => OwnStem(r) && r.Coil > 0),
        new("tipCurl", "Curled tips", "Shape", 0, 2.5f, 0.05f, r => r.TipCurl, (r, v) => r.TipCurl = v, OwnStem),
        new("glowFlowers", "Flowers", "Glow", 0, 1, 0.01f, r => r.GlowFlowers, (r, v) => r.GlowFlowers = v, r => r.Glow > 0 && HasFlowers(r)),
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
            if (!p.AppliesTo(source) || p.Key is "levels" or "voxels" or "outline" or "stiff" || locked?.Contains(p.Key) == true) continue;
            float value = p.Get(source);
            // Relative, so grass blades don't suddenly become a metre thick.
            float reach = p.Min < 0 ? (p.Max - p.Min) * (p.Group == "Fruit" ? 0.05f : 0.3f) : value;
            p.SetClamped(result, value + reach * amount * strength);
        }
        return result;
    }
}
