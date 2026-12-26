using Godot;

namespace BadVeggies.World;

/// <summary>
/// All animals around the viewer. Every square of the island has its own herds, the same ones each time you come by; they
/// exist while you are near. All animals of a kind and level of detail are one draw.
/// </summary>
public sealed class Wildlife : IDisposable
{
    private const float Cell = 110, Range = 460;
    private readonly Dictionary<string, AnimalModel> _models = [];
    private readonly Dictionary<string, Crowd> _crowds = [];
    private readonly Dictionary<(int, int), List<Herd>> _cells = [];
    private readonly List<Herd> _village = [];
    private readonly Footing _ground;
    private readonly Rid _scenario;
    private readonly uint _seed;
    private Vector3 _last = Vector3.Inf, _seen;
    private readonly Func<Vector3, float?> _light;
    private readonly Threads _threads;
    /// <summary>Nobody sees further than this under water.</summary>
    private const float Murk = 110;
    private float _pace, _hour = 12;

    /// <param name="stretch">Multiplies the exported switch distances.</param>
    /// <param name="lofts">Where bats may sleep in the village.</param>
    /// <param name="corners">Where spiders may hang in the houses.</param>
    /// <param name="roosts">Where bats sleep in the caves.</param>
    /// <param name="light">Share of daylight at a point in a house, null outside.</param>
    public Wildlife(Rid scenario, Footing ground, uint seed, float stretch, List<List<Vector3>> lofts, List<List<Vector3>> corners, IEnumerable<Cavern.Roost> roosts, Func<Vector3, float?> light)
    {
        _light = light;
        _threads = new Threads(scenario);
        (_scenario, _ground, _seed) = (scenario, ground, seed);
        foreach (var finish in Habitats.Everyone.AsParallel().Select(name => AnimalModel.Read(name, stretch)).ToList()) { var model = finish(); _models[model.Name] = model; }
        int n = 0;
        foreach (var (mix, x, z, radius) in Habitats.Village) _village.Add(Gather(new Troop(mix), new Vector2(x, z), radius, true, n++, -1000));
        for (int i = 0; i < lofts.Count; i += 2)
        {
            var middle = lofts[i].Aggregate((a, b) => a + b) / lofts[i].Count;
            _village.Add(Gather(new Troop(Habitats.Lofts[i / 2 % Habitats.Lofts.Length]), new Vector2(middle.X, middle.Z), 10, false, i, -2000, [.. lofts[i].Select(p => new Perch(p, null))]));
        }
        for (int i = 0; i < corners.Count; i++)
            _village.Add(Gather(new Troop(Habitats.Corners), new Vector2(corners[i][0].X, corners[i][0].Z), 4, false, i, -3000, [.. corners[i].Select(p => new Perch(p, null))]));
        foreach (var roost in roosts)
        {
            var middle = roost.Perches[0];
            var herd = Gather(new Troop(roost.Mix), new Vector2(middle.X, middle.Z), 6, false, n++, -4000, [.. roost.Perches.Select(p => new Perch(p, null))]);
            herd.Passage = roost.Passage;
            _village.Add(herd);
        }
    }

    public IReadOnlyDictionary<string, AnimalModel> Models => _models;
    public IEnumerable<Herd> Herds => _cells.Values.SelectMany(h => h).Concat(_village).Concat(Stage);
    /// <summary>Animals that somebody puts somewhere for a picture.</summary>
    public List<Herd> Stage { get; } = [];
    public IEnumerable<Animal> Animals => Herds.SelectMany(h => h.Members);
    public Footing Ground => _ground;
    /// <summary>Told when something splashes: where, how many metres across, whether it is a breath, and how whoever did it moves.</summary>
    public Action<Vector3, float, bool, Vector3>? Splashed { get; set; }
    /// <summary>Animals drawn in this frame.</summary>
    public int Shown { get; private set; }
    /// <summary>For pictures: nobody moves by themselves.</summary>
    public bool Frozen { get; set; }
    /// <summary>For pictures: nobody notices the viewer.</summary>
    public bool Unseen { get; set; }
    /// <summary>Nobody is there at all.</summary>
    public bool Away { get; set; }

