using Godot;

namespace BadVeggies.World;

/// <summary>Whoever the animals have to watch out for.</summary>
/// <param name="Feet">On the ground, or in the air when flying.</param>
/// <param name="Loud">1 for walking, less for standing still, more for running.</param>
/// <param name="Hour">Of the day.</param>
public readonly record struct Threat(Vector3 Feet, float Loud, float Hour);

/// <summary>Animals of a feather. They stay around a centre, which wanders, and run when one of them does.</summary>
public sealed class Herd(Vector2 home, float radius)
{
    public Vector2 Home { get; } = home;
    public Vector2 Centre { get; set; } = home;
    public float Radius { get; } = radius;
    /// <summary>What they gather around, for those that live in the sea.</summary>
    public Shoal? Shoal { get; set; }
    /// <summary>The way that bats in a cave fly, round and round: there is no sky to fly in.</summary>
    public Vector3[]? Passage { get; set; }
    public List<Animal> Members { get; } = [];
    /// <summary>Seconds until it moves on to fresh grass.</summary>
    public float Restless { get; set; } = 40;
}

/// <summary>One animal: what it is up to, where it goes, and which moment of which movement to draw.</summary>
public sealed partial class Animal
{
    public enum Mood { Resting, Walking, Fleeing, Leaving, Flying, Landing, Roosting, Swimming, Leaping, Dangling }

    private readonly AnimalModel _model;
    private readonly Footing _ground;
    private readonly Herd _herd;
    private readonly Random _dice;
    private readonly float _half, _tint;
    private float _speed, _wish, _heading, _want, _pitch, _roll, _think, _patience, _scare = -1, _stamina, _air, _vertical, _orbit;
    private Vector2 _goal;
    private Vector3 _spot, _from;
    private Perch? _perch;
    private bool _goingHome;
    private int _leg;
    private AnimalClip _now, _before;
    private float _phase, _phaseBefore, _shows = 1, _fade = 0.3f;

    public Animal(AnimalModel model, Manner manner, Footing ground, Herd herd, Vector2 at, int seed)
    {
        (_model, Manner, _ground, _herd, _dice) = (model, manner, ground, herd, new Random(seed));
        Scale = Between(0.9f, 1.08f);
        _tint = _dice.Next(64);
        _heading = _want = Between(-MathF.PI, MathF.PI);
        _half = Math.Max(model.Box.Size.Z * 0.5f * Scale, 0.05f);
        Room = Math.Max(model.Box.Size.X * 0.5f * Scale, 0.08f);
        _now = _before = model.Clips["Idle"];
        _phase = Between(0, 1);
        _orbit = Between(0, MathF.Tau);
        Position = new Vector3(at.X, Surface(at.X, at.Y), at.Y);
        herd.Members.Add(this);
        Rest();
        _patience *= Between(0.2f, 1);
        (_pitch, _roll) = Tilt();
    }

    public AnimalModel Model => _model;
    public Manner Manner { get; }
    public float Scale { get; }
    /// <summary>Half its width.</summary>
    public float Room { get; }
    public Vector3 Position { get; private set; }
    public Mood State { get; private set; }
    public float Heading => _heading;
    public float Speed => _speed;
    /// <summary>How far through its movement it is, 0 to 1.</summary>
    public float Phase => _phase;
    public string Clip => _model.Clips.First(c => c.Value == _now).Key;
    /// <summary>How much of the daylight reaches it, for whoever is under a roof.</summary>
    public float Shade { get; set; } = 1;
    public bool Airborne => State is Mood.Leaving or Mood.Flying or Mood.Landing;
    private Vector2 Flat => new(Position.X, Position.Z);
    private Vector2 Forward => new(MathF.Sin(_heading), MathF.Cos(_heading));
    /// <summary>Metres of it under water when it swims or paddles.</summary>
    private float Draught => (Manner.Swims ? _model.Box.End.Y * 0.72f : _model.Hips * 0.8f) * Scale;
    private bool Wet => (Manner.Swims || Manner.Floats) && _ground.Height(Position.X, Position.Z) < _ground.Water(Position.X, Position.Z) - Draught;

    /// <summary>A frog or a seal in the water lies there stretched out until it feels like another kick.</summary>
    private bool Drifts => Wet && (_model.Clips.ContainsKey("Croak") || _model.Clips.ContainsKey("Bark"));

