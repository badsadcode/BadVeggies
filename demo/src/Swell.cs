using Godot;

namespace BadVeggies.World;

/// <summary>The waves of swell.gdshaderinc and surf.gdshaderinc once more, for whatever floats.</summary>
public static class Swell
{
    private static readonly (float X, float Z, float Length, float Height)[] Waves = [(0.864f, 0.503f, 38, 0.26f), (0.419f, 0.908f, 23, 0.13f), (0.941f, -0.339f, 13, 0.065f), (0.704f, 0.710f, 7.5f, 0.03f)];

    /// <summary>Height of the water in metres, in a river or lake as in the sea.</summary>
    public static float At(Island island, float x, float z) => island.WaterAt(x, z) is > 0 and var fresh && fresh > island.HeightAt(x, z) ? fresh : Sea(island, x, z);

    public static float Sea(Island island, float x, float z)
    {
        float bed = island.HeightAt(x, z);
        return Open(bed, x, z) + Surf(island.Shore.At(x, z), bed, x, z);
    }

    private static float Open(float bed, float x, float z)
    {
        float share = Mathf.SmoothStep(1.5f, 11, -bed) * Mathf.Lerp(0.2f, 1, Mathf.SmoothStep(2000, 3000, MathF.Sqrt(x * x + z * z)));
        if (share == 0) return 0;
        float sum = 0;
        foreach (var w in Waves)
        {
            float k = MathF.Tau / w.Length;
            sum += w.Height * MathF.Sin(k * (w.X * x + w.Z * z) - MathF.Sqrt(9.81f * k) * Wind.Time);
        }
        return sum * share;
    }

    private static float Surf(Vector4 shore, float bed, float x, float z)
    {
        float off = shore.X, open = shore.W;
        if (open < 0.02f || off > 130 || off < -45) return 0;
        float phase = Phase(off), n = MathF.Floor(phase), since = phase - n;
        float limit = 0.6f * Math.Max(-bed, 0), far = 1 - Mathf.SmoothStep(70, 130, off), steep = 1 - Mathf.SmoothStep(12, 60, off);
        float tall = Math.Min(Tall(n) * far, limit), coming = Math.Min(Tall(n + 1) * far, limit);
        float y = tall * MathF.Pow(Math.Max(1 - since / 0.85f, 0), Mathf.Lerp(1.3f, 2, steep)) + coming * Mathf.SmoothStep(Mathf.Lerp(0.45f, 0.84f, steep), 1, since)
            - 0.22f * Mathf.Lerp(tall, coming, since);
        float last = Phase(0), m = MathF.Floor(last), q = last - m;
        float run = q < 0.3f ? MathF.Sin(q / 0.3f * MathF.PI / 2) : 0.5f + 0.5f * MathF.Cos((q - 0.3f) / 0.7f * MathF.PI);
        float ragged = 0.018f * open * (MathF.Sin(x * 0.9f + m * 1.7f) + MathF.Sin(z * 1.1f - m * 2.3f) + 0.5f * MathF.Sin((x + z) * 2.3f + m));
        return y + (0.3f * Tall(m) + ragged) * run * MathF.Exp(-Math.Max(off, 0) / 9) * (1 - Mathf.SmoothStep(25, 45, -off));

        float Phase(float o) => (Wind.Time + 3.89f * MathF.Sqrt(Math.Max(o, 0) + 8)) / 7
            + 0.28f * MathF.Sin(x / 41 + 1.3f * MathF.Sin(z / 67)) + 0.22f * MathF.Sin(z / 37 + 1.7f * MathF.Sin(x / 53));
        float Tall(float wave) => 0.65f * open * (0.45f + 0.55f * (wave * 0.618034f % 1)) * (0.75f + 0.25f * MathF.Sin(x / 29 + z / 23 + wave * 2.4f));
    }

    /// <summary>A round sheet of water, fine in the middle and coarse at the horizon. It moves with the viewer.</summary>
    public static ArrayMesh Sheet(float radius)
    {
        const int around = 224;
        var points = new List<Vector3> { Vector3.Zero };
        for (float r = 0.5f; ; r += Math.Max(r * 0.035f, 0.5f))
        {
            r = Math.Min(r, radius);
            for (int i = 0; i < around; i++) points.Add(new Vector3(MathF.Cos(i * MathF.Tau / around), 0, MathF.Sin(i * MathF.Tau / around)) * r);
            if (r >= radius) break;
        }
        var corners = new List<int>();
        for (int i = 0; i < around; i++) corners.AddRange([0, 1 + i, 1 + (i + 1) % around]);
        for (int ring = 0; ring < (points.Count - 1) / around - 1; ring++)
            for (int i = 0; i < around; i++)
            {
                int a = 1 + ring * around + i, b = 1 + ring * around + (i + 1) % around;
                corners.AddRange([a, a + around, b, b, a + around, b + around]);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(Vector3.Up, points.Count).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = corners.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.CustomAabb = new Aabb(new Vector3(-radius, -2, -radius), new Vector3(radius * 2, 4, radius * 2));
        return mesh;
    }
}
