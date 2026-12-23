namespace BadVeggies.Bench;

/// <param name="Low">Lower end of the range the true median lies in, with about 99% confidence at 15 rounds.</param>
internal readonly record struct Estimate(double Median, double Low, double High);

internal static class Statistics
{
    public static double Median(IEnumerable<double> values)
    {
        var v = values.Order().ToArray();
        return v.Length == 0 ? double.NaN : (v[(v.Length - 1) / 2] + v[v.Length / 2]) / 2;
    }

    /// <summary>
    /// Confidence range from the sorted values themselves. Makes no assumption about how the noise is
    /// distributed, and a few wild rounds (another program waking up) can't move it.
    /// </summary>
    public static Estimate Estimate(IReadOnlyCollection<double> values)
    {
        var v = values.Order().ToArray();
        // Largest k for which fewer than k of n coin flips landing on one side has a chance below 0.5%.
        double chance = Math.Pow(0.5, v.Length), sum = chance;
        int k = 0;
        while (sum < 0.005 && k < v.Length / 2) { k++; chance *= (v.Length - k + 1) / (double)k; sum += chance; }
        int low = Math.Max(k - 1, 0);
        return new Estimate(Median(v), v[low], v[v.Length - 1 - low]);
    }
}
