namespace BadVeggies.Core;

public static partial class Species
{
    private static PlantRecipe[] Poland() =>
    [
        new()
        {
            Name = "Scots Pine", Species = "Scots Pine", TriangleBudget = 2200, Height = 16f, StemRadius = 0.3f, Taper = 0.65f,
            RootFlare = 0.3f, Gnarl = 0.14f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.6f, BranchAngle = 72, BranchLength = 0.27f,
            Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 1.7f, LeafSize = 1.2f, Density = 0.45f, StemColor = "#6A5344",
            FoliageColor = "#2C4A38", FoliageTopColor = "#6F9468", StemTopColor = "#C9753F", Crown = CrownShape.Round, ClumpFlatten = 0.55f,
            LeafShape = LeafShape.Needle,
            Bark = BarkKind.Plated,
        },
        new()
        {
            Name = "Norway Spruce", Species = "Norway Spruce", TriangleBudget = 2600, Height = 18f, StemRadius = 0.3f, Taper = 0.85f,
            RootFlare = 0.4f, Gnarl = 0.05f, BranchStart = 0.05f, BranchLength = 0.2f, Foliage = FoliageKind.Tiers, ClumpCount = 13,
            ClumpFlatten = 1f, LeafSize = 1.4f, Density = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#6B4A3A",
            FoliageColor = "#1C3B2C", FoliageTopColor = "#4A7848",
            Bark = BarkKind.Plated,
        },
        new()
        {
            Name = "Weeping Willow", Species = "Weeping Willow", TriangleBudget = 2400, Height = 9f, StemRadius = 0.42f, Taper = 0.75f,
            RootFlare = 0.7f, Gnarl = 0.4f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.4f, BranchAngle = 65, BranchLength = 0.42f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 1.35f, LeafSize = 0.75f, Density = 0.55f, StemColor = "#6B5B48",
            FoliageColor = "#5B7A2C", FoliageTopColor = "#BCC95A", Weep = 2.2f, LeafShape = LeafShape.Needle,
        },
        new()
        {
            Name = "Pollard Willow", Species = "Pollard Willow", TriangleBudget = 1500, Height = 4.2f, StemRadius = 0.36f, Taper = 0.2f,
            RootFlare = 0.5f, Gnarl = 0.3f, BranchLevels = 1, BranchCount = 14, BranchStart = 0.6f, BranchAngle = 42, BranchLength = 0.5f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 0.75f, LeafSize = 0.55f, Density = 0.55f, StemColor = "#5F5242",
            FoliageColor = "#6C8A38", FoliageTopColor = "#B9C95E", Bulge = 0.15f, Crown = CrownShape.Column, ClumpFlatten = 1.1f,
            LeafShape = LeafShape.Needle, Lean = 0f,
        },
        new()
        {
            Name = "Silver Birch", Species = "Silver Birch", TriangleBudget = 2000, Height = 12f, StemRadius = 0.16f, Taper = 0.8f,
            RootFlare = 0.3f, Gnarl = 0.16f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.3f, BranchAngle = 50, BranchLength = 0.24f,
            Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 1.05f, LeafSize = 0.65f, Density = 0.55f, StemColor = "#E3DFD5",
            FoliageColor = "#55802F", FoliageTopColor = "#A9C657", Weep = 0.9f, LeafShape = LeafShape.Pointed,
            Bark = BarkKind.Birch,
        },
        new()
        {
            Name = "Linden", Species = "Linden", TriangleBudget = 2600, Height = 12f, StemRadius = 0.42f, Taper = 0.75f, RootFlare = 0.5f,
            Gnarl = 0.25f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.24f, BranchAngle = 50, BranchLength = 0.38f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 1.9f, LeafSize = 1f, Density = 0.55f, StemColor = "#5E5145",
            FoliageColor = "#3F6E2C", FoliageTopColor = "#93B84C", Crown = CrownShape.Round, ClumpFlatten = 0.95f,
        },
        new()
        {
            Name = "Beech", Species = "Beech", TriangleBudget = 2600, Height = 15f, StemRadius = 0.45f, Taper = 0.75f, RootFlare = 0.8f,
            Gnarl = 0.25f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.32f, BranchAngle = 52, BranchLength = 0.38f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 2.2f, LeafSize = 1.05f, Density = 0.55f, StemColor = "#9A958C",
            FoliageColor = "#4B7428", FoliageTopColor = "#A6BF4C", LeafShape = LeafShape.Pointed,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Lombardy Poplar", Species = "Lombardy Poplar", TriangleBudget = 1800, Height = 18f, StemRadius = 0.32f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.08f, BranchLevels = 1, BranchCount = 14, BranchStart = 0.06f, BranchAngle = 24, BranchLength = 0.1f,
            Foliage = FoliageKind.Clumps, ClumpCount = 12, ClumpSize = 1.45f, LeafSize = 1f, Density = 0.55f, StemColor = "#6A6156",
            FoliageColor = "#3E6B30", FoliageTopColor = "#8FB14C", Crown = CrownShape.Column, ClumpFlatten = 1.3f,
            LeafShape = LeafShape.Pointed,
        },
        new()
        {
            Name = "Rowan", Species = "Rowan", TriangleBudget = 1600, Height = 6f, StemRadius = 0.13f, Taper = 0.75f, RootFlare = 0.5f,
            Gnarl = 0.25f, BranchLevels = 1, BranchCount = 8, BranchStart = 0.35f, BranchAngle = 48, BranchLength = 0.36f,
            Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 0.85f, LeafSize = 0.5f, Density = 0.55f, StemColor = "#7C7268",
            FoliageColor = "#4C7430", FoliageTopColor = "#C9682E", ClumpFlatten = 0.75f,
            Bark = BarkKind.Smooth,
            LeafShape = LeafShape.Compound,
        },
        new()
        {
            Name = "Heather", Species = "Heather", TriangleBudget = 600, Height = 0.38f, StemRadius = 0.012f, Taper = 0.75f, RootFlare = 0,
            Gnarl = 0.25f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.1f, BranchAngle = 55, BranchLength = 0.5f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 0.11f, LeafSize = 0.075f, Density = 0.4f, StemColor = "#5B4636",
            FoliageColor = "#3F5B33", FoliageTopColor = "#B061A6", StemCount = 9, HeightVariation = 0.3f, BaseSpread = 0.16f, Lean = 34,
            ClumpFlatten = 1.1f, LeafShape = LeafShape.Needle, Weep = 0f,
        },
        new()
        {
            Name = "Poppy", Species = "Poppy", TriangleBudget = 280, StemCount = 5, Height = 0.6f, HeightVariation = 0.35f,
            StemRadius = 0.006f, Taper = 0.3f, BaseSpread = 0.12f, Lean = 14, Gnarl = 0.16f, BranchStart = 0.05f,
            Foliage = FoliageKind.Leaves, LeafCount = 5, LeafSize = 0.16f, LeafArrangement = LeafArrangement.Spiral, FlowerSize = 0.12f,
            PetalCount = 6, StemColor = "#6B8F4A", FoliageColor = "#4B7A3A", FoliageTopColor = "#86A85A", FlowerColor = "#D8281C",
        },
    ];

