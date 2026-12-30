using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// The light a plant gives off, as a texture on the same coordinates as its colour, so it still needs only one material.
/// A strip at the right edge is a ramp from dark (halfway down) to full light: what glows without a pattern picks its
/// strength there, vertex by vertex. In the realistic style the bark's veins and the gills under caps glow by themselves.
/// </summary>
internal static class GlowTexture
{
    private const float Strip = 0.97f, Dark = 0.5f, Ramp = 0.4f;

    /// <param name="amount">0 dark, 1 full light.</param>
    public static Vector2 Uv(float amount) => new(Strip, Dark + Ramp * Math.Clamp(amount, 0, 1));

    /// <summary>The same place on the strip, but dark.</summary>
    public static Vector2 Unlit(Vector2 uv) => uv.X == Strip ? Uv(0) : uv;

    /// <summary>Null for plants that don't glow.</summary>
    public static Image? Draw(PlantRecipe r)
    {
        if (!PlantParameters.Glows(r)) return null;
        bool patterns = r.Style == PlantStyle.Realistic && (PlantParameters.HasCups(r) || PlantParameters.HasPads(r) && r.GlowTips > 0) || r.Style == PlantStyle.Realistic && r.Bark == BarkKind.Veined;
        // Without a texture to share the layout with, all of it is ramp: nothing dark to blend in from afar.
        bool blades = r.Style == PlantStyle.Retro && r.StemForm == StemForm.Ribbon && r.Foliage is FoliageKind.None or FoliageKind.Leaves;
        bool ramp = StyleTraits.Of(r.Style).Solid;
        int width = patterns ? 512 : blades ? 64 : 32, height = patterns ? 256 : blades ? 32 : 64;
        var color = Geo.Color(r.GlowColor);
        var pixels = new byte[width * height * 4];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width, v = (y + 0.5f) / height, light = 0;
                // The last rows are dark again: the picture repeats, and most of the plant is at its top edge.
                if (u > 0.94f || ramp) light = v < 0.95f ? MathF.Pow(Math.Clamp((v - Dark) / Ramp, 0, 1), 1.4f) : 0;
                else if (blades && u < 0.5f) light = r.GlowTips * (1 - v) * (1 - v); // whole tufts or fronds on one card, tips up
                else if (patterns && u >= RealisticTexture.BarkLeft)
                    light = r.Bark == BarkKind.Veined ? r.GlowVeins * RealisticTexture.Vein((u - RealisticTexture.BarkLeft) / RealisticTexture.BarkWidth, v) : 0;
                else if (patterns && r.Foliage == FoliageKind.Caps)
                    light = r.GlowInside * RealisticTexture.Gill(new Vector2(u * 4 - 1, v * 2 - 1), out _);
                else if (patterns && PlantParameters.HasPads(r)) light = r.GlowTips * Pad(new Vector2((u - 0.25f) / 0.24f, (v - 0.5f) / 0.48f));
                // Strong light looks paler than its colour.
                var c = Vector3.Lerp(color, Vector3.One, 0.22f * light * light) * light;
                int o = (y * width + x) * 4;
                for (int k = 0; k < 3; k++) pixels[o + k] = (byte)(Geo.LinearToSrgb(c[k]) * 255 + 0.5f);
                pixels[o + 3] = 255;
            }
        });
        return new Image(width, height, pixels, r.Style == PlantStyle.Retro);
    }

    /// <summary>A floating leaf: veins that run outwards and get brighter, up to a lit rim.</summary>
    private static float Pad(Vector2 p)
    {
        float away = p.Length(), turn = MathF.Atan2(p.Y, p.X) / MathF.Tau * 15, off = MathF.Abs(turn - MathF.Round(turn)) * away;
        float vein = MathF.Exp(-off * off * 900) * away * away, rim = Math.Clamp((away - 0.86f) / 0.12f, 0, 1);
        return MathF.Max(0.7f * vein, rim * rim);
    }
}
