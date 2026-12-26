using System.Diagnostics;
using System.Text;
using SaltAndTimber;
using SaltAndTimber.Lab;

// Runs the living world as text. From demo/:
//   dotnet run -c Release --project factions/lab -- routes            find the way for every route again (after editing world.json)
//   dotnet run -c Release --project factions/lab -- news [seed] [days]   what people hear in that time
//   dotnet run -c Release --project factions/lab -- years [seeds] [years]   how many worlds turn out, in numbers
//   dotnet run -c Release --project factions/lab -- check             the things that must hold
Console.OutputEncoding = Encoding.UTF8;
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
string folder = Directory.Exists("factions") ? "factions" : throw new DirectoryNotFoundException("Run this from the demo folder");
string Read(string name) => File.ReadAllText(Path.Combine(folder, name));
string what = args.ElementAtOrDefault(0) ?? "news";

switch (what)
{
    case "routes":
    {
        var world = SaltAndTimber.Json.Read<Scenario>(Read("world.json"));
        var found = Routes.Find(".godot/badveggies_island.bin", world);
        File.WriteAllText(Path.Combine(folder, "routes.json"), "[\n" + string.Join(",\n", found.Select(SaltAndTimber.Json.Write)) + "\n]\n");
        foreach (var r in found) Console.WriteLine($"{r.A,-11}{r.B,-11}{r.Km,6:0.0} km  {r.Way.Length / 2} points");
        break;
    }
    case "news":
    {
        var (pack, world) = Realm.Load(Read, args.ElementAtOrDefault(1) ?? "1");
        var sim = Simulation.Create(pack, world);
        double days = double.Parse(args.ElementAtOrDefault(2) ?? "120");
        int trips = 0;
        sim.On("*", e =>
        {
            if (e.Type is "caravan.depart" or "patrol.depart" or "person.new" || (args.Contains("--all") ? false : e.Type == "caravan.arrive")) { trips++; return; }
            Console.WriteLine($"day {Math.Floor(e.Hour / 24) + 1,4} {e.Hour % 24,2:00}:{e.Hour * 60 % 60:00}  {e.Text}");
        });
        for (int day = 1; day <= days; day++)
        {
            sim.Advance(24);
            if (day % 30 == 0) Console.WriteLine($"──────── day {day}: {string.Join(", ", sim.State.Settlements.Select(s => $"{s.Name} {s.Population} ({s.Faction})"))}; {trips} trips nobody talks about");
            if (day % 30 == 0) trips = 0;
        }
        break;
    }

    case "years":
    {
        int seeds = int.Parse(args.ElementAtOrDefault(1) ?? "10"), years = int.Parse(args.ElementAtOrDefault(2) ?? "1");
        string[] kinds = ["caravan.arrive", "caravan.lost", "raid.depart", "raid.result", "settlement.captured", "settlement.founded", "settlement.abandoned", "faction.destroyed", "faction.returned", "stance", "goal.new", "goal.reached", "famine", "shortage", "event", "person.died"];
        Console.WriteLine("seed " + string.Join(" ", kinds.Select(k => k.Split('.')[^1][..Math.Min(8, k.Split('.')[^1].Length)].PadLeft(8))) + "   ms/year  slowest step   who is left");
        for (int seed = 1; seed <= seeds; seed++)
        {
            var (pack, world) = Realm.Load(Read, seed.ToString());
            var sim = Simulation.Create(pack, world);
            var count = kinds.ToDictionary(k => k, _ => 0);
            sim.On("*", e => { if (count.ContainsKey(e.Type)) count[e.Type]++; });
            double worst = 0;
            var clock = Stopwatch.StartNew();
            for (long step = 0; step < 365L * years * 24 * Simulation.StepsPerHour; step++)
            {
                double before = clock.Elapsed.TotalMilliseconds;
                sim.Step();
                worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds - before);
            }
            Console.WriteLine($"{seed,4} " + string.Join(" ", kinds.Select(k => $"{count[k] / (double)years,8:0.#}")) + $"  {clock.Elapsed.TotalMilliseconds / years,8:0}  {worst,9:0.0} ms   "
                + string.Join(", ", sim.State.Factions.Where(f => f.IsAlive).Select(f => $"{f.Id} {string.Join("+", sim.SettlementsOf(f.Id).Select(s => s.Population))}")));
        }
        break;
    }

    case "check": return Checks.Run(Read);

    default: throw new ArgumentException($"I don't know \"{what}\". See the top of factions/lab/Program.cs");
}
return 0;
