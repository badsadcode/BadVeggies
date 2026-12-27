using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// The village by the inlet, a BadVillages export: its models, where they stand, the ground it was graded into, a picture
/// of its roads and fields, and a map of where nothing wild grows. Only files are shared; make-village.ps1 makes them.
/// </summary>
public sealed class Settlement
{
    /// <summary>The middle of the square of land that village/land.r32 was cut from.</summary>
    public const float X = 640, Z = 720;
    /// <summary>Whether a sample of the island lies in that square. Its ground was graded with the houses on it, so rivers go round.</summary>
    public static bool Owns(int i, int j) => Math.Abs(i * Island.Spacing - Island.Width / 2 - X) <= 128 && Math.Abs(j * Island.Spacing - Island.Width / 2 - Z) <= 128;
    /// <summary>Where the saw bench stands, and how it is turned. It is our own, not from BadVillages.</summary>
    public static readonly Transform3D SawBench = new(new Basis(Vector3.Up, 0.15f), new Vector3(X + 9, 0, Z + 14));
    private const string Folder = "res://village/";

    /// <param name="Kind">House, Tavern, Smithy, Barn, Chapel or PostMill.</param>
    /// <param name="Turn">Around +Y; the door is on +Z before turning.</param>
    public readonly record struct Wall(string Kind, Vector2 Centre, Vector2 Half, float Turn);

    private readonly byte[] _clearing, _ground;
    private readonly int _clearingSide, _groundSide;
    private readonly List<Wall> _walls = [], _closed = [];

    public IReadOnlyList<Wall> Walls => _walls;
    /// <summary>The ground seen from above, RGBA. Fields and beds are opaque.</summary>
    public (byte[] Pixels, int Side) Picture => (_ground, _groundSide);
    public float Size { get; }
    public Texture2D Ground { get; }
    public Texture2D Atlas { get; }
    public Texture2D AtlasNormal { get; }
    /// <summary>Every model with its transforms in the world, trees left out.</summary>
    public IReadOnlyDictionary<string, List<Transform3D>> Objects { get; }
    private readonly Dictionary<string, Furnishing> _about = [];
    /// <summary>The names of the BadProps pieces that stand in for a model, taking turns. Empty if it keeps its own.</summary>
    public static string[] StandIns(string model) => [.. Enumerable.Range(1, 9).Select(i => $"{model}_{i}").TakeWhile(Prop.Exists)];
    /// <summary>What is known about one of the objects that people use.</summary>
    public Furnishing About(string model, int number) => StandIns(model) is { Length: > 0 } pieces ? Prop.Load(pieces[number % pieces.Length]).What is { Type: not "" } what ? what : throw new InvalidDataException($"{model}: the piece does not say what it is") : _about[model];
    /// <summary>Trees and bushes the village wants. BadVeggies has nicer ones than BadVillages.</summary>
    public IReadOnlyList<(string Kind, Transform3D At)> Trees { get; }

