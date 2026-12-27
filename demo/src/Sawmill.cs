using Godot;

namespace BadVeggies.World;

/// <summary>
/// The saw bench on the green: a log goes onto it with E, and as long as the left button is held the whipsaw goes up and down and
/// along the log. Every time it gets to the end a plank comes off and slides onto a stack beside the bench. One stack for each wood.
/// </summary>
public sealed partial class Sawmill : Node3D
{
    private const float Top = 0.74f, Reach = 3.1f, CutTime = 1.5f, Stroke = 9.5f;
    /// <summary>Metres along the log, up and across.</summary>
    private static readonly Vector3 Board = new(2.2f, 0.035f, 0.2f);

    /// <summary>What lies on the bench.</summary>
    private sealed record Blank(Standing Plant, int Number)
    {
        public TreePiece Piece => Plant.Species.Chopped!.Logs[Number];
        public float Scale => Plant.Transform.Basis.Scale.Y;
        public float Length => Piece.Length * Scale;
        public float Radius => Piece.Radius * Scale;
        /// <summary>The first cut only takes the bark off, and so does the last plank's far side.</summary>
        public int Planks => Math.Clamp(Mathf.RoundToInt(Radius / 0.03f), 2, 16);
        /// <summary>Where a cut goes, from the middle outwards.</summary>
        public float At(int cut) => Mathf.Lerp(Radius * 0.88f, -Radius * 0.88f, cut / (float)Planks);
    }

    private readonly Lumber _lumber;
    private readonly Belongings _belongings;
    private readonly Explorer _explorer;
    private readonly MeshInstance3D _log = new() { Visible = false };
    private readonly Node3D _saw = new();
    private static readonly Shader Timber = GD.Load<Shader>("res://shaders/timber.gdshader");
    private readonly Dictionary<Wood, (Material Fresh, Mesh Plank)> _looks = [];
    private Blank? _blank;
    private int _cuts;
    private float _along, _phase;
    private bool _held, _near;

    public string Hint { get; private set; } = "";
    /// <summary>Somebody is at the bench with a log on it, so the left button belongs to the saw.</summary>
    public bool Busy => _near && _blank != null && _lumber.Carried == null;
    public Vector3 Middle => GlobalTransform * new Vector3(0, Top, 0);
    /// <summary>How bare the ground is, 0 to 1: nothing grows where people drag logs about.</summary>
    public static float Trodden(float x, float z)
    {
        var p = Settlement.SawBench.AffineInverse() * new Vector3(x, 0, z);
        // From where the sawyer stands to the second stack.
        float off = new Vector2(Math.Max(Math.Abs(p.X) - 0.8f, 0), Math.Max(Math.Abs(p.Z + 0.5f) - 1.4f, 0)).Length();
        return 1 - Mathf.SmoothStep(0.5f, 1.5f, off + (Noise.Random((int)(x * 2), (int)(z * 2), 5) - 0.5f) * 0.3f);
    }

    /// <summary>A good place to stand.</summary>
    public Vector3 Stance => GlobalTransform * new Vector3(0.5f, 0, 1.9f);

