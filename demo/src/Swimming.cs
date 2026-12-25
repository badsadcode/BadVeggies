using Godot;

namespace BadVeggies.World;

/// <summary>Where a sea animal likes to be. Everything in metres.</summary>
/// <param name="Least">How deep the water has to be for it to go there.</param>
/// <param name="Low">It stays above this depth.</param>
public sealed record Waters(float Least, float Low = 60)
{
    /// <summary>It stays below this depth, unless it comes up.</summary>
    public float Top { get; init; } = 0.4f;
    /// <summary>Keeps just above the bottom.</summary>
    public bool Floor { get; init; }
    /// <summary>Comes up now and then and shows its back.</summary>
    public bool Surfaces { get; init; }
    /// <summary>Breathes out in a cloud when it does.</summary>
    public bool Blows { get; init; }
    /// <summary>Hangs about in one place instead of going somewhere.</summary>
    public bool Dawdles { get; init; }
    /// <summary>How far from home it goes.</summary>
    public float Roams { get; init; } = 45;
    /// <summary>Room each one has, in its own lengths.</summary>
    public float Loose { get; init; } = 0.9f;
}

/// <summary>
/// A point that swims about, which the fish of a shoal gather around. It keeps to deep enough water, so the others need
/// little sense of their own.
/// </summary>
public sealed class Shoal
{
    private readonly Footing _ground;
    private readonly Waters _waters;
    private readonly Random _dice;
    private readonly Vector2 _home;
    private readonly float _cruise, _agility;
    private float _heading, _want, _think, _level, _patience;

    /// <param name="cruise">Metres a second.</param>
    /// <param name="length">Of the largest of them.</param>
    public Shoal(Footing ground, Waters waters, Vector2 home, float cruise, float length, int seed)
    {
        (_ground, _waters, _home, _dice) = (ground, waters, home, new Random(seed));
        _cruise = waters.Dawdles ? cruise * 0.12f : cruise;
        _agility = Math.Min(0.7f / MathF.Sqrt(length), 1.2f);
        _heading = _want = _dice.NextSingle() * MathF.Tau;
        _level = _dice.NextSingle();
        Surface = ground.Water(home.X, home.Y);
        At = new Vector3(home.X, 0, home.Y);
        At = At with { Y = Level() };
    }

    public Vector3 At { get; private set; }
    /// <summary>How high the water stands that they live in.</summary>
    public float Surface { get; }
    public float Speed => _cruise;
    public Vector2 Forward => new(MathF.Sin(_heading), MathF.Cos(_heading));

    private float Bed(Vector2 p) => _ground.Bed(p.X, p.Y, Surface);
    private float Level()
    {
        float bed = Bed(new Vector2(At.X, At.Z)), low = Math.Max(bed + Math.Min(0.3f, -bed * 0.2f), -_waters.Low), top = Math.Max(-_waters.Top, low);
        return Surface + (_waters.Floor ? low : Mathf.Lerp(low, top, _level));
    }

    public void Step(float delta)
    {
        var here = new Vector2(At.X, At.Z);
        if ((_think -= delta) < 0)
        {
            _think = 0.5f + _dice.NextSingle() * 0.5f;
            if ((_patience -= _think) < 0) (_patience, _level) = (12 + _dice.NextSingle() * 30, _dice.NextSingle());
            _want += (_dice.NextSingle() - 0.5f) * 0.6f;
            var home = _home - here;
            if (home.Length() > _waters.Roams) _want = MathF.Atan2(home.X, home.Y) + (_dice.NextSingle() - 0.5f);
            // Far enough ahead to turn round before it gets there.
            float ahead = 2.5f * _cruise / _agility + 2;
            float best = float.NegativeInfinity, wish = _want;
            for (int i = 0; i < 9; i++)
            {
                float angle = wish + (i + 1) / 2 * (i % 2 == 0 ? 0.7f : -0.7f);
                var way = new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * ahead;
                float bed = Math.Max(Bed(here + way * 0.5f), Bed(here + way));
                if (-bed > best) (best, _want) = (-bed, angle);
                if (-bed >= _waters.Least) break;
            }
        }
        _heading += Math.Clamp(Mathf.AngleDifference(_heading, _want), -_agility * delta, _agility * delta);
        var next = here + Forward * _cruise * delta;
        if (-Bed(next) >= _waters.Least * 0.8f || Bed(next) < Bed(here)) At = new Vector3(next.X, At.Y, next.Y);
        At = At with { Y = Mathf.MoveToward(At.Y, Level(), Math.Max(_cruise * 0.35f, 0.05f) * delta) };
    }
}

