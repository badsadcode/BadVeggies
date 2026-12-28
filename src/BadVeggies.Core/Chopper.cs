using System.Numerics;

namespace BadVeggies.Core;

/// <summary>One part of a chopped tree. Its mesh has its own origin; <paramref name="Position"/> and
/// <paramref name="Rotation"/> put it where it was in the standing tree.</summary>
/// <param name="Length">Along the mesh's Y axis.</param>
public sealed record PlantPiece(string Name, PlantMesh Mesh, Vector3 Position, Quaternion Rotation, float Length, float Radius);

/// <summary>
/// A tree in pieces: "Stump" and "Top" together look exactly like LOD0, and "Log1" and up are the bare trunk.
/// </summary>
/// <param name="Center">Middle of the cut.</param>
/// <param name="Radius">Reaches from there around every stem that was cut.</param>
public sealed record ChoppedPlant(Vector3 Center, float Radius, IReadOnlyList<PlantPiece> Pieces);

/// <summary>Cuts finished meshes with planes, so the pieces match the tree in every style.</summary>
public static class Chopper
{
    private const float ThinnestLog = 0.4f; // share of the trunk's radius above the root flare; the rest is firewood

    /// <summary>Only upright trunks thick enough for an axe. Not grass, bushes, tentacles, stumps or logs.</summary>
    public static bool CanChop(PlantRecipe r) => r.StemForm == StemForm.Tube && r.Height >= 1.8f && r.StemRadius >= 0.04f
        && !(PlantParameters.IsBare(r) && (r.Fallen > 0 || r.Snap > 0.8f || PlantParameters.HasCurls(r)));

    /// <summary>A comfortable height for an axe, higher on thick trunks.</summary>
    public static float CutHeight(PlantRecipe r) => MathF.Min(0.3f + 0.45f * r.StemRadius, r.Height * 0.15f);

    /// <returns>Null if there is nothing to chop.</returns>
    public static ChoppedPlant? Chop(Plant plant)
    {
        var r = plant.Recipe;
        if (!CanChop(r)) return null;
        var skeleton = Skeleton.Grow(r);
        var full = plant.Lods[0].Mesh;
        float cut = CutHeight(r);

        // The middle of all stems, weighted by thickness.
        var crossings = skeleton.Stems.Where(s => s.Level <= 0).Select(s => (Stem: s, T: Crossing(s, cut))).Where(c => c.T is > 0 and < 1)
            .Select(c => (At: c.Stem.PointAt(c.T), Radius: c.Stem.RadiusAt(c.T))).ToList();
        if (crossings.Count == 0) return null;
        var center = crossings.Aggregate(Vector3.Zero, (sum, c) => sum + c.At * c.Radius) / crossings.Sum(c => c.Radius);
        center.Y = cut;
        float radius = crossings.Max(c => Vector3.Distance(c.At, center) + c.Radius);

        // Leaves that hang below the cut belong to the tree, not to the stump.
        bool blocks = r.Style == PlantStyle.Voxel;
        var (stump, top) = Slice(full, new Vector3(0, cut, 0), Vector3.UnitY, r, (a, b, c) => blocks || IsWood(a) && IsWood(b) && IsWood(c));
        if (stump.TriangleCount == 0 || top.TriangleCount == 0) return null;
        var pieces = new List<PlantPiece>
        {
            new("Stump", Still(stump), Vector3.Zero, Quaternion.Identity, cut, radius),
            new("Top", top, Vector3.Zero, Quaternion.Identity, full.Bounds().Max.Y - cut, radius),
        };
        var trunks = skeleton.Stems.Where(s => s.Level == 0).ToList();
        foreach (var trunk in trunks) AddLogs(pieces, r, trunk, cut, trunks.Count, full);
        return new ChoppedPlant(center, radius, pieces);

        bool IsWood(Vertex v)
        {
            if (v.Wind.Y > 0.001f) return false;
            float spare = r.Height * (0.004f + r.OutlineWidth);
            foreach (var stem in skeleton.Stems)
                for (int i = 0; i + 1 < stem.Points.Length; i++)
                {
                    Vector3 a = stem.Points[i], ab = stem.Points[i + 1] - a;
                    float t = Math.Clamp(Vector3.Dot(v.Position - a, ab) / MathF.Max(ab.LengthSquared(), 1e-9f), 0, 1);
                    if (Vector3.Distance(v.Position, a + ab * t) <= float.Lerp(stem.Radii[i], stem.Radii[i + 1], t) * 1.3f + spare) return true;
                }
            return false;
        }
    }

