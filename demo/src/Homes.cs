using Godot;

namespace BadVeggies.World;

/// <summary>
/// The buildings you can walk into. Up close the closed model gives way to one with rooms; this keeps track of the doors,
/// stops you at walls and furniture, and tells the eye how dark it is.
/// </summary>
public sealed partial class Homes : Node3D
{
    /// <summary>Metres from the middle of a building at which its closed model takes over.</summary>
    public const float Range = 34;
    private const float Swing = 1.6f; // how much of the way a door turns in a second

    private sealed class Home
    {
        public required string Model;
        public required Interior Inside;
        public required Transform3D At, Back;
        public required MeshInstance3D House;
        public required (MeshInstance3D Node, Interior.Door Door)[] Leaves;
        public float Open;
        public bool Opening;
        /// <summary>Seconds a villager still needs the door for. They close what they opened.</summary>
        public float Needed;
        public bool Borrowed;
        /// <summary>Metres that the handle of the bellows is pressed down, and whether somebody holds it.</summary>
        public float Pressed;
        public bool Pumped;
    }

    private readonly List<Home> _homes = [];
    private readonly List<(Solids Solids, Vector3 Middle, float Radius)> _steps = [];
    private readonly Dictionary<string, Interior> _interiors = [];
    private Home? _door;

    public IEnumerable<(string Model, Interior Inside, Transform3D At)> All => _homes.Select(h => (h.Model, h.Inside, h.At));
    /// <summary>What a hand could do right now, for the screen.</summary>
    public string Hint { get; private set; } = "";

