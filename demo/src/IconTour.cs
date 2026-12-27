using Godot;

namespace BadVeggies.World;

/// <summary>
/// "-- --shots folder --icons make" draws the pictures in ui/items from the models that lie about in the world and hang in the hand,
/// one PNG for every item in data/items.json and for every tool of every metal.
/// </summary>
public sealed partial class IconTour(string folder) : Node
{
    private const int Size = 256, Finer = 4;
    private readonly SubViewport _view = new() { Size = Vector2I.One * Size * Finer, TransparentBg = true, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Near = 0.01f, Far = 40 };
    private readonly DirectionalLight3D _sun = new() { LightColor = new Color(1, 0.95f, 0.86f), RotationDegrees = new Vector3(-42, -38, 0) };
    private readonly List<(string Name, Func<Node3D> Make)> _all = [];
    private Node3D? _shown;
    private int _at = -1, _frames;

    public override void _Ready()
    {
        AddChild(_view);
        _view.AddChild(_camera);
        _camera.Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.8f, 0.85f, 1), AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 2,
        };
        _view.AddChild(_sun);
        _view.AddChild(new DirectionalLight3D { LightEnergy = 0.7f, LightColor = new Color(0.75f, 0.85f, 1), RotationDegrees = new Vector3(-20, 130, 0) });
        foreach (var item in Items.All) _all.Add((item.Id, () => Thing(item)));
        _all.Add(("fishing_rod", Rod));
        foreach (var craft in Enum.GetValues<Craft>()) foreach (var metal in Enum.GetValues<Metal>()) _all.Add((Gear.Name(craft, metal).Replace(' ', '_'), () => Tool(craft, metal)));
    }

    /// <param name="viewer">Where the shaders think the eye is: what is drawn has to be near it.</param>
    public void Step(Vector3 viewer)
    {
        // Stones are pale enough by themselves.
        _sun.LightEnergy = _at >= 0 && _at < Items.All.Count && Items.All.ElementAt(_at).Kind == "materials" ? 0.9f : 1.7f;
        if (_shown == null || ++_frames > 6)
        {
            if (_shown != null)
            {
                var image = _view.GetTexture().GetImage();
                image.Resize(Size, Size, Image.Interpolation.Lanczos);
                image.SavePng(Path.Combine(folder, _all[_at].Name + ".png"));
                _shown.Free();
                _shown = null;
            }
            if (++_at >= _all.Count) { GD.Print($"{_all.Count} pictures"); GetTree().Quit(); _at = _all.Count - 1; return; }
            _frames = 0;
            _view.AddChild(_shown = _all[_at].Make());
            _shown.Position = viewer;
            Frame();
        }
    }

    private static Node3D Thing(Item item)
    {
        var (mesh, material, scale) = Belongings.Shape(item.Id);
        var all = new Node3D();
        if (item.Name.StartsWith("Handful"))
        {
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, lean = 0.1f * MathF.Sqrt(i);
                var turn = new Basis(new Vector3(MathF.Cos(a), 0, MathF.Sin(a)), lean) * new Basis(Vector3.Up, a);
                // They lean apart from where a hand would hold them.
                all.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Transform = new Transform3D(turn, turn * Vector3.Up * mesh.GetAabb().Size.Y * 0.9f) * new Transform3D(Basis.FromScale(Vector3.One * scale), Vector3.Zero) });
            }
            all.RotationDegrees = new Vector3(0, 0, -20);
            return all;
        }
        if (Fish.All.Any(f => f.Id == item.Id))
        {
            // Lies on its side, and is held up here.
            all.AddChild(new MeshInstance3D { Mesh = mesh, Transform = new Transform3D(new Basis(Vector3.Back, 0.45f) * new Basis(Vector3.Right, -MathF.PI / 2) * Basis.FromScale(Vector3.One * scale), Vector3.Zero) });
            return all;
        }
        if (item.Stacked)
        {
            for (int i = 0; i < 3; i++) all.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Transform = new Transform3D(new Basis(Vector3.Up, -0.55f + i * 0.13f) * Basis.FromScale(new Vector3(0.45f, 1.3f, 1)), new Vector3(0, i * 0.05f, 0)) });
            return all;
        }
        // Of what is tiny there are three.
        int count = item.Kind == "food" && item.Weight < 0.02f && !item.Name.StartsWith("Bunch") ? 3 : 1;
        float wide = Math.Max(mesh.GetAabb().Size.X, mesh.GetAabb().Size.Z) * scale;
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / 3 + 0.5f, away = count == 1 ? 0 : wide * 0.56f;
            all.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Transform = new Transform3D(new Basis(Vector3.Up, i * 1.9f + (item.Id == "sunflower" ? -1.5f : 0)) * Basis.FromScale(Vector3.One * scale), new Vector3(MathF.Cos(a) * away, 0, MathF.Sin(a) * away)) });
        }
        return all;
    }

    private static Node3D Rod()
    {
        var all = new Node3D();
        var rod = GD.Load<PackedScene>("res://tools/fishing_rod.glb").Instantiate<Node3D>();
        rod.Basis = new Basis(Vector3.Back, 0.85f) * Basis.FromScale(new Vector3(0.45f, 1.6f, 1.6f)); // thicker than it is, or nobody would see it
        all.AddChild(rod);
        return all;
    }

    private static Node3D Tool(Craft craft, Metal metal)
    {
        var all = new Node3D();
        if (craft == Craft.Axe)
        {
            var axe = Lumber.Model(metal);
            axe.RotationDegrees = new Vector3(0, 20, -40);
            all.AddChild(axe);
            return all;
        }
        var tool = GD.Load<PackedScene>($"res://tools/{(craft == Craft.Spade ? "shovel" : "pickaxe")}.glb").Instantiate<Node3D>();
        foreach (var mesh in tool.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
            if (mesh.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D own) mesh.MaterialOverride = Smithy.Skin(own, metal, craft == Craft.Spade ? 0.52f : 100);
        // Along X in its file, with the business end at +X.
        tool.Basis = new Basis(Vector3.Back, craft == Craft.Spade ? -0.8f : 0.85f) * new Basis(Vector3.Right, craft == Craft.Spade ? 1.1f : 1.3f);
        all.AddChild(tool);
        return all;
    }

    /// <summary>Looks at it from the front and a little from above, as large as it fits.</summary>
    private void Frame()
    {
        var turn = Basis.FromEuler(new Vector3(-0.42f, 0.35f, 0));
        var back = turn.Inverse();
        var points = _shown!.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().SelectMany(m => m.Mesh.GetFaces().Select(f => back * (m.GlobalTransform * f - _shown.GlobalPosition))).ToList();
        Vector3 low = points.Aggregate((a, b) => a.Min(b)), high = points.Aggregate((a, b) => a.Max(b)), middle = (low + high) / 2;
        _camera.Size = Math.Max(high.X - low.X, high.Y - low.Y) * 1.06f;
        _camera.GlobalTransform = new Transform3D(turn, _shown.GlobalPosition + turn * (middle with { Z = high.Z + 1 }));
    }
}
