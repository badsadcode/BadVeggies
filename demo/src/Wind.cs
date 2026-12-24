using Godot;

namespace BadVeggies.World;

/// <summary>The wind of plant.gdshaderinc once more, for whatever holds on to a branch.</summary>
public static class Wind
{
    private static byte[] _gusts = [];
    private static int _size;

    /// <summary>The shaders' wind_time.</summary>
    public static float Time { get; set; }

    /// <param name="cloudMap">Its green channel holds the gusts.</param>
    public static void Load(Image cloudMap)
    {
        _size = cloudMap.GetWidth();
        var gusts = new byte[_size * _size];
        Parallel.For(0, _size, y => { for (int x = 0; x < _size; x++) gusts[y * _size + x] = (byte)cloudMap.GetPixel(x, y).G8; });
        _gusts = gusts;
    }

    /// <summary>How far a point of a tree is pushed aside right now.</summary>
    /// <param name="root">Where the tree stands.</param>
    /// <param name="height">Of the tree, in metres.</param>
    /// <param name="bend">The point's share of it, UV2.x in the model.</param>
    public static Vector3 Push(Vector3 root, float height, float bend)
    {
        if (_size == 0) return Vector3.Zero;
        float gust = Mathf.SmoothStep(0.25f, 0.75f, Gust(root.X / 260 - Time * 0.035f, root.Z / 260 - Time * 0.02f));
        float sway = MathF.Sin(Time * 1.6f / MathF.Sqrt(Math.Max(height, 0.5f)) * 2.2f + Hash(root.X * 7.31f, root.Z * 7.31f) * 6.28f) * 0.35f + 0.65f;
        float push = bend * height * (0.012f + 0.055f * gust) * sway;
        return new Vector3(0.86f * push, 0, 0.5f * push);
    }

    private static float Gust(float u, float v)
    {
        float x = (u - MathF.Floor(u)) * _size - 0.5f, y = (v - MathF.Floor(v)) * _size - 0.5f;
        int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
        float At(int a, int b) => _gusts[(b + _size) % _size * _size + (a + _size) % _size] / 255f;
        return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), x - i), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), x - i), y - j);
    }

    // hash12 of common.gdshaderinc
    private static float Hash(float x, float y)
    {
        static float Fract(float f) => f - MathF.Floor(f);
        float a = Fract(x * 0.1031f), b = Fract(y * 0.1031f), c = a;
        float d = a * (b + 33.33f) + b * (c + 33.33f) + c * (a + 33.33f);
        (a, b, c) = (a + d, b + d, c + d);
        return Fract((a + b) * c);
    }
}
