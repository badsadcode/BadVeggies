using Godot;

namespace BadVeggies.World;

/// <summary>The camera: walk on the ground and through houses, fly over it, or let it glide by itself.</summary>
public sealed partial class Explorer : Camera3D
{
    private const float EyeHeight = 1.75f, WalkSpeed = 4.2f, Gravity = 18;
    private readonly Island _island;
    private readonly Settlement _village;
    private readonly Homes _homes;
    private Vector3 _velocity;
    private float _flySpeed = 40, _bob, _glide, _shake, _lag; // the eye follows steps a little later than the feet

    public Explorer(Island island, Settlement village, Homes homes)
    {
        (_island, _village, _homes) = (island, village, homes);
        Near = 0.08f; Far = 24000; Fov = 65;
        RotationOrder = EulerOrder.Yxz;
    }

    public bool Flying { get; set; }
    public bool Gliding { get; set; }
    /// <summary>Moves somebody out of whoever stands in the way.</summary>
    public Func<Vector3, Vector3> Crowd { get; set; } = feet => feet;
    /// <summary>Metres between the camera and whatever is below it.</summary>
    public float Altitude => Position.Y - Floor;
    private float Floor => Math.Max(_island.HeightAt(Position.X, Position.Z), _island.WaterAt(Position.X, Position.Z) - 0.9f);

    /// <summary>Boats, once there are any.</summary>
    public Fleet? Fleet { get; set; }
    /// <summary>Rocks, once there are any.</summary>
    public Stones? Stones { get; set; }
    /// <summary>Caves, once there are any.</summary>
    public Caves? Caves { get; set; }
    /// <summary>What people built, once somebody can.</summary>
    public Furniture? Furniture { get; set; }
    /// <summary>How high the feet of a swimmer are.</summary>
    public const float Afloat = -1.45f;
    public Vector3 Feet => Position + Vector3.Up * (_lag - EyeHeight);

    /// <summary>Puts the feet somewhere.</summary>
    public void Stand(Vector3 feet) => (Position, _velocity, _lag) = (feet + Vector3.Up * EyeHeight, Vector3.Zero, 0);
    public void Face(float yaw, float pitch) => RotationDegrees = new Vector3(pitch, yaw, 0);
    /// <summary>Keeps the eye in one place while the head still turns.</summary>
    public void Hold(Vector3 eye, float roll) { (Position, _velocity, _lag, VOffset) = (eye, Vector3.Zero, 0, 0); RotationDegrees = RotationDegrees with { Z = roll }; }

    /// <summary>Takes somebody along with the boat they stand on.</summary>
    /// <param name="turned">Radians.</param>
    public void Carry(Transform3D moved, float turned)
    {
        Position += moved * Feet - Feet;
        RotationDegrees += Vector3.Up * Mathf.RadToDeg(turned);
        _velocity = new Basis(Vector3.Up, turned) * _velocity;
    }

