using Godot;

namespace BadVeggies.World;

/// <summary>Builds everything behind a loading screen, then runs it.</summary>
public sealed partial class World : Node3D
{
	private const uint Seed = 7;
	private const float Quality = 0.85f;    // stretches how far detailed plants reach

	private readonly Label _text = new() { Position = new Vector2(24, 18) };
	private readonly ColorRect _curtain = new() { Color = new Color(0.055f, 0.07f, 0.065f) };
	private Island? _island;
	private Terrain _terrain = null!;
	private Atmosphere _atmosphere = null!;
	private Explorer _explorer = null!;
	private SettlementView _village = null!;
	private Homes _homes = null!;
	private PlantField[] _fields = [];
	private MeshInstance3D _water = null!;
	private ShaderMaterial _waterMaterial = null!, _freshMaterial = null!;
	private readonly Label _hint = new() { HorizontalAlignment = HorizontalAlignment.Center };
	private Capture? _capture;
	private ChopTour? _tour;
	private Planting _planting = null!;
	private Landmarks _landmarks = null!;
	private Lumber _lumber = null!;
	private Farm _farm = null!;
	private RiverStones _riverStones = null!;
	private Caves _caves = null!;
	private Lodes _lodes = null!;
	private Miner _miner = null!;
	private Digger _digger = null!;
	private DigTour? _digTour;
	private int _nextLode, _nextCave, _press;
	private float _pressed;
	private Picker _picker = null!;
	private Gear _gear = null!;
	private readonly Hands _hands = new();
	private Hotbar _hotbar = null!;
	private readonly Catches _catches = new();
	private Fishing _fishing = null!;
	private Forge _forge = null!;
	private Forging _forging = null!;
	private readonly Pack _pack = new();
	private readonly Skills _skills = new();
	private readonly Market _market = new();
	private Trading _trading = null!;
	private Inventory _inventory = null!;
	private Belongings _belongings = null!;
	private Sawmill _sawmill = null!;
	private Furniture _furniture = null!;
	private Carpentry _carpentry = null!;
	private ChestWindow _chest = null!;
	private IconTour? _iconTour;
	private Smithy _smithy = null!;
	private readonly Pickings _pickings = new();
	private PickTour? _pickTour;
	private HouseTour? _houseTour;
	private Wildlife _wildlife = null!;
	private AnimalTour? _animalTour;
	private Villagers _people = null!;
	private Trailer? _trailer;
	private PeopleTour? _peopleTour;
	private Spray _spray = null!;
	private Shafts _shafts = null!;
	private Fleet _fleet = null!;
	private BoatTour? _boatTour;
	private Voyages? _voyages;
	private VoyageTour? _voyageTour;
	private Settlement _settlement = null!;
	private static int _worlds;
	private Saves? _saves;
	private string _notice = "";
	private float _noticed, _unsaved, _sure;
	private volatile string _progress = "";
	private int _help = 1;
	private int _frame;

	public override void _Ready()
	{
		if (Capture.Option("--press") != null) Pointer.Pretend(GetWindow());
		var layer = new CanvasLayer();
		AddChild(layer);
		_curtain.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(_curtain);
		_text.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
		_text.AddThemeFontSizeOverride("font_size", 17);
		layer.AddChild(_text);
		_hint.SetAnchorsPreset(Control.LayoutPreset.Center);
		(_hint.OffsetLeft, _hint.OffsetRight, _hint.OffsetTop) = (-400, 400, 60);
		_hint.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
		_hint.AddThemeFontSizeOverride("font_size", 20);
		layer.AddChild(_hint);
		Items.Load(Godot.FileAccess.GetFileAsString("res://data/items.json"));
		Woods.Load(Godot.FileAccess.GetFileAsString("res://data/woods.json"));
		Designs.Load(Godot.FileAccess.GetFileAsString("res://data/furniture.json"));
		Skills.Load(Godot.FileAccess.GetFileAsString("res://data/skills.json"));
		Qualities.Load(Godot.FileAccess.GetFileAsString("res://data/qualities.json"));
		Gear.Load(Godot.FileAccess.GetFileAsString("res://data/tools.json"));
		_gear = new Gear();
		Fish.Load(Godot.FileAccess.GetFileAsString("res://data/fish.json"));
		_capture = Capture.FromCommandLine();
		RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
		_saves = Saves.Open();
		_ = Build();
	}

	private async Task Build()
	{
		try
		{
			string cache = ProjectSettings.GlobalizePath("res://.godot/badveggies_island.bin");
			// After starting over: Godot trips when what is left of the old world is cleaned up while the new one is being built.
			if (_worlds++ > 0)
			{
				for (int i = 0; i < 3; i++)
				{
					await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
					GC.Collect();
					GC.WaitForPendingFinalizers();
				}
				GD.Print($"world number {_worlds}, {GC.GetTotalMemory(false) >> 20} MB of ours, {(long)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) >> 20} MB on the graphics card, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} nodes");
			}
			await Task.Run(() => _saves?.Read(Seed));
			var island = await Task.Run(() => Island.LoadOrCreate(cache, Seed, Settlement.Owns, (step, done) => _progress = $"{step}  {done:P0}"));
			_progress = "Painting the ground";
			var (layers, clouds, detail, waves) = await Task.Run(() => (Textures.GroundLayers(), Textures.CloudMap(), Textures.CloudDetail(), Textures.Waves()));
			Assemble(island, Textures.Layers(layers.Albedo), Textures.Layers(layers.Normal), clouds, Textures.Volume(detail), waves);
		}
		catch (Exception e)
		{
			GD.PushError(e.ToString());
			_progress = $"Could not build the world: {e.Message}";
			if (_capture != null) GetTree().Quit(1);
		}
	}

