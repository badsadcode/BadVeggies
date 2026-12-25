namespace BadVeggies.World;

public enum Nature { Grazer, Hunter, Bird, Crawler }

/// <summary>How a kind of animal behaves.</summary>
/// <param name="Shy">Metres at which it runs from somebody walking. Whoever stands still gets much closer, whoever runs doesn't.</param>
public sealed record Manner(float Shy, Nature Nature = Nature.Grazer)
{
    /// <summary>Takes to the air when it is scared, and now and then for fun.</summary>
    public bool Flies { get; init; }
    /// <summary>Paddles on the water, like a duck.</summary>
    public bool Floats { get; init; }
    /// <summary>Swims with its body, like a crocodile.</summary>
    public bool Swims { get; init; }
    /// <summary>Hangs from a branch or a rafter by day and is out all night.</summary>
    public bool Nocturnal { get; init; }
    /// <summary>Metres above the ground at which it flies.</summary>
    public float Height { get; init; } = 24;
    /// <summary>How sharply it turns in the air, radians a second.</summary>
    public float Agility { get; init; } = 1.3f;
    /// <summary>Lives in the water, and where.</summary>
    public Waters? Sea { get; init; }
    /// <summary>Hangs on a thread from a branch or a ceiling.</summary>
    public bool Dangles { get; init; }
    /// <summary>Lives in the village and stays there.</summary>
    public bool Tame { get; init; }
    /// <summary>Comes to say hello.</summary>
    public bool Friendly { get; init; }
    /// <summary>The steepest ground it walks on.</summary>
    public float Climbs { get; init; } = 0.6f;
}

/// <param name="Mix">Who is in it: "hind:3-6 deer fawn:0-2".</param>
/// <param name="Share">How common it is compared to the others in the list.</param>
public sealed record Troop(string Mix, float Share = 1)
{
    public IEnumerable<(string Name, int Least, int Most)> Members => Mix.Split(' ').Select(m =>
    {
        string[] part = m.Split(':', '-');
        int least = part.Length > 1 ? int.Parse(part[1]) : 1;
        return (part[0], least, part.Length > 2 ? int.Parse(part[2]) : least);
    });
}

