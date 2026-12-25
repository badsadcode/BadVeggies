using Godot;

namespace BadVeggies.World;

/// <summary>
/// Water in the air: the breath of whales, and the splash where something leaves the sea or falls back into it. The rings and the foam
/// on the water itself are drawn by splash.gdshaderinc, which is told here where the latest splashes are.
/// </summary>
public sealed partial class Spray(ShaderMaterial sea) : Node3D
{
    private const int Rings = 8; // as in splash.gdshaderinc
    private const float Forgotten = 14; // seconds

    private sealed record Jet(GpuParticles3D Drops, Material Way, QuadMesh Drop);

    private Jet[] _breaths = [], _crowns = [], _mists = [];
    private readonly (float Weight, float Left)[] _breathing = new (float, float)[8], _splashing = new (float, float)[8];
    private readonly List<(Vector4 Ring, float Weight)> _rings = []; // x, z, metres across, seconds ago

    public override void _Ready()
    {
        var soft = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f),
            Gradient = new Gradient { Offsets = [0, 0.3f, 0.65f, 1], Colors = [Colors.White, new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 0)] },
        };
        _breaths = [.. Enumerable.Range(0, 8).Select(_ => Make(soft, 260, Cloud([0, 0.25f, 1], [0.55f, 0.4f, 0], 0.35f)))];
        _crowns = [.. Enumerable.Range(0, 8).Select(_ => Make(Broken(), 1300, new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/drops.gdshader") }))];
        _mists = [.. Enumerable.Range(0, 8).Select(_ => Make(soft, 70, Cloud([0, 0.12f, 0.4f, 1], [0, 0.22f, 0.14f, 0], 0.3f)))];
    }

    private static ParticleProcessMaterial Cloud(float[] when, float[] shows, float starts)
    {
        var fade = new GradientTexture1D { Gradient = new Gradient { Offsets = when, Colors = [.. shows.Select(a => new Color(1, 1, 1, a))] } };
        var swell = new CurveTexture { Curve = new Curve() };
        swell.Curve.AddPoint(new Vector2(0, starts));
        swell.Curve.AddPoint(new Vector2(1, 1));
        return new ParticleProcessMaterial { Direction = Vector3.Up, EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, ColorRamp = fade, ScaleCurve = swell, ScaleMin = 0.25f, ScaleMax = 1.5f, AngleMax = 360 };
    }

    private Jet Make(Texture2D look, int amount, Material way)
    {
        var water = new StandardMaterial3D
        {
            AlbedoTexture = look, AlbedoColor = new Color(0.92f, 0.95f, 0.96f), BacklightEnabled = true, Backlight = new Color(0.58f, 0.61f, 0.63f), VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, Roughness = 1, Metallic = 0, RenderPriority = 1, // after the sea
        };
        var drop = new QuadMesh { Material = water };
        var drops = new GpuParticles3D { Amount = amount, OneShot = true, Emitting = false, FixedFps = 60, ProcessMaterial = way, DrawPass1 = drop, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(drops);
        return new Jet(drops, way, drop);
    }

    private static ImageTexture? _broken;
    /// <summary>A handful of drops of all sizes, thick in the middle. Many of these on top of each other look like torn water, and one like a few drops.</summary>
    private static ImageTexture Broken()
    {
        if (_broken != null) return _broken;
        const int size = 128;
        var dice = new Random(5);
        var shows = new float[size * size];
        for (int i = 0; i < 95; i++)
        {
            float far = MathF.Pow(dice.NextSingle(), 0.8f) * 0.44f * size, turn = dice.NextSingle() * MathF.Tau, r = 1.1f + MathF.Pow(dice.NextSingle(), 4) * 7 * (1 - far / size);
            float x = size / 2f + MathF.Cos(turn) * far, y = size / 2f + MathF.Sin(turn) * far;
            for (int v = Math.Max((int)(y - r - 1), 0); v <= Math.Min(y + r + 1, size - 1); v++)
                for (int u = Math.Max((int)(x - r - 1), 0); u <= Math.Min(x + r + 1, size - 1); u++)
                    shows[v * size + u] = MathF.Max(shows[v * size + u], Math.Clamp(r - MathF.Sqrt((u - x) * (u - x) + (v - y) * (v - y)) + 0.5f, 0, 1) * 0.9f);
        }
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, [.. shows.SelectMany(a => (byte[])[255, 255, 255, (byte)(a * 255)])]);
        image.GenerateMipmaps();
        return _broken = ImageTexture.CreateFromImage(image);
    }

    /// <param name="size">Metres across.</param>
    /// <param name="breath">A cloud that rises and drifts off, instead of water that falls back.</param>
    /// <param name="ahead">How whoever made it moves, metres a second.</param>
    public void Burst(Vector3 at, float size, bool breath, Vector3 ahead)
    {
        // Fish jump all over the bay. Those that are hardly seen must not take the place of a big one nearby.
        float weight = size / (at.DistanceTo(GetViewport().GetCamera3D().GlobalPosition) + 4);
        if (weight < 0.003f) return;
        var busy = breath ? _breathing : _splashing;
        int slot = Enumerable.Range(0, busy.Length).MinBy(i => busy[i].Left > 0 ? busy[i].Weight : 0);
        if (busy[slot].Left > 0 && busy[slot].Weight > weight) return;
        if (breath) Breathe(slot, at, size); else Splash(slot, at, size, ahead, weight);
        busy[slot] = (weight, 1 + MathF.Sqrt(size));
    }

    private void Breathe(int slot, Vector3 at, float size)
    {
        var (drops, material, drop) = _breaths[slot];
        var way = (ParticleProcessMaterial)material;
        float speed = MathF.Sqrt(size) * 6;
        drop.Size = Vector2.One * size * 0.26f;
        (way.EmissionSphereRadius, way.Spread) = (size * 0.04f, 9);
        (way.InitialVelocityMin, way.InitialVelocityMax) = (speed * 0.35f, speed);
        way.Gravity = new Vector3(0.5f, -2.2f, 0.3f);
        (way.DampingMin, way.DampingMax) = (speed * 0.5f, speed * 0.7f);
        (drops.Lifetime, drops.Explosiveness) = (1.4f + size * 0.25f, 0.75f);
        Go(drops, at, size);
    }

    private void Splash(int slot, Vector3 at, float size, Vector3 ahead, float weight)
    {
        // A crown that is thrown up and outwards, a little higher than it is wide.
        float speed = MathF.Sqrt(2 * 9.8f * 0.75f * size);
        var (drops, material, drop) = _crowns[slot];
        drop.Size = Vector2.One * (size * 0.11f + 0.04f);
        var tongues = (ShaderMaterial)material;
        tongues.SetShaderParameter("size", size);
        tongues.SetShaderParameter("speed", speed);
        tongues.SetShaderParameter("ahead", ahead * 0.12f);
        (drops.Lifetime, drops.Explosiveness, drops.AmountRatio) = (2 * speed / 9.8f + 0.15f, 0.9f, Math.Clamp(0.1f + size * 0.18f, 0, 1));
        Go(drops, at, size);
        if (size > 0.8f)
        {
            (drops, material, drop) = _mists[slot];
            var way = (ParticleProcessMaterial)material;
            drop.Size = Vector2.One * size * 0.42f;
            (way.EmissionSphereRadius, way.Spread) = (size * 0.25f, 40);
            (way.InitialVelocityMin, way.InitialVelocityMax) = (speed * 0.1f, speed * 0.55f);
            way.Gravity = new Vector3(0.5f, -2.4f, 0.3f);
            (way.DampingMin, way.DampingMax) = (speed * 0.3f, speed * 0.5f);
            (drops.Lifetime, drops.Explosiveness) = (1.0f + 0.4f * MathF.Sqrt(size), 0.85f);
            Go(drops, at + Vector3.Up * size * 0.08f, size);
        }
        if (_rings.Count == Rings)
        {
            var least = _rings.MinBy(r => r.Weight * MathF.Exp(-r.Ring.W * 0.3f));
            if (least.Weight * MathF.Exp(-least.Ring.W * 0.3f) > weight) return;
            _rings.Remove(least);
        }
        _rings.Add((new Vector4(at.X, at.Z, size, 0), weight));
    }

    private static void Go(GpuParticles3D drops, Vector3 at, float size)
    {
        drops.VisibilityAabb = new Aabb(-Vector3.One * size * 6, Vector3.One * size * 12);
        drops.Position = at;
        drops.Restart();
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < _splashing.Length; i++) (_splashing[i].Left, _breathing[i].Left) = (_splashing[i].Left - (float)delta, _breathing[i].Left - (float)delta);
        if (_rings.Count == 0) return;
        for (int i = 0; i < _rings.Count; i++) _rings[i] = (_rings[i].Ring with { W = _rings[i].Ring.W + (float)delta }, _rings[i].Weight);
        _rings.RemoveAll(r => r.Ring.W > Forgotten);
        sea.SetShaderParameter("splashes", (Vector4[])[.. _rings.Select(r => r.Ring), .. new Vector4[Rings - _rings.Count]]);
        sea.SetShaderParameter("splash_count", _rings.Count);
    }
}
