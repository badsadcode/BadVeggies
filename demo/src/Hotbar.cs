using Godot;

namespace BadVeggies.World;

/// <summary>The row of slots at the bottom of the screen. A number or the wheel takes what is in one.</summary>
public sealed partial class Hotbar(Hands hands, Gear gear) : CanvasLayer
{
    private Look? _look;
    private Control? _shown;
    private bool _stale = true;

    /// <summary>Whether the hands are free to take something else.</summary>
    public bool Able { get; set; }

    public override void _Ready()
    {
        hands.Changed += () => _stale = true;
        gear.Changed += _ => _stale = true;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Able || e is not InputEventMouseButton { Pressed: true } wheel || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (wheel.ButtonIndex == MouseButton.WheelDown) hands.Step(1);
        else if (wheel.ButtonIndex == MouseButton.WheelUp) hands.Step(-1);
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        float scale = Look.ScaleFor(GetViewport().GetVisibleRect().Size);
        if (_look == null || Math.Abs(_look.Scale - scale) > 0.001f) (_look, _stale) = (new Look(scale), true);
        if (!_stale) return;
        _stale = false;
        _shown?.QueueFree();
        AddChild(_shown = Build(_look));
    }

    private Control Build(Look look)
    {
        var row = Look.Lay(false, look.Px(4));
        for (int i = 0; i < hands.Slots.Count; i++)
        {
            var craft = hands.Slots[i];
            var slot = new TextureRect { Texture = look.Picture(i == hands.Chosen ? "slot_selected" : "slot", 68), MouseFilter = Control.MouseFilterEnum.Ignore };
            if (craft is { } tool)
            {
                var icon = look.Icon("items/" + Gear.Name(tool, gear[tool]).Replace(' ', '_'), 52);
                icon.Position = Vector2.One * look.Px(8);
                slot.AddChild(icon);
            }
            else slot.Modulate = new Color(1, 1, 1, 0.55f);
            var key = look.Say($"{i + 1}", 15, i == hands.Chosen ? Look.Text : Look.Quiet);
            key.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.03f));
            key.AddThemeConstantOverride("outline_size", look.Px(5));
            key.Position = new Vector2(look.Px(8), look.Px(3));
            slot.AddChild(key);
            if (i == hands.Chosen) slot.SelfModulate = new Color(1.9f, 1.75f, 1.4f);
            row.AddChild(slot);
        }
        row.MouseFilter = Control.MouseFilterEnum.Ignore;
        row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, look.Px(18));
        (row.GrowHorizontal, row.GrowVertical) = (Control.GrowDirection.Both, Control.GrowDirection.Begin);
        return row;
    }
}
