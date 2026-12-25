namespace BadVeggies.World;

/// <summary>Who lives in the village and what they do all day. The people themselves are in people/recipe/people.json.</summary>
public static class Cast
{
    /// <param name="Day">From which hour, and what they do from then on, over and over, until the next. The last one lasts through the night.</param>
    public sealed record Role(string Name, (float From, Doing[] Doings)[] Day, string? Gait = null);

    private static Doing D(string place, string clip, float seconds = 45) => new(place, clip, seconds);
    private static (float, Doing[]) Sleep(float from, string bed, string how = "sleep_back") => (from, [D(bed, how, 600)]);

    public static readonly Role[] Everyone =
    [
        new("smith", [
            (6, [D("Smithy/Anvil_1", "hammer_heavy", 70), D("Smithy/Bellows_1", "bellows_pump", 25), D("Smithy/Anvil_1", "hammer_heavy", 60), D("Smithy/door", "idle_stretch", 12), D("Anvil.0", "hammer_heavy", 50)]),
            (18, [D("Tavern/TableSet_2#0", "sit_drink", 240)]),
            Sleep(22, "HouseA/Bed_1")]),
        new("innkeeper", [
            (7, [D("Tavern/Bar_1", "bar_polish", 60), D("Tavern/Bar_1", "bar_idle", 50), D("Tavern/door", "idle_lookaround", 25)]),
            (17, [D("Tavern/Bar_1", "bar_polish", 60), D("Tavern/Bar_1", "bar_idle", 80)]),
            Sleep(23, "Tavern/Bed_1")]),
        new("priest", [
            (6, [D("Chapel/Altar_1", "sermon", 90), D("Chapel/Altar_1", "pray", 40), D("Chapel/Altar_1", "bless", 20), D("Chapel/door", "tome_read", 40)]),
            (18, [D("HouseB/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseB/Bed_1")]),
        new("miller", [
            (6, [D("@715,615,-115", "idle_armscrossed", 60), D("@712,618,-60", "idle_lookaround", 40), D("Cart.3", "idle_relaxed", 30)]),
            (18, [D("Tavern/TableSet_2#1", "sit_eat", 200)]),
            Sleep(21.5f, "HouseF.2/Bed_1")]),
        new("hoer", [
            (6, [D("@604.5,734.5,90", "hoe_field", 80), D("@607,732.6,-20", "hoe_field", 60), D("@636,680,140", "hoe_field", 60)]),
            (18, [D("HouseF/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseF/Bed_1")]),
        new("mower", [
            (6, [D("@609,674,60", "scythe_mow", 90), D("@614,670,120", "scythe_mow", 70), D("Well", "idle_stretch", 10)]),
            (18, [D("HouseC/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseC/Bed_1")]),
        new("raker", [
            (6, [D("Haystack.0", "rake_hay", 70), D("@634,676,-120", "rake_hay", 60), D("@636,671,-60", "rake_hay", 50)]),
            (18, [D("HouseC/TableSet_1#2", "sit_eat", 200)]),
            Sleep(21, "HouseC/Bed_2")]),
        new("haymaker", [
            (6, [D("Haystack.0", "pitch_hay", 80), D("Haystack.4", "pitch_hay", 60)]),
            (18, [D("Tavern/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21.5f, "HouseF.1/Bed_1")]),
        new("sower", [
            (6, [D("@650,657,40", "feed_chickens", 70), D("@630,688,-60", "feed_chickens", 60), D("@685,680,90", "idle_lookaround", 20)]),
            (18, [D("HouseC.1/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseC.1/Bed_1")]),
        new("sweeper", [
            (6, [D("Tavern/door", "sweep", 60), D("@648,708,30", "sweep", 50), D("Smithy/door", "sweep", 45)]),
            (18, [D("HouseC.1/TableSet_1#2", "sit_eat", 200)]),
            Sleep(21, "HouseC.1/Bed_2")]),
        new("bard", [
            (8, [D("Bench#0", "lute_sit", 120), D("@646,727,-100", "lute_play", 90)]),
            (17, [D("Tavern/@-2.6,0.2,-90", "lute_lively", 120), D("Tavern/@-2.6,0.2,-90", "lute_play", 90)]),
            Sleep(23.5f, "Tavern/TableSet_1#1", "sleep_sitting")]),
        new("guest", [
            (9, [D("TavernTable.0#0", "sit_drink", 200)]),
            (17, [D("Tavern/TableSet_2#2", "sit_drink", 200)]),
            Sleep(23, "HouseE.1/Bed_1")]),
        new("guest2", [
            (9, [D("TavernTable.0#2", "sit_drink", 200)]),
            (17, [D("Tavern/TableSet_1#2", "sit_drink", 200)]),
            Sleep(23, "Tavern/TableSet_1#2", "sleep_sitting")]),
        new("merchant", [
            (8, [D("@645,731.2,-90", "haggle", 90), D("@651,711,60", "idle_lookaround", 30)]),
            (18, [D("Tavern/TableSet_1#3", "sit_eat", 200)]),
            Sleep(22, "HouseC.2/Bed_1")]),
        new("gossip", [
            (8, [D("@643.6,731.2,90", "talk_animated", 90), D("@648,715.5,160", "talk", 60)]),
            (18, [D("HouseC.2/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseC.2/Bed_2")]),
        new("gossip2", [
            (7, [D("@648.5,714.1,-20", "listen_talk", 80), D("Chapel/Pew_3#0", "sit_chair", 90)]),
            (18, [D("HouseE/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseE/Bed_1")]),
        new("elder", [
            (7, [D("Bench#1", "sit_lean", 160), D("Chapel/Pew_2#0", "sit_chair", 120)]),
            (17, [D("HouseB/Stool_1", "sit_lean", 200)]),
            Sleep(20.5f, "HouseB/Bed_2")], "walk_old"),
        new("fisher", [
            (5, [D("shore@590,880", "fish", 200)]),
            (18, [D("Tavern/TableSet_1#1", "sit_eat", 100)]),
            Sleep(20, "HouseF.3/Bed_1")]),
        new("shepherd", [
            (5.5f, [D("@712,639,150", "staff_lean", 120), D("@727,634,-70", "staff_lean", 90)]),
            (19, [D("BarnA.3/HayPile_1", "sit_ground", 100)]),
            Sleep(21, "BarnA.3/HayPile_1", "sleep_side")]),
        new("watercarrier", [
            (6, [D("Well", "draw_well", 40), D("Trough.0", "idle_relaxed", 12), D("Well", "draw_well", 35), D("@633,744.5,200", "idle_lookaround", 15)]),
            (18, [D("HouseA.1/TableSet_1#0", "sit_eat", 200)]),
            Sleep(21, "HouseA.1/Bed_1")]),
        new("groom", [
            (6, [D("BarnA/HayPile_1", "pitch_hay", 60), D("BarnA/@2.4,0.4,90", "muck_out", 60), D("BarnA/door", "staff_lean", 30)]),
            (19, [D("BarnA/HayPile_1", "sit_ground", 100)]),
            Sleep(21, "BarnA/HayPile_1", "sleep_side")]),
    ];
}
