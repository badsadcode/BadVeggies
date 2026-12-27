namespace BadVeggies.World;

/// <summary>
/// A piece of metal on its way to become a tool: how hot it is, how often the hammer has come down on it, and where it lies. No Godot
/// types: there is one in the forge for everybody, so a server would keep it.
/// </summary>
public sealed class Blank(Craft craft, Metal metal)
{
    public enum Spot { Fire, Hand, Anvil }

    /// <summary>From here on it can be worked. Coals alone don't get it that hot, somebody has to blow on them.</summary>
    public const float Glows = 0.55f;
    private const float Coals = 0.45f, Warms = 0.06f, Blown = 0.13f, Cools = 0.015f, Chills = 0.016f;

    public Craft Craft => craft;
    public Metal Metal => metal;
    public string Name => Gear.Name(craft, metal);
    /// <summary>0 is cold, 1 as hot as it gets.</summary>
    public float Heat { get; private set; }
    public int Blows { get; private set; }
    public int Needed => 8 + 4 * (int)metal;
    /// <summary>How much of a tool it is already, 0 to 1.</summary>
    public float Shape => Math.Min(Blows / (float)Needed, 1);
    public Spot At { get; set; }
    public bool Soft => Heat >= Glows;

    /// <param name="blown">Whether somebody works the bellows.</param>
    public void Pass(float seconds, bool blown)
    {
        if (At != Spot.Fire) Heat = Math.Max(Heat - Cools * seconds, 0);
        else if (blown) Heat = Math.Min(Heat + Blown * seconds, 1);
        else Heat += Math.Clamp(Coals - Heat, -Cools * 0.5f * seconds, Warms * seconds);
    }

    /// <summary>The hammer comes down.</summary>
    /// <returns>Whether that was the last blow it needed.</returns>
    public bool Hit()
    {
        if (!Soft) return false;
        Heat -= Chills;
        return ++Blows >= Needed;
    }

    public SaveGame.Forging Store() => new(craft.ToString(), metal.ToString(), Blows, Heat, At.ToString());

    public static Blank? Restore(SaveGame.Forging? saved) =>
        saved != null && Enum.TryParse<Craft>(saved.Tool, out var craft) && Enum.TryParse<Metal>(saved.Metal, out var metal) && Enum.TryParse<Spot>(saved.Place, out var at)
            ? new Blank(craft, metal) { Blows = saved.Blows, Heat = saved.Heat, At = at } : null;
}
