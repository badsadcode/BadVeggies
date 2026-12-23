using BadVeggies.Core;

namespace BadVeggies.App;

/// <summary>The document: current recipe, undo history, locks and the generated plant. Knows nothing about controls.</summary>
public sealed class EditorSession
{
    private readonly Stack<PlantRecipe> _undo = new();
    private readonly Stack<PlantRecipe> _redo = new();
    private string? _lastEdit;
    private DateTime _lastEditTime;
    private bool _busy, _dirty;

    public PlantRecipe Recipe { get; private set; } = Species.All[0].Clone();
    public Plant? Plant { get; private set; }
    public OverdrawStats Overdraw { get; private set; }
    public HashSet<string> Locked { get; } = [];
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>The recipe was edited or replaced.</summary>
    public event Action? RecipeChanged;
    /// <summary>A new mesh is ready.</summary>
    public event Action? PlantChanged;
    public event Action<Exception>? Failed;

    /// <summary>Applies one edit. Quick repeats of the same edit (dragging a slider) become one undo step.</summary>
    public void Edit(string key, Action<PlantRecipe> change)
    {
        var next = Recipe.Clone();
        change(next);
        if (next.ToJson() == Recipe.ToJson()) return;
        var now = DateTime.UtcNow;
        if (key != _lastEdit || now - _lastEditTime > TimeSpan.FromSeconds(1)) _undo.Push(Recipe);
        (_lastEdit, _lastEditTime) = (key, now);
        _redo.Clear();
        Set(next);
    }

    public void Replace(PlantRecipe recipe)
    {
        _undo.Push(Recipe);
        _redo.Clear();
        _lastEdit = null;
        Set(recipe.Clone());
    }

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);
    public void Start() => Set(Recipe);

    private void Step(Stack<PlantRecipe> from, Stack<PlantRecipe> to)
    {
        if (!from.TryPop(out var recipe)) return;
        to.Push(Recipe);
        _lastEdit = null;
        Set(recipe);
    }

    private void Set(PlantRecipe recipe)
    {
        Recipe = recipe;
        RecipeChanged?.Invoke();
        _ = Regenerate();
    }

    /// <summary>Generates off the UI thread. While one is running, newer edits collapse into a single rerun.</summary>
    private async Task Regenerate()
    {
        _dirty = true;
        if (_busy) return;
        _busy = true;
        try
        {
            while (_dirty)
            {
                _dirty = false;
                var recipe = Recipe;
                (Plant, Overdraw) = await Task.Run(() =>
                {
                    var plant = Core.Plant.Generate(recipe);
                    return (plant, Rasterizer.MeasureOverdraw(plant.Lods[0].Mesh));
                });
                PlantChanged?.Invoke();
            }
        }
        catch (Exception e) { Failed?.Invoke(e); }
        finally { _busy = false; }
    }
}