    public Sawmill(Island island, Homes homes, Lumber lumber, Belongings belongings, Explorer explorer)
    {
        (_lumber, _belongings, _explorer) = (lumber, belongings, explorer);
        var place = Settlement.SawBench;
        // It stands on the higher of its two trestles; the legs go into the ground a little.
        Vector3 one = place * new Vector3(0.7f, 0, 0), other = place * new Vector3(-0.7f, 0, 0);
        place.Origin.Y = Math.Max(island.HeightAt(one.X, one.Z), island.HeightAt(other.X, other.Z));
        Transform = place;
        foreach (var wood in Woods.All)
        {
            var plank = new BoxMesh { Size = Board, Material = Paint(new Color(wood.Colour), new Color(wood.Grain), 0) };
            _looks[wood] = (plank.Material, plank);
            Belongings.Show(wood.Plank, plank, null, 1);
        }
        var old = Paint(new Color("#9A7B52"), new Color("#5F4526"), 0.45f);
        foreach (float x in new[] { -0.7f, 0.7f })
        {
            Beam(new Vector3(x, Top - 0.06f, 0), new Vector3(1.05f, 0.12f, 0.12f), new Vector3(0, 90, 0));
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int lean in new[] { -1, 1 }) Beam(new Vector3(x + lean * 0.11f, 0.24f, side * 0.45f), new Vector3(1.02f, 0.075f, 0.075f), new Vector3(side * -9, 0, 90 + lean * 11));
                Beam(new Vector3(x, Top + 0.04f, side * 0.49f), new Vector3(0.2f, 0.05f, 0.05f), new Vector3(0, 0, 90)); // so that nothing rolls off
            }
            Beam(new Vector3(x, 0.3f, 0), new Vector3(0.9f, 0.06f, 0.05f), new Vector3(0, 90, 0));
        }
        homes.Add(new Solids(Solids.Box(new Aabb(new Vector3(-0.95f, -0.3f, -0.5f), new Vector3(1.9f, Top + 0.35f, 1)), place, true)), place.Origin, 3);

        // The whipsaw: a long blade, wider at the top, with a grip across each end.
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.52f, 0.53f, 0.55f), Metallic = 0.4f, Roughness = 0.38f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _saw.AddChild(new MeshInstance3D { Mesh = Blade(), MaterialOverride = steel });
        foreach (var (y, wide) in new[] { (0.78f, 0.42f), (-0.74f, 0.3f) })
            _saw.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(wide, 0.04f, 0.045f), Material = old }, Position = new Vector3(0, y, 0), RotationDegrees = new Vector3(0, 90, 0) });
        AddChild(_saw);
        AddChild(_log);
        Rest();

        void Beam(Vector3 at, Vector3 size, Vector3 turn) => AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = old }, Position = at, RotationDegrees = turn, VisibilityRangeEnd = 220 });
    }

    private static ShaderMaterial Paint(Color colour, Color grain, float wear)
    {
        var paint = new ShaderMaterial { Shader = Timber };
        paint.SetShaderParameter("colour", colour);
        paint.SetShaderParameter("grain", grain);
        paint.SetShaderParameter("wear", wear);
        return paint;
    }

    /// <summary>In the plane of the cut, with teeth towards -X, the way it goes.</summary>
    private static ArrayMesh Blade()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetNormal(Vector3.Back);
        const int teeth = 36;
        const float low = -0.72f, high = 0.76f;
        for (int i = 0; i < teeth; i++)
        {
            float a = Mathf.Lerp(low, high, i / (float)teeth), b = Mathf.Lerp(low, high, (i + 1f) / teeth);
            foreach (var p in new Vector3[] { new(0, a, 0), new(0, b, 0), new(Back(b), b, 0), new(0, a, 0), new(Back(b), b, 0), new(Back(a), a, 0), new(0, a, 0), new(-0.022f, a, 0), new(0, b, 0) }) tool.AddVertex(p);
        }
        return tool.Commit();
        static float Back(float y) => Mathf.Lerp(0.09f, 0.17f, (y - low) / (high - low));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) _held = button.Pressed && Input.MouseMode == Input.MouseModeEnum.Captured;
    }

    /// <param name="able">Whether the player has nothing else to do with their hands.</param>
    public void Work(float delta, bool able)
    {
        Vector3 eye = _explorer.GlobalPosition, to = Middle - eye;
        _near = able && to.Length() < Reach && to.Normalized().Dot(-_explorer.GlobalBasis.Z) > 0.72f;
        if (!able) _held = false;
        Hint = !_near ? "" : Says();
        if (Busy && _held) Saw(delta);
        else if (_blank == null || _along == 0) Rest(); // otherwise it waits in the cut
    }

    private string Says()
    {
        if (_lumber.Carried is { } carried)
            return _blank != null ? "There is a log on the bench already" : Woods.Of(carried.Plant.Species.Name) == null ? $"{Lumber.NameOf(carried.Plant)}   this makes no planks" : "E   lay the log on the bench";
        if (_blank is not { } blank) return "The saw bench   bring a log";
        return $"{Lumber.NameOf(blank.Plant)}   {Math.Max(_cuts - 1, 0)} of {blank.Planks} planks   hold the left button to saw{(_cuts == 0 && _along == 0 ? "\nE   take it off again" : "")}";
    }

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for the bench.</returns>
    public bool Use()
    {
        if (!_near) return false;
        if (_lumber.Carried is { } log)
        {
            if (_blank != null || Woods.Of(log.Plant.Species.Name) == null) return false;
            var (plant, number) = (log.Plant, log.Number);
            _lumber.GiveUp();
            Put(plant, number);
            return true;
        }
        if (_blank is not { } blank || _cuts > 0 || _along > 0) return false;
        Clear();
        _lumber.Shoulder(blank.Plant, blank.Number);
        return true;
    }

    // ---------------------------------------------------------------- sawing

    public void Put(Standing plant, int number)
    {
        (_blank, _cuts, _along) = (new Blank(plant, number), 0, 0);
        Shape();
        Rest();
    }

    private void Clear()
    {
        (_blank, _cuts, _along, _log.Visible) = (null, 0, 0, false);
        Rest();
    }

    /// <summary>Goes on sawing for a while.</summary>
    public void Saw(float delta)
    {
        if (_blank is not { } blank) return;
        float before = _phase;
        _phase += delta * Stroke;
        _along += delta / CutTime / Math.Max(blank.Length / 2.5f, 0.6f);
        Pose(blank);
        var wood = Woods.Of(blank.Plant.Species.Name)!;
        // Dust falls with every stroke down.
        if ((int)(before / MathF.Tau) != (int)(_phase / MathF.Tau))
        {
            Bits.Burst(this, _saw.Position with { Y = Top - 0.05f }, 14, new Color(wood.Colour), 0.022f, 0.05f, Vector3.Down, 0.7f, 0.8f, 6);
            _explorer.Shake(0.006f);
            Sounds.Play(this, "saw_stroke", ToGlobal(_saw.Position), -4);
        }
        if (_along < 1) return;
        _along = 0;
        _cuts++;
        // The first cut only took off bark.
        if (_cuts > 1)
        {
            var from = GlobalTransform * new Transform3D(new Basis(Vector3.Right, MathF.PI / 2), new Vector3(0, Top + blank.Radius, (blank.At(_cuts - 2) + blank.At(_cuts - 1)) / 2));
            _belongings.Stack(Items.Get(wood.Plank), Beside(Items.Get(wood.Plank)), GlobalRotation.Y, from);
        }
        if (_cuts > blank.Planks) Clear(); else Shape();
    }

    /// <summary>The first place beside the bench that has a stack of the same planks, or none.</summary>
    private Vector3 Beside(Item plank)
    {
        for (int i = 0; ; i++)
        {
            var at = GlobalTransform * new Vector3(0, 0, -1.5f - i * 1.15f);
            if (_belongings.StackAt(at) is not { } there || there == plank || i == 9) return at;
        }
    }

    private void Pose(Blank blank)
    {
        float half = blank.Length / 2 + 0.1f;
        _saw.Position = new Vector3(Mathf.Lerp(half, -half, _along), Top + blank.Radius + 0.05f + MathF.Cos(_phase) * 0.17f, blank.At(_cuts));
        _saw.RotationDegrees = new Vector3(0, 0, -6);
    }

    /// <summary>The saw stands against the end of the bench.</summary>
    private void Rest()
    {
        _phase = 0;
        _saw.Position = new Vector3(0.93f, 0.72f, -0.2f);
        _saw.RotationDegrees = new Vector3(0, 90, 9);
        if (_blank is { } blank) _saw.Position = _saw.Position with { X = Math.Max(blank.Length / 2 + 0.12f, 0.93f) };
    }

    /// <summary>What is left of the log: its own model, cut off flat where the saw went last.</summary>
    private void Shape()
    {
        if (_blank is not { } blank) { _log.Visible = false; return; }
        // It stands along Y in its file and lies along X here.
        var lie = new Transform3D(new Basis(Vector3.Back, -MathF.PI / 2) * Basis.FromScale(Vector3.One * blank.Scale), new Vector3(0, Top + blank.Radius * 0.96f, 0));
        var arrays = blank.Piece.Mesh.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(p => lie * p).ToArray();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array().Select(n => (lie.Basis * n).Normalized()).ToArray();
        var colours = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        var uvs = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        int[] index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        float cut = _cuts == 0 ? float.PositiveInfinity : blank.At(_cuts - 1);

        var skin = new SurfaceTool();
        skin.Begin(Mesh.PrimitiveType.Triangles);
        var rim = new List<Vector3>();
        for (int i = 0; i < index.Length; i += 3)
        {
            // Walks round the triangle and keeps what is on the near side of the cut.
            var kept = new List<(Vector3 P, Vector3 N, Color C, Vector2 U)>();
            for (int k = 0; k < 3; k++)
            {
                int a = index[i + k], b = index[i + (k + 1) % 3];
                bool inA = points[a].Z <= cut, inB = points[b].Z <= cut;
                if (inA) kept.Add((points[a], normals[a], colours?[a] ?? Colors.White, uvs?[a] ?? default));
                if (inA == inB) continue;
                float t = (cut - points[a].Z) / (points[b].Z - points[a].Z);
                var on = points[a].Lerp(points[b], t);
                rim.Add(on);
                kept.Add((on, normals[a].Lerp(normals[b], t).Normalized(), (colours?[a] ?? Colors.White).Lerp(colours?[b] ?? Colors.White, t), (uvs?[a] ?? default).Lerp(uvs?[b] ?? default, t)));
            }
            for (int k = 1; k + 1 < kept.Count; k++)
                foreach (var (p, n, c, u) in new[] { kept[0], kept[k], kept[k + 1] }) { skin.SetNormal(n); skin.SetColor(c); skin.SetUV(u); skin.AddVertex(p); }
        }
        var mesh = skin.Commit();
        mesh.SurfaceSetMaterial(0, blank.Piece.Mesh.SurfaceGetMaterial(0));
        if (rim.Count > 2)
        {
            // The fresh face. A log is round enough that its rim can be sorted around the middle.
            var middle = rim.Aggregate((a, b) => a + b) / rim.Count;
            var round = rim.OrderByDescending(p => MathF.Atan2(p.Y - middle.Y, (p.X - middle.X) * 0.1f)).ToList();
            var face = new SurfaceTool();
            face.Begin(Mesh.PrimitiveType.Triangles);
            face.SetNormal(Vector3.Back);
            for (int i = 0; i < round.Count; i++) foreach (var p in new[] { middle, round[i], round[(i + 1) % round.Count] }) face.AddVertex(p);
            face.Commit(mesh);
            mesh.SurfaceSetMaterial(1, _looks[Woods.Of(blank.Plant.Species.Name)!].Fresh);
        }
        (_log.Mesh, _log.Visible) = (mesh, true);
    }

    // ---------------------------------------------------------------- saving

    public SaveGame.Sawing? Store() => _blank is { } b ? new(b.Plant.Spot.Item1, b.Plant.Spot.Item2, b.Number, _cuts, _along) : null;

    public void Restore(SaveGame.Sawing? saved, Planting planting)
    {
        if (saved == null || planting.First((saved.I, saved.J)) is not { Species.Chopped: { } parts } plant || saved.Piece >= parts.Logs.Count || Woods.Of(plant.Species.Name) == null) return;
        Put(plant, saved.Piece);
        if (saved.Cuts > _blank!.Planks) { Clear(); return; }
        (_cuts, _along) = (saved.Cuts, saved.Along);
        Shape();
        if (_along > 0) Pose(_blank);
    }
}
