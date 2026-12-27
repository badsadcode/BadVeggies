using Godot;

namespace BadVeggies.World;

/// <summary>
/// The inside of one building model, from BadVillages' "_inside.glb": everything that stands still as one mesh, the doors,
/// what stops a person, and how much daylight and firelight reaches each spot. All copies of a house share it.
/// Furniture comes from BadProps where res://props has a piece for the place.
/// </summary>
public sealed class Interior
{
    /// <param name="At">Closed, in the building. The hinge is the origin of its mesh.</param>
    /// <param name="OpenBy">Radians around +Y.</param>
    public sealed record Door(Mesh Mesh, Transform3D At, float OpenBy, Aabb Leaf);

    /// <param name="Middle">On the floor.</param>
    public sealed record Room(string Use, Vector3 Middle, Vector2 Half);

    private const float Cell = 0.4f, Wood = 0.42f, Ground = 0.22f; // the last two are how much light they give back

    // Where BadVillages paints flames in its atlas: swatch number nine of the bottom row.
    private static readonly Rect2 Flame = new(504 / 1024f, 968 / 1024f, 56 / 1024f, 56 / 1024f);

    private readonly List<(Vector3 A, Vector3 B, Vector3 C)> _still = [], _leaves = [];
    private readonly List<(Vector3 At, float Size)> _flames = [];
    private readonly float[] _indoors;
    private readonly Vector3[] _corners;
    private readonly int _props; // the first corner that belongs to a piece from BadProps
    private Vector4[] _shut = [], _open = [], _fire = [];
    private Vector3I _cells;

    /// <summary>The first surface has the village's own picture, the second, if there is one, that of BadProps.</summary>
    public Mesh Mesh { get; private set; } = null!;
    public IReadOnlyList<Door> Doors { get; }
    public IReadOnlyList<Room> Rooms { get; }
    public Solids Solids { get; }
    /// <summary>Everything that stands in the rooms, by its name, such as Bed_1.</summary>
    public IReadOnlyDictionary<string, (Furnishing What, Transform3D At)> Furniture { get; }
    /// <summary>The box the light was worked out for.</summary>
    public Aabb Lit { get; private set; }
    /// <summary>Daylight with the doors shut, with them open, and firelight. The colour is the direction it comes from, alpha how much.</summary>
    public (Texture3D Shut, Texture3D Open, Texture3D Fire) Light { get; private set; }

    /// <summary>How high the handle of the bellows is, if there are any.</summary>
    public float? Bellows { get; }

    private readonly Godot.Collections.Array _arrays = [];

    public static bool Exists(string model) => ResourceLoader.Exists($"res://village/{model}_inside.glb");

