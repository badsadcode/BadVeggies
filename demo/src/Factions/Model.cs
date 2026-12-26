using System.Text.Json;
using System.Text.Json.Serialization;

namespace SaltAndTimber;

// Three layers, all plain JSON (camelCase):
//
//   ThemePack  the vocabulary: goods, traits, kinds of settlement, ships, random events (factions/pack.json).
//   Scenario   the world at the start: places, routes, factions, settlements (factions/world.json).
//   SimState   the living world: the scenario plus everything that happened since (the save game).

// ───────────────────────────────────────────────────────────── theme pack

public sealed class ResourceDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>trade value of one unit when supply exactly meets demand</summary>
    public double BasePrice { get; set; }
    /// <summary>units one person consumes per day (0 = not consumed)</summary>
    public double? PerCapitaDaily { get; set; }
    /// <summary>fraction of the stockpile lost per day</summary>
    public double? SpoilDaily { get; set; }
    /// <summary>running out hurts morale and kills people</summary>
    public bool? Essential { get; set; }
    /// <summary>nobody dies without it, but nobody is happy or has children either: salt, firewood</summary>
    public bool? Missed { get; set; }
    /// <summary>keeps only with salt; without any it rots much faster (Rules.UnsaltedSpoil)</summary>
    public bool? Salted { get; set; }
    public List<string>? Tags { get; set; }
    public string? Icon { get; set; }
}

public sealed class TraitDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>opinion modifiers toward factions holding other traits</summary>
    public Dictionary<string, double>? Opinions { get; set; }
    /// <summary>opinion toward any faction that shares this trait</summary>
    public double? Kinship { get; set; }
    public double? Aggression { get; set; }
    public double? Trade { get; set; }
    public double? Expansion { get; set; }
    /// <summary>how this faction weighs the player's deeds by tag: { "theft": 1.6 }</summary>
    public Dictionary<string, double>? DeedWeights { get; set; }
}

public sealed class SettlementKindDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>production per worker per day</summary>
    public Dictionary<string, double>? Produces { get; set; }
    public double? StoragePerCapita { get; set; }
    public double? Defense { get; set; }
    /// <summary>share of the people who can fight, if it isn't the usual (Rules.FightShare)</summary>
    public double? Fighters { get; set; }
    public double? Housing { get; set; }
    /// <summary>titles of the named people who run the place; the first is the leader</summary>
    public List<string>? Notables { get; set; }
    /// <summary>what ordinary people here do all day (for local simulation)</summary>
    public string? Work { get; set; }
}

public sealed class EventEffect
{
    /// <summary>stock | stockPct | population | morale | defense</summary>
    public string Type { get; set; } = "";
    public string? Resource { get; set; }
    public double Amount { get; set; }
    public double Pct { get; set; }
}

public sealed class EventDef
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public double Weight { get; set; }
    /// <summary>only for settlements whose kind or faction traits include one of these</summary>
    public List<string>? Requires { get; set; }
    public List<EventEffect> Effects { get; set; } = [];
}

/// <summary>A way to travel other than walking (Systems/Travel.cs): a cart, a ship.</summary>
public sealed class TravelDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>for news: "by ship", "with a cart"</summary>
    public string How { get; set; } = "";
    /// <summary>metres per second on each class of road, as players see it (<see cref="Rules.DayMinutes"/>); it can't go on those left out</summary>
    public Dictionary<string, double> Speed { get; set; } = [];
    /// <summary>what traders with it are called: "A trading ship"</summary>
    public string? Traders { get; set; }
    /// <summary>people one takes</summary>
    public double Seats { get; set; } = 1;
    /// <summary>units of goods one takes</summary>
    public double Load { get; set; }
    /// <summary>danger on the road, compared to walking</summary>
    public double Risk { get; set; } = 1;
    /// <summary>which trips it is used for: caravan, raid, patrol, migrants (left out: all)</summary>
    public List<string>? For { get; set; }
    /// <summary>how often it is taken when it could be</summary>
    public double Chance { get; set; } = 1;
    /// <summary>a settlement owns one for this many people</summary>
    public double PerPeople { get; set; }
    /// <summary>only factions with one of these traits have it</summary>
    public List<string>? Builders { get; set; }
    /// <summary>goods it takes to replace a lost one, and roughly how many days</summary>
    public Dictionary<string, double>? Cost { get; set; }
    public double BuildDays { get; set; } = 30;
}

