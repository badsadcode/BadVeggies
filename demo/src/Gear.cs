namespace BadVeggies.World;

public enum Craft { Pickaxe, Axe, Spade }

/// <summary>What the business end of a tool is made of. Worn is what everybody starts with; later ones are better.</summary>
public enum Metal { Worn, Bronze, Iron, Steel }

/// <summary>What a tool of some metal costs and can do, as data/tools.json says.</summary>
/// <param name="Price">Items the smith takes for it, the same for every tool.</param>
/// <param name="Coins">What the smith asks for the work.</param>
/// <param name="Pace">How long a swing takes, compared to a worn tool.</param>
/// <param name="ToBreak">Blows of a pickaxe that break a chunk of ore.</param>
/// <param name="ToSplit">Blows of an axe that turn a trunk on the ground into logs.</param>
/// <param name="Fell">The share of the blows a tree takes from a worn axe.</param>
/// <param name="Scoop">How much earth one stroke of a spade moves, compared to a worn one.</param>
public sealed record Make(string Metal, Dictionary<string, int> Price, int Coins, float Pace, int ToBreak, int ToSplit, float Fell, float Scoop);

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
    private static readonly Dictionary<Metal, Make> Makes = [];
    private readonly Metal[] _metals = new Metal[3];

    /// <summary>After the items, because prices are items.</summary>
    public static void Load(string json)
    {
        Makes.Clear();
        foreach (var make in System.Text.Json.JsonSerializer.Deserialize<List<Make>>(json, SaltAndTimber.Json.Options)!) Makes[Enum.Parse<Metal>(make.Metal)] = make;
        foreach (var metal in Enum.GetValues<Metal>()) foreach (string id in Price(metal).Keys) Items.Get(id);
    }

    public Metal this[Craft craft] => _metals[(int)craft];
    public Order? Work { get; private set; }
    /// <summary>Somebody holds another tool than before.</summary>
    public event Action<Craft>? Changed;

    // ---------------------------------------------------------------- what they are worth

    public Make Of(Craft craft) => Makes[this[craft]];
    public float Pace(Craft craft) => Of(craft).Pace;
    public int ToBreak => Of(Craft.Pickaxe).ToBreak;
    public int ToSplit => Of(Craft.Axe).ToSplit;
    /// <summary>Blows that fell a tree which takes a worn axe so many.</summary>
    public int ToFell(int worn) => Math.Max((int)MathF.Round(worn * Of(Craft.Axe).Fell), 1);
    public float Scoop => Of(Craft.Spade).Scoop;

    // ---------------------------------------------------------------- what they cost

    public static IReadOnlyDictionary<string, int> Price(Metal metal) => Makes[metal].Price;

    public static int Coins(Metal metal) => Makes[metal].Coins;
    public static bool Affords(Pack pack, Metal metal) => pack.Coins >= Coins(metal) && pack.Has(Price(metal));

    /// <summary>Takes ore and coins, or nothing if there isn't enough of something.</summary>
    public static bool Pay(Pack pack, Metal metal)
    {
        if (!Affords(pack, metal)) return false;
        pack.Take(Price(metal));
        pack.Coins -= Coins(metal);
        return true;
    }

    /// <summary>The best they have ore for, whatever it costs. Null if that is nothing better than what they have.</summary>
    public Metal? Dream(Craft craft, Pack pack)
    {
        for (var metal = Best; metal > this[craft]; metal--) if (pack.Has(Price(metal))) return metal;
        return null;
    }

    /// <summary>The best they can pay for, otherwise the best there is ore for, otherwise the next step up. Null if there is nothing better than what they have.</summary>
    public Metal? Offer(Craft craft, Pack pack)
    {
        if (this[craft] == Best) return null;
        for (var metal = Best; metal > this[craft]; metal--) if (Affords(pack, metal)) return metal;
        return Dream(craft, pack) ?? this[craft] + 1;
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
