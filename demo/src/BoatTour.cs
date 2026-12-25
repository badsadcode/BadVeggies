using Godot;

namespace BadVeggies.World;

/// <summary>
/// Tries the boats without a person at the keys: "-- --shots folder --boats all" (or some kinds, split by commas). Goes aboard each,
/// walks about at sea, takes the helm on every course to the wind, and takes pictures. "voyage" sails from the village to the open sea instead.
/// </summary>
public sealed class BoatTour(string folder, string what)
{
    private const float Tick = 1 / 60f;
    private static readonly Vector2[] Way = [new(480, 1010), new(304, 1104), new(-20, 1700), new(-380, 2150), new(-456, 2430), new(-430, 2800), new(-370, 3500)];
    private IEnumerator<int>? _script;
    private int _wait;

    public void Step(Viewport view, Explorer explorer, Atmosphere atmosphere, Island island, Fleet fleet, bool settled)
    {
        if (_script == null) { Directory.CreateDirectory(folder); _script = (what == "voyage" ? Voyage(view, explorer, atmosphere, fleet) : Try(view, explorer, atmosphere, island, fleet)).GetEnumerator(); }
        if (_wait > 0) { if (_wait > 1 || settled) _wait--; fleet.Update(Tick); return; }
        if (_script.MoveNext()) _wait = _script.Current; else { view.GetTree().Quit(); _wait = int.MaxValue; }
    }

