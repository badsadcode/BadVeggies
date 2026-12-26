using Godot;

namespace BadVeggies.World;

/// <summary>One drawable level: shown between two distances, for a plant at scale 1.</summary>
/// <param name="Material">For the whole mesh, or null if its surfaces have their own.</param>
public sealed record Level(Mesh Mesh, Material? Material, float From, float To, RenderingServer.ShadowCastingSetting Shadow);

/// <summary>Something that can be planted many times.</summary>
/// <param name="Range">Beyond this many metres none are drawn; infinity for always.</param>
public sealed record Species(string Name, IReadOnlyList<Level> Levels, float Range, float Height, float Width)
{
    public const float LargestScale = 1.35f;
    /// <summary>So tall that it has to stay a real mesh far beyond other trees.</summary>
    public bool Giant { get; init; }
    /// <summary>Places under its crown that something could hang from.</summary>
    public IReadOnlyList<Vector3> Perches { get; init; } = [];
    /// <summary>Undersides of its branches, and how much the wind bends each.</summary>
    public IReadOnlyList<(Vector3 At, float Bend)> Branches { get; init; } = [];
    /// <summary>What there is to pick, if anything.</summary>
    public Harvest? Harvest { get; init; }
    /// <summary>What it falls apart into. Null if an axe is no use.</summary>
    public ChoppedTree? Chopped { get; init; }
}

/// <param name="Place">Where it belongs in the standing tree.</param>
/// <param name="Length">Along its own Y axis; only logs have one.</param>
public sealed record TreePiece(Mesh Mesh, Transform3D Place, float Length, float Radius);

/// <summary>The pieces of a "_Chopped.glb" file: stump and top add up to LOD0, the logs are the trunk without branches.</summary>
/// <param name="Cut">Middle of the cut.</param>
/// <param name="Radius">Around everything that was cut, stilt roots included.</param>
/// <param name="Leaves">Average colour of the foliage; null for a dead tree.</param>
public sealed record ChoppedTree(Vector3 Cut, float Radius, TreePiece Stump, TreePiece Top, IReadOnlyList<TreePiece> Logs, Color? Leaves)
{
    public float Trunk { get; } = Logs.Max(l => l.Radius);
}

/// <summary>
/// Loads BadVeggies exports the way any game would: the .glb files go through Godot's own importer, and switch distances
/// come from the "maxDistance" property on each node. Only the material is replaced, to add wind and light through leaves.
/// </summary>
public static class PlantLibrary
{
    private static readonly string[] Labels = ["LOD0", "LOD1", "LOD2", "LOD3", "Billboard"];
    private static readonly Dictionary<string, Shader> Shaders = [];

    /// <summary>How far away, in metres, ordinary trees and giants at scale 1 may still be meshes.</summary>
    public static float TreeReach { get; set; } = 300;
    public static float GiantReach { get; set; } = 660;

    /// <summary>Everything loaded so far that can be picked.</summary>
    public static List<Harvest> Harvests { get; } = [];

    /// <param name="stretch">Multiplies the exported switch distances. Higher is prettier and slower.</param>
    public static Species Tree(string name, float stretch, float range = float.PositiveInfinity, float wind = 1) => Load(name, stretch, range, wind, false, 0);

    /// <param name="tint">How much of the meadow's colour the plant takes on.</param>
    public static Species GroundCover(string name, float stretch, float range, float tint) => Load(name, stretch, range, 1.6f, true, tint);

    /// <param name="solid">A coral: opaque, keeps its shape and casts no light through.</param>
    public static Species WaterPlant(string name, float stretch, float range, float wind, bool solid) => Load(name, stretch, range, wind, true, 0, solid);

