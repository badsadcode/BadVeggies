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
	private readonly Label _basket = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, GrowHorizontal = Control.GrowDirection.Begin, GrowVertical = Control.GrowDirection.Begin };
	private volatile string _progress = "";
	private int _help = 1;
	private int _frame;

	public override void _Ready()
	{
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
		_basket.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
		(_basket.OffsetLeft, _basket.OffsetTop, _basket.OffsetRight, _basket.OffsetBottom) = (-300, -200, -24, -18);
		_basket.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.7f));
		_basket.AddThemeFontSizeOverride("font_size", 17);
		layer.AddChild(_basket);
		_capture = Capture.FromCommandLine();
		RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
		_ = Build();
	}

	private async Task Build()
	{
		try
		{
			string cache = ProjectSettings.GlobalizePath("res://.godot/badveggies_island.bin");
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
		AddChild(_terrain = new Terrain(island, village, albedo, normal));
		AddChild(_village = new SettlementView(village, Quality * 2.5f));
		AddChild(_homes = new Homes(village));
		AddChild(_explorer = new Explorer(island, village, _homes));
		var spot = Capture.Spots() is [var start, ..] ? start : Viewpoints.All[0];
		_explorer.Place(spot.Resolve(island), spot.Yaw, spot.Pitch);
		_explorer.Flying = spot.Above is > 3 or < 0;
		_atmosphere.Hour = spot.Hour;
		_explorer.MakeCurrent();
		ulong opened = Time.GetTicksMsec();
		AddChild(_caves = new Caves(island));
		if (Capture.Option("--caves") != null) GD.Print($"caves loaded in {Time.GetTicksMsec() - opened} ms");
		_caves.Hand(_explorer);
		_explorer.Caves = _caves;
		_terrain.Open(_caves.All);
		foreach (var cave in _caves.All) _terrain.Reshape(island.Works!.Wear(cave.Mouth.X, cave.Mouth.Z, 14, cave.Trodden));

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
		var inRivers = planting.InRivers = _riverStones = new RiverStones(island.Wild, Seed, Quality);
		GD.Print($"{island.Waterways.Courses.Count()} rivers, {island.Waterways.Courses.Sum(c => c[^1].Along) / 1000:0.0} km, {inRivers.Count} stones in them");
		if (Capture.Option("--rivers") != null) inRivers.Describe(island);
		var veins = new PlantField(GetWorld3D().Scenario, Lodes.Cell, Lodes.Range, lodes.Grow);
		AddChild(_miner = new Miner(island, lodes, veins, _explorer));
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
		AddChild(_lumber = new Lumber(island, planting, _pickings, _fields[3..], _explorer, _terrain.HeightMap));
		AddChild(_digger = new Digger(island, village, planting, landmarks, _miner, _lumber, _explorer));
		_miner.Changed = stones.Refresh;
		_digger.Caves = _caves;
		_caves.Drop = _miner.Drop;
		_miner.FloorAt = p => _caves.Under(p + Vector3.Up * 0.3f) is { } cave && cave.Floor(p + Vector3.Up * 0.3f) is var y && float.IsFinite(y) ? y : island.HeightAt(p.X, p.Z);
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
			stones.Refresh();
		};
		if (Capture.Option("--dig") != null && Capture.Option("--shots") is { } pit) _digTour = new DigTour(pit);
		AddChild(_picker = new Picker(planting, farm, _pickings, [_fields[2], _fields[3], _fields[5]], _explorer));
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
		_people.Away = Capture.Option("--people") == "none" || _houseTour != null;
		if (Capture.Option("--people") is { } people and not "none" && Capture.Option("--shots") is { } portraits) _peopleTour = new PeopleTour(portraits, people);
		// The pictures and tours that are older than the living world stay as they were.
		if (_capture == null || Capture.Option("--voyages") != null)
			_voyages = new Voyages(_fleet, island, Capture.Option("--world") ?? "1", 30) { People = _people };
		if (Capture.Option("--voyages") == "all" && Capture.Option("--shots") is { } watch) _voyageTour = new VoyageTour(watch);
		_explorer.Crowd = feet => _people.PushOut(_wildlife.PushOut(feet));
		AddChild(_spray = new Spray(water));
		AddChild(_shafts = new Shafts());
		_wildlife.Splashed = _spray.Burst;
		_wildlife.Away = Capture.Option("--animals") == "none"; // to measure what they cost
		if (Capture.Option("--animals") is { } animals and not "none" && Capture.Option("--shots") is { } zoo) _animalTour = new AnimalTour(zoo, animals);
		if (Capture.Option("--film") is { } film && Capture.Option("--shots") is { } reel)
			_trailer = new Trailer(reel, film, new Trailer.Set(GetViewport(), _explorer, _atmosphere, island, _homes, _people, _wildlife, _fleet, planting, _fields[3..], _lumber));
		_settlement = village;
		_island = island;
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
			if (_trailer != null) { _trailer.Step(settled); return; }
			if (_digTour != null) { _digTour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _landmarks, _lodes, _miner, _digger, _lumber, Stats, settled); return; }
			if (_tour != null) { _tour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _fields[3..], _lumber, settled); return; }
			if (_pickTour != null) { _basket.Text = _picker.Basket; _pickTour.Step(GetViewport(), _explorer, _atmosphere, _island, _planting, _farm, _picker, _lumber, _pickings, settled); return; }
			if (_animalTour != null) { _animalTour.Step(GetViewport(), _explorer, _atmosphere, _island, _wildlife, settled); return; }
			if (_peopleTour != null) { _peopleTour.Step(GetViewport(), _explorer, _atmosphere, _island, _homes, _people, settled); return; }
			if (_houseTour != null) { _houseTour.Step(GetViewport(), _explorer, _atmosphere, _island, _settlement, _homes, settled); return; }
			if (_voyageTour != null) { _voyageTour.Step(GetViewport(), _explorer, _atmosphere, _island, _fleet, _voyages!, Stats, settled); return; }
			if (_boatTour != null) { _boatTour.Step(GetViewport(), _explorer, _atmosphere, _island, _fleet, settled); return; }
			_capture.Step(GetViewport(), _explorer, _atmosphere, _island, settled, Stats);
			return;
		}
		// "--press N,O,Q" presses keys one after another, two seconds apart, to see that they work. Then it stops.
		if (Capture.Option("--press") is { } keys && (_pressed += step) > 2)
		{
			_pressed = 0;
			string[] names = keys.Split(',');
			GD.Print($"{(_press == 0 ? "start" : names[_press - 1])}: at {_explorer.Position.Round()} flying {_explorer.Flying}, says \"{_hint.Text.Replace("\n", " / ")}\"");
			if (_press >= names.Length) { GetTree().Quit(); return; }
			var code = OS.FindKeycodeFromString(names[_press++]);
			foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = down });
		}
		_fleet.Reach();
		if (_explorer.Gliding || _fleet.AtHelm || _explorer.Flying) { _digger.Out = false; _digger.Rest(step); }
		else { _digger.Aim(step); _digger.Work(step); }
		if (!_explorer.Gliding && !_fleet.AtHelm) { _lumber.Work(step, _digger.Busy); _picker.Work(step, _digger.Busy); _homes.Look(viewer, -_explorer.GlobalBasis.Z); }
		_hint.Text = _help == 0 ? "" : _fleet.AtHelm ? _fleet.Hint : _explorer.Gliding ? "" : string.Join("\n", ((string[])[_fleet.Hint, _explorer.Flying ? "" : _homes.Hint, _digger.Hint, _lumber.Hint, _picker.Hint]).Where(h => h != ""));
		_basket.Text = _help == 0 ? "" : string.Join("\n", ((string[])[_miner.Basket, _picker.Basket]).Where(b => b != ""));
		if (_frame % 10 == 0) _text.Text = _help == 0 ? "" : Stats() + (_help == 1 ? Help : "");
	}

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

	private string Stats()
	{
		var view = GetViewport().GetViewportRid();
		return $"{Engine.GetFramesPerSecond():0} fps   GPU {RenderingServer.ViewportGetMeasuredRenderTimeGpu(view):0.0} ms   {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws   "
			+ $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} M triangles   {_wildlife.Shown} animals   {_people.Shown} people   {(int)_atmosphere.Hour:00}:{(int)(_atmosphere.Hour % 1 * 60):00}   {_explorer.Position.Y:0} m";
	}

	private const string Help = "\n\nclick   look around, then chop the tree in front of you          right click   pick          Esc   free the mouse, again to quit\nWASD   move          Shift   faster          Space   jump          E   open or close a door, board a boat, take the helm\nF   fly or walk  (Q E down and up, also under water; wheel sets speed)\nG   glide by itself\n0 to 9   viewpoints          R   the reef          N   the next ship at sea          O   the next vein of ore          K   the next cave\nL   lantern\nQ   take the spade: left digs, right raises, middle levels to your feet\n[ ]   time of day          T   let time pass\nC   more clouds, then none\nF12   screenshot          H   hide this";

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
				if (Input.MouseMode == Input.MouseModeEnum.Captured) Input.MouseMode = Input.MouseModeEnum.Visible;
				else GetTree().Quit();
				break;
			case Key.E when !_explorer.Flying: if (!_fleet.Use()) _homes.Use(_explorer.GlobalPosition); break;
			case Key.X: _fleet.GoAshore(); break;
			case Key.V: _fleet.LookFromOutside(); break;
			case Key.F: _fleet.Leave(); _explorer.Flying = !_explorer.Flying; _explorer.Gliding = false; break;
			case Key.G: _fleet.Leave(); _explorer.Gliding = !_explorer.Gliding; _explorer.Flying = true; break;
			case Key.T: _atmosphere.Speed = _atmosphere.Speed > 0 ? 0 : 0.1f; break;
			case Key.C: _atmosphere.CloudCover = _atmosphere.CloudCover > 0.65f ? 0.2f : _atmosphere.CloudCover + 0.1f; break;
			case Key.H: _help = (_help + 1) % 3; break;
			case Key.F12:
				string file = ProjectSettings.GlobalizePath($"res://screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
				GetViewport().GetTexture().GetImage().SavePng(file);
				GD.Print(file);
				break;
			case >= Key.Key0 and <= Key.Key9:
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
			case Key.R: Visit(Viewpoints.Reef); break;
			case Key.N: Meet(); break;
			case Key.Q when !_explorer.Flying && !_explorer.Gliding: _digger.Out = !_digger.Out; break;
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
		foreach (var field in _fields) field.Dispose();
		_wildlife?.Dispose();
	}
}
