using Godot;

namespace BadVeggies.World;

/// <summary>
/// Mining: the first blow swaps a body of ore for its chunks, three break a chunk, and what nothing holds up any more
/// comes down. Ore that nobody touched costs nothing; it stays an instance in a <see cref="PlantField"/>.
/// </summary>
public sealed partial class Miner(Island island, Lodes lodes, PlantField field, Explorer explorer) : Node3D
{
    private const float Gravity = 9.8f, Handy = 1.7f, Flight = 0.35f;
    private readonly Dictionary<Lode, Quarry> _open = [];
    private readonly List<Lump> _lumps = [];
    private readonly List<Falling> _falling = [];
    private readonly Dictionary<string, int> _basket = [];

    /// <summary>The pickaxe that does the work.</summary>
    public Gear Gear { get; init; } = new();
    /// <summary>Lowers the ground where a chunk came out of it, down to a height.</summary>
    public Action<Vector3, float> Sink { get; set; } = (_, _) => { };
    /// <summary>Called when somebody could bump into something else than before.</summary>
    public Action Changed { get; set; } = () => { };
    public IReadOnlyDictionary<string, int> Mined => _basket;
    public string Basket { get; private set; } = "";
    /// <summary>What a loose piece lies on: the ground, or the floor of a cave.</summary>
    public Func<Vector3, float> FloorAt { get; set; } = p => island.HeightAt(p.X, p.Z);
    /// <summary>Chunks that are on their way down.</summary>
    public int Collapsing => _falling.Count;
    public int Lying => _lumps.Count;

    /// <summary>What the eye rests on.</summary>
    public readonly record struct Spot(Lode Lode, int Chunk, float Away, Vector3 At);
    public Quarry? QuarryOf(Lode lode) => _open.GetValueOrDefault(lode);

    /// <summary>A body of ore that somebody has hit.</summary>
    public sealed class Quarry(OrePieces pieces, MeshInstance3D[] nodes)
    {
        public OrePieces Pieces => pieces;
        public MeshInstance3D[] Nodes => nodes;
        public int[] Hits { get; } = new int[nodes.Length];
        public bool[] Gone { get; } = new bool[nodes.Length];
        public int Left => Gone.Count(g => !g);
    }

    private sealed class Falling(Lode lode, int chunk, MeshInstance3D node) { public Lode Lode => lode; public int Chunk => chunk; public MeshInstance3D Node => node; public float Speed; }
    private sealed class Lump(string mineral, int shape, MeshInstance3D node, Vector3 speed) { public string Mineral => mineral; public int Shape => shape; public MeshInstance3D Node => node; public Vector3 Speed = speed, From; public bool Still; public float Taken = -1; }

    public override void _Ready()
    {
        // Loose pieces give away what lies wholly under the ground.
        foreach (var lode in lodes.All.Where(l => l.Hidden))
            for (int k = 0; k < 9; k++)
            {
                float a = k * 2.4f + lode.At.Origin.X, away = lode.Radius * (0.1f + 0.08f * k);
                var lump = Drop(lode, lode.At.Origin + new Vector3(MathF.Cos(a) * away, 0, MathF.Sin(a) * away), Vector3.Zero, k);
                lump.Node.Scale = Vector3.One * (1.8f + k % 3 * 0.7f);
                Rest(lump);
            }
    }

    /// <summary>The first piece of ore along a look, hidden by the ground or not.</summary>
    public Spot? Aim(Vector3 eye, Vector3 look, float reach)
    {
        Spot? best = null;
        foreach (var lode in lodes.Around(eye.X, eye.Z, reach))
        {
            var back = lode.At.AffineInverse();
            Vector3 from = back * eye, way = back.Basis * look;
            var pieces = Rocks.Pieces(lode.Rock);
            var quarry = QuarryOf(lode);
            for (int c = 0; c < pieces.Chunks.Count; c++)
            {
                if (quarry?.Gone[c] == true) continue;
                var faces = pieces.Chunks[c].Faces;
                for (int i = 0; i < faces.Length; i += 3)
                    if (Geometry3D.RayIntersectsTriangle(from, way, faces[i], faces[i + 1], faces[i + 2]).Obj is Vector3 hit && from.DistanceTo(hit) is var away && away < (best?.Away ?? reach))
                        best = new Spot(lode, c, away, lode.At * hit);
            }
        }
        return best;
    }

    public (int Hits, int Needed) Progress(Spot spot) => (QuarryOf(spot.Lode)?.Hits[spot.Chunk] ?? 0, Gear.ToBreak);

