using Godot;

namespace BadVeggies.World;

/// <summary>The threads that spiders hang from, all in one draw.</summary>
public sealed class Threads : IDisposable
{
    private const int Most = 32, Numbers = 12;
    private readonly Rid _mesh = RenderingServer.MultimeshCreate(), _instance;
    private readonly QuadMesh _ribbon = new() { Size = Vector2.One, CenterOffset = new Vector3(0, 0.5f, 0), Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/thread.gdshader") } };
    private readonly float[] _data = new float[Most * Numbers];
    private int _count;

    public Threads(Rid scenario)
    {
        RenderingServer.MultimeshAllocateData(_mesh, Most, RenderingServer.MultimeshTransformFormat.Transform3D);
        RenderingServer.MultimeshSetMesh(_mesh, _ribbon.GetRid());
        _instance = RenderingServer.InstanceCreate2(_mesh, scenario);
        RenderingServer.InstanceGeometrySetCastShadowsSetting(_instance, RenderingServer.ShadowCastingSetting.Off);
        RenderingServer.InstanceSetIgnoreCulling(_instance, true);
    }

    public void Begin() => _count = 0;

    public void Add(Vector3 low, Vector3 high)
    {
        if (_count == Most) return;
        var to = _data.AsSpan(_count++ * Numbers, Numbers);
        var up = high - low;
        for (int r = 0; r < 3; r++) (to[r * 4], to[r * 4 + 1], to[r * 4 + 2], to[r * 4 + 3]) = (r == 0 ? 1 : 0, up[r], r == 2 ? 1 : 0, low[r]);
    }

    public void End()
    {
        RenderingServer.InstanceSetVisible(_instance, _count > 0);
        if (_count == 0) return;
        RenderingServer.MultimeshSetBuffer(_mesh, _data);
        RenderingServer.MultimeshSetVisibleInstances(_mesh, _count);
    }

    public void Dispose() { RenderingServer.FreeRid(_instance); RenderingServer.FreeRid(_mesh); }
}
