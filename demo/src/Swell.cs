using Godot;

namespace BadVeggies.World;

/// <summary>The waves of swell.gdshaderinc once more, for whatever floats.</summary>
public static class Swell
{
    private static readonly (float X, float Z, float Length, float Height)[] Waves = [(0.864f, 0.503f, 38, 0.26f), (0.419f, 0.908f, 23, 0.13f), (0.941f, -0.339f, 13, 0.065f), (0.704f, 0.710f, 7.5f, 0.03f)];

    /// <summary>Height of the water in metres.</summary>
    public static float At(Island island, float x, float z)
    {
        float share = Mathf.SmoothStep(1.5f, 11, -island.HeightAt(x, z)) * Mathf.Lerp(0.2f, 1, Mathf.SmoothStep(2000, 3000, MathF.Sqrt(x * x + z * z)));
        if (share == 0) return 0;
        float sum = 0;
        foreach (var w in Waves)
        {
            float k = MathF.Tau / w.Length;
            sum += w.Height * MathF.Sin(k * (w.X * x + w.Z * z) - MathF.Sqrt(9.81f * k) * Wind.Time);
        }
        return sum * share;
    }

    /// <summary>A round sheet of water, fine in the middle and coarse at the horizon. It moves with the viewer.</summary>
    public static ArrayMesh Sheet(float radius)
    {
        const int around = 160;
        var points = new List<Vector3> { Vector3.Zero };
        for (float r = 0.7f; ; r += Math.Max(r * 0.05f, 0.7f))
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
        mesh.CustomAabb = new Aabb(new Vector3(-radius, -1, -radius), new Vector3(radius * 2, 2, radius * 2));
        return mesh;
    }
}
