using System.Diagnostics;
using BadVeggies.Core;

// badveggies export --species oak [--style lowpoly] [--budget 1200] [--seed 7] [--variants 5] [--name oak] [--chopped yes] [--pickable yes] [--out folder]
// badveggies export --recipe oak.veggie.json [...]
// badveggies sheet  [--out sheet.png] [--region asia] [--species oak,wheat] [--style realistic] [--size 190] [--night yes] [--levels all]   contact sheet
try
{
    var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 1; i < args.Length; i += 2)
    {
        if (!args[i].StartsWith("--") || i + 1 >= args.Length) throw new ArgumentException($"Expected --option value, got '{args[i]}'.");
        options[args[i][2..]] = args[i + 1];
    }
    switch (args.FirstOrDefault())
    {
        case "export": Export(options); return 0;
        case "sheet": Sheet(options); return 0;
        default:
            Console.WriteLine("Usage: badveggies export --species <name> | --recipe <file> [--style " + string.Join("|", Enum.GetNames<PlantStyle>()).ToLowerInvariant() + "] [--budget n] [--seed n] [--variants n] [--name x] [--chopped yes|no] [--pickable yes|no] [--out folder]");
            Console.WriteLine("       badveggies sheet [--out file.png] [--region name] [--species name,name] [--style name] [--size pixels] [--night yes|no] [--levels ends|all]");
            foreach (var (region, plants) in Species.Regions) Console.WriteLine($"{region}: {string.Join(", ", plants.Select(s => s.Species))}");
            return args.Length == 0 ? 0 : 1;
    }
}
catch (Exception e) when (e is ArgumentException or FormatException or IOException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static void Export(Dictionary<string, string> o)
{
    var recipe = o.TryGetValue("recipe", out var file) ? PlantRecipe.FromJson(File.ReadAllText(file)) : Species.Get(o.GetValueOrDefault("species", ""));
    if (o.TryGetValue("style", out var style)) recipe.Restyle(Enum.Parse<PlantStyle>(style, true));
    if (o.TryGetValue("budget", out var budget)) recipe.TriangleBudget = int.Parse(budget);
    if (o.TryGetValue("seed", out var seed)) recipe.Seed = ulong.Parse(seed);
    string name = o.GetValueOrDefault("name", recipe.Name);
    bool chopped = Yes("chopped"), pickable = Yes("pickable");
    int variants = int.Parse(o.GetValueOrDefault("variants", "1"));
    for (int i = 0; i < variants; i++)
    {
        var plant = Plant.Generate(recipe);
        PlantExporter.Export(plant, o.GetValueOrDefault("out", "."), variants == 1 ? name : $"{name}_{i + 1:00}", chopped, pickable);
        Console.WriteLine($"{name} seed {recipe.Seed}: {string.Join(" / ", plant.Lods.Select(l => l.Mesh.TriangleCount))} triangles");
        recipe.Seed++;
    }

    bool Yes(string option) => o.GetValueOrDefault(option, "no").ToLowerInvariant() switch { "yes" => true, "no" => false, var other => throw new ArgumentException($"--{option} takes yes or no, not '{other}'.") };
}

static void Sheet(Dictionary<string, string> o)
{
    string path = o.GetValueOrDefault("out", "sheet.png"), region = o.GetValueOrDefault("region", "");
    PlantStyle[] styles = o.TryGetValue("style", out var only) ? [Enum.Parse<PlantStyle>(only, true)] : Enum.GetValues<PlantStyle>();
    var shown = Species.Regions.Where(r => r.Region.Contains(region, StringComparison.OrdinalIgnoreCase)).SelectMany(r => r.Plants).ToList();
    if (o.TryGetValue("species", out var names)) shown = names.Split(',').Select(Species.Get).ToList();
    if (shown.Count == 0) throw new ArgumentException($"Unknown region '{region}'. Known: {string.Join(", ", Species.Regions.Select(r => r.Region))}");
    int cell = int.Parse(o.GetValueOrDefault("size", "190"));
    bool night = o.GetValueOrDefault("night", "no") == "yes", all = o.GetValueOrDefault("levels", "ends") == "all";
    int columns = styles.Length * (all ? 4 : 2); // per style: nearest and last solid level, or every one
    var pixels = new byte[cell * columns * cell * shown.Count * 4];
    for (int i = 0; i < pixels.Length; i += 4) { (pixels[i], pixels[i + 1], pixels[i + 2]) = night ? ((byte)17, (byte)21, (byte)32) : ((byte)176, (byte)190, (byte)196); pixels[i + 3] = 255; }
    int row = 0;
    foreach (var species in shown)
    {
        int column = 0;
        foreach (var style in styles)
        {
            var recipe = species.Clone().Restyle(style);
            var clock = Stopwatch.StartNew();
            var plant = Plant.Generate(recipe);
            double ms = clock.Elapsed.TotalMilliseconds;
            var shade = Rasterizer.MeasureOverdraw(plant.Lods[0].Mesh);
            Console.WriteLine($"{species.Species,-16}{style,-9} budget {recipe.TriangleBudget,5}  tris {string.Join(" / ", plant.Lods.Select(l => l.Mesh.TriangleCount)),-26} overdraw {shade.Tested:0.0}x (worst {shade.Overdraw:0.0}x)  wasted {shade.Wasted:P0}  covers {shade.Covered:P0}  {ms:0} ms");
            if (all) column = Array.IndexOf(styles, style) * 4;
            foreach (var lod in all ? plant.Lods.Take(4) : [plant.Lods[0], plant.Lods[Math.Max(plant.Lods.Count - 2, 0)]]) Blit(Rasterizer.Thumbnail(lod.Mesh, cell, night: night), column++ * cell, row * cell);
        }
        row++;
    }
    File.WriteAllBytes(path, PngWriter.Encode(new Image(cell * columns, cell * shown.Count, pixels)));

    void Blit(Image image, int x0, int y0)
    {
        for (int y = 0; y < cell; y++)
            for (int x = 0; x < cell; x++)
            {
                int s = (y * cell + x) * 4, d = ((y0 + y) * cell * columns + x0 + x) * 4;
                int a = image.Pixels[s + 3];
                for (int k = 0; k < 3; k++) pixels[d + k] = (byte)((image.Pixels[s + k] * a + pixels[d + k] * (255 - a)) / 255);
            }
    }
}
