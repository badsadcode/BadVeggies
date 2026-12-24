using Godot;
using static BadVeggies.World.Noise;

namespace BadVeggies.World;

/// <summary>Every texture that is not a plant, painted from noise at startup. All of them tile.</summary>
public static class Textures
{
    private const int LayerSize = 1024;

    /// <summary>r = cloud shape, g = broad general-purpose noise.</summary>
    public static Image CloudMap() => Paint(1024, (u, v) =>
    {
        float wx = u + Fbm(u * 5, v * 5, 5, 3, 5) * 0.04f, wy = v + Fbm(u * 5, v * 5, 6, 3, 5) * 0.04f;
        float puffs = 1 - Cells(wx * 9, wy * 9, 11, 9).Near;
        float small = 1 - Cells(wx * 23, wy * 23, 12, 23).Near;
        float shape = 0.5f + Fbm(u * 4, v * 4, 10, 5, 4) * 0.75f;
        return new Color(shape * 0.62f + puffs * 0.26f + small * 0.12f, 0.5f + Fbm(u * 4, v * 4, 20, 7, 4) * 0.75f, 0);
    });

    /// <summary>rg = slope, b = height.</summary>
    public static Image Waves()
    {
        const int n = 512;
        var height = new float[n * n];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                height[y * n + x] = 0.5f + Fbm(u * 6, v * 6, 31, 5, 6, 0.55f) * 0.7f;
            }
        });
        return Paint(n, (u, v) =>
        {
            int x = (int)(u * n), y = (int)(v * n);
            float dx = height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n], dy = height[(y + 1) % n * n + x] - height[(y + n - 1) % n * n + x];
            return new Color(0.5f + dx * 7, 0.5f + dy * 7, height[y * n + x]);
        });
    }

    /// <summary>Billowy 3D noise that eats away at the edges of clouds.</summary>
    /// <returns>Slices for <see cref="Volume"/>.</returns>
    public static Image[] CloudDetail()
    {
        const int n = 64;
        var slices = new Image[n];
        Parallel.For(0, n, z =>
        {
            var data = new byte[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float sum = Billow(x, y, z, 6) * 0.55f + Billow(x, y, z, 12) * 0.3f + Billow(x, y, z, 24) * 0.15f;
                    data[y * n + x] = (byte)(Math.Clamp(sum, 0, 1) * 255);
                }
            slices[z] = Image.CreateFromData(n, n, false, Image.Format.L8, data);
        });
        return slices;

        static float Billow(int x, int y, int z, int cells)
        {
            float px = (float)x / n * cells, py = (float)y / n * cells, pz = (float)z / n * cells;
            int cx = (int)px, cy = (int)py, cz = (int)pz;
            float near = 9;
            for (int k = -1; k <= 1; k++)
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int wx = Wrap(cx + i, cells), wy = Wrap(cy + j, cells), wz = Wrap(cz + k, cells) * 977 + cells;
                        float dx = cx + i + Noise.Random(wx, wy, (uint)wz) - px, dy = cy + j + Noise.Random(wx, wy, (uint)wz + 3) - py, dz = cz + k + Noise.Random(wx, wy, (uint)wz + 5) - pz;
                        near = Math.Min(near, dx * dx + dy * dy + dz * dz);
                    }
            return 1 - Math.Min(MathF.Sqrt(near), 1);
        }
    }

    /// <summary>Ground materials: 0 grass, 1 forest floor, 2 rock, 3 gravel and sand.</summary>
    /// <returns>Images for <see cref="Layers"/>.</returns>
    public static (Image[] Albedo, Image[] Normal) GroundLayers()
    {
        Func<Canvas>[] painters = [Grass, ForestFloor, Rock, Gravel];
        var results = new (Image, Image)[painters.Length];
        Parallel.For(0, painters.Length, i => results[i] = painters[i]().Finish());
        return ([.. results.Select(r => r.Item1)], [.. results.Select(r => r.Item2)]);
    }

    // Images can be painted on any thread. Sending them to the graphics card from another than the main one now and then
    // hangs the game while it loads, so that is left to whoever calls these two.

    public static Texture2DArray Layers(Image[] images)
    {
        var array = new Texture2DArray();
        array.CreateFromImages([.. images]);
        return array;
    }

    public static ImageTexture3D Volume(Image[] slices)
    {
        var texture = new ImageTexture3D();
        texture.Create(slices[0].GetFormat(), slices[0].GetWidth(), slices[0].GetHeight(), slices.Length, false, [.. slices]);
        return texture;
    }

    private static Canvas Grass()
    {
        var c = new Canvas(5.5f, 0.92f);
        c.Fill((u, v) => (Fbm(u * 8, v * 8, 1, 4, 8) * 0.1f + 0.12f, Mix(Rgb(0x2B3413), Rgb(0x3B4A1C), 0.5f + Fbm(u * 12, v * 12, 2, 3, 12))));
        c.Strokes(90000, 3, 22, 46, 1.3f, 0.75f, r => Mix(Mix(Rgb(0x32471A), Rgb(0x6C8A34), r), Rgb(0x9A9150), r > 0.9f ? 0.6f : 0));
        return c;
    }

    private static Canvas ForestFloor()
    {
        var c = new Canvas(5, 0.95f);
        c.Fill((u, v) => (Fbm(u * 6, v * 6, 1, 6, 6) * 0.25f + 0.2f, Mix(Rgb(0x46362A), Rgb(0x5E4A36), 0.5f + Fbm(u * 10, v * 10, 2, 4, 10))));
        c.Strokes(26000, 4, 10, 26, 1.2f, 0.5f, r => Mix(Rgb(0x5C4630), Rgb(0x9A7A50), r));
        c.Leaves(5200, 5, 6, 13, r => r > 0.75f ? Mix(Rgb(0x455323), Rgb(0x5E6B2C), r * 4 - 3) : Mix(Rgb(0x6B4826), Rgb(0xAE7F42), r));
        return c;
    }

    private static Canvas Rock()
    {
        var c = new Canvas(26, 0.82f);
        c.Fill((u, v) =>
        {
            float wu = u + Fbm(u * 4, v * 4, 1, 4, 4) * 0.09f, wv = v + Fbm(u * 4, v * 4, 2, 4, 4) * 0.09f;
            float slabs = Ridged(wu * 4, wv * 4, 4, 6, 4), grain = Fbm(u * 32, v * 32, 5, 5, 32);
            float layers = Fbm(u * 2, wv * 14, 7, 4, 2);
            float h = 0.42f + slabs * 0.38f + grain * 0.1f + layers * 0.16f;
            var color = Mix(Rgb(0x4B4A47), Rgb(0x8D8982), Math.Clamp(h * 1.25f - 0.2f + grain * 0.3f, 0, 1));
            color = Mix(color, Rgb(0x7A6A55), Smooth(0.05f, 0.45f, Fbm(u * 5, v * 5, 8, 4, 5)) * 0.55f);
            return (h, Mix(color, Rgb(0x9A9C8B), Smooth(0.2f, 0.45f, Fbm(u * 22, v * 22, 9, 4, 22)) * 0.4f)); // lichen
        });
        return c;
    }

    private static Canvas Gravel()
    {
        var c = new Canvas(9, 0.85f);
        c.Fill((u, v) =>
        {
            float sand = Fbm(u * 48, v * 48, 1, 4, 48) * 0.06f + Fbm(u * 5, v * 5, 2, 4, 5) * 0.1f + 0.22f;
            var color = Mix(Rgb(0xA99A7E), Rgb(0xD2C4A2), 0.5f + Fbm(u * 60, v * 60, 3, 3, 60));
            foreach (var (cells, chance, size) in new[] { (46, 0.55f, 0.42f), (17, 0.35f, 0.4f) })
            {
                var (near, _, cell) = Cells(u * cells + Fbm(u * 40, v * 40, 6, 2, 40) * 0.12f, v * cells, (uint)cells, cells);
                float pick = (cell & 1023) / 1023f, radius = size * (0.5f + ((cell >> 10) & 255) / 510f);
                if (pick > chance || near > radius) continue;
                float dome = MathF.Sqrt(1 - near * near / (radius * radius));
                float h = sand + dome * 3.4f / cells * (cells == 17 ? 1.6f : 1);
                if (h <= sand + 0.01f) continue;
                sand = h;
                color = Mix(Mix(Rgb(0x55534F), Rgb(0xA39B8D), ((cell >> 18) & 255) / 255f), Rgb(0x7D5F4A), ((cell >> 26) & 7) == 0 ? 0.6f : 0);
                color = Mix(color, Rgb(0x2C2A27), (1 - dome) * 0.45f);
            }
            return (sand, color);
        });
        return c;
    }

    private static Color Rgb(int hex) => Color.Color8((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
    private static Color Mix(Color a, Color b, float t) => a.Lerp(b, Math.Clamp(t, 0, 1));

    private static Image Paint(int size, Func<float, float, Color> pixel)
    {
        var data = new byte[size * size * 4];
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++) Write(data, (y * size + x) * 4, pixel((float)x / size, (float)y / size));
        });
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return image;
    }

    private static void Write(byte[] data, int at, Color c)
    {
        data[at] = Byte(c.R); data[at + 1] = Byte(c.G); data[at + 2] = Byte(c.B); data[at + 3] = Byte(c.A);
        static byte Byte(float x) => (byte)(Math.Clamp(x, 0, 1) * 255 + 0.5f);
    }

    /// <summary>A height field with colours. Later strokes cover lower ones, like things lying on the ground.</summary>
    private sealed class Canvas(float relief, float roughness)
    {
        private const int N = LayerSize;
        private readonly float[] _height = new float[N * N];
        private readonly Color[] _color = new Color[N * N];

        public void Fill(Func<float, float, (float, Color)> pixel) => Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++) (_height[y * N + x], _color[y * N + x]) = pixel((float)x / N, (float)y / N);
        });

        public void Strokes(int count, uint seed, float shortest, float longest, float width, float lift, Func<float, Color> palette)
        {
            for (int s = 0; s < count; s++)
            {
                float x = Noise.Random(s, 0, seed) * N, y = Noise.Random(s, 1, seed) * N, angle = Noise.Random(s, 2, seed) * MathF.Tau;
                float length = Lerp(shortest, longest, Noise.Random(s, 3, seed)), bend = (Noise.Random(s, 4, seed) - 0.5f) * 0.06f;
                float top = 0.15f + lift * Noise.Random(s, 6, seed);
                var color = palette(Noise.Random(s, 5, seed));
                for (float t = 0; t < length; t += 0.8f)
                {
                    float along = t / length, half = width * (1 - along) + 0.4f, h = top * (0.35f + 0.65f * along);
                    for (float w = -half; w <= half; w += 0.8f)
                        Put(x - MathF.Sin(angle) * w, y + MathF.Cos(angle) * w, h * (1 - 0.3f * MathF.Abs(w) / half), color * (0.55f + 0.6f * along));
                    x += MathF.Cos(angle); y += MathF.Sin(angle);
                    angle += bend;
                }
            }
        }

        public void Leaves(int count, uint seed, float smallest, float largest, Func<float, Color> palette)
        {
            for (int s = 0; s < count; s++)
            {
                float cx = Noise.Random(s, 0, seed) * N, cy = Noise.Random(s, 1, seed) * N, angle = Noise.Random(s, 2, seed) * MathF.Tau;
                float size = Lerp(smallest, largest, Noise.Random(s, 3, seed)), top = 0.3f + 0.6f * Noise.Random(s, 4, seed), tilt = (Noise.Random(s, 6, seed) - 0.5f) * 0.4f;
                var color = palette(Noise.Random(s, 5, seed));
                for (float a = -1; a <= 1; a += 0.7f / size)
                    for (float b = -1; b <= 1; b += 0.7f / size)
                    {
                        float edge = MathF.Abs(b) / (0.55f * (1 - a * a) + 0.001f);
                        if (edge > 1) continue;
                        float vein = MathF.Abs(b) < 0.06f ? 0.75f : 1;
                        float px = a * size, py = b * size;
                        Put(cx + px * MathF.Cos(angle) - py * MathF.Sin(angle), cy + px * MathF.Sin(angle) + py * MathF.Cos(angle),
                            top + a * tilt * 0.3f - edge * 0.05f, color * vein * (0.9f + 0.2f * a));
                    }
            }
        }

        private void Put(float x, float y, float height, Color color)
        {
            int p = Wrap((int)y, N) * N + Wrap((int)x, N);
            if (height < _height[p]) return;
            _height[p] = height;
            _color[p] = color;
        }

        public (Image Albedo, Image Normal) Finish()
        {
            var albedo = new byte[N * N * 4];
            var normal = new byte[N * N * 4];
            Parallel.For(0, N, y =>
            {
                for (int x = 0; x < N; x++)
                {
                    int p = y * N + x;
                    float h = _height[p];
                    float dx = At(x + 1, y) - At(x - 1, y), dy = At(x, y + 1) - At(x, y - 1);
                    float around = (At(x + 4, y) + At(x - 4, y) + At(x, y + 4) + At(x, y - 4) + At(x + 9, y + 9) + At(x - 9, y - 9)) / 6;
                    float cavity = Math.Clamp(1 - (around - h) * 1.6f, 0.25f, 1);
                    float nx = -dx * relief * 0.5f, ny = -dy * relief * 0.5f, inverse = 1 / MathF.Sqrt(nx * nx + ny * ny + 1);
                    var c = _color[p];
                    Write(albedo, p * 4, new Color(c.R, c.G, c.B, h));
                    Write(normal, p * 4, new Color(0.5f + nx * inverse * 0.5f, 0.5f + ny * inverse * 0.5f, roughness, cavity));
                }
            });
            return (Mipped(albedo), Mipped(normal));

            float At(int x, int y) => _height[Wrap(y, N) * N + Wrap(x, N)];
            static Image Mipped(byte[] data)
            {
                var image = Image.CreateFromData(N, N, false, Image.Format.Rgba8, data);
                image.GenerateMipmaps();
                return image;
            }
        }
    }
}