/// <summary>Who lives where. No Godot types.</summary>
public static class Habitats
{
    /// <summary>On dry land, by region.</summary>
    public static readonly Dictionary<Biome, Troop[]> Land = new()
    {
        [Biome.Poland] = [new("roe_deer:2-4", 3), new("deer hind:3-6 fawn:1-2", 2), new("boar:2-3 piglet:0-4", 2), new("bison:3-6"), new("fox"), new("rabbit:2-4", 2), new("wolf:2-4", 0.7f), new("moose", 0.7f), new("crow:4-8", 1.5f), new("grass_snake", 0.4f), new("toad:1-3", 0.8f), new("pipistrelle:3-6", 0.9f), new("garden_spider:3-6", 1.3f), new("wolf_spider:2-4", 0.7f), new("jumping_spider:2-3", 0.5f)],
        [Biome.Redwoods] = [new("elk elk_cow:3-5", 2), new("white_tailed_deer doe:2-4 fawn:0-2", 3), new("bear", 1.2f), new("lynx", 0.8f), new("eagle:1-2"), new("turkey:3-6", 1.5f), new("rabbit:1-3"), new("wolf:2-4", 0.6f), new("toad:1-3", 0.6f), new("long_eared_bat:3-6", 0.9f), new("garden_spider:3-5", 0.9f), new("wolf_spider:2-4", 0.5f)],
        [Biome.Orient] = [new("sika_deer sika_hind:3-6", 3), new("muntjac:1-2", 2), new("tiger", 0.7f), new("pigeon:4-7"), new("crow:3-5"), new("tree_frog:2-4", 0.8f), new("horseshoe_bat:3-7"), new("garden_spider:3-6"), new("jumping_spider:2-4", 0.7f)],
        [Biome.Rainforest] = [new("asian_elephant:2-4", 1.2f), new("axis_deer:4-7", 2), new("tiger", 0.8f), new("iguana:1-3"), new("boa", 0.8f), new("python", 0.6f), new("poison_dart_frog:2-5"), new("tree_frog:2-4", 0.7f), new("horned_frog:1-2", 0.7f), new("fruit_bat:6-12", 1.8f), new("vampire_bat:3-6", 0.8f), new("white_bat:3-6", 0.8f), new("tarantula:1-3", 1.2f), new("jumping_spider:2-4", 0.6f)],
        [Biome.Savanna] = [new("zebra:4-8 foal:0-2", 3), new("giraffe:2-4", 2), new("elephant:2-4 elephant_calf:0-2", 1.5f), new("lion lioness:2-4", 1.2f), new("buffalo:4-7", 1.5f), new("rhino:1-2"), new("wolf_spider:2-4", 0.8f), new("tarantula:1-2", 0.6f)],
        [Biome.Desert] = [new("camel:2-5", 2), new("rattlesnake"), new("horned_viper"), new("iguana:1-2"), new("bearded_dragon:1-2"), new("donkey:2-4"), new("tarantula:1-3", 1.2f)],
        [Biome.Outback] = [new("frilled_lizard:1-2", 1.5f), new("bearded_dragon:1-3", 1.5f), new("thorny_devil:1-2", 1.5f), new("camel:2-5", 1.5f), new("horse:3-6", 1.5f), new("python"), new("fruit_bat:6-12", 1.5f), new("black_widow:2-4", 1.3f), new("wolf_spider:2-4", 0.5f)],
        [Biome.Wetlands] = [new("white_tailed_deer doe:1-3"), new("grass_snake"), new("goose:3-6"), new("crow:2-4"), new("frog:3-6", 1.5f), new("bullfrog:1-3"), new("garden_spider:3-5", 0.8f)],
    };

    /// <summary>High up it matters less which part of the world it is.</summary>
    public static readonly Troop[] Mountain = [new("ibex:3-7", 3), new("reindeer:3-6"), new("eagle", 1.2f)];
    public const float MountainsFrom = 230;

    /// <summary>At the water and on it.</summary>
    public static readonly Dictionary<Biome, Troop[]> Shore = new()
    {
        [Biome.Poland] = [new("duck:2-5 duckling:0-5", 3), new("seagull:3-7", 2), new("goose:2-5"), new("frog:3-7", 2.5f)],
        [Biome.Redwoods] = [new("duck:2-5"), new("goose:3-6"), new("seagull:3-7", 2), new("bullfrog:2-4", 1.5f)],
        [Biome.Orient] = [new("duck:2-5 duckling:0-4", 2), new("seagull:3-6")],
        [Biome.Rainforest] = [new("caiman:1-3", 2), new("seagull:3-6")],
        [Biome.Savanna] = [new("crocodile:1-3", 2), new("seagull:3-6")],
        [Biome.Desert] = [new("seagull:3-6")],
        [Biome.Outback] = [new("crocodile:1-2"), new("seagull:3-6")],
        [Biome.Wetlands] = [new("alligator:1-3", 3), new("duck:3-6 duckling:0-5", 2), new("goose:2-5"), new("bullfrog:2-5", 1.5f), new("frog:3-7", 1.5f)],
    };

    /// <summary>Colonies on the beaches of the open sea.</summary>
    public static readonly Dictionary<Biome, Troop[]> Beach = new()
    {
        [Biome.Poland] = [new("seal:5-10", 4)],
        [Biome.Redwoods] = [new("sea_lion:5-9", 3), new("elephant_seal:3-6", 2), new("seal:4-8")],
        [Biome.Orient] = [new("walrus:4-8", 3), new("sea_lion:4-8", 1.5f), new("seal:4-8")],
        [Biome.Desert] = [new("sea_lion:5-9", 2.5f), new("elephant_seal:3-5")],
    };

