using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>One movement: where it is in the table, and what the feet are made for.</summary>
/// <param name="Speed">Metres per second for somebody of scale 1, 0 for standing still.</param>
public sealed record PersonClip(int Row, int Rows, float Duration, float Speed, bool Loops);

/// <summary>All movements of the men or of the women. They share a skeleton, so one table does for everybody.</summary>
public sealed class Movements
{
    public IReadOnlyDictionary<string, PersonClip> Clips { get; }
    public Texture2D Poses { get; private set; } = null!;
    /// <summary>What moves along with the hands: for each row of the clip, how high they are above the feet, for somebody of scale 1.</summary>
    public IReadOnlyDictionary<string, float[]> Hands { get; }
    /// <summary>One more bone than people have, for what lies in both hands: a lute.</summary>
    public int Lute { get; }
    private Action? _finish;

    /// <summary>Slow, and safe on any thread. <see cref="Finish"/> has to come after it, on the main one.</summary>
    public Movements(string frame, JsonElement about)
    {
        var glb = new Glb(Godot.FileAccess.GetFileAsBytes($"{PersonModel.Folder}Animations_{frame}.glb"));
        var skeleton = new Glb.Skeleton(glb);
        var info = about.GetProperty("clips").EnumerateArray().ToDictionary(c => c.GetProperty("id").GetString()!);
        var clips = new Dictionary<string, PersonClip>();
        var work = new List<(List<Glb.Track> Tracks, float Time, bool Lute)>();
        foreach (var animation in glb.Root.GetProperty("animations").EnumerateArray())
        {
            string name = animation.GetProperty("name").GetString()!;
            if (!info.TryGetValue(name, out var said)) continue; // the pose they are exported in
            var tracks = skeleton.Tracks(animation);
            float duration = tracks.Max(t => t.Times[^1]);
            int rows = Math.Max(tracks.Max(t => t.Times.Length), 2);
            clips[name] = new PersonClip(work.Count, rows, duration, said.GetProperty("speed").GetSingle(), said.GetProperty("loop").GetBoolean());
            for (int r = 0; r < rows; r++) work.Add((tracks, duration * r / (rows - 1), name.StartsWith("lute")));
        }
        Clips = clips;
        Lute = skeleton.Bones;
        int left = skeleton.Find("hand_l_socket"), right = skeleton.Find("hand_r_socket"), leftArm = skeleton.Find("LeftUpperArm"), rightArm = skeleton.Find("RightUpperArm");
        Hands = new[] { "bellows_pump" }.Where(clips.ContainsKey).ToDictionary(n => n, n => Enumerable.Range(clips[n].Row, clips[n].Rows).Select(r =>
        {
            float[] row = skeleton.Pose(work[r].Tracks, work[r].Time);
            return (skeleton.Place(row, left).Y + skeleton.Place(row, right).Y) / 2;
        }).ToArray());
        int width = (skeleton.Bones + 1) * 3, stride = width * 8;
        var pixels = new byte[work.Count * stride];
        Parallel.For(0, work.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, r =>
        {
            float[] row = skeleton.Pose(work[r].Tracks, work[r].Time);
            for (int i = 0; i < row.Length; i++) BitConverter.TryWriteBytes(pixels.AsSpan(r * stride + i * 2), (Half)row[i]);
            if (!work[r].Lute) return;
            // The neck lies in the left hand, the belly under the right one. The same sum as in AvatarLab, whose files leave it out.
            Vector3 l = skeleton.Place(row, left), h = skeleton.Place(row, right), across = skeleton.Place(row, leftArm) - skeleton.Place(row, rightArm);
            var ahead = across.Cross(Vector3.Up).Normalized();
            var up = ((l - h).Normalized() + (across.Normalized() * 0.87f + new Vector3(0, 0.5f, 0)) * 2).Normalized();
            var x = ahead.Cross(up).Normalized(); // the strings look ahead, the round back lies against the player
            var at = new Transform3D(x, up, x.Cross(up), h + up * 0.33f - ahead * 0.075f);
            for (int i = 0; i < 3; i++)
                foreach (var (k, v) in ((int, float)[])[(0, at.Basis.X[i]), (1, at.Basis.Y[i]), (2, at.Basis.Z[i]), (3, at.Origin[i])])
                    BitConverter.TryWriteBytes(pixels.AsSpan(r * stride + (row.Length + i * 4 + k) * 2), (Half)v);
        });
        _finish = () => Poses = ImageTexture.CreateFromImage(Image.CreateFromData(width, work.Count, false, Image.Format.Rgbah, pixels));
    }

    public void Finish() { _finish?.Invoke(); _finish = null; }
}

/// <summary>One of the island's people, from AvatarLab: their body in three levels of detail, what they hold, and their paint.</summary>
public sealed class PersonModel
{
    public const string Folder = "res://people/";
    /// <summary>Metres at which the simpler models take over, and at which nobody is drawn any more.</summary>
    private static readonly float[] Switch = [9, 30, 170];