/// <summary>What an animal does in the sea. Its origin is the middle of its body there, and that of a leap the surface.</summary>
public sealed partial class Animal
{
    private const float Gravity = 9.81f;
    private Vector3 _place;
    private float _replace, _panic, _breath, _dash;
    private bool _rising, _jumps;

    /// <summary>Something that stirred up the water a moment ago, for whoever draws it: where, metres across, and whether it was a breath.</summary>
    public (Vector3 At, float Size, bool Breath, Vector3 Ahead)? Splash { get; set; }

    /// <summary>For pictures: comes up now, with a leap if it can.</summary>
    public void Rise() { if (!_rising) (_breath, _rising, _jumps) = (0, true, CanLeap); }

    /// <summary>For pictures: how often it has breathed or splashed.</summary>
    public int Stirs { get; private set; }

    private void Stir(Vector3 at, float size, bool breath) { Splash = (at, size, breath, new Vector3(Forward.X, 0, Forward.Y) * _speed); Stirs++; }

    private float Length => _model.Box.Size.Z * Scale;
    private float Crest => _model.Box.End.Y * Scale;
    private float Keel => -_model.Box.Position.Y * Scale;
    private float Water => _herd.Shoal!.Surface;
    /// <summary>The bottom, seen from the surface: below zero.</summary>
    private float Bed(float x, float z) => _ground.Bed(x, z, Water);
    private bool CanLeap => _model.Clips.ContainsKey("Leap");

    /// <summary>Puts it in the water with the others.</summary>
    public void Dive()
    {
        (State, _place) = (Mood.Swimming, Somewhere());
        Position = Fit(_herd.Shoal!.At + _place);
        _heading = MathF.Atan2(_herd.Shoal.Forward.X, _herd.Shoal.Forward.Y);
        (_breath, _replace, _pitch, _roll) = (Pause() * Between(0, 1), Between(0, 8), 0, 0);
        _speed = _herd.Shoal.Speed;
        Play("Swim", 0);
        _phase = Between(0, 1);
    }

    private Vector3 Somewhere()
    {
        // Along a shoal there is more room than across or above it.
        float spread = Length * Manner.Sea!.Loose * MathF.Cbrt(_herd.Members.Count);
        if (Manner.Sea.Dawdles) spread += 1.2f;
        return new Vector3(Between(-1, 1), Between(-0.5f, 0.5f), Between(-1, 1)) * spread;
    }

    /// <summary>Seconds between two visits to the surface. Big ones hold their breath for longer.</summary>
    private float Pause() => Manner.Sea!.Surfaces ? Between(5, 14) + Length * Between(0.5f, 1.8f) : Between(35, 120);

    /// <summary>The nearest place with water all around it.</summary>
    private Vector3 Fit(Vector3 p)
    {
        float low = Bed(p.X, p.Z) + Keel + 0.03f;
        return p with { Y = Water + Math.Max(Math.Min(p.Y - Water, -Crest - 0.05f), low) };
    }