    /// <summary>In the water. Least and Most are how deep it is there, Often the chance that a spot has anybody.</summary>
    public static readonly (float Least, float Most, float Often, Troop[] Troops)[] Fresh =
    [
        (0.7f, 3.5f, 0.8f, [new("goldfish:5-10"), new("koi:3-7", 1.3f), new("pike", 0.7f), new("salmon:3-6", 0.6f)]),
        (3.5f, 60, 0.5f, [new("salmon:5-10", 2), new("pike:1-2"), new("catfish:1-2")]),
    ];

    /// <summary>In the swamp, which has one pond of half a metre.</summary>
    public static readonly Troop[] Swamp = [new("piranha:8-14")];

    /// <summary>Along the coasts with coral.</summary>
    public static readonly (float Least, float Most, float Often, Troop[] Troops)[] Warm =
    [
        (1.2f, 4, 0.8f, [new("clownfish:5-10", 3), new("angelfish:3-7", 2.5f), new("pufferfish:1-3"), new("stingray:1-2")]),
        (4, 14, 0.75f, [new("clownfish:5-10", 1.5f), new("angelfish:4-8", 2.5f), new("pufferfish:1-3"), new("stingray:1-3"), new("moray_eel:1-2", 1.2f), new("manta_ray:1-3", 0.7f), new("tiger_shark", 0.4f), new("hammerhead:1-3", 0.4f), new("dolphin:4-7", 0.6f)]),
        (14, 32, 0.36f, [new("dolphin:4-8", 2), new("manta_ray:2-4", 1.5f), new("hammerhead:3-6"), new("tiger_shark"), new("tuna:8-14"), new("whale_shark", 1.2f), new("sailfish:2-4")]),
        (32, 99, 0.2f, [new("dolphin:4-8"), new("tuna:8-14"), new("sailfish:2-4"), new("swordfish:1-2"), new("great_white_shark"), new("whale_shark"), new("humpback_whale:1-2"), new("sperm_whale:1-3"), new("blue_whale", 0.8f), new("anglerfish:1-3")]),
    ];

    /// <summary>Along the coasts with kelp.</summary>
    public static readonly (float Least, float Most, float Often, Troop[] Troops)[] Cold =
    [
        (1.5f, 5, 0.5f, [new("salmon:5-9", 2), new("stingray:1-2")]),
        (5, 14, 0.5f, [new("salmon:6-12", 2), new("tuna:6-10", 0.7f), new("stingray:1-2", 0.6f), new("dolphin:3-6", 0.8f), new("beluga:2-5", 0.8f), new("great_white_shark", 0.4f)]),
        (14, 32, 0.36f, [new("orca:3-6", 1.5f), new("beluga:3-6", 1.2f), new("narwhal:3-6", 1.2f), new("dolphin:4-8"), new("tuna:8-14"), new("great_white_shark")]),
        (32, 99, 0.2f, [new("humpback_whale:1-3", 2), new("blue_whale"), new("sperm_whale:1-3"), new("orca:3-6"), new("narwhal:3-6", 0.8f), new("swordfish:1-2", 0.7f), new("anglerfish:1-3")]),
    ];

    public static (float Least, float Most, float Often, Troop[] Troops)[] Waters(Biome biome, bool fresh) =>
        fresh ? Fresh : biome is Biome.Rainforest or Biome.Outback or Biome.Savanna or Biome.Wetlands ? Warm : Cold;

    /// <summary>The villagers' animals. X and Z are metres on the island, Radius how far they stray.</summary>
    public static readonly (string Mix, float X, float Z, float Radius)[] Village =
    [
        ("sheep:7 ram lamb:3", 718, 629, 15), ("cow:4 calf:2", 664, 727, 13), ("horse:3", 681, 705, 10), ("goat:4", 700, 644, 8),
        ("pig:4", 578, 767, 7), ("donkey:2", 622, 786, 8), ("chicken:6 rooster chick:5", 629, 691, 7), ("chicken:5 rooster", 562, 808, 7),
        ("chicken:4 rooster chick:4", 650, 660, 6), ("goose:5", 606, 779, 7), ("dog", 652, 712, 14), ("dog", 604, 752, 12), ("cat", 641, 677, 10), ("cat", 645, 744, 8), ("cat", 690, 660, 10), ("pigeon:6", 606, 716, 5),
    ];

