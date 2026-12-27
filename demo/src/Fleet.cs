using Godot;

namespace BadVeggies.World;

/// <summary>All the boats: where they lie, who is on board, and the keys at the helm.</summary>
public sealed partial class Fleet : Node3D
{
    /// <summary>Boats, and a place on land close to where each should lie.</summary>
    private static readonly (string Kind, float X, float Z)[] Berths =
    [
        ("rowboat", 575, 905), ("sailing_dinghy", 600, 915), ("sloop", 540, 900), ("fishing_boat", 635, 925), ("faering", 660, 950), ("fishing_smack", 690, 985),  // the village's bay
        ("dugout_canoe", -190, -20), ("log_raft", -330, 250), ("rowboat", 430, 700),                      // up the inlet
        ("longship", -60, -2650), ("faering", -110, -2650), ("knarr", 1300, -2850),                      // the north
        ("fishing_boat", 1200, 2560), ("dugout_canoe", 1330, 2600), ("sailing_dinghy", 2500, 2300),      // the reef
        ("sloop", -2700, 1100), ("rowboat", -2750, 1050), ("fishing_smack", -2900, -1100), ("log_raft", 3100, 250), ("longship", -1500, 2700),
    ];
    private const float Awake = 700; // metres from the viewer within which boats move

    private readonly Island _island;
    private readonly Explorer _explorer;
    private readonly ShaderMaterial _water;
    private readonly List<Ship> _ships = [];
    private readonly ShaderMaterial _wood;
    private readonly Dictionary<Color, ShaderMaterial> _cloths = [];
    private readonly Dictionary<string, int> _layers = [];
    private Ship? _aboard;
    private (string Door, Ship Ship)? _reach;
    private Ship? _alongside;
    private bool _atHelm, _outside;

    public IReadOnlyList<Ship> Ships => _ships;
    public IReadOnlyDictionary<string, ShipModel> Models { get; }
    /// <summary>The boat the explorer is on.</summary>
    public Ship? Aboard => _aboard;
    public bool AtHelm => _atHelm;
    public string Hint { get; private set; } = "";

    public Fleet(Island island, Explorer explorer, ShaderMaterial water)
    {
        (_island, _explorer, _water) = (island, explorer, water);
        var wood = _wood = Paint("building");
        var cloth = Paint("cloth");
        var models = Berths.Select(b => b.Kind).Distinct().ToDictionary(k => k, k => new ShipModel(k));
        Models = models;
        foreach (var (kind, x, z) in Berths)
        {
            var model = models[kind];
            if (Berth(model, x, z) is not var (at, yaw)) { GD.PushWarning($"No berth for the {kind} near {x}, {z}"); continue; }
            var ship = new Ship(model, island, at, yaw, wood, cloth);
            AddChild(ship);
            _ships.Add(ship);
        }
        foreach (var kind in models.Keys) _layers[kind] = _layers.Count;
        var insides = new Texture2DArray();
        insides.CreateFromImages([.. models.Values.Select(m => m.Inside)]);
        water.SetShaderParameter("ship_inside", insides);
    }

    private static ShaderMaterial Paint(string shader)
    {
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        paint.SetShaderParameter("atlas", GD.Load<Texture2D>(ShipModel.Folder + "badshipyard_atlas.png"));
        paint.SetShaderParameter("atlas_normal", GD.Load<Texture2D>(ShipModel.Folder + "badshipyard_atlas_normal.png"));
        paint.SetShaderParameter("shown_to", 1e6f);
        return paint;
    }

    // ---------------------------------------------------------------- ships of the living world

    /// <summary>One more ship, with sails in the colour of her owners.</summary>
    public Ship Launch(string kind, Vector2 at, float yaw, Color colour)
    {
        if (!_cloths.TryGetValue(colour, out var cloth))
        {
            _cloths[colour] = cloth = Paint("cloth");
            cloth.SetShaderParameter("dye", new Vector4(colour.R, colour.G, colour.B, 0.8f));
        }
        var ship = new Ship(Models[kind], _island, at, yaw, _wood, cloth);
        AddChild(ship);
        _ships.Add(ship);
        return ship;
    }

    public void Scrap(Ship ship)
    {
        if (_aboard == ship) Leave();
        if (_alongside == ship) _alongside = null;
        _ships.Remove(ship);
        ship.QueueFree();
    }

    /// <summary>Whether nobody would notice if she were gone.</summary>
    public bool Far(Ship ship) => ship != _aboard && (!ship.Visible || ship.Position.DistanceTo(_explorer.Position) > 900);

