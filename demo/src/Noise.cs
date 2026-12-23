namespace BadVeggies.World;

/// <summary>Small deterministic noise helpers. Everything is a pure function, so it can run on any thread.</summary>
public static class Noise
{
    public static uint Hash(int x, int y, uint seed)
    {
        uint h = seed + (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u;
        h = (h ^ (h >> 15)) * 0x2C1B3C6Du;
        h = (h ^ (h >> 12)) * 0x297A2D39u;
        return h ^ (h >> 15);
    }

    /// <summary>0 to 1.</summary>
    public static float Random(int x, int y, uint seed) => (Hash(x, y, seed) >> 8) * (1f / 16777216f);

    /// <summary>Gradient noise, about -1 to 1. With a period it tiles.</summary>
    public static float Gradient(float x, float y, uint seed, int period = 0)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        float u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        float a = Corner(x0, y0, fx, fy), b = Corner(x0 + 1, y0, fx - 1, fy);
        float c = Corner(x0, y0 + 1, fx, fy - 1), d = Corner(x0 + 1, y0 + 1, fx - 1, fy - 1);
        return Lerp(Lerp(a, b, u), Lerp(c, d, u), v) * 1.5f;

        float Corner(int cx, int cy, float dx, float dy)
        {
            if (period > 0) { cx = Wrap(cx, period); cy = Wrap(cy, period); }
            float angle = Hash(cx, cy, seed) * (MathF.Tau / uint.MaxValue);
            return MathF.Cos(angle) * dx + MathF.Sin(angle) * dy;
        }
    }

    public static float Fbm(float x, float y, uint seed, int octaves, int period = 0, float gain = 0.5f)
    {
        float sum = 0, amplitude = 1, total = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Gradient(x, y, seed + (uint)i * 101, period) * amplitude;
            total += amplitude;
            amplitude *= gain; x *= 2; y *= 2; period *= 2;
        }
        return sum / total;
    }

    /// <summary>Sharp crests, 0 to 1.</summary>
    public static float Ridged(float x, float y, uint seed, int octaves, int period = 0)
    {
        float sum = 0, amplitude = 1, total = 0, weight = 1;
        for (int i = 0; i < octaves; i++)
        {
            float n = 1 - MathF.Abs(Gradient(x, y, seed + (uint)i * 101, period));
            n *= n * weight;
            weight = Math.Clamp(n * 1.6f, 0, 1);
            sum += n * amplitude; total += amplitude;
            amplitude *= 0.5f; x *= 2; y *= 2; period *= 2;
        }
        return sum / total;
    }

    /// <summary>Distances to the nearest and second nearest point, and the nearest cell's hash.</summary>
    public static (float Near, float Second, uint Cell) Cells(float x, float y, uint seed, int period = 0)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float near = 9, second = 9;
        uint cell = 0;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = x0 + i, cy = y0 + j;
                int wx = period > 0 ? Wrap(cx, period) : cx, wy = period > 0 ? Wrap(cy, period) : cy;
                float dx = cx + Random(wx, wy, seed) - x, dy = cy + Random(wx, wy, seed + 7) - y;
                float d = dx * dx + dy * dy;
                if (d < near) { second = near; near = d; cell = Hash(wx, wy, seed + 13); }
                else if (d < second) second = d;
            }
        return (MathF.Sqrt(near), MathF.Sqrt(second), cell);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Smooth(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
    public static int Wrap(int x, int period) => ((x % period) + period) % period;
}
