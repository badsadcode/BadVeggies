using Godot;

namespace BadVeggies.World;

/// <summary>
/// The village's forge, for whoever wants to make their own tools. Ore goes into the fire, the bellows get it hot, tongs carry it to the
/// anvil, and the hammer makes a tool of it for as long as it glows. Then it goes back into the fire.
/// </summary>
public sealed partial class Forge : Node3D
{
    private const float Reach = 2.7f, Straight = 0.88f, SwingTime = 0.72f, Pumps = 3.4f, Leash = 9;
    private enum Goal { None, Fire, Bellows, Anvil }

    private readonly Skills _skills;
    private readonly Gear _gear;
    private readonly Homes _homes;
    private readonly Explorer _explorer;
    private readonly Transform3D _house;
    private readonly Transform3D _fire, _anvil;
    private readonly Vector3 _bellows;
    private readonly Digger.Tool _hammer = new("hammer", false, 100);
    private readonly Node3D _tongs = new();
    private readonly MeshInstance3D _piece = new() { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = Cavern.Both };
    private readonly ShaderMaterial _hot = new() { Shader = GD.Load<Shader>("res://shaders/hot_metal.gdshader") };
    private Blank? _blank;
    private Goal _goal;
    private bool _held, _yields;
    private float _swing = 1, _phase, _length;

    /// <summary>How straight they look at something here that they can reach, 0 to 1.</summary>
    public float Aim { get; private set; }
    public string Hint { get; private set; } = "";
    /// <summary>The left button belongs to the bellows or the hammer.</summary>
    public bool Busy => _blank is { } b && !_yields && (_goal == Goal.Bellows && b.At == Blank.Spot.Fire || _goal == Goal.Anvil && b.At == Blank.Spot.Anvil) || Holds;
    /// <summary>Somebody carries hot metal.</summary>
    public bool Holds => _blank?.At == Blank.Spot.Hand;
    /// <summary>Somebody works here, so the smith makes room.</summary>
    public bool Taken => _blank != null && _explorer.GlobalPosition.DistanceTo(_fire.Origin) < Leash;

    public Action Ask { get; set; } = () => { };
    public Action<string, float> Say { get; set; } = (_, _) => { };
    /// <summary>A hammer landed: where, and which way the sparks go.</summary>
    public Action<Vector3, Vector3> Struck { get; set; } = (_, _) => { };
    /// <summary>A new tool is in somebody's hand.</summary>
    public Action<Craft> Taking { get; set; } = _ => { };

    public Forge(Homes homes, Skills skills, Gear gear, Explorer explorer)
    {
        (_homes, _skills, _gear, _explorer) = (homes, skills, gear, explorer);
        var (_, inside, at) = homes.All.First(h => h.Model == "Smithy");
        _house = at;
        var (hearth, bellows, anvil) = (inside.Furniture["Hearth_1"], inside.Furniture["Bellows_1"], inside.Furniture["Anvil_1"]);
        _fire = at * hearth.At * new Transform3D(new Basis(Vector3.Up, 0.5f), hearth.What.Uses.First(u => u.Kind == "fire").At + new Vector3(0, -0.02f, 0.08f));
        _bellows = at * bellows.At * new Vector3(0, bellows.What.Size.Y, -bellows.What.Size.Z * 0.1f);
        _anvil = at * anvil.At * new Transform3D(Basis.Identity, new Vector3(0, anvil.What.Size.Y, 0));
    }

