using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// "-- --shots folder --save file --remember act" changes something of everything, saves, and takes pictures. The same with "look", started
/// after that, reads the save, compares what it got with what is in the file, and takes the same pictures.
/// "board" and "helm" read a save, get on a ship and save again.
/// </summary>
public sealed class SaveTour(string folder, string mode, Saves saves, Func<SaveGame> take, Voyages voyages, Homes homes, Gear gear, Pack pack, Belongings belongings, Sawmill sawmill, Furniture furniture, Skills skills, Market market, Forge forge)
{
    public required Catches Catches { get; init; }
    private readonly List<(string Name, Vector3 Eye, Vector3 Look)> _places = [];
    private int _frames, _at = -1;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Planting planting, Farm farm, Picker picker, Lodes lodes, Miner miner, Digger digger, Lumber lumber, Fleet fleet, Caves caves, bool settled)
    {
        if (_at < 0)
        {
            if (_frames++ == 0)
            {
                if (mode == "act") Act(camera, island, planting, farm, picker, lodes, miner, digger, lumber, fleet, caves);
                else if (mode is "board" or "helm")
                {
                    var ship = mode == "board" ? voyages.Next()! : fleet.Ships.First(s => s.Led == null && s.Model.Kind == "sloop");
                    fleet.Board(ship);
                    camera.Flying = false;
                    if (mode == "helm") fleet.TakeHelm(ship);
                    GD.Print($"on board the {ship.Model.Kind} at {ship.Position.Round()}: {ship.Story}");
                }
                else Compare(saves.Loaded ?? throw new InvalidOperationException("nothing to look at"), take(), "after reading");
                atmosphere.Hour = 14;
            }
            if (_frames < 600) return; // trees fall, lumps come to rest
            if (mode != "look")
            {
                GD.Print("taking it five times: " + string.Join(", ", Enumerable.Range(0, 5).Select(_ => { var one = Stopwatch.StartNew(); take(); return $"{one.Elapsed.TotalMilliseconds:0.0}"; })) + " ms");
                var clock = Stopwatch.StartNew();
                var save = take();
                double taken = clock.Elapsed.TotalMilliseconds;
                saves.Write(save);
                double held = clock.Elapsed.TotalMilliseconds;
                saves.Finish();
                GD.Print($"saved: {taken:0.0} ms to take, {held - taken:0.0} ms to hand over, {clock.Elapsed.TotalMilliseconds - held:0} ms on the other thread, {new FileInfo(saves.Where).Length / 1024.0:0} KB. {saves.Problem}");
                foreach (var part in JsonSerializer.SerializeToNode(save.World, SaltAndTimber.Json.Options)!.AsObject()) GD.Print($"   {part.Key}: {part.Value!.ToJsonString().Length / 1024.0:0.0} KB before zipping");
                if (mode != "act") { GD.Print($"feet {camera.Feet.Round()}, aboard {fleet.Aboard?.Model.Kind}"); view.GetTree().Quit(); _frames = int.MinValue; return; }
                Future();
            }
            Plan(island, planting, lodes, caves, fleet, take());
            _at = 0; _frames = 0;
            return;
        }
        var (name, eye, look) = _places[_at];
        camera.Flying = true;
        camera.Position = eye;
        camera.LookAt(look);
        if (!settled || _frames++ < 90) return;
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
        _frames = 0;
        if (++_at < _places.Count) return;
        view.GetTree().Quit();
        _at = _places.Count - 1;
    }

    /// <summary>A world that was saved and read has to go on exactly like one that was not.</summary>
    private void Future()
    {
        var (pack, _) = SaltAndTimber.Realm.Load(name => Godot.FileAccess.GetFileAsString("res://factions/" + name));
        string now = voyages.Sim.SaveJson();
        var one = SaltAndTimber.Simulation.Load(pack, now);
        for (int day = 0; day < 60; day++)
        {
            voyages.Sim.Advance(24);
            one.Advance(24);
            if (voyages.Sim.SaveJson() == one.SaveJson()) continue;
            GD.Print($"PROBLEM: the factions go another way from day {day + 1} on");
            Differences(JsonNode.Parse(voyages.Sim.SaveJson())!, JsonNode.Parse(one.SaveJson())!, "", 8);
            return;
        }
        GD.Print("the factions go the same way for 60 days");
    }

    private static void Compare(SaveGame file, SaveGame now, string when)
    {
        now.Saved = file.Saved;
        JsonNode a = JsonSerializer.SerializeToNode(file, SaltAndTimber.Json.Options)!, b = JsonSerializer.SerializeToNode(now, SaltAndTimber.Json.Options)!;
        int found = Differences(a, b, "", 12);
        GD.Print(found == 0 ? $"{when}: everything is as it was saved" : $"PROBLEM {when}: {found} differences");
    }

    private static int Differences(JsonNode? a, JsonNode? b, string where, int show)
    {
        int found = 0;
        switch (a, b)
        {
            case (JsonObject x, JsonObject y):
                foreach (string key in x.Select(p => p.Key).Union(y.Select(p => p.Key)).ToList()) found += Differences(x[key], y[key], $"{where}/{key}", show - found);
                return found;
            case (JsonArray x, JsonArray y) when x.Count == y.Count:
                for (int i = 0; i < x.Count; i++) found += Differences(x[i], y[i], $"{where}[{i}]", show - found);
                return found;
        }
        if (JsonNode.DeepEquals(a, b)) return 0;
        // Rounding, and the frame that has passed since.
        if (a?.GetValueKind() == JsonValueKind.Number && b?.GetValueKind() == JsonValueKind.Number && Math.Abs((double)a - (double)b) < 0.01) return 0;
        if (show > 0) GD.Print($"   {where}: {Short(a)} is now {Short(b)}");
        return 1;
        static string Short(JsonNode? n) => n?.ToJsonString() is { } s ? s.Length > 90 ? s[..90] + "..." : s : "nothing";
    }

    private static readonly Vector3 Meadow = new(820, 0, 560);

    private void Act(Explorer camera, Island island, Planting planting, Farm farm, Picker picker, Lodes lodes, Miner miner, Digger digger, Lumber lumber, Fleet fleet, Caves caves)
    {
        // Trees in every state there is.
        var trees = planting.Around(Meadow, 60).Where(t => t.Species.Chopped != null).OrderBy(t => t.Transform.Origin.DistanceSquaredTo(Meadow)).Take(7).ToList();
        for (int i = 0; i < trees.Count; i++)
        {
            var tree = lumber.Touch(trees[i]);
            int blows = i == 0 ? 2 : tree.Needed;
            for (int k = 0; k < blows; k++) lumber.Strike(tree, new Vector3(1, 0, 0.4f * i));
            if (i is 3 or 4 or 5) _split.Add(tree);
        }
        GD.Print($"{trees.Count} trees: one with a notch, {_split.Count} to split");
        camera.GetTree().CreateTimer(7).Timeout += () =>
        {
            foreach (var tree in _split.Where(t => t.State == Lumber.State.Down)) for (int k = 0; k < 3; k++) lumber.Strike(tree, Vector3.Forward);
            // One stump comes out of the ground.
            var root = trees[3].Transform.Origin;
            for (int k = 0; k < 14; k++) for (int j = 0; j < 7; j++) digger.Work(Job.Dig, root.X + MathF.Cos(j) * (j == 0 ? 0 : 1.3f), root.Z + MathF.Sin(j) * (j == 0 ? 0 : 1.3f), 0);
        };

        // A pit, and a heap beside it.
        for (int k = 0; k < 9; k++)
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++) { digger.Work(Job.Dig, Meadow.X + x, Meadow.Z + z, 0); if (k < 5) digger.Work(Job.Raise, Meadow.X + 11 + x * 0.7f, Meadow.Z + z * 0.7f, 0); }
        GD.Print($"the pit is {-island.Works!.At(Meadow.X, Meadow.Z):0.0} m deep");

        foreach (var ripe in farm.Around(new Vector3(571, 0, 637), 9).Take(30).ToList()) picker.Pick(ripe);
        GD.Print($"picked {pack}");

        // The first vein loses some of its chunks, the hidden one is dug free.
        var lode = lodes.All[0];
        var chunks = Rocks.Pieces(lode.Rock).Chunks;
        foreach (int c in Enumerable.Range(0, chunks.Count).OrderByDescending(c => chunks[c].At.Y).Take(chunks.Count / 2)) for (int k = 0; k < 3; k++) miner.Strike(new Miner.Spot(lode, c, 1, lode.At * chunks[c].At));
        GD.Print($"{miner.Lying} lumps lie about, {miner.QuarryOf(lode)!.Left} of {chunks.Count} chunks are left");

        foreach (var cave in caves.All)
        {
            var vein = cave.Places.First(p => p.Kind == "ore");
            for (int k = 0; k < 8 && !vein.Gone; k++) caves.Strike(new Caves.Spot(cave, cave.Transform * (vein.At - vein.Normal * 0.15f * k), vein, true), Vector3.Zero);
            var path = cave.Paths[0];
            var start = path[path.Length * 2 / 3];
            for (int k = 0; k < 9; k++) for (int h = 0; h < 4; h++) cave.Dig(start + cave.Basis.X * k * 0.45f + Vector3.Up * (0.4f + h * 0.5f), 0.62f);
        }

        // Something is put down in the meadow.
        pack.Add("pumpkin", 3);
        pack.Add("copper_ore", 7);
        camera.Flying = false;
        camera.Stand(new Vector3(Meadow.X + 6, island.HeightAt(Meadow.X + 6, Meadow.Z + 8), Meadow.Z + 8));
        GD.Print($"put down: {belongings.Drop(Items.Get("pumpkin"), 2) ?? "2 pumpkins"}");

        // A chest with something in it, and a bench.
        furniture.Restore([new("chest", "oak", [Meadow.X + 9, island.HeightAt(Meadow.X + 9, Meadow.Z + 12), Meadow.Z + 12], 0.4f, [new("copper_ore", 5), new("apple", 3)], "masterwork"), new("bench", "birch", [Meadow.X + 6.5f, island.HeightAt(Meadow.X + 6.5f, Meadow.Z + 12), Meadow.Z + 12], -0.3f, [])]);

        var stool = Designs.Find("stool")!;
        skills.Built(stool, Woods.All[0]);
        skills.TookApart(stool, Woods.All[0]);

        Catches.Add(Fish.All[3], 88);
        Catches.Add(Fish.All[3], 71);

        pack.Coins = 37;
        market.Buy(Items.Get("oak_plank"), 13);

        // A log on the bench, half sawn.
        var oak = planting.Around(new Vector3(Settlement.X, 0, Settlement.Z), 400).First(t => t.Species.Name.StartsWith("oak"));
        lumber.Touch(oak);
        sawmill.Put(oak, 2);
        for (int k = 0; k < 95; k++) sawmill.Saw(0.1f);
        GD.Print($"sawn: {sawmill.Store()}");

        gear.Use(new Made(Craft.Axe, Metal.Bronze, Qualities.Find("fine")));
        gear.Use(new Made(Craft.Spade, Metal.Steel, Qualities.Find("common")));
        digger.Hands.Take(Craft.Spade);
        gear.Add(new Made(Craft.Axe, Metal.Bronze, Qualities.Find("crude")));
        skills.Forged(Craft.Axe, Metal.Bronze);
        forge.Begin(Craft.Pickaxe, Metal.Steel);
        forge.Try(6, 5);
        gear.Begin(Craft.Pickaxe, Metal.Iron);
        homes.Restore([.. homes.All.Take(2).SelectMany(h => new[] { h.At.Origin.X, h.At.Origin.Z })]);
        fleet.Ships.First(s => s.Led == null && s.Model.Kind == "sloop").Put(new Vector2(480, 930), 1);
        // Somebody is on the open sea when it is saved.
        for (int step = 0; step < 12 * 24 * 40 && !voyages.Sim.State.Groups.Any(g => g.Travel is "longship" or "knarr" or "cog" && SaltAndTimber.Systems.Travel.Covered(voyages.Sim, g) is > 1200 and < 1500); step++) voyages.Sim.Step();
    }

    private readonly List<Lumber.Tree> _split = [];

    private void Plan(Island island, Planting planting, Lodes lodes, Caves caves, Fleet fleet, SaveGame now)
    {
        Vector3 On(float x, float z, float up) => new(x, island.HeightAt(x, z) + up, z);
        _places.Add(("1meadow", On(Meadow.X + 4, Meadow.Z + 34, 14), On(Meadow.X + 4, Meadow.Z, 0)));
        _places.Add(("2pit", On(Meadow.X + 5, Meadow.Z + 14, 5), On(Meadow.X + 4, Meadow.Z, 0)));
        _places.Add(("2furniture", On(Meadow.X + 8, Meadow.Z + 16, 1.8f), On(Meadow.X + 8, Meadow.Z + 12, 0.4f)));
        _places.Add(("3field", On(566, 634, 2.2f), On(575, 640, 0.5f)));
        var wood = now.World.Wood;
        foreach (var (name, i, j) in wood.Trees.Select((t, k) => ($"3tree{k}_{t.State}", t.I, t.J)).Concat(wood.Stumps.Select((s, k) => ($"3stump{k}", s.I, s.J))))
        {
            var root = planting.First((i, j))!.Transform.Origin;
            // From the side with the most room.
            var eye = Enumerable.Range(0, 12).Select(k => root + new Vector3(MathF.Cos(k * 0.52f), 0, MathF.Sin(k * 0.52f)) * 5).MaxBy(p => planting.Around(p, 9).Where(t => t.Spot != (i, j)).Select(t => new Vector2(t.Transform.Origin.X - p.X, t.Transform.Origin.Z - p.Z).Length()).DefaultIfEmpty(9).Min());
            _places.Add((name, On(eye.X, eye.Z, 1.8f), root + Vector3.Up * 0.6f));
        }
        var lode = lodes.All[0].At.Origin;
        _places.Add(("4vein", On(lode.X, lode.Z + 8, 3), lode));
        foreach (var cave in caves.All)
        {
            var path = cave.Paths[0];
            var start = path[path.Length * 2 / 3];
            _places.Add(("5" + cave.Name, start + Vector3.Up * 1.6f - cave.Basis.X * 0.6f, start + cave.Basis.X * 3 + Vector3.Up * 1.1f));
        }
        var sloop = fleet.Ships.First(s => s.Led == null && s.Model.Kind == "sloop").Position;
        _places.Add(("7saw", sawmill.Stance with { Y = island.HeightAt(sawmill.Stance.X, sawmill.Stance.Z) + 1.7f }, sawmill.Middle));
        _places.Add(("6sloop", new Vector3(sloop.X + 18, 6, sloop.Z + 14), sloop));
    }
}
