using Godot;

namespace BadVeggies.World;

/// <summary>
/// The fishing rod in the hand: casts the float, shows what <see cref="Angling"/> says is going on under it, and holds up the catch.
/// Works from any shore, and from a boat when nobody has to steer it.
/// </summary>
public sealed partial class Fishing : Node3D
{
    private const float Shortest = 4, Farthest = 18, Winding = 1.1f, Flight = 0.9f, Leash = 34, Shown = 2.8f, Grip = 0.8f, Tip = 1.05f;

    private readonly Island _island;
    private readonly Explorer _explorer;
    private readonly Hands _hands;
    private readonly Skills _skills;
    private readonly Pack _pack;
    private readonly Catches _catches;
    private readonly uint _seed;
    private readonly Node3D _rod = new() { Visible = false };
    private readonly Node3D _float = new() { Visible = false };
    private readonly ImmediateMesh _string = new();
    private readonly StandardMaterial3D _twine = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoColor = new Color(0.9f, 0.88f, 0.8f) };
    private readonly MeshInstance3D _line = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = Cavern.Both };
    private readonly MeshInstance3D _catch = new() { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = Cavern.Both };
    private readonly CanvasLayer _screen = new();
    private readonly Quarry _quarry;
    private Look? _look;
    private Control? _frame;
    private TextureProgressBar? _bar;

    private Angling? _angling;
    private bool _held, _down;
    private float _power = -1, _flying = -1, _raised, _pitch = 30, _proud, _size, _clock, _dip, _checked;
    private bool _water;
    private Vector3 _from, _to;

    public string Hint { get; private set; } = "";
    /// <summary>The line is out, or about to be.</summary>
    public bool Busy => _power >= 0 || _flying >= 0 || _angling != null;
    /// <summary>For tests: "wait", "bite", "fight", "pull" while the fish does, "caught", or nothing.</summary>
    public string State => _proud > Shown - 0.9f ? "" : _proud > 0 ? "caught" : _angling is not { } a ? "" : a.Now switch { Angling.Stage.Fight => a.Runs ? "pull" : "fight", Angling.Stage.Bite => "bite", _ => a.Fish != null ? "near" : "wait" };
    /// <summary>For tests: strikes and reels like somebody who knows how.</summary>
    public bool ByItself { get; set; }
    public Action<string, float> Say { get; set; } = (_, _) => { };
    /// <summary>Water flies: where, and how many metres wide.</summary>
    public Action<Vector3, float> Splashed { get; set; } = (_, _) => { };
    public Func<float> Hour { get; set; } = () => 12;

    public Fishing(Island island, Explorer explorer, Hands hands, Skills skills, Pack pack, Catches catches, uint seed, Func<string, AnimalModel> animals)
    {
        _quarry = new Quarry(island, animals) { Splashed = (at, size) => Splashed(at, size) };
        (_island, _explorer, _hands, _skills, _pack, _catches, _seed) = (island, explorer, hands, skills, pack, catches, seed);
    }

    // ---------------------------------------------------------------- what fish look like

    private static readonly Dictionary<string, (Mesh Mesh, float Length)> Looks = [];

    /// <summary>One that keeps still, lying on its side along X with its head at +X, and its length in metres.</summary>
    public static (Mesh Mesh, float Length) Still(string model)
    {
        if (Looks.TryGetValue(model, out var known)) return known;
        var glb = new Glb(Godot.FileAccess.GetFileAsBytes($"res://animals/{model}.glb"));
        var made = new ArrayMesh();
        // The first mesh is the finest.
        foreach (var part in glb.Root.GetProperty("meshes")[0].GetProperty("primitives").EnumerateArray()) glb.AddSurface(made, part);
        var skin = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        // It swims along +Z.
        var side = new Basis(Vector3.Up, Vector3.Back, Vector3.Right);
        var laid = new ArrayMesh();
        for (int s = 0; s < made.GetSurfaceCount(); s++)
        {
            var arrays = made.SurfaceGetArrays(s);
            foreach (int what in new[] { (int)Mesh.ArrayType.Vertex, (int)Mesh.ArrayType.Normal }) arrays[what] = arrays[what].AsVector3Array().Select(v => side * v).ToArray();
            foreach (int what in new[] { (int)Mesh.ArrayType.Custom0, (int)Mesh.ArrayType.Custom1, (int)Mesh.ArrayType.Tangent }) arrays[what] = default;
            laid.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            laid.SurfaceSetMaterial(s, skin);
        }
        return Looks[model] = (laid, laid.GetAabb().Size.X);
    }

    /// <summary>Tells the world what they look like when somebody puts them down.</summary>
    public static void Dress()
    {
        foreach (var fish in Fish.All) Belongings.Show(fish.Id, Still(fish.Model).Mesh, null, (fish.Least + (fish.Most - fish.Least) * 0.35f) / 100 / Still(fish.Model).Length);
    }

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>("res://tools/fishing_rod.glb").Instantiate<Node3D>();
        foreach (var mesh in model.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>()) (mesh.CastShadow, mesh.Layers, mesh.Mesh) = (GeometryInstance3D.ShadowCastingSetting.Off, Cavern.Both, Bare(mesh.Mesh));
        // Along X in its file with the tip at +X; here it points away from the eye and turns around the grip.
        model.Transform = new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), new Vector3(0, 0, -Grip));
        _rod.AddChild(model);
        _explorer.AddChild(_rod);
        _explorer.AddChild(_catch);
        foreach (var (colour, up) in new[] { (new Color(0.75f, 0.08f, 0.05f), 0.02f), (new Color(0.9f, 0.88f, 0.8f), -0.02f) })
            _float.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.045f, Height = 0.1f, RadialSegments = 12, Rings = 6 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.4f }, Position = Vector3.Up * up, Layers = Cavern.Both });
        AddChild(_float);
        (_line.Mesh, _line.MaterialOverride) = (_string, _twine);
        AddChild(_line);
        AddChild(_screen);
        AddChild(_quarry);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) _held = button.Pressed && Pointer.Taken;
    }

    // ---------------------------------------------------------------- the waters

    /// <summary>Which of the waters in data/fish.json is here, or null on land.</summary>
    public string? WaterAt(float x, float z)
    {
        if (_island.DepthAt(x, z) < 0.25f) return null;
        if (Island.IsSwamp(x, z)) return "swamp";
        if (_island.WaterAt(x, z) > 0) return _island.Waterways.InLake(x, z) ? "lake" : "river";
        if (Island.IsInlet(x, z)) return "inlet";
        if (_island.IsFresh(x, z)) return "lake";
        return Habitats.Waters(Biomes.At(x, z, _seed), false) == Habitats.Warm ? "warm" : "cold";
    }

    private static string Called(string water) => water switch { "river" => "The river", "lake" => "The lake", "inlet" => "The inlet", "swamp" => "The swamp", "warm" => "The warm sea", _ => "The cold sea" };

    /// <summary>The nearest shore to some place from where a cast reaches this water, for tests: where to stand, and where to look.</summary>
    public (Vector3 Feet, Vector3 Look)? Shore(string water, Vector3 near, float deep)
    {
        for (float r = 0; r < 4200; r += 14)
            for (float a = 0; a < MathF.Tau; a += 14 / Math.Max(r, 14))
            {
                float x = near.X + MathF.Cos(a) * r, z = near.Z + MathF.Sin(a) * r;
                if (Math.Max(Math.Abs(x), Math.Abs(z)) > Island.Width / 2 - 40 || _island.DepthAt(x, z) is not (< -0.2f and > -1.5f)) continue;
                for (int k = 0; k < 8; k++)
                {
                    var way = new Vector3(MathF.Cos(k * MathF.Tau / 8), 0, MathF.Sin(k * MathF.Tau / 8));
                    Vector3 feet = new(x, _island.HeightAt(x, z), z), at = feet + way * 11;
                    if (WaterAt(at.X, at.Z) == water && _island.DepthAt(at.X, at.Z) >= deep && _island.DepthAt(x + way.X * 5, z + way.Z * 5) > 0) return (feet, at with { Y = _island.WaterAt(at.X, at.Z) });
                }
            }
        return null;
    }

    /// <summary>Somewhere a float can lie.</summary>
    private bool Wet(Vector3 at) => WaterAt(at.X, at.Z) != null && !(_explorer.Fleet?.Floor(at with { Y = _explorer.GlobalPosition.Y }) > at.Y);

    /// <summary>How far from here the water begins in some direction.</summary>
    private float Edge(Vector3 way)
    {
        way = (way with { Y = 0 }).Normalized();
        for (float far = 2; far < Leash; far += 0.25f) if (Wet(_explorer.GlobalPosition + way * far)) return far + 0.25f;
        return Leash;
    }

    private Vector3 Landing(float power)
    {
        var look = -_explorer.GlobalBasis.Z;
        var at = _explorer.GlobalPosition + (look with { Y = 0 }).Normalized() * Mathf.Lerp(Shortest, Farthest, power);
        return at with { Y = Swell.At(_island, at.X, at.Z) };
    }

    // ---------------------------------------------------------------- the work

    /// <param name="able">Whether the hands are free.</param>
    public void Work(float delta, bool able)
    {
        bool ready = able && _hands.HoldsRod;
        _clock += delta;
        if (!ready && Busy) End();
        bool before = _down;
        _down = ready && (ByItself && _angling is { } a ? a.Now == Angling.Stage.Bite && !before || a.Now == Angling.Stage.Fight && a.Tension < (a.Runs ? 0.45f : 0.75f) : _held);
        bool pressed = _down && !before, released = before && !_down;
        if (ByItself && _angling is { Fish: not null }) _explorer.LookAt(_to);
        Hint = "";
        if (ready) Do(delta, pressed, released);
        _quarry.Follow(delta, _angling, _to, _explorer.GlobalPosition);
        Pose(delta, ready);
        Meter();
    }

    private void Do(float delta, bool pressed, bool released)
    {
        if (_angling is { } angling) { Tend(angling, delta, pressed); return; }
        if (_flying >= 0)
        {
            if ((_flying += delta / Flight) < 1) return;
            _flying = -1;
            if (!Wet(_to)) { End(); Say("The float has to land in water", 2.5f); return; }
            Splashed(_to, 0.25f);
            Sounds.Play(this, "float_plop", _to);
            _angling = new Angling(WaterAt(_to.X, _to.Z)!, _island.DepthAt(_to.X, _to.Z), Hour() is < 6 or > 20, _skills.Level(Skills.Fishing), GD.Randf);
            return;
        }
        if (_power >= 0)
        {
            _power = Math.Min(_power + delta / Winding, 1);
            Hint = "Let go to cast";
            if (!released) return;
            (_from, _to, _flying, _power) = (End3(), Landing(_power), 0, -1);
            Sounds.Play(this, "rod_cast", _from);
            return;
        }
        if (pressed && _proud <= 0) { _power = 0; return; }
        if ((_checked -= delta) <= 0) (_water, _checked) = (Wet(Landing(0.3f)) || Wet(Landing(0.9f)), 0.2f);
        if (_water && _proud <= 0) Hint = "Hold the left button to cast";
    }

    private void Tend(Angling angling, float delta, bool pressed)
    {
        float away = new Vector2(_to.X - _explorer.GlobalPosition.X, _to.Z - _explorer.GlobalPosition.Z).Length();
        if (away > Leash) { End(); Say("Too far away. You reel in", 3); return; }
        if (pressed && angling.Now != Angling.Stage.Fight)
        {
            if (angling.Now == Angling.Stage.Bite) angling.Near = Edge(_to - _explorer.GlobalPosition);
            if (angling.Strike(away) is not { } hooked) { End(); return; }
            Splashed(_to, hooked ? 0.6f : 0.2f);
            if (!hooked) Say("Too early. You scared it away", 2.5f);
        }
        bool ran = angling.Runs;
        switch (angling.Pass(delta, _down && angling.Now == Angling.Stage.Fight))
        {
            case Angling.Event.Nibble: Splashed(_to, 0.1f); break;
            case Angling.Event.Bite: Splashed(_to, 0.35f); Sounds.Play(this, "fish_bite", _to); break;
            case Angling.Event.Missed: Say("Too late. It took the bait and left", 2.5f); break;
            case Angling.Event.Snapped: End(); Say("The line snapped. Let go while it pulls", 4); return;
            case Angling.Event.Lost: End(); Say("It shook off the hook. Keep the line tight", 4); return;
            case Angling.Event.Landed: Land(angling.Fish!, angling.Length); return;
        }
        if (angling.Now == Angling.Stage.Fight)
        {
            if (angling.Runs && !ran) Splashed(_to, 0.3f + angling.Length * 0.006f);
            // It comes nearer with the line, and swims from side to side.
            var way = (_to - _explorer.GlobalPosition) with { Y = 0 };
            var swept = way.Rotated(Vector3.Up, MathF.Sin(_clock * 1.7f) * (angling.Runs ? 0.7f : 0.2f) * delta);
            // Neither onto the bank nor through the boat.
            if (Wet(_explorer.GlobalPosition + swept.Normalized() * angling.Line)) way = swept;
            way = way.Normalized();
            angling.Near = Edge(way);
            for (float line = angling.Line; line >= angling.Near; line -= 0.3f)
                if (Wet(_explorer.GlobalPosition + way * line)) { _to = _explorer.GlobalPosition + way * line; break; }
            Hint = angling.Runs ? "It pulls. Let go!" : "Hold the left button to reel in";
        }
        else Hint = angling.Now == Angling.Stage.Bite ? "Click!" : $"{Called(angling.Water)}, {angling.Depth:0.0} m deep\nClick when the float goes under, or to reel in";
        _to.Y = Math.Max(Swell.At(_island, _to.X, _to.Z), _island.HeightAt(_to.X, _to.Z) + 0.03f);
    }

    private void Land(Fish fish, int length)
    {
        End();
        _quarry.Vanish();
        var (mesh, natural) = Still(fish.Model);
        (_catch.Mesh, _size, _proud) = (mesh, length / 100f / natural, Shown);
        var (first, record) = _catches.Add(fish, length);
        _pack.Add(fish.Id, 1);
        Say($"You caught {Gear.A(fish.Name.ToLowerInvariant())}, {length} cm{(first ? ". Your first!" : record ? ". Your longest so far!" : "")}", 5);
        _skills.Caught(fish, first);
    }

    /// <summary>The line comes in with nothing on it.</summary>
    private void End() => (_angling, _power, _flying, _dip) = (null, -1, -1, 0);

    // ---------------------------------------------------------------- looks

    /// <summary>Where the rod ends.</summary>
    private Vector3 End3() => _rod.GlobalTransform * new Vector3(-0.038f, 0.02f, -Grip - Tip);

    /// <summary>The rod without the line, float and hook that are tied to it in its file: these are out on the water. Whatever hangs together and reaches over to z above 0 is one of them.</summary>
    private static ArrayMesh Bare(Mesh all)
    {
        var bare = new ArrayMesh();
        for (int s = 0; s < all.GetSurfaceCount(); s++)
        {
            var arrays = all.SurfaceGetArrays(s);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int[] corners = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var tied = points.Where(p => p.Z > 0).Select(p => p.Snapped(1e-4f)).ToHashSet();
            for (int before = -1; before != tied.Count;)
            {
                before = tied.Count;
                foreach (var three in corners.Chunk(3)) if (three.Any(c => tied.Contains(points[c].Snapped(1e-4f)))) foreach (int c in three) tied.Add(points[c].Snapped(1e-4f));
            }
            arrays[(int)Mesh.ArrayType.Index] = corners.Chunk(3).Where(three => !tied.Contains(points[three[0]].Snapped(1e-4f))).SelectMany(three => three).ToArray();
            bare.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            bare.SurfaceSetMaterial(s, all.SurfaceGetMaterial(s));
        }
        return bare;
    }

    private void Pose(float delta, bool ready)
    {
        _raised = Mathf.MoveToward(_raised, ready && _proud <= 0 ? 1 : 0, delta * 5);
        _rod.Visible = _raised > 0;
        var fight = _angling is { Now: Angling.Stage.Fight } f ? f : null;
        // Back over the shoulder, forward with the cast, up against a fish.
        float goal = _power >= 0 ? 34 + 50 * _power : _flying >= 0 ? 8 : fight != null ? 34 + (_down ? 22 : 4) - fight.Tension * 14 : 30;
        _pitch = Mathf.Lerp(goal, _pitch, MathF.Exp(-delta * (_flying >= 0 ? 16 : 7)));
        float shiver = fight is { Runs: true } ? fight.Tension * 1.6f : 0;
        _rod.Position = new Vector3(0.3f, -0.36f - 0.6f * (1 - _raised), -0.4f);
        _rod.RotationDegrees = new Vector3(_pitch + MathF.Sin(_clock * 41) * shiver, 7 + MathF.Sin(_clock * 33) * shiver, 0);

        var at = End3() + Vector3.Down * 0.35f; // hangs from the tip
        if (_flying >= 0) at = _from.Lerp(_to, _flying) + Vector3.Up * (4 * _flying * (1 - _flying) * (0.6f + _from.DistanceTo(_to) * 0.12f));
        else if (_angling is { } angling)
        {
            float under = angling.Now switch { Angling.Stage.Bite => 0.4f, Angling.Stage.Nibble => 0.1f, Angling.Stage.Fight => 0.03f, _ => 0 };
            _dip = Mathf.Lerp(under, _dip, MathF.Exp(-delta * 14));
            at = _to + Vector3.Up * (0.02f + 0.012f * MathF.Sin(_clock * 2.1f) - _dip);
        }
        _float.Visible = _raised >= 1;
        // Out there it is larger than life, or nobody would see it go under.
        _float.Scale = Vector3.One * Math.Clamp(at.DistanceTo(_explorer.GlobalPosition) * 0.22f, 1, 4);
        _float.Position = at;
        String(_raised >= 1 ? at + Vector3.Up * 0.06f * _float.Scale.X : null, fight?.Tension ?? (_angling != null ? 0.1f : 0.6f));

        // How they hold it up: by the line, nose first.
        _proud = Math.Max(_proud - delta, 0);
        _catch.Visible = _proud > 0;
        if (_proud <= 0) return;
        float up = Mathf.SmoothStep(0, 0.35f, Shown - _proud) * Mathf.SmoothStep(0, 0.3f, _proud), long_ = _catch.Mesh.GetAabb().Size.X * _size;
        // Smaller and just as much nearer it looks the same, and a tuna doesn't end up in the deck.
        float near = 0.5f / (0.45f + long_ * 0.95f);
        // Its flank towards whoever caught it.
        _catch.Basis = new Basis(Vector3.Up, 0.25f + 0.2f * MathF.Sin(_clock * 2)) * new Basis(Vector3.Back, 1.05f + 0.1f * MathF.Sin(_clock * 9) * _proud / Shown) * new Basis(Vector3.Right, -MathF.PI / 2) * Basis.FromScale(Vector3.One * _size * near);
        _catch.Position = new Vector3(0, -0.06f - (1 - up) * (0.6f + long_), -0.45f - long_ * 0.95f) * near;
        var mouth = _catch.GlobalTransform * new Vector3(_catch.Mesh.GetAabb().End.X * 0.97f, 0, 0);
        String(mouth, 1, mouth + Vector3.Up * (1 + long_));
    }

    /// <summary>A strip that faces the eye, thick enough to be seen from everywhere, and hanging through when nothing pulls.</summary>
    private void String(Vector3? to, float tight, Vector3? from = null)
    {
        _string.ClearSurfaces();
        if (to is not { } end) return;
        Vector3 start = from ?? End3(), eye = _explorer.GlobalPosition;
        float sag = start.DistanceTo(end) * 0.09f * (1 - Math.Clamp(tight, 0, 1));
        _twine.AlbedoColor = new Color(0.9f, 0.88f, 0.8f).Lerp(new Color(0.95f, 0.25f, 0.12f), from != null ? 0 : Mathf.SmoothStep(0.6f, 1, tight));
        Vector3 At(float t) => start.Lerp(end, t) + Vector3.Down * (4 * t * (1 - t) * sag);
        Strip(start, end, eye, At);
        // From the float down to whatever is on the hook.
        if (from == null && _quarry.Hooked is { } mouth) Strip(end, mouth, eye, t => end.Lerp(mouth, t));
    }

    private void Strip(Vector3 start, Vector3 end, Vector3 eye, Func<float, Vector3> along)
    {
        const int Parts = 16;
        _string.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i <= Parts; i++)
        {
            float t = (float)i / Parts;
            var p = along(t);
            var side = (end - start).Cross(p - eye).Normalized() * (0.0006f + p.DistanceTo(eye) * 0.0007f);
            _string.SurfaceAddVertex(p - side);
            _string.SurfaceAddVertex(p + side);
        }
        _string.SurfaceEnd();
    }

    /// <summary>How far the cast goes, or how much more the line holds.</summary>
    private void Meter()
    {
        float? value = _power >= 0 ? _power : _angling is { Now: Angling.Stage.Fight } f ? f.Tension : null;
        float scale = Look.ScaleFor(GetViewport().GetVisibleRect().Size);
        if (_look == null || Math.Abs(_look.Scale - scale) > 0.001f)
        {
            _look = new Look(scale);
            _frame?.QueueFree();
            var frame = _look.Frame("bar_frame", 24, 6, 5);
            _frame = frame;
            frame.MouseFilter = Control.MouseFilterEnum.Ignore;
            frame.CustomMinimumSize = new Vector2(_look.Px(300), _look.Px(28));
            _bar = new TextureProgressBar { TextureProgress = _look.Picture("bar_fill", 288, 18), MaxValue = 1, Step = 0.001, MouseFilter = Control.MouseFilterEnum.Ignore };
            frame.AddChild(_bar);
            _screen.AddChild(frame);
            frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, _look.Px(110));
        }
        _frame!.Visible = value != null;
        if (value is not { } much) return;
        _bar!.Value = much;
        _bar.TintProgress = _power >= 0 ? Look.Condition : new Color("#A7B875").Lerp(new Color("#C24A32"), Mathf.SmoothStep(0.4f, 0.85f, much));
    }
}
