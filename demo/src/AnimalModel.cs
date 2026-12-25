using System.Runtime.InteropServices;
using System.Text.Json;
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

    private readonly record struct Track(int Bone, bool Turns, float[] Times, float[] Values);

    // Animals are read by the demo itself instead of Godot's importer, which would build a scene, a skeleton and an animation
    // player for each and drop the speeds stored with the movements.
    /// <summary>Does the slow part on any thread. What it returns has to be finished on the main one, which owns the graphics card.</summary>
    public static Func<AnimalModel> Read(string name, float stretch)
    {
        byte[] file = Godot.FileAccess.GetFileAsBytes($"res://animals/{name}.glb");
        if (file.Length == 0) throw new FileNotFoundException($"No animal called '{name}' in res://animals. Run make-animals.ps1.");
        int length = BitConverter.ToInt32(file, 12);
        var json = JsonDocument.Parse(file.AsMemory(20, length));
        var root = json.RootElement;
        int binary = 20 + length + 8;

        var nodes = root.GetProperty("nodes").EnumerateArray().ToArray();
        var skin = root.GetProperty("skins")[0];
        int[] joints = [.. skin.GetProperty("joints").EnumerateArray().Select(j => j.GetInt32())];
        int bones = joints.Length;
        var boneOf = joints.Select((node, bone) => (node, bone)).ToDictionary(p => p.node, p => p.bone);
        int[] parent = [.. Enumerable.Repeat(-1, bones)];
        for (int n = 0; n < nodes.Length; n++)
            if (boneOf.TryGetValue(n, out int bone) && nodes[n].TryGetProperty("children", out var children))
                foreach (var child in children.EnumerateArray()) if (boneOf.TryGetValue(child.GetInt32(), out int c)) parent[c] = bone;
        // Parents before children, whatever order the file has.
        var order = new List<int>();
        while (order.Count < bones) order.AddRange(Enumerable.Range(0, bones).Where(b => !order.Contains(b) && (parent[b] < 0 || order.Contains(parent[b]))).ToList());

        var restMove = joints.Select(j => nodes[j].TryGetProperty("translation", out var t) ? new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : Vector3.Zero).ToArray();
        var restTurn = joints.Select(j => nodes[j].TryGetProperty("rotation", out var r) ? new Quaternion(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle()) : Quaternion.Identity).ToArray();
        float[] inverse = Floats(skin.GetProperty("inverseBindMatrices").GetInt32());
        var bind = Enumerable.Range(0, bones).Select(b => inverse.AsSpan(b * 16, 16) is var m
            ? new Transform3D(new Vector3(m[0], m[1], m[2]), new Vector3(m[4], m[5], m[6]), new Vector3(m[8], m[9], m[10]), new Vector3(m[12], m[13], m[14])) : default).ToArray();

        var clips = new Dictionary<string, AnimalClip>();
        var rows = new List<float[]>();
        var starts = new Vector2[16];
        foreach (var animation in root.GetProperty("animations").EnumerateArray())
        {
            string title = animation.GetProperty("name").GetString()!.Replace("-loop", "");
            if (!Played.Contains(title)) continue;
            var samplers = animation.GetProperty("samplers");
            var tracks = new List<Track>();
            foreach (var channel in animation.GetProperty("channels").EnumerateArray())
            {
                var target = channel.GetProperty("target");
                string path = target.GetProperty("path").GetString()!;
                if (path == "scale" || !boneOf.TryGetValue(target.GetProperty("node").GetInt32(), out int bone)) continue;
                var sampler = samplers[channel.GetProperty("sampler").GetInt32()];
                tracks.Add(new Track(bone, path == "rotation", Floats(sampler.GetProperty("input").GetInt32()), Floats(sampler.GetProperty("output").GetInt32())));
            }
            float duration = tracks.Max(t => t.Times[^1]);
            int frames = Math.Max(tracks.Max(t => t.Times.Length), 2);
            var extras = animation.GetProperty("extras");
            starts[clips.Count] = new Vector2(rows.Count, frames);
            clips[title] = new AnimalClip(clips.Count, duration, extras.GetProperty("speed").GetSingle(), extras.TryGetProperty("contact", out var contact) ? contact.GetSingle() : 0, extras.GetProperty("loop").GetBoolean());
            for (int f = 0; f < frames; f++) rows.Add(Pose(tracks, duration * f / (frames - 1)));
        }

        var pixels = new byte[rows.Count * bones * 12 * sizeof(float)];
        for (int r = 0; r < rows.Count; r++) MemoryMarshal.AsBytes(rows[r].AsSpan()).CopyTo(pixels.AsSpan(r * bones * 12 * sizeof(float)));
        return Finish;

        AnimalModel Finish()
        {
            var poses = ImageTexture.CreateFromImage(Image.CreateFromData(bones * 3, rows.Count, false, Image.Format.Rgbaf, pixels));

            Texture2D? fur = null;
            if (root.TryGetProperty("images", out var images))
            {
                var view = root.GetProperty("bufferViews")[images[0].GetProperty("bufferView").GetInt32()];
                var picture = new Image();
                picture.LoadPngFromBuffer(file[(binary + Offset(view))..(binary + Offset(view) + view.GetProperty("byteLength").GetInt32())]);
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
                    AddSurface(mesh, part);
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
            int hips = Array.FindIndex(joints, j => nodes[j].TryGetProperty("name", out var n) && n.GetString() == "Hips");
            return new AnimalModel { Name = name, Levels = levels, Clips = clips, Box = box, Hips = hips < 0 ? box.Size.Y * 0.5f : restMove[hips].Y, Range = range };
        }

        float[] Pose(List<Track> tracks, float time)
        {
            var moves = (Vector3[])restMove.Clone();
            var turns = (Quaternion[])restTurn.Clone();
            foreach (var (bone, isTurn, times, values) in tracks)
            {
                int after = Array.FindIndex(times, t => t >= time);
                if (after < 0) after = times.Length - 1;
                int before = Math.Max(after - 1, 0);
                float t = after == before ? 0 : Math.Clamp((time - times[before]) / (times[after] - times[before]), 0, 1);
                if (isTurn) turns[bone] = Turn(values, before).Slerp(Turn(values, after), t).Normalized();
                else moves[bone] = Move(values, before).Lerp(Move(values, after), t);
            }
            var pose = new Transform3D[bones];
            var row = new float[bones * 12];
            foreach (int b in order)
            {
                pose[b] = new Transform3D(new Basis(turns[b]), moves[b]);
                if (parent[b] >= 0) pose[b] = pose[parent[b]] * pose[b];
                var m = pose[b] * bind[b];
                for (int r = 0; r < 3; r++) (row[b * 12 + r * 4], row[b * 12 + r * 4 + 1], row[b * 12 + r * 4 + 2], row[b * 12 + r * 4 + 3]) = (m.Basis.Column0[r], m.Basis.Column1[r], m.Basis.Column2[r], m.Origin[r]);
            }
            return row;

            static Quaternion Turn(float[] v, int i) => new Quaternion(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3]).Normalized();
            static Vector3 Move(float[] v, int i) => new(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]);
        }

        void AddSurface(ArrayMesh mesh, JsonElement part)
        {
            var attributes = part.GetProperty("attributes");
            float[] Read(string attribute) => attributes.TryGetProperty(attribute, out var a) ? Floats(a.GetInt32()) : [];
            var positions = MemoryMarshal.Cast<float, Vector3>(Read("POSITION")).ToArray();
            float[] colours = Read("COLOR_0"), weights = Read("WEIGHTS_0"), bonesOf = Read("JOINTS_0");
            int channels = colours.Length / positions.Length;
            var index = Floats(part.GetProperty("indices").GetInt32()).Select(i => (int)i).ToArray();
            // glTF counts corners the other way round.
            for (int i = 0; i < index.Length; i += 3) (index[i + 1], index[i + 2]) = (index[i + 2], index[i + 1]);

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = positions;
            arrays[(int)Mesh.ArrayType.Normal] = MemoryMarshal.Cast<float, Vector3>(Read("NORMAL")).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = Enumerable.Range(0, positions.Length).Select(i => channels == 0 ? Colors.White : new Color(colours[i * channels], colours[i * channels + 1], colours[i * channels + 2])).ToArray();
            if (attributes.TryGetProperty("TEXCOORD_0", out _)) arrays[(int)Mesh.ArrayType.TexUV] = MemoryMarshal.Cast<float, Vector2>(Read("TEXCOORD_0")).ToArray();
            arrays[(int)Mesh.ArrayType.Custom0] = bonesOf.Select(b => (byte)b).ToArray();
            arrays[(int)Mesh.ArrayType.Custom1] = weights.Select(w => (byte)MathF.Round(w * 255)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = index;
            long bytes = (long)Mesh.ArrayCustomFormat.Rgba8Unorm;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)(bytes << (int)Mesh.ArrayFormat.FormatCustom0Shift | bytes << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        }

        float[] Floats(int accessor)
        {
            var a = root.GetProperty("accessors")[accessor];
            var view = root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            int parts = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => 16 };
            int kind = a.GetProperty("componentType").GetInt32(), bytes = kind switch { 5121 => 1, 5123 => 2, _ => 4 }, count = a.GetProperty("count").GetInt32();
            bool share = a.TryGetProperty("normalized", out var n) && n.GetBoolean();
            int at = binary + Offset(view) + (a.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0);
            int step = view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : parts * bytes;
            var values = new float[count * parts];
            for (int i = 0; i < count; i++)
                for (int p = 0; p < parts; p++)
                {
                    int q = at + i * step + p * bytes;
                    values[i * parts + p] = kind switch
                    {
                        5121 => file[q] / (share ? 255f : 1),
                        5123 => BitConverter.ToUInt16(file, q) / (share ? 65535f : 1),
                        5125 => BitConverter.ToUInt32(file, q),
                        _ => BitConverter.ToSingle(file, q),
                    };
                }
            return values;
        }

        static int Offset(JsonElement view) => view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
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
