using System.Numerics;

namespace BadVeggies.Core;

/// <param name="Facing">Up for a leaf that lies on the water.</param>
internal readonly record struct PadSpot(Vector3 Center, Vector3 Facing, float Radius, ulong Key);

/// <summary>Round leaves on the water, and the ones that stand above it. The water's surface is at y = 0.</summary>
internal static class PadPlacement
{
    /// <summary>Leaves this small compared with the patch are painted on one sheet instead of being built: duckweed.</summary>
    public static bool IsMat(PlantRecipe r) => r.Foliage == FoliageKind.Pads && r.LeafSize < r.BaseSpread * 0.12f;

    /// <summary>Stems that end in a flower; the others carry a leaf.</summary>
    public static bool Blooms(PlantRecipe r, Stem stem) => r.BloomCount == 0 || Placement.Keep(stem.Root, Math.Min(r.BloomCount, r.StemCount), r.StemCount);

    /// <summary>Each new leaf takes the emptiest of a few random places, so any prefix covers the whole patch.</summary>
    public static List<PadSpot> Floating(PlantRecipe r)
    {
        var spots = new List<PadSpot>();
        for (int i = 0; i < r.LeafCount; i++)
        {
            ulong key = Rng.Key(r.Seed, 950_000 + i);
            var rng = new Rng(key);
            float radius = r.LeafSize / 2 * rng.Range(0.7f, 1.15f), most = float.MinValue;
            var best = Vector3.Zero;
            for (int c = 0; c < 14; c++)
            {
                float a = rng.Range(0, MathF.Tau), away = MathF.Sqrt(rng.Value()) * r.BaseSpread;
                var at = new Vector3(MathF.Cos(a) * away, 0, MathF.Sin(a) * away);
                float room = spots.Count == 0 ? -away : spots.Min(s => Vector3.Distance(s.Center with { Y = 0 }, at) - s.Radius) - radius;
                if (room > most) (most, best) = (room, at);
            }
            // Where two overlap, one has to be on top.
            best.Y = r.LeafSize * 0.012f * (1 + i % 5);
            spots.Add(new(best, Vector3.Normalize(new Vector3(rng.Signed() * 0.02f, 1, rng.Signed() * 0.02f)), radius, key));
        }
        return spots;
    }

    public static List<PadSpot> Raised(PlantRecipe r, IEnumerable<Stem> stems) => stems
        .Where(s => s.Level == r.BranchLevels && !(r.FlowerSize > 0 && Blooms(r, s)))
        .Select(s => new PadSpot(s.Points[^1], Vector3.Normalize(Vector3.UnitY + s.DirectionAt(1) * 0.6f), r.LeafSize / 2 * new Rng(s.Key ^ 0x9AD).Range(0.8f, 1.15f), s.Key)).ToList();
}

public sealed partial class Mesher
{
    private void AddPads(List<Stem> kept, int budget)
    {
        if (PadPlacement.IsMat(_r)) { AddMat(budget); return; }
        var raised = PadPlacement.Raised(_r, kept);
        var floating = PadPlacement.Floating(_r);
        int total = raised.Count + floating.Count;
        if (total == 0 || budget < 4) return;
        bool rim = _r.PadRim > 0.02f;
        // Roundness first, then the rim, and only then fewer leaves.
        int[] rounds = _style.Realistic ? [22, 16, 12, 9, 7, 6, 5] : _style.Chunky ? [_style.Outlined ? 12 : 8, 7, 6, 5] : [14, 11, 9, 7, 6, 5];
        int sides = 5;
        bool lip = false;
        foreach (bool l in rim ? new[] { true, false } : [false])
        {
            int fits = rounds.FirstOrDefault(n => Cost(n, l) * total <= budget && (!l || n >= 7));
            if (fits == 0) continue;
            (sides, lip) = (fits, l);
            break;
        }
        int keepRaised = Math.Min(raised.Count, budget / Cost(sides, lip)), keepFloating = Math.Min(floating.Count, budget / Cost(sides, lip) - keepRaised);
        float grow = MathF.Min(MathF.Sqrt(floating.Count / (float)Math.Max(keepFloating, 1)), 1.8f);
        if (_style.Realistic) UseTexture(LeafTexture.Motif.Pad);
        // Standing leaves hide the ones on the water.
        foreach (var pad in raised.Take(keepRaised)) AddPad(pad, sides, lip, 0.22f);
        foreach (var pad in floating.Take(keepFloating)) AddPad(pad with { Radius = pad.Radius * grow }, sides, lip, 0);

        static int Cost(int sides, bool lip) => (sides - 1) * (lip ? 3 : 1);
    }

