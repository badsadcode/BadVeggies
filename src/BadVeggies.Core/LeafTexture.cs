using System.Collections.Concurrent;
using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// The only texture a plant uses: a 512x256 greyscale atlas tinted by vertex colour.
/// Left half: a leaf cluster with alpha. Right half: opaque bark streaks, so wood and foliage
/// share one material. Halves are this large so mipmaps don't bleed holes into the trunk.
/// </summary>
public static class LeafTexture
{
    public const int Height = 256;
    private const int PixelatedHeight = 32;
    private static readonly ConcurrentDictionary<(Motif, bool), Image> Cache = new();

    /// <summary>What the left half shows. The first three match <see cref="LeafShape"/>.</summary>
    public enum Motif { Round, Pointed, Needle, Blades, Frond }

    public static Image Get(Motif motif, bool pixelated) => Cache.GetOrAdd((motif, pixelated), key => Draw(key.Item1, key.Item2));

    private static Image Draw(Motif shape, bool pixelated)
    {
        const int samples = 3;
        int size = pixelated ? PixelatedHeight : Height;
        var pixels = new byte[size * 2 * size * 4];
        var leaves = Layout(shape, pixelated ? 1.08f : 1.3f); // retro cards are big enough for square corners to show
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float alpha = 0, light = 0;
                for (int s = 0; s < samples * samples; s++)
                {
                    var p = new Vector2((x + (s % samples + 0.5f) / samples) / size, (y + (s / samples + 0.5f) / samples) / size) * 2 - Vector2.One;
                    float hit = Sample(leaves, shape, p);
                    if (hit > 0) { alpha++; light += hit; }
                }
                // Transparent pixels keep a leaf-like grey: no dark fringes after filtering.
                Put(x, y, alpha > 0 ? light / alpha : 0.8f, alpha / (samples * samples));
            }
        var rng = new Rng(77);
        var streak = new float[Height];
        for (int x = 0; x < Height; x++) streak[x] = rng.Range(0.8f, 1);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Wobble uses whole periods, so the bark tiles vertically.
                float full = x * Height / size;
                float wobble = full + 5 * MathF.Sin(MathF.Tau * y / size * 2 + full * 0.05f) + Height;
                int i = (int)(wobble / 6) * 6;
                float edge = wobble / 6 - (int)(wobble / 6);
                Put(size + x, y, float.Lerp(streak[i % Height], streak[(i + 6) % Height], edge), 1);
            }
        return new Image(size * 2, size, pixels, pixelated);

        void Put(int x, int y, float grey, float alpha)
        {
            if (pixelated)
            {
                // Hard edges and six dithered shades.
                alpha = alpha > 0.45f ? 1 : 0;
                grey = MathF.Floor(grey * 6 + ((x + y) % 2 == 0 ? 0.25f : 0.75f)) / 6;
            }
            int o = (y * size * 2 + x) * 4;
            pixels[o] = pixels[o + 1] = pixels[o + 2] = (byte)(Math.Clamp(grey, 0, 1) * 255);
            pixels[o + 3] = (byte)(alpha * 255);
        }
    }

    private readonly record struct Leaf(Vector2 Origin, Vector2 Dir, float Length, float Width, float Light);

    private static List<Leaf> Layout(Motif shape, float corners)
    {
        var rng = new Rng(1234 + (ulong)shape);
        var leaves = new List<Leaf>();
        if (shape == Motif.Needle)
        {
            // A drooping spray: a spine down the card with needles raking off both sides.
            for (int i = 0; i < 64; i++)
            {
                float t = i / 63f, side = i % 2 == 0 ? 1 : -1;
                float a = side * float.Lerp(1.15f, 0.25f, t) + rng.Signed() * 0.12f;
                leaves.Add(new(new Vector2(0, -0.95f + 1.35f * t), new Vector2(MathF.Sin(a), MathF.Cos(a)),
                    float.Lerp(0.95f, 0.5f, t) * rng.Range(0.85f, 1), 0.09f, rng.Range(0.68f, 1)));
            }
            return leaves;
        }
        if (shape == Motif.Blades)
        {
            for (int i = 0; i < 22; i++)
            {
                float x = -0.6f + 1.2f * (i * 7 % 22) / 21f;
                leaves.Add(new(new Vector2(x, 1.02f), Vector2.Normalize(new Vector2(x * 0.55f + rng.Signed() * 0.15f, -1)), rng.Range(1.1f, 1.95f), 0.085f, rng.Range(0.62f, 1)));
            }
            return leaves;
        }
        if (shape == Motif.Frond)
        {
            for (int i = 0; i < 26; i++)
            {
                float t = i / 2 / 12f, side = i % 2 == 0 ? 1 : -1;
                leaves.Add(new(new Vector2(0, 0.85f - 1.7f * t), Vector2.Normalize(new Vector2(side, -0.45f)), 1.05f - 0.85f * t, 0.085f, rng.Range(0.75f, 1)));
            }
            leaves.Add(new(new Vector2(0, 1), new Vector2(0, -1), 2, 0.05f, 0.7f));
            return leaves;
        }
        int count = shape == Motif.Round ? 52 : 64;
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f); // outer leaves first, so inner ones overlap them
            float a = i * 2.39996323f + rng.Signed() * 0.3f;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            float length = rng.Range(0.42f, 0.56f);
            // Stretched towards the corners: a round cluster on a square card wastes a fifth of its pixels.
            float reach = MathF.Min(1 / MathF.Max(MathF.Abs(dir.X), MathF.Abs(dir.Y)), corners);
            leaves.Add(new(dir * float.Lerp(0.98f * reach - length, 0, t * t), dir, length, length * (shape == Motif.Round ? 0.34f : 0.24f), rng.Range(0.66f, 0.86f) + 0.14f * t));
        }
        return leaves;
    }

    /// <summary>Brightness of the topmost leaf at p, or 0 where there is none.</summary>
    private static float Sample(List<Leaf> leaves, Motif shape, Vector2 p)
    {
        for (int i = leaves.Count - 1; i >= 0; i--)
        {
            var leaf = leaves[i];
            var d = p - leaf.Origin;
            float along = Vector2.Dot(d, leaf.Dir) / leaf.Length;
            if (along is < 0 or > 1) continue;
            float side = (d.X * leaf.Dir.Y - d.Y * leaf.Dir.X) / leaf.Width;
            float outline = shape == Motif.Round ? MathF.Sqrt(MathF.Sin(MathF.PI * along)) : MathF.Sin(MathF.PI * MathF.Pow(along, 0.75f));
            if (MathF.Abs(side) > outline) continue;
            float vein = MathF.Abs(side) < 0.09f ? 0.07f : 0;
            return leaf.Light * (0.82f + 0.18f * along) * (side > 0 ? 1 : 0.92f) + vein;
        }
        return 0;
    }
}
