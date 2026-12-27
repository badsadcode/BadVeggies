using Godot;

namespace BadVeggies.World;

/// <summary>
/// The blacksmith: E in front of the smith opens a list of better tools. The ore is paid at once, then the smith goes to the
/// anvil and the tool is done after so many blows of the hammer that everybody can see and hear land. It waits there until
/// somebody takes it.
/// </summary>
public sealed partial class Smithy(Villagers people, Homes homes, Miner miner, Gear gear, Explorer explorer) : CanvasLayer
{
    private const float Reach = 2.9f, TooFar = 3.8f;
    private readonly Person _smith = people.Everyone.First(p => p.Model.Name == "smith");
    private readonly PanelContainer _panel = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Label _list = new();
    private bool _near;
    private string _answer = "";

    public string Hint { get; private set; } = "";
    public bool Open => _panel.Visible;
    /// <summary>Tells the player something, wherever they are: what, and for how many seconds.</summary>
    public Action<string, float> Say { get; set; } = (_, _) => { };
    /// <summary>A new tool is in somebody's hand.</summary>
    public Action<Craft> Taken { get; set; } = _ => { };

    private bool AtWork => _smith.Spot.Doing.Place is var place && (place.StartsWith("Smithy") || place.StartsWith("Anvil"));

    public override void _Ready()
    {
        AddChild(_panel);
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.06f, 0.05f, 0.84f), BorderColor = new Color(0.75f, 0.5f, 0.25f, 0.8f), BorderWidthTop = 2,
            ContentMarginLeft = 26, ContentMarginRight = 26, ContentMarginTop = 18, ContentMarginBottom = 18,
            CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
        });
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterLeft);
        _panel.GrowVertical = Control.GrowDirection.Both;
        (_panel.OffsetLeft, _panel.OffsetRight) = (48, 48);
        _list.AddThemeFontSizeOverride("font_size", 18);
        _panel.AddChild(_list);
        _smith.Prefers = spot => gear.Work != null && spot.Doing.Clip == "hammer_heavy";
    }

    public void Update()
    {
        if (_smith.Strikes && gear.Hammer()) Say($"Your {gear.Work!.Name} is ready at the smithy", 8);
        Vector3 eye = explorer.GlobalPosition, chest = _smith.Position + Vector3.Up * 1.2f, to = chest - eye;
        // Nobody talks through a wall.
        bool together = !people.Away && !explorer.Flying && (homes.LightAt(eye) == null) == (homes.LightAt(chest) == null);
        _near = together && to.Length() < Reach && to.Normalized().Dot(-explorer.GlobalBasis.Z) > 0.75f;
        if (Open && (!together || to.Length() > TooFar || !AtWork)) Close();
        _smith.Attends = Open ? eye : null;
        Hint = Open || !_near ? "" : !AtWork ? "The smith is done for today. The smithy opens at six"
            : gear.Work switch { { Ready: true } done => $"E   take the {done.Name}", { } order => $"The smith is making your {order.Name}   {order.Blows} of {order.Needed}", _ => "E   talk to the smith" };
        if (Open) _list.Text = List();
    }

    private string List()
    {
        var lines = new List<string> { "The smith", "" };
        foreach (var craft in Enum.GetValues<Craft>())
        {
            var offer = gear.Offer(craft, miner.Mined);
            string price = offer is not { } metal ? "nothing better can be made"
                : $"{Gear.Name(craft, metal)}   for {string.Join(" and ", Gear.Price(metal).Select(p => $"{p.Count} {p.Mineral}{(p.Mineral == "coal" ? "" : " ore")} (you have {miner.Mined.GetValueOrDefault(p.Mineral)})"))}";
            lines.Add($"{(int)craft + 1}   {price}");
            lines.Add($"      yours: {Gear.Name(craft, gear[craft])}");
        }
        lines.Add("");
        lines.Add(_answer != "" ? _answer : "Bronze is copper and tin, steel is iron and coal.");
        lines.Add("1 to 3   order          E   leave");
        return string.Join("\n", lines);
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for the smith.</returns>
    public bool Use()
    {
        if (Open) { Close(); return true; }
        if (!_near || !AtWork) return false;
        if (gear.Collect() is { } done)
        {
            Say($"You have {Gear.A(done.Name)} now", 5);
            Taken(done.Craft);
        }
        else if (gear.Work == null) (_panel.Visible, _answer) = (true, "");
        return true;
    }

    public void Close() => _panel.Visible = false;

    /// <summary>A number was pressed while the list was open.</summary>
    public void Choose(int number)
    {
        if (!Open || number < 1 || number > Enum.GetValues<Craft>().Length) return;
        var craft = (Craft)(number - 1);
        if (gear.Offer(craft, miner.Mined) is not { } metal) { _answer = "\"I can't make a better one than that.\""; return; }
        if (!miner.Pay(Gear.Price(metal))) { _answer = $"\"Not enough ore for {Gear.A(Gear.Name(craft, metal))}. Come back with more.\""; return; }
        gear.Begin(craft, metal);
        Close();
        Say($"The smith gets to work on your {Gear.Name(craft, metal)}", 5);
    }

    // ---------------------------------------------------------------- looks

    private static readonly Shader Paint = GD.Load<Shader>("res://shaders/tool.gdshader");

    public static (Color Colour, float Roughness) Look(Metal metal) => metal switch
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
        var (colour, roughness) = Look(metal);
        skin.SetShaderParameter("colour_map", own.AlbedoTexture);
        skin.SetShaderParameter("normal_map", own.NormalTexture);
        skin.SetShaderParameter("surface_map", own.MetallicTexture);
        skin.SetShaderParameter("metal_colour", colour);
        skin.SetShaderParameter("metal_roughness", roughness);
        skin.SetShaderParameter("edge", metal == Metal.Worn ? 100f : edge);
        return skin;
    }
}
