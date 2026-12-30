using System.Numerics;

namespace BadVeggies.Core;

public sealed partial class Mesher
{
    /// <summary>Triangles put aside for fruit. Where the fruit is the plant (a pumpkin, a carrot), it gets more.</summary>
    private int FruitBudget()
    {
        if (_r.FruitSize <= 0) return 0;
        // Shards make the outline, the body between them can be crude.
        if (_r.FruitShape == FruitShape.Crystal) return (int)(_budget * 0.45f);
        float share = _r.FruitPlace switch
        {
            FruitPlace.Crown => _budget < 400 ? 0.13f : 0.2f,
            FruitPlace.Stem => 0.35f,
            FruitPlace.Tip => _r.StemForm == StemForm.Ribbon ? 0.6f : 0.4f,
            _ => 0.3f,
        };
        return (int)(_budget * share);
    }

    /// <summary>Closed solids without cutouts, so fruit adds hardly any overdraw. The budget decides roundness first, then number.</summary>
    private void AddFruits(List<Stem> kept, int budget)
    {
        var spots = FruitPlacement.Spots(_r, _skeleton, kept, _crown);
        if (spots.Count == 0 || budget < 6) return;
        // A blueberry on a bush is a few pixels wide: more than 8 triangles are never seen.
        float share = _r.FruitSize * MathF.Max(_r.FruitLength, 1) / Plant.Extent(_skeleton.Bounds(_r));
        bool cluster = _r.FruitShape == FruitShape.Cluster;
        if (_r.FruitShape == FruitShape.Crystal)
        {
            int edges = Math.Clamp(budget / (3 * spots.Count), 3, _style.Chunky || _style.Pixelated ? 5 : 6), many = Math.Min(budget / (3 * edges), spots.Count);
            float swell = MathF.Min(MathF.Sqrt(spots.Count / (float)Math.Max(many, 1)), 1.8f);
            Each(spots.OrderByDescending(s => s.Width).Take(many), s => AddCrystal(s with { Width = s.Width * swell }, edges));
            return;
        }
        (int Sides, int Rings)[] shapes = [(14, 6), (12, 5), (10, 4), (8, 4), (8, 3), (6, 3), (6, 2), (5, 2), (4, 1), (3, 1)];
        int finest = share > 0.2f ? 0 : share > 0.1f ? 2 : share > 0.05f ? 4 : share > 0.025f ? 6 : 8;
        int balls = cluster ? BallCount(share) : 0;
        int caps = _r.FruitCap != 0 && share > 0.015f ? 4 : 0;

        // Balls first, then roundness, then the cap, and only then fewer fruits.
        if (balls > 0 && Room(8 * balls + caps * 2)) { Each(spots, s => { AddCluster(s, balls); AddCap(s, caps); }); return; }
        foreach (int cap in caps > 0 ? [caps, 0] : new[] { 0 })
            for (int i = finest; i < shapes.Length; i++)
            {
                var (sides, rings) = shapes[i];
                if (sides > _style.MaxSides + 4 || _style.Flat && sides > 6 || !Room(2 * sides * rings + cap * 2)) continue;
                Each(spots, s => { AddFruit(s, sides, rings); AddCap(s, cap); });
                return;
            }
        // Bigger, so the plant keeps its colour from afar.
        int count = Math.Min(budget / 6, spots.Count);
        float grow = MathF.Min(MathF.Sqrt(spots.Count / (float)count), _r.FruitPlace is FruitPlace.Ground or FruitPlace.Root ? 1 : 1.8f);
        Each(Enumerable.Range(0, count).Select(i => spots[i * spots.Count / count]), s =>
            AddFruit(s with { Start = s.Middle - s.Axis * (s.Length * grow / 2), Width = s.Width * grow, Length = s.Length * grow }, 3, 1));

        bool Room(int each) => each * spots.Count <= budget;
        void Each(IEnumerable<FruitSpot> spots, Action<FruitSpot> add)
        {
            var all = spots.ToList();
            var ranks = new float[all.Count];
            int rank = 0;
            foreach (int i in Enumerable.Range(0, all.Count).OrderBy(i => all[i].Middle.Y)) ranks[i] = ++rank / (float)all.Count;
            for (int i = 0; i < all.Count; i++) { _mesh.Fruit = ranks[i]; add(all[i]); }
            _mesh.Fruit = 0;
        }
        static int BallCount(float share) => share > 0.12f ? 26 : share > 0.06f ? 16 : 9;
    }

