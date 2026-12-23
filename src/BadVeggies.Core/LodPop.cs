using System.Numerics;

namespace BadVeggies.Core;

/// <summary>How visible the switch between two levels is, at the size they have on screen when it happens.</summary>
/// <param name="Outline">Share of the plant's pixels that appear or vanish.</param>
/// <param name="Tone">Average colour shift, 0..1, ignoring detail finer than 1/16 of the plant.</param>
/// <param name="Detail">Fine contrast of the farther level relative to the nearer one: 1 is equal, 0 means it turned smooth.</param>
public readonly record struct LodPop(float Outline, float Tone, float Detail)
{
    /// <param name="distance">Where the switch happens, in multiples of the plant's size.</param>
    public static LodPop Measure(PlantMesh near, PlantMesh far, float distance)
    {
        // Pixels a plant's size covers on a 1080p screen with a 40 degree view.
        int size = Math.Clamp((int)(1080 / (2 * MathF.Tan(0.35f) * distance)), 32, 1024);
        const int views = 3;
        float outline = 0, tone = 0, nearDetail = 0, farDetail = 0;
        for (int view = 0; view < views; view++)
        {
            var (a, b) = Rasterizer.Pair(near, far, size, 0.4f + view * MathF.Tau / views, 0.15f);
            int block = Math.Max(size / 16, 2), union = 0, changed = 0, blocks = 0;
            float shift = 0, da = 0, db = 0;
            for (int by = 0; by + block <= size; by += block)
                for (int bx = 0; bx + block <= size; bx += block)
                {
                    int covered = 0;
                    for (int y = by; y < by + block; y++)
                        for (int x = bx; x < bx + block; x++)
                        {
                            int o = (y * size + x) * 4 + 3;
                            bool inA = a.Pixels[o] > 127, inB = b.Pixels[o] > 127;
                            if (inA || inB) covered++;
                            if (inA != inB) changed++;
                        }
                    if (covered == 0) continue;
                    union += covered;
                    blocks++;
                    var (meanA, deviationA) = Block(a, bx, by, block);
                    var (meanB, deviationB) = Block(b, bx, by, block);
                    shift += Vector3.Dot(Vector3.Abs(meanA - meanB), new Vector3(1 / 3f));
                    da += deviationA;
                    db += deviationB;
                }
            outline += changed / (float)Math.Max(union, 1) / views;
            tone += shift / Math.Max(blocks, 1) / views;
            nearDetail += da;
            farDetail += db;
        }
        return new LodPop(outline, tone, farDetail / MathF.Max(nearDetail, 1e-6f));
    }

    /// <summary>Mean colour over a grey background, and how much neighbouring pixels differ inside the plant.</summary>
    private static (Vector3 Mean, float Detail) Block(Image image, int x0, int y0, int block)
    {
        var sum = Vector3.Zero;
        float detail = 0;
        for (int y = y0; y < y0 + block; y++)
            for (int x = x0; x < x0 + block; x++)
            {
                int o = (y * image.Width + x) * 4;
                float alpha = image.Pixels[o + 3] / 255f;
                sum += Vector3.Lerp(new Vector3(0.35f), Rgb(o), alpha);
                if (x + 1 < image.Width && alpha == 1 && image.Pixels[o + 7] == 255) detail += (Rgb(o) - Rgb(o + 4)).Length();
            }
        return (sum / (block * block), detail);

        Vector3 Rgb(int o) => new Vector3(image.Pixels[o], image.Pixels[o + 1], image.Pixels[o + 2]) / 255;
    }
}
