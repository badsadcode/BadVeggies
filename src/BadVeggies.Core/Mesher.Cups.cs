using System.Numerics;

namespace BadVeggies.Core;

public sealed partial class Mesher
{
    /// <summary>What a level can afford. Sides decide the outline, so they go last.</summary>
    /// <param name="Rows">Rings on the outside.</param>
    /// <param name="Inner">Rings under a cap, or inside a pitcher. 0: a pitcher whose mouth is a flat, glowing disc.</param>
    private readonly record struct CupShape(int Sides, int Rows, int Inner)
    {
        /// <summary>A flat rim around that disc, so the mouth keeps its size and colour from afar.</summary>
        public bool FlatLip => Inner == 0 && Sides >= 5;
    }

    private static readonly CupShape[] CapShapes = [new(40, 8, 4), new(32, 6, 3), new(26, 5, 3), new(20, 4, 2), new(16, 4, 2), new(12, 3, 2), new(10, 3, 1), new(8, 2, 1), new(6, 2, 1), new(5, 1, 1), new(4, 1, 1)];
    /// <summary>A ball with a single row would be a cone.</summary>
    private static readonly CupShape[] BallShapes = [.. CapShapes[..^2], new(5, 2, 1), new(4, 2, 1)];
    private static readonly CupShape[] PitcherShapes = [new(32, 11, 4), new(26, 9, 3), new(20, 8, 2), new(16, 7, 2), new(12, 6, 1), new(10, 5, 1), new(8, 5, 0), new(6, 4, 0), new(5, 3, 0), new(4, 2, 0), new(3, 1, 0)];

    private void AddCups(int budget)
    {
        var cups = _skeleton.Cups;
        if (cups.Count == 0 || budget < 6) return;
        bool open = cups[0].Open;
        var shapes = open ? PitcherShapes : _r.CupHeight > 0.7f ? BallShapes : CapShapes;
        int most = _style.Flat ? 12 : _style.Pixelated ? 8 : _style.Realistic ? 40 : _outlined ? 20 : 32;
        int from = Array.FindIndex(shapes, s => s.Sides <= most);
        // Details are the first to go, and what they leave over goes into rounder shapes.
        bool leaves = open && _r.LeafCount > 0;
        int solids = (int)(budget * (_outlined ? 0.84f : leaves ? 0.62f : 0.72f));
        int best = shapes.Length - 1;
        for (int i = from; i < shapes.Length; i++) if (cups.Sum(c => Cost(Shape(i, c), open)) <= solids) { best = i; break; }
        int spent = 0;
        var built = new List<(Cup Cup, CupShape Shape)>();
        foreach (var cup in cups)
        {
            var shape = Shape(best, cup);
            // The smallest are left out, but never all of them.
            if (spent + Cost(shape, open) > (built.Count == 0 ? budget : solids)) continue;
            spent += Cost(shape, open);
            built.Add((cup, shape));
        }
        foreach (var (cup, shape) in built) if (open) AddPitcher(cup, shape); else AddCapShape(cup, shape);
        // Everything after this is flat, and an outline only works around solids.
        if (_outlined) _mesh.AddOutline(_r.Height * _r.OutlineWidth);

        int left = budget - spent;
        if (_outlined) left /= 2; // both faces
        if (leaves) left -= AddBaseRosette(left * 3 / 5);
        if (open) foreach (var (cup, shape) in built) left -= AddLid(cup, shape, left);
        if (_r.SpotCount > 0) left -= AddSpots(built, left / (_r.StrandCount > 0 && !open ? 2 : 1));
        if (open) { foreach (var (cup, shape) in built) left -= AddTeeth(cup, shape, left); return; }
        if (_r.StrandCount > 0) AddStrands(built, left);

        CupShape Shape(int i, Cup cup) => shapes[Math.Min(i + (cup.Size < 0.45f ? 3 : cup.Size < 0.7f ? 2 : 0), shapes.Length - 1)];
    }

