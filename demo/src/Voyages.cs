using Godot;
using SaltAndTimber;
using SaltAndTimber.Systems;

namespace BadVeggies.World;

/// <summary>
/// The living world, as far as it can be seen: its ships. The simulation knows where every group is and how many ships
/// each settlement owns; here they lie at anchor in the harbours and sail the same routes at the same time, whether
/// anybody looks or not. Nothing here changes the simulation.
/// </summary>
public sealed class Voyages
{
    /// <summary>What the world calls its ships, and the boats that stand for them.</summary>
    private static readonly Dictionary<string, string> Kinds = new() { ["longship"] = "longship", ["knarr"] = "knarr", ["cog"] = "sloop", ["smack"] = "fishing_smack" };
    private const float Bend = 60;        // metres before and after a corner in which a ship turns
    private const float Approach = 170;   // metres between the open route and the berth
    private const float InLine = 45;      // metres between ships of one group
    private const int PerHarbour = 10;
    private const float CrewSeen = 260;   // metres within which there are people on board

    /// <summary>One ship of the world. She has a way while she sails, and a berth she lies at or is bound for.</summary>
    private sealed class Vessel
    {
        public required Ship Ship;
        public required string Kind;     // as the world calls it
        public string? Group;            // who has taken her; null: she waits for the next trip
        public int Number;               // her place in the line
        public string Port = "";         // where she lies, or is bound for
        public int Berth;
        public Way? Way, Done;           // the one she is on, and the last one she finished
        public (Vector2 At, float Yaw) From;
        public float Along, Speed, Lane, Yaw;
        public bool Sinking;
        public Crew? Crew;
    }

    /// <summary>The way of a group over the sea.</summary>
    private sealed class Way
    {
        private readonly Vector2[] _points;
        private readonly float[] _until;
        public float Length => _until[^1];
        public string End { get; }

        public Way(double[] points, string end)
        {
            End = end;
            _points = [.. Enumerable.Range(0, points.Length / 2).Select(i => new Vector2((float)points[i * 2], (float)points[i * 2 + 1]))];
            _until = new float[_points.Length];
            for (int i = 1; i < _points.Length; i++) _until[i] = _until[i - 1] + _points[i].DistanceTo(_points[i - 1]);
        }

        private Vector2 Exactly(float along)
        {
            along = Math.Clamp(along, 0, Length);
            int i = Array.BinarySearch(_until, along);
            if (i < 0) i = ~i;
            if (i == 0) return _points[0];
            float leg = _until[i] - _until[i - 1];
            return leg > 0 ? _points[i - 1].Lerp(_points[i], (along - _until[i - 1]) / leg) : _points[i];
        }

        /// <summary>With the corners rounded off.</summary>
        public Vector2 At(float along)
        {
            var sum = Vector2.Zero;
            for (int i = -4; i <= 4; i++) sum += Exactly(along + i * Bend / 4);
            return sum / 9;
        }
    }

    /// <summary>People for one ship under way. They go from ship to ship, wherever somebody can see them.</summary>
    private sealed class Crew(string kind, List<(Action<Func<Transform3D>?> Stand, Transform3D On)> hands)
    {
        public string Kind { get; } = kind;
        public void Board(Ship? ship) { foreach (var (stand, on) in hands) stand(ship == null ? null : () => ship.Transform * on); }
    }

    private readonly Fleet _fleet;
    private readonly Island _island;
    private readonly WorldClock _clock;
    private readonly List<Vessel> _vessels = [];
    private readonly Dictionary<string, List<(Vector2 At, float Yaw)>> _berths = [];
    private readonly Dictionary<string, (List<string> Path, Way? Way)> _ways = [];
    private readonly HashSet<string> _lost = [];
    private readonly List<Crew> _crews = [];
    private long _step;
    private int _shown;

    public Simulation Sim { get; }
    /// <summary>Who can work on board. Without them the ships sail empty.</summary>
    public Villagers? People { get; set; }