    public Homes(Settlement village)
    {
        Shader shader = GD.Load<Shader>("res://shaders/interior.gdshader"), pieces = GD.Load<Shader>("res://shaders/prop_inside.gdshader");
        foreach (string model in village.Objects.Keys.Where(Interior.Exists)) _interiors[model] = new Interior(model);
        Parallel.ForEach(_interiors.Values, inside => inside.Bake());
        foreach (var (model, inside) in _interiors)
        {
            inside.Finish();
            ShaderMaterial[] materials = [new() { Shader = shader }, new() { Shader = pieces }]; // one for each surface
            foreach (var material in materials)
            {
                bool own = material == materials[0];
                material.SetShaderParameter("atlas", own ? village.Atlas : Prop.Atlas);
                material.SetShaderParameter("atlas_normal", own ? village.AtlasNormal : Prop.AtlasNormal);
                if (!own) material.SetShaderParameter("glow_map", Prop.Glow);
                material.SetShaderParameter("shown_to", Range);
                material.SetShaderParameter("light_corner", inside.Lit.Position);
                material.SetShaderParameter("light_size", inside.Lit.Size);
                material.SetShaderParameter("day_shut", inside.Light.Shut);
                material.SetShaderParameter("day_open", inside.Light.Open);
                material.SetShaderParameter("fire", inside.Light.Fire);
            }
            foreach (var at in village.Objects[model])
            {
                var house = Show(inside.Mesh, at);
                var leaves = inside.Doors.Select(d => (Show(d.Mesh, at * d.At), d)).ToArray();
                _homes.Add(new Home { Model = model, Inside = inside, At = at, Back = at.AffineInverse(), House = house, Leaves = leaves });

                MeshInstance3D Show(Mesh mesh, Transform3D where)
                {
                    var node = new MeshInstance3D { Mesh = mesh, Transform = where };
                    for (int s = 0; s < mesh.GetSurfaceCount(); s++) node.SetSurfaceOverrideMaterial(s, materials[s]);
                    AddChild(node);
                    node.SetInstanceShaderParameter("house", new Vector4(at.Origin.X, at.Origin.Y, at.Origin.Z, at.Basis.GetEuler().Y));
                    node.SetInstanceShaderParameter("opened", 0f);
                    return node;
                }
            }
        }
        // Steps and ramps lead up to the doors.
        foreach (var (model, places) in village.Objects.Where(o => o.Key.StartsWith("Steps") || o.Key.StartsWith("Ramp")))
        {
            var root = GD.Load<PackedScene>($"res://village/{model}_LOD0.glb").Instantiate();
            var source = root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0];
            var faces = source.Mesh.GetFaces();
            root.Free();
            foreach (var at in places)
            {
                var solids = new Solids(Enumerable.Range(0, faces.Length / 3).Select(i => (at * faces[i * 3], at * faces[i * 3 + 1], at * faces[i * 3 + 2], false)));
                _steps.Add((solids, at.Origin, faces.Max(f => (at * f).DistanceTo(at.Origin)) + 1));
            }
        }
    }

    /// <summary>Something else in the village that people climb on and bump into.</summary>
    public void Add(Solids solids, Vector3 middle, float radius) => _steps.Add((solids, middle, radius));

    /// <summary>Turns doors that are on the move and shows only what is near.</summary>
    public void Update(Vector3 viewer, float delta)
    {
        foreach (var home in _homes)
        {
            bool near = home.At.Origin.DistanceTo(viewer) < Range;
            if (home.House.Visible != near) { home.House.Visible = near; foreach (var (node, _) in home.Leaves) node.Visible = near; }
            if (!home.Pumped && home.Pressed != 0) Press(home, Mathf.MoveToward(home.Pressed, 0, 0.35f * delta));
            home.Pumped = false;
            if (home.Needed > 0)
            {
                home.Needed -= delta;
                if (!home.Opening) home.Opening = home.Borrowed = true;
            }
            else if (home.Borrowed && !Blocked(home, viewer)) home.Opening = home.Borrowed = false;
            float goal = home.Opening ? 1 : 0;
            if (home.Open == goal) continue;
            home.Open = Mathf.MoveToward(home.Open, goal, Swing * delta);
            Turn(home);
        }
    }

    /// <summary>Somebody works the bellows of the house they are in.</summary>
    /// <param name="hands">Metres above their feet.</param>
    public void Pump(Vector3 feet, float hands)
    {
        if (Around(feet).FirstOrDefault(h => h.Inside.Bellows != null) is not { } home) return;
        home.Pumped = true;
        // The leather only gives so much, and nobody's hands are exactly as high as the handle when they let go of it.
        float goal = Math.Clamp(home.Inside.Bellows!.Value - (home.Back * feet).Y - hands, -0.24f, 0.28f);
        Press(home, Mathf.Lerp(home.Pressed, goal, 0.6f));
    }

    /// <summary>The player works them: how far the handle is pressed down, 0 to 1.</summary>
    public void Pump(Transform3D house, float down)
    {
        if (_homes.Find(h => h.At == house) is not { } home) return;
        home.Pumped = true;
        Press(home, Mathf.Lerp(-0.2f, 0.24f, down));
    }

    private static void Press(Home home, float much) => home.House.SetInstanceShaderParameter("pressed", home.Pressed = much);

    private static void Turn(Home home)
    {
        float open = home.Open * home.Open * (3 - 2 * home.Open);
        foreach (var (node, door) in home.Leaves)
        {
            node.Transform = home.At * door.At * new Transform3D(new Basis(Vector3.Up, door.OpenBy * open), Vector3.Zero);
            node.SetInstanceShaderParameter("opened", open);
        }
        home.House.SetInstanceShaderParameter("opened", open);
    }

    // ---------------------------------------------------------------- doors

    /// <summary>Finds the door someone is looking at.</summary>
    public void Look(Vector3 eye, Vector3 direction)
    {
        _door = null;
        float best = 0.5f; // about 60 degrees off is still looking at it
        foreach (var home in _homes)
        {
            if (home.At.Origin.DistanceTo(eye) > 14) continue;
            foreach (var (node, door) in home.Leaves)
            {
                var middle = node.Transform * door.Leaf.GetCenter();
                var to = middle - eye;
                if (new Vector2(to.X, to.Z).Length() > 2.4f || Math.Abs(to.Y) > 2.2f) continue;
                float toward = new Vector3(to.X, 0, to.Z).Normalized().Dot(new Vector3(direction.X, 0, direction.Z).Normalized());
                if (toward > best) (best, _door) = (toward, home);
            }
        }
        Hint = _door == null ? "" : _door.Opening ? Blocked(_door, eye) ? "" : "E to close the door" : "E to open the door";
    }

    /// <summary>Opens or closes the door last looked at.</summary>
    public void Use(Vector3 eye)
    {
        if (_door is { } home && !(home.Opening && Blocked(home, eye))) (home.Opening, home.Borrowed) = (!home.Opening, false);
    }

    /// <summary>Where the doors stand open that nobody will close, as x and z.</summary>
    public List<float> Store() => [.. _homes.Where(h => h.Opening && !h.Borrowed).SelectMany(h => new[] { h.At.Origin.X, h.At.Origin.Z })];
    public void Restore(List<float> open)
    {
        for (int i = 0; i + 1 < open.Count; i += 2)
            if (_homes.Find(h => h.At.Origin.X == open[i] && h.At.Origin.Z == open[i + 1]) is { } home) { (home.Opening, home.Open) = (true, 1); Turn(home); }
    }

    /// <summary>A villager comes to a door, or goes through it.</summary>
    public void LetThrough(Vector3 feet)
    {
        foreach (var home in _homes)
            if (home.At.Origin.DistanceSquaredTo(feet) < 200 && home.Leaves.Any(l => home.At * l.Door.At * l.Door.Leaf.GetCenter() is var d && new Vector2(d.X - feet.X, d.Z - feet.Z).Length() < 1.7f)) home.Needed = 0.8f;
    }

    /// <summary>For pictures and tests.</summary>
    public void OpenAll(bool open, bool now = false)
    {
        foreach (var home in _homes) { home.Opening = open; if (now) { home.Open = open ? 1 : 0; Turn(home); } }
    }

    /// <summary>Whether someone stands where the door would close.</summary>
    private static bool Blocked(Home home, Vector3 eye) => home.Inside.Doors.Any(d => Apart(d, 0, home.Back * eye) is { } gap && gap.Length() < Solids.Shoulder + 0.15f);

    /// <summary>From the nearest point of a door leaf to a person, seen from above.</summary>
    private static Vector2 Apart(Interior.Door door, float open, Vector3 p)
    {
        var local = (door.At * new Transform3D(new Basis(Vector3.Up, door.OpenBy * open), Vector3.Zero)).AffineInverse() * p;
        var near = local.Clamp(door.Leaf.Position, door.Leaf.End);
        return new Vector2(local.X - near.X, local.Z - near.Z);
    }

    // ---------------------------------------------------------------- walking

    /// <summary>The highest floor or step someone could stand on here, or minus infinity.</summary>
    public float Floor(Vector3 feet)
    {
        float best = float.NegativeInfinity;
        foreach (var home in Around(feet)) best = Math.Max(best, home.Inside.Solids.Floor(home.Back * feet) + home.At.Origin.Y);
        foreach (var (solids, middle, radius) in _steps) if (middle.DistanceTo(feet) < radius) best = Math.Max(best, solids.Floor(feet));
        return best;
    }

    /// <summary>How high the ceiling is above a point, in metres.</summary>
    public float Headroom(Vector3 from) => Around(from).Select(h => h.Inside.Solids.Ceiling(h.Back * from) + h.At.Origin.Y - from.Y).DefaultIfEmpty(float.PositiveInfinity).Min();

    /// <summary>Moves someone out of walls, furniture and doors.</summary>
    /// <param name="open">How far to take the doors for open, instead of how far they are.</param>
    public Vector3 PushOut(Vector3 feet, float? open = null)
    {
        foreach (var home in Around(feet))
        {
            var p = home.Back * feet;
            foreach (var door in home.Inside.Doors)
            {
                float ajar = open ?? home.Open;
                if (ajar is > 0 and < 1 || p.Y > door.At.Origin.Y + door.Leaf.End.Y || p.Y < door.At.Origin.Y - 1) continue; // a door on the move lets you through
                var gap = Apart(door, ajar, p);
                float d = gap.Length();
                if (d is 0 or >= Solids.Shoulder) continue;
                var turn = door.At.Basis * new Basis(Vector3.Up, door.OpenBy * ajar);
                p += turn * new Vector3(gap.X, 0, gap.Y) * ((Solids.Shoulder - d) / d);
            }
            feet = home.At * home.Inside.Solids.PushOut(p);
        }
        foreach (var (solids, middle, radius) in _steps) if (middle.DistanceTo(feet) < radius) feet = solids.PushOut(feet);
        return feet;
    }

    private IEnumerable<Home> Around(Vector3 p) => _homes.Where(h => new Vector2(p.X - h.At.Origin.X, p.Z - h.At.Origin.Z).Length() < 12);

    /// <summary>For each barn and the chapel, places under one of its beams, the middle of the colony first.</summary>
    public List<List<Vector3>> Lofts()
    {
        var lofts = new List<List<Vector3>>();
        foreach (var home in _homes.Where(h => h.Model.StartsWith("Barn") || h.Model == "Chapel"))
        {
            var beams = new List<Vector3>();
            foreach (var room in home.Inside.Rooms)
                for (float x = 0.4f - room.Half.X; x < room.Half.X - 0.3f; x += 0.06f)
                    for (float z = 0.4f - room.Half.Y; z < room.Half.Y - 0.3f; z += 0.06f)
                    {
                        float Ceiling(float dx, float dz) => home.Inside.Solids.Ceiling(new Vector3(room.Middle.X + x + dx, room.Middle.Y + 2.4f, room.Middle.Z + z + dz));
                        float up = Ceiling(0, 0);
                        // The roof slopes, beams don't.
                        if (float.IsFinite(up) && Level(0.05f, 0) && Level(-0.05f, 0) && Level(0, 0.05f) && Level(0, -0.05f)) beams.Add(new Vector3(room.Middle.X + x, up, room.Middle.Z + z));

                        bool Level(float dx, float dz) => Math.Abs(Ceiling(dx, dz) - up) < 0.01f;
                    }
            if (beams.Count == 0) continue;
            var middle = beams[beams.Count / 3];
            lofts.Add([.. beams.Where(b => Math.Abs(b.Y - middle.Y) < 0.05f).OrderBy(b => b.DistanceSquaredTo(middle)).Take(60).Select(b => home.At * b)]);
        }
        return lofts;
    }

    /// <summary>For each of the other houses, places at the ceiling near the walls of its rooms.</summary>
    public List<List<Vector3>> Corners()
    {
        var corners = new List<List<Vector3>>();
        foreach (var home in _homes.Where(h => !h.Model.StartsWith("Barn") && h.Model != "Chapel"))
        {
            var found = new List<Vector3>();
            foreach (var room in home.Inside.Rooms)
                for (int i = 0; i < 12; i++)
                {
                    // Around the room, a hand's breadth or two from the wall.
                    float turn = i * MathF.Tau / 12, x = MathF.Sin(turn), z = MathF.Cos(turn), wide = 1 / Math.Max(Math.Abs(x), Math.Abs(z));
                    var p = room.Middle + new Vector3(x * wide * (room.Half.X - 0.4f), 1, z * wide * (room.Half.Y - 0.4f));
                    // Only where nothing stands in the way below.
                    float ceiling = home.Inside.Solids.Ceiling(p);
                    if (ceiling > room.Middle.Y + 1.9f && ceiling < room.Middle.Y + 4) found.Add(home.At * (p with { Y = ceiling }));
                }
            if (found.Count > 0) corners.Add(found);
        }
        return corners;
    }

    /// <summary>The share of daylight and the firelight at a point in a room, or null under the open sky.</summary>
    public (float Day, float Fire)? LightAt(Vector3 p)
    {
        foreach (var home in Around(p))
            if (home.Back * p is var local && home.Inside.Contains(local)) return home.Inside.LightAt(local, home.Open);
        return null;
    }

    /// <summary>The direction that firelight comes from.</summary>
    public Vector3 FireFrom(Vector3 p)
    {
        foreach (var home in Around(p))
            if (home.Back * p is var local && home.Inside.Contains(local)) return home.At.Basis * home.Inside.FireFrom(local);
        return Vector3.Zero;
    }
}