    public override void _Ready()
    {
        AddChild(_piece);
        _piece.MaterialOverride = _hot;
        _explorer.AddChild(_hammer);
        _hammer.Dress(Metal.Iron);
        var tongs = GD.Load<PackedScene>("res://tools/tongs.glb").Instantiate<Node3D>();
        foreach (var mesh in tongs.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>()) (mesh.CastShadow, mesh.Layers) = (GeometryInstance3D.ShadowCastingSetting.Off, Cavern.Both);
        // They lie along X in their file, with the jaws at +X; here these point away from the eye.
        tongs.Transform = new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Zero);
        _tongs.AddChild(tongs);
        _tongs.Position = new Vector3(0.24f, -0.27f, -0.55f);
        _tongs.RotationDegrees = new Vector3(6, 10, 0);
        _tongs.Visible = false;
        _explorer.AddChild(_tongs);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) _held = button.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured;
    }

    /// <summary>A place to stand and somewhere to look, for tests: at the fire, the bellows or the anvil.</summary>
    public (Vector3 Feet, Vector3 Look) Stance(string place) => place switch
    {
        "bellows" => (_house * new Vector3(2.5f, 0.02f, -2.45f), _bellows),
        "anvil" => (_house * new Vector3(-0.35f, 0.02f, -0.35f), _anvil.Origin),
        _ => (_house * new Vector3(1.3f, 0.02f, 0.75f), _fire.Origin),
    };

    /// <summary>Finds out what they look at. Before anybody else decides who gets the keys.</summary>
    public void Look(bool able)
    {
        (_goal, Aim) = (Goal.None, 0);
        if (!able) { _held = false; return; }
        Vector3 eye = _explorer.GlobalPosition, look = -_explorer.GlobalBasis.Z;
        if (eye.DistanceTo(_fire.Origin) > 6 || _homes.LightAt(eye) == null) return;
        foreach (var (goal, at) in new[] { (Goal.Fire, _fire.Origin), (Goal.Bellows, _bellows), (Goal.Anvil, _anvil.Origin) })
        {
            var to = at - eye;
            float straight = to.Normalized().Dot(look);
            if (to.Length() < Reach && straight > Math.Max(Straight, Aim)) (_goal, Aim) = (goal, straight);
        }
    }

    /// <param name="yields">Whether somebody else gets the keys: the smith stands there.</param>
    public void Work(float delta, bool yields)
    {
        _yields = yields;
        float before = _swing;
        bool pumping = false, strikes = false;
        if (_blank is { } blank)
        {
            // Whoever walks off with it leaves the tongs behind.
            if (Holds && !Taken) blank.At = Blank.Spot.Fire;
            pumping = _held && !yields && _goal == Goal.Bellows && blank.At == Blank.Spot.Fire;
            strikes = !yields && _goal == Goal.Anvil && blank.At == Blank.Spot.Anvil;
            _swing = Math.Min(_swing + delta / SwingTime, 1);
            if (strikes && _held && blank.Soft && _swing >= 1) _swing = before = 0;
            blank.Pass(delta, pumping);
            if (pumping) Pump(delta);
            if (before < Digger.Tool.HitAt && _swing >= Digger.Tool.HitAt && blank.At == Blank.Spot.Anvil) Hit(blank);
        }
        _hammer.Pose(strikes, _swing, delta);
        Pose();
        Hint = yields ? "" : Says();
    }

    private void Pump(float delta)
    {
        float before = _phase;
        _phase += delta * Pumps;
        _homes.Pump(_house, 0.5f - 0.5f * MathF.Cos(_phase));
        if ((int)(before / MathF.Tau) == (int)(_phase / MathF.Tau)) return;
        Sounds.Play(this, "bellows", _bellows, -4);
        Struck(_fire.Origin, Vector3.Zero);
    }

    private void Hit(Blank blank)
    {
        if (!blank.Soft) return;
        var look = -_explorer.GlobalBasis.Z;
        Struck(_anvil.Origin + Vector3.Up * 0.03f, new Vector3(look.X, 0, look.Z).Normalized());
        Sounds.Play(this, "anvil_hit", _anvil.Origin);
        _explorer.Shake(0.014f);
        if (!blank.Hit()) { Shape(); return; }
        var made = new Made(blank.Craft, blank.Metal, _skills.Of(blank.Metal));
        _blank = null;
        bool better = _gear.Add(made);
        Say($"You made {Gear.A(made.Name)}{(better ? "" : ". It is in your pack")}", 5);
        _skills.Forged(made.Craft, made.Metal);
        if (better) Taking(made.Craft);
    }

    private string Says()
    {
        if (_goal == Goal.None) return Holds ? "Lay it on the anvil" : "";
        if (_blank is not { } blank) return _goal == Goal.Fire ? "E   make a tool" : "";
        string state = $"{char.ToUpperInvariant(blank.Name[0])}{blank.Name[1..]}   {blank.Blows} of {blank.Needed}", hot = blank.Heat > 0.85f ? "bright hot" : blank.Soft ? "glowing" : "too cold to forge";
        return (_goal, blank.At) switch
        {
            (Goal.Fire, Blank.Spot.Fire) => $"{state}   {hot}\n{(blank.Soft ? "E   take it to the anvil" : "Work the bellows until it glows")}",
            (Goal.Bellows, Blank.Spot.Fire) => $"{state}   {hot}\nhold the left button to pump",
            (Goal.Fire, Blank.Spot.Hand) => "E   put it back into the fire",
            (Goal.Anvil, Blank.Spot.Hand) => "E   lay it on the anvil",
            (Goal.Anvil, Blank.Spot.Anvil) => $"{state}   {hot}\n{(blank.Soft ? "hold the left button to hammer" : "E   take it back to the fire")}",
            _ => "",
        };
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for the forge.</returns>
    public bool Use()
    {
        if (_yields || _goal is Goal.None or Goal.Bellows) return false;
        if (_blank is not { } blank)
        {
            if (_goal != Goal.Fire) return false;
            Ask();
            return true;
        }
        var here = _goal == Goal.Fire ? Blank.Spot.Fire : Blank.Spot.Anvil;
        if (blank.At == Blank.Spot.Hand) blank.At = here;
        else if (blank.At != here) return false;
        else if (here == Blank.Spot.Fire && !blank.Soft) Say("It has to glow first. Work the bellows", 3);
        else blank.At = Blank.Spot.Hand;
        return true;
    }

    /// <summary>Puts ore into the fire. Whoever calls this takes it from somebody.</summary>
    public void Begin(Craft craft, Metal metal)
    {
        _blank = new Blank(craft, metal);
        Shape();
    }

    /// <summary>For tests: blows on it for some seconds, then hits it on the anvil.</summary>
    public void Try(float seconds, int blows)
    {
        if (_blank is not { } blank) return;
        (blank.At, _) = (Blank.Spot.Fire, 0);
        blank.Pass(seconds, true);
        blank.At = Blank.Spot.Anvil;
        for (int i = 0; i < blows; i++) blank.Hit();
        // Cold, it stays as it is.
        blank.Pass(100, false);
        Shape();
    }

    // ---------------------------------------------------------------- looks

    private void Pose()
    {
        _tongs.Visible = Holds;
        _piece.Visible = _blank != null;
        if (_blank is not { } blank) return;
        _hot.SetShaderParameter("heat", blank.Heat);
        _piece.GlobalTransform = blank.At switch
        {
            Blank.Spot.Fire => _fire,
            Blank.Spot.Anvil => _anvil,
            _ => _tongs.GlobalTransform * new Transform3D(new Basis(Vector3.Up, MathF.PI / 2), new Vector3(0, 0, -0.24f - _length / 2)) // by one end,
        };
    }

    /// <summary>From a bar to the head of a tool, blow by blow: slices along X, each with its own width, height and place.</summary>
    private void Shape()
    {
        if (_blank is not { } blank) return;
        const int Slices = 12;
        float done = blank.Shape, length = Mathf.Lerp(0.17f, blank.Craft switch { Craft.Pickaxe => 0.44f, Craft.Axe => 0.18f, _ => 0.27f }, done);
        (float Wide, float High, float Up) At(float t) => blank.Craft switch // t from -1 to 1
        {
            Craft.Pickaxe => (Mathf.Lerp(0.026f, 0.004f, MathF.Abs(t)), Mathf.Lerp(0.020f, 0.005f, MathF.Abs(t)), 0.05f * (1 - t * t)),
            Craft.Axe => (Mathf.Lerp(0.030f, 0.075f, Mathf.SmoothStep(-0.2f, 1, t)), Mathf.Lerp(0.022f, 0.002f, Mathf.SmoothStep(-0.4f, 1, t)), 0),
            _ => (t > 0.4f ? Mathf.Lerp(0.09f, 0.05f, (t - 0.4f) / 0.6f) : t < -0.7f ? 0.03f : 0.09f, t < -0.7f ? 0.016f : 0.005f, 0),
        };
        var ring = new Vector3[Slices + 1][];
        for (int i = 0; i <= Slices; i++)
        {
            float t = i * 2f / Slices - 1;
            var (wide, high, up) = At(t);
            // Hammer marks: no two slices are quite alike.
            float dent = 1 + 0.08f * done * (1 - done) * 4 * (Noise.Random(i, blank.Blows, 3) - 0.5f);
            (wide, high, up) = (Mathf.Lerp(0.026f, wide, done) * dent, Mathf.Lerp(0.024f, high, done) / dent, up * done);
            float x = t * length / 2, y = up + 0.024f * (1 - done) + 0.012f * done;
            ring[i] = [new(x, y - high, -wide), new(x, y + high, -wide), new(x, y + high, wide), new(x, y - high, wide)];
        }
        _length = length;
        var made = new SurfaceTool();
        made.Begin(Mesh.PrimitiveType.Triangles);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            made.SetNormal((c - a).Cross(b - a).Normalized());
            foreach (var p in new[] { a, b, c, a, c, d }) made.AddVertex(p);
        }
        for (int i = 0; i < Slices; i++) for (int k = 0; k < 4; k++) Face(ring[i][k], ring[i][(k + 1) % 4], ring[i + 1][(k + 1) % 4], ring[i + 1][k]);
        Face(ring[0][3], ring[0][2], ring[0][1], ring[0][0]);
        Face(ring[Slices][0], ring[Slices][1], ring[Slices][2], ring[Slices][3]);
        _piece.Mesh = made.Commit();
        _hot.SetShaderParameter("metal_colour", Smithy.Shine(blank.Metal).Colour);
        _hot.SetShaderParameter("half_length", length / 2);
    }

    // ---------------------------------------------------------------- saving

    public SaveGame.Forging? Store() => _blank?.Store();

    public void Restore(SaveGame.Forging? saved)
    {
        _blank = Blank.Restore(saved);
        Shape();
    }
}
