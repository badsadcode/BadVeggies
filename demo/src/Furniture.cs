using Godot;

namespace BadVeggies.World;

/// <summary>
/// What people built from planks: choosing a place for it, standing on the ground or the floor, being bumped into, holding things, and
/// being taken apart again, which gives every plank back. Villagers and animals walk through it, they don't know about it.
/// </summary>
public sealed partial class Furniture(Pack pack, Skills skills, Explorer explorer, Homes homes, Settlement village, Island island, Planting planting) : Node3D
{
    private const float Reach = 3.2f, Farthest = 4.5f, Steepest = 0.35f, Step = MathF.PI / 12;

    /// <summary>One piece that stands somewhere.</summary>
    public sealed class Piece(Design design, Wood wood, Quality quality, Node3D node, Node3D? lid, float yaw)
    {
        public Design Design => design;
        public Wood Wood => wood;
        public Quality Quality => quality;
        public string Name => quality.Of(design.Of(wood));
        /// <summary>Kilograms that go into it.</summary>
        public float Holds => design.Room(quality);
        public Node3D Node => node;
        public Node3D? Lid => lid;
        public float Yaw => yaw;
        /// <summary>What is in it, if it holds anything.</summary>
        public Pack Inside { get; } = new();
        public Solids Solids { get; set; } = null!;
        public float Open;
    }

    /// <summary>The model of a design: what stands still, and a lid around its hinge.</summary>
    private sealed record Shape(Mesh Body, Aabb Box, Mesh? Lid, Transform3D Hinge, Vector3 Axis, float Most, bool Rustic);

    private static readonly Dictionary<string, Shape> Shapes = [];
    private readonly List<Piece> _pieces = [];
    private (Design Design, Wood Wood, Quality Quality)? _plan;
    private Node3D? _ghost;
    private float _turned, _light;
    private bool _pressed, _busy;
    private string _trouble = "";
    private Piece? _seen;

    /// <summary>Height of the ground or the floor.</summary>
    public Func<Vector3, float> FloorAt { get; set; } = p => p.Y;
    /// <summary>Tells the player something, and for how many seconds.</summary>
    public Action<string, float> Say { get; set; } = (_, _) => { };
    /// <summary>Somebody wants to look into a chest.</summary>
    public Action<Piece> Opened { get; set; } = _ => { };
    /// <summary>The chest that somebody has open.</summary>
    public Piece? InUse { get; set; }
    public string Hint { get; private set; } = "";
    /// <summary>Somebody is choosing a place, so the mouse buttons belong to that.</summary>
    public bool Busy => _busy;
    /// <summary>E is for the chest they look at.</summary>
    public bool Wanted => _seen?.Design.Holds > 0;
    public IReadOnlyList<Piece> All => _pieces;

    // ---------------------------------------------------------------- choosing a place

    /// <summary>Holds a new piece in front of the player, to be put down with a click.</summary>
    public void Plan(Design design, Wood wood)
    {
        Leave();
        var quality = skills.Of(design, wood);
        (_plan, _turned, _pressed) = ((design, wood, quality), 0, false);
        AddChild(_ghost = Make(design, wood, quality).Node);
    }

