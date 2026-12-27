using System.Text.Json.Nodes;
using Godot;
using Block = (int X, int Y, int Z);

namespace BadVeggies.World;

/// <summary>
/// One cave from BadCaves, in its place on the island. It shows the finished parts until somebody hits the rock; then the parts around
/// that place are exchanged for the same surface cut into blocks, and the blocks that were hit for new ones made from the rock.
/// BadCaves' docs/format.md explains the rules.
/// </summary>
public sealed partial class Cavern : Node3D
{
    /// <summary>The layer that is still drawn where nothing of the world outside can be seen.</summary>
    public const uint Buried = 2, Both = 3;
    private const string Folder = "res://caves/";

    /// <param name="Kind">See BadCaves: ore, lamp, prop, support, rails...</param>
    /// <param name="Mineral">For ore.</param>
    public sealed record Place(string Kind, string Mineral, Vector3 At, Vector3 Normal, float Size, int Part, Vector3 Anchor)
    {
        public Node3D? Piece { get; set; }
        public OmniLight3D? Light { get; set; }
        public bool Gone { get; set; }
    }

    private sealed class Part
    {
        public required MeshInstance3D[] Levels;
        public required float[] Until;
        public required HashSet<int> Sees;
        public required bool Outside;
        public required Aabb Box;
        public readonly List<Node3D> Things = [];
        public bool InPieces;
    }

    /// <param name="Box">In the world.</param>
    /// <param name="Loose">Something that stands about, not rock.</param>
    /// <param name="Part">Which it belongs to, -1 for none.</param>
    private sealed record Body(Solids Solids, Aabb Box, int Part = -1, bool Loose = false);

    /// <summary>A place where bats sleep, and the way they fly from there.</summary>
    public sealed record Roost(string Mix, Vector3[] Perches, Vector3[] Passage);

    private readonly List<Part> _parts = [];
    private readonly Dictionary<Block, List<(int Part, MeshInstance3D Shown)>> _pieces = [];
    private readonly Dictionary<Block, (MeshInstance3D Shown, HashSet<int> Parts)> _mined = [];
    private readonly List<(int Part, Vector3[] Anchors, MeshInstance3D Shown)> _hangings = [];
    private readonly List<(int Part, Vector3[] Anchors, Node3D[] Shown)> _pools = [];
    private readonly Dictionary<object, Body> _bodies = [];
    private readonly Dictionary<MeshInstance3D, Task<Body>> _ready = []; // of the pieces, so that the first blow does not stutter
    private readonly Dictionary<string, ShaderMaterial> _paint = [];
    private readonly List<(Vector3 At, float Along)> _way = [];
    private readonly MinableRock _rock;
    private readonly Transform3D _at, _back; // copies, since plants are placed on other threads
    private readonly Island _island;
    private readonly Vector2[] _keep;
    private readonly float _width, _height; // of the mouth
    private int _part;

    public string Kind { get; }
    /// <summary>From here on the mouth is too small to be seen.</summary>
    public float Until { get; }
    public Vector3 Mouth => _at.Origin;
    /// <summary>The edge of the hole in the ground, in the world.</summary>
    public Vector2[] Hole { get; }
    public Rect2 HoleBox { get; }
    /// <summary>All of it, in the world.</summary>
    public Aabb Box { get; }
    public IReadOnlyList<Place> Places { get; }
    /// <summary>The lines on which one walks, in the world.</summary>
    public IReadOnlyList<Vector3[]> Paths { get; }

