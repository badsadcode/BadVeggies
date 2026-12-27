using Godot;

namespace BadVeggies.World;

/// <summary>Something somebody does somewhere for a while. How to write the place: see <see cref="Places"/>.</summary>
public sealed record Doing(string Place, string Clip, float Seconds);

/// <summary>Where somebody does something.</summary>
/// <param name="Yaw">Which way they look: 0 is along +Z.</param>
/// <param name="House">Which of the houses it is in, or -1.</param>
public sealed record Spot(Vector3 Feet, float Yaw, int House, Doing Doing);

/// <summary>One of the villagers: walks from one piece of work to the next, and home at night.</summary>
public sealed class Person
{
    /// <summary>How they carry something long.</summary>
    private static readonly string[] Long = ["hoer", "mower", "raker", "haymaker", "groom", "shepherd", "fisher"];
    /// <summary>What needs the tool in their hand. Otherwise it is put away.</summary>
    private static readonly string[] Tool = ["hammer_heavy", "bar_polish", "tome_read", "hoe_field", "scythe_mow", "rake_hay", "pitch_hay", "muck_out", "feed_chickens", "sweep", "lute_play", "lute_lively", "lute_sit", "sit_drink", "fish", "staff_lean", "staff_walk", "bag_walk"];

    public PersonModel Model { get; }
    public Vector3 Position { get; private set; }
    public float Yaw { get; private set; }
    /// <summary>What they are doing or on their way to.</summary>
    public Spot Spot { get; private set; }
    public bool Walks => _way != null;
    public bool Holding => Tool.Contains(_clip);
    public string Clip => _clip;
    /// <summary>The hammer has landed since the last step.</summary>
    public bool Strikes { get; private set; }
    /// <summary>Metres above the floor at which their hands hold the thing they work, if it moves with them.</summary>
    public float? Grasp
    {
        get
        {
            if (_way != null || _settle > 0 || _shows < 0.7f || !Model.Movements.Hands.TryGetValue(_clip, out var hands)) return null;
            float row = Row(_clip, _time) - Model.Movements.Clips[_clip].Row;
            return Mathf.Lerp(hands[(int)row], hands[Math.Min((int)row + 1, hands.Length - 1)], row % 1) * Model.Scale + Model.Lift;
        }
    }
    /// <summary>Where it lands: metres to the left of the feet, above and ahead of them, for somebody of scale 1. The movement begins and ends there.</summary>
    public static readonly Vector3 Blow = new(0.11f, 0.92f, 0.83f);
    /// <summary>Somebody talks to them: where that one's eyes are. They stop what they do and turn there.</summary>
    public Vector3? Attends { get; set; }
    private bool _attended;
    /// <summary>What they had better do now, if it is among what they do at this hour.</summary>
    public Func<Spot, bool>? Prefers { get; set; }

    /// <summary>Could not get somewhere. For the tour.</summary>
    public string? Trouble { get; set; }

    private readonly (float From, Spot[] Spots)[] _day;
    private readonly Random _dice;
    private readonly string _gait;
    private string _clip = "idle", _before = "idle";
    private float _time, _timeBefore, _shows = 1, _left, _settle, _greeted;
    private int _at, _next;
    private const float Patience = 1.8f;
    private float _patience = Patience;
    private List<Vector3>? _way;
    private Task<List<Vector3>?>? _search;
    private (Vector3 At, float Yaw) _from;
    private Spot[] _now = [];

    public Person(PersonModel model, IReadOnlyList<(float From, Spot[] Spots)> day, string? gait, int seed)
    {
        Model = model;
        _day = [.. day.OrderBy(d => d.From)];
        _dice = new Random(seed);
        _gait = gait ?? (Long.Contains(model.Name) ? "staff_walk" : seed % 3 == 0 ? "walk" : "walk_casual");
        Spot = _day[0].Spots[0];
    }

