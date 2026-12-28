using System.Collections.Concurrent;
using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// The atlas of the realistic style, in the same layout as <see cref="LeafTexture"/> but in colour, larger, and with a
/// normal map. Left half: a twig with separate leaves, growing from the bottom edge. Right half: bark that tiles both ways,
/// and at the far right a plain strip for fruit and everything else without a pattern.
/// Still tinted by vertex colour, so one texture serves every species with that leaf and bark.
/// </summary>
internal static class RealisticTexture
{
    public const int Size = 512;
    /// <summary>Where the bark is, across the whole atlas.</summary>
    public const float BarkLeft = 0.5f, BarkWidth = 0.4375f;
    public static readonly Vector2 SolidUv = new(0.97f, 0.5f);
    /// <summary>What <see cref="SolidUv"/> looks like.</summary>
    private const float Plain = 0.92f;

    private static readonly ConcurrentDictionary<(LeafTexture.Motif, BarkKind, bool), Lazy<(Image, Image)>> Cache = new();

    /// <param name="half">Half the resolution, for levels seen from further away.</param>
    public static (Image Albedo, Image Normal) Get(LeafTexture.Motif motif, BarkKind bark, bool half) => Cache.GetOrAdd((motif, bark, half), key => new(() =>
    {
        if (!key.Item3) return Draw(key.Item1, key.Item2);
        var (albedo, normal) = Get(key.Item1, key.Item2, false);
        return (Halve(albedo), Halve(normal));
    })).Value;

    private static (Image, Image) Draw(LeafTexture.Motif motif, BarkKind bark)
    {
        var albedo = new byte[Size * 2 * Size * 4];
        var normal = new byte[Size * 2 * Size * 4];
        DrawLeaves(motif, albedo, normal);
        DrawBark(bark, albedo, normal);
        return (new Image(Size * 2, Size, albedo), new Image(Size * 2, Size, normal));
    }

    // ---------------------------------------------------------------- leaves

    private enum Blade { Smooth, Toothed, Lobed, Palmate, Needle, Twig }

    /// <param name="Light">Lower leaves lie in the shade of the ones above.</param>
    /// <param name="Hue">-1: young and yellowish, 1: old and bluish.</param>
    private readonly record struct Leaf(Vector2 Origin, Vector2 Dir, float Length, float Width, float Light, float Hue, Blade Blade);

    private static void DrawLeaves(LeafTexture.Motif motif, byte[] albedo, byte[] normal)
    {
        const int samples = 2;
        bool whole = motif is LeafTexture.Motif.Mat or LeafTexture.Motif.Pad or LeafTexture.Motif.Gills;
        var leaves = whole ? [] : Layout(motif);
        // Rows of tiles, so that every pixel only looks at the leaves near it.
        const int tiles = 16;
        var near = new List<Leaf>[tiles * tiles];
        for (int i = 0; i < near.Length; i++)
        {
            var middle = (new Vector2(i % tiles + 0.5f, i / tiles + 0.5f) / tiles * 2 - Vector2.One);
            near[i] = leaves.Where(l =>
            {
                var d = middle - l.Origin;
                float along = Math.Clamp(Vector2.Dot(d, l.Dir), -0.2f * l.Length, l.Length);
                return Vector2.Distance(d, l.Dir * along) < l.Width * 1.6f + 0.14f;
            }).ToList();
        }
        Parallel.For(0, Size, y =>
        {
            for (int x = 0; x < Size; x++)
            {
                var mine = near[y * tiles / Size * tiles + x * tiles / Size];
                var color = Vector3.Zero;
                var facing = Vector3.Zero;
                int hits = 0;
                for (int s = 0; s < samples * samples; s++)
                {
                    var p = new Vector2((x + (s % samples + 0.5f) / samples) / Size, (y + (s / samples + 0.5f) / samples) / Size) * 2 - Vector2.One;
                    if (!(whole ? Floating(motif, p, out var c, out var n) : Sample(mine, p, out c, out n))) continue;
                    color += c; facing += n; hits++;
                }
                int o = (y * Size * 2 + x) * 4;
                Put(albedo, o, hits > 0 ? color / hits : new Vector3(0.62f, 0.64f, 0.55f), hits / (float)(samples * samples));
                PutNormal(normal, o, hits > 0 ? facing / hits : Vector3.UnitZ);
            }
        });
    }