    /// <summary>The trunk is built again without its crown, because LOD0 leaves out whatever its leaves hide.</summary>
    private static void AddLogs(List<PlantPiece> pieces, PlantRecipe r, Stem trunk, float cut, int trunks, PlantMesh full)
    {
        float from = Crossing(trunk, cut);
        if (from is <= 0 or >= 0.8f) return;
        float thinnest = MathF.Max(MathF.Min(trunk.RadiusAt(from), trunk.RadiusAt(0.2f)) * ThinnestLog, 0.02f), to = from;
        float tip = (trunk.Points.Length - 2) / (trunk.Points.Length - 1f); // from here on it only runs out into a point
        while (to + 0.01f < tip && trunk.RadiusAt(to + 0.01f) >= thinnest) to += 0.01f;
        float length = Enumerable.Range(0, 20).Sum(i => Vector3.Distance(trunk.PointAt(float.Lerp(from, to, i / 20f)), trunk.PointAt(float.Lerp(from, to, (i + 1) / 20f))));
        if (length < 0.4f) return;
        int count = trunks > 3 ? 1 : Math.Clamp((int)MathF.Round(length / MathF.Max(2.4f, r.Height * 0.15f)), 1, trunks > 1 ? 2 : 6);

        var bare = r.Clone();
        (bare.Foliage, bare.FlowerSize) = (FoliageKind.None, 0);
        var alone = new Skeleton();
        alone.Stems.Add(trunk);
        bool blocks = r.Style == PlantStyle.Voxel;
        var rest = Mesher.Build(bare, alone, blocks ? 600 : 160);
        rest = Slice(rest with { Texture = full.Texture, GlowMap = full.GlowMap, Glow = full.Glow }, new Vector3(0, cut, 0), Vector3.UnitY, r, (_, _, _) => true).Above;
        // Any other plane would go through the next turn of a corkscrew as well.
        var start = trunk.PointAt(from);
        for (int i = 1; i <= count; i++)
        {
            float t = float.Lerp(from, to, i / (float)count);
            var end = trunk.PointAt(t);
            var axis = Geo.SafeNormalize(end - start, Vector3.UnitY);
            var (log, above) = Slice(rest, end, blocks || r.Coil > 0 ? Vector3.UnitY : axis, r, (_, _, _) => true);
            rest = above;
            if (log.TriangleCount > 0)
            {
                var middle = (start + end) / 2;
                var rotation = FromUp(axis);
                var back = Quaternion.Conjugate(rotation);
                var mesh = Still(log) with { DoubleSided = pieces[0].Mesh.DoubleSided };
                mesh = mesh with
                {
                    Vertices = mesh.Vertices.Select(v => v with { Position = Vector3.Transform(v.Position - middle, back), Normal = Vector3.Transform(v.Normal, back) }).ToArray(),
                };
                pieces.Add(new PlantPiece($"Log{pieces.Count - 1}", mesh, middle, rotation, Vector3.Distance(start, end), trunk.RadiusAt(float.Lerp(from, to, (i - 0.5f) / count))));
            }
            start = end;
        }
    }

