using Godot;
using System.Collections.Concurrent;

namespace BadVeggies.World;

/// <summary>What a plant gives when it is picked, and what is left of it.</summary>
/// <param name="What">In the basket.</param>
/// <param name="Cut">Below 0: only the fruit goes. 0: the whole plant. Above: a stubble of this share of its height stays.</param>
/// <param name="Spots">Where the fruits hang, from the lowest up. One in the middle for plants that are taken whole.</param>
/// <param name="Item">What flies into the basket.</param>
/// <param name="ItemScale">Relative to the plant.</param>
/// <param name="Yield">How many one spot gives.</param>
public sealed record Harvest(string What, float Cut, IReadOnlyList<Vector3> Spots, Mesh Item, Material? ItemMaterial, float ItemScale, int Yield)
{
    /// <summary>How much one grab takes, so that nobody has to click fifty times for a tree of apples.</summary>
    public int Handful { get; } = Math.Clamp(Mathf.CeilToInt(Spots.Count / 4f), 1, 16);
    /// <summary>Grain falls in swaths.</summary>
    public bool Mown => Cut is > 0 and < 0.5f;

    private static readonly Dictionary<string, (string What, float Cut)> Known = new()
    {
        ["apple_tree"] = ("apples", -1), ["pear_tree"] = ("pears", -1), ["plum_tree"] = ("plums", -1), ["sour_cherry"] = ("cherries", -1),
        ["raspberry"] = ("raspberries", -1), ["blackberry"] = ("blackberries", -1), ["red_currant"] = ("bunches of currants", -1), ["gooseberry"] = ("gooseberries", -1),
        ["blueberry"] = ("blueberries", -1), ["elderberry"] = ("bunches of elderberries", -1), ["hawthorn"] = ("hawthorn berries", -1), ["dog_rose"] = ("rose hips", -1),
        ["grapevine"] = ("bunches of grapes", -1), ["hops"] = ("hop cones", -1), ["tomato"] = ("tomatoes", -1), ["peas"] = ("pea pods", -1), ["strawberry"] = ("strawberries", -1),
        ["pumpkin"] = ("pumpkins", -1), ["corn"] = ("corn cobs", -1),
        ["wheat"] = ("handfuls of wheat", 0.17f), ["rye"] = ("handfuls of rye", 0.14f), ["barley"] = ("handfuls of barley", 0.17f), ["sunflower"] = ("sunflowers", 0.72f),
        ["carrot"] = ("carrots", 0), ["onion"] = ("onions", 0), ["beetroot"] = ("beetroots", 0), ["sugar_beet"] = ("sugar beets", 0), ["potato"] = ("potatoes", 0),
        ["leek"] = ("leeks", 0), ["cabbage"] = ("cabbages", 0), ["red_cabbage"] = ("red cabbages", 0), ["lettuce"] = ("lettuces", 0),
    };

    public static IEnumerable<string> Plants => Known.Keys;

    /// <param name="near">The nearest level, in which BadVeggies numbered the fruit.</param>
    /// <returns>Null if there is nothing to pick.</returns>
    public static Harvest? Of(string plant, Mesh near)
    {
        if (!Known.TryGetValue(plant, out var known)) return null;
        var box = near.GetAabb();
        var spots = known.Cut >= 0 ? [new Vector3(0, box.End.Y * (known.Cut > 0 ? 0.8f : 0.4f), 0)] : Spotted(near);
        if (spots.Count == 0) throw new InvalidDataException($"{plant} has no marked fruit. Export it with --pickable yes.");
        string file = $"res://plants/{plant}_Fruit.glb";
        if (ResourceLoader.Exists(file))
        {
            var root = GD.Load<PackedScene>(file).Instantiate();
            var mesh = (root as MeshInstance3D ?? (MeshInstance3D)root.FindChildren("*", nameof(MeshInstance3D), true, false)[0]).Mesh;
            root.Free();
            return new Harvest(known.What, known.Cut, spots, mesh, null, 1, 1);
        }
        if (plant == "potato") // the plant itself has none, they are under the ground
            return new Harvest(known.What, known.Cut, spots, new SphereMesh { Radius = 0.035f, Height = 0.1f, RadialSegments = 8, Rings = 4 }, new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.45f, 0.26f), Roughness = 0.9f }, 1, 5);
        if (known.Cut > 0) return new Harvest(known.What, known.Cut, spots, Above(near, box.End.Y * known.Cut), null, 0.7f, 1);
        return new Harvest(known.What, known.Cut, spots, near, null, Math.Min(0.3f / box.End.Y, 1), 1);
    }

    /// <summary>What a cut at some height takes off, with its middle at the origin.</summary>
    private static ArrayMesh Above(Mesh mesh, float height)
    {
        var arrays = mesh.SurfaceGetArrays(0);
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int[] kept = [.. arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Chunk(3).Where(t => t.All(i => points[i].Y > height)).SelectMany(t => t)];
        var middle = kept.Aggregate(Vector3.Zero, (sum, i) => sum + points[i]) / Math.Max(kept.Length, 1);
        arrays[(int)Mesh.ArrayType.Vertex] = points.Select(p => p - middle).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = kept;
        var part = new ArrayMesh();
        part.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        part.SurfaceSetMaterial(0, mesh.SurfaceGetMaterial(0));
        return part;
    }

    /// <summary>The number of the fruit a vertex belongs to; 0 for the plant.</summary>
    public static float[] Marks(Mesh mesh)
    {
        // TEXCOORD_2 of the file. Godot keeps it in the first half of CUSTOM0.
        var arrays = mesh.SurfaceGetArrays(0);
        if (arrays[(int)Mesh.ArrayType.Custom0].VariantType != Variant.Type.PackedFloat32Array) return [];
        float[] custom = arrays[(int)Mesh.ArrayType.Custom0].AsFloat32Array();
        int count = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length, stride = custom.Length / Math.Max(count, 1);
        return stride == 0 ? [] : [.. Enumerable.Range(0, count).Select(i => custom[i * stride])];
    }

    private static List<Vector3> Spotted(Mesh mesh)
    {
        float[] marks = Marks(mesh);
        var points = mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        return [.. marks.Select((m, i) => (Mark: m, Point: points[i])).Where(v => v.Mark > 0).GroupBy(v => v.Mark).OrderBy(g => g.Key)
            .Select(g => g.Aggregate(Vector3.Zero, (sum, v) => sum + v.Point) / g.Count())];
    }
}

/// <summary>What has been picked so far, by where the plant stands. Shared by everything that draws plants, on any thread.</summary>
public sealed class Pickings
{
    private readonly ConcurrentDictionary<(float, float), float> _shares = [];

    public bool Any => !_shares.IsEmpty;
    /// <summary>0: untouched, 1: nothing left.</summary>
    public float this[Vector3 root]
    {
        get => _shares.GetValueOrDefault((root.X, root.Z));
        set => _shares[(root.X, root.Z)] = value;
    }
    public float At(float x, float z) => _shares.GetValueOrDefault((x, z));
    public List<float> Store() => [.. _shares.OrderBy(s => s.Key).SelectMany(s => new[] { s.Key.Item1, s.Key.Item2, s.Value })];
    /// <summary>Before anything is drawn.</summary>
    public void Restore(List<float> shares) { for (int i = 0; i + 2 < shares.Count; i += 3) _shares[(shares[i], shares[i + 1])] = shares[i + 2]; }
}