    /// <summary>Asleep, upside down.</summary>
    public void Hang(Perch perch)
    {
        (_perch, State, Position) = (perch, Mood.Roosting, perch.At);
        (_speed, _vertical, _pitch, _roll) = (0, 0, 0, 0);
        _patience = Between(0, 14); // they don't all wake at once
        Play("Roost", 0.35f);
    }

    public Perch? Perch => _perch;

    /// <summary>Lets go of the branch.</summary>
    private void Drop(float heading)
    {
        (State, _heading, _speed, _vertical, _goingHome) = (Mood.Flying, heading, 1.5f, -2, false);
        (_air, _patience) = (Between(8, 16), 3);
        Play("Fly", 0.18f);
        if (_herd.Passage is { } way) _leg = Enumerable.Range(0, way.Length).MinBy(i => way[i].DistanceSquaredTo(Position));
    }

    private static bool Night(float hour) => hour is > 18.7f or < 5.4f;

    /// <summary>Starts in the air, for birds that are always up there.</summary>
    public void Soar()
    {
        State = Mood.Flying;
        _air = Between(30, 90);
        float turn = Between(0, MathF.Tau);
        Position = new Vector3(_herd.Centre.X + MathF.Sin(turn) * 30, 0, _herd.Centre.Y + MathF.Cos(turn) * 30);
        Position = Position with { Y = Cruise() };
        _speed = _model.Clips["Fly"].Speed;
        Play("Glide", 0);
    }

    public void Step(float delta, in Threat threat)
    {
        if (Manner.Sea == null && State != Mood.Dangling)
        {
            if ((_think -= delta) <= 0) { _think = Between(0.1f, 0.2f); Think(threat); }
            if (_scare >= 0 && (_scare -= delta) < 0) Run(threat);
        }
        _patience -= delta;
        switch (State)
        {
            case Mood.Leaving: TakeOff(delta); break;
            case Mood.Flying: Fly(delta, threat); break;
            case Mood.Landing: Land(delta); break;
            case Mood.Roosting: Position = _perch!.At; break; // the wind moves it
            case Mood.Swimming: if (!Diving(delta)) Swim(delta, threat); break;
            case Mood.Leaping: Leaping(delta); break;
            case Mood.Dangling: Hangs(delta, threat); break;
            default: Walk(delta); break;
        }
        float stride = State == Mood.Resting && Drifts && Clip == "Swim" ? 0 : _now.Speed > 0 && !Airborne ? Math.Clamp(_speed / (_now.Speed * Scale), 0.35f, 1.6f) : 1;
        _phase = Advance(_now, _phase, stride);
        _phaseBefore = Advance(_before, _phaseBefore, stride);
        _shows = Math.Min(_shows + delta / _fade, 1);

        float Advance(AnimalClip clip, float phase, float rate)
        {
            phase += delta * rate / clip.Duration;
            return clip.Loops ? phase % 1 : Math.Min(phase, 1);
        }
    }

    // ---------------------------------------------------------------- what to do

