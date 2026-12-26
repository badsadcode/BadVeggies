using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>What a rock is like apart from its looks.</summary>
/// <param name="Slope">The steepest ground, as a height per metre, on which its foot stays hidden.</param>
/// <param name="Faces">Its body, three corners to a triangle.</param>
/// <param name="Foot">Middles of the squares, <see cref="Rocks.Step"/> wide, that it fills just above the ground.</param>
public sealed record RockBody(float Slope, Vector3[] Faces, IReadOnlyList<Vector2> Foot);

/// <summary>Loads the BadRocks exports in res://rocks. Only files are shared; make-rocks.ps1 makes them.</summary>
public static class Rocks
{
    public const float Step = 1.5f;
    private const string Folder = "res://rocks/";
    private static readonly Dictionary<string, RockBody> Bodies = [];

    /// <summary>The body of something that <see cref="Load"/> made.</summary>
    public static RockBody Body(Species rock) => Bodies[rock.Name];

    /// <summary>All rocks of one name in rocks.batch.json, which differ by their seed.</summary>
    /// <param name="stretch">Multiplies the exported switch distances, as for plants.</param>
    /// <param name="range">Beyond this many metres none are drawn; infinity for always.</param>
    public static Species[] Load(string name, float stretch, float range)
    {
        var rocks = new List<Species>();
        if (Godot.FileAccess.FileExists($"{Folder}{name}.rock.json")) rocks.Add(One(name, stretch, range));
        for (int i = 1; Godot.FileAccess.FileExists($"{Folder}{name}_{i}.rock.json"); i++) rocks.Add(One($"{name}_{i}", stretch, range));
        return rocks.Count > 0 ? [.. rocks] : throw new FileNotFoundException($"No rock called '{name}' in {Folder}. Run make-rocks.ps1.");
    }

    private static Species One(string name, float stretch, float range)
    {
        using var about = JsonDocument.Parse(Godot.FileAccess.GetFileAsString($"{Folder}{name}.rock.json"));
        var stone = GD.Load<Shader>("res://shaders/rock.gdshader");
        var skin = GD.Load<Shader>("res://shaders/rock_skin.gdshader");
        var levels = new List<Level>();
        var exported = about.RootElement.GetProperty("levels").EnumerateArray().ToList();
        float from = 0;
        var size = new Aabb();
        foreach (var level in exported)
        {
            if (from >= range) break;
            float to = levels.Count == exported.Count - 1 ? float.PositiveInfinity : level.GetProperty("until").GetSingle() * stretch;
            var mesh = MeshOf(level.GetProperty("model").GetString()!);
            if (levels.Count == 0) size = mesh.GetAabb();
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                var source = (BaseMaterial3D)mesh.SurfaceGetMaterial(s);
                var material = new ShaderMaterial { Shader = s == 0 ? stone : skin };
                material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
                material.SetShaderParameter("normal_texture", source.NormalTexture);
                material.SetShaderParameter("surface_texture", source.RoughnessTexture);
                material.SetShaderParameter("rough", source.Roughness);
                material.SetShaderParameter("shown_from", from);
                material.SetShaderParameter("shown_to", float.IsFinite(to) ? to : 1e6f);
                material.SetShaderParameter("vanish", float.IsFinite(range) ? range : 0);
                mesh.SurfaceSetMaterial(s, material);
            }
            levels.Add(new Level(mesh, null, from, to, RenderingServer.ShadowCastingSetting.On));
            from = to;
        }
        var faces = MeshOf($"{name}_collision.glb").GetFaces();
        Bodies[name] = new RockBody(MathF.Tan(Mathf.DegToRad(about.RootElement.GetProperty("rock").GetProperty("fitsSlope").GetSingle())), faces, Foot(faces, size));
        return new Species(name, levels, range, size.End.Y, Math.Max(size.Size.X, size.Size.Z));
    }

    private static Mesh MeshOf(string file)
    {
        var root = GD.Load<PackedScene>(Folder + file).Instantiate();
        var mesh = (root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0]).Mesh;
        root.Free();
        return mesh;
    }

    private static List<Vector2> Foot(Vector3[] faces, Aabb size)
    {
        float height = Math.Min(0.8f, size.End.Y * 0.4f);
        var foot = new List<Vector2>();
        for (float x = size.Position.X + Step / 2; x < size.End.X; x += Step)
            for (float z = size.Position.Z + Step / 2; z < size.End.Z; z += Step)
                if (Contains(faces, new Vector3(x, height, z))) foot.Add(new Vector2(x, z));
        return foot;
    }

    /// <summary>Whether a point, in the rock's own space, is in its body. The gap under an arch is not.</summary>
    public static bool Contains(Species rock, Vector3 p) => Contains(Body(rock).Faces, p);

    /// <summary>A point is inside if the way up from it crosses the surface an odd number of times.</summary>
    private static bool Contains(Vector3[] faces, Vector3 p)
    {
        bool inside = false;
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = faces[i], b = faces[i + 1], c = faces[i + 2];
            float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
            if (d == 0) continue;
            float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Z - c.Z)) / d, v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Z - c.Z)) / d;
            if (u >= 0 && v >= 0 && u + v < 1 && u * a.Y + v * b.Y + (1 - u - v) * c.Y > p.Y) inside = !inside;
        }
        return inside;
    }
}