/// <summary>
/// Something a faction can want (Systems/Goals.cs explains the types and what Amount counts in each). Texts may use
/// {faction}, {place}, {resource}, {target} and {amount}.
/// </summary>
public sealed class GoalDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>hold | control | revenge | expand | peace | routes | hoard</summary>
    public string Type { get; set; } = "";
    public string? Text { get; set; }
    /// <summary>what people say when they got it, and when they gave up</summary>
    public string? Done { get; set; }
    public string? Failed { get; set; }
    public double Amount { get; set; } = 1;
    /// <summary>control, hoard: which resource (left out: the engine picks one)</summary>
    public string? Resource { get; set; }
    /// <summary>they give up after this many days (left out: never)</summary>
    public double? Days { get; set; }
    /// <summary>how often it is chosen (0: only when a scenario asks for it)</summary>
    public double Weight { get; set; } = 1;
    /// <summary>only for factions with one of these traits</summary>
    public List<string>? Requires { get; set; }
    /// <summary>weight multiplier per trait: { "raiders": 2 }</summary>
    public Dictionary<string, double>? Likes { get; set; }
    public GoalSteer? Steer { get; set; }
}

/// <summary>What a goal does to everyday behaviour: each number multiplies how likely it is (1 = as usual).</summary>
public sealed class GoalSteer
{
    public double Raid { get; set; } = 1;
    public double Trade { get; set; } = 1;
    public double Patrol { get; set; } = 1;
    public double Found { get; set; } = 1;
    /// <summary>while it lasts, anybody who isn't an ally is worth raiding</summary>
    public bool? Prey { get; set; }
}

/// <summary>A goal a scenario gives one faction: which one, and what exactly (anything left out is up to the engine).</summary>
public sealed class GoalWish
{
    /// <summary>id of a GoalDef</summary>
    public string Goal { get; set; } = "";
    public string? Node { get; set; }
    public string? Resource { get; set; }
    public string? Faction { get; set; }
    public double? Amount { get; set; }
}

/// <summary>What a faction is after right now; a game can show Text and Progress as they are.</summary>
public sealed class Goal
{
    /// <summary>the GoalDef</summary>
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Node { get; set; }
    public string? Resource { get; set; }
    public string? Faction { get; set; }
    /// <summary>which of the faction's Wants this is (none: a generic goal)</summary>
    public double? Wish { get; set; }
    /// <summary>how much they have of what they want (units depend on the type)</summary>
    public double Have { get; set; }
    public double Want { get; set; }
    /// <summary>0 … 1</summary>
    public double Progress { get; set; }
    public double Since { get; set; }
    public double? Until { get; set; }
}

public sealed class NamePools
{
    /// <summary>who leads its first settlement when the world begins</summary>
    public string? Founder { get; set; }
    public List<string> First { get; set; } = [];
    /// <summary>family names, or "the Loud"; some people have none if there is an empty one</summary>
    public List<string> Last { get; set; } = [];
}

public sealed class ThemePack
{
    public string Format { get; set; } = "salt-and-timber-pack";
    public int Version { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>what the game calls things: faction, settlement, caravan, raid, currency…</summary>
    public Dictionary<string, string> Terms { get; set; } = [];
    /// <summary>id of the resource used as money</summary>
    public string Currency { get; set; } = "";
    public List<ResourceDef> Resources { get; set; } = [];
    public List<TraitDef> Traits { get; set; } = [];
    public List<SettlementKindDef> SettlementKinds { get; set; } = [];
    public List<EventDef> Events { get; set; } = [];
    /// <summary>what factions can want </summary>
    public List<GoalDef>? Goals { get; set; }
    /// <summary>vehicles, best first</summary>
    public List<TravelDef>? Travel { get; set; }
    /// <summary>
    /// how job offers read: supply, delivery, parcel, escort, revenge (left out: plain English). Texts may use
    /// {settlement}, {amount}, {resource} and {target}.
    /// </summary>
    public Dictionary<string, string>? Jobs { get; set; }
    /// <summary>overrides of the engine's tuning numbers</summary>
    public JsonElement? Rules { get; set; }

    public string Term(string k) => Terms.TryGetValue(k, out var v) ? v : k;
}

// ───────────────────────────────────────────────────────────── scenario

public sealed class NodeDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>where it is on the island, in metres</summary>
    public double X { get; set; }
    public double Z { get; set; }
    /// <summary>where its ships lie, if it is on the coast: x, z</summary>
    public double[]? Harbour { get; set; }
    /// <summary>open water where sea routes meet: nobody can live here</summary>
    public bool? Sea { get; set; }
    public string? Region { get; set; }
    public List<string>? Tags { get; set; }
    /// <summary>0 … 1, how dangerous it is to pass through</summary>
    public double? Danger { get; set; }
}

