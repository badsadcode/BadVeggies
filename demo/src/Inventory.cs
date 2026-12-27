using static System.FormattableString;
using Godot;

namespace BadVeggies.World;

/// <summary>The window that shows what somebody carries, and the lines in the corner that tell what just came in.</summary>
public sealed partial class Inventory(Pack pack, Gear gear) : Dialog
{
    private const int Columns = 6, Rows = 5;
    private const float Lasts = 4;
    /// <summary>One slot: something in the pack, or a tool.</summary>
    /// <param name="Count">0 for tools: they don't lie in the pack.</param>
    private sealed record Entry(string Id, string Picture, string Name, string Kind, int Count, float Weight, string About);

    private static readonly (string Kind, string Name)[] Tabs = [("all", "All"), ("tools", "Tools"), ("materials", "Materials"), ("food", "Food")];
    private string _tab = "all", _chosen = "", _answer = "";
    private float _scrolled;
    private ScrollContainer? _scroll;
    private readonly Label _news = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, GrowHorizontal = Control.GrowDirection.Begin, GrowVertical = Control.GrowDirection.Begin };
    private readonly List<(Item Item, int Count, float Left)> _lately = [];
    private bool _stale;

    /// <summary>Puts something on the ground.</summary>
    /// <returns>Why not, or null if it lies there now.</returns>
    public Func<Item, int, string?> Drop { get; set; } = (_, _) => null;
    /// <summary>Whether the news in the corner is shown.</summary>
    public bool Quiet { get; set; }

    public override void _Ready()
    {
        _news.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        (_news.OffsetLeft, _news.OffsetTop, _news.OffsetRight, _news.OffsetBottom) = (-300, -200, -24, -18);
        _news.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
        _news.AddThemeFontSizeOverride("font_size", 18);
        AddChild(_news);
        pack.Changed += Tell;
    }

    private void Tell(Item item, int count)
    {
        _stale = true;
        if (count < 0) return;
        int at = _lately.FindIndex(l => l.Item == item);
        if (at < 0) _lately.Add((item, count, Lasts)); else _lately[at] = (item, _lately[at].Count + count, Lasts);
    }

    public override void _Process(double delta)
    {
        for (int i = _lately.Count - 1; i >= 0; i--)
        {
            _lately[i] = _lately[i] with { Left = _lately[i].Left - (float)delta };
            if (_lately[i].Left <= 0) _lately.RemoveAt(i);
        }
        _news.Visible = !Quiet && !Open;
        _news.Text = string.Join("\n", _lately.TakeLast(6).Select(l => $"+ {l.Item.Count(l.Count)}")) + (pack.TooHeavy && _lately.Count > 0 ? "\nToo heavy to run" : "");
        if (Open && _stale) Renew();
    }

    public void Toggle()
    {
        (_answer, _scrolled) = ("", 0);
        Show(!Open);
    }

    /// <summary>The same place in the list, with what is in the pack now.</summary>
    private void Renew()
    {
        _scrolled = _scroll?.ScrollVertical ?? 0;
        Refresh();
    }

    // ---------------------------------------------------------------- what there is

    private IEnumerable<Entry> Everything()
    {
        foreach (var craft in Enum.GetValues<Craft>())
        {
            var metal = gear[craft];
            string name = Gear.Name(craft, metal), id = name.Replace(' ', '_');
            string work = craft switch
            {
                Craft.Pickaxe => $"Breaks a chunk of ore in {Times(gear.ToBreak)}.",
                Craft.Axe => metal == Metal.Worn ? "Fells a tree in 3 to 14 blows, and splits a trunk in 3." : $"Fells a tree in {gear.Of(craft).Fell:P0} of the blows a worn one takes, and splits a trunk in {Times(gear.ToSplit)}.",
                _ => metal == Metal.Worn ? "Digs, heaps up and levels the ground." : $"Moves {gear.Scoop - 1:P0} more earth with every stroke than a worn one.",
            };
            yield return new Entry(id, "items/" + id, char.ToUpperInvariant(name[0]) + name[1..], "tools", 0, 0, work + (metal == Gear.Best ? "" : "\n\nThe smith in the village can make a better one."));
        }
        foreach (var (item, count) in pack.All) yield return new Entry(item.Id, "items/" + item.Id, item.Name, item.Kind, count, item.Weight, item.About);

        static string Times(int blows) => blows == 1 ? "a single blow" : $"{blows} blows";
    }

    protected override Control Build()
    {
        _stale = false;
        var shown = Everything().Where(e => _tab == "all" || e.Kind == _tab).ToList();
        var chosen = shown.FirstOrDefault(e => e.Id == _chosen) ?? shown.FirstOrDefault();
        _chosen = chosen?.Id ?? "";

        var tabs = Look.Lay(false, Look.Px(8));
        foreach (var (kind, name) in Tabs) tabs.AddChild(Tab(kind, name));

        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", Look.Px(8));
        grid.AddThemeConstantOverride("v_separation", Look.Px(8));
        foreach (var entry in shown) grid.AddChild(Slot(entry, entry == chosen));
        for (int i = shown.Count; i < Columns * Rows || i % Columns != 0; i++) grid.AddChild(Look.Icon("slot", 76));
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(Look.Px(Columns * 84 + 18), 0), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _scroll.AddChild(grid);
        var (scroll, to) = (_scroll, (int)_scrolled);
        if (to > 0) Callable.From(() => { if (IsInstanceValid(scroll)) scroll.ScrollVertical = to; }).CallDeferred();
        var left = Look.Frame("inner_panel", 32, 18, 18);
        left.AddChild(_scroll);

        var right = Look.Frame("inner_panel", 32, 22, 20);
        right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        right.AddChild(chosen == null ? Look.Say("Nothing here yet.", 20, Look.Quiet) : About(chosen));

        var middle = Look.Lay(false, Look.Px(14), left, right);
        middle.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        return Look.Window("Pack", new Vector2(980, 700), Look.Lay(true, Look.Px(12), tabs, middle, Load()), () => Show(false));
    }

    private Control Tab(string kind, string name)
    {
        var button = new Button { FocusMode = Control.FocusModeEnum.None, Text = name, Icon = Look.Picture(kind, 24), CustomMinimumSize = new Vector2(Look.Px(150), Look.Px(42)) };
        var box = Look.Box(kind == _tab ? "tab_selected" : "tab", 24, 12, 6);
        foreach (string state in new[] { "normal", "hover", "pressed" }) button.AddThemeStyleboxOverride(state, state == "hover" && kind != _tab ? Look.Box("tab_selected", 24, 12, 6) : box);
        button.AddThemeFontOverride("font", Look.Theme.DefaultFont);
        button.AddThemeFontSizeOverride("font_size", Look.Px(19));
        button.AddThemeConstantOverride("h_separation", Look.Px(8));
        button.Pressed += () => { (_tab, _answer, _scrolled) = (kind, "", 0); Refresh(); };
        return button;
    }

    private Control Slot(Entry entry, bool chosen)
    {
        var slot = new TextureButton { TextureNormal = Look.Picture(chosen ? "slot_selected" : "slot", 76), TextureHover = Look.Picture(chosen ? "slot_selected" : "slot_hover", 76), FocusMode = Control.FocusModeEnum.None };
        var icon = Look.Icon(entry.Picture, 60);
        icon.Position = Vector2.One * Look.Px(8);
        slot.AddChild(icon);
        if (entry.Count > 1)
        {
            var count = Look.Say(entry.Count.ToString(), 17);
            count.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.03f));
            count.AddThemeConstantOverride("outline_size", Look.Px(5));
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.VerticalAlignment = VerticalAlignment.Bottom;
            count.MouseFilter = Control.MouseFilterEnum.Ignore;
            count.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            (count.OffsetRight, count.OffsetBottom) = (-Look.Px(8), -Look.Px(4));
            slot.AddChild(count);
        }
        slot.Pressed += () => { (_chosen, _answer) = (entry.Id, ""); Renew(); };
        return slot;
    }

    private Control About(Entry entry)
    {
        var name = Look.Say(entry.Name, 27, null, true);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var about = Look.Say(entry.About, 19, Look.Quiet);
        about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        about.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var icon = Look.Icon(entry.Picture, 128);
        icon.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        var all = Look.Lay(true, Look.Px(10), icon, name, Line(), about);
        if (entry.Count == 0) return all;
        all.AddChild(Look.Lay(false, Look.Px(8), Look.Icon("weight", 22, Look.Quiet), Look.Say(entry.Count == 1 ? Kilos(entry.Weight) : $"{Kilos(entry.Weight * entry.Count)}   ({entry.Count} × {Kilos(entry.Weight)})", 18)));
        if (_answer != "")
        {
            var why = Look.Say(_answer, 18, Look.Warning);
            why.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            all.AddChild(why);
        }
        var item = Items.Get(entry.Id);
        all.AddChild(Look.Push(entry.Count == 1 ? "Drop" : "Drop one", () => Let(item, 1)));
        if (entry.Count > 1) all.AddChild(Look.Push("Drop all", () => Let(item, entry.Count)));
        return all;
    }

    private void Let(Item item, int count)
    {
        _answer = Drop(item, count) ?? "";
        Renew();
    }

    private Control Line() => new TextureRect { Texture = Look.Picture("divider", 256, 8), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, CustomMinimumSize = new Vector2(0, Look.Px(8)) };

    /// <summary>How heavy it all is.</summary>
    private Control Load()
    {
        float weight = pack.Weight, share = Math.Min(weight / Pack.Comfortable, 1);
        var frame = Look.Frame("bar_frame", 24, 6, 5);
        frame.CustomMinimumSize = new Vector2(Look.Px(320), Look.Px(24));
        frame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var fill = new TextureProgressBar { TextureProgress = Look.Picture("bar_fill", 308, 14), MaxValue = 1, Step = 0.001, Value = share, TintProgress = pack.TooHeavy ? Look.Warning : Look.Condition, NinePatchStretch = false };
        frame.AddChild(fill);
        return Look.Lay(false, Look.Px(12), Look.Icon("weight", 26), Look.Say(Invariant($"{weight:0.0} of {Pack.Comfortable:0} kg")), frame, Look.Say(pack.TooHeavy ? "Too heavy to run" : "", 19, Look.Warning));
    }

    private static string Kilos(float weight) => weight >= 1 ? Invariant($"{weight:0.#} kg") : weight >= 0.01f ? $"{weight * 1000:0} g" : Invariant($"{weight * 1000:0.#} g");
}
