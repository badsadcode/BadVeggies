using System.Runtime.InteropServices;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// The ground as a quadtree of square patches: small near the camera, large far away, all drawn with one shared grid.
/// terrain.gdshader lifts the grid to the height map and folds each patch onto the next coarser one before they meet.
/// </summary>
public sealed partial class Terrain : Node3D
{
    private const int Quads = 32;
    private const float Leaf = Quads * Island.Spacing;  // the finest patch has one vertex per height sample
    private const float Reach = 4;                      // see lod_reach in the shader
    private const int Dug = -3;                         // where somebody dug, patches go on getting smaller down to this level
    private readonly Island _island;
    private readonly Dictionary<(int Level, int X, int Y), MeshInstance3D> _patches = [];
    private readonly HashSet<(int, int, int)> _wanted = [];
    private readonly List<(float Low, float High)[]> _ranges = [];
    private readonly ArrayMesh _grid = Grid();
    private readonly ShaderMaterial _material;
    private readonly HashSet<(int, int, int)> _dug = [];
    private readonly Image _pages = Image.CreateEmpty(Earthworks.Tiles, Earthworks.Tiles, false, Image.Format.Rf);
    private readonly ImageTexture _pageMap;
    private readonly Texture2DArray _tiles = new();
    private Vector3 _lastViewer = Vector3.Inf;

    private readonly List<(Cavern Cave, ShaderMaterial Material)> _holes = [];

    /// <summary>Leaves out the ground at the mouths of caves. Only patches with a mouth in them pay for it.</summary>
    public void Open(IEnumerable<Cavern> caves)
    {
        foreach (var cave in caves)
        {
            var material = (ShaderMaterial)_material.Duplicate();
            material.Shader = GD.Load<Shader>("res://shaders/terrain_hole.gdshader");
            var outline = new Vector2[64];
            cave.Hole.CopyTo(outline, 0);
            material.SetShaderParameter("hole", outline);
            _holes.Add((cave, material));
        }
    }

    /// <summary>One float per sample, for other shaders that have to touch the ground.</summary>
    public ImageTexture HeightMap { get; }

    public Terrain(Island island, Settlement village, Texture2DArray albedo, Texture2DArray normal)
    {
        _island = island;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") };
        HeightMap = ImageTexture.CreateFromImage(Image.CreateFromData(Island.Size, Island.Size, false, Image.Format.Rf, MemoryMarshal.AsBytes(island.Height.AsSpan()).ToArray()));
        _material.SetShaderParameter("height_map", HeightMap);
        _material.SetShaderParameter("normal_map", SlopeMap(island));
        _material.SetShaderParameter("control_map", ControlMap(island));
        _material.SetShaderParameter("water_map", WaterMap(island));
        _material.SetShaderParameter("layer_albedo", albedo);
        _material.SetShaderParameter("layer_normal", normal);
        _material.SetShaderParameter("world_width", Island.Width);
        _material.SetShaderParameter("lod_reach", Reach);
        _material.SetShaderParameter("village_ground", village.Ground);
        _material.SetShaderParameter("village_area", new Vector3(Settlement.X, Settlement.Z, village.Size));
        MeasureHeights();

        _pageMap = ImageTexture.CreateFromImage(_pages);
        var blank = Image.CreateEmpty(Earthworks.Side, Earthworks.Side, false, Image.Format.Rgh);
        _tiles.CreateFromImages([.. Enumerable.Repeat(blank, Earthworks.MostTiles)]);
        RenderingServer.GlobalShaderParameterSet("dig_pages", _pageMap);
        RenderingServer.GlobalShaderParameterSet("dig_tiles", _tiles);
    }