public sealed class EdgeDef
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    /// <summary>length of the route. The lab works it out, with the points in between.</summary>
    public double Km { get; set; }
    /// <summary>road | track | path | sea</summary>
    public string Road { get; set; } = "track";
    /// <summary>0 … 1, how dangerous this stretch is: wolves, storms</summary>
    public double Danger { get; set; }
    /// <summary>the way itself, from A to B: x, z, x, z … in metres</summary>
    public double[]? Way { get; set; }
}

public sealed class Behaviour
{
    public double? Aggression { get; set; }
    public double? Trade { get; set; }
    public double? Expansion { get; set; }
}

public sealed class FactionStats
{
    public double RaidsLaunched { get; set; }
    public double RaidsSuffered { get; set; }
    public double CaravansSent { get; set; }
    public double CaravansLost { get; set; }
    public double Deaths { get; set; }
}

/// <summary>A faction as written in a scenario, and (with its live fields filled in) in the state.</summary>
public sealed class Faction
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#888888";
    public string? Emblem { get; set; }
    public List<string> Traits { get; set; } = [];
    public Behaviour? Behaviour { get; set; }
    /// <summary>what they think of strangers (-100 … 100); opinions of single players drift back to this</summary>
    public double Welcome { get; set; }
    /// <summary>a faction that is everyone's problem: never trades, always hostile</summary>
    public bool? Monstrous { get; set; }
    public double? Wealth { get; set; }
    public string? Description { get; set; }
    /// <summary>what its people are called</summary>
    public NamePools? Names { get; set; }
    /// <summary>the kinds of settlement it founds</summary>
    public List<string>? Builds { get; set; }
    /// <summary>goals of its own, most important first (else the pack's generic ones)</summary>
    public List<GoalWish>? Wants { get; set; }
    /// <summary>free-form data for the game</summary>
    public Dictionary<string, JsonElement>? Meta { get; set; }

    // live state
    /// <summary>what they think of each player they have met (-100 … 100)</summary>
    public Dictionary<string, double> Players { get; set; } = [];
    public FactionStats? Stats { get; set; }
    /// <summary>what it is after right now</summary>
    public Goal? Goal { get; set; }
    /// <summary>which of its Wants comes next</summary>
    public double? NextWant { get; set; }
    public bool? Alive { get; set; }
    /// <summary>the destroyed faction whose survivors made this one</summary>
    public string? Origin { get; set; }
    /// <summary>the hour its survivors last came back</summary>
    public double? Returned { get; set; }

    [JsonIgnore] public bool IsMonstrous => Monstrous == true;
    [JsonIgnore] public bool IsAlive => Alive != false;
    public double Rep(string player) => Players.TryGetValue(player, out var v) ? v : Welcome;
}

/// <summary>A settlement as written in a scenario, and (with its live fields filled in) in the state.</summary>
public sealed class Settlement
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Faction { get; set; } = "";
    public string Node { get; set; } = "";
    public string Kind { get; set; } = "";
    public double Population { get; set; }
    public Dictionary<string, double> Stock { get; set; } = [];
    public double Defense { get; set; }
    /// <summary>0 … 100</summary>
    public double Morale { get; set; } = 60;

    // live state
    /// <summary>fractional people (growth and decline accumulate smoothly)</summary>
    public double PopAcc { get; set; }
    /// <summary>days each essential resource has been missing</summary>
    public Dictionary<string, double> Shortage { get; set; } = [];
    public double LastRaided { get; set; } = -1e9;
    /// <summary>the named people of this place (leader first)</summary>
    public List<Person> People { get; set; } = [];
    /// <summary>vehicles at home, per TravelDef id (a scenario may set them)</summary>
    public Dictionary<string, double>? Vehicles { get; set; }

    public double Get(string res) => Stock.TryGetValue(res, out var v) ? v : 0;
}

