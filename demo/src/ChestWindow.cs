using static System.FormattableString;
using Godot;

namespace BadVeggies.World;

/// <summary>What is in a chest beside what is in the pack. A click moves one thing over, with Shift all of its kind.</summary>
public sealed partial class ChestWindow(Pack pack, Furniture furniture) : Dialog
{
    private const int Columns = 5, Rows = 5;
    private Furniture.Piece? _chest;
    private string _answer = "";
    private readonly ScrollContainer?[] _lists = new ScrollContainer?[2];

    public void Inspect(Furniture.Piece chest)
    {
        (_chest, _answer, _lists[0], _lists[1]) = (chest, "", null, null);
        Show(true);
    }

    public override void _Process(double delta) => furniture.InUse = Open ? _chest : null;

    protected override Control Build()
    {
        var inside = _chest!.Inside;
        var sides = Look.Lay(false, Look.Px(14),
            Side(0, "In the chest", inside, Invariant($"{inside.Weight:0.0} of {_chest.Design.Holds:0} kg"), false, item => Move(inside, pack, item)),
            Side(1, "Your pack", pack, Invariant($"{pack.Weight:0.0} of {Pack.Comfortable:0} kg") + (pack.TooHeavy ? "   too heavy to run" : ""), pack.TooHeavy, item => Move(pack, inside, item)));
        var words = Look.Say(_answer != "" ? _answer : "Click to move one, Shift and click to move all of a kind.", 19, _answer != "" ? Look.Warning : Look.Quiet);
        return Look.Window(char.ToUpperInvariant(_chest.Name[0]) + _chest.Name[1..], new Vector2(1000, 0), Look.Lay(true, Look.Px(12), sides, words), () => Show(false));
    }

    private Control Side(int number, string name, Pack what, string weight, bool warn, Action<Item> pressed)
    {
        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", Look.Px(8));
        grid.AddThemeConstantOverride("v_separation", Look.Px(8));
        int count = 0;
        foreach (var (item, many) in what.All)
        {
            var slot = Look.Slot("items/" + item.Id, many, false, () => pressed(item));
            slot.TooltipText = item.Count(many);
            grid.AddChild(slot);
            count++;
        }
        for (; count < Columns * Rows || count % Columns != 0; count++) grid.AddChild(Look.Icon("slot", 76));
        int down = _lists[number]?.ScrollVertical ?? 0;
        var list = _lists[number] = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(Look.Px(Columns * 84 + 18), Look.Px(Rows * 84)) };
        list.AddChild(grid);
        if (down > 0) Callable.From(() => { if (IsInstanceValid(list)) list.ScrollVertical = down; }).CallDeferred();
        var frame = Look.Frame("inner_panel", 32, 18, 14);
        frame.AddChild(Look.Lay(true, Look.Px(8), Look.Say(name, 24, null, true), list, Look.Lay(false, Look.Px(8), Look.Icon("weight", 22, Look.Quiet), Look.Say(weight, 18, warn ? Look.Warning : Look.Text))));
        return frame;
    }

    private void Move(Pack from, Pack to, Item item)
    {
        _answer = "";
        int count = Input.IsPhysicalKeyPressed(Key.Shift) ? from[item.Id] : 1;
        if (to != pack)
        {
            int fits = (int)((_chest!.Design.Holds - to.Weight) / item.Weight + 0.001f);
            if (item.Stacked) (count, _answer) = (0, "Planks are too long for the chest.");
            else if (fits < count) (count, _answer) = (Math.Max(fits, 0), "The chest is full.");
        }
        if (count > 0 && from.Take(new Dictionary<string, int> { [item.Id] = count })) to.Add(item.Id, count);
        Refresh();
    }
}