    private static int Cost(CupShape s, bool open) => open
        ? s.Sides * (2 * s.Rows - 1 + (s.Inner > 0 ? 4 + 2 * s.Inner + 1 : s.FlatLip ? 3 : 1))
        : s.Sides * 2 * (s.Rows + s.Inner - 1);

    // ---------------------------------------------------------------- solids

    private void AddCapShape(Cup cup, CupShape shape)
    {
        var (sides, rows, inner) = shape;
        float tint = Vary(cup.Key);
        // Pale flesh, lit by its own gills.
        var inside = Vector3.Lerp(_heartColor, _glowColor, _r.Glow > 0 ? 0.35f * _r.GlowInside : 0) * tint;
        // It fades out over the last row, which is tall when there are few.
        float rimGlow = 0.55f * _r.GlowTips * MathF.Min(rows / 4f, 1);
        int previous = _mesh.Add(cup.Outside(0, 0), cup.Axis, _foliageTop * tint, SkinUv(0, 0));
        for (int k = 1; k <= rows; k++)
        {
            // Rings close up towards the rim, where the profile bends most.
            float t = MathF.Pow(k / (float)rows, 0.85f);
            bool rim = k == rows;
            previous = Ring(sides, previous, k == 1, false, a => (cup.Outside(t, a), rim ? Vector3.Normalize(cup.OutsideNormal(0.97f, a) + cup.OutsideNormal(0.8f, a)) : cup.OutsideNormal(t, a),
                Vector3.Lerp(_foliageTop, _foliageColor, t * t) * tint), (around, s) => rim && _r.GlowTips > 0 && !_style.Realistic ? Lit(rimGlow) : SkinUv(around, t));
        }
        // The underside has vertices of its own: the rim stays sharp, and the colour changes there.
        previous = -1;
        for (int k = 0; k < inner; k++)
        {
            float s = k / (float)inner;
            previous = Ring(sides, previous, false, false, a => (cup.Under(s, a), Vector3.Normalize(-cup.Axis + Out(cup, a) * -0.25f), inside * (0.95f - 0.25f * s)), (_, i) => GillUv(cup, s, i, sides));
        }
        int middle = _mesh.Add(cup.Under(1, 0), -cup.Axis, inside * 0.6f, GillUv(cup, 1, 0, sides));
        for (int s = 0; s < Columns(sides); s++) if (!Seam(s, sides)) _mesh.Triangle(previous + s, middle, previous + (s + 1) % Columns(sides));
    }

