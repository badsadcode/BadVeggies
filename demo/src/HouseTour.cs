using Godot;

namespace BadVeggies.World;

/// <summary>
/// Proves that the houses can be walked into: from the path in front of each door it feels its way through every room, once with
/// the door shut, which must keep it out, and once with it open. It also tries the door handles. Then the real player walks the way it found, room by room,
/// jumps once and takes a picture in each. "-- --shots folder --houses all" or "--houses Tavern,HouseA", with "--hour h".
/// </summary>
public sealed class HouseTour(string folder, string wanted, float hour)
{
    private const float Cell = 0.15f, Pace = 4.2f;
    private readonly List<double> _times = [];
    private readonly HashSet<string> _seen = [];
    private readonly Queue<(string Name, List<Vector3> Way, Vector3 Look, string Report)> _stops = [];
    private List<Vector3>? _way;
    private int _at, _frames, _stuck, _good, _bad;
    private float _floor, _top, _rest;
    private bool _planned;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Settlement village, Homes homes, bool settled)
    {
        atmosphere.Hour = hour;
        if (!_planned) { Plan(island, village, homes); homes.OpenAll(true, true); _planned = true; }
        if (_stops.Count == 0)
        {
            GD.Print($"{_good} rooms walked into, {_bad} problems; frame average {_times.DefaultIfEmpty().Average():0.0} ms, worst {_times.DefaultIfEmpty().Max():0.0}");
            view.GetTree().Quit();
            _times.Clear();
            _frames = int.MinValue;
            return;
        }
        var stop = _stops.Peek();
        if (_way == null)
        {
            (_way, _at, _frames, _stuck) = (stop.Way, 0, 0, 0);
            camera.Flying = false;
            camera.Place(_way[0] + Vector3.Up * 1.75f, 0, 0);
            return;
        }
        if (!settled) return;
        float delta = Math.Min((float)view.GetProcessDeltaTime(), 0.05f);
        if (_at < _way.Count)
        {
            if (_frames++ > 20) _times.Add(view.GetProcessDeltaTime() * 1000);
            var to = _way[_at] - camera.Position;
            to.Y = 0;
            if (to.Length() < 0.2f) { _at++; _stuck = 0; return; }
            camera.RotationDegrees = new Vector3(-6, Mathf.RadToDeg(MathF.Atan2(-to.X, -to.Z)), 0);
            camera.Walk(to.Normalized() * Math.Min(Pace, to.Length() * 12), false, delta);
            if (++_stuck > 400)
            {
                GD.Print($"PROBLEM {stop.Name}: the player got stuck {to.Length():0.00} m before point {_at} of {_way.Count}, at {camera.Position}");
                _bad++;
                _frames = 0;
                _at = _way.Count;
            }
            else if (_at == _way.Count - 1 || _stuck == 0) _frames = Math.Max(_frames, 21);
            return;
        }
        if (_stuck >= 0) { camera.LookAt(stop.Look); _stuck = -1; _frames = 0; _rest = 0; }
        bool jump = _rest < 0.8f && _rest + delta >= 0.8f;
        if (jump) _top = _floor = camera.Position.Y;
        camera.Walk(Vector3.Zero, jump, delta);
        _top = Math.Max(_top, camera.Position.Y);
        if ((_rest += delta) < 2.4f) return; // until the feet are back down and the eye is used to the dark
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, stop.Name + ".png"));
        var light = homes.LightAt(camera.Position);
        GD.Print($"{stop.Report}  daylight {light?.Day:0.00} fire {light?.Fire:0.00}");
        float back = camera.Position.Y - _floor;
        if (Math.Abs(back) > 0.02f || _top - _floor < 0.1f) { GD.Print($"PROBLEM {stop.Name}: jumped {_top - _floor:0.00} m and landed {back:0.00} m off"); _bad++; }
        if (light == null) { GD.Print($"PROBLEM {stop.Name}: ended up outside"); _bad++; } else _good++;
        _stops.Dequeue();
        _way = null;
    }

    private void Plan(Island island, Settlement village, Homes homes)
    {
        foreach (var (model, inside, at) in homes.All)
        {
            if (wanted != "all" && !wanted.Split(',').Contains(model)) continue;
            int copy = 0;
            while (!_seen.Add($"{model}{copy}")) copy++;
            var door = inside.Doors.Select(d => d.At * d.Leaf.GetCenter()).Aggregate((a, b) => a + b) / inside.Doors.Count;
            var start = at * new Vector3(door.X, 0, door.Z + 4.5f);
            homes.OpenAll(false, true);
            var eye = at * (door + new Vector3(0, 0, 1.6f)) with { Y = 1.7f };
            string shutHint = Try(eye), openHint = Try(at * door with { Y = 1.7f }), insideHint = Try(at * (door - new Vector3(0, 0, 1.6f)) with { Y = 1.7f });
            if (shutHint != "E to open the door" || openHint != "" || insideHint != "E to close the door") { GD.Print($"PROBLEM {model}{copy}: the door says '{shutHint}', '{openHint}', '{insideHint}'"); _bad++; }
            homes.OpenAll(false, true);

            // Looks at the door and pushes it.
            string Try(Vector3 from)
            {
                homes.Look(from, from.DistanceTo(at * door) < 1 ? at.Basis.Z : at * door - from);
                homes.Use(from);
                return homes.Hint;
            }

            var shut = Flood(start, at, homes, island, village);
            homes.OpenAll(true, true);
            var open = Flood(start, at, homes, island, village);
            var back = at.AffineInverse();
            if (shut.Keys.Any(p => inside.Contains(back * p + Vector3.Up))) { GD.Print($"PROBLEM {model}{copy}: a shut door does not keep people out"); _bad++; }
            for (int r = 0; r < inside.Rooms.Count; r++)
            {
                var room = inside.Rooms[r];
                string name = $"{model}{copy}_{r}{room.Use}";
                var spots = open.Keys.Where(p => back * p is var q && Math.Abs(q.X - room.Middle.X) < room.Half.X && Math.Abs(q.Z - room.Middle.Z) < room.Half.Y && Math.Abs(q.Y - room.Middle.Y) < 0.6f).ToList();
                float area = spots.Count * Cell * Cell, all = room.Half.X * room.Half.Y * 4;
                if (area < 0.6f) { GD.Print($"PROBLEM {name}: only {area:0.0} of {all:0.0} square metres can be reached"); _bad++; continue; }
                // The picture is taken from the corner farthest from the middle, looking back across the room.
                var middle = at * room.Middle;
                var end = spots.MaxBy(p => p.DistanceTo(middle));
                List<Vector3> way = [end];
                while (open[way[^1]] is { } before) way.Add(before);
                way.Reverse();
                _stops.Enqueue((name, way, middle + Vector3.Up * 1.1f, $"{name,-20} {area,5:0.0} of {all,5:0.0} m² free to walk"));
            }
        }
    }

    /// <summary>Everywhere someone gets to from a spot in small steps, and from where they came.</summary>
    private static Dictionary<Vector3, Vector3?> Flood(Vector3 start, Transform3D house, Homes homes, Island island, Settlement village)
    {
        start.Y = Math.Max(island.HeightAt(start.X, start.Z), homes.Floor(start));
        var from = new Dictionary<Vector3, Vector3?> { [start] = null };
        var taken = new HashSet<Vector2I> { default };
        var queue = new Queue<(Vector3 Feet, Vector2I Cell)>([(start, default)]);
        while (queue.TryDequeue(out var here))
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                var cell = here.Cell + new Vector2I(x, z);
                if (taken.Contains(cell)) continue;
                var goal = new Vector3(start.X + cell.X * Cell, here.Feet.Y, start.Z + cell.Y * Cell);
                if (new Vector2(goal.X - house.Origin.X, goal.Z - house.Origin.Z).Length() > 11) continue;
                var feet = homes.PushOut(village.KeepOut(goal));
                if (new Vector2(feet.X - goal.X, feet.Z - goal.Z).Length() > 0.03f) continue;
                feet.Y = Math.Max(island.HeightAt(feet.X, feet.Z), homes.Floor(feet));
                if (feet.Y - here.Feet.Y is > Solids.Knee or < -0.8f) continue;
                taken.Add(cell);
                from[feet] = here.Feet;
                queue.Enqueue((feet, cell));
            }
        return from;
    }
}