    private static Species Load(string name, float stretch, float range, float wind, bool ground, float tint, bool solid = false)
    {
        var levels = new List<Level>();
        float from = 0, height = 1, width = 1;
        bool giant = false;
        Harvest? harvest = null;
        (Color Fruit, Color Leaf) colours = default;
        string caster = ResourceLoader.Exists($"res://plants/{name}_LOD2.glb") ? "LOD2" : "LOD1";
        foreach (string label in Labels)
        {
            bool billboard = label == "Billboard";
            string path = $"res://plants/{name}_{label}.glb";
            if (!ResourceLoader.Exists(path) || from >= range) continue;
            var root = GD.Load<PackedScene>(path).Instantiate();
            var node = root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0];
            var mesh = node.Mesh;
            if (levels.Count == 0)
            {
                (height, width) = (mesh.GetAabb().End.Y, Math.Max(mesh.GetAabb().Size.X, mesh.GetAabb().Size.Z));
                if ((harvest = Harvest.Of(name, mesh)) != null) { Harvests.Add(harvest); colours = Colours(mesh); }
            }
            float to = float.PositiveInfinity;
            if (node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary().TryGetValue("maxDistance", out var distance)) to = distance.AsSingle() * stretch;
            if (!ground && float.IsInfinity(range) && float.IsFinite(to))
            {
                giant |= to > TreeReach * 1.6f;
                to = Math.Min(to, giant ? GiantReach : TreeReach);
            }
            var source = (BaseMaterial3D)mesh.SurfaceGetMaterial(0);
            var texture = source.AlbedoTexture;

            var material = new ShaderMaterial { Shader = ShaderFor(texture != null, source.CullMode == BaseMaterial3D.CullModeEnum.Disabled, ground, billboard, tint, solid: solid, harvest: harvest != null) };
            if (texture != null) material.SetShaderParameter("albedo_texture", texture);
            material.SetShaderParameter("plant_height", height);
            material.SetShaderParameter("shown_from", from);
            material.SetShaderParameter("shown_to", float.IsFinite(to) ? to : 1e6f);
            material.SetShaderParameter("vanish", float.IsFinite(range) ? range : 0);
            material.SetShaderParameter("wind_strength", wind);
            if (harvest != null)
            {
                material.SetShaderParameter("cut_at", harvest.Cut);
                if (billboard && harvest.Cut < 0) { material.SetShaderParameter("fruit_colour", colours.Fruit); material.SetShaderParameter("leaf_colour", colours.Leaf); }
            }
            // Shadows are drawn four times over, so they get cheaper stand-ins: LOD2 up close, the billboard from where LOD1 ends.
            levels.Add(new Level(mesh, material, from, to, billboard && !ground ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off));

            if (!ground && (billboard || label == caster))
            {
                float swap = levels[1].To;
                var (first, last) = billboard ? (swap, from) : (0, swap);
                var shadow = (ShaderMaterial)material.Duplicate();
                shadow.SetShaderParameter("shown_from", first);
                shadow.SetShaderParameter("shown_to", last);
                levels.Insert(levels.Count - 1, new Level(mesh, shadow, first, last, RenderingServer.ShadowCastingSetting.ShadowsOnly));
            }
            root.Free();
            from = to;
        }
        if (levels.Count == 0) throw new FileNotFoundException($"No plant called '{name}' in res://plants. Run make-plants.ps1.");
        return new Species(name, levels, range, height, width) { Giant = giant, Harvest = harvest, Chopped = ground ? null : LoadChopped(name), Perches = ground || float.IsFinite(range) ? [] : Perches(levels[0].Mesh, height, width), Branches = ground || float.IsFinite(range) ? [] : Branches(levels[0].Mesh, height, width) };
    }

    /// <summary>Average colours of the fruit and of the leaves, to paint one over with the other in the far picture.</summary>
    private static (Color Fruit, Color Leaf) Colours(Mesh mesh)
    {
        var colours = mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Color].AsColorArray();
        var flutter = mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        float[] marks = Harvest.Marks(mesh);
        return (Average(i => marks.Length > 0 && marks[i] > 0), Average(i => flutter[i].Y > 0.2f && (marks.Length == 0 || marks[i] == 0)));

        Color Average(Func<int, bool> which)
        {
            var some = colours.Where((_, i) => which(i)).ToList();
            return some.Count == 0 ? Colors.Black : new Color(some.Average(c => c.R), some.Average(c => c.G), some.Average(c => c.B));
        }
    }

    private static List<(Vector3, float)> Branches(Mesh mesh, float height, float width)
    {
        var arrays = mesh.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var wind = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        float side = width / 9;
        return [.. Enumerable.Range(0, points.Length)
            .Where(i => wind[i].Y < 0.02f && normals[i].Y < -0.45f && points[i].Y > height * 0.2f && new Vector2(points[i].X, points[i].Z).Length() > width * 0.07f)
            .GroupBy(i => (Mathf.FloorToInt(points[i].X / side), Mathf.FloorToInt(points[i].Z / side)))
            .Select(g => g.MinBy(i => points[i].Y)).OrderBy(i => points[i].Y).Take(16).Select(i => (points[i], wind[i].X))];
    }

    private static List<Vector3> Perches(Mesh mesh, float height, float width)
    {
        var arrays = mesh.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var flutter = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
        // The lowest leaves all around the crown: anything hung further up would be lost in it. Leaves flutter, wood doesn't.
        float side = width / 7;
        return [.. points.Where((p, i) => flutter[i].Y > 0.2f && p.Y > height * 0.25f && new Vector2(p.X, p.Z).Length() > width * 0.12f)
            .GroupBy(p => (Mathf.FloorToInt(p.X / side), Mathf.FloorToInt(p.Z / side))).Where(g => g.Count() > 5)
            .Select(g => g.MinBy(p => p.Y)).OrderBy(p => p.Y).Take(16)];
    }

    private static ChoppedTree? LoadChopped(string name)
    {
        string path = $"res://plants/{name}_Chopped.glb";
        if (!ResourceLoader.Exists(path)) return null;
        var root = GD.Load<PackedScene>(path).Instantiate();
        var nodes = root.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().ToList();
        var stump = Extras(nodes[0]);
        var cut = new Vector3(stump["cutX"].AsSingle(), stump["cutHeight"].AsSingle(), stump["cutZ"].AsSingle());
        float radius = stump["radius"].AsSingle();
        var tree = new ChoppedTree(cut, radius, new(nodes[0].Mesh, nodes[0].Transform, 0, radius), new(nodes[1].Mesh, nodes[1].Transform, 0, radius),
            [.. nodes.Skip(2).Select(n => new TreePiece(n.Mesh, n.Transform, Extras(n)["length"].AsSingle(), Extras(n)["radius"].AsSingle()))], LeafColour(nodes[1].Mesh));
        root.Free();
        return tree;

        static Godot.Collections.Dictionary Extras(Node node) => node.GetMeta("extras").AsGodotDictionary();

        static Color? LeafColour(Mesh mesh)
        {
            var arrays = mesh.SurfaceGetArrays(0);
            var colours = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var flutter = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            var leaves = colours.Where((_, i) => flutter[i].Y > 0.2f).ToList();
            return leaves.Count < 12 ? null : new Color(leaves.Average(c => c.R), leaves.Average(c => c.G), leaves.Average(c => c.B));
        }
    }

    /// <summary>A material for one piece of one tree, which remembers how the piece looked before it moved.</summary>
    /// <param name="picked">How much of its fruit is gone.</param>
    public static ShaderMaterial PieceMaterial(Mesh mesh, Standing tree, TreePiece piece, float picked)
    {
        var source = (BaseMaterial3D)mesh.SurfaceGetMaterial(0);
        var material = new ShaderMaterial { Shader = ShaderFor(source.AlbedoTexture != null, source.CullMode == BaseMaterial3D.CullModeEnum.Disabled, false, false, 0, piece: true, harvest: tree.Species.Harvest != null) };
        if (source.AlbedoTexture != null) material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
        material.SetShaderParameter("plant_height", tree.Species.Height);
        material.SetShaderParameter("shown_to", 1e6f);
        if (tree.Species.Harvest != null) material.SetShaderParameter("picked", picked);
        material.SetShaderParameter("rest", new Projection(tree.Transform * piece.Place));
        material.SetShaderParameter("tree_root", tree.Transform.Origin);
        material.SetShaderParameter("cut", tree.Transform * tree.Species.Chopped!.Cut);
        return material;
    }

    private static Shader ShaderFor(bool cutout, bool twoSided, bool ground, bool billboard, float tint, bool piece = false, bool solid = false, bool harvest = false)
    {
        string code = "shader_type spatial;\nrender_mode world_vertex_coords, " + (twoSided ? "cull_disabled" : "cull_back") + ";\n"
            + (cutout ? "#define CUTOUT\n" : "") + (ground ? "#define GROUND_COVER\n" : "") + (billboard ? "#define BILLBOARD\n" : "") + (piece ? "#define PIECE\n" : "") + (solid ? "#define SOLID\n" : "") + (harvest ? "#define HARVEST\n" : "")
            + $"#define GRASS_TINT {tint.ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture)}\n#include \"res://shaders/plant.gdshaderinc\"\n";
        if (!Shaders.TryGetValue(code, out var shader)) Shaders[code] = shader = new Shader { Code = code };
        return shader;
    }
}
