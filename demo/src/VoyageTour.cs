using Godot;

namespace BadVeggies.World;

/// <summary>
/// Watches the ships of the living world: "-- --shots folder --voyages all". First it lets four days go by with nobody
/// near and looks for ships that run aground, jump or meet; then it takes pictures of some, and rides along on one.
/// </summary>
public sealed class VoyageTour(string folder)
{
    private const float Tick = 1 / 30f;
    private IEnumerator<int>? _script;
    private int _wait;
    private bool _live;

    public void Step(Viewport view, Explorer explorer, Atmosphere atmosphere, Island island, Fleet fleet, Voyages voyages, Func<string> stats, bool settled)
    {
        _script ??= Watch(view, explorer, atmosphere, island, fleet, voyages, stats).GetEnumerator();
        if (_wait > 0) { if (_wait > 1 || settled) _wait--; if (_live) Run(1 / 60f, 1 / 60f, explorer, fleet, voyages); return; }
        if (_script.MoveNext()) _wait = _script.Current; else { view.GetTree().Quit(); _wait = int.MaxValue; }
    }

    private static void Run(float seconds, float tick, Explorer explorer, Fleet fleet, Voyages voyages)
    {
        for (float t = 0; t < seconds; t += tick)
        {
            Wind.Time += tick;
            voyages.Update(tick, explorer.Position);
            fleet.Update(tick);
        }
    }

    private IEnumerable<int> Watch(Viewport view, Explorer explorer, Atmosphere atmosphere, Island island, Fleet fleet, Voyages voyages, Func<string> stats)
    {
        Directory.CreateDirectory(folder);
        void Save(string name) { view.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png")); GD.Print($"{name,-12} {stats()}"); }
        void Face(Vector3 from, Vector3 to)
        {
            explorer.Position = from;
            var d = to - from;
            explorer.Face(Mathf.RadToDeg(MathF.Atan2(-d.X, -d.Z)), Mathf.RadToDeg(MathF.Atan2(d.Y, new Vector2(d.X, d.Z).Length())));
        }
        GD.Print("berths: " + string.Join(", ", voyages.Room.Select(r => $"{r.Key} {r.Value}")));
        GD.Print("day 30: " + string.Join(", ", voyages.Log().CountBy(v => v.Kind + (v.Under ? " at sea" : "")).Select(k => $"{k.Value} {k.Key}")));

        // Four days of the world with nobody about.
        explorer.Position = new Vector3(0, 900, 0);
        explorer.Flying = true;
        var last = new Dictionary<Ship, (Vector2 At, float Yaw)>();
        float shallow = 0, jump = 0, sideways = 0, late = 0, close = 0;
        string whereShallow = "", whereJump = "", whereClose = "";
        long under = 0, ticks = 0, askew = 0, moving = 0, meetings = 0, most = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (float t = 0; t < 4 * 3600; t += 0.1f)
        {
            Run(0.1f, 0.1f, explorer, fleet, voyages);
            ticks++;
            var log = voyages.Log().ToList();
            most = Math.Max(most, log.Count(v => v.Under));
            foreach (var (ship, sails, behind, kind) in log)
            {
                var at = new Vector2(ship.Position.X, ship.Position.Z);
                if (last.TryGetValue(ship, out var was))
                {
                    float d = at.DistanceTo(was.At);
                    if (d > jump) (jump, whereJump) = (d, $"{kind} at {at}");
                    if (d > 0.1f)
                    {
                        moving++;
                        float off = Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(MathF.Atan2((at - was.At).X, (at - was.At).Y), ship.Yaw)));
                        if (off > 35) askew++;
                        sideways = Math.Max(sideways, off);
                    }
                }
                last[ship] = (at, ship.Yaw);
                if (sails) { under++; if (behind > late) late = behind; }
                if (ship.Sunk == 0 && ticks % 10 == 0)
                {
                    float room = Ship.Room(ship.Model, island, at, ship.Yaw, [], 0);
                    if (room > shallow) (shallow, whereShallow) = (room, $"{kind} at {at}");
                    foreach (var other in fleet.Ships)
                    {
                        if (other == ship || other.Position.DistanceTo(ship.Position) > 22) continue;
                        float into = Ship.Room(ship.Model, island, at, ship.Yaw, [other], 0, ship);
                        if (into <= 0) continue;
                        meetings++;
                        if (into > close) (close, whereClose) = (into, $"{kind} and {other.Model.Kind} at {at}");
                    }
                }
            }
        }
        GD.Print($"four days in {clock.Elapsed.TotalSeconds:0} s, {clock.Elapsed.TotalMilliseconds / ticks:0.00} ms each time; on average {under / (float)ticks:0.0} ships at sea, at most {most}");
        GD.Print($"deepest into the ground {shallow:0.0} m ({whereShallow}); longest move in a tenth of a second {jump:0.0} m ({whereJump}); at most {late:0} m late");
        GD.Print($"sideways by up to {sideways:0} degrees, by more than 35 for {100f * askew / Math.Max(moving, 1):0.0}% of the way; hulls touch for {meetings} ship-seconds, by up to {close:0.0} m ({whereClose})");