    /// <param name="days">How long the world has been going on when the game begins.</param>
    /// <param name="saved">Goes on from there instead.</param>
    public Voyages(Fleet fleet, Island island, string seed, int days, SaveGame.FactionPart? saved = null)
    {
        (_fleet, _island) = (fleet, island);
        var (pack, world) = Realm.Load(name => Godot.FileAccess.GetFileAsString("res://factions/" + name), seed);
        Sim = saved != null ? Simulation.Load(pack, saved.State) : Simulation.Create(pack, world);
        if (saved == null) Sim.Advance(24 * days);
        Sim.On("caravan.lost", e => { if (e.Group != null) _lost.Add(e.Group); });
        _clock = new WorldClock(Sim, 24 / Sim.Rules.DayMinutes) { Carry = saved?.Minutes ?? 0 };
        foreach (var node in world.Nodes.Where(n => n.Harbour != null)) _berths[node.Id] = Berths(new Vector2((float)node.Harbour![0], (float)node.Harbour[1]));
        Muster();
        _step = Sim.State.Step;
    }

    // ---------------------------------------------------------------- harbours

    /// <summary>Places at anchor round a harbour: afloat, not far from the shore, with a clear way out.</summary>
    private List<(Vector2 At, float Yaw)> Berths(Vector2 harbour)
    {
        var model = _fleet.Models["longship"]; // the largest: whoever fits is smaller
        List<(Vector2 At, float Yaw)> found = [];
        foreach (float shore in new[] { 75f, 400 })
            for (float r = 20; r < 330 && found.Count < PerHarbour; r += 12)
                for (int i = 0, n = (int)(r * MathF.Tau / 14); i < n && found.Count < PerHarbour; i++)
                {
                    float a = i * MathF.Tau / n;
                    var at = harbour + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
                    if (_island.Shore.At(at.X, at.Y).X > shore || !Deep(at, 2.4f) || found.Any(f => f.At.DistanceTo(at) < 30)) continue;
                    bool free = true;
                    for (float t = 0; t < 1 && free; t += 8 / r) free = Deep(at.Lerp(harbour, t), 2.2f);
                    // Nobody lies in anybody's way out.
                    free = free && found.All(f => Off(f.At, at, harbour) > 13 && Off(at, f.At, harbour) > 13);
                    if (!free) continue;
                    var (sx, sz) = _island.SlopeAt(at.X, at.Y);
                    float yaw = MathF.Atan2(-sz, sx) + 0.25f * MathF.Sin(at.X * 0.7f + at.Y);
                    if (Ship.Room(model, _island, at, yaw, _fleet.Ships, 6) < -0.5f) found.Add((at, yaw));
                }
        return found;

        bool Deep(Vector2 p, float metres) => _island.HeightAt(p.X, p.Y) < -metres;
        static float Off(Vector2 p, Vector2 a, Vector2 b)
        {
            var way = b - a;
            return p.DistanceTo(a + way * Math.Clamp((p - a).Dot(way) / way.LengthSquared(), 0, 1));
        }
    }

    private (Vector2 At, float Yaw) Place(string port, int berth) => _berths[port][berth % _berths[port].Count];

    private int FreeBerth(string port)
    {
        var taken = _vessels.Where(v => v.Port == port).Select(v => v.Berth).ToHashSet();
        return Enumerable.Range(0, 99).First(i => !taken.Contains(i));
    }

    // ---------------------------------------------------------------- who sails

    private Way? WayOf(Group g)
    {
        if (_ways.TryGetValue(g.Id, out var known) && ReferenceEquals(known.Path, g.Path)) return known.Way;
        var way = Travel.Voyage(Sim, g) is { Length: >= 4 } points ? new Way(points, g.Path[^1]) : null;
        _ways[g.Id] = (g.Path, way);
        return way;
    }

