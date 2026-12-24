namespace BadVeggies.Core;

public static partial class Species
{
    private static PlantRecipe[] Ponds() =>
    [
        new()
        {
            Name = "Water Lily", Species = "Water Lily", TriangleBudget = 520, StemCount = 3, Height = 0.12f,
            HeightVariation = 0.25f, StemRadius = 0.006f, Taper = 0.2f, BaseSpread = 0.7f, Lean = 12, Gnarl = 0.1f,
            Foliage = FoliageKind.Pads, LeafCount = 13, LeafSize = 0.3f, Bark = BarkKind.Smooth, StemColor = "#6E8A3E",
            FoliageColor = "#2E5E36", FoliageTopColor = "#6FA24A", FlowerSize = 0.2f, PetalCount = 16, FlowerCup = 0.55f,
            HeartSize = 0.3f, HeartColor = "#F0B92E", FlowerColor = "#F7F3F0",
        },
        new()
        {
            Name = "Pink Water Lily", Species = "Pink Water Lily", TriangleBudget = 520, StemCount = 4, Height = 0.12f,
            HeightVariation = 0.25f, StemRadius = 0.006f, Taper = 0.2f, BaseSpread = 0.7f, Lean = 12, Gnarl = 0.1f,
            Foliage = FoliageKind.Pads, LeafCount = 11, LeafSize = 0.26f, Bark = BarkKind.Smooth, StemColor = "#7A5A3E",
            FoliageColor = "#3A5A34", FoliageTopColor = "#7E9A48", FlowerSize = 0.19f, PetalCount = 16, FlowerCup = 0.65f,
            HeartSize = 0.28f, HeartColor = "#F2C23A", FlowerColor = "#E06A9C",
        },
        new()
        {
            Name = "Giant Water Lily", Species = "Giant Water Lily", TriangleBudget = 620, StemCount = 2, Height = 0.2f,
            HeightVariation = 0.25f, StemRadius = 0.02f, Taper = 0.2f, BaseSpread = 1.9f, Lean = 12, Gnarl = 0.1f,
            Foliage = FoliageKind.Pads, LeafCount = 7, LeafSize = 1.5f, Bark = BarkKind.Smooth, StemColor = "#9A5B4A",
            FoliageColor = "#3D7038", FoliageTopColor = "#86B050", PadRim = 0.09f, FlowerSize = 0.34f, PetalCount = 16,
            FlowerCup = 0.8f, HeartSize = 0.25f, HeartColor = "#D98CA8", FlowerColor = "#F5E4EA",
        },
        new()
        {
            Name = "Lotus", Species = "Lotus", TriangleBudget = 900, StemCount = 13, Height = 1f, HeightVariation = 0.25f,
            StemRadius = 0.01f, Taper = 0.2f, BaseSpread = 0.65f, Lean = 12, Gnarl = 0.1f, Foliage = FoliageKind.Pads,
            LeafCount = 7, LeafSize = 0.42f, Bark = BarkKind.Smooth, StemColor = "#7F9A56", FoliageColor = "#3C7350",
            FoliageTopColor = "#86B27C", BloomCount = 4, FlowerSize = 0.26f, PetalCount = 14, FlowerCup = 0.75f,
            HeartSize = 0.34f, HeartColor = "#E3C04A", FlowerColor = "#EF93B4",
        },
        new()
        {
            Name = "Frogbit", Species = "Frogbit", TriangleBudget = 420, StemCount = 4, Height = 0.07f,
            HeightVariation = 0.25f, StemRadius = 0.003f, Taper = 0.2f, BaseSpread = 0.45f, Lean = 12, Gnarl = 0.1f,
            Foliage = FoliageKind.Pads, LeafCount = 26, LeafSize = 0.09f, Bark = BarkKind.Smooth, StemColor = "#6E8A3E",
            FoliageColor = "#3C7038", FoliageTopColor = "#8BB656", FlowerSize = 0.045f, PetalCount = 3, HeartSize = 0.4f,
            HeartColor = "#F1CC3C", FlowerColor = "#F8F6F0",
        },
        new()
        {
            Name = "Duckweed", Species = "Duckweed", TriangleBudget = 120, StemCount = 1, Height = 0.1f,
            HeightVariation = 0.25f, StemRadius = 0.006f, Taper = 0.2f, BaseSpread = 1f, Lean = 12, Gnarl = 0.1f,
            Foliage = FoliageKind.Pads, LeafCount = 40, LeafSize = 0.02f, Bark = BarkKind.Smooth, StemColor = "#6E8A3E",
            FoliageColor = "#5E8E2E", FoliageTopColor = "#A9CC4C",
        },
        new()
        {
            Name = "Water Hyacinth", Species = "Water Hyacinth", TriangleBudget = 620, StemCount = 1, Height = 0.05f,
            StemRadius = 0.03f, Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 13, LeafSize = 0.34f,
            FrondWidth = 0.42f, FrondDroop = 0.25f, StemColor = "#86A35A", FoliageColor = "#2F6E34",
            FoliageTopColor = "#86BB52", FruitSize = 0.1f, FruitColor = "#9C83D6", FruitTipColor = "#C7B6EE",
            FruitShape = FruitShape.Cluster, FruitPlace = FruitPlace.Tip, FruitLength = 1.9f, FruitHang = -1,
        },
        new()
        {
            Name = "Cattail", Species = "Cattail", TriangleBudget = 420, StemForm = StemForm.Ribbon, StemCount = 34,
            Height = 1.9f, HeightVariation = 0.25f, StemRadius = 0.013f, BaseSpread = 0.3f, Lean = 8, Gnarl = 0.08f,
            Droop = 0.12f, FoliageColor = "#4C6E36", FoliageTopColor = "#9DB25E", BloomCount = 9, FruitSize = 0.045f,
            FruitColor = "#5C3A22", FruitTipColor = "#6B4527", FruitShape = FruitShape.Long, FruitPlace = FruitPlace.Tip,
            FruitLength = 5, FruitHang = -1,
        },
        new()
        {
            Name = "Yellow Iris", Species = "Yellow Iris", TriangleBudget = 420, StemForm = StemForm.Ribbon, StemCount = 26,
            Height = 0.95f, HeightVariation = 0.35f, StemRadius = 0.016f, BaseSpread = 0.16f, Lean = 16, Gnarl = 0.08f,
            Droop = 0.15f, FoliageColor = "#3E6B3A", FoliageTopColor = "#8DB45A", BloomCount = 5, FlowerSize = 0.17f,
            PetalCount = 6, FlowerCup = 0.6f, FlowerTilt = 0.5f, HeartSize = 0.22f, HeartColor = "#A8701C",
            FlowerColor = "#F3CE2B",
        },
        new()
        {
            Name = "Bulrush", Species = "Bulrush", TriangleBudget = 300, StemForm = StemForm.Ribbon, StemCount = 40,
            Height = 1.7f, HeightVariation = 0.35f, StemRadius = 0.007f, BaseSpread = 0.28f, Lean = 7, Gnarl = 0.08f,
            Droop = 0.05f, FoliageColor = "#3B5E34", FoliageTopColor = "#7E9C4E", BloomCount = 22, FruitSize = 0.045f,
            FruitColor = "#7A4F2C", FruitTipColor = "#94683A", FruitShape = FruitShape.Cluster, FruitPlace = FruitPlace.Tip,
            FruitLength = 1.2f, FruitHang = 0.3f,
        },
        new()
        {
            Name = "Arrowhead", Species = "Arrowhead", TriangleBudget = 420, StemCount = 9, Height = 0.6f,
            HeightVariation = 0.35f, StemRadius = 0.008f, Taper = 0.4f, BaseSpread = 0.12f, Lean = 24, Gnarl = 0.08f,
            Foliage = FoliageKind.Fronds, LeafCount = 3, LeafSize = 0.24f, FrondWidth = 0.42f, FrondDroop = 0.5f,
            LeafShape = LeafShape.Pointed, Bark = BarkKind.Smooth, StemColor = "#7E9E50", FoliageColor = "#3A7034",
            FoliageTopColor = "#8ABB55",
        },
    ];

