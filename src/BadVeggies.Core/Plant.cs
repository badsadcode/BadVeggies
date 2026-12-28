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
        // Crossed pictures would stick out of a wall or a trunk, or stand up from lily leaves, so these end in a last, very light level.
        var (low, high) = full.Bounds();
        bool flat = recipe.Vine is VineForm.Wall or VineForm.Pole or VineForm.Ground
            || recipe.Foliage == FoliageKind.Pads && high.Y - low.Y < 0.4f * MathF.Max(high.X - low.X, high.Z - low.Z);
        // Shares of what LOD0 really used, not of the budget, so every step is a real saving.
        foreach (var (share, distance) in new[] { (0.4f, LodDistances[1]), (0.2f, LodDistances[2]) }.Concat(flat ? [(0.08f, LodDistances[2] * 2)] : []))
        {
            int budget = Math.Max((int)(full.TriangleCount * share), Mesher.MinimumBudget);
            var mesh = Mesher.Build(recipe, skeleton, budget);
            // A level that visibly changes size would pop. Going straight to the billboard looks better.
            if (mesh.TriangleCount < lods[^1].Mesh.TriangleCount && Extent(mesh) / size is > 0.75f and < 1.25f) lods.Add(new($"LOD{lods.Count}", mesh, size * distance, false));
        }
        var billboard = flat ? null : Billboard.Bake(full, lods[^1].Mesh);
        // Another texture has to buy more than a triangle or two.
        if (billboard?.TriangleCount * 1.5f < lods[^1].Mesh.TriangleCount) lods.Add(new("Billboard", billboard!, 0, true));
        lods[^1] = lods[^1] with { MaxDistance = float.PositiveInfinity };
        // Logs, stumps and corals don't sway.
        if (recipe.Stiff > 0 || PlantParameters.IsBare(recipe) && (recipe.Fallen > 0 || recipe.Snap > 0.8f)) lods = lods.Select(l => l with { Mesh = Chopper.Still(l.Mesh) }).ToList();
        return new Plant(recipe, lods);
    }

    /// <summary>Length of the bounding box's diagonal.</summary>
    public static float Extent(PlantMesh mesh)
    {
        return Extent(mesh.Bounds());
    }
    internal static float Extent((Vector3 Min, Vector3 Max) bounds) => Vector3.Distance(bounds.Min, bounds.Max);
}

/// <summary>The far level: two crossed pictures of the plant and, lying flat, one from above.</summary>
internal static class Billboard
{
    private const float StartTint = 0.5f; // low enough that nothing clips while measuring