public sealed class RelationDef
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public double Value { get; set; }
}

public sealed class Scenario
{
    public string Format { get; set; } = "salt-and-timber-scenario";
    public int Version { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Pack { get; set; } = "";
    public string Seed { get; set; } = "1";
    public List<NodeDef> Nodes { get; set; } = [];
    public List<EdgeDef> Edges { get; set; } = [];
    public List<Faction>? Factions { get; set; }
    public List<Settlement>? Settlements { get; set; }
    public List<RelationDef>? Relations { get; set; }
    public double? StartHour { get; set; }
    /// <summary>tuning for this world on top of the pack's</summary>
    public JsonElement? Rules { get; set; }
}

// ───────────────────────────────────────────────────────────── live state

public sealed class Person
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>index into the settlement kind's titles (0 = leader)</summary>
    public double Role { get; set; }
    public string Title { get; set; } = "";
    public string Faction { get; set; } = "";
    public bool Alive { get; set; } = true;
    public double Born { get; set; }
    public double? Died { get; set; }
    public string? Fate { get; set; }
    /// <summary>-100 … 100, their own opinion of each player they know</summary>
    public Dictionary<string, double> Likes { get; set; } = [];
    /// <summary>recent things they lived through, newest last</summary>
    public List<string> Memory { get; set; } = [];
    public double Seed { get; set; }
}

public sealed class ChronicleEntry
{
    public double Hour { get; set; }
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
    public List<string>? Factions { get; set; }
}

/// <summary>A visible consequence left in the world (smoke, graves, barricades…), fading at Until.</summary>
public sealed class Trace
{
    public string Node { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public double Hour { get; set; }
    public double Until { get; set; }
}

/// <summary>Anything travelling across the map: traders, war bands.</summary>
public sealed class Group
{
    public string Id { get; set; } = "";
    /// <summary>caravan | raid | patrol | migrants</summary>
    public string Kind { get; set; } = "";
    public string Faction { get; set; } = "";
    /// <summary>settlement ids (migrants on their way to an empty place have no To: see the end of Path)</summary>
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>node ids; Leg indexes the node we are travelling from</summary>
    public List<string> Path { get; set; } = [];
    public double Leg { get; set; }
    /// <summary>0 … 1 along the current leg</summary>
    public double Progress { get; set; }
    /// <summary>how many people travel</summary>
    public double Strength { get; set; }
    public Dictionary<string, double> Cargo { get; set; } = [];
    /// <summary>what a caravan should bring back</summary>
    public Dictionary<string, double>? Order { get; set; }
    public bool? Returning { get; set; }
    /// <summary>a raid waiting at a focused settlement for the game to play it out (hour it arrived)</summary>
    public double? WaitingSince { get; set; }
    /// <summary>
    /// the game is moving this group itself (it is near the player, drawn as people walking): the simulation leaves it
    /// where the game puts it (<see cref="Leg"/>, <see cref="Progress"/>) until released (Groups.Hold)
    /// </summary>
    public bool? Held { get; set; }
    public double Departed { get; set; }
    /// <summary>the TravelDef it travels with (null: on foot), and how many of them</summary>
    public string? Travel { get; set; }
    public double? Vehicles { get; set; }
    /// <summary>they stay where they are until this hour: loading, or trading</summary>
    public double? WaitUntil { get; set; }
    /// <summary>they would like company on the way, and wait for it a while</summary>
    public bool? WantsEscort { get; set; }

