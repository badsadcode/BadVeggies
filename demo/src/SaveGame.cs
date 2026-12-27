namespace BadVeggies.World;

/// <summary>
/// What a save holds: only what differs from the island as it was made, so everything can be missing. Each part is written and read
/// by the class it belongs to. <see cref="World"/> is what everybody on the island shares, <see cref="Player"/> belongs to one person.
/// Places are named by where they are, not by numbers in some list, so that a save survives a new version of the island.
/// Transforms are 12 floats: the columns of the basis, then the origin.
/// </summary>
public sealed class SaveGame
{
    public const string Kind = "badveggies-world";
    /// <summary>Goes up when older versions of the game would misread the file.</summary>
    public const int Newest = 2;

    public string Format { get; set; } = "";
    public int Version { get; set; }
    public uint Seed { get; set; }
    public DateTime Saved { get; set; }
    public WorldPart World { get; set; } = new();
    public PlayerPart Player { get; set; } = new();

    public sealed class WorldPart
    {
        public SkyPart Sky { get; set; } = new();
        public List<EarthTile> Earth { get; set; } = [];
        /// <summary>Spots of the planting grid where nothing grows any more, as pairs.</summary>
        public List<int> Felled { get; set; } = [];
        public WoodPart Wood { get; set; } = new();
        /// <summary>x, z and the share that is gone, for every plant somebody picked from.</summary>
        public List<float> Picked { get; set; } = [];
        public OrePart Ore { get; set; } = new();
        /// <summary>For each cave the bites taken out of it, four floats each: a place in the cave's own space, and a radius.</summary>
        public Dictionary<string, List<float>> Caves { get; set; } = [];
        /// <summary>x and z of the houses whose doors stand open.</summary>
        public List<float> Doors { get; set; } = [];
        public List<Boat> Boats { get; set; } = [];
        public List<Dropped> Dropped { get; set; } = [];
        /// <summary>What people built and put somewhere.</summary>
        public List<Built> Furniture { get; set; } = [];
        /// <summary>The log on the saw bench, if there is one.</summary>
        public Sawing? Saw { get; set; }
        public FactionPart? Factions { get; set; }
        public MarketPart? Market { get; set; }
        /// <summary>What somebody is making at the forge.</summary>
        public Forging? Forge { get; set; }
    }

    public sealed record SkyPart(float Hour = 0, float Speed = 0, float Clouds = 0);
    /// <param name="By">Metres higher, as floats.</param>
    public sealed record EarthTile(int X, int Z, byte[] By, byte[] Bare);

    public sealed class WoodPart
    {
        public List<Tree> Trees { get; set; } = [];
        public List<Stump> Stumps { get; set; } = [];
        public List<Log> Logs { get; set; } = [];
    }
    /// <summary>A tree that was hit. I and J are its spot in the planting grid.</summary>
    public sealed record Tree(int I, int J, string State, int Hits, float[] Falls, float Angle, float Speed, bool Landed);
    public sealed record Stump(int I, int J, float[] Fell, float Y);
    /// <param name="Piece">Which log of its tree.</param>
    public sealed record Log(int I, int J, int Piece, float[] At, bool Rolling);

    public sealed class OrePart
    {
        public List<Quarry> Quarries { get; set; } = [];
        /// <summary>Null: as they lay at the start.</summary>
        public List<Lump>? Lumps { get; set; }
    }
    /// <param name="Hits">For every chunk; -1 if it is gone.</param>
    public sealed record Quarry(float X, float Z, int[] Hits);
    public sealed record Lump(string Mineral, int Shape, float[] At);

    /// <summary>A log on the saw bench: I and J are where its tree stood, Piece is which of its logs.</summary>
    /// <param name="Cuts">How often the saw went all the way through, and Along how far it is now, 0 to 1.</param>
    public sealed record Sawing(int I, int J, int Piece, int Cuts, float Along);

    /// <summary>Something that somebody took out of their pack and put down.</summary>
    public sealed record Dropped(string What, int Count, float[] At, float Yaw);
    /// <summary>A piece of furniture: what, of which wood, what is in it, and how well it is made.</summary>
    public sealed record Built(string What, string Wood, float[] At, float Yaw, List<Amount> Holds, string Quality = "common");
    public sealed record Boat(string Kind, float X, float Z, float Yaw);
    /// <param name="Minutes">What has passed since the last step of the world.</param>
    public sealed record FactionPart(SaltAndTimber.SimState State, double Minutes);

    public sealed class PlayerPart
    {
        public float[] Feet { get; set; } = [];
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public bool Flying { get; set; }
        /// <summary>The boat they are on, if any.</summary>
        public Aboard? On { get; set; }
        /// <summary>What is in the pack. What was new last comes last.</summary>
        public List<Amount> Items { get; set; } = [];
        /// <summary>Only in version 1: ore by its mineral, and food by the name on the screen. <see cref="Pack.Restore"/> still reads them.</summary>
        public Dictionary<string, int> Ore { get; set; } = [];
        public List<Amount> Food { get; set; } = [];
        /// <summary>The metal of every tool that isn't worn any more.</summary>
        public Dictionary<string, string> Tools { get; set; } = [];
        public SkillPart? Skills { get; set; }
        public int Coins { get; set; }
        /// <summary>How well these are made, where that isn't common.</summary>
        public Dictionary<string, string> Finish { get; set; } = [];
        /// <summary>Tools they carry and don't use.</summary>
        public List<Tool> Spares { get; set; } = [];
        /// <summary>For every kind of fish how many they caught, and the centimetres of the longest.</summary>
        public Dictionary<string, int[]> Caught { get; set; } = [];
        /// <summary>The slot of what they hold, or -1.</summary>
        public int Hand { get; set; } = -1;
        /// <summary>What the smith is making for them.</summary>
        public Order? Smith { get; set; }
    }
    /// <param name="Learned">Experience in every skill.</param>
    /// <param name="Practice">For "oak chest" and so on: how many they built, and how many of these they took apart and haven't built again.</param>
    public sealed record SkillPart(Dictionary<string, float> Learned, Dictionary<string, int[]> Practice);
    /// <param name="Bought">How much of every kind the merchant has bought lately.</param>
    /// <param name="Change">Less than a coin that somebody still owes somebody.</param>
    public sealed record MarketPart(Dictionary<string, float> Bought, float Change);
    public sealed record Tool(string What, string Metal, string Quality);
    /// <param name="Place">Fire, Hand or Anvil.</param>
    public sealed record Forging(string Tool, string Metal, int Blows, float Heat, string Place);
    public sealed record Order(string Tool, string Metal, int Blows);
    public sealed record Amount(string What, int Count);
    /// <param name="Number">Which of the player's boats of this kind, or which ship of a group.</param>
    /// <param name="Group">Who sails her, if she belongs to the living world and is under way.</param>
    /// <param name="Port">Where she lies, if she belongs to the living world.</param>
    public sealed record Aboard(string Kind, int Number, string? Group, string? Port)
    {
        public bool Helm { get; set; }
        /// <summary>Where their feet are in her space, and which way they look from her bow.</summary>
        public float[] At { get; set; } = [];
        public float Yaw { get; set; }
    }
}