    private void Think(in Threat threat)
    {
        if (Airborne) return;
        float shy = Manner.Shy * threat.Loud * (_herd.Passage != null ? 3 : 1), away = threat.Feet.DistanceTo(Position) - _half;
        if (State != Mood.Fleeing && _scare < 0 && away < shy) { Alarm(); return; }
        if (State == Mood.Roosting)
        {
            if (!_ground.Holds(_perch!) || Night(threat.Hour) && _patience < 0) Drop(Between(-MathF.PI, MathF.PI));
            return;
        }

        if (State == Mood.Fleeing)
        {
            if (away > Math.Max(Manner.Shy * 2.4f, 8) || _patience < 0 && away > shy * 1.5f) { Rest(); Watch(threat); return; }
            // Straight away from trouble, but not away from the others; what lives in water is safe there.
            var run = (Flat - new Vector2(threat.Feet.X, threat.Feet.Z)).Normalized() + (_herd.Centre - Flat).LimitLength(20) / (Manner.Tame ? 14 : 60);
            if (Manner.Swims && !Wet && _ground.Slope(Position.X, Position.Z) is var (sx, sz) && Position.Y < 4) run -= new Vector2(sx, sz) * 6;
            Steer(run);
            _wish = Gait(_stamina > 0 ? "Run" : "Trot");
            return;
        }

        if (Manner.Friendly && away < 16)
        {
            if (away > 2.2f) { State = Mood.Walking; _patience = 4; _goal = new Vector2(threat.Feet.X, threat.Feet.Z); }
            else { if (State == Mood.Walking) Rest(); Face(threat); }
        }
        // Long before it runs it stops chewing and stares.
        else if (State == Mood.Resting && away < Math.Max(shy * 1.8f, Manner.Shy > 3 ? 6 : 0) && Clip == "Eat") Watch(threat);

        if (State == Mood.Resting)
        {
            // Nobody likes to be stood in.
            foreach (var other in _herd.Members)
                if (other != this && !other.Airborne && Flat.DistanceTo(other.Flat) < (Room + other.Room) * 1.3f)
                {
                    Go(Flat + (Flat - other.Flat + new Vector2(Between(-0.1f, 0.1f), Between(-0.1f, 0.1f))).Normalized() * (Room * 5 + 1));
                    break;
                }
            if (_patience < 0) Choose();
            else if (_ground.Bump(Position.X, Position.Z, Room * 0.7f) is { } bump)
            {
                var clear = Flat + Out(bump) * (bump.Z + Room + 1);
                // The smallest would take an hour to walk out of a bush. They start in one when nobody is near, so nobody sees them move.
                if (_model.Clips["Walk"].Speed < 0.1f && Out(bump) is var way) { var edge = new Vector2(bump.X, bump.Y) + way * (bump.Z + Room + 0.02f); Position = new Vector3(edge.X, Surface(edge.X, edge.Y), edge.Y); }
                else Go(clear);
            }
        }
        else if (State == Mood.Walking)
        {
            var way = _goal - Flat;
            if (way.Length() < _half + 0.2f || _patience < 0) { Rest(); return; }
            Steer(way.Normalized());
            _wish = Gait(way.Length() > 22 && _model.Clips.ContainsKey("Trot") || Manner.Friendly && way.Length() > 5 ? "Trot" : "Walk");
        }
    }

    private void Choose()
    {
        var home = _herd.Centre - Flat;
        if (home.Length() > _herd.Radius || _dice.NextSingle() < (Manner.Nature == Nature.Hunter ? 0.35f : 0.28f))
        {
            // Somewhere in the herd, preferably not through the others.
            for (int i = 0; i < 6; i++)
            {
                var to = _herd.Centre + new Vector2(Between(-1, 1), Between(-1, 1)) * _herd.Radius * 0.7f;
                if (!_ground.Free(Manner, to.X, to.Y, Room)) continue;
                Go(to);
                return;
            }
        }
        if (Manner.Flies && !Manner.Tame && _dice.NextSingle() < 0.05f) { Leave(Between(-MathF.PI, MathF.PI)); return; }
        Rest();
    }

    private void Go(Vector2 to)
    {
        (State, _goal) = (Mood.Walking, to);
        _patience = (to - Flat).Length() / Math.Max(Gait("Walk"), 0.05f) * 1.6f + 3;
    }

    private void Rest()
    {
        (State, _wish) = (Mood.Resting, 0);
        float eager = Manner.Nature switch { Nature.Grazer => 0.6f, Nature.Bird => 0.5f, _ => 0 }, pick = _dice.NextSingle();
        string clip = Wet ? "Idle" : pick < eager ? "Eat" : pick < eager + 0.18f ? "Look" : _model.Clips.ContainsKey("Trumpet") && pick > 0.94f ? "Trumpet" : _model.Clips.ContainsKey("Crow") && pick > 0.8f ? "Crow" : "Idle";
        if (Drifts) clip = "Swim";
        else if (_model.Clips.ContainsKey("Croak") && pick > 0.55f) clip = "Croak";
        else if (_model.Clips.ContainsKey("Bark") && pick > 0.8f) clip = "Bark";
        Play(clip, clip == "Eat" || _now == _model.Clips["Eat"] ? 0.5f : 0.35f);
        _patience = clip == "Swim" ? Between(3, 9) : _now.Duration * (clip is "Eat" or "Idle" ? _dice.Next(1, 4) : 1);
    }

    private void Watch(in Threat threat)
    {
        Play("Look", 0.4f);
        _patience = _now.Duration;
        if (threat.Feet.DistanceTo(Position) < 60) Face(threat);
    }

