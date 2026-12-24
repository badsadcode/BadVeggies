using Godot;

namespace BadVeggies.World;

/// <summary>Chops one tree of each kind and takes pictures on the way: untouched, notched, halfway, down, split, and the stump.
/// "-- --shots folder --chop oak_a,sequoia" or "--chop all".</summary>
public sealed class ChopTour(string folder, IReadOnlyList<string> species)
{
    private readonly string[] _stages = ["1whole", "2pieces", "3notch", "4falling", "5down", "6logs", "7stump"];
    private readonly List<(double Ms, string Stage)> _times = [];
    private int _tree = -1, _stage, _frames;
    private Dictionary<string, Standing>? _found;
    private Lumber.Tree? _chopped;
    private Vector3 _side;

    public void Step(Viewport view, Explorer camera, Atmosphere atmosphere, Island island, Planting planting, IReadOnlyList<PlantField> fields, Lumber lumber, bool settled)
    {
        _found ??= Find(planting, island);
        if (_tree < 0) { Next(); return; }
        if (_tree >= species.Count) return;
        if (!_found.TryGetValue(species[_tree], out var plant)) { GD.Print($"{species[_tree],-14} not found on the island"); Next(); return; }
        double frame = view.GetProcessDeltaTime() * 1000;
        float height = Math.Max(plant.Species.Height, plant.Species.Width) * plant.Transform.Basis.Scale.Y;
        if (_frames++ == 0)
        {
            if (_stage == 0)
            {
                // Sideways to the fall, with the neighbours out of the way.
                _side = new Vector3(0.8f, 0, 0.6f);
                foreach (var other in planting.Around(plant.Transform.Origin, height * 1.7f).Where(o => o.Spot != plant.Spot).ToList())
                    planting.Fell(other, fields);
                atmosphere.Hour = 15;
            }
            bool close = _stage is 2 or 6;
            var middle = plant.Transform * plant.Species.Chopped!.Cut;
            var fall = Fall();
            var look = close ? middle : plant.Transform.Origin + Vector3.Up * height * 0.38f + (_stage >= 3 ? fall * height * 0.3f : Vector3.Zero);
            float radius = plant.Species.Chopped.Radius * plant.Transform.Basis.Scale.Y;
            var eye = close ? middle - fall * (radius * 3 + 1.2f) + _side * (radius + 0.6f) + Vector3.Up * (_stage == 6 ? 1.2f + radius : 0.5f + radius * 0.5f) : look + _side * height * 1.35f + Vector3.Up * height * 0.12f;
            eye.Y = Math.Max(eye.Y, island.HeightAt(eye.X, eye.Z) + 1.2f);
            camera.Position = eye;
            camera.LookAt(look);
            if (_stage == 1) _chopped = lumber.Touch(plant);
            if (_stage == 2) for (int i = 1; i < _chopped!.Needed; i++) lumber.Strike(_chopped, fall);
            if (_stage == 3) lumber.Strike(_chopped!, fall);
            if (_stage == 5) for (int i = 0; i < 3; i++) lumber.Strike(_chopped!, fall);
        }
        if (_stage > 0 && _frames > 1) _times.Add((frame, _stages[_stage] + " " + _frames));
        bool ready = _stage switch
        {
            0 => settled && _frames > 90,
            3 => _chopped!.Angle > 0.7f || _chopped.State == Lumber.State.Down,
            4 => _chopped!.State == Lumber.State.Down && _frames > 60,
            5 => _frames > 150,
            _ => _frames > 40,
        };
        if (!ready) { if (_frames > 6000) { GD.Print($"{species[_tree],-14} got stuck at {_stages[_stage]}"); Next(); } return; }
        view.GetTexture().GetImage().SavePng(Path.Combine(folder, $"{species[_tree]}_{_stages[_stage]}.png"));
        _frames = 0;
        if (++_stage < _stages.Length) return;
        _times.Sort();
        GD.Print($"{species[_tree],-14} at {plant.Transform.Origin.X:0},{plant.Transform.Origin.Z:0} {height,5:0.0} m  {_chopped!.Needed,2} hits  lies at {Mathf.RadToDeg(_chopped.Angle),4:0} degrees  {_chopped.Parts.Logs.Count,2} logs  frame average {_times.Average(t => t.Ms):0.0} ms, worst {string.Join(", ", _times.TakeLast(3).Reverse().Select(t => $"{t.Ms:0} at {t.Stage}"))}");
        Next();

        Vector3 Fall() => new(-0.6f, 0, 0.8f);
        void Next()
        {
            (_stage, _frames) = (0, 0);
            _times.Clear();
            if (++_tree >= species.Count) view.GetTree().Quit();
        }
    }

    /// <summary>Looks at random spots until it has a tree of every kind on fairly level ground.</summary>
    private Dictionary<string, Standing> Find(Planting planting, Island island)
    {
        var found = new Dictionary<string, Standing>();
        var random = new Random(1);
        // Fruit trees grow only in the village.
        foreach (var plant in planting.Around(new Vector3(Settlement.X, 0, Settlement.Z), 150))
            if (plant.Species.Chopped != null && plant.Species.Harvest != null && species.Contains(plant.Species.Name)) found.TryAdd(plant.Species.Name, plant);
        for (int i = 0; i < 60000 && found.Count < species.Count; i++)
        {
            var at = new Vector3((random.NextSingle() - 0.5f) * 7600, 0, (random.NextSingle() - 0.5f) * 7600);
            if (island.HeightAt(at.X, at.Z) < -0.8f) continue;
            foreach (var plant in planting.Around(at, 12))
            {
                var (sx, sz) = island.SlopeAt(plant.Transform.Origin.X, plant.Transform.Origin.Z);
                if (plant.Species.Chopped != null && sx * sx + sz * sz < 0.2f && species.Contains(plant.Species.Name)) found.TryAdd(plant.Species.Name, plant);
            }
        }
        return found;
    }
}