    /// <param name="flying">Somebody high up isn't heard as much.</param>
    public void Update(Vector3 viewer, bool flying, float hour, float delta)
    {
        if (Away) return;
        _hour = hour;
        if (new Vector2(viewer.X - _last.X, viewer.Z - _last.Z).Length() > 12) { _last = viewer; Settle(viewer); }
        if (!Frozen && delta > 0)
        {
            float pace = new Vector2(viewer.X - _seen.X, viewer.Z - _seen.Z).Length() / delta;
            if (pace < 90) _pace = Mathf.Lerp(_pace, pace, 1 - MathF.Exp(-4 * delta)); // faster is a jump to somewhere else
            var threat = new Threat(viewer + Vector3.Down * (flying ? 0 : 1.75f) + Vector3.Up * (Unseen ? 9000 : 0), Math.Clamp(_pace / 4.2f, 0.4f, 1.8f) * (flying ? 0.6f : 1), hour);
            foreach (var herd in Herds) Step(herd, threat, viewer, delta);
            // Only bats and house spiders are indoors.
            foreach (var guest in _village.SelectMany(h => h.Members))
                if (guest.Manner.Nocturnal || guest.Manner.Dangles) guest.Shade = guest.Position.DistanceSquaredTo(viewer) < 80 * 80 ? _light(guest.Position + Vector3.Down * 0.2f) ?? 1 : 1;
        }
        _seen = viewer;
        Draw(viewer);
    }

    public static void Step(Herd herd, in Threat threat, Vector3 viewer, float delta)
    {
        if ((herd.Restless -= delta) < 0 && herd.Members.Count > 0)
        {
            herd.Restless = 30 + herd.Members[0].Position.X % 1 * 50;
            if (!herd.Members[0].Manner.Tame)
            {
                float angle = herd.Restless * 7;
                herd.Centre = herd.Home + new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * herd.Radius * 1.5f;
            }
        }
        // Far away nobody sees whether it moves every frame.
        float far = new Vector2(viewer.X - herd.Centre.X, viewer.Z - herd.Centre.Y).Length();
        if (herd.Shoal is { } shoal)
        {
            if (herd.Members.Count == 0 || far > (herd.Members[0].Manner.Sea!.Surfaces ? Range + 120 : Murk + 60)) return;
            shoal.Step(delta);
            herd.Centre = new Vector2(shoal.At.X, shoal.At.Z);
        }
        else if (far > Range + 120) return;
        foreach (var animal in herd.Members) animal.Step(delta, threat);
    }

    /// <summary>Moves somebody out of the animals.</summary>
    public Vector3 PushOut(Vector3 feet)
    {
        foreach (var herd in Herds)
        {
            if (new Vector2(feet.X - herd.Centre.X, feet.Z - herd.Centre.Y).LengthSquared() > 200 * 200) continue;
            foreach (var animal in herd.Members) feet = animal.PushOut(feet, 0.3f);
        }
        return feet;
    }

    private void Settle(Vector3 viewer)
    {
        foreach (var key in _cells.Keys.ToList()) if (Far(key) > Range + Cell) _cells.Remove(key);
        _ground.Forget(viewer, Range + 250);
        int reach = Mathf.CeilToInt(Range / Cell), cx = Mathf.FloorToInt(viewer.X / Cell), cz = Mathf.FloorToInt(viewer.Z / Cell);
        for (int z = cz - reach; z <= cz + reach; z++)
            for (int x = cx - reach; x <= cx + reach; x++)
                if (Far((x, z)) < Range && !_cells.ContainsKey((x, z))) _cells[(x, z)] = Populate(x, z);

        float Far((int X, int Z) key) => new Vector2((key.X + 0.5f) * Cell - viewer.X, (key.Z + 0.5f) * Cell - viewer.Z).Length();
    }

