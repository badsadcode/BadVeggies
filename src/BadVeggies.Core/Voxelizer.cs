using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// Blocks. The budget decides their size: starting from the recipe's finest resolution, blocks grow
/// until the merged surface fits. Only visible faces exist, and equal neighbours merge into one quad.
/// </summary>
internal sealed class Voxelizer
{
    private const byte Empty = 0, Wood = 1, Petal = 2, Heart = 3, WoodTop = 4, Leaf = 5, Fruit = 20, Inside = 30, Spot = 31, Tip = 32, Pupil = 33; // Leaf + band, darkest first
    private const int Bands = 5;

    private readonly PlantRecipe _r;
    private readonly Skeleton _skeleton;
    private readonly float _cell;
    private readonly int _kept;
    private readonly int _nx, _ny, _nz;
    private readonly byte[] _cells;
    private readonly float _foliageBottom, _foliageTop;

    private Voxelizer(PlantRecipe recipe, Skeleton skeleton, Vector3 min, Vector3 max, float cell, int kept)
    {
        (_r, _skeleton, _cell, _kept) = (recipe, skeleton, cell, kept);
        // The origin sits in the middle of a block, so a single trunk is centred on the pivot.
        float reach = MathF.Max(MathF.Max(-min.X, max.X), MathF.Max(-min.Z, max.Z));
        int half = (int)MathF.Ceiling(reach / cell) + 1;
        _nx = _nz = half * 2 + 1;
        _ny = (int)MathF.Ceiling(max.Y / cell) + 2;
        _cells = new byte[_nx * _ny * _nz];
        (_foliageBottom, _foliageTop) = recipe.Foliage switch
        {
            FoliageKind.Clumps or FoliageKind.Bodies when skeleton.Clumps.Count > 0 =>
                (skeleton.Clumps.Min(c => c.Center.Y - c.Radius * c.Flatten), skeleton.Clumps.Max(c => c.Center.Y + c.Radius * c.Flatten)),
            FoliageKind.Tiers => (recipe.Height * recipe.BranchStart, max.Y),
            FoliageKind.Caps when skeleton.Cups.Count > 0 => (skeleton.Cups.Min(c => c.Outside(1, 0).Y), max.Y),
            _ => (0, max.Y),
        };
    }

    public static PlantMesh Build(PlantRecipe r, Skeleton skeleton, int budget)
    {
        if (r.StemForm == StemForm.Ribbon && r.Foliage == FoliageKind.None) return Blades(r, skeleton, budget);
        var (min, max) = Bounds(r, skeleton);
        float extent = MathF.Max(max.Y, MathF.Max(max.X - min.X, max.Z - min.Z));
        // Many thin stems turn to mush at low resolution. Drop stems before going that coarse.
        float[] shares = r.StemCount > 3 && r.Foliage != FoliageKind.Clumps ? [0.6f, 0.35f, 0.2f, 0.1f] : [1];
        foreach (float share in shares)
        {
            int kept = Math.Max(1, (int)(r.StemCount * share));
            int coarsest = share == shares[^1] ? 2 : 9;
            for (float n = r.VoxelDetail; n >= coarsest; n *= 0.9f)
            {
                var v = new Voxelizer(r, skeleton, min, max, extent / n, kept);
                v.Fill();
                if (v.Surface(budget) is { } mesh) return mesh;
            }
        }
        var box = new MeshBuilder();
        Box(box, min with { Y = 0 }, max, Geo.Color(r.FoliageColor));
        return box.Build(null, false, false, linearWind: true, top: r.Foliage == FoliageKind.Pads ? r.Height : 1e-4f);
    }

