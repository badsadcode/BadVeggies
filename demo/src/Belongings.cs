using Godot;

namespace BadVeggies.World;

/// <summary>What somebody put down. It lies there, also in a save, until somebody walks over it, but whoever dropped it has to step away first.</summary>
public sealed partial class Belongings(Pack pack, Explorer explorer) : Node3D
{
    private const float Handy = 1.3f, Away = 2.4f;
    private const int MostShown = 6;
    private sealed class Pile(Item item, int count, Node3D node) { public Item Item => item; public int Count { get; set; } = count; public Node3D Node => node; public bool Fresh = true; }

    private readonly List<Pile> _piles = [];
    private static readonly Dictionary<string, (Mesh Mesh, Material? Material, float Scale)> Shapes = [];

    /// <summary>What a thing lies on: the ground, or the floor of a cave or a house.</summary>
    public Func<Vector3, float> FloorAt { get; set; } = p => p.Y;
    public int Count => _piles.Count;

    /// <summary>What an item looks like when it lies about.</summary>
    public static void Show(string id, Mesh mesh, Material? material, float scale) => Shapes[id] = (mesh, material, scale);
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

    private Pile Lay(Item item, int count, Vector3 at, float yaw)
    {
        var node = new Node3D { Position = at with { Y = FloorAt(at) }, Rotation = new Vector3(0, yaw, 0) };
        AddChild(node);
        var pile = new Pile(item, count, node);
        _piles.Add(pile);
        Fill(pile);
        return pile;
    }

    private static void Fill(Pile pile)
    {
        var (mesh, material, scale) = Shape(pile.Item.Id);
        var box = mesh.GetAabb();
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
        foreach (var pile in _piles) if (change.Covers(pile.Node.Position.X, pile.Node.Position.Z)) pile.Node.Position = pile.Node.Position with { Y = FloorAt(pile.Node.Position) };
    }

    public override void _PhysicsProcess(double delta)
    {
        if (explorer.Flying) return;
        for (int i = _piles.Count - 1; i >= 0; i--)
        {
            var pile = _piles[i];
            float away = pile.Node.Position.DistanceTo(explorer.Feet);
            if (away > Away) pile.Fresh = false;
            if (pile.Fresh || away > Handy) continue;
            pack.Add(pile.Item.Id, pile.Count);
            pile.Node.QueueFree();
            _piles.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- saving

    public List<SaveGame.Dropped> Store() => [.. _piles.Select(p => new SaveGame.Dropped(p.Item.Id, p.Count, Numbers.Of(p.Node.Position), p.Node.Rotation.Y))];

    /// <summary>Once the ground and the caves are as they were.</summary>
    public void Restore(List<SaveGame.Dropped> all)
    {
        foreach (var saved in all) if (Items.Has(saved.What) && saved.Count > 0) Lay(Items.Get(saved.What), saved.Count, Numbers.Vector(saved.At), saved.Yaw);
    }
}
