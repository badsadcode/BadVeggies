using Godot;

namespace BadVeggies.World;

/// <summary>"-- --rocks list" prints where the landmarks stand. "-- --rocks walk" sends somebody straight at every one of
/// them from eight sides, and at the loose rocks nearby, and reports where a rock let them in.</summary>
public static class RockTour
{
    public static void Run(string mode, Landmarks landmarks, Planting planting, Explorer explorer, Island island)
    {
        foreach (var l in landmarks.All) GD.Print(FormattableString.Invariant($"rock {l.Species.Name} {l.At.Origin.X:0} {l.At.Origin.Z:0} {l.At.Origin.Y:0} {l.Radius:0.0} {l.Species.Height * l.At.Basis.Column1.Length():0.0}"));
        if (mode != "walk") return;
        int walks = 0, inside = 0, climbed = 0;
        double worst = 0;
        foreach (var l in landmarks.All)
        {
            var goals = planting.StonesAround(l.At.Origin, 40).Take(3).Append((l.Species, l.At)).ToList();
            foreach (var (rock, at) in goals)
                for (int side = 0; side < 8; side++)
                {
                    float a = side * MathF.Tau / 8, far = rock.Width * at.Basis.Column1.Length() / 2 + 3;
                    var start = at.Origin + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * far;
                    if (Inside(start with { Y = island.HeightAt(start.X, start.Z) })) continue; // in the rock next to it
                    explorer.Stand(start with { Y = Math.Max(island.HeightAt(start.X, start.Z), Explorer.Afloat) });
                    walks++;
                    for (int step = 0; step < 240; step++)
                    {
                        var to = at.Origin - explorer.Feet;
                        ulong before = Time.GetTicksUsec();
                        explorer.Walk(new Vector3(to.X, 0, to.Z).Normalized() * 4.2f, false, 1 / 30f);
                        worst = Math.Max(worst, (Time.GetTicksUsec() - before) / 1000.0);
                        if (!Inside(explorer.Feet)) continue;
                        inside++;
                        GD.Print(FormattableString.Invariant($"got into {rock.Name} at {explorer.Feet.X:0.0} {explorer.Feet.Z:0.0}, side {side}, after {step} steps, feet {explorer.Feet.Y - at.Origin.Y:0.0} m up"));
                        break;
                    }
                    if (explorer.Feet.Y > island.HeightAt(explorer.Feet.X, explorer.Feet.Z) + 0.6f) climbed++;
                }
        }
        GD.Print($"rocks: {walks} walks, {inside} got inside, {climbed} ended on top, slowest step {worst:0.0} ms");

        // At the height of the chest.
        bool Inside(Vector3 feet) => planting.StonesAround(feet, 6).Concat(landmarks.Around(feet.X, feet.Z, 1).Select(l => (l.Species, l.At))).Any(r => Rocks.Contains(r.Item1, r.Item2.AffineInverse() * (feet + Vector3.Up * 1.1f)));
    }
}
