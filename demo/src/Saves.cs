using System.IO.Compression;
using System.Text.Json;
using Godot;

namespace BadVeggies.World;

/// <summary>
/// The file a world is kept in: JSON, zipped with gzip. A new save is written beside the old one and takes its place only once it is
/// complete, so a crash or a power cut costs a minute at most. The save before the last stays as "<c>.bak</c>".
/// </summary>
public sealed class Saves
{
    private readonly string _file;
    private Task _writing = Task.CompletedTask;
    private bool _blocked;

    /// <summary>What the player has to know, or nothing.</summary>
    public string Problem { get; private set; } = "";
    public SaveGame? Loaded { get; private set; }
    public string Where => _file;
    public bool Writing => !_writing.IsCompleted;
    /// <summary>Whether what is being written still reads the state of the factions.</summary>
    public bool Reading { get; private set; }

    private Saves(string file) => _file = file;

    /// <summary>
    /// The player's world. Whoever starts the game with options wants to test something: that never touches it, unless "--save file" names
    /// a save of its own. The folder comes from the project setting "badveggies/save_folder"; override.cfg can change it on one computer.
    /// </summary>
    public static Saves? Open()
    {
        if (Capture.Option("--save") is { } file) return new Saves(Path.GetFullPath(file));
        if (OS.GetCmdlineUserArgs().Length > 0) return null;
        string folder = ProjectSettings.GetSetting("badveggies/save_folder", "user://saves").AsString();
        return new Saves(Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath(folder), "island.save")));
    }

    // ---------------------------------------------------------------- reading

    /// <summary>Can run on any thread.</summary>
    public void Read(uint seed)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(_file)!); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            (_blocked, Problem) = (true, $"Nothing will be saved: no way to get to {Path.GetDirectoryName(_file)}");
            return;
        }
        if (!File.Exists(_file) && !File.Exists(_file + ".bak")) return;
        try { Loaded = Read(_file); }
        catch (Exception e) when (Unreadable(e))
        {
            try
            {
                Loaded = Read(_file + ".bak");
                Problem = "The last save was damaged. This is the one before it.";
            }
            catch (Exception worse) when (Unreadable(worse)) { Problem = "The save is damaged. It was put aside, and this is a new world."; }
            foreach (string bad in Loaded == null ? new[] { _file, _file + ".bak" } : [_file]) if (File.Exists(bad)) File.Move(bad, Aside(bad, "damaged"));
            GD.PushWarning($"{_file}: {e.Message}");
        }
        if (Loaded == null || Loaded.Version <= SaveGame.Newest && Loaded.Seed == seed) return;
        (Loaded, _blocked, Problem) = (null, true, "The save comes from another version of the game. It is left alone, and nothing will be saved.");
    }

    private static bool Unreadable(Exception e) => e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or NotSupportedException;

    private static SaveGame Read(string file)
    {
        using var zipped = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
        var save = JsonSerializer.Deserialize<SaveGame>(zipped, SaltAndTimber.Json.Options);
        return save?.Format == SaveGame.Kind ? save : throw new InvalidDataException("not a save of this game");
    }

    // ---------------------------------------------------------------- writing

    /// <summary>Writes a save on another thread.</summary>
    /// <param name="save">Must not change any more, except that the factions must not until <see cref="Reading"/> is over.</param>
    public void Write(SaveGame save)
    {
        if (_blocked) return;
        _writing.Wait();
        Reading = true;
        _writing = Task.Run(() =>
        {
            try
            {
                byte[] text;
                try { text = JsonSerializer.SerializeToUtf8Bytes(save, SaltAndTimber.Json.Options); }
                finally { Reading = false; }
                using (var file = File.Create(_file + ".tmp"))
                {
                    using (var zipped = new GZipStream(file, CompressionLevel.Fastest, true)) zipped.Write(text);
                    file.Flush(true); // onto the disk, not just into its cache
                }
                if (File.Exists(_file)) File.Replace(_file + ".tmp", _file, _file + ".bak"); else File.Move(_file + ".tmp", _file);
                Problem = "";
            }
            catch (Exception e)
            {
                Problem = $"Could not save: {e.Message}";
                GD.PushError(e.ToString());
            }
        });
    }

    public void Finish() => _writing.Wait();

    /// <summary>Puts this world aside under a name with the date, so that the next start makes a new one.</summary>
    /// <returns>The name, or null if that failed; then everything stays as it is.</returns>
    public string? PutAside()
    {
        Finish();
        if (_blocked || Problem != "" || !File.Exists(_file)) return null;
        string name = Aside(_file, "until");
        try { File.Move(_file, name); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Problem = $"Could not put this world aside: {e.Message}"; return null; }
        // Older than what was just put aside, and it would come back as this world.
        if (File.Exists(_file + ".bak")) File.Delete(_file + ".bak");
        return name;
    }

    private static string Aside(string file, string why) => $"{Path.Combine(Path.GetDirectoryName(file)!, Path.GetFileName(file).Replace(".save", ""))} {why} {DateTime.Now:yyyy-MM-dd HH.mm.ss}.save";
}

/// <summary>Numbers for a save, and back.</summary>
public static class Numbers
{
    public static float[] Of(Transform3D t) => [t.Basis.X.X, t.Basis.X.Y, t.Basis.X.Z, t.Basis.Y.X, t.Basis.Y.Y, t.Basis.Y.Z, t.Basis.Z.X, t.Basis.Z.Y, t.Basis.Z.Z, t.Origin.X, t.Origin.Y, t.Origin.Z];
    public static Transform3D Transform(float[] n) => new(new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]), new Vector3(n[6], n[7], n[8]), new Vector3(n[9], n[10], n[11]));
    public static float[] Of(Vector3 v) => [v.X, v.Y, v.Z];
    public static Vector3 Vector(float[] n) => new(n[0], n[1], n[2]);
}