    private void AddPitcher(Cup cup, CupShape shape)
    {
        var (sides, rows, inner) = shape;
        float tint = Vary(cup.Key);
        var inside = Vector3.Lerp(_heartColor, _glowColor, _r.Glow > 0 ? 0.3f * _r.GlowInside : 0) * tint;
        int previous = _mesh.Add(cup.Outside(0, 0), -cup.Axis, _foliageColor * tint * 0.7f, SkinUv(0, 0));
        for (int k = 1; k <= rows; k++)
        {
            float t = rows == 1 ? 0.45f : rows == 2 ? (k == 1 ? 0.3f : 1) : 0.05f + 0.95f * (k - 1) / (rows - 1f);
            previous = Ring(sides, previous, k == 1, true, a => (shape.FlatLip && t == 1 ? cup.Lip(0.5f, a) : cup.Outside(t, a), cup.OutsideNormal(t, a), Vector3.Lerp(_foliageColor * 0.8f, _foliageTop, t * t * (3 - 2 * t)) * tint), (around, _) => SkinUv(around, t * 1.5f));
        }
        if (inner == 0)
        {
            // From afar the mouth is just a bright disc.
            if (shape.FlatLip)
            {
                int outer = Ring(sides, -1, false, true, a => (cup.Lip(0.5f, a), cup.Axis, _flowerColor * tint * 0.95f), (_, _) => Lit(0.3f * _r.GlowTips));
                previous = Ring(sides, outer, false, true, a => (cup.Lip(1, a), cup.Axis, _flowerColor * tint * 0.7f), (_, _) => Lit(0.15f * _r.GlowTips));
            }
            Close(previous, cup.Wall(rows == 1 ? 1 : 0.97f, 0, 0), cup.Axis, 0.8f);
            return;
        }
        for (int k = 1; k <= 2; k++)
        {
            float s = k / 2f;
            int start = k == 1 ? Ring(sides, -1, false, true, a => (cup.Lip(0, a), Vector3.Normalize(Out(cup, a) - cup.Axis * 0.4f), Rib(a, 0.75f)), (_, _) => Lit(0)) : previous;
            previous = Ring(sides, start, false, true, a => (cup.Lip(s, a), Vector3.Normalize(cup.Axis + Out(cup, a) * (k == 1 ? 0.8f : -0.7f)), Rib(a, k == 1 ? 1.1f : 0.8f)), (_, _) => Lit(0.35f * _r.GlowTips * (k == 1 ? 1 : 0.4f)));
        }
        const float level = 0.82f; // of whatever is digesting in there; below the neck it would show through the wall
        float depth = 1 - level;
        previous = Ring(sides, -1, false, true, a => (cup.Lip(1, a), -Out(cup, a), inside * 0.9f), (_, _) => Lit(0.25f * _r.GlowInside));
        for (int k = 1; k <= inner; k++)
        {
            float t = 1 - depth * k / inner, near = k / (float)inner;
            previous = Ring(sides, previous, false, true, a => (cup.Wall(t, a, 0.86f), Vector3.Normalize(cup.Axis * 0.2f - Out(cup, a)), inside * (0.9f - 0.35f * near)), (_, _) => Lit((0.25f + 0.5f * near) * _r.GlowInside));
        }
        Close(previous, cup.Wall(level, 0, 0), cup.Axis, 1);

        // Ribs on the lip: every other column is darker.
        Vector3 Rib(float a, float shade) => _flowerColor * tint * shade * ((int)MathF.Round(a / MathF.Tau * sides) % 2 == 0 ? 1.1f : 0.62f);

        void Close(int ring, Vector3 center, Vector3 facing, float light)
        {
            int first = -1;
            for (int s = 0; s < sides; s++)
            {
                int v = _mesh.Add(_mesh.Position(ring + (_style.Realistic && s > sides / 2 ? s + 1 : s)), facing, inside * 0.8f, Lit(light * 0.8f * _r.GlowInside));
                if (s == 0) first = v;
            }
            int middle = _mesh.Add(center, facing, inside, Lit(light * _r.GlowInside));
            for (int s = 0; s < sides; s++) _mesh.Triangle(first + s, first + (s + 1) % sides, middle);
        }
    }

    private static Vector3 Out(Cup cup, float a) => cup.Front * MathF.Cos(a) + Vector3.Cross(cup.Axis, cup.Front) * MathF.Sin(a);

    /// <summary>Realistic skin has a pattern that goes around twice, which needs two seams.</summary>
    private int Columns(int sides) => _style.Realistic ? sides + 2 : sides;

    /// <summary>Adds a ring of vertices and joins it to the one before.</summary>
    /// <param name="previous">First vertex of that ring, or -1 to start a new surface.</param>
    /// <param name="fan">The one before is a single point.</param>
    /// <param name="rising">Rings follow each other along the axis, not against it.</param>
    private int Ring(int sides, int previous, bool fan, bool rising, Func<float, (Vector3 At, Vector3 Normal, Vector3 Color)> point, Func<float, int, Vector2> uv)
    {
        int columns = Columns(sides), ring = -1;
        for (int s = 0; s < columns; s++)
        {
            var (at, normal, color) = point(MathF.Tau * (Corner(s) % sides) / sides);
            int half = sides / 2;
            float around = s <= half ? s / (float)half : (Corner(s) - half) / (float)(sides - half);
            int v = _mesh.Add(at, normal, color, uv(around, Corner(s)));
            if (s == 0) ring = v;
        }
        if (previous < 0) return ring;
        for (int s = 0; s < columns; s++)
        {
            if (Seam(s, sides)) continue;
            int next = (s + 1) % columns;
            int a = ring + (rising ? next : s), b = ring + (rising ? s : next);
            if (fan) { _mesh.Triangle(previous, a, b); continue; }
            int c = previous + (rising ? next : s), d = previous + (rising ? s : next);
            _mesh.Triangle(c, b, d);
            _mesh.Triangle(c, a, b);
        }
        return ring;

        int Corner(int s) => _style.Realistic && s > sides / 2 ? s - 1 : s;
    }

