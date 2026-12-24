namespace BadVeggies.Core;

public static partial class Species
{
    private static PlantRecipe[] Fields() =>
    [
        new()
        {
            Name = "Wheat", Species = "Wheat", TriangleBudget = 700, StemForm = StemForm.Ribbon, StemCount = 36,
            Height = 0.9f, HeightVariation = 0.18f, StemRadius = 0.007f, BaseSpread = 0.2f, Lean = 9, Gnarl = 0.05f,
            Droop = 0.12f, FoliageColor = "#A98B3C", FoliageTopColor = "#D9BA62", FruitSize = 0.026f,
            FruitColor = "#D8B45A", FruitTipColor = "#E8CD84", FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Tip,
            FruitLength = 4.6f, FruitHang = 0.15f,
        },
        new()
        {
            Name = "Barley", Species = "Barley", TriangleBudget = 700, StemForm = StemForm.Ribbon, StemCount = 36,
            Height = 0.8f, HeightVariation = 0.18f, StemRadius = 0.007f, BaseSpread = 0.2f, Lean = 12, Gnarl = 0.05f,
            Droop = 0.3f, FoliageColor = "#A39348", FoliageTopColor = "#DCC777", FruitSize = 0.02f, FruitColor = "#DCC06A",
            FruitTipColor = "#F0DDA0", FruitShape = FruitShape.Cone, FruitPlace = FruitPlace.Tip, FruitLength = 6.5f,
            FruitHang = 0.25f,
        },
        new()
        {
            Name = "Rye", Species = "Rye", TriangleBudget = 700, StemForm = StemForm.Ribbon, StemCount = 32, Height = 1.35f,
            HeightVariation = 0.18f, StemRadius = 0.008f, BaseSpread = 0.2f, Lean = 9, Gnarl = 0.05f, Droop = 0.2f,
            FoliageColor = "#8F9156", FoliageTopColor = "#CDBE7E", FruitSize = 0.02f, FruitColor = "#C2AD6C",
            FruitTipColor = "#DCCB95", FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Tip, FruitLength = 6,
            FruitHang = 0.2f,
        },
        new()
        {
            Name = "Oats", Species = "Oats", TriangleBudget = 800, StemForm = StemForm.Ribbon, StemCount = 22, Height = 1,
            HeightVariation = 0.18f, StemRadius = 0.007f, BaseSpread = 0.17f, Lean = 12, Gnarl = 0.05f, Droop = 0.35f,
            FoliageColor = "#9C9A50", FoliageTopColor = "#DACB84", FruitSize = 0.06f, FruitColor = "#E0CB86",
            FruitTipColor = "#EFE0AE", FruitShape = FruitShape.Cluster, FruitPlace = FruitPlace.Tip, FruitLength = 2.6f,
            FruitHang = 0.3f,
        },
        new()
        {
            Name = "Rice", Species = "Rice", TriangleBudget = 700, StemForm = StemForm.Ribbon, StemCount = 30,
            Height = 0.9f, HeightVariation = 0.18f, StemRadius = 0.008f, BaseSpread = 0.13f, Lean = 18, Gnarl = 0.05f,
            Droop = 0.5f, FoliageColor = "#5F8432", FoliageTopColor = "#C4B84E", FruitSize = 0.024f, FruitColor = "#D9BE58",
            FruitTipColor = "#EAD48A", FruitShape = FruitShape.Cone, FruitPlace = FruitPlace.Tip, FruitLength = 6,
            FruitHang = 0.7f,
        },
        new()
        {
            Name = "Corn", Species = "Corn", TriangleBudget = 520, Height = 2.3f, StemRadius = 0.022f, Taper = 0.5f,
            Gnarl = 0.05f, Foliage = FoliageKind.Leaves, LeafArrangement = LeafArrangement.Spiral, LeafCount = 14,
            LeafSize = 0.95f, BranchStart = 0.08f, StemColor = "#7A9A45", FoliageColor = "#3F7329",
            FoliageTopColor = "#8DB34A", FruitSize = 0.085f, FruitColor = "#F0C53A", FruitTipColor = "#E9D27A",
            FruitCount = 2, FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Stem, FruitLength = 3.4f,
            FruitHang = -0.9f, FruitCap = 2.6f,
        },
        new()
        {
            Name = "Sunflower", Species = "Sunflower", TriangleBudget = 420, Height = 1.7f, StemRadius = 0.02f,
            Taper = 0.4f, Gnarl = 0.05f, Droop = 0.12f, BranchStart = 0.15f, Foliage = FoliageKind.Leaves,
            LeafArrangement = LeafArrangement.Spiral, LeafCount = 12, LeafSize = 0.65f, FlowerTilt = 0.75f,
            FlowerSize = 0.45f, PetalCount = 16, HeartSize = 0.52f, HeartColor = "#4A2C17", FlowerColor = "#F2B51D",
            StemColor = "#6F9440", FoliageColor = "#3C6D2A", FoliageTopColor = "#7FA947",
        },
        new()
        {
            Name = "Rapeseed", Species = "Rapeseed", TriangleBudget = 600, StemCount = 7, Height = 1.15f,
            HeightVariation = 0.25f, StemRadius = 0.008f, BaseSpread = 0.16f, Lean = 14, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.55f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 16,
            ClumpSize = 0.15f, ClumpFlatten = 0.85f, LeafSize = 0.12f, Density = 0.45f, StemColor = "#7C9B52",
            FoliageColor = "#6E8E3A", FoliageTopColor = "#F1D42A",
        },
        new()
        {
            Name = "Potato", Species = "Potato", TriangleBudget = 550, StemCount = 7, Height = 0.5f,
            HeightVariation = 0.25f, StemRadius = 0.009f, BaseSpread = 0.14f, Lean = 38, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 13,
            ClumpSize = 0.2f, ClumpFlatten = 0.85f, LeafSize = 0.17f, Density = 0.5f, StemColor = "#6B8A45",
            FoliageColor = "#35632C", FoliageTopColor = "#7CA24A",
        },
        new()
        {
            Name = "Sugar Beet", Species = "Sugar Beet", TriangleBudget = 300, Height = 0.05f, StemRadius = 0.03f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 15, LeafSize = 0.46f, FrondWidth = 0.36f,
            FrondDroop = 0.55f, LeafShape = LeafShape.Round, StemColor = "#8FA95A", FoliageColor = "#2F6B2E",
            FoliageTopColor = "#7DB04A", FruitSize = 0.13f, FruitColor = "#CDBB97", FruitTipColor = "#B7A27D",
            FruitShape = FruitShape.Cone, FruitPlace = FruitPlace.Root, FruitLength = 1.8f, FruitShown = 0.3f,
        },
        new()
        {
            Name = "Cotton", Species = "Cotton", TriangleBudget = 800, StemCount = 3, Height = 1.05f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.08f, Lean = 18, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 13,
            ClumpSize = 0.2f, ClumpFlatten = 0.85f, LeafSize = 0.16f, Density = 0.5f, LeafShape = LeafShape.Lobed,
            StemColor = "#7A5B42", FoliageColor = "#46682F", FoliageTopColor = "#8A9E4C", FruitSize = 0.104f,
            FruitColor = "#F6F3EA", FruitCount = 26, FruitLength = 0.9f,
        },
        new()
        {
            Name = "Soybean", Species = "Soybean", TriangleBudget = 600, StemCount = 5, Height = 0.75f,
            HeightVariation = 0.25f, StemRadius = 0.009f, BaseSpread = 0.1f, Lean = 16, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 13,
            ClumpSize = 0.17f, ClumpFlatten = 0.85f, LeafSize = 0.14f, Density = 0.5f, StemColor = "#8A8A4E",
            FoliageColor = "#4C7430", FoliageTopColor = "#98B04E", FruitSize = 0.022f, FruitColor = "#B8A658",
            FruitCount = 24, FruitShape = FruitShape.Long, FruitLength = 4,
        },
    ];