    /// <summary>Where a stem first passes a height, 0 to 1. 0 if it starts above it, 1 if it never gets there.</summary>
    private static float Crossing(Stem stem, float height)
    {
        float before = stem.Points[0].Y;
        bool falling = before > height; // stilt roots grow downwards
        const int steps = 400;
        for (int i = 0; i <= steps; i++)
        {
            float y = stem.PointAt(i / (float)steps).Y;
            if (falling ? y <= height : y >= height) return i == 0 ? 0 : (i - 1 + (height - before) / (y - before)) / steps;
            before = y;
        }
        return falling ? 0 : 1;
    }

    private static Quaternion FromUp(Vector3 axis)
    {
        var turn = Vector3.Cross(Vector3.UnitY, axis);
        return axis.Y < -0.999f ? new Quaternion(1, 0, 0, 0) : Quaternion.Normalize(new Quaternion(turn, 1 + axis.Y));
    }

    internal static PlantMesh Still(PlantMesh mesh) => mesh with { Vertices = mesh.Vertices.Select(v => v with { Wind = Vector2.Zero }).ToArray() };

    // ---------------------------------------------------------------- slicing

    /// <summary>Splits a mesh at a plane and closes both sides with fresh wood. Triangles that are not <paramref name="cuttable"/> stay whole, above.</summary>
    private static (PlantMesh Below, PlantMesh Above) Slice(PlantMesh mesh, Vector3 point, Vector3 normal, PlantRecipe recipe, Func<Vertex, Vertex, Vertex, bool> cuttable)
    {
        var below = new Side(mesh);
        var above = new Side(mesh);
        var edges = new List<(Vector3 From, Vector3 To)>();
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            int[] corner = [mesh.Indices[i], mesh.Indices[i + 1], mesh.Indices[i + 2]];
            float[] height = [Height(corner[0]), Height(corner[1]), Height(corner[2])];
            int under = height.Count(h => h < 0);
            if (under == 0 || !cuttable(mesh.Vertices[corner[0]], mesh.Vertices[corner[1]], mesh.Vertices[corner[2]])) { above.Whole(corner[0], corner[1], corner[2]); continue; }
            if (under == 3) { below.Whole(corner[0], corner[1], corner[2]); continue; }
            // Turn the triangle until the corner that is alone on its side comes first.
            int alone = Array.FindIndex(height, h => h < 0 == (under == 1));
            int a = corner[alone], b = corner[(alone + 1) % 3], c = corner[(alone + 2) % 3];
            Vertex ab = Between(a, b), ac = Between(a, c);
            var (one, two) = under == 1 ? (below, above) : (above, below);
            one.Corner(a, ab, ac);
            two.Quad(ab, b, c, ac);
            // Counter-clockwise around the plane's normal, if the surface faces outwards.
            edges.Add(under == 1 ? (ac.Position, ab.Position) : (ab.Position, ac.Position));
        }
        foreach (var loop in Loops(edges, normal, recipe.Height * 1e-4f))
        {
            below.Cap(loop, normal, false, recipe);
            above.Cap(loop, -normal, true, recipe);
        }
        return (below.Finish(), above.Finish());

        // Nothing may lie exactly on the plane.
        float Height(int v) => Vector3.Dot(mesh.Vertices[v].Position - point, normal) is var h && MathF.Abs(h) < 1e-5f ? 1e-5f : h;

