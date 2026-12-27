using Godot;

namespace BadVeggies.World;

/// <summary>
/// Plays short sounds where they happen. The files are in sounds/, which is not in the repository because their licence forbids passing
/// them on by themselves: without them the game is only quieter. Several files of a name, "saw_stroke_01" and so on, take turns.
/// </summary>
public static class Sounds
{
    private const string Folder = "res://sounds";
    private static Dictionary<string, AudioStream[]>? _all;
    private static readonly Dictionary<string, int> Last = [];

    private static Dictionary<string, AudioStream[]> All => _all ??= DirAccess.DirExistsAbsolute(Folder)
        ? ResourceLoader.ListDirectory(Folder).Where(f => f.GetExtension() is "ogg" or "wav").Order()
            .GroupBy(f => f.GetBaseName().TrimEnd("0123456789".ToCharArray()).TrimEnd('_')).ToDictionary(g => g.Key, g => g.Select(f => GD.Load<AudioStream>($"{Folder}/{f}")).ToArray())
        : [];

    /// <param name="parent">Lives at least as long as the sound.</param>
    /// <param name="at">In the world.</param>
    /// <param name="loud">Decibels, 0 as recorded.</param>
    public static void Play(Node parent, string name, Vector3 at, float loud = 0)
    {
        if (!All.TryGetValue(name, out var streams)) return;
        // Never the same one twice in a row.
        int pick = streams.Length == 1 ? 0 : (Last.GetValueOrDefault(name) + 1 + (int)(GD.Randi() % (streams.Length - 1))) % streams.Length;
        Last[name] = pick;
        var player = new AudioStreamPlayer3D { Stream = streams[pick], VolumeDb = loud, PitchScale = (float)GD.RandRange(0.94, 1.06), UnitSize = 4, MaxDistance = 70 };
        parent.AddChild(player);
        player.GlobalPosition = at;
        player.Finished += player.QueueFree;
        player.Play();
    }
}
