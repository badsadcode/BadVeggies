using System.Diagnostics;
using Godot;

namespace BadVeggies.World;

/// <summary>"-- --shots folder --dig all" digs, heaps up, levels and mines in several places, checks what must never happen
/// and takes pictures on the way.</summary>
public sealed class DigTour(string folder)
{
    private sealed record Scene(string Name, Action Setup, Vector3 Eye, Vector3 Look, int Wait = 60, bool Hands = false);
    private readonly List<double> _strokes = [];
    private List<Scene>? _scenes;
    private int _at, _frames;
    private double _worstFrame;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Planting planting, Landmarks landmarks, Lodes lodes, Miner miner, Digger digger, Lumber lumber, Func<string> stats, bool settled)
    {
        _scenes ??= Plan(camera, island, planting, landmarks, lodes, miner, digger, lumber);
        if (_at >= _scenes.Count) return;
        var scene = _scenes[_at];
        if (_frames++ == 0)
        {
            atmosphere.Hour = 14.5f;
            camera.Flying = true;
            scene.Setup();
        }
        if (_frames > 1) _worstFrame = Math.Max(_worstFrame, view.GetProcessDeltaTime() * 1000);
        if (scene.Eye != Vector3.Zero)
        {
            var eye = digger.Caves?.Under(scene.Eye) != null ? scene.Eye : scene.Eye with { Y = Math.Max(scene.Eye.Y, island.HeightAt(scene.Eye.X, scene.Eye.Z) + 0.5f) };
            camera.Position = eye;
            camera.LookAt(scene.Look);
        }
        if (scene.Hands)
        {
            float delta = (float)view.GetProcessDeltaTime();
            camera.Flying = false;
            digger.Aim(delta);
            digger.Work(delta);
        }
        if (!settled || _frames < scene.Wait) return;
        if (scene.Hands) { GD.Print($"on the screen: {digger.Hint}"); digger.Press(null); digger.Hands.Restore(-1); digger.Rest(9); }
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, scene.Name + ".png"));
        GD.Print($"{scene.Name,-16} {stats()}");
        _frames = 0;
        if (++_at < _scenes.Count) return;
        _strokes.Sort();
        if (_strokes.Count > 0) GD.Print($"{_strokes.Count} strokes, half of them under {_strokes[_strokes.Count / 2]:0.00} ms, 99% under {_strokes[_strokes.Count * 99 / 100]:0.0} ms, the slowest {_strokes[^1]:0.0} ms; {island.Works!.All.Count} squares of 16 m");
        view.GetTree().Quit();
    }

    private List<Scene> Plan(Explorer camera, Island island, Planting planting, Landmarks landmarks, Lodes lodes, Miner miner, Digger digger, Lumber lumber)
    {
        var works = island.Works!;
        var scenes = new List<Scene>();
        GD.Print($"{lodes.All.Count} veins: {string.Join(", ", lodes.All.GroupBy(l => l.Mineral).Select(g => $"{g.Count()} {g.Key}"))}; {lodes.All.Count(l => l.Hidden)} hidden");
        var random = new Random(3);

        var meadow = Find((x, z) => Flat(x, z, 0.10f) && island.HeightAt(x, z) is > 9 and < 120 && !landmarks.Around(x, z, 20).Any() && island.Waterways.LevelAt(x, z) < 0 && !lodes.Around(x, z, 20).Any() && Biomes.At(x, z, 7) == Biome.Poland && island.Sample(island.Forest, x, z) < 0.1f && !planting.Around(new Vector3(x, 0, z), 9).Any(t => !t.Bush));
        Vector3 At(float x, float z, float up = 0) => new(meadow.X + x, island.Wild.HeightAt(meadow.X + x, meadow.Z + z) + up, meadow.Z + z);
        scenes.Add(new("1meadow", () => { }, At(0, 11, 4), At(0, 0), 200));
        scenes.Add(new("2stroke", () => Stroke(Job.Dig, meadow.X, meadow.Z), At(0, 6, 3), At(0, 0)));
        scenes.Add(new("3pit", () =>
        {
            for (int round = 0; round < 16; round++)
                for (float x = -4; x <= 4; x += 1) for (float z = -4; z <= 4; z += 1) if (x * x + z * z < 17) Stroke(Job.Dig, meadow.X + x, meadow.Z + z);
            GD.Print($"pit: {-works.At(meadow.X, meadow.Z):0.00} m deep; {(Stroke(Job.Dig, meadow.X, meadow.Z) == null ? "bedrock holds" : "PROBLEM still going down")}");
        }, At(0, 11, 5), At(0, 0, -2)));
        scenes.Add(new("4inside", () => { }, At(2, 2, -3.2f), At(-5, -5, -1)));
        scenes.Add(new("5walk", () =>
        {
            camera.Flying = false;
            camera.Stand(At(0, 0, 0.5f));
            for (int i = 0; i < 90; i++) camera.Walk(Vector3.Zero, false, 1 / 30f);
            float deep = camera.Feet.Y - At(0, 0).Y;
            int steps = 0;
            for (; steps < 900 && works.At(camera.Feet.X, camera.Feet.Z) < -0.05f; steps++) camera.Walk(new Vector3(4.2f, 0, 0), false, 1 / 30f);
            GD.Print($"somebody stands {-deep:0.0} m down and {(steps < 900 ? $"climbs out in {steps / 30f:0.0} s" : "PROBLEM is stuck")}");
        }, At(0, 11, 5), At(0, 0, -2)));
        scenes.Add(new("6mound", () =>
        {
            for (int round = 0; round < 14; round++) for (float x = -2; x <= 2; x += 1) for (float z = -2; z <= 2; z += 1) Stroke(Job.Raise, meadow.X + 12 + x, meadow.Z + z);
            GD.Print($"mound: {works.At(meadow.X + 12, meadow.Z):0.00} m high");
        }, At(12, 13, 5), At(12, 0, 1)));

        var hill = Find((x, z) => island.Wild.SlopeAt(x, z) is var (sx, sz) && MathF.Sqrt(sx * sx + sz * sz) is > 0.22f and < 0.35f && island.HeightAt(x, z) > 12 && island.Sample(island.Forest, x, z) < 0.1f && !planting.Around(new Vector3(x, 0, z), 9).Any(t => !t.Bush) && !landmarks.Around(x, z, 12).Any() && island.Waterways.LevelAt(x, z) < 0);
        var down = island.Wild.SlopeAt(hill.X, hill.Z) is var (hx, hz) ? new Vector3(-hx, 0, -hz).Normalized() : default;
        scenes.Add(new("7terrace", () =>
        {
            for (int round = 0; round < 8; round++) for (float x = -5; x <= 5; x += 1.5f) for (float z = -5; z <= 5; z += 1.5f) Stroke(Job.Flatten, hill.X + x, hill.Z + z, hill.Y);
            float uneven = 0;
            for (float x = -3; x <= 3; x += 0.5f) for (float z = -3; z <= 3; z += 0.5f) uneven = Math.Max(uneven, Math.Abs(island.HeightAt(hill.X + x, hill.Z + z) - hill.Y));
            GD.Print($"terrace: level to {uneven * 100:0.0} cm over 6 m, on a slope of {island.Wild.SlopeAt(hill.X, hill.Z)}");
        }, hill + down * 14 + down.Cross(Vector3.Up) * 9 + Vector3.Up * 5, hill, 200));

        var tree = planting.Around(meadow, 400).Where(t => !t.Bush && t.Species.Chopped != null && t.Species.Height * t.Transform.Basis.Scale.Y > 12 && Flat(t.Transform.Origin.X, t.Transform.Origin.Z, 0.2f)).MinBy(t => t.Transform.Origin.DistanceTo(meadow))!;
        var root = tree.Transform.Origin;
        scenes.Add(new("8tree", () =>
        {
            for (int round = 0; round < 5; round++) for (float x = -4; x <= 4; x += 1) for (float z = -4; z <= 4; z += 1) Stroke(Job.Dig, root.X + x, root.Z + z);
            GD.Print($"tree: the ground under {tree.Species.Name} moved {works.At(root.X, root.Z):0.00} m, next to it {works.At(root.X + 3, root.Z):0.0} m");
        }, root + new Vector3(3, 3.5f, 11), root + Vector3.Up, 200));
        scenes.Add(new("9stump", () =>
        {
            var hit = lumber.Touch(tree);
            for (int i = 0; i < hit.Needed; i++) lumber.Strike(hit, Vector3.Right);
        }, root + new Vector3(3, 3.5f, 11), root + Vector3.Up, 500));

        // A river's bank, and a beach.
        var bend = island.Waterways.Rivers.SelectMany(r => r).Where(b => b.Level is > 4 and < 60 && b.Half > 3 && Flat(b.X, b.Z, 0.5f)).OrderBy(b => new Vector2(b.X - meadow.X, b.Z - meadow.Z).Length()).First();
        var bank = new Vector3(bend.X, bend.Level, bend.Z);
        scenes.Add(new("11river", () =>
        {
            int dry = 0;
            float lowest = 99;
            for (int round = 0; round < 12; round++) for (float x = -14; x <= 14; x += 1) for (float z = -14; z <= 14; z += 1) Stroke(Job.Dig, bank.X + x, bank.Z + z);
            for (float x = -14; x <= 14; x += 0.5f)
                for (float z = -14; z <= 14; z += 0.5f)
                {
                    float px = bank.X + x, pz = bank.Z + z, level = island.Waterways.LevelAt(px, pz), h = island.HeightAt(px, pz);
                    if (level < 0.04f || island.Wild.HeightAt(px, pz) < level) continue;
                    lowest = Math.Min(lowest, h - level);
                    if (h < level) dry++;
                }
            GD.Print($"river: {(dry == 0 ? "no hole" : $"PROBLEM {dry} spots")} below its water; the lowest bank is {lowest:0.00} m above it");
        }, bank + new Vector3(12, 9, 20), bank, 200));
        var beach = Find((x, z) => island.HeightAt(x, z) is > 1.2f and < 1.8f && Flat(x, z, 0.12f) && !Island.IsInlet(x, z) && !landmarks.Around(x, z, 12).Any());
        scenes.Add(new("12beach", () =>
        {
            for (int round = 0; round < 10; round++) for (float x = -3; x <= 3; x += 1) for (float z = -3; z <= 3; z += 1) Stroke(Job.Dig, beach.X + x, beach.Z + z);
            GD.Print($"beach: {island.DepthAt(beach.X, beach.Z):0.0} m of water in a hole {-works.At(beach.X, beach.Z):0.0} m deep");
        }, beach + new Vector3(6, 6, 10), beach, 200));

        // Ore: as it lies, dug free, and mined to the last chunk.
        foreach (string mineral in new[] { "copper", "iron" })
        {
            var lode = lodes.All.First(l => l.Mineral == mineral);
            var middle = lode.At.Origin;
            float far = lode.Radius + 6;
            Vector3 eye = middle + new Vector3(far * 0.5f, far * 0.55f, far * 0.9f), look = middle + Vector3.Down;
            scenes.Add(new($"{mineral}1lies", () => GD.Print($"{mineral} at {middle.X:0},{middle.Z:0}, {new Vector2(middle.X - Settlement.X, middle.Z - Settlement.Z).Length():0} m from the village"), eye, look, 260));
            scenes.Add(new($"{mineral}2free", () =>
            {
                int count = 0;
                for (int round = 0; round < 14; round++)
                    for (float x = -far + 3; x <= far - 3; x += 1.2f) for (float z = -far + 3; z <= far - 3; z += 1.2f) if (x * x + z * z < (far - 3) * (far - 3) && Stroke(Job.Dig, middle.X + x, middle.Z + z) != null) count++;
                GD.Print($"{mineral}: dug free in {count} strokes, {(miner.Hanging(lode) == 0 ? "and it rests on the ground" : "PROBLEM it hangs in the air")}");
            }, eye, look, 120));
            scenes.Add(new($"{mineral}3hit", () => Hit(1, 1), eye, look, 30));
            scenes.Add(new($"{mineral}3walk", () =>
            {
                int inside = 0;
                for (int k = 0; k < 8; k++)
                {
                    var side = new Vector3(MathF.Cos(k * MathF.Tau / 8), 0, MathF.Sin(k * MathF.Tau / 8));
                    var start = middle + side * (lode.Radius + 1);
                    camera.Flying = false;
                    camera.Stand(start with { Y = island.HeightAt(start.X, start.Z) + 0.2f });
                    for (int i = 0; i < 150; i++) camera.Walk(side * -4.2f, false, 1 / 30f);
                    var chest = camera.Feet + Vector3.Up * 1.1f;
                    if (miner.Bodies(chest.X, chest.Z, 1).Any(b => Rocks.Contains(b.Faces(), chest))) inside++;
                }
                GD.Print($"{mineral}: {(inside == 0 ? "it stops people from all 8 sides" : $"PROBLEM {inside} of 8 walk into it")}");
            }, eye, look, 30));
            scenes.Add(new($"{mineral}4half", () => Hit(12, 3), eye, look, 160));
            scenes.Add(new($"{mineral}5gone", () => Hit(400, 3), eye, look, 260));
            scenes.Add(new($"{mineral}6after", () => GD.Print($"{mineral}: {miner.QuarryOf(lode)!.Left} chunks left, {miner.Collapsing} falling, {miner.Lying} lumps lying about"), eye, look));

            scenes.Add(new($"{mineral}7deeper", () =>
            {
                for (int round = 0; round < 12; round++) for (float x = -2; x <= 2; x += 1) for (float z = -2; z <= 2; z += 1) Stroke(Job.Dig, middle.X + x, middle.Z + z);
                GD.Print($"{mineral}: where it lay the ground is now {-works.At(middle.X, middle.Z):0.0} m down");
            }, eye, look));

            void Hit(int chunks, int blows)
            {
                for (int n = 0; n < chunks; n++)
                {
                    // From wherever somebody could stand.
                    float a = n * 2.4f;
                    var from = middle + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * lode.Radius;
                    from.Y = island.HeightAt(from.X, from.Z) + 1.75f;
                    var pieces = Rocks.Pieces(lode.Rock).Chunks;
                    int goal = Enumerable.Range(0, pieces.Count).Where(c => miner.QuarryOf(lode)?.Gone[c] != true).OrderBy(c => (lode.At * pieces[c].At).DistanceTo(from)).FirstOrDefault(-1);
                    if (goal < 0) return;
                    var way = lode.At * pieces[goal].At - from;
                    if (miner.Aim(from, way.Normalized(), way.Length() + 3) is not { } spot) continue;
                    for (int b = 0; b < blows; b++) miner.Strike(spot);
                }
                GD.Print($"{mineral}: {miner.QuarryOf(lode)?.Left} of {Rocks.Pieces(lode.Rock).Chunks.Count} chunks left, {miner.Collapsing} falling");
            }
        }

        // With the tools in hand.
        var plot = meadow + new Vector3(-13, 0, 3);
        plot.Y = island.HeightAt(plot.X, plot.Z);
        Vector3 stand = plot + new Vector3(0, 1.75f, 2.4f);
        scenes.Add(new("13spade", () => { digger.Hands.Take(Craft.Spade); digger.Press(null); }, stand, plot, 60, true));
        scenes.Add(new("14digging", () => { digger.Hands.Take(Craft.Spade); digger.Press(Job.Dig); }, stand, plot, 100, true));
        scenes.Add(new("15bedrock", () => { digger.Hands.Take(Craft.Spade); for (int i = 0; i < 40; i++) Stroke(Job.Dig, plot.X, plot.Z); digger.Press(Job.Dig); }, stand + new Vector3(0, -1.6f, -1.4f), plot + Vector3.Down * 3, 100, true));
        foreach (var cave in digger.Caves?.All ?? [])
        {
            // Above it nobody gets through, however long they dig, and at the mouth the ground stays as it is.
            scenes.Add(new($"{cave.Name}0above", () =>
            {
                float closest = 99, moved = 0;
                foreach (var p in cave.Paths.SelectMany(p => p).Append(cave.Mouth))
                    for (int round = 0; round < 14; round++) for (float x = -2; x <= 2; x += 1) for (float z = -2; z <= 2; z += 1) Stroke(Job.Dig, p.X + x, p.Z + z);
                foreach (var p in cave.Paths.SelectMany(p => p))
                {
                    if (cave.Keeps(p.X, p.Z)) { moved = Math.Max(moved, Math.Abs(works.At(p.X, p.Z))); continue; }
                    if (cave.Ceiling(p + Vector3.Up) is var roof && float.IsFinite(roof)) closest = Math.Min(closest, island.HeightAt(p.X, p.Z) - roof);
                }
                GD.Print($"{cave.Name}: {closest:0.0} m of rock left between the deepest hole and a passage; the ground at the mouth moved {moved:0.00} m");
            }, cave.Mouth + cave.Basis.Z * 14 + Vector3.Up * 12, cave.Mouth - cave.Basis.Z * 6, 200));
            var vein = cave.Places.Where(p => p.Kind == "ore" && cave.DaylightAt(cave.Transform * p.At) < 0.1f).OrderBy(p => Math.Abs(p.Normal.Y)).First();
            Vector3 at = cave.Transform * vein.At, off = (cave.Basis * vein.Normal) with { Y = 0 };
            var eye = at + off.Normalized() * 1.6f;
            eye.Y = cave.Floor(eye) + 1.75f;
            scenes.Add(new($"{cave.Name}1vein", () => { }, eye, at, 260));
            scenes.Add(new($"{cave.Name}2hand", () => { digger.Hands.Take(Craft.Pickaxe); digger.Press(null); }, eye, at, 60, true));
            scenes.Add(new($"{cave.Name}3mined", () => { digger.Hands.Take(Craft.Pickaxe); digger.Press(Job.Dig); }, eye, at, 200, true));
            scenes.Add(new($"{cave.Name}4lumps", () => GD.Print($"{cave.Name}: the {vein.Mineral} is {(vein.Gone ? "out" : "still in the wall, PROBLEM")}, {miner.Lying} lumps lying about, pack: {miner.Pack}"), eye, at with { Y = eye.Y - 1.6f }, 60));
            scenes.Add(new($"{cave.Name}5tunnel", () => { digger.Hands.Take(Craft.Pickaxe); digger.Press(Job.Dig); }, eye, at, 500, true));
            var gate = cave.Mouth + cave.Basis.Z * 3.4f;
            scenes.Add(new($"{cave.Name}6gate", () => { digger.Hands.Take(Craft.Spade); digger.Press(Job.Dig); }, gate with { Y = island.HeightAt(gate.X, gate.Z) + 1.75f }, cave.Mouth + cave.Basis.Z * 1.5f + Vector3.Down * 0.3f, 100, true));
        }
        var tin = lodes.All.First(l => l.Mineral == "tin");
        var by = tin.At.Origin + new Vector3(0, 0, tin.Radius + 0.4f);
        scenes.Add(new("16tin", () => { }, by + Vector3.Up * (island.HeightAt(by.X, by.Z) - by.Y + 2.2f) + Vector3.Back * 5, tin.At.Origin, 260));
        scenes.Add(new("17pick", () => { digger.Hands.Take(Craft.Pickaxe); digger.Press(null); }, tin.At.Origin + new Vector3(0, 1.9f, tin.Radius - 0.9f), tin.At.Origin + Vector3.Up * 0.3f, 60, true));
        var iron = lodes.All.First(l => l.Mineral == "iron" && l.Hidden && l != lodes.All.First(o => o.Mineral == "iron"));
        scenes.Add(new("18clue", () => { }, iron.At.Origin + new Vector3(1, 2.4f, 4.5f), iron.At.Origin, 260));

        scenes.Add(new("20anywhere", () =>
        {
            // Strokes all over the island, many to a place, and then every rule once more.
            int tried = 0, moved = 0;
            for (int place = 0; place < 60; place++)
            {
                var p = Find((x, z) => island.HeightAt(x, z) > -1);
                for (int k = 0; k < 60; k++, tried++)
                    if (Stroke((Job)random.Next(3), p.X + (random.NextSingle() - 0.5f) * 9, p.Z + (random.NextSingle() - 0.5f) * 9, p.Y + random.NextSingle() * 4 - 2) != null) moved++;
            }
            float most = 0, steep = 0, seam = 0, village = 0;
            int trees = 0;
            foreach (var t in works.All)
                for (int j = 0; j < Earthworks.Side; j++)
                    for (int i = 0; i < Earthworks.Side; i++)
                    {
                        float x = t.X * 16 + i * 0.5f - Island.Width / 2, z = t.Z * 16 + j * 0.5f - Island.Width / 2, by = t.By[j * Earthworks.Side + i];
                        most = Math.Max(most, Math.Abs(by));
                        seam = Math.Max(seam, Math.Abs(works.At(x, z) - by));
                        if (by != 0) steep = Math.Max(steep, Math.Max(Math.Abs(island.HeightAt(x + 0.5f, z) - island.HeightAt(x, z)), Math.Abs(island.HeightAt(x, z + 0.5f) - island.HeightAt(x, z))) * 2);
                    }
            foreach (var t in works.All)
                foreach (var p in planting.Around(new Vector3(t.X * 16 + 8 - Island.Width / 2, 0, t.Z * 16 + 8 - Island.Width / 2), 11)) if (!p.Bush && Math.Abs(works.At(p.Transform.Origin.X, p.Transform.Origin.Z)) > 0.02f)
                    {
                        trees++;
                        GD.Print($"{p.Species.Name} at {p.Transform.Origin.X:0.0}, {p.Transform.Origin.Z:0.0} lost {works.At(p.Transform.Origin.X, p.Transform.Origin.Z):0.00} m of ground; size {p.Transform.Basis.Scale.Y:0.00}, radius {p.Species.Chopped?.Radius}, {planting.Around(p.Transform.Origin, 1).Count()} plants there, on a sample {works.At(MathF.Round(p.Transform.Origin.X * 2) / 2, MathF.Round(p.Transform.Origin.Z * 2) / 2):0.00}");
                    }
            GD.Print($"{moved} of {tried} random strokes moved something; furthest from the first ground {most:0.00} m, steepest {steep:0.00}, squares differ by {seam * 1000:0.0} mm at their borders, {trees} trees lost their ground");
        }, Vector3.Zero, Vector3.Zero));
        // "--dig caves" does only what happens in and above them.
        if (Capture.Option("--dig") == "caves") scenes.RemoveAll(s => digger.Caves?.All.Any(c => s.Name.StartsWith(c.Name)) != true);
        return scenes;

        Change? Stroke(Job job, float x, float z, float level = 0)
        {
            var clock = Stopwatch.StartNew();
            var change = digger.Work(job, x, z, level);
            _strokes.Add(clock.Elapsed.TotalMilliseconds);
            return change;
        }
        bool Flat(float x, float z, float most) => island.Wild.SlopeAt(x, z) is var (sx, sz) && sx * sx + sz * sz < most * most;
        Vector3 Find(Func<float, float, bool> good)
        {
            for (int i = 0; i < 200000; i++)
            {
                float x = (random.NextSingle() - 0.5f) * 7000, z = (random.NextSingle() - 0.5f) * 7000;
                if (island.HeightAt(x, z) > -1 && new Vector2(x - Settlement.X, z - Settlement.Z).Length() > 260 && good(x, z)) return new Vector3(x, island.HeightAt(x, z), z);
            }
            throw new InvalidOperationException("No such place on the island");
        }
    }
}
