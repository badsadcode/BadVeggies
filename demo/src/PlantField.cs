using Godot;

namespace BadVeggies.World;

/// <summary>One species inside one cell. Instances are 12 floats each, the row-major transform a multimesh wants.</summary>
public sealed record Patch(Species Species, float[] Transforms)
{
    public int Count => Transforms.Length / 12;
}

/// <summary>A square of ground and everything growing on it.</summary>
public sealed record CellContent(IReadOnlyList<Patch> Patches, float Low, float High);

/// <summary>
/// Draws plants in square cells around the viewer. A cell exists on the GPU only at the levels some plant in it may need;
/// the plant shader then picks the exact level for every single plant. Content is asked for on worker threads.
/// </summary>
public sealed class PlantField : IDisposable
{
    private readonly Rid _scenario;
    private readonly float _cellSize, _radius, _near;
    private readonly Func<int, int, CellContent?> _content;
    private readonly bool _billboardsOnly, _skipBillboards;
    private readonly Dictionary<(int, int), Cell> _cells = [];
    private Vector3 _lastViewer = Vector3.Inf;
    private bool _pending;

    /// <param name="radius">Cells further away than this are not drawn.</param>
    /// <param name="onlyLast">Draw only each species' last level. Used for the far forest.</param>
    /// <param name="skipLast">Leave endless last levels to another field.</param>
    public PlantField(Rid scenario, float cellSize, float radius, Func<int, int, CellContent?> content, bool onlyLast = false, bool skipLast = false)
    {
        (_scenario, _cellSize, _radius, _content, _billboardsOnly, _skipBillboards) = (scenario, cellSize, radius, content, onlyLast, skipLast);
        _near = radius + cellSize;
    }

    public int Draws { get; private set; }
    public bool Settled => !_pending;

    /// <param name="uploads">How many multimeshes may be created this frame.</param>
    public void Update(Vector3 viewer, int uploads)
    {
        if (!_pending && viewer.DistanceSquaredTo(_lastViewer) < 4) return;
        _lastViewer = viewer;
        _pending = false;
        int cx = Mathf.FloorToInt(viewer.X / _cellSize), cz = Mathf.FloorToInt(viewer.Z / _cellSize), reach = Mathf.CeilToInt(_radius / _cellSize);
        foreach (var (key, cell) in _cells)
            if (Distance(key, viewer, null).Nearest > _near) { cell.Dispose(); _cells.Remove(key); }
        // Nearest rings first, so the ground at your feet never waits for the horizon.
        for (int ring = 0; ring <= reach; ring++)
            for (int j = -ring; j <= ring; j++)
                for (int i = -ring; i <= ring; i += Math.Abs(j) == ring ? 1 : Math.Max(ring * 2, 1))
                {
                    var key = (cx + i, cz + j);
                    _cells.TryGetValue(key, out var cell);
                    if (Distance(key, viewer, null).Nearest > _radius) continue;
                    if (cell == null) _cells[key] = cell = new Cell(Task.Run(() => _content(key.Item1, key.Item2)));
                    if (!cell.Task.IsCompleted) { _pending = true; continue; }
                    if (cell.Missing.Count > 0) Prune(cell);
                    if (cell.Task.Result is not { } content) continue;
                    Refresh(cell, content, Distance(key, viewer, cell), ref uploads);
                }
        Draws = _cells.Values.Sum(c => c.Drawn.Count);
    }

    /// <summary>Takes one tree or bush out of what is already built. Cells built from now on have to leave it out themselves,
    /// so only the few cells it could be in are searched, however many trees are gone.</summary>
    /// <param name="part">Where the thing to hide stands, if it isn't the tree itself but something hanging on it.</param>
    public void Hide(Vector3 root, Vector3? part = null)
    {
        // A cell owns whole spots of the planting grid, so its last trees may stand a little beyond its far edges.
        for (int z = Mathf.FloorToInt((root.Z - Planting.TreeSpacing) / _cellSize); z <= Mathf.FloorToInt(root.Z / _cellSize); z++)
            for (int x = Mathf.FloorToInt((root.X - Planting.TreeSpacing) / _cellSize); x <= Mathf.FloorToInt(root.X / _cellSize); x++)
            {
                if (!_cells.TryGetValue((x, z), out var cell)) continue;
                cell.Missing.Add(part ?? root);
                if (cell.Task.IsCompleted) Prune(cell);
            }
    }