    private static PlantRecipe[] NorthAmerica() =>
    [
        new()
        {
            Name = "Giant Sequoia", Species = "Giant Sequoia", TriangleBudget = 3600, Height = 60f, StemRadius = 2.9f, Taper = 0.95f,
            RootFlare = 0.7f, Gnarl = 0.05f, BranchStart = 0.38f, BranchLength = 0.14f, Foliage = FoliageKind.Tiers, ClumpCount = 14,
            ClumpFlatten = 1.1f, LeafSize = 4.2f, Density = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#8E4A2E",
            FoliageColor = "#24452F", FoliageTopColor = "#5F8C4C",
        },
        new()
        {
            Name = "Coast Redwood", Species = "Coast Redwood", TriangleBudget = 3200, Height = 45f, StemRadius = 1.4f, Taper = 0.95f,
            RootFlare = 0.6f, Gnarl = 0.05f, BranchStart = 0.3f, BranchLength = 0.12f, Foliage = FoliageKind.Tiers, ClumpCount = 17,
            ClumpFlatten = 0.8f, LeafSize = 3f, Density = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#7A4632",
            FoliageColor = "#1F4030", FoliageTopColor = "#4F7F4A",
        },
        new()
        {
            Name = "Douglas Fir", Species = "Douglas Fir", TriangleBudget = 2800, Height = 30f, StemRadius = 0.55f, Taper = 0.85f,
            RootFlare = 0.4f, Gnarl = 0.05f, BranchStart = 0.14f, BranchLength = 0.17f, Foliage = FoliageKind.Tiers, ClumpCount = 14,
            ClumpFlatten = 0.85f, LeafSize = 2.2f, Density = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#5C4A3E",
            FoliageColor = "#234536", FoliageTopColor = "#5E8A62",
            Bark = BarkKind.Plated,
        },
        new()
        {
            Name = "Sugar Maple", Species = "Sugar Maple", TriangleBudget = 2500, Height = 12f, StemRadius = 0.36f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.25f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.28f, BranchAngle = 50, BranchLength = 0.4f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 2f, LeafSize = 1.05f, Density = 0.55f, StemColor = "#6E6258",
            FoliageColor = "#B23A1C", FoliageTopColor = "#F09A2E", Crown = CrownShape.Round, ClumpFlatten = 0.9f,
            LeafShape = LeafShape.Palmate,
        },
        new()
        {
            Name = "Quaking Aspen", Species = "Quaking Aspen", TriangleBudget = 1700, Height = 14f, StemRadius = 0.17f, Taper = 0.75f,
            RootFlare = 0.2f, Gnarl = 0.1f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.42f, BranchAngle = 45, BranchLength = 0.17f,
            Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 1.15f, LeafSize = 0.6f, Density = 0.55f, StemColor = "#DAD8C4",
            FoliageColor = "#C98F1E", FoliageTopColor = "#F2CF45",
            Bark = BarkKind.Birch,
        },
        new()
        {
            Name = "Joshua Tree", Species = "Joshua Tree", TriangleBudget = 1800, Height = 5.5f, StemRadius = 0.22f, Taper = 0.35f,
            RootFlare = 0.4f, Gnarl = 0.4f, Foliage = FoliageKind.Fronds, LeafCount = 26, LeafSize = 0.85f, FrondWidth = 0.13f,
            FrondDroop = 0.1f, LeafShape = LeafShape.Pointed, StemColor = "#7A6650", FoliageColor = "#4B6A3C", FoliageTopColor = "#A3B56C",
            BranchLevels = 2, BranchCount = 6, BranchStart = 0.4f, BranchAngle = 52, BranchLength = 0.5f, Droop = -0.5f,
        },
        new()
        {
            Name = "Saguaro", Species = "Saguaro", TriangleBudget = 700, Height = 7f, StemRadius = 0.32f, Taper = 0.15f, Gnarl = 0.03f,
            BranchLevels = 1, BranchCount = 4, BranchStart = 0.3f, BranchAngle = 95, BranchLength = 0.36f, Droop = -1f,
            Crown = CrownShape.Cone, Foliage = FoliageKind.None, StemColor = "#4F7A45", FoliageColor = "#4F7A45",
            FoliageTopColor = "#7FA35C",
            Bark = BarkKind.Smooth,
        },
    ];