    /// <summary>Grass would need far too many blocks, so every blade is a single upright one. In a current it gets steps.</summary>
    private static PlantMesh Blades(PlantRecipe r, Skeleton skeleton, int budget)
    {
        bool ears = PlantParameters.HasFruit(r) && r.FruitPlace == FruitPlace.Tip, tops = (ears || r.FlowerSize > 0) && budget >= 22;
        var stems = skeleton.Stems.Where(s => s.Level == 0).ToList();
        var bearing = tops ? stems.Where(s => PadPlacement.Blooms(r, s)).ToList() : [];
        var plain = stems.Except(bearing).ToList();
        int steps = r.Current > 0 && budget >= 60 ? 3 : 1, most = Math.Max(1, r.StemCount / 2);
        float share = bearing.Count / (float)stems.Count;
        bool curled = r.TipCurl > 0 && steps == 1 && !tops && budget >= 60; // a block that leans over at the top
        int each = curled ? 22 : 10 * steps;
        int kept = Math.Clamp((int)(budget / (each + 12 * share)), 1, most);
        int withTop = tops ? Math.Clamp((int)MathF.Round(kept * share), 1, bearing.Count) : 0;
        while (kept > withTop && kept * each + withTop * 12 > budget) kept--;
        var chosen = bearing.Where((_, i) => Placement.Keep(i, withTop, bearing.Count)).Concat(plain.Where((_, i) => Placement.Keep(i, Math.Min(kept - withTop, plain.Count), plain.Count)));
        float half = MathF.Min(r.StemRadius * 0.9f * MathF.Sqrt(r.StemCount / (float)kept), r.Height * 0.25f);
        Vector3 low = Geo.Color(r.FoliageColor), high = Geo.Color(r.FoliageTopColor);
        var mesh = new MeshBuilder();
        int n = 0;
        foreach (var stem in chosen)
        {
            var at = stem.PointAt(0.45f); // leaning blades become spread-out ones
            float height = stem.Points.Max(p => p.Y), shade = 0.55f + 0.45f * height / r.Height, from = 0;
            if (curled)
            {
                float bend = height - half * 2.4f;
                var over = stem.PointAt(0.75f) - stem.PointAt(0.3f);
                var tip = at + (MathF.Abs(over.X) > MathF.Abs(over.Z) ? new Vector3(MathF.Sign(over.X), 0, 0) : new Vector3(0, 0, MathF.Sign(over.Z))) * (half * 1.4f);
                Box(mesh, new Vector3(at.X - half, 0, at.Z - half), new Vector3(at.X + half, bend, at.Z + half), Vector3.Lerp(low, high, shade * shade * 0.7f), bottom: false, uv: Glow(0));
                Box(mesh, new Vector3(tip.X - half, bend, tip.Z - half), new Vector3(tip.X + half, height, tip.Z + half), high * shade, uv: Glow(0.7f * r.GlowTips));
                continue;
            }
            for (int i = 1; i <= steps; i++)
            {
                if (steps > 1)
                {
                    // Every step still has to rest on the one below.
                    var next = stem.PointAt((i - 0.5f) / steps);
                    at = i == 1 ? next : at + Vector3.Clamp(next - at, new Vector3(-1.5f * half), new Vector3(1.5f * half));
                }
                float to = i == steps ? height : stem.PointAt(i / (float)steps).Y;
                Box(mesh, new Vector3(at.X - half, from, at.Z - half), new Vector3(at.X + half, to, at.Z + half), Vector3.Lerp(low, high, shade * shade * (0.5f + 0.5f * i / steps)), bottom: false, uv: Glow(i == steps ? 0.35f * r.GlowTips : 0));
                from = to;
            }
            if (n++ >= withTop) continue;
            float wide = MathF.Max((ears ? r.FruitSize : r.FlowerSize * 0.7f) / 2, half * 1.5f), tall = ears ? r.FruitSize * r.FruitLength : r.FlowerSize * 0.45f;
            Box(mesh, new Vector3(at.X - wide, height, at.Z - wide), new Vector3(at.X + wide, height + tall, at.Z + wide), Geo.Color(ears ? r.FruitColor : r.FlowerColor) * shade, uv: Glow(ears ? r.GlowFruit : 0.6f * r.GlowFlowers));
        }
        return mesh.Build(null, false, false, linearWind: true);

        Vector2 Glow(float amount) => r.Glow > 0 ? GlowTexture.Uv(amount) : Vector2.Zero;
    }

