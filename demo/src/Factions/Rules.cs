using System.Text.Json;

namespace SaltAndTimber;

/// <summary>
/// Every tuning number of the simulation, in one place. A pack can override any of them
/// (<c>ThemePack.rules</c>) and a scenario again on top (<c>Scenario.rules</c>). Names match the JSON keys.
/// </summary>
public sealed class Rules
{
    /// <summary>share of the population that works (the rest are children, the old, guards)</summary>
    public double WorkShare = 0.55;
    /// <summary>share of the population that can fight</summary>
    public double FightShare = 0.25;
    /// <summary>how hard prices react to scarcity</summary>
    public double PriceElasticity = 0.75;
    public double PriceMin = 0.3;
    public double PriceMax = 5;
    /// <summary>days of stock a settlement wants to keep of anything it eats</summary>
    public double ReserveDays = 6;
    /// <summary>daily population growth when fed and housed</summary>
    public double GrowthDaily = 0.003;
    /// <summary>daily share of the population lost per day of missing an essential (grows with each day)</summary>
    public double StarvationDaily = 0.006;
    /// <summary>when an essential runs out, idle hands go foraging: units per worker per day</summary>
    public double ForageDaily = 0.8;
    /// <summary>opinion lost per day between factions whose settlements sit within FrictionHours of each other</summary>
    public double FrictionDaily = 0.6;
    public double FrictionHours = 12;
    /// <summary>daily chance per settlement of a random pack event</summary>
    public double EventChanceDaily = 0.03;
    /// <summary>half-life of remembered incidents, in days</summary>
    public double IncidentHalfLifeDays = 30;
    /// <summary>how fast opinion moves toward its target each day (0 … 1)</summary>
    public double RelationDrift = 0.08;
    /// <summary>stance thresholds: [enter, leave]</summary>
    public double[] AllianceAt = [60, 45];
    public double[] TradeAt = [15, 5];
    public double[] HostileAt = [-25, -15];
    public double[] WarAt = [-55, -40];
    /// <summary>max travel hours for caravans and raids</summary>
    public double CaravanRangeHours = 40;
    public double RaidRangeHours = 30;
    /// <summary>hours between raids on the same settlement</summary>
    public double RaidCooldownHours = 24 * 5;
    /// <summary>share of a defeated settlement's goods the raiders carry off</summary>
    public double LootShare = 0.3;
    /// <summary>chance per dangerous node passed that a group meets trouble, scaled by node danger</summary>
    public double WildernessLoss = 0.03;
    /// <summary>how much of a deed against one faction rubs off on its friends (and, inverted, its enemies)</summary>
    public double RepSpillover = 0.4;
    /// <summary>player reputation drifts back toward the faction's starting attitude, per day</summary>
    public double RepForgiveDaily = 0.15;
    public double LogLimit = 400;
    /// <summary>entries kept per place in its chronicle</summary>
    public double ChronicleLimit = 30;
    /// <summary>a raid handed to the game at a focused place is auto-resolved after this many hours</summary>
    public double FocusTimeoutHours = 3;
    /// <summary>how many named people a settlement keeps (capped by its kind's titles)</summary>
    public double NotablesPerSettlement = 4;
    /// <summary>
    /// patrols: every this many hours each settlement may send a few fighters on a loop through nearby places and home
    /// again (0: never, the default, so worlds without patrols run exactly as before)
    /// </summary>
    public double PatrolEveryHours = 0;
    /// <summary>how far a patrol walks out, in travel hours</summary>
    public double PatrolRangeHours = 3;
    /// <summary>chance a settlement sends a patrol when it may (scaled up by the faction's aggression)</summary>
    public double PatrolChance = 0.5;

    // ── settlements come and go (Systems/Founding.cs)

    /// <summary>daily chance a thriving settlement sends colonists (scaled by expansion and by the room left around it)</summary>
    public double ColonyChanceDaily = 0.02;
    /// <summary>people a settlement needs before it thinks of it</summary>
    public double ColonyMinPopulation = 40;
    /// <summary>share of its people and goods that goes</summary>
    public double ColonyShare = 0.3;
    /// <summary>how far they look, in travel hours</summary>
    public double ColonyRangeHours = 30;
    /// <summary>share of the places around a settlement that can be lived in before nobody goes any more (0 … 1)</summary>
    public double ColonyFill = 0.55;
    /// <summary>an almost empty settlement grows this many times faster on top (people come from across the sea), a full one not at all</summary>
    public double DrifterPull = 2.5;
    /// <summary>share of a captured settlement's people who get away</summary>
    public double FleeShare = 0.25;
    /// <summary>days before the survivors of a destroyed faction try again, and their daily chance from then on</summary>
    public double ReturnAfterDays = 30;
    public double ReturnChanceDaily = 0.03;
    /// <summary>how few they can be</summary>
    public double SurvivorsMin = 12;
    /// <summary>the same for monstrous factions: they come back in force, or they would be soup by the evening</summary>
    public double SeedlingsMin = 40;