    private static PlantRecipe[] Vegetables() =>
    [
        new()
        {
            Name = "Carrot", Species = "Carrot", TriangleBudget = 320, Height = 0.05f, StemRadius = 0.012f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 12, LeafSize = 0.36f, FrondWidth = 0.42f,
            FrondDroop = 0.45f, LeafShape = LeafShape.Needle, StemColor = "#7F9F4A", FoliageColor = "#3B7A2C",
            FoliageTopColor = "#83B84A", FruitSize = 0.045f, FruitColor = "#E8751A", FruitTipColor = "#D9620F",
            FruitShape = FruitShape.Cone, FruitPlace = FruitPlace.Root, FruitLength = 4.2f, FruitShown = 0.17f,
        },
        new()
        {
            Name = "Beetroot", Species = "Beetroot", TriangleBudget = 300, Height = 0.06f, StemRadius = 0.016f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 11, LeafSize = 0.32f, FrondWidth = 0.34f,
            FrondDroop = 0.45f, LeafShape = LeafShape.Round, StemColor = "#8E1F3F", FoliageColor = "#5A2A35",
            FoliageTopColor = "#5F8F42", FruitSize = 0.1f, FruitColor = "#7A1E3A", FruitTipColor = "#5B1029",
            FruitPlace = FruitPlace.Root, FruitLength = 1, FruitShown = 0.5f,
        },
        new()
        {
            Name = "Radish", Species = "Radish", TriangleBudget = 220, Height = 0.03f, StemRadius = 0.008f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 8, LeafSize = 0.17f, FrondWidth = 0.4f,
            FrondDroop = 0.35f, LeafShape = LeafShape.Round, StemColor = "#A9C27A", FoliageColor = "#3F7A30",
            FoliageTopColor = "#8ABF50", FruitSize = 0.035f, FruitColor = "#D42A50", FruitTipColor = "#F6E9EA",
            FruitPlace = FruitPlace.Root, FruitLength = 1.1f, FruitShown = 0.55f,
        },
        new()
        {
            Name = "Onion", Species = "Onion", TriangleBudget = 220, Height = 0.09f, StemRadius = 0.014f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 9, LeafSize = 0.42f, FrondWidth = 0.09f,
            FrondDroop = 0.1f, LeafShape = LeafShape.Pointed, StemColor = "#A9BE84", FoliageColor = "#4C7F45",
            FoliageTopColor = "#8DB46A", FruitSize = 0.085f, FruitColor = "#C98A3C", FruitTipColor = "#A96A2A",
            FruitPlace = FruitPlace.Root, FruitLength = 0.95f, FruitShown = 0.7f,
        },
        new()
        {
            Name = "Leek", Species = "Leek", TriangleBudget = 300, Height = 0.22f, StemRadius = 0.022f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 11, LeafSize = 0.5f, FrondWidth = 0.12f,
            FrondDroop = 0.75f, LeafShape = LeafShape.Pointed, StemColor = "#E3E8CF", FoliageColor = "#4B7F62",
            FoliageTopColor = "#8FB58A",
        },
        new()
        {
            Name = "Cabbage", Species = "Cabbage", TriangleBudget = 520, Height = 0.05f, StemRadius = 0.03f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 16, LeafSize = 0.27f, FrondWidth = 0.95f,
            FrondDroop = -0.35f, LeafShape = LeafShape.Round, StemColor = "#A9BF85", FoliageColor = "#4F8354",
            FoliageTopColor = "#A6CB8E", FruitSize = 0.21f, FruitColor = "#B9D79A", FruitTipColor = "#86AE6E",
            FruitPlace = FruitPlace.Tip, FruitLength = 0.85f, FruitHang = 0,
        },
        new()
        {
            Name = "Red Cabbage", Species = "Red Cabbage", TriangleBudget = 520, Height = 0.05f, StemRadius = 0.03f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 16, LeafSize = 0.27f, FrondWidth = 0.95f,
            FrondDroop = -0.35f, LeafShape = LeafShape.Round, StemColor = "#8C7A93", FoliageColor = "#4C3A5E",
            FoliageTopColor = "#9A7FA8", FruitSize = 0.2f, FruitColor = "#7B3F77", FruitTipColor = "#54285A",
            FruitPlace = FruitPlace.Tip, FruitLength = 0.9f, FruitHang = 0,
        },
        new()
        {
            Name = "Lettuce", Species = "Lettuce", TriangleBudget = 420, Height = 0.03f, StemRadius = 0.02f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 17, LeafSize = 0.17f, FrondWidth = 0.85f,
            FrondDroop = -0.45f, LeafShape = LeafShape.Round, StemColor = "#C9DB9A", FoliageColor = "#5C9A35",
            FoliageTopColor = "#B7DD63",
        },
        new()
        {
            Name = "Cauliflower", Species = "Cauliflower", TriangleBudget = 500, Height = 0.06f, StemRadius = 0.03f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 14, LeafSize = 0.34f, FrondWidth = 0.5f,
            FrondDroop = -0.1f, LeafShape = LeafShape.Round, StemColor = "#A9BF85", FoliageColor = "#3F7350",
            FoliageTopColor = "#8DB688", FruitSize = 0.18f, FruitColor = "#F3EBD3", FruitTipColor = "#DDCFA6",
            FruitPlace = FruitPlace.Tip, FruitLength = 0.7f, FruitHang = 0,
        },
        new()
        {
            Name = "Broccoli", Species = "Broccoli", TriangleBudget = 560, Height = 0.3f, StemRadius = 0.03f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 12, LeafSize = 0.36f, FrondWidth = 0.42f,
            FrondDroop = 0.35f, LeafShape = LeafShape.Round, StemColor = "#9CB878", FoliageColor = "#3C6D4E",
            FoliageTopColor = "#84AE80", FruitSize = 0.18f, FruitColor = "#6DA05A", FruitTipColor = "#467A45",
            FruitPlace = FruitPlace.Tip, FruitLength = 0.75f, FruitHang = 0,
        },
        new()
        {
            Name = "Tomato", Species = "Tomato", TriangleBudget = 1100, StemCount = 2, Height = 1.35f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.05f, Lean = 7, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 5, BranchStart = 0.12f, BranchLength = 0.22f, Foliage = FoliageKind.Clumps, ClumpCount = 14,
            ClumpSize = 0.23f, ClumpFlatten = 0.85f, LeafSize = 0.2f, Density = 0.5f, LeafShape = LeafShape.Compound,
            StemColor = "#6F8F45", FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.12f,
            FruitColor = "#D92A1A", FruitTipColor = "#E2432A", FruitCount = 24, FruitLength = 0.88f, FruitCap = 0.55f,
        },
        new()
        {
            Name = "Pepper", Species = "Pepper", TriangleBudget = 800, StemCount = 2, Height = 0.75f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.04f, Lean = 12, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 10,
            ClumpSize = 0.19f, ClumpFlatten = 0.85f, LeafSize = 0.16f, Density = 0.5f, LeafShape = LeafShape.Pointed,
            StemColor = "#6F8F45", FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.128f,
            FruitColor = "#D3221A", FruitTipColor = "#E24A1E", FruitCount = 9, FruitShape = FruitShape.Cone,
            FruitLength = 1.35f, FruitCap = 0.4f, FruitRibs = 0.45f,
        },
        new()
        {
            Name = "Chili", Species = "Chili", TriangleBudget = 700, StemCount = 2, Height = 0.6f, HeightVariation = 0.25f,
            StemRadius = 0.01f, BaseSpread = 0.04f, Lean = 14, Gnarl = 0.25f, BranchLevels = 1, BranchCount = 3,
            BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 10, ClumpSize = 0.16f,
            ClumpFlatten = 0.85f, LeafSize = 0.13f, Density = 0.5f, LeafShape = LeafShape.Pointed, StemColor = "#6F8F45",
            FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.027f, FruitColor = "#D41E16",
            FruitTipColor = "#E8481C", FruitCount = 24, FruitShape = FruitShape.Cone, FruitLength = 4.6f, FruitCap = 0.9f,
        },
        new()
        {
            Name = "Eggplant", Species = "Eggplant", TriangleBudget = 800, StemCount = 2, Height = 0.85f,
            HeightVariation = 0.25f, StemRadius = 0.013f, BaseSpread = 0.05f, Lean = 12, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 10,
            ClumpSize = 0.22f, ClumpFlatten = 0.85f, LeafSize = 0.2f, Density = 0.5f, StemColor = "#5B4A4C",
            FoliageColor = "#46693A", FoliageTopColor = "#8AA565", FruitSize = 0.136f, FruitColor = "#3A1A3E",
            FruitTipColor = "#2B1230", FruitCount = 7, FruitShape = FruitShape.Drop, FruitLength = 1.9f, FruitCap = 0.6f,
        },
        new()
        {
            Name = "Cucumber", Species = "Cucumber", TriangleBudget = 900, StemCount = 2, Height = 1.5f,
            HeightVariation = 0.25f, StemRadius = 0.01f, BaseSpread = 0.06f, Lean = 5, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 6, BranchStart = 0.1f, BranchLength = 0.18f, Foliage = FoliageKind.Clumps, ClumpCount = 15,
            ClumpSize = 0.22f, ClumpFlatten = 0.85f, LeafSize = 0.2f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#6F8F45", FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.072f,
            FruitColor = "#2F6A2A", FruitTipColor = "#6E9A45", FruitCount = 12, FruitShape = FruitShape.Long,
            FruitLength = 4.5f,
        },
        new()
        {
            Name = "Peas", Species = "Peas", TriangleBudget = 700, StemCount = 3, Height = 1.1f, HeightVariation = 0.25f,
            StemRadius = 0.007f, BaseSpread = 0.07f, Lean = 8, Gnarl = 0.25f, BranchLevels = 1, BranchCount = 4,
            BranchStart = 0.1f, BranchLength = 0.18f, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 0.17f,
            ClumpFlatten = 0.85f, LeafSize = 0.13f, Density = 0.5f, StemColor = "#8DB062", FoliageColor = "#4F8A3A",
            FoliageTopColor = "#A3CC66", FruitSize = 0.026f, FruitColor = "#7DB43E", FruitTipColor = "#97C653",
            FruitCount = 30, FruitShape = FruitShape.Long, FruitLength = 5,
        },
        new()
        {
            Name = "Pumpkin", Species = "Pumpkin", TriangleBudget = 1100, StemCount = 7, Height = 0.95f,
            HeightVariation = 0.25f, StemRadius = 0.014f, BaseSpread = 0.1f, Lean = 72, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 2, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 15,
            ClumpSize = 0.3f, ClumpFlatten = 0.6f, LeafSize = 0.3f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#6F8F45", FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.38f,
            FruitColor = "#E0741A", FruitTipColor = "#C95C10", FruitCount = 3, FruitPlace = FruitPlace.Ground,
            FruitLength = 0.78f, FruitCap = -0.3f, FruitRibs = 0.6f, Droop = -0.1f,
        },
        new()
        {
            Name = "Zucchini", Species = "Zucchini", TriangleBudget = 520, Height = 0.1f, StemRadius = 0.03f, Taper = 0.3f,
            Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 10, LeafSize = 0.55f, FrondWidth = 0.5f,
            FrondDroop = 0.2f, LeafShape = LeafShape.Round, StemColor = "#6F8F45", FoliageColor = "#3E6E2C",
            FoliageTopColor = "#86AE4C", FruitSize = 0.075f, FruitColor = "#3F7A34", FruitTipColor = "#7FA652",
            FruitCount = 5, FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Ground, FruitLength = 4,
        },
    ];

