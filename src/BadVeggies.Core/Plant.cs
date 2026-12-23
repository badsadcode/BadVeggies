using System.Numerics;

namespace BadVeggies.Core;

/// <param name="MaxDistance">Suggested switch distance in metres; infinity for the last level.</param>
public sealed record PlantLod(string Label, PlantMesh Mesh, float MaxDistance, bool Billboard);

/// <summary>Entry point: recipe in, game-ready levels of detail out.</summary>
public sealed record Plant(PlantRecipe Recipe, IReadOnlyList<PlantLod> Lods)
{
    /// <summary>Where LOD0, LOD1 and LOD2 end, in multiples of the plant's size.</summary>
    public static IReadOnlyList<float> LodDistances { get; } = [2.5f, 6, 14];

    public static Plant Generate(PlantRecipe recipe)
    {
        recipe = recipe.Clone();
        var skeleton = Skeleton.Grow(recipe);
        var full = Mesher.Build(recipe, skeleton, recipe.TriangleBudget);
        float size = Extent(full);
        var lods = new List<PlantLod> { new("LOD0", full, size * LodDistances[0], false) };
        // Shares of what LOD0 really used, not of the budget, so every step is a real saving.
        foreach (var (share, distance) in new[] { (0.4f, LodDistances[1]), (0.2f, LodDistances[2]) })
        {
            int budget = Math.Max((int)(full.TriangleCount * share), Mesher.MinimumBudget);
            var mesh = Mesher.Build(recipe, skeleton, budget);
            // A level that visibly changes size would pop. Going straight to the billboard looks better.
            if (mesh.TriangleCount < lods[^1].Mesh.TriangleCount && Extent(mesh) / size is > 0.75f and < 1.25f) lods.Add(new($"LOD{lods.Count}", mesh, size * distance, false));
        }
        var billboard = Billboard.Bake(full, lods[^1].Mesh);
        if (billboard.TriangleCount < lods[^1].Mesh.TriangleCount) lods.Add(new("Billboard", billboard, 0, true));
        lods[^1] = lods[^1] with { MaxDistance = float.PositiveInfinity };
        return new Plant(recipe, lods);
    }

    /// <summary>Length of the bounding box's diagonal.</summary>
    public static float Extent(PlantMesh mesh)
    {
        var (min, max) = mesh.Bounds();
        return Vector3.Distance(min, max);
    }
}

/// <summary>The far level: two crossed pictures of the plant.</summary>
internal static class Billboard
{
    /// <param name="replaces">The level it takes over from; its brightness is matched.</param>
    public static PlantMesh Bake(PlantMesh source, PlantMesh replaces, int size = 128, bool pixelated = false)
    {
        var (min, max) = source.Bounds();
        var pixels = new byte[size * 2 * size * 4];
        var vertices = new List<Vertex>();
        var indices = new List<int>();
        for (int view = 0; view < 2; view++)
        {
            float yaw = view * MathF.PI / 2;
            var (right, _, back) = Rasterizer.Camera(yaw, 0);
            // View 0 looks along Z (right = +X), view 1 along X (right = -Z).
            float left = view == 0 ? min.X : -max.Z, far = view == 0 ? max.X : -min.Z;
            var image = Rasterizer.Albedo(source, size, size, yaw, new Vector2(left, min.Y), new Vector2(far, max.Y));
            Bleed(image);
            for (int y = 0; y < size; y++)
                Array.Copy(image.Pixels, y * size * 4, pixels, (y * size * 2 + view * size) * 4, size * 4);

            var center = (min + max) / 2;
            var depth = back * Vector3.Dot(center, back);
            // Separate front and back faces: engines flip normals on double-sided backs, which would point them at the ground.
            foreach (float side in new[] { 1f, -1f })
            {
                int start = vertices.Count;
                foreach (var (u, v) in new[] { (0f, 0f), (1f, 0f), (1f, 1f), (0f, 1f) })
                    vertices.Add(new Vertex(
                        right * float.Lerp(left, far, u) + Vector3.UnitY * float.Lerp(min.Y, max.Y, v) + depth,
                        Vector3.Normalize(back * side * 0.5f + Vector3.UnitY), new Vector3(StartTint),
                        new Vector2(view * 0.5f + 0.004f + 0.492f * u, 1 - v), new Vector2(v, 0)));
                int[] quad = side > 0 ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
                indices.AddRange(quad.Select(q => start + q));
            }
        }
        var mesh = new PlantMesh(vertices.ToArray(), indices.ToArray(), new Image(size * 2, size, pixels, pixelated), false);
        // Two flat pictures catch light differently from a real crown, by an amount that depends on the plant.
        // The correction goes into the texture: exported vertex colours can't be brighter than 1.
        // One factor for all channels, so white petals and bark stay white.
        float tint = Rasterizer.Brightness(replaces) / MathF.Max(Rasterizer.Brightness(mesh), 1e-4f) * StartTint;
        var tinted = new byte[256];
        for (int i = 0; i < 256; i++) tinted[i] = (byte)(Geo.LinearToSrgb(Geo.SrgbToLinear(i / 255f) * tint) * 255 + 0.5f);
        for (int i = 0; i < pixels.Length; i++) if (i % 4 != 3) pixels[i] = tinted[pixels[i]];
        for (int i = 0; i < mesh.Vertices.Length; i++) mesh.Vertices[i] = mesh.Vertices[i] with { Color = Vector3.One };
        return mesh;
    }

    private const float StartTint = 0.5f; // low enough that nothing clips while measuring

    /// <summary>Gives empty pixels the average plant colour, so mipmaps don't draw a dark outline.</summary>
    private static void Bleed(Image image)
    {
        long r = 0, g = 0, b = 0, n = 0;
        var p = image.Pixels;
        for (int i = 0; i < p.Length; i += 4) if (p[i + 3] > 0) { r += p[i]; g += p[i + 1]; b += p[i + 2]; n++; }
        if (n == 0) return;
        for (int i = 0; i < p.Length; i += 4) if (p[i + 3] == 0) { p[i] = (byte)(r / n); p[i + 1] = (byte)(g / n); p[i + 2] = (byte)(b / n); }
    }
}