    private static PlantRecipe[] SouthAmerica() =>
    [
        new()
        {
            Name = "Kapok", Species = "Kapok", TriangleBudget = 3000, Height = 35f, StemRadius = 1.1f, Taper = 0.55f, RootFlare = 1.5f,
            Gnarl = 0.15f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.6f, BranchAngle = 68, BranchLength = 0.42f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 4.6f, LeafSize = 2.6f, Density = 0.55f, StemColor = "#8E8574",
            FoliageColor = "#2E6130", FoliageTopColor = "#7FAE48", Crown = CrownShape.Flat, ClumpFlatten = 0.55f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Jacaranda", Species = "Jacaranda", TriangleBudget = 2300, Height = 10f, StemRadius = 0.32f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.45f, BranchAngle = 60, BranchLength = 0.55f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 1.7f, LeafSize = 0.85f, Density = 0.55f, StemColor = "#6A5D52",
            FoliageColor = "#6A4FA8", FoliageTopColor = "#B79BE3", Crown = CrownShape.Umbrella, ClumpFlatten = 0.65f,
            LeafShape = LeafShape.Compound,
        },
        new()
        {
            Name = "Monkey Puzzle", Species = "Monkey Puzzle", TriangleBudget = 2200, Height = 22f, StemRadius = 0.42f, Taper = 0.5f,
            RootFlare = 0.5f, Gnarl = 0.06f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.66f, BranchAngle = 80,
            BranchLength = 0.26f, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 2.1f, LeafSize = 1.3f, Density = 0.42f,
            StemColor = "#6D6257", FoliageColor = "#1F4030", FoliageTopColor = "#4E7A48", Crown = CrownShape.Flat, ClumpFlatten = 0.45f,
            LeafShape = LeafShape.Needle,
            Bark = BarkKind.Plated,
        },
        new()
        {
            Name = "Banana Plant", Species = "Banana Plant", TriangleBudget = 420, Height = 2.6f, StemRadius = 0.13f, Taper = 0.3f,
            RootFlare = 0.2f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 9, LeafSize = 2.2f, FrondWidth = 0.3f,
            FrondDroop = 0.75f, LeafShape = LeafShape.Round, StemColor = "#8A8F4E", FoliageColor = "#3E7A2C", FoliageTopColor = "#9CC64E",
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Queen Palm", Species = "Queen Palm", TriangleBudget = 800, Height = 11f, StemRadius = 0.19f, Taper = 0.35f,
            RootFlare = 0.4f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 20, LeafSize = 3.8f, FrondWidth = 0.34f,
            FrondDroop = 0.95f, LeafShape = LeafShape.Needle, StemColor = "#8D8272", FoliageColor = "#2F6A2E", FoliageTopColor = "#8DB84A",
            Lean = 2,
            Bark = BarkKind.Ringed,
        },
    ];

