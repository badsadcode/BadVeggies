namespace BadVeggies.World;

public enum Craft { Pickaxe, Axe, Spade }

/// <summary>What the business end of a tool is made of. Worn is what everybody starts with; later ones are better.</summary>
public enum Metal { Worn, Bronze, Iron, Steel }

/// <summary>What a tool of some metal costs and can do, as data/tools.json says.</summary>
/// <param name="Price">Items the smith takes for it, the same for every tool.</param>
/// <param name="Coins">What the smith asks for the work.</param>
/// <param name="Fee">Coins that the smith asks of whoever makes one at the village forge.</param>
/// <param name="Hard">Levels of smithing that it takes more than bronze to make it equally well.</param>
/// <param name="Teaches">What somebody learns who makes one for the first time.</param>
/// <param name="Worth">Coins that the merchant gives for a common one, 0 for what they don't want.</param>
/// <param name="Pace">How long a swing takes, compared to a worn tool.</param>
/// <param name="ToBreak">Blows of a pickaxe that break a chunk of ore.</param>
/// <param name="ToSplit">Blows of an axe that turn a trunk on the ground into logs.</param>
/// <param name="Fell">The share of the blows a tree takes from a worn axe.</param>
/// <param name="Scoop">How much earth one stroke of a spade moves, compared to a worn one.</param>
public sealed record Make(string Metal, Dictionary<string, int> Price, int Coins, int Fee, int Hard, float Teaches, float Worth, float Pace, int ToBreak, int ToSplit, float Fell, float Scoop);