    public Cavern(string name, Island island, ShaderMaterial water)
    {
        (Name, _island) = (name, island);
        var about = JsonNode.Parse(Godot.FileAccess.GetFileAsString($"{Folder}{name}.cave.json"))!;
        Kind = (string)about["cave"]!["kind"]!;
        Transform = _at = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad((float)about["place"]!["turn"]!)), Point(about["place"]!["at"]!));
        _back = _at.AffineInverse();
        var entrance = about["entrances"]![0]!;
        Vector2[] Outline(JsonNode line) => [.. line.AsArray().Select(p => _at * new Vector3((float)p![0]!, 0, (float)p[1]!)).Select(p => new Vector2(p.X, p.Z))];
        Hole = Outline(entrance["hole"]!["outline"]!);
        _keep = Outline(entrance["keep"]!);
        (_width, _height) = ((float)entrance["width"]!, (float)entrance["height"]!);
        Until = (float)entrance["hole"]!["until"]!;
        HoleBox = Hole.Aggregate(new Rect2(Hole[0], Vector2.Zero), (r, p) => r.Expand(p));

        // How far it is to the open air along the passages.
        var ends = new Dictionary<int, float> { [-1] = 0 };
        var paths = about["paths"]!.AsArray().ToList();
        while (paths.FirstOrDefault(p => ends.ContainsKey((int)p!["from"]!)) is { } path)
        {
            float along = ends[(int)path["from"]!];
            var line = path["points"]!.AsArray().Select(p => Point(p!)).ToList();
            for (int i = 0; i < line.Count; i++)
            {
                if (i > 0) along += line[i].DistanceTo(line[i - 1]);
                _way.Add((line[i], (int)path["from"]! == -1 && line[i].Z > -0.5f ? 0 : along));
                if (i + 1 < line.Count) _way.Add((line[i].Lerp(line[i + 1], 0.5f), along + line[i].DistanceTo(line[i + 1]) / 2));
            }
            ends[(int)path["to"]!] = along;
            paths.Remove(path);
        }
        float start = _way.Where(w => w.At.Z > -1.5f).Select(w => w.Along).DefaultIfEmpty(0).Max();
        for (int i = 0; i < _way.Count; i++) _way[i] = (_way[i].At, Math.Max(_way[i].Along - start, 0));
        Paths = [.. about["paths"]!.AsArray().Select(p => p!["points"]!.AsArray().Select(q => _at * Point(q!)).ToArray())];

        var models = about["models"]!.AsArray().Select(m => Nodes((string)m!)).ToList();
        var bodies = Nodes((string)about["collision"]!);
        foreach (var p in about["parts"]!.AsArray())
        {
            string id = (string)p!["name"]!;
            var levels = p["levels"]!.AsArray();
            var part = new Part
            {
                Levels = [.. models.Select(m => Show(Lit(m[id])))],
                Until = [.. levels.Select(l => l!["until"] is { } until ? (float)until : float.PositiveInfinity)],
                Sees = [.. p["sees"]!.AsArray().Select(s => (int)s!)],
                Outside = p["outside"] is { } outside && (bool)outside,
                Box = _at * new Aabb(Point(p["min"]!), Point(p["max"]!) - Point(p["min"]!)),
            };
            _bodies[_parts.Count] = Solid(bodies[id].GetFaces(), _parts.Count);
            _parts.Add(part);
        }
        Box = _parts.Aggregate(_parts[0].Box, (b, p) => b.Merge(p.Box));

        using (var file = new MemoryStream(Godot.FileAccess.GetFileAsBytes($"{Folder}{about["mining"]!["rock"]}"))) _rock = MinableRock.Read(file);
        var blocks = Nodes((string)about["mining"]!["model"]!);
        foreach (var p in about["mining"]!["pieces"]!.AsArray())
        {
            var block = ((int)p!["block"]![0]!, (int)p["block"]![1]!, (int)p["block"]![2]!);
            if (!_pieces.TryGetValue(block, out var list)) _pieces[block] = list = [];
            list.Add(((int)p["part"]!, Ready(blocks[(string)p["name"]!], (int)p["part"]!)));
        }
        foreach (var h in about["mining"]!["hangings"]!.AsArray())
            _hangings.Add(((int)h!["part"]!, [.. h["anchors"]!.AsArray().Select(a => Point(a!))], Ready(blocks[(string)h["name"]!], (int)h["part"]!)));
        foreach (var w in about["water"]!.AsArray())
        {
            var shown = Show(models[0][(string)w!["name"]!]);
            shown.MaterialOverride = water;
            _pools.Add(((int)w["part"]!, [.. w["anchors"]!.AsArray().Select(a => Point(a!))], [shown]));
            _parts[(int)w["part"]!].Things.Add(shown);
        }
        Places = [.. about["places"]!.AsArray().Select(p => new Place((string)p!["kind"]!, (string?)p["ore"] ?? "", Point(p["at"]!), Point(p["normal"]!), (float)p["size"]!, (int)p["part"]!, p["anchor"] is { } anchor ? Point(anchor) : Point(p["at"]!)))];
        Furnish(name, about["places"]!.AsArray());
        foreach (var part in _parts) foreach (var level in part.Levels) level.Visible = false;
    }

    // ---------------------------------------------------------------- what stands in it

    /// <summary>Timber, rails, lamps and whatever miners leave behind, from BadProps. Which piece goes where is decided by make-caves.ps1.</summary>
    private void Furnish(string name, JsonArray about)
    {
        string file = $"{Folder}{name}.fittings.json";
        if (!Godot.FileAccess.FileExists(file)) return;
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cave_prop.gdshader") };
        paint.SetShaderParameter("atlas", Prop.Atlas);
        paint.SetShaderParameter("atlas_normal", Prop.AtlasNormal);
        paint.SetShaderParameter("glow_map", Prop.Glow);
        var known = new Dictionary<string, Mesh>();
        foreach (var f in JsonNode.Parse(Godot.FileAccess.GetFileAsString(file))!.AsArray())
        {
            int number = (int)f!["place"]!;
            string model = (string)f["model"]!;
            var place = Places[number];
            if (!known.TryGetValue(model, out var mesh)) known[model] = mesh = Prop.Load(model).ToMesh();
            var ahead = about[number]!["way"] is { } way ? Point(way) : place.Kind == "lamp" ? place.Normal : Nearest(place.At).At - place.At;
            var up = place.Kind == "rails" ? place.Normal.Normalized() : Vector3.Up;
            ahead = (ahead - up * up.Dot(ahead)).Normalized();
            var at = new Transform3D(new Basis(up.Cross(ahead), up, ahead), place.At);
            var shown = new MeshInstance3D { Mesh = mesh, MaterialOverride = paint, Transform = at, Layers = Both, Visible = false };
            shown.SetInstanceShaderParameter("daylight", Daylight(place.At));
            AddChild(shown);
            place.Piece = shown;
            _parts[place.Part].Things.Add(shown);
            if (place.Kind == "prop") Block(number, new Aabb(mesh.GetAabb().Position, mesh.GetAabb().Size), at);
            if (place.Kind != "lamp") continue;
            place.Light = new OmniLight3D
            {
                Position = place.At + ahead * 0.4f + Vector3.Up * 0.05f, LightColor = new Color(1, 0.76f, 0.48f), LightEnergy = 0.55f, OmniRange = 9, OmniAttenuation = 1.4f,
                LightSpecular = 0.3f, Layers = Both, Visible = false, LightVolumetricFogEnergy = 0,
            };
            AddChild(place.Light);
            _parts[place.Part].Things.Add(place.Light);
        }

        void Block(int number, Aabb box, Transform3D at)
        {
            if (box.End.Y < 0.3f) return;
            // Not where one has to walk.
            var inside = at.AffineInverse();
            if (_way.Any(w => inside * w.At is var p && new Vector2(p.X - Math.Clamp(p.X, box.Position.X, box.End.X), p.Z - Math.Clamp(p.Z, box.Position.Z, box.End.Z)).Length() < 0.6f && Math.Abs(p.Y) < 1.5f)) return;
            var there = _at * at;
            _bodies[("thing", number)] = new Body(new Solids(Solids.Box(box, there, true)), there * box, -1, true);
        }
    }

    // ---------------------------------------------------------------- where one is

    public bool InHole(float x, float z) => HoleBox.HasPoint(new Vector2(x, z)) && Geometry2D.IsPointInPolygon(new Vector2(x, z), Hole);
    /// <summary>Whether the ground has to stay as it is, because the cave is close below it.</summary>
    public bool Keeps(float x, float z) => new Vector2(x - Mouth.X, z - Mouth.Z).LengthSquared() < 900 && (Geometry2D.IsPointInPolygon(new Vector2(x, z), _keep) || Near(_keep, new Vector2(x, z), Earthworks.Step * 1.5f));

    /// <summary>Whether something is in the way of the mouth: inside the hole, up to some metres around it, or on the way in.</summary>
    public bool Before(float x, float z, float margin)
    {
        var p = new Vector2(x, z);
        if (!HoleBox.Grow(margin + 9).HasPoint(p)) return false;
        if (Geometry2D.IsPointInPolygon(p, Hole)) return true;
        if (Near(Hole, p, margin)) return true;
        var local = _back * new Vector3(x, Mouth.Y, z);
        return margin > 1 && local.Z is > 0 and < 9 && Math.Abs(local.X) < 3;
    }

    private static bool Near(Vector2[] outline, Vector2 p, float distance)
    {
        for (int i = 0; i < outline.Length; i++) if (Geometry2D.GetClosestPointToSegment(p, outline[i], outline[(i + 1) % outline.Length]).DistanceTo(p) < distance) return true;
        return false;
    }

    private (Vector3 At, float Along) Nearest(Vector3 local) => _way.MinBy(w => w.At.DistanceSquaredTo(local));

    /// <summary>How much daylight gets to a place, 0 to 1.</summary>
    private float Daylight(Vector3 local) => 0.8f * MathF.Exp(-Math.Max(Nearest(local).Along - 0.5f, 0) / 3.5f);
    public float DaylightAt(Vector3 world) => Daylight(_back * world);

    /// <summary>Whether lamps burn near a place.</summary>
    public bool LampNear(Vector3 world) => Places.Any(p => p.Light is { Visible: true } light && light.GlobalPosition.DistanceSquaredTo(world) < 81);

    /// <summary>Where the grass is worn off by whoever goes in and out: 0 to 1.</summary>
    public float Trodden(float x, float z)
    {
        var p = _back * new Vector3(x, Mouth.Y, z);
        float wide = _width * 0.5f + 0.5f + 0.35f * MathF.Sin(p.Z * 1.3f) - Math.Max(p.Z - 3, 0) * 0.12f, middle = 0.5f * MathF.Sin(p.Z * 0.45f) * Math.Clamp(p.Z / 4, 0, 1);
        return p.Z < -7 ? 0 : Noise.Smooth(0.5f, -0.4f, Math.Abs(p.X - middle) - wide) * Noise.Smooth(11, 5, p.Z);
    }

    /// <summary>Under the ceilings of the larger rooms.</summary>
    public IEnumerable<Roost> Roosts()
    {
        int number = 0;
        foreach (var room in Places.Where(p => p.Kind == "room"))
        {
            var middle = _at * room.At;
            var found = new List<(Vector3 At, float High)>();
            for (float x = -3; x <= 3; x += 0.33f)
                for (float z = -3; z <= 3; z += 0.33f)
                {
                    var high = middle + new Vector3(x, 1, z);
                    if (Ceiling(high) is var top && Floor(high) is var floor && float.IsFinite(top) && float.IsFinite(floor) && top - floor is > 2.1f and < 9) found.Add((high with { Y = top }, top - floor));
                }
            if (found.Count < 12 || Daylight(room.At) > 0.1f || number++ % 2 != 0) continue;
            var path = Paths.MinBy(p => p[^1].DistanceTo(middle))!;
            var way = path.Reverse().TakeWhile(p => p.DistanceTo(path[^1]) < 17).Select(p =>
            {
                float high = Ceiling(p + Vector3.Up) - p.Y;
                return p + Vector3.Up * (float.IsFinite(high) ? Math.Min(high * 0.72f, 3) : 1.6f);
            }).ToArray();
            if (way.Length < 3) continue;
            yield return new Roost(Kind == "mine" ? "pipistrelle:4" : "horseshoe_bat:6-9", [.. found.OrderByDescending(f => f.High).Take(found.Count / 3).Select(f => f.At)], [.. way, .. way.Reverse().Skip(1).SkipLast(1)]);
        }
    }

    // ---------------------------------------------------------------- to stand on and bump into

    /// <param name="from">Heights between which something matters: a piece of floor may be as thin as paper.</param>
    private IEnumerable<Body> Around(Vector3 p, float from, float to) => _bodies.Values.Where(b =>
        p.X > b.Box.Position.X - 0.4f && p.Z > b.Box.Position.Z - 0.4f && p.X < b.Box.End.X + 0.4f && p.Z < b.Box.End.Z + 0.4f && b.Box.End.Y >= from && b.Box.Position.Y <= to);

    public float Floor(Vector3 feet) => Around(feet, float.NegativeInfinity, feet.Y + Solids.Knee).Select(b => b.Solids.Floor(feet)).DefaultIfEmpty(float.NegativeInfinity).Max();
    public float Ceiling(Vector3 from) => Around(from, from.Y, float.PositiveInfinity).Select(b => b.Solids.Ceiling(from)).DefaultIfEmpty(float.PositiveInfinity).Min();
    public Vector3 PushOut(Vector3 feet)
    {
        // Twice, since two parts may meet in a corner.
        for (int i = 0; i < 2; i++) foreach (var body in Around(feet, feet.Y, feet.Y + Solids.Tall).OrderByDescending(b => b.Loose).ToList()) feet = body.Solids.PushOut(feet);
        return feet;
    }

    private Body Solid(Vector3[] faces, int part)
    {
        for (int i = 0; i < faces.Length; i++) faces[i] = _at * faces[i];
        var box = faces.Aggregate(new Aabb(faces[0], Vector3.Zero), (b, p) => b.Expand(p));
        return new Body(new Solids(Enumerable.Range(0, faces.Length / 3).Select(i => (faces[i * 3], faces[i * 3 + 1], faces[i * 3 + 2], false))), box, part);
    }

    // ---------------------------------------------------------------- what is shown

    /// <param name="inside">Whether the eye is in this cave.</param>
    /// <returns>Whether nothing of the world outside can be seen.</returns>
    public bool Update(Vector3 eye, bool inside)
    {
        bool near = inside || eye.DistanceTo(Mouth) < Until;
        if (inside)
        {
            float best = float.NegativeInfinity;
            foreach (var body in Around(eye, float.NegativeInfinity, eye.Y))
                if (body.Part >= 0 && body.Solids.Floor(eye) is var y && y > best) (best, _part) = (y, body.Part);
        }
        for (int i = 0; i < _parts.Count; i++)
        {
            var part = _parts[i];
            float away = Distance(part.Box, eye);
            // A tunnel that somebody dug may open views that nobody knew of.
            bool seen = near && (inside ? _parts[_part].Sees.Contains(i) || part.InPieces && away < 30 : part.Outside);
            int level = 0;
            while (level + 1 < part.Levels.Length && away > part.Until[level]) level++;
            for (int k = 0; k < part.Levels.Length; k++) part.Levels[k].Visible = seen && !part.InPieces && k == level;
            foreach (var thing in part.Things) thing.Visible = seen && away < 60;
        }
        foreach (var (block, list) in _pieces)
            foreach (var (part, shown) in list) shown.Visible = _parts[part].InPieces && !_mined.ContainsKey(block) && Seen(part);
        foreach (var (shown, parts) in _mined.Values) shown.Visible = near && (parts.Count == 0 || parts.Any(Seen));
        foreach (var (part, _, shown) in _hangings) shown.Visible = _parts[part].InPieces && Seen(part);
        return inside && !_parts[_part].Outside;

        bool Seen(int i) => near && (inside ? _parts[_part].Sees.Contains(i) || _parts[i].InPieces && Distance(_parts[i].Box, eye) < 30 : _parts[i].Outside);
    }

    private static float Distance(Aabb box, Vector3 p) => p.DistanceTo(p.Clamp(box.Position, box.End));

    // ---------------------------------------------------------------- mining

    /// <summary>The wall along a look.</summary>
    public Vector3? Aim(Vector3 eye, Vector3 look, float reach)
    {
        float best = reach;
        foreach (var body in _bodies.Where(b => b.Key is not ValueTuple<string, int> && b.Value.Box.Grow(reach).HasPoint(eye)).Select(b => b.Value))
            if (body.Solids.Along(eye, look, best) is { } away) best = away;
        return best < reach ? eye + look * best : null;
    }

    public Place? OreAt(Vector3 world) => _back * world is var p ? Places.FirstOrDefault(o => o.Kind == "ore" && !o.Gone && o.At.DistanceTo(p) < o.Size + 0.25f) : null;
    public bool Breaks(Vector3 world) => _back * world is var p && _rock.Breaks(new(p.X, p.Y, p.Z));

    /// <summary>Takes a bite out of the rock. Says how much came off, in cubic metres, and what lost its hold.</summary>
    public (float Volume, List<Place> Loose, List<Vector3> Fallen) Dig(Vector3 world, float radius)
    {
        var at = _back * world;
        return Bite([at.X, at.Y, at.Z, radius]);
    }

    private readonly List<float> _bites = [];
    /// <summary>All bites so far, for a save.</summary>
    public List<float> Store() => [.. _bites];
    /// <summary>Takes the same bites again, all at once.</summary>
    public void Restore(List<float> bites) => Bite(bites);

    /// <param name="bites">Four floats each: where, in our own space, and the radius.</param>
    private (float Volume, List<Place> Loose, List<Vector3> Fallen) Bite(List<float> bites)
    {
        var (loose, fallen) = (new List<Place>(), new List<Vector3>());
        var blocks = new SortedSet<Block>();
        float volume = 0;
        for (int i = 0; i + 3 < bites.Count; i += 4)
        {
            var one = _rock.Dig(new(bites[i], bites[i + 1], bites[i + 2]), bites[i + 3]);
            if (one.Blocks.Count == 0) continue;
            _bites.AddRange(bites[i..(i + 4)]);
            blocks.UnionWith(one.Blocks);
            volume += one.Volume;
        }
        if (blocks.Count == 0) return (0, loose, fallen);
        // Every part that reaches into one of these blocks is shown in pieces from now on.
        foreach (var block in blocks) if (_pieces.TryGetValue(block, out var list)) foreach (var (part, _) in list) TakeApart(part);
        // All blocks that changed are made anew before the next picture: their borders fit only together.
        foreach (var block in blocks) Remake(block);
        for (int i = _hangings.Count - 1; i >= 0; i--)
        {
            var (part, anchors, shown) = _hangings[i];
            if (!_parts[part].InPieces || anchors.All(Holds)) continue;
            fallen.Add(_at * (shown.Transform * shown.Mesh.GetAabb().GetCenter()));
            shown.QueueFree();
            _bodies.Remove(shown);
            _hangings.RemoveAt(i);
        }
        for (int i = _pools.Count - 1; i >= 0; i--)
        {
            if (_pools[i].Anchors.All(Holds)) continue;
            foreach (var shown in _pools[i].Shown) { _parts[_pools[i].Part].Things.Remove(shown); shown.QueueFree(); }
            _pools.RemoveAt(i);
        }
        foreach (var place in Places)
        {
            if (place.Gone || place.Kind is "room" or "dead_end" or "cave_in" || Holds(place.Anchor)) continue;
            place.Gone = true;
            loose.Add(place);
            foreach (Node3D? thing in new Node3D?[] { place.Piece, place.Light })
                if (thing != null) { _parts[place.Part].Things.Remove(thing); thing.QueueFree(); }
            (place.Piece, place.Light) = (null, null);
        }
        return (volume, loose, fallen);

        bool Holds(Vector3 anchor) => _rock.Holds(new(anchor.X, anchor.Y, anchor.Z));
    }

    /// <summary>From the finished part to its pieces, which look the same.</summary>
    private void TakeApart(int number)
    {
        var part = _parts[number];
        if (part.InPieces) return;
        part.InPieces = true;
        _bodies.Remove(number);
        foreach (var level in part.Levels) level.Visible = false;
        foreach (var (block, list) in _pieces)
            foreach (var (of, shown) in list)
            {
                if (of == number && !_mined.ContainsKey(block)) _bodies[shown] = _ready[shown].Result;
            }
        foreach (var (of, _, shown) in _hangings) if (of == number) _bodies[shown] = _ready[shown].Result;
    }

    private void Remake(Block block)
    {
        var parts = new HashSet<int>();
        if (_pieces.TryGetValue(block, out var list)) foreach (var (part, piece) in list) { parts.Add(part); piece.Visible = false; _bodies.Remove(piece); }
        if (_mined.Remove(block, out var old)) { old.Shown.QueueFree(); _bodies.Remove(block); }
        var m = _rock.Mesh(block);
        if (m.Points.Length == 0 || m.Rock.Length + m.Floor.Length == 0) return;
        var mesh = new ArrayMesh();
        foreach (var (kind, triangles) in new[] { ("rock", m.Rock), ("floor", m.Floor) })
        {
            if (triangles.Length == 0) continue;
            var map = new Dictionary<int, int>();
            var index = new int[triangles.Length];
            for (int i = 0; i < index.Length; i++)
            {
                int from = triangles[Turned(i)]; // Godot wants them clockwise
                if (!map.TryGetValue(from, out index[i])) index[i] = map[from] = map.Count;
            }
            Vector3[] points = new Vector3[map.Count], normals = new Vector3[map.Count];
            Vector2[] uvs = new Vector2[map.Count], light = new Vector2[map.Count];
            var colors = new Color[map.Count];
            foreach (var (from, to) in map)
            {
                (points[to], normals[to], uvs[to]) = (To(m.Points[from]), To(m.Normals[from]), new(m.Uvs[from].X, m.Uvs[from].Y));
                uint c = m.Colors[from];
                colors[to] = Color.Color8((byte)c, (byte)(c >> 8), (byte)(c >> 16));
                light[to] = new Vector2(LightOn(points[to]), 0);
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            (arrays[(int)Mesh.ArrayType.Vertex], arrays[(int)Mesh.ArrayType.Normal], arrays[(int)Mesh.ArrayType.TexUV], arrays[(int)Mesh.ArrayType.TexUV2], arrays[(int)Mesh.ArrayType.Color], arrays[(int)Mesh.ArrayType.Index]) = (points, normals, uvs, light, colors, index);
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, _paint.GetValueOrDefault(kind) ?? _paint["rock"]);
        }
        var shown = new MeshInstance3D { Mesh = mesh, Layers = Both };
        AddChild(shown);
        _mined[block] = (shown, parts);
        int[] all = [.. m.Rock, .. m.Floor];
        _bodies[block] = Solid([.. all.Select((_, i) => To(m.Points[all[Turned(i)]]))], parts.Count > 0 ? parts.Min() : -1);

        static int Turned(int i) => i % 3 == 0 ? i : i % 3 == 1 ? i + 1 : i - 1;
    }

    // ---------------------------------------------------------------- meshes

    private MeshInstance3D Show(Mesh mesh)
    {
        var shown = new MeshInstance3D { Mesh = mesh, Layers = Both, Visible = false };
        AddChild(shown);
        return shown;
    }

    /// <summary>A piece for later, with its collision.</summary>
    private MeshInstance3D Ready(Mesh mesh, int part)
    {
        var shown = Show(Lit(mesh));
        var faces = mesh.GetFaces();
        _ready[shown] = Task.Run(() => Solid(faces, part));
        return shown;
    }

    /// <summary>All meshes of a file by the names of their nodes, in the coordinates of the cave.</summary>
    private static Dictionary<string, Mesh> Nodes(string file)
    {
        var root = GD.Load<PackedScene>(Folder + file).Instantiate();
        var found = root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().ToDictionary(m => m.Name.ToString(), m => m.Mesh);
        root.Free();
        return found;
    }

    private float LightOn(Vector3 local)
    {
        var p = _at * local;
        bool within = local.Z < -0.3f && Math.Abs(local.X) < _width / 2 + 0.6f && local.Y < _height + 0.6f;
        return within || p.Y < _island.HeightAt(p.X, p.Z) - 0.25f ? Daylight(local) : 1;
    }

    /// <summary>The same mesh with our materials, and with the daylight that gets to each corner.</summary>
    private Mesh Lit(Mesh mesh)
    {
        var lit = new ArrayMesh();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var arrays = mesh.SurfaceGetArrays(s);
            arrays[(int)Mesh.ArrayType.TexUV2] = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(p => new Vector2(LightOn(p), 0)).ToArray();
            lit.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            lit.SurfaceSetMaterial(s, Paint(mesh.SurfaceGetMaterial(s)));
        }
        return lit;
    }

    private ShaderMaterial Paint(Material material)
    {
        if (material is ShaderMaterial done) return done;
        var source = (BaseMaterial3D)material;
        string kind = source.AlbedoTexture.ResourcePath.Contains("_floor_") ? "floor" : "rock";
        if (_paint.TryGetValue(kind, out var known)) return known;
        var paint = _paint[kind] = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cave.gdshader") };
        paint.SetShaderParameter("albedo_texture", source.AlbedoTexture);
        paint.SetShaderParameter("normal_texture", source.NormalTexture);
        paint.SetShaderParameter("rough", source.Roughness);
        return paint;
    }

    private static Vector3 To(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    private static Vector3 Point(JsonNode a) => new((float)a[0]!, (float)a[1]!, (float)a[2]!);
}
