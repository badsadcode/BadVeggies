namespace BadVeggies.World;

public enum Craft { Pickaxe, Axe, Spade }

/// <summary>What the business end of a tool is made of. Worn is what everybody starts with; later ones are better.</summary>
public enum Metal { Worn, Bronze, Iron, Steel }

/// <summary>
/// The tools one player owns, what each metal is worth, and what the smith takes for it. No Godot types: with more
/// players, a server would keep one of these for each.
/// </summary>
public sealed class Gear
{
    /// <summary>What the smith is making.</summary>
    /// <param name="Blows">How often the hammer has come down on it.</param>
    public sealed record Order(Craft Craft, Metal Metal, int Blows)
    {
        public int Needed => 8 + 4 * (int)Metal;
        public bool Ready => Blows >= Needed;
        public string Name => Gear.Name(Craft, Metal);
    }

    public static readonly Metal Best = Enum.GetValues<Metal>().Max();
    private readonly Metal[] _metals = new Metal[3];

    public Metal this[Craft craft] => _metals[(int)craft];
    public Order? Work { get; private set; }
    /// <summary>Somebody holds another tool than before.</summary>
    public event Action<Craft>? Changed;

    // ---------------------------------------------------------------- what they are worth

    /// <summary>How long a swing takes, compared to a worn tool.</summary>
    public float Pace(Craft craft) => this[craft] switch { Metal.Worn => 1, Metal.Bronze => 0.9f, Metal.Iron => 0.8f, _ => 0.7f };
    /// <summary>Blows that break a chunk of ore.</summary>
    public int ToBreak => Split(this[Craft.Pickaxe]);
    /// <summary>Blows that turn a trunk on the ground into logs.</summary>
    public int ToSplit => Split(this[Craft.Axe]);
    /// <summary>Blows that fell a tree which takes a worn axe so many.</summary>
    public int ToFell(int worn) => Math.Max((int)MathF.Round(worn * (this[Craft.Axe] switch { Metal.Worn => 1, Metal.Bronze => 0.75f, Metal.Iron => 0.55f, _ => 0.4f })), 1);
    /// <summary>How much earth one stroke moves, compared to a worn spade.</summary>
    public float Scoop => this[Craft.Spade] switch { Metal.Worn => 1, Metal.Bronze => 1.2f, Metal.Iron => 1.35f, _ => 1.5f };

    private static int Split(Metal metal) => metal switch { Metal.Worn => 3, Metal.Bronze or Metal.Iron => 2, _ => 1 };

    // ---------------------------------------------------------------- what they cost

    /// <summary>The same for every tool: bronze is copper with a little tin, steel is iron with coal.</summary>
    public static IReadOnlyList<(string Mineral, int Count)> Price(Metal metal) => metal switch
    {
        Metal.Bronze => [("copper", 12), ("tin", 3)],
        Metal.Iron => [("iron", 16)],
        Metal.Steel => [("iron", 20), ("coal", 12)],
        _ => [],
    };

    public static bool Enough(Metal metal, IReadOnlyDictionary<string, int> ore) => Price(metal).All(p => ore.GetValueOrDefault(p.Mineral) >= p.Count);

    /// <summary>The best there is ore for, otherwise the next step up. Null if there is nothing better than what they have.</summary>
    public Metal? Offer(Craft craft, IReadOnlyDictionary<string, int> ore)
    {
        if (this[craft] == Best) return null;
        for (var metal = Best; metal > this[craft]; metal--) if (Enough(metal, ore)) return metal;
        return this[craft] + 1;
    }

    public static string Name(Craft craft, Metal metal) => $"{metal.ToString().ToLowerInvariant()} {craft.ToString().ToLowerInvariant()}";

    public static string A(string name) => ("aeiou".Contains(name[0]) ? "an " : "a ") + name;

    // ---------------------------------------------------------------- changes

    /// <summary>Gives the smith something to do. Whoever calls this takes the ore.</summary>
    public void Begin(Craft craft, Metal metal) => Work = new Order(craft, metal, 0);

    /// <summary>The hammer came down.</summary>
    /// <returns>Whether that was the last blow it needed.</returns>
    public bool Hammer()
    {
        if (Work is not { Ready: false } order) return false;
        Work = order with { Blows = order.Blows + 1 };
        return Work.Ready;
    }

    /// <summary>Takes what is ready, and leaves the old one with the smith.</summary>
    public Order? Collect()
    {
        if (Work is not { Ready: true } done) return null;
        Work = null;
        Set(done.Craft, done.Metal);
        return done;
    }

    public void Set(Craft craft, Metal metal)
    {
        _metals[(int)craft] = metal;
        Changed?.Invoke(craft);
    }

    // ---------------------------------------------------------------- saving

    public Dictionary<string, string> Store() => Enum.GetValues<Craft>().Where(c => this[c] != Metal.Worn).ToDictionary(c => c.ToString(), c => this[c].ToString());
    public SaveGame.Order? StoreWork() => Work is { } w ? new(w.Craft.ToString(), w.Metal.ToString(), w.Blows) : null;

    /// <summary>Names it doesn't know are left out.</summary>
    public void Restore(Dictionary<string, string> tools, SaveGame.Order? work)
    {
        foreach (var (name, metal) in tools) if (Enum.TryParse<Craft>(name, out var craft) && Enum.TryParse<Metal>(metal, out var of)) Set(craft, of);
        if (work != null && Enum.TryParse<Craft>(work.Tool, out var what) && Enum.TryParse<Metal>(work.Metal, out var from)) Work = new Order(what, from, work.Blows);
    }
}
