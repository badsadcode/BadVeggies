using Godot;

namespace BadVeggies.World;

/// <summary>
/// One boat. It rides the swell on springs and is steered like in a game, not simulated: how fast it goes depends on the
/// wind and the sails, or on the oars. X and Z are free; height, pitch and roll follow the water.
/// </summary>
public sealed partial class Ship : Node3D
{
    /// <summary>Where the wind goes, as in plant.gdshaderinc.</summary>
    public static readonly Vector3 Blow = new Vector3(0.86f, 0, 0.5f).Normalized();
    private const float Far = 1.8f; // stretches the distances the levels are made for
    private const float Horizon = 4.5f; // the same for the last level of ships that sail by: a sail far out is worth seeing

    private readonly Island _island;
    private readonly List<(MeshInstance3D Node, string Name)> _parts = [];
    private readonly Dictionary<string, List<(Node3D Node, Animation Clip, int Track, Animation.TrackType Type, int Shape)>> _moves = [];
    private readonly Dictionary<string, float> _shown = [];
    private readonly Dictionary<string, (float Now, float Goal)> _doors = [];
    private readonly float _seed;
    private int _level = -1;
    private float _heave, _pitch, _roll, _heaving, _pitching, _rolling;
    private float _swing, _fill, _stroke, _dropped = 1, _rudder;

    public ShipModel Model { get; }
    public float Yaw { get; private set; }
    /// <summary>Metres per second ahead.</summary>
    public float Speed { get; private set; }
    /// <summary>Radians per second, to port.</summary>
    public float Turning { get; private set; }
    /// <summary>1 is all the way to starboard.</summary>
    public float Rudder { get; set; }
    /// <summary>How much sail is wanted, 0 to 1, and how much is up.</summary>
    public float Sail { get; set; }
    public float Sailing { get; private set; }
    /// <summary>1 is rowing ahead with all strength, negative is back.</summary>
    public float Row { get; set; }
    public bool Aground { get; private set; }
    /// <summary>Somebody holds the wheel, so the anchor stays up.</summary>
    public bool Manned { get; set; }
    /// <summary>Who moves her instead of wind and water: she belongs to the living world. Told how much time has passed.</summary>
    public Action<float>? Led { get; set; }
    /// <summary>Whose she is and where she goes, for whoever stands beside her.</summary>
    public string Story { get; set; } = "";
    /// <summary>Metres she has gone down.</summary>
    public float Sunk { get; set; }
    public float Person { get; set; } // metres to port of the middle where somebody stands, for boats light enough to care
    public Vector3 Bow => new(MathF.Sin(Yaw), 0, MathF.Cos(Yaw));
    /// <summary>Degrees between the bow and where the wind comes from, and the side it comes from: 1 port, -1 starboard.</summary>
    public (float Angle, int Side) From
    {
        get
        {
            float ahead = -Blow.Dot(Bow), port = -Blow.Dot(new Vector3(MathF.Cos(Yaw), 0, -MathF.Sin(Yaw)));
            return (Mathf.RadToDeg(MathF.Atan2(Math.Abs(port), ahead)), port >= 0 ? 1 : -1);
        }
    }

