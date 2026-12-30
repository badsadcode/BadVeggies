namespace BadVeggies.Core;

/// <summary>Species are presets for one shared growth system. No species has code of its own.</summary>
public static partial class Species
{
    /// <summary>Grouped the way the app shows them. To add a plant, add a preset to a region's file.</summary>
    public static IReadOnlyList<(string Region, IReadOnlyList<PlantRecipe> Plants)> Regions { get; } =
    [
        ("Classics", Classics()),
        ("Fields", Fields()),
        ("Vegetables", Vegetables()),
        ("Fruit", FruitPlants()),
        ("Berries", Berries()),
        ("Vines", Vines()),
        ("Ponds and lakes", Ponds()),
        ("Rivers", Rivers()),
        ("Ocean", Ocean()),
        ("Poland", Poland()),
        ("North America", NorthAmerica()),
        ("South America", SouthAmerica()),
        ("Africa", Africa()),
        ("Asia", Asia()),
        ("Australia", Australia()),
        ("Swamps and coasts", Wetlands()),
        ("Dead wood", DeadWood()),
        ("Alien trees", AlienTrees()),
        ("Alien plants", AlienPlants()),
        ("Alien vines and water", AlienVinesAndWater()),
    ];

    public static IReadOnlyList<PlantRecipe> All { get; } = Regions.SelectMany(r => r.Plants).ToList();

    private static PlantRecipe[] Classics() =>
    [
        new()
        {
            Name = "Oak", Species = "Oak", TriangleBudget = 2500, Height = 6.5f, StemRadius = 0.3f, Taper = 0.75f, RootFlare = 0.6f,
            Gnarl = 0.35f, BranchLevels = 2, BranchCount = 7, BranchStart = 0.35f, BranchAngle = 62, BranchLength = 0.52f,
            Foliage = FoliageKind.Clumps, ClumpCount = 16, ClumpSize = 1.45f, LeafSize = 0.85f, Density = 0.55f,
            LeafShape = LeafShape.Lobed,
        },
        new()
        {
            Name = "Pine", Species = "Pine", TriangleBudget = 1500, Height = 9, StemRadius = 0.2f, Taper = 0.85f, RootFlare = 0.4f,
            Gnarl = 0.06f, BranchStart = 0.18f, BranchLength = 0.27f, Foliage = FoliageKind.Tiers, ClumpCount = 7, ClumpFlatten = 0.85f,
            LeafSize = 1.0f, Density = 0.6f, LeafShape = LeafShape.Needle,
            StemColor = "#5B4031", FoliageColor = "#1F4A35", FoliageTopColor = "#5C9455",
            Bark = BarkKind.Plated,
        },
        new()
        {
            Name = "Birch", Species = "Birch", TriangleBudget = 1800, Height = 8, StemRadius = 0.13f, Taper = 0.8f, RootFlare = 0.25f,
            Gnarl = 0.18f, BranchLevels = 1, BranchCount = 11, BranchStart = 0.32f, BranchAngle = 48, BranchLength = 0.26f, Crown = CrownShape.Round,
            Foliage = FoliageKind.Clumps, ClumpCount = 12, ClumpSize = 0.95f, ClumpFlatten = 1.05f, LeafSize = 0.6f, Density = 0.5f,
            LeafShape = LeafShape.Pointed, StemColor = "#D9D5CA", FoliageColor = "#6E8F2E", FoliageTopColor = "#B4C24E",
            Bark = BarkKind.Birch,
        },
        new()
        {
            Name = "Bush", Species = "Bush", TriangleBudget = 700, StemCount = 5, Height = 0.9f, HeightVariation = 0.3f, StemRadius = 0.03f,
            BaseSpread = 0.12f, Lean = 38, Gnarl = 0.3f, BranchLevels = 1, BranchCount = 3, BranchLength = 0.45f, BranchStart = 0.4f,
            Foliage = FoliageKind.Clumps, ClumpCount = 9, ClumpSize = 0.42f, ClumpFlatten = 0.85f, LeafSize = 0.3f, Density = 0.5f,
            FoliageColor = "#2F6234", FoliageTopColor = "#7DB351",
        },
        new()
        {
            Name = "Grass", Species = "Grass", TriangleBudget = 120, StemForm = StemForm.Ribbon, StemCount = 36, Height = 0.5f,
            HeightVariation = 0.45f, StemRadius = 0.012f, BaseSpread = 0.16f, Lean = 32, Gnarl = 0.08f, Droop = 0.7f,
            FoliageColor = "#35622A", FoliageTopColor = "#A3C850",
        },
        new()
        {
            Name = "Fern", Species = "Fern", TriangleBudget = 360, StemForm = StemForm.Ribbon, StemCount = 9, Height = 0.8f,
            HeightVariation = 0.25f, StemRadius = 0.014f, BaseSpread = 0.05f, Lean = 30, Gnarl = 0.05f, Droop = 0.8f, BranchStart = 0.15f,
            Foliage = FoliageKind.Leaves, LeafCount = 18, LeafSize = 0.24f, LeafArrangement = LeafArrangement.Paired,
            FoliageColor = "#2C6636", FoliageTopColor = "#79B34B",
        },
        new()
        {
            Name = "Daisy", Species = "Daisy", TriangleBudget = 260, StemCount = 5, Height = 0.45f, HeightVariation = 0.35f, StemRadius = 0.007f,
            Taper = 0.3f, BaseSpread = 0.09f, Lean = 16, Gnarl = 0.12f, BranchStart = 0.05f, Foliage = FoliageKind.Leaves, LeafCount = 5,
            LeafSize = 0.13f, LeafArrangement = LeafArrangement.Spiral, FlowerSize = 0.09f, PetalCount = 9,
            StemColor = "#5A8A3A", FoliageColor = "#3B7434", FoliageTopColor = "#77AC4A", FlowerColor = "#F4F0E4",
        },
    ];

    /// <summary>Ignores case and spaces: "scotspine" finds "Scots Pine".</summary>
    public static PlantRecipe Get(string name) =>
        All.FirstOrDefault(s => s.Species.Replace(" ", "").Equals(name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))?.Clone()
        ?? throw new ArgumentException($"Unknown species '{name}'. Known: {string.Join(", ", All.Select(s => s.Species))}");
}
