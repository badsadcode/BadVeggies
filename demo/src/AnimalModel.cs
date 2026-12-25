using System.Runtime.InteropServices;
using Godot;

namespace BadVeggies.World;

/// <summary>One movement of an animal, baked into rows of <see cref="AnimalModel.Bones"/>.</summary>
/// <param name="Speed">Metres per second the feet are made for, for an animal of scale 1.</param>
/// <param name="Contact">Seconds until the feet leave the ground or touch it.</param>
public sealed record AnimalClip(int Index, float Duration, float Speed, float Contact, bool Loops);

/// <summary>One level of detail: a mesh that carries its bones and weights along, for the animal shader to bend.</summary>
public sealed record AnimalLevel(ArrayMesh Mesh, float From, float To);

/// <summary>
/// A BadWildlife export. A skeleton node per animal would cost far too much for herds, so every movement is worked out once,
/// into a texture with one row per moment and three texels per bone. The shader looks its bones up there, and any number of
/// animals of a kind is drawn at once, each in its own moment of its own movement.
/// </summary>
public sealed class AnimalModel
{
    /// <summary>Everything the demo plays. Attacks and deaths are in the files, but nobody here fights.</summary>
    private static readonly string[] Played = ["Idle", "Walk", "Trot", "Run", "Eat", "Look", "Fly", "Glide", "TakeOff", "Land", "Swim", "Crow", "Trumpet", "Croak", "Roost", "Dangle", "Bark", "Dash", "Leap"];

    public required string Name { get; init; }
    public required IReadOnlyList<AnimalLevel> Levels { get; init; }
    public required IReadOnlyDictionary<string, AnimalClip> Clips { get; init; }
    /// <summary>Its size at rest, feet at 0, looking along +Z.</summary>
    public required Aabb Box { get; init; }
    /// <summary>How high the hips are. About where the water line is for what swims with its legs.</summary>
    public required float Hips { get; init; }
    /// <summary>Beyond this many metres nobody would notice it.</summary>
    public float Range { get; init; }

    // Animals are read by the demo itself instead of Godot's importer, which would build a scene, a skeleton and an animation
    // player for each and drop the speeds stored with the movements.
    /// <summary>Does the slow part on any thread. What it returns has to be finished on the main one, which owns the graphics card.</summary>
    public static Func<AnimalModel> Read(string name, float stretch)
    {
        byte[] file = Godot.FileAccess.GetFileAsBytes($"res://animals/{name}.glb");
        if (file.Length == 0) throw new FileNotFoundException($"No animal called '{name}' in res://animals. Run make-animals.ps1.");
        var glb = new Glb(file);
        var skeleton = new Glb.Skeleton(glb);
        var root = glb.Root;
        var nodes = glb.Nodes;
        int bones = skeleton.Bones;

        var clips = new Dictionary<string, AnimalClip>();
        var rows = new List<float[]>();
        var starts = new Vector2[16];
        foreach (var animation in root.GetProperty("animations").EnumerateArray())
        {
            string title = animation.GetProperty("name").GetString()!.Replace("-loop", "");
            if (!Played.Contains(title)) continue;
            var tracks = skeleton.Tracks(animation);
            float duration = tracks.Max(t => t.Times[^1]);
            int frames = Math.Max(tracks.Max(t => t.Times.Length), 2);
            var extras = animation.GetProperty("extras");
            starts[clips.Count] = new Vector2(rows.Count, frames);
            clips[title] = new AnimalClip(clips.Count, duration, extras.GetProperty("speed").GetSingle(), extras.TryGetProperty("contact", out var contact) ? contact.GetSingle() : 0, extras.GetProperty("loop").GetBoolean());
            for (int f = 0; f < frames; f++) rows.Add(skeleton.Pose(tracks, duration * f / (frames - 1)));
        }

        var pixels = new byte[rows.Count * bones * 12 * sizeof(float)];
        for (int r = 0; r < rows.Count; r++) MemoryMarshal.AsBytes(rows[r].AsSpan()).CopyTo(pixels.AsSpan(r * bones * 12 * sizeof(float)));
        return Finish;

        AnimalModel Finish()
        {
            var poses = ImageTexture.CreateFromImage(Image.CreateFromData(bones * 3, rows.Count, false, Image.Format.Rgbaf, pixels));

            Texture2D? fur = null;
            if (root.TryGetProperty("images", out _))
            {
                var picture = glb.Picture(0);
                picture.GenerateMipmaps();
                fur = ImageTexture.CreateFromImage(picture);
            }

            var levels = new List<AnimalLevel>();
            float range = 0;
            float from = 0;
            var box = new Aabb();
            foreach (var node in nodes.Where(n => n.TryGetProperty("mesh", out _)))
            {
                float to = node.TryGetProperty("extras", out var extras) && extras.TryGetProperty("maxDistance", out var most) ? most.GetSingle() * stretch : float.PositiveInfinity;
                var mesh = new ArrayMesh();
                foreach (var part in root.GetProperty("meshes")[node.GetProperty("mesh").GetInt32()].GetProperty("primitives").EnumerateArray())
                {
                    glb.AddSurface(mesh, part);
                    if (levels.Count == 0) (box, range) = (mesh.GetAabb(), Math.Clamp(mesh.GetAabb().Size[(int)mesh.GetAabb().GetLongestAxisIndex()] * 220, clips.ContainsKey("Fly") ? 70 : 25, 460));
                    var surface = root.GetProperty("materials")[part.GetProperty("material").GetInt32()];
                    bool cutout = surface.TryGetProperty("alphaMode", out _);
                    var material = new ShaderMaterial { Shader = ShaderFor(cutout && fur != null) };
                    // Wet and polished skins shine. A dry coat says 0.85, which is a little duller than fur looks in this light.
                    material.SetShaderParameter("roughness", Math.Min(surface.GetProperty("pbrMetallicRoughness").GetProperty("roughnessFactor").GetSingle(), 0.8f));
                    material.SetShaderParameter("poses", poses);
                    material.SetShaderParameter("clips", starts);
                    material.SetShaderParameter("shown_from", from);
                    material.SetShaderParameter("shown_to", float.IsFinite(to) ? to : range);
                    if (cutout && fur != null) material.SetShaderParameter("fur", fur);
                    mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
                }
                levels.Add(new AnimalLevel(mesh, from, to));
                from = to;
            }
            int hips = skeleton.Find("Hips");
            return new AnimalModel { Name = name, Levels = levels, Clips = clips, Box = box, Hips = hips < 0 ? box.Size.Y * 0.5f : skeleton.RestMove[hips].Y, Range = range };
        }
    }

    private static readonly Dictionary<bool, Shader> Shaders = [];

    private static Shader ShaderFor(bool cutout)
    {
        lock (Shaders)
            return Shaders.TryGetValue(cutout, out var shader) ? shader : Shaders[cutout] = new Shader
            {
                Code = $"shader_type spatial;\nrender_mode {(cutout ? "cull_disabled" : "cull_back")};\n{(cutout ? "#define FUR\n" : "")}#include \"res://shaders/animal.gdshaderinc\"\n"
            };
    }
}
