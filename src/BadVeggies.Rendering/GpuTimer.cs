using Silk.NET.OpenGL;

namespace BadVeggies.Rendering;

/// <summary>
/// Asks the GPU itself how long it worked. Results arrive a few frames late, so they are queued:
/// waiting for them would stall the very thing being measured.
/// </summary>
public sealed class GpuTimer : IDisposable
{
    private const GLEnum GpuDisjoint = (GLEnum)0x8FBB;
    private const int MaxPending = 64;

    private readonly GL _gl;
    private readonly bool _es;
    private readonly Queue<uint> _pending = new();
    private readonly Stack<uint> _free = new();
    private bool _running;

    public bool Supported { get; }

    public GpuTimer(GL gl, bool es)
    {
        (_gl, _es) = (gl, es);
        Supported = !es; // part of desktop GL since 3.3
        for (uint i = 0, n = es ? (uint)gl.GetInteger(GetPName.NumExtensions) : 0; i < n && !Supported; i++)
            Supported = gl.GetStringS(StringName.Extensions, i) == "GL_EXT_disjoint_timer_query";
    }

    public void Begin()
    {
        if (!Supported || _pending.Count >= MaxPending) return;
        uint query = _free.TryPop(out uint reused) ? reused : _gl.GenQuery();
        _gl.BeginQuery(QueryTarget.TimeElapsed, query);
        _pending.Enqueue(query);
        _running = true;
    }

    public void End()
    {
        if (!_running) return;
        _gl.EndQuery(QueryTarget.TimeElapsed);
        _running = false;
    }

    /// <summary>Oldest finished measurement in milliseconds, or null. With <paramref name="wait"/>, blocks until it is ready.</summary>
    public double? Take(bool wait = false)
    {
        if (!_pending.TryPeek(out uint query)) return null;
        if (!wait)
        {
            _gl.GetQueryObject(query, QueryObjectParameterName.ResultAvailable, out uint ready);
            if (ready == 0) return null;
        }
        _gl.GetQueryObject(query, QueryObjectParameterName.Result, out uint nanoseconds); // 32 bits hold 4 seconds
        _free.Push(_pending.Dequeue());
        if (_es)
        {
            // The GPU changed clocks or lost power in between: its times are meaningless.
            _gl.GetInteger(GpuDisjoint, out int disjoint);
            if (disjoint != 0) return null;
        }
        return nanoseconds / 1e6;
    }

    public void Dispose()
    {
        foreach (uint q in _pending.Concat(_free)) _gl.DeleteQuery(q);
        _pending.Clear();
        _free.Clear();
    }
}