    /// <summary>Leaves seen from straight above: a sheet of duckweed, or one lily leaf that fills the square.</summary>
    private static bool Floating(LeafTexture.Motif motif, Vector2 p, out Vector3 color, out Vector3 normal)
    {
        if (motif == LeafTexture.Motif.Mat)
        {
            float light = LeafTexture.MatSample(p, 34, out var d, out float hue);
            normal = new Vector3(d.X * 0.5f, -d.Y * 0.5f, 1);
            color = Vector3.Lerp(Vector3.One, hue < 0 ? new Vector3(1.05f, 1, 0.7f) : new Vector3(0.8f, 0.92f, 0.85f), MathF.Abs(hue)) * light;
            return light > 0;
        }
        if (motif == LeafTexture.Motif.Gills)
        {
            float edge = Gill(p, out float slope2);
            var turn = p.Length() > 1e-4f ? new Vector2(-p.Y, p.X) / p.Length() : Vector2.Zero;
            normal = new Vector3(turn.X * slope2, -turn.Y * slope2, 1);
            color = new Vector3(0.95f, 0.93f, 0.9f) * (0.35f + 0.65f * edge);
            return true;
        }
        // Veins fan out from the stalk and fork on the way.
        float r = p.Length(), a = MathF.Atan2(p.Y, p.X) / MathF.Tau + 0.5f;
        float vein = 0, slope = 0;
        foreach (var (count, from) in new[] { (13, 0f), (26, 0.45f), (52, 0.75f) })
        {
            float x = (a * count + 0.06f * MathF.Sin(r * 9 + count)) % 1 - 0.5f, wide = 0.028f * count / MathF.Max(r, 0.08f) / 6.3f;
            float line = MathF.Exp(-x * x / (wide * wide)) * Step(from, from + 0.12f, r);
            if (line > vein) (vein, slope) = (line, x / wide * line);
        }
        float patches = Fractal(p.X * 0.5f + 0.5f, p.Y * 0.5f + 0.5f, 6, 6, 4, 61);
        var around = r > 1e-4f ? new Vector2(-p.Y, p.X) / r : Vector2.Zero;
        normal = new Vector3(around.X * slope * 0.5f, -around.Y * slope * 0.5f, 1);
        color = Vector3.Lerp(new Vector3(0.9f, 0.92f, 0.88f), new Vector3(1.06f, 1.04f, 0.8f), vein * 0.8f) * (0.72f + 0.35f * patches - 0.12f * MathF.Pow(MathF.Min(r, 1), 6));
        return true;
    }

    /// <summary>The underside of a cap: thin blades from the stem to the rim, with more of them starting further out.</summary>
    /// <returns>1 on the edge of a gill, towards 0 in the gaps between.</returns>
    internal static float Gill(Vector2 p, out float slope)
    {
        float r = MathF.Min(p.Length(), 1), a = MathF.Atan2(p.Y, p.X) / MathF.Tau + 0.5f, best = 0;
        slope = 0;
        foreach (var (count, from) in new[] { (44, 0f), (88, 0.34f), (176, 0.68f) })
        {
            float x = (a * count + 0.05f * MathF.Sin(r * 11)) % 1 - 0.5f;
            // As thick near the stem as at the rim.
            float wide = Math.Clamp(0.0045f * count / MathF.Max(r, 0.05f), 0.08f, 0.34f), line = MathF.Exp(-x * x / (wide * wide)) * Step(from, from + 0.1f, r);
            if (line > best) (best, slope) = (line, Math.Clamp(x / wide, -1, 1) * line * 0.8f);
        }
        return MathF.Max(best, 0.12f) * (1 - 0.35f * MathF.Pow(r, 8));
    }