    /// <summary>Loads the village and lets the island take over its ground. Has to happen before anything reads the heights.</summary>
    public Settlement(Island island)
    {
        using var layout = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Folder + "village.layout.json"));
        Size = layout.RootElement.GetProperty("size").GetSingle();
        Ground = GD.Load<Texture2D>(Folder + "village_ground.png");
        Atlas = GD.Load<Texture2D>(Folder + "slavic_atlas.png");
        AtlasNormal = GD.Load<Texture2D>(Folder + "slavic_atlas_normal.png");
        (_ground, _groundSide) = Pixels(Ground, Image.Format.Rgba8);
        (_clearing, _clearingSide) = Pixels(GD.Load<Texture2D>(Folder + "village_clearing.png"), Image.Format.L8);

        var objects = new Dictionary<string, List<Transform3D>>();
        var trees = new List<(string, Transform3D)>();
        foreach (var group in layout.RootElement.GetProperty("objects").EnumerateArray())
        {
            string model = group.GetProperty("model").GetString()!;
            var places = group.GetProperty("at").EnumerateArray().Select(Place).ToList();
            if (model.StartsWith("Tree") || model == "Bush") trees.AddRange(places.Select(p => (model, p)));
            else objects[model] = places;
            if (group.TryGetProperty("prop", out var prop)) _about[model] = Furnishing.From(Json.ParseString(prop.GetRawText()).AsGodotDictionary());
        }
        objects["SawBench"] = [SawBench];
        (Objects, Trees) = (objects, trees);
        foreach (var building in layout.RootElement.GetProperty("buildings").EnumerateArray())
        {
            float[] w = [.. building.GetProperty("walls").EnumerateArray().Select(v => v.GetSingle())];
            var wall = new Wall(building.GetProperty("kind").GetString()!, new Vector2(w[0] + X, w[1] + Z), new Vector2(w[2], w[3]), w[4]);
            _walls.Add(wall);
            if (!Interior.Exists(building.GetProperty("model").GetString()!)) _closed.Add(wall);
        }
        island.Settle(MemoryMarshal.Cast<byte, float>(Godot.FileAccess.GetFileAsBytes(Folder + "village.heights.r32")).ToArray(), X, Z, Cleared);

        static Transform3D Place(JsonElement at)
        {
            float[] v = [.. at.EnumerateArray().Select(n => n.GetSingle())];
            var turn = new Basis(new Quaternion(v[3], v[4], v[5], v[6]).Normalized());
            return new Transform3D(turn.Column0 * v[7], turn.Column1 * v[8], turn.Column2 * v[9], new Vector3(v[0] + X, v[1], v[2] + Z));
        }

        static (byte[], int) Pixels(Texture2D texture, Image.Format format)
        {
            var image = texture.GetImage();
            image.ClearMipmaps();
            image.Convert(format);
            return (image.GetData(), image.GetWidth());
        }
    }

    /// <summary>0 in the wild, 1 where people live and work.</summary>
    public float Cleared(float x, float z) => Pixel(_clearingSide, x, z) is { } p ? _clearing[p] / 255f : 0;

    /// <summary>How little grass is left on roads, fields and around walls, 0 to 1.</summary>
    public float Worn(float x, float z) => Pixel(_groundSide, x, z) is { } p ? _ground[p * 4 + 3] / 255f : 0;

    private int? Pixel(int side, float x, float z)
    {
        float u = (x - X) / Size + 0.5f, v = (z - Z) / Size + 0.5f;
        return u is < 0 or >= 1 || v is < 0 or >= 1 ? null : (int)(v * side) * side + (int)(u * side);
    }

    /// <summary>Metres to the nearest building, 0 inside one.</summary>
    public float ToWall(float x, float z) => _walls.Min(w => ((Local(w, x, z).Abs() - w.Half).Max(Vector2.Zero)).Length());

    /// <summary>Moves someone who would step into a building without rooms back out through the nearest wall. <see cref="Homes"/> looks after the others.</summary>
    public Vector3 KeepOut(Vector3 position)
    {
        const float shoulder = 0.4f;
        foreach (var wall in _closed)
        {
            var p = Local(wall, position.X, position.Z);
            var inside = wall.Half + Vector2.One * shoulder - p.Abs();
            if (inside.X <= 0 || inside.Y <= 0) continue;
            if (inside.X < inside.Y) p.X += inside.X * (p.X < 0 ? -1 : 1); else p.Y += inside.Y * (p.Y < 0 ? -1 : 1);
            var (sin, cos) = MathF.SinCos(wall.Turn);
            position.X = wall.Centre.X + cos * p.X + sin * p.Y;
            position.Z = wall.Centre.Y - sin * p.X + cos * p.Y;
        }
        return position;
    }

    private static Vector2 Local(in Wall wall, float x, float z)
    {
        var (sin, cos) = MathF.SinCos(wall.Turn);
        float dx = x - wall.Centre.X, dz = z - wall.Centre.Y;
        return new Vector2(cos * dx - sin * dz, sin * dx + cos * dz);
    }
}

