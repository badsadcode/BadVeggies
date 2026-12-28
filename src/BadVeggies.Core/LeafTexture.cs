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

    /// <summary>What the left half shows.</summary>
    public enum Motif { Round, Pointed, Needle, Blades, Frond, Bough, Lobed, Palmate, Compound, Mat, Pad, Gills }

    /// <summary>Only the realistic style tells all leaf shapes apart; the others use the nearest simple one.</summary>
    public static Motif Of(LeafShape shape, bool realistic) => shape switch
    {
        LeafShape.Round => Motif.Round,
        LeafShape.Needle => Motif.Needle,
        LeafShape.Pointed => Motif.Pointed,
        LeafShape.Lobed => realistic ? Motif.Lobed : Motif.Round,
        LeafShape.Palmate => realistic ? Motif.Palmate : Motif.Pointed,
        _ => realistic ? Motif.Compound : Motif.Pointed,
    };

    public static Image Get(Motif motif, bool pixelated) => Cache.GetOrAdd((motif, pixelated), key => Draw(key.Item1, key.Item2));

    private static Image Draw(Motif shape, bool pixelated)
    {
        const int samples = 3;
        int size = pixelated ? PixelatedHeight : Height;
        var pixels = new byte[size * 2 * size * 4];
        var leaves = Layout(shape, pixelated ? 1.08f : 1.3f); // retro cards are big enough for square corners to show
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float alpha = 0, light = 0;
                for (int s = 0; s < samples * samples; s++)
                {
                    var p = new Vector2((x + (s % samples + 0.5f) / samples) / size, (y + (s / samples + 0.5f) / samples) / size) * 2 - Vector2.One;
                    float hit = shape == Motif.Mat ? MatSample(p, pixelated ? 9 : 21, out _, out _) : Sample(leaves, shape, p);
                    if (hit > 0) { alpha++; light += hit; }
                }
                // Transparent pixels keep a leaf-like grey: no dark fringes after filtering.
                Put(x, y, alpha > 0 ? light / alpha : 0.8f, alpha / (samples * samples));
            }
        });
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

    /// <summary>Leaf cards a skirt texture spans, across and down.</summary>
    public static int SkirtSpan(bool pixelated) => pixelated ? 2 : 3;

    private static readonly ConcurrentDictionary<(Motif, bool, BarkKind?, int, int), Image> Painted = new();

    /// <summary>
    /// The same atlas with the leaf half replaced by overlapping rows of leaf cards, opaque except for a ragged
    /// lower hem. Wrapped around a cone it looks like a tier covered in cards, for the price of the bare cone.
    /// </summary>
    /// <param name="realistic">The bark to go with it, for the realistic style.</param>
    /// <param name="cards">How many cards are painted in: match what the nearer level has on the same area.</param>
    public static Image Skirt(Motif motif, bool pixelated, int cards, BarkKind? realistic = null) => Paint(motif, pixelated, realistic, cards, SkirtSpan(pixelated), tuft: false);

    /// <summary>The same idea for round crowns: one side of a leaf clump, solid in the middle and ragged all around.</summary>
    /// <param name="span">How many leaf cards wide it is.</param>
    public static Image Tuft(Motif motif, int cards, int span, BarkKind? realistic = null) => Paint(motif, false, realistic, cards, span, tuft: true);

    private static Image Paint(Motif motif, bool pixelated, BarkKind? realistic, int cards, int span, bool tuft) => Painted.GetOrAdd((motif, pixelated, realistic, cards, tuft ? span : 0), _ =>
    {
        const float gap = 0.7f; // the dark core seen between cards; half as bright, in sRGB
        var source = realistic is { } bark ? RealisticTexture.Get(motif, bark, true).Albedo : Get(motif, pixelated);
        int size = pixelated ? PixelatedHeight * span : Height, cell = size / span;
        var pixels = new byte[size * 2 * size * 4];
        var grey = new Vector3[size * size];
        var alpha = new float[size * size];
        float room = (size - cell * 1.1f) / 2; // how far from the middle a card can lie without being cut off
        for (int i = 0; i < grey.Length; i++) (grey[i], alpha[i]) = (new Vector3(realistic is null ? gap : 0.42f), Solid(i % size, i / size) ? 1 : 0);

        var rng = new Rng(4242 + (ulong)motif);
        for (int i = 0; i < cards; i++) // bottom row first: upper cards hang over lower ones
        {
            float x = (i * 0.61803399f % 1 + rng.Signed() * 0.05f) * size, y = size - cell * 0.5f - (size - cell * 0.3f) * i / cards;
            float half = cell * 0.5f * (pixelated ? 1 : rng.Range(0.9f, 1.15f)), tint = rng.Range(0.88f, 1), turn = pixelated ? 0 : rng.Signed() * 0.2f;
            if (tuft)
            {
                // Sunflower spiral, rim first: the middle cards end up on top.
                float a = i * 2.39996323f, r = room * MathF.Sqrt(1 - i / (float)cards);
                (x, y, turn) = (size / 2f + r * MathF.Cos(a), size / 2f + r * MathF.Sin(a), rng.Range(0, MathF.Tau));
            }
            float cos = MathF.Cos(turn), sin = MathF.Sin(turn);
            int reach = (int)(half * 1.3f) + 1;
            for (int py = Math.Max((int)y - reach, 0); py <= Math.Min((int)y + reach, size - 1); py++)
                for (int px = (int)x - reach; px <= (int)x + reach; px++)
                {
                    float dx = (px + 0.5f - x) / half, dy = (py + 0.5f - y) / half;
                    float u = (dx * cos + dy * sin + 1) / 2, v = (dy * cos - dx * sin + 1) / 2;
                    if (u is < 0 or >= 1 || v is < 0 or >= 1) continue;
                    var (g, a) = Average(u, v, 0.25f / half);
                    int at = py * size + (px % size + size) % size;
                    grey[at] = Vector3.Lerp(grey[at], g * tint, alpha[at] > 0 ? a : 1);
                    alpha[at] = MathF.Max(alpha[at], a);
                }
        }
        int scale = size / source.Height;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int o = (y * size * 2 + x) * 4, i = y * size + x;
                for (int k = 0; k < 3; k++) pixels[o + k] = (byte)(Math.Clamp(grey[i][k], 0, 1) * 255);
                pixels[o + 3] = (byte)(alpha[i] * 255);
                Array.Copy(source.Pixels, (y / scale * source.Width + source.Height + x / scale) * 4, pixels, o + size * 4, 4);
            }
        return new Image(size * 2, size, pixels, pixelated);

        bool Solid(int x, int y) => tuft
            ? new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).Length() < room
            : y < size - cell * 0.55f;

        (Vector3 Color, float Alpha) Average(float u, float v, float step)
        {
            var g = Vector3.Zero;
            float a = 0;
            for (int s = 0; s < 4; s++)
            {
                int sx = Math.Clamp((int)((u + (s % 2 * 2 - 1) * step * 0.5f) * source.Height), 0, source.Height - 1);
                int sy = Math.Clamp((int)((v + (s / 2 * 2 - 1) * step * 0.5f) * source.Height), 0, source.Height - 1);
                int o = (sy * source.Width + sx) * 4;
                g += new Vector3(source.Pixels[o], source.Pixels[o + 1], source.Pixels[o + 2]) / 255f / 4;
                a += source.Pixels[o + 3] / 255f / 4;
            }
            return (g, pixelated ? MathF.Round(a) : a);
        }
    });

    internal readonly record struct Leaf(Vector2 Origin, Vector2 Dir, float Length, float Width, float Light);

    /// <summary>A patch of duckweed: hundreds of tiny round leaves in a circle with a ragged shore. 0 where there is water.</summary>
    /// <param name="tilt">Direction from the middle of the leaf, for a normal map.</param>
    internal static float MatSample(Vector2 p, int across, out Vector2 tilt, out float hue)
    {
        (tilt, hue) = (default, 0);
        var g = (p + Vector2.One) / 2 * across;
        float best = 0, nearest = 1;
        for (int j = (int)g.Y - 1; j <= (int)g.Y + 1; j++)
            for (int i = (int)g.X - 1; i <= (int)g.X + 1; i++)
            {
                var rng = new Rng(Rng.Key(0xD0C, j * 977 + i));
                var at = new Vector2(i + rng.Range(0.2f, 0.8f), j + rng.Range(0.2f, 0.8f));
                float size = rng.Range(0.5f, 0.72f), away = (at / across * 2 - Vector2.One).Length(), missing = rng.Value(), light = rng.Range(0.7f, 1), tone = rng.Signed();
                // Thinner towards the shore, and never cut off by it.
                if (away + size * 2 / across > 0.985f || missing < 0.05f + 0.55f * MathF.Pow(away, 6)) continue;
                var d = (g - at) / size;
                float r = d.Length();
                if (r >= 1 || r > nearest) continue;
                (nearest, tilt, hue) = (r, d, tone);
                best = light * (1 - 0.25f * r * r);
            }
        return best;
    }

    internal static List<Leaf> Layout(Motif shape, float corners)
    {
        var rng = new Rng(1234 + (ulong)shape);
        var leaves = new List<Leaf>();
        if (shape is Motif.Mat or Motif.Pad) return leaves;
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
        if (shape == Motif.Bough)
        {
            // A whole conifer branch, trunk end at the bottom, filling a kite that is widest at BoughWidest.
            // Twigs rake forward from the spine, each with needles on both sides.
            const int twigs = 26;
            for (int i = 0; i <= twigs; i++)
            {
                float t = i / (float)twigs, side = i == twigs ? 0 : i % 2 == 0 ? 1 : -1;
                var from = new Vector2(0, 0.97f - 1.6f * t);
                var dir = Vector2.Normalize(new Vector2(side, -0.75f));
                // As long as the kite allows in this direction.
                float room = 0;
                while (room < 2 && InKite(from + dir * (room + 0.02f))) room += 0.02f;
                float length = room * rng.Range(0.86f, 0.98f);
                int needles = Math.Max((int)(length * 26), 5);
                for (int k = 0; k < needles; k++)
                {
                    float along = k / (float)needles, tilt = (k % 2 == 0 ? 1 : -1) * rng.Range(0.45f, 0.75f);
                    var needle = new Vector2(dir.X * MathF.Cos(tilt) - dir.Y * MathF.Sin(tilt), dir.X * MathF.Sin(tilt) + dir.Y * MathF.Cos(tilt));
                    leaves.Add(new(from + dir * (length * along * 0.85f), needle, rng.Range(0.17f, 0.24f) * (1 - 0.35f * along), 0.024f, rng.Range(0.6f, 0.85f) + 0.15f * along));
                }
                leaves.Add(new(from, dir, length, 0.018f, 0.5f));
            }
            leaves.Add(new(new Vector2(0, 1), new Vector2(0, -1), 1.75f, 0.03f, 0.42f));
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

    /// <summary>Where a bough is widest, from trunk end (0) to tip (1).</summary>
    public const float BoughWidest = 0.42f;

    private static bool InKite(Vector2 p)
    {
        float along = (1 - p.Y) / 2;
        return MathF.Abs(p.X) < (along < BoughWidest ? along / BoughWidest : (1 - along) / (1 - BoughWidest));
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
