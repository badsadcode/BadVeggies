using System.Text.Json;

namespace BadVeggies.World;

/// <summary>Something people get better at by doing it, as data/skills.json describes it.</summary>
/// <param name="First">Experience for level 1; level n needs First * n ^ Steeper altogether.</param>
/// <param name="Most">The highest level.</param>
public sealed record Skill(string Id, string Name, float First, float Steeper, int Most)
{
    public float Needs(int level) => First * MathF.Pow(level, Steeper);
}

/// <summary>How well something is made, as data/qualities.json describes it.</summary>
/// <param name="Said">The word in front of its name, or nothing for what is neither good nor bad.</param>
/// <param name="From">The level of skill from which on work is this good, plus what the work itself is harder.</param>
/// <param name="Holds">How much more goes into it.</param>
/// <param name="Worth">What it is worth, compared with a common one.</param>
/// <param name="Pace">How long work takes with a tool of it, compared with a common one.</param>
/// <param name="Look">Which model it has: fit_table_neat for "neat", if there is one, or else fit_table, which is rustic.</param>
public sealed record Quality(string Id, string Name, string Said, int From, float Holds, float Worth, float Pace, string Colour, string Look = "")
{
    /// <summary>"fine oak bench".</summary>
    public string Of(string thing) => Said == "" ? thing : $"{Said} {thing}";
}

public static class Qualities
{
    /// <summary>The worst first.</summary>
    public static IReadOnlyList<Quality> All { get; private set; } = [];
    public static void Load(string json) => All = [.. JsonSerializer.Deserialize<List<Quality>>(json, SaltAndTimber.Json.Options)!.OrderBy(q => q.From)];
    /// <summary>What was built before there were qualities is common.</summary>
    public static Quality Find(string id) => All.FirstOrDefault(q => q.Id == id) ?? All.First(q => q.Said == "");
    public static Quality For(int level) => All.Last(q => q.From <= level || q == All[0]);
}

/// <summary>
/// What one player has learned. There is no luck in it: the same hands make the same thing equally well every time, so a window can
/// say beforehand what something will be. No Godot types: a server would keep one for each player.
/// </summary>
public sealed class Skills
{
    public const string Woodworking = "woodworking", Smithing = "smithing", Fishing = "fishing";
    private const float Building = 4, Sawing = 1, Harder = 0.25f, Least = 0.25f, LeastForged = 0.5f;

    /// <summary>How often somebody has built one kind of thing, and how many of those they took apart again.</summary>
    private readonly Dictionary<string, (int Built, int Undone)> _practice = [];
    private readonly Dictionary<string, float> _learned = [];
    public static IReadOnlyList<Skill> All { get; private set; } = [];
    public static void Load(string json) => All = JsonSerializer.Deserialize<List<Skill>>(json, SaltAndTimber.Json.Options)!;
    public static Skill Get(string id) => All.FirstOrDefault(s => s.Id == id) ?? throw new KeyNotFoundException($"There is no skill '{id}' in data/skills.json");

    /// <summary>Somebody reached a new level.</summary>
    public event Action<Skill, int>? Raised;

    public int Level(string id)
    {
        var skill = Get(id);
        int level = 0;
        while (level < skill.Most && _learned.GetValueOrDefault(id) >= skill.Needs(level + 1)) level++;
        return level;
    }

    /// <summary>How far it is to the next level, 0 to 1. Full at the highest.</summary>
    public float Progress(string id)
    {
        var skill = Get(id);
        int level = Level(id);
        return level == skill.Most ? 1 : (_learned.GetValueOrDefault(id) - skill.Needs(level)) / (skill.Needs(level + 1) - skill.Needs(level));
    }

    public void Learn(string id, float much)
    {
        if (much <= 0) return;
        int before = Level(id);
        _learned[id] = Math.Min(_learned.GetValueOrDefault(id) + much, Get(id).Needs(Get(id).Most));
        if (Level(id) is var now && now > before) Raised?.Invoke(Get(id), now);
    }

    // ---------------------------------------------------------------- woodworking

    /// <summary>What it would be if they built it now.</summary>
    public Quality Of(Design design, Wood wood) => Qualities.For(Level(Woodworking) - design.Hard - wood.Hard);