/// <summary>The rocks around the walker, to climb on and bump into.</summary>
public sealed class Stones(Planting planting, Landmarks landmarks)
{
    private const float Reach = 8, Stale = 3;
    private sealed record Near(Species Rock, Transform3D Back, Solids Solids, float Radius);
    private Dictionary<Vector3, Near> _near = [];
    private Vector3 _middle = Vector3.Inf;

    public float Floor(Vector3 feet) => Around(feet).Select(s => s.Solids.Floor(feet)).DefaultIfEmpty(float.NegativeInfinity).Max();
    public float Headroom(Vector3 from) => Around(from).Select(s => s.Solids.Ceiling(from) - from.Y).DefaultIfEmpty(float.PositiveInfinity).Min();

    /// <summary>Where a step ends.</summary>
    public Vector3 PushOut(Vector3 from, Vector3 to)
    {
        foreach (var rock in Around(to)) to = rock.Solids.PushOut(to);
        // Between two overhangs there may be no way out sideways, so nobody gets in there.
        return Inside(to) && !Inside(from) ? from : to;

        bool Inside(Vector3 feet) => Around(feet).Any(r => Rocks.Contains(r.Rock, r.Back * (feet + Vector3.Up * 1.1f)));
    }

    private IEnumerable<Near> Around(Vector3 p)
    {
        if (new Vector2(p.X - _middle.X, p.Z - _middle.Z).Length() > Stale)
        {
            _middle = p;
            var near = new Dictionary<Vector3, Near>();
            foreach (var (rock, at) in planting.StonesAround(p, Reach).Concat(landmarks.Around(p.X, p.Z, Reach).Select(l => (l.Species, l.At))))
                near[at.Origin] = _near.TryGetValue(at.Origin, out var known) ? known : new Near(rock, at.AffineInverse(), Build(rock, at), rock.Width * at.Basis.Column1.Length() * 0.75f + 1);
            _near = near;
        }
        return _near.Where(s => new Vector2(p.X - s.Key.X, p.Z - s.Key.Z).Length() < s.Value.Radius).Select(s => s.Value);
    }

    private static Solids Build(Species rock, Transform3D at)
    {
        var faces = Rocks.Body(rock).Faces;
        return new Solids(Enumerable.Range(0, faces.Length / 3).Select(i => (at * faces[i * 3], at * faces[i * 3 + 1], at * faces[i * 3 + 2], false)));
    }
}
