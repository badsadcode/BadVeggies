using System.Runtime.InteropServices;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// For every place near the coast: how far it is to the waterline, which way the sea lies, and how open the coast is.
/// Surf needs it to run up beaches and to stay out of the inlet and the swamp's ponds.
/// </summary>
public sealed class Shore
{
    private const int Size = Island.Size / 2;
    private const float Spacing = Island.Spacing * 2, Reach = 200;
    private readonly Vector4[] _map = new Vector4[Size * Size]; // metres out to sea (negative on land), the way out along x and z, openness

    public Shore(Island island)
    {
        float Place(int i) => i * Spacing - Island.Width / 2;
        var height = new float[Size * Size];
        for (int p = 0; p < height.Length; p++) height[p] = island.HeightAt(Place(p % Size), Place(p / Size));

        // Every point learns of the nearest place where the ground crosses the waterline, in two sweeps.
        var nearest = new Vector2[Size * Size];
        Array.Fill(nearest, new Vector2(1e6f, 1e6f));
        void Offer(int p, Vector2 line)
        {
            var here = new Vector2(p % Size, p / Size);
            if (here.DistanceSquaredTo(line) < here.DistanceSquaredTo(nearest[p])) nearest[p] = line;
        }
        for (int j = 1; j < Size - 1; j++)
            for (int i = 1; i < Size - 1; i++)
                foreach (int step in (int[])[1, Size])
                {
                    int p = j * Size + i, q = p + step;
                    if (height[p] < 0 == height[q] < 0) continue;
                    var line = new Vector2(i, j).Lerp(new Vector2(q % Size, q / Size), height[p] / (height[p] - height[q]));
                    Offer(p, line);
                    Offer(q, line);
                }
        int[] before = [-1, -Size, -Size - 1, -Size + 1];
        for (int j = 1; j < Size - 1; j++)
        {
            for (int i = 1; i < Size - 1; i++) foreach (int b in before) Offer(j * Size + i, nearest[j * Size + i + b]);
            for (int i = Size - 2; i > 0; i--) Offer(j * Size + i, nearest[j * Size + i + 1]);
        }
        for (int j = Size - 2; j > 0; j--)
        {
            for (int i = Size - 2; i > 0; i--) foreach (int b in before) Offer(j * Size + i, nearest[j * Size + i - b]);
            for (int i = 1; i < Size - 1; i++) Offer(j * Size + i, nearest[j * Size + i - 1]);
        }
        var off = new float[Size * Size];
        for (int p = 0; p < off.Length; p++)
            off[p] = Math.Min(new Vector2(p % Size, p / Size).DistanceTo(nearest[p]) * Spacing, Reach) * (height[p] < 0 ? 1 : -1);

        // Open is where the sea goes on for a kilometre in many directions; a straight coast has a bit less than half.
        var open = new float[Size * Size];
        Parallel.For(0, Size, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
        {
            for (int i = 0; i < Size; i++)
            {
                if (Math.Abs(off[j * Size + i]) >= Reach) continue;
                int free = 0;
                for (int k = 0; k < 24; k++)
                {
                    float a = k * MathF.Tau / 24, x = MathF.Cos(a), z = MathF.Sin(a), r = 40;
                    while (r < 920 && island.HeightAt(Place(i) + x * r, Place(j) + z * r) < 0) r += 32;
                    if (r >= 920) free++;
                }
                open[j * Size + i] = free / 24f;
            }
        });
        for (int k = 0; k < 3; k++) open = Soften(open);
        off = Soften(off);
        for (int j = 1; j < Size - 1; j++)
            for (int i = 1; i < Size - 1; i++)
            {
                int p = j * Size + i;
                var way = new Vector2(off[p + 1] - off[p - 1], off[p + Size] - off[p - Size]).Normalized();
                _map[p] = new Vector4(off[p], way.X, way.Y, Mathf.SmoothStep(0.2f, 0.4f, open[p]));
            }
    }

    /// <summary>For the shader. Make it on the main thread.</summary>
    public ImageTexture Texture()
    {
        var halves = MemoryMarshal.Cast<Vector4, float>(_map).ToArray().Select(f => (Half)f).ToArray();
        return ImageTexture.CreateFromImage(Image.CreateFromData(Size, Size, false, Image.Format.Rgbah, MemoryMarshal.AsBytes(halves.AsSpan()).ToArray()));
    }

    public Vector4 At(float x, float z)
    {
        float u = Math.Clamp((x + Island.Width / 2) / Spacing, 0, Size - 1.001f), v = Math.Clamp((z + Island.Width / 2) / Spacing, 0, Size - 1.001f);
        int p = (int)v * Size + (int)u;
        return _map[p].Lerp(_map[p + 1], u % 1).Lerp(_map[p + Size].Lerp(_map[p + Size + 1], u % 1), v % 1);
    }

    private static float[] Soften(float[] map)
    {
        var soft = (float[])map.Clone();
        for (int j = 1; j < Size - 1; j++)
            for (int i = 1; i < Size - 1; i++)
            {
                int p = j * Size + i;
                soft[p] = map[p] * 0.25f + (map[p - 1] + map[p + 1] + map[p - Size] + map[p + Size]) * 0.125f
                    + (map[p - Size - 1] + map[p - Size + 1] + map[p + Size - 1] + map[p + Size + 1]) * 0.0625f;
            }
        return soft;
    }
}
