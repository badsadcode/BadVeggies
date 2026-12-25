using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>What all boats of one kind share: the shapes, the .ship.json that BadShipyard writes beside them, and what one can stand on.</summary>
public sealed class ShipModel
{
    public const string Folder = "res://boats/";

    /// <param name="At">Where the part is.</param>
    /// <param name="Stand">Where a person stands to use it.</param>
    public sealed record Post(string Id, string Type, Vector3 At, Vector3 Stand);
    public sealed record Control(string Id, string Part, string UsedAt, string Kind, float Min, float Max, float Rest, float Seconds, bool Loop);

    public string Kind { get; }
    public string Name { get; }
    public float Length { get; }
    public float Beam { get; }
    public float Draft { get; }
    public float Mass { get; }
    public float Stiffness { get; } // metacentric height, metres
    public PackedScene Scene { get; }
    /// <summary>Meshes by the name of their node, from near to far, and how far each set is meant to be seen.</summary>
    public (Dictionary<string, Mesh> Meshes, float Until)[] Levels { get; }
    public Solids Solids { get; }
    public IReadOnlyList<Post> Posts { get; }
    public IReadOnlyList<Control> Controls { get; }
    /// <summary>How wide the inside is, by station and height, and the range it covers: aft, fore, lowest, highest.</summary>
    public Image Inside { get; }
    public Vector4 InsideRange { get; }

    /// <summary>Metres from the middle to the planks at a place in the boat. A raft has no sides, only an edge.</summary>
    public float HalfWidth(float z, float y)
    {
        if (z <= InsideRange.X || z >= InsideRange.Y) return 0;
        float u = (z - InsideRange.X) / (InsideRange.Y - InsideRange.X) * (_widths[0].Length - 1), v = Math.Clamp((y - InsideRange.Z) / (InsideRange.W - InsideRange.Z), 0, 1) * (_widths.Length - 1);
        int i = Math.Min((int)u, _widths[0].Length - 2), j = Math.Min((int)v, _widths.Length - 2);
        float width = Mathf.Lerp(Mathf.Lerp(_widths[j][i], _widths[j][i + 1], u - i), Mathf.Lerp(_widths[j + 1][i], _widths[j + 1][i + 1], u - i), v - j);
        return _raft ? Beam / 2 : width;
    }
    /// <summary>Where the stem meets the water, and the length from there to the stern.</summary>
    public Vector2 Waterline
    {
        get
        {
            float bow = InsideRange.Y;
            while (bow > 0 && HalfWidth(bow, 0) < 0.03f) bow -= 0.05f;
            return new Vector2(bow, bow - InsideRange.X);
        }
    }
    private readonly float[][] _widths;
    private readonly bool _raft;

    /// <summary>A sail on a yard, which wants the wind from behind.</summary>
    public bool Square => Controls.Any(c => c is { Id: "sail_raise", Kind: "slide" });
    public bool Sails => Controls.Any(c => c.Id == "sail_raise");
    public bool Rows => Controls.Any(c => c.Loop);
    /// <summary>Where the boat is steered from.</summary>
    public Post Helm { get; }

    public ShipModel(string kind)
    {
        Kind = kind;
        using var file = JsonDocument.Parse(Godot.FileAccess.GetFileAsString($"{Folder}{kind}.ship.json"));
        var data = file.RootElement;
        Name = data.GetProperty("name").GetString()!;
        float Number(JsonElement e, string name) => e.GetProperty(name).GetSingle();
        var size = data.GetProperty("size");
        (Length, Beam, Draft) = (Number(size, "length"), Number(size, "beam"), Number(size, "draft"));
        var physics = data.GetProperty("physics");
        (Mass, Stiffness) = (Number(physics, "mass"), Number(physics, "metacentricHeight"));

        Scene = GD.Load<PackedScene>(Folder + data.GetProperty("model").GetString());
        Levels = [.. data.GetProperty("levels").EnumerateArray().Select(level =>
        {
            var root = GD.Load<PackedScene>(Folder + level.GetProperty("model").GetString()).Instantiate();
            var meshes = root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().ToDictionary(m => (string)m.Name, m => m.Mesh);
            root.Free();
            return (meshes, Number(level, "until"));
        })];

        var collision = data.GetProperty("collision");
        var shapes = GD.Load<PackedScene>(Folder + collision.GetProperty("model").GetString()).Instantiate();
        var faces = shapes.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().First(m => m.Name == collision.GetProperty("walk").GetString()!).Mesh.GetFaces();
        shapes.Free();
        Solids = new Solids(Enumerable.Range(0, faces.Length / 3).Select(i => (faces[i * 3], faces[i * 3 + 1], faces[i * 3 + 2], false)));

        static Vector3 Point(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        Posts = [.. data.GetProperty("parts").EnumerateArray().Where(p => p.TryGetProperty("use", out _)).Select(p =>
            new Post(p.GetProperty("id").GetString()!, p.GetProperty("type").GetString()!, Point(p.GetProperty("use").GetProperty("look")), Point(p.GetProperty("use").GetProperty("stand"))))];
        Controls = [.. data.GetProperty("controls").EnumerateArray().Select(c => new Control(c.GetProperty("id").GetString()!, c.GetProperty("part").GetString()!, c.GetProperty("usedAt").GetString()!,
            c.GetProperty("kind").GetString()!, Number(c, "min"), Number(c, "max"), Number(c, "rest"), Number(c, "seconds"), c.GetProperty("loop").GetBoolean()))];
        string wheel = (Controls.FirstOrDefault(c => c.Id == "steer") ?? Controls.First(c => c.Loop)).UsedAt;
        Helm = Posts.First(p => p.Id == wheel);

        var cut = physics.GetProperty("waterCutOut");
        float[] heights = [.. cut.GetProperty("heights").EnumerateArray().Select(h => h.GetSingle())];
        float[][] widths = [.. cut.GetProperty("halfWidths").EnumerateArray().Select(row => row.EnumerateArray().Select(w => w.GetSingle()).ToArray())];
        (_widths, _raft) = (widths, widths.All(row => row.All(w => w == 0)));
        InsideRange = new Vector4(Number(cut, "aft"), Number(cut, "fore"), heights[0], heights[^1]);
        Inside = Image.CreateEmpty(widths[0].Length, widths.Length, false, Image.Format.Rf);
        for (int y = 0; y < widths.Length; y++) for (int x = 0; x < widths[y].Length; x++) Inside.SetPixel(x, y, new Color(widths[y][x], 0, 0));
    }
}
