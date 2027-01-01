using System.Text;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>How a program can be told to keep its settings in another folder than usual. "{settings}" stands for that folder.</summary>
public sealed partial record OwnSettings
{
    public string? Start { get; set; }                   // Started with this: "--user-data-dir={settings}".
    public Dictionary<string, string>? Set { get; set; } // Or with these environment variables: "APPDATA": "{settings}".

    [GeneratedRegex(@"^--?[A-Za-z][A-Za-z0-9-]{0,40}=\{settings\}$")] private static partial Regex Plain();
    [GeneratedRegex("^[A-Z][A-Z0-9_]{1,40}$")] private static partial Regex Name();

    /// <summary>These end up in shortcuts and in a small script. So there's nothing in them but a name and the folder.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Fine => (Start == null || Plain().IsMatch(Start)) && (Set == null || Set.All(s => Name().IsMatch(s.Key) && s.Key is not ("PATH" or "PATHEXT" or "COMSPEC" or "SYSTEMROOT") && s.Value == "{settings}"));
}

/// <summary>
/// Most programs keep their settings in the user's profile, all versions of them in the same place. For two versions side by
/// side, and for a program that's to be carried around, that's no good. Where a program lets its settings be moved, they go
/// into a folder next to it.
/// </summary>
public static class Apart
{
    public const string Folder = "settings";

    /// <summary>Its settings, if it keeps them next to itself.</summary>
    public static string At(Entry entry) => Path.Combine(entry.Folder.App, Folder);

    /// <summary>How this program can be told, or null if nobody knows. A recipe from an earlier SourceBK doesn't say it yet.</summary>
    public static OwnSettings? Way(Recipe recipe, string system)
    {
        if (recipe.For(system)?.OwnSettings is { } said) return said;
        return recipe.Type != null ? TypeBook.Known.All().FirstOrDefault(t => t.Name == recipe.Type)?.Builds.GetValueOrDefault(system)?.OwnSettings : RecipeBook.Known.For(recipe.Source)?.For(system)?.OwnSettings;
    }

    /// <summary>What the program is started with: how it's told about its settings, and what the user wants.</summary>
    public static string Arguments(Entry entry) => string.Join(' ', new[] { Told(entry), entry.Choices.Arguments }.Where(a => !string.IsNullOrEmpty(a)));

    /// <summary>Only the part about its settings. Empty if it isn't told that way.</summary>
    public static string Told(Entry entry) => entry.Choices.Own?.Start is { } start ? $"\"{start.Replace("{settings}", At(entry))}\"" : "";

    public static IEnumerable<(string Name, string Value)> Variables(Entry entry) => (entry.Choices.Own?.Set ?? []).Select(s => (s.Key, s.Value.Replace("{settings}", At(entry))));

    /// <summary>True while SourceBK itself is being uninstalled. What stays has to do without it.</summary>
    public static bool Alone { get; set; }

    /// <summary>
    /// What a shortcut points to: the program, or SourceBK, which starts it with its own settings or locked in. A shortcut
    /// can't do either. Without SourceBK, the small script next to the program does it.
    /// </summary>
    public static (string File, string Arguments) Starts(Entry entry) =>
        entry.Kind == Kinds.Web || (entry.Choices.Locked != null || Opening.Needed(entry.Exe)) && !Alone ? (Home.Window, $"--open {entry.Id}") : entry.Choices.Own?.Set is not { Count: > 0 } ? (entry.Exe!, Arguments(entry)) : Alone ? (Path.Combine(entry.Folder.App, Carry.Script(entry.Recipe.Name)), entry.Choices.Arguments ?? "") : (Home.Window, $"--open {entry.Id}");