    /// <summary>One blow with the pickaxe.</summary>
    public void Strike(Spot spot)
    {
        var quarry = QuarryOf(spot.Lode) ?? Open(spot.Lode);
        if (quarry.Gone[spot.Chunk]) return;
        explorer.Shake(0.025f);
        Bits.Burst(this, spot.At, 12, new Color(0.17f, 0.16f, 0.15f), 0.05f, 0.06f, (explorer.GlobalPosition - spot.At).Normalized() + Vector3.Up * 0.6f, 3.4f, 1, Gravity);
        if (++quarry.Hits[spot.Chunk] < Gear.ToBreak) return;
        quarry.Gone[spot.Chunk] = true;
        Shatter(spot.Lode, spot.Chunk, quarry.Nodes[spot.Chunk]);
        var chunk = quarry.Pieces.Chunks[spot.Chunk];
        Sink(spot.Lode.At * chunk.At, (spot.Lode.At * chunk.At).Y - chunk.At.Y + chunk.Lowest);
        Settle(spot.Lode);
        Changed();
    }

    /// <summary>Puts the chunks where the deposit was. Nothing visible changes.</summary>
    private Quarry Open(Lode lode)
    {
        var pieces = Rocks.Pieces(lode.Rock);
        lodes.Take(lode);
        field.Hide(lode.At.Origin);
        var skins = new Dictionary<Material, ShaderMaterial>();
        var nodes = pieces.Chunks.Select(c =>
        {
            var node = new MeshInstance3D { Mesh = c.Mesh, Transform = lode.At * new Transform3D(Basis.Identity, c.At), VisibilityRangeEnd = Lodes.Range };
            for (int s = 0; s < c.Mesh.GetSurfaceCount(); s++)
            {
                var own = c.Mesh.SurfaceGetMaterial(s);
                if (!skins.TryGetValue(own, out var skin))
                {
                    skins[own] = skin = (ShaderMaterial)own.Duplicate();
                    skin.SetShaderParameter("whole", new Vector4(lode.At.Origin.X, lode.At.Origin.Y, lode.At.Origin.Z, 1));
                }
                node.SetSurfaceOverrideMaterial(s, skin);
            }
            AddChild(node);
            return node;
        }).ToArray();
        return _open[lode] = new Quarry(pieces, nodes);
    }

    /// <summary>Lets go of every chunk that no longer hangs together with one that stands in the ground.</summary>
    private void Settle(Lode lode)
    {
        if (QuarryOf(lode) is not { } quarry) return;
        var chunks = quarry.Pieces.Chunks;
        var held = new HashSet<int>();
        var next = new Queue<int>(Enumerable.Range(0, chunks.Count).Where(c => !quarry.Gone[c] && lode.At * chunks[c].At is var p && p.Y - chunks[c].At.Y + chunks[c].Lowest < island.HeightAt(p.X, p.Z) + 0.05f));
        while (next.TryDequeue(out int c)) if (held.Add(c)) foreach (int n in chunks[c].Touches) if (!quarry.Gone[n]) next.Enqueue(n);
        for (int c = 0; c < chunks.Count; c++)
        {
            if (quarry.Gone[c] || held.Contains(c)) continue;
            quarry.Gone[c] = true;
            _falling.Add(new Falling(lode, c, quarry.Nodes[c]));
        }
    }

    /// <summary>How many chunks hang in the air. There should be none.</summary>
    public int Hanging(Lode lode) => QuarryOf(lode)?.Left == 0 || Feet(lode.At.Origin.X, lode.At.Origin.Z, 1).Any(f => island.HeightAt(f.X, f.Z) > f.Y) ? 0 : QuarryOf(lode)?.Left ?? Rocks.Pieces(lode.Rock).Chunks.Count;

    /// <summary>The ground changed: ore may have lost its hold, and loose lumps drop to where it is now.</summary>
    public void Reshape(Change change)
    {
        foreach (var lode in _open.Keys)
            if (new Rect2(change.West, change.North, change.Size, change.Size).Grow(lode.Radius).HasPoint(new Vector2(lode.At.Origin.X, lode.At.Origin.Z))) { Settle(lode); Changed(); }
        foreach (var lump in _lumps) if (change.Covers(lump.Node.Position.X, lump.Node.Position.Z)) lump.Still = false;
    }