        // Pictures of ships at sea.
        _live = true;
        atmosphere.Hour = 17.5f;
        var kinds = new HashSet<string>();
        for (int tries = 0; tries < 400 && kinds.Count < 4; tries++)
        {
            Run(20, Tick, explorer, fleet, voyages);
            if (voyages.Next() is not { } ship || !kinds.Add(ship.Model.Kind)) continue;
            Face(ship.Position + new Vector3(ship.Bow.Z * 24, 6, -ship.Bow.X * 24) + ship.Bow * 55, ship.Position + Vector3.Up * 3);
            Run(1.5f, Tick, explorer, fleet, voyages);
            Face(ship.Position + new Vector3(ship.Bow.Z * 24, 6, -ship.Bow.X * 24) + ship.Bow * 40, ship.Position + ship.Bow * 10 + Vector3.Up * 3);
            yield return 60;
            Save($"sea_{ship.Model.Kind}");
            GD.Print("   " + ship.Story);
            if (kinds.Count > 1) continue;
            // Along for the ride.
            fleet.Board(ship);
            explorer.Flying = false;
            for (int i = 0; i < 30 * 20; i++) { Run(Tick, Tick, explorer, fleet, voyages); explorer.Walk(Vector3.Zero, false, Tick); }
            GD.Print(fleet.Aboard == ship ? "   still on board after 20 s" : "   PROBLEM fell off");
            fleet.Reach();
            GD.Print("   " + fleet.Hint.Replace("\n", " / "));
            explorer.Face(Mathf.RadToDeg(ship.Yaw) + 180, -8);
            yield return 30;
            Save("aboard");
            fleet.Leave();
            explorer.Flying = true;
        }
        // Somebody parks a boat right on the route: she should go round.
        if (voyages.Next() is { } coming)
        {
            var mine = fleet.Ships.First(s => s.Led == null && s.Model.Kind == "sloop");
            Run(30, Tick, explorer, fleet, voyages);
            var spot = coming.Position + coming.Bow * 150;
            mine.Put(new Vector2(spot.X, spot.Z), coming.Yaw + 1.5f);
            float into = -99;
            for (int i = 0; i < 60 * 30; i++)
            {
                Run(Tick, Tick, explorer, fleet, voyages);
                into = Math.Max(into, Ship.Room(coming.Model, island, new Vector2(coming.Position.X, coming.Position.Z), coming.Yaw, [mine], 0, coming));
            }
            GD.Print($"{coming.Model.Kind} meets a parked sloop: {(into > 0 ? $"PROBLEM {into:0.0} m into her" : "goes round")}");
        }
        foreach (string port in new[] { "lipowo", "skarvik", "saltgate", "ravnsund" })
        {
            var (at, _) = voyages.Anchorage(port);
            var land = island.Shore.At(at.X, at.Y);
            var eye = new Vector3(at.X, 14, at.Y) + new Vector3(land.Y, 0, land.Z) * 75;
            Face(eye, new Vector3(at.X, 2, at.Y));
            Run(3, Tick, explorer, fleet, voyages);
            yield return 90;
            Save("port_" + port);
        }
    }
}
