namespace SaltAndTimber;

/// <summary>
/// Real-time driver: the world keeps moving at a fixed pace whatever the players do. In a multiplayer game only the
/// host has one. It only ever makes whole steps, so the same world always tells the same story.
/// </summary>
public sealed class WorldClock(Simulation sim, double minutesPerSecond)
{
    public const double StepMinutes = 60.0 / Simulation.StepsPerHour;
    public bool Paused;
    public double MinutesPerSecond = minutesPerSecond;
    private double _carry;

    /// <summary>0 … 1, how much of the next step has passed. For drawing things between two steps.</summary>
    public double Between => _carry / StepMinutes;

    /// <summary>minutes since the last step; goes into a save beside the state</summary>
    public double Carry { get => _carry; set => _carry = value; }

    /// <summary>feed real seconds, every frame</summary>
    public void Tick(double realSeconds) { if (!Paused) AddMinutes(realSeconds * MinutesPerSecond); }

    /// <summary>move game time forward (sleeping, crafting)</summary>
    public void AddMinutes(double minutes)
    {
        for (_carry += minutes; _carry >= StepMinutes; _carry -= StepMinutes) sim.Step();
    }
}