    private Vessel Launch(string kind, string port, string faction)
    {
        int berth = FreeBerth(port);
        var (at, yaw) = Place(port, berth);
        var ship = _fleet.Launch(Kinds[kind], at, yaw, new Color(Sim.Faction(faction)?.Color ?? "#ffffff"));
        var vessel = new Vessel { Ship = ship, Kind = kind, Port = port, Berth = berth, Yaw = yaw, From = (at, yaw) };
        ship.Led = delta => Sail(vessel, delta);
        _vessels.Add(vessel);
        return vessel;
    }

    /// <summary>After every step of the world: the ships that it speaks of, no more and no fewer.</summary>
    private void Muster()
    {
        var groups = new Dictionary<string, Group>();
        foreach (var g in Sim.State.Groups)
        {
            if (g.Travel == null || !Kinds.ContainsKey(g.Travel) || !(g.Vehicles >= 1) || WayOf(g) == null && g.Path.Count > 1) continue;
            groups[g.Id] = g;
            var ours = _vessels.Where(v => v.Group == g.Id).OrderBy(v => v.Number).ToList();
            for (int n = ours.Count; n < (int)g.Vehicles; n++)
            {
                string port = g.Path[0];
                if (!_berths.ContainsKey(port)) break;
                bool under = Travel.Covered(Sim, g) > 0;
                var vessel = under ? null : _vessels.Find(v => v.Group == null && !v.Sinking && v.Way == null && v.Kind == g.Travel && v.Port == port);
                vessel ??= Launch(g.Travel, port, g.Faction);
                (vessel.Group, vessel.Number) = (g.Id, n);
                if (under && WayOf(g) is { } way) 
                {
                    SetSail(vessel, way);
                    vessel.Along = Goal(vessel, g, way);
                    var (at, ahead) = (At(vessel, vessel.Along), At(vessel, vessel.Along + 3));
                    if (ahead != at) vessel.Yaw = MathF.Atan2(ahead.X - at.X, ahead.Y - at.Y);
                    vessel.Ship.Put(at, vessel.Yaw);
                }
            }
        }
        foreach (string gone in _ways.Keys.Where(id => !groups.ContainsKey(id)).ToList()) _ways.Remove(gone);

        foreach (var v in _vessels.Where(v => v.Group != null && !groups.ContainsKey(v.Group)))
        {
            v.Sinking = _lost.Contains(v.Group!) && v.Way is { } way && v.Along > Approach && v.Along < way.Length - 2 * Approach;
            v.Group = null;
        }
        _lost.Clear();

        // Whoever is not on a trip lies at home.
        var idle = _vessels.Where(v => v.Group == null && !v.Sinking).ToList();
        foreach (var s in Sim.State.Settlements)
        {
            if (!_berths.ContainsKey(s.Node)) continue;
            foreach (string kind in Kinds.Keys)
            {
                int owned = (int)(s.Vehicles?.GetValueOrDefault(kind) ?? 0);
                var here = idle.Where(v => v.Port == s.Node && v.Kind == kind).Take(owned).ToList();
                foreach (var v in here) { idle.Remove(v); v.Ship.Story = $"She belongs to {Name(s.Faction)} and lies at anchor off {s.Name}."; }
                for (int i = here.Count; i < owned; i++) Launch(kind, s.Node, s.Faction).Ship.Story = $"She belongs to {Name(s.Faction)} and lies at anchor off {s.Name}.";
            }
        }
        // Nobody owns these any more. They go when nobody looks.
        foreach (var v in idle)
        {
            v.Ship.Story = "Nobody seems to own her.";
            if (v.Way == null && _fleet.Far(v.Ship)) Scrap(v);
        }
        foreach (var v in _vessels) if (v.Group != null) v.Ship.Story = Story(groups[v.Group]);
    }

    private string Name(string faction) => Text.Inside(Sim.Faction(faction)?.Name ?? "nobody");

