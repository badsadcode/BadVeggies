using Godot;

namespace BadVeggies.World;

/// <summary>
/// Chopping: finds the tree in front of the axe, swaps it for its pieces at the first hit, lets it fall away from the
/// player and splits it into logs. Untouched trees cost nothing; they stay instances in a <see cref="PlantField"/>.
/// </summary>
public sealed partial class Lumber(Island island, Planting planting, Pickings pickings, IReadOnlyList<PlantField> fields, Explorer explorer, Texture2D heights) : Node3D
{
    private const float Reach = 3, SwingTime = 0.5f, Gravity = 9.8f;

    private readonly List<Tree> _trees = [];
    private readonly List<Log> _rolling = [], _logs = [];
    private readonly List<(MeshInstance3D Node, Vector3 Root, float Radius, (int I, int J) Spot, Vector3 Fell)> _stumps = [];
    private readonly Axe _axe = new();
    private object? _target; // a Standing that nobody touched yet, or a Tree
    private bool _swinging;
    private float _swing = 1, _look;

    public Gear Gear { get; init; } = new();
    /// <summary>Holds the axe up for a moment, to look at it.</summary>
    public void Show() => _axe.Shown = 2.6f;
    /// <summary>Blows that fell a tree with this axe.</summary>
    private int Needed(Tree tree) => Gear.ToFell(tree.Needed);

    /// <summary>What the axe could do right now, for the screen.</summary>
    public string Hint { get; private set; } = "";