    /// <param name="replaces">The level it takes over from; its brightness is matched.</param>
    /// <param name="top">Add the picture from above. It is seen edge-on, so not at all, from the side.</param>
    public static PlantMesh Bake(PlantMesh source, PlantMesh replaces, int size = 128, bool pixelated = false, bool top = true)
    {
        var (min, max) = source.Bounds();
        var center = (min + max) / 2;
        int columns = top ? 4 : 2, width = columns * size; // the picture from above is two wide: engines like powers of two
        var pixels = new byte[width * size * 4];
        var glow = source.GlowMap is null ? null : new byte[pixels.Length];
        var vertices = new List<Vertex>();
        var indices = new List<int>();
        Parallel.For(0, top ? 3 : 2, view =>
        {
            var (left, far) = Span(view);
            // Seen from above, right is +X and up is -Z.
            Image Picture(bool light) => view == 2
                ? Rasterizer.Albedo(source, size * 2, size, 0, MathF.PI / 2, new Vector2(min.X, -max.Z), new Vector2(max.X, -min.Z), light)
                : Rasterizer.Albedo(source, size, size, view * MathF.PI / 2, 0, new Vector2(left, min.Y), new Vector2(far, max.Y), light);
            var image = Picture(false);
            Bleed(image);
            Place(image, pixels);
            if (glow != null)
            {
                var light = Picture(true);
                for (int i = 3; i < light.Pixels.Length; i += 4) light.Pixels[i] = 255;
                Place(light, glow);
            }

            void Place(Image from, byte[] onto)
            {
                for (int y = 0; y < size; y++) Array.Copy(from.Pixels, y * from.Width * 4, onto, (y * width + view * size) * 4, from.Width * 4);
            }
        });
        for (int view = 0; view < 2; view++)
        {
            var (right, _, back) = Rasterizer.Camera(view * MathF.PI / 2, 0);
            var (left, far) = Span(view);
            var depth = back * Vector3.Dot(center, back);
            // Separate front and back faces: engines flip normals on double-sided backs, which would point them at the ground.
            foreach (float side in new[] { 1f, -1f })
                Quad(view, 1, side > 0, Vector3.Normalize(back * side * 0.5f + Vector3.UnitY),
                    (u, v) => right * float.Lerp(left, far, u) + Vector3.UnitY * float.Lerp(min.Y, max.Y, v) + depth, v => v);
        }
        int sides = indices.Count, sideVertices = vertices.Count;
        if (top)
        {
            float height = WidestHeight(source, center), share = (height - min.Y) / MathF.Max(max.Y - min.Y, 1e-4f);
            Quad(2, 2, true, Vector3.UnitY, (u, v) => new Vector3(float.Lerp(min.X, max.X, u), height, -float.Lerp(-max.Z, -min.Z, v)), _ => share);
        }
        var mesh = new PlantMesh(vertices.ToArray(), indices.ToArray(), new Image(width, size, pixels, pixelated), false,
            GlowMap: glow is null ? null : new Image(width, size, glow, pixelated), Glow: source.Glow);

        // Flat pictures catch light differently from a real crown, by an amount that depends on the plant.
        // The correction goes into the texture: exported vertex colours can't be brighter than 1.
        // One factor for all channels, so white petals and bark stay white.
        float target = Rasterizer.Brightness(replaces, Rasterizer.EyeLevel);
        Tint(0, 2, target / Rasterizer.Brightness(mesh with { Indices = mesh.Indices[..sides] }, Rasterizer.EyeLevel) * StartTint);
        Colour(0, sideVertices, 1);
        if (top)
        {
            // The upright pictures stay as they are; the flat one makes up what is missing from above.
            Colour(sideVertices, vertices.Count, 0);
            float without = Rasterizer.Brightness(mesh, Rasterizer.FromAbove);
            Colour(sideVertices, vertices.Count, StartTint);
            float adds = (Rasterizer.Brightness(mesh, Rasterizer.FromAbove) - without) / StartTint;
            Tint(2, 4, Math.Clamp((Rasterizer.Brightness(replaces, Rasterizer.FromAbove) - without) / MathF.Max(adds, 1e-4f), 0.4f, 2));
            Colour(sideVertices, vertices.Count, 1);
        }
        return glow is null ? mesh : MatchGlow();

        // The same two steps for the plant's own light. Bright parts clip to white, so there is no formula: search.
        PlantMesh MatchGlow()
        {
            var upright = mesh with { Indices = mesh.Indices[..sides] };
            float strength = source.Glow * Search(3, Rasterizer.EyeLevel, f => upright with { Glow = source.Glow * f });
            if (!top) return mesh with { Glow = strength };
            var untinted = (byte[])glow.Clone();
            float share = Search(2, Rasterizer.FromAbove, f => { Above(f); return mesh with { Glow = strength }; });
            Above(share);
            return mesh with { Glow = strength };

            void Above(float factor)
            {
                untinted.CopyTo(glow, 0);
                Tint(2, 4, factor, glow);
            }

            float Search(float most, (float, float) pitch, Func<float, PlantMesh> attempt)
            {
                float goal = Rasterizer.Brightness(replaces, pitch, true), low = 0, high = most;
                for (int i = 0; i < 7; i++)
                {
                    float middle = (low + high) / 2;
                    if (Rasterizer.Brightness(attempt(middle), pitch, true) < goal) low = middle; else high = middle;
                }
                return (low + high) / 2;
            }
        }

        // View 0 looks along Z (right = +X), view 1 along X (right = -Z).
        (float Left, float Far) Span(int view) => view == 1 ? (-max.Z, -min.Z) : (min.X, max.X);

        void Quad(int column, int wide, bool front, Vector3 normal, Func<float, float, Vector3> at, Func<float, float> bend)
        {
            int start = vertices.Count;
            foreach (var (u, v) in new[] { (0f, 0f), (1f, 0f), (1f, 1f), (0f, 1f) })
                vertices.Add(new Vertex(at(u, v), normal, new Vector3(StartTint), new Vector2((column + wide * (0.008f + 0.984f * u)) / columns, 1 - v), new Vector2(bend(v), 0)));
            int[] quad = front ? [0, 1, 2, 0, 2, 3] : [0, 2, 1, 0, 3, 2];
            indices.AddRange(quad.Select(q => start + q));
        }

        void Colour(int from, int to, float grey)
        {
            for (int i = from; i < to; i++) mesh.Vertices[i] = mesh.Vertices[i] with { Color = new Vector3(grey) };
        }

        void Tint(int from, int to, float factor, byte[]? onto = null)
        {
            onto ??= pixels;
            var tinted = new byte[256];
            for (int i = 0; i < 256; i++) tinted[i] = (byte)(Geo.LinearToSrgb(Geo.SrgbToLinear(i / 255f) * factor) * 255 + 0.5f);
            for (int y = 0; y < size; y++)
                for (int i = (y * width + from * size) * 4; i < (y * width + to * size) * 4; i++)
                    if (i % 4 != 3) onto[i] = tinted[onto[i]];
        }
    }

    /// <summary>Where the rim of the plant is: a card any higher would look like a hat on a conifer.</summary>
    private static float WidestHeight(PlantMesh mesh, Vector3 center)
    {
        float sum = 0, weight = 1e-9f;
        foreach (var v in mesh.Vertices)
        {
            float reach = new Vector2(v.Position.X - center.X, v.Position.Z - center.Z).LengthSquared();
            sum += v.Position.Y * reach * reach;
            weight += reach * reach;
        }
        return sum / weight;
    }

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
