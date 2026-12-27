using Godot;

namespace BadVeggies.World;

/// <summary>
/// The blacksmith: E in front of the smith opens a window with better tools. Ore and coins are paid at once, then the smith goes to the
/// anvil and the tool is done after so many blows of the hammer that everybody can see and hear land. It waits there until
/// somebody takes it.
/// </summary>
public sealed partial class Smithy(Villagers people, Homes homes, Pack pack, Gear gear, Forge forge, Explorer explorer) : Dialog
{
    private const float Reach = 2.9f, TooFar = 3.8f;
    private readonly Person _smith = people.Everyone.First(p => p.Model.Name == "smith");
    private bool _near;
    private string _answer = "";

    public string Hint { get; private set; } = "";
    /// <summary>Tells the player something, wherever they are: what, and for how many seconds.</summary>
    public Action<string, float> Say { get; set; } = (_, _) => { };
    /// <summary>A new tool is in somebody's hand.</summary>
    public Action<Craft> Taken { get; set; } = _ => { };

    private bool AtWork => _smith.Spot.Doing.Place is var place && (place.StartsWith("Smithy") || place.StartsWith("Anvil"));

    public override void _Ready()
    {
        // Somebody else at the forge: the smith goes to the anvil in the yard.
        _smith.Prefers = spot => forge.Taken ? spot.Doing.Place == "Anvil.0" : gear.Work != null && spot.Doing.Clip == "hammer_heavy";
    }

    /// <param name="other">How straight they look at something else to do in the smithy, 0 to 1.</param>
    public void Update(float other)
    {
        if (_smith.Strikes && gear.Hammer()) Say($"Your {gear.Work!.Name} is ready at the smithy", 8);
        Vector3 eye = explorer.GlobalPosition, chest = _smith.Position + Vector3.Up * 1.2f, to = chest - eye;
        // Nobody talks through a wall.
        bool together = !people.Away && !explorer.Flying && (homes.LightAt(eye) == null) == (homes.LightAt(chest) == null);
        _near = together && to.Length() < Reach && to.Normalized().Dot(-explorer.GlobalBasis.Z) > Math.Max(0.75f, other);
        if (Open && (!together || to.Length() > TooFar || !AtWork)) Show(false);
        _smith.Attends = Open ? eye : null;
        Hint = Open || !_near ? "" : !AtWork ? "The smith is done for today. The smithy opens at six"
            : gear.Work switch { { Ready: true } done => $"E   take the {done.Name}", { } order => $"The smith is making your {order.Name}   {order.Blows} of {order.Needed}", _ => "E   talk to the smith" };
    }

    protected override Control Build()
    {
        var rows = Look.Lay(true, Look.Px(10));
        var words = Look.Say(_answer != "" ? _answer : "\"Bronze is copper and tin, steel is iron and coal. Bring me ore, and coins for the work.\"", 20, _answer != "" ? Look.Warning : Look.Quiet);
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        rows.AddChild(Look.Lay(false, Look.Px(8), words, Look.Coins(pack.Coins, 24)));
        foreach (var craft in Enum.GetValues<Craft>()) rows.AddChild(Row(craft));
        return Look.Window("The smith", new Vector2(940, 0), rows, () => Show(false));
    }