    private string Story(Group g)
    {
        string to = Sim.Graph.Nodes[g.Path[^1]].Name, who = Name(g.Faction);
        if (Sim.Settlement(g.Returning == true ? g.From : g.To) is { } place && g.Kind != "patrol") to = place.Name;
        return g.Kind switch
        {
            "raid" => g.Returning == true ? $"A war band of {who} on the way home to {to}." : $"A war band of {who} on the way to {to}. They look busy.",
            "migrants" => $"Families of {who} on the way to a new home at {to}.",
            "patrol" when g.Travel == "smack" => $"Fishermen of {who}, out for the day.",
            "patrol" => $"{Capital(who)} are keeping an eye on their waters.",
            _ => $"Traders of {who} on the way {(g.Returning == true ? "home " : "")}to {to}{Cargo(g)}.",
        };
        static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
        string Cargo(Group g) => g.Cargo.Where(c => c.Value > 0).OrderByDescending(c => c.Value).Take(2).Select(c => Sim.Resources[c.Key].Name.ToLowerInvariant()).ToList() is { Count: > 0 } goods ? " with " + string.Join(" and ", goods) : "";
    }

    private void Scrap(Vessel v)
    {
        v.Crew?.Board(null);
        if (v.Crew != null) _crews.Add(v.Crew);
        _fleet.Scrap(v.Ship);
        _vessels.Remove(v);
    }

    // ---------------------------------------------------------------- sailing

    private void SetSail(Vessel v, Way way)
    {
        v.From = Place(v.Port, v.Berth);
        (v.Way, v.Along, v.Port) = (way, 0, way.End);
        v.Berth = -1;
        v.Berth = FreeBerth(way.End);
    }

    /// <summary>How far along a ship should be now, between two steps of the world.</summary>
    private float Goal(Vessel v, Group g, Way way)
    {
        double next = Travel.Moves(Sim, g) ? _clock.Between * WorldClock.StepMinutes / 60 * Sim.Rules.KmPerHour(Fast(v)) * 1000 : 0;
        return Math.Clamp((float)(Travel.Covered(Sim, g) + next) - v.Number * InLine, 0, way.Length);
    }

    private double Fast(Vessel v) => Travel.Def(Sim, v.Kind)!.Speed["sea"];

    private Vector2 At(Vessel v, float along)
    {
        var way = v.Way!;
        float left = way.Length - along;
        var end = along < left ? v.From.At : Place(v.Port, v.Berth).At;
        // The further from the harbour she lies, the longer she takes to join the route.
        float join = Math.Min(Math.Max(Approach, way.At(along < left ? 0 : way.Length).DistanceTo(end) * 1.8f), way.Length / 2);
        float open = Mathf.SmoothStep(0, join, Math.Min(along, left));
        var p = way.At(along);
        if (v.Lane != 0)
        {
            // Short where the route doubles back, so that she goes round from one side of it to the other.
            var ahead = (way.At(along + 30) - way.At(along - 30)) / 60;
            p += Starboard(ahead) * v.Lane * open;
        }
        return end.Lerp(p, open);
    }

    private static Vector2 Starboard(Vector2 ahead) => new(-ahead.Y, ahead.X);