/// <summary>Draws the village: one multimesh per model and level. Like the forest's, its shader picks the level for every single copy.</summary>
public sealed partial class SettlementView : Node3D
{
    private readonly Settlement _village;
    private readonly List<(GeometryInstance3D Node, float From, float To)> _levels = [];
    private readonly Node3D _sails = new();

    /// <param name="stretch">Multiplies the exported switch distances, as for plants.</param>
    public SettlementView(Settlement village, float stretch)
    {
        _village = village;
        var shader = GD.Load<Shader>("res://shaders/building.gdshader");
        foreach (var (model, places) in village.Objects)
        {
            if (model == "Crops") continue; // Farm plants real ones
            if (Settlement.StandIns(model) is { Length: > 0 } pieces)
            {
                for (int i = 0; i < pieces.Length; i++)
                {
                    float near = 0;
                    foreach (var (piece, until) in Prop.Levels(pieces[i]))
                    {
                        var (paint, to) = (Paint(GD.Load<Shader>("res://shaders/prop.gdshader"), Prop.Atlas, Prop.AtlasNormal, near, until * stretch), until * stretch);
                        var node = Many(piece.ToMesh(), [.. places.Where((_, n) => n % pieces.Length == i)]);
                        node.MaterialOverride = paint;
                        _levels.Add((node, near, to));
                        near = to;
                    }
                }
                continue;
            }
            float from = Interior.Exists(model) ? Homes.Range : 0;
            for (int level = 0; ResourceLoader.Exists($"res://village/{model}_LOD{level}.glb"); level++)
            {
                var root = GD.Load<PackedScene>($"res://village/{model}_LOD{level}.glb").Instantiate();
                var source = root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0];
                float to = source.HasMeta("extras") && source.GetMeta("extras").AsGodotDictionary().TryGetValue("maxDistance", out var distance) ? distance.AsSingle() * stretch : 1e6f;
                var material = Paint(shader, village.Atlas, village.AtlasNormal, from, to);
                GeometryInstance3D node;
                if (model == "WindmillSails")
                {
                    node = new MeshInstance3D { Mesh = source.Mesh };
                    _sails.Transform = places[0];
                    _sails.AddChild(node);
                }
                else node = Many(source.Mesh, places);
                node.MaterialOverride = material;
                _levels.Add((node, from, to));
                root.Free();
                from = to;
            }
        }
        AddChild(_sails);

        MultiMeshInstance3D Many(Mesh mesh, IReadOnlyList<Transform3D> places)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = places.Count };
            for (int i = 0; i < places.Count; i++) many.SetInstanceTransform(i, places[i]);
            var node = new MultiMeshInstance3D { Multimesh = many };
            AddChild(node);
            return node;
        }

        static ShaderMaterial Paint(Shader shader, Texture2D atlas, Texture2D normal, float from, float to)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("atlas", atlas);
            material.SetShaderParameter("atlas_normal", normal);
            material.SetShaderParameter("shown_from", from);
            material.SetShaderParameter("shown_to", to);
            return material;
        }
    }

    public void Update(Vector3 viewer, float delta)
    {
        _sails.RotateObjectLocal(Vector3.Back, -0.5f * delta);
        float half = _village.Size / 2, dx = Math.Abs(viewer.X - Settlement.X), dz = Math.Abs(viewer.Z - Settlement.Z);
        float nearest = new Vector2(Math.Max(dx - half, 0), Math.Max(dz - half, 0)).Length(), farthest = new Vector3(dx + half, viewer.Y, dz + half).Length();
        foreach (var (node, from, to) in _levels) node.Visible = nearest < to && farthest > from * 0.92f;
    }
}
