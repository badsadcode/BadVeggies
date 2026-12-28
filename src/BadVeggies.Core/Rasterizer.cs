using System.Numerics;

namespace BadVeggies.Core;

/// <summary>What the GPU will have to shade, measured by actually drawing the plant from the side.</summary>
/// <param name="Overdraw">Average layers per visible pixel if nothing were hidden by depth: the worst case. 1 is perfect.</param>
/// <param name="Tested">The same with depth testing, triangles drawn in mesh order: what one plant on screen really costs.</param>
/// <param name="Covered">Share of the plant's bounding rectangle that is visibly plant.</param>
/// <param name="Wasted">Share of shaded pixels that the alpha cutout then throws away.</param>
public readonly record struct OverdrawStats(float Overdraw, float Tested, float Wasted, float Covered);

/// <summary>Small orthographic software renderer. Needs no GPU, so thumbnails, billboards and stats work in the CLI and tests.</summary>
public static class Rasterizer
{
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-0.5f, 0.8f, 0.6f));

    private static readonly float[] Linear = Enumerable.Range(0, 256).Select(i => Geo.SrgbToLinear(i / 255f)).ToArray();

    /// <summary>Albedo and Glow are flat colours for billboards; Matte is lit, but leaves out the plant's own light.</summary>
    private enum Pass { Lit, Night, Matte, Albedo, Glow }

    /// <summary>Lit picture on a transparent background, framed to fit.</summary>
    /// <param name="night">Moonlight instead of the sun: for plants that glow.</param>
    public static Image Thumbnail(PlantMesh mesh, int size, float yaw = 0.6f, float pitch = 0.25f, bool night = false) => Portrait(mesh, size, yaw, pitch, night ? Pass.Night : Pass.Lit);

    private static Image Portrait(PlantMesh mesh, int size, float yaw, float pitch, Pass pass)
    {
        var (right, up, back) = Camera(yaw, pitch);
        var (min, max) = ViewBounds(mesh, right, up);
        var center = (min + max) / 2;
        float half = MathF.Max(MathF.Max(max.X - min.X, max.Y - min.Y) / 2 * 1.06f, 1e-4f);
        return Draw(mesh, size, size, right, up, back, center - new Vector2(half), center + new Vector2(half), pass, out _);
    }

    /// <summary>Two lit pictures framed alike, so they can be compared pixel by pixel.</summary>
    public static (Image A, Image B) Pair(PlantMesh a, PlantMesh b, int size, float yaw, float pitch)
    {
        var (right, up, back) = Camera(yaw, pitch);
        var (minA, maxA) = ViewBounds(a, right, up);
        var (minB, maxB) = ViewBounds(b, right, up);
        Vector2 min = Vector2.Min(minA, minB), max = Vector2.Max(maxA, maxB), center = (min + max) / 2;
        var half = new Vector2(MathF.Max(max.X - min.X, max.Y - min.Y) / 2);
        return (Draw(a, size, size, right, up, back, center - half, center + half, Pass.Lit, out _),
                Draw(b, size, size, right, up, back, center - half, center + half, Pass.Lit, out _));
    }

    /// <summary>Camera pitches that <see cref="Brightness"/> alternates between.</summary>
    internal static readonly (float, float) EyeLevel = (0.05f, 0.2f), FromAbove = (0.5f, 0.9f);

    /// <summary>Average lit brightness (linear) of the plant's pixels, from all around.</summary>
    /// <param name="glow">Its own light counts too.</param>
    internal static float Brightness(PlantMesh mesh, (float Low, float High) pitch, bool glow = false)
    {
        var sum = Vector3.Zero;
        float weight = 0;
        for (int view = 0; view < 8; view++)
        {
            var image = Portrait(mesh, 24, 0.4f + view * MathF.Tau / 8, view % 2 == 0 ? pitch.Low : pitch.High, glow ? Pass.Lit : Pass.Matte);
            for (int o = 0; o < image.Pixels.Length; o += 4)
            {
                float alpha = image.Pixels[o + 3];
                sum += new Vector3(Linear[image.Pixels[o]], Linear[image.Pixels[o + 1]], Linear[image.Pixels[o + 2]]) * alpha;
                weight += alpha;
            }
        }
        return Vector3.Dot(sum, new Vector3(0.2126f, 0.7152f, 0.0722f)) / MathF.Max(weight, 1);
    }

    /// <summary>Unlit colour that exactly fills the given rectangle, for billboards.</summary>
    /// <param name="glow">The light the plant gives off instead of its colour.</param>
    internal static Image Albedo(PlantMesh mesh, int width, int height, float yaw, float pitch, Vector2 min, Vector2 max, bool glow = false)
    {
        var (right, up, back) = Camera(yaw, pitch);
        return Draw(mesh, width, height, right, up, back, min, max, glow ? Pass.Glow : Pass.Albedo, out _);
    }

    public static OverdrawStats MeasureOverdraw(PlantMesh mesh)
    {
        const int views = 3;
        float overdraw = 0, tested = 0, wasted = 0, covered = 0;
        // From the side, where layers pile up the most. Mats on the ground are a mere line from there, so from a low camera.
        var (low, high) = mesh.Bounds();
        float pitch = high.Y - low.Y < 0.15f * MathF.Min(high.X - low.X, high.Z - low.Z) ? 0.3f : 0;
        for (int i = 0; i < views; i++)
        {
            var (right, up, back) = Camera(0.6f + i * MathF.Tau / views, pitch);
            var (min, max) = ViewBounds(mesh, right, up);
            Draw(mesh, 128, 128, right, up, back, min, max, Pass.Albedo, out var s);
            overdraw += s.Overdraw / views; tested += s.Tested / views; wasted += s.Wasted / views; covered += s.Covered / views;
        }
        return new OverdrawStats(overdraw, tested, wasted, covered);
    }

    internal static (Vector3 Right, Vector3 Up, Vector3 Back) Camera(float yaw, float pitch)
    {
        var back = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var right = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
        return (right, Vector3.Cross(back, right), back);
    }

    private static (Vector2 Min, Vector2 Max) ViewBounds(PlantMesh mesh, Vector3 right, Vector3 up)
    {
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var v in mesh.Vertices)
        {
            var p = new Vector2(Vector3.Dot(v.Position, right), Vector3.Dot(v.Position, up));
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        return (min, Vector2.Max(max, min + new Vector2(1e-4f)));
    }

    private static Image Draw(PlantMesh mesh, int width, int height, Vector3 right, Vector3 up, Vector3 back,
        Vector2 min, Vector2 max, Pass pass, out OverdrawStats stats)
    {
        const int ss = 2;
        int w = width * ss, h = height * ss;
        var depth = new float[w * h];
        Array.Fill(depth, float.MinValue);
        var color = new Vector3[w * h];
        long shaded = 0, discarded = 0, passed = 0;
        var scale = new Vector2(w, h) / (max - min);

        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            Vertex a = mesh.Vertices[mesh.Indices[i]], b = mesh.Vertices[mesh.Indices[i + 1]], c = mesh.Vertices[mesh.Indices[i + 2]];
            Vector3 pa = Project(a.Position), pb = Project(b.Position), pc = Project(c.Position);
            float area = (pb.X - pa.X) * (pc.Y - pa.Y) - (pc.X - pa.X) * (pb.Y - pa.Y);
            bool front = area < 0; // screen y points down
            if (area == 0 || !front && !mesh.DoubleSided) continue;
            int x0 = Math.Max(0, (int)MathF.Min(pa.X, MathF.Min(pb.X, pc.X))), x1 = Math.Min(w - 1, (int)MathF.Max(pa.X, MathF.Max(pb.X, pc.X)));
            int y0 = Math.Max(0, (int)MathF.Min(pa.Y, MathF.Min(pb.Y, pc.Y))), y1 = Math.Min(h - 1, (int)MathF.Max(pa.Y, MathF.Max(pb.Y, pc.Y)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float wa = ((pb.X - px) * (pc.Y - py) - (pc.X - px) * (pb.Y - py)) / area;
                    float wb = ((pc.X - px) * (pa.Y - py) - (pa.X - px) * (pc.Y - py)) / area;
                    float wc = 1 - wa - wb;
                    if (wa < 0 || wb < 0 || wc < 0) continue;
                    shaded++;
                    int at = y * w + x;
                    float z = pa.Z * wa + pb.Z * wb + pc.Z * wc;
                    if (z > depth[at]) passed++;
                    var texel = Vector3.One;
                    if (mesh.Texture is { } tex)
                    {
                        var uv = a.Uv * wa + b.Uv * wb + c.Uv * wc;
                        int o = (Wrap(uv.Y, tex.Height) * tex.Width + Wrap(uv.X, tex.Width)) * 4;
                        if (tex.Pixels[o + 3] < PlantMesh.AlphaCutoff * 255) { discarded++; continue; }
                        texel = new Vector3(Linear[tex.Pixels[o]], Linear[tex.Pixels[o + 1]], Linear[tex.Pixels[o + 2]]);
                    }
                    if (z <= depth[at]) continue;
                    depth[at] = z;
                    var rgb = (a.Color * wa + b.Color * wb + c.Color * wc) * texel;
                    if (pass == Pass.Glow) rgb = Vector3.Zero;
                    if (pass is Pass.Lit or Pass.Matte or Pass.Night)
                    {
                        var n = Geo.SafeNormalize(a.Normal * wa + b.Normal * wb + c.Normal * wc, Vector3.UnitY) * (front ? 1 : -1);
                        rgb *= new Vector3(1.75f, 1.6f, 1.3f) * MathF.Max(Vector3.Dot(n, Sun), 0) + new Vector3(0.42f, 0.5f, 0.6f) * (0.7f + 0.3f * n.Y);
                        if (pass == Pass.Night) rgb *= new Vector3(0.035f, 0.055f, 0.1f);
                    }
                    if (mesh.GlowMap is { } glow && pass is Pass.Lit or Pass.Night or Pass.Glow)
                    {
                        var uv = a.Uv * wa + b.Uv * wb + c.Uv * wc;
                        int o = (Wrap(uv.Y, glow.Height) * glow.Width + Wrap(uv.X, glow.Width)) * 4;
                        rgb += new Vector3(Linear[glow.Pixels[o]], Linear[glow.Pixels[o + 1]], Linear[glow.Pixels[o + 2]]) * (pass == Pass.Glow ? 1 : mesh.Glow);
                    }
                    color[at] = rgb;
                }
        }

        long covered = depth.LongCount(d => d > float.MinValue);
        stats = covered == 0 ? default : new OverdrawStats(shaded / (float)covered, passed / (float)covered, discarded / (float)shaded, covered / (float)(w * h));

        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var sum = Vector3.Zero;
                int hits = 0;
                for (int s = 0; s < ss * ss; s++)
                {
                    int at = (y * ss + s / ss) * w + x * ss + s % ss;
                    if (depth[at] > float.MinValue) { sum += color[at]; hits++; }
                }
                if (hits == 0) continue;
                sum /= hits;
                int o = (y * width + x) * 4;
                pixels[o] = Byte(sum.X); pixels[o + 1] = Byte(sum.Y); pixels[o + 2] = Byte(sum.Z);
                pixels[o + 3] = (byte)(255 * hits / (ss * ss));
            }
        return new Image(width, height, pixels);

        Vector3 Project(Vector3 p) => new(
            (Vector3.Dot(p, right) - min.X) * scale.X, (max.Y - Vector3.Dot(p, up)) * scale.Y, Vector3.Dot(p, back));
        static byte Byte(float linear) => (byte)(Geo.LinearToSrgb(linear) * 255 + 0.5f);
        static int Wrap(float t, int size) => Math.Min((int)((t - MathF.Floor(t)) * size), size - 1);
    }
}
