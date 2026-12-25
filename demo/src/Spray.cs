using Godot;

namespace BadVeggies.World;

/// <summary>Water in the air: splashes where something leaps, and the breath of whales.</summary>
public sealed partial class Spray : Node3D
{
    private readonly List<(GpuParticles3D Drops, ParticleProcessMaterial Way, QuadMesh Drop)> _pool = [];
    private int _next;

    public override void _Ready()
    {
        var soft = new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f),
            Gradient = new Gradient { Offsets = [0, 0.3f, 0.65f, 1], Colors = [Colors.White, new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 0)] },
        };
        var fade = new GradientTexture1D { Gradient = new Gradient { Offsets = [0, 0.25f, 1], Colors = [new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0.4f), new Color(1, 1, 1, 0)] } };
        var swell = new CurveTexture { Curve = new Curve() };
        swell.Curve.AddPoint(new Vector2(0, 0.35f));
        swell.Curve.AddPoint(new Vector2(1, 1));
        var water = new StandardMaterial3D
        {
            AlbedoTexture = soft, AlbedoColor = new Color(0.85f, 0.9f, 0.92f), VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, Roughness = 1, Metallic = 0, RenderPriority = 1, // after the sea
        };
        for (int i = 0; i < 10; i++)
        {
            var way = new ParticleProcessMaterial { Direction = Vector3.Up, EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, ColorRamp = fade, ScaleCurve = swell, ScaleMin = 0.25f, ScaleMax = 1.5f, AngleMax = 360 };
            var drop = new QuadMesh { Material = water };
            var drops = new GpuParticles3D { Amount = 260, OneShot = true, Emitting = false, ProcessMaterial = way, DrawPass1 = drop, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(drops);
            _pool.Add((drops, way, drop));
        }
    }

    /// <param name="size">Metres across.</param>
    /// <param name="breath">A cloud that rises and drifts off, instead of drops that fall back.</param>
    public void Burst(Vector3 at, float size, bool breath)
    {
        var (drops, way, drop) = _pool[_next = (_next + 1) % _pool.Count];
        float speed = MathF.Sqrt(size) * (breath ? 6 : 4);
        drop.Size = Vector2.One * size * (breath ? 0.26f : 0.17f);
        (way.EmissionSphereRadius, way.Spread) = (size * (breath ? 0.04f : 0.3f), breath ? 9 : 38);
        (way.InitialVelocityMin, way.InitialVelocityMax) = (speed * (breath ? 0.35f : 0.1f), speed);
        way.Gravity = breath ? new Vector3(0.5f, -2.2f, 0.3f) : Vector3.Down * 9.8f;
        (way.DampingMin, way.DampingMax) = breath ? (speed * 0.5f, speed * 0.7f) : (0, 0);
        drops.Lifetime = breath ? 1.4f + size * 0.25f : 2 * speed / 9.8f + 0.2f;
        drops.Explosiveness = breath ? 0.75f : 0.92f;
        drops.VisibilityAabb = new Aabb(-Vector3.One * size * 6, Vector3.One * size * 12);
        drops.Position = at;
        drops.Restart();
    }
}