    /// <summary>One whole fruit by itself, its middle at the origin and its stalk up. Roots come with a tuft of green to pull them by.</summary>
    /// <returns>Null for plants without fruit, and for blocks, which are too coarse to tell fruit from leaf.</returns>
    public static PlantMesh? BuildFruit(PlantRecipe recipe)
    {
        if (!PlantParameters.HasFruit(recipe) || recipe.Style == PlantStyle.Voxel) return null;
        var r = recipe.Clone();
        if (r.FruitPlace == FruitPlace.Root && r.FruitCap == 0) r.FruitCap = -Math.Clamp(r.FruitLength, 1.2f, 2.5f);
        var m = new Mesher(r, new Skeleton(), MinimumBudget) { _doubleSided = r.FruitCap != 0 };
        float length = r.FruitSize * r.FruitLength;
        var spot = new FruitSpot(Vector3.UnitY * (length / 2), -Vector3.UnitY, r.FruitSize, length, 1, 1);
        if (r.FruitShape == FruitShape.Cluster) m.AddCluster(spot, 16);
        else if (r.FruitShape == FruitShape.Crystal) m.AddCrystal(spot, 6);
        else m.AddFruit(spot, m._style.Flat ? 6 : Math.Min(10, m._style.MaxSides + 4), r.FruitLength > 2 ? 5 : 4);
        m.AddCap(spot, r.FruitCap != 0 ? 4 : 0);
        return Chopper.Still(m._mesh.Build(null, m._doubleSided, m._style.Flat)) with { GlowMap = r.GlowFruit > 0 ? GlowTexture.Draw(r) : null, Glow = r.Glow };
    }

    private void AddFruit(FruitSpot spot, int sides, int rings)
    {
        var (start, axis, width, length, shown, key) = spot;
        var (n, b) = Geo.Frame(axis);
        float turn = new Rng(key ^ 0x7A).Range(0, MathF.Tau), half = width / 2, brightness = Vary(key);
        // What is buried isn't built, apart from a little in case the ground isn't flat.
        float end = shown >= 1 ? 1 : MathF.Min(shown + 0.12f, 1);
        bool whole = end >= 1;
        // Apples and pumpkins sink in at the stalk.
        float dimple = _r.FruitShape == FruitShape.Round && rings > 2 ? 0.1f * length : 0;
        var shape = _r.FruitShape == FruitShape.Cluster ? FruitShape.Cone : _r.FruitShape;
        int top = _mesh.Add(start + axis * dimple, -axis, Tint(0) * (dimple > 0 ? 0.6f : 0.9f), Light(0), 0.1f);
        int previous = -1;
        for (int k = 1; k <= rings; k++)
        {
            float t = end * (0.5f - 0.5f * MathF.Cos(MathF.PI * k / (rings + (whole ? 1 : 0.7f))));
            float r = FruitPlacement.Profile(shape, t) * half;
            float slope = (FruitPlacement.Profile(shape, MathF.Min(t + 0.03f, 1)) - FruitPlacement.Profile(shape, MathF.Max(t - 0.03f, 0))) * half / (0.06f * length);
            int ring = -1;
            for (int s = 0; s < sides; s++)
            {
                float a = turn + MathF.Tau * s / sides;
                bool groove = _r.FruitRibs > 0 && s % 2 == 1;
                var o = n * MathF.Cos(a) + b * MathF.Sin(a);
                int v = _mesh.Add(start + axis * (t * length) + o * (r * (groove ? 1 - 0.14f * _r.FruitRibs : 1)), Geo.SafeNormalize(o - axis * slope, o),
                    Tint(t) * (groove ? 1 - 0.55f * _r.FruitRibs : 1), Light(t), 0.1f);
                if (s == 0) ring = v;
            }
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                if (k == 1) { _mesh.Triangle(top, ring + next, ring + s); continue; }
                _mesh.Triangle(previous + s, previous + next, ring + next);
                _mesh.Triangle(previous + s, ring + next, ring + s);
            }
            previous = ring;
        }
        if (_r.FruitShape == FruitShape.Eye && rings > 1)
        {
            // The same ring once more in the pupil's colour: a sharp edge for no more triangles.
            int pupil = -1;
            for (int s = 0; s < sides; s++)
            {
                int v = _mesh.Add(_mesh.Position(previous + s), axis, _fruitTip * brightness, Lit(0), 0.1f);
                if (s == 0) pupil = v;
            }
            previous = pupil;
        }
        int bottom = _mesh.Add(start + axis * (length * end), axis, Tint(1) * 0.85f, _r.FruitShape == FruitShape.Eye && rings > 1 ? Lit(0) : Light(1), 0.1f);
        for (int s = 0; s < sides; s++) _mesh.Triangle(previous + s, previous + (s + 1) % sides, bottom);

