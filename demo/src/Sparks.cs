using Godot;

namespace BadVeggies.World;

/// <summary>What flies off hot iron when a hammer lands on it, and the flash that goes with it.</summary>
public sealed partial class Sparks : Node3D
{
    private const float Flash = 0.16f, Bright = 1.8f, Wait = 0.033f; // the sparks show up two frames after they are asked for
    private const float Whole = Flash + Wait;
    private readonly List<(GpuParticles3D Bits, ParticleProcessMaterial Way)> _pool = [];
    private OmniLight3D _light = null!;
    private int _next;
    private float _left;

    public override void _Ready()
    {
        // White hot, then orange, then gone.
        var cools = new GradientTexture1D { UseHdr = true, Gradient = new Gradient { Offsets = [0, 0.25f, 0.7f, 1], Colors = [new Color(5, 3.6f, 1.8f), new Color(4, 1.7f, 0.35f), new Color(1.8f, 0.35f, 0.04f), new Color(0.2f, 0.02f, 0, 0)] } };
        var iron = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (int i = 0; i < 3; i++)
        {
            var way = new ParticleProcessMaterial
            {
                Spread = 72, InitialVelocityMin = 0.8f, InitialVelocityMax = 4.6f, Gravity = Vector3.Down * 9.8f, DampingMin = 0.5f, DampingMax = 2,
                ColorRamp = cools, ScaleMin = 0.4f, ScaleMax = 1.3f, LifetimeRandomness = 0.6f,
            };
            var bits = new GpuParticles3D
            {
                Amount = 90, OneShot = true, Emitting = false, Explosiveness = 1, Lifetime = 0.75f, FixedFps = 60, ProcessMaterial = way, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity, DrawPass1 = new QuadMesh { Size = new Vector2(0.008f, 0.065f), Material = iron }, VisibilityAabb = new Aabb(-3, -3, -3, 6, 6, 6),
            };
            AddChild(bits);
            _pool.Add((bits, way));
        }
        AddChild(_light = new OmniLight3D { LightColor = new Color(1, 0.62f, 0.28f), OmniRange = 4.5f, LightEnergy = 0, ShadowEnabled = false, Visible = false });
    }

    /// <param name="away">Where most of them fly, level.</param>
    public void Strike(Vector3 at, Vector3 away)
    {
        var (bits, way) = _pool[_next = (_next + 1) % _pool.Count];
        way.Direction = (away * 0.55f + Vector3.Up).Normalized();
        bits.Position = at;
        bits.Restart();
        _light.Position = at + Vector3.Up * 0.15f;
        (_left, _light.Visible) = (Whole, false);
    }

    public override void _Process(double delta)
    {
        if (_left <= 0) return;
        _left -= (float)delta;
        _light.LightEnergy = Bright * Math.Max(_left / Flash, 0);
        _light.Visible = _left > 0 && _left <= Flash;
    }
}
