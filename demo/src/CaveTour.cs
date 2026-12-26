using Godot;
using static System.FormattableString;

namespace BadVeggies.World;

/// <summary>
/// "-- --caves list" prints places in the caves for "--at". "-- --caves walk" sends somebody from the hillside through every passage and back,
/// pushing against the walls on the way, and reports where they got stuck or fell out. "-- --caves mine" digs a tunnel into a wall, a pit
/// into a floor and every vein out, and walks all of it again.
/// </summary>
public static class CaveTour
{
    public static void Run(string mode, Caves caves, Explorer explorer, Island island)
    {
        foreach (var cave in caves.All)
        {
            var goals = Route(cave);
            if (mode == "list")
            {
                foreach (var path in cave.Paths)
                    for (int i = 0; i + 1 < path.Length; i += 5)
                    {
                        var (p, to) = (path[i], path[i + 1] - path[i]);
                        GD.Print(Invariant($"{cave.Name} {p.X:0.0},{p.Z:0.0},{p.Y + 1.65f - Math.Max(island.HeightAt(p.X, p.Z), island.WaterAt(p.X, p.Z)):0.00},{Mathf.RadToDeg(MathF.Atan2(-to.X, -to.Z)):0},0,14"));
                    }
                foreach (var vein in cave.Places.Where(p => p.Kind == "ore"))
                {
                    var (at, n) = (cave.Transform * vein.At, cave.Transform.Basis * vein.Normal);
                    var eye = at + n with { Y = 0 } * 1.8f;
                    GD.Print(Invariant($"{cave.Name} {vein.Mineral} {eye.X:0.0},{eye.Z:0.0},{at.Y + 0.5f - island.HeightAt(eye.X, eye.Z):0.00},{Mathf.RadToDeg(MathF.Atan2(n.X, n.Z)):0},-15,14"));
                }
                foreach (var roost in cave.Roosts()) GD.Print(Invariant($"{cave.Name} {roost.Mix} at {roost.Perches[0].X:0.0} {roost.Perches[0].Y:0.0} {roost.Perches[0].Z:0.0}, {roost.Perches.Length} places, flying over {roost.Passage.Length} points"));
                continue;
            }
            if (mode is not ("walk" or "mine")) return;
            Walk(cave, goals, "before");
            if (mode == "walk") continue;
            var times = new List<double>();
            int dug = 0, blows = 0;
            foreach (var vein in cave.Places.Where(p => p.Kind == "ore").ToList())
                for (int k = 0; k < 12 && !vein.Gone; k++) { Hit(cave.Transform * (vein.At - vein.Normal * 0.15f * k)); if (vein.Gone) dug++; }
            // A tunnel out of a passage, as high as a man, and a pit.
            var from = goals[goals.Count / 2];
            for (int k = 0; k < 14; k++) for (int h = 0; h < 4; h++) Hit(from + cave.Basis.X * k * 0.45f + Vector3.Up * (0.4f + h * 0.5f));
            for (int k = 0; k < 5; k++) Hit(goals[goals.Count / 3] + Vector3.Down * k * 0.3f);
            GD.Print(Invariant($"{cave.Name}: {blows} blows, {dug} of {cave.Places.Count(p => p.Kind == "ore")} veins out, blows took {times.Order().ElementAt(times.Count / 2):0.0} ms, the slowest {times.Max():0.0} ms"));
            Walk(cave, goals, "after mining");

            void Hit(Vector3 at)
            {
                ulong before = Time.GetTicksUsec();
                cave.Dig(at, 0.62f);
                times.Add((Time.GetTicksUsec() - before) / 1000.0);
                blows++;
            }
        }

        void Walk(Cavern cave, List<Vector3> goals, string when)
        {
            int stuck = 0, lost = 0, squeezed = 0, pushes = 0;
            double worst = 0;
            explorer.Stand(goals[0] with { Y = island.HeightAt(goals[0].X, goals[0].Z) });
            foreach (var goal in goals)
            {
                int steps = 0;
                for (; steps < 200 && Flat(goal - explorer.Feet).Length() > 0.5f; steps++) Step(goal - explorer.Feet);
                if (Out(goal)) { explorer.Stand(goal + Vector3.Up * 0.1f); continue; }
                if (steps == 200)
                {
                    stuck++;
                    GD.Print(Invariant($"{cave.Name} {when}: stuck at {explorer.Feet.X:0.0} {explorer.Feet.Y:0.0} {explorer.Feet.Z:0.0} on the way to {goal.X:0.0} {goal.Y:0.0} {goal.Z:0.0}"));
                    explorer.Stand(goal + Vector3.Up * 0.1f);
                }
                if (caves.Headroom(explorer.Feet + Vector3.Up * 0.5f) + 0.5f < Solids.Tall) squeezed++;
                for (int side = 0; side < 8; side++)
                {
                    explorer.Stand(goal + Vector3.Up * 0.1f);
                    pushes++;
                    for (int i = 0; i < 45; i++) Step(new Vector3(MathF.Sin(side * MathF.Tau / 8), 0, MathF.Cos(side * MathF.Tau / 8)));
                    if (Out(goal)) break;
                }
                explorer.Stand(goal + Vector3.Up * 0.1f);
            }
            GD.Print(Invariant($"{cave.Name} {when}: {goals.Count} places, {pushes} pushes at walls, stuck {stuck}, fell out {lost}, too low {squeezed}, slowest step {worst:0.0} ms"));

            void Step(Vector3 to)
            {
                ulong before = Time.GetTicksUsec();
                explorer.Walk(Flat(to).Normalized() * 4.2f, false, 1 / 30f);
                worst = Math.Max(worst, (Time.GetTicksUsec() - before) / 1000.0);
            }

            bool Out(Vector3 goal)
            {
                var feet = explorer.Feet;
                bool bad = caves.Under(feet) is { } c ? !float.IsFinite(c.Floor(feet + Vector3.Up * 0.3f)) || feet.Y < c.Box.Position.Y - 1 : island.HeightAt(feet.X, feet.Z) > goal.Y + 5;
                if (!bad) return false;
                lost++;
                GD.Print(Invariant($"{cave.Name} {when}: fell out at {feet.X:0.0} {feet.Y:0.0} {feet.Z:0.0}, near {goal.X:0.0} {goal.Y:0.0} {goal.Z:0.0}"));
                return true;
            }
        }

        static Vector3 Flat(Vector3 v) => v with { Y = 0 };
    }

    /// <summary>From outside through every passage, and back the same way each time.</summary>
    private static List<Vector3> Route(Cavern cave)
    {
        var route = new List<Vector3> { cave.Mouth + cave.Basis.Z * 7 };
        var left = cave.Paths.Skip(1).ToList();
        Go(cave.Paths[0]);
        // Some passages end under fallen rock.
        var heaps = cave.Places.Where(p => p.Kind == "cave_in").Select(p => (At: cave.Transform * p.At, p.Size)).ToList();
        return [.. route.Where(p => heaps.All(h => h.At.DistanceTo(p) > h.Size + 0.5f))];

        void Go(Vector3[] path)
        {
            route.AddRange(path);
            foreach (var next in left.Where(p => p[0].DistanceTo(path[^1]) < 0.5f).ToList()) { left.Remove(next); Go(next); }
            route.AddRange(path.Reverse());
        }
    }
}
