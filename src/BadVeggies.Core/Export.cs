using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace BadVeggies.Core;

public static class PngWriter
{
    public static byte[] Encode(Image image)
    {
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
            for (int y = 0; y < image.Height; y++)
            {
                z.WriteByte(0);
                z.Write(image.Pixels, y * image.Width * 4, image.Width * 4);
            }
        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8; header[9] = 6;
        Chunk("IHDR", header);
        Chunk("IDAT", raw.ToArray());
        Chunk("IEND", []);
        return png.ToArray();

        void Chunk(string type, byte[] data)
        {
            byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(body));
            png.Write(number);
        }
    }

    private static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        }
        return ~crc;
    }
}

/// <summary>Plain glTF 2.0 binary. Its only extension is an optional one, for plants that glow brighter than white. One material for the whole file, wind weights in TEXCOORD_1.
/// Pickable plants also have TEXCOORD_2, whose X is <see cref="Vertex.Fruit"/>.</summary>
public static class GlbWriter
{
    /// <param name="maxDistance">Stored as a custom property on the node, so an engine script can set up level switching.</param>
    public static byte[] Encode(PlantMesh mesh, string name, float maxDistance = float.PositiveInfinity, bool pickable = false) =>
        Encode(name, [(new PlantPiece(name, mesh, default, Quaternion.Identity, 0, 0), float.IsFinite(maxDistance) ? new { maxDistance } : null)], pickable);

    /// <summary>One node per piece. The stump knows where the cut is, the logs know their size.</summary>
    public static byte[] Encode(ChoppedPlant plant, string name, bool pickable = false) => Encode(name, plant.Pieces.Select(p => (p, (object?)(p.Name switch
    {
        "Stump" => new { cutX = plant.Center.X, cutHeight = plant.Center.Y, cutZ = plant.Center.Z, radius = plant.Radius },
        "Top" => null,
        _ => new { length = p.Length, radius = p.Radius },
    }))).ToList(), pickable);