    /// <summary>Columns that lie on top of the next one.</summary>
    private bool Seam(int s, int sides) => _style.Realistic && (s == sides / 2 || s == sides + 1);

    private Vector2 SkinUv(float around, float down)
    {
        if (!_style.Realistic) return SolidAt;
        return new Vector2(RealisticTexture.BarkLeft + 0.002f + (RealisticTexture.BarkWidth - 0.004f) * around, down);
    }

    /// <summary>Realistic gills are painted; the others are columns that take turns glowing.</summary>
    private Vector2 GillUv(Cup cup, float s, int column, int sides)
    {
        if (!_style.Realistic) return Lit(_r.GlowInside * (0.55f + 0.45f * s) * (column % 2 == 0 ? 1 : 0.62f));
        float a = MathF.Tau * column / sides, r = 1 - s;
        return new Vector2(0.25f + 0.24f * r * MathF.Cos(a), 0.5f - 0.48f * r * MathF.Sin(a));
    }

    // ---------------------------------------------------------------- details

    /// <summary>Flat parts can be seen from both sides. Outlined meshes are single-sided, so there they get two faces.</summary>
    private void Flat(int a, int b, int c)
    {
        _mesh.Triangle(a, b, c);
        if (!_outlined) return;
        int first = _mesh.AddMirrored(a);
        _mesh.AddMirrored(b);
        _mesh.AddMirrored(c);
        _mesh.Triangle(first, first + 2, first + 1);
    }

    /// <returns>Triangles used, counting a flat one once.</returns>
    private int AddLid(Cup cup, CupShape shape, int budget)
    {
        int rows = shape.Sides >= 20 ? 5 : shape.Sides >= 12 ? 4 : shape.Sides >= 8 ? 3 : 2;
        while (rows > 1 && rows * 4 - 2 > budget) rows--;
        if (rows * 4 - 2 > budget) return 0;
        float tint = Vary(cup.Key ^ 0x11D);
        int previous = -1;
        for (int k = 0; k <= rows; k++)
        {
            float u = k / (float)rows;
            bool tip = k == rows;
            int first = -1;
            for (int side = -1; side <= 1; side++)
            {
                if (tip && side != 0) continue;
                var along = cup.Lid(MathF.Min(u + 0.02f, 1), side * 0.5f) - cup.Lid(MathF.Max(u - 0.02f, 0), side * 0.5f);
                var across = cup.Lid(MathF.Min(u, 0.9f), side * 0.5f + 0.1f) - cup.Lid(MathF.Min(u, 0.9f), side * 0.5f - 0.1f);
                var normal = Geo.SafeNormalize(Vector3.Cross(along, across), cup.Axis);
                if (Vector3.Dot(normal, cup.Axis - cup.Front) < 0) normal = -normal;
                int v = _mesh.Add(cup.Lid(u, side), normal, Vector3.Lerp(_foliageTop * 0.8f, _flowerColor, u * u * 0.8f) * tint * (side == 0 ? 1.1f : 0.9f), Lit(_r.GlowTips * (tip ? 1 : 0.6f * u * u * MathF.Abs(side))), 0.05f);
                if (first < 0) first = v;
            }
            if (previous >= 0)
                for (int h = 0; h < 2; h++)
                {
                    if (tip) { Flat(previous + h, previous + h + 1, first); continue; }
                    Flat(previous + h, previous + h + 1, first + h + 1);
                    Flat(previous + h, first + h + 1, first + h);
                }
            previous = first;
        }
        return rows * 4 - 2;
    }

