using System.Globalization;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// "-- --caves survey" looks for hillsides that could have a cave in them and prints the best. "-- --caves cut:name,x,z,turn" writes
/// the ground there to res://caves/name.ground.json, from which make-caves.ps1 makes a cave that fits.
/// </summary>
public static class CaveSurvey
{
    /// <summary>Metres of ground around the mouth that a cave is given.</summary>
    private const int Reach = 136;

    public static void Run(string what, Island island, Settlement village, Landmarks landmarks, Lodes lodes, uint seed)
    {
        if (what.StartsWith("cut:"))
        {
            string[] a = what[4..].Split(',');
            float F(int i) => float.Parse(a[i], CultureInfo.InvariantCulture);
            Cut(island, a[0], F(1), F(2), F(3));
            return;
        }
        var found = new List<(float Good, float X, float Z, string Says)>();
        for (float z = -2600; z <= 2600; z += 12)
            for (float x = -2600; x <= 2600; x += 12)
            {
                float far = new Vector2(x - Settlement.X, z - Settlement.Z).Length();
                if (far is < 230 or > 1500) continue;
                float h = island.HeightAt(x, z);
                if (h < 8 || village.Cleared(x, z) > 0) continue;
                var (sx, sz) = island.SlopeAt(x, z);
                float slope = MathF.Sqrt(sx * sx + sz * sz);
                if (slope is < 0.28f or > 0.62f) continue;
                var up = new Vector2(sx, sz) / slope;
                float Rise(float away, float side) => island.HeightAt(x + up.X * away - up.Y * side, z + up.Y * away + up.X * side) - h;
                if (Rise(12, 0) < 3 || Rise(30, 0) < 9 || Rise(60, 0) < 14 || Rise(30, 30) < 3 || Rise(30, -30) < 3) continue;
                // In front there should be room to stand.
                if (Rise(-8, 0) < -5.5f) continue;
                if (landmarks.Around(x, z, 14).Any() || lodes.Around(x, z, 30).Any()) continue;
                // A cave below a river would raise questions.
                bool dry = true;
                for (float away = -24; away <= 110 && dry; away += 8)
                    for (float side = -70; side <= 70 && dry; side += 8)
                        dry = island.Waterways.LevelAt(x + up.X * away - up.Y * side, z + up.Y * away + up.X * side) <= Waterways.None;
                if (!dry) continue;
                float forest = island.Sample(island.Forest, x - up.X * 10, z - up.Y * 10), turn = Mathf.RadToDeg(MathF.Atan2(-up.X, -up.Y));
                found.Add((Math.Min(Rise(60, 0), 30) * 0.03f - forest * 0.8f - far / 1500, x, z,
                    $"{Biomes.At(x, z, seed)}, {far:0} m from the village, {h:0} m high, slope {Mathf.RadToDeg(MathF.Atan(slope)):0}, rises {Rise(30, 0):0} and {Rise(60, 0):0} m, forest {forest:0.0}, turn {turn:0}"));
            }
        var kept = new List<Vector2>();
        foreach (var (_, x, z, says) in found.OrderByDescending(f => f.Good))
        {
            if (kept.Any(k => k.DistanceTo(new Vector2(x, z)) < 120)) continue;
            kept.Add(new Vector2(x, z));
            GD.Print(string.Create(CultureInfo.InvariantCulture, $"site {x:0},{z:0}: {says}"));
            if (kept.Count == 24) break;
        }
    }

    private static void Cut(Island island, string name, float x, float z, float turn)
    {
        const float step = Island.Spacing;
        int Index(float v) => (int)MathF.Floor((v + Island.Width / 2) / step);
        int left = Index(x - Reach), top = Index(z - Reach), n = (int)(2 * Reach / step) + 2;
        var heights = Enumerable.Range(0, n * n).Select(k => MathF.Round(island.Height[(top + k / n) * Island.Size + left + k % n], 3));
        Directory.CreateDirectory(ProjectSettings.GlobalizePath("res://caves"));
        File.WriteAllText(ProjectSettings.GlobalizePath($"res://caves/{name}.ground.json"), string.Create(CultureInfo.InvariantCulture,
            $"{{\"spacing\": {step}, \"cornerX\": {left * step - Island.Width / 2}, \"cornerZ\": {top * step - Island.Width / 2}, \"columns\": {n}, \"x\": {x}, \"z\": {z}, \"turn\": {turn},\n\"heights\": [{string.Join(", ", heights.Select(h => h.ToString(CultureInfo.InvariantCulture)))}]}}\n"));
        GD.Print($"Wrote the ground of {name}");
    }
}