    public override void _Ready()
    {
        explorer.AddChild(_axe);
        _axe.Dress(Gear[Craft.Axe]);
        Gear.Changed += craft => { if (craft == Craft.Axe) _axe.Dress(Gear[craft]); };
        // Draw one of everything behind the loading screen, or the first hit would wait for its shaders.
        var ahead = new Transform3D(Basis.Identity, explorer.GlobalPosition - explorer.GlobalBasis.Z * 40);
        foreach (var species in planting.TreeSpecies.Where(s => s.Chopped != null).DistinctBy(s => ((BaseMaterial3D)s.Chopped!.Top.Mesh.SurfaceGetMaterial(0)).CullMode))
        {
            var sample = Add(new Standing(species, ahead, default, false), species.Chopped!.Top, ahead, 1000);
            GetTree().CreateTimer(1).Timeout += sample.QueueFree;
        }
        Burst(ahead.Origin, 4, Colors.White, 0.1f, 1, Vector3.Up, 1, 0.5f, 1);
        _axe.Pose(true, 0, 0.1f);
        GetTree().CreateTimer(1).Timeout += () => _axe.Visible = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // The click that captures the mouse is not a swing.
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) _swinging = button.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured;
    }

    /// <summary>The button is up again, even if nobody told us.</summary>
    public void LetGo() => _swinging = false;

    /// <summary>An axe to look at, along Y.</summary>
    public static Node3D Model(Metal metal)
    {
        var axe = new Axe();
        axe.Dress(metal);
        axe.Ready += axe.Show;
        return axe;
    }

    /// <summary>Aims and swings. Not needed for trees that are already on their way down.</summary>
    /// <param name="busy">The hands hold something else.</param>
    public void Work(float delta, bool busy = false)
    {
        if (busy && _swing >= 1) { (_target, Hint, _look) = (null, "", 0); _axe.Pose(false, 1, delta); return; }
        if ((_look -= delta) <= 0) { _target = Aim(); _look = 0.08f; }
        float before = _swing;
        _swing = Math.Min(_swing + delta / (SwingTime * Gear.Pace(Craft.Axe)), 1);
        if (_swinging && _swing >= 1 && _target != null) _swing = before = 0;
        if (before < Axe.HitAt && _swing >= Axe.HitAt && (_target = Aim()) != null) _target = Strike(_target, -explorer.GlobalBasis.Z);
        _axe.Pose(_target != null || _swing < 1, _swing, delta);
        Hint = _target switch
        {
            Standing s => $"{Name(s)}   click to chop",
            Tree { State: State.Standing } t => $"{Name(t.Plant)}   {t.Hits} of {Math.Max(Needed(t), t.Hits)}",
            Tree t => $"{Name(t.Plant)}   chop into logs   {t.Hits} of {Math.Max(Gear.ToSplit, t.Hits)}",
            _ => "",
        };

        static string Name(Standing s)
        {
            string name = s.Species.Name.Replace('_', ' ');
            if (name.Length > 2 && name[^2] == ' ') name = name[..^2];
            return char.ToUpperInvariant(name[0]) + name[1..];
        }
    }

    private object? Aim()
    {
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        object? best = null;
        float nearest = float.MaxValue;
        // The widest trunk on the island is 4 m from bark to bark at the biggest scale.
        foreach (var plant in planting.Around(eye, Reach + 6))
            if (plant.Species.Chopped is { } parts) Try(plant, plant.Transform * parts.Cut, plant.Transform * parts.Cut + Vector3.Up * 3, parts.Radius * plant.Transform.Basis.Scale.Y);
        foreach (var tree in _trees)
            if (tree.State is State.Standing or State.Down && tree.Top.GlobalPosition.DistanceSquaredTo(eye) < 10000)
                Try(tree, tree.Top.Transform * tree.Parts.Cut, tree.State == State.Down ? tree.Top.Transform * tree.Tip : tree.Middle + Vector3.Up * 3, tree.Radius, tree.State == State.Down ? Reach + 1 : Reach); // falling took it a step away
        return best;

        // Close enough to hit, and roughly looked at.
        void Try(object what, Vector3 from, Vector3 to, float radius, float reach = Reach)
        {
            var on = Geometry3D.GetClosestPointsBetweenSegments(from, to, eye, eye + look * (reach + radius));
            float away = eye.DistanceTo(Geometry3D.GetClosestPointToSegment(eye, from, to)) - radius;
            if (away > reach || away > nearest || on[0].DistanceTo(on[1]) > radius + 0.35f) return;
            (nearest, best) = (away, what);
        }
    }

    /// <summary>One blow.</summary>
    /// <param name="direction">Where the axe is going, which is where the tree will fall.</param>
    public Tree Strike(object target, Vector3 direction)
    {
        var tree = target as Tree ?? Touch((Standing)target);
        tree.Hits++;
        explorer.Shake(0.02f);
        direction = (direction with { Y = 0 }).Normalized();
        if (tree.State == State.Standing)
        {
            if (tree.Hits == 1) tree.Direction = direction;
            Chips(tree.Middle - tree.Direction * tree.Radius, -tree.Direction);
            float done = Math.Min(tree.Hits / (float)Needed(tree), 1);
            tree.Notch(Notch(tree.Direction, tree.Radius, done));
            tree.Tremble = 1;
            if (tree.Hits >= Needed(tree)) (tree.State, tree.Hits, tree.Speed) = (State.Falling, 0, 0.1f);
        }
        else if (tree.State == State.Down)
        {
            Chips(explorer.GlobalPosition - explorer.GlobalBasis.Z * Reach * 0.8f, Vector3.Up);
            if (tree.Hits >= Gear.ToSplit) Split(tree);
        }
        return tree;
    }

    /// <summary>Takes the tree out of the forest and puts its pieces there. Nothing visible changes.</summary>
    public Tree Touch(Standing plant)
    {
        planting.Fell(plant, fields);
        var tree = new Tree(plant, Show(plant.Species.Chopped!.Stump, 260), Show(plant.Species.Chopped.Top, 1200));
        if (tree.Parts.Leaves != null)
        {
            tree.Set("crown", plant.Species.Width * tree.Scale * 0.5f);
            tree.Set("height_map", heights);
            if (tree.Parts.Logs.Count <= 6) // one trunk
            {
                var last = tree.Parts.Logs[^1];
                var up = plant.Transform.Basis * (last.Place * new Vector3(0, last.Length / 2, 0) - tree.Parts.Cut);
                tree.Set("lean", new Vector2(up.X, up.Z) / up.Y);
            }
            tree.Set("world_width", Island.Width);
        }
        _trees.Add(tree);
        return tree;

        MeshInstance3D Show(TreePiece piece, float range) => Add(plant, piece, plant.Transform * piece.Place, range);
    }

    private MeshInstance3D Add(Standing plant, TreePiece piece, Transform3D at, float range)
    {
        var node = new MeshInstance3D { Mesh = piece.Mesh, MaterialOverride = PlantLibrary.PieceMaterial(piece.Mesh, plant, piece, pickings[plant.Transform.Origin]), VisibilityRangeEnd = range, VisibilityRangeEndMargin = range * 0.05f, Transform = at };
        AddChild(node);
        return node;
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (var tree in _trees)
        {
            if (tree.State is State.Standing or State.Falling) Fall(tree, (float)delta);
            tree.Swing(tree.State == State.Falling, (float)delta);
        }
        for (int i = _rolling.Count - 1; i >= 0; i--) if (_rolling[i].Drop(FloorAt, (float)delta)) _rolling.RemoveAt(i);
        if (_put is { Landed: true })
        {
            Sounds.Play(this, "log_thud", _put.Node.Position, -2);
            _put = null;
        }
    }

    private void Fall(Tree tree, float delta)
    {
        if (tree.State == State.Standing)
        {
            if (tree.Tremble < 0.01f) return;
            tree.Tremble *= MathF.Exp(-5 * delta);
            tree.Tilt(MathF.Sin(tree.Tremble * 25) * tree.Tremble * 0.006f);
            return;
        }
        // A rod standing on its end, tipping over the far edge of the stump.
        tree.Speed += 1.5f * Gravity / tree.Length * MathF.Sin(Math.Max(tree.Angle, 0.03f)) * delta;
        float next = tree.Angle + tree.Speed * delta;
        tree.Tilt(next);
        Settle(tree, next);
        if (!Touches(tree) && next < 2.4f) return;

        float weight = Math.Min(tree.Length * tree.Trunk / 8, 1), hit = tree.Speed;
        if (!tree.Landed)
        {
            tree.Landed = true;
            float distance = explorer.GlobalPosition.DistanceTo(tree.Top.Transform * tree.Tip * 0.5f + tree.Middle * 0.5f);
            explorer.Shake(0.25f * weight * Math.Clamp(1.5f - distance / 80, 0, 1));
            Dust(tree);
        }
        // Branches spring back a little, then it lies still.
        if (hit > 0.25f) { tree.Tilt(tree.Angle - tree.Speed * delta); tree.Speed = -hit * 0.16f; }
        else tree.State = State.Down;
    }

    /// <summary>The more it lies, the less the wind can do.</summary>
    private static void Settle(Tree tree, float angle)
    {
        tree.Set("wind_strength", Math.Clamp(1 - angle, 0.12f, 1));
        tree.Set("lying", Mathf.SmoothStep(0.15f, 0.9f, angle));
    }

    /// <summary>Has any part of the falling trunk, or the crown around it, reached the ground?</summary>
    private bool Touches(Tree tree)
    {
        if (tree.Speed <= 0) return false;
        for (int i = 2; i <= 10; i++)
        {
            float along = i / 10f, thick = tree.Trunk * (1 - 0.8f * along);
            var p = tree.Top.Transform * tree.Parts.Cut.Lerp(tree.Tip, along);
            // Leaves give way, but not completely.
            float crown = tree.Parts.Leaves == null || along < 0.45f ? 0 : Math.Min(tree.Plant.Species.Width * tree.Scale * 0.13f, 1.6f) * MathF.Sin(MathF.PI * Math.Min(along, 0.9f));
            if (p.Y < Floor(island, p) + Math.Max(thick, crown)) return true;
        }
        return false;
    }

    /// <summary>What logs come to rest on.</summary>
    public Func<Vector3, float> FloorAt { get; set; } = p => Floor(island, p);

    /// <summary>Wood floats, just.</summary>
    public static float Floor(Island island, Vector3 p) => Math.Max(island.HeightAt(p.X, p.Z), island.WaterAt(p.X, p.Z) - 0.25f);

    private void Split(Tree tree)
    {
        tree.State = State.Gone;
        for (int k = 0; k < tree.Parts.Logs.Count; k++)
        {
            var piece = tree.Parts.Logs[k];
            // Clear of the stump, with a gap from log to log.
            var at = tree.Top.Transform * piece.Place;
            at.Origin += tree.Direction * (tree.Trunk * 0.5f + (at.Origin - tree.Middle).Length() * 0.03f);
            _rolling.Add(Lay(tree.Plant, k, at));
        }
        for (int i = 1; i <= 4; i++) Leaves(tree, i / 5f + 0.1f, 40);
        tree.Top.QueueFree();
        _trees.Remove(tree);
        _stumps.Add((tree.Stump, tree.Plant.Transform.Origin, tree.Radius, tree.Plant.Spot, tree.Direction));
    }

    private Log Lay(Standing plant, int number, Transform3D at)
    {
        var piece = plant.Species.Chopped!.Logs[number];
        float scale = plant.Transform.Basis.Scale.Y;
        var node = Add(plant, piece, at, 260);
        ((ShaderMaterial)node.MaterialOverride).SetShaderParameter("wind_strength", 0f);
        var log = new Log(node, piece.Length * scale, piece.Radius * scale, plant, number);
        _logs.Add(log);
        return log;
    }

    /// <summary>What the axe has taken out, for the shader.</summary>
    /// <param name="done">0 to 1: how far through it is.</param>
    private static Vector4 Notch(Vector3 direction, float radius, float done) => new(-direction.X, -direction.Z, radius * (0.35f + 0.65f * done), Math.Min(radius * 0.45f, 0.35f) * (0.3f + 0.7f * done));

    // ---------------------------------------------------------------- carrying

    /// <summary>Cubic metres that one person can get onto a shoulder. This is a game: a real one would stop at a tenth of that.</summary>
    private const float MostCarried = 2.2f, Handy = 2.8f;
    private Log? _aimed;
    /// <summary>Somebody let go of it, and it is still in the air.</summary>
    private Log? _put;

    /// <summary>The log on somebody's shoulder.</summary>
    public Log? Carried { get; private set; }
    public string LogHint { get; private set; } = "";

    /// <summary>"Oak log", or the name of the tree if nobody saws it.</summary>
    public static string NameOf(Standing plant)
    {
        if (Woods.Of(plant.Species.Name) is { } wood) return $"{wood.Name} log";
        string name = plant.Species.Name.Replace('_', ' ');
        if (name.Length > 2 && name[^2] == ' ') name = name[..^2];
        return $"{char.ToUpperInvariant(name[0])}{name[1..]} log";
    }

    /// <summary>Looks for a log to lift, or keeps the one that is carried on the shoulder. Every frame, after the player has moved.</summary>
    /// <param name="able">Whether the hands are free for it.</param>
    public void Carry(bool able)
    {
        if (Carried is { } log)
        {
            LogHint = "E   put the log down";
            log.Node.Transform = Shouldered(log);
            explorer.Pace = 1 - 0.5f * log.Volume / MostCarried;
            return;
        }
        explorer.Pace = 1;
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        float nearest = float.MaxValue;
        _aimed = null;
        if (able)
            foreach (var one in _logs)
            {
                if (one.Node.Position.DistanceSquaredTo(eye) > 200) continue;
                var (a, b) = one.Ends;
                float away = eye.DistanceTo(Geometry3D.GetClosestPointToSegment(eye, a, b)) - one.Radius;
                var on = Geometry3D.GetClosestPointsBetweenSegments(a, b, eye, eye + look * (Handy + one.Radius));
                if (away < Handy && away < nearest && on[0].DistanceTo(on[1]) < one.Radius + 0.35f) (nearest, _aimed) = (away, one);
            }
        LogHint = _aimed == null ? "" : _aimed.Volume > MostCarried ? $"{NameOf(_aimed.Plant)}   too thick for one person to lift" : $"{NameOf(_aimed.Plant)}   E   lift it onto your shoulder";
    }

    /// <summary>Along the way they look, beside the head.</summary>
    private Transform3D Shouldered(Log log)
    {
        var ahead = new Basis(Vector3.Up, explorer.Rotation.Y);
        var turn = ahead * new Basis(Vector3.Right, -MathF.PI / 2 + 0.05f);
        return new Transform3D(turn * Basis.FromScale(log.Node.Transform.Basis.Scale), explorer.GlobalPosition + ahead * new Vector3(log.Radius + 0.3f, -0.26f - log.Radius * 0.7f, log.Length / 2 - 0.95f));
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for a log.</returns>
    public bool Use()
    {
        if (Carried != null) { PutDown(); return true; }
        if (_aimed == null) return false;
        if (_aimed.Volume <= MostCarried) Lift(_aimed);
        return true;
    }

    public void Lift(Log log)
    {
        _rolling.Remove(log);
        Carried = log;
        _aimed = null;
    }

    public void PutDown()
    {
        if (Carried is not { } log) return;
        // Across the way, a step ahead: nobody drops it on their own feet.
        var ahead = new Basis(Vector3.Up, explorer.Rotation.Y);
        var at = new Transform3D(ahead * new Basis(Vector3.Back, MathF.PI / 2) * Basis.FromScale(log.Node.Transform.Basis.Scale), explorer.GlobalPosition + ahead * new Vector3(0, -0.6f, -1.3f - log.Radius));
        var (plant, number) = (log.Plant, log.Number);
        GiveUp();
        _rolling.Add(_put = Lay(plant, number, at));
    }

    /// <summary>The log on the shoulder goes somewhere else.</summary>
    public void GiveUp()
    {
        if (Carried is not { } log) return;
        log.Node.QueueFree();
        _logs.Remove(log);
        Carried = null;
    }

    /// <summary>Puts a log onto somebody's shoulder.</summary>
    public void Shoulder(Standing plant, int number) => Lift(Lay(plant, number, plant.Transform * plant.Species.Chopped!.Logs[number].Place));

    public IReadOnlyList<Log> Logs => _logs;

    // ---------------------------------------------------------------- saving

    public SaveGame.WoodPart Store() => new()
    {
        Trees = [.. _trees.Select(t => new SaveGame.Tree(t.Plant.Spot.Item1, t.Plant.Spot.Item2, t.State.ToString(), t.Hits, [t.Direction.X, t.Direction.Z], t.Angle, t.Speed, t.Landed))],
        Stumps = [.. _stumps.Select(s => new SaveGame.Stump(s.Spot.I, s.Spot.J, [s.Fell.X, s.Fell.Z], s.Node.Position.Y))],
        Logs = [.. _logs.Select(l => new SaveGame.Log(l.Spot.I, l.Spot.J, l.Number, Numbers.Of(l.Node.Transform), l == Carried || _rolling.Contains(l)))],
    };

    /// <summary>Once it is known what was felled and picked.</summary>
    public void Restore(SaveGame.WoodPart wood)
    {
        foreach (var saved in wood.Trees)
        {
            if (planting.First((saved.I, saved.J)) is not { Species.Chopped: not null } plant) continue;
            var tree = Touch(plant);
            (tree.State, tree.Hits, tree.Direction, tree.Speed, tree.Landed) = (Enum.Parse<State>(saved.State), saved.Hits, new Vector3(saved.Falls[0], 0, saved.Falls[1]), saved.Speed, saved.Landed);
            tree.Notch(Notch(tree.Direction, tree.Radius, tree.State == State.Standing ? Math.Min(tree.Hits / (float)Needed(tree), 1) : 1));
            tree.Tilt(tree.State == State.Standing ? 0 : saved.Angle);
            if (tree.State != State.Down) continue;
            Settle(tree, saved.Angle);
            tree.Slump();
        }
        foreach (var saved in wood.Stumps)
        {
            if (planting.First((saved.I, saved.J)) is not { Species.Chopped: { } parts } plant) continue;
            var node = Add(plant, parts.Stump, plant.Transform * parts.Stump.Place, 260);
            node.Position = node.Position with { Y = saved.Y };
            float radius = parts.Radius * plant.Transform.Basis.Scale.Y;
            var fell = new Vector3(saved.Fell[0], 0, saved.Fell[1]);
            ((ShaderMaterial)node.MaterialOverride).SetShaderParameter("notch", Notch(fell, radius, 1));
            _stumps.Add((node, plant.Transform.Origin, radius, plant.Spot, fell));
        }
        foreach (var saved in wood.Logs)
        {
            if (planting.First((saved.I, saved.J)) is not { Species.Chopped: { } parts } plant || saved.Piece >= parts.Logs.Count) continue;
            var log = Lay(plant, saved.Piece, Numbers.Transform(saved.At));
            if (saved.Rolling) _rolling.Add(log);
        }
    }

    // ---------------------------------------------------------------- bits and pieces

    private void Chips(Vector3 at, Vector3 towards) => Burst(at, 14, new Color(0.62f, 0.42f, 0.22f), 0.05f, 0.05f, towards + Vector3.Up * 0.7f, 3.2f, 1.1f, Gravity);

    private void Dust(Tree tree)
    {
        for (int i = 1; i <= 5; i++)
        {
            var p = tree.Top.Transform * tree.Parts.Cut.Lerp(tree.Tip, i / 5f);
            p.Y = Floor(island, p) + 0.2f;
            Burst(p, 12, new Color(0.30f, 0.25f, 0.18f), 0.12f, tree.Length * 0.06f, Vector3.Up, 2.5f, 1.2f, Gravity * 0.6f);
            Leaves(tree, i / 5f, 26);
        }
    }

    private void Leaves(Tree tree, float along, int count)
    {
        if (tree.Parts.Leaves is not { } colour) return;
        Burst(tree.Top.Transform * tree.Parts.Cut.Lerp(tree.Tip, Math.Min(along, 1)), count, colour, 0.14f, tree.Plant.Species.Width * tree.Scale * 0.28f, Vector3.Up, 2.2f, 3.5f, 1.3f);
    }

    private void Burst(Vector3 at, int count, Color colour, float size, float spread, Vector3 direction, float speed, float life, float gravity) =>
        Bits.Burst(this, at, count, colour, size, spread, direction, speed, life, gravity);

    /// <summary>What keeps its ground, as x, z and radius: trees that were hit but still stand. Stumps can be dug out.</summary>
    public IEnumerable<Vector3> Upright() => _trees.Where(t => t.State is State.Standing or State.Falling).Select(t => new Vector3(t.Plant.Transform.Origin.X, t.Plant.Transform.Origin.Z, t.Radius + 0.35f));

    /// <summary>The ground changed: stumps come out with it, logs roll to where it is now.</summary>
    public void Reshape(Change change)
    {
        for (int i = _stumps.Count - 1; i >= 0; i--)
        {
            var (node, root, radius, _, _) = _stumps[i];
            if (change.At(root.X, root.Z) > -0.05f) continue;
            node.Position += Vector3.Up * -change.At(root.X, root.Z) * 0.4f; // it works loose
            if (island.Works!.At(root.X, root.Z) > -Math.Min(0.5f + radius, 1.6f)) continue;
            Burst(root, 24, new Color(0.35f, 0.24f, 0.14f), 0.1f, radius, Vector3.Up, 3, 1.2f, Gravity);
            node.QueueFree();
            _stumps.RemoveAt(i);
        }
        foreach (var log in _logs) if ((change.Covers(log.Ends.A.X, log.Ends.A.Z) || change.Covers(log.Ends.B.X, log.Ends.B.Z)) && !_rolling.Contains(log)) _rolling.Add(log);
    }

    public enum State { Standing, Falling, Down, Gone }

    /// <summary>A tree somebody has hit.</summary>
    public sealed class Tree(Standing plant, MeshInstance3D stump, MeshInstance3D top)
    {
        public Standing Plant { get; } = plant;
        public ChoppedTree Parts { get; } = plant.Species.Chopped!;
        public MeshInstance3D Top { get; } = top;
        public MeshInstance3D Stump { get; } = stump;
        public State State { get; set; }
        public int Hits { get; set; }
        public float Scale { get; } = plant.Transform.Basis.Scale.Y;
        public float Radius => Parts.Radius * Scale;
        public float Trunk => Parts.Trunk * Scale;
        /// <summary>Middle of the cut.</summary>
        public Vector3 Middle { get; } = plant.Transform * plant.Species.Chopped!.Cut;
        /// <summary>The treetop, in the tree's own space.</summary>
        public Vector3 Tip { get; } = plant.Species.Chopped!.Cut with { Y = plant.Species.Height * 0.95f };
        public float Length => (Tip.Y - Parts.Cut.Y) * Scale;
        /// <summary>Blows it takes with a worn axe.</summary>
        public int Needed => Math.Clamp((int)MathF.Round(2 + Math.Min(Radius, Trunk * 3) * 6), 3, 14);
        public Vector3 Direction { get; set; } = Vector3.Forward;
        public float Angle { get; private set; }
        public float Speed { get; set; }
        public float Tremble { get; set; }
        public bool Landed { get; set; }
        private Vector3 _sag, _sagSpeed;

        public void Set(string parameter, Variant value) => ((ShaderMaterial)Top.MaterialOverride).SetShaderParameter(parameter, value);

        private Vector3 Slumped => Vector3.Down * Plant.Species.Width * Scale * 0.11f;
        /// <summary>Lets the crown lie as it does a while after the fall.</summary>
        public void Slump() { (_sag, _sagSpeed) = (Slumped, Vector3.Zero); Set("sag", _sag); }

        /// <summary>The crown hangs on the trunk like on a spring: it lags during the fall, bounces at the impact and slumps.</summary>
        public void Swing(bool falling, float delta)
        {
            var ahead = (Direction * MathF.Cos(Angle) - Vector3.Up * MathF.Sin(Angle)) * (Speed * Length * 0.6f);
            // Once the trunk is down, the branches slump.
            var target = Landed ? Slumped : falling ? (ahead * -0.09f).LimitLength(Plant.Species.Width * Scale * 0.2f) : Vector3.Zero;
            if (!falling && (target - _sag).LengthSquared() + _sagSpeed.LengthSquared() < 1e-5f) return;
            _sagSpeed += ((target - _sag) * 60 - _sagSpeed * 3.5f) * delta;
            _sag += _sagSpeed * delta;
            Set("sag", _sag);
        }

        public void Tilt(float angle)
        {
            Angle = angle;
            var hinge = Middle + Direction * Math.Min(Radius, Trunk * 1.5f) * 0.8f;
            var turn = new Basis(Vector3.Up.Cross(Direction).Normalized(), angle);
            Top.Transform = new Transform3D(turn, hinge - turn * hinge) * Plant.Transform;
        }

        public void Notch(Vector4 notch)
        {
            foreach (var piece in new[] { Stump, Top }) ((ShaderMaterial)piece.MaterialOverride).SetShaderParameter("notch", notch);
        }
    }

    /// <summary>A log on its way to the ground. Its ends drop on their own, so it settles into the slope.</summary>
    public sealed class Log(MeshInstance3D node, float length, float radius, Standing plant, int number)
    {
        public MeshInstance3D Node => node;
        /// <summary>Where its tree stood, and which of its logs this is.</summary>
        public (int I, int J) Spot => plant.Spot;
        public Standing Plant => plant;
        public float Length => length;
        public float Radius => radius;
        public float Volume => MathF.PI * radius * radius * length;
        public int Number => number;
        private readonly Transform3D _start = node.Transform;
        private readonly Vector3 _axis = node.Transform.Basis.Y.Normalized();
        private Vector3 _a = node.Position - node.Transform.Basis.Y.Normalized() * length / 2, _b = node.Position + node.Transform.Basis.Y.Normalized() * length / 2;
        private float _speedA, _speedB;
        public (Vector3 A, Vector3 B) Ends => (_a, _b);

        /// <returns>True once it lies still.</returns>
        /// <summary>One of its ends has touched something.</summary>
        public bool Landed { get; private set; }

        public bool Drop(Func<Vector3, float> floorAt, float delta)
        {
            bool still = Fall(ref _a, ref _speedA) & Fall(ref _b, ref _speedB);
            var axis = (_b - _a).Normalized();
            node.Transform = new Transform3D(new Basis(new Quaternion(_axis, axis)) * _start.Basis, (_a + _b) / 2);
            return still;

            bool Fall(ref Vector3 end, ref float speed)
            {
                speed += Gravity * delta;
                float rest = floorAt(end) + radius * 0.9f; // bark sinks into grass a little
                if (end.Y - speed * delta > rest) { end.Y -= speed * delta; return false; }
                end.Y = Mathf.Lerp(end.Y, rest, 0.4f); // the crown may have held it below its resting height
                speed = 0;
                Landed = true;
                return Math.Abs(end.Y - rest) < 0.005f;
            }
        }
    }

    /// <summary>Shown while there is something to chop.</summary>
    private sealed partial class Axe : Node3D
    {
        /// <summary>The moment in a swing, 0 to 1, when the blade lands.</summary>
        public const float HitAt = 0.55f;
        private readonly StandardMaterial3D _head = new() { Metallic = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        private float _raised;
        /// <summary>Seconds left that it is held up to be looked at.</summary>
        public float Shown { get; set; }

        public void Dress(Metal metal) => (_head.AlbedoColor, _head.Roughness) = Smithy.Shine(metal);

        public override void _Ready()
        {
            Visible = false;
            var wood = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.38f, 0.22f), Roughness = 0.7f };
            Add(new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.016f, Height = 0.66f, RadialSegments = 8, Rings = 1 }, wood, Vector3.Zero);
            Add(new BoxMesh { Size = new Vector3(0.06f, 0.07f, 0.036f) }, _head, new Vector3(0.01f, 0.28f, 0));
            Add(Blade(), _head, new Vector3(-0.02f, 0.28f, 0));

            void Add(Mesh mesh, Material material, Vector3 at) => AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        /// <summary>A wedge towards -X, taller at its edge.</summary>
        private static ArrayMesh Blade()
        {
            Vector3[] back = [new(0, 0.035f, 0.018f), new(0, -0.035f, 0.018f), new(0, -0.035f, -0.018f), new(0, 0.035f, -0.018f)];
            Vector3 top = new(-0.12f, 0.06f, 0), middle = new(-0.135f, -0.01f, 0), bottom = new(-0.12f, -0.09f, 0);
            var tool = new SurfaceTool();
            tool.Begin(Mesh.PrimitiveType.Triangles);
            foreach (var p in new[] { back[0], top, middle, back[0], middle, back[1], back[1], middle, bottom, back[3], middle, top, back[3], back[2], middle, back[2], bottom, middle, back[0], back[3], top, back[1], bottom, back[2] }) tool.AddVertex(p);
            tool.GenerateNormals();
            return tool.Commit();
        }

        public void Pose(bool ready, float swing, float delta)
        {
            Shown = Math.Max(Shown - delta, 0);
            _raised = Mathf.MoveToward(_raised, ready || Shown > 0 ? 1 : 0, delta * 5);
            Visible = _raised > 0;
            // Back over the shoulder, then fast into the trunk, then home.
            float back = Mathf.SmoothStep(0, 0.35f, swing) - Mathf.SmoothStep(0.35f, HitAt, swing), through = Mathf.SmoothStep(0.35f, HitAt, swing) - Mathf.SmoothStep(HitAt + 0.05f, 1, swing);
            Position = new Vector3(0.30f - 0.24f * through + 0.08f * back, -0.26f - 0.5f * (1 - _raised) + 0.05f * back, -0.55f - 0.16f * through);
            RotationDegrees = new Vector3(-14 + 20 * back - 30 * through, -20 - 25 * back + 5 * through, 4 - 34 * back + 58 * through);
        }
    }
}