    /// <summary>The nearest water that is deep enough, with the boat along the shore.</summary>
    private (Vector2 At, float Yaw)? Berth(ShipModel model, float x, float z)
    {
        for (float r = 0; r < 420; r += 3)
        {
            int around = Math.Max((int)(r * MathF.Tau / 4), 1);
            for (int i = 0; i < around; i++)
            {
                float a = i * MathF.Tau / around, px = x + MathF.Cos(a) * r, pz = z + MathF.Sin(a) * r;
                if (_island.HeightAt(px, pz) is var bed && (bed > -model.Draft - 0.35f || bed < -model.Draft - 2.5f)) continue; // afloat, but near the shore
                var (sx, sz) = _island.SlopeAt(px, pz);
                float yaw = MathF.Atan2(-sz, sx);
                if (Ship.Room(model, _island, new Vector2(px, pz), yaw, _ships, 1.5f) <= -0.3f) return (new Vector2(px, pz), yaw);
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- every frame

    /// <summary>Moves the boats, and whoever stands on one with it. Comes before the explorer's own step.</summary>
    public void Update(float delta)
    {
        var feet = _explorer.Feet;
        if (!_atHelm) _aboard = _explorer.Flying ? null : _ships.FirstOrDefault(s => s.Position.DistanceTo(feet) < s.Model.Length && s.Carries(feet));
        if (_atHelm) Steer(delta);
        foreach (var ship in _ships)
        {
            bool mine = ship == _aboard;
            if (ship.Led is { } lead)
            {
                var (was, turned) = (ship.Transform, ship.Yaw);
                lead(delta);
                if (mine) _explorer.Carry(ship.Transform * was.AffineInverse(), ship.Yaw - turned);
                ship.Look(_explorer.Position);
                continue;
            }
            if (!mine)
            {
                // Nobody on board: the sails come down, and she stops.
                if (Pilot != null && Convoy.Contains(ship)) (ship.Sail, ship.Row, ship.Rudder) = Pilot(ship);
                else (ship.Sail, ship.Row, ship.Rudder, ship.Person) = (0, 0, 0, 0);
                if (ship.Position.DistanceTo(_explorer.Position) > Awake) { ship.Look(_explorer.Position); continue; }
            }
            var before = ship.Transform;
            float yaw = ship.Yaw;
            if (mine) ship.Person = _atHelm ? 0 : (before.AffineInverse() * feet).X;
            ship.Sailed(delta, _ships);
            if (mine) _explorer.Carry(ship.Transform * before.AffineInverse(), ship.Yaw - yaw);
            ship.Look(_explorer.Position);
        }
        if (_atHelm) Sit();
        Wash();
    }

    private static float Key(Key positive, Key negative = Godot.Key.None) => (Input.IsPhysicalKeyPressed(positive) ? 1 : 0) - (negative != Godot.Key.None && Input.IsPhysicalKeyPressed(negative) ? 1 : 0);

    /// <summary>Lets a tour hold the wheel instead of the keys: sail, oars, rudder.</summary>
    public Func<Ship, (float Sail, float Row, float Rudder)>? Pilot { get; set; }

    /// <summary>Boats that the pilot sails without anybody on board. For the trailer.</summary>
    public HashSet<Ship> Convoy { get; } = [];

    private void Steer(float delta)
    {
        var ship = _aboard!;
        if (Pilot != null) { (ship.Sail, ship.Row, ship.Rudder) = Pilot(ship); return; }
        float ahead = Key(Godot.Key.W, Godot.Key.S);
        ship.Rudder = Key(Godot.Key.D, Godot.Key.A);
        if (!ship.Model.Sails) { ship.Row = ahead; return; }
        bool down = ship.Sail == 0;
        ship.Sail = Math.Clamp(ship.Sail + ahead * 0.5f * delta, 0, 1);
        ship.Row = Input.IsPhysicalKeyPressed(Godot.Key.Space) ? 1 : ahead < 0 && down ? -1 : 0;
    }

    /// <summary>Puts the eye at the helm, or behind the boat.</summary>
    private void Sit()
    {
        var ship = _aboard!;
        var helm = ship.Model.Helm;
        if (!_outside)
        {
            // Small boats are steered sitting down.
            float eye = ship.Model.Length < 9 ? 1.2f : 1.68f;
            _explorer.Hold(ship.Transform * (helm.Stand + Vector3.Up * eye), Mathf.RadToDeg((ship.Transform.Basis * Vector3.Right).Y) * -0.4f * MathF.Cos(Mathf.DegToRad(_explorer.RotationDegrees.Y) - ship.Yaw - MathF.PI));
            return;
        }
        float far = ship.Model.Length * 1.15f + 4;
        var middle = ship.Position with { Y = 0 } + Vector3.Up * (1 + ship.Model.Length * 0.17f);
        var at = middle + _explorer.Basis.Z * far;
        for (int i = 0; i < 12 && at.Y < Lowest(at); i++) at.Y = Lowest(at);
        _explorer.Hold(at, 0);

        float Lowest(Vector3 p) => Math.Max(_island.HeightAt(p.X, p.Z), Swell.At(_island, p.X, p.Z)) + 0.7f;
    }

    /// <summary>Tells the water where the four nearest boats are, so that it stays out of them and foams around them.</summary>
    private void Wash()
    {
        var rows = new Vector4[12];
        var range = new Vector4[4];
        var way = new Vector4[4]; // layer or -1, speed, how much the wake bends, half the beam
        for (int i = 0; i < 4; i++) way[i] = new Vector4(-1, 0, 0, 0);
        var line = new Vector2[4]; // where the stem meets the water, and the length from there to the stern
        int n = 0;
        foreach (var ship in _ships.Where(s => s.Visible).OrderBy(s => s.Position.DistanceSquaredTo(_explorer.Position)).Take(4))
        {
            var back = ship.Transform.AffineInverse();
            for (int r = 0; r < 3; r++) rows[n * 3 + r] = new Vector4(back.Basis.Column0[r], back.Basis.Column1[r], back.Basis.Column2[r], back.Origin[r]);
            range[n] = ship.Model.InsideRange;
            line[n] = ship.Model.Waterline;
            way[n] = new Vector4(_layers[ship.Model.Kind], ship.Speed, Math.Abs(ship.Speed) > 0.5f ? ship.Turning / ship.Speed : 0, ship.Model.Beam / 2);
            n++;
        }
        _water.SetShaderParameter("ship_rows", rows);
        _water.SetShaderParameter("ship_range", range);
        _water.SetShaderParameter("ship_way", way);
        _water.SetShaderParameter("ship_line", line);
    }

    // ---------------------------------------------------------------- hands

    /// <summary>Works out what a hand could do right now.</summary>
    public void Reach()
    {
        Hint = "";
        (_reach, _alongside) = (null, null);
        if (_explorer.Flying && !_atHelm) return;
        if (_atHelm) { Hint = Log(_aboard!); return; }
        var feet = _explorer.Feet;
        var look = -_explorer.GlobalBasis.Z;
        if (_aboard is { } ship)
        {
            var back = ship.Transform.AffineInverse();
            var p = back * feet;
            float best = 1.7f;
            string what = "";
            foreach (var (control, post, open) in ship.Doors)
            {
                var to = ship.Transform * post.At - _explorer.Position;
                float d = Math.Min(p.DistanceTo(post.Stand), new Vector2(to.X, to.Z).Length() + Math.Max(Math.Abs(to.Y) - 1.7f, 0) * 2);
                if (d > 1.5f || to.Normalized().Dot(look) < 0.55f || d >= best) continue;
                (best, _reach) = (d, (control.Id, ship));
                what = $"E to {(open ? "close" : "open")} the {(control.Id == "door" ? "cabin door" : control.Id == "hatch" ? "sliding hatch" : "chest")}";
            }
            float helm = p.DistanceTo(ship.Model.Helm.Stand);
            if (_reach == null && ship.Led != null) what = ship.Story;
            else if (_reach == null && (ship.Model.Length < 7 || helm < 1.7f)) { _reach = ("", ship); what = ship.Model.Helm.Type == "oar" && !ship.Model.Sails && ship.Model.Kind != "log_raft" ? "E to row" : "E to take the helm"; }
            Hint = (what == "" ? "" : what + "\n") + "X to go ashore";
            return;
        }
        _alongside = _ships.Where(s => s.Position.DistanceTo(feet) < s.Model.Length).FirstOrDefault(s =>
        {
            var p = s.Transform.AffineInverse() * _explorer.Position;
            var near = new Vector2(Math.Clamp(p.X, -s.Model.Beam / 2, s.Model.Beam / 2), Math.Clamp(p.Z, -s.Model.Length / 2, s.Model.Length / 2));
            var to = s.Position - _explorer.Position;
            return new Vector2(p.X, p.Z).DistanceTo(near) < 1.8f && new Vector2(to.X, to.Z).Normalized().Dot(new Vector2(look.X, look.Z).Normalized()) > 0;
        });
        if (_alongside != null) Hint = $"E to climb aboard the {_alongside.Model.Name.ToLowerInvariant()}" + (_alongside.Story == "" ? "" : "\n" + _alongside.Story);
    }

    private static string Log(Ship ship)
    {
        var (angle, side) = ship.From;
        string wind = angle < 35 ? "wind from ahead" : angle > 150 ? "wind from behind" : $"wind from {(angle < 75 ? "ahead " : angle > 110 ? "behind " : "")}on the {(side > 0 ? "left" : "right")}";
        string state = $"{Math.Abs(ship.Speed) * 1.944f:0} knots{(ship.Aground ? ", touching ground or another boat: S to back off" : "")}";
        return ship.Model.Sails
            ? $"{state}   sails {ship.Sail:P0}   {wind}\nW S   sails          A D   steer{(ship.Model.Rows ? "          Space   row" : "")}          V   {"look from outside"}          E   let go"
            : $"{state}\nW S   {(ship.Model.Kind == "log_raft" ? "scull" : "row")}          A D   steer          V   look from outside          E   let go";
    }

    /// <summary>E. Returns whether there was something to do.</summary>
    public bool Use()
    {
        if (_atHelm) { LetGo(); return true; }
        if (_reach is var (door, ship))
        {
            if (door != "") ship.Toggle(door); else TakeHelm(ship);
            return true;
        }
        if (_alongside is not { } boat) return false;
        Board(boat);
        return true;
    }

    public void Board(Ship ship)
    {
        var from = ship.Transform.AffineInverse() * _explorer.Position;
        var post = ship.Model.Posts.Where(p => p.Type == "boarding").OrderBy(p => p.At.DistanceTo(from)).First();
        _explorer.Stand(ship.Transform * post.Stand);
        _aboard = ship;
    }

    public void TakeHelm(Ship ship)
    {
        (_aboard, _atHelm, ship.Manned) = (ship, true, true);
        _explorer.Face(Mathf.RadToDeg(ship.Yaw) + 180, -4);
        Sit();
    }

    public void LetGo()
    {
        if (!_atHelm || _aboard is not { } ship) return;
        (_atHelm, _outside, ship.Manned, ship.Row, ship.Rudder) = (false, false, false, 0, 0);
        _explorer.Hold(_explorer.Position, 0);
        _explorer.Stand(ship.Transform * ship.Model.Helm.Stand);
    }

    public void LookFromOutside() { if (_atHelm) _outside = !_outside; }

    /// <summary>X. Over the side, where the water is shallowest.</summary>
    public void GoAshore()
    {
        if (_aboard is not { } ship) return;
        LetGo();
        var best = ship.Position;
        float highest = float.NegativeInfinity;
        for (int i = 0; i < 32; i++)
        {
            float a = i * MathF.Tau / 32;
            var p = ship.Transform * new Vector3(MathF.Sin(a) * (ship.Model.Beam / 2 + 0.7f), 0, MathF.Cos(a) * (ship.Model.Length / 2 + 0.7f));
            if (_island.HeightAt(p.X, p.Z) is var h && h > highest) (highest, best) = (h, p);
        }
        _explorer.Stand(best with { Y = Math.Max(highest, Explorer.Afloat + Swell.At(_island, best.X, best.Z)) });
        _aboard = null;
    }

    /// <summary>When the explorer is taken somewhere else.</summary>
    public void Leave() { LetGo(); _aboard = null; }

    // ---------------------------------------------------------------- saving

    private IEnumerable<Ship> Ours => _ships.Where(s => s.Led == null);
    public List<SaveGame.Boat> Store() => [.. Ours.Select(s => new SaveGame.Boat(s.Model.Kind, s.Position.X, s.Position.Z, s.Yaw))];

    /// <summary>Puts the boats back, the first of a kind where the first of that kind was.</summary>
    public void Restore(List<SaveGame.Boat> boats)
    {
        foreach (var (ship, boat) in Ours.GroupBy(s => s.Model.Kind).SelectMany(g => g.Zip(boats.Where(b => b.Kind == g.Key)))) ship.Put(new Vector2(boat.X, boat.Z), boat.Yaw);
    }

    public SaveGame.Aboard Name(Ship ship) => new(ship.Model.Kind, Ours.Where(s => s.Model.Kind == ship.Model.Kind).ToList().IndexOf(ship), null, null);
    public Ship? Find(SaveGame.Aboard name) => Ours.Where(s => s.Model.Kind == name.Kind).ElementAtOrDefault(name.Number);

    // ---------------------------------------------------------------- walking on board

    private IEnumerable<Ship> Around(Vector3 p) => _ships.Where(s => s.Position.DistanceSquaredTo(p) < s.Model.Length * s.Model.Length);
    public float Floor(Vector3 feet) { float best = float.NegativeInfinity; foreach (var s in Around(feet)) best = Math.Max(best, s.Floor(feet)); return best; }
    public float Headroom(Vector3 from) { float best = float.PositiveInfinity; foreach (var s in Around(from)) best = Math.Min(best, s.Headroom(from)); return best; }
    public Vector3 PushOut(Vector3 feet, bool walking) { foreach (var s in Around(feet)) feet = s.PushOut(feet, walking && s == _aboard); return feet; }
}