    /// <summary>One spike each, all around the mouth but thinning out at the hinge.</summary>
    private int AddTeeth(Cup cup, CupShape shape, int budget)
    {
        int count = Math.Min(_r.ToothCount, budget);
        if (shape.Inner == 0 || count < 3) return 0;
        var bone = Vector3.Lerp(_heartColor, Vector3.One, 0.45f);
        for (int i = 0; i < count; i++)
        {
            var rng = new Rng(Rng.Key(cup.Key, 7300 + i));
            float a = (MathF.Tau - 1.1f) * ((i + 0.5f) / count - 0.5f), half = 0.4f * (MathF.Tau - 1.1f) / count;
            float length = cup.Radius * rng.Range(0.2f, 0.34f) * (0.7f + 0.3f * MathF.Cos(a / 2));
            var root = (cup.Lip(0.55f, a - half) + cup.Lip(0.55f, a + half)) / 2;
            var tip = root + Geo.SafeNormalize(cup.Axis * 0.75f - Out(cup, a), cup.Axis) * length;
            var normal = Vector3.Normalize(cup.Axis + Out(cup, a) * 0.6f);
            int first = _mesh.Add(cup.Lip(0.55f, a - half), normal, bone * 0.7f, Lit(0));
            _mesh.Add(cup.Lip(0.55f, a + half), normal, bone * 0.7f, Lit(0));
            _mesh.Add(tip, normal, bone, Lit(0.5f * _r.GlowTips));
            Flat(first, first + 1, first + 2);
        }
        return count;
    }

    /// <summary>Low warts that lie on the surface. They fade out level by level, before the outline does.</summary>
    private int AddSpots(List<(Cup Cup, CupShape Shape)> cups, int budget)
    {
        int used = 0;
        // If they don't all fit, every cup gives up some.
        float share = MathF.Min(budget / (7f * MathF.Max(cups.Where(c => c.Shape.Sides >= 8).Sum(c => _r.SpotCount * c.Cup.Size * c.Cup.Size), 1)), 1);
        foreach (var (cup, shape) in cups)
        {
            if (shape.Sides < 8) continue;
            int corners = shape.Sides >= 24 && !_style.Flat ? 7 : 5, wanted = Math.Max((int)(_r.SpotCount * cup.Size * cup.Size * share), 3);
            // Above the flat faces of the round thing it sits on.
            float lift = cup.Radius * (0.012f + 1 - MathF.Cos(MathF.PI / shape.Sides) + (cup.Open ? 0.01f : 0.012f * 8 / shape.Rows));
            foreach (var (t, angle, size) in cup.Spots(wanted))
            {
                if (used + corners > budget) return used;
                var normal = cup.OutsideNormal(t, angle);
                var at = cup.Outside(t, angle) + normal * lift;
                var (n, b) = Geo.Frame(normal);
                var color = _flowerColor * Vary(Rng.Key(cup.Key, (int)(angle * 100)));
                int middle = _mesh.Add(at + normal * size * 0.28f, normal, color, Lit(_r.GlowSpots)), first = -1;
                for (int i = 0; i < corners; i++)
                {
                    float a = MathF.Tau * i / corners;
                    var o = n * MathF.Cos(a) + b * MathF.Sin(a);
                    // Follows the curve, half sunk in, so no edge ever floats.
                    int v = _mesh.Add(at + o * size - normal * (size * size / cup.Radius * 0.7f + lift * 0.6f), Vector3.Normalize(normal + o * 0.6f), color * 0.7f, Lit(0.35f * _r.GlowSpots));
                    if (i == 0) first = v;
                }
                // Solid enough to be seen from outside only.
                for (int i = 0; i < corners; i++) _mesh.Triangle(first + i, first + (i + 1) % corners, middle);
                used += corners;
            }
        }
        return used;
    }

