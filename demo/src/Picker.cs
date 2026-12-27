using Godot;

namespace BadVeggies.World;

/// <summary>
/// Picking: finds the ripe plant you look at, takes a handful off it and lets that fly into the basket. The plant stays an
/// instance in its <see cref="PlantField"/>; one number per plant tells the shader how much of its fruit to leave out.
/// </summary>
public sealed partial class Picker(Planting planting, Farm farm, Pickings pickings, IReadOnlyList<PlantField> fields, Explorer explorer) : Node3D
{
    private const float Reach = 2.6f, Pause = 0.3f, Flight = 0.5f, Swath = 0.75f;
    private const int MostFlying = 40;
    private const int MostLines = 8;

    private readonly Dictionary<string, int> _basket = [];
    private readonly List<string> _latest = []; // newest last
    private readonly List<Flying> _flying = [];
    private Ripe? _target;
    private bool _picking;
    private float _rest, _look;

    /// <summary>A plant with something on it.</summary>
    public readonly record struct Ripe(Species Species, Transform3D Transform);
    private readonly record struct Flying(MeshInstance3D Node, Vector3 From, Vector3 Spin, float Scale, float Start);
    private float _clock;

    /// <summary>What a hand could do right now, for the screen.</summary>
    public string Hint { get; private set; } = "";
    public string Basket { get; private set; } = "";
    public IReadOnlyDictionary<string, int> Picked => _basket;

    public override void _Ready()
    {
        // Behind the loading screen, or the first apple would wait for its shader.
        var sample = new MeshInstance3D { Mesh = PlantLibrary.Harvests.First(h => h.ItemMaterial == null).Item, Position = explorer.GlobalPosition - explorer.GlobalBasis.Z * 5 };
        AddChild(sample);
        GetTree().CreateTimer(1).Timeout += sample.QueueFree;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right } button) _picking = button.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured;
    }

    /// <param name="busy">The hands hold something else.</param>
    public void Work(float delta, bool busy = false)
    {
        if (busy) { (_target, _picking, Hint, _look) = (null, false, "", 0); return; }
        if ((_look -= delta) <= 0) { _target = Aim(); _look = 0.08f; }
        _rest -= delta;
        if (_picking && _rest <= 0 && _target is { } ripe)
        {
            Pick(ripe);
            _rest = Pause;
            _look = 0;
        }
        Hint = _target is { } t ? $"right click to pick {t.Species.Harvest!.What}" : "";
    }

    /// <summary>The plant closest to the middle of the view, if a hand could reach it.</summary>
    public Ripe? Aim()
    {
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        Ripe? best = null;
        float least = float.MaxValue;
        foreach (var plant in farm.Around(eye, Reach + 1)) Try(plant);
        foreach (var plant in planting.Around(eye, Reach + 5)) if (plant.Species.Harvest != null) Try(new Ripe(plant.Species, plant.Transform));
        return best;

        void Try(Ripe plant)
        {
            if (pickings[plant.Transform.Origin] >= 1) return;
            float scale = plant.Transform.Basis.Scale.Y, radius = Math.Max(plant.Species.Width * scale * 0.45f, 0.12f);
            Vector3 root = plant.Transform.Origin, top = root + plant.Transform.Basis.Y * plant.Species.Height;
            var on = Geometry3D.GetClosestPointsBetweenSegments(root, top, eye, eye + look * (Reach + radius));
            float away = eye.DistanceTo(Geometry3D.GetClosestPointToSegment(eye, root, top)) - radius, beside = on[0].DistanceTo(on[1]) / radius;
            if (away > Reach || beside > 1.1f || beside + away * 0.15f > least) return;
            (least, best) = (beside + away * 0.15f, plant);
        }
    }

    /// <summary>One grab. Of grain, everything the sickle passes.</summary>
    public void Pick(Ripe plant)
    {
        var harvest = plant.Species.Harvest!;
        if (!harvest.Mown) { Take(plant); return; }
        foreach (var other in farm.Around(plant.Transform.Origin, Swath).Where(o => o.Species == plant.Species && pickings[o.Transform.Origin] < 1).ToList()) Take(other);
    }

    private void Take(Ripe plant)
    {
        var harvest = plant.Species.Harvest!;
        var root = plant.Transform.Origin;
        int all = harvest.Spots.Count, done = Mathf.RoundToInt(pickings[root] * all), count = Math.Min(harvest.Handful, all - done);
        pickings[root] = (done + count) / (float)all;
        foreach (var field in fields) field.Pick(root, pickings[root]);
        _basket[harvest.What] = _basket.GetValueOrDefault(harvest.What) + count * harvest.Yield;
        _latest.Remove(harvest.What);
        _latest.Add(harvest.What);
        List();
        for (int i = 0; i < count * harvest.Yield && _flying.Count < MostFlying; i++)
        {
            float scale = plant.Transform.Basis.Scale.Y * harvest.ItemScale, random = GD.Randf();
            var from = plant.Transform * harvest.Spots[done + i / harvest.Yield] + (harvest.Yield > 1 ? new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f) * 0.3f : Vector3.Zero);
            var node = new MeshInstance3D { Mesh = harvest.Item, MaterialOverride = harvest.ItemMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(Basis.FromScale(Vector3.One * scale), from) };
            AddChild(node);
            _flying.Add(new Flying(node, from, new Vector3(random * 5 - 2.5f, 4, 2 - random * 4), scale, _clock + i * 0.025f));
        }
    }

    public List<SaveGame.Amount> Store() => [.. _latest.Select(w => new SaveGame.Amount(w, _basket[w]))];
    public void Restore(List<SaveGame.Amount> amounts)
    {
        foreach (var a in amounts) { _basket[a.What] = a.Count; _latest.Add(a.What); }
        if (amounts.Count > 0) List();
    }

    private void List()
    {
        var lines = _latest.TakeLast(MostLines).Select(w => $"{char.ToUpperInvariant(w[0])}{w[1..]}  {_basket[w]}");
        Basket = string.Join("\n", _latest.Count > MostLines ? lines.Prepend($"and {_latest.Count - MostLines} more") : lines);
    }

    public override void _Process(double delta)
    {
        _clock += (float)delta;
        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            var (node, from, spin, scale, start) = _flying[i];
            float t = (_clock - start) / Flight;
            if (t <= 0) continue;
            if (t >= 1) { node.QueueFree(); _flying.RemoveAt(i); continue; }
            // Up a little, then down to where a basket would hang on your arm. The basket moves, so it is aimed at anew every frame.
            var basket = explorer.GlobalTransform * new Vector3(0.28f, -0.62f, -0.7f);
            float ease = t * t * (3 - 2 * t);
            node.Transform = new Transform3D(Basis.FromEuler(spin * t) * Basis.FromScale(Vector3.One * scale * (1 - 0.45f * ease)), from.Lerp(basket, ease) + Vector3.Up * MathF.Sin(MathF.PI * t) * 0.18f);
        }
    }
}
