using Godot;

namespace BadVeggies.World;

/// <summary>
/// Stones and boulders in the rivers and round their springs, all placed once at the start. river.gdshader draws the foam
/// they make, so it is told about the nearest ones.
/// </summary>
public sealed class RiverStones
{
    public const float Cell = 64, Range = 420;
    private const int Told = 32; // as in river_rocks.gdshaderinc
    private const float Foams = 120;

    /// <param name="Water">Height of the water round it.</param>
    public sealed record Stone(Species Rock, Transform3D At, float Water)
    {
        private float[]? _rim;
        private Vector2 _middle;
        /// <summary>Metres from <see cref="Middle"/> to where it comes out of the water, in eight directions. All 0 if it doesn't.</summary>
        public float[] Rim => _rim ??= Cut();
        public Vector2 Middle => Rim is null ? default : _middle; // the rim has to be cut first

        private float[] Cut()
        {
            var faces = Rocks.Body(Rock).Faces;
            var cuts = new List<(Vector2 A, Vector2 B)>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3[] p = [At * faces[i], At * faces[i + 1], At * faces[i + 2]];
                var ends = new List<Vector2>();
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = p[e], b = p[(e + 1) % 3];
                    if (a.Y > Water == b.Y > Water) continue;
                    var c = a.Lerp(b, (Water - a.Y) / (b.Y - a.Y));
                    ends.Add(new Vector2(c.X, c.Z));
                }
                if (ends.Count == 2) cuts.Add((ends[0], ends[1]));
            }
            var rim = new float[8];
            if (cuts.Count < 3) return rim;
            _middle = cuts.Aggregate(Vector2.Zero, (sum, c) => sum + c.A) / cuts.Count;
            for (int k = 0; k < 8; k++)
            {
                var way = Vector2.FromAngle(k * MathF.Tau / 8);
                foreach (var (a, b) in cuts)
                {
                    float sideA = way.Cross(a - _middle), sideB = way.Cross(b - _middle);
                    if (sideA > 0 == sideB > 0) continue;
                    rim[k] = Math.Max(rim[k], way.Dot(a.Lerp(b, sideA / (sideA - sideB)) - _middle));
                }
            }
            return rim;
        }
    }

    private readonly ILookup<(int, int), Stone> _cells;
    private readonly Vector4[] _rocks = new Vector4[Told], _rimA = new Vector4[Told], _rimB = new Vector4[Told];
    private Vector3 _toldAt = Vector3.Inf;

    public RiverStones(Island island, uint seed, float quality)
    {
        Species[] small = Rocks.Load("river_stone", quality, Range), large = Rocks.Load("shore_boulder", quality, Range);
        Species[] mossy = [.. Rocks.Load("mossy_stone", quality, Range), .. Rocks.Load("mossy_boulder", quality, Range)];
        var all = new List<Stone>();
        int river = 0;
        foreach (var bends in island.Waterways.Courses)
        {
            river++;
            var spring = bends[0];
            var down = new Vector2(bends[Math.Min(4, bends.Count - 1)].X - spring.X, bends[Math.Min(4, bends.Count - 1)].Z - spring.Z).Normalized();
            // Water comes out between boulders, and leaves them on the open side.
            for (int k = 0; k < 9; k++)
            {
                float turn = Lerp(-2.35f, 2.35f, (k + Random(k, 1) * 0.7f) / 9), away = 2 + Random(k, 2) * 1.3f, back = Math.Clamp(MathF.Cos(turn), 0, 1);
                var way = -down.Rotated(turn);
                Put(mossy, spring.X + way.X * away, spring.Z + way.Y * away, Lerp(0.3f, 0.75f, Random(k, 3)) + back * 0.55f, spring.Level, k);
            }
            float quiet = 0; // steps until the next one may come
            for (int k = 2; k + 1 < bends.Count; k++)
            {
                Waterways.Bend a = bends[k], b = bends[k + 1];
                float width = a.Plus + a.Minus, rapid = Noise.Smooth(0.9f, 2.4f, a.Speed), patch = Noise.Smooth(0.02f, 0.25f, Noise.Fbm(a.Along / 40, river, seed + 903, 2));
                float expected = a.Shown < 2 ? 1.1f : Math.Min((0.06f + 0.35f * patch + 0.55f * rapid) * width / 7, 2.2f);
                for (quiet += expected; quiet > 1; quiet--)
                {
                    int n = k * 8 + (int)quiet;
                    float t = Random(n, 4), u = Random(n, 5) * 2 - 1, size = Random(n, 6);
                    var line = new Vector2(b.X - a.X, b.Z - a.Z);
                    if (line.Length() < 0.1f) break;
                    var side = new Vector2(-line.Y, line.X).Normalized();
                    // Along a trickle they lie beside it, in a river anywhere and also on its banks.
                    float across = a.Shown < 2 ? MathF.Sign(u) * (a.Shown * 0.8f + Math.Abs(u) * 1.3f) : u * 1.12f * (u > 0 ? a.Plus : a.Minus);
                    float x = a.X + line.X * t + side.X * across, z = a.Z + line.Y * t + side.Y * across;
                    bool big = a.Shown > 2.5f && Random(n, 7) < 0.3f + 0.2f * rapid;
                    Put(big ? large : Random(n, 8) < 0.7f ? small : mossy, x, z, a.Shown < 2 ? Lerp(0.18f, 0.5f, size * size) : Lerp(0.12f, big ? 0.95f : 0.45f, size * size), a.Level + (b.Level - a.Level) * t, n);
                }
            }
        }
        Count = all.Count;
        _cells = all.ToLookup(s => Key(s.At.Origin.X, s.At.Origin.Z));

        float Random(int k, uint what) => Noise.Random(k, river, seed + 910 + what);

        // Made just large enough to stick out so far.
        void Put(Species[] kinds, float x, float z, float out_, float water, int k)
        {
            float h = island.HeightAt(x, z), depth = Math.Max(water - h, 0);
            if (h < 0.4f || depth > 1.6f || island.Waterways.LevelAt(x, z) <= Waterways.None) return;
            var rock = kinds[(int)(Random(k, 9) * 97) % kinds.Length];
            float scale = Math.Clamp((depth + out_) / rock.Height, 0.3f, Species.LargestScale), radius = rock.Width * scale / 2;
            if (rock.Height * scale < depth * 0.6f) return;
            for (int i = Math.Max(all.Count - 14, 0); i < all.Count; i++)
                if (new Vector2(all[i].At.Origin.X - x, all[i].At.Origin.Z - z).Length() < (radius + all[i].Rock.Width * all[i].At.Basis.Column1.Length() / 2) * 0.8f) return;
            all.Add(new Stone(rock, new Transform3D(new Basis(Vector3.Up, Random(k, 10) * MathF.Tau).Scaled(Vector3.One * scale), new Vector3(x, h - 0.03f, z)), Math.Max(water, island.Waterways.LevelAt(x, z))));
        }
    }

    public int Count { get; }

    public CellContent? Grow(int cx, int cz)
    {
        if (!_cells.Contains((cx, cz))) return null;
        var sorter = new Planting.Sorter();
        foreach (var s in _cells[(cx, cz)]) sorter.Add(s.Rock, s.At);
        return sorter.Finish(3);
    }

    public IEnumerable<Stone> Around(float x, float z, float reach)
    {
        var (left, top) = Key(x - reach, z - reach);
        var (right, bottom) = Key(x + reach, z + reach);
        for (int j = top; j <= bottom; j++)
            for (int i = left; i <= right; i++)
                foreach (var s in _cells[(i, j)])
                    if (new Vector2(s.At.Origin.X - x, s.At.Origin.Z - z).LengthSquared() < reach * reach) yield return s;
    }

    /// <summary>Tells the water where the stones nearest to somebody stand.</summary>
    public void Tell(ShaderMaterial water, Vector3 viewer)
    {
        if (viewer.DistanceSquaredTo(_toldAt) < 4) return;
        _toldAt = viewer;
        int count = 0;
        foreach (var s in Around(viewer.X, viewer.Z, Foams).OrderBy(s => s.At.Origin.DistanceSquaredTo(viewer)))
        {
            float mean = s.Rim.Average();
            if (mean < 0.05f) continue;
            _rocks[count] = new Vector4(s.Middle.X, s.Middle.Y, mean, 1 - Noise.Smooth(Foams * 0.7f, Foams, s.At.Origin.DistanceTo(viewer)));
            _rimA[count] = new Vector4(s.Rim[0], s.Rim[1], s.Rim[2], s.Rim[3]);
            _rimB[count] = new Vector4(s.Rim[4], s.Rim[5], s.Rim[6], s.Rim[7]);
            if (++count == Told) break;
        }
        // The last ones fade, so that nothing pops when others take their place.
        if (count == Told) for (int i = Told - 6; i < Told; i++) _rocks[i].W *= (Told - i) / 7f;
        water.SetShaderParameter("river_rocks", _rocks);
        water.SetShaderParameter("river_rims_a", _rimA);
        water.SetShaderParameter("river_rims_b", _rimB);
        water.SetShaderParameter("river_rock_count", count);
    }

    /// <summary>"-- --rivers list" says how the rivers turned out, with places to look at for "--at".</summary>
    public void Describe(Island island)
    {
        int n = 0;
        foreach (var c in island.Waterways.Courses)
        {
            var wide = c.Where(b => b.Along > 320 && b.Along < c[^1].Along - 60).ToList();
            string widths = wide.Count == 0 ? "a brook" : $"{wide.Min(b => b.Plus + b.Minus):0.0} to {wide.Max(b => b.Plus + b.Minus):0.0} m wide, banks differ by up to {wide.Max(b => Math.Abs(b.Plus - b.Minus)):0.0} m";
            GD.Print($"river {n++}: {c[^1].Along:0} m, falls {c[0].Level - c[^1].Level:0} m, {widths}; from {From(c, 0)}{(c.Count > 60 ? $"; at 200 m {From(c, 45)}" : "")}{(wide.Count > 0 ? $"; widest {From(c, c.ToList().IndexOf(wide.MaxBy(b => b.Half)))}; fastest {From(c, c.ToList().IndexOf(wide.MaxBy(b => b.Speed)))}" : "")}");
        }
        int dry = 0, all = 0;
        foreach (var b in island.Waterways.Courses.SelectMany(c => c)) { all++; if (island.WaterAt(b.X, b.Z) < island.HeightAt(b.X, b.Z)) dry++; }
        var gaps = island.Waterways.Courses.SelectMany(c => c).Where(b => island.WaterAt(b.X, b.Z) < island.HeightAt(b.X, b.Z)).ToList();
        GD.Print($"{dry} of {all} places on their lines are dry, {gaps.Count(b => b.Bars > 0)} of them on gravel bars, {gaps.Count(b => island.HeightAt(b.X, b.Z) < 0.4f)} where the sea begins; others: {string.Join(" ", gaps.Where(b => b.Bars <= 0 && island.HeightAt(b.X, b.Z) >= 0.4f).Select(b => System.FormattableString.Invariant($"{b.X:0},{b.Z:0}:{island.HeightAt(b.X, b.Z) - island.WaterAt(b.X, b.Z):0.00}")))}");

        // And the stones with the best foam.
        var foamy = _cells.SelectMany(c => c).Select(s => (Stone: s, Speed: new Vector2(island.CurrentAt(s.Middle.X, s.Middle.Y).X, island.CurrentAt(s.Middle.X, s.Middle.Y).Z), Size: s.Rim.Average())).Where(s => s.Size > 0.35f && s.Speed.Length() is > 0.5f and < 3).OrderBy(s => Noise.Random((int)s.Stone.Middle.X, (int)s.Stone.Middle.Y, 5)).Take(6);
        foreach (var (s, speed, size) in foamy)
        {
            var eye = s.Middle + speed.Normalized().Rotated(0.9f) * 5.5f;
            GD.Print(System.FormattableString.Invariant($"stone {size:0.0} m in {speed.Length():0.0} m/s: {eye.X:0.0},{eye.Y:0.0},2.6,{Mathf.RadToDeg(MathF.Atan2(eye.X - s.Middle.X, eye.Y - s.Middle.Y)):0},-26,14.5"));
        }

        // A camera a little downstream, looking up it.
        static string From(IReadOnlyList<Waterways.Bend> c, int k)
        {
            Waterways.Bend at = c[k], to = c[Math.Min(k + 4, c.Count - 1)];
            var way = new Vector2(to.X - at.X, to.Z - at.Z).Normalized();
            var eye = new Vector2(at.X, at.Z) + way * (7 + at.Half) + new Vector2(-way.Y, way.X) * (at.Shown < 2 ? 2.5f : at.Plus * 0.8f);
            var look = new Vector2(at.X, at.Z) - eye;
            return System.FormattableString.Invariant($"{eye.X:0.0},{eye.Y:0.0},2.6,{Mathf.RadToDeg(MathF.Atan2(-look.X, -look.Y)):0},-16,14.5");
        }
    }

    private static (int, int) Key(float x, float z) => (Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
    private static float Lerp(float a, float b, float t) => Noise.Lerp(a, b, t);
}
