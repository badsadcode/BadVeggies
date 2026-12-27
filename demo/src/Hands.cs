namespace BadVeggies.World;

/// <summary>
/// What somebody could take in hand with one key, and which of it they hold. Nothing here knows about Godot.
/// </summary>
public sealed class Hands
{
    /// <summary>What is in every slot; null is empty. There is room for more than tools.</summary>
    public IReadOnlyList<Craft?> Slots { get; } = [Craft.Axe, Craft.Pickaxe, Craft.Spade, null, null, null, null, null];

    /// <summary>The slot they chose, or -1 with everything put away.</summary>
    public int Chosen { get; private set; } = -1;
    private int _last;

    public Craft? Held => Chosen < 0 ? null : Slots[Chosen];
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

    public void Take(Craft craft) => Set(Slot(craft));

    /// <summary>Puts it away, or takes the last one again.</summary>
    public void Toggle() => Set(Chosen < 0 ? _last : -1);

    /// <summary>What to press for a tool, for the screen.</summary>
    public string Key(Craft craft) => $"{Slot(craft) + 1}";

    public void Restore(int saved) => Set(saved >= 0 && saved < Slots.Count ? saved : -1);

    private int Slot(Craft craft) => Enumerable.Range(0, Slots.Count).First(i => Slots[i] == craft);

    private void Set(int slot)
    {
        if (slot >= 0) _last = slot;
        if (slot == Chosen) return;
        Chosen = slot;
        Changed();
    }
}
