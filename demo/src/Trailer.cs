using System.Diagnostics;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// Films the trailer, one shot after the other: "--fixed-fps 60 -- --shots folder --film all" (or some shots, split by commas) makes an .mp4 of each
/// with ffmpeg. With "--draft yes" it only keeps three pictures of each. Every frame is a sixtieth of a second, however long it takes to draw.
/// </summary>
public sealed class Trailer(string folder, string wanted, Trailer.Set set)
{
    /// <summary>Everything a shot may need.</summary>
    public sealed record Set(Viewport View, Explorer Camera, Atmosphere Atmosphere, Island Island, Homes Homes, Villagers People, Wildlife Wildlife,
        Fleet Fleet, Planting Planting, IReadOnlyList<PlantField> Fields, Lumber Lumber);

    /// <param name="Prepare">Sets it up and returns what the camera does, from 0 to 1.</param>
    private sealed record Shot(string Name, float Seconds, float From, float To, Func<Action<float>> Prepare)
    {
        /// <summary>Filming starts when this says so.</summary>
        public Func<bool> Ready { get; init; } = () => true;
        public float Fov { get; init; } = 60;
        public int Warmup { get; init; } = 150;
    }

    private const int Rate = 60;
    private readonly bool _draft = Capture.Option("--draft") == "yes";
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private List<Shot>? _shots;
    private int _shot = -1, _wait, _frame;
    private Action<float> _camera = _ => { };
    private Process? _tape;

    public void Step(bool settled)
    {
        // Leaves the computer some air.
        if (_clock.Elapsed.TotalMilliseconds is < 20 and var took) Thread.Sleep((int)(20 - took));
        _clock.Restart();
        if (_shots == null && !_draft)
        {
            // A title bar would take a piece off the picture.
            var window = set.View.GetWindow();
            window.Borderless = true;
            window.Size = new Vector2I(1920, 1080);
            window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
        }
        _shots ??= [.. Script().Where(s => wanted == "all" || wanted.Split(',').Contains(s.Name))];
        if (_shot >= _shots.Count) return;
        if (_shot < 0 || _frame > Frames) { Next(); return; }
        var shot = _shots[_shot];
        if (_frame == 0)
        {
            _camera(0);
            if (!settled && _wait < 2000 || _wait++ < shot.Warmup) return;
            if (!shot.Ready() && _wait < 4000) return;
            if (_wait >= 4000) GD.Print($"PROBLEM {shot.Name}: was never ready");
        }
        else Keep(shot); // what was drawn for the last step
        float t = Math.Min(_frame / (float)Frames, 1);
        set.Atmosphere.Hour = Mathf.Lerp(shot.From, shot.To, t);
        _camera(t);
        _frame++;
    }

    private int Frames => (int)(_shots![_shot].Seconds * Rate);

    private void Next()
    {
        if (_tape != null) { _tape.StandardInput.Close(); _tape.WaitForExit(); _tape = null; }
        if (_shot >= 0) GD.Print($"{_shots![_shot].Name} is done");
        if (++_shot >= _shots!.Count) { set.View.GetTree().Quit(); return; }
        var shot = _shots[_shot];
        (_frame, _wait) = (0, 0);
        set.Camera.Flying = true;
        set.Camera.Fov = shot.Fov;
        if (!_draft) set.View.Scaling3DScale = 1.5f; // nobody waits for a frame, so they can be finer than in the game
        set.Camera.HOffset = set.Camera.VOffset = 0;
        set.Wildlife.Unseen = true;
        set.Atmosphere.Hour = shot.From;
        _camera = shot.Prepare();
        _camera(0);
    }

