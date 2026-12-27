namespace BadVeggies.World;

/// <summary>Something that has a place in the row: a tool from the gear, or else something of its own.</summary>
/// <param name="Name">What its picture in ui/items is called, unless it is a tool.</param>
public sealed record Slot(string Name, Craft? Craft = null);

/// <summary>
/// What somebody could take in hand with one key, and which of it they hold. Nothing here knows about Godot.
/// </summary>
public sealed class Hands
{
    /// <summary>What is in every slot; null is empty. There is room for more than tools.</summary>
    public IReadOnlyList<Slot?> Slots { get; } = [new("axe", Craft.Axe), new("pickaxe", Craft.Pickaxe), new("spade", Craft.Spade), new(Rod), null, null, null, null];
    private const string Rod = "fishing_rod";

    /// <summary>The slot they chose, or -1 with everything put away.</summary>
    public int Chosen { get; private set; } = -1;
    private int _last;

    /// <summary>The tool in the hand, if it is one.</summary>
    public Craft? Held => Chosen < 0 ? null : Slots[Chosen]?.Craft;
    public bool HoldsRod => Chosen >= 0 && Slots[Chosen]?.Name == Rod;
    public Action Changed { get; set; } = () => { };

    /// <summary>Takes what is in a slot, or puts it away if that is in the hand already.</summary>
    public void Choose(int slot) => Set(slot == Chosen ? -1 : slot);

    /// <summary>The next one with something in it, or the one before.</summary>
    public void Step(int by)
    {
        int at = Chosen < 0 && by < 0 ? 0 : Chosen;
        do at = (at + by + Slots.Count) % Slots.Count; while (Slots[at] == null);
        Set(at);
    }

    public void Take(Craft craft) => Set(Number(craft));

    /// <summary>Puts it away, or takes the last one again.</summary>
    public void Toggle() => Set(Chosen < 0 ? _last : -1);

    /// <summary>What to press for a tool, for the screen.</summary>
    public string Key(Craft craft) => $"{Number(craft) + 1}";

    public void Restore(int saved) => Set(saved >= 0 && saved < Slots.Count ? saved : -1);

    private int Number(Craft craft) => Enumerable.Range(0, Slots.Count).First(i => Slots[i]?.Craft == craft);

    private void Set(int slot)
    {
        if (slot >= 0) _last = slot;
        if (slot == Chosen) return;
        Chosen = slot;
        Changed();
    }
}
