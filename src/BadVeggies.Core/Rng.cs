namespace BadVeggies.Core;

/// <summary>
/// SplitMix64. Every stem and leaf forks its own stream, so changing one parameter
/// does not reshuffle the parts of the plant it has nothing to do with.
/// </summary>
public sealed class Rng(ulong seed)
{
    private ulong _state = seed;

    public ulong Next()
    {
        _state += 0x9E3779B97F4A7C15UL;
        return Mix(_state);
    }

    public float Value() => (Next() >> 40) / (float)(1 << 24);
    public float Range(float min, float max) => min + (max - min) * Value();
    public float Signed() => Value() * 2f - 1f;

    public static ulong Key(ulong parent, int salt) =>
        Mix(parent ^ ((ulong)(uint)salt + 1) * 0xD6E8FEB86659FD93UL);

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
