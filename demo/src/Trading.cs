using Godot;

namespace BadVeggies.World;

/// <summary>
/// The merchant on the green: E in front of them opens a window with everything they would buy. Things from the pack go one by one or
/// all at once. Furniture is too big to carry, so it is sold where it stands, if that is near their usual place.
/// </summary>
public sealed partial class Trading(Villagers people, Homes homes, Pack pack, Market market, Furniture furniture, Gear gear, Explorer explorer) : Dialog
{
    private const float Reach = 2.9f, TooFar = 3.8f, Sees = 16;
    private const string Stall = "@645,731.2,-90";
    private readonly Person _merchant = people.Everyone.First(p => p.Model.Name == "merchant");
    private Vector3 Place => _merchant.Spots.First(s => s.Doing.Place == Stall).Feet;
    private bool _near;
    private string _answer = "";
    private ScrollContainer? _list;

    public string Hint { get; private set; } = "";

    /// <summary>They only trade out in the open.</summary>
    private bool AtWork => _merchant.Spot.Doing.Place.StartsWith('@');

    public void Update(float delta)
    {
        market.Pass(delta);
        Vector3 eye = explorer.GlobalPosition, chest = _merchant.Position + Vector3.Up * 1.2f, to = chest - eye;
        bool together = !people.Away && !explorer.Flying && (homes.LightAt(eye) == null) == (homes.LightAt(chest) == null);
        _near = together && to.Length() < Reach && to.Normalized().Dot(-explorer.GlobalBasis.Z) > 0.75f;
        if (Open && (!together || to.Length() > TooFar || !AtWork)) Show(false);
        _merchant.Attends = Open ? eye : null;
        Hint = Open || !_near ? "" : AtWork ? "E   trade with the merchant" : "The merchant is done for today, and back on the green at eight";
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for the merchant.</returns>
    public bool Use()
    {
        if (!_near || !AtWork) return false;
        (_answer, _list) = ("", null);
        Show(true);
        return true;
    }

    protected override Control Build()
    {
        var rows = Look.Lay(true, Look.Px(8));
        rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (var piece in furniture.All.Where(f => f.Node.Position.DistanceTo(Place) < Sees).OrderByDescending(f => Market.Worth(f.Design, f.Wood, f.Quality))) rows.AddChild(Row(piece));
        foreach (var tool in gear.Spares.Where(t => t.Worth > 0).OrderByDescending(t => t.Worth)) rows.AddChild(Row(tool));
        foreach (var (item, count) in pack.All.Where(a => a.Item.Worth > 0).OrderByDescending(a => a.Item.Worth * a.Count)) rows.AddChild(Row(item, count));
        if (rows.GetChildCount() == 0) rows.AddChild(Look.Say("You have nothing to sell.", 20, Look.Quiet));

        int down = _list?.ScrollVertical ?? 0;
        var list = _list = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, Look.Px(560)) };
        list.AddChild(rows);
        if (down > 0) Callable.From(() => { if (IsInstanceValid(list)) list.ScrollVertical = down; }).CallDeferred();

        var words = Look.Say(_answer != "" ? _answer : "\"Planks, ore, whatever you grow, I take it all. Furniture I want to see: build it here on the green.\"", 20, _answer != "" ? Look.Text : Look.Quiet);
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return Look.Window("The merchant", new Vector2(960, 0), Look.Lay(true, Look.Px(12), Look.Lay(false, Look.Px(8), words, Look.Coins(pack.Coins, 24)), list), () => Show(false));
    }

    private Control Row(Furniture.Piece piece)
    {
        var (design, wood, quality) = (piece.Design, piece.Wood, piece.Quality);
        bool empty = piece.Inside.Counts.Count == 0;
        int coins = market.Offer(design, wood, quality);
        return Row(Carpentry.Picture(Look, design, wood, quality, 72), $"{wood.Name} {design.Name.ToLowerInvariant()}", Look.Say(quality.Name, 18, new Color(quality.Colour)),
            empty ? Mood(market.Keen(design)) : "There is still something in it", !empty, Sell("Sell", coins, empty, () =>
            {
                _answer = $"\"{coins} for the {piece.Name}. My people will fetch it.\"";
                furniture.Remove(piece);
                pack.Coins += market.Buy(design, wood, quality);
            }));
    }

    private Control Row(Made tool)
    {
        int coins = market.Offer(tool);
        string name = Gear.Name(tool.Craft, tool.Metal);
        return Row(Look.Icon("items/" + name.Replace(' ', '_'), 72), char.ToUpperInvariant(name[0]) + name[1..], Look.Say(tool.Quality.Name, 18, new Color(tool.Quality.Colour)), Mood(market.Keen(tool)), false, Sell("Sell", coins, coins > 0, () =>
        {
            if (!gear.Give(tool)) return;
            pack.Coins += market.Buy(tool);
            _answer = $"\"{coins} for the {tool.Name}. Somebody will be glad of it.\"";
        }));
    }

    private Control Row(Item item, int count)
    {
        List<Control> buttons = [];
        if (count > 1 && market.Offer(item, 1) > 0) buttons.Add(One(1, "Sell one"));
        buttons.Add(One(count, count == 1 ? "Sell" : "Sell all"));
        return Row(Look.Icon("items/" + item.Id, 72), item.Named(2) is var name ? char.ToUpperInvariant(name[0]) + name[1..] : "", Look.Say($"× {count}", 18), market.Offer(item, count) == 0 ? "Not worth a coin, bring more" : Mood(market.Keen(item)), false, [.. buttons]);

        Control One(int many, string text)
        {
            int coins = market.Offer(item, many);
            return Sell(text, coins, coins > 0, () =>
            {
                if (!pack.Take(new Dictionary<string, int> { [item.Id] = many })) return;
                pack.Coins += market.Buy(item, many);
                _answer = $"\"{coins} for {item.Count(many)}. Always a pleasure.\"";
            });
        }
    }

    private Control Row(Control picture, string name, Control beside, string mood, bool warn, params Control[] buttons)
    {
        beside.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var words = Look.Lay(true, Look.Px(2), Look.Lay(false, Look.Px(12), Look.Say(name, 23, null, true), beside), Look.Say(mood, 17, warn ? Look.Warning : Look.Quiet));
        (words.SizeFlagsHorizontal, words.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, Control.SizeFlags.ShrinkCenter);
        var frame = Look.Frame("inner_panel", 32, 16, 8);
        frame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        frame.AddChild(Look.Lay(false, Look.Px(14), [picture, words, .. buttons]));
        return frame;
    }

    private Control Sell(string text, int coins, bool can, Action sold)
    {
        var button = Look.Push(text, () => { sold(); Refresh(); });
        (button.Disabled, button.CustomMinimumSize) = (!can, new Vector2(Look.Px(120), Look.Px(42)));
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var price = Look.Coins(coins, 20);
        price.CustomMinimumSize = new Vector2(Look.Px(76), 0);
        return Look.Lay(false, Look.Px(6), price, button);
    }

    /// <summary>Why it is as much as it is.</summary>
    private static string Mood(float keen) => keen > 0.85f ? "Pays the full price" : keen > 0.6f ? "Has bought a few of these lately" : keen > 0.35f ? "Has plenty of these, come back later" : "Doesn't know where to put them any more";
}
