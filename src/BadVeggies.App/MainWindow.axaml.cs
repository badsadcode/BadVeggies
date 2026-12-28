using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BadVeggies.Core;
using BadVeggies.Rendering;
using AvaloniaImage = Avalonia.Controls.Image;

namespace BadVeggies.App;

public sealed partial class MainWindow : Window
{
    private const int MaxBudget = 50000;
    private static readonly FilePickerFileType RecipeType = new("BadVeggies recipe") { Patterns = ["*.veggie.json"] };

    private readonly EditorSession _session = new();
    private readonly List<(Button Button, AvaloniaImage Picture, PlantRecipe Recipe)> _species = [];
    private readonly List<(Button Button, AvaloniaImage Picture)> _variations = [];
    private readonly PlantRecipe?[] _variationRecipes = new PlantRecipe?[6];
    private int _speciesRun, _variationRun;
    private bool _updating;
    private string? _framedSpecies;

    public MainWindow()
    {
        InitializeComponent();
        BuildTiles();
        RegionBox.ItemsSource = Species.Regions.Select(r => r.Region).ToList();
        RegionBox.SelectedIndex = 0;
        ShowRegion();
        RegionBox.SelectionChanged += (_, _) => { ShowRegion(); RefreshSpecies(); };
        Parameters.Bind(_session);
        _session.RecipeChanged += ShowRecipe;
        _session.PlantChanged += ShowPlant;
        _session.Failed += e => Status($"Could not generate the plant: {e.Message}");
        Viewport.Failed += message => Status($"The 3D view stopped: {message}");
        Viewport.FrameRendered += ShowFrame;

        StyleList.ItemsSource = Enum.GetValues<PlantStyle>().Select(s => s == PlantStyle.LowPoly ? "Low-poly" : s.ToString()).ToList();
        StyleList.SelectionChanged += (_, _) =>
        {
            if (_updating || StyleList.SelectedIndex < 0) return;
            _session.Edit("style", r => r.Restyle((PlantStyle)StyleList.SelectedIndex));
            RefreshSpecies();
            Shuffle();
        };
        ConiferList.SelectionChanged += (_, _) =>
        {
            if (_updating || ConiferList.SelectedIndex < 0) return;
            _session.Edit("conifer", r => r.ConiferForm = (ConiferForm)ConiferList.SelectedIndex);
            Shuffle();
        };
        ModeList.SelectedIndex = 0;
        ModeList.SelectionChanged += (_, _) => Viewport.Mode = (ViewMode)Math.Max(ModeList.SelectedIndex, 0);
        LodList.SelectionChanged += (_, _) => { if (LodList.SelectedIndex >= 0) { Viewport.Lod = LodList.SelectedIndex; ShowStats(); } };
        WindBox.IsCheckedChanged += (_, _) => Viewport.Wind = WindBox.IsChecked == true;
        NightBox.IsCheckedChanged += (_, _) => Viewport.Night = NightBox.IsChecked == true;
        ForestBox.IsCheckedChanged += (_, _) => UpdateForest();
        ForestCount.ValueChanged += (_, _) => UpdateForest();
        BudgetSlider.ValueChanged += (_, e) =>
        {
            if (!_updating) SetBudget((int)Math.Round(Mesher.MinimumBudget * Math.Pow(MaxBudget / (double)Mesher.MinimumBudget, e.NewValue)));
        };
        BudgetBox.ValueChanged += (_, e) => { if (!_updating && e.NewValue is { } v) SetBudget((int)v); };
        NameBox.TextChanged += (_, _) => { if (!_updating) _session.Edit("name", r => r.Name = NameBox.Text ?? ""); };
        UndoButton.Click += (_, _) => _session.Undo();
        RedoButton.Click += (_, _) => _session.Redo();
        ShuffleButton.Click += (_, _) => Shuffle();
        OpenButton.Click += async (_, _) => await Guard(Open);
        SaveButton.Click += async (_, _) => await Guard(Save);
        ExportButton.Click += async (_, _) => await Guard(Export);

        _session.Start();
        RefreshSpecies();
        Shuffle();
    }

    private void SetBudget(int budget) => _session.Edit("budget", r => r.TriangleBudget = Math.Clamp(budget, Mesher.MinimumBudget, MaxBudget));

    private void UpdateForest()
    {
        bool on = ForestBox.IsChecked == true;
        ForestCount.IsVisible = on;
        LodList.IsEnabled = !on;
        Viewport.Forest = on ? (int)(ForestCount.Value ?? 1000) : 0;
    }

