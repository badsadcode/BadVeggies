using System.Globalization;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// Finds the spot for a piece of work. A place is written as
///   HouseA.1/Bed_1       a piece of furniture in the second house of that model, .0 may be left out; #2 after it takes the third seat
///   Haystack.4           something out in the village
///   Tavern/door          in front of a house, looking away from it
///   Tavern/@1,-2,90      a point in a house, in its own metres, and where to look
///   @655,735,90          a point on the island; 0 degrees looks along +Z, 90 along +X
///   shore@575,900        from there straight down to the water
/// </summary>
public sealed class Places(Island island, Settlement village, Homes homes)
{
    /// <summary>Metres between the feet of somebody 1.75 m tall and the edge of the thing they work at, as AvatarLab made the movements. Negative: from behind it.</summary>
    private static readonly Dictionary<string, float> Near = new()
    {
        ["hammer_heavy"] = 0.56f, ["bellows_pump"] = 0.47f, ["bar_idle"] = -0.25f, ["bar_polish"] = -0.18f, ["draw_well"] = 0.28f, ["pitch_hay"] = 1.02f, ["muck_out"] = 0.9f, ["rake_hay"] = 1.3f,
        ["warm_hands"] = 0.36f, ["sermon"] = -0.35f, ["bless"] = -0.35f, ["pray"] = 0.55f, ["spin_wool"] = 0.3f,
    };

    private readonly List<(string Model, Interior Inside, Transform3D At)> _houses = [.. homes.All];

    public Spot Find(Doing doing, float scale)
    {
        string place = doing.Place;
        int slash = place.IndexOf('/');
        if (slash >= 0)
        {
            var (model, copy) = Split(place[..slash]);
            int house = Enumerable.Range(0, _houses.Count).Where(i => _houses[i].Model == model).Skip(copy).FirstOrDefault(-1);
            if (house < 0) throw new ArgumentException($"There is no {place}");
            var (_, inside, at) = _houses[house];
            string thing = place[(slash + 1)..];
            if (thing == "door")
            {
                var step = Paths.Threshold(inside, at);
                return Outside(step.X, step.Z, at.Basis.GetEuler().Y);
            }
            if (thing[0] == '@')
            {
                float[] n = Numbers(thing[1..]);
                return new Spot(at * new Vector3(n[0], inside.Rooms[0].Middle.Y, n[1]), at.Basis.GetEuler().Y + Mathf.DegToRad(n[2]), house, doing);
            }
            var (name, seat) = Seat(thing);
            if (!inside.Furniture.TryGetValue(name, out var found)) throw new ArgumentException($"There is no {place}");
            return By(found.What, at * found.At, seat, house);
        }
        if (place.StartsWith("shore@"))
        {
            float[] n = Numbers(place[6..]);
            var p = new Vector2(n[0], n[1]);
            var down = Vector2.Zero;
            for (int i = 0; i < 400 && island.HeightAt(p.X, p.Y) - island.WaterAt(p.X, p.Y) > 0.25f; i++)
            {
                var (sx, sz) = island.SlopeAt(p.X, p.Y);
                down = (down * 0.9f - new Vector2(sx, sz).Normalized() * 0.1f).Normalized();
                p += down * 0.25f;
            }
            return Outside(p.X, p.Y, MathF.Atan2(down.X, down.Y));
        }
        if (place[0] == '@') return Numbers(place[1..]) is var v ? Outside(v[0], v[1], Mathf.DegToRad(v[2])) : null!;
        var (what, use) = Seat(place);
        var (kind, number) = Split(what);
        return By(village.About(kind, number), village.Objects[kind][number], use, -1);

        Spot Outside(float x, float z, float yaw) => new(new Vector3(x, island.HeightAt(x, z), z), yaw, -1, doing);

        Spot By(Furnishing thing, Transform3D at, int seat, int house)
        {
            float turn = at.Basis.GetEuler().Y;
            bool lies = doing.Clip.StartsWith("sleep") && doing.Clip != "sleep_sitting";
            if ((lies || doing.Clip.Contains("sit") || seat >= 0) && thing.Uses.Where(u => u.Kind == (lies ? "sleep" : "sit")).ElementAtOrDefault(Math.Max(seat, 0)) is { Kind: not null } u)
            {
                // The movements know seats and beds of a certain height; somebody small needs a lift.
                float knows = 0.45f * scale;
                return new Spot(at * new Vector3(u.At.X, lies ? u.At.Y : u.At.Y - knows, u.At.Z - (lies ? 0.14f : 0)), turn + MathF.Atan2(u.Facing.X, u.Facing.Z), house, doing);
            }
            // The bar has its kegs behind it, with room for one in between.
            if (thing.Type == "bar" || doing.Clip.StartsWith("bar_")) return new Spot(at * new Vector3(0, 0, 0.34f + Near[doing.Clip] * scale), turn, house, doing);
            float near = Near.GetValueOrDefault(doing.Clip, 0.5f), side = MathF.Sign(near);
            var feet = at * new Vector3(0, 0, side * (thing.Size.Z / 2 + Math.Abs(near) * scale));
            // A priest looks over the altar at the people.
            return new Spot(house < 0 ? feet with { Y = island.HeightAt(feet.X, feet.Z) } : feet, turn + (side > 0 ? MathF.PI : 0), house, doing);
        }
    }

    private static (string, int) Split(string name) => name.IndexOf('.') is var dot and >= 0 ? (name[..dot], int.Parse(name[(dot + 1)..])) : (name, 0);
    private static (string, int) Seat(string name) => name.IndexOf('#') is var at and >= 0 ? (name[..at], int.Parse(name[(at + 1)..])) : (name, -1);
    private static float[] Numbers(string list) => [.. list.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture))];
}
