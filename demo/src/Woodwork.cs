using Godot;

namespace BadVeggies.World;

/// <summary>Paints what BadProps makes in raw wood.</summary>
public static class Woodwork
{
    private static readonly Dictionary<(Wood, bool), ShaderMaterial> Known = [];

    /// <summary>One material for each wood, and one more for its rustic pieces.</summary>
    public static ShaderMaterial Paint(Wood wood, bool rustic = false) =>
        Known.TryGetValue((wood, rustic), out var paint) ? paint : Known[(wood, rustic)] = Paint(GD.Load<Shader>("res://shaders/raw_wood.gdshader"), wood, rustic);

    public static ShaderMaterial Paint(Shader shader, Wood wood, bool rustic = false)
    {
        var paint = new ShaderMaterial { Shader = shader };
        paint.SetShaderParameter("board", new Color(wood.Colour));
        paint.SetShaderParameter("grain", new Color(wood.Grain));
        paint.SetShaderParameter("colour_map", Prop.Texture("color", rustic));
        paint.SetShaderParameter("normal_map", Prop.Texture("normal", rustic));
        paint.SetShaderParameter("surface_map", Prop.Texture("surface", rustic));
        return paint;
    }
}