    /// <summary>daily chance a faction without a goal finds one</summary>
    public double GoalChanceDaily = 0.2;
    /// <summary>opinion lost between a faction and whoever stands in the way of its goal</summary>
    public double GoalSours = 15;

    /// <summary>
    /// real minutes that a day in the world takes. All speeds are what a player sees, in metres per second, so with a
    /// longer day everybody gets further in it. Whoever changes this must change the ranges in hours with it.
    /// </summary>
    public double DayMinutes = 60;
    /// <summary>km that something this fast covers in an hour of the world</summary>
    public double KmPerHour(double speed) => speed * DayMinutes * 60 / 24 / 1000;
    /// <summary>how fast people walk</summary>
    public double WalkSpeed = 1.4;
    /// <summary>a trip of this many hours is half as attractive as one next door</summary>
    public double FarHours = 60;
    /// <summary>units one walker carries</summary>
    public double WalkLoad = 25;
    /// <summary>how fast people without a boat of their own cross water: somebody takes them along</summary>
    public double FerrySpeed = 6;
    /// <summary>how long traders stay where they came to trade</summary>
    public double MarketHours = 4;
    /// <summary>how long raiders need to load what they took, or whom they have left</summary>
    public double PlunderHours = 2;
    /// <summary>how many times faster salted food rots where there is no salt</summary>
    public double UnsaltedSpoil = 6;
    /// <summary>daily chance that two factions at war have had enough, and the share of its silver the richer one pays for peace</summary>
    public double PeaceChanceDaily = 0.03;
    public double PeacePrice = 0.3;
    /// <summary>opinion won by one load of goods that changed hands</summary>
    public double TradeGoodwill = 0.4;
    /// <summary>how many settlements a monstrous faction can keep together: with this many it raids, but takes and founds no more</summary>
    public double MonstrousMax = 3;
    /// <summary>daily chance, per settlement a monstrous faction holds beyond its first, that its natural enemy finds the biggest one, and the share it eats</summary>
    public double RabbitChanceDaily = 0.012;
    public double RabbitShare = 0.45;
    /// <summary>fewer vegetables than this are not worth the walk</summary>
    public double RabbitFeast = 40;
    /// <summary>how much of the usual loot a monstrous faction takes: it has no use for bread</summary>
    public double MonstrousLoot = 0.4;
    /// <summary>share of the people too many for the houses who leave in a day</summary>
    public double CrowdingDaily = 0.05;
    /// <summary>most units traders set out to buy, and most of anything else they take along for the way back</summary>
    public double OrderMax = 150;
    public double ExtrasMax = 40;
    /// <summary>daily chance that traders set out though nothing is needed, times how much the faction likes to trade</summary>
    public double TradeUrge = 0.12;
    /// <summary>food in one defeated vegetable</summary>
    public double SoupPerHead = 6;
    /// <summary>daily chance that a settlement with an enemy thinks of a raid, times its aggression</summary>
    public double RaidUrge = 0.12;

    /// <summary>how many jobs a settlement has going at most, taken ones included</summary>
    public double JobsPerSettlement = 4;
    /// <summary>daily chance for a new delivery, and for a new revenge job, when there is none</summary>
    public double JobChanceDaily = 0.35;
    /// <summary>how far deliveries and enemies may be, in travel hours</summary>
    public double JobRangeHours = 12;
    /// <summary>chance that departing traders wait for an escort first, and how many hours they wait</summary>
    public double EscortChance = 0.25;
    public double EscortWaitHours = 12;

