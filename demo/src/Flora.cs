namespace BadVeggies.World;

/// <summary>
/// What grows in one biome. A list may name a plant more than once to make it more common; neighbours in a list also
/// end up next to each other in the forest. Trees that like light come first.
/// </summary>
public sealed record Flora
{
    public required IReadOnlyList<Species> Low { get; init; }
    public required IReadOnlyList<Species> High { get; init; }
    public required IReadOnlyList<Species> Lone { get; init; }
    public required IReadOnlyList<Species> Bushes { get; init; }
    public required IReadOnlyList<Species> Dead { get; init; }
    public required IReadOnlyList<Species> Fallen { get; init; }
    public required Species Grass { get; init; }
    public required Species Fern { get; init; }
    public IReadOnlyList<Species> Flowers { get; init; } = [];
    /// <summary>Small plants that cover patches of ground.</summary>
    public IReadOnlyList<Species> Special { get; init; } = [];
    public float SpecialShare { get; init; }
    /// <summary>Spreads over the floor of a closed forest.</summary>
    public Species? Creeper { get; init; }
    /// <summary>Climbs trunks.</summary>
    public Species? Climber { get; init; }
    /// <summary>Hangs from branches, and how many of them on a tree at most.</summary>
    public Species? Hanging { get; init; }
    public int Hangings { get; init; }
    /// <summary>Grows along the beach.</summary>
    public Species? Shore { get; init; }

    /// <summary>Metres by which mountain trees start higher up.</summary>
    public float Warmth { get; init; }
    public float Bushiness { get; init; } = 1;
    /// <summary>How much a closed forest keeps bushes away.</summary>
    public float Shade { get; init; } = 1;
    public float Ferns { get; init; } = 1;
    public float Lushness { get; init; } = 1;

    /// <param name="at">0 to 1.</param>
    public static Species Choose(IReadOnlyList<Species> list, float at) => list[Math.Clamp((int)(at * list.Count), 0, list.Count - 1)];