    public Interior(string model)
    {
        var root = GD.Load<PackedScene>($"res://village/{model}_inside.glb").Instantiate();
        var about = root.FindChildren("*", "", true, false).Prepend(root).Select(n => n.HasMeta("extras") ? n.GetMeta("extras").AsGodotDictionary() : []).First(d => d.ContainsKey("rooms"));
        Rooms = [.. about["rooms"].AsGodotArray().Select(r => r.AsGodotDictionary()).Select(r => (M: r["middle"].AsFloat32Array(), H: r["half"].AsFloat32Array(), Use: r["use"].AsString()))
            .Select(r => new Room(r.Use, new Vector3(r.M[0], r.M[1], r.M[2]), new Vector2(r.H[0], r.H[1])))];

        var solid = new List<(Vector3, Vector3, Vector3, bool)>();
        var furniture = new Dictionary<string, (Furnishing, Transform3D)>();
        var doors = new List<Door>();
        List<Vector3> corners = [], normals = [];
        List<Vector2> uvs = [];
        List<Color> colors = [];
        var pieces = new List<(Prop Prop, Transform3D At)>();
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
        {
            var at = Transform3D.Identity;
            for (Node3D? n = node; n != null && n != root; n = n.GetParent() as Node3D) at = n.Transform * at;
            var arrays = node.Mesh.SurfaceGetArrays(0);
            var p = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int[] index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary().TryGetValue("openBy", out var by))
            {
                doors.Add(new Door(Leaf(arrays), at, by.AsSingle(), node.Mesh.GetAabb()));
                for (int i = 0; i < index.Length; i += 3) _leaves.Add((at * p[index[i]], at * p[index[i + 1]], at * p[index[i + 2]]));
                continue;
            }
            if (node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary().TryGetValue("prop", out var prop))
            {
                if (Prop.Exists($"{model}_{node.Name}"))
                {
                    var piece = Prop.Load($"{model}_{node.Name}");
                    furniture[node.Name] = (piece.What, at);
                    pieces.Add((piece, at));
                    var low = piece.Corners.Aggregate((a, b) => a.Min(b));
                    var size = piece.Corners.Aggregate((a, b) => a.Max(b)) - low;
                    if (low.Y + size.Y > 0.12f) solid.AddRange(Solids.Box(new Aabb(low, size), at, true));
                    continue;
                }
                furniture[node.Name] = (Furnishing.From(prop.AsGodotDictionary()), at);
            }
            var normal = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var color = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            bool part = node.Name.ToString() is var name && (name.StartsWith("Storey") || name == "Roof");
            foreach (int i in index) { corners.Add(at * p[i]); normals.Add((at.Basis * normal[i]).Normalized()); uvs.Add(uv[i]); colors.Add(color.Length > 0 ? color[i] : Colors.White); }
            if (part)
                for (int i = 0; i < index.Length; i += 3) solid.Add((at * p[index[i]], at * p[index[i + 1]], at * p[index[i + 2]], false));
            else if (node.Mesh.GetAabb() is { } box && box.End.Y > 0.12f) solid.AddRange(Solids.Box(box, at, true));
        }
        root.Free();
        _props = corners.Count;
        var burning = new List<(int From, int Count)>();
        var pressed = new List<(int From, float[] Much)>();
        foreach (var (piece, at) in pieces)
        {
            burning.AddRange(piece.Flames.Select(f => (f.From + corners.Count, f.Count)));
            if (piece.What.Type == "bellows")
            {
                pressed.Add((corners.Count, Gives(piece)));
                Bellows = (at * new Vector3(0, piece.What.Size.Y - 0.02f, 0)).Y;
            }
            corners.AddRange(piece.Corners.Select(p => at * p));
            normals.AddRange(piece.Normals.Select(n => (at.Basis * n).Normalized()));
            uvs.AddRange(piece.UVs);
            colors.AddRange(piece.Colors);
        }
        Doors = doors;
        Furniture = furniture;
        Solids = new Solids(solid);
        _corners = [.. corners];
        _indoors = new float[_corners.Length / 3];