    private static void Prune(Cell cell)
    {
        var content = cell.Task.Result;
        foreach (var root in cell.Missing)
            for (int p = 0; p < (content?.Patches.Count ?? 0); p++)
            {
                float[] t = content!.Patches[p].Transforms;
                for (int i = 0; i < t.Length; i += 12)
                {
                    if (t[i + 3] != root.X || t[i + 11] != root.Z) continue;
                    var nothing = new Transform3D(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), root);
                    foreach (var ((patch, _), (mesh, _)) in cell.Drawn) if (patch == p) RenderingServer.MultimeshInstanceSetTransform(mesh, i / 12, nothing);
                    foreach (int k in new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10 }) t[i + k] = 0;
                }
            }
        cell.Missing.Clear();
    }

    private void Refresh(Cell cell, CellContent content, (float Nearest, float Farthest) distance, ref int uploads)
    {
        for (int p = 0; p < content.Patches.Count; p++)
        {
            var patch = content.Patches[p];
            var levels = patch.Species.Levels;
            for (int l = _billboardsOnly ? levels.Count - 1 : 0; l < levels.Count - (_skipBillboards && float.IsInfinity(patch.Species.Range) ? 1 : 0); l++)
            {
                var level = levels[l];
                // Scales vary around 1, so allow for the smallest and largest plant.
                bool needed = distance.Farthest > level.From * 0.6f && distance.Nearest < Math.Min(level.To * Species.LargestScale, patch.Species.Range);
                bool drawn = cell.Drawn.TryGetValue((p, l), out var rids);
                if (needed == drawn) continue;
                if (!needed) { Free(rids); cell.Drawn.Remove((p, l)); continue; }
                if (uploads-- <= 0) { _pending = true; continue; }
                cell.Drawn[(p, l)] = Create(patch, level, content);
            }
        }
    }

    private (Rid Mesh, Rid Instance) Create(Patch patch, Level level, CellContent content)
    {
        var mesh = RenderingServer.MultimeshCreate();
        RenderingServer.MultimeshAllocateData(mesh, patch.Count, RenderingServer.MultimeshTransformFormat.Transform3D);
        RenderingServer.MultimeshSetMesh(mesh, level.Mesh.GetRid());
        RenderingServer.MultimeshSetBuffer(mesh, patch.Transforms);
        var instance = RenderingServer.InstanceCreate2(mesh, _scenario);
        RenderingServer.InstanceGeometrySetMaterialOverride(instance, level.Material.GetRid());
        RenderingServer.InstanceGeometrySetCastShadowsSetting(instance, level.Shadow);
        return (mesh, instance);
    }

    // Cells come and go by distance along the ground; height only matters for choosing levels. Mixing the two would make
    // a high camera create and drop the same cells forever.
    private (float Nearest, float Farthest) Distance((int X, int Z) key, Vector3 viewer, Cell? cell)
    {
        float left = key.X * _cellSize, top = key.Z * _cellSize;
        float dx = Math.Max(Math.Max(left - viewer.X, viewer.X - left - _cellSize), 0), dz = Math.Max(Math.Max(top - viewer.Z, viewer.Z - top - _cellSize), 0);
        float fx = Math.Max(Math.Abs(viewer.X - left), Math.Abs(viewer.X - left - _cellSize)), fz = Math.Max(Math.Abs(viewer.Z - top), Math.Abs(viewer.Z - top - _cellSize));
        float dy = 0, fy = 0;
        if (cell is { Task.IsCompleted: true } && cell.Task.Result is { } content)
        {
            dy = Math.Max(Math.Max(content.Low - viewer.Y, viewer.Y - content.High), 0);
            fy = Math.Max(Math.Abs(viewer.Y - content.Low), Math.Abs(viewer.Y - content.High));
        }
        return (MathF.Sqrt(dx * dx + dy * dy + dz * dz), MathF.Sqrt(fx * fx + fy * fy + fz * fz));
    }

    private static void Free((Rid Mesh, Rid Instance) rids)
    {
        RenderingServer.FreeRid(rids.Instance);
        RenderingServer.FreeRid(rids.Mesh);
    }

    public void Dispose()
    {
        foreach (var cell in _cells.Values) cell.Dispose();
        _cells.Clear();
    }

    private sealed class Cell(Task<CellContent?> task) : IDisposable
    {
        public Task<CellContent?> Task { get; } = task;
        /// <summary>Trees that were felled while this cell was still being built, perhaps too late to be left out.</summary>
        public List<Vector3> Missing { get; } = [];
        public Dictionary<(int Patch, int Level), (Rid, Rid)> Drawn { get; } = [];
        public void Dispose()
        {
            foreach (var rids in Drawn.Values) Free(rids);
            Drawn.Clear();
        }
    }
}
