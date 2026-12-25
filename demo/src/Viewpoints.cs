using Godot;

namespace BadVeggies.World;

/// <param name="Above">Metres above the ground or water. Negative dives.</param>
/// <param name="Yaw">Degrees; 0 looks north, 90 west.</param>
public sealed record Viewpoint(string Name, float X, float Z, float Above, float Yaw, float Pitch, float Hour)
{
    public Vector3 Resolve(Island island) => new(X, Math.Max(island.HeightAt(X, Z), island.WaterAt(X, Z)) + Above, Z);
}

public static class Viewpoints
{
    public static Viewpoint Reef { get; } = new("reef", 1170, 2760, -2.5f, 60, -8, 12);

    /// <summary>The first ten have a number key, the tenth is 0; the rest are for taking pictures.</summary>
    public static IReadOnlyList<Viewpoint> All { get; } =
    [
        new("sunset", 760, 1000, 1.75f, 105, 3, 19.3f),
        new("valley", 100, 600, 30, 15, -2, 19),
        new("redwoods", -1650, -2000, 2.5f, 20, 14, 11),
        new("blossom", 700, -2350, 2, 120, 5, 8.5f),
        new("swamp", 3000, -420, 3, 100, 0, 9),
        new("rainforest", 1000, 2235, 2, 35, 6, 10),
        new("savanna", -1500, 1750, 6, 40, -2, 17),
        new("outback", 2450, 750, 6, 60, -3, 16),
        new("above", 1800, 2600, 420, 25, -16, 15),
        new("village", 655, 735, 9, 55, -8, 18.8f),
        new("loch", 700, 1100, 45, 100, -4, 19.5f),
        new("meadow", 1500, 1500, 1.75f, 20, 0, 17.5f),
        new("forest", 1000, 640, 1.75f, -115, 8, 7.4f),
        new("desert", -2650, 250, 2.5f, 60, 2, 17.5f),
        new("summit", -1230, -900, 14, -120, -14, 16),
        new("lilies", -263, -60, 2.5f, 180, -12, 11),
        Reef,
        new("kelp", -60, -3130, -6, 215, 14, 12),
        new("fields", 571.5f, 637.5f, 2.2f, -131, -6, 16),
        new("vineyard", 553, 687.5f, 1.8f, -128, -4, 15),
        new("garden", 676, 634, 1.8f, 100, -22, 11),
        new("ivy", 761.7f, 807.9f, 1.7f, 30, 4, 11),
    ];
}

/// <summary>Visits viewpoints, saves a picture of each and prints what it cost. "-- --shots folder [--only a,b] [--hour h]"
/// With "-- --glide seconds" it flies over the island instead and reports how even the frames are.</summary>
public sealed class Capture(string folder, IReadOnlyList<Viewpoint> stops, float glide)
{
    private const int Warmup = 100, Measure = 60;
    private int _stop = -1, _frames;
    private double _gpu, _cpu;
    private readonly List<double> _times = [];

    public static string? Option(string name)
    {
        string[] args = OS.GetCmdlineUserArgs();
        return Array.IndexOf(args, name) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>"--at x,z,above,yaw,pitch,hour" tries a new spot, or several split by ";", without touching the code. Without "--shots" the game starts there.</summary>
    public static Viewpoint[] Spots() => Option("--at") is not { } at ? [] : [.. at.Split(';').Select((t, i) =>
        t.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() is var n ? new Viewpoint($"at{i}", n[0], n[1], n[2], n[3], n[4], n[5]) : null!)];

    public static Capture? FromCommandLine()
    {
        if (Option("--glide") is { } seconds)
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            return new Capture("", [Viewpoints.All[0]], float.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture));
        }
        if (Option("--shots") is not { } folder) return null;
        IEnumerable<Viewpoint> stops = Viewpoints.All;
        if (Option("--only") is { } only) stops = stops.Where(s => only.Split(',').Contains(s.Name));
        if (Spots() is { Length: > 0 } spots) stops = spots;
        if (Option("--hour") is { } hour) stops = stops.Select(s => s with { Hour = float.Parse(hour, System.Globalization.CultureInfo.InvariantCulture) });
        Directory.CreateDirectory(folder);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        return new Capture(folder, [.. stops], 0);
    }

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, bool settled, Func<string> stats)
    {
        if (glide > 0) { Glide(view, camera, atmosphere); return; }
        if (_stop < 0 || _frames >= Warmup + Measure)
        {
            if (_stop >= 0)
            {
                view.GetTexture().GetImage().SavePng(Path.Combine(folder, stops[_stop].Name + ".png"));
                GD.Print($"{stops[_stop].Name,-9} GPU {_gpu / Measure:0.00} ms  render CPU {_cpu / Measure:0.00} ms  {stats()}");
            }
            if (++_stop >= stops.Count) { view.GetTree().Quit(); _frames = int.MinValue; return; }
            var spot = stops[_stop];
            camera.Place(spot.Resolve(island), spot.Yaw, spot.Pitch);
            atmosphere.Hour = spot.Hour;
            _frames = 0; _gpu = _cpu = 0;
            return;
        }
        if (!settled) { _frames = Math.Min(_frames, 1); return; }
        if (_frames++ < Warmup) return;
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view.GetViewportRid());
        _cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(view.GetViewportRid()) + RenderingServer.GetFrameSetupTimeCpu();
    }

    private void Glide(Viewport view, Explorer camera, Atmosphere atmosphere)
    {
        double delta = view.GetProcessDeltaTime();
        if (!camera.Gliding) { camera.Gliding = camera.Flying = true; atmosphere.Hour = stops[0].Hour; }
        camera.Move((float)delta);
        // The first second still compiles shaders and fills caches.
        if ((_gpu += delta) > 1) _times.Add(delta * 1000);
        if (_gpu < glide + 1) return;
        _times.Sort();
        GD.Print($"glide {glide:0} s: {_times.Count} frames, average {_times.Average():0.0} ms, 99% under {_times[_times.Count * 99 / 100]:0.0} ms, worst {_times[^1]:0.0} ms, over 33 ms: {_times.Count(t => t > 33)}");
        view.GetTree().Quit();
        _gpu = double.NegativeInfinity;
    }
}