    private static PlantRecipe[] FruitPlants() =>
    [
        new()
        {
            Name = "Apple Tree", Species = "Apple Tree", TriangleBudget = 2600, Height = 4.5f, StemRadius = 0.17f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 17, ClumpSize = 1,
            ClumpFlatten = 0.8f, LeafSize = 0.55f, Density = 0.55f, StemColor = "#6A5848", FoliageColor = "#3C6A2B",
            FoliageTopColor = "#86AE48", FruitSize = 0.16f, FruitColor = "#C41F1C", FruitTipColor = "#D2482A",
            FruitCount = 55, FruitLength = 0.92f,
        },
        new()
        {
            Name = "Pear Tree", Species = "Pear Tree", TriangleBudget = 2500, Height = 5.5f, StemRadius = 0.17f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 42, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 1,
            ClumpFlatten = 0.8f, LeafSize = 0.55f, Density = 0.55f, StemColor = "#665648", FoliageColor = "#3F6C2C",
            FoliageTopColor = "#8FB44C", FruitSize = 0.16f, FruitColor = "#B9B83C", FruitTipColor = "#D8C24A",
            FruitCount = 50, FruitShape = FruitShape.Drop, FruitLength = 1.35f,
        },
        new()
        {
            Name = "Plum Tree", Species = "Plum Tree", TriangleBudget = 2300, Height = 4.2f, StemRadius = 0.14f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 15, ClumpSize = 0.95f,
            ClumpFlatten = 0.8f, LeafSize = 0.5f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#5A4A42",
            FoliageColor = "#3F682F", FoliageTopColor = "#83A648", FruitSize = 0.096f, FruitColor = "#4A2A63",
            FruitTipColor = "#6A3A78", FruitCount = 70, FruitLength = 1.2f,
        },
        new()
        {
            Name = "Cherry Tree", Species = "Cherry Tree", TriangleBudget = 2500, Height = 5.5f, StemRadius = 0.18f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 1.1f,
            ClumpFlatten = 0.8f, LeafSize = 0.55f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#6B463C",
            FoliageColor = "#37652B", FoliageTopColor = "#7DA645", FruitSize = 0.072f, FruitColor = "#B5121B",
            FruitTipColor = "#8F0C16", FruitCount = 95, Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Peach Tree", Species = "Peach Tree", TriangleBudget = 2200, Height = 3.6f, StemRadius = 0.13f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 15, ClumpSize = 0.85f,
            ClumpFlatten = 0.8f, LeafSize = 0.5f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#6E5648",
            FoliageColor = "#4A7430", FoliageTopColor = "#9DB750", FruitSize = 0.144f, FruitColor = "#E8803C",
            FruitTipColor = "#D8452E", FruitCount = 45, Crown = CrownShape.Umbrella,
        },
        new()
        {
            Name = "Orange Tree", Species = "Orange Tree", TriangleBudget = 2200, Height = 3.6f, StemRadius = 0.13f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.26f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 0.95f,
            ClumpFlatten = 0.8f, LeafSize = 0.48f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#6C6150",
            FoliageColor = "#215326", FoliageTopColor = "#5C8F38", FruitSize = 0.16f, FruitColor = "#F28A14",
            FruitTipColor = "#F59B20", FruitCount = 60, Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Lemon Tree", Species = "Lemon Tree", TriangleBudget = 2100, Height = 3.2f, StemRadius = 0.11f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.26f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 0.85f,
            ClumpFlatten = 0.8f, LeafSize = 0.45f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#6F6654",
            FoliageColor = "#2F6429", FoliageTopColor = "#7DA83E", FruitSize = 0.12f, FruitColor = "#F3D32A",
            FruitTipColor = "#F6DE4A", FruitCount = 55, FruitLength = 1.35f, Bark = BarkKind.Smooth,
        },
        new()
        {
            Name = "Olive Tree", Species = "Olive Tree", TriangleBudget = 2200, Height = 4.5f, StemRadius = 0.32f,
            Taper = 0.75f, RootFlare = 0.9f, Gnarl = 0.6f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 0.95f,
            ClumpFlatten = 0.8f, LeafSize = 0.5f, Density = 0.55f, LeafShape = LeafShape.Pointed, StemColor = "#857A6A",
            FoliageColor = "#5F7350", FoliageTopColor = "#A9B48C", FruitSize = 0.048f, FruitColor = "#4B4A2C",
            FruitTipColor = "#2E2A2E", FruitCount = 90, FruitLength = 1.35f,
        },
        new()
        {
            Name = "Grapevine", Species = "Grapevine", TriangleBudget = 1200, StemCount = 1, Height = 1.7f,
            HeightVariation = 0.25f, StemRadius = 0.035f, BaseSpread = 0, Lean = 0, Gnarl = 0.45f, BranchLevels = 1,
            BranchCount = 7, BranchStart = 0.5f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 16,
            ClumpSize = 0.38f, ClumpFlatten = 0.85f, LeafSize = 0.28f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#5D4636", FoliageColor = "#4B7A2C", FoliageTopColor = "#9DBB4C", FruitSize = 0.208f,
            FruitColor = "#4A2458", FruitTipColor = "#33183F", FruitCount = 14, FruitShape = FruitShape.Cluster,
            FruitLength = 1.8f, Crown = CrownShape.Umbrella,
        },
        new()
        {
            Name = "Pineapple", Species = "Pineapple", TriangleBudget = 620, Height = 0.22f, StemRadius = 0.03f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 28, LeafSize = 0.65f, FrondWidth = 0.1f,
            FrondDroop = 0.2f, LeafShape = LeafShape.Pointed, StemColor = "#8C9A5C", FoliageColor = "#4A7050",
            FoliageTopColor = "#9DB57C", FruitSize = 0.14f, FruitColor = "#D9962A", FruitTipColor = "#B97A22",
            FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Tip, FruitLength = 1.6f, FruitHang = 0, FruitCap = -0.95f,
            FruitRibs = 0.25f,
        },
        new()
        {
            Name = "Watermelon", Species = "Watermelon", TriangleBudget = 1000, StemCount = 7, Height = 1.1f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.1f, Lean = 74, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 2, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 15,
            ClumpSize = 0.28f, ClumpFlatten = 0.5f, LeafSize = 0.24f, Density = 0.5f, LeafShape = LeafShape.Lobed,
            StemColor = "#6F8F45", FoliageColor = "#3E6E2C", FoliageTopColor = "#86AE4C", FruitSize = 0.3f,
            FruitColor = "#2F6B2C", FruitTipColor = "#3C7A34", FruitCount = 3, FruitPlace = FruitPlace.Ground,
            FruitLength = 1.35f, FruitRibs = 0.75f, Droop = -0.1f,
        },
        new()
        {
            Name = "Melon", Species = "Melon", TriangleBudget = 900, StemCount = 6, Height = 0.85f, HeightVariation = 0.25f,
            StemRadius = 0.011f, BaseSpread = 0.1f, Lean = 72, Gnarl = 0.25f, BranchLevels = 1, BranchCount = 2,
            BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 14, ClumpSize = 0.24f,
            ClumpFlatten = 0.55f, LeafSize = 0.22f, Density = 0.5f, StemColor = "#6F8F45", FoliageColor = "#3E6E2C",
            FoliageTopColor = "#86AE4C", FruitSize = 0.2f, FruitColor = "#D8BE6A", FruitTipColor = "#C9A94E",
            FruitCount = 4, FruitPlace = FruitPlace.Ground, FruitLength = 1.08f, FruitRibs = 0.3f, Droop = -0.1f,
        },
    ];