    /// <summary>The herds of one square.</summary>
    public List<Herd> Populate(int x, int z)
    {
        var herds = new List<Herd>();
        float Roll(uint channel) => Noise.Random(x, z, _seed + 200 + channel);
        for (uint i = 0; i < 24 && herds.Count < 2; i++)
        {
            var at = new Vector2(x + Roll(40 + i * 2), z + Roll(41 + i * 2)) * Cell;
            float h = _ground.Height(at.X, at.Y);
            float water = _ground.Water(at.X, at.Y), above = h - water;
            if (above < -2.5f || h > 520) continue;
            bool shore = above < 1;
            if (!shore && h < 4) continue; // bare beach
            if (herds.Any(o => _ground.Height(o.Home.X, o.Home.Y) - _ground.Water(o.Home.X, o.Home.Y) < 1 == shore)) continue;
            if (Roll(shore ? 1u : 2u) > (shore ? 0.55f : 0.62f)) continue;
            var biome = Biomes.At(at.X, at.Y, _seed);
            var troops = shore ? Habitats.Shore[biome] : h > Habitats.MountainsFrom ? Habitats.Mountain : Habitats.Land[biome];
            var troop = Choose(troops, Roll(shore ? 3u : 4u));
            var manner = Habitats.Of(troop.Members.First().Name, false);
            if (shore && water > 0 && troop.Mix.Contains("seagull")) continue;
            if (shore && above > 0.25f != (above < 0) && !manner.Floats && !manner.Swims) continue;
            if (!_ground.Free(manner, at.X, at.Y, 0.3f)) continue;
            var perches = manner.Nocturnal || manner.Dangles ? _ground.Perches(at.X, at.Y, manner.Dangles ? 16 : 26) : null;
            if (perches is { Count: < 3 }) continue;
            herds.Add(Gather(troop, at, troop.Mix.Contains("spider") || troop.Mix.Contains("tarantula") ? 2.5f : manner.Nature == Nature.Crawler ? 9 : 14, false, x, z, perches));
        }
        Haul(herds, x, z);
        Stock(herds, x, z);
        return herds;
    }

    /// <summary>A colony on the beach, if this square has one. Beaches are narrow, so it takes some looking.</summary>
    private void Haul(List<Herd> herds, int x, int z)
    {
        float Roll(uint channel) => Noise.Random(x, z, _seed + 500 + channel);
        if (Roll(0) > 0.35f) return;
        for (uint i = 1; i < 40; i++)
        {
            var at = new Vector2(x + Roll(i * 2), z + Roll(i * 2 + 1)) * Cell;
            if (_ground.Height(at.X, at.Y) is < 0.4f or > 1.6f || _ground.Water(at.X, at.Y) > 0 || Island.IsInlet(at.X, at.Y) || !Habitats.Beach.TryGetValue(Biomes.At(at.X, at.Y, _seed), out var troops)) continue;
            var troop = Choose(troops, Roll(1));
            if (!_ground.Free(Habitats.Of(troop.Members.First().Name, false), at.X, at.Y, 1)) continue;
            herds.Add(Gather(troop, at, 11, false, x, z + 4000));
            return;
        }
    }

    /// <summary>Who swims in one square.</summary>
    private void Stock(List<Herd> herds, int x, int z)
    {
        for (uint i = 0; i < 5; i++)
        {
            float Roll(uint channel) => Noise.Random(x, z, _seed + 400 + i * 10 + channel);
            var at = new Vector2(x + Roll(0), z + Roll(1)) * Cell;
            float depth = _ground.Water(at.X, at.Y) - _ground.Height(at.X, at.Y);
            if (depth < 0.7f || Island.IsSwamp(at.X, at.Y) || Math.Max(Math.Abs(at.X), Math.Abs(at.Y)) > Island.Width / 2 - 60) continue;
            var waters = Habitats.Waters(Biomes.At(at.X, at.Y, _seed), _ground.IsFresh(at.X, at.Y)).FirstOrDefault(w => depth >= w.Least && depth < w.Most);
            if (waters.Troops == null || Roll(2) > waters.Often) continue;
            var troop = Choose(waters.Troops, Roll(3));
            if (depth < Habitats.Of(troop.Members.First().Name, false).Sea!.Least) continue;
            herds.Add(Gather(troop, at, 0, false, x, z + 5000 * ((int)i + 1)));
        }
        // The ponds of the swamp are small and have deep spots that are smaller still.
        if (!Island.IsSwamp((x + 0.5f) * Cell, (z + 0.5f) * Cell)) return;
        for (uint i = 0; i < 120; i++)
        {
            var at = new Vector2(x + Noise.Random(x, z, _seed + 600 + i * 2), z + Noise.Random(x, z, _seed + 601 + i * 2)) * Cell;
            if (_ground.Height(at.X, at.Y) > -0.42f || !Island.IsSwamp(at.X, at.Y)) continue;
            herds.Add(Gather(Choose(Habitats.Swamp, Noise.Random(x, z, _seed + 599)), at, 0, false, x, z + 40000));
            return;
        }
    }