    private static PlantRecipe[] Rivers() =>
    [
        new()
        {
            Name = "Water Crowfoot", Species = "Water Crowfoot", TriangleBudget = 900, Vine = VineForm.Water, StemCount = 9,
            Height = 2.2f, HeightVariation = 0.35f, StemRadius = 0.006f, Taper = 0.6f, BaseSpread = 0.35f, Lean = 20,
            Gnarl = 0.3f, Current = 0.75f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 24,
            LeafSize = 0.16f, FrondWidth = 0.16f, Bark = BarkKind.Smooth, StemColor = "#5E7A3A", FoliageColor = "#2E5A2E",
            FoliageTopColor = "#7FA24A", BranchLevels = 1, BranchCount = 2, BranchAngle = 25, BranchLength = 0.5f,
            FruitSize = 0.05f, FruitColor = "#F8F6EC", FruitTipColor = "#F3D65A", FruitCount = 4,
            FruitPlace = FruitPlace.Stem, FruitLength = 0.35f, FruitHang = -1,
        },
        new()
        {
            Name = "River Pondweed", Species = "River Pondweed", TriangleBudget = 700, Vine = VineForm.Water, StemCount = 8,
            Height = 1.8f, HeightVariation = 0.35f, StemRadius = 0.006f, Taper = 0.6f, BaseSpread = 0.3f, Lean = 20,
            Gnarl = 0.25f, Current = 0.6f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 22,
            LeafSize = 0.24f, FrondWidth = 0.2f, Bark = BarkKind.Smooth, StemColor = "#6B7A3A", FoliageColor = "#4A6428",
            FoliageTopColor = "#A3A850",
        },
        new()
        {
            Name = "Milfoil", Species = "Milfoil", TriangleBudget = 900, Vine = VineForm.Water, StemCount = 10,
            Height = 1.4f, HeightVariation = 0.35f, StemRadius = 0.005f, Taper = 0.6f, BaseSpread = 0.3f, Lean = 20,
            Gnarl = 0.25f, Current = 0.4f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 34,
            LeafSize = 0.13f, FrondWidth = 0.14f, Bark = BarkKind.Smooth, StemColor = "#7E6248", FoliageColor = "#456A42",
            FoliageTopColor = "#8AA35A",
        },
        new()
        {
            Name = "Tape Grass", Species = "Tape Grass", TriangleBudget = 320, StemForm = StemForm.Ribbon, StemCount = 46,
            Height = 1.5f, HeightVariation = 0.35f, StemRadius = 0.011f, BaseSpread = 0.25f, Lean = 14, Gnarl = 0.08f,
            Droop = 0.1f, FoliageColor = "#2F5C34", FoliageTopColor = "#8CB05A", Current = 0.7f,
        },
        new()
        {
            Name = "Water Moss", Species = "Water Moss", TriangleBudget = 700, Vine = VineForm.Water, StemCount = 16,
            Height = 0.55f, HeightVariation = 0.35f, StemRadius = 0.004f, Taper = 0.6f, BaseSpread = 0.22f, Lean = 45,
            Gnarl = 0.25f, Current = 0.55f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 26,
            LeafSize = 0.07f, FrondWidth = 0.4f, Bark = BarkKind.Smooth, StemColor = "#3E4A2A", FoliageColor = "#23401F",
            FoliageTopColor = "#5E7F36", BranchLevels = 1, BranchCount = 2, BranchAngle = 35, BranchLength = 0.5f,
        },
        new()
        {
            Name = "Watercress", Species = "Watercress", TriangleBudget = 700, StemCount = 12, Height = 0.28f,
            HeightVariation = 0.25f, StemRadius = 0.004f, BaseSpread = 0.24f, Lean = 50, Gnarl = 0.25f, BranchLevels = 1,
            BranchCount = 3, BranchStart = 0.3f, BranchLength = 0.42f, Foliage = FoliageKind.Clumps, ClumpCount = 16,
            ClumpSize = 0.12f, ClumpFlatten = 0.6f, LeafSize = 0.1f, Density = 0.5f, StemColor = "#7E9A58",
            FoliageColor = "#2F6A30", FoliageTopColor = "#7FBA4E",
        },
    ];

