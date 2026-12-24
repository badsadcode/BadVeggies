using System.Numerics;

namespace BadVeggies.Core;

public sealed partial class Mesher
{
    /// <summary>One layer of leaves over the strands: cards where the style has them, folded leaves of real geometry otherwise.</summary>
    private void AddVineLeaves(int budget)
    {
        var spots = Vine.Leaves(_r, _skeleton);
        int keep = Math.Min(spots.Count, budget / 2);
        if (keep <= 0) return;
        float grow = MathF.Min(MathF.Sqrt(spots.Count / (float)keep), 2.2f) * (_style.Chunky ? 1.15f : 1);
        var (min, max) = _skeleton.Bounds(_r);
        // What hides the rest first. A mat on the ground overlaps itself most when seen from the side, so its rim.
        foreach (var s in spots.Take(keep).OrderByDescending(s => _r.Vine == VineForm.Ground ? new Vector2(s.Position.X, s.Position.Z).Length() : Vector3.Dot(s.Position, Vine.Outward(_r, s.Position, s.Key))))
        {
            float size = s.Size * grow, tint = Vary(s.Key);
            // Larger cards tilt deeper: keep them out of the wall.
            var at = s.Position + Vine.Outward(_r, s.Position, s.Key) * (_style.Solid ? 0 : (size - s.Size) * 0.2f);
            if (_r.Vine == VineForm.Water)
            {
                // Smooth ribbons in every style: a cutout would mostly be water.
                var blade = Color(s.Position) * tint;
                AddWaterBlade(s.Position - s.Tip * (s.Size * 0.5f), s.Tip, size, size * _r.FrondWidth * 0.5f, blade * 0.75f, blade, Math.Clamp(budget / (keep * 2), 1, 3), s.Key);
                continue;
            }
            if (_style.Solid)
            {
                var leaf = Color(at) * tint;
                AddLeaf(at - s.Tip * (size * 0.5f), Vector3.Normalize(s.Tip + s.Facing * (_r.Vine == VineForm.Ground ? 0.05f : 0.2f)), size, size * 0.36f, leaf * 0.75f, leaf, 0, 0.25f);
                continue;
            }
            var u = Vector3.Cross(s.Tip, s.Facing);
            // Nearly the wall's own direction, so that the leaves look like one soft surface and not like shingles.
            // Hanging leaves are seen from both sides. Engines flip the normal on the back, so one tilted up would be black there.
            var soft = Vector3.Normalize(s.Facing + Vector3.UnitY * (_r.Vine == VineForm.Hanging ? 0 : 0.35f));
            bool thread = _r.Vine == VineForm.Hanging && _r.LeafShape == LeafShape.Needle;
            AddCard(at, u * size * (thread ? 0.3f : 0.5f), s.Tip * size * (thread ? 0.9f : 0.5f),
                p => Geo.SafeNormalize(soft + (p - at) * (0.5f / size), soft), p => Color(p) * tint);
        }

        Vector3 Color(Vector3 p)
        {
            float t = _r.Vine == VineForm.Ground ? new Vector2(p.X, p.Z).Length() / MathF.Max(max.X, 1e-3f) : (p.Y - min.Y) / MathF.Max(max.Y - min.Y, 1e-3f);
            return Vector3.Lerp(_foliageColor, _foliageTop, Math.Clamp(t, 0, 1));
        }
    }

    /// <summary>A long wavy leaf that hangs in the water on its edge, so light reaches both of its sides.</summary>
    /// <param name="pairs">Points between root and tip on either edge; each pair costs two triangles.</param>
    private void AddWaterBlade(Vector3 start, Vector3 dir, float length, float width, Vector3 baseColor, Vector3 tipColor, int pairs, ulong key)
    {
        var rng = new Rng(key ^ 0xB1ADE);
        var side = Geo.SafeNormalize(Vector3.Cross(dir, Vector3.UnitY), Vector3.UnitX);
        var across = Vector3.Normalize(Vector3.Cross(side, dir) + side * rng.Range(-0.6f, 0.6f));
        var face = Vector3.Normalize(Vector3.Cross(across, dir));
        float wave = rng.Range(0, MathF.Tau);
        int left = _mesh.Add(start, Facing(0), baseColor, SolidAt, 0.3f), right = left;
        for (int i = 1; i <= pairs; i++)
        {
            float t = i / (pairs + 1f), half = width * (pairs == 1 ? 1 : MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(t, 0.8f)), 0.6f));
            var at = At(t);
            var color = Vector3.Lerp(baseColor, tipColor, t);
            int l = _mesh.Add(at - across * half, Facing(-0.35f), color, SolidAt, 0.3f + 0.5f * t), r = _mesh.Add(at + across * half, Facing(0.35f), color, SolidAt, 0.3f + 0.5f * t);
            _mesh.Triangle(left, r, l);
            if (left != right) _mesh.Triangle(left, right, r);
            (left, right) = (l, r);
        }
        _mesh.Triangle(left, right, _mesh.Add(At(1), Facing(0), tipColor, SolidAt, 0.8f));

        Vector3 At(float t) => start + dir * (length * t) + face * (length * 0.06f * (MathF.Sin(wave + t * 5) - MathF.Sin(wave)));
        Vector3 Facing(float bulge) => Vector3.Normalize(new Vector3(face.X, face.Y * 0.4f, face.Z) + across * bulge);
    }

    /// <summary>A wall doesn't sway, so only the leaves flutter. What hangs swings at its lower end.</summary>
    private static PlantMesh Settle(PlantMesh mesh, PlantRecipe r) => mesh with
    {
        Vertices = mesh.Vertices.Select(v => v with
        {
            Wind = new Vector2(r.Vine == VineForm.Hanging ? MathF.Pow(Math.Clamp(1 - v.Position.Y / r.Height, 0, 1), 1.6f) : 0, v.Wind.Y),
        }).ToArray(),
    };
}
