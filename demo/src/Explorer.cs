using Godot;

namespace BadVeggies.World;

/// <summary>The camera: walk on the ground, fly over it, or let it glide by itself.</summary>
public sealed partial class Explorer : Camera3D
{
    private const float EyeHeight = 1.75f, WalkSpeed = 4.2f, Gravity = 18;
    private readonly Island _island;
    private readonly Settlement _village;
    private Vector3 _velocity;
    private float _flySpeed = 40, _bob, _glide, _shake;

    public Explorer(Island island, Settlement village)
    {
        (_island, _village) = (island, village);
        Near = 0.08f; Far = 24000; Fov = 65;
        RotationOrder = EulerOrder.Yxz;
    }

    public bool Flying { get; set; }
    public bool Gliding { get; set; }
    /// <summary>Metres between the camera and whatever is below it.</summary>
    public float Altitude => Position.Y - Floor;
    private float Floor => Math.Max(_island.HeightAt(Position.X, Position.Z), Island.SeaLevel - 0.9f);

    public void Place(Vector3 position, float yaw, float pitch)
    {
        Position = position;
        RotationDegrees = new Vector3(pitch, yaw, 0);
        _velocity = Vector3.Zero;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var r = RotationDegrees;
            RotationDegrees = new Vector3(Math.Clamp(r.X - motion.Relative.Y * 0.1f, -89, 89), r.Y - motion.Relative.X * 0.1f, 0);
            Gliding = false;
        }
        else if (e is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.Left) Input.MouseMode = Input.MouseModeEnum.Captured;
            else if (button.ButtonIndex == MouseButton.WheelUp) _flySpeed = Math.Min(_flySpeed * 1.2f, 600);
            else if (button.ButtonIndex == MouseButton.WheelDown) _flySpeed = Math.Max(_flySpeed / 1.2f, 3);
        }
    }

    /// <param name="strength">Metres.</param>
    public void Shake(float strength) => _shake = Math.Max(_shake, strength);

    public void Move(float delta)
    {
        _shake *= MathF.Exp(-6 * delta);
        HOffset = MathF.Sin(Time.GetTicksMsec() * 0.047f) * _shake;
        if (Gliding) { Glide(delta); return; }
        var wish = new Vector3(Axis(Key.D, Key.A), 0, Axis(Key.S, Key.W));
        bool fast = Input.IsPhysicalKeyPressed(Key.Shift);
        if (Flying)
        {
            var direction = Basis * wish + Vector3.Up * Axis(Key.E, Key.Q);
            _velocity = _velocity.Lerp(direction.LimitLength() * _flySpeed * (fast ? 4 : 1) * (Position.Y < 0 ? 0.15f : 1), 1 - MathF.Exp(-6 * delta));
            Position += _velocity * delta;
            Position = Position with { Y = Math.Max(Position.Y, _island.HeightAt(Position.X, Position.Z) + 0.5f) };
            return;
        }
        var flat = (new Basis(Vector3.Up, Rotation.Y) * wish).LimitLength() * WalkSpeed * (fast ? 2.4f : 1);
        bool grounded = Altitude <= EyeHeight + 0.05f;
        var ground = new Vector3(_velocity.X, 0, _velocity.Z).Lerp(flat, 1 - MathF.Exp(-(grounded ? 10 : 2) * delta));
        float fall = _velocity.Y - Gravity * delta;
        if (grounded) fall = Input.IsPhysicalKeyPressed(Key.Space) ? 6.5f : Math.Max(fall, 0);
        var next = _village.KeepOut(Position + ground * delta);
        // Wade in up to the chest, no further.
        if (_island.HeightAt(next.X, next.Z) < -1.1f && _island.HeightAt(next.X, next.Z) < _island.HeightAt(Position.X, Position.Z)) { next = Position; ground = Vector3.Zero; }
        Position = next with { Y = Position.Y + fall * delta };
        _velocity = ground with { Y = fall };
        float stand = Floor + EyeHeight;
        if (Position.Y < stand || grounded && fall <= 0) Position = Position with { Y = Mathf.Lerp(Math.Max(Position.Y, stand - 0.4f), stand, 1 - MathF.Exp(-18 * delta)) };
        _bob += ground.Length() * delta;
        VOffset = grounded ? MathF.Sin(_bob * 3.4f) * 0.025f * Math.Min(ground.Length() / WalkSpeed, 1.5f) : 0;
        VOffset += MathF.Sin(Time.GetTicksMsec() * 0.061f) * _shake;
    }

    /// <summary>Drifts forward in a slow curve, keeping its distance from the ground ahead.</summary>
    private void Glide(float delta)
    {
        _glide += delta;
        var ahead = -Basis.Z with { Y = 0 };
        float highest = 0;
        for (int i = 0; i <= 6; i++) { var p = Position + ahead.Normalized() * i * 45; highest = Math.Max(highest, _island.HeightAt(p.X, p.Z)); }
        bool leaving = new Vector2(Position.X, Position.Z) is var here && here.Length() > 2900 && here.Dot(new Vector2(ahead.X, ahead.Z)) > 0;
        float turn = leaving ? 14 : MathF.Sin(_glide * 0.11f) * 5;
        var r = RotationDegrees;
        RotationDegrees = new Vector3(Mathf.Lerp(r.X, -9, delta * 0.5f), r.Y + turn * delta, 0);
        Position += ahead.Normalized() * 22 * delta;
        float climb = Math.Clamp((highest + 38 - Position.Y) * 0.55f, -14, 40);
        Position += Vector3.Up * climb * delta;
        Position = Position with { Y = Math.Max(Position.Y, Floor + 6) };
    }

    private static float Axis(Key positive, Key negative) => (Input.IsPhysicalKeyPressed(positive) ? 1 : 0) - (Input.IsPhysicalKeyPressed(negative) ? 1 : 0);
}
