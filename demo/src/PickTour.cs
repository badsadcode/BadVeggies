using Godot;

namespace BadVeggies.World;

/// <summary>Walks up to one of each plant that can be picked, aims like a player would, picks it bare and takes pictures before,
/// halfway, after and from far away. "-- --shots folder --pick all" or "--pick apple_tree,wheat". Add "--then-chop yes" to fell the trees.</summary>
public sealed class PickTour(string folder, IReadOnlyList<string> species, bool chop)
{
    private readonly string[] _stages = ["1ripe", "2some", "3bare", "4far", "5felled"];
    private readonly List<double> _times = [];
    private Dictionary<string, Picker.Ripe>? _found;
    private int _plant = -1, _stage, _frames, _grabs;
    private bool _aimed;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Planting planting, Farm farm, Picker picker, Lumber lumber, Pickings pickings, bool settled)
    {
        _found ??= Find(planting, farm);
        if (_plant < 0) { Next(); return; }
        if (_plant >= species.Count) return;
        string name = species[_plant];
        if (!_found.TryGetValue(name, out var ripe)) { GD.Print($"{name,-12} not found on the island"); Next(); return; }
        var harvest = ripe.Species.Harvest!;
        float scale = ripe.Transform.Basis.Scale.Y, height = ripe.Species.Height * scale, width = ripe.Species.Width * scale;
        var root = ripe.Transform.Origin;
        if (_frames++ == 0)
        {
            atmosphere.Hour = 14;
            if (_stage is 0 or 3)
            {
                var side = new Vector3(0.75f, 0, 0.66f) * (_stage == 3 ? ripe.Species.Levels[^1].From * scale * 1.2f + 2 : Math.Max(width * 0.5f + 1.1f, 1.4f));
                var eye = root + side;
                eye.Y = island.HeightAt(eye.X, eye.Z) + (_stage == 3 ? Math.Max(side.Length() * 0.7f, 2.5f) : 1.75f);
                camera.Position = eye;
                camera.LookAt(root + Vector3.Up * height * 0.5f);
                camera.Fov = _stage == 3 ? 7 : 65; // from far away through a telescope, or there would be nothing to see
            }
            if (_stage == 0) _aimed = picker.Aim() is { } aim && aim.Species == ripe.Species;
            if (_stage is 1 or 2)
                while (pickings[root] < (_stage == 1 ? 0.5f : 1)) { picker.Pick(ripe); _grabs++; if (_stage == 1) break; }
            if (_stage == 4)
            {
                var tree = planting.Around(root, 0.5f).First(p => p.Species == ripe.Species);
                camera.Position = root + new Vector3(0.75f, 0.45f, 0.66f) * height * 1.3f;
                camera.LookAt(root + Vector3.Up * height * 0.4f);
                var hit = lumber.Touch(tree);
                for (int i = 0; i < hit.Needed; i++) lumber.Strike(hit, new Vector3(-0.6f, 0, 0.8f));
            }
        }
        else if (settled && _stage < 3 && _frames > 20) _times.Add(view.GetProcessDeltaTime() * 1000);
        // Halfway is photographed while the fruit is still in the air.
        if (!settled || _frames < _stage switch { 0 => 60, 1 => 22, 4 => 240, _ => 60 }) return;
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{name}_{_stages[_stage]}.png"));
        _frames = 0;
        if (++_stage < (chop && ripe.Species.Chopped != null ? 5 : 4)) return;
        GD.Print($"{name,-12} at {root.X:0},{root.Z:0}  aim {(_aimed ? "ok" : "MISSED")}  {harvest.Spots.Count,2} spots  {_grabs} grabs  basket {picker.Picked.GetValueOrDefault(harvest.What)} {harvest.What}  frame average {_times.Average():0.0} ms, worst {_times.Max():0.0}");
        Next();

        void Next()
        {
            (_stage, _frames, _grabs) = (0, 0, 0);
            _times.Clear();
            if (++_plant >= species.Count) view.GetTree().Quit();
        }
    }

    private Dictionary<string, Picker.Ripe> Find(Planting planting, Farm farm)
    {
        var found = new Dictionary<string, Picker.Ripe>();
        var village = new Vector3(Settlement.X, 0, Settlement.Z);
        foreach (var plant in farm.Around(village, 400)) if (species.Contains(plant.Species.Name)) found.TryAdd(plant.Species.Name, plant);
        var random = new Random(1);
        for (int i = 0; i < 40000 && found.Count < species.Count; i++)
            foreach (var plant in planting.Around(i == 0 ? village : new Vector3((random.NextSingle() - 0.5f) * 7600, 0, (random.NextSingle() - 0.5f) * 7600), i == 0 ? 150 : 12))
                if (plant.Species.Harvest != null && species.Contains(plant.Species.Name)) found.TryAdd(plant.Species.Name, new(plant.Species, plant.Transform));
        return found;
    }
}