    // ---------------------------------------------------------------- tiles

    private void ShowRegion()
    {
        SpeciesGrid.Children.Clear();
        _species.Clear();
        foreach (var recipe in Species.Regions[Math.Max(RegionBox.SelectedIndex, 0)].Plants)
        {
            var (button, picture) = Tile(recipe.Species, true);
            button.Click += (_, _) =>
            {
                _session.Replace(recipe.Clone().Restyle(_session.Recipe.Style));
                Shuffle();
            };
            button.Classes.Set("selected", recipe.Species == _session.Recipe.Species);
            SpeciesGrid.Children.Add(button);
            _species.Add((button, picture, recipe));
        }
    }

    private void BuildTiles()
    {
        for (int i = 0; i < _variationRecipes.Length; i++)
        {
            int index = i;
            var (button, picture) = Tile($"Variation {i + 1}", false);
            button.Click += (_, _) =>
            {
                if (_variationRecipes[index] is not { } recipe) return;
                _session.Replace(recipe);
                Shuffle();
            };
            VariationGrid.Children.Add(button);
            _variations.Add((button, picture));
        }
    }

    private static (Button, AvaloniaImage) Tile(string name, bool caption)
    {
        var picture = new AvaloniaImage { Height = caption ? 72 : 88 };
        var content = new StackPanel { Children = { picture } };
        if (caption) content.Children.Add(new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) });
        var button = new Button { Classes = { "tile" }, Content = content, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(button, name);
        return (button, picture);
    }

    private async void RefreshSpecies()
    {
        int run = ++_speciesRun;
        var style = _session.Recipe.Style;
        foreach (var (_, picture, preset) in _species.ToList()) // another region may be picked meanwhile
        {
            var recipe = preset.Clone().Restyle(style);
            var image = await Task.Run(() => Thumbnail(recipe));
            if (run != _speciesRun) return;
            picture.Source = ToBitmap(image);
        }
    }

    private async void Shuffle()
    {
        int run = ++_variationRun;
        var source = _session.Recipe;
        float wildness = (float)WildnessSlider.Value;
        for (int i = 0; i < _variations.Count; i++)
        {
            var recipe = PlantParameters.Mutate(source, wildness, (ulong)Random.Shared.NextInt64(), _session.Locked);
            var image = await Task.Run(() => Thumbnail(recipe));
            if (run != _variationRun) return;
            _variationRecipes[i] = recipe;
            _variations[i].Picture.Source = ToBitmap(image);
        }
    }

    private static Core.Image Thumbnail(PlantRecipe recipe) =>
        Rasterizer.Thumbnail(Mesher.Build(recipe, Skeleton.Grow(recipe), recipe.TriangleBudget), 128);

    private static WriteableBitmap ToBitmap(Core.Image image)
    {
        var bitmap = new WriteableBitmap(new PixelSize(image.Width, image.Height), new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Unpremul);
        using var target = bitmap.Lock();
        for (int y = 0; y < image.Height; y++)
            Marshal.Copy(image.Pixels, y * image.Width * 4, target.Address + y * target.RowBytes, image.Width * 4);
        return bitmap;
    }

    // ---------------------------------------------------------------- display

    private void ShowRecipe()
    {
        var r = _session.Recipe;
        _updating = true;
        if (NameBox.Text != r.Name) NameBox.Text = r.Name;
        StyleList.SelectedIndex = (int)r.Style;
        ConiferPanel.IsVisible = PlantParameters.HasConiferForms(r);
        ConiferList.SelectedIndex = (int)r.ConiferForm;
        BudgetSlider.Value = Math.Log(r.TriangleBudget / (double)Mesher.MinimumBudget) / Math.Log(MaxBudget / (double)Mesher.MinimumBudget);
        BudgetBox.Value = r.TriangleBudget;
        UndoButton.IsEnabled = _session.CanUndo;
        RedoButton.IsEnabled = _session.CanRedo;
        foreach (var (button, _, preset) in _species) button.Classes.Set("selected", preset.Species == r.Species);
        _updating = false;
    }

    private void ShowPlant()
    {
        if (_session.Plant is not { } plant) return;
        Viewport.Show(plant);
        // Keyed on the plant that arrived, not on the click: an older plant may still be in flight, and undo switches species too.
        if (plant.Recipe.Species != _framedSpecies) { _framedSpecies = plant.Recipe.Species; Viewport.Frame(); }
        int selected = Math.Clamp(LodList.SelectedIndex, 0, plant.Lods.Count - 1);
        LodList.ItemsSource = plant.Lods.Select(l => l.Label).ToList();
        LodList.SelectedIndex = selected;
        int used = plant.Lods[0].Mesh.TriangleCount, budget = plant.Recipe.TriangleBudget;
        BudgetBar.Value = used / (double)budget;
        BudgetText.Text = used >= budget * 0.95
            ? $"Uses {used:N0} triangles."
            : $"Uses {used:N0} triangles. More wouldn't visibly improve this plant.";
        ShowStats();
    }

    private void ShowStats()
    {
        if (_session.Plant is not { } plant) return;
        var lod = plant.Lods[Math.Clamp(LodList.SelectedIndex, 0, plant.Lods.Count - 1)];
        var parts = new List<string>
        {
            $"{lod.Label}: {lod.Mesh.TriangleCount:N0} triangles", $"{lod.Mesh.Vertices.Length:N0} vertices", "1 draw call",
            lod.Mesh.Texture is { } t ? $"{t.Width}×{t.Height} texture" : "no texture",
            plant.Lods.Count == 1 ? "used at any distance" : float.IsPositiveInfinity(lod.MaxDistance) ? "used beyond that" : $"used up to {lod.MaxDistance:0} m",
        };
        if (LodList.SelectedIndex <= 0)
        {
            parts.Add($"{_session.Overdraw.Tested:0.0}× overdraw (worst case {_session.Overdraw.Overdraw:0.0}×)");
            if (_session.Overdraw.Wasted > 0.005) parts.Add($"{_session.Overdraw.Wasted:P0} of pixels wasted");
        }
        PlantStats.Text = string.Join("  ·  ", parts);
    }

    private void ShowFrame(FrameStats f, double? gpu)
    {
        string plants = Viewport.Forest > 0 ? $"{f.Visible:N0} of {Viewport.Forest:N0} plants in view  ·  " : "";
        FrameText.Text = (gpu is { } ms ? $"GPU {ms:0.00} ms per frame  ·  " : "") + $"{plants}{f.Triangles:N0} triangles  ·  {f.DrawCalls} draw call{(f.DrawCalls == 1 ? "" : "s")}";
    }

    private void Status(string text)
    {
        StatusText.Text = text;
        StatusText.IsVisible = true;
        DispatcherTimer.RunOnce(() => { if (StatusText.Text == text) StatusText.IsVisible = false; }, TimeSpan.FromSeconds(10));
    }

    // ---------------------------------------------------------------- files

    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidDataException or System.Text.Json.JsonException)
        {
            Status(e.Message);
        }
    }

    private async Task Open()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Open recipe", FileTypeFilter = [RecipeType] });
        if (files.Count == 0) return;
        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        var recipe = PlantRecipe.FromJson(await reader.ReadToEndAsync());
        _framedSpecies = null;
        _session.Replace(recipe);
        RefreshSpecies();
        Shuffle();
    }

    private async Task Save()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save recipe", SuggestedFileName = _session.Recipe.Name + ".veggie.json", FileTypeChoices = [RecipeType],
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(_session.Recipe.ToJson());
        Status($"Saved {file.Name}");
    }

    private async Task Export()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder for the GLB files" });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder) return;
        var recipe = _session.Recipe;
        bool chopped = ChoppedBox.IsChecked == true, pickable = PickableBox.IsChecked == true;
        // Regenerated on purpose: the preview may still be catching up with the last edit.
        var written = await Task.Run(() => PlantExporter.Export(Core.Plant.Generate(recipe), folder, recipe.Name, chopped, pickable));
        Status($"Exported {written.Count} files to {folder}" + (chopped && !Chopper.CanChop(recipe) ? ". No stump and logs: this plant has no trunk to chop." : "")
            + (pickable && !written.Any(f => f.EndsWith("_Fruit.glb")) ? ". Nothing to pick: " + (recipe.Style == PlantStyle.Voxel ? "blocks can't be told apart." : "this plant bears no fruit.") : ""));
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.Control) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Z: _session.Undo(); break;
            case Key.Y: _session.Redo(); break;
            case Key.R: Shuffle(); break;
            case Key.O: await Guard(Open); break;
            case Key.S: await Guard(Save); break;
            case Key.E: await Guard(Export); break;
            default: e.Handled = false; break;
        }
    }
}