    /// <summary>Moves one ship. She keeps to the time of the world, but never jumps.</summary>
    private void Sail(Vessel v, float delta)
    {
        if (delta <= 0) return;
        if (v.Sinking)
        {
            v.Speed = Mathf.MoveToward(v.Speed, 0, delta * 0.8f);
            v.Ship.Sunk += delta * 0.28f;
            v.Ship.Follow(delta, new Vector2(v.Ship.Position.X, v.Ship.Position.Z) + new Vector2(MathF.Sin(v.Yaw), MathF.Cos(v.Yaw)) * v.Speed * delta, v.Yaw, v.Speed, false);
            return;
        }
        var group = v.Group == null ? null : Sim.State.Groups.Find(g => g.Id == v.Group);
        var bound = group == null ? null : WayOf(group);
        if (v.Way == null && bound != null && bound != v.Done && Goal(v, group!, bound) > 0) SetSail(v, bound);
        if (v.Way is not { } way)
        {
            var (berth, turned) = Place(v.Port, v.Berth);
            v.Yaw = Turn(v.Yaw, turned, 0.12f * delta);
            v.Ship.Follow(delta, berth, v.Yaw, 0, false);
            return;
        }
        float goal = way == bound ? Goal(v, group!, way) : way.Length, fast = (float)Fast(v);
        var before = At(v, v.Along);
        var ahead = At(v, v.Along + 3) - before;
        float stretch = Math.Max(ahead.Length() / 3, 1); // between berth and route she covers more than the route does
        ahead = ahead.Normalized();
        float course = ahead == Vector2.Zero ? v.Yaw : MathF.Atan2(ahead.X, ahead.Y), off = Math.Abs(Mathf.AngleDifference(v.Yaw, course));
        // Late ships hurry, early ones wait. Nobody sails sideways: first she turns.
        float wanted = Math.Clamp((way == bound && Travel.Moves(Sim, group!) ? fast : 0) + (goal - v.Along) * 0.06f, 0, fast * 1.4f);
        wanted = Math.Min(wanted, 0.4f + MathF.Sqrt(0.5f * Math.Max(way.Length - v.Along, 0)));
        wanted = Math.Min(wanted, fast * 1.4f / stretch) * Math.Clamp(1.25f - off, 0.12f, 1);
        v.Speed = Mathf.MoveToward(v.Speed, wanted, delta * 0.7f);
        v.Along = Math.Min(v.Along + v.Speed * delta, way.Length);
        v.Lane = Mathf.MoveToward(v.Lane, Lane(v, way), delta * 2);
        var at = At(v, v.Along);
        v.Yaw = Turn(v.Yaw, course, (0.09f + 0.02f * v.Speed) * delta);
        v.Ship.Follow(delta, at, v.Yaw, at.DistanceTo(before) / delta, true);
        if (way.Length - v.Along < 0.3f) (v.Done, v.Way, v.Speed, v.Lane) = (way, null, 0, 0);
    }

    private static float Turn(float from, float to, float most) => from + Math.Clamp(Mathf.AngleDifference(from, to), -most, most);

    /// <summary>Metres to starboard of the route: enough for whoever comes the other way, and round other boats.</summary>
    private float Lane(Vessel v, Way way)
    {
        float usual = 14 + v.Number % 2 * 10 + (float)Fast(v), best = usual;
        var here = At(v, v.Along);
        var ahead = way.At(v.Along + 4) - way.At(v.Along - 4);
        if (ahead.LengthSquared() < 0.01f) return v.Lane;
        ahead = ahead.Normalized();
        var right = Starboard(ahead);
        foreach (var other in _fleet.Ships)
        {
            if (other.Led != null || other.Position.DistanceSquaredTo(v.Ship.Position) > 160 * 160) continue;
            var to = new Vector2(other.Position.X, other.Position.Z) - here;
            float clear = (other.Model.Beam + v.Ship.Model.Beam) / 2 + other.Model.Length * 0.4f + 5, side = to.Dot(right) + v.Lane;
            if (to.Dot(ahead) < -v.Ship.Model.Length || Math.Abs(best - side) > clear) continue;
            best = best > side ? side + clear : side - clear;
        }
        // Not where it is too shallow.
        for (int i = 0; i < 4; i++, best *= 0.6f)
        {
            var p = way.At(v.Along + 30) + right * best;
            if (_island.HeightAt(p.X, p.Y) < -v.Ship.Model.Draft - 0.8f) return best;
        }
        return 0;
    }

    // ---------------------------------------------------------------- every frame

    /// <summary>Lets the world go on. The fleet moves the ships afterwards.</summary>
    public void Update(float delta, Vector3 viewer)
    {
        if (!Held()) _clock.Tick(delta);
        if (_step != Sim.State.Step) { _step = Sim.State.Step; Muster(); }
        foreach (var v in _vessels.Where(v => v.Sinking && v.Ship.Sunk > v.Ship.Model.Length * 0.45f + 4).ToList()) Scrap(v);
        Man(viewer);
    }

