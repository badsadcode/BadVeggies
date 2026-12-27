using System.Text.Json;

namespace BadVeggies.World;

/// <summary>A fish that somebody can catch, as data/fish.json describes it. It is an item of the same id, too.</summary>
/// <param name="Model">The animal it looks like, in animals/.</param>
/// <param name="Lives">The waters it lives in: river, lake, inlet, swamp, warm (the sea with coral) or cold (the sea with kelp).</param>
/// <param name="Deep">Metres of water it wants at least.</param>
/// <param name="Hard">The level of fishing from which on it bites as it should. Before, it hardly ever does.</param>
/// <param name="Often">How often it bites, compared with the others there.</param>
/// <param name="Night">How often at night, compared with the day.</param>
/// <param name="Least">Centimetres of the smallest.</param>
/// <param name="Most">Centimetres of the longest.</param>
/// <param name="Pull">How hard it fights. A beginner's line holds 1 only with care.</param>
public sealed record Fish(string Id, string Model, string[] Lives, float Deep, int Hard, float Often, float Night, int Least, int Most, float Pull)
{
    public string Name => Items.Get(Id).Name;
    public float Teaches => 5 + 3 * Hard;

    public static IReadOnlyList<Fish> All { get; private set; } = [];
    /// <summary>After the items, because every fish is one.</summary>
    public static void Load(string json)
    {
        All = JsonSerializer.Deserialize<List<Fish>>(json, SaltAndTimber.Json.Options)!;
        foreach (var fish in All) Items.Get(fish.Id);
    }

    /// <summary>How likely it is the next to bite. 0 where it doesn't live.</summary>
    public float Chance(string water, float depth, bool night, int level) =>
        !Lives.Contains(water) || depth < Deep ? 0 : Often * (night ? Night : 1) * MathF.Pow(0.5f, Math.Max(Hard - level, 0));
}

/// <summary>
/// A line in the water and whatever is on it. The float dips once or twice while a fish only tries the bait. When it goes under, whoever
/// strikes at once has hooked it. Then it is reeled in while it rests and let go while it pulls, or the line snaps.
/// No Godot types: a server would keep one for everybody who fishes.
/// </summary>
/// <param name="dice">Numbers from 0 to 1.</param>
public sealed class Angling(string water, float depth, bool night, int level, Func<float> dice)
{
    public enum Stage { Waiting, Nibble, Bite, Fight }
    public enum Event { None, Nibble, Bite, Missed, Lost, Snapped, Landed }

    /// <summary>Metres that may run off before the line ends.</summary>
    private const float Spool = 14;
    /// <summary>Seconds it takes a fish to come to the bait.</summary>
    private const float Comes = 2.6f;

    public string Water => water;
    public float Depth => depth;
    public Stage Now { get; private set; }
    /// <summary>What comes to the bait, from the moment it does.</summary>
    public Fish? Fish { get; private set; }
    public int Length { get; private set; }
    /// <summary>Metres of line out.</summary>
    public float Line { get; private set; }
    /// <summary>How near it has to come: to where the water ends.</summary>
    public float Near { get; set; } = 2;
    /// <summary>At 1 the line snaps.</summary>
    public float Tension { get; private set; }
    /// <summary>The fish pulls, so that reeling strains the line.</summary>
    public bool Runs { get; private set; }

    private float _cast;
    private float _left = float.NaN, _slack;
    private int _nibbles;
    private float _tired;

    /// <summary>How much of the pull arrives in the hands: practice, and how big this one is.</summary>
    private float Strength => Fish is not { } f ? 0 : f.Pull * (0.7f + 0.6f * (Length - f.Least) / Math.Max(f.Most - f.Least, 1)) / (1 + 0.07f * level);

