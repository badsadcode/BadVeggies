using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// Reads .glb files of things that move. Godot's importer would build a scene, a skeleton and an animation player for each;
/// the demo wants plain meshes that carry their bones along, and movements worked out into rows of numbers for a texture.
/// </summary>
public sealed class Glb
{
    private readonly byte[] _file;
    private readonly int _binary;

    public JsonElement Root { get; }
    public JsonElement[] Nodes { get; }

    public Glb(byte[] file)
    {
        _file = file;
        int length = BitConverter.ToInt32(file, 12);
        Root = JsonDocument.Parse(file.AsMemory(20, length)).RootElement;
        _binary = 20 + length + 8;
        Nodes = [.. Root.GetProperty("nodes").EnumerateArray()];
    }

    public float[] Floats(int accessor)
    {
        var a = Root.GetProperty("accessors")[accessor];
        var view = Root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
        int parts = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => 16 };
        int kind = a.GetProperty("componentType").GetInt32(), bytes = kind switch { 5121 => 1, 5123 => 2, _ => 4 }, count = a.GetProperty("count").GetInt32();
        bool share = a.TryGetProperty("normalized", out var n) && n.GetBoolean();
        int at = _binary + Offset(view) + (a.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0);
        int step = view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : parts * bytes;
        var values = new float[count * parts];
        for (int i = 0; i < count; i++)
            for (int p = 0; p < parts; p++)
            {
                int q = at + i * step + p * bytes;
                values[i * parts + p] = kind switch
                {
                    5121 => _file[q] / (share ? 255f : 1),
                    5123 => BitConverter.ToUInt16(_file, q) / (share ? 65535f : 1),
                    5125 => BitConverter.ToUInt32(_file, q),
                    _ => BitConverter.ToSingle(_file, q),
                };
            }
        return values;
    }

    private static int Offset(JsonElement view) => view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;

    /// <summary>One of the pictures inside, all of which are PNG.</summary>
    public Image Picture(int image)
    {
        var view = Root.GetProperty("bufferViews")[Root.GetProperty("images")[image].GetProperty("bufferView").GetInt32()];
        var picture = new Image();
        picture.LoadPngFromBuffer(_file[(_binary + Offset(view))..(_binary + Offset(view) + view.GetProperty("byteLength").GetInt32())]);
        return picture;
    }

    /// <summary>Adds a part of a mesh. CUSTOM0 gets the four bones of a vertex and CUSTOM1 their weights.</summary>
    /// <param name="hung">Moves the part and hangs it on another bone.</param>
    public void AddSurface(ArrayMesh mesh, JsonElement part, (Transform3D By, int Bone)? hung = null)
    {
        var attributes = part.GetProperty("attributes");
        float[] Read(string attribute) => attributes.TryGetProperty(attribute, out var a) ? Floats(a.GetInt32()) : [];
        var positions = MemoryMarshal.Cast<float, Vector3>(Read("POSITION")).ToArray();
        float[] colours = Read("COLOR_0"), weights = Read("WEIGHTS_0"), bonesOf = Read("JOINTS_0");
        var normals = MemoryMarshal.Cast<float, Vector3>(Read("NORMAL")).ToArray();
        int channels = colours.Length / positions.Length;
        if (hung is var (by, bone))
            for (int i = 0; i < positions.Length; i++)
            {
                (positions[i], normals[i]) = (by * positions[i], (by.Basis * normals[i]).Normalized());
                for (int k = 0; k < 4; k++) (bonesOf[i * 4 + k], weights[i * 4 + k]) = (bone, k == 0 ? 1 : 0);
            }
        var index = Floats(part.GetProperty("indices").GetInt32()).Select(i => (int)i).ToArray();
        // glTF counts corners the other way round.
        for (int i = 0; i < index.Length; i += 3) (index[i + 1], index[i + 2]) = (index[i + 2], index[i + 1]);

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = Enumerable.Range(0, positions.Length).Select(i => channels == 0 ? Colors.White : new Color(colours[i * channels], colours[i * channels + 1], colours[i * channels + 2])).ToArray();
        if (attributes.TryGetProperty("TEXCOORD_0", out _)) arrays[(int)Mesh.ArrayType.TexUV] = MemoryMarshal.Cast<float, Vector2>(Read("TEXCOORD_0")).ToArray();
        arrays[(int)Mesh.ArrayType.Custom0] = bonesOf.Select(b => (byte)b).ToArray();
        arrays[(int)Mesh.ArrayType.Custom1] = weights.Select(w => (byte)MathF.Round(w * 255)).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index;
        long bytes = (long)Mesh.ArrayCustomFormat.Rgba8Unorm;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)(bytes << (int)Mesh.ArrayFormat.FormatCustom0Shift | bytes << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    }

    /// <summary>What one bone does during a movement.</summary>
    public readonly record struct Track(int Bone, bool Turns, float[] Times, float[] Values);

    /// <summary>The bones of the file's skin.</summary>
    public sealed class Skeleton
    {
        private readonly Glb _glb;
        private readonly int[] _joints, _parent;
        private readonly Dictionary<int, int> _boneOf;
        private readonly List<int> _order = [];
        private readonly Quaternion[] _restTurn;
        private readonly Transform3D[] _bind;

        public int Bones => _joints.Length;
        public Vector3[] RestMove { get; }

        public Skeleton(Glb glb)
        {
            _glb = glb;
            var nodes = glb.Nodes;
            var skin = glb.Root.GetProperty("skins")[0];
            _joints = [.. skin.GetProperty("joints").EnumerateArray().Select(j => j.GetInt32())];
            _boneOf = _joints.Select((node, bone) => (node, bone)).ToDictionary(p => p.node, p => p.bone);
            _parent = [.. Enumerable.Repeat(-1, Bones)];
            for (int n = 0; n < nodes.Length; n++)
                if (_boneOf.TryGetValue(n, out int bone) && nodes[n].TryGetProperty("children", out var children))
                    foreach (var child in children.EnumerateArray()) if (_boneOf.TryGetValue(child.GetInt32(), out int c)) _parent[c] = bone;
            // Parents before children, whatever order the file has.
            while (_order.Count < Bones) _order.AddRange(Enumerable.Range(0, Bones).Where(b => !_order.Contains(b) && (_parent[b] < 0 || _order.Contains(_parent[b]))).ToList());

            RestMove = [.. _joints.Select(j => nodes[j].TryGetProperty("translation", out var t) ? new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()) : Vector3.Zero)];
            _restTurn = [.. _joints.Select(j => nodes[j].TryGetProperty("rotation", out var r) ? new Quaternion(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle()) : Quaternion.Identity)];
            float[] inverse = glb.Floats(skin.GetProperty("inverseBindMatrices").GetInt32());
            _bind = [.. Enumerable.Range(0, Bones).Select(b => inverse.AsSpan(b * 16, 16) is var m
                ? new Transform3D(new Vector3(m[0], m[1], m[2]), new Vector3(m[4], m[5], m[6]), new Vector3(m[8], m[9], m[10]), new Vector3(m[12], m[13], m[14])) : default)];
        }

        /// <summary>The number of a bone, or -1.</summary>
        public int Find(string name) => Array.FindIndex(_joints, j => _glb.Nodes[j].TryGetProperty("name", out var n) && n.GetString() == name);

        /// <summary>From the model as it was built to a bone's own coordinates.</summary>
        public Transform3D ToBone(int bone) => _bind[bone];

        /// <summary>Where a bone is in a row made by <see cref="Pose"/>.</summary>
        public Vector3 Place(float[] row, int bone)
        {
            var p = _bind[bone].AffineInverse().Origin;
            float At(int r) => row[bone * 12 + r * 4] * p.X + row[bone * 12 + r * 4 + 1] * p.Y + row[bone * 12 + r * 4 + 2] * p.Z + row[bone * 12 + r * 4 + 3];
            return new Vector3(At(0), At(1), At(2));
        }

        public List<Track> Tracks(JsonElement animation)
        {
            var samplers = animation.GetProperty("samplers");
            var tracks = new List<Track>();
            foreach (var channel in animation.GetProperty("channels").EnumerateArray())
            {
                var target = channel.GetProperty("target");
                string path = target.GetProperty("path").GetString()!;
                if (path == "scale" || !_boneOf.TryGetValue(target.GetProperty("node").GetInt32(), out int bone)) continue;
                var sampler = samplers[channel.GetProperty("sampler").GetInt32()];
                tracks.Add(new Track(bone, path == "rotation", _glb.Floats(sampler.GetProperty("input").GetInt32()), _glb.Floats(sampler.GetProperty("output").GetInt32())));
            }
            return tracks;
        }

        /// <summary>Where every bone has taken the body at one moment: twelve numbers each, three rows of a matrix.</summary>
        public float[] Pose(List<Track> tracks, float time)
        {
            var moves = (Vector3[])RestMove.Clone();
            var turns = (Quaternion[])_restTurn.Clone();
            foreach (var (bone, isTurn, times, values) in tracks)
            {
                int after = Array.BinarySearch(times, time);
                if (after < 0) after = Math.Min(~after, times.Length - 1);
                int before = Math.Max(after - 1, 0);
                float t = after == before ? 0 : Math.Clamp((time - times[before]) / (times[after] - times[before]), 0, 1);
                if (isTurn) turns[bone] = Turn(values, before).Slerp(Turn(values, after), t).Normalized();
                else moves[bone] = Move(values, before).Lerp(Move(values, after), t);
            }
            var pose = new Transform3D[Bones];
            var row = new float[Bones * 12];
            foreach (int b in _order)
            {
                pose[b] = new Transform3D(new Basis(turns[b]), moves[b]);
                if (_parent[b] >= 0) pose[b] = pose[_parent[b]] * pose[b];
                var m = pose[b] * _bind[b];
                for (int r = 0; r < 3; r++) (row[b * 12 + r * 4], row[b * 12 + r * 4 + 1], row[b * 12 + r * 4 + 2], row[b * 12 + r * 4 + 3]) = (m.Basis.Column0[r], m.Basis.Column1[r], m.Basis.Column2[r], m.Origin[r]);
            }
            return row;

            static Quaternion Turn(float[] v, int i) => new Quaternion(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3]).Normalized();
            static Vector3 Move(float[] v, int i) => new(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]);
        }
    }
}