        Vertex Between(int i, int j)
        {
            // Same order from both sides, so neighbouring triangles get the very same point.
            Vertex a = mesh.Vertices[i], b = mesh.Vertices[j];
            float ha = Height(i), hb = Height(j);
            if (ha > hb) (a, b, ha, hb) = (b, a, hb, ha);
            float t = ha / (ha - hb);
            return new Vertex(Vector3.Lerp(a.Position, b.Position, t), Geo.SafeNormalize(Vector3.Lerp(a.Normal, b.Normal, t), a.Normal), Vector3.Lerp(a.Color, b.Color, t), Vector2.Lerp(a.Uv, b.Uv, t), Vector2.Lerp(a.Wind, b.Wind, t));
        }
    }

    /// <summary>Chains edges into closed outlines. Open ones are dropped, and so are backward ones: ink lines are inside out.</summary>
    private static List<List<Vector3>> Loops(List<(Vector3 From, Vector3 To)> edges, Vector3 normal, float weld)
    {
        var loops = new List<List<Vector3>>();
        var left = edges.Where(e => Vector3.Distance(e.From, e.To) > weld).ToList();
        while (left.Count > 0)
        {
            var loop = new List<Vector3> { left[^1].From };
            var end = left[^1].To;
            left.RemoveAt(left.Count - 1);
            bool closed;
            while (!(closed = Vector3.Distance(end, loop[0]) <= weld * 2))
            {
                int next = left.FindIndex(e => Vector3.Distance(e.From, end) <= weld * 2);
                if (next < 0) break;
                loop.Add(left[next].From);
                end = left[next].To;
                left.RemoveAt(next);
            }
            if (!closed || loop.Count < 3) continue;
            var area = Vector3.Zero;
            for (int i = 0; i < loop.Count; i++) area += Vector3.Cross(loop[i] - loop[0], loop[(i + 1) % loop.Count] - loop[0]);
            if (Vector3.Dot(area, normal) > 0) loops.Add(loop);
        }
        return loops;
    }

    /// <summary>Collects the triangles on one side of the cut.</summary>
    private sealed class Side(PlantMesh source)
    {
        private readonly List<Vertex> _vertices = [];
        private readonly List<int> _indices = [];
        private readonly Dictionary<int, int> _known = [];

        public void Whole(int a, int b, int c) => _indices.AddRange([Known(a), Known(b), Known(c)]);
        public void Corner(int a, Vertex ab, Vertex ac) => _indices.AddRange([Known(a), New(ab), New(ac)]);
        public void Quad(Vertex ab, int b, int c, Vertex ac)
        {
            int first = New(ab), last = New(ac);
            _indices.AddRange([first, Known(b), Known(c), first, Known(c), last]);
        }

        /// <summary>Bark at the rim, pale wood inside, darker heart.</summary>
        /// <param name="flip">The loop runs clockwise as seen from the side this cap faces.</param>
        public void Cap(List<Vector3> loop, Vector3 facing, bool flip, PlantRecipe recipe)
        {
            var center = loop.Aggregate(Vector3.Zero, (sum, p) => sum + p) / loop.Count;
            var bark = Geo.Color(recipe.StemColor);
            var wood = Vector3.Lerp(bark, Mesher.FreshWood, 0.75f);
            // Bends like the wood around it.
            float bend = _vertices.MinBy(v => Vector3.DistanceSquared(v.Position, loop[0])).Wind.X;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector3 p = loop[i], q = loop[(i + 1) % loop.Count], pIn = Vector3.Lerp(p, center, 0.13f), qIn = Vector3.Lerp(q, center, 0.13f);
                Triangle((p, bark * 0.7f), (q, bark * 0.7f), (qIn, wood));
                Triangle((p, bark * 0.7f), (qIn, wood), (pIn, wood));
                Triangle((pIn, wood), (qIn, wood), (center, wood * 0.72f));
            }

            void Triangle((Vector3 P, Vector3 Color) a, (Vector3 P, Vector3 Color) b, (Vector3 P, Vector3 Color) c)
            {
                if (flip) (b, c) = (c, b);
                foreach (var (at, color) in new[] { a, b, c }) _indices.Add(Shared(new Vertex(at, facing, color, Mesher.SolidUvOf(recipe), new Vector2(bend, 0))));
            }
        }

        private readonly Dictionary<Vertex, int> _shared = [];
        private int Shared(Vertex v) => _shared.TryGetValue(v, out int i) ? i : _shared[v] = New(v);
        private int New(Vertex v) { _vertices.Add(v); return _vertices.Count - 1; }
        private int Known(int i) => _known.TryGetValue(i, out int j) ? j : _known[i] = New(source.Vertices[i]);

        public PlantMesh Finish() => source with { Vertices = [.. _vertices], Indices = [.. _indices] };
    }
}