    /// <summary>Forgets about it. No planks are gone.</summary>
    /// <returns>Whether there was anything to forget.</returns>
    public bool Leave()
    {
        _ghost?.QueueFree();
        (_ghost, _hue) = (null, null);
        bool was = _plan != null;
        _plan = null;
        return was;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_plan == null || e is not InputEventMouseButton { Pressed: true } button) return;
        switch (button.ButtonIndex)
        {
            case MouseButton.Left: _pressed = true; break;
            case MouseButton.Right: Leave(); break;
            case MouseButton.WheelUp: _turned += Step; break;
            case MouseButton.WheelDown: _turned -= Step; break;
        }
    }

    /// <summary>Every frame, after the player has moved.</summary>
    /// <param name="able">Whether they stand on their feet with free hands.</param>
    public void Update(float delta, bool able)
    {
        foreach (var piece in _pieces) if (piece.Lid != null) Swing(piece, delta);
        if ((_light -= delta) < 0) { _light = 0.4f; foreach (var piece in _pieces) if (piece.Node.Position.DistanceSquaredTo(explorer.Position) < 900) Shade(piece.Node); }
        _seen = null;
        if (!able) Leave();
        if (_plan is { } plan) { Place(plan.Design, plan.Wood, plan.Quality); _busy = true; return; }
        // The click that put it down is not one for the axe.
        if (_busy && (Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsMouseButtonPressed(MouseButton.Right))) { Hint = ""; return; }
        _busy = false;
        if (able) _seen = Aimed();
        Hint = _seen is not { } seen ? "" : (Wanted ? $"E   open the {seen.Name}          " : "") + $"X   take {(Wanted ? "it" : "the " + seen.Name)} apart";
    }

    private void Place(Design design, Wood wood, Quality quality)
    {
        var box = ShapeOf(design, quality).Box;
        Vector3 look = -explorer.GlobalBasis.Z, ahead = (new Basis(Vector3.Up, explorer.Rotation.Y) * Vector3.Forward).Normalized();
        // Its front towards whoever builds it.
        float yaw = explorer.Rotation.Y + _turned;
        // As far away as they look, but never on their own feet.
        float deep = Math.Abs(MathF.Cos(_turned)) * box.Size.Z / 2 + Math.Abs(MathF.Sin(_turned)) * box.Size.X / 2, least = deep + Solids.Shoulder + 0.1f;
        float far = look.Y < -0.05f ? new Vector2(look.X, look.Z).Length() / -look.Y * 1.75f : Farthest;
        far = Math.Clamp(Math.Min(far, Room(ahead) + Solids.Shoulder - deep - 0.02f), least, Farthest);
        var (at, bumpy) = Settle(explorer.Feet + ahead * far, yaw, box);
        _trouble = Trouble(at, box, bumpy);
        // Rather a little nearer than not at all.
        for (float nearer = far - 0.12f; _trouble != "" && nearer > least && nearer > far - 1.2f; nearer -= 0.12f)
        {
            var (there, uneven) = Settle(explorer.Feet + ahead * nearer, yaw, box);
            if (Trouble(there, box, uneven) == "") (at, _trouble) = (there, "");
        }
        _ghost!.Transform = at;
        Shade(_ghost);
        Tint(_trouble == "");
        Hint = (_trouble != "" ? _trouble : $"click   put the {quality.Of(design.Of(wood))} here") + "\nwheel   turn it          right click   leave it";
        if (!_pressed) return;
        _pressed = false;
        if (_trouble != "") return;
        if (!pack.Take(design.Price(wood))) { Leave(); Say($"You don't have {design.Planks} {wood.Name.ToLowerInvariant()} planks any more", 4); return; }
        Leave();
        Put(design, wood, quality, at.Origin, yaw);
        Sounds.Play(this, "plank_drop", at.Origin);
        skills.Built(design, wood);
    }

    /// <summary>How far somebody could go straight ahead before a wall stops them, so that nothing ends up behind it.</summary>
    private float Room(Vector3 ahead)
    {
        const float step = 0.05f;
        for (float d = step; d < Farthest + 1.5f; d += step)
        {
            var p = explorer.Feet + ahead * d;
            p.Y = FloorAt(p) is var floor && Math.Abs(floor - p.Y) < 1.6f ? floor : p.Y;
            var q = homes.PushOut(p, 1);
            if (new Vector2(q.X - p.X, q.Z - p.Z).Length() > 0.02f) return d - step;
        }
        return float.PositiveInfinity;
    }

    /// <summary>Along the ground.</summary>
    /// <returns>Where it stands, and by how many metres a leg would miss the ground.</returns>
    private (Transform3D At, float Bumpy) Settle(Vector3 p, float yaw, Aabb box)
    {
        var turn = new Basis(Vector3.Up, yaw);
        float x = box.Size.X * 0.45f, z = box.Size.Z * 0.45f;
        Vector3 On(float dx, float dz) => p + turn * new Vector3(dx, 0, dz) is var q ? q with { Y = FloorAt(q) } : default;
        Vector3 a = On(x, z), b = On(x, -z), c = On(-x, z), d = On(-x, -z);
        Vector3 along = (a + b - c - d).Normalized(), up = (a + c - b - d).Cross(along).Normalized();
        float bumpy = Math.Abs(a.Y - b.Y - c.Y + d.Y) / 4;
        // A little into the ground rather than above it.
        return (new Transform3D(new Basis(along, up, along.Cross(up)), (a + b + c + d) / 4 + Vector3.Down * (bumpy + 0.005f)), bumpy);
    }

    /// <summary>Why it can't stand there, or nothing.</summary>
    private string Trouble(Transform3D at, Aabb box, float bumpy)
    {
        var middle = at.Origin;
        bool under = explorer.Caves?.Under(middle + Vector3.Up * 0.3f) != null;
        if (!under && island.DepthAt(middle.X, middle.Z) > 0 && middle.Y < island.WaterAt(middle.X, middle.Z) + 0.05f) return "It would stand in the water";
        if (at.Basis.Y.Y < 1 / MathF.Sqrt(1 + Steepest * Steepest)) return "The ground is too steep here";
        if (bumpy > 0.07f || Math.Abs(middle.Y - explorer.Feet.Y) > 1.6f) return "The ground is too uneven here";
        if (homes.Headroom(middle + Vector3.Up * 0.3f) + 0.3f < box.Size.Y) return "It is too tall for this place";
        const string full = "Something is in the way";
        // A person fits into every corner of the place it takes up.
        float x = Math.Max(box.Size.X / 2 - Solids.Shoulder, 0), z = Math.Max(box.Size.Z / 2 - Solids.Shoulder, 0);
        for (int i = 0; i <= 4; i++)
            for (int k = 0; k <= 2; k++)
            {
                var p = at * new Vector3((i / 2f - 1) * x, 0.03f, (k - 1f) * z);
                if (Moved(village.KeepOut(p)) || Moved(homes.PushOut(p, 1)) || explorer.Stones != null && Moved(explorer.Stones.PushOut(p, p)) || explorer.Caves != null && under && Moved(explorer.Caves.Step(p, p))) return full;

                bool Moved(Vector3 q) => new Vector2(q.X - p.X, q.Z - p.Z).Length() > 0.03f;
            }
        float half = new Vector2(box.Size.X, box.Size.Z).Length() / 2;
        if (!under)
            foreach (var tree in planting.Around(middle, half + 1.5f))
            {
                var local = at.AffineInverse() * tree.Transform.Origin;
                float trunk = (tree.Species.Chopped?.Radius ?? 0.05f) * tree.Transform.Basis.Column1.Length();
                if (new Vector2(Math.Max(Math.Abs(local.X) - box.Size.X / 2, 0), Math.Max(Math.Abs(local.Z) - box.Size.Z / 2, 0)).Length() < trunk) return full;
            }
        foreach (var other in _pieces) if (other.Node.Position.DistanceTo(middle) < 4 && Overlap(at, box, other.Node.Transform, ShapeOf(other.Design, other.Quality).Box)) return full;
        return "";
    }

    /// <summary>Whether two boxes on the ground share any of it.</summary>
    private static bool Overlap(Transform3D a, Aabb boxA, Transform3D b, Aabb boxB)
    {
        if (Math.Max(a.Origin.Y, b.Origin.Y) > Math.Min(a.Origin.Y + boxA.Size.Y, b.Origin.Y + boxB.Size.Y)) return false;
        foreach (var axis in new[] { a.Basis.X, a.Basis.Z, b.Basis.X, b.Basis.Z })
        {
            var n = (axis with { Y = 0 }).Normalized();
            float Wide(Transform3D t, Aabb box) => Math.Abs(n.Dot(t.Basis.X)) * box.Size.X / 2 + Math.Abs(n.Dot(t.Basis.Z)) * box.Size.Z / 2;
            if (Math.Abs(n.Dot(b.Origin - a.Origin)) >= Wide(a, boxA) + Wide(b, boxB)) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- what stands there

    private Piece Put(Design design, Wood wood, Quality quality, Vector3 at, float yaw)
    {
        var (node, lid) = Make(design, wood, quality);
        AddChild(node);
        var piece = new Piece(design, wood, quality, node, lid, yaw);
        Stand(piece, at);
        Shade(node);
        _pieces.Add(piece);
        return piece;
    }

    private void Stand(Piece piece, Vector3 at)
    {
        var box = ShapeOf(piece.Design, piece.Quality).Box;
        piece.Node.Transform = Settle(at, piece.Yaw, box).At;
        piece.Solids = new Solids(Solids.Box(box, piece.Node.Transform, true));
    }

    /// <summary>The ground changed under it.</summary>
    public void Reshape(Change change)
    {
        foreach (var piece in _pieces) if (change.Covers(piece.Node.Position.X, piece.Node.Position.Z)) Stand(piece, piece.Node.Position);
    }

    private Piece? Aimed()
    {
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        Piece? best = null;
        float least = Reach;
        foreach (var piece in Near(eye)) if (piece.Solids.Along(eye, look, least) is { } away) (least, best) = (away, piece);
        return best;
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for a chest.</returns>
    public bool Use()
    {
        if (!Wanted) return false;
        Opened(_seen!);
        return true;
    }

    /// <summary>X was pressed.</summary>
    /// <returns>Whether that was meant for a piece here.</returns>
    public bool TakeApart()
    {
        if (_seen is not { } piece) return false;
        if (piece.Inside.Counts.Count > 0) { Say($"There is still something in the {piece.Name}", 4); return true; }
        foreach (var (plank, count) in piece.Design.Price(piece.Wood)) pack.Add(plank, count);
        skills.TookApart(piece.Design, piece.Wood);
        Sounds.Play(this, "plank_drop", piece.Node.Position);
        Remove(piece);
        return true;
    }

    /// <summary>It is gone, and nobody gets anything back.</summary>
    public void Remove(Piece piece)
    {
        piece.Node.QueueFree();
        _pieces.Remove(piece);
        _seen = null;
    }

    private IEnumerable<Piece> Near(Vector3 p) => _pieces.Where(f => f.Node.Position.DistanceSquaredTo(p) < 25);
    public Vector3 PushOut(Vector3 feet) { foreach (var piece in Near(feet)) feet = piece.Solids.PushOut(feet); return feet; }
    public float Floor(Vector3 feet) => Near(feet).Select(p => p.Solids.Floor(feet)).DefaultIfEmpty(float.NegativeInfinity).Max();

    // ---------------------------------------------------------------- looks

    /// <summary>Good work looks neat and bad work crooked, if there are such models.</summary>
    private static Shape ShapeOf(Design design, Quality quality)
    {
        string name = "fit_" + design.Id;
        if (quality.Look != "" && Prop.Exists($"{name}_{quality.Look}")) name += "_" + quality.Look;
        if (Shapes.TryGetValue(name, out var known)) return known;
        var whole = Prop.Load(name);
        var lid = Prop.Moving(name, "lid");
        return Shapes[name] = new Shape(Prop.Load(name, "body").ToMesh(true), whole.ToMesh().GetAabb(), lid == null ? null : Prop.Load(name, "lid").ToMesh(true), lid?.At ?? Transform3D.Identity, lid?.Axis ?? Vector3.Right, lid?.Most ?? 0, whole.Rustic);
    }

    /// <summary>One draw call, or two with a lid.</summary>
    public static (Node3D Node, Node3D? Lid) Make(Design design, Wood wood, Quality quality)
    {
        var shape = ShapeOf(design, quality);
        var paint = Woodwork.Paint(wood, shape.Rustic);
        var node = new MeshInstance3D { Mesh = shape.Body, MaterialOverride = paint, VisibilityRangeEnd = 160, Layers = Cavern.Both };
        if (shape.Lid == null) return (node, null);
        var lid = new MeshInstance3D { Mesh = shape.Lid, MaterialOverride = paint, VisibilityRangeEnd = 160, Layers = Cavern.Both, Transform = shape.Hinge };
        node.AddChild(lid);
        return (node, lid);
    }

    private void Swing(Piece piece, float delta)
    {
        float goal = piece == InUse ? 1 : 0;
        if (piece.Open == goal) return;
        piece.Open = Mathf.MoveToward(piece.Open, goal, 2.2f * delta);
        var shape = ShapeOf(piece.Design, piece.Quality);
        piece.Lid!.Transform = shape.Hinge * new Transform3D(new Basis(shape.Axis, shape.Most * piece.Open * piece.Open * (3 - 2 * piece.Open)), Vector3.Zero);
    }

    /// <summary>Tells it how light the room is that it stands in.</summary>
    private void Shade(Node3D node)
    {
        var p = node.Position + Vector3.Up * 0.5f;
        var light = homes.LightAt(p);
        float day = light?.Day ?? explorer.Caves?.Under(p)?.DaylightAt(p) ?? 1;
        var from = light == null ? Vector3.Zero : homes.FireFrom(p);
        foreach (var part in Parts(node))
        {
            part.SetInstanceShaderParameter("daylight", day);
            part.SetInstanceShaderParameter("glow", new Vector4(from.X, from.Y, from.Z, light?.Fire ?? 0));
        }
    }

    private static IEnumerable<GeometryInstance3D> Parts(Node3D node) => node.GetChildren().OfType<GeometryInstance3D>().Append((GeometryInstance3D)node);

    private StandardMaterial3D? _hue;
    /// <summary>Greenish where it can stand, red where it can't.</summary>
    private void Tint(bool fits)
    {
        if (_hue == null)
        {
            _hue = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            foreach (var part in Parts(_ghost!)) part.MaterialOverlay = _hue;
        }
        // In a dark room the same colours would glow.
        float bright = homes.LightAt(_ghost!.Position + Vector3.Up * 0.5f) == null ? 1 : 0.45f;
        _hue.AlbedoColor = fits ? new Color(0.45f * bright, 0.9f * bright, 0.4f * bright, 0.22f) : new Color(0.9f * bright, 0.12f * bright, 0.08f * bright, 0.5f);
    }

    // ---------------------------------------------------------------- saving

    public List<SaveGame.Built> Store() => [.. _pieces.Select(p => new SaveGame.Built(p.Design.Id, p.Wood.Id, Numbers.Of(p.Node.Position), p.Yaw, p.Inside.Store([]), p.Quality.Id))];

    /// <summary>Once the ground and the caves are as they were.</summary>
    public void Restore(List<SaveGame.Built> all)
    {
        foreach (var saved in all)
        {
            if (Designs.Find(saved.What) is not { } design || Woods.All.FirstOrDefault(w => w.Id == saved.Wood) is not { } wood) { GD.PushWarning($"nobody knows how to build a {saved.Wood} {saved.What}"); continue; }
            Put(design, wood, Qualities.Find(saved.Quality), Numbers.Vector(saved.At), saved.Yaw).Inside.Fill(saved.Holds);
        }
    }
}