    private static PlantRecipe[] Africa() =>
    [
        new()
        {
            Name = "Baobab", Species = "Baobab", TriangleBudget = 2400, Height = 14f, StemRadius = 1.6f, Taper = 0.55f, RootFlare = 0.25f,
            Gnarl = 0.15f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.72f, BranchAngle = 66, BranchLength = 0.5f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 1.7f, LeafSize = 0.85f, Density = 0.55f, StemColor = "#9A8672",
            FoliageColor = "#4F7030", FoliageTopColor = "#9DB04E", Bulge = 0.12f, Crown = CrownShape.Flat, ClumpFlatten = 0.5f,
            Droop = 0.15f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Umbrella Acacia", Species = "Umbrella Acacia", TriangleBudget = 1900, Height = 7.5f, StemRadius = 0.24f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.1f, BranchLevels = 2, BranchCount = 9, BranchStart = 0.42f, BranchAngle = 66, BranchLength = 0.72f,
            Foliage = FoliageKind.Clumps, ClumpCount = 24, ClumpSize = 1.6f, LeafSize = 0.6f, Density = 0.55f, StemColor = "#5F4E3E",
            FoliageColor = "#4F6E2C", FoliageTopColor = "#A3B04A", Droop = 0.25f, Crown = CrownShape.Flat, ClumpFlatten = 0.32f,
            LeafShape = LeafShape.Compound,
        },
        new()
        {
            Name = "Dragon Tree", Species = "Dragon Tree", TriangleBudget = 2600, Height = 6f, StemRadius = 0.42f, Taper = 0.4f,
            RootFlare = 0.4f, Gnarl = 0.12f, Foliage = FoliageKind.Fronds, LeafCount = 28, LeafSize = 1.05f, FrondWidth = 0.1f,
            FrondDroop = 0.1f, LeafShape = LeafShape.Pointed, StemColor = "#A39483", FoliageColor = "#3E6A4A", FoliageTopColor = "#8FB07A",
            BranchLevels = 2, BranchCount = 11, BranchStart = 0.5f, BranchAngle = 62, BranchLength = 0.5f, Droop = 0f,
            Crown = CrownShape.Flat,
            Bark = BarkKind.Ringed,
        },
        new()
        {
            Name = "Date Palm", Species = "Date Palm", TriangleBudget = 900, Height = 10f, StemRadius = 0.26f, Taper = 0.1f,
            RootFlare = 0.4f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 32, LeafSize = 3.6f, FrondWidth = 0.24f,
            FrondDroop = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#7D6549", FoliageColor = "#46684A", FoliageTopColor = "#A3B878",
            Bark = BarkKind.Ringed,
        },
        new()
        {
            Name = "Aloe", Species = "Aloe", TriangleBudget = 260, Height = 0.05f, StemRadius = 0.03f, Taper = 0.35f, RootFlare = 0.4f,
            Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 22, LeafSize = 0.55f, FrondWidth = 0.18f, FrondDroop = -0f,
            LeafShape = LeafShape.Pointed, StemColor = "#6B5B48", FoliageColor = "#3F7A5A", FoliageTopColor = "#A0C08A",
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Savanna Grass", Species = "Savanna Grass", TriangleBudget = 140, StemForm = StemForm.Ribbon, StemCount = 40,
            Height = 1.1f, HeightVariation = 0.45f, StemRadius = 0.012f, BaseSpread = 0.2f, Lean = 24, Gnarl = 0.08f, Droop = 0.6f,
            FoliageColor = "#8A7434", FoliageTopColor = "#E0C878",
        },
    ];