    /// <summary>Shows what a stroke of the spade did.</summary>
    public void Reshape(Change change)
    {
        bool fresh = false;
        foreach (var tile in _island.Works!.All)
        {
            float x = tile.X * Earthworks.TileSize - Island.Width / 2, z = tile.Z * Earthworks.TileSize - Island.Width / 2;
            if (x > change.West + change.Size || z > change.North + change.Size || x + Earthworks.TileSize < change.West || z + Earthworks.TileSize < change.North) continue;
            var data = new Half[Earthworks.Side * Earthworks.Side * 2];
            for (int p = 0; p < tile.By.Length; p++) (data[p * 2], data[p * 2 + 1]) = ((Half)tile.By[p], (Half)tile.Bare[p]);
            _tiles.UpdateLayer(Image.CreateFromData(Earthworks.Side, Earthworks.Side, false, Image.Format.Rgh, MemoryMarshal.AsBytes(data.AsSpan()).ToArray()), tile.Number);
            if (!_dug.Add((Dug, tile.X, tile.Z))) continue;
            fresh = true;
            _pages.SetPixel(tile.X, tile.Z, new Color(tile.Number + 1, 0, 0));
            for (int level = Dug + 1; level <= 0; level++) _dug.Add((level, tile.X >> (level - Dug), tile.Z >> (level - Dug)));
            // Dug ground may leave the box that its patches were given.
            for (int level = Dug; level < _ranges.Count; level++)
            {
                int px = level < 0 ? tile.X >> (level - Dug) : tile.X >> -Dug >> level, pz = level < 0 ? tile.Z >> (level - Dug) : tile.Z >> -Dug >> level;
                if (_patches.TryGetValue((level, px, pz), out var patch)) patch.CustomAabb = Deeper(patch.CustomAabb);
            }
        }
        if (!fresh) return;
        _pageMap.Update(_pages);
        _lastViewer = Vector3.Inf;
    }

    public int PatchCount { get; private set; }

    public void Update(Vector3 viewer)
    {
        if (viewer.DistanceSquaredTo(_lastViewer) < 1) return;
        _lastViewer = viewer;
        foreach (var (cave, material) in _holes) material.SetShaderParameter("hole_corners", viewer.DistanceTo(cave.Mouth) < cave.Until ? cave.Hole.Length : 0);
        _wanted.Clear();
        Select(_ranges.Count - 1, 0, 0, viewer);
        foreach (var (key, patch) in _patches) patch.Visible = _wanted.Contains(key);
        foreach (var key in _wanted) if (!_patches.ContainsKey(key)) _patches[key] = CreatePatch(key);
        PatchCount = _wanted.Count;
    }

    private static Aabb Deeper(Aabb box) => new(box.Position + Vector3.Down * Earthworks.Deepest, box.Size + Vector3.Up * (Earthworks.Deepest + Earthworks.Highest));

    private void Select(int level, int x, int y, Vector3 viewer)
    {
        float size = Leaf * MathF.Pow(2, level);
        float left = x * size - Island.Width / 2, top = y * size - Island.Width / 2;
        float dx = Math.Max(Math.Max(left - viewer.X, viewer.X - left - size), 0), dz = Math.Max(Math.Max(top - viewer.Z, viewer.Z - top - size), 0);
        if (level == Dug || level <= 0 && !_dug.Contains((level, x, y)) || dx * dx + dz * dz > size * size * Reach * Reach / 4) { _wanted.Add((level, x, y)); return; }
        for (int k = 0; k < 4; k++) Select(level - 1, x * 2 + (k & 1), y * 2 + (k >> 1), viewer);
    }

    // Every patch keeps its place for good. Moving patches around would confuse temporal antialiasing.
    private MeshInstance3D CreatePatch((int Level, int X, int Y) key)
    {
        float size = Leaf * MathF.Pow(2, key.Level);
        int known = Math.Max(key.Level, 0), down = known - key.Level;
        var (low, high) = _ranges[known][(key.Y >> down) * (int)(Island.Width / (Leaf * (1 << known))) + (key.X >> down)];
        if (_dug.Contains(key) || key.Level > 0 && _dug.Count > 0) (low, high) = (low - Earthworks.Deepest, high + Earthworks.Highest);
        var area = new Rect2(key.X * size - Island.Width / 2, key.Y * size - Island.Width / 2, size, size);
        var patch = new MeshInstance3D
        {
            Mesh = _grid, MaterialOverride = _holes.FirstOrDefault(h => area.Intersects(h.Cave.HoleBox)).Material ?? _material,
            Transform = new Transform3D(Basis.FromScale(new Vector3(size, 1, size)), new Vector3(key.X * size - Island.Width / 2, 0, key.Y * size - Island.Width / 2)),
            CustomAabb = new Aabb(new Vector3(0, low - 1, 0), new Vector3(1, high - low + 2, 1)),
        };
        AddChild(patch);
        return patch;
    }

