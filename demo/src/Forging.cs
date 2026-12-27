using Godot;

namespace BadVeggies.World;

/// <summary>The window in which somebody chooses which tool to make, and from what.</summary>
public sealed partial class Forging(Pack pack, Gear gear, Skills skills, Forge forge) : Dialog
{
    private Metal? _metal;

    protected override Control Build()
    {
        var metal = _metal ??= Gear.Forgeable.LastOrDefault(m => Gear.CanForge(pack, m), Metal.Bronze);
        var metals = Look.Lay(false, Look.Px(8));
        foreach (var one in Gear.Forgeable) metals.AddChild(Look.Slot("items/" + Gear.Name(Craft.Pickaxe, one).Replace(' ', '_'), 1, one == metal, () => { _metal = one; Refresh(); }));
        var name = Look.Say(metal.ToString(), 26, null, true);
        (name.SizeFlagsVertical, name.SizeFlagsHorizontal) = (Control.SizeFlags.ShrinkCenter, Control.SizeFlags.ExpandFill);
        metals.AddChild(name);
        metals.AddChild(Carpentry.Level(Look, skills, Skills.Smithing));

        // Every tool takes the same.
        var price = Look.Lay(false, Look.Px(8));
        foreach (var (id, count) in Gear.Price(metal)) Costs(id, pack[id], count, Items.Get(id).Named(count));
        int planks = Woods.All.Sum(w => pack[w.Plank]);
        Costs((Woods.All.MaxBy(w => pack[w.Plank]) ?? Woods.All[0]).Plank, planks, 1, "plank for the handle");

        int fee = Gear.Of(metal).Fee;
        price.AddChild(Look.Coins(fee, 19, pack.Coins >= fee ? Look.Text : Look.Warning));
        price.AddChild(Look.Say("for the smith, whose forge it is", 19, Look.Quiet));
        price.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        price.AddChild(Look.Coins(pack.Coins, 24));

        var cards = Look.Lay(false, Look.Px(12));
        foreach (var craft in Enum.GetValues<Craft>()) cards.AddChild(Card(craft, metal));
        return Look.Window("The forge", new Vector2(860, 0), Look.Lay(true, Look.Px(14), metals, price, cards), () => Show(false));

        void Costs(string id, int have, int need, string what)
        {
            price.AddChild(Look.Icon("items/" + id, 34));
            price.AddChild(Look.Say($"{have} / {need}  {what}   ", 19, have >= need ? Look.Text : Look.Warning));
        }
    }

    private Control Card(Craft craft, Metal metal)
    {
        var made = new Made(craft, metal, skills.Of(metal));
        string name = Gear.Name(craft, metal);
        var card = Look.Frame("inner_panel", 32, 14, 12);
        (card.TooltipText, card.SizeFlagsHorizontal) = (Why(metal), Control.SizeFlags.ExpandFill);
        var icon = Look.Icon("items/" + name.Replace(' ', '_'), 120);
        icon.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        float gain = 1 - made.Pace / gear.Held(craft).Pace;
        var than = Look.Say(Math.Abs(gain) < 0.005f ? "As quick as the one you use" : $"{Math.Abs(gain):P0} {(gain > 0 ? "quicker" : "slower")} than the one you use", 16, Look.Quiet);
        var begin = Look.Push("Into the fire", () =>
        {
            if (!Gear.TakeFor(pack, metal)) { Refresh(); return; }
            forge.Begin(craft, metal);
            Show(false);
        });
        begin.Disabled = !Gear.CanForge(pack, metal);
        card.AddChild(Look.Lay(true, Look.Px(4), icon, Look.Say(char.ToUpperInvariant(name[0]) + name[1..], 23, null, true), Look.Say(made.Quality.Name, 18, new Color(made.Quality.Colour)), than, begin));
        return card;
    }

    /// <summary>Why it will be as good as it will be, and what it takes for better.</summary>
    private string Why(Metal metal)
    {
        List<string> why = [$"{Skills.Get(Skills.Smithing).Name} {skills.Level(Skills.Smithing)}"];
        if (Gear.Of(metal).Hard is > 0 and var hard) why.Add($"-{hard}   {metal.ToString().ToLowerInvariant()} is harder to forge than bronze");
        why.Add(skills.Next(metal) is { } next ? $"{next.Quality.Name} from level {next.Level}" : "Nobody can do better than this");
        return string.Join("\n", why);
    }
}
