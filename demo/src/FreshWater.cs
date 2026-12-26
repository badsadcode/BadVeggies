using Godot;

namespace BadVeggies.World;

/// <summary>The surfaces of rivers and lakes: squares of water wherever <see cref="Waterways"/> put some, on the same grid as the ground.</summary>
public sealed partial class FreshWater : Node3D
{
    private const int Side = 64, N = Island.Size;
    /// <summary>Beyond this the ground is painted like water instead, see terrain.gdshader.</summary>
    private const float Range = 440;

    public FreshWater(Island island, Material material)
    {
        var ways = island.Waterways;
        float[] level = ways.Level, height = island.Height;
        for (int cz = 0; cz < N / Side; cz++)
            for (int cx = 0; cx < N / Side; cx++)
                foreach (bool lake in new[] { false, true })
                {
                    var points = new List<Vector3>();
                    var up = new List<Vector3>();
                    var flow = new List<Vector2>();
                    var kind = new List<Vector2>();
                    var little = new List<float>();
                    var corners = new List<int>();
                    var known = new Dictionary<int, int>();
                    for (int j = cz * Side; j < Math.Min((cz + 1) * Side, N - 1); j++)
                        for (int i = cx * Side; i < Math.Min((cx + 1) * Side, N - 1); i++)
                        {
                            int p = j * N + i;
                            int[] four = [p, p + 1, p + N + 1, p + N];
                            // Below the sea's own level the sea takes over.
                            if (!four.Any(q => level[q] > height[q] && level[q] > 0.04f) || four.Any(q => level[q] <= Waterways.None)) continue;
                            if (four.Any(q => ways.IsLake(q)) != lake) continue;
                            int a = Corner(four[0]), b = Corner(four[1]), c = Corner(four[2]), d = Corner(four[3]);
                            corners.AddRange([a, b, c, a, c, d]);
                        }
                    if (corners.Count == 0) continue;
                    var arrays = new Godot.Collections.Array();
                    arrays.Resize((int)Mesh.ArrayType.Max);
                    arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
                    arrays[(int)Mesh.ArrayType.Normal] = up.ToArray();
                    arrays[(int)Mesh.ArrayType.TexUV] = flow.ToArray();
                    arrays[(int)Mesh.ArrayType.TexUV2] = kind.ToArray();
                    arrays[(int)Mesh.ArrayType.Custom0] = little.ToArray();
                    arrays[(int)Mesh.ArrayType.Index] = corners.ToArray();
                    var mesh = new ArrayMesh();
                    mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
                    AddChild(new MeshInstance3D
                    {
                        Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        VisibilityRangeEnd = lake ? 0 : Range + mesh.GetAabb().Size.Length() / 2,
                    });
                    Triangles += corners.Count / 3;

                    // How the surface climbs from one side of a sample to the other, as far as it is known.
                    float Rise(int q, int next)
                    {
                        float before = level[q - next], after = level[q + next];
                        if (before <= Waterways.None) before = level[q];
                        else if (after > Waterways.None) return (after - before) / (2 * Island.Spacing);
                        return after <= Waterways.None ? (level[q] - before) / Island.Spacing : (after - before) / Island.Spacing;
                    }

                    int Corner(int q)
                    {
                        if (known.TryGetValue(q, out int at)) return at;
                        points.Add(new Vector3(q % N * Island.Spacing - Island.Width / 2, level[q], q / N * Island.Spacing - Island.Width / 2));
                        up.Add(new Vector3(-Rise(q, 1), 1, -Rise(q, N)).Normalized());
                        flow.Add(new Vector2(ways.FlowX[q], ways.FlowZ[q]));
                        kind.Add(new Vector2(lake ? 1 : 0, 0));
                        var (across, along, shown) = ways.Narrow.GetValueOrDefault(q, (0, 99, 40));
                        little.AddRange([across, along, shown]);
                        return known[q] = points.Count - 1;
                    }
                }
    }

    public int Triangles { get; }
}