        // Thin skin with a light inside: brightest away from the stalk.
        Vector2 Light(float t) => Lit(_r.GlowFruit * (0.08f + 0.92f * t * t));
        Vector3 Tint(float t) => _r.FruitShape == FruitShape.Eye ? (t >= 1 && rings > 1 ? _fruitTip : _fruitColor) * brightness : Vector3.Lerp(_fruitColor, _fruitTip, t * t * (3 - 2 * t)) * brightness;
    }

    /// <summary>Flat faces in every style, or it would look like a carrot. Open at the foot, which is inside something.</summary>
    private void AddCrystal(FruitSpot spot, int edges)
    {
        const float shoulder = 0.62f;
        var (n, b) = Geo.Frame(spot.Axis);
        var rng = new Rng(spot.Key ^ 0xC2);
        float turn = rng.Range(0, MathF.Tau), brightness = Vary(spot.Key);
        // The point is off centre, like in real ones.
        var tip = spot.Start + spot.Axis * spot.Length + (n * rng.Signed() + b * rng.Signed()) * (spot.Width * 0.18f);
        for (int s = 0; s < edges; s++)
        {
            Vector3 foot = Corner(s, 0), nextFoot = Corner(s + 1, 0), top = Corner(s, shoulder), nextTop = Corner(s + 1, shoulder);
            float shade = brightness * rng.Range(0.72f, 1.12f); // facets catch light differently
            Face(foot, nextFoot, nextTop, top, shade, 0);
            Face(top, nextTop, tip, null, shade * 1.1f, shoulder);
        }

        Vector3 Corner(int s, float t)
        {
            float a = turn + MathF.Tau * (s % edges) / edges, r = spot.Width / 2 * FruitPlacement.Profile(FruitShape.Crystal, t);
            return spot.Start + spot.Axis * (t * spot.Length) + (n * MathF.Cos(a) + b * MathF.Sin(a)) * r;
        }

        void Face(Vector3 a, Vector3 c, Vector3 d, Vector3? e, float shade, float from)
        {
            var normal = Geo.SafeNormalize(Vector3.Cross(c - a, d - a), spot.Axis);
            int first = Add(a, from);
            Add(c, from);
            Add(d, e is null ? 1 : shoulder);
            _mesh.Triangle(first, first + 1, first + 2);
            if (e is not { } last) return;
            Add(last, shoulder);
            _mesh.Triangle(first, first + 2, first + 3);

            int Add(Vector3 p, float t) => _mesh.Add(p, normal, Vector3.Lerp(_fruitColor, _fruitTip, t) * shade, Lit(_r.GlowFruit * (0.15f + 0.85f * t * t)), 0);
        }
    }

    /// <summary>Grapes, currants, elderberries: small balls in a cone, widest at the stalk.</summary>
    private void AddCluster(FruitSpot spot, int balls)
    {
        var (n, b) = Geo.Frame(spot.Axis);
        var rng = new Rng(spot.Key ^ 0xBA11);
        float radius = MathF.Cbrt(spot.Width * spot.Width * spot.Length / balls) * 0.42f;
        for (int i = 0; i < balls; i++)
        {
            float t = (i + 0.5f) / balls;
            t = 1 - MathF.Pow(1 - t, 0.6f); // more near the wide end
            float a = i * 2.39996323f, r = MathF.Max(spot.Width / 2 - radius, 0) * FruitPlacement.Profile(FruitShape.Cone, t) * (balls > 12 && i % 4 == 0 ? 0.4f : 1);
            var center = spot.Start + spot.Axis * (radius + t * (spot.Length - 2 * radius)) + (n * MathF.Cos(a) + b * MathF.Sin(a)) * r;
            var color = Vector3.Lerp(_fruitColor, _fruitTip, t) * Vary(spot.Key) * rng.Range(0.8f, 1.12f);
            int first = -1;
            foreach (var p in Icosphere.Crude.Points)
            {
                int v = _mesh.Add(center + p * radius, p, color * (0.85f + 0.15f * p.Y), Lit(_r.GlowFruit), 0.1f);
                if (first < 0) first = v;
            }
            for (int k = 0; k < Icosphere.Crude.Indices.Length; k += 3)
                _mesh.Triangle(first + Icosphere.Crude.Indices[k], first + Icosphere.Crude.Indices[k + 1], first + Icosphere.Crude.Indices[k + 2]);
        }
    }

    /// <summary>The green star on a tomato, the husk of a corn cob, the tuft of a pineapple.</summary>
    private void AddCap(FruitSpot spot, int leaves)
    {
        if (leaves == 0) return;
        var (n, b) = Geo.Frame(spot.Axis);
        float size = MathF.Abs(_r.FruitCap) * spot.Width, turn = new Rng(spot.Key ^ 0xCA9).Range(0, MathF.Tau);
        bool up = _r.FruitCap < 0;
        for (int i = 0; i < leaves; i++)
        {
            float a = turn + MathF.Tau * i / leaves;
            var o = n * MathF.Cos(a) + b * MathF.Sin(a);
            // Long caps have to clear the fruit's shoulder before they follow it down.
            var dir = Vector3.Normalize(up ? o * 0.45f - spot.Axis : o + spot.Axis * MathF.Min(size / spot.Width - 0.35f, 1.6f));
            var from = up ? spot.Start : spot.Start - spot.Axis * (spot.Width * 0.06f) + o * (MathF.Max(size - spot.Width * 0.6f, 0) > 0 ? spot.Width * 0.22f : 0);
            var color = _foliageTop * Vary(spot.Key ^ (ulong)i) * 0.85f;
            AddLeaf(from, dir, size, size * 0.24f, color * 0.75f, color, 0, 0.1f);
        }
    }
}