    private static (Vector3, Vector3) Bounds(PlantRecipe r, Skeleton skeleton)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var s in skeleton.Stems)
            foreach (var p in s.Points) Include(p, r.StemRadius + (r.Foliage is FoliageKind.Leaves or FoliageKind.Fronds or FoliageKind.Vine ? r.LeafSize : 0) + r.FlowerSize / 2);
        if (r.Foliage == FoliageKind.Pads) foreach (var pad in PadPlacement.Floating(r).Concat(PadPlacement.Raised(r, skeleton.Stems))) Include(pad.Center, pad.Radius);
        foreach (var c in skeleton.Clumps) Include(c.Center, c.Radius * MathF.Max(1, c.Flatten));
        foreach (var c in skeleton.Cups) Include(c.Middle, c.Reach);
        if (r.Foliage == FoliageKind.Pitchers && r.LeafCount > 0) Include(Vector3.Zero, r.LeafSize);
        if (r.Foliage == FoliageKind.Tiers)
            foreach (var t in Placement.Tiers(r, skeleton, r.ClumpCount)) { Include(t.Base, t.Radius); Include(t.Apex, 0); }
        foreach (var f in FruitPlacement.Spots(r, skeleton, skeleton.Stems)) { Include(f.Start, f.Width / 2); if (f.Shown >= 1) Include(f.Start + f.Axis * f.Length, f.Width / 2); }
        max.Y = MathF.Max(max.Y, 0.01f);
        return (min, max);

        void Include(Vector3 p, float radius) { min = Vector3.Min(min, p - new Vector3(radius)); max = Vector3.Max(max, p + new Vector3(radius)); }
    }

    // ---------------------------------------------------------------- filling

    private void Fill()
    {
        if (_r.Foliage == FoliageKind.Tiers) FillTiers();
        if (_r.Foliage == FoliageKind.Vine)
            foreach (var leaf in Vine.Leaves(_r, _skeleton)) Ball(leaf.Position, new Vector3(leaf.Size * 0.35f), Leaf);
        if (_r.Foliage == FoliageKind.Pads)
        {
            // Below a block across they would only be crumbs.
            var pads = PadPlacement.Floating(_r);
            int count = PadPlacement.IsMat(_r) ? Math.Min(pads.Count, 24) : pads.Count;
            float least = PadPlacement.IsMat(_r) ? _r.BaseSpread * 0.16f : 0;
            foreach (var pad in pads.Take(count).Concat(PadPlacement.IsMat(_r) ? [] : PadPlacement.Raised(_r, _skeleton.Stems)))
            {
                float radius = MathF.Max(pad.Radius, least);
                bool lit = _r.Glow > 0 && _r.GlowTips > 0 && PlantParameters.HasPads(_r) && radius > _cell * 2;
                Ball(pad.Center, new Vector3(radius, 0, radius), lit ? Tip : Leaf);
                if (lit) Ball(pad.Center, new Vector3(radius - _cell, 0, radius - _cell), Leaf);
            }
            if (PadPlacement.IsMat(_r)) return;
        }
        foreach (var clump in _skeleton.Clumps)
            Ball(clump.Center, new Vector3(clump.Radius, clump.Radius * clump.Flatten, clump.Radius), Leaf);

        foreach (var stem in _skeleton.Stems)
        {
            if (!Placement.Keep(stem.Root, _kept, _r.StemCount)) continue;
            bool ribbon = _r.StemForm == StemForm.Ribbon;
            bool curls = _r.Glow > 0 && _r.GlowTips > 0 && PlantParameters.HasCurls(_r);
            // Twigs far thinner than a block would look like beams.
            if (stem.Level != 0 && stem.Radii[0] * 2 < _cell * 0.2f) continue;
            int steps = Math.Max(1, (int)(stem.Length / _cell * 2));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float radius = ribbon ? 0 : stem.RadiusAt(t);
                // Inside the crown, a branch thinner than half a block would poke out as a brown cube.
                if (_r.Foliage == FoliageKind.Clumps && radius * 4 < _cell && stem.PointAt(t).Y > _foliageBottom + _cell) break;
                Ball(stem.PointAt(t), new Vector3(radius), ribbon ? Leaf : _r.StemTopColor != "" && (stem.Level > 0 || stem.Level == 0 && t > 0.42f) ? WoodTop : Wood);
            }
            if (curls && (stem.Level > 0 || _r.BranchLevels == 0)) // the last level may be too thin to be there
                for (float t = 0.75f; t <= 1; t += 0.05f) Set(stem.PointAt(t), Tip);
            if (stem.Level != _r.BranchLevels) continue;
            if (_r.Foliage == FoliageKind.Fronds)
            {
                // Fewer, or they close up into a ball.
                int count = Math.Clamp(_r.LeafCount / 2, 3, _skeleton.Stems.Count > 4 ? 6 : 11);
                FillFronds(stem, count);
            }
            if (_r.Foliage == FoliageKind.Leaves)
                foreach (var leaf in Placement.Leaves(_r, stem, ribbon ? _r.LeafCount : Math.Min(_r.LeafCount, 2)))
                {
                    int cells = (int)(leaf.Length / _cell);
                    for (int i = 1; i <= cells; i++) Set(leaf.Start + leaf.Direction * (i * _cell), Leaf);
                }
            if (_r.Foliage == FoliageKind.Leaves && ribbon && _r.Glow > 0 && _r.GlowTips > 0)
                for (float t = 0.85f; t <= 1; t += 0.05f) Set(stem.PointAt(t), Tip);
            if (_r.FlowerSize > 0 && _r.Foliage is (FoliageKind.Leaves or FoliageKind.None or FoliageKind.Pads) && PadPlacement.Blooms(_r, stem)
                && (_r.Foliage != FoliageKind.Pads || _r.FlowerSize > _cell * 0.6f)) // one far flower would cover the whole patch
            {
                var at = stem.Points[^1];
                Ball(at, new Vector3(MathF.Max(_r.FlowerSize / 2, _cell * 1.05f), 0, MathF.Max(_r.FlowerSize / 2, _cell * 1.05f)), Petal);
                if (_r.HeartSize > 0.4f) Ball(at, new Vector3(_r.FlowerSize * _r.HeartSize / 2, 0, _r.FlowerSize * _r.HeartSize / 2), Heart);
                Set(at, Heart);
            }
        }
        if (PlantParameters.HasFruit(_r)) FillFruit();
        foreach (var cup in _skeleton.Cups.Where((_, i) => Placement.Keep(i, Math.Max(_kept * _skeleton.Cups.Count / _r.StemCount, 1), _skeleton.Cups.Count))) if (cup.Open) FillPitcher(cup); else FillCap(cup);
        if (_r.Foliage == FoliageKind.Pitchers) FillFronds(Placement.Ground(_r), Math.Min(_r.LeafCount, 7));
    }

    private void FillFronds(Stem stem, int count)
    {
        foreach (var (points, _, _) in Placement.Fronds(_r, stem, count))
        {
            int fine = Math.Max((int)(_r.LeafSize / _cell * 2), 1);
            for (int i = 0; i <= fine; i++)
            {
                float at = i / (float)fine * (points.Length - 1);
                int k = Math.Min((int)at, points.Length - 2);
                Set(Vector3.Lerp(points[k], points[k + 1], at - k), i == fine && _r.GlowTips > 0 && _r.Glow > 0 && _cell < _r.LeafSize * 0.12f ? Tip : Leaf);
            }
        }
    }

    /// <summary>Slabs from the rim up, with one of gills below them.</summary>
    private void FillCap(Cup cup)
    {
        Vector3 rim = cup.Outside(1, 0), top = cup.Outside(0, 0);
        float height = MathF.Max(top.Y - rim.Y, _cell);
        var center = cup.Base with { Y = rim.Y };
        bool coarse = _cell > cup.Radius * 0.2f; // strands would look like more trunks
        foreach (var (start, _, length, _) in cup.Strands(coarse ? 0 : Math.Min((int)(_r.StrandCount * cup.Size), 9), _r.StrandLength))
        {
            int blocks = (int)(length / _cell);
            for (int i = 0; i <= blocks; i++) Set(start - Vector3.UnitY * (i * _cell), i == blocks && blocks > 0 ? Tip : Leaf);
        }
        for (float y = 0; y < height; y += _cell * 0.5f)
        {
            // Two layers at full width: the lower one is the rim, and it must not stick out as a ledge.
            float t = MathF.Max(y - _cell, 0) / height, radius = cup.Radius * MathF.Sqrt(MathF.Max(1 - t * t, 0));
            Ball(center + Vector3.UnitY * y, new Vector3(radius, 0, radius), Leaf);
        }
        float under = cup.Radius - (_r.Glow > 0 && _r.GlowTips > 0 ? 0 : _cell * 1.2f); // a glowing rim shows from the side
        if (under > _cell) Ball(center, new Vector3(under, 0, under), Inside);
        FillSpots(cup);
    }

    private void FillPitcher(Cup cup)
    {
        Vector3 mouth = default;
        for (float y = 0; y <= cup.Height; y += _cell * 0.5f)
        {
            float t = y / cup.Height, radius = cup.Radius * Cup.WallRadius(t);
            mouth = (cup.Wall(t, 0, 0) + cup.Wall(t, MathF.PI, 0)) / 2;
            Ball(mouth, new Vector3(radius, 0, radius), Leaf);
        }
        FillSpots(cup);
        float lip = cup.Radius * 0.85f, throat = MathF.Max(lip - _cell * 1.1f, 0);
        Ball(mouth, new Vector3(lip, 0, lip), Petal);
        if (throat > _cell * 0.4f)
        {
            // A hole one block deep: more could not be seen anyway.
            Ball(mouth, new Vector3(throat, 0, throat), Empty);
            Ball(mouth - Vector3.UnitY * _cell, new Vector3(throat, 0, throat), Inside);
        }
        else Set(mouth, Inside);
        int steps = Math.Max((int)(cup.Radius * 2 / _cell * 2), 1);
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            Vector3 left = cup.Lid(u, -1), right = cup.Lid(u, 1);
            int across = Math.Max((int)(Vector3.Distance(left, right) / _cell * 1.5f), 1);
            for (int k = 0; k <= across; k++) Set(Vector3.Lerp(left, right, k / (float)across), i == steps ? Tip : Leaf);
        }
    }

    /// <summary>Blocks of the surface in another colour. They can't merge with it, so only a few.</summary>
    private void FillSpots(Cup cup)
    {
        if (_cell > cup.Radius * 0.34f) return;
        foreach (var (t, angle, _) in cup.Spots(Math.Min((int)(_r.SpotCount * cup.Size), 9)))
        {
            // The outermost block there: from outside straight in.
            var normal = cup.OutsideNormal(t, angle);
            var from = cup.Outside(t, angle);
            for (float d = 1.5f; d > -2; d -= 0.5f)
            {
                var (x, y, z) = Index(from + normal * (d * _cell));
                if (Get(x, y, z) is not (>= Leaf and < Leaf + Bands)) continue;
                Set(x, y, z, Spot);
                break;
            }
        }
    }

    private void FillFruit()
    {
        var stems = _skeleton.Stems.Where(s => Placement.Keep(s.Root, _kept, _r.StemCount)).ToList();
        var spots = FruitPlacement.Spots(_r, _skeleton, stems);
        // Lone blocks can't merge with anything, so berries smaller than a block are thinned out.
        int count = _r.FruitSize < _cell ? Math.Min(spots.Count, 8) : spots.Count;
        for (int f = 0; f < count; f++)
        {
            var spot = spots[f * spots.Count / count];
            if (_r.FruitShape == FruitShape.Crystal && _r.FruitPlace == FruitPlace.Stem)
            {
                // Long and thin: a row of blocks that starts at the stem.
                for (float at = 0; at <= spot.Length; at += _cell * 0.5f) Set(spot.Start + spot.Axis * at, Fruit);
                continue;
            }
            if (_r.FruitSize < _cell) { Set(spot.Middle, Fruit); continue; }
            int steps = Math.Max((int)(spot.Length / _cell * 2), 1);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, radius = spot.Width / 2 * FruitPlacement.Profile(_r.FruitShape, t);
                Ball(spot.Start + spot.Axis * (t * spot.Length), new Vector3(radius, 0, radius), Fruit);
            }
            if (_r.FruitShape == FruitShape.Eye && _r.FruitSize > _cell * 2)
                for (float at = 0.7f; at <= 1; at += 0.1f) Set(spot.Start + spot.Axis * (at * spot.Length), Pupil);
        }
    }

    private void FillTiers()
    {
        // Each tier needs two layers to read as a step.
        int count = Math.Clamp((int)(_r.Height * (0.9f - _r.BranchStart) / _cell / 2), 1, _r.ClumpCount);
        foreach (var tier in Placement.Tiers(_r, _skeleton, count))
        {
            float height = MathF.Max(tier.Apex.Y - tier.Base.Y, _cell);
            for (float y = 0; y < height; y += _cell)
            {
                float t = y / height, radius = tier.Radius * (1 - t);
                Ball(Vector3.Lerp(tier.Base, tier.Apex, t), new Vector3(radius, 0, radius), Leaf);
            }
        }
    }

    /// <summary>Fills an axis-aligned ellipsoid, and always at least the block at its centre.</summary>
    private void Ball(Vector3 center, Vector3 radius, byte material)
    {
        Set(center, material);
        var (cx, cy, cz) = Index(center);
        int rx = (int)(radius.X / _cell) + 1, ry = radius.Y > 0 ? (int)(radius.Y / _cell) + 1 : 0, rz = (int)(radius.Z / _cell) + 1;
        var inverse = new Vector3(1 / MathF.Max(radius.X, 1e-6f), radius.Y > 0 ? 1 / radius.Y : 0, 1 / MathF.Max(radius.Z, 1e-6f));
        for (int y = cy - ry; y <= cy + ry; y++)
            for (int z = cz - rz; z <= cz + rz; z++)
                for (int x = cx - rx; x <= cx + rx; x++)
                    if (((Center(x, y, z) - center) * inverse).LengthSquared() <= 1) Set(x, y, z, material);
    }

    private (int, int, int) Index(Vector3 p) =>
        ((int)MathF.Floor(p.X / _cell + 0.5f) + _nx / 2, (int)MathF.Floor(p.Y / _cell), (int)MathF.Floor(p.Z / _cell + 0.5f) + _nz / 2);

    private Vector3 Center(int x, int y, int z) => new((x - _nx / 2) * _cell, (y + 0.5f) * _cell, (z - _nz / 2) * _cell);

    private void Set(Vector3 p, byte material)
    {
        var (x, y, z) = Index(p);
        Set(x, y, z, material);
    }

    private void Set(int x, int y, int z, byte material)
    {
        if (x < 0 || y < 0 || z < 0 || x >= _nx || y >= _ny || z >= _nz) return;
        ref byte cell = ref _cells[(y * _nz + z) * _nx + x];
        if (material is Wood or WoodTop && cell >= Leaf) return; // leaves cover branches
        if (material == Leaf)
        {
            float t = ((y + 0.5f) * _cell - _foliageBottom) / MathF.Max(_foliageTop - _foliageBottom, 1e-4f);
            material += (byte)Math.Clamp((int)(t * Bands), 0, Bands - 1);
        }
        cell = material;
    }

    private byte Get(int x, int y, int z) =>
        x < 0 || y < 0 || z < 0 || x >= _nx || y >= _ny || z >= _nz ? Empty : _cells[(y * _nz + z) * _nx + x];

    // ---------------------------------------------------------------- surface

    /// <summary>Greedy meshing. Gives up and returns null as soon as the budget is exceeded.</summary>
    private PlantMesh? Surface(int budget)
    {
        var mesh = new MeshBuilder();
        Span<int> size = [_nx, _ny, _nz];
        Span<int> p = stackalloc int[3];
        for (int axis = 0; axis < 3; axis++)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            var mask = new byte[size[u] * size[v]];
            for (int side = -1; side <= 1; side += 2)
                for (int slice = 0; slice < size[axis]; slice++)
                {
                    if (axis == 1 && side < 0 && slice == 0) continue; // resting on the ground
                    for (int j = 0; j < size[v]; j++)
                        for (int i = 0; i < size[u]; i++)
                        {
                            p[axis] = slice; p[u] = i; p[v] = j;
                            byte cell = Get(p[0], p[1], p[2]);
                            p[axis] += side;
                            mask[j * size[u] + i] = cell != Empty && Get(p[0], p[1], p[2]) == Empty ? cell : Empty;
                        }
                    for (int j = 0; j < size[v]; j++)
                        for (int i = 0; i < size[u]; i++)
                        {
                            byte cell = mask[j * size[u] + i];
                            if (cell == Empty) continue;
                            int w = 1, h = 1;
                            while (i + w < size[u] && mask[j * size[u] + i + w] == cell) w++;
                            while (j + h < size[v] && RowMatches(mask, (j + h) * size[u] + i, w, cell)) h++;
                            for (int k = 0; k < h; k++) Array.Clear(mask, (j + k) * size[u] + i, w);
                            if (mesh.TriangleCount + 2 > budget) return null;
                            Quad(mesh, axis, side, slice, i, j, w, h, cell);
                        }
                }
        }
        // Bending must be linear in height: merged quads have T-junctions that would open into cracks otherwise.
        return mesh.TriangleCount == 0 ? null : mesh.Build(null, false, false, linearWind: true);
    }

    private static bool RowMatches(byte[] mask, int start, int width, byte cell)
    {
        for (int i = 0; i < width; i++) if (mask[start + i] != cell) return false;
        return true;
    }

    private void Quad(MeshBuilder mesh, int axis, int side, int slice, int i, int j, int w, int h, byte material)
    {
        var origin = new Vector3(-_nx / 2 - 0.5f, 0, -_nz / 2 - 0.5f);
        int u = (axis + 1) % 3, v = (axis + 2) % 3;
        Vector3 a = default, du = default, dv = default, normal = default;
        a[axis] = slice + (side > 0 ? 1 : 0); a[u] = i; a[v] = j;
        du[u] = w; dv[v] = h; normal[axis] = side;
        AddQuad(mesh, (origin + a) * _cell, du * _cell, dv * _cell, normal, ColorOf(material), UvOf(material));
    }

    /// <summary>du × dv points along the positive axis.</summary>
    private static void AddQuad(MeshBuilder mesh, Vector3 a, Vector3 du, Vector3 dv, Vector3 normal, Vector3 color, Vector2 uv = default)
    {
        int first = mesh.Add(a, normal, color, uv);
        mesh.Add(a + du, normal, color, uv);
        mesh.Add(a + du + dv, normal, color, uv);
        mesh.Add(a + dv, normal, color, uv);
        bool positive = normal.X + normal.Y + normal.Z > 0;
        mesh.Triangle(first, first + (positive ? 1 : 2), first + (positive ? 2 : 1));
        mesh.Triangle(first, first + (positive ? 2 : 3), first + (positive ? 3 : 2));
    }

    private static void Box(MeshBuilder mesh, Vector3 min, Vector3 max, Vector3 color, bool bottom = true, Vector2 uv = default)
    {
        var size = max - min;
        for (int axis = 0; axis < 3; axis++)
            for (int side = -1; side <= 1; side += 2)
            {
                if (!bottom && axis == 1 && side < 0) continue;
                Vector3 a = min, du = default, dv = default, normal = default;
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                if (side > 0) a[axis] = max[axis];
                du[u] = size[u]; dv[v] = size[v]; normal[axis] = side;
                AddQuad(mesh, a, du, dv, normal, color, uv);
            }
    }

    /// <summary>How much this material glows.</summary>
    private Vector2 UvOf(byte material) => _r.Glow <= 0 ? Vector2.Zero : GlowTexture.Uv(material switch
    {
        // A rim of larger blocks has more surface: dimmer, so it gives off as much light.
        Inside => _r.GlowInside * (_r.Foliage == FoliageKind.Caps ? Math.Clamp(0.12f * _r.ClumpSize / _cell, 0.3f, 1) : 1),
        Spot => _r.GlowSpots,
        Tip => _r.GlowTips * (PlantParameters.HasCurls(_r) ? Dim(_r.StemRadius * 2) : PlantParameters.HasPads(_r) ? 0.5f : 1),
        // Open pipes have nothing else that could glow.
        WoodTop => PlantParameters.IsBare(_r) && _r.Snap > 0 && _r.Bark == BarkKind.Veined ? 0.3f * _r.GlowVeins : 0,
        Fruit => _r.GlowFruit * Dim(_r.FruitSize),
        Heart => _r.GlowFlowers * MathF.Max(Dim(_r.FlowerSize * _r.HeartSize), 0.45f),
        Petal => PlantParameters.HasFlowers(_r) ? 0.25f * _r.GlowFlowers : 0,
        _ => 0,
    });

    /// <summary>The same for parts that become larger when they turn into blocks.</summary>
    private float Dim(float size) => Math.Clamp(0.6f * size / _cell, 0.25f, 0.6f);

    private Vector3 ColorOf(byte material) => material switch
    {
        Inside => Vector3.Lerp(Geo.Color(_r.HeartColor), Geo.Color(_r.GlowColor), _r.Glow > 0 ? 0.35f * _r.GlowInside : 0),
        Spot => Geo.Color(_r.FlowerColor),
        Pupil => Geo.Color(_r.FruitTipColor == "" ? _r.FruitColor : _r.FruitTipColor),
        Tip => Vector3.Lerp(Geo.Color(_r.FoliageTopColor), Geo.Color(_r.GlowColor), _r.Glow > 0 ? 0.5f * _r.GlowTips : 0),
        Wood => Geo.Color(_r.StemColor),
        WoodTop => Geo.Color(_r.StemTopColor),
        Petal => Geo.Color(_r.FlowerColor),
        Heart => Geo.Color(_r.HeartColor),
        Fruit => Geo.Color(_r.FruitColor),
        _ => Vector3.Lerp(Geo.Color(_r.FoliageColor), Geo.Color(_r.FoliageTopColor), (material - Leaf) / (Bands - 1f)),
    };
}