/// <summary>A tool: what, from which metal, and how well it is made.</summary>
public sealed record Made(Craft Craft, Metal Metal, Quality Quality)
{
    /// <summary>"fine bronze axe".</summary>
    public string Name => Quality.Of(Gear.Name(Craft, Metal));
    private Make Of => Gear.Of(Metal);
    /// <summary>How long a swing takes, compared to a worn one. A bad edge is slow, a good one quick, whatever it is of.</summary>
    public float Pace => Of.Pace * Quality.Pace;
    public float Fell => Of.Fell * Quality.Pace;
    public float Scoop => Metal == Metal.Worn ? 1 : 1 + (Of.Scoop - 1) / Quality.Pace;
    public int ToBreak => Of.ToBreak;
    public int ToSplit => Of.ToSplit;
    public float Worth => Of.Worth * Quality.Worth;
}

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
    private readonly Made[] _held = [.. Enum.GetValues<Craft>().Select(c => new Made(c, Metal.Worn, Qualities.Find("common")))];
    private readonly List<Made> _spares = [];
    public static IEnumerable<Metal> Forgeable => Enum.GetValues<Metal>().Where(m => m != Metal.Worn);

    /// <summary>After the items, because prices are items.</summary>
    public static void Load(string json)
    {
        Makes.Clear();
        foreach (var make in System.Text.Json.JsonSerializer.Deserialize<List<Make>>(json, SaltAndTimber.Json.Options)!) Makes[Enum.Parse<Metal>(make.Metal)] = make;
        foreach (var metal in Enum.GetValues<Metal>()) foreach (string id in Price(metal).Keys) Items.Get(id);
    }

    public Metal this[Craft craft] => Held(craft).Metal;
    /// <summary>The one they work with.</summary>
    public Made Held(Craft craft) => _held[(int)craft];
    /// <summary>Others they carry, the newest last.</summary>
    public IReadOnlyList<Made> Spares => _spares;
    public Order? Work { get; private set; }
    /// <summary>Somebody holds another tool than before.</summary>
    public event Action<Craft>? Changed;

    // ---------------------------------------------------------------- what they are worth

    public static Make Of(Metal metal) => Makes[metal];
    public float Pace(Craft craft) => Held(craft).Pace;
    public int ToBreak => Held(Craft.Pickaxe).ToBreak;
    public int ToSplit => Held(Craft.Axe).ToSplit;
    /// <summary>Blows that fell a tree which takes a worn axe so many.</summary>
    public int ToFell(int worn) => Math.Max((int)MathF.Round(worn * Held(Craft.Axe).Fell), 1);
    public float Scoop => Held(Craft.Spade).Scoop;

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

    /// <summary>Takes what is ready into the hand.</summary>
    public Order? Collect()
    {
        if (Work is not { Ready: true } done) return null;
        Work = null;
        Use(new Made(done.Craft, done.Metal, Qualities.Find("common")));
        return done;
    }

    /// <summary>Works with this one from now on. The one before goes to the spares, unless it is worn: nobody carries that home.</summary>
    public void Use(Made tool)
    {
        var before = Held(tool.Craft);
        if (_spares.FindIndex(s => ReferenceEquals(s, tool)) is >= 0 and var at) _spares.RemoveAt(at);
        if (before.Metal != Metal.Worn) _spares.Add(before);
        Set(tool);
    }

    /// <summary>Somebody made it themselves. It goes to the hand if it is better than what is there, otherwise to the spares.</summary>
    /// <returns>Whether it is in the hand.</returns>
    public bool Add(Made tool)
    {
        if (tool.Pace < Held(tool.Craft).Pace) { Use(tool); return true; }
        _spares.Add(tool);
        return false;
    }

    /// <summary>Gives a spare one away.</summary>
    public bool Give(Made tool) => _spares.Remove(tool);

    private void Set(Made tool)
    {
        _held[(int)tool.Craft] = tool;
        Changed?.Invoke(tool.Craft);
    }

    // ---------------------------------------------------------------- made by hand

    /// <summary>What it is made of besides ore: a handle, from whatever wood there is most of.</summary>
    private static string? Handle(Pack pack) => Woods.All.Select(w => w.Plank).Where(p => pack[p] > 0).MaxBy(p => pack[p]);
    public static bool HasHandle(Pack pack) => Handle(pack) != null;
    public static bool CanForge(Pack pack, Metal metal) => pack.Has(Price(metal)) && HasHandle(pack) && pack.Coins >= Of(metal).Fee;

    /// <summary>Takes ore, a plank and the smith's fee, or nothing if there isn't enough of something.</summary>
    public static bool TakeFor(Pack pack, Metal metal)
    {
        if (!CanForge(pack, metal)) return false;
        pack.Take(Price(metal));
        pack.Coins -= Of(metal).Fee;
        return pack.Take(new Dictionary<string, int> { [Handle(pack)!] = 1 });
    }

    // ---------------------------------------------------------------- saving

    public Dictionary<string, string> Store() => Enum.GetValues<Craft>().Where(c => this[c] != Metal.Worn).ToDictionary(c => c.ToString(), c => this[c].ToString());
    /// <summary>How well the tools in the hand are made, where that isn't common.</summary>
    public Dictionary<string, string> StoreFinish() => _held.Where(t => t.Quality.Id != "common").ToDictionary(t => t.Craft.ToString(), t => t.Quality.Id);
    public List<SaveGame.Tool> StoreSpares() => [.. _spares.Select(t => new SaveGame.Tool(t.Craft.ToString(), t.Metal.ToString(), t.Quality.Id))];
    public SaveGame.Order? StoreWork() => Work is { } w ? new(w.Craft.ToString(), w.Metal.ToString(), w.Blows) : null;

    /// <summary>Names it doesn't know are left out.</summary>
    public void Restore(SaveGame.PlayerPart player)
    {
        foreach (var (name, metal) in player.Tools) if (Read(name, metal, player.Finish.GetValueOrDefault(name, "common")) is { } tool) Set(tool);
        foreach (var (name, metal, quality) in player.Spares) if (Read(name, metal, quality) is { } tool) _spares.Add(tool);
        var work = player.Smith;
        if (work != null && Enum.TryParse<Craft>(work.Tool, out var what) && Enum.TryParse<Metal>(work.Metal, out var from)) Work = new Order(what, from, work.Blows);
    }

    private static Made? Read(string name, string metal, string quality) =>
        Enum.TryParse<Craft>(name, out var craft) && Enum.TryParse<Metal>(metal, out var of) ? new Made(craft, of, Qualities.Find(quality)) : null;
}
