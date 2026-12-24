using Godot;

namespace BadVeggies.World;

/// <summary>Boulders: spheres cut by random planes and roughened.</summary>
public static class Rocks
{
    public static IReadOnlyList<Species> Create(int count, Texture2DArray albedo, Texture2DArray normal, float range)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rock.gdshader") };
        material.SetShaderParameter("layer_albedo", albedo);
        material.SetShaderParameter("layer_normal", normal);
        material.SetShaderParameter("vanish", range);
        return [.. Enumerable.Range(0, count).Select(i => new Species($"rock {i}", [new Level(Boulder((uint)i + 1), material, 0, float.PositiveInfinity, RenderingServer.ShadowCastingSetting.On)], range, 1, 1))];
    }

    private static ArrayMesh Boulder(uint seed)
    {
        const int rings = 13, sides = 20;
        var cuts = Enumerable.Range(0, 11).Select(i =>
        {
            float y = Noise.Random(i, 0, seed) * 2 - 1, a = Noise.Random(i, 1, seed) * MathF.Tau, r = MathF.Sqrt(1 - y * y);
            return (Normal: new Vector3(r * MathF.Cos(a), y, r * MathF.Sin(a)), Offset: 0.55f + 0.35f * Noise.Random(i, 2, seed));
        }).ToArray();
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= sides; s++)
            {
                float pitch = MathF.PI * r / rings, yaw = MathF.Tau * (s % sides) / sides;
                var d = new Vector3(MathF.Sin(pitch) * MathF.Cos(yaw), MathF.Cos(pitch), MathF.Sin(pitch) * MathF.Sin(yaw));
                float reach = 1;
                foreach (var (n, offset) in cuts) if (d.Dot(n) is var facing && facing > 0.01f) reach = Math.Min(reach, offset / facing);
                reach *= 1 + Noise.Fbm(d.X * 3 + d.Y * 2 + 9, d.Z * 3 - d.Y * 2 + 9, seed, 3) * 0.12f;
                tool.SetSmoothGroup(0);
                tool.AddVertex(d * reach * new Vector3(1.15f, 0.8f, 1));
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                foreach (int i in new[] { a, d, b, a, c, d }) tool.AddIndex(i); // clockwise from outside: that is the front in Godot
            }
        tool.GenerateNormals();
        return tool.Commit();
    }
}