    public static Dictionary<Biome, Flora> Load(float quality)
    {
        const float ground = Planting.GroundRange;
        var known = new Dictionary<string, Species>();
        Species Once(string name, Func<Species> load) => known.TryGetValue(name, out var species) ? species : known[name] = load();
        Species[] Trees(string names) => [.. names.Split(' ').Select(n => Once(n, () => PlantLibrary.Tree(n, quality)))];
        // Undergrowth is drawn up to a limit, so it never burdens the far forest.
        Species[] Under(string names) => [.. names.Split(' ').Select(n => Once(n + " under", () => PlantLibrary.Tree(n, quality * 1.5f, n is "bush_a" or "log" or "stump" ? 320 : 240)))];
        Species Vine(string name, float wind) => Once(name, () => PlantLibrary.Tree(name, quality * 2, 170, wind));
        Species Small(string name, float tint, float range = 0.75f, float stretch = 3) => Once(name, () => PlantLibrary.GroundCover(name, quality * stretch, ground * range, tint));

        var grass = Small("grass", 0.9f, 1, 3.2f);
        var dryGrass = Small("savanna_grass", 0.25f, 1, 3.2f);
        var fern = Small("fern", 0.35f, 0.8f);
        var woodland = Under("log fallen_trunk stump log stump");

        return new Dictionary<Biome, Flora>
        {
            [Biome.Poland] = new()
            {
                Low = Trees("rowan birch_a birch_gold birch_a oak_a oak_b linden oak_a beech beech scots_pine scots_pine"),
                High = Trees("pine_a pine_b spruce pine_c spruce"),
                Lone = Trees("oak_a linden pollard oak_b willow"), Bushes = Under("raspberry bush_a hawthorn bush_a elderberry blackberry bush_a dog_rose"),
                Creeper = Small("ground_ivy", 0, 0.6f), Climber = Vine("ivy_trunk", 0.2f),
                Dead = Trees("dead_oak snag dead_pine snag"), Fallen = woodland, Shore = null,
                Grass = grass, Fern = fern, Flowers = [Small("cornflower", 0), Small("daisy", 0), Small("daisy", 0), Small("poppy", 0)],
                Special = [Small("heather", 0)], SpecialShare = 0.3f,
            },
            [Biome.Redwoods] = new()
            {
                Low = Trees("aspen maple aspen douglas_fir redwood_a sequoia redwood_b redwood_a"),
                High = Trees("aspen douglas_fir spruce douglas_fir pine_c"),
                Lone = Trees("maple douglas_fir"), Bushes = Under("blueberry bush_a blackberry bush_a holly"),
                Climber = Vine("ivy_trunk", 0.2f), Creeper = Small("ground_ivy", 0, 0.6f),
                Dead = Trees("snag dead_pine"), Fallen = Under("fallen_trunk log fallen_trunk stump"),
                Grass = grass, Fern = fern, Ferns = 2.2f, Warmth = 90, Flowers = [Small("daisy", 0)],
            },
            [Biome.Orient] = new()
            {
                Low = Trees("cherry_a cherry_b japanese_maple bamboo bamboo ginkgo japanese_cedar japanese_cedar"),
                High = Trees("japanese_cedar pine_b japanese_cedar pine_a"),
                Lone = Trees("cherry_a japanese_maple cherry_b"), Bushes = Under("bush_a"),
                Dead = Trees("snag dead_pine"), Fallen = woodland,
                Grass = grass, Fern = fern, Flowers = [Small("daisy", 0), Small("cornflower", 0)],
            },
            [Biome.Rainforest] = new()
            {
                Low = Trees("jacaranda queen_palm queen_palm kapok banyan kapok queen_palm kapok"),
                High = Trees("monkey_puzzle tree_fern monkey_puzzle"),
                Lone = Trees("jacaranda kapok"), Bushes = Under("banana tree_fern banana pandanus tree_fern"), Bushiness = 1.5f, Shade = 0.3f,
                Dead = Trees("snag"), Fallen = Under("fallen_trunk log"), Shore = Trees("coconut")[0],
                Hanging = Vine("liana", 0.5f), Hangings = 7,
                Grass = grass, Fern = fern, Ferns = 3, Warmth = 150,
            },
            [Biome.Savanna] = new()
            {
                Low = Trees("acacia_a acacia_b dried_tree baobab acacia_a dragon_tree acacia_b"),
                High = Trees("dragon_tree acacia_a dead_oak"),
                Lone = Trees("acacia_a baobab acacia_b"), Bushes = Under("dry_bush"), Bushiness = 0.5f,
                Dead = Trees("dried_tree"), Fallen = Under("fallen_trunk log"), Shore = Trees("date_palm")[0],
                Grass = dryGrass, Fern = dryGrass, Special = [Small("aloe", 0)], SpecialShare = 0.05f, Warmth = 200,
            },
            [Biome.Desert] = new()
            {
                Low = Trees("saguaro_a joshua saguaro_b joshua saguaro_a"),
                High = Trees("joshua dead_pine"),
                Lone = Trees("saguaro_a joshua saguaro_b"), Bushes = Under("dry_bush"), Bushiness = 0.7f,
                Dead = Trees("dried_tree"), Fallen = Under("log"),
                Grass = dryGrass, Fern = dryGrass, Special = [Small("aloe", 0)], SpecialShare = 0.12f, Lushness = 0.25f, Warmth = 200,
            },
            [Biome.Outback] = new()
            {
                Low = Trees("wattle wattle red_gum bottle_tree red_gum red_gum"),
                High = Trees("snow_gum"),
                Lone = Trees("red_gum bottle_tree"), Bushes = Under("grass_tree dry_bush grass_tree"), Bushiness = 0.7f,
                Dead = Trees("dead_oak dried_tree"), Fallen = Under("fallen_trunk log"), Shore = Trees("pandanus")[0],
                Grass = dryGrass, Fern = dryGrass, Lushness = 0.7f, Warmth = 60,
            },
            [Biome.Wetlands] = new()
            {
                Low = Trees("mangrove_a mangrove_b mangrove_a cypress_a cypress_b cypress_a"),
                High = Trees("cypress_a cypress_b"),
                Lone = Trees("cypress_a"), Hanging = Vine("spanish_moss", 0.8f), Hangings = 5, Bushes = Under("pandanus"), Bushiness = 0.3f,
                Dead = Trees("snag dead_oak"), Fallen = Under("fallen_trunk log"),
                Grass = grass, Fern = fern, Special = [Small("reeds", 0.3f, 1, 2.2f), Small("papyrus", 0, 1, 2.2f), Small("reeds", 0.3f, 1, 2.2f)], Warmth = 300,
            },
        };
    }
}