    /// <param name="reel">Whether they reel in.</param>
    public Event Pass(float seconds, bool reel)
    {
        if (float.IsNaN(_left)) Wait();
        if (Now == Stage.Fight) return Fight(seconds, reel);
        if ((_left -= seconds) > 0) return Event.None;
        switch (Now)
        {
            case Stage.Waiting:
                if (Fish == null) { if (Choose()) _left = Comes; else Wait(); return Event.None; }
                if (_nibbles-- > 0) { (Now, _left) = (Stage.Nibble, 0.35f); return Event.Nibble; }
                (Now, _left) = (Stage.Bite, 1 + 0.05f * level);
                return Event.Bite;
            case Stage.Nibble:
                (Now, _left) = (Stage.Waiting, 0.7f + 1.6f * dice());
                return Event.None;
            default:
                Wait();
                return Event.Missed;
        }
    }

    /// <summary>They pull the rod up.</summary>
    /// <param name="line">Metres to the float.</param>
    /// <returns>Whether there was a fish: true for one on the hook, false for one that is scared away now, null for none.</returns>
    public bool? Strike(float line)
    {
        if (Now == Stage.Fight) return null;
        if (Now == Stage.Bite)
        {
            (Now, Runs, _left, Tension) = (Stage.Fight, true, 0.8f + dice(), 0.3f);
            Line = _cast = Math.Max(line, Near + 1);
            return true;
        }
        bool near = Fish != null;
        Wait();
        return near ? false : null;
    }

    private void Wait() => (Now, Fish, _left, _nibbles) = (Stage.Waiting, null, (4 + 12 * dice()) / (1 + 0.06f * level), (int)(dice() * 3));

    private bool Choose()
    {
        float all = Fish.All.Sum(f => f.Chance(water, depth, night, level)), pick = dice() * all;
        if (all <= 0) return false;
        foreach (var fish in Fish.All)
        {
            float chance = fish.Chance(water, depth, night, level);
            if (chance <= 0) continue;
            Fish = fish;
            if ((pick -= chance) <= 0) break;
        }
        // Big ones are rare.
        Length = (int)MathF.Round(Fish!.Least + (Fish.Most - Fish.Least) * MathF.Pow(dice(), 1.8f));
        return true;
    }

    private Event Fight(float seconds, bool reel)
    {
        float strength = Strength;
        _tired = Math.Min(_tired + seconds * 0.035f, 0.7f);
        if ((_left -= seconds) <= 0)
        {
            Runs = !Runs;
            // It rests longer and longer.
            _left = Runs ? (0.8f + 1.4f * dice()) * (1 - _tired) + 0.3f : (0.9f + 1.3f * dice()) * (1 + _tired);
        }
        if (reel)
        {
            Tension += (Runs ? 0.15f + 1.1f * strength : (0.3f + 0.15f * strength - Tension) * 1.2f) * seconds;
            Line -= (Runs ? 0.4f / (1 + strength) : 2.4f / (1 + strength)) * seconds;
        }
        else
        {
            Tension -= 1.1f * seconds;
            if (Runs) Line += 2.6f * strength * (1 - _tired) * seconds;
        }
        Tension = Math.Max(Tension, 0);
        _slack = Tension > 0 ? 0 : _slack + seconds;
        if (Tension >= 1 || Line > _cast + Spool) return Event.Snapped;
        if (_slack > 3.5f) return Event.Lost;
        return Line <= Near ? Event.Landed : Event.None;
    }
}

/// <summary>What one player has caught so far. A server would keep one for each.</summary>
public sealed class Catches
{
    private readonly Dictionary<string, (int Count, int Longest)> _all = [];

    public (int Count, int Longest) this[string fish] => _all.GetValueOrDefault(fish);

    /// <returns>Whether it is the first of its kind, and whether it is longer than all before.</returns>
    public (bool First, bool Record) Add(Fish fish, int length)
    {
        var (count, longest) = this[fish.Id];
        _all[fish.Id] = (count + 1, Math.Max(longest, length));
        return (count == 0, count > 0 && length > longest);
    }

    public Dictionary<string, int[]> Store() => _all.ToDictionary(f => f.Key, f => new[] { f.Value.Count, f.Value.Longest });
    public void Restore(Dictionary<string, int[]> saved) { foreach (var (fish, n) in saved) if (n.Length == 2) _all[fish] = (n[0], n[1]); }
}