    private static Troop Choose(Troop[] troops, float roll)
    {
        roll *= troops.Sum(t => t.Share);
        foreach (var troop in troops) if ((roll -= troop.Share) < 0) return troop;
        return troops[^1];
    }

    /// <summary>Puts a troop somewhere.</summary>
    public Herd Gather(Troop troop, Vector2 at, float radius, bool village, int x, int z, List<Perch>? perches = null)
    {
        var herd = new Herd(at, radius) { Restless = 20 + Noise.Random(x, z, _seed + 201) * 40 };
        int seed = (int)Noise.Hash(x, z, _seed + 202);
        var dice = new Random(seed);
        foreach (var (name, least, most) in troop.Members)
        {
            var manner = Habitats.Of(name, village);
            if (manner.Sea != null) { School(herd, name, manner, dice.Next(least, most + 1), dice); continue; }
            for (int n = dice.Next(least, most + 1); n > 0; n--)
            {
                // Trunks may not be known yet; whoever ends up in one walks out of it.
                var spot = at;
                for (int i = 0; i < 12; i++)
                {
                    var there = at + new Vector2(dice.NextSingle() * 2 - 1, dice.NextSingle() * 2 - 1) * radius * 0.7f;
                    if (!_ground.Free(manner, there.X, there.Y, 0.5f)) continue;
                    spot = there;
                    break;
                }
                var animal = new Animal(_models[name], manner, _ground, herd, spot, dice.Next());
                if (perches != null)
                {
                    // Close together, but not on each other's toes.
                    float apart = animal.Model.Box.Size.Z * 0.9f;
                    var free = perches.Where(p => herd.Members.All(m => m.Perch is not { } taken || taken.Still.DistanceTo(p.Still) > apart)).ToList();
                    if (free.Count == 0) { herd.Members.Remove(animal); break; }
                    if (manner.Dangles)
                    {
                        // Out of doors down to where somebody walks by, indoors just off the ceiling.
                        var perch = free[dice.Next(free.Count)];
                        float above = perch.Still.Y - _ground.Height(perch.Still.X, perch.Still.Z);
                        animal.Dangle(perch, perch.Tree == null ? 0.25f + dice.NextSingle() * 0.4f : Math.Clamp(above - 1 - dice.NextSingle() * 0.8f, 0.3f, 5));
                        continue;
                    }
                    animal.Hang(free[Math.Min(dice.Next(3), free.Count - 1)]);
                    if (_hour is > 19 or < 5) animal.Soar();
                    continue;
                }
                if (manner.Flies && !village && dice.NextSingle() < (name == "eagle" ? 0.8f : name == "seagull" ? 0.45f : 0.1f)) animal.Soar();
            }
        }
        return herd;
    }

    /// <summary>Puts some of a kind in the water.</summary>
    private void School(Herd herd, string name, Manner manner, int count, Random dice)
    {
        var model = _models[name];
        herd.Shoal ??= new Shoal(_ground, manner.Sea!, herd.Home, model.Clips["Swim"].Speed, model.Box.Size.Z, dice.Next());
        for (int i = 0; i < count; i++) _ = new Animal(model, manner, _ground, herd, herd.Home, dice.Next());
        foreach (var animal in herd.Members) animal.Dive();
    }

    private void Draw(Vector3 viewer)
    {
        Shown = 0;
        _threads.Begin();
        foreach (var crowd in _crowds.Values) crowd.Begin();
        foreach (var herd in Herds)
            foreach (var animal in herd.Members)
            {
                var model = animal.Model;
                float away = animal.Position.DistanceTo(viewer) / animal.Scale;
                if (animal.Splash is { } splash) { if (away < 500) Splashed?.Invoke(splash.At, splash.Size, splash.Breath, splash.Ahead); animal.Splash = null; }
                if (away > model.Range) continue;
                if (animal.Manner.Sea != null && Hidden(animal.Position + Vector3.Down * herd.Shoal!.Surface, viewer + Vector3.Down * herd.Shoal.Surface, model.Box.End.Y * animal.Scale)) continue;
                if (animal.Tied is { } knot && away < 12) _threads.Add(animal.Position, knot);
                if (!_crowds.TryGetValue(model.Name, out var crowd)) _crowds[model.Name] = crowd = new Crowd(model, _scenario);
                crowd.Add(animal, away);
                Shown++;
            }
        foreach (var crowd in _crowds.Values) crowd.End();
        _threads.End();
    }