    public void Place(Vector3 position, float yaw, float pitch)
    {
        Position = position;
        RotationDegrees = new Vector3(pitch, yaw, 0);
        _velocity = Vector3.Zero;
        _lag = 0;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var r = RotationDegrees;
            RotationDegrees = new Vector3(Math.Clamp(r.X - motion.Relative.Y * 0.1f, -89, 89), r.Y - motion.Relative.X * 0.1f, r.Z);
            Gliding = false;
        }
        else if (e is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.Left) Input.MouseMode = Input.MouseModeEnum.Captured;
            else if (!Flying) { }
            else if (button.ButtonIndex == MouseButton.WheelUp) _flySpeed = Math.Min(_flySpeed * 1.2f, 600);
            else if (button.ButtonIndex == MouseButton.WheelDown) _flySpeed = Math.Max(_flySpeed / 1.2f, 3);
        }
    }

    /// <param name="strength">Metres.</param>
    public void Shake(float strength) => _shake = Math.Max(_shake, strength);

    /// <summary>Busy with a window: the keys don't move anybody.</summary>
    public bool Held { get; set; }
    /// <summary>The share of their speed that a load leaves them.</summary>
    public float Pace { get; set; } = 1;
    /// <summary>Carries too much to run.</summary>
    public bool Laden { get; set; }

    public void Move(float delta)
    {
        _shake *= MathF.Exp(-6 * delta);
        HOffset = MathF.Sin(Time.GetTicksMsec() * 0.047f) * _shake;
        if (Gliding) { Glide(delta); return; }
        var wish = Held ? Vector3.Zero : new Vector3(Axis(Key.D, Key.A), 0, Axis(Key.S, Key.W));
        bool fast = Input.IsPhysicalKeyPressed(Key.Shift) && (Flying || !Laden);
        if (Flying)
        {
            var direction = Basis * wish + Vector3.Up * (Held ? 0 : Axis(Key.E, Key.Q));
            _velocity = _velocity.Lerp(direction.LimitLength() * _flySpeed * (fast ? 4 : 1) * (Position.Y < _island.WaterAt(Position.X, Position.Z) ? 0.15f : 1), 1 - MathF.Exp(-6 * delta));
            Position += _velocity * delta;
            if (Caves?.Under(Position) == null) Position = Position with { Y = Math.Max(Position.Y, _island.HeightAt(Position.X, Position.Z) + 0.5f) };
            _lag = 0;
            return;
        }
        Walk((new Basis(Vector3.Up, Rotation.Y) * wish).LimitLength() * WalkSpeed * Pace * (fast ? 2.4f : 1) * (Swimming ? 0.45f : 1), !Held && Input.IsPhysicalKeyPressed(Key.Space), delta);
    }

    /// <summary>Whether the feet are on something.</summary>
    public bool Grounded { get; private set; }
    public bool Swimming { get; private set; }
    private bool _leaping; // in the air by their own will

    /// <param name="flat">Where to and how fast, in the plane.</param>
    public void Walk(Vector3 flat, bool jump, float delta)
    {
        var feet = Position + Vector3.Up * (_lag - EyeHeight);
        bool under = Caves?.Under(feet) != null;
        float above = feet.Y - Standing(feet);
        // Going down steps or a slope the feet stay on them; only a real drop is a fall.
        Grounded = _velocity.Y <= 0 && above <= Solids.Knee;
        _leaping = Grounded ? jump : _leaping;
        if (Swimming)
        {
            var (cx, cz) = _island.CurrentAt(feet.X, feet.Z);
            flat += new Vector3(cx, 0, cz) * 0.8f;
        }
        var ground = new Vector3(_velocity.X, 0, _velocity.Z).Lerp(flat, 1 - MathF.Exp(-(Grounded ? 10 : 2) * delta));
        float fall = Grounded ? jump ? Swimming ? 2.5f : 6.5f : 0 : _velocity.Y - Gravity * delta;

        // In short steps, or a run would go straight through a wall.
        var move = ground * delta;
        int steps = Math.Max((int)MathF.Ceiling(move.Length() / 0.1f), 1);
        var start = feet;
        for (int i = 0; i < steps; i++)
        {
            var next = _homes.PushOut(_village.KeepOut(Crowd(feet + move / steps)));
            // Out of a pit it is a climb, not a walk.
            if (Grounded && !under && _island.Works!.At(next.X, next.Z) != 0 && _island.HeightAt(next.X, next.Z) - _island.HeightAt(feet.X, feet.Z) is var rise && new Vector2(next.X - feet.X, next.Z - feet.Z).Length() is var run && rise > run)
                next = feet.Lerp(next, run / rise);
            if (Furniture != null) next = Furniture.PushOut(next);
            if (Stones != null) next = Stones.PushOut(feet, next);
            if (Caves != null) next = Caves.Step(feet, next);
            if (Fleet != null) next = Fleet.PushOut(next, !_leaping);
            feet = next;
            if (Grounded && fall <= 0) feet.Y = Settle(feet);
        }
        if (Grounded && fall <= 0) _lag = Math.Clamp(_lag + feet.Y - start.Y, -0.45f, 0.45f);
        else
        {
            float rise = fall * delta, room = Math.Min(Math.Min(_homes.Headroom(feet + Vector3.Up * 0.5f), Math.Min(Stones?.Headroom(feet + Vector3.Up * 0.5f) ?? 99, Caves?.Headroom(feet + Vector3.Up * 0.5f) ?? 99)), Fleet?.Headroom(feet + Vector3.Up * 0.5f) ?? 99) + 0.5f - Solids.Tall;
            if (rise > room) (rise, fall) = (Math.Max(room, 0), 0);
            feet.Y += rise;
            float floor = Standing(feet);
            if (feet.Y < floor) { _lag += floor - feet.Y; (feet.Y, fall) = (floor, 0); }
        }
        // Nobody falls out of the world, whatever goes wrong down there.
        if (Caves?.Under(feet) is { } cave && feet.Y < cave.Box.Position.Y - 6) { Stand(cave.Mouth + cave.Basis.Z * 6 + Vector3.Up * 2); return; }
        Swimming = feet.Y < Water(feet) + 0.1f && feet.Y > _island.HeightAt(feet.X, feet.Z) + 0.05f;
        _lag *= MathF.Exp(-18 * delta);
        _velocity = ground with { Y = fall };
        Position = feet + Vector3.Up * (EyeHeight - _lag);
        _bob += ground.Length() * delta;
        VOffset = Grounded ? MathF.Sin(_bob * 3.4f) * 0.025f * Math.Min(ground.Length() / WalkSpeed, 1.5f) : 0;
        VOffset += MathF.Sin(Time.GetTicksMsec() * 0.061f) * _shake;

        // Stays on the floor unless that is too far down.
        float Settle(Vector3 at) => Standing(at) is var floor && at.Y - floor <= Solids.Knee ? floor : at.Y;
    }

    /// <summary>The height somebody's feet rest at: the ground, a step or a floor.</summary>
    private float Standing(Vector3 feet) => Math.Max(Math.Max(Caves?.Under(feet) != null ? float.NegativeInfinity : Math.Max(_island.HeightAt(feet.X, feet.Z), Water(feet)), Caves?.Floor(feet) ?? float.NegativeInfinity), Math.Max(Math.Max(_homes.Floor(feet), Furniture?.Floor(feet) ?? float.NegativeInfinity), Math.Max(Stones?.Floor(feet) ?? float.NegativeInfinity, Fleet?.Floor(feet) ?? float.NegativeInfinity)));
    private float Water(Vector3 feet) => Caves?.Under(feet) != null ? float.NegativeInfinity : Afloat + Swell.At(_island, feet.X, feet.Z);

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
