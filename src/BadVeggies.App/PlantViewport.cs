using System.Diagnostics;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using Avalonia.Threading;
using BadVeggies.Core;
using BadVeggies.Rendering;

namespace BadVeggies.App;

/// <summary>Camera, input and scene content. The actual GL calls live in <see cref="PlantRenderer"/>.</summary>
public sealed class PlantViewport : OpenGlControlBase, ICustomHitTest
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private PlantRenderer? _renderer;
    private Plant? _plant;
    private bool _upload;
    private float _yaw = 0.6f, _pitch = 0.18f, _distance = 14;
    private Vector3 _target = new(0, 3, 0);
    private Point _lastPointer;
    private ViewMode _mode;
    private int _lod, _forest;
    private bool _wind = true, _night;
    private TimeSpan _lastReport;
    private readonly Queue<double> _gpuTimes = new();

    public ViewMode Mode { get => _mode; set { _mode = value; RequestNextFrameRendering(); } }
    public int Lod { get => _lod; set { _lod = value; RequestNextFrameRendering(); } }
    public bool Wind { get => _wind; set { _wind = value; RequestNextFrameRendering(); } }
    public bool Night { get => _night; set { _night = value; RequestNextFrameRendering(); } }
    /// <summary>Number of copies to draw; 0 shows a single plant.</summary>
    public int Forest { get => _forest; set { _forest = value; Frame(); } }

    /// <summary>Scene statistics and the median GPU time of recent frames, if this GPU can measure it.</summary>
    public event Action<FrameStats, double?>? FrameRendered;
    public event Action<string>? Failed;

    public PlantViewport() => Focusable = true;

    public bool HitTest(Point point) => new Rect(Bounds.Size).Contains(point);

    public void Show(Plant plant)
    {
        bool first = _plant is null;
        _plant = plant;
        _upload = true;
        if (first) Frame();
        RequestNextFrameRendering();
    }

    /// <summary>Fits the plant (or a good part of the forest) in view.</summary>
    public void Frame()
    {
        if (_plant is null) return;
        var (min, max) = _plant.Lods[0].Mesh.Bounds();
        float size = Vector3.Distance(min, max);
        _target = new Vector3(0, (min.Y + max.Y) / 2, 0);
        _distance = size * (_forest > 0 ? 5 : 1.35f);
        _pitch = _forest > 0 ? 0.22f : 0.16f;
        RequestNextFrameRendering();
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try { _renderer = new PlantRenderer(gl.GetProcAddress, GlVersion.Type == GlProfileType.OpenGLES); }
        catch (Exception e) { Report(e); }
        _upload = _plant is not null;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _renderer?.Dispose();
        _renderer = null;
    }

    protected override void OnOpenGlRender(GlInterface gl, int framebuffer)
    {
        if (_renderer is null || _plant is null) return;
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        int width = Math.Max(1, (int)(Bounds.Width * scaling)), height = Math.Max(1, (int)(Bounds.Height * scaling));
        try
        {
            if (_upload) { _renderer.Upload(_plant.Lods); _upload = false; }
            var back = new Vector3(MathF.Sin(_yaw) * MathF.Cos(_pitch), MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));
            var eye = _target + back * _distance;
            eye.Y = MathF.Max(eye.Y, _distance * 0.01f);
            var stats = _renderer.Render(new Scene(
                framebuffer, width, height, eye, _target, _distance, _mode, Math.Min(_lod, _plant.Lods.Count - 1), _forest,
                _wind ? (float)_clock.Elapsed.TotalSeconds : 0, _wind, Night: _night));
            while (_renderer.Timer.Take() is { } ms) _gpuTimes.Enqueue(ms);
            while (_gpuTimes.Count > 60) _gpuTimes.Dequeue();
            if (_clock.Elapsed - _lastReport > TimeSpan.FromMilliseconds(250))
            {
                _lastReport = _clock.Elapsed;
                double? gpu = _gpuTimes.Count == 0 ? null : _gpuTimes.Order().ElementAt(_gpuTimes.Count / 2);
                Dispatcher.UIThread.Post(() => FrameRendered?.Invoke(stats, gpu));
            }
        }
        catch (Exception e) { Report(e); _renderer = null; return; }
        if (_wind) RequestNextFrameRendering();
    }

    private void Report(Exception e) => Dispatcher.UIThread.Post(() => Failed?.Invoke(e.Message));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        _lastPointer = e.GetPosition(this);
        e.Pointer.Capture(this);
        if (e.ClickCount == 2) Frame();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetCurrentPoint(this);
        var delta = p.Position - _lastPointer;
        _lastPointer = p.Position;
        if (p.Properties.IsLeftButtonPressed)
        {
            _yaw -= (float)delta.X * 0.008f;
            _pitch = Math.Clamp(_pitch + (float)delta.Y * 0.008f, -0.2f, 1.5f);
        }
        else if (p.Properties.IsRightButtonPressed || p.Properties.IsMiddleButtonPressed)
        {
            float scale = _distance / MathF.Max((float)Bounds.Height, 1);
            var right = new Vector3(MathF.Cos(_yaw), 0, -MathF.Sin(_yaw));
            _target += right * (float)-delta.X * scale + Vector3.UnitY * (float)delta.Y * scale;
        }
        else return;
        RequestNextFrameRendering();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) => e.Pointer.Capture(null);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        _distance = Math.Clamp(_distance * MathF.Pow(0.88f, (float)e.Delta.Y), 0.1f, 1000);
        e.Handled = true;
        RequestNextFrameRendering();
    }
}
