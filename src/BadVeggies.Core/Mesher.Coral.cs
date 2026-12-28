using System.Numerics;

namespace BadVeggies.Core;

public sealed partial class Mesher
{
    /// <summary>
    /// Smooth solid bodies on the stems: domes of brain coral, plates of table coral. Which one is only a matter of
    /// <see cref="PlantRecipe.ClumpFlatten"/>. No cutouts, so all of it is as cheap to shade as a rock.
    /// </summary>
    private void AddBodies(int budget)
    {
        var bodies = _skeleton.Clumps.OrderByDescending(c => c.Radius).ToList();
        if (bodies.Count == 0 || budget < 8) return;
        // Sides in fours: the realistic pattern is mirrored at every quarter.
        (int Sides, int Rings)[] shapes = [(32, 14), (28, 12), (24, 10), (20, 8), (16, 7), (12, 5), (8, 4), (8, 3), (6, 3), (4, 2)];
        int most = _style.Flat ? 12 : _style.Pixelated ? 8 : _style.Realistic ? 32 : 24;
        var (sides, rings) = shapes.FirstOrDefault(s => s.Sides <= most && Cost(s.Sides, s.Rings) * bodies.Count <= budget, shapes[^1]);
        if (_style.Realistic) UseTexture(LeafTexture.Motif.Round);
        _crown = _skeleton.Clumps;
        foreach (var body in bodies.Take(budget / Cost(sides, rings))) AddBody(body, sides, rings);

        static int Cost(int sides, int rings) => 2 * sides * (rings - 1);
    }

    private void AddBody(Clump body, int sides, int rings)
    {
        var rng = new Rng(body.Key);
        bool plate = body.Flatten < 0.35f, grooves = !plate && sides >= 16 && !_style.Realistic;
        float tint = Vary(body.Key), phase = rng.Range(0, MathF.Tau), turn = rng.Range(0, MathF.Tau);
        int columns = _style.Realistic ? sides + 1 : sides, previous = -1;
        int top = _mesh.Add(At(0, 0, out _), Vector3.UnitY, Tone(1, 0), Uv(0, 0));
        for (int k = 1; k < rings; k++)
        {
            float t = k / (float)rings;
            int ring = -1;
            for (int s = 0; s < columns; s++)
            {
                float a = MathF.Tau * (s % sides) / sides;
                var p = At(t, a, out float groove);
                float h = MathF.Cos(MathF.PI * t), w = MathF.Sin(MathF.PI * t);
                var normal = Vector3.Normalize(new Vector3(w * MathF.Cos(a + turn), h / body.Flatten, w * MathF.Sin(a + turn)));
                int v = _mesh.Add(p, normal, Tone(h, groove), Uv(s / (float)sides, t));
                if (s == 0) ring = v;
            }
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % columns;
                if (k == 1) { _mesh.Triangle(top, ring + next, ring + s); continue; }
                _mesh.Triangle(previous + s, previous + next, ring + next);
                _mesh.Triangle(previous + s, ring + next, ring + s);
            }
            previous = ring;
        }
        int bottom = _mesh.Add(At(1, 0, out _), -Vector3.UnitY, Tone(-1, 0), Uv(0, 1));
        for (int s = 0; s < sides; s++) _mesh.Triangle(previous + s, previous + (s + 1) % columns, bottom);

        Vector3 At(float t, float a, out float groove)
        {
            float w = MathF.Sin(MathF.PI * t), h = MathF.Cos(MathF.PI * t);
            var d = new Vector3(w * MathF.Cos(a + turn), h, w * MathF.Sin(a + turn));
            float r = body.Radius;
            // Plates have an uneven rim, domes are a little lumpy.
            r *= plate ? 1 + 0.13f * w * (MathF.Sin(3 * a + phase) + 0.6f * MathF.Sin(7 * a - phase * 2)) : 1 + 0.06f * MathF.Sin(d.X * 4 + phase) * MathF.Sin(d.Z * 4 - phase);
            // A thin edge, and a plate that rises towards it.
            float lift = plate ? 0.22f * w * w * w * body.Radius * body.Flatten * 4 : 0;
            float maze = MathF.Sin(9 * d.X + 2.2f * MathF.Sin(7 * d.Z + phase)) * MathF.Sin(8 * d.Y + 2 * MathF.Sin(6 * d.X - phase));
            groove = grooves ? MathF.Exp(-maze * maze * 9) * w : 0;
            r *= 1 - 0.045f * groove;
            return body.Center + new Vector3(d.X * r, d.Y * r * body.Flatten + lift, d.Z * r);
        }

        Vector3 Tone(float h, float groove) =>
            Vector3.Lerp(_foliageColor, _foliageTop, Math.Clamp(0.5f + 0.5f * h, 0, 1)) * (tint * (1 - 0.45f * groove) * (h < 0 ? 0.75f : 1));

        Vector2 Uv(float around, float down)
        {
            if (!_style.Realistic) return SolidAt;
            // Mirrored veins look like faces, so those get one seam instead.
            if (_r.Bark == BarkKind.Veined) return new Vector2(RealisticTexture.BarkLeft + 0.002f + (RealisticTexture.BarkWidth - 0.004f) * around, down);
            // There and back again, so the pattern has no seam.
            float x = around * 4 % 2, mirrored = x > 1 ? 2 - x : x;
            return new Vector2(RealisticTexture.BarkLeft + 0.01f + (RealisticTexture.BarkWidth - 0.02f) * mirrored, down * 1.5f * MathF.Max(body.Flatten, 0.6f));
        }
    }
}
