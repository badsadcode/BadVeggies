using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using BadVeggies.Core;

namespace BadVeggies.App;

/// <summary>Builds a row per entry in <see cref="PlantParameters"/>, so new parameters show up without touching the UI.</summary>
public sealed class ParameterPanel : StackPanel
{
    private const string LockIcon = "M4 6V4a4 4 0 0 1 8 0v2h1v9H3V6h1zm2 0h4V4a2 2 0 0 0-4 0v2z";

    private readonly List<Action<PlantRecipe>> _refresh = [];
    private bool _updating;

    public void Bind(EditorSession session)
    {
        foreach (var group in PlantParameters.All.GroupBy(p => p.Group))
        {
            var title = Title(group.Key);
            Children.Add(title);
            if (group.Key == "Shape") Children.Add(SeedRow(session));
            if (group.Key == "Colour") foreach (var row in ColorRows(session)) Children.Add(row);
            if (group.Key == "Shape")
                Children.Add(ChoiceRow(session, "Climbs on", r => (int)r.Vine - 1, (r, i) => r.Vine = (VineForm)(i + 1), ["Wall", "Pillar", "Ground", "Hangs down", "Nothing, in water"], r => r.Vine != VineForm.None));
            if (group.Key == "Fruit")
            {
                Children.Add(ChoiceRow(session, "Shape", r => (int)r.FruitShape, (r, i) => r.FruitShape = (FruitShape)i, Enum.GetNames<FruitShape>(), PlantParameters.HasFruit));
                Children.Add(ChoiceRow(session, "Grows", r => (int)r.FruitPlace, (r, i) => r.FruitPlace = (FruitPlace)i,
                    ["All over", "Along stems", "On stem ends", "On the ground", "In the soil"], PlantParameters.HasFruit));
            }
            if (group.Key == "Foliage")
                Children.Add(ChoiceRow(session, "Leaves", r => (int)r.LeafShape, (r, i) => r.LeafShape = (LeafShape)i, Enum.GetNames<LeafShape>(), r => r.Foliage is FoliageKind.Clumps or FoliageKind.Fronds or FoliageKind.Vine));
            foreach (var p in group) Children.Add(Row(session, p));
            var members = group.ToList();
            _refresh.Add(r => title.IsVisible = members.Any(p => p.AppliesTo(r)));
        }
        session.RecipeChanged += () => Refresh(session.Recipe);
    }

    private void Refresh(PlantRecipe recipe)
    {
        _updating = true;
        foreach (var refresh in _refresh) refresh(recipe);
        _updating = false;
    }

    private Grid Row(EditorSession session, PlantParameter p)
    {
        int decimals = p.Step >= 1 ? 0 : p.Step >= 0.01f ? 2 : 3;
        var slider = new Slider { Minimum = 0, Maximum = 1 };
        var box = Number((decimal)p.Min, (decimal)p.Max, (decimal)p.Step, "F" + decimals);
        // Sizes span grass to oak: a squared slider gives small values enough travel.
        bool curved = p.Min >= 0 && p.Max / MathF.Max(p.Step, 1e-6f) > 150;
        slider.ValueChanged += (_, e) =>
        {
            if (_updating) return;
            float t = (float)e.NewValue;
            float value = p.Min + (p.Max - p.Min) * (curved ? t * t : t);
            session.Edit(p.Key, r => p.SetClamped(r, value));
        };
        box.ValueChanged += (_, e) =>
        {
            if (!_updating && e.NewValue is { } v) session.Edit(p.Key, r => p.SetClamped(r, (float)v));
        };
        var row = Layout(p.Label, slider, box, Lock(session, p.Key, p.Label));
        _refresh.Add(r =>
        {
            row.IsVisible = p.AppliesTo(r);
            float value = p.Get(r), t = Math.Clamp((value - p.Min) / (p.Max - p.Min), 0, 1);
            slider.Value = curved ? MathF.Sqrt(t) : t;
            box.Value = Math.Clamp(Math.Round((decimal)value, decimals), (decimal)p.Min, (decimal)p.Max);
        });
        return row;
    }

    private Grid ChoiceRow(EditorSession session, string label, Func<PlantRecipe, int> get, Action<PlantRecipe, int> set, string[] names, Func<PlantRecipe, bool> applies)
    {
        var box = new ComboBox { ItemsSource = names, HorizontalAlignment = HorizontalAlignment.Stretch };
        Avalonia.Automation.AutomationProperties.SetName(box, label);
        box.SelectionChanged += (_, _) => { if (!_updating && box.SelectedIndex >= 0) session.Edit("choice." + label, r => set(r, box.SelectedIndex)); };
        var row = Layout(label, box, null, null);
        _refresh.Add(r => { row.IsVisible = applies(r); box.SelectedIndex = get(r); });
        return row;
    }