    /// <summary>apply overrides from JSON (a pack's or a scenario's "rules" object)</summary>
    public Rules Apply(JsonElement? overrides)
    {
        if (overrides is not { ValueKind: JsonValueKind.Object } o) return this;
        foreach (var p in o.EnumerateObject())
        {
            double N() => p.Value.GetDouble();
            double[] P() => [p.Value[0].GetDouble(), p.Value[1].GetDouble()];
            switch (p.Name)
            {
                case "workShare": WorkShare = N(); break;
                case "fightShare": FightShare = N(); break;
                case "priceElasticity": PriceElasticity = N(); break;
                case "priceMin": PriceMin = N(); break;
                case "priceMax": PriceMax = N(); break;
                case "reserveDays": ReserveDays = N(); break;
                case "growthDaily": GrowthDaily = N(); break;
                case "starvationDaily": StarvationDaily = N(); break;
                case "forageDaily": ForageDaily = N(); break;
                case "frictionDaily": FrictionDaily = N(); break;
                case "frictionHours": FrictionHours = N(); break;
                case "eventChanceDaily": EventChanceDaily = N(); break;
                case "incidentHalfLifeDays": IncidentHalfLifeDays = N(); break;
                case "relationDrift": RelationDrift = N(); break;
                case "allianceAt": AllianceAt = P(); break;
                case "tradeAt": TradeAt = P(); break;
                case "hostileAt": HostileAt = P(); break;
                case "warAt": WarAt = P(); break;
                case "caravanRangeHours": CaravanRangeHours = N(); break;
                case "raidRangeHours": RaidRangeHours = N(); break;
                case "raidCooldownHours": RaidCooldownHours = N(); break;
                case "lootShare": LootShare = N(); break;
                case "wildernessLoss": WildernessLoss = N(); break;
                case "repSpillover": RepSpillover = N(); break;
                case "repForgiveDaily": RepForgiveDaily = N(); break;
                case "logLimit": LogLimit = N(); break;
                case "chronicleLimit": ChronicleLimit = N(); break;
                case "focusTimeoutHours": FocusTimeoutHours = N(); break;
                case "notablesPerSettlement": NotablesPerSettlement = N(); break;
                case "patrolEveryHours": PatrolEveryHours = N(); break;
                case "patrolRangeHours": PatrolRangeHours = N(); break;
                case "patrolChance": PatrolChance = N(); break;
                case "colonyChanceDaily": ColonyChanceDaily = N(); break;
                case "colonyMinPopulation": ColonyMinPopulation = N(); break;
                case "colonyShare": ColonyShare = N(); break;
                case "colonyRangeHours": ColonyRangeHours = N(); break;
                case "colonyFill": ColonyFill = N(); break;
                case "drifterPull": DrifterPull = N(); break;
                case "fleeShare": FleeShare = N(); break;
                case "returnAfterDays": ReturnAfterDays = N(); break;
                case "returnChanceDaily": ReturnChanceDaily = N(); break;
                case "survivorsMin": SurvivorsMin = N(); break;
                case "goalChanceDaily": GoalChanceDaily = N(); break;
                case "goalSours": GoalSours = N(); break;
                case "walkSpeed": WalkSpeed = N(); break;
                case "dayMinutes": DayMinutes = N(); break;
                case "farHours": FarHours = N(); break;
                case "plunderHours": PlunderHours = N(); break;
                case "walkLoad": WalkLoad = N(); break;
                case "jobsPerSettlement": JobsPerSettlement = N(); break;
                case "jobChanceDaily": JobChanceDaily = N(); break;
                case "jobRangeHours": JobRangeHours = N(); break;
                case "escortChance": EscortChance = N(); break;
                case "escortWaitHours": EscortWaitHours = N(); break;
                case "ferrySpeed": FerrySpeed = N(); break;
                case "marketHours": MarketHours = N(); break;
                case "unsaltedSpoil": UnsaltedSpoil = N(); break;
                case "tradeGoodwill": TradeGoodwill = N(); break;
                case "monstrousMax": MonstrousMax = N(); break;
                case "crowdingDaily": CrowdingDaily = N(); break;
                case "peaceChanceDaily": PeaceChanceDaily = N(); break;
                case "peacePrice": PeacePrice = N(); break;
                case "rabbitChanceDaily": RabbitChanceDaily = N(); break;
                case "rabbitFeast": RabbitFeast = N(); break;
                case "rabbitShare": RabbitShare = N(); break;
                case "monstrousLoot": MonstrousLoot = N(); break;
                case "seedlingsMin": SeedlingsMin = N(); break;
                case "orderMax": OrderMax = N(); break;
                case "extrasMax": ExtrasMax = N(); break;
                case "tradeUrge": TradeUrge = N(); break;
                case "soupPerHead": SoupPerHead = N(); break;
                case "raidUrge": RaidUrge = N(); break;
                default: throw new ArgumentException($"there is no rule called \"{p.Name}\"");
            }
        }
        return this;
    }
}