    public Ship(ShipModel model, Island island, Vector2 at, float yaw, ShaderMaterial wood, ShaderMaterial cloth)
    {
        (Model, _island, Yaw) = (model, island, yaw);
        _seed = at.X * 0.37f + at.Y;
        Position = new Vector3(at.X, 0, at.Y);
        var scene = model.Scene.Instantiate<Node3D>();
        AddChild(scene);
        foreach (var node in scene.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
        {
            bool soft = node.Mesh.SurfaceGetMaterial(0)?.ResourceName == "ship_cloth";
            node.MaterialOverride = soft ? cloth : wood;
            _parts.Add((node, node.Name));
        }
        // A clip is a range, not a movie: its tracks are read at the time that stands for a value.
        var player = (AnimationPlayer)scene.FindChildren("*", nameof(AnimationPlayer), true, false)[0];
        var root = player.GetNode(player.RootNode);
        foreach (var control in model.Controls)
        {
            var clip = player.GetAnimation(control.Id);
            var tracks = _moves[control.Id] = [];
            for (int i = 0; i < clip.GetTrackCount(); i++)
            {
                if (clip.TrackGetKeyCount(i) < 2) continue; // Godot gives every clip the rest pose of what only other clips move
                var path = clip.TrackGetPath(i);
                var node = root.GetNode<Node3D>(new NodePath(path.GetConcatenatedNames()));
                int shape = clip.TrackGetType(i) == Animation.TrackType.BlendShape ? ((MeshInstance3D)node).FindBlendShapeByName(path.GetConcatenatedSubNames()) : -1;
                tracks.Add((node, clip, i, clip.TrackGetType(i), shape));
            }
            if (control.Kind is "turn" or "slide" && control.Id is "door" or "hatch" or "chest") _doors[control.Id] = (0, 0);
        }
        player.Free();
        _heave = Swell.At(island, at.X, at.Y);
        Pose();
    }

    // ---------------------------------------------------------------- moving parts

    private void Set(ShipModel.Control control, float value)
    {
        if (_shown.TryGetValue(control.Id, out float last) && Math.Abs(last - value) < 1e-4f) return;
        _shown[control.Id] = value;
        float time = Mathf.InverseLerp(control.Min, control.Max, Math.Clamp(value, control.Min, control.Max)) * control.Seconds;
        foreach (var (node, clip, track, type, shape) in _moves[control.Id])
            switch (type)
            {
                case Animation.TrackType.Position3D: node.Position = clip.PositionTrackInterpolate(track, time); break;
                case Animation.TrackType.Rotation3D: node.Quaternion = clip.RotationTrackInterpolate(track, time).Normalized(); break;
                case Animation.TrackType.Scale3D: node.Scale = clip.ScaleTrackInterpolate(track, time); break;
                case Animation.TrackType.BlendShape:
                    var mesh = (MeshInstance3D)node;
                    if (shape >= 0 && shape < mesh.GetBlendShapeCount()) mesh.SetBlendShapeValue(shape, clip.BlendShapeTrackInterpolate(track, time));
                    break;
            }
    }

    /// <summary>What a hand can open and close on board.</summary>
    public IEnumerable<(ShipModel.Control Control, ShipModel.Post Post, bool Open)> Doors => _doors.Select(d => Model.Controls.First(c => c.Id == d.Key) is var c ? (c, Model.Posts.First(p => p.Id == c.UsedAt), d.Value.Goal > 0) : default);
    public void Toggle(string door) => _doors[door] = (_doors[door].Now, 1 - _doors[door].Goal);

    private void Rig(float delta)
    {
        var (angle, side) = From;
        // Over to the lee side, further out the more the wind comes from behind.
        float wide = Model.Square ? (180 - angle) * -0.42f : 8 + Math.Max(angle - 35, 0) * 0.42f;
        _swing = Mathf.MoveToward(_swing, wide * side, 45 * delta);
        _fill = Mathf.MoveToward(_fill, Model.Square || _swing > 0 ? 0 : 1, 1.6f * delta);
        Sailing = Mathf.MoveToward(Sailing, Sail, 0.28f * delta);
        _rudder = Mathf.MoveToward(_rudder, Rudder, 1.6f * delta);
        // A stroke once begun is finished.
        float pull = Row != 0 ? Row : _stroke > 0 ? 0.6f : 0;
        float next = _stroke + pull * delta / (Model.Controls.FirstOrDefault(c => c.Loop)?.Seconds ?? 1);
        _stroke = next is >= 1 or < 0 ? Row == 0 ? 0 : next - MathF.Floor(next) : next;
        _dropped = Mathf.MoveToward(_dropped, Anchored ? 1 : 0, 0.3f * delta);
        float flutter = MathF.Sin(Wind.Time * 3.1f + _seed) * 5 + MathF.Sin(Wind.Time * 7.3f) * 3;
        foreach (var c in Model.Controls)
            switch (c.Id)
            {
                case "flag_turn": Set(c, Mathf.Wrap(angle * side + flutter, -180, 180)); break;
                case "sail_swing": Set(c, _swing + (Model.Square ? 0 : flutter * 0.12f)); break;
                case "jib_swing": Set(c, _swing); break;
                case "sail_fill" or "jib_fill": Set(c, _fill); break;
                case "sail_raise" or "jib_raise": Set(c, Mathf.Lerp(c.Min, c.Max, Math.Max(Sailing, 0.05f))); break;
                case "steer": Set(c, _rudder * c.Max * 0.9f); break;
                case "anchor_drop": Set(c, _dropped * Math.Min(Depth + 0.3f, c.Max)); break;
                case "door" or "hatch" or "chest":
                    var (now, goal) = _doors[c.Id];
                    _doors[c.Id] = (now = Mathf.MoveToward(now, goal, delta / c.Seconds), goal);
                    Set(c, Mathf.Lerp(c.Min, c.Max, now * now * (3 - 2 * now)));
                    break;
                default: if (c.Loop) Set(c, _stroke); break;
            }
    }

    private float Depth => -_island.HeightAt(Position.X, Position.Z);
    public bool Anchored => !Manned && Sail == 0 && Math.Abs(Speed) < 0.4f;

    /// <summary>Shows as much of the boat as the distance asks for.</summary>
    public void Look(Vector3 viewer)
    {
        float distance = Position.DistanceTo(viewer);
        int level = 0;
        while (level < Model.Levels.Length && distance > Model.Levels[level].Until * (Led != null && level == Model.Levels.Length - 1 ? Horizon : Far)) level++;
        if (level == _level) return;
        _level = level;
        Visible = level < Model.Levels.Length;
        if (!Visible) return;
        var meshes = Model.Levels[level].Meshes;
        foreach (var (node, name) in _parts) { node.Visible = meshes.ContainsKey(name); node.Mesh = meshes.GetValueOrDefault(name); }
        _shown.Clear(); // the new meshes know nothing of the sails' shape
    }

    // ---------------------------------------------------------------- sailing

    /// <summary>How well she goes at an angle to the wind, 0 to 1.</summary>
    private float Drive(float angle)
    {
        ReadOnlySpan<float> at = Model.Square ? [0, 60, 90, 130, 180] : [0, 32, 55, 110, 180], pull = Model.Square ? [0.1f, 0.1f, 0.6f, 1, 1] : [0.1f, 0.12f, 0.75f, 1, 0.8f];
        int i = 1;
        while (angle > at[i] && i < at.Length - 1) i++;
        return Mathf.Lerp(pull[i - 1], pull[i], (angle - at[i - 1]) / (at[i] - at[i - 1]));
    }

    /// <summary>Fastest under sail and under oars, metres per second. A good deal faster than real ones: the island is large.</summary>
    public float Fastest => 2.4f * MathF.Sqrt(Model.Length);
    public float Rowing => !Model.Rows ? 0.7f : Model.Kind == "log_raft" ? 1.1f : 2 + 0.1f * Model.Length;

    /// <param name="others">The other boats, which are in the way.</param>
    public void Sailed(float delta, IReadOnlyList<Ship> others)
    {
        var (angle, side) = From;
        float gust = 0.92f + 0.08f * MathF.Sin(Wind.Time * 0.21f + Position.X * 0.004f);
        float goal = Math.Max(Sailing * Fastest * Drive(angle) * gust, 0);
        float row = Row * Rowing * (Row < 0 ? 0.5f : 1);
        goal = row > 0 ? Math.Max(goal, row) : goal + row;
        float heavy = 1.2f + Model.Length * 0.35f; // seconds to get going
        Speed = Mathf.Lerp(Speed, goal, 1 - MathF.Exp(-delta * (Math.Abs(goal) > Math.Abs(Speed) ? 1.6f : 1) / heavy));
        // The rudder needs water going by; oars turn a boat on the spot.
        float way = Math.Min(Math.Abs(Speed) / (1.9f * Model.Length), 0.55f);
        float turn = -_rudder * Math.Max(way, Model.Rows ? 1.6f / (Model.Length + 1.5f) : Manned ? 0.06f : 0);
        Turning = Mathf.Lerp(Turning, turn, 1 - MathF.Exp(-delta * 4 / (1 + Model.Length * 0.2f)));

        if (Math.Abs(Speed) > 0.005f || Math.Abs(Turning) > 0.0005f)
        {
            var at = new Vector2(Position.X, Position.Z);
            var ahead = new Vector2(Bow.X, Bow.Z) * (Speed * delta);
            float now = Trouble(at, Yaw, others), yaw = Yaw + Turning * delta;
            Aground = false;
            if (Fits(at + ahead, yaw)) (at, Yaw) = (at + ahead, yaw);
            else
            {
                Aground = true;
                if (Fits(at, yaw)) Yaw = yaw;
                else if (Fits(at + ahead, Yaw)) at += ahead;
                else Turning = 0;
                Speed *= MathF.Exp(-6 * delta);
            }
            Position = Position with { X = at.X, Z = at.Y };

            // Out of trouble she may always go, deeper into it never.
            bool Fits(Vector2 p, float turned) => Trouble(p, turned, others) is var t && (t <= 0 || t < now - 1e-5f);
        }
        if (Position.X is > 7000 or < -7000 || Position.Z is > 7000 or < -7000) { Yaw = Mathf.LerpAngle(Yaw, MathF.Atan2(-Position.X, -Position.Z), delta * 0.3f); } // the sea has an end, but nobody should see it
        Float(delta, angle, side);
        Rig(delta);
    }

    /// <summary>Puts a led ship where she should be now, and sets sails and oars to match.</summary>
    /// <param name="speed">Metres per second over the ground.</param>
    public void Follow(float delta, Vector2 at, float yaw, float speed, bool moving)
    {
        Turning = Mathf.AngleDifference(Yaw, yaw) / delta;
        (Yaw, Speed, Manned) = (yaw, speed, moving);
        Position = Position with { X = at.X, Z = at.Y };
        var (angle, side) = From;
        // A square sail is no use against the wind: then they row.
        bool sails = Model.Sails && (!Model.Rows || angle > 50);
        (Sail, Row) = (moving && sails ? 1 : 0, moving && !sails ? 1 : 0);
        Rudder = moving ? Math.Clamp(-Turning * 5, -1, 1) : 0;
        if (Visible) { Float(delta, angle, side); Rig(delta); return; }
        // Nobody sees her: ready for when somebody does.
        (Sailing, _dropped, _heave) = (Sail, moving ? 0 : 1, 0);
        Pose();
    }

    /// <summary>How deep the keel is in the ground or the hull in another one, in metres. Zero or less is fine.</summary>
    private float Trouble(Vector2 at, float yaw, IReadOnlyList<Ship> others) => Room(Model, _island, at, yaw, others, 0.15f, this);

    /// <summary>The same for a boat that is not there yet.</summary>
    /// <param name="gap">Metres to keep between two boats.</param>
    public static float Room(ShipModel model, Island island, Vector2 at, float yaw, IReadOnlyList<Ship> others, float gap, Ship? self = null)
    {
        Vector2 bow = new(MathF.Sin(yaw), MathF.Cos(yaw)), port = new(bow.Y, -bow.X);
        float worst = float.NegativeInfinity;
        for (int i = -2; i <= 2; i++)
        {
            float deep = model.Draft * (Math.Abs(i) == 2 ? 0.6f : 1);
            for (int j = -1; j <= 1; j++)
            {
                var p = at + bow * (i * 0.22f * model.Length) + port * (j * 0.36f * model.Beam);
                worst = Math.Max(worst, (island.Blocked(p.X, p.Y) ? 0 : island.HeightAt(p.X, p.Y)) + deep * (j == 0 ? 1 : 0.7f));
            }
        }
        foreach (var other in others)
        {
            if (other == self || new Vector2(other.Position.X, other.Position.Z).DistanceTo(at) > (model.Length + other.Model.Length) / 2 + 1 + gap) continue;
            Vector2 its = new(other.Bow.X, other.Bow.Z), middle = new(other.Position.X, other.Position.Z);
            for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++)
                worst = Math.Max(worst, (model.Beam + other.Model.Beam) * 0.5f + gap - (at + bow * (i * 0.21f * model.Length)).DistanceTo(middle + its * (j * 0.21f * other.Model.Length)));
        }
        return worst;
    }

