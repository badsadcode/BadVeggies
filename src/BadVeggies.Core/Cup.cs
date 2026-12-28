using System.Numerics;

namespace BadVeggies.Core;

/// <summary>
/// The shape of one mushroom cap or pitcher, before any triangles exist. Shared by all styles and levels.
/// Both are turned on a lathe: a profile from the bottom or top centre to the rim, swept around an axis.
/// </summary>
/// <param name="Base">Tip of the stem that carries it.</param>
/// <param name="Front">Level direction a pitcher opens towards; its lid is on the other side.</param>
/// <param name="Size">1 for the largest of the plant.</param>
internal sealed record Cup(Vector3 Base, Vector3 Axis, Vector3 Front, float Radius, float Height, float Size, float RimCurl, bool Open, ulong Key)
{
    private readonly float _phase = new Rng(Key ^ 0xC0B).Range(0, MathF.Tau);
    private Vector3 Side => Vector3.Cross(Axis, Front);

    /// <summary>How far a lid's far end is from the mouth, in radii.</summary>
    private const float LidReach = 1.75f;

    /// <summary>Point on the outside. Caps: <paramref name="t"/> runs from the top to the rim. Pitchers: from the bottom to the mouth.</summary>
    public Vector3 Outside(float t, float angle) => Open ? Wall(t, angle, 1) : Turn(CapProfile(t), angle);

    public Vector3 OutsideNormal(float t, float angle)
    {
        const float d = 0.01f;
        var along = Outside(MathF.Min(t + d, 1), angle) - Outside(MathF.Max(t - d, 0), angle);
        var around = Outside(t, angle + d) - Outside(t, angle - d);
        var n = Vector3.Cross(around, along) * (Open ? 1 : -1);
        return Geo.SafeNormalize(n, Open ? -Axis : Axis);
    }

    // ---------------------------------------------------------------- caps

    /// <summary>The underside, from the rim (0) to the stem (1). It hollows upwards, so the gills show from the side.</summary>
    public Vector3 Under(float s, float angle)
    {
        var rim = CapProfile(1);
        float arch = Height * 0.4f * MathF.Sin(s * MathF.PI / 2);
        return Turn(new Vector2(rim.X * (1 - s) * (s == 0 ? 1 : 0.97f), rim.Y + arch), angle);
    }

    /// <summary>X: distance from the axis, Y: height above the rim's level circle.</summary>
    private Vector2 CapProfile(float t)
    {
        float over = RimCurl < 0 ? -RimCurl * 0.7f : 0, a = t * (MathF.PI / 2 + over);
        float up = RimCurl > 0 ? RimCurl * 0.4f * Radius * MathF.Pow(t, 5) : 0;
        float knob = 0.16f * Height * MathF.Exp(-12 * t * t);
        return new(Radius * MathF.Sin(a), Height * MathF.Cos(a) + up + knob);
    }

    private Vector3 Turn(Vector2 p, float angle)
    {
        float share = p.X / Radius;
        // Uneven, and a little wavy at the rim.
        float r = p.X * (1 + 0.05f * share * (MathF.Sin(3 * angle + _phase) + 0.6f * MathF.Sin(5 * angle - _phase)));
        float y = p.Y + Radius * 0.05f * share * share * share * MathF.Sin(2 * angle - _phase) - (CapProfile(1).Y + Height * 0.32f); // the stem ends inside the flesh
        return Base + Axis * y + (Front * MathF.Cos(angle) + Side * MathF.Sin(angle)) * r;
    }

    // ---------------------------------------------------------------- pitchers

    private static readonly (float T, float R)[] Belly = [(0, 0.08f), (0.05f, 0.42f), (0.14f, 0.78f), (0.3f, 1), (0.48f, 0.93f), (0.68f, 0.68f), (0.84f, 0.58f), (1, 0.7f)];

