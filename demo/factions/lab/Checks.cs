using System.Diagnostics;
using System.Globalization;
using SaltAndTimber.Systems;

namespace SaltAndTimber.Lab;

/// <summary>What must hold whatever the numbers in pack.json and world.json are.</summary>
public static class Checks
{
    public static int Run(Func<string, string> read)
    {
        int failed = 0;
        void Check(string what, Func<string?> test)
        {
            var clock = Stopwatch.StartNew();
            string? problem;
            try { problem = test(); } catch (Exception e) { problem = e.ToString(); }
            if (problem != null) failed++;
            Console.WriteLine($"{(problem == null ? "ok    " : "FAILED")} {what} ({clock.Elapsed.TotalSeconds:0.0} s){(problem == null ? "" : "\n       " + problem)}");
        }
        Simulation World(int seed) { var (pack, world) = Realm.Load(read, seed.ToString()); return Simulation.Create(pack, world); }
        static string? Same(string a, string b)
        {
            if (a == b) return null;
            int i = 0;
            while (i < Math.Min(a.Length, b.Length) && a[i] == b[i]) i++;
            return $"differs at {i}: …{a[Math.Max(0, i - 80)..Math.Min(a.Length, i + 60)]}…\n       and …{b[Math.Max(0, i - 80)..Math.Min(b.Length, i + 60)]}…";
        }

        Check("ships stay in deep water and tracks on land", () =>
        {
            var problems = Routes.Problems(".godot/badveggies_island.bin", Realm.Load(read).World).ToList();
            return problems.Count == 0 ? null : string.Join("\n       ", problems);
        });

        Check("the same seed tells the same story, in Polish too", () =>
        {
            var before = CultureInfo.CurrentCulture;
            var a = World(5); a.Advance(24 * 200);
            CultureInfo.CurrentCulture = new CultureInfo("pl-PL");
            try { var b = World(5); for (int i = 0; i < 200 * 24 * Simulation.StepsPerHour; i++) b.Step(); return Same(a.SaveJson(), b.SaveJson()); }
            finally { CultureInfo.CurrentCulture = before; }
        });

        Check("another seed tells another story", () => { var a = World(5); var b = World(6); a.Advance(480); b.Advance(480); return a.SaveJson() == b.SaveJson() ? "it doesn't" : null; });

        Check("saving and loading at odd moments changes nothing", () =>
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var straight = World(seed);
                var saved = World(seed);
                for (int part = 0; part < 40; part++)
                {
                    int steps = 1111 + part * 97;
                    for (int i = 0; i < steps; i++) { straight.Step(); saved.Step(); }
                    saved = Simulation.Load(saved.Pack, saved.SaveJson());
                    if (Same(straight.SaveJson(), saved.SaveJson()) is { } difference) return $"seed {seed}, day {straight.Day}: {difference}";
                }
            }
            return null;
        });

        Check("nobody jumps, and all numbers stay sane", () =>
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var sim = World(seed);
                var last = new Dictionary<string, (double X, double Z, string Road)>();
                for (int step = 0; step < 365 * 24 * Simulation.StepsPerHour; step++)
                {
                    sim.Step();
                    var now = new Dictionary<string, (double X, double Z, string Road)>();
                    foreach (var g in sim.State.Groups)
                    {
                        var (x, z, hx, hz) = Travel.Where(sim, g);
                        if (!double.IsFinite(x + z + hx + hz)) return $"seed {seed}: {g.Kind} {g.Id} is nowhere";
                        string road = g.L < g.Path.Count - 1 ? sim.Graph.Edge(g.Path[g.L], g.Path[g.L + 1])!.Road : "";
                        now[g.Id] = (x, z, road);
                        // the fastest ship makes 113 metres in a step; going on board or ashore is a walk down to the harbour
                        if (last.TryGetValue(g.Id, out var was) && was.Road == road && road != "" && Math.Sqrt((x - was.X) * (x - was.X) + (z - was.Z) * (z - was.Z)) > 120)
                            return $"seed {seed}, step {step}: {g.Kind} {g.Id} jumped from ({was.X:0}, {was.Z:0}) to ({x:0}, {z:0})";
                    }
                    last = now;
                    if (step % 288 != 0) continue;
                    foreach (var s in sim.State.Settlements)
                    {
                        if (!(s.Population >= 0 && s.Population < 1000 && s.Morale is >= 0 and <= 100 && s.Defense >= 0)) return $"seed {seed}: {s.Name} has {s.Population} people, morale {s.Morale}, defence {s.Defense}";
                        if (s.Stock.Values.Any(n => !(n >= 0 && double.IsFinite(n)))) return $"seed {seed}: impossible stores at {s.Name}";
                        if (s.Vehicles != null && s.Vehicles.Values.Any(n => n < 0)) return $"seed {seed}: {s.Name} owns less than no boats";
                    }
                    if (sim.State.Settlements.GroupBy(s => s.Node).Any(g => g.Count() > 1)) return $"seed {seed}: two settlements in one place";
                }
            }
            return null;
        });

        Check("two players each have their own name and their own work", () =>
        {
            var sim = World(3);
            var heard = new List<SimEvent>();
            sim.On("*", e => { if (e.Player != null) heard.Add(e); });
            Player.Deed(sim, "Ala", "folk", -60, "stole a pig", "theft");
            Player.Deed(sim, "Ola", "folk", 20, "found a pig", "charity");
            if (!Player.HostileTo(sim, "Ala", "folk") || Player.HostileTo(sim, "Ola", "folk")) return "the village mixes them up";
            var elder = sim.Settlement("lipowo")!.People[0];
            if (!(elder.Likes["Ala"] < 0 && elder.Likes["Ola"] > 0)) return "the elder mixes them up";
            if (sim.Faction("folk")!.Rep("a stranger") != sim.Faction("folk")!.Welcome) return "a stranger pays for it";
            Job? job = null;
            for (int day = 0; day < 60 && job == null; day++) { sim.Advance(24); job = sim.State.Jobs?.Find(j => j.Faction == "folk" && j.Kind is "delivery" or "supply" && j.Faction == "folk"); }
            if (job == null) return "no work in two months";
            if (Jobs.Take(sim, "Ala", job.Id).Error == null) return "a thief got the job";
            if (Jobs.Take(sim, "Ola", job.Id).Error is { } why) return why;
            if (Jobs.Take(sim, "Ela", job.Id).Error == null) return "two people have the same job";
            if (Jobs.Complete(sim, "Ela", job.Id).Error == null || Jobs.GiveUp(sim, "Ela", job.Id).Error == null) return "somebody else finished or dropped it";
            var again = Simulation.Load(sim.Pack, sim.SaveJson());
            if (Jobs.Of(again, "Ola").Count != 1) return "the job is forgotten after loading";
            if (Jobs.Complete(sim, "Ola", job.Id) is { Error: { } no }) return no;
            var bought = Player.Trade(sim, "Ola", "lipowo", new() { ["food"] = double.NaN }, [], 100);
            if (bought.Error == null) return "sold NaN bread";
            if (Player.Trade(sim, "Ola", "lipowo", new() { ["food"] = -5 }, [], 100).Error == null) return "sold minus five loaves";
            return heard.All(e => e.Player is "Ala" or "Ola") ? null : "somebody else's news";
        });

        Check("a raid waits for the players who are there", () =>
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = World(seed);
                sim.SetFocus(["lipowo"]);
                SimEvent? attack = null;
                sim.On("raid.arrive", e => attack ??= e);
                for (int hour = 0; hour < 24 * 200 && attack == null; hour++) sim.Advance(1);
                if (attack == null) continue;
                Groups.ResolveRaid(sim, attack.Group!, new(false, 3, 1, "defenders", ["Ola"]));
                return sim.State.Log.Any(e => e.Type == "raid.result" && e.Text.Contains("stranger")) ? null : "nobody noticed the help";
            }
            return "nobody ever attacked";
        });

        Check("a step is quick enough to run beside the game", () =>
        {
            World(1).Advance(24 * 60); // let the compiler finish first
            var sim = World(2);
            var clock = new Stopwatch();
            var times = new List<double>();
            for (int step = 0; step < 730 * 24 * Simulation.StepsPerHour; step++) { clock.Restart(); sim.Step(); times.Add(clock.Elapsed.TotalMilliseconds); }
            times.Sort();
            int size = sim.SaveJson().Length / 1024;
            Console.WriteLine($"       half of the steps under {times[times.Count / 2]:0.000} ms, 99.9% under {times[(int)(times.Count * 0.999)]:0.00} ms, the slowest {times[^1]:0.0} ms; a save is {size} KB");
            return times[(int)(times.Count * 0.999)] < 2 ? null : "too slow";
        });

        Console.WriteLine(failed == 0 ? "Everything holds." : $"{failed} failed.");
        return failed;
    }
}