    private void Float(float delta, float angle, int side)
    {
        Vector3 bow = Bow, port = new(bow.Z, 0, -bow.X);
        float half = Model.Length * 0.34f, wide = Model.Beam * 0.38f;
        float Water(Vector3 off) => Swell.At(_island, Position.X + off.X, Position.Z + off.Z);
        float fore = Water(bow * half), aft = Water(-bow * half), left = Water(port * wide), right = Water(-port * wide);
        // Anchored in calm water a boat still never lies quite still.
        float idle = MathF.Sin(Wind.Time * 0.9f + _seed) * 0.012f / MathF.Sqrt(Model.Beam);
        float heel = Sailing * Drive(angle) * MathF.Sin(Mathf.DegToRad(angle)) * side * (Model.Length < 7 ? 0.24f : 0.17f);
        float lean = Math.Clamp(80 * Person / (Model.Mass * Math.Max(Model.Stiffness, 0.2f)), -0.14f, 0.14f);
        float turn = -Turning * Speed * 0.03f;
        Spring(ref _heave, ref _heaving, (fore + aft + left + right) / 4, 1.3f + Model.Length * 0.06f);
        Spring(ref _pitch, ref _pitching, MathF.Atan((fore - aft) / (2 * half)) + Speed / Fastest * 0.025f, 1.3f + Model.Length * 0.07f);
        Spring(ref _roll, ref _rolling, MathF.Atan((left - right) / (2 * wide)) + idle + heel - lean + turn, 1.6f + Model.Beam * 0.45f);
        Pose();

        void Spring(ref float value, ref float speed, float goal, float period)
        {
            float w = MathF.Tau / period;
            for (float left = delta; left > 0; left -= 0.02f)
            {
                float t = Math.Min(left, 0.02f);
                speed += ((goal - value) * w * w - speed * w * 0.9f) * t;
                value += speed * t;
            }
        }
    }

