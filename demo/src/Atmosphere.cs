using Godot;

namespace BadVeggies.World;

/// <summary>Sun, sky, clouds, fog and exposure, all driven by one number: the hour of the day.</summary>
public sealed partial class Atmosphere : Node3D
{
    // Same air as in sky.gdshader, so sunlight on the ground has the colour the sky says it should.
    private static readonly Vector3 Rayleigh = new(5.8e-6f, 13.5e-6f, 33.1e-6f), Ozone = new(0.65e-6f, 1.88e-6f, 0.085e-6f);
    private const float Mie = 6.6e-6f, Earth = 6360000, Air = 60000, SunStrength = 22, FireLight = 0.12f;

    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true, LightAngularDistance = 0.55f, ShadowBias = 0.05f, ShadowNormalBias = 1.6f, ShadowBlur = 1,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowBlendSplits = true,
        DirectionalShadowMaxDistance = 1200, DirectionalShadowSplit1 = 0.022f, DirectionalShadowSplit2 = 0.085f, DirectionalShadowSplit3 = 0.32f,
        DirectionalShadowFadeStart = 0.85f, DirectionalShadowPancakeSize = 60,
    };
    private readonly ShaderMaterial _sky = new() { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
    private readonly ShaderMaterial _mist = new() { Shader = GD.Load<Shader>("res://shaders/mist.gdshader") };
    private readonly Texture2D _cloudMap;
    private Vector2 _clouds = new(3100, 900);
    private double _time;
    private float _delta;
    private float _wide = 1; // how far the eye has opened for a dark room, as a factor

    public Atmosphere(Image cloudMap, ImageTexture3D cloudDetail)
    {
        _cloudMap = ImageTexture.CreateFromImage(cloudMap);
        Wind.Load(cloudMap);
        RenderingServer.GlobalShaderParameterSet("cloud_map", _cloudMap);
        _sky.SetShaderParameter("cloud_detail", cloudDetail);
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky, ProcessMode = Sky.ProcessModeEnum.Realtime, RadianceSize = Sky.RadianceSizeEnum.Size256 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.14f, AdjustmentContrast = 1.05f,
            SsaoEnabled = true, SsaoRadius = 1.6f, SsaoIntensity = 1.6f, SsaoLightAffect = 0.1f,
            SsilEnabled = true, SsilRadius = 6, SsilIntensity = 0.8f,
            GlowEnabled = true, GlowIntensity = 0.45f, GlowBloom = 0.02f, GlowHdrThreshold = 1.1f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogDensity = 0.00013f, FogAerialPerspective = 1, FogSkyAffect = 0, FogSunScatter = 0.08f,
            VolumetricFogEnabled = true, VolumetricFogDensity = 0, VolumetricFogLength = 420, VolumetricFogDetailSpread = 2.2f, VolumetricFogAnisotropy = 0.65f,
            VolumetricFogAmbientInject = 0.9f, VolumetricFogSkyAffect = 0, VolumetricFogTemporalReprojectionAmount = 0.93f,
        };
        AddChild(new WorldEnvironment { Environment = Environment });
        AddChild(_sun);
        AddChild(new FogVolume { Shape = RenderingServer.FogVolumeShape.World, Material = _mist });
        Apply();
    }

    public Godot.Environment Environment { get; }
    /// <summary>0 to 24. Sunrise is near 6, sunset near 20.</summary>
    public float Hour { get; set; } = 18.4f;
    public float CloudCover { get; set; } = 0.47f;
    /// <summary>In-game hours per real second.</summary>
    public float Speed { get; set; }
    /// <summary>Metres the camera is below the water, or 0.</summary>
    public float Depth { get; set; }
    /// <summary>What open water around the camera glows with.</summary>
    public Vector3 WaterLight { get; private set; }
    public Vector3 SunDirection { get; private set; }
    /// <summary>Daylight and firelight around the camera while it is in a house.</summary>
    public (float Day, float Fire)? Room { get; set; }

    /// <summary>Whether the eye is so deep in a cave that nothing of the world outside can be seen.</summary>
    public bool Buried { get; set; }

    public void Advance(double delta)
    {
        _time += delta;
        _delta = (float)delta;
        _clouds += new Vector2(-9, -5) * (float)delta;
        Hour = Mathf.PosMod(Hour + Speed * (float)delta, 24);
        Apply();
    }

    private void Apply()
    {
        float day = (Hour - 13) / 14 * Mathf.Pi; // noon at 13, like summer time
        float height = Mathf.Cos(day) * 0.86f, side = Mathf.Sin(day);
        var sun = new Vector3(-side, height, 0.5f).Normalized();
        float elevation = Mathf.RadToDeg(Mathf.Asin(sun.Y));
        float night = Noise.Smooth(-1.5f, -8, elevation);
        bool moon = elevation < -4;
        // The moon takes over once the sun is well gone. Its light stays faint; the exposure rises instead.
        var direction = moon ? new Vector3(0.55f, 0.5f, 0.45f).Normalized() : sun;
        var through = moon ? new Vector3(0.55f, 0.72f, 1) * 0.0075f * night : Transmittance(new Vector3(sun.X, Math.Max(sun.Y, 0.002f), sun.Z).Normalized()) * Noise.Smooth(-1.2f, 0.8f, elevation);
        SunDirection = direction;

        float strength = Math.Max(Math.Max(through.X, through.Y), Math.Max(through.Z, 1e-6f));
        var color = through / strength;
        _sun.LightColor = new Color(color.X, color.Y, color.Z).LinearToSrgb();
        _sun.LightEnergy = strength * SunStrength / Mathf.Pi;
        _sun.LightVolumetricFogEnergy = 1.4f;
        _sun.Visible = strength > 1e-4f && !Buried;
        _sun.LookAtFromPosition(Vector3.Zero, -direction, Vector3.Up);

        RenderingServer.GlobalShaderParameterSet("sun_direction", direction);
        RenderingServer.GlobalShaderParameterSet("wind_time", Wind.Time = (float)(_time % 3600));
        RenderingServer.GlobalShaderParameterSet("cloud_offset", _clouds);
        RenderingServer.GlobalShaderParameterSet("cloud_cover", CloudCover);
        _sky.SetShaderParameter("sun_color", through * SunStrength * 0.62f);
        float daylight = Noise.Smooth(-8, 25, elevation);
        _sky.SetShaderParameter("sky_light", new Vector3(0.36f, 0.5f, 0.78f) * (0.004f + 1.15f * daylight));
        _sky.SetShaderParameter("night", night);

        float low = 1 - Noise.Smooth(4, 34, elevation); // golden hour
        _mist.SetShaderParameter("air_density", 0.00022f + 0.00035f * low);
        _mist.SetShaderParameter("mist_density", (Hour < 12 ? 0.013f : 0.0015f) * low);
        Environment.FogDensity = 0.00009f + 0.00006f * low;
        // Water is a thick blue-green fog that gets darker with depth. The sky shader and the mist know nothing of it.
        bool under = Depth > 0;
        Environment.FogAerialPerspective = under ? 0 : 1;
        Environment.FogSunScatter = under ? 0.02f : 0.08f;
        Environment.VolumetricFogEnabled = !under && !Buried;
        // The sky lights everything that does not know better, down there too.
        Environment.FogEnabled = !Buried;
        Environment.BackgroundEnergyMultiplier = Buried ? 0.0005f : 1;
        if (under)
        {
            Environment.FogDensity = 0.045f;
            var glow = new Color(0.12f, 0.46f, 0.53f);
            Environment.FogLightColor = glow;
            Environment.FogLightEnergy = (0.01f + 2.6f * daylight) * MathF.Exp(-Depth * 0.05f);
            var linear = glow.SrgbToLinear() * Environment.FogLightEnergy;
            WaterLight = new Vector3(linear.R, linear.G, linear.B);
            _sky.SetShaderParameter("water_light", WaterLight);
            // Red is the first to go.
            _sun.LightColor *= new Color(MathF.Exp(-0.12f * (Depth + 3)), 0.95f, 1);
        }
        float exposure = Mathf.Lerp(0.72f, 0.33f, Noise.Smooth(0, 40, elevation));
        exposure = Mathf.Lerp(exposure, 6, night);
        float goal = 1;
        if (Room is { } room)
        {
            float sky = 0.004f + 1.15f * daylight;
            goal = Math.Clamp(MathF.Pow(sky / (sky * room.Day + FireLight * room.Fire + 0.0004f), 0.8f), 0.1f, 6);
        }
        // Deep under the ground it makes no difference what time it is.
        if (Buried) goal = 2.1f / exposure;
        _wide *= MathF.Pow(goal / _wide, 1 - MathF.Exp(-2.5f * _delta));
        Environment.TonemapExposure = exposure * _wide;
    }

    private static Vector3 Transmittance(Vector3 direction)
    {
        var p = new Vector3(0, Earth + 200, 0);
        float b = p.Dot(direction), length = -b + MathF.Sqrt(b * b - p.LengthSquared() + (Earth + Air) * (Earth + Air)), step = length / 200;
        var depth = Vector3.Zero;
        for (int i = 0; i < 200; i++)
        {
            float h = Math.Max((p + direction * step * (i + 0.5f)).Length() - Earth, 0);
            depth += (Rayleigh * MathF.Exp(-h / 8000) + Ozone * Math.Max(0, 1 - Math.Abs(h - 25000) / 15000) + Vector3.One * Mie * MathF.Exp(-h / 1200)) * step;
        }
        return new Vector3(MathF.Exp(-depth.X), MathF.Exp(-depth.Y), MathF.Exp(-depth.Z));
    }
}
