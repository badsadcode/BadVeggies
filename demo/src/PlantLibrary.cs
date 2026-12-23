using Godot;

namespace BadVeggies.World;

/// <summary>One drawable level: shown between two distances, for a plant at scale 1.</summary>
public sealed record Level(Mesh Mesh, Material Material, float From, float To, RenderingServer.ShadowCastingSetting Shadow);

/// <summary>Something that can be planted many times.</summary>
/// <param name="Range">Beyond this many metres none are drawn; infinity for always.</param>
public sealed record Species(string Name, IReadOnlyList<Level> Levels, float Range, float Height)
{
    public const float LargestScale = 1.35f;
}

/// <summary>
/// Loads BadVeggies exports the way any game would: the .glb files go through Godot's own importer, and switch distances
/// come from the "maxDistance" property on each node. Only the material is replaced, to add wind and light through leaves.
/// </summary>
public static class PlantLibrary
{
    private static readonly string[] Labels = ["LOD0", "LOD1", "LOD2", "Billboard"];
    private static readonly Dictionary<string, Shader> Shaders = [];

    /// <param name="stretch">Multiplies the exported switch distances. Higher is prettier and slower.</param>
    public static Species Tree(string name, float stretch, float range = float.PositiveInfinity, float wind = 1) => Load(name, stretch, range, wind, false, 0);

    /// <param name="tint">How much of the meadow's colour the plant takes on.</param>
    public static Species GroundCover(string name, float stretch, float range, float tint) => Load(name, stretch, range, 1.6f, true, tint);

    private static Species Load(string name, float stretch, float range, float wind, bool ground, float tint)
    {
        var levels = new List<Level>();
        float from = 0, height = 1;
        foreach (string label in Labels)
        {
            bool billboard = label == "Billboard";
            string path = $"res://plants/{name}_{label}.glb";
            if (!ResourceLoader.Exists(path) || from >= range) continue;
            var root = GD.Load<PackedScene>(path).Instantiate();
            var node = root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0];
            var mesh = node.Mesh;
            if (levels.Count == 0) height = mesh.GetAabb().End.Y;
            float to = float.PositiveInfinity;
            if (node.HasMeta("extras") && node.GetMeta("extras").AsGodotDictionary().TryGetValue("maxDistance", out var distance)) to = distance.AsSingle() * stretch;
            var source = (BaseMaterial3D)mesh.SurfaceGetMaterial(0);
            var texture = source.AlbedoTexture;

            var material = new ShaderMaterial { Shader = ShaderFor(texture != null, source.CullMode == BaseMaterial3D.CullModeEnum.Disabled, ground, billboard, tint) };
            if (texture != null) material.SetShaderParameter("albedo_texture", texture);
            material.SetShaderParameter("plant_height", height);
            material.SetShaderParameter("shown_from", from);
            material.SetShaderParameter("shown_to", float.IsFinite(to) ? to : 1e6f);
            material.SetShaderParameter("vanish", float.IsFinite(range) ? range : 0);
            material.SetShaderParameter("wind_strength", wind);
            // Shadows are drawn four times over, so they get cheaper stand-ins: LOD2 up close, the billboard from where LOD1 ends.
            levels.Add(new Level(mesh, material, from, to, billboard && !ground ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off));

            if (!ground && (label is "LOD2" or "Billboard"))
            {
                float swap = levels[1].To;
                var (first, last) = billboard ? (swap, from) : (0, swap);
                var caster = (ShaderMaterial)material.Duplicate();
                caster.SetShaderParameter("shown_from", first);
                caster.SetShaderParameter("shown_to", last);
                levels.Insert(levels.Count - 1, new Level(mesh, caster, first, last, RenderingServer.ShadowCastingSetting.ShadowsOnly));
            }
            root.Free();
            from = to;
        }
        if (levels.Count == 0) throw new FileNotFoundException($"No plant called '{name}' in res://plants. Run make-plants.ps1.");
        return new Species(name, levels, range, height);
    }

    private static Shader ShaderFor(bool cutout, bool twoSided, bool ground, bool billboard, float tint)
    {
        string code = "shader_type spatial;\nrender_mode world_vertex_coords, " + (twoSided ? "cull_disabled" : "cull_back") + ";\n"
            + (cutout ? "#define CUTOUT\n" : "") + (ground ? "#define GROUND_COVER\n" : "") + (billboard ? "#define BILLBOARD\n" : "")
            + $"#define GRASS_TINT {tint.ToString("0.0##", System.Globalization.CultureInfo.InvariantCulture)}\n#include \"res://shaders/plant.gdshaderinc\"\n";
        if (!Shaders.TryGetValue(code, out var shader)) Shaders[code] = shader = new Shader { Code = code };
        return shader;
    }
}