    private static PlantRecipe[] Berries() =>
    [
        new()
        {
            Name = "Strawberry", Species = "Strawberry", TriangleBudget = 700, StemCount = 8, Height = 0.24f,
            HeightVariation = 0.25f, StemRadius = 0.004f, BaseSpread = 0.09f, Lean = 48, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 13,
            ClumpSize = 0.095f, ClumpFlatten = 0.7f, LeafSize = 0.095f, Density = 0.5f, StemColor = "#8FA85A",
            FoliageColor = "#2F6B2C", FoliageTopColor = "#7FB548", FruitSize = 0.054f, FruitColor = "#D81E22",
            FruitTipColor = "#E8382A", FruitCount = 14, FruitShape = FruitShape.Cone, FruitLength = 1.25f, FruitCap = 0.6f,
        },
        new()
        {
            Name = "Raspberry", Species = "Raspberry", TriangleBudget = 1100, StemCount = 7, Height = 1.5f,
            HeightVariation = 0.25f, StemRadius = 0.01f, BaseSpread = 0.2f, Lean = 22, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 18,
            ClumpSize = 0.3f, ClumpFlatten = 0.85f, LeafSize = 0.24f, Density = 0.5f, LeafShape = LeafShape.Compound,
            StemColor = "#8A6A4C", FoliageColor = "#3F6E33", FoliageTopColor = "#8FB45C", FruitSize = 0.048f,
            FruitColor = "#C8203C", FruitTipColor = "#D83A50", FruitCount = 60, FruitShape = FruitShape.Cone,
            FruitLength = 1.2f, FruitCap = 0.4f,
        },
        new()
        {
            Name = "Blackberry", Species = "Blackberry", TriangleBudget = 1100, StemCount = 8, Height = 1.4f,
            HeightVariation = 0.25f, StemRadius = 0.011f, BaseSpread = 0.22f, Lean = 48, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 18,
            ClumpSize = 0.32f, ClumpFlatten = 0.85f, LeafSize = 0.25f, Density = 0.5f, LeafShape = LeafShape.Compound,
            StemColor = "#6B4A48", FoliageColor = "#33602E", FoliageTopColor = "#79A048", FruitSize = 0.048f,
            FruitColor = "#2A1830", FruitTipColor = "#5A1A36", FruitCount = 65, FruitLength = 1.2f, FruitCap = 0.4f,
            Droop = 0.6f,
        },
        new()
        {
            Name = "Blueberry", Species = "Blueberry", TriangleBudget = 900, StemCount = 7, Height = 1.1f,
            HeightVariation = 0.25f, StemRadius = 0.011f, BaseSpread = 0.14f, Lean = 24, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 15,
            ClumpSize = 0.26f, ClumpFlatten = 0.85f, LeafSize = 0.17f, Density = 0.5f, LeafShape = LeafShape.Pointed,
            StemColor = "#7A6048", FoliageColor = "#3C6B45", FoliageTopColor = "#86A85C", FruitSize = 0.038f,
            FruitColor = "#3F5C9A", FruitTipColor = "#2C4478", FruitCount = 80,
        },
        new()
        {
            Name = "Red Currant", Species = "Red Currant", TriangleBudget = 1000, StemCount = 7, Height = 1.2f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.15f, Lean = 26, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 16,
            ClumpSize = 0.28f, ClumpFlatten = 0.85f, LeafSize = 0.21f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#7A6650", FoliageColor = "#3F7030", FoliageTopColor = "#92B550", FruitSize = 0.072f,
            FruitColor = "#D3141C", FruitTipColor = "#E63A34", FruitCount = 34, FruitShape = FruitShape.Cluster,
            FruitLength = 2.6f,
        },
        new()
        {
            Name = "Black Currant", Species = "Black Currant", TriangleBudget = 1000, StemCount = 7, Height = 1.25f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.15f, Lean = 26, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 16,
            ClumpSize = 0.29f, ClumpFlatten = 0.85f, LeafSize = 0.22f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#6E5A48", FoliageColor = "#386A2E", FoliageTopColor = "#86AC4A", FruitSize = 0.08f,
            FruitColor = "#1F1828", FruitTipColor = "#2E2438", FruitCount = 32, FruitShape = FruitShape.Cluster,
            FruitLength = 2.1f,
        },
        new()
        {
            Name = "Gooseberry", Species = "Gooseberry", TriangleBudget = 900, StemCount = 7, Height = 1,
            HeightVariation = 0.25f, StemRadius = 0.011f, BaseSpread = 0.13f, Lean = 36, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 15,
            ClumpSize = 0.25f, ClumpFlatten = 0.85f, LeafSize = 0.17f, Density = 0.5f, LeafShape = LeafShape.Palmate,
            StemColor = "#7E6A54", FoliageColor = "#42702F", FoliageTopColor = "#97B956", FruitSize = 0.048f,
            FruitColor = "#A9BE52", FruitTipColor = "#C2CC6C", FruitCount = 60, FruitLength = 1.15f, FruitRibs = 0.25f,
        },
        new()
        {
            Name = "Elderberry", Species = "Elderberry", TriangleBudget = 1700, Height = 3.4f, StemRadius = 0.08f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 1, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 0.75f,
            ClumpFlatten = 0.8f, LeafSize = 0.42f, Density = 0.55f, LeafShape = LeafShape.Compound, StemColor = "#8A7B66",
            FoliageColor = "#3A6A30", FoliageTopColor = "#83AC4C", FruitSize = 0.32f, FruitColor = "#241726",
            FruitTipColor = "#38203A", FruitCount = 26, FruitShape = FruitShape.Cluster, FruitLength = 0.6f, StemCount = 4,
            BaseSpread = 0.25f, Lean = 22, HeightVariation = 0.25f,
        },
        new()
        {
            Name = "Sea Buckthorn", Species = "Sea Buckthorn", TriangleBudget = 1600, Height = 2.8f, StemRadius = 0.06f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 1, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 0.55f,
            ClumpFlatten = 0.8f, LeafSize = 0.32f, Density = 0.45f, LeafShape = LeafShape.Needle, StemColor = "#6F6250",
            FoliageColor = "#6D8560", FoliageTopColor = "#AEBB92", FruitSize = 0.104f, FruitColor = "#F08A14",
            FruitTipColor = "#F5A124", FruitCount = 60, FruitShape = FruitShape.Cluster, FruitLength = 1.7f, StemCount = 3,
            BaseSpread = 0.2f, Lean = 20, HeightVariation = 0.25f,
        },
        new()
        {
            Name = "Hawthorn", Species = "Hawthorn", TriangleBudget = 1700, Height = 3.8f, StemRadius = 0.09f,
            Taper = 0.75f, RootFlare = 0.45f, Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.32f,
            BranchAngle = 58, BranchLength = 0.52f, Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 0.75f,
            ClumpFlatten = 0.8f, LeafSize = 0.38f, Density = 0.55f, LeafShape = LeafShape.Lobed, StemColor = "#6B5F52",
            FoliageColor = "#35602C", FoliageTopColor = "#7A9E44", FruitSize = 0.051f, FruitColor = "#B01A1E",
            FruitTipColor = "#C93026", FruitCount = 100, StemCount = 2, BaseSpread = 0.15f, Lean = 14,
        },
        new()
        {
            Name = "Dog Rose", Species = "Dog Rose", TriangleBudget = 1100, StemCount = 8, Height = 1.7f,
            HeightVariation = 0.25f, StemRadius = 0.012f, BaseSpread = 0.2f, Lean = 42, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 17,
            ClumpSize = 0.38f, ClumpFlatten = 0.85f, LeafSize = 0.26f, Density = 0.5f, LeafShape = LeafShape.Compound,
            StemColor = "#7B6A48", FoliageColor = "#477334", FoliageTopColor = "#93B254", FruitSize = 0.054f,
            FruitColor = "#D8321C", FruitTipColor = "#E2561E", FruitCount = 55, FruitShape = FruitShape.Drop,
            FruitLength = 1.5f, Droop = 0.55f,
        },
        new()
        {
            Name = "Holly", Species = "Holly", TriangleBudget = 1200, StemCount = 4, Height = 2, HeightVariation = 0.25f,
            StemRadius = 0.03f, BaseSpread = 0.15f, Lean = 14, Gnarl = 0.25f, BranchLevels = 1, BranchCount = 3,
            BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 17, ClumpSize = 0.42f,
            ClumpFlatten = 1, LeafSize = 0.27f, Density = 0.5f, LeafShape = LeafShape.Lobed, StemColor = "#77705F",
            FoliageColor = "#1D4A29", FoliageTopColor = "#4C8038", FruitSize = 0.042f, FruitColor = "#D0141A",
            FruitTipColor = "#DB2A20", FruitCount = 90,
        },
    ];