    private static PlantRecipe[] Asia() =>
    [
        new()
        {
            Name = "Cherry Blossom", Species = "Cherry Blossom", TriangleBudget = 2300, Height = 6.5f, StemRadius = 0.26f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.4f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.38f, BranchAngle = 62, BranchLength = 0.6f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 1.35f, LeafSize = 0.65f, Density = 0.55f, StemColor = "#5A413B",
            FoliageColor = "#D77A9C", FoliageTopColor = "#FBD3E0", Crown = CrownShape.Umbrella, ClumpFlatten = 0.6f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Japanese Maple", Species = "Japanese Maple", TriangleBudget = 1900, Height = 4.2f, StemRadius = 0.13f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.45f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.18f, BranchAngle = 62, BranchLength = 0.52f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 0.8f, LeafSize = 0.42f, Density = 0.55f, StemColor = "#5C4A42",
            FoliageColor = "#8E1F22", FoliageTopColor = "#DB4B2C", ClumpFlatten = 0.45f,
            LeafShape = LeafShape.Palmate,
        },
        new()
        {
            Name = "Bamboo", Species = "Bamboo", TriangleBudget = 2200, Height = 9f, StemRadius = 0.05f, Taper = 0.5f, RootFlare = 0,
            Gnarl = 0.03f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.5f, BranchAngle = 50, BranchLength = 0.1f,
            Foliage = FoliageKind.Clumps, ClumpCount = 34, ClumpSize = 0.7f, LeafSize = 0.6f, Density = 0.55f, StemColor = "#9CAF4A",
            FoliageColor = "#4F7F2E", FoliageTopColor = "#B3CC5C", StemCount = 12, HeightVariation = 0.3f, BaseSpread = 0.8f, Lean = 11,
            Droop = 0.35f, ClumpFlatten = 1.1f, LeafShape = LeafShape.Pointed,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Banyan", Species = "Banyan", TriangleBudget = 3000, Height = 14f, StemRadius = 0.9f, Taper = 0.75f, RootFlare = 0.6f,
            Gnarl = 0.35f, BranchLevels = 2, BranchCount = 9, BranchStart = 0.3f, BranchAngle = 74, BranchLength = 0.62f,
            Foliage = FoliageKind.Clumps, ClumpCount = 24, ClumpSize = 2.6f, LeafSize = 1.3f, Density = 0.55f, StemColor = "#7F7366",
            FoliageColor = "#28572E", FoliageTopColor = "#6E9C44", StiltRoots = 12, StiltHeight = 0.45f, StiltSpread = 0.28f,
            Crown = CrownShape.Umbrella, ClumpFlatten = 0.6f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Ginkgo", Species = "Ginkgo", TriangleBudget = 2100, Height = 13f, StemRadius = 0.3f, Taper = 0.75f, RootFlare = 0.5f,
            Gnarl = 0.25f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.25f, BranchAngle = 46, BranchLength = 0.32f,
            Foliage = FoliageKind.Clumps, ClumpCount = 18, ClumpSize = 1.6f, LeafSize = 0.8f, Density = 0.55f, StemColor = "#7A6C5C",
            FoliageColor = "#D9A21B", FoliageTopColor = "#FBE05A", Crown = CrownShape.Cone, ClumpFlatten = 0.95f,
        },
        new()
        {
            Name = "Japanese Cedar", Species = "Japanese Cedar", TriangleBudget = 2600, Height = 24f, StemRadius = 0.5f, Taper = 0.85f,
            RootFlare = 0.4f, Gnarl = 0.05f, BranchStart = 0.22f, BranchLength = 0.13f, Foliage = FoliageKind.Tiers, ClumpCount = 13,
            ClumpFlatten = 1.15f, LeafSize = 1.8f, Density = 0.6f, LeafShape = LeafShape.Needle, StemColor = "#83503A",
            FoliageColor = "#26482C", FoliageTopColor = "#6B8F4A",
        },
    ];

