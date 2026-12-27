using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>Everybody who lives in the village: puts them where they belong at this hour, lets them walk about, and draws who is near.</summary>
public sealed partial class Villagers : Node3D
{
    private sealed class Body
    {
        public required Person Who;
        public required Node3D Root;
        public required (MeshInstance3D Node, PersonModel.Part Part)[] Parts;
        public float Day = 1;
        public Vector4 Glow;
        public bool Seen;
        /// <summary>Where somebody stands who is carried along, on a boat.</summary>
        public Func<Transform3D>? Carried;
        /// <summary>Waits for work, and is nowhere.</summary>
        public bool Off, Hired;
    }

    private readonly List<Body> _bodies = [];
    private readonly Island _island;
    private readonly Homes _homes;
    private readonly Paths _paths;
    private float _hour = -1;
    private int _frame;
    private readonly Func<string, PersonModel> _read;

    public IReadOnlyList<Person> Everyone { get; }
    /// <summary>Told when a hammer lands on iron: where, and which way the smith looks.</summary>
    public Action<Vector3, Vector3>? Struck { get; set; }
    public Paths Paths => _paths;
    /// <summary>People drawn in this frame.</summary>
    public int Shown { get; private set; }
    /// <summary>For pictures: everybody stays where they are.</summary>
    public bool Frozen { get; set; }
    /// <summary>Nobody is there at all.</summary>
    public bool Away { get => !Visible; set => Visible = !value; }