    private void Swim(float delta, in Threat threat)
    {
        var (sea, shoal) = (Manner.Sea!, _herd.Shoal!);
        float length = Length, cruise = _model.Clips["Swim"].Speed * Scale, agility = Math.Min(1.9f / MathF.Pow(length, 0.6f), 6);
        if ((_replace -= delta) < 0) (_replace, _place) = (sea.Dawdles ? Between(2, 7) : Between(8, 20), Somewhere());

        var from = Position - threat.Feet;
        float away = from.Length() - _half;
        if (_panic <= 0 && away < Manner.Shy * threat.Loud)
            foreach (var other in _herd.Members) if (other.Position.DistanceTo(Position) < length * 5) other._panic = Between(1.2f, 2.6f);
        _panic -= delta;
        _dash = Mathf.MoveToward(_dash, _panic > 0 ? 1 : 0, 4 * delta);

        var to = shoal.At + _place - Position;
        foreach (var other in _herd.Members)
            if (other != this && Position - other.Position is var gap && gap.LengthSquared() < length * length * 0.25f) to += gap.Normalized() * length * 0.5f;
        var flat = new Vector2(to.X, to.Z);
        var aim = sea.Dawdles ? flat : flat + shoal.Forward * cruise * 3;
        if (_panic > 0) aim = new Vector2(from.X, from.Z).Normalized() + flat.LimitLength(6) * 0.08f;

        // Nobody swims onto the beach.
        float need = Crest + Keel + 0.1f, look = length * 0.8f + _speed;
        bool shallow = -Bed(Position.X + Forward.X * look, Position.Z + Forward.Y * look) < need * 1.2f;
        if (shallow) aim = flat;

        float off = aim.LengthSquared() < 1e-6f ? 0 : Mathf.AngleDifference(_heading, MathF.Atan2(aim.X, aim.Y));
        float wish = sea.Dawdles ? Math.Clamp(flat.Length() / length * 0.5f - 0.15f, 0, 1) * cruise * Math.Max(MathF.Cos(off), 0.15f)
            : Math.Clamp(shoal.Speed + flat.Dot(Forward) * 0.4f, cruise * 0.45f, cruise * 1.7f);
        if (sea.Floor && !sea.Dawdles) wish *= 0.7f;
        if (_panic > 0) wish = _model.Clips["Dash"].Speed * Scale * 0.8f;
        if (shallow) wish = Math.Min(wish, cruise * 0.6f);
        _speed = Mathf.MoveToward(_speed, wish, cruise * (_panic > 0 ? 6 : 1.2f) * delta);
        float turn = sea.Dawdles && _panic <= 0 && wish < cruise * 0.1f ? 0 : Math.Clamp(off * 2, -1, 1) * agility * (1 + _dash);
        _heading += turn * delta;

        // Up for air, or for a leap, and down again.
        float deep = Position.Y - Water, height = deep + to.Y, ground = Bed(Position.X, Position.Z);
        float up = -Crest * 0.45f;
        if ((_breath -= delta) < 0 && _panic <= 0 && !shallow)
        {
            if (!_rising)
            {
                _rising = true;
                _jumps = CanLeap && -ground > LeapDepth * 1.25f + Keel && _dice.NextSingle() < (sea.Surfaces ? 0.3f : 1);
                if (!_jumps && !sea.Surfaces) (_rising, _breath) = (false, Pause());
            }
            if (_rising)
            {
                height = up;
                if (_jumps && deep > -LeapDepth * 1.1f) { Leap(); return; }
                if (!_jumps && deep > up - 0.15f)
                {
                    if (sea.Blows) Stir(new Vector3(Position.X, Water, Position.Z) + new Vector3(Forward.X, 0, Forward.Y) * length * 0.3f, length * 0.35f, true);
                    (_rising, _breath) = (false, Pause());
                }
            }
        }
        float low = ground + Keel + 0.03f + (sea.Floor ? 0 : Math.Min(Keel, 0.4f)), top = _rising ? up : -Crest - 0.05f;
        height = sea.Floor && !_rising ? low : Math.Max(Math.Min(height, top), low);
        float steep = 0.5f * Math.Max(_speed, cruise * 0.35f);
        _vertical = Mathf.Lerp(_vertical, Math.Clamp((height - deep) * 0.8f, -steep, steep), 1 - MathF.Exp(-(1 + agility) * delta));

        var next = Position + new Vector3(Forward.X * _speed, _vertical, Forward.Y * _speed) * delta;
        float bed = Bed(next.X, next.Z);
        if (-bed < need && bed > ground) next = Position; // it turns first
        Position = next with { Y = Math.Max(next.Y, Water + Math.Min(Bed(next.X, next.Z) + Keel + 0.02f, -0.02f)) };

        float smooth = 1 - MathF.Exp(-(1.5f + agility) * delta), slope = 0;
        if (sea.Floor) { var (sx, sz) = _ground.Slope(Position.X, Position.Z); slope = MathF.Atan(sx * Forward.X + sz * Forward.Y); }
        _pitch = Mathf.Lerp(_pitch, sea.Floor ? slope : MathF.Atan2(_vertical, Math.Max(_speed, cruise * 0.5f)) * 0.9f, smooth);
        _roll = Mathf.Lerp(_roll, turn / agility * (length > 1 ? 0.35f : 0.12f), smooth);
        Play(_panic > 0 ? "Dash" : _speed < cruise * (Clip == "Idle" ? 0.3f : 0.18f) ? "Idle" : "Swim", Math.Min(0.25f + length * 0.05f, 1), true);
    }

