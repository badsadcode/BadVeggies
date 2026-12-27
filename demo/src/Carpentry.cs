using Godot;

namespace BadVeggies.World;

/// <summary>The window in which somebody chooses what to build, and from which wood.</summary>
public sealed partial class Carpentry(Pack pack, Furniture furniture) : Dialog
{
    private const int Columns = 4;
    private Wood? _wood;

    public void Toggle() => Show(!Open);

    protected override Control Build()
    {
        var have = Woods.All.Where(w => pack[w.Plank] > 0).ToList();
        var wood = _wood = have.Contains(_wood!) ? _wood! : have.MaxBy(w => pack[w.Plank]) ?? Woods.All[0];

        var woods = Look.Lay(false, Look.Px(8));
        foreach (var one in have) woods.AddChild(Look.Slot("items/" + one.Plank, pack[one.Plank], one == wood, () => { _wood = one; Refresh(); }));
        var words = Look.Say(have.Count == 0 ? "You need planks for this. Bring a log to the saw bench on the green." : wood.Name, have.Count == 0 ? 20 : 26, have.Count == 0 ? Look.Warning : null, have.Count > 0);
        words.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        woods.AddChild(words);

        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", Look.Px(12));
        grid.AddThemeConstantOverride("v_separation", Look.Px(12));
        foreach (var design in Designs.All) grid.AddChild(Card(design, wood));
        return Look.Window("Build", new Vector2(1000, 0), Look.Lay(true, Look.Px(14), woods, grid), () => Show(false));
    }

    private Control Card(Design design, Wood wood)
    {
        bool enough = pack.Has(design.Price(wood));
        var about = Look.Say(design.About, 16, Look.Quiet);
        about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        about.CustomMinimumSize = new Vector2(Look.Px(200), Look.Px(52));
        var build = Look.Push("Build", () => { Show(false); furniture.Plan(design, wood); });
        build.Disabled = !enough;
        var card = Look.Frame("inner_panel", 32, 14, 12);
        card.AddChild(Look.Lay(true, Look.Px(4), Picture(design, wood, 130), Look.Say(design.Name, 23, null, true), about,
            Look.Say($"{pack[wood.Plank]} / {design.Planks} planks", 18, enough ? Look.Text : Look.Warning), build));
        return card;
    }

    /// <summary>The thing itself, in its wood, seen from the front and a little from above.</summary>
    private Control Picture(Design design, Wood wood, float size)
    {
        var view = new SubViewport { Size = Vector2I.One * Look.Px(size), TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var node = Furniture.Make(design, wood).Node;
        foreach (var part in node.GetChildren().Append(node).OfType<MeshInstance3D>()) part.SetInstanceShaderParameter("daylight", 2f); // no clouds in here
        view.AddChild(node);
        var turn = Basis.FromEuler(new Vector3(-0.35f, 0.5f, 0));
        var box = ((MeshInstance3D)node).Mesh.GetAabb();
        var points = Enumerable.Range(0, 8).Select(i => turn.Inverse() * box.GetEndpoint(i)).ToList();
        Vector3 low = points.Aggregate((a, b) => a.Min(b)), high = points.Aggregate((a, b) => a.Max(b));
        view.AddChild(new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal, Size = Math.Max(high.X - low.X, high.Y - low.Y) * 1.08f, Near = 0.01f, Far = 20, Transform = new Transform3D(turn, turn * (((low + high) / 2) with { Z = high.Z + 1 })),
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.8f, 0.85f, 1), AmbientLightEnergy = 0.6f, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 2 },
        });
        view.AddChild(new DirectionalLight3D { LightColor = new Color(1, 0.95f, 0.86f), LightEnergy = 1.7f, RotationDegrees = new Vector3(-42, -10, 0) });
        view.AddChild(new DirectionalLight3D { LightColor = new Color(0.75f, 0.85f, 1), LightEnergy = 0.5f, RotationDegrees = new Vector3(-20, 120, 0) });
        var picture = new TextureRect { Texture = view.GetTexture(), CustomMinimumSize = Vector2.One * Look.Px(size), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        picture.AddChild(view);
        return picture;
    }
}