    private static PlantRecipe[] Ocean() =>
    [
        new()
        {
            Name = "Giant Kelp", Species = "Giant Kelp", TriangleBudget = 1500, Vine = VineForm.Water, StemCount = 6,
            Height = 9, HeightVariation = 0.35f, StemRadius = 0.025f, Taper = 0.6f, BaseSpread = 0.6f, Lean = 12,
            Gnarl = 0.15f, Current = 0.15f, BranchStart = 0.1f, Foliage = FoliageKind.Vine, LeafCount = 40, LeafSize = 0.9f,
            FrondWidth = 0.26f, Bark = BarkKind.Smooth, StemColor = "#7A682C", FoliageColor = "#75652A",
            FoliageTopColor = "#C29C42", FruitSize = 0.09f, FruitColor = "#B8983E", FruitTipColor = "#CDB05A",
            FruitCount = 9, FruitShape = FruitShape.Drop, FruitPlace = FruitPlace.Stem, FruitLength = 1.5f, FruitHang = -1,
        },
        new()
        {
            Name = "Bull Kelp", Species = "Bull Kelp", TriangleBudget = 900, StemCount = 4, Height = 6,
            HeightVariation = 0.35f, StemRadius = 0.022f, Taper = -0.6f, BaseSpread = 0.5f, Lean = 8, Gnarl = 0.1f,
            Current = 0.1f, Foliage = FoliageKind.Fronds, LeafCount = 12, LeafSize = 1.7f, FrondWidth = 0.09f,
            FrondDroop = 1.5f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Smooth, StemColor = "#7A6A2C",
            FoliageColor = "#5E5420", FoliageTopColor = "#A08A3A", FruitSize = 0.17f, FruitColor = "#8E7A34",
            FruitTipColor = "#A8924A", FruitPlace = FruitPlace.Tip, FruitLength = 1.15f, FruitHang = -1,
        },
        new()
        {
            Name = "Seagrass", Species = "Seagrass", TriangleBudget = 300, StemForm = StemForm.Ribbon, StemCount = 60,
            Height = 0.6f, HeightVariation = 0.35f, StemRadius = 0.007f, BaseSpread = 0.35f, Lean = 20, Gnarl = 0.08f,
            Droop = 0.2f, FoliageColor = "#2E5E38", FoliageTopColor = "#8DB860", Current = 0.35f,
        },
        new()
        {
            Name = "Eelgrass", Species = "Eelgrass", TriangleBudget = 320, StemForm = StemForm.Ribbon, StemCount = 40,
            Height = 1.2f, HeightVariation = 0.35f, StemRadius = 0.011f, BaseSpread = 0.3f, Lean = 12, Gnarl = 0.08f,
            Droop = 0.1f, FoliageColor = "#28513A", FoliageTopColor = "#6E9E5C", Current = 0.5f,
        },
        new()
        {
            Name = "Sea Lettuce", Species = "Sea Lettuce", TriangleBudget = 420, Height = 0.05f, StemRadius = 0.02f,
            Taper = 0.3f, Gnarl = 0.05f, Foliage = FoliageKind.Fronds, LeafCount = 16, LeafSize = 0.3f, FrondWidth = 0.6f,
            FrondDroop = 0.5f, StemColor = "#7FA640", FoliageColor = "#4C9A2C", FoliageTopColor = "#B4E05A",
        },
        new()
        {
            Name = "Bladderwrack", Species = "Bladderwrack", TriangleBudget = 800, Vine = VineForm.Water, StemCount = 11,
            Height = 0.6f, HeightVariation = 0.35f, StemRadius = 0.007f, Taper = 0.6f, BaseSpread = 0.12f, Lean = 40,
            Gnarl = 0.25f, Current = 0.2f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 12,
            LeafSize = 0.13f, FrondWidth = 0.26f, Bark = BarkKind.Smooth, StemColor = "#54481E", FoliageColor = "#4A4218",
            FoliageTopColor = "#9A8636", BranchLevels = 1, BranchCount = 3, BranchAngle = 30, BranchLength = 0.55f,
            FruitSize = 0.028f, FruitColor = "#A8913C", FruitTipColor = "#BBA650", FruitCount = 5,
            FruitPlace = FruitPlace.Stem, FruitLength = 1.2f,
        },
        new()
        {
            Name = "Sargassum", Species = "Sargassum", TriangleBudget = 1000, Vine = VineForm.Water, StemCount = 7,
            Height = 1.8f, HeightVariation = 0.35f, StemRadius = 0.006f, Taper = 0.6f, BaseSpread = 0.2f, Lean = 20,
            Gnarl = 0.25f, Current = 0.15f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 26,
            LeafSize = 0.16f, FrondWidth = 0.22f, Bark = BarkKind.Smooth, StemColor = "#7A5E24", FoliageColor = "#7E6424",
            FoliageTopColor = "#CBA544", BranchLevels = 1, BranchCount = 3, BranchAngle = 35, BranchLength = 0.4f,
            FruitSize = 0.03f, FruitColor = "#D9B95A", FruitTipColor = "#E5CB78", FruitCount = 10,
            FruitPlace = FruitPlace.Stem,
        },
        new()
        {
            Name = "Red Algae", Species = "Red Algae", TriangleBudget = 800, Vine = VineForm.Water, StemCount = 14,
            Height = 0.45f, HeightVariation = 0.35f, StemRadius = 0.005f, Taper = 0.6f, BaseSpread = 0.13f, Lean = 50,
            Gnarl = 0.25f, Current = 0.1f, BranchStart = 0.08f, Foliage = FoliageKind.Vine, LeafCount = 14,
            LeafSize = 0.11f, FrondWidth = 0.3f, Bark = BarkKind.Smooth, StemColor = "#6E1F34", FoliageColor = "#7A1E3C",
            FoliageTopColor = "#D8557A", BranchLevels = 1, BranchCount = 3, BranchAngle = 40, BranchLength = 0.6f,
        },
        new()
        {
            Name = "Sea Anemone", Species = "Sea Anemone", TriangleBudget = 600, Height = 0.07f, StemRadius = 0.045f,
            Taper = -0.1f, RootFlare = 0.4f, Gnarl = 0.02f, Foliage = FoliageKind.Fronds, LeafCount = 44, LeafSize = 0.2f,
            FrondWidth = 0.13f, FrondDroop = 0.45f, LeafShape = LeafShape.Pointed, Bark = BarkKind.Smooth,
            StemColor = "#C2705A", FoliageColor = "#C8708A", FoliageTopColor = "#EDBBAA",
        },
        new()
        {
            Name = "Staghorn Coral", Species = "Staghorn Coral", TriangleBudget = 900, Height = 0.55f, StemRadius = 0.042f,
            Taper = 0.25f, Gnarl = 0.12f, BranchLevels = 2, BranchCount = 5, BranchStart = 0.12f, BranchAngle = 55,
            BranchLength = 0.62f, Stiff = 1, Bark = BarkKind.Polyps, StemColor = "#C08A58", StemTopColor = "#F4DDB4",
            StemCount = 5, BaseSpread = 0.12f, Lean = 45, HeightVariation = 0.25f,
        },
        new()
        {
            Name = "Fire Coral", Species = "Fire Coral", TriangleBudget = 900, Height = 0.5f, StemRadius = 0.03f,
            Taper = 0.35f, Gnarl = 0.2f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.12f, BranchAngle = 38,
            BranchLength = 0.6f, Stiff = 1, Bark = BarkKind.Polyps, StemColor = "#C2702A", StemTopColor = "#F6E2A8",
            StemCount = 6, BaseSpread = 0.16f, Lean = 22, HeightVariation = 0.35f, Planar = 0.5f,
        },
        new()
        {
            Name = "Sea Fan", Species = "Sea Fan", TriangleBudget = 1000, Height = 0.85f, StemRadius = 0.026f, Taper = 0.6f,
            Gnarl = 0.16f, BranchLevels = 2, BranchCount = 14, BranchStart = 0.1f, BranchAngle = 50, BranchLength = 0.55f,
            Stiff = 1, Bark = BarkKind.Polyps, StemColor = "#7A2E72", StemTopColor = "#C45CB4", Planar = 0.96f,
        },
        new()
        {
            Name = "Pillar Coral", Species = "Pillar Coral", TriangleBudget = 600, StemCount = 9, Height = 0.95f,
            HeightVariation = 0.55f, StemRadius = 0.075f, Taper = 0.12f, RootFlare = 0.25f, BaseSpread = 0.3f, Lean = 9,
            Gnarl = 0.12f, Stiff = 1, Bark = BarkKind.Polyps, StemColor = "#8A7340", StemTopColor = "#C9B06A",
        },
        new()
        {
            Name = "Brain Coral", Species = "Brain Coral", TriangleBudget = 900, StemCount = 3, Height = 0.12f,
            HeightVariation = 0.4f, StemRadius = 0.05f, Taper = 0.2f, BaseSpread = 0.34f, Lean = 20, Gnarl = 0.1f,
            Foliage = FoliageKind.Bodies, ClumpSize = 0.3f, ClumpFlatten = 0.8f, Stiff = 1, StemColor = "#8A7A4A",
            FoliageColor = "#7D7A36", FoliageTopColor = "#C8BE6A", Bark = BarkKind.Maze,
        },
        new()
        {
            Name = "Table Coral", Species = "Table Coral", TriangleBudget = 900, StemCount = 3, Height = 0.42f,
            HeightVariation = 0.6f, StemRadius = 0.05f, Taper = 0.2f, BaseSpread = 0.3f, Lean = 20, Gnarl = 0.1f,
            Foliage = FoliageKind.Bodies, ClumpSize = 0.5f, ClumpFlatten = 0.11f, Stiff = 1, StemColor = "#8E6A4E",
            FoliageColor = "#7C5B62", FoliageTopColor = "#C69AA0", Bark = BarkKind.Polyps,
        },
        new()
        {
            Name = "Tube Sponge", Species = "Tube Sponge", TriangleBudget = 700, StemCount = 8, Height = 0.75f,
            HeightVariation = 0.5f, StemRadius = 0.055f, Taper = -0.25f, BaseSpread = 0.16f, Lean = 16, Gnarl = 0.1f,
            Snap = 0.02f, Stiff = 1, Bark = BarkKind.Polyps, StemColor = "#8A5FB0", StemTopColor = "#C79BE0",
        },
        new()
        {
            Name = "Barrel Sponge", Species = "Barrel Sponge", TriangleBudget = 400, StemCount = 1, Height = 0.9f,
            StemRadius = 0.24f, Taper = -0.2f, Bulge = 0.5f, Gnarl = 0.04f, Snap = 0.02f, Stiff = 1, Bark = BarkKind.Ridged,
            StemColor = "#8C4B3A", StemTopColor = "#B8705A",
        },
    ];
}