    private void Face(in Threat threat)
    {
        var to = new Vector2(threat.Feet.X, threat.Feet.Z) - Flat;
        // Turning on the spot looks silly, so only when it is about behind.
        if (Math.Abs(Mathf.AngleDifference(_heading, MathF.Atan2(to.X, to.Y))) > 1.2f) _want = MathF.Atan2(to.X, to.Y);
    }

    /// <summary>One runs, and a moment later so do the others.</summary>
    private void Alarm()
    {
        _scare = 0;
        foreach (var other in _herd.Members)
            if (other != this && other._scare < 0 && !other.Airborne && other.State != Mood.Fleeing && other.Flat.DistanceTo(Flat) < 30) other._scare = Between(0.1f, 0.7f);
    }

    private void Run(in Threat threat)
    {
        if (Airborne) return;
        var away = Flat - new Vector2(threat.Feet.X, threat.Feet.Z);
        if (State == Mood.Roosting) { Drop(MathF.Atan2(away.X, away.Y) + Between(-1, 1)); return; }
        if (Manner.Flies) { Leave(MathF.Atan2(away.X, away.Y) + Between(-0.5f, 0.5f)); return; }
        (State, _patience, _stamina) = (Mood.Fleeing, Between(4, 7), Between(7, 11));
        _think = 0;
    }

    // ---------------------------------------------------------------- on foot

    /// <summary>Turns towards a direction, or the nearest one that isn't blocked.</summary>
    private void Steer(Vector2 direction)
    {
        if (_ground.Bump(Position.X, Position.Z, Room * 0.7f) is { } bump) { _want = MathF.PI / 2 - Out(bump).Angle(); return; }
        foreach (var other in _herd.Members)
        {
            if (other == this || other.Airborne) continue;
            var apart = Flat - other.Flat;
            float near = (Room + other.Room) * 1.6f + 0.1f;
            if (apart.LengthSquared() < near * near) direction += apart.Normalized() * 0.8f;
        }
        float wish = MathF.Atan2(direction.X, direction.Y);
        float ahead = _half + Math.Max(_speed * 0.45f, Room + 0.15f);
        foreach (float turn in Turns)
        {
            float angle = wish + (_dice.Next(2) == 0 ? turn : -turn);
            // What it already does counts as good enough, or it would dither in front of a tree.
            if (turn > 0 && Math.Abs(Mathf.AngleDifference(_heading, wish - turn)) < Math.Abs(Mathf.AngleDifference(_heading, wish + turn))) angle = wish - turn;
            else if (turn > 0) angle = wish + turn;
            if (Clear(angle, ahead * 0.5f) && Clear(angle, ahead)) { _want = angle; return; }
            angle = 2 * wish - angle;
            if (turn > 0 && Clear(angle, ahead * 0.5f) && Clear(angle, ahead)) { _want = angle; return; }
        }
        _want = wish + MathF.PI;

        bool Clear(float angle, float far) => _ground.Free(Manner, Position.X + MathF.Sin(angle) * far, Position.Z + MathF.Cos(angle) * far, Room);
    }

    private static readonly float[] Turns = [0, 0.45f, 0.9f, 1.4f, 2, 2.6f];

    private float Gait(string clip)
    {
        if (Wet) clip = _model.Clips.ContainsKey("Swim") ? "Swim" : "Idle";
        else if (!_model.Clips.ContainsKey(clip)) clip = _stamina > 0 || clip == "Run" ? "Run" : "Walk";
        float speed = _model.Clips[clip].Speed;
        // Legs that paddle under water are out of sight.
        if (clip == "Idle") speed = State == Mood.Fleeing ? 1.4f : 0.35f;
        else if (clip == "Swim" && State == Mood.Fleeing) speed *= 1.5f;
        return speed * Scale;
    }