    private void Pose() => Transform = new Transform3D(new Basis(Vector3.Up, Yaw) * new Basis(Vector3.Right, -_pitch + Math.Min(Sunk * 0.06f, 0.5f)) * new Basis(Vector3.Back, _roll + Sunk * 0.13f), new Vector3(Position.X, _heave - Sunk, Position.Z));

    /// <summary>For pictures and tests.</summary>
    public void Keep(float speed) => Speed = speed;
    public void Put(Vector2 at, float yaw)
    {
        (Position, Yaw, Speed, Turning, _heave) = (new Vector3(at.X, 0, at.Y), yaw, 0, 0, Swell.At(_island, at.X, at.Y));
        (_pitch, _roll, _heaving, _pitching, _rolling) = (0, 0, 0, 0, 0);
        Pose();
    }

    // ---------------------------------------------------------------- on board

    /// <summary>Whether somebody whose feet are here stands, or jumps, on this boat.</summary>
    public bool Carries(Vector3 feet)
    {
        var p = Transform.AffineInverse() * feet;
        if (Math.Abs(p.X) > Model.Beam / 2 || Math.Abs(p.Z) > Model.Length / 2) return false;
        float floor = Model.Solids.Floor(p + Vector3.Up * 0.1f);
        return float.IsFinite(floor) && p.Y < floor + 2.5f;
    }