    private void Shatter(Lode lode, int number, MeshInstance3D node)
    {
        var chunk = Rocks.Pieces(lode.Rock).Chunks[number];
        float size = MathF.Cbrt(chunk.Volume);
        Bits.Burst(this, node.Position, 26, new Color(0.18f, 0.165f, 0.15f), 0.12f, size * 0.4f, Vector3.Up, 3.6f, 1.3f, Gravity);
        Bits.Burst(this, node.Position, 10, new Color(0.3f, 0.27f, 0.23f, 0.35f), 0.35f, size * 0.4f, Vector3.Up, 1, 1.4f, 0.4f);
        int count = Math.Clamp(Mathf.RoundToInt(chunk.Volume * chunk.Ore * 1.1f), chunk.Ore > 0.12f ? 1 : 0, 5);
        for (int k = 0; k < count; k++)
        {
            float a = k * 2.4f + number;
            Drop(lode, node.Position + new Vector3(MathF.Cos(a), 0.2f, MathF.Sin(a)) * size * 0.25f, new Vector3(MathF.Cos(a) * 1.3f, 2.2f + 0.3f * k, MathF.Sin(a) * 1.3f), k + number);
        }
        node.QueueFree();
    }

    /// <summary>Ore that came out of the wall of a cave.</summary>
    public void Drop(string mineral, Vector3 at, Vector3 off, int count)
    {
        if (lodes.All.FirstOrDefault(l => l.Mineral == mineral) is not { } lode) return;
        for (int k = 0; k < count; k++) Drop(lode, at + Vector3.Up * 0.05f * k, off * 1.7f + new Vector3(MathF.Cos(k * 2.4f) * 0.5f, 1.2f, MathF.Sin(k * 2.4f) * 0.5f), k);
    }

    private Lump Drop(Lode lode, Vector3 at, Vector3 speed, int which)
    {
        var kinds = Rocks.Pieces(lode.Rock).Lumps;
        var node = new MeshInstance3D { Mesh = kinds[which % kinds.Count], Transform = new Transform3D(new Basis(Vector3.Up, which * 1.7f + at.X), at), VisibilityRangeEnd = 90, Layers = Cavern.Both };
        AddChild(node);
        var lump = new Lump(lode.Mineral, which, node, speed);
        _lumps.Add(lump);
        return lump;
    }

    private void Rest(Lump lump)
    {
        var p = lump.Node.Position;
        lump.Node.Position = p with { Y = FloorAt(p) - 0.02f };
        (lump.Still, lump.Speed) = (true, Vector3.Zero);
    }

    /// <summary>Takes ore out of the basket, or nothing if there isn't enough of everything.</summary>
    public bool Pay(IReadOnlyList<(string Mineral, int Count)> price)
    {
        if (price.Any(p => _basket.GetValueOrDefault(p.Mineral) < p.Count)) return false;
        foreach (var (mineral, count) in price) if ((_basket[mineral] -= count) == 0) _basket.Remove(mineral);
        List();
        return true;
    }

    private void List() => Basket = string.Join("\n", _basket.Select(b => $"{char.ToUpperInvariant(b.Key[0])}{b.Key[1..]} ore  {b.Value}"));

    // ---------------------------------------------------------------- saving

    /// <summary>Chunks that are falling count as if they still hung there. They let go again when the save is read.</summary>
    public SaveGame.OrePart Store() => new()
    {
        Quarries = [.. _open.Select(o => new SaveGame.Quarry(o.Key.At.Origin.X, o.Key.At.Origin.Z, [.. o.Value.Hits.Select((h, c) => o.Value.Gone[c] && !_falling.Any(f => f.Lode == o.Key && f.Chunk == c) ? -1 : h)]))],
        Lumps = [.. _lumps.Where(l => l.Taken < 0).Select(l => new SaveGame.Lump(l.Mineral, l.Shape, Numbers.Of(l.Node.Transform)))],
    };

    /// <summary>What is on its way into the basket is as good as in it.</summary>
    public Dictionary<string, int> Carried()
    {
        var all = new Dictionary<string, int>(_basket);
        foreach (var lump in _lumps.Where(l => l.Taken >= 0)) all[lump.Mineral] = all.GetValueOrDefault(lump.Mineral) + 1;
        return all;
    }

