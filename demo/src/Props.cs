using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// A piece from BadProps that takes the place of one of the village's own: three corners to a triangle. make-props.ps1 makes them.
/// </summary>
/// <param name="Flames">Which corners belong to flames, as first corner and number of corners.</param>
public sealed record Prop(Furnishing What, Vector3[] Corners, Vector3[] Normals, Vector2[] UVs, Color[] Colors, IReadOnlyList<(int From, int Count)> Flames)
{
    private const string Folder = "res://props/";

    public static Texture2D Atlas => GD.Load<Texture2D>(Folder + "badprops_crafted_color.png");
    public static Texture2D AtlasNormal => GD.Load<Texture2D>(Folder + "badprops_crafted_normal.png");
    public static Texture2D Glow => GD.Load<Texture2D>(Folder + "badprops_crafted_glow.png");

    public static bool Exists(string name) => ResourceLoader.Exists($"{Folder}{name}.glb");

    /// <summary>The levels of a piece that stands outside, and up to how many metres each is shown.</summary>
    public static IEnumerable<(Prop Prop, float To)> Levels(string name)
    {
        using var about = JsonDocument.Parse(Godot.FileAccess.GetFileAsString($"{Folder}{name}.prop.json"));
        foreach (var level in about.RootElement.GetProperty("levels").EnumerateArray().ToList())
            yield return (Load(level.GetProperty("model").GetString()![..^4]), level.GetProperty("until").GetSingle());
    }

    public static Prop Load(string name)
    {
        var root = GD.Load<PackedScene>($"{Folder}{name}.glb").Instantiate();
        List<Vector3> corners = [], normals = [];
        List<Vector2> uvs = [];
        List<Color> colors = [];
        var flames = new List<(int, int)>();
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>())
        {
            var at = Transform3D.Identity;
            for (Node3D? n = node; n != null && n != root; n = n.GetParent() as Node3D) at = n.Transform * at;
            var arrays = node.Mesh.SurfaceGetArrays(0);
            var p = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normal = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var color = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            int[] index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            if (node.Name.ToString() is var part && (part.StartsWith("fire") || part.StartsWith("flame"))) flames.Add((corners.Count, index.Length));
            foreach (int i in index) { corners.Add(at * p[i]); normals.Add((at.Basis * normal[i]).Normalized()); uvs.Add(uv[i]); colors.Add(color[i]); }
        }
        // Coarse levels do not repeat what the piece is.
        var what = root.FindChildren("*", "", true, false).Prepend(root).Where(n => n.HasMeta("extras")).Select(n => n.GetMeta("extras").AsGodotDictionary())
            .Where(e => e.ContainsKey("prop")).Select(e => Furnishing.From(e["prop"].AsGodotDictionary())).FirstOrDefault() ?? new Furnishing("", Vector3.Zero, []);
        root.Free();
        return new Prop(what, [.. corners], [.. normals], [.. uvs], [.. colors], flames);
    }

    /// <summary>What the game calls metal and how rough things are.</summary>
    public static Texture2D Surface => GD.Load<Texture2D>(Folder + "badprops_crafted_surface.png");

    /// <summary>A mesh of its own, for the piece alone.</summary>
    /// <param name="tangents">For shaders that read the relief the usual way.</param>
    public ArrayMesh ToMesh(bool tangents = false)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Corners;
        arrays[(int)Mesh.ArrayType.Normal] = Normals;
        arrays[(int)Mesh.ArrayType.TexUV] = UVs;
        arrays[(int)Mesh.ArrayType.Color] = Colors;
        var tool = new SurfaceTool();
        tool.CreateFromArrays(arrays);
        tool.Index();
        if (tangents) tool.GenerateTangents();
        return tool.Commit();
    }
}