    /// <summary>Who sleeps under the roofs of barns and the chapel, one colony after the other.</summary>
    public static readonly string[] Lofts = ["pipistrelle:5", "long_eared_bat:4", "pipistrelle:7"];

    /// <summary>In the corners of the houses.</summary>
    public const string Corners = "house_spider:1-2";

    public static Manner Of(string name, bool village) => (name switch
    {
        "bison" or "buffalo" => new Manner(7),
        "moose" or "elk" => new(14),
        "asian_elephant" or "elephant" or "elephant_calf" or "rhino" => new(4) { Climbs = 0.45f },
        "giraffe" => new(11) { Climbs = 0.4f },
        "zebra" or "foal" or "camel" => new(16),
        "boar" or "piglet" => new(13),
        "ibex" => new(20) { Climbs = 1.5f },
        "rabbit" => new(9),
        "bear" or "lion" or "lioness" or "tiger" => new(3, Nature.Hunter),
        "wolf" or "lynx" => new(18, Nature.Hunter),
        "fox" => new(16, Nature.Hunter),
        "crow" or "pigeon" => new(9, Nature.Bird) { Flies = true },
        "eagle" => new(24, Nature.Bird) { Flies = true, Climbs = 1.5f, Height = 42 },
        "seagull" => new(9, Nature.Bird) { Flies = true, Floats = true },
        "duck" or "goose" => new(9, Nature.Bird) { Flies = true, Floats = true },
        "duckling" => new(6, Nature.Bird) { Floats = true },
        "turkey" => new(13, Nature.Bird),
        "chicken" or "rooster" or "chick" => new(2, Nature.Bird),
        "alligator" or "caiman" or "crocodile" => new(4, Nature.Crawler) { Swims = true },
        "grass_snake" => new(4, Nature.Crawler) { Swims = true },
        "boa" or "python" or "rattlesnake" or "horned_viper" => new(2.5f, Nature.Crawler),
        "frog" or "bullfrog" or "tree_frog" => new(1.3f, Nature.Crawler) { Swims = true },
        "toad" or "poison_dart_frog" or "horned_frog" => new(1, Nature.Crawler),
        "fruit_bat" => new(4, Nature.Hunter) { Flies = true, Nocturnal = true, Height = 20, Agility = 1.6f },
        "vampire_bat" or "pipistrelle" or "long_eared_bat" or "horseshoe_bat" or "white_bat" => new(2, Nature.Hunter) { Flies = true, Nocturnal = true, Height = 9, Agility = 4 },
        "iguana" or "bearded_dragon" or "frilled_lizard" or "thorny_devil" => new(3.5f, Nature.Crawler),
        "garden_spider" or "black_widow" or "house_spider" => new(0.7f, Nature.Crawler) { Dangles = true, Climbs = 1.5f },
        "tarantula" or "wolf_spider" or "jumping_spider" => new(0.7f, Nature.Crawler) { Climbs = 1.5f },
        "seal" or "sea_lion" => new(7, Nature.Crawler) { Swims = true, Climbs = 0.35f },
        "walrus" or "elephant_seal" => new(3, Nature.Crawler) { Swims = true, Climbs = 0.3f },
        "clownfish" => new(0.7f) { Sea = new Waters(0.8f, 12) { Dawdles = true, Loose = 1.2f, Roams = 6 } },
        "angelfish" => new(1) { Sea = new Waters(0.9f, 14) { Dawdles = true, Loose = 1.6f, Roams = 10 } },
        "pufferfish" => new(0.6f) { Sea = new Waters(0.9f, 14) { Dawdles = true, Roams = 12 } },
        "goldfish" => new(1) { Sea = new Waters(0.5f, 3) { Dawdles = true, Loose = 1.5f, Roams = 8, Top = 0.15f } },
        "koi" => new(1) { Sea = new Waters(0.6f, 3) { Loose = 0.7f, Roams = 10, Top = 0.2f } },
        "piranha" => new(0.8f) { Sea = new Waters(0.35f, 5) { Loose = 1, Roams = 8, Top = 0.15f } },
        "salmon" => new(2) { Sea = new Waters(0.9f, 6) { Loose = 0.7f } },
        "pike" => new(1.5f) { Sea = new Waters(0.7f, 5) { Dawdles = true, Loose = 2, Roams = 14 } },
        "catfish" => new(1.2f) { Sea = new Waters(0.7f) { Floor = true, Loose = 1.5f, Roams = 20 } },
        "tuna" => new(4) { Sea = new Waters(5, 14) { Roams = 90 } },
        "sailfish" or "swordfish" => new(4) { Sea = new Waters(10, 14) { Roams = 90 } },
        "moray_eel" => new(0.8f) { Sea = new Waters(1.5f) { Floor = true, Dawdles = true, Loose = 1.5f, Roams = 6 } },
        "anglerfish" => new(0.8f) { Sea = new Waters(20) { Floor = true, Dawdles = true, Loose = 4, Roams = 8 } },
        "stingray" => new(1.8f) { Sea = new Waters(1) { Floor = true, Loose = 1.8f, Roams = 30 } },
        "manta_ray" => new(1.5f) { Sea = new Waters(4, 12) { Loose = 1.3f, Top = 1 } },
        "great_white_shark" or "tiger_shark" or "hammerhead" => new(0) { Sea = new Waters(4, 12) { Loose = 1.1f, Roams = 70, Surfaces = name == "great_white_shark" } },
        "whale_shark" => new(0) { Sea = new Waters(9, 12) { Roams = 80, Top = 1.5f } },
        "dolphin" => new(1) { Sea = new Waters(4, 6) { Surfaces = true, Roams = 90 } },
        "beluga" or "narwhal" => new(2) { Sea = new Waters(5, 8) { Surfaces = true, Blows = true, Roams = 80 } },
        "orca" => new(0) { Sea = new Waters(9, 8) { Surfaces = true, Blows = true, Roams = 100 } },
        "humpback_whale" or "sperm_whale" => new(0) { Sea = new Waters(22, 16) { Surfaces = true, Blows = true, Roams = 110, Top = 3 } },
        "blue_whale" => new(0) { Sea = new Waters(24, 16) { Surfaces = true, Blows = true, Roams = 110, Top = 3 } },
        "dog" => new(0, Nature.Hunter) { Friendly = true },
        "cat" => new(1.5f, Nature.Hunter),
        "cow" or "calf" or "horse" or "pig" => new(1.2f),
        "sheep" or "ram" or "lamb" or "goat" or "donkey" => new(2.2f),
        _ => new(22),
    }) is var manner && village ? manner with { Tame = true, Shy = Math.Min(manner.Shy, 3), Flies = name == "pigeon", Floats = false }
        : name is "horse" or "donkey" ? manner with { Shy = 18 } : manner;

    public static IEnumerable<string> Everyone => Land.Values.Concat(Shore.Values).Concat(Beach.Values).Append(Mountain).Concat(((IEnumerable<(float, float, float, Troop[] Troops)>)[.. Fresh, .. Warm, .. Cold]).Select(w => w.Troops)).Append(Swamp).SelectMany(t => t).Select(t => t.Mix)
        .Concat(Village.Select(v => v.Mix)).Concat(Lofts).Append(Corners).SelectMany(m => new Troop(m).Members).Select(m => m.Name).Distinct();
}
