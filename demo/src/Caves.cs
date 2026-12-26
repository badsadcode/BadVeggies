using Godot;

namespace BadVeggies.World;

/// <summary>All caves of the island, the lantern, and what is left of the world for somebody who is in one of them.</summary>
public sealed partial class Caves : Node3D
{
    // Beyond: how far somebody may tunnel away from a cave: as far as BadCaves put rock around it, and a little more.
    private const float Bite = 0.62f, Beyond = 14, Lowest = 1.6f;
    private readonly Island _island;
    private readonly List<Cavern> _all = [];
    private readonly OmniLight3D _lantern = new()
    {
        LightColor = new Color(1, 0.88f, 0.7f), OmniRange = 17, OmniAttenuation = 1.25f, ShadowEnabled = true, ShadowBias = 0.06f, LightSpecular = 0.35f,
        Position = new Vector3(-0.3f, -0.28f, -0.25f), Layers = Cavern.Both, Visible = false, LightVolumetricFogEnergy = 0,
    };
    private bool? _wish; // on or off by hand; off only until the next time outside
    private float _glow;
    private double _time;

    public IReadOnlyList<Cavern> All => _all;
    /// <summary>The one the eye is in.</summary>
    public Cavern? Inside { get; private set; }
    /// <summary>Whether nothing of the world outside can be seen.</summary>
    public bool Deep { get; private set; }
    /// <summary>Drops ore: which, where, which way it flies, how many.</summary>
    public Action<string, Vector3, Vector3, int> Drop { get; set; } = (_, _, _, _) => { };

    public Caves(Island island)
    {
        _island = island;
        var water = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/cave_water.gdshader") };
        foreach (string file in DirAccess.GetFilesAt("res://caves").Where(f => f.EndsWith(".cave.json")))
        {
            var cave = new Cavern(file[..^10], island, water);
            _all.Add(cave);
            AddChild(cave);
        }
    }

    /// <summary>Gives somebody a lantern to carry.</summary>
    public void Hand(Explorer explorer) => explorer.AddChild(_lantern);

    /// <summary>The cave that somebody at this place is in, so that the ground above does not count.</summary>
    public Cavern? Under(Vector3 feet) => _all.FirstOrDefault(c => c.Box.Grow(Beyond).HasPoint(feet) && (c.InHole(feet.X, feet.Z) || feet.Y < _island.HeightAt(feet.X, feet.Z) - 1.2f));
    private Cavern? Near(Vector3 p) => _all.FirstOrDefault(c => c.Box.Grow(Beyond).HasPoint(p));

    public bool Before(float x, float z, float margin) => _all.Any(c => c.Before(x, z, margin));
    public bool Keeps(float x, float z) => _all.Any(c => c.Keeps(x, z));
    public bool InHole(float x, float z) => _all.Any(c => c.InHole(x, z));
    public float Floor(Vector3 feet) => Near(feet)?.Floor(feet) ?? float.NegativeInfinity;
    public float Headroom(Vector3 from) => (Near(from)?.Ceiling(from) ?? float.PositiveInfinity) - from.Y;

    /// <summary>Where a step ends. Nobody squeezes in where the roof comes down to the ground, or steps out of the rock.</summary>
    public Vector3 Step(Vector3 from, Vector3 to)
    {
        if (Near(to) is not { } cave) return to;
        to = cave.PushOut(to);
        if (Fits(to) || !Fits(from)) return to;
        var (x, z) = (to with { Z = from.Z }, to with { X = from.X });
        return Fits(x) ? x : Fits(z) ? z : new Vector3(from.X, to.Y, from.Z);

        bool Fits(Vector3 p)
        {
            if (Under(p) != cave) return true;
            float floor = cave.Floor(p);
            return float.IsFinite(floor) && cave.Ceiling(p with { Y = floor + 0.5f }) - floor > Lowest;
        }
    }

    public (float Day, float Fire)? LightAt(Vector3 eye) => Inside is { } cave ? (cave.DaylightAt(eye), _lantern.Visible ? 0.55f : cave.LampNear(eye) ? 0.3f : 0.02f) : null;

    /// <summary>The lantern on or off.</summary>
    public void Light() => _wish = !_lantern.Visible;

    public void Update(Explorer explorer, float delta)
    {
        var eye = explorer.GlobalPosition;
        Inside = Under(eye + Vector3.Down * 0.6f);
        Deep = false;
        foreach (var cave in _all) Deep |= cave.Update(eye, cave == Inside);
        explorer.CullMask = Deep ? Cavern.Buried : 0xFFFFF;
        if (Inside == null && _wish == false && _glow <= 0.01f) _wish = null;
        bool on = _wish ?? (Inside is { } dark && dark.DaylightAt(eye) < 0.3f);
        _glow = Mathf.MoveToward(_glow, on ? 1 : 0, delta * 2.5f);
        _lantern.Visible = _glow > 0;
        _time += delta;
        _lantern.LightEnergy = 1.5f * _glow * (1 + 0.05f * MathF.Sin((float)_time * 11) + 0.04f * MathF.Sin((float)_time * 17.3f));
    }

    /// <summary>Something in a wall that could be hit.</summary>
    /// <param name="Ore">Null for plain rock.</param>
    public readonly record struct Spot(Cavern Cave, Vector3 At, Cavern.Place? Ore, bool Breaks);

    public Spot? Aim(Vector3 eye, Vector3 look, float reach) =>
        Under(eye + Vector3.Down * 0.6f) is { } cave && cave.Aim(eye, look, reach) is { } at ? new Spot(cave, at, cave.OreAt(at), cave.Breaks(at + look * 0.2f)) : null;

    /// <summary>One blow with the pickaxe.</summary>
    /// <returns>Whether anything came off.</returns>
    public bool Strike(Spot spot, Vector3 look)
    {
        var (volume, loose, fallen) = spot.Cave.Dig(spot.At + look * 0.12f, Bite);
        Bits.Burst(this, spot.At - look * 0.05f, 14, new Color(0.2f, 0.19f, 0.18f), 0.06f, 0.12f, -look + Vector3.Up * 0.4f, 3, 1, 9.8f);
        foreach (var at in fallen) Bits.Burst(this, at, 24, new Color(0.3f, 0.28f, 0.25f), 0.12f, 0.3f, Vector3.Down, 1.5f, 1.2f, 9.8f);
        foreach (var place in loose)
        {
            var at = spot.Cave.Transform * place.At;
            if (place.Kind == "ore") Drop(place.Mineral, at + spot.Cave.Basis * place.Normal * 0.35f, spot.Cave.Basis * place.Normal, 2 + (int)(place.Size * 3));
            else Bits.Burst(this, at + Vector3.Up, 22, new Color(0.22f, 0.14f, 0.08f), 0.12f, 0.6f, Vector3.Up, 2, 1.2f, 9.8f);
        }
        return volume > 0;
    }
}
