using Godot;

namespace BadVeggies.World;

/// <summary>
/// Checks the animals. "-- --shots folder --animals census" counts everybody on the island and lets a part of them live for a
/// minute while somebody walks through each herd, looking for animals that end up inside trees, walls or water. "--animals poses"
/// lines up the movements of every kind, "--animals leaps" shows who comes out of the water, "--animals wild" visits each where it lives; "--animals wild:lion,crow" only those, and likewise for the other two.
/// </summary>
public sealed class AnimalTour(string folder, string wanted)
{
    private readonly string _mode = wanted.Split(':')[0];
    private readonly string[] _only = wanted.Contains(':') ? wanted.Split(':')[1].Split(',') : [];
    private List<string>? _kinds;
    private int _at, _frames;
    private bool _over;
    private Dictionary<string, Animal>? _found;
    private readonly List<double> _times = [];

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Wildlife wildlife, bool settled)
    {
        if (_over) return;
        _kinds ??= [.. wildlife.Models.Keys.Where(k => _only.Length == 0 || _only.Contains(k)).Order()];
        if (_mode == "census") Census(wildlife, _kinds);
        else if (_at >= _kinds.Count) GD.Print($"{_kinds.Count} kinds; frame average {_times.DefaultIfEmpty().Average():0.0} ms, worst {_times.DefaultIfEmpty().Max():0.0}");
        else
        {
            if (_mode == "leaps") Leaps(view, camera, atmosphere, island, wildlife, settled);
            else if (_mode == "poses") Poses(view, camera, atmosphere, island, wildlife);
            else Visit(view, camera, atmosphere, island, wildlife, settled);
            return;
        }
        _over = true;
        view.GetTree().Quit();
    }

    private void Poses(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Wildlife wildlife)
    {
        var model = wildlife.Models[_kinds![_at]];
        var spot = new Vector3(1500, 0, 1500);
        if (_frames++ == 0)
        {
            wildlife.Frozen = true;
            wildlife.Stage.Clear();
            var herd = new Herd(new Vector2(spot.X, spot.Z), 5);
            wildlife.Stage.Add(herd);
            atmosphere.Hour = 11;
            float size = Math.Max(model.Box.Size.Z * 1.25f, model.Box.Size.Y * 1.1f), high = island.HeightAt(spot.X, spot.Z) + 6; // clear of the grass
            var clips = model.Clips.OrderBy(c => c.Value.Index).ToList();
            int columns = (int)MathF.Ceiling(clips.Count / 2f);
            for (int i = 0; i < clips.Count; i++)
            {
                var at = new Vector3(spot.X + (i % columns - (columns - 1) / 2f) * size, high + (i / columns == 0 ? 1 : 0) * Math.Max(model.Box.Size.Y * 1.35f, size * 0.5f), spot.Z);
                new Animal(model, Habitats.Of(model.Name, false), wildlife.Ground, herd, new Vector2(at.X, at.Z), i).Pose(clips[i].Key, 0.3f, at, 1.2f);
            }
            float wide = columns * size, tall = Math.Max(model.Box.Size.Y * 2.7f, size);
            camera.Flying = true;
            camera.Position = new Vector3(spot.X, high + tall * 0.45f, spot.Z + Math.Max(wide * 0.5f / MathF.Tan(Mathf.DegToRad(24)) / 1.78f * 1.35f, tall * 1.2f));
            camera.RotationDegrees = new Vector3(-3, 0, 0);
            camera.Fov = 48;
        }
        if (_frames < 12) return;
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{model.Name}.png"));
        (_at, _frames) = (_at + 1, 0);
    }

    private void Visit(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Wildlife wildlife, bool settled)
    {
        if (_found == null)
        {
            _found = [];
            foreach (var animal in Everybody(wildlife).SelectMany(h => h.Members).OrderBy(a => a.Airborne)) _found.TryAdd(animal.Model.Name, animal);
        }
        string name = _kinds![_at];
        if (!_found.TryGetValue(name, out var ideal)) { GD.Print($"PROBLEM {name}: lives nowhere on the island"); _at++; return; }
        if (_frames == 0)
        {
            atmosphere.Hour = float.Parse(Capture.Option("--hour") ?? "16", System.Globalization.CultureInfo.InvariantCulture);
            camera.Flying = true;
            camera.Fov = 40;
            wildlife.Unseen = ideal.Manner.Nocturnal || ideal.Manner.Sea != null || ideal.Manner.Dangles;
            Look(ideal);
        }
        // Whoever is on the move brings new ground into view all the time, so only the start waits for it.
        if (!settled && _frames < 3) { _frames = 1; return; }
        if (_frames++ > 20) _times.Add(view.GetProcessDeltaTime() * 1000);
        var nearest = wildlife.Animals.Where(a => a.Model.Name == name).MinBy(a => a.Position.DistanceSquaredTo(camera.Position));
        if (nearest == null)
        {
            if (_frames > 60) { GD.Print($"PROBLEM {name}: not there when visited"); (_at, _frames) = (_at + 1, 0); }
            return;
        }
        if (_frames < 170)
        {
            if (_frames % 40 == 5) Look(nearest);
            else camera.LookAt(nearest.Position + Vector3.Up * nearest.Model.Box.End.Y * 0.5f);
            return;
        }
        bool village = Habitats.Village.Any(v => new Vector2(v.X - nearest.Position.X, v.Z - nearest.Position.Z).Length() < 25);
        GD.Print($"{name,-18} {nearest.State,-8} {nearest.Clip,-7} at {nearest.Position.X:0}, {nearest.Position.Y:0.0}, {nearest.Position.Z:0} in {(village ? "the village" : Biomes.At(nearest.Position.X, nearest.Position.Z, 7))}, {wildlife.Shown} animals in sight");
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{name}.png"));
        (_at, _frames) = (_at + 1, 0);

        // Along the side with the clearest view.
        void Look(Animal animal)
        {
            var box = animal.Model.Box;
            float far = Math.Max(Math.Max(box.Size.Y, box.Size.Z) * 2.6f, animal.Manner.Nocturnal ? 1.6f : animal.Manner.Shy < 1.4f && !animal.Manner.Tame ? 0.4f : 1.1f);
            var eye = Enumerable.Range(0, 16).Select(i => animal.Heading + 0.9f + i * MathF.Tau / 16)
                .Select(a => animal.Position + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * far)
                .MinBy(p => Enumerable.Range(1, 5).Count(i => animal.Position.Lerp(p, i / 5f) is var q && wildlife.Ground.Bump(q.X, q.Z, 0.5f) != null));
            eye.Y = Math.Max(Math.Max(island.HeightAt(eye.X, eye.Z), 0) + Math.Min(far * 0.3f, 0.35f), animal.Position.Y + box.End.Y * 0.8f + far * 0.15f);
            if (animal.Manner.Sea != null)
            {
                // Beside it, a little ahead and in the water too, unless that is shallow.
                float side = animal.Heading + 1.1f, off = Math.Max(Math.Max(box.Size.Z, box.Size.X) * 1.5f, 0.35f);
                eye = animal.Position + new Vector3(MathF.Sin(side), 0.12f, MathF.Cos(side)) * off;
                eye.Y = Math.Max(Math.Min(eye.Y, -0.15f), island.HeightAt(eye.X, eye.Z) + 0.15f);
            }
            if (animal.State == Animal.Mood.Dangling) eye = animal.Position + new Vector3(MathF.Sin(animal.Heading), 0.1f, MathF.Cos(animal.Heading)) * 0.22f;
            else if (animal.Perch is { } perch && !animal.Airborne)
            {
                // From outside the crown, a little below.
                var outwards = perch.Tree == null ? Vector3.Right : (perch.Still - perch.Root) with { Y = 0 };
                eye = animal.Position + (outwards.Normalized() * 0.9f + Vector3.Down * 0.5f) * Math.Max(box.Size.Y * 6, 0.5f);
            }
            camera.Position = eye;
            camera.LookAt(animal.Position + Vector3.Up * box.End.Y * 0.5f);
        }
    }

    private Animal? _star;
    private int _stirs, _shots;

    /// <summary>Whoever comes out of the water, seen from just above it.</summary>
    private void Leaps(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Wildlife wildlife, bool settled)
    {
        _found ??= Everybody(wildlife).SelectMany(h => h.Members).Where(a => a.Manner.Sea != null).GroupBy(a => a.Model.Name).ToDictionary(g => g.Key, g => g.First());
        string name = _kinds![_at];
        if (!_found.TryGetValue(name, out var ideal) || !(ideal.Manner.Sea!.Blows || ideal.Model.Clips.ContainsKey("Leap"))) { _at++; return; }
        float far = ideal.Model.Box.Size.Z * 2.4f + 1;
        if (_frames == 0)
        {
            (atmosphere.Hour, camera.Flying, camera.Fov, wildlife.Unseen, _star, _shots) = (16, true, 50, true, null, 0);
            camera.Position = ideal.Position with { Y = 2 };
        }
        if (!settled && _frames < 3) { _frames = 1; return; }
        if (_frames++ < 6) return; // until its herd is there
        if (_star == null)
        {
            _star = wildlife.Animals.Where(a => a.Model.Name == name && a.Position.DistanceTo(camera.Position) < 200).MinBy(a => a.Position.DistanceSquaredTo(camera.Position));
            _stirs = _star?.Stirs ?? 0;
        }
        if (_frames > 1500 || _star == null) { GD.Print($"PROBLEM {name}: {(_star == null ? "not there" : $"never came up, {_star.State} {_star.Clip} at {_star.Position}")}"); (_at, _frames) = (_at + 1, 0); return; }
        if (_shots == 0) _star.Rise();
        if (_star.State != Animal.Mood.Leaping && _shots == 0)
        {
            // Swims along on its landward side, so that the open sea is behind it.
            float side = _star.Heading + 1.2f;
            camera.Position = _star.Position with { Y = 0 } + new Vector3(MathF.Sin(side) * far, far * 0.16f + 0.25f, MathF.Cos(side) * far);
            camera.LookAt(_star.Position with { Y = 0 } + Vector3.Up * far * 0.08f);
        }
        if (_star.Stirs > _stirs || _shots == 0 && _star.State == Animal.Mood.Leaping && _star.Phase > 0.42f)
        {
            if (_shots == 0) _shots = 1;
            // The leap at its highest, and the splash or the breath a moment after it began.
            if (_star.State == Animal.Mood.Leaping && _star.Phase < 0.42f) return;
            if (_shots == 1 && _star.State == Animal.Mood.Leaping) { Save("a"); (_shots, _stirs) = (2, _star.Stirs); return; }
            if (_shots++ < 14) return;
            Save("b");
            (_at, _frames) = (_at + 1, 0);
        }

        void Save(string which) => view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{name}_{which}.png"));
    }

    private static List<Herd> Everybody(Wildlife wildlife)
    {
        var squares = Enumerable.Range(-37, 74).SelectMany(z => Enumerable.Range(-37, 74).Select(x => (x, z)));
        return [.. wildlife.Herds.Where(h => h.Members.Any(m => m.Manner.Tame || m.Perch is { Tree: null })), .. squares.SelectMany(s => wildlife.Populate(s.x, s.z))];
    }

    private sealed class Tally
    {
        public int Herds, Count, Lived, Moved, Ran, Flew, Landed, Slept, Trouble;
        public float Farthest;
        public string Where = "";
    }

    private static void Census(Wildlife wildlife, List<string> kinds)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var herds = Everybody(wildlife);
        var tallies = wildlife.Models.Keys.ToDictionary(k => k, _ => new Tally());
        foreach (var herd in herds)
            foreach (var kind in herd.Members.GroupBy(m => m.Model.Name)) { tallies[kind.Key].Herds++; tallies[kind.Key].Count += kind.Count(); }
        // Up to six herds with each kind get to live.
        var lucky = kinds.SelectMany(k => herds.Where(h => h.Members.Any(m => m.Model.Name == k)).OrderBy(h => Noise.Random((int)h.Home.X, (int)h.Home.Y, 5)).Take(6)).Distinct().ToList();
        long steps = 0, ticks = 0;
        // A few at a time is fast enough, and leaves the computer usable.
        Parallel.ForEach(lucky, new ParallelOptions { MaxDegreeOfParallelism = 4 }, herd =>
        {
            for (int z = -4; z <= 4; z++)
                for (int x = -4; x <= 4; x++)
                    while (!wildlife.Ground.Knows(herd.Home.X + x * 32, herd.Home.Y + z * 32)) Thread.Sleep(1);
            var life = herd.Members.ToDictionary(m => m, m => (Start: m.Position, Stuck: 0f, Ran: false, Flew: m.Airborne, Landed: false, Trouble: ""));
            const float delta = 1 / 30f;
            bool bats = herd.Members.Any(m => m.Manner.Nocturnal);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (float time = 0; time < (bats ? 130 : 75); time += delta)
            {
                // After half a minute of peace somebody walks right through them.
                var at = herd.Home + new Vector2(time < 30 ? 1000 : (time - 30) * 4.2f - 60, 0.5f);
                Wildlife.Step(herd, new Threat(new Vector3(at.X, wildlife.Ground.Height(at.X, at.Y), at.Y), 1, time is > 50 and < 80 ? 21 : 10), new Vector3(herd.Home.X, 0, herd.Home.Y), delta);
                foreach (var m in herd.Members)
                {
                    var l = life[m];
                    if (m.State == Animal.Mood.Fleeing) l.Ran = true;
                    if (m.Airborne) l.Flew = true;
                    else if (l.Flew) l.Landed = true;
                    if (!m.Position.IsFinite()) l.Trouble = "got lost in numbers";
                    float ground = wildlife.Ground.Height(m.Position.X, m.Position.Z);
                    if (m.State == Animal.Mood.Leaping) { l.Flew = true; life[m] = l; continue; }
                    if (m.Manner.Sea != null && m.Position.Y - wildlife.Ground.Water(m.Position.X, m.Position.Z) is > 0.02f and var high) l.Trouble = $"swims {high:0.00} m above the water";
                    if (m.Position.Y < ground - 0.05f) l.Trouble = $"{ground - m.Position.Y:0.00} m under the ground";
                    if (!m.Airborne && m.Perch == null && !m.Manner.Floats && !m.Manner.Swims && m.Manner.Sea == null && m.Position.Y > ground + 0.6f) l.Trouble = "walks on air";
                    l.Stuck = !m.Airborne && m.Perch == null && m.Manner.Sea == null && time > 8 && !wildlife.Ground.Free(m.Manner, m.Position.X, m.Position.Z, m.Room * 0.6f) ? l.Stuck + delta : 0;
                    if (l.Stuck > 3) l.Trouble = $"inside something ({(wildlife.Ground.Bump(m.Position.X, m.Position.Z, m.Room * 0.6f) is { } b ? $"{b.Z:0.0} m wide" : $"slope {wildlife.Ground.Slope(m.Position.X, m.Position.Z)}, height {ground:0.0}")})";
                    life[m] = l;
                }
            }
            Interlocked.Add(ref ticks, clock.ElapsedTicks);
            Interlocked.Add(ref steps, herd.Members.Count * (bats ? 130 : 75) * 30);
            lock (tallies)
                foreach (var (m, l) in life)
                {
                    var t = tallies[m.Model.Name];
                    t.Lived++;
                    float moved = new Vector2(m.Position.X - l.Start.X, m.Position.Z - l.Start.Z).Length();
                    if (moved > 0.5f) t.Moved++;
                    t.Farthest = Math.Max(t.Farthest, moved);
                    if (l.Ran) t.Ran++;
                    if (l.Flew) t.Flew++;
                    if (l.Landed) t.Landed++;
                    if (m.State == Animal.Mood.Roosting) t.Slept++;
                    if (l.Trouble != "") { t.Trouble++; t.Where = $"{l.Trouble} at {m.Position.X:0.0}, {m.Position.Z:0.0}, {m.State}"; }
                }
        });
        foreach (var (name, t) in tallies.Where(t => kinds.Contains(t.Key)).OrderBy(t => t.Key))
            GD.Print($"{name,-18} {t.Herds,4} herds {t.Count,5} animals   of {t.Lived,3}: {t.Moved,3} moved (up to {t.Farthest,3:0} m) {t.Ran,3} ran {t.Flew,3} flew {t.Landed,3} landed {(t.Slept > 0 ? $"{t.Slept,3} asleep " : "")}  {(t.Count == 0 ? "PROBLEM lives nowhere" : t.Trouble > 0 ? $"PROBLEM {t.Trouble} {t.Where}" : "")}");
        GD.Print($"{herds.Count} herds, {herds.Sum(h => h.Members.Count)} animals on the island; {ticks * 1e6 / System.Diagnostics.Stopwatch.Frequency / steps:0.00} microseconds per animal and step; {watch.Elapsed.TotalSeconds:0} s");
    }
}
