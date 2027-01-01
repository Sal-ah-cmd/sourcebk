using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Nobody has picked a program yet that opens files like this one.</summary>
public sealed class NothingOpens(string name, string file) : Problem(Lang.Opening.Nothing(name, Opening.What(file)));

/// <summary>
/// What a build makes isn't always a program. It can be a file that another one opens: a book, a Java archive, a game for an
/// old console. The user picks that program once for each kind of file, on this PC or from the library.
/// </summary>
public static partial class Opening
{
    static readonly HashSet<string> Itself = new(StringComparer.OrdinalIgnoreCase) { "", ".exe", ".com", ".cmd", ".bat", ".ps1", ".sh", ".run", ".out", ".appimage", ".x86_64", ".arm64" };

    // Every PC has something for these, and nothing in them runs.
    static readonly HashSet<string> Everyday = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".epub", ".txt", ".md", ".csv", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".mp3", ".ogg", ".flac", ".wav", ".mp4", ".webm", ".odt", ".ods", ".odp", ".docx", ".xlsx", ".pptx" };

    [GeneratedRegex(@"^\.[A-Za-z][A-Za-z0-9_-]{0,19}$|^\.3dsx$")] private static partial Regex Ending();

    /// <summary>True for a program, which needs no other one.</summary>
    public static bool Starts(string file) => Itself.Contains(Path.GetExtension(file));

    /// <summary>True for a file that only another program can do something with.</summary>
    public static bool Needed(string? file) => file != null && !Starts(file) && Ending().IsMatch(Path.GetExtension(file));

    /// <summary>True if Windows' usual program for it will do, unless the user has picked another.</summary>
    public static bool Usual(string file) => Everyday.Contains(Path.GetExtension(file));

    /// <summary>What files like this are called, if there are several.</summary>
    public static string What(string file) => Path.GetExtension(file).ToLowerInvariant() is var ending && Plugins.All.Select(p => p.About.Opens.GetValueOrDefault(ending)).FirstOrDefault(w => w != null) is { } what ? what : Lang.Opening.Files(ending);

    /// <summary>The file among some that's called most like the project, of those that a plugin knows. A project can make several, for older devices or for testing.</summary>
    public static string? Best(IEnumerable<string> files, IReadOnlyList<string> names) =>
        files.Select(f => f.Replace('\\', '/')).Where(Known).OrderByDescending(f => names.Max(n => Finder.Alike(Path.GetFileNameWithoutExtension(f), n)) - 2 * f.Count(c => c == '/') - (Finder.IsSide(Path.GetFileNameWithoutExtension(f)) ? 50 : 0)).ThenBy(f => f.Length).ThenBy(f => f, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>True if a plugin that's in use knows such files.</summary>
    public static bool Known(string file) => Path.GetExtension(file).ToLowerInvariant() is { Length: > 1 } ending && Plugins.On.Any(p => p.About.Opens.ContainsKey(ending));
}

public sealed partial class Library
{
    const string FromLibrary = "library:";

    /// <summary>What opens this file: the program's path, and its place in the library if it's from there. Null if nobody has picked one, or it's gone.</summary>
    public (string Name, string? Path, string? Id)? Opener(string file)
    {
        if (Settings.OpenWith.GetValueOrDefault(Path.GetExtension(file).ToLowerInvariant()) is not { } chosen) return null;
        if (!chosen.StartsWith(FromLibrary, StringComparison.Ordinal)) return File.Exists(chosen) ? (Path.GetFileNameWithoutExtension(chosen), chosen, null) : null;
        return Find(chosen[FromLibrary.Length..], true) is { Installed: not null } there ? (there.Recipe.Name, null, there.Id) : null;
    }

    /// <summary>Has a program open all files like this one. "program" is a path, or null for none. "id" is one from the library.</summary>
    public void OpenWith(string file, string? program, string? id = null)
    {
        if (program != null && (!File.Exists(program) || OperatingSystem.IsWindows() && !Path.GetExtension(program).Equals(".exe", StringComparison.OrdinalIgnoreCase))) throw new Problem(Lang.Opening.NotAProgram(program));
        if (id != null && Find(id, true) is null) throw new Problem(Lang.Library.Gone(id));
        Dictionary<string, string> chosen = new(Settings.OpenWith);
        string kind = Path.GetExtension(file).ToLowerInvariant();
        if (program == null && id == null) chosen.Remove(kind); else chosen[kind] = id != null ? FromLibrary + id : Path.GetFullPath(program!);
        Settings = Settings with { OpenWith = chosen };
    }

    /// <summary>Programs of the library that could open a file: any with a window.</summary>
    public IEnumerable<Entry> Openers() => Programs().Where(p => p.Installed != null && p.Kind == Kinds.App && !Opening.Needed(p.Exe));

    void Hand(Entry entry, bool sure)
    {
        (string Name, string? Path, string? Id)? opener = Opener(entry.Exe!);
        if (opener == null && !Opening.Usual(entry.Exe!)) throw new NothingOpens(entry.Recipe.Name, entry.Exe!);
        if (opener is { Id: { } id }) Open(Find(id)!, entry.Exe, sure);
        else
            try { using (Process.Start(new ProcessStartInfo(opener?.Path ?? entry.Exe!) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(entry.Exe)!, Arguments = opener == null ? "" : $"\"{entry.Exe}\"" })) { } }
            catch (global::System.ComponentModel.Win32Exception ex) { throw new Problem(Lang.Library.CouldntOpen(opener?.Name ?? entry.Recipe.Name, ex.Message)); }
        Change(entry, c => c with { Opened = DateTimeOffset.UtcNow });
    }
}