    private static PlantRecipe[] Australia() =>
    [
        new()
        {
            Name = "River Red Gum", Species = "River Red Gum", TriangleBudget = 2500, Height = 18f, StemRadius = 0.6f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.4f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.38f, BranchAngle = 50, BranchLength = 0.46f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 2.3f, LeafSize = 1.2f, Density = 0.55f, StemColor = "#A79A88",
            FoliageColor = "#5A7348", FoliageTopColor = "#A3B27C", StemTopColor = "#DDD3C2", ClumpFlatten = 0.65f, Weep = 0.4f,
            LeafShape = LeafShape.Pointed,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Snow Gum", Species = "Snow Gum", TriangleBudget = 1900, Height = 7f, StemRadius = 0.24f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.5f, BranchLevels = 1, BranchCount = 6, BranchStart = 0.4f, BranchAngle = 48, BranchLength = 0.36f,
            Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 1.2f, LeafSize = 0.65f, Density = 0.55f, StemColor = "#D8D0C0",
            FoliageColor = "#4F6E50", FoliageTopColor = "#94AC7A", StemTopColor = "#C08A62", StemCount = 3, BaseSpread = 0.35f, Lean = 24,
            ClumpFlatten = 0.6f, LeafShape = LeafShape.Pointed,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Bottle Tree", Species = "Bottle Tree", TriangleBudget = 1700, Height = 9f, StemRadius = 0.75f, Taper = 0.72f,
            RootFlare = 0.1f, Gnarl = 0.1f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.68f, BranchAngle = 50, BranchLength = 0.3f,
            Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 1.35f, LeafSize = 0.7f, Density = 0.55f, StemColor = "#8C8576",
            FoliageColor = "#4A7336", FoliageTopColor = "#9AB65A", Bulge = 0.65f, ClumpFlatten = 0.85f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Golden Wattle", Species = "Golden Wattle", TriangleBudget = 1700, Height = 5f, StemRadius = 0.13f, Taper = 0.75f,
            RootFlare = 0.5f, Gnarl = 0.25f, BranchLevels = 1, BranchCount = 9, BranchStart = 0.3f, BranchAngle = 55, BranchLength = 0.42f,
            Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 0.95f, LeafSize = 0.45f, Density = 0.55f, StemColor = "#6A5B4C",
            FoliageColor = "#5B7A34", FoliageTopColor = "#F2C81F", ClumpFlatten = 0.8f,
            LeafShape = LeafShape.Compound,
        },
        new()
        {
            Name = "Grass Tree", Species = "Grass Tree", TriangleBudget = 900, Height = 1.3f, StemRadius = 0.13f, Taper = 0.1f,
            RootFlare = 0.4f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 64, LeafSize = 1f, FrondWidth = 0.05f,
            FrondDroop = 0.75f, LeafShape = LeafShape.Pointed, StemColor = "#4A3C2E", FoliageColor = "#527643", FoliageTopColor = "#A9BF6E",
        },
        new()
        {
            Name = "Tree Fern", Species = "Tree Fern", TriangleBudget = 700, Height = 4.5f, StemRadius = 0.16f, Taper = 0.1f,
            RootFlare = 0.4f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 17, LeafSize = 2.1f, FrondWidth = 0.36f,
            FrondDroop = 0.8f, LeafShape = LeafShape.Needle, StemColor = "#4A382B", FoliageColor = "#2C6636", FoliageTopColor = "#7DB84C",
            Bark = BarkKind.Ringed,
        },
    ];