    public Villagers(Island island, Settlement village, Homes homes, Footing ground)
    {
        (_island, _homes, _paths) = (island, homes, new Paths(island, village, homes, ground));
        var list = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(PersonModel.Folder + "people.json")).RootElement;
        var frames = list.GetProperty("people").EnumerateArray().ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("frame").GetString()!);
        var movements = frames.Values.Distinct().ToDictionary(f => f, f => new Movements(f, list));
        foreach (var m in movements.Values) m.Finish();
        _read = name => PersonModel.Read(name, movements[frames[name]])();
        var places = new Places(island, village, homes);
        var models = Cast.Everyone.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(role => PersonModel.Read(role.Name, movements[frames[role.Name]])).ToList();
        foreach (var (role, finish) in Cast.Everyone.Zip(models))
        {
            var model = finish();
            foreach (var doing in role.Day.SelectMany(d => d.Doings))
                if (!model.Movements.Clips.ContainsKey(doing.Clip)) throw new ArgumentException($"{role.Name} cannot {doing.Clip}: add it to people/recipe/people.json and run make-people.ps1");
            var person = new Person(model, [.. role.Day.Select(d => (d.From, d.Doings.Select(doing => places.Find(doing, model.Scale)).ToArray()))], role.Gait, _bodies.Count * 7 + 3);
            _bodies.Add(Embody(person));
        }
        Everyone = [.. _bodies.Select(b => b.Who)];
    }

    private Body Embody(Person person)
    {
        var root = new Node3D { Visible = false };
        AddChild(root);
        var parts = person.Model.Parts.Select(part =>
        {
            var node = new MeshInstance3D { Mesh = part.Mesh, CustomAabb = new Aabb(-1.4f, -0.4f, -1.4f, 2.8f, 3, 2.8f), Visible = false };
            root.AddChild(node);
            return (node, part);
        }).ToArray();
        return new Body { Who = person, Root = root, Parts = parts };
    }

    /// <summary>Somebody who isn't from the village stands on something that moves, or is told to stand elsewhere.</summary>
    /// <param name="at">Their feet, looking along +Z.</param>
    public void Aboard(string name, string clip, Func<Transform3D> at)
    {
        var body = _bodies.FirstOrDefault(b => b.Carried != null && !b.Hired && b.Who.Model.Name == name);
        if (body == null)
        {
            _bodies.Add(body = Embody(new Person(_read(name), [(0, [new Spot(at().Origin, 0, -1, new Doing("", clip, 1e6f))])], null, _bodies.Count * 7 + 3)));
            body.Who.Place(0);
        }
        body.Carried = at;
    }

    /// <summary>Somebody to work on ships. They look like people of the village, who stay where they are.</summary>
    /// <returns>Puts them somewhere, their feet at the origin and looking along +Z, or with null out of sight.</returns>
    public Action<Func<Transform3D>?> Hire(string name, string clip)
    {
        var model = _bodies.FirstOrDefault(b => b.Who.Model.Name == name)?.Who.Model ?? _read(name);
        var body = Embody(new Person(model, [(0, [new Spot(Vector3.Zero, 0, -1, new Doing("", clip, 1e6f))])], null, _bodies.Count * 7 + 3));
        (body.Off, body.Hired) = (true, true);
        body.Who.Place(0);
        _bodies.Add(body);
        return at => (body.Carried, body.Off) = (at, at == null);
    }

    public void Update(Vector3 viewer, float hour, float delta)
    {
        if (Away) return;
        _frame++;
        // Somebody turned the clock: they have been there for a while.
        float turned = Math.Abs(hour - _hour);
        if (_hour < 0 || Math.Min(turned, 24 - turned) > 0.15f) foreach (var body in _bodies) { body.Who.Place(hour); body.Seen = false; }
        _hour = hour;
        Shown = 0;
        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            if (body.Off) { body.Root.Visible = body.Seen = false; continue; }
            var who = body.Who;
            var carried = body.Carried?.Invoke();
            float away = (carried?.Origin ?? who.Position).DistanceTo(viewer);
            if (!Frozen && delta > 0)
            {
                who.Step(delta, hour, carried == null ? _paths : null, away < 200 ? Floor : p => _island.HeightAt(p.X, p.Z), viewer);
                if (who.Walks) _homes.LetThrough(who.Position);
                if (who.Grasp is { } height && away < Homes.Range + 12) _homes.Pump(who.Position, height);
                if (who.Strikes && away < 60)
                {
                    var ahead = new Vector3(MathF.Sin(who.Yaw), 0, MathF.Cos(who.Yaw));
                    Struck?.Invoke(who.Position + new Basis(Vector3.Up, who.Yaw) * Person.Blow * who.Model.Scale, ahead);
                }
            }
            Draw(body, away, i, carried);
        }
    }

    public float Floor(Vector3 feet) => Math.Max(_island.HeightAt(feet.X, feet.Z), _homes.Floor(feet + Vector3.Up * 0.1f));

    private void Draw(Body body, float away, int number, Transform3D? carried)
    {
        var who = body.Who;
        bool seen = away < PersonModel.Range;
        if (seen && (!body.Seen || (_frame + number) % 6 == 0))
        {
            var chest = (carried?.Origin ?? who.Position) + Vector3.Up * 1.1f;
            var light = _homes.LightAt(chest);
            float ease = body.Seen ? 0.35f : 1;
            body.Day = Mathf.Lerp(body.Day, light?.Day ?? 1, ease);
            var from = light == null ? Vector3.Zero : _homes.FireFrom(chest);
            body.Glow = body.Glow.Lerp(new Vector4(from.X, from.Y, from.Z, light?.Fire ?? 0), ease);
            if (light != null && away > Homes.Range + 12) seen = false; // the closed model of the house stands there now
        }
        else if (seen && body.Day < 0.5f && away > Homes.Range + 12) seen = false;
        if (body.Root.Visible != seen) body.Root.Visible = seen;
        body.Seen = seen;
        if (!seen) return;
        Shown++;
        float scale = who.Model.Scale;
        body.Root.Transform = (carried ?? new Transform3D(new Basis(Vector3.Up, who.Yaw), who.Position)) * new Transform3D(Basis.FromScale(Vector3.One * scale), Vector3.Up * who.Model.Lift);
        var (now, before, shows) = who.Moment;
        var moment = new Vector4(now, before, shows, body.Day);
        foreach (var (node, part) in body.Parts)
        {
            bool on = away >= part.From * 0.9f && away <= part.To && (!part.Held || who.Holding);
            if (node.Visible != on) node.Visible = on;
            if (!on) continue;
            node.SetInstanceShaderParameter("moment", moment);
            node.SetInstanceShaderParameter("glow", body.Glow);
        }
    }

    /// <summary>Moves somebody out of the people.</summary>
    public Vector3 PushOut(Vector3 feet)
    {
        if (Away) return feet;
        foreach (var body in _bodies)
        {
            if (body.Hired) continue;
            var off = new Vector2(feet.X - body.Who.Position.X, feet.Z - body.Who.Position.Z);
            float d = off.Length();
            if (d is >= 0.55f or < 1e-4f || Math.Abs(feet.Y - body.Who.Position.Y) > 1.5f) continue;
            off *= 0.55f / d;
            feet = new Vector3(body.Who.Position.X + off.X, feet.Y, body.Who.Position.Z + off.Y);
        }
        return feet;
    }
}