    private void MeasureHeights()
    {
        int n = (int)(Island.Width / Leaf);
        var finest = new (float, float)[n * n];
        Parallel.For(0, n * n, p =>
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int j = 0; j <= Quads; j++)
                for (int i = 0; i <= Quads; i++)
                {
                    float h = _island.Height[Math.Min(p / n * Quads + j, Island.Size - 1) * Island.Size + Math.Min(p % n * Quads + i, Island.Size - 1)];
                    low = Math.Min(low, h); high = Math.Max(high, h);
                }
            finest[p] = (low, high);
        });
        _ranges.Add(finest);
        for (n /= 2; n >= 1; n /= 2)
        {
            var below = _ranges[^1];
            var level = new (float, float)[n * n];
            for (int p = 0; p < level.Length; p++)
            {
                int a = p / n * 2 * n * 2 + p % n * 2;
                (float Low, float High)[] four = [below[a], below[a + 1], below[a + n * 2], below[a + n * 2 + 1]];
                level[p] = (four.Min(f => f.Low), four.Max(f => f.High));
            }
            _ranges.Add(level);
        }
    }

    private static ArrayMesh Grid()
    {
        var vertices = new Vector3[(Quads + 1) * (Quads + 1)];
        var uv = new Vector2[vertices.Length];
        var normals = new Vector3[vertices.Length];
        var indices = new List<int>();
        for (int p = 0; p < vertices.Length; p++)
        {
            uv[p] = new Vector2(p % (Quads + 1), p / (Quads + 1)) / Quads;
            vertices[p] = new Vector3(uv[p].X, 0, uv[p].Y);
            normals[p] = Vector3.Up;
        }
        for (int y = 0; y < Quads; y++)
            for (int x = 0; x < Quads; x++)
            {
                int a = y * (Quads + 1) + x, b = a + 1, c = a + Quads + 1, d = c + 1;
                indices.AddRange([a, b, d, a, d, c]);
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static ImageTexture SlopeMap(Island island)
    {
        const int n = Island.Size;
        var data = new Half[n * n * 2];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float dx = island.Height[y * n + Math.Min(x + 1, n - 1)] - island.Height[y * n + Math.Max(x - 1, 0)];
                float dz = island.Height[Math.Min(y + 1, n - 1) * n + x] - island.Height[Math.Max(y - 1, 0) * n + x];
                data[(y * n + x) * 2] = (Half)(dx / (2 * Island.Spacing));
                data[(y * n + x) * 2 + 1] = (Half)(dz / (2 * Island.Spacing));
            }
        });
        var image = Image.CreateFromData(n, n, false, Image.Format.Rgh, MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static ImageTexture WaterMap(Island island)
    {
        const int n = Island.Size;
        var data = new byte[n * n];
        for (int p = 0; p < data.Length; p++)
            if (island.Waterways.Level[p] is > 0.04f and var level) data[p] = (byte)(Math.Clamp(0.5f + (level - island.Height[p]) * 0.8f, 0, 1) * 255 * (island.Waterways.Narrow.TryGetValue(p, out var little) ? Noise.Smooth(1, 3, little.Shown) : 1));
        var image = Image.CreateFromData(n, n, false, Image.Format.R8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static ImageTexture ControlMap(Island island)
    {
        const int n = Island.Size;
        var data = new byte[n * n * 4];
        for (int p = 0; p < n * n; p++)
        {
            data[p * 4] = (byte)(island.Forest[p] * 255);
            data[p * 4 + 1] = (byte)(island.Flow[p] * 255);
            data[p * 4 + 2] = (byte)(island.Openness[p] * 255);
            data[p * 4 + 3] = (byte)(island.Climate[p] * 255);
        }
        var image = Image.CreateFromData(n, n, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
