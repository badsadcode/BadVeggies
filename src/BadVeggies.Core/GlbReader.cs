using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json;

namespace BadVeggies.Core;

/// <summary>Reads back files written by <see cref="GlbWriter"/>. Not a general glTF importer: anything else is refused.</summary>
public static class GlbReader
{
    public static (PlantMesh Mesh, float? MaxDistance) Decode(byte[] glb)
    {
        if (glb.Length < 28 || BinaryPrimitives.ReadUInt32LittleEndian(glb) != 0x46546C67) throw new InvalidDataException("Not a GLB file.");
        int jsonLength = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
        using var doc = JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var root = doc.RootElement;
        if (root.GetProperty("asset").GetProperty("generator").GetString() != "BadVeggies") throw new InvalidDataException("Only GLB files made by BadVeggies can be read.");
        int bin = 28 + jsonLength;

        var primitive = root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var attributes = primitive.GetProperty("attributes");
        var (position, count) = Accessor(attributes.GetProperty("POSITION").GetInt32());
        int normal = Accessor(attributes.GetProperty("NORMAL").GetInt32()).Offset, color = Accessor(attributes.GetProperty("COLOR_0").GetInt32()).Offset;
        int uv = Accessor(attributes.GetProperty("TEXCOORD_0").GetInt32()).Offset, wind = Accessor(attributes.GetProperty("TEXCOORD_1").GetInt32()).Offset;
        int fruit = attributes.TryGetProperty("TEXCOORD_2", out var marks) ? Accessor(marks.GetInt32()).Offset : -1;
        var vertices = new Vertex[count];
        for (int i = 0; i < count; i++)
            vertices[i] = new Vertex(
                new(F(position + i * 12), F(position + i * 12 + 4), F(position + i * 12 + 8)),
                new(F(normal + i * 12), F(normal + i * 12 + 4), F(normal + i * 12 + 8)),
                new Vector3(glb[color + i * 4], glb[color + i * 4 + 1], glb[color + i * 4 + 2]) / 255,
                new(F(uv + i * 8), F(uv + i * 8 + 4)),
                new Vector2(U16(wind + i * 4), U16(wind + i * 4 + 2)) / 65535,
                fruit < 0 ? 0 : U16(fruit + i * 4) / 65535f);

        int indexAccessor = primitive.GetProperty("indices").GetInt32();
        var (index, indexCount) = Accessor(indexAccessor);
        bool wide = root.GetProperty("accessors")[indexAccessor].GetProperty("componentType").GetInt32() == 5125;
        var indices = new int[indexCount];
        for (int i = 0; i < indexCount; i++) indices[i] = wide ? BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(index + i * 4)) : U16(index + i * 2);

        Image? texture = null, relief = null, light = null;
        float glow = 1;
        var material = root.GetProperty("materials")[0];
        if (root.TryGetProperty("images", out var images))
        {
            bool pixelated = root.GetProperty("samplers")[0].GetProperty("magFilter").GetInt32() == 9728;
            texture = Picture(material.GetProperty("pbrMetallicRoughness"), "baseColorTexture");
            relief = Picture(material, "normalTexture");
            light = Picture(material, "emissiveTexture");
            if (light != null) glow = material.GetProperty("emissiveFactor")[0].GetSingle();
            if (material.TryGetProperty("extensions", out var more)) glow *= more.GetProperty("KHR_materials_emissive_strength").GetProperty("emissiveStrength").GetSingle();

            Image? Picture(JsonElement owner, string name)
            {
                if (!owner.TryGetProperty(name, out var used)) return null;
                int i = used.GetProperty("index").GetInt32();
                var view = root.GetProperty("bufferViews")[images[i].GetProperty("bufferView").GetInt32()];
                return DecodePng(glb.AsSpan(bin + view.GetProperty("byteOffset").GetInt32(), view.GetProperty("byteLength").GetInt32()), pixelated);
            }
        }
        float? distance = root.GetProperty("nodes")[0].TryGetProperty("extras", out var extras) && extras.TryGetProperty("maxDistance", out var d) ? d.GetSingle() : null;
        return (new PlantMesh(vertices, indices, texture, material.GetProperty("doubleSided").GetBoolean(), relief, light, glow), distance);

        (int Offset, int Count) Accessor(int i)
        {
            var accessor = root.GetProperty("accessors")[i];
            var view = root.GetProperty("bufferViews")[accessor.GetProperty("bufferView").GetInt32()];
            return (bin + view.GetProperty("byteOffset").GetInt32(), accessor.GetProperty("count").GetInt32());
        }
        float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(glb.AsSpan(at));
        ushort U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(glb.AsSpan(at));
    }

    /// <summary>The subset <see cref="PngWriter"/> produces: RGBA8, unfiltered rows.</summary>
    private static Image DecodePng(ReadOnlySpan<byte> png, bool pixelated)
    {
        int width = 0, height = 0;
        using var packed = new MemoryStream();
        for (int at = 8; at < png.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png[at..]);
            var type = png.Slice(at + 4, 4);
            var data = png.Slice(at + 8, length);
            if (type.SequenceEqual("IHDR"u8)) { width = BinaryPrimitives.ReadInt32BigEndian(data); height = BinaryPrimitives.ReadInt32BigEndian(data[4..]); }
            if (type.SequenceEqual("IDAT"u8)) packed.Write(data);
            at += length + 12;
        }
        packed.Position = 0;
        using var rows = new ZLibStream(packed, CompressionMode.Decompress);
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            if (rows.ReadByte() != 0) throw new InvalidDataException("Unexpected PNG row filter.");
            rows.ReadExactly(pixels, y * width * 4, width * 4);
        }
        return new Image(width, height, pixels, pixelated);
    }
}