    private void Save(Viewport view, string name) => view.GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));

    private static void Run(Fleet fleet, Explorer explorer, float seconds, Action? each = null, Vector3 walk = default)
    {
        for (float t = 0; t < seconds; t += Tick)
        {
            Wind.Time += Tick;
            fleet.Update(Tick);
            if (!fleet.AtHelm) explorer.Walk(walk, false, Tick);
            each?.Invoke();
        }
    }

    private IEnumerable<int> Try(Viewport view, Explorer explorer, Atmosphere atmosphere, Island island, Fleet fleet)
    {
        atmosphere.Hour = 16;
        foreach (var s in fleet.Ships) GD.Print($"{s.Model.Kind,-15} lies at {s.Position.X:0}, {s.Position.Z:0} in {-island.HeightAt(s.Position.X, s.Position.Z):0.0} m of water, draft {s.Model.Draft:0.0} m");
        foreach (var kind in fleet.Ships.Select(s => s.Model.Kind).Distinct().Where(k => what == "all" || what.Split(',').Contains(k)).ToList())
        {
            var ship = fleet.Ships.First(s => s.Model.Kind == kind);
            var problems = new List<string>();
            // From the shore.
            fleet.Leave();
            var shore = ship.Position;
            for (int i = 0; i < 64; i++)
            {
                float a = i * MathF.Tau / 64, r = ship.Model.Length * 1.3f + 3;
                var p = ship.Position + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r);
                if (i == 0 || island.HeightAt(p.X, p.Z) > island.HeightAt(shore.X, shore.Z)) shore = p;
            }
            explorer.Flying = false;
            Face(shore with { Y = Math.Max(island.HeightAt(shore.X, shore.Z), 0) + 2 }, ship.Position + Vector3.Up);
            yield return 90;
            Save(view, kind + "_a");

            // Swims up to it, climbs aboard.
            var beside = ship.Transform * new Vector3(ship.Model.Beam / 2 + 0.6f, 0, 0);
            explorer.Stand(beside with { Y = Math.Max(island.HeightAt(beside.X, beside.Z), Explorer.Afloat) });
            Face(explorer.Position, ship.Position);
            Run(fleet, explorer, 0.5f);
            fleet.Reach();
            if (!fleet.Hint.Contains("aboard") || !fleet.Use()) problems.Add($"no way aboard ('{fleet.Hint}')");
            Run(fleet, explorer, 1);
            if (fleet.Aboard != ship) problems.Add("fell off at the berth");

            // Out at sea, on every course.
            fleet.Board(ship);
            fleet.TakeHelm(ship);
            float most = 0, best = 0, tilt = 0, dip = 0;
            foreach (float off in ship.Model.Sails ? new[] { 0f, 50, 90, 135, 180 } : [90f])
            {
                ship.Put(new Vector2(-300, 3600), MathF.Atan2(-Ship.Blow.X, -Ship.Blow.Z) + Mathf.DegToRad(off));
                float yaw = ship.Yaw;
                fleet.Pilot = s => (s.Model.Sails ? 1 : 0, s.Model.Sails ? 0 : 1, Math.Clamp(Mathf.AngleDifference(yaw, s.Yaw) * 4, -1, 1));
                float speed = 0;
                Run(fleet, explorer, 40, () =>
                {
                    speed = ship.Speed;
                    var up = ship.Transform.Basis.Y;
                    tilt = Math.Max(tilt, Mathf.RadToDeg(up.AngleTo(Vector3.Up)));
                    dip = Math.Max(dip, Math.Abs(ship.Position.Y - Swell.At(island, ship.Position.X, ship.Position.Z)));
                });
                GD.Print($"{kind,-15} {off,3:0} degrees off the wind: {speed * 1.944f:0.0} knots");
                if (speed > best) (best, most) = (speed, off);
            }
            ship.Put(new Vector2(-300, 3600), MathF.Atan2(-Ship.Blow.X, -Ship.Blow.Z) + Mathf.DegToRad(most));
            float course = ship.Yaw;
            explorer.Face(Mathf.RadToDeg(ship.Yaw) + 180, -6);
            fleet.Pilot = s => (s.Model.Sails ? 1 : 0, s.Model.Sails ? 0 : 1, Math.Clamp(Mathf.AngleDifference(course, s.Yaw) * 4, -1, 1));
            Run(fleet, explorer, 40);
            yield return 40;
            Save(view, kind + "_b");
            fleet.LookFromOutside();
            explorer.Face(Mathf.RadToDeg(ship.Yaw) + 180 + 130, -9);
            yield return 60;
            Save(view, kind + "_c");
            explorer.Face(Mathf.RadToDeg(ship.Yaw) + 180, -22);
            yield return 40;
            Save(view, kind + "_d");
            foreach (var (name, side) in new[] { ("_bow", 1.0f), ("_vee", 0.35f) })
            {
                // The bow from close by, and the V from above.
                var line = ship.Model.Waterline;
                explorer.Position = ship.Transform * new Vector3(side * line.Y * 0.45f, line.Y * (side > 0.5f ? 0.22f : 1.1f), line.X + line.Y * (side > 0.5f ? 0.25f : 0.5f));
                Face(explorer.Position, ship.Transform * new Vector3(0, 0, line.X - line.Y * (side > 0.5f ? 0.15f : 0.8f)));
                yield return 40;
                Save(view, kind + name);
            }
            GD.Print($"{kind,-15} {ship.Speed:0.0} m/s, stem {ship.Model.Waterline}");

            // A full circle, then a walk on deck while she sails on.
            fleet.Pilot = s => (s.Model.Sails ? 1 : 0, s.Model.Sails ? 0 : 1, 1);
            float turned = 0, circle = 0, was = ship.Yaw;
            Run(fleet, explorer, 90, () => { turned += Mathf.AngleDifference(was, ship.Yaw); was = ship.Yaw; if (Math.Abs(turned) < MathF.Tau) circle += Tick; });
            if (Math.Abs(turned) < MathF.Tau) problems.Add($"does not come round, only {Mathf.RadToDeg(turned):0} degrees");
            fleet.LetGo();
            var start = ship.Transform.AffineInverse() * explorer.Feet;
            Run(fleet, explorer, 10);
            float slid = (ship.Transform.AffineInverse() * explorer.Feet).DistanceTo(start);
            if (fleet.Aboard != ship) problems.Add($"fell overboard while standing still, at {start}");
            else if (slid > 0.6f) problems.Add($"slid {slid:0.0} m while standing still");
            float hanging = 0;
            for (int i = 0; i < 8 && fleet.Aboard == ship; i++)
                Run(fleet, explorer, 1.5f, () => { if (fleet.Aboard == ship) if (fleet.Aboard == ship && float.IsFinite(ship.Floor(explorer.Feet))) hanging = Math.Max(hanging, explorer.Feet.Y - ship.Floor(explorer.Feet)); }, new Vector3(MathF.Sin(i * 2.4f), 0, MathF.Cos(i * 2.4f)) * 2.5f);
            if (hanging > 1.3f) problems.Add($"feet {hanging:0.0} m over the deck");
            string end = fleet.Aboard == ship ? "stayed aboard" : "walked off the edge";
            if (fleet.Aboard != ship) problems.Add("walked overboard");
            else
            {
                Face(explorer.Position, ship.Transform * new Vector3(0, ship.Model.Helm.Stand.Y + 1, ship.Model.Length * 0.5f));
                yield return 30;
                Save(view, kind + "_e");
                if (ship.Model.Posts.FirstOrDefault(p => p.Id == "cabin_door") is { } door)
                {
                    // Into the cabin: not through the closed door, but through the open one.
                    explorer.Stand(ship.Transform * door.Stand);
                    Vector3 Through() => (ship.Transform.Basis * new Vector3(door.At.X - door.Stand.X, 0, 1)) with { Y = 0 };
                    float Inside() => (ship.Transform.AffineInverse() * explorer.Feet).Z - door.At.Z;
                    for (int i = 0; i < 20; i++) Run(fleet, explorer, 0.1f, null, Through().Normalized() * 2);
                    if (Inside() > 0) problems.Add("walked through the closed cabin door");
                    explorer.Stand(ship.Transform * door.Stand);
                    Face(explorer.Position, ship.Transform * (door.At + Vector3.Up * 0.5f));
                    fleet.Reach();
                    if (!fleet.Hint.Contains("open")) problems.Add($"cannot reach the door ('{fleet.Hint}')");
                    ship.Toggle("door"); ship.Toggle("hatch");
                    Run(fleet, explorer, 2);
                    for (int i = 0; i < 25; i++) Run(fleet, explorer, 0.1f, null, Through().Normalized() * 2);
                    if (Inside() < 0.5f) problems.Add($"cannot get into the cabin, {Inside():0.0} m");
                    Face(explorer.Position, ship.Transform * (door.At + new Vector3(0, 0, 4)));
                    yield return 40;
                    Save(view, kind + "_f");
                }
                fleet.GoAshore();
                Run(fleet, explorer, 1);
                if (fleet.Aboard != null) problems.Add("still aboard after going ashore");
            }
            GD.Print($"{kind,-15} best {best * 1.944f:0.0} knots, circle {circle:0} s, tilts up to {tilt:0} degrees, {dip:0.00} m off the water, {end}{(problems.Count > 0 ? "   PROBLEM " + string.Join("; ", problems) : "")}");
            ship.Put(new Vector2(-600 - 40 * fleet.Ships.ToList().IndexOf(ship), 3900), 0);
        }
        fleet.Pilot = null;

        void Face(Vector3 from, Vector3 to)
        {
            explorer.Position = from;
            var d = to - from;
            explorer.Face(Mathf.RadToDeg(MathF.Atan2(-d.X, -d.Z)), Mathf.RadToDeg(MathF.Atan2(d.Y, new Vector2(d.X, d.Z).Length())));
        }
    }

    private IEnumerable<int> Voyage(Viewport view, Explorer explorer, Atmosphere atmosphere, Fleet fleet)
    {
        atmosphere.Hour = 18;
        foreach (string kind in new[] { "sloop", "fishing_boat" })
        {
            var ship = fleet.Ships.First(s => s.Model.Kind == kind);
            fleet.Leave();
            fleet.Board(ship);
            fleet.TakeHelm(ship);
            fleet.LookFromOutside();
            explorer.Face(Mathf.RadToDeg(ship.Yaw) + 210, -10);
            yield return 120;
            Save(view, kind + "_0");
            int next = 0;
            float time = 0, stuck = 0;
            fleet.Pilot = s =>
            {
                var to = Way[next] - new Vector2(s.Position.X, s.Position.Z);
                if (to.Length() < 60 && next < Way.Length - 1) next++;
                float off = Mathf.AngleDifference(s.Yaw, MathF.Atan2(to.X, to.Y));
                return (Math.Abs(off) > 1 ? 0.3f : 1, 0, Math.Clamp(-off * 2, -1, 1));
            };
            for (int leg = 0; leg < 60 && !(next == Way.Length - 1 && ship.Position.Z > 3300); leg++)
            {
                Run(fleet, explorer, 20, () => { time += Tick; if (ship.Aground) stuck += Tick; });
                if (leg % 8 == 2) { explorer.Face(Mathf.RadToDeg(ship.Yaw) + 215, -8); yield return 60; Save(view, $"{kind}_{leg}"); }
            }
            GD.Print($"{kind} from the village to {ship.Position.X:0}, {ship.Position.Z:0} in {time / 60:0.0} minutes, touched the ground for {stuck:0} s{(ship.Position.Z > 3300 ? "" : "   PROBLEM did not get there")}");
        }
        fleet.Pilot = null;
    }
}