    /// <summary>Once the ground and the caves are as they were.</summary>
    public void Restore(SaveGame.OrePart ore, Dictionary<string, int> carried)
    {
        foreach (var (mineral, count) in carried) _basket[mineral] = count;
        List();
        foreach (var saved in ore.Quarries)
        {
            var lode = lodes.All.FirstOrDefault(l => l.At.Origin.X == saved.X && l.At.Origin.Z == saved.Z);
            if (lode == null || Rocks.Pieces(lode.Rock).Chunks.Count != saved.Hits.Length) continue; // the island has other ore there now
            var quarry = Open(lode);
            for (int c = 0; c < saved.Hits.Length; c++)
            {
                quarry.Hits[c] = Math.Max(saved.Hits[c], 0);
                if (saved.Hits[c] >= 0) continue;
                quarry.Gone[c] = true;
                quarry.Nodes[c].QueueFree();
            }
            Settle(lode);
        }
        if (ore.Lumps == null) return;
        foreach (var lump in _lumps) lump.Node.QueueFree();
        _lumps.Clear();
        foreach (var saved in ore.Lumps)
        {
            if (lodes.All.FirstOrDefault(l => l.Mineral == saved.Mineral) is not { } lode) continue;
            var lump = Drop(lode, Vector3.Zero, Vector3.Zero, saved.Shape);
            lump.Node.Transform = Numbers.Transform(saved.At);
            lump.Still = lump.Node.Position.Y <= FloorAt(lump.Node.Position) + 0.02f;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float step = (float)delta;
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var f = _falling[i];
            f.Speed += Gravity * step;
            f.Node.Position += Vector3.Down * f.Speed * step;
            var p = f.Node.Position;
            var chunk = Rocks.Pieces(f.Lode.Rock).Chunks[f.Chunk];
            if (p.Y - chunk.At.Y + chunk.Lowest > island.HeightAt(p.X, p.Z)) continue;
            Shatter(f.Lode, f.Chunk, f.Node);
            _falling.RemoveAt(i);
        }
        var hand = explorer.GlobalTransform * new Vector3(0.28f, -0.62f, -0.5f);
        for (int i = _lumps.Count - 1; i >= 0; i--)
        {
            var lump = _lumps[i];
            if (lump.Taken >= 0)
            {
                lump.Taken += step / Flight;
                lump.Node.Position = lump.From.Lerp(hand, Math.Min(lump.Taken, 1));
                if (lump.Node.Scale.X > 0.4f) lump.Node.Scale *= 1 - 3 * step;
                if (lump.Taken < 1) continue;
                _basket[lump.Mineral] = _basket.GetValueOrDefault(lump.Mineral) + 1;
                List();
                lump.Node.QueueFree();
                _lumps.RemoveAt(i);
                continue;
            }
            if (!lump.Still)
            {
                lump.Speed += Vector3.Down * Gravity * step;
                var p = lump.Node.Position += lump.Speed * step;
                if (p.Y < FloorAt(p)) Rest(lump);
            }
            else if (!explorer.Flying && lump.Node.Position.DistanceSquaredTo(explorer.Feet) < Handy * Handy) (lump.Taken, lump.From) = (0, lump.Node.Position);
        }
    }

    /// <summary>What ore rests on, as x, height and z: the undersides of the lowest chunks that are left.</summary>
    public IEnumerable<Vector3> Feet(float x, float z, float reach)
    {
        foreach (var lode in lodes.Around(x, z, reach))
        {
            var chunks = Rocks.Pieces(lode.Rock).Chunks;
            float bottom = chunks.Min(c => c.Lowest);
            for (int c = 0; c < chunks.Count; c++)
                if (chunks[c].Lowest < bottom + 0.9f && QuarryOf(lode)?.Gone[c] != true)
                    yield return (lode.At * chunks[c].At) with { Y = lode.At.Origin.Y + chunks[c].Lowest };
        }
    }

    /// <summary>What there is to bump into, by a name that changes whenever its shape does.</summary>
    public IEnumerable<((Vector3 At, int Left) Name, Func<Vector3[]> Faces, float Radius)> Bodies(float x, float z, float reach)
    {
        foreach (var lode in lodes.Around(x, z, reach))
        {
            var quarry = QuarryOf(lode);
            if (quarry?.Left == 0) continue;
            yield return ((lode.At.Origin, quarry?.Left ?? int.MaxValue), () => quarry == null ? [.. Rocks.Body(lode.Rock).Faces.Select(p => lode.At * p)]
                : [.. quarry.Pieces.Chunks.Where((_, c) => !quarry.Gone[c]).SelectMany(c => c.Faces).Select(p => lode.At * p)], lode.Radius);
        }
    }
}

/// <summary>Splinters, dust and earth that fly about for a moment.</summary>
public static class Bits
{
    public static void Burst(Node3D parent, Vector3 at, int count, Color colour, float size, float spread, Vector3 direction, float speed, float life, float gravity)
    {
        var bits = new CpuParticles3D
        {
            Position = at, Amount = count, OneShot = true, Explosiveness = 0.95f, Lifetime = life, Mesh = new QuadMesh { Size = Vector2.One * size },
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.9f, Transparency = colour.A < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = spread, Direction = direction.Normalized(), Spread = 65,
            InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed, Gravity = Vector3.Down * gravity, DampingMin = 0.5f, DampingMax = 1.5f, Color = colour,
            AngleMin = -180, AngleMax = 180, AngularVelocityMin = -300, AngularVelocityMax = 300, ParticleFlagRotateY = true, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.3f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Emitting = true, Layers = Cavern.Both,
        };
        bits.Finished += bits.QueueFree;
        parent.AddChild(bits);
    }
}
