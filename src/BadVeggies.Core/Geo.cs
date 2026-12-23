using System.Globalization;
using System.Numerics;

namespace BadVeggies.Core;

public static class Geo
{
    /// <summary>Two unit vectors perpendicular to <paramref name="t"/>, with n × b = t.</summary>
    public static (Vector3 N, Vector3 B) Frame(Vector3 t)
    {
        var helper = MathF.Abs(t.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ;
        var b = Vector3.Normalize(Vector3.Cross(t, helper));
        return (Vector3.Cross(b, t), b);
    }

    public static Vector3 SafeNormalize(Vector3 v, Vector3 fallback) =>
        v.LengthSquared() > 1e-12f ? Vector3.Normalize(v) : fallback;

    /// <summary>sRGB hex to linear RGB.</summary>
    public static Vector3 Color(string hex)
    {
        var s = hex.AsSpan().TrimStart('#');
        if (s.Length == 8) s = s[2..]; // #AARRGGBB
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
            throw new FormatException($"'{hex}' is not a #RRGGBB colour.");
        return new Vector3(ToLinear((v >> 16) & 255), ToLinear((v >> 8) & 255), ToLinear(v & 255));
        static float ToLinear(uint c) => SrgbToLinear(c / 255f);
    }

    public static float SrgbToLinear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    public static float LinearToSrgb(float c) =>
        Math.Clamp(c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f, 0, 1);
}