    private static byte[] Encode(string name, IReadOnlyList<(PlantPiece Piece, object? Extras)> pieces, bool pickable)
    {
        using var bin = new MemoryStream();
        var views = new List<object>();
        var accessors = new List<object>();
        var nodes = new List<object>();
        var meshes = new List<object>();
        foreach (var (piece, extras) in pieces)
        {
            var (attributes, indices) = Geometry(piece.Mesh);
            var node = new Dictionary<string, object> { ["mesh"] = meshes.Count, ["name"] = piece.Name };
            if (piece.Position != default) node["translation"] = new[] { piece.Position.X, piece.Position.Y, piece.Position.Z };
            if (piece.Rotation != Quaternion.Identity) node["rotation"] = new[] { piece.Rotation.X, piece.Rotation.Y, piece.Rotation.Z, piece.Rotation.W };
            if (extras != null) node["extras"] = extras;
            nodes.Add(node);
            meshes.Add(new { name = piece.Name, primitives = new[] { new { attributes, indices, material = 0 } } });
        }
        var first = pieces[0].Piece.Mesh;

        var pbr = new Dictionary<string, object> { ["metallicFactor"] = 0, ["roughnessFactor"] = 0.9 };
        var material = new Dictionary<string, object> { ["name"] = name, ["pbrMetallicRoughness"] = pbr, ["doubleSided"] = first.DoubleSided };
        var root = new Dictionary<string, object>
        {
            ["asset"] = new { version = "2.0", generator = "BadVeggies" },
            ["scene"] = 0,
            ["scenes"] = new[] { new { nodes = Enumerable.Range(0, nodes.Count) } },
            ["nodes"] = nodes,
            ["meshes"] = meshes,
            ["materials"] = new[] { material },
        };
        var images = new List<object>();
        if (first.Texture is { } texture)
        {
            pbr["baseColorTexture"] = Picture(texture);
            material["alphaMode"] = "MASK";
            material["alphaCutoff"] = PlantMesh.AlphaCutoff;
            if (first.NormalMap is { } relief) material["normalTexture"] = Picture(relief);
        }
        if (first.GlowMap is { } light)
        {
            material["emissiveTexture"] = Picture(light);
            float share = MathF.Min(first.Glow, 1);
            material["emissiveFactor"] = new[] { share, share, share };
            if (first.Glow > 1)
            {
                material["extensions"] = new { KHR_materials_emissive_strength = new { emissiveStrength = first.Glow } };
                root["extensionsUsed"] = new[] { "KHR_materials_emissive_strength" };
            }
        }
        if (images.Count > 0)
        {
            bool pixelated = (first.Texture ?? first.GlowMap)!.Pixelated;
            root["textures"] = Enumerable.Range(0, images.Count).Select(i => new { source = i, sampler = 0 }).ToArray();
            root["samplers"] = new[] { new { magFilter = pixelated ? 9728 : 9729, minFilter = pixelated ? 9986 : 9987, wrapS = 10497, wrapT = 10497 } };
            root["images"] = images;
        }
        Begin();
        root["buffers"] = new[] { new { byteLength = (int)bin.Length } };
        root["bufferViews"] = views;
        root["accessors"] = accessors;

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(root);
        int padded = (json.Length + 3) & ~3;
        using var glb = new MemoryStream();
        using var w = new BinaryWriter(glb);
        w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + padded + 8 + bin.Length));
        w.Write((uint)padded); w.Write(0x4E4F534Au); w.Write(json);
        for (int i = json.Length; i < padded; i++) w.Write((byte)' ');
        w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray());
        w.Flush();
        return glb.ToArray();

        object Picture(Image image)
        {
            int start = Begin();
            bin.Write(PngWriter.Encode(image));
            views.Add(new { buffer = 0, byteOffset = start, byteLength = (int)bin.Length - start });
            images.Add(new { bufferView = views.Count - 1, mimeType = "image/png" });
            return new { index = images.Count - 1 };
        }

        int Begin()
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            return (int)bin.Length;
        }

        (Dictionary<string, int> Attributes, int Indices) Geometry(PlantMesh mesh)
        {
            var v = mesh.Vertices;
            var (min, max) = mesh.Bounds();
            var attributes = new Dictionary<string, int>
            {
                ["POSITION"] = Attribute(v.Length, 5126, "VEC3", 12, false, (s, i) => Floats(s, v[i].Position.X, v[i].Position.Y, v[i].Position.Z),
                    (new[] { min.X, min.Y, min.Z }, new[] { max.X, max.Y, max.Z })),
                ["NORMAL"] = Attribute(v.Length, 5126, "VEC3", 12, false, (s, i) =>
                {
                    var n = Vector3.Normalize(v[i].Normal);
                    Floats(s, n.X, n.Y, n.Z);
                }),
                ["COLOR_0"] = Attribute(v.Length, 5121, "VEC4", 4, true, (s, i) =>
                {
                    s[0] = Unorm8(v[i].Color.X); s[1] = Unorm8(v[i].Color.Y); s[2] = Unorm8(v[i].Color.Z); s[3] = 255;
                }),
                // glTF requires TEXCOORD_0 to exist before TEXCOORD_1, even on untextured plants.
                ["TEXCOORD_0"] = Attribute(v.Length, 5126, "VEC2", 8, false, (s, i) => Floats(s, v[i].Uv.X, v[i].Uv.Y)),
                ["TEXCOORD_1"] = Attribute(v.Length, 5123, "VEC2", 4, true, (s, i) =>
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(s, Unorm16(v[i].Wind.X));
                    BinaryPrimitives.WriteUInt16LittleEndian(s[2..], Unorm16(v[i].Wind.Y));
                }),
            };
            if (pickable && v.Any(x => x.Fruit > 0))
                attributes["TEXCOORD_2"] = Attribute(v.Length, 5123, "VEC2", 4, true, (s, i) => BinaryPrimitives.WriteUInt32LittleEndian(s, Unorm16(v[i].Fruit)));
            bool wide = v.Length > 65535;
            int start = Begin();
            Span<byte> index = stackalloc byte[4];
            foreach (int i in mesh.Indices)
            {
                BinaryPrimitives.WriteInt32LittleEndian(index, i);
                bin.Write(index[..(wide ? 4 : 2)]);
            }
            views.Add(new { buffer = 0, byteOffset = start, byteLength = (int)bin.Length - start, target = 34963 });
            accessors.Add(new { bufferView = views.Count - 1, componentType = wide ? 5125 : 5123, count = mesh.Indices.Length, type = "SCALAR" });
            return (attributes, accessors.Count - 1);
        }

        int Attribute(int count, int componentType, string type, int stride, bool normalized, WriteVertex write, (float[] Min, float[] Max)? range = null)
        {
            int offset = Begin();
            Span<byte> item = stackalloc byte[stride];
            for (int i = 0; i < count; i++) { write(item, i); bin.Write(item); }
            views.Add(new { buffer = 0, byteOffset = offset, byteLength = stride * count, target = 34962 });
            var accessor = new Dictionary<string, object>
            {
                ["bufferView"] = views.Count - 1, ["componentType"] = componentType, ["count"] = count, ["type"] = type,
            };
            if (normalized) accessor["normalized"] = true;
            if (range is { } bounds) { accessor["min"] = bounds.Min; accessor["max"] = bounds.Max; }
            accessors.Add(accessor);
            return accessors.Count - 1;
        }
    }

    private delegate void WriteVertex(Span<byte> target, int index);

    private static void Floats(Span<byte> target, params ReadOnlySpan<float> values)
    {
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(target[(i * 4)..], values[i]);
    }

    private static byte Unorm8(float x) => (byte)(Math.Clamp(x, 0, 1) * 255 + 0.5f);
    private static ushort Unorm16(float x) => (ushort)(Math.Clamp(x, 0, 1) * 65535 + 0.5f);
}

public static class PlantExporter
{
    /// <summary>Writes one GLB per level, a thumbnail and the recipe. Returns the paths written.</summary>
    /// <param name="chopped">Also write the stump, the felled top and the logs, if it is a tree.</param>
    /// <param name="pickable">Mark the fruit in every level so a shader can hide it, and write one fruit by itself, if there is any.</param>
    public static IReadOnlyList<string> Export(Plant plant, string folder, string name, bool chopped = false, bool pickable = false)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"'{name}' is not a usable file name.");
        Directory.CreateDirectory(folder);
        var written = new List<string>();
        foreach (var lod in plant.Lods)
        {
            string id = $"{name}_{lod.Label}";
            Write($"{id}.glb", GlbWriter.Encode(lod.Mesh, id, lod.MaxDistance, pickable));
        }
        if (chopped && Chopper.Chop(plant) is { } pieces) Write($"{name}_Chopped.glb", GlbWriter.Encode(pieces, name, pickable));
        if (pickable && Mesher.BuildFruit(plant.Recipe) is { } fruit) Write($"{name}_Fruit.glb", GlbWriter.Encode(fruit, $"{name}_Fruit"));
        Write($"{name}.png", PngWriter.Encode(Rasterizer.Thumbnail(plant.Lods[0].Mesh, 512)));
        Write($"{name}.veggie.json", Encoding.UTF8.GetBytes(plant.Recipe.ToJson()));
        return written;

        void Write(string file, byte[] data)
        {
            string path = Path.Combine(folder, file);
            File.WriteAllBytes(path, data);
            written.Add(path);
        }
    }
}