    public static float WallRadius(float t)
    {
        int i = 0;
        while (i < Belly.Length - 2 && t > Belly[i + 1].T) i++;
        float f = Math.Clamp((t - Belly[i].T) / (Belly[i + 1].T - Belly[i].T), 0, 1);
        // Smooth through the points.
        float a = Belly[Math.Max(i - 1, 0)].R, b = Belly[i].R, c = Belly[i + 1].R, d = Belly[Math.Min(i + 2, Belly.Length - 1)].R;
        return i == 0 ? float.Lerp(b, c, MathF.Sqrt(f)) : 0.5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f * f * f);
    }

    /// <param name="scale">Below 1 for the inside.</param>
    public Vector3 Wall(float t, float angle, float scale) => At(t, angle, WallRadius(t) * scale, 0);

    /// <summary>The rolled lip: 0 at the outer wall, 1 at the inner one.</summary>
    public Vector3 Lip(float s, float angle)
    {
        float out1 = 0.7f + 0.2f + 0.16f * RimCurl, r = s < 0.5f ? float.Lerp(0.7f, out1, s * 2) : float.Lerp(out1, 0.56f, s * 2 - 1);
        return At(1, angle, r, Radius * 0.13f * MathF.Sin(s * MathF.PI));
    }

    private Vector3 At(float t, float angle, float r, float lift)
    {
        // Leans back a little and bends forward at the neck. The mouth is lowest in front.
        float bend = Radius * (-0.22f * MathF.Sin(t * MathF.PI) + 0.12f * t), tilt = -0.32f * Radius * t * t * t * t * MathF.Cos(angle) * r;
        return Base + Axis * (t * Height + tilt + lift) + Front * bend + (Front * MathF.Cos(angle) + Side * MathF.Sin(angle)) * (r * Radius);
    }

    /// <summary>The lid is a broad leaf from the back of the mouth, arching over it.</summary>
    /// <param name="u">0 at the hinge, 1 at the tip.</param>
    /// <param name="v">-1 to 1 across.</param>
    public Vector3 Lid(float u, float v)
    {
        var hinge = At(1, MathF.PI, 0.72f, 0);
        float a = 0.25f + 1.25f * u; // from almost upright to almost level
        // Integral of the direction, so the length stays right.
        float forward = (MathF.Cos(0.25f) - MathF.Cos(a)) / 1.25f, up = (MathF.Sin(a) - MathF.Sin(0.25f)) / 1.25f;
        float wide = 0.72f * MathF.Pow(MathF.Max(MathF.Sin(MathF.PI * (0.1f + 0.9f * MathF.Pow(u, 0.75f))), 0), 0.7f);
        return hinge + (Front * forward + Axis * up) * (LidReach * Radius) + Side * (v * wide * Radius)
            - Axis * (v * v * 0.16f * Radius * wide);
    }

    public Vector3 Middle => Open ? Base + Axis * (Height * 0.5f) : Base;
    /// <summary>Everything lies within this distance of <see cref="Middle"/>, apart from strands.</summary>
    public float Reach => Open ? MathF.Max(Height * 0.5f + Radius * 1.4f, Radius * 1.3f) : MathF.Max(Radius * 1.1f, Height * 1.2f);

    /// <summary>Spread over the outside, away from the middle and the rim. Any prefix covers all of it.</summary>
    public IEnumerable<(float T, float Angle, float Size)> Spots(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var rng = new Rng(Rng.Key(Key, 7100 + i));
            float t = (i * 0.7548777f + 0.37f) % 1;
            t = Open ? 0.16f + 0.62f * t : 0.16f + 0.68f * MathF.Sqrt(t);
            yield return (t, i * (0.5698403f * MathF.Tau) + _phase, Radius * rng.Range(0.05f, 0.12f) * (Open ? 0.9f : 0.6f + 0.5f * t));
        }
    }

    public IEnumerable<(Vector3 Start, Vector3 Outward, float Length, ulong Key)> Strands(int count, float length)
    {
        for (int i = 0; i < count; i++)
        {
            ulong key = Rng.Key(Key, 7500 + i);
            var rng = new Rng(key);
            float a = MathF.Tau * (i + rng.Signed() * 0.3f) / count, s = rng.Range(0.02f, 0.2f);
            var start = Under(s, a);
            float room = MathF.Max(start.Y - 0.06f * Radius, 0);
            yield return (start, Front * MathF.Cos(a) + Side * MathF.Sin(a), MathF.Min(Radius * length * rng.Range(0.45f, 1.1f), room), key);
        }
    }

    // ---------------------------------------------------------------- where they grow

    /// <summary>Largest first.</summary>
    public static List<Cup> Grow(PlantRecipe r, IEnumerable<Stem> stems)
    {
        var cups = new List<Cup>();
        bool open = r.Foliage == FoliageKind.Pitchers;
        foreach (var stem in stems)
        {
            // A pitcher stands on every last stem, caps also on the ones that branch.
            if (stem.Level < 0 || open && stem.Level != r.BranchLevels) continue;
            var rng = new Rng(stem.Key ^ 0xCAB5);
            var end = stem.DirectionAt(1);
            var axis = Vector3.Normalize(end * (open ? 0.35f : 0.45f) + Vector3.UnitY);
            var front = open ? Geo.SafeNormalize(stem.Points[0] with { Y = 0 }, end with { Y = 0 }) : end;
            front -= axis * Vector3.Dot(front, axis);
            front = Geo.SafeNormalize(front, Geo.Frame(axis).N);
            float size = stem.Level == 0 ? rng.Range(0.78f, 1) : rng.Range(0.36f, 0.62f);
            if (stem.Root == 0 && stem.Level == 0) size = 1;
            float radius = r.ClumpSize * size;
            cups.Add(new Cup(stem.Points[^1], axis, front, radius, radius * r.CupHeight, size, r.RimCurl, open, stem.Key));
        }
        return cups.OrderByDescending(c => c.Radius).ToList();
    }
}
