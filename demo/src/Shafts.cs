using Godot;

namespace BadVeggies.World;

/// <summary>The sheet in front of the camera that shows the shafts of light in the water. See shafts.gdshader.</summary>
public sealed partial class Shafts : MeshInstance3D
{
    private readonly ShaderMaterial _light = new() { Shader = GD.Load<Shader>("res://shaders/shafts.gdshader"), RenderPriority = 2 }; // after the sea

    public Shafts()
    {
        (Mesh, MaterialOverride, CastShadow, Visible) = (new QuadMesh(), _light, ShadowCastingSetting.Off, false);
        CustomAabb = new Aabb(-Vector3.One * 50, Vector3.One * 100); // it is always in view
    }

    /// <param name="depth">Metres the camera is below the surface.</param>
    public void Update(Vector3 viewer, float depth, Vector3 water)
    {
        Visible = depth > 0;
        if (!Visible) return;
        Position = viewer;
        _light.SetShaderParameter("surface", viewer.Y + depth);
        _light.SetShaderParameter("water_light", water);
    }
}
