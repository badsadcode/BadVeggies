using Godot;

namespace BadVeggies.World;

/// <summary>
/// Checks the villagers. "-- --shots folder --people ways" looks for a way between all places that somebody goes between, then lets
/// everybody live quickly for a while and watches for walls. "--people work" or "--people smith,bard" takes a picture of everything they do,
/// "--people faces" one of each face.
/// </summary>
public sealed class PeopleTour(string folder, string wanted)
{
    private const int Warmup = 45;
    private Task<List<string>>? _ways;
    private List<(Person Who, Spot Spot, float From)>? _stops;
    private int _stop = -1, _frames, _bad;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Homes homes, Villagers people, bool settled)
    {
        if (wanted == "ways") { Ways(view, homes, people); return; }
        people.Frozen = false;
        if (wanted == "faces") _stops ??= [.. people.Everyone.Select(p => p.Spots.FirstOrDefault(s => s.House < 0 && !s.Doing.Clip.Contains("hay") && !s.Doing.Clip.Contains("mow")) is { } s ? (p, s, 9f) : (p, p.Spots.First(), 9f))];
        _stops ??= [.. people.Everyone.Where(p => wanted == "work" || wanted.Split(',').Contains(p.Model.Name) || wanted.Split(',').Any(w => p.Spots.Any(s => s.Doing.Clip == w))).SelectMany(p => p.Spots.Distinct().Where(s => wanted == "work" || wanted.Split(',').Contains(p.Model.Name) || wanted.Split(',').Contains(s.Doing.Clip)).Select(s => (p, s, p.From(s))))];
        if (_stop >= 0 && _frames < Warmup) { if (settled) _frames++; return; }
        if (_stop >= 0)
        {
            var (who, spot, _) = _stops[_stop];
            view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{_stop:00}_{who.Model.Name}_{spot.Doing.Clip}.png"));
        }
        if (++_stop >= _stops.Count) { GD.Print($"{_stops.Count} pictures"); view.GetTree().Quit(); _frames = int.MinValue; return; }
        var (person, at, from) = _stops[_stop];
        atmosphere.Hour = from is > 16.5f and < 20 ? from : 10.5f; // beds by day, or there is nothing to see
        people.Update(camera.Position, atmosphere.Hour, 0);
        person.Take(at);
        // From the front if there is room, otherwise from wherever there is.
        bool face = wanted == "faces";
        var middle = at.Feet + Vector3.Up * (face ? 1.42f : 1.05f) * person.Model.Scale;
        float best = -1;
        var eye = middle;
        foreach (float turn in (float[])[0.6f, -0.6f, 1.3f, -1.3f, 2.2f, -2.2f, 0])
            for (float far = face ? 1.15f : 2.7f; far > 0.8f; far -= 0.3f)
            {
                var p = at.Feet + new Vector3(MathF.Sin(at.Yaw + turn), 0, MathF.Cos(at.Yaw + turn)) * far;
                if (at.House >= 0 && (homes.LightAt(p + Vector3.Up) == null || new Vector2(homes.PushOut(p, 1).X - p.X, homes.PushOut(p, 1).Z - p.Z).Length() > 0.25f)) continue;
                if (far - Math.Abs(turn) * 0.3f > best) (best, eye) = (far - Math.Abs(turn) * 0.3f, p with { Y = Math.Max(at.House < 0 ? island.HeightAt(p.X, p.Z) : at.Feet.Y, at.Feet.Y) + (face ? 1.5f : 1.6f) });
            }
        camera.Flying = true;
        camera.Place(eye, 0, 0);
        camera.LookAt(middle);
        _frames = 0;
    }

    private void Ways(Viewport view, Homes homes, Villagers people)
    {
        people.Frozen = true;
        if (_ways == null)
        {
            _ways = Task.Run(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                List<string> said = [];
                int count = 0;
                foreach (var person in people.Everyone)
                    foreach (var (from, to) in person.Ways)
                    {
                        var way = people.Paths.Find(from, to);
                        count++;
                        if (way == null) { said.Add($"PROBLEM {person.Model.Name}: no way from {from.Doing.Place} to {to.Doing.Place}"); continue; }
                        float gap = new Vector2(way[^1].X - to.Feet.X, way[^1].Z - to.Feet.Z).Length(), start = new Vector2(way[0].X - from.Feet.X, way[0].Z - from.Feet.Z).Length();
                        if (gap > 1.3f || start > 1.3f) said.Add($"PROBLEM {person.Model.Name}: the way from {from.Doing.Place} to {to.Doing.Place} starts {start:0.0} m off and ends {gap:0.0} m off");
                    }
                said.Add($"{count} ways looked for in {clock.Elapsed.TotalSeconds:0.0} s");
                return said;
            });
            return;
        }
        if (!_ways.IsCompleted || _frames < 0) return;
        foreach (string line in _ways.Result) GD.Print(line);
        _bad = _ways.Result.Count(l => l.StartsWith("PROBLEM"));
        // Two hours of their lives, in steps as long as a frame, without looking.
        homes.OpenAll(true, true);
        int steps = 0, inWalls = 0, sudden = 0;
        var worst = new Dictionary<string, (float By, Vector3 At)>();
        foreach (var person in people.Everyone)
        {
            person.Place(9);
            for (int i = 0; i < 30 * 60 * 14; i++)
            {
                float hour = i switch { < 30 * 60 * 8 => 9, < 30 * 60 * 11 => 19, _ => 23.6f };
                var before = person.Position;
                bool walked = person.Walks;
                person.Step(1 / 30f, hour, people.Paths, people.Floor, Vector3.Up * 9000);
                if (!walked || !person.Walks) { if (!person.Walks) Wait(person); continue; }
                steps++;
                if (person.Position.DistanceTo(before) > 0.16f) sudden++;
                var free = homes.PushOut(person.Position, 1);
                float off = new Vector2(free.X - person.Position.X, free.Z - person.Position.Z).Length();
                if (off > 0.12f) { inWalls++; if (off > worst.GetValueOrDefault(person.Model.Name).By) worst[person.Model.Name] = (off, person.Position); }
            }
            if (person.Trouble != null) { GD.Print($"PROBLEM {person.Model.Name}: {person.Trouble}"); _bad++; }
        }
        foreach (var (name, w) in worst) GD.Print($"{name} brushes {w.By:0.00} m into something at {w.At}");
        GD.Print($"{people.Everyone.Count} people walked {steps} steps, {inWalls} of them into something, {sudden} sudden ones; {_bad} problems");
        view.GetTree().Quit();
        _frames = int.MinValue;

        static void Wait(Person person) { if (person.Searching is { } search) try { search.Wait(); } catch (AggregateException) { } }
    }
}
