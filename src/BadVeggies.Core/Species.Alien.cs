namespace BadVeggies.Core;

// Not of this world, but all of the same one: plum-coloured skin, pale flesh, and light in two colours.
// Teal is harmless, amber is bait.
public static partial class Species
{
    private static PlantRecipe[] AlienTrees() =>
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
            Name = "Strider Tree", Species = "Strider Tree", TriangleBudget = 2400, Height = 7, StemRadius = 0.22f, Taper = 0.5f,
            Gnarl = 0.2f, StiltRoots = 9, StiltHeight = 0.42f, StiltSpread = 0.3f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.62f,
            BranchAngle = 70, BranchLength = 0.6f, Crown = CrownShape.Flat, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 1.3f,
            ClumpFlatten = 0.38f, LeafSize = 0.7f, Density = 0.55f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Drop, FruitSize = 0.2f, FruitLength = 2.4f, FruitCount = 26,
            StemColor = "#54405E", StemTopColor = "#8E7098", FoliageColor = "#35204E", FoliageTopColor = "#8A4C94", FruitColor = "#4E6A86",
            FruitTipColor = "#A8F0E2", Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 1, GlowVeins = 0.45f,
        },
        new()
        {
            Name = "Terrace Tree", Species = "Terrace Tree", TriangleBudget = 2000, Height = 5.5f, StemRadius = 0.28f, Taper = 0.6f,
            RootFlare = 0.9f, Gnarl = 0.45f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.25f, BranchAngle = 78, BranchLength = 0.42f,
            Crown = CrownShape.Cone, Foliage = FoliageKind.Bodies, ClumpSize = 1.05f, ClumpFlatten = 0.14f, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Drop, FruitSize = 0.16f, FruitLength = 1.8f, FruitCount = 34,
            StemColor = "#6A5668", StemTopColor = "#A48A9C", FoliageColor = "#8E4A5E", FoliageTopColor = "#D9A088", FruitColor = "#5E3A50",
            FruitTipColor = "#FFD08A", Glow = 1.6f, GlowColor = "#FFA02E", GlowFruit = 1, GlowVeins = 0.4f,
        },
        new()
        {
            Name = "Veil Willow", Species = "Veil Willow", TriangleBudget = 2400, Height = 7.5f, StemRadius = 0.34f, Taper = 0.7f,
            RootFlare = 0.8f, Gnarl = 0.45f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.42f, BranchAngle = 62,
            BranchLength = 0.45f, Foliage = FoliageKind.Clumps, ClumpCount = 24, ClumpSize = 1.15f, Weep = 2.4f, LeafSize = 0.7f,
            Density = 0.55f, LeafShape = LeafShape.Needle, Bark = BarkKind.Veined, FruitPlace = FruitPlace.Crown,
            FruitShape = FruitShape.Round, FruitSize = 0.17f, FruitCount = 44, StemColor = "#4A3C5A", StemTopColor = "#7E6A8E",
            FoliageColor = "#233A5E", FoliageTopColor = "#7A8EC0", FruitColor = "#6FC8C4", FruitTipColor = "#D0FFF4", Glow = 1.6f,
            GlowColor = "#2FE6CF", GlowFruit = 1, GlowVeins = 0.5f, Seed = 4,
        },
        new()
        {
            Name = "Shard Spire", Species = "Shard Spire", TriangleBudget = 1600, Height = 6, StemRadius = 0.42f, Taper = 0.95f,
            RootFlare = 0.5f, Lean = 10, Gnarl = 0.12f, Droop = 0.35f, BranchStart = 0.12f, Foliage = FoliageKind.Fronds, LeafCount = 9,
            LeafSize = 1.3f, FrondWidth = 0.14f, FrondDroop = 0.3f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Stem, FruitShape = FruitShape.Crystal, FruitSize = 0.25f, FruitLength = 5, FruitCount = 22,
            FruitHang = -0.45f, StemColor = "#3E3450", StemTopColor = "#6E5C86", FoliageColor = "#3A2A58", FoliageTopColor = "#7C6AAE",
            FruitColor = "#4A5A90", FruitTipColor = "#C8F6F0", Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 0.8f, GlowTips = 0.6f,
            GlowVeins = 0.35f,
        },
        new()
        {
            Name = "Parasol Tree", Species = "Parasol Tree", TriangleBudget = 2600, Height = 5.5f, StemRadius = 0.24f, Taper = 0.6f,
            RootFlare = 0.9f, Gnarl = 0.35f, Droop = -0.35f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.3f, BranchAngle = 52,
            BranchLength = 0.55f, Foliage = FoliageKind.Caps, ClumpSize = 0.95f, CupHeight = 0.42f, RimCurl = 0.25f, SpotCount = 8,
            Bark = BarkKind.Veined, StemColor = "#7A6A72", StemTopColor = "#C4B0B4", FoliageColor = "#A8564E", FoliageTopColor = "#5E2A4A",
            FlowerColor = "#F0D8B8", HeartColor = "#E0C4A4", Glow = 1.6f, GlowColor = "#FFA02E", GlowTips = 0.5f, GlowInside = 0.8f,
            GlowSpots = 0.4f, GlowVeins = 0.3f,
        },
        new()
        {
            Name = "Reservoir Tree", Species = "Reservoir Tree", TriangleBudget = 1800, Height = 5, StemRadius = 0.55f, Taper = 0.75f,
            RootFlare = 0.35f, Bulge = 1.5f, Gnarl = 0.12f, BranchLevels = 1, BranchCount = 6, BranchStart = 0.8f, BranchAngle = 58,
            BranchLength = 0.3f, Foliage = FoliageKind.Fronds, LeafCount = 7, LeafSize = 1.2f, FrondWidth = 0.18f, FrondDroop = 0.9f,
            LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined, StemColor = "#7A5C74", StemTopColor = "#A8849C",
            FoliageColor = "#2E3A5E", FoliageTopColor = "#7C7ABE", Glow = 1.6f, GlowColor = "#2FE6CF", GlowTips = 0.7f, GlowVeins = 1,
            FruitPlace = FruitPlace.Tip, FruitShape = FruitShape.Drop, FruitSize = 0.42f, FruitLength = 1.4f, FruitHang = 0.3f,
            FruitColor = "#4E6A86", FruitTipColor = "#A8F0E2", GlowFruit = 0.9f,
        },
        new()
        {
            Name = "Cinder Spruce", Species = "Cinder Spruce", TriangleBudget = 1500, Height = 9, StemRadius = 0.2f, Taper = 0.85f,
            RootFlare = 0.5f, Gnarl = 0.08f, BranchStart = 0.14f, BranchLength = 0.24f, Foliage = FoliageKind.Tiers, ClumpCount = 8,
            ClumpFlatten = 0.95f, LeafSize = 1, Density = 0.6f, LeafShape = LeafShape.Needle, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Drop, FruitSize = 0.2f, FruitLength = 1.8f, FruitCount = 36,
            StemColor = "#3E3038", StemTopColor = "#5E4850", FoliageColor = "#3A1A2E", FoliageTopColor = "#A8405A", FruitColor = "#8A3A2A",
            FruitTipColor = "#FFC070", Glow = 1.6f, GlowColor = "#FFA02E", GlowFruit = 1, GlowVeins = 0.8f,
        },
        new()
        {
            Name = "Braidwood", Species = "Braidwood", TriangleBudget = 2400, StemCount = 3, Height = 7, HeightVariation = 0.15f,
            StemRadius = 0.17f, Taper = 0.55f, RootFlare = 0.8f, BaseSpread = 0.12f, Gnarl = 0.04f, Coil = 0.07f, CoilTurns = 2.4f,
            BranchLevels = 1, BranchCount = 5, BranchStart = 0.68f, BranchAngle = 58, BranchLength = 0.36f, Foliage = FoliageKind.Clumps,
            ClumpCount = 13, ClumpSize = 1.1f, ClumpFlatten = 0.75f, LeafSize = 0.7f, Density = 0.55f, LeafShape = LeafShape.Round,
            Bark = BarkKind.Veined, StemColor = "#6A4E6E", StemTopColor = "#A88AB0", FoliageColor = "#5A2450", FoliageTopColor = "#D07A9A",
            FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Round, FruitSize = 0.14f, FruitCount = 24, FruitColor = "#5EA8A8",
            FruitTipColor = "#C8FFF2", Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 0.9f, GlowVeins = 0.7f, Seed = 4,
        },
    ];

    private static PlantRecipe[] AlienPlants() =>
    [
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
            Name = "Watching Stalks", Species = "Watching Stalks", TriangleBudget = 1400, StemCount = 9, Height = 1.5f,
            HeightVariation = 0.45f, StemRadius = 0.035f, Taper = 0.35f, RootFlare = 0.8f, BaseSpread = 0.28f, Lean = 26, Gnarl = 0.35f,
            Droop = 0.25f, Foliage = FoliageKind.Leaves, LeafArrangement = LeafArrangement.Spiral, LeafCount = 3, LeafSize = 0.2f,
            FruitPlace = FruitPlace.Tip, FruitShape = FruitShape.Eye, FruitSize = 0.24f, FruitLength = 1, FruitHang = 0.55f,
            FruitCap = 0.7f, Bark = BarkKind.Veined, StemColor = "#5E4560", StemTopColor = "#A07A98", FoliageColor = "#4A2A52",
            FoliageTopColor = "#93466A", FruitColor = "#E8D8C8", FruitTipColor = "#1A0A0E", Glow = 1.6f, GlowColor = "#FFA02E",
            GlowFruit = 0.6f, GlowVeins = 0.4f,
        },
        new()
        {
            Name = "Lure Blossom", Species = "Lure Blossom", TriangleBudget = 700, StemCount = 3, Height = 1.1f, HeightVariation = 0.5f,
            StemRadius = 0.04f, Taper = 0.3f, RootFlare = 0.8f, BaseSpread = 0.35f, Lean = 20, Gnarl = 0.2f, Foliage = FoliageKind.Leaves,
            LeafArrangement = LeafArrangement.Spiral, LeafCount = 9, LeafSize = 0.5f, BranchStart = 0.04f, FlowerSize = 0.8f,
            PetalCount = 11, FlowerCup = 0.35f, FlowerTilt = 0.35f, HeartSize = 0.36f, StemColor = "#5E4A62", FoliageColor = "#3A2348",
            FoliageTopColor = "#7E4470", FlowerColor = "#C2385A", HeartColor = "#FFC46A", Glow = 1.6f, GlowColor = "#FFA02E",
            GlowFlowers = 1,
        },
        new()
        {
            Name = "Moonbell", Species = "Moonbell", TriangleBudget = 700, StemCount = 9, Height = 0.75f, HeightVariation = 0.4f,
            StemRadius = 0.009f, Taper = 0.3f, BaseSpread = 0.2f, Lean = 24, Gnarl = 0.12f, Droop = 0.7f, Foliage = FoliageKind.Leaves,
            LeafArrangement = LeafArrangement.Spiral, LeafCount = 4, LeafSize = 0.24f, BranchStart = 0.03f, FlowerSize = 0.17f,
            PetalCount = 8, FlowerCup = 0.95f, FlowerTilt = 1, HeartSize = 0.4f, StemColor = "#6A5478", FoliageColor = "#2E3258",
            FoliageTopColor = "#6E6AA8", FlowerColor = "#A8B4E8", HeartColor = "#C8FFF2", Glow = 1.6f, GlowColor = "#2FE6CF",
            GlowFlowers = 1,
        },
        new()
        {
            Name = "Cortex Mound", Species = "Cortex Mound", TriangleBudget = 1100, StemCount = 4, Height = 0.2f, HeightVariation = 0.5f,
            StemRadius = 0.08f, Taper = 0.2f, BaseSpread = 0.5f, Lean = 14, Gnarl = 0.1f, Foliage = FoliageKind.Bodies, ClumpSize = 0.46f,
            ClumpFlatten = 0.72f, Bark = BarkKind.Maze, FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Round, FruitSize = 0.07f,
            FruitCount = 22, StemColor = "#6E5060", FoliageColor = "#6E3A5A", FoliageTopColor = "#D8A0A8", FruitColor = "#6FC8C4",
            FruitTipColor = "#D0FFF4", Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 1,
        },
        new()
        {
            Name = "Razor Rosette", Species = "Razor Rosette", TriangleBudget = 700, Height = 0.12f, StemRadius = 0.1f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 26, LeafSize = 1, FrondWidth = 0.11f, FrondDroop = 0.25f,
            LeafShape = LeafShape.Pointed, StemColor = "#4E3B58", FoliageColor = "#2A3A56", FoliageTopColor = "#8AA0C8", Glow = 1.6f,
            GlowColor = "#2FE6CF", GlowTips = 1,
        },
        new()
        {
            Name = "Lolling Tongue", Species = "Lolling Tongue", TriangleBudget = 600, Height = 0.25f, StemRadius = 0.12f, Taper = 0.3f,
            Gnarl = 0.1f, Foliage = FoliageKind.Fronds, LeafCount = 9, LeafSize = 1.5f, FrondWidth = 0.34f, FrondDroop = 1.5f,
            LeafShape = LeafShape.Pointed, StemColor = "#5E3A4E", FoliageColor = "#8E2A48", FoliageTopColor = "#E07A86", Glow = 1.6f,
            GlowColor = "#FFA02E", GlowTips = 0.8f,
        },
        new()
        {
            Name = "Wire Fern", Species = "Wire Fern", TriangleBudget = 460, StemForm = StemForm.Ribbon, StemCount = 9, Height = 1.1f,
            HeightVariation = 0.3f, StemRadius = 0.014f, BaseSpread = 0.06f, Lean = 26, Gnarl = 0.05f, Droop = 0.4f, TipCurl = 1.2f,
            BranchStart = 0.12f, Foliage = FoliageKind.Leaves, LeafCount = 18, LeafSize = 0.2f, LeafArrangement = LeafArrangement.Paired,
            FoliageColor = "#2A2A54", FoliageTopColor = "#7A5EB4", Glow = 1.6f, GlowColor = "#2FE6CF", GlowTips = 0.7f,
        },
        new()
        {
            Name = "Clutch Pods", Species = "Clutch Pods", TriangleBudget = 1200, StemCount = 8, Height = 0.32f, HeightVariation = 0.5f,
            StemRadius = 0.07f, Taper = 0.2f, BaseSpread = 0.55f, Lean = 12, Gnarl = 0.1f, Foliage = FoliageKind.Bodies, ClumpSize = 0.27f,
            ClumpFlatten = 1.4f, Bark = BarkKind.Veined, StemColor = "#5A4052", FoliageColor = "#5E3048", FoliageTopColor = "#C89A84",
            FruitPlace = FruitPlace.Crown, FruitShape = FruitShape.Round, FruitSize = 0.06f, FruitCount = 26, FruitColor = "#A85A30",
            FruitTipColor = "#FFD08A", Glow = 1.6f, GlowColor = "#FFA02E", GlowFruit = 1, GlowVeins = 0.9f,
        },
        new()
        {
            Name = "Vent Pipes", Species = "Vent Pipes", TriangleBudget = 700, StemCount = 9, Height = 1.3f, HeightVariation = 0.6f,
            StemRadius = 0.075f, Taper = -0.35f, RootFlare = 0.7f, BaseSpread = 0.26f, Lean = 14, Gnarl = 0.14f, Snap = 0.02f, Stiff = 1,
            Bark = BarkKind.Veined, StemColor = "#5E4A62", StemTopColor = "#C08AA0", Glow = 1.6f, GlowColor = "#FFA02E", GlowVeins = 1,
        },
        new()
        {
            Name = "Ember Grass", Species = "Ember Grass", TriangleBudget = 340, StemForm = StemForm.Ribbon, StemCount = 34, Height = 0.8f,
            HeightVariation = 0.45f, StemRadius = 0.016f, BaseSpread = 0.24f, Lean = 26, Gnarl = 0.1f, Droop = 0.3f,
            FoliageColor = "#3A1A2A", FoliageTopColor = "#B0504A", Glow = 1.6f, GlowColor = "#FFA02E", GlowTips = 0.6f,
        },
        new()
        {
            Name = "Lamp Reed", Species = "Lamp Reed", TriangleBudget = 460, StemForm = StemForm.Ribbon, StemCount = 28, Height = 2,
            HeightVariation = 0.3f, StemRadius = 0.014f, BaseSpread = 0.3f, Lean = 9, Gnarl = 0.08f, Droop = 0.15f, BloomCount = 8,
            FruitPlace = FruitPlace.Tip, FruitShape = FruitShape.Long, FruitSize = 0.075f, FruitLength = 3.6f, FruitHang = -1,
            FoliageColor = "#2A2E50", FoliageTopColor = "#7A7AB4", FruitColor = "#4E9AA0", FruitTipColor = "#C8FFF2", Glow = 1.6f,
            GlowColor = "#2FE6CF", GlowFruit = 1,
        },
        new()
        {
            Name = "Pin Carpet", Species = "Pin Carpet", TriangleBudget = 240, StemForm = StemForm.Ribbon, StemCount = 80, Height = 0.16f,
            HeightVariation = 0.6f, StemRadius = 0.014f, BaseSpread = 0.32f, Lean = 30, Gnarl = 0.05f, FoliageColor = "#4A2040",
            FoliageTopColor = "#C05A8A", Glow = 1.6f, GlowColor = "#2FE6CF", GlowTips = 0.45f,
        },
    ];

    private static PlantRecipe[] AlienVinesAndWater() =>
    [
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
        new()
        {
            Name = "Veil Vine", Species = "Veil Vine", TriangleBudget = 1100, Vine = VineForm.Hanging, StemCount = 13, Height = 2.6f,
            HeightVariation = 0.6f, StemRadius = 0.018f, Taper = 0.6f, BaseSpread = 0.9f, Lean = 24, Gnarl = 0.3f,
            Foliage = FoliageKind.Vine, LeafCount = 12, LeafSize = 0.2f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Stem, FruitShape = FruitShape.Drop, FruitSize = 0.08f, FruitLength = 2, FruitCount = 4,
            StemColor = "#54405E", FoliageColor = "#3A2A5E", FoliageTopColor = "#8A6AB0", FruitColor = "#4E9AA0", FruitTipColor = "#C8FFF2",
            Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 1, GlowVeins = 0.4f,
        },
        new()
        {
            Name = "Choker Vine", Species = "Choker Vine", TriangleBudget = 1100, Vine = VineForm.Pole, VineRadius = 0.3f, StemCount = 6,
            Height = 3.2f, HeightVariation = 0.3f, StemRadius = 0.035f, Taper = 0.6f, Lean = 28, Gnarl = 0.35f, Foliage = FoliageKind.Vine,
            LeafCount = 13, LeafSize = 0.3f, LeafShape = LeafShape.Palmate, Bark = BarkKind.Veined, FruitPlace = FruitPlace.Stem,
            FruitShape = FruitShape.Round, FruitSize = 0.12f, FruitCount = 4, FruitHang = 0, StemColor = "#5E3A4E",
            FoliageColor = "#4A1E3A", FoliageTopColor = "#B04A6A", FruitColor = "#A85A30", FruitTipColor = "#FFD08A", Glow = 1.6f,
            GlowColor = "#FFA02E", GlowFruit = 1, GlowVeins = 0.8f, BaseSpread = 0.3f, BranchLevels = 1, BranchCount = 3,
            BranchStart = 0.12f, BranchAngle = 45, BranchLength = 0.4f,
        },
        new()
        {
            Name = "Ghost Lily", Species = "Ghost Lily", TriangleBudget = 760, StemCount = 3, Height = 0.16f, HeightVariation = 0.3f,
            StemRadius = 0.008f, Taper = 0.2f, BaseSpread = 1, Lean = 12, Gnarl = 0.1f, Foliage = FoliageKind.Pads, LeafCount = 10,
            LeafSize = 0.6f, PadRim = 0.1f, Bark = BarkKind.Smooth, StemColor = "#8A6A9A", FoliageColor = "#2E2350",
            FoliageTopColor = "#6E4C8E", FlowerSize = 0.34f, PetalCount = 14, FlowerCup = 0.7f, HeartSize = 0.32f, FlowerColor = "#D8D0F0",
            HeartColor = "#C8FFF2", Glow = 1.6f, GlowColor = "#2FE6CF", GlowTips = 0.7f, GlowFlowers = 1,
        },
        new()
        {
            Name = "Abyss Fan", Species = "Abyss Fan", TriangleBudget = 1100, Height = 1.3f, StemRadius = 0.05f, Taper = 0.72f,
            Gnarl = 0.2f, BranchLevels = 2, BranchCount = 13, BranchStart = 0.12f, BranchAngle = 48, BranchLength = 0.55f, Planar = 0.96f,
            TipCurl = 0.35f, Stiff = 1, Bark = BarkKind.Veined, StemColor = "#2E2A56", StemTopColor = "#9A78D8", Glow = 1.6f,
            GlowColor = "#2FE6CF", GlowTips = 1, GlowVeins = 0.6f,
        },
        new()
        {
            Name = "Tide Lantern", Species = "Tide Lantern", TriangleBudget = 1100, StemCount = 5, Height = 4.5f, HeightVariation = 0.45f,
            StemRadius = 0.028f, Taper = -0.4f, BaseSpread = 0.6f, Lean = 8, Gnarl = 0.12f, Current = 0.1f, Foliage = FoliageKind.Fronds,
            LeafCount = 8, LeafSize = 1.1f, FrondWidth = 0.1f, FrondDroop = 1.5f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Veined,
            FruitPlace = FruitPlace.Tip, FruitShape = FruitShape.Drop, FruitSize = 0.34f, FruitLength = 1.3f, FruitHang = -1,
            FruitRibs = 0.3f, StemColor = "#4A3C5A", FoliageColor = "#3A2A5E", FoliageTopColor = "#8A6AB0", FruitColor = "#7A5EA0",
            FruitTipColor = "#C8FFF2", Glow = 1.6f, GlowColor = "#2FE6CF", GlowFruit = 0.8f, GlowTips = 0.4f, GlowVeins = 0.3f,
        },
        new()
        {
            Name = "Siren Anemone", Species = "Siren Anemone", TriangleBudget = 1100, StemCount = 26, Height = 0.6f,
            HeightVariation = 0.35f, StemRadius = 0.024f, Taper = 0.45f, BaseSpread = 0.2f, Lean = 44, Gnarl = 0.2f, Droop = 0.3f,
            TipCurl = 0.5f, Bark = BarkKind.Smooth, StemColor = "#7A3A5A", StemTopColor = "#F0B49A", Glow = 1.6f, GlowColor = "#FFA02E",
            GlowTips = 0.9f,
        },
    ];
}
