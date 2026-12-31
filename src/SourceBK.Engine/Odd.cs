namespace SourceBK;

/// <summary>What isn't right with a file: another content than it was installed with, gone, or it wasn't there before.</summary>
public enum Wrong { Changed, Missing, New }

/// <summary>A program wasn't opened, because files that it runs aren't the ones that SourceBK installed.</summary>
public sealed class NotOurs(string name, IReadOnlyList<(string File, Wrong What)> files) : Problem(Lang.Odd.Stopped(name, files.Count))
{
    public IReadOnlyList<(string File, Wrong What)> Files => files;
}

public sealed partial class Library
{
    /// <summary>What a program runs. Anything else, such as its own settings or a picture, can change without anyone meaning harm.</summary>
    static readonly HashSet<string> Runs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".com", ".scr", ".sys", ".ocx", ".cpl", ".drv", ".node", ".pyd", ".so", ".jar", ".class", ".war", ".asar", ".pck", ".wasm", ".js", ".mjs", ".cjs", ".py", ".pyw", ".pyc", ".rb", ".pl", ".lua",
        ".ps1", ".psm1", ".bat", ".cmd", ".vbs", ".vbe", ".jse", ".wsf", ".hta", ".msi",
    };

    internal static bool Code(string file) => Runs.Contains(Path.GetExtension(file)) || !OperatingSystem.IsWindows() && Path.GetExtension(file).Length == 0;

    /// <summary>
    /// Compares everything that a program runs with what was installed. Also finds libraries that turned up next to its own,
    /// because Windows would load those. What the user has said is fine isn't in there.
    /// </summary>
    public static List<(string File, Wrong What)> Odd(Entry entry, CancellationToken cancel = default)
    {
        if (entry.Installed is not { Brief: false } built || !Directory.Exists(entry.Folder.App)) return [];
        string app = entry.Folder.App;
        Changed worn = Own.Of(app);
        Swapped swapped = Swaps.In(app);
        string[] files = [.. built.Files.Keys.Where(Code)];
        Wrong?[] found = new Wrong?[files.Length];
        Parallel.For(0, files.Length, new ParallelOptions { CancellationToken = cancel }, i =>
        {
            string file = files[i], at = Path.Combine(app, file.Replace('/', Path.DirectorySeparatorChar));
            // Another icon, or a file of the user's own, is a change that SourceBK made itself.
            string print = worn.File != null && Files.Names.Equals(worn.File.Replace('\\', '/'), file) ? worn.Sha256 ?? "" : swapped.Files.GetValueOrDefault(file) ?? built.Files[file];
            try
            {
                if (!File.Exists(at)) found[i] = Wrong.Missing;
                else if (Files.Hash(at) is var now && now != print && now != built.Files[file] && entry.Choices.Fine.GetValueOrDefault(file) != now) found[i] = Wrong.Changed;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // The program is open and holds on to it.
        });
        List<(string, Wrong)> all = [.. files.Select((f, i) => (f, found[i])).Where(f => f.Item2 != null && !(f.Item2 == Wrong.Missing && entry.Choices.Fine.GetValueOrDefault(f.f) == "")).Select(f => (f.f, f.Item2!.Value))];
        // Windows looks for libraries in the folder of the program first. Putting one there is an old trick.
        HashSet<string> ours = new(built.Files.Keys, Files.Names);
        foreach (string folder in files.Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).Select(f => f.Contains('/') ? f[..f.LastIndexOf('/')] : "").Distinct(Files.Names))
        {
            string at = Path.Combine(app, folder);
            if (!Directory.Exists(at) || !Files.Straight(app, at)) continue;
            foreach (string path in Directory.GetFiles(at))
            {
                string name = (folder.Length == 0 ? "" : folder + "/") + Path.GetFileName(path);
                if (!name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || ours.Contains(name)) continue;
                if (!entry.Choices.Fine.TryGetValue(name, out string? fine) || fine != Files.Hash(path)) all.Add((name, Wrong.New));
            }
        }
        return all;
    }

    /// <summary>Looks a program over and writes down what isn't right, for its page and so that it's only said once.</summary>
    public List<(string File, Wrong What)> LookOver(Entry entry, CancellationToken cancel = default)
    {
        if (entry.Installed is { Brief: true }) entry = Now(entry);
        List<(string File, Wrong What)> odd = Odd(entry, cancel);
        List<string> names = [.. odd.Select(o => o.File)];
        if (!names.SequenceEqual(entry.Choices.Odd) || entry.Choices.Looked is not { } last || DateTimeOffset.UtcNow - last > TimeSpan.FromHours(1)) Change(entry, c => c with { Odd = names, Looked = DateTimeOffset.UtcNow });
        return odd;
    }

    /// <summary>The user knows these files. They're fine as they are now, and if they change once more, it's said again.</summary>
    public Entry Fine(Entry entry)
    {
        entry = Now(entry);
        Dictionary<string, string> fine = new(entry.Choices.Fine);
        foreach ((string file, Wrong what) in Odd(entry)) fine[file] = what == Wrong.Missing ? "" : Files.Hash(Path.Combine(entry.Folder.App, file.Replace('/', Path.DirectorySeparatorChar)));
        return Change(entry, c => c with { Fine = fine, Odd = [] });
    }

    /// <summary>
    /// Takes what doesn't belong there into the Recycle Bin. After that, the same version is built, or taken, once more, and
    /// that puts everything else right. Returns that version.
    /// </summary>
    public string Mend(Entry entry)
    {
        using (OnlyOne())
        {
            entry = Now(entry);
            if (Running(entry)) throw new Problem(Lang.Library.CloseFirst(entry.Recipe.Name));
            Files.Recycle([.. Odd(entry).Where(o => o.What == Wrong.New).Select(o => Path.Combine(entry.Folder.App, o.File.Replace('/', Path.DirectorySeparatorChar)))]);
            Change(entry, c => c with { Odd = [] });
            return entry.Installed?.Version ?? throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        }
    }
}