    /// <summary>The height of the deck under somebody, or minus infinity.</summary>
    public float Floor(Vector3 feet)
    {
        var p = Transform.AffineInverse() * feet;
        float floor = Model.Solids.Floor(p);
        return float.IsFinite(floor) ? (Transform * (p with { Y = floor })).Y : floor;
    }

    public float Headroom(Vector3 from)
    {
        var p = Transform.AffineInverse() * from;
        return Model.Solids.Ceiling(p) - p.Y;
    }

    /// <param name="rails">Whether to keep somebody on board.</param>
    public Vector3 PushOut(Vector3 feet, bool rails)
    {
        var p = Transform.AffineInverse() * feet;
        var q = Model.Solids.PushOut(p);
        // A closed cabin door is a wall.
        if (_doors.TryGetValue("door", out var door) && door.Now < 0.6f && Model.Posts.First(d => d.Id == "cabin_door") is var post && Math.Abs(q.X - post.At.X) < 0.9f && Math.Abs(q.Z - post.At.Z) < Solids.Shoulder && q.Y < post.At.Y + 1.5f)
            q.Z = post.At.Z + Solids.Shoulder * (q.Z < post.At.Z ? -1 : 1);
        // Rails hold whoever walks, however low they are. A jump goes over them.
        if (rails)
        {
            const float side = 0.2f;
            q.Z = Math.Clamp(q.Z, side - Model.Length / 2, Model.Length / 2 - side);
            float room = Math.Max(Model.HalfWidth(q.Z, q.Y + 0.3f) - side, 0);
            // Nobody gets squeezed into the bow: where it is too narrow, back to where it is not.
            for (int i = 0; i < 40 && room < 0.12f; i++) { q.Z -= Math.Sign(q.Z) * 0.05f; room = Math.Max(Model.HalfWidth(q.Z, q.Y + 0.3f) - side, 0); }
            q.X = Math.Clamp(q.X, -room, room);
        }
        return p == q ? feet : (Transform * q) with { Y = feet.Y };
    }
}
