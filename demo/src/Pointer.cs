using Godot;

namespace BadVeggies.World;

/// <summary>Whether the mouse turns the head, or is free to click on windows.</summary>
public static class Pointer
{
    private static bool _pretends, _taken;

    /// <summary>For tests, which play by themselves while somebody works on the same computer: takes neither the real mouse nor the keyboard.</summary>
    public static void Pretend(Window window)
    {
        _pretends = true;
        window.Unfocusable = true;
        window.MousePassthrough = true;
    }

    public static bool Taken
    {
        get => _pretends ? _taken : Input.MouseMode == Input.MouseModeEnum.Captured;
        set
        {
            if (_pretends) _taken = value;
            else Input.MouseMode = value ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        }
    }
}
