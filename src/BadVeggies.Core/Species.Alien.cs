namespace BadVeggies.Core;

public static partial class Species
{
    /// <summary>
    /// Not of this world, but all of the same one: plum-coloured skin, pale flesh, and light in two colours.
    /// Teal is harmless, amber is bait.
    /// </summary>
    private static PlantRecipe[] Alien() =>
    [
        new()
        {
            Name = "Lantern Cap", Species = "Lantern Cap", TriangleBudget = 2200, Height = 6.2f, StemRadius = 0.36f, Taper = 0.55f,
            RootFlare = 0.9f, Gnarl = 0.3f, Bulge = 0.12f, BranchLevels = 1, BranchCount = 4, BranchStart = 0.36f, BranchAngle = 72,
            BranchLength = 0.4f, Foliage = FoliageKind.Caps, ClumpSize = 2.3f, CupHeight = 0.62f, RimCurl = -0.3f, SpotCount = 26,
            StrandCount = 34, StrandLength = 0.62f, Bark = BarkKind.Veined, StemColor = "#6E5A78", StemTopColor = "#B59CB4",
            FoliageColor = "#7A3560", FoliageTopColor = "#3A2150", FlowerColor = "#D9C8D8", HeartColor = "#CDB9C4",
            Glow = 1.6f, GlowTips = 1, GlowInside = 0.75f, GlowSpots = 0.55f, GlowVeins = 0.6f, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Maw Pitcher", Species = "Maw Pitcher", TriangleBudget = 2200, StemCount = 3, Height = 0.22f, HeightVariation = 0.3f,
            StemRadius = 0.13f, Taper = 0.2f, RootFlare = 0.5f, BaseSpread = 0.75f, Lean = 24, Gnarl = 0.15f, Foliage = FoliageKind.Pitchers,
            ClumpSize = 0.72f, CupHeight = 3.3f, RimCurl = 0.35f, SpotCount = 26, ToothCount = 18, LeafCount = 14, LeafSize = 1.8f,
            FrondWidth = 0.26f, FrondDroop = 0.75f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined, StemColor = "#5E4A62",
            StemTopColor = "#7D5C78", FoliageColor = "#4A2A52", FoliageTopColor = "#93466A", FlowerColor = "#C2385A", HeartColor = "#D8B49A",
            Glow = 1.6f, GlowTips = 0.35f, GlowInside = 1, GlowSpots = 0.5f, GlowVeins = 0.45f, GlowColor = "#FFA02E",
        },
        new()
        {
            Name = "Starmoss", Species = "Starmoss", TriangleBudget = 260, StemForm = StemForm.Ribbon, StemCount = 46, Height = 0.24f,
            HeightVariation = 0.5f, StemRadius = 0.017f, BaseSpread = 0.24f, Lean = 50, Gnarl = 0.12f, Droop = 0.35f,
            FruitPlace = FruitPlace.Tip, FruitSize = 0.034f, FruitLength = 1.2f, FruitHang = 0, BloomCount = 9,
            FoliageColor = "#3C2A55", FoliageTopColor = "#7C4C86", FruitColor = "#8FE8DA",
            Glow = 1.6f, GlowTips = 0.55f, GlowFruit = 1, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Corkscrew Tree", Species = "Corkscrew Tree", TriangleBudget = 2000, Height = 7.5f, StemRadius = 0.3f, Taper = 0.6f,
            RootFlare = 1, Gnarl = 0.05f, Coil = 0.13f, CoilTurns = 2.6f, BranchStart = 0.3f, Foliage = FoliageKind.Fronds, LeafCount = 17,
            LeafSize = 2.8f, FrondWidth = 0.26f, FrondDroop = 1, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Stem, FruitShape = FruitShape.Drop, FruitSize = 0.5f, FruitLength = 1.9f, FruitCount = 12, FruitCap = 0.7f,
            StemColor = "#5E4A6E", StemTopColor = "#A98CB0", FoliageColor = "#4A2558", FoliageTopColor = "#A2447A",
            FruitColor = "#4A2A5C", FruitTipColor = "#3E6E7A",
            Glow = 1.6f, GlowTips = 0.5f, GlowFruit = 0.85f, GlowVeins = 0.5f, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Bladder Tree", Species = "Bladder Tree", TriangleBudget = 2400, Height = 4.6f, StemRadius = 0.26f, Taper = 0.6f,
            RootFlare = 0.8f, Gnarl = 0.4f, Droop = -0.3f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.3f, BranchAngle = 66,
            BranchLength = 0.52f, Crown = CrownShape.Round, Foliage = FoliageKind.Fronds, LeafCount = 5, LeafSize = 0.75f, FrondWidth = 0.34f,
            FrondDroop = 1.1f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined, FruitPlace = FruitPlace.Tip, FruitShape = FruitShape.Drop,
            FruitSize = 1.05f, FruitLength = 1.25f, FruitHang = 0, FruitRibs = 0.25f, StemColor = "#4E3B58", StemTopColor = "#8E6E92",
            FoliageColor = "#3E2150", FoliageTopColor = "#8A3C70", FruitColor = "#7A2F62", FruitTipColor = "#8E5A86",
            Glow = 1.4f, GlowTips = 0.3f, GlowFruit = 0.5f, GlowVeins = 0.5f, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Grasping Bush", Species = "Grasping Bush", TriangleBudget = 1500, StemCount = 15, Height = 2, HeightVariation = 0.45f,
            StemRadius = 0.085f, Taper = 0.8f, RootFlare = 0.6f, BaseSpread = 0.3f, Lean = 48, Gnarl = 0.16f, Droop = 0.15f, TipCurl = 1.1f,
            Bark = BarkKind.Veined, StemColor = "#4A2A52", StemTopColor = "#C0507A",
            Glow = 1.6f, GlowTips = 0.9f, GlowVeins = 0.4f, GlowColor = "#FFA02E",
        },
        new()
        {
            Name = "Shardback", Species = "Shardback", TriangleBudget = 1300, StemCount = 3, Height = 0.32f, HeightVariation = 0.5f,
            StemRadius = 0.1f, Taper = 0.2f, BaseSpread = 0.42f, Lean = 14, Gnarl = 0.1f, Foliage = FoliageKind.Bodies, ClumpSize = 0.4f,
            ClumpFlatten = 0.95f, Bark = BarkKind.Veined, FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Crystal, FruitSize = 0.1f,
            FruitLength = 4.4f, FruitCount = 36, StemColor = "#4E3B58", FoliageColor = "#3E2150", FoliageTopColor = "#8A3C70",
            FruitColor = "#4A6A90", FruitTipColor = "#BDF5EC",
            Glow = 1.6f, GlowFruit = 0.7f, GlowVeins = 0.25f, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Spore Puffer", Species = "Spore Puffer", TriangleBudget = 1200, StemCount = 5, Height = 0.75f, HeightVariation = 0.6f,
            StemRadius = 0.07f, Taper = 0.3f, RootFlare = 0.8f, BaseSpread = 0.55f, Lean = 22, Gnarl = 0.2f, Foliage = FoliageKind.Caps,
            ClumpSize = 0.42f, CupHeight = 0.95f, RimCurl = -1, SpotCount = 18, Bark = BarkKind.Veined, StemColor = "#8E7690",
            StemTopColor = "#B59CB4", FoliageColor = "#8E4A68", FoliageTopColor = "#4A2458", FlowerColor = "#F0D0A0", HeartColor = "#D8B49A",
            Glow = 1.6f, GlowInside = 0.7f, GlowSpots = 0.9f, GlowVeins = 0.15f, GlowColor = "#FFA02E",
        },
        new()
        {
            Name = "Curlgrass", Species = "Curlgrass", TriangleBudget = 340, StemForm = StemForm.Ribbon, StemCount = 24, Height = 0.95f,
            HeightVariation = 0.5f, StemRadius = 0.021f, BaseSpread = 0.2f, Lean = 24, Gnarl = 0.06f, TipCurl = 0.9f,
            FoliageColor = "#2E2350", FoliageTopColor = "#9A4C86",
            Glow = 1.4f, GlowTips = 0.7f, GlowColor = "#2FE6CF",
        },
        new()
        {
            Name = "Snare Vine", Species = "Snare Vine", TriangleBudget = 900, Vine = VineForm.Ground, StemCount = 9, Height = 1.5f,
            HeightVariation = 0.35f, StemRadius = 0.022f, Taper = 0.6f, BaseSpread = 0.6f, Lean = 30, Gnarl = 0.5f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f, Foliage = FoliageKind.Vine, LeafCount = 6,
            LeafSize = 0.24f, LeafShape = LeafShape.Palmate, Bark = BarkKind.Veined, FruitPlace = FruitPlace.Stem, FruitShape = FruitShape.Round,
            FruitSize = 0.09f, FruitCount = 3, FruitHang = -0.6f, StemColor = "#4E3B58", FoliageColor = "#3A1E48", FoliageTopColor = "#8E3E6C",
            FruitColor = "#8A3A3A", FruitTipColor = "#FFC070",
            Glow = 1.6f, GlowFruit = 1, GlowVeins = 0.7f, GlowColor = "#FFA02E",
        },
    ];
}
