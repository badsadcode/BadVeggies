using System.Text.Json;

namespace BadVeggies.World;

/// <summary>Something that can be carried, as data/items.json describes it. To add one, add a line there and a picture in ui/items.</summary>
/// <param name="Id">What saves and other files call it. Never change one that is out in the world.</param>
/// <param name="Many">More than one of it. Left out for what can't be counted, like ore.</param>
/// <param name="Kind">The tab it is under.</param>
/// <param name="Weight">Kilograms.</param>
/// <param name="Worth">Coins that the merchant gives for one, 0 for what they don't want.</param>
/// <param name="Mineral">What the rocks call it, for ore.</param>
/// <param name="Stacked">Lies in neat stacks, and is only taken when somebody asks for it.</param>
public sealed record Item(string Id, string Name, string Kind, float Weight, string About, float Worth = 0, string? Many = null, string? Mineral = null, bool Stacked = false)
{
    /// <summary>"3 apples", "1 apple", "12 copper ore".</summary>
    public string Count(int count) => $"{count} {Named(count)}";
    public string Named(int count) => (count == 1 ? Name : Many ?? Name).ToLowerInvariant();
}

/// <summary>All items there are. No Godot types.</summary>
public static class Items
{
    private static readonly Dictionary<string, Item> Known = [];
    private static readonly Dictionary<string, Item> Minerals = [];
    public static IReadOnlyCollection<Item> All => Known.Values;

    public static void Load(string json)
    {
        Known.Clear();
        Minerals.Clear();
        foreach (var item in JsonSerializer.Deserialize<List<Item>>(json, SaltAndTimber.Json.Options)!)
        {
            if (!Known.TryAdd(item.Id, item)) throw new InvalidDataException($"data/items.json has two items called {item.Id}");
            if (item.Mineral != null) Minerals[item.Mineral] = item;
        }
    }

    public static Item Get(string id) => Known.TryGetValue(id, out var item) ? item : throw new KeyNotFoundException($"There is no item '{id}' in data/items.json");
    public static bool Has(string id) => Known.ContainsKey(id);
    public static Item OfMineral(string mineral) => Minerals.TryGetValue(mineral, out var item) ? item : throw new KeyNotFoundException($"No item in data/items.json is made of {mineral}");

    /// <summary>What version 1 of the save called it: ore by its mineral, food by its plural.</summary>
    public static Item? Old(string name) => Minerals.GetValueOrDefault(name) ?? Known.Values.FirstOrDefault(i => i.Many?.ToLowerInvariant() == name);
}

/// <summary>
/// What one player carries. Everything of a kind lies on one pile, and only the weight has a limit; nothing is ever refused for it,
/// but whoever carries too much can't run. No Godot types: a server would keep one for each player.
/// </summary>
public sealed class Pack
{
    public const float Comfortable = 60;
    /// <summary>Money. It weighs nothing.</summary>
    public int Coins { get; set; }
    private readonly Dictionary<string, int> _counts = [];
    private readonly List<string> _order = []; // the newest kind last

    public IReadOnlyDictionary<string, int> Counts => _counts;
    public IEnumerable<(Item Item, int Count)> All => _order.Select(id => (Items.Get(id), _counts[id]));
    public int this[string id] => _counts.GetValueOrDefault(id);
    public float Weight => All.Sum(a => a.Item.Weight * a.Count);
    public bool TooHeavy => Weight > Comfortable;
    /// <summary>Something came in or went out: what, and how many. Not when a save is read.</summary>
    public event Action<Item, int>? Changed;

    public void Add(string id, int count)
    {
        if (count <= 0) return;
        Put(id, count);
        Changed?.Invoke(Items.Get(id), count);
    }

    private void Put(string id, int count)
    {
        if (!_counts.ContainsKey(id)) _order.Add(id);
        _counts[id] = _counts.GetValueOrDefault(id) + count;
    }

    public bool Has(IReadOnlyDictionary<string, int> all) => all.All(p => this[p.Key] >= p.Value);

    /// <summary>Takes all of it, or nothing if there isn't enough of something.</summary>
    public bool Take(IReadOnlyDictionary<string, int> all)
    {
        if (!Has(all)) return false;
        foreach (var (id, count) in all)
        {
            if (count <= 0) continue;
            if ((_counts[id] -= count) == 0) { _counts.Remove(id); _order.Remove(id); }
            Changed?.Invoke(Items.Get(id), -count);
        }
        return true;
    }

    public override string ToString() => string.Join(", ", All.Select(a => a.Item.Count(a.Count)));

    // ---------------------------------------------------------------- saving

    /// <param name="onTheWay">Items that are still flying towards the pack are as good as in it.</param>
    public List<SaveGame.Amount> Store(IEnumerable<string> onTheWay)
    {
        var all = _order.Select(id => new SaveGame.Amount(id, _counts[id])).ToList();
        foreach (var more in onTheWay.GroupBy(id => id))
            if (all.FindIndex(a => a.What == more.Key) is >= 0 and var at) all[at] = all[at] with { Count = all[at].Count + more.Count() }; else all.Add(new(more.Key, more.Count()));
        return all;
    }

    public void Fill(IEnumerable<SaveGame.Amount> all) { foreach (var (id, count) in all) if (Items.Has(id) && count > 0) Put(id, count); }

    public void Restore(SaveGame.PlayerPart player)
    {
        Fill(player.Items);
        Coins = player.Coins;
        // Version 1 kept ore and food apart, under the names on the screen.
        foreach (var (name, count) in player.Ore.Select(o => (o.Key, o.Value)).Concat(player.Food.Select(f => (f.What, f.Count)))) if (Items.Old(name) is { } item && count > 0) Put(item.Id, count);
    }
}