    private static PlantRecipe[] Wetlands() =>
    [
        new()
        {
            Name = "Bald Cypress", Species = "Bald Cypress", TriangleBudget = 2400, Height = 20f, StemRadius = 0.6f, Taper = 0.78f,
            RootFlare = 1.5f, Gnarl = 0.1f, BranchLevels = 1, BranchCount = 14, BranchStart = 0.4f, BranchAngle = 72, BranchLength = 0.24f,
            Foliage = FoliageKind.Clumps, ClumpCount = 20, ClumpSize = 1.9f, LeafSize = 1f, Density = 0.55f, StemColor = "#8C7763",
            FoliageColor = "#4D6B34", FoliageTopColor = "#97AD58", Crown = CrownShape.Cone, Weep = 0.7f, ClumpFlatten = 0.6f,
            LeafShape = LeafShape.Needle,
        },
        new()
        {
            Name = "Red Mangrove", Species = "Red Mangrove", TriangleBudget = 2200, Height = 6f, StemRadius = 0.16f, Taper = 0.75f,
            RootFlare = 0, Gnarl = 0.35f, BranchLevels = 1, BranchCount = 8, BranchStart = 0.42f, BranchAngle = 58, BranchLength = 0.42f,
            Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 1.15f, LeafSize = 0.6f, Density = 0.55f, StemColor = "#7A5644",
            FoliageColor = "#2F6434", FoliageTopColor = "#80AB4A", StiltRoots = 11, StiltHeight = 0.38f, StiltSpread = 0.26f,
            ClumpFlatten = 0.7f,
        },
        new()
        {
            Name = "Coconut Palm", Species = "Coconut Palm", TriangleBudget = 700, Height = 10f, StemRadius = 0.17f, Taper = 0.35f,
            RootFlare = 0.8f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 20, LeafSize = 3.3f, FrondWidth = 0.32f,
            FrondDroop = 0.8f, LeafShape = LeafShape.Needle, StemColor = "#9A8B76", FoliageColor = "#3B7330", FoliageTopColor = "#A8C552",
            Lean = 14, Droop = -0.12f,
            Bark = BarkKind.Ringed,
        },
        new()
        {
            Name = "Pandanus", Species = "Pandanus", TriangleBudget = 1500, Height = 4.5f, StemRadius = 0.13f, Taper = 0.35f,
            RootFlare = 0.4f, Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 26, LeafSize = 1.4f, FrondWidth = 0.09f,
            FrondDroop = 0.8f, LeafShape = LeafShape.Pointed, StemColor = "#8F7F68", FoliageColor = "#3E7038", FoliageTopColor = "#9BBD58",
            BranchLevels = 1, BranchCount = 6, BranchStart = 0.55f, BranchAngle = 52, BranchLength = 0.4f, Droop = -0.4f, StiltRoots = 8,
            StiltHeight = 0.3f, StiltSpread = 0.14f,
            Bark = BarkKind.Ringed,
        },
        new()
        {
            Name = "Papyrus", Species = "Papyrus", TriangleBudget = 1100, Height = 2.2f, StemRadius = 0.012f, Taper = 0.35f, RootFlare = 0,
            Gnarl = 0.08f, Foliage = FoliageKind.Fronds, LeafCount = 26, LeafSize = 0.5f, FrondWidth = 0.055f, FrondDroop = 0.6f,
            LeafShape = LeafShape.Pointed, StemColor = "#5E8A40", FoliageColor = "#4C7A34", FoliageTopColor = "#A9C65E", StemCount = 14,
            HeightVariation = 0.35f, BaseSpread = 0.3f, Lean = 16, Droop = 0.15f,
            Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Reeds", Species = "Reeds", TriangleBudget = 220, StemForm = StemForm.Ribbon, StemCount = 44, Height = 2.2f,
            HeightVariation = 0.35f, StemRadius = 0.02f, BaseSpread = 0.45f, Lean = 13, Gnarl = 0.05f, Droop = 0.35f,
            FoliageColor = "#4A6A34", FoliageTopColor = "#C2B878",
        },
    ];