    private void Keep(Shot shot)
    {
        if (_draft && _frame != 2 && _frame != Frames / 2 && _frame != Frames) return;
        var image = set.View.GetTexture().GetImage();
        if (_draft) { image.SaveJpg(Path.Combine(folder, $"{_shot:00}_{shot.Name}_{(_frame == 2 ? 0 : _frame == Frames ? 2 : 1)}.jpg"), 0.9f); return; }
        image.Convert(Image.Format.Rgb8);
        if (_tape == null)
        {
            _tape = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {image.GetWidth()}x{image.GetHeight()} -r {Rate} -i - -c:v libx264 -threads 4 -preset fast -crf 13 -pix_fmt yuv420p \"{Path.Combine(folder, shot.Name + ".mp4")}\"")
                { RedirectStandardInput = true, UseShellExecute = false })!;
        }
        try { _tape.StandardInput.BaseStream.Write(image.GetData()); }
        catch (IOException)
        {
            GD.PushError($"ffmpeg gave up on {shot.Name}, {image.GetWidth()} x {image.GetHeight()}");
            (_shot, _tape) = (_shots!.Count, null);
            set.View.GetTree().Quit(1);
        }
    }

    // ---------------------------------------------------------------- camera

    private static Vector3 Ahead(float yaw) => new(-MathF.Sin(Mathf.DegToRad(yaw)), 0, -MathF.Cos(Mathf.DegToRad(yaw)));

    /// <summary>Glides from a viewpoint so many metres ahead, to the right and up, turning on the way.</summary>
    private Action<float> Push(float x, float z, float above, float yaw, float pitch, float ahead, float right = 0, float up = 0, float turn = 0, float tilt = 0)
    {
        var from = new Viewpoint("", x, z, above, yaw, pitch, 0).Resolve(set.Island);
        var to = from + Ahead(yaw) * ahead + Ahead(yaw - 90) * right + Vector3.Up * up;
        return t => { set.Camera.Position = from.Lerp(to, t); set.Camera.Face(yaw + turn * t, pitch + tilt * t); };
    }

    /// <summary>Moves around something while looking at it. Degrees are from its front, distances and heights in metres.</summary>
    private Action<float> Around(Vector3 feet, float yaw, float look, (float Angle, float Far, float High) from, (float Angle, float Far, float High) to) => t =>
    {
        float a = yaw + Mathf.DegToRad(Mathf.Lerp(from.Angle, to.Angle, t)), far = Mathf.Lerp(from.Far, to.Far, t);
        See(feet + new Vector3(MathF.Sin(a) * far, Mathf.Lerp(from.High, to.High, t), MathF.Cos(a) * far), feet + Vector3.Up * look);
    };

    private Action<float> Outside(Action<float> camera, float clear) => t =>
    {
        camera(t);
        var p = set.Camera.Position;
        float low = set.Island.HeightAt(p.X, p.Z) + clear;
        if (p.Y < low) set.Camera.Position = p with { Y = low };
    };

    private void See(Vector3 eye, Vector3 at) { set.Camera.Position = eye; set.Camera.LookAt(at); }

    // ---------------------------------------------------------------- actors

    /// <summary>Puts a villager to work and says where that is.</summary>
    private Spot Work(string name, string clip, int which = 0)
    {
        var who = set.People.Everyone.First(p => p.Model.Name == name);
        var spot = who.Spots.Where(s => s.Doing.Clip == clip).ElementAt(which);
        set.People.Update(spot.Feet, set.Atmosphere.Hour, 0); // lets the new hour pass first
        who.Take(spot);
        return spot;
    }

    /// <summary>The largest herd with this animal around a place.</summary>
    private Vector3 Herd(string kind, float x, float z, int squares = 6)
    {
        var home = Enumerable.Range(-squares, squares * 2 + 1).SelectMany(i => Enumerable.Range(-squares, squares * 2 + 1).SelectMany(j => set.Wildlife.Populate((int)MathF.Floor(x / 110) + i, (int)MathF.Floor(z / 110) + j)))
            .Where(h => h.Members.Any(m => m.Model.Name == kind)).OrderByDescending(h => h.Members.Count).FirstOrDefault()?.Members.First(m => m.Model.Name == kind).Position;
        if (home == null) GD.Print($"PROBLEM no {kind} near {x}, {z}");
        else GD.Print($"{kind} at {home}");
        return home ?? new Vector3(x, set.Island.HeightAt(x, z), z);
    }

    private Animal? Nearest(string kind) => set.Wildlife.Animals.Where(a => a.Model.Name == kind).MinBy(a => a.Position.DistanceSquaredTo(set.Camera.Position));

    /// <summary>Keeps looking at an animal while moving alongside, slowly enough not to shake.</summary>
    private Action<float> Follow(string kind, float side, float far, float high, bool under)
    {
        Vector3? at = null, eye = null;
        return _ =>
        {
            if (Nearest(kind) is not { } star) return;
            float a = star.Heading + side;
            var place = star.Position + new Vector3(MathF.Sin(a) * far, high, MathF.Cos(a) * far);
            if (under) place.Y = Math.Clamp(place.Y, set.Island.HeightAt(place.X, place.Z) + 0.6f, -0.8f);
            else place.Y = Math.Max(place.Y, set.Island.HeightAt(place.X, place.Z) + 0.8f);
            bool first = eye == null || eye.Value.DistanceTo(place) > far * 2;
            eye = first ? place : eye!.Value.Lerp(place, 0.02f);
            at = first ? star.Position : at!.Value.Lerp(star.Position, 0.06f);
            See(eye.Value, at.Value);
        };
    }

    /// <summary>Boats under sail, side by side on one course, as if they had been out for a while.</summary>
    private List<Ship> Sail(float x, float z, float course, params (string Kind, float Right, float Ahead, string? Skipper)[] boats)
    {
        List<Ship> out_ = [];
        float yaw = Mathf.DegToRad(course + 180); // a ship's yaw is where its bow points along +Z
        Vector2 bow = new(MathF.Sin(yaw), MathF.Cos(yaw)), right = new(-bow.Y, bow.X);
        set.Fleet.Convoy.Clear();
        foreach (var (kind, r, a, skipper) in boats)
        {
            var ship = set.Fleet.Ships.First(s => s.Model.Kind == kind && !out_.Contains(s));
            ship.Put(new Vector2(x, z) + right * r + bow * a, yaw);
            set.Fleet.Convoy.Add(ship);
            out_.Add(ship);
            if (skipper != null)
            {
                bool wheel = ship.Model.Controls.Any(c => c.Id == "steer");
                var stand = ship.Model.Helm.Stand;
                set.People.Aboard(skipper, "helm_steer", () => ship.Transform * new Transform3D(Basis.Identity, stand));
                GD.Print($"{kind}: {ship.Model.Helm.Type} at {stand}, wheel {wheel}");
            }
        }
        set.Fleet.Pilot = s => (s.Model.Sails ? 1 : 0, s.Model.Sails ? 0 : 1, Math.Clamp(Mathf.AngleDifference(yaw, s.Yaw) * 4, -1, 1));
        set.Camera.Position = new Vector3(x, 5, z);
        for (int i = 0; i < 25 * Rate; i++) { Wind.Time += 1f / Rate; set.Fleet.Update(1f / Rate); }
        // The faster ones have pulled ahead; back into line.
        foreach (var ((_, r, a, _), ship) in boats.Zip(out_)) { float speed = ship.Speed; ship.Put(new Vector2(x, z) + right * r + bow * a, yaw); ship.Keep(speed); }
        return out_;
    }

    /// <summary>Who sails on what: what they do, where on the deck in metres to port and ahead, and which way they look, 0 being ahead and 90 to port.</summary>
    internal static readonly Dictionary<string, (string Name, string Clip, float X, float Z, float Look)[]> Crews = new()
    {
        ["longship"] =
        [
            ("sailor2", "lookout", 0, 5.6f, 0), ("guest", "talk_animated", 0.75f, 3.4f, 200), ("groom", "listen_talk", 0.45f, 2.3f, 20), ("smith", "idle_armscrossed", -0.9f, 1.9f, -30),
            ("haymaker", "rail_lean", 1.35f, -0.9f, 90), ("gossip2", "deck_idle", -0.8f, -1.6f, 10), ("guest2", "haul_halyard", 0.35f, -2.1f, 0), ("miller", "sit_ground", -0.7f, -3.3f, 60),
        ],
        ["knarr"] = [("merchant", "land_ho", 0.2f, 3.0f, 0), ("raker", "rail_lean", -1.4f, 0.9f, -90), ("hoer", "deck_idle", 0.9f, -0.8f, 30), ("gossip", "talk", -0.7f, -1.9f, 150)],
        ["fishing_smack"] = [("fisher", "lookout", 0.3f, 3.6f, 0), ("shepherd", "deck_idle", -0.9f, -0.6f, 60)],
        ["sloop"] = [("watercarrier", "lookout", 0, 4.6f, 0), ("shepherd", "rail_lean", 1.5f, -0.75f, 90), ("sweeper", "deck_idle", -1.5f, 0.2f, -40)],
    };

    /// <summary>What whoever steers does with their hands.</summary>
    internal static string Steers(ShipModel model) => model.Rows ? "steering_oar" : model.Helm.Type == "helm" ? "helm_steer" : "tiller_steer";

    /// <summary>Puts everybody aboard who belongs on this boat, and somebody at the helm unless there is one already.</summary>
    private void Crew(Ship ship, string? helmsman)
    {
        var stand = ship.Model.Helm.Stand;
        if (helmsman != null) set.People.Aboard(helmsman, "steering_oar", () => ship.Transform * new Transform3D(Basis.Identity, stand));
        foreach (var (name, clip, x, z, look) in Crews[ship.Model.Kind])
        {
            var feet = new Vector3(x, ship.Model.Solids.Floor(new Vector3(x, 1.3f, z)), z);
            if (!float.IsFinite(feet.Y)) { GD.Print($"PROBLEM no deck under {name} on the {ship.Model.Kind}"); continue; }
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(look));
            set.People.Aboard(name, clip, () => ship.Transform * new Transform3D(turn, feet));
        }
    }

    /// <summary>Low along the beach where the waves run out.</summary>
    private Action<float> Surf()
    {
        float x = 900, z = 2400;
        while (set.Island.HeightAt(x, z) > 0.1f) z += 1;
        GD.Print($"surf at {x}, {z}");
        return Push(x, z, 1.3f, -128, -7, 4, 0, 0.2f, 10);
    }

    // ---------------------------------------------------------------- the script


    private List<Shot> Script() =>
    [
        new("dawn", 8, 5.99f, 6.5f, () => Push(-60, 430, 60, -108, -3, 120, 0, -14, -6)) { Fov = 55 },
        new("redwoods", 2.8f, 11, 11.05f, () => Push(-1650, -2000, 2, 20, 16, 5)),
        new("blossom", 2.8f, 8.5f, 8.55f, () => Push(700, -2350, 1.8f, 120, 5, 4, 1)),
        new("swamp", 2.8f, 9, 9.05f, () => Push(3002, -420, 2.2f, 100, 0, 2.2f, 1)),
        new("elephants", 3.6f, 17, 17.05f, () =>
        {
            var at = Herd("elephant", -1500, 1750, 14);
            return Outside(Around(at, 0, 1.6f, (-20, 27, 2.6f), (-6, 24, 2.6f)), 2.6f);
        }) { Fov = 40 },
        new("river", 3.4f, 11, 11.05f, () => Push(1310, 455, 3.2f, -60, -7, 12)),
        new("timber", 6.5f, 10, 10.05f, Timber) { Fov = 62 },
        new("village", 5.5f, 17.2f, 17.3f, () => Push(700, 655, 26, 135, -16, 26, 0, -8, 8, 4)),
        new("hoe", 2.6f, 10, 10.02f, () => Work("hoer", "hoe_field") is var s ? Around(s.Feet, s.Yaw, 0.95f, (-65, 3.4f, 1.6f), (-45, 3.0f, 1.6f)) : null!) { Fov = 48 },
        new("mow", 2.8f, 10, 10.02f, () => Work("mower", "scythe_mow") is var s ? Around(s.Feet, s.Yaw, 1.0f, (-33, 3.6f, 1.5f), (-26, 3.2f, 1.5f)) : null!) { Fov = 48 },
        new("smith", 3.7f, 10, 10.02f, () => Work("smith", "hammer_heavy") is var s ? Around(s.Feet, s.Yaw, 1.15f, (38, 2.7f, 1.5f), (18, 2.3f, 1.45f)) : null!) { Fov = 52 },
        new("bard", 4.2f, 10.2f, 10.22f, () => { Work("elder", "sit_lean"); return Work("bard", "lute_sit") is var s ? Around(s.Feet, s.Yaw, 0.85f, (-35, 3.4f, 1.1f), (-10, 2.9f, 1.2f)) : null!; }) { Fov = 48 },
        new("tavern", 8, 19.6f, 19.65f, Tavern) { Fov = 66 },
        new("reef", 4.2f, 12, 12.05f, () => Around(Herd("angelfish", 1170, 2760, 8), 0, 0, (-25, 3.2f, 0.3f), (25, 2.6f, 0.3f))),
        new("manta", 4, 12, 12.05f, () => { set.Camera.Position = Herd("manta_ray", 1170, 2760, 16); return Follow("manta_ray", 0.7f, 5, -0.8f, true); }),
        new("whale", 5.6f, 13, 13.02f, () => { set.Camera.Position = Herd("humpback_whale", 0, 3600, 30); return Follow("humpback_whale", 0.75f, 12.5f, -1.5f, true); }) { Fov = 62 },
        new("surf", 3.6f, 17.5f, 17.55f, () => Surf()),
        new("fleet", 6.5f, 17.3f, 17.35f, () =>
        {
            var ships = Sail(-300, 3500, 235, ("longship", 0, 0, null), ("knarr", -20, -39, null), ("sloop", -36, 22, "skipper"));
            var star = ships[0];
            Crew(star, "sailor");
            Crew(ships[1], "fisher");
            Crew(ships[2], null);
            return t => See(star.Position with { Y = 0 } + star.Bow * Mathf.Lerp(26, 6, t) + star.Bow.Cross(Vector3.Up) * Mathf.Lerp(17, 21, t) + Vector3.Up * Mathf.Lerp(3, 6, t), star.Position with { Y = 3.5f });
        }) { Fov = 55 },
        new("helm", 4.6f, 19.0f, 19.03f, () =>
        {
            var ship = Sail(-300, 3500, 105, ("sloop", 0, 0, "skipper"))[0];
            var stand = ship.Model.Helm.Stand;
            Crew(ship, null);
            return t => See(ship.Transform * (stand + new Vector3(Mathf.Lerp(0.85f, 0.75f, t), 1.95f, Mathf.Lerp(-1.55f, -1.3f, t))), ship.Transform * (stand + new Vector3(-0.5f, 1.55f, 4)));
        }) { Fov = 62 },
        Orca(),
        new("sunset", 13.5f, 19.2f, 19.75f, () =>
        {
            var ships = Sail(-300, 3600, 105, ("longship", 0, 0, null), ("sloop", 24, -5, "skipper"));
            var ship = ships[0];
            Crew(ship, "sailor");
            Crew(ships[1], null);
            var at = ship.Position with { Y = 0 };
            var bow = ship.Bow;
            return t => See(at - bow * Mathf.Lerp(21, 16, t) + bow.Cross(Vector3.Up) * 7 + Vector3.Up * Mathf.Lerp(4.2f, 7.5f, t), at + bow * 60 + Vector3.Up * Mathf.Lerp(7, 17, t));
        }) { Fov = 58 },
    ];

    private Action<float> Timber()
    {
        // A tall one on level ground, with whatever stands in the picture out of the way.
        var near = new Vector3(1000, 0, 640);
        var tree = set.Planting.Around(near, 160).Where(p => p.Species.Chopped != null && p.Species.Height * p.Transform.Basis.Scale.Y is > 17 and < 32)
            .MinBy(p => set.Island.SlopeAt(p.Transform.Origin.X, p.Transform.Origin.Z) is var (sx, sz) ? sx * sx + sz * sz : 9)!;
        var foot = tree.Transform.Origin;
        float height = tree.Species.Height * tree.Transform.Basis.Scale.Y;
        GD.Print($"timber: {tree.Species.Name}, {height:0} m, at {foot}");
        Vector3 fall = new Vector3(-0.6f, 0, 0.8f), side = new(0.8f, 0, 0.6f);
        foreach (var other in set.Planting.Around(foot, height * 1.3f).Where(o => o.Spot != tree.Spot).ToList())
        {
            var d = other.Transform.Origin - foot;
            float along = d.Dot(fall), across = d.Dot(side);
            if (across > -height * 0.18f && along > -height * 0.35f) set.Planting.Fell(other, set.Fields);
        }
        var chopped = set.Lumber.Touch(tree);
        for (int i = 1; i < chopped.Needed; i++) set.Lumber.Strike(chopped, fall);
        var from = foot + side * height * 0.72f + fall * height * 0.55f;
        from.Y = Math.Max(set.Island.HeightAt(from.X, from.Z), foot.Y - 1) + 1.7f;
        bool struck = false;
        return t =>
        {
            if (t > 0.04f && !struck) { struck = true; set.Lumber.Strike(chopped, fall); }
            // The eyes go down with the crown.
            float down = Math.Min(chopped.Angle / 1.5f, 1);
            See(from - side * t * 2, foot + fall * height * Mathf.Lerp(0.2f, 0.42f, down) + Vector3.Up * height * Mathf.Lerp(0.42f, 0.1f, down));
        };
    }

    /// <summary>Up to the tavern in the evening, in through the door, to the music.</summary>
    private Action<float> Tavern()
    {
        var (_, inside, at) = set.Homes.All.First(h => h.Model.StartsWith("Tavern"));
        var door = inside.Doors[0].At * inside.Doors[0].Leaf.GetCenter();
        var spot = Work("bard", "lute_lively");
        set.People.Everyone.First(p => p.Model.Name == "bard").Take(spot with { Feet = at * new Vector3(door.X - 1.3f, 0.02f, door.Z - 5.0f), Yaw = at.Basis.GetEuler().Y + 0.3f });
        GD.Print($"tavern: door {door}, rooms {string.Join("; ", inside.Rooms.Select(r => $"{r.Use} {r.Middle} {r.Half}"))}");
        Vector3[] way = [at * new Vector3(door.X + 0.5f, 1.55f, door.Z + 6), at * new Vector3(door.X, 1.6f, door.Z + 1.2f), at * new Vector3(door.X, 1.6f, door.Z - 1.4f), at * new Vector3(door.X - 0.6f, 1.6f, door.Z - 2.2f)];
        way[0].Y = set.Island.HeightAt(way[0].X, way[0].Z) + 1.6f;
        var bard = set.People.Everyone.First(p => p.Model.Name == "bard");
        var ahead = at * new Vector3(door.X, 1.5f, door.Z - 5);
        return t =>
        {
            var eye = way[0].CubicInterpolate(way[1], way[0] * 2 - way[1], way[2], Math.Min(t / 0.45f, 1));
            if (t > 0.45f) eye = way[1].CubicInterpolate(way[2], way[0], way[3], Math.Min((t - 0.45f) / 0.3f, 1));
            if (t > 0.75f) eye = way[2].CubicInterpolate(way[3], way[1], way[3], (t - 0.75f) / 0.25f);
            float turn = Mathf.SmoothStep(0.5f, 0.95f, t);
            See(eye, ahead.Lerp(bard.Position + at.Basis * new Vector3(-0.8f, 1.15f, 0), turn));
            if (t is > 0.12f) set.Homes.LetThrough(way[1]);
        };
    }

    private Shot Orca()
    {
        Animal? star = null;
        Vector3 eye = default, look = default;
        return new("orca", 4.6f, 17.6f, 17.62f, () =>
        {
            set.Camera.Position = Herd("orca", 0, 3700, 36) with { Y = 2 };
            return t =>
            {
                if (t == 0) star = Nearest("orca");
                if (star == null) return;
                if (star.State != Animal.Mood.Leaping && t == 0)
                {
                    float a = star.Heading + 1.0f, far = star.Model.Box.Size.Z * 1.9f + 2;
                    eye = star.Position with { Y = 0 } + new Vector3(MathF.Sin(a) * far, 1.7f, MathF.Cos(a) * far);
                    look = star.Position with { Y = 1.2f };
                }
                if (star.State == Animal.Mood.Leaping) look = look.Lerp(star.Position with { Y = Math.Clamp(star.Position.Y, 0.8f, 3) }, 0.05f);
                See(eye, look);
            };
        }) { Fov = 55, Ready = () => { if (star?.State == Animal.Mood.Leaping) return true; star?.Rise(); return false; } };
    }
}
