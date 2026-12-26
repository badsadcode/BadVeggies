namespace SaltAndTimber;

/// <summary>Numbers and text that come out the same on every computer, whatever language it speaks.</summary>
public static class Text
{
    /// <summary>To whole numbers, halves upwards.</summary>
    public static double Round(double x) => Math.Floor(x + 0.5);
    public static string Number(double x) => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>a faction's name inside a sentence: "the Northmen"</summary>
    public static string Inside(string name) => name.StartsWith("The ", StringComparison.Ordinal) ? "the" + name[3..] : name;
    public static bool Less(string a, string b) => string.CompareOrdinal(a, b) < 0;
}