	private void Assemble(Island island, Texture2DArray albedo, Texture2DArray normal, Image clouds, ImageTexture3D detail, Image waves)
	{
		AddChild(_atmosphere = new Atmosphere(clouds, detail));
		var village = new Settlement(island);
		island.Open();
		var saved = _saves?.Loaded;
		if (saved != null) island.Works!.Restore(saved.World.Earth);
		AddChild(_terrain = new Terrain(island, village, albedo, normal));
		AddChild(_village = new SettlementView(village, Quality * 2.5f));
		AddChild(_homes = new Homes(village));
		AddChild(_explorer = new Explorer(island, village, _homes));
		if (saved != null) { _gear.Restore(saved.Player); _hands.Restore(saved.Player.Hand); _pack.Restore(saved.Player); _skills.Restore(saved.Player.Skills); _market.Restore(saved.World.Market); _catches.Restore(saved.Player.Caught); }
		var spot = Capture.Spots() is [var start, ..] ? start : Viewpoints.All[0];
		_explorer.Place(spot.Resolve(island), spot.Yaw, spot.Pitch);
		_explorer.Flying = spot.Above is > 3 or < 0;
		_atmosphere.Hour = spot.Hour;
		_explorer.MakeCurrent();
		if (saved != null)
		{
			(_atmosphere.Hour, _atmosphere.Speed, _atmosphere.CloudCover) = (saved.World.Sky.Hour, saved.World.Sky.Speed, saved.World.Sky.Clouds);
			if (Capture.Spots().Length == 0) { _explorer.Stand(Numbers.Vector(saved.Player.Feet)); _explorer.Face(saved.Player.Yaw, saved.Player.Pitch); _explorer.Flying = saved.Player.Flying; }
			_terrain.Reshape(Earthworks.Everywhere);
			_homes.Restore(saved.World.Doors);
		}
		ulong opened = Time.GetTicksMsec();
		AddChild(_caves = new Caves(island));
		if (Capture.Option("--caves") != null) GD.Print($"caves loaded in {Time.GetTicksMsec() - opened} ms");
		if (saved != null) foreach (var cave in _caves.All) if (saved.World.Caves.TryGetValue(cave.Name, out var bites)) cave.Restore(bites);
		_caves.Hand(_explorer);
		_explorer.Caves = _caves;
		_terrain.Open(_caves.All);
		foreach (var cave in _caves.All) _terrain.Reshape(island.Works!.Wear(cave.Mouth.X, cave.Mouth.Z, 14, cave.Trodden));
		_terrain.Reshape(island.Works!.Wear(Settlement.SawBench.Origin.X, Settlement.SawBench.Origin.Z, 6, Sawmill.Trodden));

		var water = _waterMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
		water.SetShaderParameter("waves", ImageTexture.CreateFromImage(waves));
		water.SetShaderParameter("height_map", _terrain.HeightMap);
		water.SetShaderParameter("shore_map", island.Shore.Texture());
		AddChild(_water = new MeshInstance3D { Mesh = Swell.Sheet(24000), MaterialOverride = water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

		_freshMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/river.gdshader") };
		_freshMaterial.SetShaderParameter("waves", water.GetShaderParameter("waves"));
		_freshMaterial.SetShaderParameter("height_map", _terrain.HeightMap);
		AddChild(new FreshWater(island, _freshMaterial));

		var landmarks = _landmarks = new Landmarks(island, village, Seed, Quality);
		island.Blocked = (x, z) => landmarks.Covers(x, z) || _caves.Before(x, z, 4);
		AddChild(_fleet = new Fleet(island, _explorer, water));
		_explorer.Fleet = _fleet;
		if (Capture.Option("--boats") is { } boats && Capture.Option("--shots") is { } log) _boatTour = new BoatTour(log, boats);

		var lodes = _lodes = new Lodes(island.Wild, village, landmarks, Seed, Quality);
		if (Capture.Option("--caves") is { } survey && (survey == "survey" || survey.StartsWith("cut:"))) { CaveSurvey.Run(survey, island.Wild, village, landmarks, lodes, Seed); GetTree().Quit(); return; }
		var planting = _planting = new Planting(island.Wild, island.Works!, village, landmarks, lodes, Seed, Quality);
		planting.Mouth = _caves.Before;
		if (saved != null)
		{
			planting.Restore(saved.World.Felled);
			_pickings.Restore(saved.World.Picked);
			_fleet.Restore(saved.World.Boats);
		}
		var inRivers = planting.InRivers = _riverStones = new RiverStones(island.Wild, Seed, Quality);
		GD.Print($"{island.Waterways.Courses.Count()} rivers, {island.Waterways.Courses.Sum(c => c[^1].Along) / 1000:0.0} km, {inRivers.Count} stones in them");
		if (Capture.Option("--rivers") != null) inRivers.Describe(island);
		var veins = new PlantField(GetWorld3D().Scenario, Lodes.Cell, Lodes.Range, lodes.Grow);
		AddChild(_miner = new Miner(island, lodes, veins, _explorer) { Gear = _gear, Pack = _pack });
		var stones = _explorer.Stones = new Stones(planting, landmarks, _miner);
		if (Capture.Option("--caves") is { } tour) CaveTour.Run(tour, _caves, _explorer, island);
		if (Capture.Option("--rocks") is { } rocks) RockTour.Run(rocks, landmarks, planting, _explorer, island);
		var garden = new WaterGarden(island.Wild, island.Works!, Seed, Quality);
		var farm = _farm = new Farm(village, island, Seed, Quality);
		var scenario = GetWorld3D().Scenario;
		_fields =
		[
			new PlantField(scenario, Planting.GroundCell, Planting.GroundRange, planting.Ground),
			new PlantField(scenario, WaterGarden.Cell, WaterGarden.Range, garden.Grow),
			new PlantField(scenario, Farm.Cell, Farm.Range, farm.Grow, pickings: _pickings),
			new PlantField(scenario, Planting.TreeCell, planting.NearTreeRange, (x, z) => planting.Trees(x, z, Planting.TreeCell, Planting.Layer.Near), skipLast: true, pickings: _pickings),
			new PlantField(scenario, Planting.GiantCell, planting.GiantRange, (x, z) => planting.Trees(x, z, Planting.GiantCell, Planting.Layer.Giants), skipLast: true),
			new PlantField(scenario, Planting.FarCell, 9000, (x, z) => planting.Trees(x, z, Planting.FarCell, Planting.Layer.Far), onlyLast: true, pickings: _pickings),
			new PlantField(scenario, Landmarks.Cell, 9000, landmarks.Grow),
			veins,
			new PlantField(scenario, RiverStones.Cell, RiverStones.Range, inRivers.Grow),
		];
		AddChild(_lumber = new Lumber(island, planting, _pickings, _fields[3..], _explorer, _terrain.HeightMap) { Gear = _gear, Hands = _hands });
		AddChild(_digger = new Digger(island, village, planting, landmarks, _miner, _lumber, _explorer) { Gear = _gear, Hands = _hands });
		_miner.Changed = stones.Refresh;
		_digger.Caves = _caves;
		_caves.Drop = _miner.Drop;
		_miner.FloorAt = p => _caves.Under(p + Vector3.Up * 0.3f) is { } cave && cave.Floor(p + Vector3.Up * 0.3f) is var y && float.IsFinite(y) ? y : island.HeightAt(p.X, p.Z);
		if (saved != null)
		{
			_miner.Restore(saved.World.Ore);
			_lumber.Restore(saved.World.Wood);
			stones.Refresh();
		}
		_digger.Reshaped = change =>
		{
			var works = island.Works!;
			_terrain.Reshape(change);
			bool Gone(float x, float z) => works.BareAt(x, z) > Planting.Bare;
			foreach (var bush in planting.Around(new Vector3(change.West + change.Size / 2, 0, change.North + change.Size / 2), change.Size).Where(p => p.Bush && change.Covers(p.Transform.Origin.X, p.Transform.Origin.Z) && Gone(p.Transform.Origin.X, p.Transform.Origin.Z)).ToList())
				planting.Fell(bush, _fields[3..]);
			_fields[0].Reshape(change, Gone);
			_fields[1].Reshape(change, Gone);
			_fields[3].Reshape(change, (_, _) => false);
			_fields[^1].Reshape(change, (_, _) => false);
			_lumber.Reshape(change);
			_miner.Reshape(change);
			_belongings.Reshape(change);
			_furniture.Reshape(change);
			stones.Refresh();
		};
		if (Capture.Option("--dig") != null && Capture.Option("--shots") is { } pit) _digTour = new DigTour(pit);
		AddChild(_picker = new Picker(planting, farm, _pickings, [_fields[2], _fields[3], _fields[5]], _explorer, _pack));
		Fishing.Dress();
		foreach (var harvest in PlantLibrary.Harvests) Belongings.Show(harvest.What, harvest.Item, harvest.ItemMaterial, harvest.ItemScale);
		foreach (var lode in lodes.All.DistinctBy(l => l.Mineral)) Belongings.Show(Items.OfMineral(lode.Mineral).Id, Rocks.Pieces(lode.Rock).Lumps[0], null, 1);
		AddChild(_belongings = new Belongings(_pack, _explorer) { FloorAt = p => Math.Max(_miner.FloorAt(p), _homes.Floor(p + Vector3.Up * 0.3f)) });
		_lumber.FloorAt = p => Math.Max(_caves.Under(p + Vector3.Up * 0.3f) != null ? _miner.FloorAt(p) : Lumber.Floor(island, p), _homes.Floor(p));
		AddChild(_sawmill = new Sawmill(island, _homes, _lumber, _belongings, _skills, _explorer));
		AddChild(_furniture = new Furniture(_pack, _skills, _explorer, _homes, village, island, planting) { FloorAt = _belongings.FloorAt, Say = Say });
		_explorer.Furniture = _furniture;
		AddChild(_carpentry = new Carpentry(_pack, _skills, _furniture));
		// Below what they did for it, if that was said just now.
		_skills.Raised += (skill, level) => Say($"{(_noticed > 0 && _saidIn == _frame ? _notice + "\n\n" : "")}{skill.Name} {level}{Skills.Better(skill, level)}", 7);
		AddChild(_chest = new ChestWindow(_pack, _furniture));
		_furniture.Opened = _chest.Inspect;
		if (saved != null)
		{
			_furniture.Restore(saved.World.Furniture);
			_belongings.Restore(saved.World.Dropped);
			_sawmill.Restore(saved.World.Saw, planting);
		}
		AddChild(_inventory = new Inventory(_pack, _gear) { More = item => _catches[item.Id] is (> 0 and var caught, var longest) ? $"\n\nYou caught {caught}, the longest {longest} cm." : "", Drop = _belongings.Drop, Quiet = _capture != null });
		if (Capture.Option("--icons") == "make" && Capture.Option("--shots") is { } drawer) AddChild(_iconTour = new IconTour(drawer));
		if (Capture.Option("--pick") is { } pick && Capture.Option("--shots") is { } album)
			_pickTour = new PickTour(album, pick == "all" ? [.. Harvest.Plants] : pick.Split(','), Capture.Option("--then-chop") == "yes");
		if (Capture.Option("--chop") is { } chop && Capture.Option("--shots") is { } folder)
			_tour = new ChopTour(folder, chop == "all" ? Directory.GetFiles(ProjectSettings.GlobalizePath("res://plants"), "*_Chopped.glb").Select(f => Path.GetFileName(f)[..^12]).ToList() : chop.Split(','));
		if (Capture.Option("--houses") is { } houses && Capture.Option("--shots") is { } rooms)
			_houseTour = new HouseTour(rooms, houses, float.Parse(Capture.Option("--hour") ?? "15", System.Globalization.CultureInfo.InvariantCulture));
		var footing = new Footing(island, village, planting, landmarks);
		_wildlife = new Wildlife(scenario, footing, Seed, Quality * 2.6f, _homes.Lofts(), _homes.Corners(), _caves.All.SelectMany(c => c.Roosts()), p => _caves.Under(p)?.DaylightAt(p) ?? _homes.LightAt(p)?.Day);
		AddChild(_people = new Villagers(island, village, _homes, footing));
		var sparks = new Sparks();
		AddChild(sparks);
		_people.Struck = sparks.Strike;
		AddChild(_trading = new Trading(_people, _homes, _pack, _market, _furniture, _gear, _explorer));
		AddChild(_hotbar = new Hotbar(_hands, _gear) { Visible = false });
		AddChild(_forge = new Forge(_homes, _skills, _gear, _explorer) { Say = Say, Taking = _hands.Take, Struck = sparks.Strike });
		_forge.Restore(saved?.World.Forge);
		AddChild(_forging = new Forging(_pack, _gear, _skills, _forge));
		_forge.Ask = () => _forging.Show(true);
		AddChild(_smithy = new Smithy(_people, _homes, _pack, _gear, _forge, _explorer) { Say = Say, Taken = _hands.Take });
		_people.Away = Capture.Option("--people") == "none" || _houseTour != null;
		if (Capture.Option("--people") is { } people and not "none" && Capture.Option("--shots") is { } portraits) _peopleTour = new PeopleTour(portraits, people);
		// The pictures and tours that are older than the living world stay as they were.
		if (_capture == null || Capture.Option("--voyages") != null || Capture.Option("--remember") != null)
			_voyages = new Voyages(_fleet, island, Capture.Option("--world") ?? "1", 30, saved?.World.Factions) { People = _people, Held = () => _saves?.Reading == true };
		if (Capture.Option("--voyages") == "all" && Capture.Option("--shots") is { } watch) _voyageTour = new VoyageTour(watch);
		_explorer.Crowd = feet => _people.PushOut(_wildlife.PushOut(feet));
		AddChild(_spray = new Spray(water));
		AddChild(_shafts = new Shafts());
		_wildlife.Splashed = _spray.Burst;
		AddChild(_fishing = new Fishing(island, _explorer, _hands, _skills, _pack, _catches, Seed, name => _wildlife.Models[name]) { Say = Say, Hour = () => _atmosphere.Hour, Splashed = (at, size) => _spray.Burst(at, size, false, Vector3.Zero) });
		_wildlife.Away = Capture.Option("--animals") == "none"; // to measure what they cost
		if (Capture.Option("--animals") is { } animals and not "none" && Capture.Option("--shots") is { } zoo) _animalTour = new AnimalTour(zoo, animals);
		if (Capture.Option("--film") is { } film && Capture.Option("--shots") is { } reel)
			_trailer = new Trailer(reel, film, new Trailer.Set(GetViewport(), _explorer, _atmosphere, island, _homes, _people, _wildlife, _fleet, planting, _fields[3..], _lumber));
		if (saved != null && Capture.Spots().Length == 0) Embark(saved.Player);
		_settlement = village;
		_island = island;
		if (_saves != null)
		{
			GD.Print($"{(saved == null ? "new world" : $"world of {saved.Saved:yyyy-MM-dd HH:mm}")}, kept in {_saves.Where}");
			Take(); // the first time takes longest, and here nobody notices
			if (_saves.Problem != "") Say(_saves.Problem, 20);
		}
		if (Capture.Option("--remember") is { } remember && Capture.Option("--shots") is { } diary) _saveTour = new SaveTour(diary, remember, _saves!, Take, _voyages!, _homes, _gear, _pack, _belongings, _sawmill, _furniture, _skills, _market, _forge) { Catches = _catches };
	}

	// ---------------------------------------------------------------- saving

	private SaveTour? _saveTour;

	/// <summary>Everything as it is now. Copies, so that it can be written on another thread; only the factions are not, see <see cref="Voyages.Held"/>.</summary>
	private SaveGame Take()
	{
		var ship = _fleet.Aboard;
		var on = ship == null ? null : _voyages?.Name(ship) ?? _fleet.Name(ship);
		if (on != null)
		{
			on.Helm = _fleet.AtHelm;
			on.At = Numbers.Of(on.Helm ? ship!.Model.Helm.Stand : ship!.Transform.AffineInverse() * _explorer.Feet);
			on.Yaw = _explorer.RotationDegrees.Y - Mathf.RadToDeg(ship.Yaw);
		}
		return new SaveGame
		{
			Format = SaveGame.Kind, Version = SaveGame.Newest, Seed = Seed, Saved = DateTime.Now,
			World = new()
			{
				Sky = new(_atmosphere.Hour, _atmosphere.Speed, _atmosphere.CloudCover),
				Earth = _island!.Works!.Store(), Felled = _planting.Store(), Wood = _lumber.Store(), Picked = _pickings.Store(), Ore = _miner.Store(),
				Caves = _caves.All.ToDictionary(c => c.Name.ToString(), c => c.Store()), Doors = _homes.Store(), Boats = _fleet.Store(), Dropped = _belongings.Store(), Furniture = _furniture.Store(), Saw = _sawmill.Store(), Factions = _voyages?.Store(), Market = _market.Store(), Forge = _forge.Store(),
			},
			Player = new()
			{
				Feet = Numbers.Of(_explorer.Feet), Yaw = _explorer.RotationDegrees.Y, Pitch = _explorer.RotationDegrees.X, Flying = _explorer.Flying, On = on,
				Items = _pack.Store(_miner.OnTheWay), Tools = _gear.Store(), Finish = _gear.StoreFinish(), Spares = _gear.StoreSpares(), Smith = _gear.StoreWork(), Skills = _skills.Store(), Coins = _pack.Coins, Hand = _hands.Chosen, Caught = _catches.Store(),
			},
		};
	}

	/// <summary>Back on the boat, wherever she is by now.</summary>
	private void Embark(SaveGame.PlayerPart player)
	{
		if (player.On is not { } on || ((on.Port != null ? _voyages?.Find(on) : _fleet.Find(on)) is not { } ship)) return;
		_explorer.Stand(ship.Transform * Numbers.Vector(on.At));
		if (on.Helm) _fleet.TakeHelm(ship);
		_explorer.Face(on.Yaw + Mathf.RadToDeg(ship.Yaw), player.Pitch);
	}

	private void Save()
	{
		if (_saves == null || _island == null || _curtain.Visible) return;
		_unsaved = 0;
		_saves.Write(Take());
	}

	private int _saidIn;
	private void Say(string what, float seconds) => (_notice, _noticed, _saidIn) = (what, seconds, _frame);

	/// <summary>Leaves the game, but not before the world is on the disk.</summary>
	private void Leave()
	{
		Save();
		_saves?.Finish();
		GetTree().Quit();
	}

	public override void _Notification(int what)
	{
		if (what != NotificationWMCloseRequest) return;
		Save();
		_saves?.Finish();
	}

	/// <summary>A new world. The old one is put aside, not deleted.</summary>
	private void StartOver()
	{
		if (_saves == null) { Say("This world isn't being saved, so there is nothing to put aside", 6); return; }
		if (_sure <= 0) { _sure = 6; Say("Start a new world? This one will be put aside. F9 again to do it", 6); return; }
		Save();
		if (_saves.PutAside() is not { } name) { Say(_saves.Problem != "" ? _saves.Problem : "This world could not be put aside, so nothing was changed", 12); return; }
		GD.Print($"the old world is now {name}");
		GetTree().ReloadCurrentScene();
	}

	public override void _Process(double delta)
	{
		if (_island == null) { _text.Text = "BadVeggies World\n\n" + _progress; return; }
		float step = Math.Min((float)delta, 0.1f);
		_frame++;
		if (_boatTour == null && _voyageTour == null && !_curtain.Visible) { _voyages?.Update(step, _explorer.Position); _fleet.Update(step); }
		if (_capture == null && !_fleet.AtHelm) _explorer.Move(step);
		float surface = Swell.At(_island, _explorer.GlobalPosition.X, _explorer.GlobalPosition.Z);
		_atmosphere.Depth = Math.Max(surface - _explorer.GlobalPosition.Y, 0);
		bool fresh = _island.WaterAt(_explorer.GlobalPosition.X, _explorer.GlobalPosition.Z) > 0;
		_waterMaterial.SetShaderParameter("surface", fresh ? 0 : surface);
		_freshMaterial.SetShaderParameter("surface", fresh ? surface : -1000);
		_water.Position = _explorer.GlobalPosition with { Y = 0 };
		_caves.Update(_explorer, step);
		_atmosphere.Room = _caves.LightAt(_explorer.GlobalPosition) ?? _homes.LightAt(_explorer.GlobalPosition);
		_atmosphere.Buried = _caves.Deep;
		_atmosphere.Advance(step);
		_waterMaterial.SetShaderParameter("water_light", _atmosphere.WaterLight);
		_shafts.Update(_explorer.GlobalPosition, _atmosphere.Depth, _atmosphere.WaterLight);
		_freshMaterial.SetShaderParameter("water_light", _atmosphere.WaterLight);
		var viewer = _explorer.GlobalPosition;
		RenderingServer.GlobalShaderParameterSet("viewer", viewer);
		_riverStones.Tell(_freshMaterial, viewer);
		_terrain.Update(viewer);
		_village.Update(viewer, step);
		_homes.Update(viewer, step);
		bool loading = _curtain.Visible;
		foreach (var field in _fields) field.Update(viewer, loading ? 400 : 24);
		_wildlife.Update(viewer, _explorer.Flying, _atmosphere.Hour, loading ? 0 : step);
		_people.Update(viewer, _atmosphere.Hour, loading ? 0 : step);
		bool settled = _fields.All(f => f.Settled);
		if (loading)
		{
			_text.Text = "BadVeggies World\n\nPlanting the forest";
			if (settled && _frame > 5) _curtain.Visible = false;
			return;
		}
		if (_capture != null)
		{
			_text.Visible = false;
			if (_saveTour != null) { _saveTour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _farm, _picker, _lodes, _miner, _digger, _lumber, _fleet, _caves, settled); return; }
			if (_trailer != null) { _trailer.Step(settled); return; }
			if (_digTour != null) { _digTour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _landmarks, _lodes, _miner, _digger, _lumber, Stats, settled); return; }
			if (_tour != null) { _tour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _fields[3..], _lumber, settled); return; }
			if (_iconTour != null) { _iconTour.Step(_explorer.Position); return; }
			if (_pickTour != null) { _pickTour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _farm, _picker, _lumber, _pickings, _pack, settled); return; }
			if (_animalTour != null) { _animalTour.Step(GetViewport(), _explorer, _atmosphere, _island, _wildlife, settled); return; }
			if (_peopleTour != null) { _peopleTour.Step(GetViewport(), _explorer, _atmosphere, _island, _homes, _people, settled); return; }
			if (_houseTour != null) { _houseTour.Step(GetViewport(), _explorer, _atmosphere, _island, _settlement, _homes, settled); return; }
			if (_voyageTour != null) { _voyageTour.Step(GetViewport(), _explorer, _atmosphere, _island, _fleet, _voyages!, Stats, settled); return; }
			if (_boatTour != null) { _boatTour.Step(GetViewport(), _explorer, _atmosphere, _island, _fleet, settled); return; }
			_capture.Step(GetViewport(), _explorer, _atmosphere, _island, settled, Stats);
			return;
		}
		// "--press N,O,Q" presses keys one after another, two seconds apart, to see that they work. "Close" is the button of the window. Then it stops.
		if (Capture.Option("--press") is { } keys && (_pressed += step) > 2)
		{
			_pressed = 0;
			string[] names = keys.Split(',');
			GD.Print($"{(_press == 0 ? "start" : names[_press - 1])}: at {_explorer.Position.Round()} flying {_explorer.Flying}, says \"{_hint.Text.Replace("\n", " / ")}\"");
			if (_press >= names.Length) { GetTree().Quit(); return; }
			if (names[_press] == "Close") { GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest); _press++; return; }
			// "Wait:20" gives something time, "Hold:6" keeps the left button down that long, "Shot:name" writes a picture beside the save.
			string[] parts = names[_press].Split(':');
			if (parts[0] == "Wait") { _pressed = 2 - float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture); _press++; return; }
			if (parts[0] == "Hold")
			{
				Pointer.Taken = true;
				_pressed = 2 - float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
				Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
				GetTree().CreateTimer(float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)).Timeout += () => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false });
				_press++;
				return;
			}
			if (parts[0] == "Face") // "Face:tree" and "Face:ore" walk up to the nearest one
			{
				var here = _explorer.Feet;
				var (goal, wide) = parts[1] == "tree" ? _planting.Around(here, 60).Where(t => t.Species.Chopped != null).Select(t => (t.Transform.Origin, t.Species.Chopped!.Radius * t.Transform.Basis.Scale.Y)).MinBy(t => t.Origin.DistanceTo(here))
					: _lodes.All.Where(l => !l.Hidden).Select(l => (l.At.Origin, l.Radius - 1.7f)).MinBy(l => l.Origin.DistanceTo(here));
				var stand = goal + ((here - goal) with { Y = 0 }).Normalized() * (wide + 1.2f);
				_explorer.Stand(stand with { Y = _island.HeightAt(stand.X, stand.Z) });
				_explorer.LookAt(goal + Vector3.Up * (parts[1] == "tree" ? 1.2f : 0.6f));
				_press++;
				return;
			}
			if (parts[0] == "Aim") // "Aim:chest:birch" looks at the nearest one somebody built
			{
				if (_furniture.All.Where(f => f.Design.Id == parts[1] && f.Wood.Id == parts[2]).MinBy(f => f.Node.Position.DistanceTo(_explorer.Feet)) is { } piece) _explorer.LookAt(piece.Node.Position + Vector3.Up * 0.38f);
				else GD.Print($"no {parts[2]} {parts[1]} anywhere");
				_press++;
				return;
			}
			if (parts[0] is "Tap" or "Walk") // "Tap:E:0.2" goes on that soon after the key, "Walk:1.5" holds W that long
			{
				float time = float.Parse(parts[^1], System.Globalization.CultureInfo.InvariantCulture);
				var which = parts[0] == "Walk" ? Key.W : OS.FindKeycodeFromString(parts[1]);
				Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = which, Keycode = which, Pressed = true });
				GetTree().CreateTimer(time).Timeout += () => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = which, Keycode = which, Pressed = false });
				_pressed = 2 - time;
				_press++;
				return;
			}
			if (parts[0] == "Enter") // "Enter:Tavern" stands in the middle of its first room
			{
				var (_, inside, at) = _homes.All.First(h => h.Model.StartsWith(parts[1]));
				_explorer.Stand(at * inside.Rooms.First().Middle);
				_press++;
				return;
			}
			if (parts[0] == "Give") { _pack.Add(parts[1], int.Parse(parts[2])); _press++; return; } // "Give:oak_plank:20"
			if (parts[0] == "Meet") // "Meet:merchant" stands in front of somebody
			{
				var who = _people.Everyone.First(p => p.Model.Name == parts[1]);
				_explorer.Stand(who.Position + new Vector3(MathF.Sin(who.Yaw), 0, MathF.Cos(who.Yaw)) * 1.6f);
				_explorer.LookAt(who.Position + Vector3.Up * 1.3f);
				_press++;
				return;
			}
			if (parts[0] == "Forge") // "Forge:anvil", or bellows, or fire: stands there and looks at it
			{
				var (feet, look) = _forge.Stance(parts[1]);
				_explorer.Stand(feet);
				_explorer.LookAt(look);
				_press++;
				return;
			}
			if (parts[0] == "Fish") // "Fish:river:1.5" stands at the nearest shore of such water, so deep where a cast lands; "Fish:itself" lets it be reeled in by itself
			{
				if (parts[1] is "near" or "bite" or "fight" or "pull" or "caught") { _pressed = 1.95f; if (_fishing.State != parts[1]) return; } // waits for that
				else if (parts[1] == "boat") // "Fish:boat:12:warm" on a sloop where the sea is that deep
				{
					var ship = _fleet.Ships.First(s => s.Led == null && s.Model.Kind == "sloop");
					var spots = Enumerable.Range(0, 4000).Select(k => new Vector2(MathF.Cos(k * 2.4f), MathF.Sin(k * 2.4f)) * (2300 + k * 0.42f));
					ship.Put(spots.First(p => _island.DepthAt(p.X, p.Y) is var deep && deep > int.Parse(parts[2]) && deep < int.Parse(parts[2]) + 15 && _fishing.WaterAt(p.X, p.Y) == parts[3]), 0);
					_fleet.Board(ship);
					_explorer.Face(Mathf.RadToDeg(ship.Yaw) + 90, -12);
				}
				else if (parts[1] == "only") Fish.Load(System.Text.Json.JsonSerializer.Serialize(Fish.All.Where(f => f.Id == parts[2]), SaltAndTimber.Json.Options)); // "Fish:only:pike": nothing else bites
				else if (parts[1] == "itself") _fishing.ByItself = !_fishing.ByItself;
				else if (_fishing.Shore(parts[1], _explorer.Feet, float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)) is { } shore) { _explorer.Stand(shore.Feet); _explorer.LookAt(shore.Look); }
				else GD.Print($"no {parts[1]} that deep near a shore");
				_press++;
				return;
			}
			if (parts[0] == "Learn") { _skills.Learn(parts[1], float.Parse(parts[2])); _press++; return; } // "Learn:woodworking:500"
			if (parts[0] == "Wheel") // turns what is about to be put down
			{
				for (int k = 0; k < Math.Abs(int.Parse(parts[1])); k++) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = int.Parse(parts[1]) > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true });
				_press++;
				return;
			}
			if (parts[0] == "Go") { float gx = float.Parse(parts[1]), gz = float.Parse(parts[2]); _explorer.Stand(new Vector3(gx, _island.HeightAt(gx, gz), gz)); _press++; return; }
			if (parts[0] == "Look") { _explorer.Face(_explorer.RotationDegrees.Y + float.Parse(parts[1]), float.Parse(parts[2])); _press++; return; } // turns by so much, looks up or down so far
			if (parts[0] == "Log") // "Log:oak_a:1" puts one on the shoulder, from the nearest tree of that kind
			{
				var tree = Enumerable.Range(1, 40).SelectMany(r => _planting.Around(_explorer.Feet, r * 40).Where(t => t.Species.Name == parts[1])).FirstOrDefault();
				if (tree == null) { GD.Print($"no {parts[1]} anywhere near"); _press++; return; }
				_planting.Fell(tree, _fields[3..]);
				_lumber.Shoulder(tree, int.Parse(parts[2]));
				_press++;
				return;
			}
			if (parts[0] == "Point") { var spot = new Vector2(float.Parse(parts[1]), float.Parse(parts[2])); Input.ParseInputEvent(new InputEventMouseMotion { Position = spot, GlobalPosition = spot, Relative = Vector2.One }); _press++; return; } // the mouse goes there
			if (parts[0] == "Click") // "Click:640:360" is the left button there, for windows
			{
				var where = new Vector2(float.Parse(parts[1]), float.Parse(parts[2]));
				Input.ParseInputEvent(new InputEventMouseMotion { Position = where, GlobalPosition = where });
				foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = where, GlobalPosition = where });
				_press++;
				return;
			}
			if (parts[0] == "Shot") { GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(_saves!.Where)!, parts[1] + ".png")); if (parts.Length > 2) _pressed = 2 - float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture); _press++; return; }
			bool control = names[_press].StartsWith("Ctrl+");
			var code = OS.FindKeycodeFromString(names[_press++][(control ? 5 : 0)..]);
			foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = code, Keycode = code, CtrlPressed = control, Pressed = down });
		}
		if ((_unsaved += step) > 60 && _saves?.Writing == false) Save();
		_noticed -= step;
		_sure -= step;
		_fleet.Reach();
		_forge.Look(Window == null && !_explorer.Gliding && !_explorer.Flying && !_fleet.AtHelm && _lumber.Carried == null && !_furniture.Busy);
		_smithy.Update(_forge.Aim);
		_forge.Work(step, _smithy.Hint != "" || _smithy.Open);
		_trading.Update(step);
		bool window = Window != null;
		(_explorer.Held, _explorer.Laden) = (window, _pack.TooHeavy);
		if (window) _lumber.LetGo();
		bool walks = !_explorer.Gliding && !_fleet.AtHelm && !_explorer.Flying && !_explorer.Swimming;
		if (!walks) _lumber.PutDown();
		_lumber.Carry(walks && !window);
		_sawmill.Work(step, walks && !window);
		_furniture.Update(step, walks && !window && _lumber.Carried == null && !_sawmill.Busy);
		_belongings.Look(walks && !window && _lumber.Carried == null);
		bool full = _lumber.Carried != null || _sawmill.Busy || _forge.Busy || _furniture.Busy;
		if (full) _lumber.LetGo();
		_explorer.Laden |= _lumber.Carried != null;
		// What they chose stays chosen, but it is only in their hands while these are free.
		bool rest = window || full || _explorer.Gliding || _fleet.AtHelm || _explorer.Flying;
		if (rest) { _lumber.LetGo(); _digger.Rest(step); }
		else { _digger.Aim(step); _digger.Work(step); }
		_hotbar.Able = !rest;
		_hotbar.Visible = !window && _help > 0 && !_explorer.Gliding && !_fleet.AtHelm && !_explorer.Flying;
		_lumber.Work(step, rest);
		_fishing.Work(step, !rest && !_explorer.Swimming);
		// The spade needs the right button itself.
		if (!_explorer.Gliding && !_fleet.AtHelm) { _picker.Work(step, window || full || !_explorer.Flying && _hands.Held == Craft.Spade); _homes.Look(viewer, -_explorer.GlobalBasis.Z); }
		_hint.Text = _help == 0 || window ? "" : _fleet.AtHelm ? _fleet.Hint : _explorer.Gliding ? "" : string.Join("\n", ((string[])[_fleet.Hint, _smithy.Hint, _trading.Hint, _forge.Hint, _explorer.Flying || _trading.Hint != "" || _forge.Hint != "" || _smithy.Hint != "" || _smithy.Open || _furniture.Wanted || _furniture.Busy ? "" : _homes.Hint, _fishing.Hint, _digger.Hint, _furniture.Busy ? "" : _sawmill.Hint, _trading.Hint != "" ? "" : _furniture.Hint, _sawmill.Hint != "" || _furniture.Hint != "" ? "" : _belongings.Hint, _sawmill.Hint != "" || _furniture.Hint != "" ? "" : _lumber.LogHint, _lumber.Hint, _picker.Hint]).Where(h => h != ""));
		if (_noticed > 0) _hint.Text = _notice;
		else if (_saves?.Problem is { Length: > 0 } trouble) _hint.Text = trouble + (_hint.Text == "" ? "" : "\n" + _hint.Text);
		_inventory.Quiet = _help == 0;
		_text.Visible = !window;
		if (_frame % 10 == 0) _text.Text = _help == 0 ? "" : Stats() + (_help == 1 ? Help : "");
	}

	/// <summary>The window that is open, if any.</summary>
	private Dialog? Window => ((Dialog[])[_smithy, _trading, _forging, _inventory, _carpentry, _chest]).FirstOrDefault(d => d.Open);

	private void Visit(Viewpoint spot)
	{
		_fleet.Leave();
		_explorer.Place(spot.Resolve(_island!), spot.Yaw, spot.Pitch);
		_explorer.Flying = spot.Above is > 3 or < 0;
		_explorer.Gliding = false;
		_atmosphere.Hour = spot.Hour;
	}

	/// <summary>In front of the next ship that is at sea now, high enough to see her come.</summary>
	private void Meet()
	{
		if (_voyages?.Next() is not { } ship) return;
		_fleet.Leave();
		var at = ship.Position with { Y = 9 } + ship.Bow * 75 + new Vector3(ship.Bow.Z, 0, -ship.Bow.X) * 30;
		var to = ship.Position - at;
		_explorer.Place(at, Mathf.RadToDeg(MathF.Atan2(-to.X, -to.Z)), -5);
		(_explorer.Flying, _explorer.Gliding) = (true, false);
	}

	/// <summary>In front of the blacksmith, where there is room to stand.</summary>
	private void Call()
	{
		var smith = _people.Everyone.First(p => p.Model.Name == "smith");
		_fleet.Leave();
		(_explorer.Flying, _explorer.Gliding) = (false, false);
		bool inside = _homes.LightAt(smith.Position + Vector3.Up) != null;
		float best = float.MaxValue;
		var feet = smith.Position;
		for (int k = 0; k < 48; k++)
		{
			float turn = k % 16 * MathF.Tau / 16, far = 1.6f + k / 16 * 0.4f;
			var p = _homes.PushOut(smith.Position + new Vector3(MathF.Sin(smith.Yaw + turn), 0, MathF.Cos(smith.Yaw + turn)) * far, 1);
			float off = Math.Abs(new Vector2(p.X - smith.Position.X, p.Z - smith.Position.Z).Length() - 1.9f) + Math.Abs(Mathf.AngleDifference(turn, 0.9f)) * 0.2f;
			if ((_homes.LightAt(p + Vector3.Up) != null) == inside && off < best) (best, feet) = (off, p);
		}
		var to = smith.Position - feet;
		_explorer.Stand(feet with { Y = _people.Floor(feet) });
		_explorer.Face(Mathf.RadToDeg(MathF.Atan2(-to.X, -to.Z)), -8);
	}

	private string Stats()
	{
		var view = GetViewport().GetViewportRid();
		return $"{Engine.GetFramesPerSecond():0} fps   GPU {RenderingServer.ViewportGetMeasuredRenderTimeGpu(view):0.0} ms   {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws   "
			+ $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} M triangles   {_wildlife.Shown} animals   {_people.Shown} people   {(int)_atmosphere.Hour:00}:{(int)(_atmosphere.Hour % 1 * 60):00}   {_explorer.Position.Y:0} m";
	}

	private const string Help = "\n\nclick   look around, then use what you hold          1 to 8 or the wheel   take a tool          Q   put it away          right click   pick          Esc   free the mouse, again to quit\nWASD   move          Shift   faster          Space   jump          E   open or close a door, forge a tool, board a boat, take the helm, talk to the smith or the merchant, lift a log\nF   fly or walk  (Q E down and up, also under water; wheel sets speed)\nG   glide by itself\nCtrl and 0 to 9   viewpoints          R   the reef          N   the next ship at sea          O   the next vein of ore          K   the next cave          B   the blacksmith\nJ   the saw bench          M   build from planks          I or Tab   what you carry          L   lantern\nWith the spade: left digs, right raises, middle levels to your feet\nWith the fishing rod: hold and let go to cast, click when the float goes under, then reel in while the fish rests\n[ ]   time of day          T   let time pass\nC   more clouds, then none\nF5   save (it also happens every minute, and when you leave)          F9   start a new world\nF12   screenshot          H   hide this";

	public override void _UnhandledKeyInput(InputEvent e)
	{
		if (_island == null || e is not InputEventKey { Pressed: true } key) return;
		switch (key.PhysicalKeycode)
		{
			case Key.Bracketleft: _atmosphere.Hour -= 0.1f; break;
			case Key.Bracketright: _atmosphere.Hour += 0.1f; break;
		}
		if (key.Echo) return;
		switch (key.PhysicalKeycode)
		{
			case Key.Escape:
				if (Window is { } open) open.Show(false);
				else if (_furniture.Leave()) { }
				else if (Pointer.Taken) Pointer.Taken = false;
				else Leave();
				break;
			case Key.I or Key.Tab: if (Window == null || _inventory.Open) _inventory.Toggle(); break;
			case Key.E or Key.M when Window is { } shown && shown != _smithy: shown.Show(false); break;
			case not (Key.F12 or Key.H) when Window is { } above && above != _smithy: break;
			case not (Key.F12 or Key.H or Key.E or Key.Key1 or Key.Key2 or Key.Key3) when _smithy.Open: break;
			case Key.E when !_explorer.Flying: if (!_smithy.Use() && !_trading.Use() && !_forge.Use() && !_furniture.Use() && !_sawmill.Use() && !_belongings.Use() && !_lumber.Use() && !_fleet.Use()) _homes.Use(_explorer.GlobalPosition); break;
			case Key.M when !_furniture.Leave():
				if (_explorer.Flying || _explorer.Gliding || _explorer.Swimming || _fleet.Aboard != null) Say("You can only build while you stand on the ground", 4);
				else if (_lumber.Carried != null) Say("Put the log down first", 4);
				else _carpentry.Toggle();
				break;
			case Key.X: if (!_furniture.TakeApart()) _fleet.GoAshore(); break;
			case Key.V: _fleet.LookFromOutside(); break;
			case Key.F: _fleet.Leave(); _explorer.Flying = !_explorer.Flying; _explorer.Gliding = false; break;
			case Key.G: _fleet.Leave(); _explorer.Gliding = !_explorer.Gliding; _explorer.Flying = true; break;
			case Key.T: _atmosphere.Speed = _atmosphere.Speed > 0 ? 0 : 0.1f; break;
			case Key.C: _atmosphere.CloudCover = _atmosphere.CloudCover > 0.65f ? 0.2f : _atmosphere.CloudCover + 0.1f; break;
			case Key.H: _help = (_help + 1) % 3; break;
			case Key.F5:
				Save();
				_saves?.Finish();
				Say(_saves == null ? "This world isn't being saved" : _saves.Problem != "" ? _saves.Problem : "Saved", 3);
				break;
			case Key.F9: StartOver(); break;
			case Key.F12:
				string file = ProjectSettings.GlobalizePath($"res://screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
				GetViewport().GetTexture().GetImage().SavePng(file);
				GD.Print(file);
				break;
			case >= Key.Key1 and <= Key.Key3 when _smithy.Open: _smithy.Choose((int)(key.PhysicalKeycode - Key.Key0)); break;
			case >= Key.Key1 and <= Key.Key8 when !key.CtrlPressed: if (_hotbar.Able) _hands.Choose((int)(key.PhysicalKeycode - Key.Key1)); break;
			case >= Key.Key0 and <= Key.Key9 when key.CtrlPressed:
				var spot = Viewpoints.All[key.PhysicalKeycode == Key.Key0 ? 9 : (int)(key.PhysicalKeycode - Key.Key1)];
				Visit(spot);
				break;
			case Key.L: _caves.Light(); break;
			case Key.K:
				var cave = _caves.All[_nextCave++ % _caves.All.Count];
				_fleet.Leave();
				(_explorer.Flying, _explorer.Gliding) = (false, false);
				var doorstep = cave.Mouth + cave.Basis.Z * 9;
				_explorer.Stand(doorstep with { Y = _island.HeightAt(doorstep.X, doorstep.Z) });
				_explorer.Face(Mathf.RadToDeg(cave.Rotation.Y), 2);
				break;
			case Key.B: Call(); break;
			case Key.J:
				_fleet.Leave();
				(_explorer.Flying, _explorer.Gliding) = (false, false);
				_explorer.Stand(_sawmill.Stance with { Y = _island.HeightAt(_sawmill.Stance.X, _sawmill.Stance.Z) });
				_explorer.LookAt(_sawmill.Middle);
				break;
			case Key.R: Visit(Viewpoints.Reef); break;
			case Key.N: Meet(); break;
			case Key.Q when _hotbar.Able: _hands.Toggle(); break;
			case Key.O:
				var lode = _lodes.All[_nextLode++ % _lodes.All.Count];
				var beside = lode.At.Origin + new Vector3(0, 0, lode.Radius + 3);
				_fleet.Leave();
				(_explorer.Flying, _explorer.Gliding) = (false, false);
				_explorer.Stand(beside with { Y = _island.HeightAt(beside.X, beside.Z) });
				_explorer.Face(0, -18);
				break;
		}
	}

	public override void _ExitTree()
	{
		_saves?.Finish();
		foreach (var field in _fields) field.Dispose();
		_wildlife?.Dispose();
	}
}
