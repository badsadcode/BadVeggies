using System.Collections.Concurrent;
using Godot;

namespace BadVeggies.World;

/// <summary>Something to hang from.</summary>
/// <param name="Still">Where it is when there is no wind.</param>
/// <param name="Tree">Its spot in the planting grid, or null for a roof.</param>
public sealed record Perch(Vector3 Still, (int, int)? Tree, Vector3 Root = default, float Height = 0, float Bend = 0)
{
    /// <summary>Where it is now.</summary>
    public Vector3 At => Tree == null ? Still : Still + Wind.Push(Root, Height, Bend);
}

/// <summary>Where animals can set their feet: heights, water, slopes, and everything they would bump into.</summary>
public sealed class Footing(Island island, Settlement village, Planting planting, Landmarks landmarks)
{
    private const float Cell = 32;
    private static readonly string[] Hanging = ["ivy_trunk", "liana", "spanish_moss"];
    private readonly ConcurrentDictionary<(int, int), Task<Vector3[]>> _cells = [];
    private readonly ILookup<(int, int), Vector3> _built = Built(village).ToLookup(Key);

    public float Height(float x, float z) => island.HeightAt(x, z);
    /// <summary>Height of the water: a river's or lake's near one, the sea's elsewhere.</summary>
    public float Water(float x, float z) => island.WaterAt(x, z);
    /// <summary>Height of the bottom under water that stands this high. Where the water stands at another height, it is as good as land.</summary>
    public float Bed(float x, float z, float level) => Math.Abs(Water(x, z) - level) > 0.15f ? 9 : Height(x, z) - level;
    public bool IsFresh(float x, float z) => island.IsFresh(x, z);
    public (float X, float Z) Slope(float x, float z) => island.SlopeAt(x, z);

    /// <summary>Waits until everything around a point is known. Not for the main thread.</summary>
    public void Learn(float x, float z) => At(Key(new Vector3(x, z, 0))).Wait();

    /// <summary>Whether everything around a point is known already. Asking gets it started.</summary>
    public bool Knows(float x, float z) => At(Key(new Vector3(x, z, 0))).IsCompleted;

    /// <param name="room">Metres it needs around it.</param>
    public bool Free(Manner manner, float x, float z, float room)
    {
        float h = -island.DepthAt(x, z);
        if (h < (manner.Floats ? -9 : manner.Swims ? -4 : 0.25f)) return false;
        var (sx, sz) = island.SlopeAt(x, z);
        if (h > 0 && sx * sx + sz * sz > manner.Climbs * manner.Climbs) return false;
        float cleared = village.Cleared(x, z);
        if (manner.Tame ? cleared < 0.4f || village.Worn(x, z) > 0.9f : cleared > 0.3f) return false;
        if (cleared > 0 && village.ToWall(x, z) < room + 0.3f) return false;
        return Bump(x, z, room) == null;
    }

    /// <summary>The trunk, rock, fence or bush in the way, if any: x, z, radius.</summary>
    public Vector3? Bump(float x, float z, float room)
    {
        const float Widest = 2.5f;
        for (int cz = Mathf.FloorToInt((z - room - Widest) / Cell); cz <= Mathf.FloorToInt((z + room + Widest) / Cell); cz++)
            for (int cx = Mathf.FloorToInt((x - room - Widest) / Cell); cx <= Mathf.FloorToInt((x + room + Widest) / Cell); cx++)
            {
                if (At((cx, cz)) is not { IsCompleted: true } known) continue;
                foreach (var o in known.Result)
                    if ((o.X - x) * (o.X - x) + (o.Y - z) * (o.Y - z) < (o.Z + room) * (o.Z + room)) return o;
            }
        return null;
    }

    /// <summary>Branches to hang from, the lowest first, and the tree each belongs to.</summary>
    public List<Perch> Perches(float x, float z, float reach) =>
        [.. planting.Around(new Vector3(x, 0, z), reach).SelectMany(t => t.Species.Branches.Select(b => new Perch(t.Transform * b.At, t.Spot, t.Transform.Origin, t.Species.Height * t.Transform.Basis.Column1.Length(), b.Bend)))
            .Where(p => p.Still.Y - island.HeightAt(p.Still.X, p.Still.Z) > 2.3f).OrderBy(p => p.Still.Y - island.HeightAt(p.Still.X, p.Still.Z))];