        var second = new Vector2[_corners.Length]; // x: how much of a room's wall it is, y: metres above the foot of a flame, or below 0 how much it goes down with the handle of the bellows
        for (int i = 0; i < _corners.Length; i += 3)
            if (i < _props ? !IsFlame(uvs, i) : !burning.Any(f => i >= f.From && i < f.From + f.Count)) _still.Add((_corners[i], _corners[i + 1], _corners[i + 2]));
        FindFlames(uvs, second);
        foreach (var (from, count) in burning)
        {
            var fire = _corners[from..(from + count)];
            float foot = fire.Min(p => p.Y), top = fire.Max(p => p.Y);
            var middle = fire.Aggregate((a, b) => a + b) / count;
            for (int k = from; k < from + count; k++) second[k].Y = _corners[k].Y - foot + 0.001f;
            _flames.Add((middle with { Y = (top + foot) / 2 }, Math.Max(top - foot, fire.Max(p => new Vector2(p.X - middle.X, p.Z - middle.Z).Length()) * 1.6f) * (count > 45 ? 1.5f : 1))); // a hearth lights the room, a candle its table
        }
        foreach (var (from, much) in pressed) for (int k = 0; k < much.Length; k++) second[from + k].Y = -much[k];
        _arrays.Resize((int)Mesh.ArrayType.Max);
        _arrays[(int)Mesh.ArrayType.Vertex] = _corners;
        _arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        _arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        _arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        _arrays[(int)Mesh.ArrayType.TexUV2] = second;
    }

    /// <summary>
    /// How much each corner of the bellows goes down when the handle does, 0 to 1: the upper board turns around its front end, the
    /// leather folds up under it, and the rest stays. The measures are those of Hearths.Bellows in BadProps.
    /// </summary>
    private static float[] Gives(Prop piece)
    {
        var size = piece.What.Size;
        float length = size.Z - 0.05f, back = size.Z / 2, tail = back - length * 0.06f, nose = back - length * 0.7f, gape = Math.Min(0.3f, length * 0.6f), low = size.Y - gape - 0.054f;
        return [.. piece.Corners.Select(p =>
        {
            float along = Math.Max(p.Z - nose, 0), open = gape * Mathf.Lerp(0.16f, 1, Math.Min(along / (tail - nose), 1));
            return along / (back - nose) * Math.Clamp((p.Y - low) / open, 0, 1);
        })];
    }

    /// <summary>A door's mesh, told which of its sides look into the room.</summary>
    private static ArrayMesh Leaf(Godot.Collections.Array arrays)
    {
        arrays[(int)Mesh.ArrayType.TexUV2] = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array().Select(n => new Vector2(n.Z > 0.5f ? 2 : 1, 0)).ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static bool IsFlame(List<Vector2> uvs, int i) => Flame.HasPoint(uvs[i]) && Flame.HasPoint(uvs[i + 1]) && Flame.HasPoint(uvs[i + 2]);

    /// <summary>Flames share their colour with gilded things, but only flames and embers are pieces that end in a single point right above their middle.</summary>
    private void FindFlames(List<Vector2> uvs, Vector2[] second)
    {
        var piece = new Dictionary<Vector3I, int>();
        var members = new Dictionary<int, List<int>>();
        for (int i = 0; i < _props; i += 3)
        {
            if (!IsFlame(uvs, i)) continue;
            Vector3I[] keys = [.. Enumerable.Range(i, 3).Select(k => (Vector3I)(_corners[k] * 1000).Round())];
            int into = i;
            foreach (var key in keys) if (piece.TryGetValue(key, out int other)) into = Math.Min(into, other);
            List<int> all = [i, i + 1, i + 2];
            foreach (int old in keys.Where(piece.ContainsKey).Select(k => piece[k]).Distinct().ToList()) if (members.Remove(old, out var more)) all.AddRange(more);
            members[into] = all;
            foreach (int k in all) piece[(Vector3I)(_corners[k] * 1000).Round()] = into;
        }
        foreach (var all in members.Values)
        {
            float top = all.Max(k => _corners[k].Y), foot = all.Min(k => _corners[k].Y);
            var tips = all.Where(k => _corners[k].Y > top - 0.002f).Select(k => _corners[k]).ToList();
            var middle = all.Aggregate(Vector3.Zero, (sum, k) => sum + _corners[k]) / all.Count;
            float width = all.Max(k => new Vector2(_corners[k].X - middle.X, _corners[k].Z - middle.Z).Length());
            if (tips.Any(t => t.DistanceTo(tips[0]) > 0.002f) || new Vector2(tips[0].X - middle.X, tips[0].Z - middle.Z).Length() > width * 0.4f) continue;
            foreach (int k in all) second[k].Y = _corners[k].Y - foot + 0.001f;
            _flames.Add((middle with { Y = (top + foot) / 2 }, Math.Max(top - foot, width * 1.6f)));
        }
    }

    // ---------------------------------------------------------------- light

    /// <summary>
    /// Follows light into the rooms: rays from every spot tell how much sky it sees and which other spots shine on it, and a few
    /// rounds of that make the light bounce. Safe to call from any thread.
    /// </summary>
    public void Bake()
    {
        var still = new Rays(_still);
        var leaves = new Rays(_leaves);
        const int rays = 256, bounces = 5;
        var directions = new Vector3[rays];
        for (int i = 0; i < rays; i++)
        {
            float y = 1 - 2 * (i + 0.5f) / rays, r = MathF.Sqrt(1 - y * y), a = i * 2.39996323f;
            directions[i] = new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r);
        }

        // A wall is indoors if it faces a room and hardly any way out leads from it.
        Parallel.For(0, _indoors.Length, t =>
        {
            Vector3 a = _corners[t * 3], b = _corners[t * 3 + 1], c = _corners[t * 3 + 2], normal = (c - a).Cross(b - a).Normalized();
            var front = (a + b + c) / 3 + normal * 0.1f;
            if (!Rooms.Any(r => Over(r, front, 0.15f))) return;
            int out_ = 0, all = 0;
            foreach (var p in (Vector3[])[(a + b + c) / 3, a * 0.7f + b * 0.15f + c * 0.15f, a * 0.15f + b * 0.7f + c * 0.15f, a * 0.15f + b * 0.15f + c * 0.7f])
                for (int k = 0; k < rays; k += 5)
                {
                    var d = directions[k];
                    if (d.Dot(normal) <= 0) continue;
                    all++;
                    var from = p + normal * 0.02f;
                    if (float.IsInfinity(still.Hit(from, d)) && float.IsInfinity(leaves.Hit(from, d))) out_++;
                }
            _indoors[t] = all == 0 ? 0 : 1 - Mathf.SmoothStep(0.25f, 0.45f, out_ / (float)all);
        });

        Vector3 min = Vector3.Inf, max = -Vector3.Inf;
        foreach (var room in Rooms)
        {
            min = min.Min(room.Middle - new Vector3(room.Half.X, 0, room.Half.Y));
            max = max.Max(room.Middle + new Vector3(room.Half.X, 0, room.Half.Y));
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    var from = room.Middle + new Vector3(room.Half.X * i * 0.45f, 0.3f, room.Half.Y * j * 0.45f);
                    if (still.Hit(from, Vector3.Up) is var up && up < 12) max.Y = Math.Max(max.Y, from.Y + up);
                }
        }
        _cells = (Vector3I)((max - min) / Cell).Ceil().Max(Vector3.One);
        Lit = new Aabb(min, max - min);
        var step = Lit.Size / _cells;
        int count = _cells.X * _cells.Y * _cells.Z;
        var inside = new bool[count];
        var seen = new int[count * rays]; // the spot a ray ends at, -1 for the sky, -2 for the ground outside
        var leaf = new bool[count * rays];
        var flame = new Vector4[count];
        Parallel.For(0, count, i =>
        {
            var p = At(i);
            if (!Rooms.Any(r => p.Y > r.Middle.Y && Over(r, p, 0)) || float.IsInfinity(still.Hit(p, Vector3.Up))) return;
            inside[i] = true;
            for (int k = 0; k < rays; k++)
            {
                float far = still.Hit(p, directions[k]), door = leaves.Hit(p, directions[k], far);
                leaf[i * rays + k] = door < far;
                seen[i * rays + k] = float.IsInfinity(far) ? directions[k].Y > 0 ? -1 : -2 : Index(p + directions[k] * Math.Max(far - 0.1f, 0));
            }
            foreach (var (at, size) in _flames)
            {
                var to = at - p;
                float d = to.Length();
                if (d > 0.05f && still.Hit(p, to / d, d - size * 0.5f) < d - size * 0.5f) continue;
                float strength = size * 1.6f / (d * d + 0.15f);
                var toward = to / Math.Max(d, 0.01f) * strength * 0.6f;
                flame[i] += new Vector4(toward.X, toward.Y, toward.Z, strength * 0.6f);
            }
        });
        _shut = Bounce(false, false);
        _open = Bounce(true, false);
        _fire = Bounce(false, true);

        Vector4[] Bounce(bool open, bool fire)
        {
            var light = new Vector4[count];
            for (int round = 0; round < bounces; round++)
            {
                var last = light;
                light = new Vector4[count];
                Parallel.For(0, count, i =>
                {
                    if (!inside[i]) return;
                    var sum = Vector4.Zero;
                    for (int k = 0; k < rays; k++)
                    {
                        int hit = leaf[i * rays + k] && !open ? i : seen[i * rays + k];
                        float bright = hit switch { -1 => fire ? 0 : 1, -2 => fire ? 0 : Ground, _ => Wood * last[hit].W };
                        sum += new Vector4(directions[k].X, directions[k].Y, directions[k].Z, 1) * bright;
                    }
                    light[i] = sum / rays + (fire ? flame[i] : Vector4.Zero);
                });
            }
            Spread(light);
            return light;
        }

        // Spots inside walls take the light of their neighbours, or it would get dark along every wall.
        void Spread(Vector4[] light)
        {
            var known = (bool[])inside.Clone();
            for (int round = 0; round < 4; round++)
            {
                var before = (bool[])known.Clone();
                for (int i = 0; i < count; i++)
                {
                    if (before[i]) continue;
                    var sum = Vector4.Zero;
                    int n = 0;
                    foreach (int j in Beside(i)) if (before[j]) { sum += light[j]; n++; }
                    if (n > 0) (light[i], known[i]) = (sum / n, true);
                }
            }
        }

        IEnumerable<int> Beside(int i)
        {
            int x = i % _cells.X, y = i / _cells.X % _cells.Y, z = i / _cells.X / _cells.Y;
            if (x > 0) yield return i - 1;
            if (x < _cells.X - 1) yield return i + 1;
            if (y > 0) yield return i - _cells.X;
            if (y < _cells.Y - 1) yield return i + _cells.X;
            if (z > 0) yield return i - _cells.X * _cells.Y;
            if (z < _cells.Z - 1) yield return i + _cells.X * _cells.Y;
        }

        Vector3 At(int i) => min + new Vector3(i % _cells.X + 0.5f, i / _cells.X % _cells.Y + 0.5f, i / _cells.X / _cells.Y + 0.5f) * step;
    }

    /// <summary>Hands the results to the graphics card. Main thread only.</summary>
    public void Finish()
    {
        var second = _arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        for (int i = 0; i < second.Length; i++) second[i].X = _indoors[i / 3];
        _arrays[(int)Mesh.ArrayType.TexUV2] = second;
        var mesh = new ArrayMesh();
        Surface(0, _props);
        if (_props < _corners.Length) Surface(_props, _corners.Length);
        Mesh = mesh;
        Light = (Texture(_shut), Texture(_open), Texture(_fire));

        void Surface(int from, int to)
        {
            var part = new Godot.Collections.Array();
            part.Resize((int)Mesh.ArrayType.Max);
            part[(int)Mesh.ArrayType.Vertex] = _corners[from..to];
            part[(int)Mesh.ArrayType.Normal] = _arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()[from..to];
            part[(int)Mesh.ArrayType.TexUV] = _arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()[from..to];
            part[(int)Mesh.ArrayType.Color] = _arrays[(int)Mesh.ArrayType.Color].AsColorArray()[from..to];
            part[(int)Mesh.ArrayType.TexUV2] = second[from..to];
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, part);
        }

        Texture3D Texture(Vector4[] light)
        {
            var layers = new Godot.Collections.Array<Image>();
            int area = _cells.X * _cells.Y;
            for (int z = 0; z < _cells.Z; z++)
            {
                byte[] bytes = new byte[area * 8];
                for (int i = 0; i < area; i++)
                    for (int c = 0; c < 4; c++) BitConverter.TryWriteBytes(bytes.AsSpan(i * 8 + c * 2), (Half)light[z * area + i][c]);
                layers.Add(Image.CreateFromData(_cells.X, _cells.Y, false, Image.Format.Rgbah, bytes));
            }
            var texture = new ImageTexture3D();
            texture.Create(Image.Format.Rgbah, _cells.X, _cells.Y, _cells.Z, false, layers);
            return texture;
        }
    }

    /// <summary>Whether a point of the building is in one of its rooms.</summary>
    public bool Contains(Vector3 p) => Lit.HasPoint(p) && Rooms.Any(r => Over(r, p, 0.15f));

    private static bool Over(Room room, Vector3 p, float margin) => Math.Abs(p.X - room.Middle.X) < room.Half.X + margin && Math.Abs(p.Z - room.Middle.Z) < room.Half.Y + margin;

    /// <summary>How much daylight, as a share of what falls on an open field, and how much firelight there is at a point.</summary>
    public (float Day, float Fire) LightAt(Vector3 p, float open)
    {
        int i = Index(p);
        return (1 - MathF.Exp(-0.15f - 24 * Mathf.Lerp(_shut[i].W, _open[i].W, open)), _fire[i].W); // as in the shader
    }

    /// <summary>Where the firelight at a point comes from.</summary>
    public Vector3 FireFrom(Vector3 p) => _fire[Index(p)] is var f ? new Vector3(f.X, f.Y, f.Z) : default;

    private int Index(Vector3 p)
    {
        var c = (Vector3I)((p - Lit.Position) / Lit.Size * _cells).Floor().Clamp(Vector3.Zero, _cells - Vector3I.One);
        return (c.Z * _cells.Y + c.Y) * _cells.X + c.X;
    }
}