    /// <summary>A disc with the notch lily leaves have. Real geometry: the only pixels it fills are the leaf's own.</summary>
    /// <param name="dish">How deep the middle is, in radii.</param>
    private void AddPad(PadSpot pad, int sides, bool lip, float dish)
    {
        var (n, b) = Geo.Frame(pad.Facing);
        var rng = new Rng(pad.Key ^ 0x77);
        float turn = rng.Range(0, MathF.Tau), tint = Vary(pad.Key), notch = lip ? 0.02f : 0.32f;
        var low = _foliageColor * tint;
        var high = _foliageTop * tint;
        float flutter = dish > 0 ? 0.3f : 0;
        int middle = _mesh.Add(pad.Center - pad.Facing * (dish * pad.Radius), pad.Facing, Vector3.Lerp(high, low, 0.25f), Uv(0, 0), flutter);
        int rim = -1, edge = -1;
        for (int s = 0; s < sides; s++)
        {
            float a = turn + notch / 2 + (MathF.Tau - notch) * s / (sides - 1);
            var o = n * MathF.Cos(a) + b * MathF.Sin(a);
            float r = pad.Radius * (lip ? 1 : rng.Range(0.94f, 1.03f));
            // A little darker towards the outline, or leaves that overlap would melt together.
            int v = _mesh.Add(pad.Center + o * r, Geo.SafeNormalize(pad.Facing - o * (dish + 0.12f), pad.Facing), Vector3.Lerp(low, high, 0.45f), _style.Realistic ? Uv(MathF.Cos(a - turn), MathF.Sin(a - turn)) : Lit(0.6f * _r.GlowTips), flutter);
            if (s == 0) rim = v;
        }
        for (int s = 0; s < sides - 1; s++) _mesh.Triangle(middle, rim + s, rim + s + 1);
        if (!lip) return;
        for (int s = 0; s < sides; s++)
        {
            float a = turn + notch / 2 + (MathF.Tau - notch) * s / (sides - 1);
            var o = n * MathF.Cos(a) + b * MathF.Sin(a);
            foreach (float up in new[] { 0f, 1f })
            {
                int v = _mesh.Add(pad.Center + o * (pad.Radius * (1 + 0.04f * up)) + pad.Facing * (pad.Radius * _r.PadRim * up), o, up > 0 ? _stemColor * tint : low, Lit(_r.GlowTips * (0.4f + 0.6f * up)));
                if (edge < 0) edge = v;
            }
        }
        for (int s = 0; s < sides - 1; s++)
        {
            int k = edge + s * 2;
            _mesh.Triangle(k, k + 2, k + 3);
            _mesh.Triangle(k, k + 3, k + 1);
        }

        Vector2 Uv(float x, float y) => _style.Realistic ? new(0.25f + 0.24f * x, 0.5f - 0.48f * y) : SolidAt;
    }

    /// <summary>Six triangles for a square metre of leaves. Styles without cutouts get fewer, bigger leaves.</summary>
    private void AddMat(int budget)
    {
        if (_style.Solid)
        {
            var spots = PadPlacement.Floating(_r);
            int count = Math.Min(spots.Count, budget / 4);
            if (count == 0) return;
            float radius = _r.BaseSpread * MathF.Sqrt(0.55f / count);
            foreach (var spot in spots.Take(count)) AddPad(spot with { Radius = radius * new Rng(spot.Key).Range(0.7f, 1.15f) }, 5, false, 0);
            return;
        }
        UseTexture(LeafTexture.Motif.Mat);
        const int sides = 8;
        float reach = _r.BaseSpread / MathF.Cos(MathF.PI / sides), turn = _r.Seed % 628 * 0.01f;
        int first = -1;
        for (int s = 0; s < sides; s++)
        {
            float a = MathF.Tau * (s + 0.5f) / sides;
            var o = new Vector2(MathF.Cos(a), MathF.Sin(a));
            // The picture is a circle that has to fit inside; the corners land exactly on the texture's edge.
            var at = new Vector3(MathF.Cos(a + turn), 0, MathF.Sin(a + turn)) * reach + Vector3.UnitY * (_r.BaseSpread * 0.004f);
            int v = _mesh.Add(at, Vector3.UnitY, Vector3.Lerp(_foliageColor, _foliageTop, 0.5f + 0.5f * MathF.Sin(a * 2)), new Vector2(0.25f + 0.266f * o.X, 0.5f - 0.532f * o.Y));
            if (s == 0) first = v;
        }
        for (int s = 1; s < sides - 1; s++) _mesh.Triangle(first, first + s + 1, first + s);
    }
}
