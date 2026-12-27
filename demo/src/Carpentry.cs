using Godot;

namespace BadVeggies.World;

/// <summary>The window in which somebody chooses what to build, and from which wood.</summary>
public sealed partial class Carpentry(Pack pack, Skills skills, Furniture furniture) : Dialog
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
        words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        woods.AddChild(words);
        woods.AddChild(Level(Look, skills, Skills.Woodworking));

        var grid = new GridContainer { Columns = Columns };
        grid.AddThemeConstantOverride("h_separation", Look.Px(12));
        grid.AddThemeConstantOverride("v_separation", Look.Px(12));
        foreach (var design in Designs.All) grid.AddChild(Card(design, wood));
        return Look.Window("Build", new Vector2(1000, 0), Look.Lay(true, Look.Px(14), woods, grid), () => Show(false));
    }

    /// <summary>How good they are at it, and how far it is to the next level.</summary>
    public static Control Level(Look Look, Skills skills, string id)
    {
        var skill = Skills.Get(id);
        var frame = Look.Frame("bar_frame", 24, 6, 5);
        frame.CustomMinimumSize = new Vector2(Look.Px(200), Look.Px(24));
        frame.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        frame.AddChild(new TextureProgressBar { TextureProgress = Look.Picture("bar_fill", 188, 14), MaxValue = 1, Step = 0.001, Value = skills.Progress(skill.Id), TintProgress = Look.Condition });
        var level = Look.Say($"{skill.Name} {skills.Level(skill.Id)}", 22, null, true);
        level.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return Look.Lay(false, Look.Px(10), Look.Icon("skills", 26), level, frame);
    }

    /// <summary>Why it will be as good as it will be, and what it takes for better.</summary>
    private string Why(Design design, Wood wood)
    {
        List<string> why = [$"{Skills.Get(Skills.Woodworking).Name} {skills.Level(Skills.Woodworking)}"];
        if (design.Hard > 0) why.Add($"-{design.Hard}   a {design.Name.ToLowerInvariant()} is more work than a stool");
        if (wood.Hard > 0) why.Add($"-{wood.Hard}   {wood.Name.ToLowerInvariant()} is hard to work with");
        why.Add(skills.Next(design, wood) is { } next ? $"{next.Quality.Name} from level {next.Level}" : "Nobody can do better than this");
        return string.Join("\n", why);
    }

    private Control Card(Design design, Wood wood)
    {
        bool enough = pack.Has(design.Price(wood));
        var quality = skills.Of(design, wood);
        var about = Look.Say(design.About.Replace("{holds}", $"{design.Room(quality):0}"), 16, Look.Quiet);
        about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        about.CustomMinimumSize = new Vector2(Look.Px(200), Look.Px(52));
        var build = Look.Push("Build", () => { Show(false); furniture.Plan(design, wood); });
        build.Disabled = !enough;
        var card = Look.Frame("inner_panel", 32, 14, 12);
        card.TooltipText = Why(design, wood);
        var planks = Look.Say($"{pack[wood.Plank]} / {design.Planks} planks", 18, enough ? Look.Text : Look.Warning);
        planks.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        card.AddChild(Look.Lay(true, Look.Px(4), Picture(Look, design, wood, quality, 130), Look.Say(design.Name, 23, null, true), about,
            Look.Lay(false, Look.Px(6), planks, Look.Say(quality.Name, 18, new Color(quality.Colour))), build));
        return card;
    }

    /// <summary>The thing itself, in its wood, seen from the front and a little from above.</summary>
    public static Control Picture(Look look, Design design, Wood wood, Quality quality, float size)
    {
        var view = new SubViewport { Size = Vector2I.One * look.Px(size), TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var node = Furniture.Make(design, wood, quality).Node;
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
        var picture = new TextureRect { Texture = view.GetTexture(), CustomMinimumSize = Vector2.One * look.Px(size), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        picture.AddChild(view);
        return picture;
    }
}