    /// <summary>The next better quality, and the level it takes; null if there is none, or nobody can get that far.</summary>
    public (Quality Quality, int Level)? Next(Design design, Wood wood) => Next(Woodworking, design.Hard + wood.Hard);

    private (Quality Quality, int Level)? Next(string skill, int hard)
    {
        var now = Qualities.For(Level(skill) - hard);
        var next = Qualities.All.FirstOrDefault(q => q.From > now.From);
        return next != null && next.From + hard is var level && level <= Get(skill).Most ? (next!, level) : null;
    }

    /// <summary>What gets better at that level: which fish bite, or, furniture when it is built from soft wood, a line for each quality: "Fine from now on: stool, bench".</summary>
    public static string Better(Skill skill, int level) => skill.Id == Fishing ? Fish.All.Where(f => f.Hard == level).Select(f => f.Name.ToLowerInvariant()).ToList() is { Count: > 0 } more ? $"\nBites more often from now on: {string.Join(", ", more)}" : "" : string.Concat((skill.Id == Smithing ? Gear.Forgeable.Select(m => (Name: $"{m.ToString().ToLowerInvariant()} tools", Gear.Of(m).Hard)) : Designs.All.Select(d => (Name: d.Name.ToLowerInvariant(), d.Hard)))
        .GroupBy(d => Qualities.For(level - d.Hard)).Select(g => (Quality: g.Key, All: g.Where(d => Qualities.For(level - 1 - d.Hard) != g.Key).ToList()))
        .Where(g => g.All.Count > 0).Select(g => $"\n{g.Quality.Name} from now on: {string.Join(", ", g.All.Select(d => d.Name))}"));

    /// <summary>How much faster they saw than a beginner.</summary>
    public float SawSpeed => 1 + 0.05f * Level(Woodworking);

    public void Sawn() => Learn(Woodworking, Sawing);

    /// <summary>
    /// Harder things teach more, and the same thing again teaches less every time. Whatever was taken apart and is only built again
    /// teaches nothing, so that moving a chest is free but nobody becomes a master with a single stack of planks.
    /// </summary>
    public void Built(Design design, Wood wood)
    {
        var (built, undone) = _practice.GetValueOrDefault(Key(design, wood));
        if (undone > 0) { _practice[Key(design, wood)] = (built, undone - 1); return; }
        _practice[Key(design, wood)] = (built + 1, 0);
        Learn(Woodworking, design.Planks * Building * (1 + Harder * (design.Hard + wood.Hard)) * Math.Max(1f / (built + 1), Least));
    }

    public void TookApart(Design design, Wood wood)
    {
        var (built, undone) = _practice.GetValueOrDefault(Key(design, wood));
        _practice[Key(design, wood)] = (built, undone + 1);
    }

    private static string Key(Design design, Wood wood) => $"{wood.Id} {design.Id}";

    // ---------------------------------------------------------------- smithing

    /// <summary>What a tool would be if they made it now.</summary>
    public Quality Of(Metal metal) => Qualities.For(Level(Smithing) - Gear.Of(metal).Hard);
    public (Quality Quality, int Level)? Next(Metal metal) => Next(Smithing, Gear.Of(metal).Hard);

    /// <summary>The same tool again teaches less, though never as little as furniture: ore is harder to come by than planks.</summary>
    public void Forged(Craft craft, Metal metal)
    {
        string name = Gear.Name(craft, metal);
        int made = _practice.GetValueOrDefault(name).Built;
        _practice[name] = (made + 1, 0);
        Learn(Smithing, Gear.Of(metal).Teaches * Math.Max(1f / (made + 1), LeastForged));
    }

    // ---------------------------------------------------------------- fishing

    /// <summary>Every fish teaches something, the first of its kind twice as much.</summary>
    public void Caught(Fish fish, bool first) => Learn(Fishing, fish.Teaches * (first ? 2 : 1));

    // ---------------------------------------------------------------- saving

    public SaveGame.SkillPart Store() => new(new(_learned), _practice.ToDictionary(p => p.Key, p => new[] { p.Value.Built, p.Value.Undone }));

    public void Restore(SaveGame.SkillPart? saved)
    {
        if (saved == null) return;
        foreach (var (id, much) in saved.Learned) _learned[id] = much;
        foreach (var (what, count) in saved.Practice) _practice[what] = (count[0], count[1]);
    }
}