    /// <summary>One tool: what it would be, what it costs, and the button that orders it.</summary>
    private Control Row(Craft craft)
    {
        var frame = Look.Frame("inner_panel", 32, 18, 14);
        var offer = gear.Offer(craft, pack);
        string name = Gear.Name(craft, offer ?? gear[craft]);
        var words = Look.Lay(true, Look.Px(4), Look.Say(char.ToUpperInvariant(name[0]) + name[1..], 24, null, true));
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        words.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var row = Look.Lay(false, Look.Px(18), Look.Icon("items/" + name.Replace(' ', '_'), 84), words);
        frame.AddChild(row);
        if (offer is not { } metal)
        {
            words.AddChild(Look.Say("Yours. Nothing better can be made.", 19, Look.Quiet));
            return frame;
        }
        var price = Look.Lay(false, Look.Px(8));
        foreach (var (id, count) in Gear.Price(metal))
        {
            price.AddChild(Look.Icon("items/" + id, 34));
            var item = Items.Get(id);
            price.AddChild(Look.Say($"{pack[id]} / {count}  {item.Named(count)}   ", 19, pack[id] >= count ? Look.Text : Look.Warning));
        }
        if (Gear.Coins(metal) is > 0 and var coins) price.AddChild(Look.Coins(coins, 19, pack.Coins >= coins ? Look.Text : Look.Warning));
        words.AddChild(price);
        words.AddChild(Look.Say(gear.Dream(craft, pack) is { } dream && dream > metal ? $"Your ore would do for {dream.ToString().ToLowerInvariant()}, if you had {Gear.Coins(dream)} coins"
            : $"instead of your {Gear.Name(craft, gear[craft])}", 18, Look.Quiet));
        var order = Look.Push($"{(int)craft + 1}   Order", () => Choose((int)craft + 1));
        order.Disabled = !Gear.Affords(pack, metal);
        order.CustomMinimumSize = new Vector2(Look.Px(150), Look.Px(48));
        order.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(order);
        return frame;
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for the smith.</returns>
    public bool Use()
    {
        if (Open) { Show(false); return true; }
        if (!_near || !AtWork) return false;
        if (gear.Collect() is { } done)
        {
            Say($"You have {Gear.A(done.Name)} now", 5);
            Taken(done.Craft);
        }
        else if (gear.Work == null) { _answer = ""; Show(true); }
        return true;
    }

    /// <summary>A number was pressed while the window was open, or a button in it.</summary>
    public void Choose(int number)
    {
        if (!Open || number < 1 || number > Enum.GetValues<Craft>().Length) return;
        var craft = (Craft)(number - 1);
        if (gear.Offer(craft, pack) is not { } metal) { _answer = "\"I can't make a better one than that.\""; Refresh(); return; }
        if (!Gear.Pay(pack, metal)) { _answer = $"\"Not enough {(pack.Has(Gear.Price(metal)) ? "coins" : "ore")} for {Gear.A(Gear.Name(craft, metal))}. Come back with more.\""; Refresh(); return; }
        gear.Begin(craft, metal);
        Show(false);
        Say($"The smith gets to work on your {Gear.Name(craft, metal)}", 5);
    }

    // ---------------------------------------------------------------- looks

    private static readonly Shader Paint = GD.Load<Shader>("res://shaders/tool.gdshader");

    public static (Color Colour, float Roughness) Shine(Metal metal) => metal switch
    {
        Metal.Bronze => (new Color(0.86f, 0.55f, 0.24f), 0.34f),
        Metal.Iron => (new Color(0.36f, 0.37f, 0.40f), 0.48f),
        Metal.Steel => (new Color(0.80f, 0.84f, 0.90f), 0.2f),
        _ => (new Color(0.30f, 0.23f, 0.19f), 0.8f),
    };

    /// <summary>The material of a tool from BadProps, with its metal swapped.</summary>
    /// <param name="edge">For a tool all of wood: metres along it from where a new one is shod with metal.</param>
    public static ShaderMaterial Skin(BaseMaterial3D own, Metal metal, float edge)
    {
        var skin = new ShaderMaterial { Shader = Paint };
        var (colour, roughness) = Shine(metal);
        skin.SetShaderParameter("colour_map", own.AlbedoTexture);
        skin.SetShaderParameter("normal_map", own.NormalTexture);
        skin.SetShaderParameter("surface_map", own.MetallicTexture);
        skin.SetShaderParameter("metal_colour", colour);
        skin.SetShaderParameter("metal_roughness", roughness);
        skin.SetShaderParameter("edge", metal == Metal.Worn ? 100f : edge);
        return skin;
    }
}