    /// <param name="Held">A tool in the hand, which can be put away.</param>
    public sealed record Part(ArrayMesh Mesh, float From, float To, bool Held);

    public required string Name { get; init; }
    public required Movements Movements { get; init; }
    public required IReadOnlyList<Part> Parts { get; init; }
    /// <summary>Against the size the movements are made for.</summary>
    public required float Scale { get; init; }
    public required float Lift { get; init; }

    public static float Range => Switch[^1];

    /// <summary>Does the slow part on any thread. What it returns has to be finished on the main one, which owns the graphics card.</summary>
    public static Func<PersonModel> Read(string name, Movements movements)
    {
        var glb = new Glb(Godot.FileAccess.GetFileAsBytes($"{Folder}{name}.glb"));
        Image colour = glb.Picture(0), normal = glb.Picture(1), surface = glb.Picture(2), kinds = new();
        kinds.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes($"{Folder}{name}_kinds.png"));
        colour.Convert(Image.Format.Rgba8);
        normal.Convert(Image.Format.Rgba8);
        surface.Convert(Image.Format.Rgba8);
        kinds.Convert(Image.Format.R8);
        byte[] relief = normal.GetData(), s = surface.GetData();
        for (int i = 0; i < relief.Length; i += 4) (relief[i + 2], relief[i + 3]) = (s[i + 1], s[i + 2]);
        var reliefs = Image.CreateFromData(normal.GetWidth(), normal.GetHeight(), false, Image.Format.Rgba8, relief);
        colour.GenerateMipmaps();
        reliefs.GenerateMipmaps();
        return Finish;

        PersonModel Finish()
        {
            Texture2D paint = ImageTexture.CreateFromImage(colour), bumps = ImageTexture.CreateFromImage(reliefs), masks = ImageTexture.CreateFromImage(kinds);
            var figure = glb.Nodes.First(n => n.GetProperty("name").GetString() == "Figure");
            var meshes = glb.Nodes.Where(n => n.TryGetProperty("mesh", out _)).Select(n => (Name: n.GetProperty("name").GetString()!, Mesh: glb.Root.GetProperty("meshes")[n.GetProperty("mesh").GetInt32()]))
                .Select(m => (Level: m.Name[^1] - '0', Held: m.Name.StartsWith("Held"), m.Name, m.Mesh, Corners: m.Mesh.GetProperty("primitives").EnumerateArray().Sum(p => glb.Root.GetProperty("accessors")[p.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32()))).ToList();
            var parts = new List<Part>();
            var skeleton = new Glb.Skeleton(glb);
            (Transform3D, int)? hung = meshes.Any(m => m.Name.StartsWith("Held_Lute")) ? (skeleton.ToBone(skeleton.Find("hand_l_socket")), movements.Lute) : null;
            // The hard blow is made for a bigger hammer.
            if (meshes.Any(m => m.Name.StartsWith("Held_Hammer"))) hung = InHand(new Transform3D(Basis.Identity.Scaled(Vector3.One * 1.3f), Vector3.Zero));
            // Everybody shares one set of movements, and this body's hands are lower than they were made for: the blade would cut under the ground.
            if (meshes.Any(m => m.Name.StartsWith("Held_Scythe"))) hung = InHand(new Transform3D(Basis.Identity, new Vector3(0, -0.29f, 0)));
            (Transform3D, int) InHand(Transform3D change)
            {
                int hand = skeleton.Find("hand_r_socket");
                var bind = skeleton.ToBone(hand);
                return (bind.AffineInverse() * change * bind, hand);
            }
            foreach (bool held in (bool[])[false, true])
            {
                // AvatarLab cannot always simplify somebody, and leaves the full model in place of a simple one. The level before does better.
                var levels = new List<(JsonElement Mesh, int Corners)>();
                foreach (var m in meshes.Where(m => m.Held == held).OrderBy(m => m.Level))
                    if (levels.Count == 0 || m.Corners < levels[^1].Corners) levels.Add((m.Mesh, m.Corners));
                for (int i = 0; i < levels.Count; i++)
                {
                    float from = i == 0 ? 0 : Switch[i - 1], to = i == levels.Count - 1 ? held ? 80 : Switch[^1] : Switch[i];
                    var mesh = new ArrayMesh();
                    foreach (var part in levels[i].Mesh.GetProperty("primitives").EnumerateArray())
                    {
                        glb.AddSurface(mesh, part, held ? hung : null);
                        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/person.gdshader") };
                        material.SetShaderParameter("poses", movements.Poses);
                        material.SetShaderParameter("paint", paint);
                        material.SetShaderParameter("relief", bumps);
                        material.SetShaderParameter("kinds", masks);
                        material.SetShaderParameter("shown_from", from);
                        material.SetShaderParameter("shown_to", to);
                        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
                    }
                    parts.Add(new Part(mesh, from, to, held));
                }
            }
            return new PersonModel { Name = name, Movements = movements, Parts = parts, Scale = figure.GetProperty("scale")[0].GetSingle(), Lift = figure.GetProperty("translation")[1].GetSingle() };
        }
    }
}