    /// <summary>The two nearest ships under way have people on board.</summary>
    private void Man(Vector3 viewer)
    {
        if (People == null) return;
        var near = _vessels.Where(v => v.Way != null && !v.Sinking && v.Ship.Position.DistanceTo(viewer) < CrewSeen).OrderBy(v => v.Ship.Position.DistanceSquaredTo(viewer)).Take(2).ToList();
        foreach (var v in _vessels.Where(v => v.Crew != null && !near.Contains(v))) { v.Crew!.Board(null); _crews.Add(v.Crew); v.Crew = null; }
        foreach (var v in near.Where(v => v.Crew == null))
        {
            string kind = v.Ship.Model.Kind;
            v.Crew = _crews.Find(c => c.Kind == kind);
            if (v.Crew != null) _crews.Remove(v.Crew); else v.Crew = Hire(v.Ship.Model);
            v.Crew.Board(v.Ship);
        }
    }

    private static readonly string[] Sailors = ["sailor", "sailor2", "skipper", "merchant", "raker", "gossip2", "miller", "guest2", "hoer", "groom", "smith", "gossip", "haymaker", "watercarrier", "guest", "fisher", "shepherd", "sweeper"];
    private int _hired;

    private Crew Hire(ShipModel model)
    {
        List<(Action<Func<Transform3D>?>, Transform3D)> hands = [];
        // Whoever steers comes first.
        hands.Add((People!.Hire(Next(), Trailer.Steers(model)), new Transform3D(Basis.Identity, model.Helm.Stand)));
        foreach (var (_, clip, x, z, look) in Trailer.Crews[model.Kind])
        {
            float floor = model.Solids.Floor(new Vector3(x, 1.3f, z));
            if (float.IsFinite(floor)) hands.Add((People.Hire(Next(), clip), new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(look)), new Vector3(x, floor, z))));
        }
        return new Crew(model.Kind, hands);

        string Next() => Sailors[_hired++ % Sailors.Length];
    }

    /// <summary>The ships that are at sea now, for whoever wants to see one: one after another.</summary>
    public Ship? Next()
    {
        var out_ = _vessels.Where(v => v.Way is { } way && !v.Sinking && v.Along > Approach * 0.5f && v.Along < way.Length - Approach).ToList();
        return out_.Count == 0 ? null : out_[_shown++ % out_.Count].Ship;
    }

    // ---------------------------------------------------------------- saving

    /// <summary>Whether somebody is reading the state just now, so that it must not change.</summary>
    public Func<bool> Held { get; set; } = () => false;

    /// <summary>The state itself, not a copy: see <see cref="Held"/>.</summary>
    public SaveGame.FactionPart Store() { Sim.State.Rng = Sim.Rng.State; return new(Sim.State, _clock.Carry); }

    /// <summary>Says which ship this is, if she is one of ours.</summary>
    public SaveGame.Aboard? Name(Ship ship) => _vessels.Find(v => v.Ship == ship) is { } v ? new(v.Kind, v.Number, v.Group, v.Port) : null;
    /// <summary>The same ship again. One that lay at anchor may lie at another berth, or another like her does.</summary>
    public Ship? Find(SaveGame.Aboard name) => (_vessels.Find(v => name.Group != null && v.Group == name.Group && v.Number == name.Number) ?? _vessels.Find(v => name.Group == null && v.Group == null && v.Kind == name.Kind && v.Port == name.Port))?.Ship;

    // ---------------------------------------------------------------- for tests

    public IEnumerable<(Ship Ship, bool Under, float Late, string Kind)> Log() => _vessels.Select(v =>
        (v.Ship, v.Way != null, v.Group is { } id && Sim.State.Groups.Find(g => g.Id == id) is { } g && v.Way is { } way && WayOf(g) == way ? Goal(v, g, way) - v.Along : 0, v.Kind));
    public IReadOnlyDictionary<string, int> Room => _berths.ToDictionary(b => b.Key, b => b.Value.Count);
    public (Vector2 At, float Yaw) Anchorage(string port) => _berths[port][0];
}