    /// <summary>Glowing veins in <see cref="BarkKind.Veined"/>: 1 in the middle of one.</summary>
    internal static float Vein(float u, float v)
    {
        float bend = Fractal(u, v, 6, 6, 3, 83) - 0.5f;
        var (border, _) = Cells(u + bend * 0.16f, v + bend * 0.12f, 5, 3);
        var (twig, _) = Cells(u + bend * 0.09f, v - bend * 0.1f, 15, 10);
        // Some fade out, and the small ones only grow near the big ones.
        float strength = Step(0.4f, 0.68f, Fractal(u, v, 4, 4, 2, 89));
        float big = 1 - Step(0.005f, 0.055f, border), small = (1 - Step(0.01f, 0.09f, twig)) * (1 - Step(0.05f, 0.3f, border)) * 0.4f;
        return MathF.Max(big, small) * strength;
    }

    private static List<Leaf> Layout(LeafTexture.Motif motif)
    {
        var rng = new Rng(9000 + (ulong)motif);
        var leaves = new List<Leaf>();
        switch (motif)
        {
            case LeafTexture.Motif.Needle:
                // Three tufted twigs with thin needles all around.
                for (int twig = 0; twig < 5; twig++)
                {
                    float lean = (twig - 2) * 0.42f;
                    var from = new Vector2((twig - 2) * 0.05f, 0.95f - MathF.Abs(twig - 2) * 0.12f);
                    var dir = Vector2.Normalize(new Vector2(MathF.Sin(lean), -MathF.Cos(lean)));
                    float length = 1.45f - 0.17f * MathF.Abs(twig - 2);
                    leaves.Add(new(from, dir, length, 0.018f, 0.5f, 0, Blade.Twig));
                    for (int i = 0; i < 105; i++)
                    {
                        float t = i / 104f, tilt = (i % 2 == 0 ? 1 : -1) * rng.Range(0.35f, 0.95f) * (1.1f - 0.6f * t);
                        leaves.Add(new(from + dir * (length * (0.1f + 0.86f * t)), Turn(dir, tilt), rng.Range(0.24f, 0.34f), 0.016f, rng.Range(0.55f, 1), rng.Signed(), Blade.Needle));
                    }
                }
                return leaves;
            case LeafTexture.Motif.Bough:
                return LeafTexture.Layout(motif, 1.3f).Select(l => new Leaf(l.Origin, l.Dir, l.Length, l.Width, l.Light, rng.Signed(), l.Width < 0.02f || l.Width > 0.028f ? Blade.Twig : Blade.Needle)).ToList();
            case LeafTexture.Motif.Frond:
                for (int i = 0; i < 62; i++)
                {
                    float t = i / 2 / 31f, side = i % 2 == 0 ? 1 : -1;
                    leaves.Add(new(new Vector2(0, 0.88f - 1.72f * t), Vector2.Normalize(new Vector2(side, -0.55f - 0.6f * t)), (1.04f - 0.72f * t) * rng.Range(0.92f, 1), 0.038f, rng.Range(0.75f, 1), rng.Signed(), Blade.Smooth));
                }
                leaves.Add(new(new Vector2(0, 1), new Vector2(0, -1), 1.95f, 0.022f, 0.85f, -1, Blade.Twig));
                return leaves;
        }

        // A branching twig. Leaves are placed from the base up, so younger ones lie on top.
        var (blade, size, width) = motif switch
        {
            LeafTexture.Motif.Pointed => (Blade.Toothed, 0.4f, 0.23f),
            LeafTexture.Motif.Lobed => (Blade.Lobed, 0.5f, 0.3f),
            LeafTexture.Motif.Palmate => (Blade.Palmate, 0.4f, 0.4f),
            LeafTexture.Motif.Compound => (Blade.Toothed, 0.19f, 0.25f),
            _ => (Blade.Toothed, 0.36f, 0.33f),
        };
        const int sides = 7;
        for (int i = 0; i <= sides; i++)
        {
            float t = i / (float)sides;
            var from = new Vector2(0.06f * MathF.Sin(t * 5), 0.98f - 1.15f * t);
            float turn = i == sides ? 0 : (i % 2 == 0 ? 1 : -1) * float.Lerp(1.15f, 0.6f, t) + rng.Signed() * 0.1f;
            var dir = Turn(new Vector2(0, -1), turn);
            // As long as the card allows.
            float length = 0.62f;
            while (length < 1.3f && Vector2.Abs(from + dir * (length + 0.05f + size * 0.75f)) is { X: < 1, Y: < 1 }) length += 0.05f;
            if (i == sides) length = MathF.Min(length, 0.55f);
            leaves.Add(new(from, dir, length, 0.014f, 0.45f, 0, Blade.Twig));
            int count = motif == LeafTexture.Motif.Compound ? Math.Max((int)(length / 0.2f), 3) : Math.Max((int)(length / (size * 0.36f)), 3);
            for (int k = 0; k <= count; k++)
            {
                float u = k / (float)count, side = k == count ? 0 : k % 2 == 0 ? 1 : -1;
                var at = from + dir * (length * (0.2f + 0.8f * u));
                var leafDir = Turn(dir, side * rng.Range(0.6f, 1.05f) + rng.Signed() * 0.15f);
                float light = 0.68f + 0.32f * (0.5f * u + 0.5f * rng.Value());
                if (motif != LeafTexture.Motif.Compound) { AddFitting(at, leafDir, size * rng.Range(0.78f, 1.08f), light, rng.Signed()); continue; }
                // Leaflets in pairs along their own stalk.
                float reach = 0.5f * rng.Range(0.8f, 1.05f), hue = rng.Signed();
                leaves.Add(new(at, leafDir, reach, 0.007f, 0.8f, -0.5f, Blade.Twig));
                for (int j = 0; j < 9; j++)
                {
                    float v = (j / 2 + 1) / 5f, way = j == 8 ? 0 : j % 2 == 0 ? 1 : -1;
                    AddFitting(at + leafDir * (reach * (j == 8 ? 0.95f : v)), Turn(leafDir, way * 1.05f), size * (1.1f - 0.25f * v), light, hue);
                }
            }
        }
        // The main twig goes under everything.
        leaves.Insert(0, new(new Vector2(0, 1), new Vector2(0, -1), 1.2f, 0.02f, 0.42f, 0, Blade.Twig));
        return leaves;

        // Nothing may touch the card's edge: a leaf cut off straight gives the card away.
        void AddFitting(Vector2 at, Vector2 dir, float length, float light, float hue)
        {
            var tip = Vector2.Abs(at + dir * length);
            float over = MathF.Max(tip.X, tip.Y) - 0.98f;
            if (over > 0) length = MathF.Max(length - over * 1.45f, length * 0.4f);
            leaves.Add(new(at, dir, length, length * width, light, hue, blade));
        }
    }

