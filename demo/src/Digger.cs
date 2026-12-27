using Godot;

namespace BadVeggies.World;

/// <summary>
/// The spade and the pickaxe. With the spade out, the left button digs, the right one heaps up and the middle one makes
/// level ground at the height of your feet. The pickaxe comes to hand by itself when you look at ore.
/// </summary>
public sealed partial class Digger(Island island, Settlement village, Planting planting, Landmarks landmarks, Miner miner, Lumber lumber, Explorer explorer) : Node3D
{
    private const float Reach = 4.2f, SwingTime = 0.42f;
    private readonly Tool _spade = new("shovel", true, 0.52f), _pick = new("pickaxe", false, 100);
    private readonly ImmediateMesh _ring = new();
    private readonly MeshInstance3D _mark = new();
    private readonly StandardMaterial3D _ink = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = true };
    private Job? _job;
    private bool _held;
    private float _swing = 1, _look, _level, _complain;
    private Vector3? _ground;
    private Miner.Spot? _ore;
    private Caves.Spot? _wall;
    private string _complaint = "";

    public Gear Gear { get; init; } = new();
    /// <summary>Holds a tool up for a moment, to look at it.</summary>
    public void Show(Craft craft) => (craft == Craft.Spade ? _spade : _pick).Shown = Tool.Proud;

    /// <summary>Whether the spade is out.</summary>
    public bool Out { get; set; }
    /// <summary>Whether the hands are full, so that nobody chops or picks.</summary>
    public bool Busy => Out || _ore != null || _wall?.Ore != null;
    /// <summary>Caves, whose walls can be mined.</summary>
    public Caves? Caves { get; set; }
    public string Hint { get; private set; } = "";
    /// <summary>Everybody who has to know that the ground changed.</summary>
    public Action<Change> Reshaped { get; set; } = _ => { };

    public override void _Ready()
    {
        explorer.AddChild(_spade);
        explorer.AddChild(_pick);
        _spade.Dress(Gear[Craft.Spade]);
        _pick.Dress(Gear[Craft.Pickaxe]);
        Gear.Changed += craft => { if (craft == Craft.Spade) _spade.Dress(Gear[craft]); else if (craft == Craft.Pickaxe) _pick.Dress(Gear[craft]); };
        (_mark.Mesh, _mark.MaterialOverride, _mark.CastShadow) = (_ring, _ink, GeometryInstance3D.ShadowCastingSetting.Off);
        AddChild(_mark);
        miner.Sink = (at, to) => { for (int i = 0; i < 4 && island.HeightAt(at.X, at.Z) > to + 0.2f; i++) if (Work(Job.Dig, at.X, at.Z, 0) == null) break; };
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventMouseButton button) return;
        Job? job = button.ButtonIndex switch { MouseButton.Left => Job.Dig, MouseButton.Right => Job.Raise, MouseButton.Middle => Job.Flatten, _ => null };
        if (job == null) return;
        if (button.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured) Press(job);
        else if (job == _job) Press(null);
    }

    /// <summary>A button goes down, or up again if null.</summary>
    public void Press(Job? job)
    {
        _held = job != null;
        if (job != null) (_job, _level) = (job, island.HeightAt(explorer.Feet.X, explorer.Feet.Z));
    }

    /// <summary>Puts everything away.</summary>
    public void Rest(float delta)
    {
        (_ore, _wall, _ground, _held, Hint, _mark.Visible) = (null, null, null, false, "", false);
        _complain = 0;
        _spade.Pose(false, 1, delta);
        _pick.Pose(false, 1, delta);
    }

    public void Aim(float delta)
    {
        if ((_look -= delta) > 0) return;
        _look = 0.05f;
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        _ground = GroundAlong(eye, look, Reach);
        _wall = Caves?.Aim(eye, look, Reach - 0.6f);
        _ore = miner.Aim(eye, look, Reach - 0.4f) is { } ore && (_ground is not { } g || eye.DistanceTo(g) > ore.Away) ? ore : null;
    }

    public void Work(float delta)
    {
        _complain -= delta;
        // Under the ground there is no use for a spade.
        bool rock = _wall is { } w && (w.Ore != null || Out), below = Caves?.Inside != null, ore = _ore != null || rock, able = ore ? _job == Job.Dig : Out && _ground != null;
        float before = _swing;
        _swing = Math.Min(_swing + delta / (SwingTime * Gear.Pace(ore || Out && below ? Craft.Pickaxe : Craft.Spade)), 1);
        if (_held && able && _swing >= 1) _swing = before = 0;
        if (before < Tool.HitAt && _swing >= Tool.HitAt)
        {
            _look = 0;
            Aim(0);
            if (_ore is { } spot) { if (_job == Job.Dig) miner.Strike(spot); }
            else if (_wall is { } wall && (wall.Ore != null || Out))
            {
                if (_job != Job.Dig) { }
                else if (Caves!.Strike(wall, -explorer.GlobalBasis.Z)) explorer.Shake(0.02f);
                else (_complaint, _complain) = ("This rock is too hard. It keeps the way in open", 1.6f);
            }
            else if (Out && _ground is { } at && _job is { } job)
            {
                if (Work(job, at.X, at.Z, _level, Gear.Scoop) == null) (_complaint, _complain) = (Why(job, at), 1.6f);
                else explorer.Shake(0.012f);
            }
        }
        _pick.Pose(ore || Out && below, _swing, delta);
        _spade.Pose(Out && !ore && !below, _swing, delta);
        Mark(Out && !ore ? _ground : null);
        Hint = below && _ore == null ? _complain > 0 ? _complaint : _wall?.Ore is { } vein ? $"{char.ToUpperInvariant(vein.Mineral[0])}{vein.Mineral[1..]} ore   click to mine" : Out ? "left mine the rock   Q put away" : "" : _ore is { } o ? $"{char.ToUpperInvariant(o.Lode.Mineral[0])}{o.Lode.Mineral[1..]} ore   {(miner.Progress(o) is (> 0 and var hits, var all) ? $"{hits} of {all}" : "click to mine")}"
            : !Out ? "" : _complain > 0 ? _complaint : "left dig   right raise   middle level   Q put away";
    }

    /// <summary>One stroke, wherever and whoever it comes from.</summary>
    public Change? Work(Job job, float x, float z, float level, float strength = 1)
    {
        if (island.Works!.Work(job, x, z, level, Room(x, z), strength) is not { } change) return null;
        var at = new Vector3(x, island.HeightAt(x, z) + 0.1f, z);
        Bits.Burst(this, at, job == Job.Flatten ? 8 : 14, new Color(0.17f, 0.11f, 0.065f), 0.09f, 0.5f, Vector3.Up, 2.6f, 0.9f, 9.8f);
        Reshaped(change);
        return change;
    }

    /// <summary>Where the ground may be worked. Whatever stands on it keeps the piece it stands on.</summary>
    private Func<float, float, (float, float)> Room(float x, float z)
    {
        var solid = new List<Vector3>(); // x, z, radius
        foreach (var tree in planting.Around(new Vector3(x, 0, z), 9)) if (!tree.Bush) solid.Add(new Vector3(tree.Transform.Origin.X, tree.Transform.Origin.Z, (tree.Species.Chopped?.Radius ?? 0.3f) * tree.Transform.Basis.Scale.Y + 0.35f));
        solid.AddRange(lumber.Upright());
        foreach (var rock in landmarks.Around(x, z, 4)) solid.Add(new Vector3(rock.At.Origin.X, rock.At.Origin.Z, rock.Radius - 0.3f));
        var ore = miner.Feet(x, z, 3).ToList();
        return (px, pz) =>
        {
            float free = 1 - Noise.Smooth(0.02f, 0.12f, village.Cleared(px, pz)), first = island.Wild.HeightAt(px, pz), water = Water(px, pz), lowest = float.MinValue;
            if (first < -1.4f || Caves?.Keeps(px, pz) == true) return (0, lowest);
            // Rivers and lakes stay where they are, and next to them nobody gets below their water.
            if (water > 0.04f) { if (first < island.Waterways.LevelAt(px, pz)) return (0, lowest); lowest = water + 0.15f; }
            // Ore keeps what it rests on until it is mined.
            foreach (var f in ore) lowest = Math.Max(lowest, f.Y + 0.25f - Math.Max(new Vector2(f.X - px, f.Z - pz).Length() - 0.8f, 0) * 1.3f);
            foreach (var s in solid) free *= Noise.Smooth(s.Z, s.Z + 0.7f, new Vector2(s.X - px, s.Y - pz).Length());
            return (free, lowest);
        };
    }

    /// <summary>The highest river or lake within a few steps.</summary>
    private float Water(float x, float z)
    {
        float level = island.Waterways.LevelAt(x, z);
        for (int k = 0; k < 8; k++) level = Math.Max(level, island.Waterways.LevelAt(x + MathF.Cos(k * MathF.Tau / 8) * 5, z + MathF.Sin(k * MathF.Tau / 8) * 5));
        return level;
    }

    private string Why(Job job, Vector3 at)
    {
        float first = island.Wild.HeightAt(at.X, at.Z), water = Water(at.X, at.Z), by = island.Works!.At(at.X, at.Z);
        if (village.Cleared(at.X, at.Z) > 0.05f) return "This ground belongs to Lipowo";
        if (first < -1.4f) return "Too deep under water";
        if (Caves?.Keeps(at.X, at.Z) == true) return "There is a cave right below. It would fall in";
        if (water > 0.04f && (first < water || job == Job.Dig && at.Y < water + 0.3f)) return "The water would only fill it again";
        if (Room(at.X, at.Z)(at.X, at.Z).Item1 < 0.2f) return landmarks.Around(at.X, at.Z, 0).Any() ? "This rock isn't going anywhere" : "Roots hold the ground. Chop the tree first";
        if (job == Job.Dig && miner.Feet(at.X, at.Z, 0).Any(f => new Vector2(f.X - at.X, f.Z - at.Z).Length() < 1.2f && at.Y < f.Y + 0.5f)) return "The ore rests on this. Mine it first";
        if (job == Job.Dig && by < 0.4f - Earthworks.Deepest) return "Bedrock. Too hard to dig";
        if (job == Job.Raise && by > Earthworks.Highest - 0.4f) return "It won't heap up any higher";
        return job == Job.Flatten ? "Level" : job == Job.Dig ? "The walls would fall in. Make it wider" : "It slides off. Make it wider";
    }

    private Vector3? GroundAlong(Vector3 eye, Vector3 look, float reach)
    {
        float Above(float t) => eye + look * t is var p ? p.Y - island.HeightAt(p.X, p.Z) : 0;
        if (Above(0) < 0 || Caves?.Inside != null || Caves?.InHole(eye.X + look.X, eye.Z + look.Z) == true) return null;
        for (float t = 0.1f; t <= reach; t += 0.1f)
        {
            if (Above(t) > 0) continue;
            float near = t - 0.1f, far = t;
            for (int i = 0; i < 7; i++) if (Above((near + far) / 2) > 0) near = (near + far) / 2; else far = (near + far) / 2;
            return eye + look * far;
        }
        return null;
    }

    /// <summary>A ring on the ground around what one stroke would reach.</summary>
    private void Mark(Vector3? at)
    {
        _mark.Visible = at != null;
        if (at is not { } middle) return;
        _ink.AlbedoColor = _complain > 0 ? new Color(1, 0.35f, 0.2f, 0.55f) : new Color(1, 0.95f, 0.8f, 0.35f);
        float radius = Earthworks.Radius(_held && _job is { } job ? job : Job.Dig) * 0.8f;
        _ring.ClearSurfaces();
        _ring.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for (int k = 0; k <= 40; k++)
            foreach (float r in new[] { radius - 0.035f, radius })
            {
                var p = middle + new Vector3(MathF.Cos(k * MathF.Tau / 40), 0, MathF.Sin(k * MathF.Tau / 40)) * r;
                _ring.SurfaceAddVertex(p with { Y = island.HeightAt(p.X, p.Z) + 0.05f });
            }
        _ring.SurfaceEnd();
    }

    /// <summary>Something in the hand, shown while there is use for it.</summary>
    private sealed partial class Tool(string name, bool thrust, float edge) : Node3D
    {
        /// <summary>The moment in a swing, 0 to 1, when it lands.</summary>
        public const float HitAt = 0.5f, Proud = 2.6f;
        private readonly List<MeshInstance3D> _meshes = [];
        private float _raised;
        /// <summary>Seconds left that it is held up to be looked at.</summary>
        public float Shown { get; set; }

        /// <summary>Gives it a head of another metal.</summary>
        public void Dress(Metal metal)
        {
            foreach (var mesh in _meshes) if (mesh.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D own) mesh.MaterialOverride = Smithy.Skin(own, metal, edge);
        }

        public override void _Ready()
        {
            var root = GD.Load<PackedScene>($"res://tools/{name}.glb").Instantiate<Node3D>();
            foreach (var mesh in root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
            {
                (mesh.CastShadow, mesh.Layers) = (GeometryInstance3D.ShadowCastingSetting.Off, Cavern.Both);
                _meshes.Add(mesh);
            }
            // It lies along X in its file, with the business end at +X; here that end points away from the eye.
            root.Transform = thrust ? new Transform3D(new Basis(new Vector3(0, 0, -1), new Vector3(0, 1, 0), new Vector3(1, 0, 0)), Vector3.Zero)
                : new Transform3D(new Basis(new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(0, 0, -1)), Vector3.Zero);
            AddChild(root);
            Visible = false;
        }

        public void Pose(bool ready, float swing, float delta)
        {
            Shown = Math.Max(Shown - delta, 0);
            _raised = Mathf.MoveToward(_raised, ready || Shown > 0 ? 1 : 0, delta * 5);
            Visible = _raised > 0;
            float back = Mathf.SmoothStep(0, 0.3f, swing) - Mathf.SmoothStep(0.3f, HitAt, swing), through = Mathf.SmoothStep(0.3f, HitAt, swing) - Mathf.SmoothStep(HitAt + 0.08f, 1, swing), down = 0.6f * (1 - _raised);
            if (thrust)
            {
                Position = new Vector3(0.34f - 0.14f * through, -0.38f - down + 0.12f * back - 0.06f * through, -0.60f + 0.10f * back - 0.36f * through);
                RotationDegrees = new Vector3(2 + 6 * back - 40 * through, 16 - 6 * through, -10);
            }
            else
            {
                Position = new Vector3(0.32f - 0.20f * through, -0.30f - down + 0.16f * back - 0.02f * through, -0.66f + 0.10f * back - 0.18f * through);
                RotationDegrees = new Vector3(-12 + 46 * back - 58 * through, 8 + 6 * through, -10 + 10 * through);
            }
        }
    }
}
