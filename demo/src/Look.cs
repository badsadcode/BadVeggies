using Godot;

namespace BadVeggies.World;

/// <summary>
/// Makes the art in ui/ into things to build windows from. The art is drawn at twice the size it has on a screen of 1080 lines;
/// everything is scaled once to the screen it is on, so that it stays sharp. See ui/README.md for the pieces.
/// </summary>
public sealed class Look
{
    public static readonly Color Text = new("#E8DABB"), Quiet = new("#B9B09B"), Ink = new("#271D13"), Faded = new("#81796B"), Condition = new("#C8B57C"), Warning = new("#C9705C");
    private static readonly Font Title = GD.Load<Font>("res://ui/fonts/AlegreyaSC-Bold.ttf"), Plain = GD.Load<Font>("res://ui/fonts/SourceSans3-Regular.ttf");
    private readonly Dictionary<(string, int, int), Texture2D> _pictures = [];

    /// <summary>Pixels of the screen for one at 1080 lines.</summary>
    public float Scale { get; }
    public Theme Theme { get; } = new();

    public static float ScaleFor(Vector2 screen) => Math.Clamp(Math.Min(screen.Y / 1080, screen.X / 1500), 0.6f, 3);

    public Look(float scale)
    {
        Scale = scale;
        Theme.DefaultFont = Plain;
        Theme.DefaultFontSize = Px(20);
        Theme.SetColor("font_color", "Label", Text);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" }) Theme.SetStylebox(state, "Button", Box(state == "normal" ? "button" : "button_" + state, 32, 14, 8));
        Theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
        Theme.SetFont("font", "Button", Title);
        Theme.SetFontSize("font_size", "Button", Px(21));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) Theme.SetColor(state, "Button", Text);
        Theme.SetColor("font_disabled_color", "Button", Faded);
        Theme.SetStylebox("panel", "TooltipPanel", Box("tooltip", 48, 14, 10));
        Theme.SetColor("font_color", "TooltipLabel", Text);
        Theme.SetFontSize("font_size", "TooltipLabel", Px(18));
        var track = Box("scroll_track", 12, 0, 0);
        track.ContentMarginLeft = track.ContentMarginRight = Px(8);
        Theme.SetStylebox("scroll", "VScrollBar", track);
        foreach (string state in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) Theme.SetStylebox(state, "VScrollBar", Box("scroll_handle", 12, 0, 0));
    }

    public int Px(float size) => Math.Max(Mathf.RoundToInt(size * Scale), 1);

    /// <summary>A picture at a size on the screen, in pixels of 1080 lines.</summary>
    public Texture2D Picture(string name, float width, float height = 0)
    {
        var key = (name, Px(width), Px(height > 0 ? height : width));
        if (_pictures.TryGetValue(key, out var known)) return known;
        var image = GD.Load<Texture2D>($"res://ui/{name}.png").GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgba8);
        image.FixAlphaEdges();
        image.Resize(key.Item2, key.Item3, Image.Interpolation.Lanczos);
        return _pictures[key] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>A frame whose corners keep their size.</summary>
    /// <param name="corner">In the pixels of the art.</param>
    /// <param name="insideX">Room between its edge and what is in it, in pixels of 1080 lines.</param>
    public StyleBoxTexture Box(string name, float corner, float insideX, float insideY)
    {
        var size = GD.Load<Texture2D>($"res://ui/{name}.png").GetSize();
        var box = new StyleBoxTexture { Texture = Picture(name, size.X / 2, size.Y / 2) };
        box.SetTextureMarginAll(Px(corner / 2));
        if (name == "title_banner") box.TextureMarginTop = box.TextureMarginBottom = 0;
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (Px(insideX), Px(insideX), Px(insideY), Px(insideY));
        return box;
    }

    // ---------------------------------------------------------------- pieces

    public Label Say(string text, float size = 20, Color? colour = null, bool title = false)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", Px(size));
        label.AddThemeColorOverride("font_color", colour ?? Text);
        if (title) label.AddThemeFontOverride("font", Title);
        return label;
    }

    public PanelContainer Frame(string name, float corner, float insideX, float insideY)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", Box(name, corner, insideX, insideY));
        return frame;
    }

    public TextureRect Icon(string name, float size, Color? colour = null) => new()
    {
        Texture = Picture(name, size), CustomMinimumSize = Vector2.One * Px(size), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Modulate = colour ?? Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };

    /// <summary>So many coins.</summary>
    public Control Coins(int many, float size, Color? colour = null)
    {
        var count = Say($"{many}", size, colour);
        (count.SizeFlagsHorizontal, count.HorizontalAlignment, count.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, HorizontalAlignment.Right, Control.SizeFlags.ShrinkCenter);
        return Lay(false, Px(6), count, Icon("coin", size * 1.2f, Condition));
    }

    /// <summary>A slot with something in it, and how many if there are more than one.</summary>
    public TextureButton Slot(string picture, int many, bool chosen, Action pressed)
    {
        var slot = new TextureButton { TextureNormal = Picture(chosen ? "slot_selected" : "slot", 76), TextureHover = Picture(chosen ? "slot_selected" : "slot_hover", 76), FocusMode = Control.FocusModeEnum.None };
        var icon = Icon(picture, 60);
        icon.Position = Vector2.One * Px(8);
        slot.AddChild(icon);
        if (many > 1)
        {
            var count = Say(many.ToString(), 17);
            count.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.03f));
            count.AddThemeConstantOverride("outline_size", Px(5));
            count.HorizontalAlignment = HorizontalAlignment.Right;
            count.VerticalAlignment = VerticalAlignment.Bottom;
            count.MouseFilter = Control.MouseFilterEnum.Ignore;
            count.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            (count.OffsetRight, count.OffsetBottom) = (-Px(8), -Px(4));
            slot.AddChild(count);
        }
        slot.Pressed += pressed;
        return slot;
    }

    public Button Push(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, Px(46)) };
        button.Pressed += pressed;
        return button;
    }

    public static BoxContainer Lay(bool down, int gap, params Control[] all)
    {
        BoxContainer box = down ? new VBoxContainer() : new HBoxContainer();
        box.AddThemeConstantOverride("separation", gap);
        foreach (var one in all) box.AddChild(one);
        return box;
    }

    /// <summary>A whole window in the middle of the screen, with a name and a cross to close it.</summary>
    public Control Window(string name, Vector2 size, Control inside, Action close)
    {
        var banner = Frame("title_banner", 64, 40, 4);
        banner.CustomMinimumSize = new Vector2(0, Px(56));
        var title = Say(name, 32, Ink, true);
        (title.HorizontalAlignment, title.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        banner.AddChild(title);
        var cross = new TextureButton { TextureNormal = Picture("button_close", 38), TextureHover = Picture("button_close_hover", 38), TexturePressed = Picture("button_close_pressed", 38), FocusMode = Control.FocusModeEnum.None };
        cross.Pressed += close;
        (cross.SizeFlagsHorizontal, cross.SizeFlagsVertical) = (Control.SizeFlags.ShrinkEnd, Control.SizeFlags.ShrinkCenter);
        banner.AddChild(cross);
        inside.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var window = Frame("window", 64, 30, 28);
        window.CustomMinimumSize = size * Scale;
        window.AddChild(Lay(true, Px(14), banner, inside));
        var middle = new CenterContainer { Theme = Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        middle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        middle.AddChild(window);
        return middle;
    }
}

/// <summary>A window over the game: gives the mouse back while it is open, and closes when somebody clicks beside it.</summary>
public abstract partial class Dialog : CanvasLayer
{
    private Control? _shown;
    private Look? _look;
    protected Look Look => _look!;
    public bool Open => _shown != null;

    /// <summary>What is in it, from its frame inwards.</summary>
    protected abstract Control Build();

    public void Show(bool open)
    {
        if (open == Open) return;
        if (open) { Refresh(); Input.MouseMode = Input.MouseModeEnum.Visible; return; }
        Clear();
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>Before anything else gets the key: Godot would only hide a tooltip with it.</summary>
    public override void _Input(InputEvent e)
    {
        if (!Open || e is not InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }) return;
        Show(false);
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Builds it anew, with what is true now.</summary>
    protected void Refresh()
    {
        var screen = GetViewport().GetVisibleRect().Size;
        float scale = Look.ScaleFor(screen);
        if (_look == null || Math.Abs(_look.Scale - scale) > 0.001f) _look = new Look(scale);
        Clear();
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        shade.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Show(false); };
        shade.AddChild(Build());
        AddChild(_shown = shade);
    }

    private void Clear()
    {
        if (_shown == null) return;
        RemoveChild(_shown);
        _shown.QueueFree();
        _shown = null;
    }
}