    private static Vector2 Turn(Vector2 d, float angle)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new(d.X * c - d.Y * s, d.X * s + d.Y * c);
    }

    private static bool Sample(List<Leaf> leaves, Vector2 p, out Vector3 color, out Vector3 normal)
    {
        (color, normal) = (default, Vector3.UnitZ);
        for (int i = leaves.Count - 1; i >= 0; i--)
        {
            var leaf = leaves[i];
            if (!Hit(leaf, p, out float along, out float side, out float edge)) continue;
            float light = leaf.Light;
            // Shadows of the next few leaves above.
            for (int k = i + 1; k < Math.Min(i + 14, leaves.Count); k++)
                if (leaves[k].Blade != Blade.Twig && Hit(leaves[k], p + new Vector2(0.018f, -0.024f), out _, out _, out _)) { light *= 0.72f; break; }
            var across = new Vector2(leaf.Dir.Y, -leaf.Dir.X);
            if (leaf.Blade is Blade.Twig)
            {
                color = new Vector3(0.95f, 0.8f, 0.62f) * light;
                normal = new Vector3(across.X * side * 0.7f, -across.Y * side * 0.7f, 1);
                return true;
            }
            var tint = leaf.Hue < 0 ? Vector3.Lerp(Vector3.One, new Vector3(1.08f, 1.03f, 0.74f), -leaf.Hue) : Vector3.Lerp(Vector3.One, new Vector3(0.84f, 0.92f, 0.95f), leaf.Hue);
            float tilt = side * 0.45f;
            if (leaf.Blade != Blade.Needle)
            {
                float rib = MathF.Abs(side) * leaf.Width / 0.0065f;
                // Side veins leave the rib at an angle; the leaf bulges between them.
                float vein = (along * 7 - MathF.Abs(side) * 1.3f) % 1;
                vein = (vein + 1) % 1;
                float line = MathF.Exp(-MathF.Min(vein, 1 - vein) * 16);
                light *= 0.93f + 0.1f * MathF.Sin(MathF.PI * vein) + 0.09f * line - 0.14f * edge * edge;
                light *= side > 0 ? 1.04f : 0.93f;
                if (rib < 1.4f) { light *= 1.22f; tint = Vector3.Lerp(tint, new Vector3(1.1f, 1.08f, 0.8f), 0.6f); }
                tilt += (vein - 0.5f) * 0.25f;
            }
            color = tint * light;
            normal = new Vector3(across.X * tilt, -across.Y * tilt, 1);
            return true;
        }
        return false;
    }

    /// <param name="side">-1 to 1 from edge to edge.</param>
    /// <param name="edge">0 on the rib, 1 on the outline.</param>
    private static bool Hit(Leaf leaf, Vector2 p, out float along, out float side, out float edge)
    {
        var d = p - leaf.Origin;
        along = Vector2.Dot(d, leaf.Dir) / leaf.Length;
        side = (d.X * leaf.Dir.Y - d.Y * leaf.Dir.X) / leaf.Width;
        edge = 0;
        if (leaf.Blade == Blade.Palmate) return HitPalmate(d, leaf, ref along, ref side, ref edge);
        if (along is < 0 or > 1 || MathF.Abs(side) > 1) return false;
        float a = along, outline = leaf.Blade switch
        {
            Blade.Twig => 1 - 0.55f * a,
            Blade.Needle => MathF.Min(1, (1 - a) * 6),
            Blade.Lobed => MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(a, 1.25f)), 0.8f) * (0.62f + 0.38f * MathF.Cos(MathF.Tau * (a * 4.2f - 0.55f))) + 0.035f,
            Blade.Toothed when a < 0.1f => 0.05f, // the stalk
            Blade.Toothed => MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * MathF.Pow((a - 0.1f) / 0.9f, 0.72f)), 0), 0.85f) * (0.95f + 0.05f * (a * 17 % 1)),
            _ => MathF.Sin(MathF.PI * MathF.Pow(a, 0.6f)),
        };
        edge = MathF.Abs(side) / MathF.Max(outline, 1e-3f);
        return edge <= 1;
    }

    private static readonly (float Angle, float Length)[] Lobes = [(-1.75f, 0.42f), (-0.85f, 0.68f), (0.85f, 0.68f), (1.75f, 0.42f), (0, 1)];

    /// <summary>Five toothed lobes that meet a quarter of the way up.</summary>
    private static bool HitPalmate(Vector2 d, Leaf leaf, ref float along, ref float side, ref float edge)
    {
        if (along is >= 0 and < 0.27f && MathF.Abs(side) < 0.03f) { edge = 0.2f; return true; }
        var q = d - leaf.Dir * (leaf.Length * 0.27f);
        bool hit = false;
        edge = 2;
        foreach (var (angle, length) in Lobes)
        {
            var dir = Turn(leaf.Dir, angle);
            float l = length * leaf.Length * 0.73f, a = Vector2.Dot(q, dir) / l, s = (q.X * dir.Y - q.Y * dir.X) / l;
            if (a is < 0 or > 1) continue;
            float outline = (a < 0.45f ? 0.16f + 0.42f * a : 0.35f * MathF.Pow((1 - a) / 0.55f, 0.8f)) * (0.88f + 0.12f * (a * 6 % 1));
            float e = MathF.Abs(s) / outline;
            if (e > 1 || e >= edge) continue;
            (along, side, edge, hit) = (a, s / outline, e, true);
        }
        return hit;
    }

    // ---------------------------------------------------------------- bark

    private static void DrawBark(BarkKind kind, byte[] albedo, byte[] normal)
    {
        int width = (int)(Size * 2 * BarkWidth);
        var height = new float[width * Size];
        var shade = new Vector3[width * Size];
        Parallel.For(0, Size, y =>
        {
            for (int x = 0; x < width; x++)
                (height[y * width + x], shade[y * width + x]) = Bark(kind, x / (float)width, y / (float)Size);
        });
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int o = (y * Size * 2 + Size + x) * 4;
                if (x >= width) { Put(albedo, o, new Vector3(Plain), 1); PutNormal(normal, o, Vector3.UnitZ); continue; }
                Put(albedo, o, shade[y * width + x], 1);
                float At(int px, int py) => height[(py + Size) % Size * width + (px + width) % width];
                const float strength = 9;
                PutNormal(normal, o, new Vector3((At(x - 1, y) - At(x + 1, y)) * strength, (At(x, y + 1) - At(x, y - 1)) * strength, 1));
            }
    }

    /// <summary>Relief (0 to 1) and colour of bark. u runs around the trunk, v along it; both wrap.</summary>
    private static (float Height, Vector3 Color) Bark(BarkKind kind, float u, float v)
    {
        float grain = Fractal(u, v, 24, 12, 3, 5), patches = Fractal(u, v, 3, 3, 3, 11);
        switch (kind)
        {
            case BarkKind.Plated:
            {
                // Long plates with deep cracks between them.
                var (inner, id) = Cells(u + 0.02f * (Fractal(u, v, 8, 8, 2, 3) - 0.5f), v, 11, 6);
                float plate = MathF.Min(inner * 3.2f, 1), h = plate * (0.75f + 0.25f * id) + 0.18f * grain;
                return (h * 0.8f, Vector3.Lerp(new Vector3(0.4f, 0.35f, 0.33f), new Vector3(0.95f, 0.88f, 0.82f) * (0.75f + 0.3f * id), plate) * (0.75f + 0.45f * grain));
            }
            case BarkKind.Smooth:
            {
                float bands = Fractal(u, v, 3, 40, 2, 7);
                return (0.12f * grain + 0.1f * bands, new Vector3(0.88f, 0.88f, 0.86f) * (0.72f + 0.2f * patches + 0.12f * bands + 0.1f * grain));
            }
            case BarkKind.Birch:
            {
                // Short dark dashes around the trunk, and a few black scars.
                float dash = Fractal(u, v, 7, 56, 1, 13), scar = Fractal(u, v, 5, 7, 3, 17);
                float dark = MathF.Max(Step(0.7f, 0.78f, dash), Step(0.66f, 0.74f, scar));
                return (0.2f - 0.12f * dark + 0.06f * grain, Vector3.Lerp(new Vector3(0.97f, 0.95f, 0.92f) * (0.84f + 0.1f * patches + 0.08f * grain), new Vector3(0.2f, 0.18f, 0.17f), dark));
            }
            case BarkKind.Polyps:
            {
                // A little cup for every animal.
                var (inner, id) = Cells(u, v, 22, 25);
                float cup = Step(0.05f, 0.5f, inner), mouth = Step(0.75f, 0.95f, inner);
                return (0.35f * cup - 0.2f * mouth + 0.05f * grain, new Vector3(0.96f, 0.94f, 0.92f) * (0.62f + 0.32f * cup - 0.18f * mouth + 0.08f * id));
            }
            case BarkKind.Maze:
            {
                // Where smooth noise crosses its middle: lines that wind about and never end.
                float bend = Fractal(u, v, 5, 5, 2, 71) - 0.5f, line = MathF.Abs(Noise(u + bend * 0.05f, v + bend * 0.05f, 13, 15, 73) * 2 - 1);
                float ridge = Step(0.05f, 0.4f, line);
                return (0.6f * ridge + 0.06f * grain, Vector3.Lerp(new Vector3(0.45f, 0.5f, 0.42f), new Vector3(0.98f, 0.95f, 0.9f), ridge) * (0.82f + 0.2f * grain));
            }
            case BarkKind.Veined:
            {
                // Taut skin with pores, raised where something runs beneath it.
                float vein = Vein(u, v), blotch = Fractal(u, v, 5, 6, 3, 97);
                var (pore, id) = Cells(u, v, 34, 30);
                float dimple = Step(0.1f, 0.6f, pore);
                return (0.3f * vein + 0.13f * dimple + 0.05f * grain, Vector3.Lerp(new Vector3(0.82f, 0.8f, 0.84f) * (0.72f + 0.3f * blotch + 0.1f * dimple * id), new Vector3(1, 0.97f, 0.95f), vein * 0.7f));
            }
            case BarkKind.Ringed:
            {
                // Scars of old leaves.
                float ring = (v * 14 + 0.25f * (Fractal(u, v, 4, 4, 2, 19) - 0.5f) + 1) % 1, lip = Step(0, 0.12f, ring) * (1 - 0.6f * ring);
                return (0.55f * lip + 0.12f * grain, new Vector3(0.92f, 0.88f, 0.82f) * (0.5f + 0.38f * lip + 0.25f * grain));
            }
            default:
            {
                // Ridges that split and join on their way up.
                float bend = Fractal(u, v, 4, 5, 3, 23) - 0.5f;
                float ridge = 1 - MathF.Abs(Noise(u + bend * 0.1f, v, 30, 4, 29) * 2 - 1), fine = Noise(u + bend * 0.1f, v, 64, 9, 31);
                float h = Math.Clamp(1.1f - MathF.Pow(ridge, 2) * 0.8f - 0.35f * fine, 0, 1);
                return (h * 0.85f + 0.12f * grain, Vector3.Lerp(new Vector3(0.42f, 0.39f, 0.37f), new Vector3(0.96f, 0.93f, 0.9f), h) * (0.7f + 0.2f * patches + 0.25f * grain));
            }
        }
    }

    private static float Step(float from, float to, float x) { x = Math.Clamp((x - from) / (to - from), 0, 1); return x * x * (3 - 2 * x); }

    /// <summary>Smooth noise from 0 to 1 that repeats after 1 in both directions.</summary>
    private static float Noise(float u, float v, int across, int along, ulong seed)
    {
        float x = (u - MathF.Floor(u)) * across, y = (v - MathF.Floor(v)) * along;
        int x0 = (int)x, y0 = (int)y;
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return float.Lerp(float.Lerp(At(x0, y0), At(x0 + 1, y0), fx), float.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
        float At(int i, int j) => Hash(i % across, j % along, seed);
    }

    private static float Fractal(float u, float v, int across, int along, int octaves, ulong seed)
    {
        float sum = 0, weight = 0, share = 1;
        for (int o = 0; o < octaves; o++, share *= 0.5f) { sum += share * Noise(u, v, across << o, along << o, seed + (ulong)o); weight += share; }
        return sum / weight;
    }

    /// <summary>Distance to the nearest border between random cells, and a number for the cell.</summary>
    private static (float Border, float Id) Cells(float u, float v, int across, int along)
    {
        float x = (u - MathF.Floor(u)) * across, y = (v - MathF.Floor(v)) * along, first = 9, second = 9, id = 0;
        for (int j = (int)y - 1; j <= (int)y + 1; j++)
            for (int i = (int)x - 1; i <= (int)x + 1; i++)
            {
                int wi = (i + across) % across, wj = (j + along) % along;
                float d = Vector2.Distance(new(x, y), new(i + 0.1f + 0.8f * Hash(wi, wj, 41), j + 0.1f + 0.8f * Hash(wi, wj, 43)));
                if (d < first) (second, first, id) = (first, d, Hash(wi, wj, 47)); else if (d < second) second = d;
            }
        return (second - first, id);
    }

    private static float Hash(int i, int j, ulong seed) => new Rng(Rng.Key(seed, i * 4099 + j)).Value();

    private static void Put(byte[] pixels, int o, Vector3 color, float alpha)
    {
        for (int k = 0; k < 3; k++) pixels[o + k] = (byte)(Math.Clamp(color[k], 0, 1) * 255 + 0.5f);
        pixels[o + 3] = (byte)(alpha * 255 + 0.5f);
    }

    private static void PutNormal(byte[] pixels, int o, Vector3 n)
    {
        n = Vector3.Normalize(n);
        for (int k = 0; k < 3; k++) pixels[o + k] = (byte)((n[k] * 0.5f + 0.5f) * 255 + 0.5f);
        pixels[o + 3] = 255;
    }

    internal static Image Halve(Image image)
    {
        int width = image.Width / 2, height = image.Height / 2;
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int k = 0; k < 4; k++)
                {
                    int sum = 0;
                    for (int s = 0; s < 4; s++) sum += image.Pixels[((y * 2 + s / 2) * image.Width + x * 2 + s % 2) * 4 + k];
                    pixels[(y * width + x) * 4 + k] = (byte)((sum + 2) / 4);
                }
        return image with { Width = width, Height = height, Pixels = pixels };
    }
}