    [JsonIgnore] public int L => (int)Leg;
}

/// <summary>Work a settlement offers the player (Systems/Jobs.cs).</summary>
public sealed class Job
{
    public string Id { get; set; } = "";
    /// <summary>supply | delivery | escort | revenge</summary>
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>the settlement that asks, and its faction</summary>
    public string Settlement { get; set; } = "";
    public string Faction { get; set; } = "";
    /// <summary>supply, delivery: what to bring (a delivery without one is a parcel)</summary>
    public string? Resource { get; set; }
    /// <summary>supply, delivery: units; revenge: how many</summary>
    public double Amount { get; set; }
    /// <summary>delivery, escort: settlement id; revenge: faction id</summary>
    public string? Target { get; set; }
    /// <summary>escort: the group that waits</summary>
    public string? Group { get; set; }
    /// <summary>revenge: how many so far</summary>
    public double Progress { get; set; }
    public double Reward { get; set; }
    /// <summary>reputation it is worth</summary>
    public double Rep { get; set; }
    public double Posted { get; set; }
    public double Expires { get; set; }
    /// <summary>the player who has it</summary>
    public string? Player { get; set; }
    [JsonIgnore] public bool Taken => Player != null;
    /// <summary>done, failed or gone (it is no longer in the list)</summary>
    [JsonIgnore] public bool Closed { get; internal set; }
}

/// <summary>What is left of a destroyed faction, until its people found a new one.</summary>
public sealed class Exiles
{
    public string Faction { get; set; } = "";
    /// <summary>where they lived last</summary>
    public string Node { get; set; } = "";
    public double People { get; set; }
    public double Since { get; set; }
    /// <summary>they won't try before this hour</summary>
    public double Until { get; set; }
    /// <summary>the faction that drove them out, if one did</summary>
    public string? By { get; set; }
}

public sealed class Incident
{
    public double Hour { get; set; }
    /// <summary>faction id</summary>
    public string Actor { get; set; } = "";
    public string Target { get; set; } = "";
    public double Amount { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class SimEvent
{
    public double Hour { get; set; }
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
    public List<string>? Factions { get; set; }
    public string? Settlement { get; set; }
    public string? Node { get; set; }
    public string? Group { get; set; }
    /// <summary>the only player this concerns (none: everybody may hear of it)</summary>
    public string? Player { get; set; }
    public Dictionary<string, object?>? Data { get; set; }
}

public sealed class SimState
{
    public string Format { get; set; } = "salt-and-timber-state";
    public int Version { get; set; } = 1;
    /// <summary>the scenario without its factions, settlements and relations (those live on below)</summary>
    public Scenario Scenario { get; set; } = new();
    /// <summary>how many steps of five minutes have passed since midnight before the first day</summary>
    public long Step { get; set; }
    [JsonIgnore] public double Hour => Step / (double)Simulation.StepsPerHour;
    /// <summary>the generator's 4-word state</summary>
    public uint[] Rng { get; set; } = [];
    public double NextId { get; set; } = 1;
    public List<Faction> Factions { get; set; } = [];
    public List<Settlement> Settlements { get; set; } = [];
    /// <summary>opinion between factions, key = RelKey(a, b), symmetric, -100 … 100</summary>
    public Dictionary<string, double> Relations { get; set; } = [];
    /// <summary>war | hostile | neutral | trade | alliance</summary>
    public Dictionary<string, string> Stances { get; set; } = [];
    public List<Group> Groups { get; set; } = [];
    public List<Incident> Incidents { get; set; } = [];
    /// <summary>most recent last</summary>
    public List<SimEvent> Log { get; set; } = [];
    /// <summary>per node: what happened there, newest last</summary>
    public Dictionary<string, List<ChronicleEntry>> Chronicle { get; set; } = [];
    public List<Trace> Traces { get; set; } = [];
    /// <summary>scattered survivors of destroyed factions, waiting to come back (Systems/Founding.cs)</summary>
    public List<Exiles>? Exiles { get; set; }
    /// <summary>work on offer and taken (Systems/Jobs.cs)</summary>
    public List<Job>? Jobs { get; set; }
    /// <summary>nodes the game is simulating in detail right now</summary>
    public List<string> Focus { get; set; } = [];

    public static string RelKey(string a, string b) => Text.Less(a, b) ? $"{a}|{b}" : $"{b}|{a}";
}

/// <summary>How all of these files are read and written.</summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Clone<T>(T value) => Read<T>(Write(value));
}
