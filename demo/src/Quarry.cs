using Godot;

namespace BadVeggies.World;

/// <summary>
/// The fish at the end of a line, to look at. <see cref="Angling"/> decides what it does; here it comes up to the bait, swims around it,
/// takes it, is dragged along, and darts off if it gets away. It moves with the same baked movements as the fish that just live there.
/// </summary>
public sealed partial class Quarry : Node3D
{
    /// <summary>Seconds a jump takes.</summary>
    private const float Jump = 0.85f;
    private const float Comes = 5.5f, Fleeing = 2.2f, Appearing = 0.5f;

    private readonly Island _island;
    private readonly Func<string, AnimalModel> _models;
    private readonly List<MultiMeshInstance3D> _levels = [];
    private AnimalModel? _model;
    private float _scale, _length, _heading, _pitch, _roll, _phase, _pace, _clock, _shown, _left = -1, _angle, _splash, _side = 1, _leap = -1, _calm = 1.5f;
    private Vector3 _mouth;
    private bool _fights;

    /// <summary>Water flies: where, and how many metres wide.</summary>
    public Action<Vector3, float> Splashed { get; set; } = (_, _) => { };
    /// <summary>Where its mouth is while it is on the hook.</summary>
    public Vector3? Hooked => _fights && _left < 0 && _model != null ? _mouth : null;

    public Quarry(Island island, Func<string, AnimalModel> models) => (_island, _models) = (island, models);

    /// <param name="angling">What is going on, or null if the line isn't in the water.</param>
    /// <param name="bait">Where the float is.</param>
    /// <param name="angler">Who holds the rod.</param>
    public void Follow(float delta, Angling? angling, Vector3 bait, Vector3 angler)
    {
        _clock += delta;
        if (_model != null && _left < 0 && angling?.Fish == null) Flee(angler);
        if (_left < 0 && angling is { Fish: { } fish }) { if (_model == null) Appear(fish, angling, bait); Swim(delta, angling, bait, angler); }
        else if (_left >= 0) Dart(delta);
        // One that left too slowly makes room for the next.
        if (_left >= 0 && ((_left -= delta) < 0 || angling?.Fish != null)) Vanish();
        Draw(delta);
    }

    /// <summary>It is out of the water.</summary>
    public void Vanish()
    {
        foreach (var level in _levels) level.QueueFree();
        _levels.Clear();
        (_model, _left, _fights, _leap, _calm) = (null, -1, false, -1, 1.2f);
    }

    private void Appear(Fish fish, Angling angling, Vector3 bait)
    {
        _model = _models(fish.Model);
        _length = angling.Length / 100f;
        _scale = _length / _model.Box.Size.Z;
        _shown = 0;
        foreach (var level in _model.Levels)
        {
            var one = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = level.Mesh, InstanceCount = 1 };
            var node = new MultiMeshInstance3D { Multimesh = one, Layers = Cavern.Both, CustomAabb = new Aabb(Vector3.One * -6, Vector3.One * 12), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _levels.Add(node);
            AddChild(node);
        }
        _angle = Deepest(bait, Comes, GD.Randf() * MathF.Tau);
        _mouth = bait + Way(_angle) * Comes + Vector3.Down * Math.Min(angling.Depth * 0.6f, 4);
        _heading = _angle + MathF.PI;
        _mouth.Y = Level(_mouth);
    }

    /// <summary>Which way from here the water is deepest, of eight.</summary>
    private float Deepest(Vector3 from, float far, float first) =>
        Enumerable.Range(0, 8).Select(i => first + i * MathF.Tau / 8).MaxBy(a => from + Way(a) * far is var p ? Math.Min(_island.DepthAt(p.X, p.Z), 3 * _length) : 0);

    private static Vector3 Way(float heading) => new(MathF.Sin(heading), 0, MathF.Cos(heading));

    /// <summary>The same height, unless that is in the ground or in the air.</summary>
    private float Level(Vector3 at)
    {
        float half = _model!.Box.Size.Y * _scale * 0.5f, top = Swell.At(_island, at.X, at.Z) - half * 0.6f;
        return Math.Max(Math.Min(at.Y, top), Math.Min(_island.HeightAt(at.X, at.Z) + half + 0.03f, top));
    }