    /// <summary>From which hour they are somewhere.</summary>
    public float From(Spot spot) => _day.First(d => d.Spots.Contains(spot)).From;
    public Task? Searching => _search;
    public IEnumerable<Spot> Spots => _day.SelectMany(d => d.Spots);
    public IEnumerable<(Spot From, Spot To)> Ways => _day.SelectMany((d, i) => d.Spots.Zip([.. d.Spots[1..], d.Spots[0]]).Append((d.Spots[^1], _day[(i + 1) % _day.Length].Spots[0]))).Where(w => w.Item1 != w.Item2);

    private Spot[] Block(float hour) => (_day.LastOrDefault(d => d.From <= hour) is { Spots: not null } found ? found : _day[^1]).Spots;

    /// <summary>Puts them where they are at this hour, in the middle of it.</summary>
    public void Place(float hour)
    {
        _now = Block(hour);
        Take(_now[_next = _dice.Next(_now.Length)]);
    }

    /// <summary>Puts them somewhere right away.</summary>
    public void Take(Spot spot)
    {
        (Spot, Position, Yaw, _way, _search, _settle) = (spot, spot.Feet, spot.Yaw, null, null, 0);
        _left = spot.Doing.Seconds * (0.3f + 0.7f * _dice.NextSingle());
        Play(spot.Doing.Clip);
        (_time, _shows) = (_dice.NextSingle() * Model.Movements.Clips[_clip].Duration, 1);
    }

    /// <param name="floor">Height of the ground under somebody's feet.</param>
    /// <param name="paths">Null keeps everybody where they are.</param>
    public void Step(float delta, float hour, Paths? paths, Func<Vector3, float> floor, Vector3 viewer)
    {
        var clip = Model.Movements.Clips[_clip];
        Strikes = _clip == "hammer_heavy" && _way == null && _shows > 0.5f && (int)((_time + delta) / clip.Duration) > (int)(_time / clip.Duration);
        _time += delta;
        _timeBefore += delta;
        _shows = Math.Min(_shows + delta / 0.35f, 1);
        _greeted -= delta;
        if (Attends is { } guest)
        {
            _attended = true;
            Play("idle_armscrossed");
            float want = MathF.Atan2(guest.X - Position.X, guest.Z - Position.Z);
            Yaw += Math.Clamp(Mathf.AngleDifference(Yaw, want), -4 * delta, 4 * delta);
            return;
        }
        if (_attended)
        {
            // Back to it.
            _attended = false;
            if (_way == null) (_from, _settle) = ((Position, Yaw), 1);
            Play(_way == null ? Spot.Doing.Clip : _gait);
        }
        // A gesture is over at some point.
        if (!clip.Loops && _time > clip.Duration - 0.3f && _way == null) Play(Spot.Doing.Clip == _clip ? "idle" : Spot.Doing.Clip);

        if (_way != null) { Walk(delta, floor, viewer); return; }
        if (_settle > 0)
        {
            // The last step: onto the bench, up to the anvil.
            _settle = Math.Max(_settle - delta / 0.6f, 0);
            float t = 1 - _settle;
            t = t * t * (3 - 2 * t);
            Position = _from.At.Lerp(Spot.Feet, t);
            Yaw = Mathf.LerpAngle(_from.Yaw, Spot.Yaw, t);
            return;
        }
        if (_greeted < 0 && !Holding && (_clip.StartsWith("idle") || _clip.StartsWith("talk")) && viewer.DistanceTo(Position + Vector3.Up * 1.5f) < 3.5f && Ahead(viewer) > 0.5f) { Play("wave"); _greeted = 50; }
        _left -= delta;
        if (paths == null) return;
        if (_search == null)
        {
            var block = Block(hour);
            if (block != _now) (_now, _next, _left) = (block, -1, Math.Min(_left, _dice.NextSingle() * 25)); // not everybody goes home in the same second
            bool rather = Prefers != null && _now.Any(Prefers);
            if (rather && !Prefers!(Spot)) _left = Math.Min(_left, 1.5f);
            if (_left > 0) return;
            if (rather && Prefers!(Spot) && _now.Contains(Spot)) { _left = 5; return; }
            do _next = (_next + 1) % _now.Length; while (rather && !Prefers!(_now[_next]));
            if (_now[_next] == Spot) { _left = Spot.Doing.Seconds; return; }
            var (from, to) = (Spot, _now[_next]);
            _search = Task.Run(() => paths.Find(from, to));
        }
        else if (_search.IsCompleted)
        {
            var goal = _now[Math.Max(_next, 0)];
            if (_search is { IsCompletedSuccessfully: true, Result: { } way }) (_way, _at, Spot) = (way, 0, goal);
            else { Trouble = $"no way from {Spot.Doing.Place} to {goal.Doing.Place} {_search.Exception?.InnerException?.Message}"; _left = 60; }
            _search = null;
            if (_way != null) Play(_gait);
        }
    }