    private void AddStrands(List<(Cup Cup, CupShape Shape)> cups, int budget)
    {
        // Bends first, then number.
        var wanted = cups.Select(c => (c.Cup, Count: Math.Max((int)(_r.StrandCount * c.Cup.Size), 3))).ToList();
        int total = wanted.Sum(w => w.Count), segments = Math.Clamp((budget / total + 1) / 2, 1, 4);
        float share = MathF.Min(budget / (float)(total * (2 * segments - 1)), 1), widen = MathF.Min(1 / MathF.Sqrt(MathF.Max(share, 0.05f)), 2.5f);
        foreach (var (cup, count) in wanted)
        {
            int kept = (int)(count * share);
            if (kept == 0) continue;
            foreach (var (start, outward, length, key) in cup.Strands(kept, _r.StrandLength))
            {
                if (length < cup.Radius * 0.08f) continue;
                var rng = new Rng(key ^ 0x57A);
                // Each faces its own way, so from no side are all of them edge-on.
                float turn = rng.Range(0, MathF.PI), half = cup.Radius * 0.017f * widen;
                var across = Vector3.Cross(Vector3.UnitY, outward);
                var side = Geo.SafeNormalize(across * MathF.Cos(turn) + outward * MathF.Sin(turn), Vector3.UnitX);
                var normal = Vector3.Normalize(Vector3.Cross(side, Vector3.UnitY) + Vector3.UnitY * 0.4f);
                float sway = rng.Signed() * 0.12f;
                int previous = -1;
                for (int k = 0; k <= segments; k++)
                {
                    float t = k / (float)segments;
                    var p = start - Vector3.UnitY * (length * t) + (outward * 0.1f + across * sway) * (length * t * t);
                    var color = Vector3.Lerp(_foliageColor, Vector3.Lerp(_heartColor, _glowColor, _r.Glow > 0 ? 0.5f : 0), t);
                    var uv = Lit(_r.GlowTips * (0.12f + 0.88f * t * t));
                    float flutter = 0.25f + 0.75f * t;
                    int v = k == segments ? _mesh.Add(p, normal, color, uv, flutter) : _mesh.Add(p - side * half * (1 - 0.4f * t), normal, color, uv, flutter);
                    if (k < segments) _mesh.Add(p + side * half * (1 - 0.4f * t), normal, color, uv, flutter);
                    if (previous >= 0)
                    {
                        if (k == segments) Flat(previous, previous + 1, v);
                        else { Flat(previous, previous + 1, v + 1); Flat(previous, v + 1, v); }
                    }
                    previous = v;
                }
            }
        }
    }

    /// <summary>The leaves a pitcher stands in.</summary>
    private int AddBaseRosette(int budget)
    {
        (int Segments, bool Folded)[] shapes = _style.Chunky ? [(3, true), (2, true), (2, false)] : [(5, true), (4, true), (3, true), (2, true), (2, false)];
        int wanted = Math.Max(3, _style.Chunky ? _r.LeafCount * 3 / 5 : _r.LeafCount);
        var (segments, folded) = shapes.FirstOrDefault(s => Cost(s) * wanted <= budget, shapes[^1]);
        int each = Cost((segments, folded)), count = Math.Min(wanted, budget / each), before = _mesh.TriangleCount;
        if (count == 0) return 0;
        float half = MathF.Min(_r.LeafSize * _r.FrondWidth * MathF.Min(MathF.Sqrt(_r.LeafCount / (float)count), 2), _r.LeafSize * 0.9f) / 2;
        foreach (var (points, order, tint) in Placement.Fronds(_r, Placement.Ground(_r), count)) AddFrond(points, half, segments, folded, false, (1.08f - 0.4f * order) * tint);
        return (_mesh.TriangleCount - before) / (_outlined ? 2 : 1);

        static int Cost((int Segments, bool Folded) s) => s.Segments * (s.Folded ? 4 : 2);
    }
}