    private static PlantRecipe[] DeadWood() =>
    [
        new()
        {
            Name = "Dead Oak", Species = "Dead Oak", TriangleBudget = 1600, Height = 6.5f, StemRadius = 0.32f, Taper = 0.8f,
            RootFlare = 0.7f, Gnarl = 0.42f, BranchLevels = 2, BranchCount = 8, BranchStart = 0.32f, BranchAngle = 62, BranchLength = 0.55f,
            Foliage = FoliageKind.None, StemColor = "#6E655A", StemTopColor = "#8C8476",
        },
        new()
        {
            Name = "Dead Pine", Species = "Dead Pine", TriangleBudget = 1100, Height = 13f, StemRadius = 0.22f, Taper = 0.85f,
            RootFlare = 0.4f, Gnarl = 0.1f, BranchLevels = 1, BranchCount = 16, BranchStart = 0.25f, BranchAngle = 88, BranchLength = 0.13f,
            Droop = 0.25f, Crown = CrownShape.Cone, Foliage = FoliageKind.None, StemColor = "#7A6F63", StemTopColor = "#9A9184",
        },
        new()
        {
            Name = "Dried Tree", Species = "Dried Tree", TriangleBudget = 1500, Height = 4.5f, StemRadius = 0.16f, Taper = 0.8f,
            RootFlare = 0.6f, Gnarl = 0.75f, BranchLevels = 2, BranchCount = 9, BranchStart = 0.25f, BranchAngle = 58, BranchLength = 0.55f,
            Crown = CrownShape.Umbrella, Foliage = FoliageKind.None, StemColor = "#8A7355", StemTopColor = "#B09A78",
        },
        new()
        {
            Name = "Snag", Species = "Snag", TriangleBudget = 500, Height = 11f, StemRadius = 0.38f, Taper = 0.6f, RootFlare = 0.6f,
            Gnarl = 0.18f, BranchLevels = 1, BranchCount = 12, BranchStart = 0.2f, BranchAngle = 75, BranchLength = 0.12f, Snap = 0.45f,
            Foliage = FoliageKind.None, StemColor = "#6B6157", StemTopColor = "#857B6E",
        },
        new()
        {
            Name = "Stump", Species = "Stump", TriangleBudget = 160, Height = 9f, StemRadius = 0.38f, Taper = 0.6f, RootFlare = 0.3f,
            Gnarl = 0.1f, Snap = 0.94f, Foliage = FoliageKind.None, StemColor = "#5E4D3E",
        },
        new()
        {
            Name = "Fallen Trunk", Species = "Fallen Trunk", TriangleBudget = 700, Height = 9f, StemRadius = 0.34f, Taper = 0.7f,
            RootFlare = 0.8f, Gnarl = 0.16f, BranchLevels = 1, BranchCount = 10, BranchStart = 0.35f, BranchAngle = 62,
            BranchLength = 0.24f, Snap = 0.2f, Fallen = 1, Foliage = FoliageKind.None, StemColor = "#64574A", StemTopColor = "#7C6F60",
        },
        new()
        {
            Name = "Log", Species = "Log", TriangleBudget = 140, Height = 8f, StemRadius = 0.26f, Taper = 0.5f, RootFlare = 0f,
            Gnarl = 0.05f, Snap = 0.68f, Fallen = 1, Foliage = FoliageKind.None, StemColor = "#5E4D3E",
        },
        new()
        {
            Name = "Birch Log", Species = "Birch Log", TriangleBudget = 140, Height = 8f, StemRadius = 0.17f, Taper = 0.5f, RootFlare = 0f,
            Gnarl = 0.08f, Snap = 0.7f, Fallen = 1, Foliage = FoliageKind.None, StemColor = "#DAD5C9",
            Bark = BarkKind.Birch,
        },
        new()
        {
            Name = "Dead Palm", Species = "Dead Palm", TriangleBudget = 500, Height = 8f, StemRadius = 0.17f, Taper = 0.2f,
            RootFlare = 0.5f, Gnarl = 0.08f, Lean = 5, Foliage = FoliageKind.Fronds, LeafCount = 13, LeafSize = 2.6f, FrondWidth = 0.26f,
            FrondDroop = 1.9f, LeafShape = LeafShape.Needle, StemColor = "#7F7365", FoliageColor = "#6B5432", FoliageTopColor = "#B59A62",
            Bark = BarkKind.Ringed,
        },
        new()
        {
            Name = "Dry Bush", Species = "Dry Bush", TriangleBudget = 700, StemCount = 7, Height = 0.9f, HeightVariation = 0.35f,
            StemRadius = 0.022f, Taper = 0.7f, BaseSpread = 0.08f, Lean = 48, Gnarl = 0.6f, BranchLevels = 2, BranchCount = 4,
            BranchStart = 0.3f, BranchAngle = 48, BranchLength = 0.55f, Foliage = FoliageKind.None, StemColor = "#8F7A58",
            StemTopColor = "#B8A27A",
        },
    ];
}
