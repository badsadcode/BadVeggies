using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using BadVeggies.Bench;
using BadVeggies.Core;
using BadVeggies.Rendering;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string usage = """
    badveggies-bench run                 time every species and style
    badveggies-bench snapshot <folder>   store today's plants to race against later
    badveggies-bench compare <folder>    race today's plants against a snapshot, interleaved

    Options: --only <text>     just plants whose name contains the text, e.g. oak or retro
             --rounds <n>      more rounds, narrower ranges (default 15)
             --plants <n>      forest size (default 5000)
             --shots <folder>  also save what was drawn
    """;
try
{
    var options = new Dictionary<string, string>();
    var words = new List<string>();
    for (int i = 0; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--")) words.Add(args[i]);
        else if (i + 1 < args.Length) options[args[i][2..]] = args[++i];
        else throw new ArgumentException($"{args[i]} needs a value.");
    }
    if (options.Keys.FirstOrDefault(k => k is not ("only" or "rounds" or "plants" or "shots")) is { } unknown) throw new ArgumentException($"Unknown option --{unknown}.");
    string only = options.GetValueOrDefault("only", "");
    int rounds = int.Parse(options.GetValueOrDefault("rounds", "15")), plants = int.Parse(options.GetValueOrDefault("plants", "5000"));
    if (rounds < 8 || plants < 1) throw new ArgumentException("Needs at least 8 rounds and 1 plant.");

    switch (words)
    {
        case ["snapshot", var folder]:
            foreach (var (name, plant) in Presets(only)) PlantExporter.Export(plant, folder, name);
            Console.WriteLine($"Saved to {Path.GetFullPath(folder)}");
            return 0;
        case ["run"]:
            Report.Single(new Runner(plants, rounds, options.GetValueOrDefault("shots")).Run(
                Presets(only).Select(p => new Contest(p.Name, p.Plant.Lods, null)).ToList()));
            return 0;
        case ["compare", var folder]:
            var contests = new List<Contest>();
            foreach (var (name, plant) in Presets(only))
                if (Snapshot.Load(folder, name) is { } old) contests.Add(new Contest(name, plant.Lods, old));
            if (contests.Count == 0) throw new ArgumentException($"No matching plants in {folder}.");
            Report.Compare(new Runner(plants, rounds, options.GetValueOrDefault("shots")).Run(contests));
            return 0;
        default:
            Console.WriteLine(usage);
            return 1;
    }
}
catch (Exception e) when (e is ArgumentException or FormatException or IOException or InvalidDataException or NotSupportedException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static IEnumerable<(string Name, Plant Plant)> Presets(string only) =>
    from species in Species.All
    from style in Enum.GetValues<PlantStyle>()
    let name = $"{species.Species}_{style}".ToLowerInvariant()
    where name.Contains(only, StringComparison.OrdinalIgnoreCase)
    select (name, Plant.Generate(With(species, style)));

static PlantRecipe With(PlantRecipe preset, PlantStyle style)
{
    var recipe = preset.Clone();
    recipe.Restyle(style);
    return recipe;
}

namespace BadVeggies.Bench
{
    /// <param name="Old">Null when there is nothing to race against.</param>
    internal sealed record Contest(string Name, IReadOnlyList<PlantLod> New, IReadOnlyList<PlantLod>? Old);

    /// <summary>GPU milliseconds per round for the two camera positions.</summary>
    internal sealed record Timing(List<double> Above, List<double> Inside);

    internal sealed record Result(Contest Contest, Timing New, Timing? Old);

    internal static class Snapshot
    {
        public static IReadOnlyList<PlantLod>? Load(string folder, string name)
        {
            var lods = new List<PlantLod>();
            foreach (string label in new[] { "LOD0", "LOD1", "LOD2", "Billboard" })
            {
                string path = Path.Combine(folder, $"{name}_{label}.glb");
                if (!File.Exists(path)) continue;
                var (mesh, distance) = GlbReader.Decode(File.ReadAllBytes(path));
                // Files from before distances were stored: use the generator's rule.
                float reach = distance ?? (lods.Count == 0 ? Plant.Extent(mesh) : Plant.Extent(lods[0].Mesh)) * Plant.LodDistances[Math.Min(lods.Count, Plant.LodDistances.Count - 1)];
                lods.Add(new PlantLod(label, mesh, reach, label == "Billboard"));
            }
            if (lods.Count == 0) return null;
            lods[^1] = lods[^1] with { MaxDistance = float.PositiveInfinity };
            return lods;
        }
    }

    /// <summary>
    /// Every round draws every plant in both versions, back to back and in alternating order. Clock changes,
    /// heat and other programs then hit both sides alike, and the comparison is made within each round.
    /// </summary>
    internal sealed class Runner(int plants, int rounds, string? shots)
    {
        private const int Width = 1920, Height = 1080, WarmFrames = 3, MeasuredFrames = 6;
        private const int Above = 0, Headings = 4; // view 0 looks over the canopy, 1..4 look around among the plants

        private GL _gl = null!;
        private PlantRenderer _renderer = null!;
        private uint _target;

        public (List<Result> Results, Timing Empty) Run(IReadOnlyList<Contest> contests)
        {
            var window = Window.Create(WindowOptions.Default with
            {
                Size = new Vector2D<int>(64, 64), IsVisible = false, VSync = false, Title = "BadVeggies benchmark",
                API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3)),
            });
            window.Initialize();
            try
            {
                var context = window.GLContext ?? throw new NotSupportedException("No OpenGL context.");
                _gl = GL.GetApi(context);
                _renderer = new PlantRenderer(name => context.TryGetProcAddress(name, out nint address) ? address : 0, false);
                CreateTarget();
                Console.WriteLine($"{_gl.GetStringS(StringName.Renderer)}, {Width}x{Height}, 4x MSAA, {plants:N0} plants, {rounds} rounds");
                return Measure(contests);
            }
            finally
            {
                _renderer?.Dispose();
                window.Reset();
            }
        }

        private (List<Result>, Timing) Measure(IReadOnlyList<Contest> contests)
        {
            var results = contests.Select(c => new Result(c, new([], []), c.Old is null ? null : new([], []))).ToList();
            var empty = new Timing([], []);
            // Idle GPUs run at a fraction of their clock. Keep it busy until it has sped up.
            var clock = Stopwatch.StartNew();
            _renderer.Upload(contests[0].New);
            while (clock.ElapsedMilliseconds < 1500) Time(contests[0].New, Above);

            clock.Restart();
            for (int round = 0; round < rounds; round++)
            {
                foreach (var result in results)
                {
                    // The old version decides camera, spacing and level distances for both.
                    var reference = result.Contest.Old ?? result.Contest.New;
                    var fresh = Align(result.Contest.New, reference);
                    if (result.Old is null) Visit(fresh, result.New, "new");
                    else if (round % 2 == 0) { Visit(result.Contest.Old!, result.Old, "old"); Visit(fresh, result.New, "new"); }
                    else { Visit(fresh, result.New, "new"); Visit(result.Contest.Old!, result.Old, "old"); }

                    void Visit(IReadOnlyList<PlantLod> lods, Timing timing, string side)
                    {
                        _renderer.Upload(lods);
                        timing.Above.Add(Time(reference, Above));
                        if (round == 0) Shoot($"{result.Contest.Name}_above_{side}");
                        timing.Inside.Add(Inside(reference));
                        if (round == 0) Shoot($"{result.Contest.Name}_inside_{side}");
                    }
                }
                empty.Above.Add(Time(contests[0].New, Above, draw: false));
                empty.Inside.Add(Inside(contests[0].New, draw: false));
                Console.Error.Write($"\rround {round + 1}/{rounds}, {clock.Elapsed.TotalSeconds:0} s ");
            }
            Console.Error.WriteLine();
            return (results, empty);
        }

        private static IReadOnlyList<PlantLod> Align(IReadOnlyList<PlantLod> lods, IReadOnlyList<PlantLod> reference) =>
            lods.Count != reference.Count ? lods : lods.Select((l, i) => l with { MaxDistance = reference[i].MaxDistance }).ToList();

        private double Inside(IReadOnlyList<PlantLod> reference, bool draw = true) =>
            Enumerable.Range(1, Headings).Average(view => Time(reference, view, draw));

        /// <summary>Median GPU time of a few identical frames.</summary>
        private double Time(IReadOnlyList<PlantLod> reference, int view, bool draw = true)
        {
            var scene = View(reference, view) with { Lod = draw ? 0 : Scene.NoPlants };
            for (int i = 0; i < WarmFrames + MeasuredFrames; i++) _renderer.Render(scene);
            var times = new List<double>();
            for (int i = 0; i < WarmFrames + MeasuredFrames; i++)
            {
                double ms = _renderer.Timer.Take(wait: true) ?? throw new NotSupportedException("The GPU timer gave no result.");
                if (i >= WarmFrames) times.Add(ms);
            }
            return Statistics.Median(times);
        }

        private Scene View(IReadOnlyList<PlantLod> reference, int view)
        {
            var (min, max) = reference[0].Mesh.Bounds();
            float size = Vector3.Distance(min, max), spacing = MathF.Max(max.X - min.X, max.Z - min.Z) * 0.95f;
            float heading = MathF.Tau * view / Headings + 0.4f;
            var eye = view == Above ? new Vector3(0, size * 1.6f, size * 4.5f) : new Vector3(0, max.Y * 0.35f, 0);
            var target = view == Above ? new Vector3(0, max.Y / 2, 0) : new Vector3(MathF.Cos(heading) * size, max.Y * 0.5f, MathF.Sin(heading) * size);
            return new Scene((int)_target, Width, Height, eye, target, view == Above ? size * 5 : size,
                ViewMode.Shaded, 0, plants, 1.7f, true, spacing, view == Above ? 0 : spacing * 1.1f);
        }

        private unsafe void CreateTarget()
        {
            uint color = _gl.GenRenderbuffer();
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, color);
            _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.Rgba8, Width, Height);
            _target = _gl.GenFramebuffer();
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _target);
            _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, color);
        }

        private unsafe void Shoot(string name)
        {
            if (shots is null) return;
            var pixels = new byte[Width * Height * 4];
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _target);
            fixed (byte* p = pixels) _gl.ReadPixels(0, 0, Width, Height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            var flipped = new byte[pixels.Length];
            for (int y = 0; y < Height; y++) Array.Copy(pixels, y * Width * 4, flipped, (Height - 1 - y) * Width * 4, Width * 4);
            Directory.CreateDirectory(shots);
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), PngWriter.Encode(new Image(Width, Height, flipped)));
        }
    }

    internal static class Report
    {
        /// <summary>Smaller differences than this are real at best, but never worth acting on.</summary>
        private const double Threshold = 0.02;

        public static void Single((List<Result> Results, Timing Empty) run)
        {
            Console.WriteLine($"\n{"GPU ms per frame",-20}{"above",8}{"inside",9}");
            foreach (var r in run.Results) Console.WriteLine($"{r.Contest.Name,-20}{Statistics.Median(r.New.Above),8:0.00}{Statistics.Median(r.New.Inside),9:0.00}");
            Footer(run.Empty);
        }

        public static void Compare((List<Result> Results, Timing Empty) run)
        {
            Console.WriteLine($"\n{"GPU ms per frame",-18}{"above: old > new",-19}{"change (99% range)",-28}{"inside: old > new",-19}{"change (99% range)",-28}");
            foreach (var r in run.Results) Console.WriteLine($"{r.Contest.Name,-18}{Side(r.Old!.Above, r.New.Above)}{Side(r.Old.Inside, r.New.Inside)}");
            Footer(run.Empty);
        }

        private static string Side(List<double> old, List<double> fresh)
        {
            // Paired: each round compares two measurements taken milliseconds apart.
            var ratio = Statistics.Estimate(old.Zip(fresh, (a, b) => b / a).ToList());
            string verdict = ratio.High < 1 - Threshold ? "faster" : ratio.Low > 1 + Threshold ? "SLOWER" : "same";
            string times = $"{Statistics.Median(old):0.00} > {Statistics.Median(fresh):0.00}";
            string change = $"{Percent(ratio.Median)} ({Percent(ratio.Low)}..{Percent(ratio.High)})";
            return $"{times,-19}{change,-21}{verdict,-7}";
        }

        private static string Percent(double ratio) => $"{(ratio - 1) * 100:+0;-0;0}%";

        private static void Footer(Timing empty) => Console.WriteLine(
            $"\nAn empty scene takes {Statistics.Median(empty.Above):0.00} / {Statistics.Median(empty.Inside):0.00} ms; it is included in every number.");
    }
}
