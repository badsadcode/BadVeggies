using System.Numerics;

namespace BadVeggies.Core;

public sealed partial class Mesher
{
    /// <summary>
    /// Palm crowns, yucca heads, aloes: each frond is an arching strip, folded along its middle while the budget allows.
    /// Needle-leaved fronds are feathers with a cutout texture. The others are solid blades, which waste no pixels at all.
    /// </summary>
    private void AddRosettes(int budget, List<Stem> kept)
    {
        var crowns = (TipsBearFruit ? kept : _skeleton.Stems).Where(s => s.Level == _r.BranchLevels).ToList();
        if (crowns.Count == 0 || budget < 2) return;
        bool feather = _r.LeafShape == LeafShape.Needle && !_style.Solid;
        if (!_style.Solid) UseTexture(feather ? LeafTexture.Motif.Frond : LeafMotif);

        int wanted = Math.Max(3, _style.Chunky ? _r.LeafCount * 3 / 5 : _r.LeafCount) * crowns.Count;
        // Bends first, then the fold, and only then fewer fronds.
        (int Segments, bool Folded)[] shapes = _style.Pixelated ? [(3, false), (2, false), (1, false)]
            : _style.Chunky ? [(3, true), (2, true), (2, false), (1, false)]
            : [(5, true), (4, true), (3, true), (2, true), (2, false), (1, false)];
        // Broad leaves that become a single spike look like another plant: rather have fewer.
        if (_r.LeafShape != LeafShape.Pointed) shapes = shapes[..^1];
        var (segments, folded) = shapes.FirstOrDefault(s => s.Segments * (s.Folded ? 4 : 2) * wanted <= budget, shapes[^1]);
        int total = Math.Min(wanted, budget / (segments * (folded ? 4 : 2)));
        float widen = MathF.Min(MathF.Sqrt(_r.LeafCount * crowns.Count / (float)total), 2.2f);
        float half = MathF.Min(_r.LeafSize * _r.FrondWidth * widen, _r.LeafSize * 0.9f) / 2;

        for (int c = 0; c < crowns.Count; c++)
        {
            int count = total * (c + 1) / crowns.Count - total * c / crowns.Count;
            foreach (var (points, order, tint) in Placement.Fronds(_r, crowns[c], count))
                AddFrond(points, half, segments, folded, feather, (1.08f - 0.4f * order) * tint * Vary(crowns[c].Key));
        }
    }

    private void AddFrond(Vector3[] points, float half, int segments, bool folded, bool feather, float brightness)
    {
        var middle = points[points.Length / 2] - points[0];
        var across = Geo.SafeNormalize(Vector3.Cross(middle, Vector3.UnitY), Vector3.UnitX);
        // Feathers hang from their spine like a roof, blades are gutters.
        float fold = feather ? -0.45f : 0.4f;
        int previous = -1;
        for (int s = 0; s <= segments; s++)
        {
            float t = s / (float)segments, at = t * (points.Length - 1);
            int i = Math.Min((int)at, points.Length - 2);
            var p = Vector3.Lerp(points[i], points[i + 1], at - i);
            var normal = Geo.SafeNormalize(Vector3.Cross(across, points[i + 1] - points[i]), Vector3.UnitY);
            float width = half * (feather ? 1 : _r.LeafShape == LeafShape.Round ? MathF.Sqrt(MathF.Max(MathF.Sin(MathF.PI * (0.06f + 0.94f * t)), 0)) : 0.65f + 0.7f * t - 1.35f * t * t);
            var color = Vector3.Lerp(_foliageColor * 0.6f, _foliageTop, 0.15f + 0.85f * t) * brightness;
            int left = Corner(-1);
            if (folded) Corner(0);
            Corner(1);
            if (previous >= 0)
                for (int k = 0; k < (folded ? 2 : 1); k++)
                {
                    Flat(previous + k, previous + k + 1, left + k + 1);
                    if (feather || s < segments) Flat(previous + k, left + k + 1, left + k); // blades end in a point
                }
            previous = left;

            int Corner(int side)
            {
                var uv = feather ? new Vector2(0.25f + 0.246f * side, 0.992f - 0.984f * t) : Lit(_r.GlowTips * t * t * t);
                return _mesh.Add(p + across * (side * width) + normal * (folded && side != 0 ? width * fold : 0),
                    Vector3.Normalize(normal + across * (folded ? -side * MathF.Sign(fold) * 0.35f : 0) + Vector3.UnitY * 0.2f), color * (side == 0 && !feather ? 1.12f : 1), uv, 0.55f * t);
            }
        }
    }
}