    /// <summary>Whether there is too much water in between to see anything.</summary>
    private static bool Hidden(Vector3 at, Vector3 viewer, float crest)
    {
        if (at.Y + crest * 2 > -1) return false;
        float through = at.DistanceTo(viewer);
        if (viewer.Y > 0) through *= -at.Y / (viewer.Y - at.Y);
        return through > (viewer.Y > 0 ? 45 : Murk);
    }

    public void Dispose()
    {
        foreach (var crowd in _crowds.Values) crowd.Dispose();
        _crowds.Clear();
        _threads.Dispose();
    }

    /// <summary>Everybody of one kind on the graphics card, one multimesh per level.</summary>
    private sealed class Crowd : IDisposable
    {
        private const int Numbers = 16;
        private sealed class Layer
        {
            public required AnimalLevel Level;
            public Rid Mesh, Instance;
            public float[] Data = new float[8 * Numbers];
            public int Count, Drawn, Room;
            public Vector3 Low, High;
        }
        private readonly Layer[] _layers;
        private readonly float _size;

        public Crowd(AnimalModel model, Rid scenario)
        {
            _size = model.Box.Size.Length();
            _layers = [.. model.Levels.Select(level => new Layer { Level = level, Mesh = RenderingServer.MultimeshCreate() })];
            foreach (var layer in _layers)
            {
                RenderingServer.MultimeshSetMesh(layer.Mesh, layer.Level.Mesh.GetRid());
                layer.Instance = RenderingServer.InstanceCreate2(layer.Mesh, scenario);
                RenderingServer.InstanceSetLayerMask(layer.Instance, Cavern.Both);
                RenderingServer.InstanceSetVisible(layer.Instance, false);
            }
        }

        public void Begin()
        {
            foreach (var layer in _layers) (layer.Count, layer.Low, layer.High) = (0, Vector3.Inf, -Vector3.Inf);
        }

        /// <param name="away">Metres, for an animal of scale 1. The shader does the same sum and swaps levels pixel by pixel.</param>
        public void Add(Animal animal, float away)
        {
            foreach (var layer in _layers)
            {
                if (away < layer.Level.From * 0.92f || away > layer.Level.To) continue;
                if (layer.Data.Length < (layer.Count + 1) * Numbers) Array.Resize(ref layer.Data, layer.Data.Length * 2);
                animal.Write(layer.Data.AsSpan(layer.Count++ * Numbers, Numbers));
                (layer.Low, layer.High) = (layer.Low.Min(animal.Position), layer.High.Max(animal.Position));
            }
        }

        public void End()
        {
            foreach (var layer in _layers)
            {
                if (layer.Count == 0 && layer.Drawn == 0) continue;
                if (layer.Count != 0)
                {
                    int room = layer.Data.Length / Numbers;
                    if (layer.Room != room)
                    {
                        RenderingServer.MultimeshAllocateData(layer.Mesh, room, RenderingServer.MultimeshTransformFormat.Transform3D, customDataFormat: true);
                        layer.Room = room;
                    }
                    RenderingServer.MultimeshSetBuffer(layer.Mesh, layer.Data);
                    RenderingServer.MultimeshSetVisibleInstances(layer.Mesh, layer.Count);
                    RenderingServer.MultimeshSetCustomAabb(layer.Mesh, new Aabb(layer.Low, layer.High - layer.Low).Grow(_size));
                }
                if ((layer.Count == 0) != (layer.Drawn == 0)) RenderingServer.InstanceSetVisible(layer.Instance, layer.Count > 0);
                layer.Drawn = layer.Count;
            }
        }

        public void Dispose()
        {
            foreach (var layer in _layers) { RenderingServer.FreeRid(layer.Instance); RenderingServer.FreeRid(layer.Mesh); }
        }
    }
}
