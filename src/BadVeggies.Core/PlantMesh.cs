using System.Numerics;
using System.Runtime.InteropServices;

namespace BadVeggies.Core;

/// <param name="Color">Linear RGB, multiplied with the texture.</param>
/// <param name="Wind">X: how far the vertex bends (0 at the ground, 1 at the top). Y: leaf flutter.</param>
/// <param name="Fruit">0 for the plant itself. The fruits of a mesh are numbered from the lowest up, evenly from just above 0 to 1.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Vertex(Vector3 Position, Vector3 Normal, Vector3 Color, Vector2 Uv, Vector2 Wind, float Fruit = 0);

/// <summary>RGBA8, sRGB colour with straight alpha, top row first.</summary>
/// <param name="Pixelated">Show hard pixels instead of filtering.</param>
public sealed record Image(int Width, int Height, byte[] Pixels, bool Pixelated = false);

/// <summary>A finished plant level. Always one mesh, one material, one draw call.</summary>
/// <param name="NormalMap">Same layout as the texture, green up as in glTF. Only near levels of the realistic style have one.</param>
/// <param name="GlowMap">Light the plant gives off, on the same texture coordinates, see <see cref="GlowTexture"/>. Not tinted by vertex colour.</param>
/// <param name="Glow">Multiplies the glow map; may be above 1.</param>
public sealed record PlantMesh(Vertex[] Vertices, int[] Indices, Image? Texture, bool DoubleSided, Image? NormalMap = null, Image? GlowMap = null, float Glow = 1)
{
    public int TriangleCount => Indices.Length / 3;
    public bool AlphaCutout => Texture is not null;
    public const float AlphaCutoff = 0.4f;

    public (Vector3 Min, Vector3 Max) Bounds()
    {
        if (Vertices.Length == 0) return (Vector3.Zero, Vector3.Zero);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in Vertices) { min = Vector3.Min(min, v.Position); max = Vector3.Max(max, v.Position); }
        return (min, max);
    }
}

internal sealed class MeshBuilder
{
    private readonly List<Vertex> _vertices = [];
    private readonly List<int> _indices = [];

    public int TriangleCount => _indices.Count / 3;
    /// <summary>What is added from now on belongs to this fruit, see <see cref="Vertex"/>.</summary>
    public float Fruit { get; set; }

    public int Add(Vector3 position, Vector3 normal, Vector3 color, Vector2 uv, float flutter = 0)
    {
        _vertices.Add(new Vertex(position, normal, color, uv, new Vector2(0, flutter), Fruit));
        return _vertices.Count - 1;
    }

    public Vector3 Position(int vertex) => _vertices[vertex].Position;

    /// <summary>The same vertex for a face that looks the other way.</summary>
    public int AddMirrored(int vertex)
    {
        _vertices.Add(_vertices[vertex] with { Normal = -_vertices[vertex].Normal });
        return _vertices.Count - 1;
    }

    public void Triangle(int a, int b, int c) { _indices.Add(a); _indices.Add(b); _indices.Add(c); }

    /// <summary>Draws the first triangles last. Order costs nothing, but whatever is hidden by then is skipped by the GPU.</summary>
    public void MoveToEnd(int triangles)
    {
        var first = _indices.GetRange(0, triangles * 3);
        _indices.RemoveRange(0, triangles * 3);
        _indices.AddRange(first);
    }

    /// <summary>Wraps everything so far in a slightly larger, inside-out dark copy. Only its far side shows: an outline.</summary>
    public void AddOutline(float width)
    {
        int vertices = _vertices.Count, indices = _indices.Count;
        for (int i = 0; i < vertices; i++)
        {
            var v = _vertices[i];
            _vertices.Add(v with { Position = v.Position + v.Normal * width, Color = v.Color * 0.03f, Uv = GlowTexture.Unlit(v.Uv) });
        }
        for (int i = 0; i < indices; i += 3)
            Triangle(_indices[i] + vertices, _indices[i + 2] + vertices, _indices[i + 1] + vertices);
    }

    /// <param name="top">Height that bends all the way; at least that of the mesh itself. Matters for mats, where everything is low.</param>
    public PlantMesh Build(Image? texture, bool doubleSided, bool flatShaded, bool linearWind = false, float top = 1e-4f)
    {
        foreach (var v in _vertices) top = MathF.Max(top, v.Position.Y);
        // Bend depends on position only, so touching parts always move together.
        var vertices = _vertices.Select(v => v with
        {
            Wind = new Vector2(MathF.Pow(Math.Clamp(v.Position.Y / top, 0, 1), linearWind ? 1 : 1.6f), v.Wind.Y),
        }).ToArray();
        var indices = _indices.ToArray();
        if (!flatShaded) return new PlantMesh(vertices, indices, texture, doubleSided);

        var flat = new Vertex[indices.Length];
        for (int i = 0; i < indices.Length; i += 3)
        {
            Vertex a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
            var normal = Geo.SafeNormalize(Vector3.Cross(b.Position - a.Position, c.Position - a.Position), Vector3.UnitY);
            var color = (a.Color + b.Color + c.Color) / 3;
            // Without a texture, these only say how much the face glows.
            Vector2 ua = a.Uv, ub = b.Uv, uc = c.Uv;
            if (texture is null) ua = ub = uc = (a.Uv + b.Uv + c.Uv) / 3;
            flat[i] = a with { Normal = normal, Color = color, Uv = ua };
            flat[i + 1] = b with { Normal = normal, Color = color, Uv = ub };
            flat[i + 2] = c with { Normal = normal, Color = color, Uv = uc };
        }
        return new PlantMesh(flat, Enumerable.Range(0, flat.Length).ToArray(), texture, doubleSided);
    }
}
