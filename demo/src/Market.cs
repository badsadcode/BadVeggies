namespace BadVeggies.World;

/// <summary>
/// What the merchant pays, in coins. The more of a kind they bought lately the less they give for the next; that wears off while the
/// game is played. No Godot types: everybody on the island sells to the same merchant, so a server would keep one of these.
/// </summary>
public sealed class Market
{
    /// <summary>Coins' worth of one kind of goods, and pieces of one kind of furniture or tool, after which the next is worth half.</summary>
    private const float Goods = 40, Pieces = 4;
    /// <summary>What costs a lot by itself doesn't fall that fast: the merchant wants a few of everything.</summary>
    private static float Wanted(Item item) => Math.Max(Goods, item.Worth * 3);
    /// <summary>Seconds after which half of it is forgotten.</summary>
    private const float Forgets = 600;
    /// <summary>What a plank is worth more once it is part of something, and how much more that is for each level the thing is harder.</summary>
    private const float Work = 1.5f, Harder = 0.25f;

    private readonly Dictionary<string, float> _bought = [];
    /// <summary>What was rounded away, so that nobody gains or loses by selling one by one.</summary>
    private float _change;

    public void Pass(float seconds)
    {
        float left = MathF.Pow(0.5f, seconds / Forgets);
        foreach (string kind in _bought.Keys.ToList()) if ((_bought[kind] *= left) < 0.01f) _bought.Remove(kind);
    }

    /// <summary>What part of the full price they still give for one more, 1 for all of it.</summary>
    public float Keen(Item item) => 1 / (1 + _bought.GetValueOrDefault(item.Id) / Wanted(item));
    public float Keen(Made tool) => 1 / (1 + _bought.GetValueOrDefault(tool.Craft.ToString()) / Pieces);
    public float Keen(Design design) => 1 / (1 + _bought.GetValueOrDefault(design.Id) / Pieces);

    /// <summary>What a piece is worth to somebody who has none.</summary>
    public static float Worth(Design design, Wood wood, Quality quality) => design.Planks * Items.Get(wood.Plank).Worth * (Work + Harder * design.Hard) * quality.Worth;

    /// <summary>Coins for so many of them. The price falls with every one, also within one sale.</summary>
    public int Offer(Item item, int count) => Whole(Sum(item, count));
    public int Offer(Design design, Wood wood, Quality quality) => Whole(Worth(design, wood, quality) * Keen(design));

    public int Offer(Made tool) => Whole(tool.Worth * Keen(tool));

    public int Buy(Item item, int count)
    {
        int coins = Pay(Sum(item, count));
        _bought[item.Id] = _bought.GetValueOrDefault(item.Id) + item.Worth * count;
        return coins;
    }

    public int Buy(Design design, Wood wood, Quality quality)
    {
        int coins = Pay(Worth(design, wood, quality) * Keen(design));
        _bought[design.Id] = _bought.GetValueOrDefault(design.Id) + 1;
        return coins;
    }

    public int Buy(Made tool)
    {
        int coins = Pay(tool.Worth * Keen(tool));
        _bought[tool.Craft.ToString()] = _bought.GetValueOrDefault(tool.Craft.ToString()) + 1;
        return coins;
    }

    // The area under the falling price, so that it makes no difference in how many sales they go.
    private float Sum(Item item, int count) => _bought.GetValueOrDefault(item.Id) is var had && Wanted(item) is var wanted ? wanted * MathF.Log((wanted + had + item.Worth * count) / (wanted + had)) : 0;
    private int Whole(float worth) => Math.Max((int)MathF.Round(worth + _change), 0);
    private int Pay(float worth)
    {
        int coins = Whole(worth);
        _change += worth - coins;
        return coins;
    }

    // ---------------------------------------------------------------- saving

    public SaveGame.MarketPart Store() => new(new(_bought), _change);

    public void Restore(SaveGame.MarketPart? saved)
    {
        if (saved == null) return;
        foreach (var (kind, much) in saved.Bought) _bought[kind] = much;
        _change = saved.Change;
    }
}