    private Grid SeedRow(EditorSession session)
    {
        var box = Number(0, 999_999_999, 1, "0");
        box.ValueChanged += (_, e) => { if (!_updating && e.NewValue is { } v) session.Edit("seed", r => r.Seed = (ulong)v); };
        var next = new Button { Content = "New seed", HorizontalAlignment = HorizontalAlignment.Left };
        next.Click += (_, _) => session.Replace(With(session.Recipe, r => r.Seed = (ulong)Random.Shared.Next(1_000_000)));
        _refresh.Add(r => box.Value = r.Seed);
        return Layout("Seed", next, box, Lock(session, "seed", "Seed"));

        static PlantRecipe With(PlantRecipe source, Action<PlantRecipe> change) { var r = source.Clone(); change(r); return r; }
    }

    private IEnumerable<Control> ColorRows(EditorSession session)
    {
        yield return ColorRow("Stem", r => r.StemColor, (r, c) => r.StemColor = c, r => r.StemForm == StemForm.Tube);
        yield return ColorRow("Upper bark", r => r.StemTopColor == "" ? r.StemColor : r.StemTopColor, (r, c) => r.StemTopColor = c, r => r.StemForm == StemForm.Tube);
        yield return ColorRow("Foliage, low", r => r.FoliageColor, (r, c) => r.FoliageColor = c, r => !PlantParameters.IsBare(r));
        yield return ColorRow("Foliage, high", r => r.FoliageTopColor, (r, c) => r.FoliageTopColor = c, r => !PlantParameters.IsBare(r));
        yield return ColorRow("Petals, spots, lips", r => r.FlowerColor, (r, c) => r.FlowerColor = c, r => PlantParameters.HasFlowers(r) || PlantParameters.HasCups(r));
        yield return ColorRow("Flower heart, flesh", r => r.HeartColor, (r, c) => r.HeartColor = c, r => PlantParameters.HasFlowers(r) || PlantParameters.HasCups(r));
        yield return ColorRow("Fruit", r => r.FruitColor, (r, c) => r.FruitColor = c, PlantParameters.HasFruit);
        yield return ColorRow("Fruit, far end", r => r.FruitTipColor == "" ? r.FruitColor : r.FruitTipColor, (r, c) => r.FruitTipColor = c, PlantParameters.HasFruit);
        yield return ColorRow("Glow", r => r.GlowColor, (r, c) => r.GlowColor = c, r => r.Glow > 0);
        yield return BarkRow();

        Control BarkRow() => ChoiceRow(session, "Bark", r => (int)r.Bark, (r, i) => r.Bark = (BarkKind)i, Enum.GetNames<BarkKind>(), r => r.Style == PlantStyle.Realistic && r.StemForm == StemForm.Tube);

        Control ColorRow(string label, Func<PlantRecipe, string> get, Action<PlantRecipe, string> set, Func<PlantRecipe, bool> applies)
        {
            var picker = new ColorPicker { IsAlphaEnabled = false, HorizontalAlignment = HorizontalAlignment.Left };
            picker.ColorChanged += (_, e) =>
            {
                if (!_updating) session.Edit("color." + label, r => set(r, $"#{e.NewColor.R:X2}{e.NewColor.G:X2}{e.NewColor.B:X2}"));
            };
            var row = Layout(label, picker, null, null);
            _refresh.Add(r => { row.IsVisible = applies(r); picker.Color = Color.Parse(get(r)); });
            return row;
        }
    }

    private static ToggleButton Lock(EditorSession session, string key, string label)
    {
        var button = new ToggleButton { Classes = { "lock" }, Content = new PathIcon { Data = Geometry.Parse(LockIcon) } };
        ToolTip.SetTip(button, $"Keep {label.ToLowerInvariant()} when making variations");
        Avalonia.Automation.AutomationProperties.SetName(button, "Lock " + label);
        button.IsCheckedChanged += (_, _) => { if (button.IsChecked == true) session.Locked.Add(key); else session.Locked.Remove(key); };
        return button;
    }

    private static NumericUpDown Number(decimal min, decimal max, decimal step, string format) => new()
    {
        Minimum = min, Maximum = max, Increment = step, FormatString = format, ShowButtonSpinner = false,
        NumberFormat = System.Globalization.NumberFormatInfo.InvariantInfo, MinWidth = 0, MinHeight = 24, Height = 24, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 2),
    };

    private static TextBlock Title(string text) => new() { Text = text, Classes = { "group" } };

    private static Grid Layout(string label, Control main, Control? value, Control? end)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("100,*,62,26"), Margin = new Thickness(0, 1) };
        Place(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, 0);
        Place(main, 1);
        if (value is null) Grid.SetColumnSpan(main, 2);
        else { value.Margin = new Thickness(6, 0, 0, 0); Place(value, 2); }
        if (end is not null) { end.HorizontalAlignment = HorizontalAlignment.Right; Place(end, 3); }
        return grid;

        void Place(Control c, int column)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(c, column);
            grid.Children.Add(c);
        }
    }
}