    private static PlantRecipe[] Vines() =>
    [
        new()
        {
            Name = "English Ivy", Species = "English Ivy", TriangleBudget = 900, Vine = VineForm.Wall, StemCount = 9,
            Height = 2.6f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.9f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 20, LeafSize = 0.24f, LeafShape = LeafShape.Palmate,
            StemColor = "#5E4C3C", FoliageColor = "#1F4A2A", FoliageTopColor = "#6A9A48",
        },
        new()
        {
            Name = "Ivy Pillar", Species = "Ivy Pillar", TriangleBudget = 800, Vine = VineForm.Pole, StemCount = 7,
            Height = 2.8f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.25f, Lean = 28,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 14, LeafSize = 0.2f, LeafShape = LeafShape.Palmate,
            StemColor = "#5E4C3C", FoliageColor = "#1F4A2A", FoliageTopColor = "#6A9A48", VineRadius = 0.25f,
        },
        new()
        {
            Name = "Ground Ivy", Species = "Ground Ivy", TriangleBudget = 700, Vine = VineForm.Ground, StemCount = 10,
            Height = 1.1f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.5f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 9, LeafSize = 0.2f, LeafShape = LeafShape.Palmate,
            StemColor = "#6A563F", FoliageColor = "#24502C", FoliageTopColor = "#74A24E",
        },
        new()
        {
            Name = "Hanging Ivy", Species = "Hanging Ivy", TriangleBudget = 700, Vine = VineForm.Hanging, StemCount = 11,
            Height = 1.8f, HeightVariation = 0.65f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.6f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 0, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 18, LeafSize = 0.17f, LeafShape = LeafShape.Palmate,
            StemColor = "#5E4C3C", FoliageColor = "#255530", FoliageTopColor = "#79A650",
        },
        new()
        {
            Name = "Virginia Creeper", Species = "Virginia Creeper", TriangleBudget = 1000, Vine = VineForm.Wall,
            StemCount = 10, Height = 3.2f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 1.2f,
            Lean = 30, Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45,
            BranchLength = 0.4f, Foliage = FoliageKind.Vine, LeafCount = 22, LeafSize = 0.28f,
            LeafShape = LeafShape.Compound, StemColor = "#6B4A3A", FoliageColor = "#7E1D1F", FoliageTopColor = "#D9572B",
        },
        new()
        {
            Name = "Climbing Rose", Species = "Climbing Rose", TriangleBudget = 1200, Vine = VineForm.Wall, StemCount = 7,
            Height = 2.4f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.9f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 17, LeafSize = 0.24f, LeafShape = LeafShape.Compound,
            StemColor = "#5F5A3C", FoliageColor = "#2F5F2E", FoliageTopColor = "#7FAA4C", FruitSize = 0.13f,
            FruitColor = "#D8365A", FruitTipColor = "#F08AA0", FruitCount = 5, FruitPlace = FruitPlace.Stem,
            FruitLength = 0.75f, FruitHang = 0,
        },
        new()
        {
            Name = "Bougainvillea", Species = "Bougainvillea", TriangleBudget = 1100, Vine = VineForm.Wall, StemCount = 9,
            Height = 2.8f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 1.1f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 22, LeafSize = 0.26f, LeafShape = LeafShape.Pointed,
            StemColor = "#7A6248", FoliageColor = "#4F7A38", FoliageTopColor = "#D8328C",
        },
        new()
        {
            Name = "Wisteria", Species = "Wisteria", TriangleBudget = 1300, Vine = VineForm.Hanging, StemCount = 12,
            Height = 1.6f, HeightVariation = 0.5f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 1.1f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 0, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 15, LeafSize = 0.24f, LeafShape = LeafShape.Compound,
            StemColor = "#6F5C4C", FoliageColor = "#5E8A3E", FoliageTopColor = "#A6C864", FruitSize = 0.12f,
            FruitColor = "#8E6FC4", FruitTipColor = "#C9B5EA", FruitCount = 2, FruitShape = FruitShape.Cluster,
            FruitPlace = FruitPlace.Stem, FruitLength = 2.8f,
        },
        new()
        {
            Name = "Hops", Species = "Hops", TriangleBudget = 900, Vine = VineForm.Pole, StemCount = 4, Height = 3.4f,
            HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.1f, Lean = 38, Gnarl = 0.35f,
            BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 18, LeafSize = 0.22f, LeafShape = LeafShape.Palmate,
            StemColor = "#7E8A4A", FoliageColor = "#3F6E30", FoliageTopColor = "#93B958", VineRadius = 0.05f,
            FruitSize = 0.07f, FruitColor = "#C6D67A", FruitTipColor = "#E2EBA8", FruitCount = 7,
            FruitShape = FruitShape.Drop, FruitPlace = FruitPlace.Stem, FruitLength = 1.4f,
        },
        new()
        {
            Name = "Passion Vine", Species = "Passion Vine", TriangleBudget = 900, Vine = VineForm.Wall, StemCount = 7,
            Height = 2.2f, HeightVariation = 0.3f, StemRadius = 0.014f, Taper = 0.7f, BaseSpread = 0.9f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 1, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 16, LeafSize = 0.22f, LeafShape = LeafShape.Lobed,
            StemColor = "#6E7A44", FoliageColor = "#2F6A34", FoliageTopColor = "#83B255", FruitSize = 0.1f,
            FruitColor = "#6A2C6E", FruitTipColor = "#94477F", FruitCount = 3, FruitPlace = FruitPlace.Stem,
            FruitLength = 1.15f,
        },
        new()
        {
            Name = "Jungle Liana", Species = "Jungle Liana", TriangleBudget = 800, Vine = VineForm.Hanging, StemCount = 7,
            Height = 6, HeightVariation = 0.4f, StemRadius = 0.035f, Taper = 0.7f, BaseSpread = 0.9f, Lean = 30,
            Gnarl = 0.6f, BranchLevels = 1, BranchCount = 2, BranchStart = 0.15f, BranchAngle = 25, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 16, LeafSize = 0.42f, LeafShape = LeafShape.Round,
            StemColor = "#5A4A38", FoliageColor = "#2C5A2C", FoliageTopColor = "#6E9C44",
        },
        new()
        {
            Name = "Spanish Moss", Species = "Spanish Moss", TriangleBudget = 500, Vine = VineForm.Hanging, StemCount = 15,
            Height = 1.3f, HeightVariation = 0.7f, StemRadius = 0.004f, Taper = 0.7f, BaseSpread = 0.45f, Lean = 30,
            Gnarl = 0.35f, BranchLevels = 0, BranchCount = 3, BranchStart = 0.15f, BranchAngle = 45, BranchLength = 0.4f,
            Foliage = FoliageKind.Vine, LeafCount = 8, LeafSize = 0.26f, LeafShape = LeafShape.Needle,
            StemColor = "#8F9684", FoliageColor = "#7F8A74", FoliageTopColor = "#B3BDA3",
        },
    ];
}