    public bool Holds(Perch perch) => perch.Tree is not { } spot || !planting.Felled(spot);

    /// <summary>Forgets what is far away.</summary>
    public void Forget(Vector3 viewer, float beyond)
    {
        foreach (var key in _cells.Keys)
            if (new Vector2((key.Item1 + 0.5f) * Cell - viewer.X, (key.Item2 + 0.5f) * Cell - viewer.Z).Length() > beyond) _cells.TryRemove(key, out _);
    }

    private Task<Vector3[]> At((int X, int Z) key) => _cells.GetOrAdd(key, k => Task.Run(() => Look(k.Item1, k.Item2)));

    private Vector3[] Look(int cx, int cz)
    {
        var found = _built[(cx, cz)].ToList();
        foreach (var layer in new[] { Planting.Layer.Near, Planting.Layer.Giants })
            foreach (var patch in planting.Trees(cx, cz, Cell, layer)?.Patches ?? [])
            {
                if (Hanging.Contains(patch.Species.Name)) continue;
                float radius = patch.Species.Chopped is { } tree && patch.Species.Height > 2 ? tree.Radius : patch.Species.Width * 0.3f;
                var t = patch.Transforms;
                for (int i = 0; i < t.Length; i += 12)
                {
                    float scale = MathF.Sqrt(t[i + 1] * t[i + 1] + t[i + 5] * t[i + 5] + t[i + 9] * t[i + 9]);
                    found.Add(new Vector3(t[i + 3], t[i + 11], Math.Clamp(radius * scale, 0.1f, 2.5f)));
                }
            }
        foreach (var rock in landmarks.Around((cx + 0.5f) * Cell, (cz + 0.5f) * Cell, Cell * 0.75f))
            foreach (var foot in Rocks.Body(rock.Species).Foot)
                if (rock.At * new Vector3(foot.X, 0, foot.Y) is var p && Mathf.FloorToInt(p.X / Cell) == cx && Mathf.FloorToInt(p.Z / Cell) == cz)
                    found.Add(new Vector3(p.X, p.Z, Rocks.Step * 0.75f * rock.At.Basis.Column1.Length()));
        // Nobody grazes on the rock around the mouth of a cave, or falls in.
        if (planting.Mouth((cx + 0.5f) * Cell, (cz + 0.5f) * Cell, Cell))
            for (float x = 0.5f; x < Cell; x++)
                for (float z = 0.5f; z < Cell; z++)
                    if (planting.Mouth(cx * Cell + x, cz * Cell + z, 3)) found.Add(new Vector3(cx * Cell + x, cz * Cell + z, 0.8f));
        return [.. found];
    }

    /// <summary>Fences are rows of overlapping circles.</summary>
    private static IEnumerable<Vector3> Built(Settlement village)
    {
        foreach (var (model, places) in village.Objects)
        {
            float radius = model switch { "SawBench" => 2.4f, "Haystack" => 1.4f, "Cart" => 1.6f, "Trough" or "TavernTable" => 1, "Bench" or "Shrine" or "Anvil" => 0.6f, "Well" => 1.2f, "Barrel" => 0.45f, "Grave" => 0.6f, "PostRail" or "PostPicket" => 0.2f, _ => 0 };
            bool fence = model is "FenceRail" or "FencePicket" or "GatePicket";
            if (radius == 0 && !fence) continue;
            foreach (var at in places)
            {
                if (!fence) { yield return new Vector3(at.Origin.X, at.Origin.Z, radius); continue; }
                for (int i = -3; i <= 3; i++) // along its own X axis, about two metres
                {
                    var p = at * new Vector3(i * 0.36f, 0, 0);
                    yield return new Vector3(p.X, p.Z, 0.22f);
                }
            }
        }
    }

    private static (int, int) Key(Vector3 circle) => (Mathf.FloorToInt(circle.X / Cell), Mathf.FloorToInt(circle.Y / Cell));
}