    private void Walk(float delta)
    {
        _stamina -= delta;
        if (State == Mood.Resting) _wish = 0;
        float off = Mathf.AngleDifference(_heading, _want), size = Math.Max(_half * 2, 0.4f);
        // Small ones turn on a coin, and nobody turns while standing without stepping around.
        float turn = Math.Min((State == Mood.Fleeing ? 4.5f : 2.4f) / MathF.Sqrt(size), 7) * delta;
        if (State != Mood.Resting || Math.Abs(off) > 0.15f) _heading += Math.Clamp(off, -turn, turn);
        bool turning = State == Mood.Resting && Math.Abs(off) > 0.15f;
        // In a sharp turn it slows down first.
        float wish = _wish * Math.Clamp(1.25f - Math.Abs(off) * 0.55f, 0.25f, 1);
        _speed = Mathf.MoveToward(_speed, wish, (wish > _speed ? 5 : 7) * Math.Max(Scale, 0.5f) * delta);

        var step = Forward * _speed * delta;
        foreach (var other in _herd.Members)
        {
            if (other == this || other.Airborne) continue;
            var apart = Flat - other.Flat;
            float near = (Room + other.Room) * 1.05f, gap = apart.Length();
            if (gap < near && gap > 0.001f) step += apart / gap * Math.Min(near - gap, 0.6f * delta);
        }
        if (step != Vector2.Zero)
        {
            var to = Flat + step;
            if (_ground.Free(Manner, to.X, to.Y, Room * 0.8f) || !_ground.Free(Manner, Position.X, Position.Z, Room * 0.8f) && Easier(to))
                Position = new Vector3(to.X, Position.Y, to.Y);
            else { _speed = 0; _think = 0; }
        }
        float y = Surface(Position.X, Position.Z);
        // Climbing out of the water takes a moment.
        Position = Position with { Y = Math.Abs(Position.Y - y) < 0.15f + _speed * delta ? y : Mathf.MoveToward(Position.Y, y, (1 + _speed) * delta) };
        var (pitch, roll) = Tilt();
        float follow = 1 - MathF.Exp(-9 * delta);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, pitch, follow), Mathf.Lerp(_roll, roll, follow));

        if (_speed > Math.Min(0.03f, _model.Clips["Walk"].Speed * Scale * 0.5f) || turning)
        {
            string gait = Wet ? _model.Clips.ContainsKey("Swim") ? "Swim" : "Idle" : "Walk";
            if (gait == "Walk")
            {
                float walk = _model.Clips["Walk"].Speed * Scale, run = _model.Clips["Run"].Speed * Scale;
                float trot = _model.Clips.TryGetValue("Trot", out var t) ? t.Speed * Scale : float.PositiveInfinity;
                // Each a little beyond where the last one ends, so it doesn't flicker between them.
                gait = _speed > (Clip == "Run" ? 0.55f : 0.72f) * run && run > walk ? "Run" : _speed > (Clip == "Trot" ? 0.55f : 0.72f) * trot ? "Trot" : "Walk";
                if (float.IsInfinity(trot) && gait == "Walk" && _speed > walk * 1.6f) gait = "Run";
            }
            Play(gait, 0.25f, true);
        }
        else if (_now.Speed > 0 && !Drifts) Play("Idle", 0.3f);
    }

    /// <summary>The shortest way out of something.</summary>
    private Vector2 Out(Vector3 bump) => Flat - new Vector2(bump.X, bump.Y) is var away && away.LengthSquared() > 1e-6f ? away.Normalized() : Forward;

    // Stuck in something, it may leave through whatever gets it out.
    private bool Easier(Vector2 to) => _ground.Bump(Position.X, Position.Z, Room * 0.8f) is not { } bump || (to - new Vector2(bump.X, bump.Y)).LengthSquared() >= (Flat - new Vector2(bump.X, bump.Y)).LengthSquared();

    private float Surface(float x, float z)
    {
        float h = _ground.Height(x, z);
        return Manner.Swims || Manner.Floats ? Math.Max(h, _ground.Water(x, z) - Draught) : h;
    }

    /// <summary>Legs keep a body level from side to side; without any it lies on the slope as it is.</summary>
    private (float, float) Tilt()
    {
        if (Wet) return (0, 0);
        var (sx, sz) = _ground.Slope(Position.X, Position.Z);
        var f = Forward;
        return (MathF.Atan(sx * f.X + sz * f.Y), Manner.Nature == Nature.Crawler ? MathF.Atan(sx * f.Y - sz * f.X) : 0);
    }

    // ---------------------------------------------------------------- in the air

    private void Leave(float heading)
    {
        State = Mood.Leaving;
        _want = heading;
        (_speed, _vertical, _goingHome, _air) = (0, 0, false, Between(12, 35));
        Play("TakeOff", 0.12f);
    }

    private void TakeOff(float delta)
    {
        float time = _phase * _now.Duration, off = Mathf.AngleDifference(_heading, _want);
        _heading += Math.Clamp(off, -6 * delta, 6 * delta);
        if (time > _now.Contact)
        {
            float cruise = _model.Clips["Fly"].Speed;
            _speed = Math.Min(_speed + cruise / Math.Max(_now.Duration - _now.Contact, 0.2f) * delta, cruise);
            _vertical = Mathf.MoveToward(_vertical, 4.5f, 8 * delta);
            var next = Position + new Vector3(Forward.X * _speed, _vertical, Forward.Y * _speed) * delta;
            Position = next with { Y = Math.Max(next.Y, Surface(next.X, next.Z)) };
        }
        (_pitch, _roll) = (Mathf.Lerp(_pitch, 0, 1 - MathF.Exp(-6 * delta)), 0);
        if (_phase >= 1) { State = Mood.Flying; Play("Fly", 0.05f); _patience = 4; }
    }

    /// <summary>To and fro through the passages, as fast as the bends allow.</summary>
    private void Flutter(Vector3[] way, float delta, in Threat threat)
    {
        _orbit += delta;
        var goal = _goingHome ? _perch!.At + Vector3.Down * 0.3f
            : way[_leg % way.Length] + new Vector3(MathF.Sin(_tint * 2.4f + _orbit), 0.6f * MathF.Sin(_tint + _orbit * 2.1f), MathF.Cos(_tint * 1.7f + _orbit)) * 0.45f;
        var to = goal - Position;
        if (_goingHome)
        {
            if (threat.Feet.DistanceTo(_perch!.At) < Manner.Shy * threat.Loud * 3) (_goingHome, _air) = (false, 6);
            else if (to.Length() < 1.2f) { (State, _from, _patience) = (Mood.Landing, Position, 0.5f); Play("Roost", 0.4f); return; }
        }
        else if (to.Length() < 1.1f) _leg++;
        if (!_goingHome && _air < 0 && Position.DistanceTo(_perch!.At) < 5) _goingHome = true;
        float off = Mathf.AngleDifference(_heading, MathF.Atan2(to.X, to.Z)), turn = Math.Clamp(off * 5, -7, 7);
        _heading += turn * delta;
        _speed = Mathf.MoveToward(_speed, Math.Min(_model.Clips["Fly"].Speed, 4.5f) * Math.Max(MathF.Cos(off), 0.15f), 14 * delta);
        _vertical = Mathf.Lerp(_vertical, Math.Clamp(to.Y * 2.5f, -3, 3), 1 - MathF.Exp(-6 * delta));
        Position += new Vector3(Forward.X * _speed, _vertical, Forward.Y * _speed) * delta;
        float smooth = 1 - MathF.Exp(-6 * delta);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, MathF.Atan2(_vertical, Math.Max(_speed, 1)) * 0.6f, smooth), Mathf.Lerp(_roll, turn * 0.1f, smooth));
    }

    private void Fly(float delta, in Threat threat)
    {
        _air -= delta;
        if (_herd.Passage is { } way) { Flutter(way, delta, threat); return; }
        if (Manner.Nocturnal && Night(threat.Hour)) _air = Math.Max(_air, _tint * 0.2f); // and home one by one at dawn
        float cruise = _model.Clips["Fly"].Speed;
        Vector2 to;
        float height, sink = 0;
        if (_goingHome && _perch != null)
        {
            _spot = _perch.At;
            to = new Vector2(_spot.X, _spot.Z) - Flat;
            height = _spot.Y - 0.5f;
            if (threat.Feet.DistanceTo(_spot) < Manner.Shy * threat.Loud * 1.3f || !_ground.Holds(_perch)) (_goingHome, _air) = (false, 6);
            else if (to.Length() < 1.6f && Math.Abs(Position.Y - _spot.Y) < 1.6f) { (State, _from, _patience) = (Mood.Landing, Position, 0.5f); Play("Roost", 0.4f); return; }
        }
        else if (_goingHome)
        {
            to = new Vector2(_spot.X, _spot.Z) - Flat;
            // The last metres are one smooth curve that ends as the feet come down.
            float run = cruise * _model.Clips["Land"].Contact * 0.5f, off = Mathf.AngleDifference(_heading, MathF.Atan2(to.X, to.Y));
            height = _spot.Y + 0.35f + Math.Max(to.Length() - run, 0) * 0.3f;
            if (Position.Y > height) sink = 0.3f * _speed * Math.Max(MathF.Cos(off), 0);
            if (threat.Feet.DistanceTo(_spot) < Manner.Shy * threat.Loud * 1.3f) (_goingHome, _air) = (false, 8);
            else if (to.Length() < run && Position.Y - _spot.Y < 3)
            {
                if (Math.Abs(off) < 0.6f) { State = Mood.Landing; _from = Position; _vertical = 0; Play("Land", 0.15f); return; }
                (_goingHome, _air) = (false, 5);
            }
            // Too close to turn into it: fly on and try again.
            else if (to.Length() < 16 && Math.Abs(off) > 1.2f) (_goingHome, _air) = (false, 4);
        }
        else
        {
            _orbit += delta * cruise / (Manner.Agility > 3 ? 21 : 42);
            float wide = (26 + 14 * MathF.Sin(_orbit * 0.37f + _tint)) * (Manner.Agility > 3 ? 0.5f : 1);
            to = _herd.Centre + new Vector2(MathF.Sin(_orbit), MathF.Cos(_orbit)) * wide - Flat;
            // Before it lands it comes down to where it can see the ground.
            height = Cruise() - (_air < 0 ? Above - 8 : 0);
            if (_perch != null) height = Cruise();
            if (_air < 0 && (_perch != null || Position.Y < height + 4)) FindSpot(threat);
        }
        float bearing = MathF.Atan2(to.X, to.Y), turn = Math.Clamp(Mathf.AngleDifference(_heading, bearing) * 1.6f, -Manner.Agility, Manner.Agility);
        // Whatever hunts moths zigzags after them.
        if (Manner.Agility > 3 && !_goingHome) turn += 2.2f * MathF.Sin(_orbit * 9 + _tint) * MathF.Sin(_orbit * 5.3f);
        _heading += turn * delta;
        _speed = Mathf.MoveToward(_speed, cruise * (turn == 0 ? 1 : 1 - Math.Min(Math.Abs(turn) / Manner.Agility, 1) * 0.2f), 6 * delta);
        _vertical = Mathf.Lerp(_vertical, Math.Clamp((height - Position.Y) * 0.8f - sink, _air < 0 ? -6 : -3, 5.5f), 1 - MathF.Exp(-2.5f * delta));
        var next = Position + new Vector3(Forward.X * _speed, _vertical, Forward.Y * _speed) * delta;
        Position = next with { Y = Math.Max(next.Y, Math.Max(_ground.Height(next.X, next.Z), _ground.Water(next.X, next.Z)) + 0.3f) };
        float smooth = 1 - MathF.Exp(-4 * delta);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, MathF.Atan2(_vertical, _speed) * 0.7f, smooth), Mathf.Lerp(_roll, turn * 0.72f / Manner.Agility, smooth));
        if (_patience < 0)
        {
            bool lazy = _vertical < 0.7f && _dice.NextSingle() < (_model.Name == "eagle" ? 0.9f : _model.Name == "seagull" ? 0.6f : 0.25f);
            Play(lazy ? "Glide" : "Fly", 0.3f);
            _patience = Between(1.2f, 3.5f);
        }
        else if (_vertical > 1.2f && Clip == "Glide") Play("Fly", 0.3f);
    }

    /// <summary>High enough for the trees around here.</summary>
    private float Cruise()
    {
        var ahead = Flat + Forward * 25;
        return Math.Max(Math.Max(_ground.Height(Position.X, Position.Z), _ground.Height(ahead.X, ahead.Y)), _ground.Water(Position.X, Position.Z)) + Above * (1 + 0.2f * MathF.Sin(_orbit * 0.8f + _tint));
    }

    private float Above => Manner.Height;

    private void FindSpot(in Threat threat)
    {
        if (_perch != null)
        {
            // Its own branch, or somebody else's tree if that one is firewood by now.
            if (!_ground.Holds(_perch))
            {
                var free = _ground.Perches(_herd.Home.X, _herd.Home.Y, 30).Where(p => _herd.Members.All(m => m._perch!.Still != p.Still)).ToList();
                if (free.Count == 0) { _air = 20; return; }
                _perch = free[_dice.Next(free.Count)];
            }
            (_spot, _goingHome) = (_perch.At, true);
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            var at = _herd.Centre + new Vector2(Between(-1, 1), Between(-1, 1)) * _herd.Radius;
            if (!_ground.Free(Manner, at.X, at.Y, Room + 0.3f)) continue;
            var spot = new Vector3(at.X, Surface(at.X, at.Y), at.Y);
            if (threat.Feet.DistanceTo(spot) < Manner.Shy * 2 + 4 || Flat.DistanceTo(at) < 18) continue;
            (_spot, _goingHome) = (spot, true); // _air stays below 0 until it gives up
            return;
        }
        _air = 3;
    }

    private void Land(float delta)
    {
        if (_perch != null)
        {
            _spot = _perch.At;
            float t = 1 - Math.Clamp(_patience / 0.5f, 0, 1), level = 1 - MathF.Exp(-8 * delta);
            Position = _from.Lerp(_spot, t * t * (3 - 2 * t));
            (_pitch, _roll) = (Mathf.Lerp(_pitch, 0, level), Mathf.Lerp(_roll, 0, level));
            if (t >= 1) Hang(_perch);
            return;
        }
        float left = 1 - Math.Clamp(_phase * _now.Duration / Math.Max(_now.Contact, 0.1f), 0, 1);
        Position = _spot + (_from - _spot) * left * left;
        Position = Position with { Y = Math.Max(Position.Y, Surface(Position.X, Position.Z)) };
        _speed = left * _model.Clips["Fly"].Speed;
        var to = _spot - _from;
        _heading += Mathf.AngleDifference(_heading, MathF.Atan2(to.X, to.Z)) * (1 - MathF.Exp(-6 * delta));
        var (pitch, roll) = Tilt();
        float smooth = 1 - MathF.Exp(-5 * delta);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, left > 0 ? 0 : pitch, smooth), Mathf.Lerp(_roll, left > 0 ? 0 : roll, smooth));
        if (_phase < 1) return;
        (_speed, _want) = (0, _heading);
        Rest();
    }

    // ---------------------------------------------------------------- how it looks

    /// <summary>Changes the movement, blending over some seconds. Steps carry on where the last ones were.</summary>
    public void Play(string name, float fade, bool keepStep = false)
    {
        var clip = _model.Clips[name];
        if (clip == _now) return;
        (_before, _phaseBefore) = (_now, _phase);
        _phase = keepStep && _before.Speed > 0 ? _phase : keepStep || !clip.Loops || name is "Eat" or "Fly" ? 0 : Between(0, 0.99f);
        (_now, _shows, _fade) = (clip, fade > 0 ? 0 : 1, Math.Max(fade, 0.01f));
    }

    /// <summary>Holds one moment of one movement, for pictures.</summary>
    public void Pose(string name, float phase, Vector3 at, float heading)
    {
        (_now, _phase, _shows, Position, _heading, _pitch, _roll) = (_model.Clips[name], phase, 1, at, heading, 0, 0);
    }

    /// <summary>What the graphics card needs: 12 numbers for the place, 4 for the movement.</summary>
    public void Write(Span<float> to)
    {
        var turn = Basis.FromEuler(new Vector3(-_pitch, _heading, _roll), EulerOrder.Yxz).Scaled(Vector3.One * Scale);
        for (int r = 0; r < 3; r++) (to[r * 4], to[r * 4 + 1], to[r * 4 + 2], to[r * 4 + 3]) = (turn.Column0[r], turn.Column1[r], turn.Column2[r], Position[r]);
        (to[12], to[13], to[14], to[15]) = (_phase, _phaseBefore, _now.Index + 16 * _before.Index + 256 * (15 - (int)MathF.Round(15 * MathF.Sqrt(Math.Clamp(Shade, 0, 1)))), _tint + _shows * 0.999f);
    }

    /// <summary>Moves somebody out of its body, which is a rounded box along its heading.</summary>
    public Vector3 PushOut(Vector3 feet, float shoulder)
    {
        if (Airborne || State is Mood.Roosting or Mood.Swimming or Mood.Leaping || Room < 0.2f || Math.Abs(feet.Y - Position.Y) > 2) return feet;
        var f = Forward;
        float along = Math.Clamp((feet.X - Position.X) * f.X + (feet.Z - Position.Z) * f.Y, -(_half - Room), _half - Room);
        var away = new Vector2(feet.X, feet.Z) - Flat - f * along;
        float gap = away.Length(), need = Room + shoulder;
        if (gap >= need || gap < 0.001f) return feet;
        away *= need / gap - 1;
        return feet + new Vector3(away.X, 0, away.Y);
    }

    private float Between(float from, float to) => from + (to - from) * _dice.NextSingle();
}