    private float Ahead(Vector3 p) => new Vector2(p.X - Position.X, p.Z - Position.Z).Normalized().Dot(new Vector2(MathF.Sin(Yaw), MathF.Cos(Yaw)));

    private void Walk(float delta, Func<Vector3, float> floor, Vector3 viewer)
    {
        // Not through whoever stands there, at least not at once. Later they squeeze past, and whoever it is gets pushed aside.
        bool blocked = new Vector2(viewer.X - Position.X, viewer.Z - Position.Z).Length() < 0.9f && Math.Abs(viewer.Y - Position.Y - 1.6f) < 1 && Ahead(viewer) > 0.3f;
        _patience = blocked ? _patience - delta : Math.Min(_patience + delta, Patience);
        blocked &= _patience > 0;
        if (blocked != (_clip == "idle")) Play(blocked ? "idle" : _gait);
        if (blocked) return;
        float left = Model.Movements.Clips[_clip].Speed * Model.Scale * delta;
        while (left > 0 && _at < _way!.Count)
        {
            var to = new Vector2(_way[_at].X - Position.X, _way[_at].Z - Position.Z);
            float far = to.Length();
            if (far < 0.02f) { _at++; continue; }
            float want = MathF.Atan2(to.X, to.Y), off = Mathf.AngleDifference(Yaw, want);
            Yaw += Math.Clamp(off, -5 * delta, 5 * delta);
            // Round a corner, not over it.
            float go = Math.Min(left * Math.Clamp(1.4f - Math.Abs(off), 0.05f, 1), far);
            Position += new Vector3(to.X, 0, to.Y) / far * go;
            left -= Math.Max(go, left * 0.3f);
        }
        float ground = floor(Position);
        Position = Position with { Y = Mathf.Lerp(Position.Y, ground, 1 - MathF.Exp(-14 * delta)) };
        if (_at < _way!.Count) return;
        _way = null;
        _from = (Position, Yaw);
        _settle = 1;
        _left = Spot.Doing.Seconds * (0.7f + 0.6f * _dice.NextSingle());
        Play(Spot.Doing.Clip);
    }

    private void Play(string clip)
    {
        if (_clip == clip) return;
        (_before, _timeBefore, _clip, _time, _shows) = (_clip, _time, clip, 0, 0);
    }

    /// <summary>For the shader: the two rows to show, and how much of the first.</summary>
    public (float Now, float Before, float Shows) Moment => (Row(_clip, _time), Row(_before, _timeBefore), _shows * _shows * (3 - 2 * _shows));

    private float Row(string name, float time)
    {
        var clip = Model.Movements.Clips[name];
        float t = clip.Loops ? time / clip.Duration % 1 : Math.Min(time / clip.Duration, 1);
        return clip.Row + Math.Clamp(t * (clip.Rows - 1), 0, clip.Rows - 1.01f);
    }
}
