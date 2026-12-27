using Godot;

namespace BadVeggies.World;

/// <summary>
/// What somebody put down. It lies there, also in a save, until somebody walks over it, but whoever dropped it has to step away first.
/// Planks lie in stacks, and are taken with E.
/// </summary>
public sealed partial class Belongings(Pack pack, Explorer explorer) : Node3D
{
    private const float Handy = 1.3f, Away = 2.4f;
    private const int MostShown = 6, MostStacked = 48, Across = 4;
    private sealed class Pile(Item item, int count, Node3D node, float yaw) { public float Yaw => yaw; public Item Item => item; public int Count { get; set; } = count; public Node3D Node => node; public bool Fresh = true; }

    private readonly List<Pile> _piles = [];
    private static readonly Dictionary<string, (Mesh Mesh, Material? Material, float Scale)> Shapes = [];

    private Pile? _stack;
    public string Hint { get; private set; } = "";
    /// <summary>What a thing lies on: the ground, or the floor of a cave or a house.</summary>
    public Func<Vector3, float> FloorAt { get; set; } = p => p.Y;
    public int Count => _piles.Count;

    /// <summary>What an item looks like when it lies about.</summary>
    public static void Show(string id, Mesh mesh, Material? material, float scale) => Shapes[id] = (mesh, material, scale);
    /// <summary>For stacks, where one looks a little different from the next.</summary>
    public static void Show(string id, Mesh[] meshes, Material? material, float scale)
    {
        Show(id, meshes[0], material, scale);
        Kinds[id] = meshes;
    }
    private static readonly Dictionary<string, Mesh[]> Kinds = [];
    public static (Mesh Mesh, Material? Material, float Scale) Shape(string id) => Shapes.TryGetValue(id, out var shape) ? shape : (new BoxMesh { Size = Vector3.One * 0.2f }, null, 1);

    /// <summary>Puts something from the pack in front of the player.</summary>
    /// <returns>Why not, or null.</returns>
    public string? Drop(Item item, int count)
    {
        if (explorer.Flying) return "You can't put anything down while you fly.";
        if (explorer.Fleet?.Aboard != null) return "It would only roll overboard.";
        if (explorer.Swimming) return "It would only sink.";
        if (!pack.Take(new Dictionary<string, int> { [item.Id] = count })) return "You don't have that many.";
        var ahead = (-explorer.GlobalBasis.Z with { Y = 0 }).Normalized() * 0.8f;
        // Onto a pile of the same, if there is one.
        if (_piles.Find(p => p.Item == item && p.Node.Position.DistanceTo(explorer.Feet + ahead) < 1) is { } pile)
        {
            pile.Count += count;
            pile.Fresh = true;
            Fill(pile);
        }
        else Lay(item, count, explorer.Feet + ahead, explorer.Rotation.Y);
        return null;
    }