    // ---- leaping. The clip has the whole arc in it; the game only moves its origin along the surface.

    private float Lift => _model.Clips["Leap"].Duration * Gravity / 2;
    private float LeapHeight => MathF.Min(_model.Box.Size.Z * 0.9f, 1.1f + 0.28f * _model.Box.Size.Z);
    /// <summary>How deep the clip begins and ends.</summary>
    private float LeapDepth => (Lift * Lift / (2 * Gravity) - LeapHeight) * Scale;
    private float _leapFrom;

    private void Leap()
    {
        (State, _leapFrom, _rising) = (Mood.Leaping, Position.Y - Water, false);
        Play("Leap", 0.25f);
    }

    private void Leaping(float delta)
    {
        // The pose starts below its origin, so the origin goes up as fast as the pose takes over.
        float before = _phase - delta / _now.Duration;
        float speed = _now.Speed * Scale;
        _speed = Mathf.MoveToward(_speed, speed, speed * 3 * delta);
        var next = Flat + Forward * _speed * delta;
        if (-Bed(next.X, next.Y) > LeapDepth + Keel) Position = new Vector3(next.X, 0, next.Y);
        Position = Position with { Y = Water + _leapFrom * (1 - _shows) };
        float level = 1 - MathF.Exp(-6 * delta);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, 0, level), Mathf.Lerp(_roll, 0, level));
        // The snout breaks the surface, then the middle, then the tail: each where the body goes through it then.
        float was = Out(before, out _), now = Out(_phase, out float along);
        foreach (var (part, up, down) in (ReadOnlySpan<(float, float, float)>)[(0, 0.42f, 0.95f), (-0.8f, 0.3f, 0.35f), (0.8f, 0.3f, 0.55f)])
            if (_phase < 0.5f ? was < part && now >= part : was > part && now <= part)
            {
                Stir(new Vector3(Position.X, Water, Position.Z) + new Vector3(Forward.X, 0, Forward.Y) * along, Length * (_phase < 0.5f ? up : down), false);
                break;
            }
        if (_phase < 1) return;
        // And back the same way.
        (State, _breath, _dive, _vertical) = (Mood.Swimming, Pause(), 1, 0);
        Play("Swim", Math.Min(0.3f + Length * 0.06f, 1.2f));
        Position = Position with { Y = Water };
    }

    /// <summary>How far the body is out of the water in the clip: -1 when the first of it comes up, 0 when it is halfway, 1 when it is free.</summary>
    /// <param name="along">Metres ahead of its middle where it goes through the surface.</param>
    private float Out(float phase, out float along)
    {
        float time = phase * _now.Duration, half = _model.Box.Size.Z / 2, y = Lift * time - Gravity * time * time / 2 - LeapDepth / Scale;
        float steep = MathF.Atan2(Lift - Gravity * time, _now.Speed) * 0.92f;
        along = Math.Clamp(-y / MathF.Tan(Math.Abs(steep) < 0.2f ? 0.2f * (steep < 0 ? -1 : 1) : steep), -half, half) * Scale;
        return y / (half * Math.Max(MathF.Sin(Math.Abs(steep)), 0.2f));
    }

    /// <summary>1 right after a leap, until the swimming pose has taken over from the last one of the clip.</summary>
    private float _dive;

    private bool Diving(float delta)
    {
        if (_dive <= 0) return false;
        _dive = 1 - _shows;
        var next = Flat + Forward * _speed * delta;
        Position = new Vector3(next.X, Water - LeapDepth * _shows, next.Y);
        return true;
    }
}