    /// <summary>
    /// Copies the settings a program has now to where another one will look for them. Without caches and the like. Returns how
    /// many files that were.
    /// </summary>
    public static int Take(IReadOnlyList<string> places, OwnSettings own, string to)
    {
        int count = 0;
        string roaming = Backups.Homes.FirstOrDefault(h => h.Name == "{appdata}").Folder ?? "";
        // One that's told by APPDATA finds its folders in there as before. Any other gets a folder that's all its own.
        bool whole = own.Set?.ContainsKey("APPDATA") == true;
        foreach (string place in whole ? places : places.Take(1))
        {
            bool apart = Path.GetFileName(place) == Folder && File.Exists(Path.Combine(place, "..", ProgramFolder.Record)); // It was next to a program before.
            if (whole && !apart && !(roaming.Length > 0 && Files.Inside(roaming, place))) continue;
            string into = whole && !apart ? Path.Combine(to, Path.GetRelativePath(roaming, place)) : to;
            foreach (FileInfo file in Backups.Settings(place, out _))
            {
                string at = Path.Combine(into, Path.GetRelativePath(place, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                try { file.CopyTo(at, true); count++; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // In use. The program makes a new one.
            }
        }
        return count;
    }
}

/// <summary>What a program needs to run on another PC: a script that starts it with its own settings, and Microsoft's runtime.</summary>
public static partial class Carry
{
    // Compiled programs share these. Windows doesn't come with them. This PC has them because of the compiler, another one may not.
    [GeneratedRegex(@"^(vcruntime|msvcp|concrt|vccorlib|vcomp)\d{3}\w*\.dll$", RegexOptions.IgnoreCase)] private static partial Regex Runtime();

    static string Safe(string name) => string.Concat(name.Split([.. Path.GetInvalidFileNameChars(), '%', ':', '?', '*', '"', '<', '>', '|', '/', '\\'])).Trim();

    public static string Script(string name) => $"Start {Safe(name)}.cmd";

    /// <summary>Everything in it is relative to its own folder, so it works wherever that is.</summary>
    internal static string Text(Choices choices, string start)
    {
        static string Plain(string text) => text.Replace("%", "%%");
        const string settings = $"%~dp0{Apart.Folder}";
        StringBuilder text = new("@rem Made by SourceBK. Starts the program with the settings in this folder.\r\n@chcp 65001 >nul\r\n");
        text.Append($"@if not exist \"{settings}\" mkdir \"{settings}\"\r\n");
        foreach ((string name, string value) in choices.Own?.Set ?? []) text.Append($"@set \"{name}={value.Replace("{settings}", settings)}\"\r\n");
        string? told = choices.Own?.Start?.Replace("{settings}", settings);
        text.Append($"@start \"\" \"%~dp0{Plain(start.Replace('/', '\\'))}\"{(told == null ? "" : $" \"{told}\"")} %*\r\n");
        return text.ToString();
    }

    /// <summary>The runtime libraries that a program finds in Windows here, by name.</summary>
    internal static List<string> Shared(string app, IEnumerable<string> files, string system)
    {
        List<string> shared = [];
        if (!OperatingSystem.IsWindows()) return shared;
        Queue<string> open = new(files.Where(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Select(f => Path.Combine(app, f)));
        HashSet<string> there = new(files.Select(f => Path.GetFileName(f)), StringComparer.OrdinalIgnoreCase);
        while (open.TryDequeue(out string? file))
            foreach (string name in Imports.Of(File.ReadAllBytes(file)).Where(n => Runtime().IsMatch(n) && there.Add(n)))
                if (Path.Combine(system, name) is var from && File.Exists(from)) { shared.Add(name); open.Enqueue(from); }
        return shared;
    }

    /// <summary>
    /// Puts what a portable program needs next to it, or takes it away again. These files count as part of the program: they
    /// go when it goes. Changes nothing if everything is as it should be.
    /// </summary>
    public static void Dress(string app, string name, Choices choices)
    {
        if (ProgramFolder.BuiltIn(app) is not { Start: { } start } built) return;
        Dictionary<string, Action<string>> wanted = [];
        if (choices.Own != null && choices.Install != Installs.Try && Text(choices, start) is var script) wanted[Script(name)] = to => Files.Write(to, script);
        if (choices.Install == Installs.Portable)
        {
            string beside = Path.GetDirectoryName(start)?.Replace('\\', '/') ?? "";
            foreach (string library in Shared(app, built.Files.Keys.Except(built.Added), Environment.SystemDirectory))
                wanted[beside.Length == 0 ? library : $"{beside}/{library}"] = to => File.Copy(Path.Combine(Environment.SystemDirectory, library), to, true);
        }
        if (built.Added.Count == 0 && wanted.Count == 0) return;
        foreach (string old in built.Added.Where(a => !wanted.ContainsKey(a)))
        {
            File.Delete(Path.Combine(app, old));
            built.Files.Remove(old);
        }
        foreach ((string file, Action<string> put) in wanted)
        {
            string at = Path.Combine(app, file);
            put(at);
            built.Files[file] = Files.Hash(at);
        }
        built.Added = [.. wanted.Keys];
        Files.Write(Path.Combine(app, ProgramFolder.Record), Json.Text(built));
    }

    /// <summary>
    /// Packs the program as it was built into a zip, with the user's icon if it has one, and without any files or settings of
    /// theirs. Never takes the place of a file that's there. Returns where it is.
    /// </summary>
    public static string Zip(Entry entry, string folder, CancellationToken cancel = default)
    {
        if (entry.Installed is not { Brief: false } built) throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        string app = entry.Folder.App, top = Safe(entry.Recipe.Name), name = Safe(Versions.Named(entry.Recipe.Name, built.Version).Replace(':', '.'));
        string final = Path.Combine(folder, name + ".zip"), fresh = Path.Combine(folder, $"{name}.{Guid.NewGuid():N}.part");
        for (int i = 2; File.Exists(final); i++) final = Path.Combine(folder, $"{name} ({i}).zip");
        try
        {
            Directory.CreateDirectory(folder);
            using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(fresh, System.IO.Compression.ZipArchiveMode.Create))
            {
                void Add(string from, string to)
                {
                    cancel.ThrowIfCancellationRequested();
                    System.IO.Compression.ZipArchiveEntry item = zip.CreateEntry($"{top}/{to}", System.IO.Compression.CompressionLevel.Optimal);
                    DateTime time = File.GetLastWriteTime(from);
                    item.LastWriteTime = time.Year is > 1980 and < 2107 ? time : DateTime.Now;
                    using Stream into = item.Open();
                    using FileStream open = new(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    open.CopyTo(into);
                }
                foreach (string file in built.Files.Keys) if (File.Exists(Path.Combine(app, file))) Add(Path.Combine(app, file), file);
                string beside = Path.GetDirectoryName(built.Start)?.Replace('\\', '/') ?? "";
                foreach (string library in Shared(app, built.Files.Keys, Environment.SystemDirectory)) Add(Path.Combine(Environment.SystemDirectory, library), beside.Length == 0 ? library : $"{beside}/{library}");
            }
            File.Move(fresh, final);
            return final;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Installing.CouldntPack(ex.Message)); }
        finally { if (File.Exists(fresh)) File.Delete(fresh); }
    }
}

/// <summary>How a program is installed. Without any of these, it's the usual way, with shortcuts and file types.</summary>
public static class Installs
{
    public const string Portable = "portable"; // One folder that leaves nothing in Windows.
    public const string Try = "try";           // Goes again once it's closed.
    public const string Zip = "zip";           // Only packed, for another PC.
    public static readonly string[] All = [Portable, Try, Zip];
}
