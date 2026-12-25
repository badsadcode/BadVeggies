using Godot;

namespace BadVeggies.World;

/// <summary>Spiders on a thread. The origin is the end of the abdomen, where the silk comes out.</summary>
public sealed partial class Animal
{
    private float _line, _lineWish, _lineMost;

    /// <param name="most">Metres of thread it lets out at most.</param>
    public void Dangle(Perch perch, float most)
    {
        (State, _perch, _lineMost) = (Mood.Dangling, perch, most);
        _line = _lineWish = most * Between(0.6f, 1);
        (_speed, _pitch, _roll, _patience) = (0, 0, 0, Between(4, 20));
        Position = perch.At + Vector3.Down * _line;
        Play("Dangle", 0);
        _phase = Between(0, 1);
    }

    /// <summary>Where its thread is tied, while it hangs from one.</summary>
    public Vector3? Tied => State == Mood.Dangling ? _perch!.At : null;

    private void Hangs(float delta, in Threat threat)
    {
        if (!_ground.Holds(_perch!)) { (_perch, _patience) = (null, 0); Rest(); return; } // its tree is firewood, so it goes on foot
        if (threat.Feet.DistanceTo(Position) - 1 < Manner.Shy * threat.Loud) (_lineWish, _patience) = (0.03f, Between(5, 10));
        else if (_patience < 0) (_lineWish, _patience) = (_lineMost * Between(0.35f, 1), Between(8, 30));
        _line = Mathf.MoveToward(_line, _lineWish, (_lineWish < 0.04f ? 0.3f : 0.05f) * delta);
        Position = _perch!.At + Vector3.Down * _line; // the wind moves the branch
    }
}