    private void Swim(float delta, Angling angling, Vector3 bait, Vector3 angler)
    {
        var out_ = (bait - angler) with { Y = 0 };
        float away = MathF.Atan2(out_.X, out_.Z);
        Vector3 goal;
        float speed, heading, near = 0;
        _fights = angling.Now is Angling.Stage.Bite or Angling.Stage.Fight;
        if (_fights)
        {
            // Its mouth is where the line is. Far out it goes deep, near the shore it comes up and thrashes.
            near = angling.Now == Angling.Stage.Fight ? 1 - Mathf.SmoothStep(3, 7, angling.Line) : 0;
            float deep = Math.Clamp(angling.Depth * 0.25f, 0.15f, 1) * (angling.Now == Angling.Stage.Bite ? 0.5f : Mathf.SmoothStep(3, 13, angling.Line));
            goal = bait + Vector3.Down * deep;
            bool pulls = angling.Now == Angling.Stage.Bite || angling.Runs;
            // Across the line rather than along it, now to one side and now to the other.
            if (MathF.Sin(_clock * 1.7f) is var sweep && Math.Abs(sweep) > 0.3f) _side = MathF.Sign(sweep);
            heading = away + _side * (pulls ? 1.1f : 1.9f) + MathF.Sin(_clock * 4) * 0.2f;
            (_pace, speed) = (pulls ? 2.4f : 1.3f + near, 9);
        }
        else
        {
            // Around the bait, and a nudge at it now and then.
            bool tries = angling.Now == Angling.Stage.Nibble;
            _angle += delta * (0.9f + 0.4f / Math.Max(_length, 0.3f));
            float ring = tries ? 0 : 0.35f + _length * 0.55f;
            goal = bait + Way(_angle) * ring + Vector3.Down * Math.Clamp(angling.Depth * 0.2f, 0.12f, 0.35f);
            var to = goal - _mouth;
            // Metres per second: quick from afar, or it would come too late.
            float far = new Vector2(to.X, to.Z).Length();
            speed = tries ? 7 : 2.2f;
            heading = far > 0.02f ? MathF.Atan2(to.X, to.Z) : _heading;
            _pace = tries ? 1.8f : 0.7f + Math.Min(far, 1.5f) * 0.5f;
        }
        _mouth = _mouth.Lerp(goal, 1 - MathF.Exp(-speed * delta));
        _mouth.Y = Level(_mouth);
        if (Leap(delta, angling, bait)) return;
        _heading = Mathf.LerpAngle(_heading, heading, 1 - MathF.Exp(-(_fights ? 5 : 6) * delta));
        _pitch = Mathf.Lerp(_pitch, near * 0.35f, 1 - MathF.Exp(-4 * delta));
        _roll = Mathf.Lerp(_roll, near * MathF.Sin(_clock * 13) * 0.9f, 1 - MathF.Exp(-12 * delta));
        if (near > 0.4f && (_splash -= delta) < 0)
        {
            Splashed(_mouth - Way(_heading) * _length * 0.6f, Math.Clamp(_length * 0.5f, 0.15f, 1.6f));
            _splash = 0.35f + GD.Randf() * 0.5f;
        }
    }

    /// <summary>Whatever is long enough jumps out of the water now and then to get rid of the hook.</summary>
    private bool Leap(float delta, Angling angling, Vector3 bait)
    {
        if (angling.Now != Angling.Stage.Fight || _length < 0.4f) { _leap = -1; return false; }
        if (_leap < 0)
        {
            if ((_calm -= delta) > 0 || !angling.Runs) return false;
            (_leap, _calm) = (0, 2.5f + 3 * GD.Randf());
            Splashed(_mouth, Math.Clamp(_length, 0.4f, 2.5f));
        }
        float t = (_leap += delta) / Jump;
        if (t >= 1) { _leap = -1; Splashed(_mouth, Math.Clamp(_length * 1.3f, 0.5f, 3)); return false; }
        _mouth.Y = Swell.At(_island, bait.X, bait.Z) + (0.25f + 0.55f * _length) * 4 * t * (1 - t);
        _pitch = Mathf.Lerp(_pitch, 0.9f * (1 - 2 * t), 1 - MathF.Exp(-14 * delta));
        _roll = 0.7f * MathF.Sin(t * 9);
        _pace = 3;
        return true;
    }

    private void Flee(Vector3 angler)
    {
        (_left, _fights, _pace) = (Fleeing, false, 3);
        var out_ = _mouth - angler;
        _angle = Deepest(_mouth, 5, MathF.Atan2(out_.X, out_.Z));
    }

    private void Dart(float delta)
    {
        _heading = Mathf.LerpAngle(_heading, _angle, 1 - MathF.Exp(-9 * delta));
        _mouth += (Way(_heading) * (2.5f + _length * 1.5f) + Vector3.Down * 0.9f) * delta;
        _mouth.Y = Level(_mouth);
        (_pitch, _roll) = (Mathf.Lerp(_pitch, -0.2f, 1 - MathF.Exp(-4 * delta)), Mathf.Lerp(_roll, 0, 1 - MathF.Exp(-8 * delta)));
    }

    private void Draw(float delta)
    {
        if (_model is not { } model) return;
        var clip = _pace > 1.6f ? model.Clips["Dash"] : model.Clips["Swim"];
        _phase = (_phase + delta * _pace / clip.Duration * (_pace > 1.6f ? 0.6f : 1)) % 1;
        _shown = _left >= 0 ? Math.Min(_left, Appearing) : Math.Min(_shown + delta, Appearing);
        float scale = _scale * Math.Max(_shown / Appearing, 0.01f);
        var turn = Basis.FromEuler(new Vector3(-_pitch, _heading, _roll), EulerOrder.Yxz);
        // The body hangs behind the mouth.
        var middle = model.Box.GetCenter() with { X = 0, Z = model.Box.End.Z * 0.97f };
        var at = new Transform3D(turn.Scaled(Vector3.One * scale), _mouth - turn * middle * scale);
        foreach (var level in _levels)
        {
            // The node goes along, so that it is only drawn when it can be seen.
            level.Position = at.Origin;
            level.Multimesh.SetInstanceTransform(0, new Transform3D(at.Basis, Vector3.Zero));
            level.Multimesh.SetInstanceCustomData(0, new Color(_phase, _phase, clip.Index * 17, 32.999f));
        }
    }
}