    /// <summary>Puts one more onto a stack, or begins one. It slides there from where it was.</summary>
    public void Stack(Item item, Vector3 at, float yaw, Transform3D from)
    {
        if (_piles.Find(p => p.Item == item && Flat(p.Node.Position - at) < 0.3f) is { } pile) { pile.Count++; Fill(pile); }
        else pile = Lay(item, 1, at, yaw);
        if (pile.Count > MostStacked) return;
        var node = pile.Node.GetChild<Node3D>(pile.Count - 1);
        var rest = node.Transform;
        node.GlobalTransform = from;
        var slide = node.CreateTween();
        slide.TweenProperty(node, "transform", rest, 0.55f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        slide.TweenCallback(Callable.From(() => Sounds.Play(this, "plank_drop", node.GlobalPosition, -3)));
    }

    /// <summary>What lies stacked at a place, if anything.</summary>
    public Item? StackAt(Vector3 at) => _piles.Find(p => p.Item.Stacked && Flat(p.Node.Position - at) < 0.8f)?.Item;

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>Looks for a stack in reach.</summary>
    /// <param name="able">Whether the hands are free.</param>
    public void Look(bool able)
    {
        Vector3 eye = explorer.GlobalPosition, look = -explorer.GlobalBasis.Z;
        _stack = null;
        float least = 1.1f;
        if (able)
            foreach (var pile in _piles)
            {
                if (!pile.Item.Stacked || pile.Node.Position.DistanceSquaredTo(eye) > 16) continue;
                var along = pile.Node.Basis.X * 0.9f;
                var middle = pile.Node.Position + pile.Node.Basis.Y * (pile.Node.GetChildCount() / Across * 0.02f);
                var on = Geometry3D.GetClosestPointsBetweenSegments(middle - along, middle + along, eye, eye + look * 3.2f);
                if (on[0].DistanceTo(on[1]) is var off && off < least && off < 0.6f) (least, _stack) = (off, pile);
            }
        Hint = _stack is { } s ? $"E   take {s.Item.Count(Portion(s))}{(Portion(s) < s.Count ? $" of {s.Count}" : "")}" : "";
    }

    /// <summary>As many as they can still run with, but at least one.</summary>
    private int Portion(Pile pile) => Math.Clamp((int)((Pack.Comfortable - pack.Weight) / pile.Item.Weight), 1, pile.Count);

    /// <summary>E was pressed.</summary>
    /// <returns>Whether that was meant for a stack.</returns>
    public bool Use()
    {
        if (_stack is not { } pile) return false;
        int count = Portion(pile);
        pack.Add(pile.Item.Id, count);
        pile.Count -= count;
        _stack = null;
        if (pile.Count == 0) { pile.Node.QueueFree(); _piles.Remove(pile); return true; }
        for (int i = pile.Node.GetChildCount() - 1; i >= pile.Count; i--) pile.Node.GetChild(i).Free();
        return true;
    }

    private Pile Lay(Item item, int count, Vector3 at, float yaw)
    {
        var node = new Node3D { Position = at };
        AddChild(node);
        var pile = new Pile(item, count, node, yaw);
        Settle(pile);
        _piles.Add(pile);
        Fill(pile);
        return pile;
    }

    /// <summary>Onto the ground. A stack lies along the slope.</summary>
    private void Settle(Pile pile)
    {
        var p = pile.Node.Position;
        var turn = new Basis(Vector3.Up, pile.Yaw);
        if (!pile.Item.Stacked) { pile.Node.Transform = new Transform3D(turn, p with { Y = FloorAt(p) }); return; }
        Vector3 On(Vector3 q) => q with { Y = FloorAt(q) };
        Vector3 along = On(p + turn.X) - On(p - turn.X), aside = On(p + turn.Z * 0.45f) - On(p - turn.Z * 0.45f), up = aside.Cross(along).Normalized();
        along = along.Normalized();
        pile.Node.Transform = new Transform3D(new Basis(along, up, along.Cross(up)), (On(p + turn.X) + On(p - turn.X)) / 2);
    }

    private static void Fill(Pile pile)
    {
        var (mesh, material, scale) = Shape(pile.Item.Id);
        var box = mesh.GetAabb();
        if (pile.Item.Stacked)
        {
            for (int i = pile.Node.GetChildCount(); i < Math.Min(pile.Count, MostStacked); i++)
            {
                // Never quite straight.
                float a = i * 2.4f + pile.Yaw;
                var place = new Vector3(MathF.Sin(a) * 0.04f, (i / Across + 0.5f) * (box.Size.Y + 0.003f), (i % Across - (Across - 1) / 2f) * (box.Size.Z + 0.012f));
                var board = Kinds.TryGetValue(pile.Item.Id, out var kinds) ? kinds[i * 7 / 3 % kinds.Length] : mesh;
                pile.Node.AddChild(new MeshInstance3D { Mesh = board, MaterialOverride = material, VisibilityRangeEnd = 160, Transform = new Transform3D(new Basis(Vector3.Up, MathF.Sin(a * 3) * 0.012f), place) });
            }
            return;
        }
        float wide = Math.Max(box.Size.X, box.Size.Z) * scale;
        for (int i = pile.Node.GetChildCount(); i < Math.Min(pile.Count, MostShown); i++)
        {
            float a = i * 2.4f, away = i == 0 ? 0 : wide * (0.55f + 0.12f * i);
            // The lowest point on the ground, wherever the model has its middle.
            var turn = new Basis(Vector3.Up, a * 1.7f) * Basis.FromScale(Vector3.One * scale);
            pile.Node.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, VisibilityRangeEnd = 90, Layers = Cavern.Both, Transform = new Transform3D(turn, new Vector3(MathF.Cos(a) * away, -box.Position.Y * scale - 0.01f, MathF.Sin(a) * away)) });
        }
    }

    /// <summary>The ground changed under it.</summary>
    public void Reshape(Change change)
    {
        foreach (var pile in _piles) if (change.Covers(pile.Node.Position.X, pile.Node.Position.Z)) Settle(pile);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (explorer.Flying) return;
        for (int i = _piles.Count - 1; i >= 0; i--)
        {
            var pile = _piles[i];
            float away = pile.Node.Position.DistanceTo(explorer.Feet);
            if (away > Away) pile.Fresh = false;
            if (pile.Item.Stacked || pile.Fresh || away > Handy) continue;
            pack.Add(pile.Item.Id, pile.Count);
            pile.Node.QueueFree();
            _piles.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- saving

    public List<SaveGame.Dropped> Store() => [.. _piles.Select(p => new SaveGame.Dropped(p.Item.Id, p.Count, Numbers.Of(p.Node.Position), p.Yaw))];

    /// <summary>Once the ground and the caves are as they were.</summary>
    public void Restore(List<SaveGame.Dropped> all)
    {
        foreach (var saved in all) if (Items.Has(saved.What) && saved.Count > 0) Lay(Items.Get(saved.What), saved.Count, Numbers.Vector(saved.At), saved.Yaw);
    }
}
