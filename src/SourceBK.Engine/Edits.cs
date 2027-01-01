using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>One file of the source that the user has changed. "Same" means it was opened, but nothing in it is different yet.</summary>
public sealed record Edit(string Path, string File, bool Same);

/// <summary>
/// The user's own changes to a program's source code. Of each changed file, two versions are kept apart from the program: the
/// user's, and the one it was made from. With both, a change can go into the next version of the project, too, as long as the
/// project hasn't changed the very same lines. If it has, the user is asked.
/// </summary>
public static class Edits
{
    const string Mine = "code", Base = "code before", Clash = "code clash", Left = "code left out";
    public const string Ours = "<<<<<<< ", Between = "=======", Theirs = ">>>>>>> ";

    static string At(ProgramFolder folder, string which, string path)
    {
        string all = Path.Combine(folder.Own, which), at = Path.Combine(all, path.Replace('/', Path.DirectorySeparatorChar));
        return Files.Inside(all, at) ? at : throw new Problem(Lang.Download.Outside(path));
    }

    /// <summary>The user's version of a file.</summary>
    public static string FileOf(ProgramFolder folder, string path) => At(folder, Mine, path);

    public static List<Edit> All(ProgramFolder folder)
    {
        string all = Path.Combine(folder.Own, Mine);
        if (!Directory.Exists(all)) return [];
        return [.. Files.List(all).Where(f => !f.EndsWith(".new", StringComparison.Ordinal)).Select(f => f.Replace('\\', '/')).Order(StringComparer.OrdinalIgnoreCase).Select(f => new Edit(f, At(folder, Mine, f), File.Exists(At(folder, Base, f)) && Files.Equal(At(folder, Base, f), At(folder, Mine, f))))];
    }

    /// <summary>What a build has of the user's changes. Null without any, so that a build can be told from one with others.</summary>
    public static string? Print(ProgramFolder folder)
    {
        List<Edit> all = [.. All(folder).Where(e => !e.Same)];
        return all.Count == 0 ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', all.Select(e => $"{e.Path} {Files.Hash(e.File)}")))))[..16];
    }

    /// <summary>True for something that can be changed as text.</summary>
    public static bool Readable(string file)
    {
        if (!File.Exists(file) || new FileInfo(file).Length > 8 << 20) return false;
        using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        byte[] start = new byte[8 << 10];
        int got = stream.ReadAtLeast(start, start.Length, false);
        return !start.AsSpan(0, got).Contains((byte)0);
    }

    /// <summary>Keeps a file the way the project has it, and a copy of that, or another file, as the user's.</summary>
    internal static string Begin(ProgramFolder folder, string path, string source, string? with = null)
    {
        string mine = At(folder, Mine, path), before = At(folder, Base, path);
        if (File.Exists(mine) && with == null) return mine;
        Copy(source, before);
        Copy(with ?? source, mine);
        return mine;
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        using (FileStream input = new(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), output = File.Create(to + ".new")) input.CopyTo(output);
        Files.Retry(() => File.Move(to + ".new", to, true));
    }

    /// <summary>Forgets a change. The user's version still lies in a folder next to the others, in case it's missed.</summary>
    internal static void Drop(ProgramFolder folder, string path)
    {
        if (File.Exists(At(folder, Mine, path)) && !All(folder).Exists(e => e.Path == path && e.Same)) Copy(At(folder, Mine, path), At(folder, Left, path));
        foreach (string which in new[] { Mine, Base, Clash })
        {
            string at = At(folder, which, path), all = Path.Combine(folder.Own, which);
            if (File.Exists(at)) File.Delete(at);
            for (string? dir = Path.GetDirectoryName(at); dir != null && dir.Length >= all.Length && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any(); dir = Path.GetDirectoryName(dir)) Directory.Delete(dir);
        }
    }

    /// <summary>
    /// Puts the user's changes into a source folder that's as the project has it. Files that the project has changed as well
    /// are put together from both. Returns the paths where that isn't possible, because both changed the same lines or the file
    /// isn't there anymore. "merge" does that with three files, and is true if it worked. Its result is in the first one.
    /// </summary>
    internal static List<string> Apply(ProgramFolder folder, string source, string version, Func<string, string, string, bool> merge, Action<string> log, out List<(string Path, string Mine, string Base)> on)
    {
        List<string> stuck = [];
        on = [];
        Files.Delete(Path.Combine(folder.Own, Clash));
        foreach (Edit edit in All(folder).Where(e => !e.Same))
        {
            string to = Path.GetFullPath(Path.Combine(source, edit.Path.Replace('/', Path.DirectorySeparatorChar))), before = At(folder, Base, edit.Path);
            if (!Files.Inside(source, to) || !Files.Straight(source, to)) throw new Problem(Lang.Download.Outside(edit.Path));
            if (Readable(edit.File) && Marked(edit.File)) throw new BuildProblem(Lang.Edits.Marked(edit.Path));
            if (!File.Exists(to)) { log($"{edit.Path} isn't in {version} anymore"); stuck.Add(edit.Path); continue; }
            if (File.Exists(before) && Files.Equal(before, to)) { Put(edit.File); log($"Your change to {edit.Path} is in"); continue; }
            if (Files.Equal(edit.File, to)) { log($"{edit.Path} is already as you changed it"); continue; }
            if (!File.Exists(before) || !Readable(edit.File) || !Readable(to) || !Readable(before))
            {
                Put(edit.File); // Someone else's new picture doesn't matter if the user has their own.
                log($"Your {edit.Path} is in, although {version} has another one, too");
                continue;
            }
            string mixed = At(folder, Clash, edit.Path), theirs = mixed + ".theirs";
            Copy(edit.File, mixed);
            Copy(to, theirs);
            if (Lines(edit.File) != Lines(to) && Lines(before) == Lines(to)) Even(mixed, Lines(to)); // An editor may have changed how every line ends.
            if (merge(mixed, before, to))
            {
                string made = mixed + ".made";
                File.Copy(mixed, made, true);
                on.Add((edit.Path, made, theirs));
                Put(mixed);
                log($"Your change to {edit.Path} is in, together with what {version} changed there");
            }
            else
            {
                log($"You and {version} changed the same lines of {edit.Path}");
                stuck.Add(edit.Path);
                if (!Marked(mixed)) File.Delete(theirs); // Git couldn't even try. Then there's nothing to sort out.
            }

            void Put(string from)
            {
                using FileStream input = new(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), output = new(to, FileMode.Create, FileAccess.Write);
                input.CopyTo(output);
            }
        }
        return stuck;
    }

    /// <summary>The next version is built from here on, so the changes are kept as what they became in this one.</summary>
    internal static void GoOn(ProgramFolder folder, List<(string Path, string Mine, string Base)> on)
    {
        foreach ((string path, string mine, string before) in on)
        {
            Copy(mine, At(folder, Mine, path));
            Copy(before, At(folder, Base, path));
        }
        Files.Delete(Path.Combine(folder.Own, Clash));
    }

    /// <summary>Gives the user both versions in one file, for each that doesn't fit. Returns those files. One that isn't there anymore can't be sorted out.</summary>
    internal static List<string> Open(ProgramFolder folder, IEnumerable<string> paths)
    {
        List<string> files = [];
        foreach (string path in paths)
        {
            string mixed = At(folder, Clash, path);
            if (!File.Exists(mixed) || !File.Exists(mixed + ".theirs")) continue;
            Copy(mixed, At(folder, Mine, path));
            Copy(mixed + ".theirs", At(folder, Base, path));
            files.Add(At(folder, Mine, path));
        }
        Files.Delete(Path.Combine(folder.Own, Clash));
        return files;
    }

    /// <summary>True if this change can still be sorted out by hand.</summary>
    public static bool Open(ProgramFolder folder, string path) => File.Exists(At(folder, Clash, path)) && File.Exists(At(folder, Clash, path) + ".theirs");

    /// <summary>True if the marks between two versions are still in a file.</summary>
    public static bool Marked(string file)
    {
        bool ours = false;
        foreach (string line in File.ReadLines(file))
        {
            if (line.StartsWith(Ours + Lang.Edits.Yours, StringComparison.Ordinal)) ours = true;
            else if (ours && line.StartsWith(Theirs, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    /// <summary>How the lines of a text end: all with "\r\n", all without, or both.</summary>
    static int Lines(string file)
    {
        byte[] text = File.ReadAllBytes(file);
        int with = 0, without = 0;
        for (int i = 0; i < text.Length; i++) if (text[i] == '\n') { if (i > 0 && text[i - 1] == '\r') with++; else without++; }
        return with == 0 ? 0 : without == 0 ? 1 : 2;
    }

    static void Even(string file, int to)
    {
        if (to == 2) return;
        string text = Encoding.Latin1.GetString(File.ReadAllBytes(file)).Replace("\r\n", "\n"); // Byte for byte, whatever the encoding.
        File.WriteAllBytes(file, Encoding.Latin1.GetBytes(to == 1 ? text.Replace("\n", "\r\n") : text));
    }
}

public sealed partial class Builder
{
    /// <summary>Has git put two changes of one file together. That's what it does best, and nothing of the project runs for it.</summary>
    bool Merge(string mine, string before, string theirs, string version, Action<Progress> say, CancellationToken cancel)
    {
        string git = tools.Prepare(new Dictionary<string, string> { ["git"] = "2+" }, say, cancel)[0].Exe!;
        return Runner.Run(new(git, ["merge-file", "--quiet", "-L", Lang.Edits.Yours, "-L", "before", "-L", version, "--", mine, before, theirs], Path.GetTempPath(), Surroundings.Clean()), _ => { }, cancel) == 0;
    }

    /// <summary>Puts the source of a version into its folder, as the project has it, and returns its files.</summary>
    public IReadOnlyList<string> Lay(ProgramFolder program, Recipe recipe, string release, string? here, Choices choices, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        Room(program);
        using IDisposable inside = place.Enter(program);
        ISource source = SourceOf(recipe);
        Fixes.Clear(program);
        if (here == null || !source.Again(recipe.Source, here, program.Source, program.Given, say, log, cancel)) source.Fetch(recipe.Source, release, choices.Ids.GetValueOrDefault(release), program.Source, program.Given, say, log, cancel);
        return source.Tracked(program.Source, program.Given);
    }
}

public sealed partial class Library
{
    /// <summary>The version that the user's changes are made to: the one that was built here, or the newest one.</summary>
    static string Version(Entry entry) => Have(entry) ?? entry.Choices.Version ?? entry.Choices.Latest ?? throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));

    static void Changeable(Entry entry)
    {
        if (entry.Choices.Makers) throw new Problem(Lang.Edits.NotTheirs);
        if (Address.Folder(entry.Recipe.Source)) throw new Problem(Lang.Edits.OwnFolder(Address.Place(entry.Recipe.Source)));
        if (entry.Folder.Away) throw new Problem(Lang.Moving.Away(entry.Recipe.Name, entry.Folder.Far!));
    }

    /// <summary>The files of a program's source code, as the project has them. Lays them out first, which can take a moment.</summary>
    public IReadOnlyList<string> Code(Entry entry, Action<Progress> say, CancellationToken cancel)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        Changeable(entry);
        string release = Version(entry);
        return [.. builder.Lay(entry.Folder, entry.Recipe, release, Here(entry, release), entry.Choices, say, _ => { }, cancel).Where(f => File.Exists(Path.Combine(entry.Folder.Source, f)))];
    }

    /// <summary>
    /// Begins a change to one file of the source, or puts another file in its place. Returns the user's version, which is the
    /// one to change. It goes in with the next build, and into every version after that.
    /// </summary>
    public string Edit(Entry entry, string path, string? with = null, Action<Progress>? say = null, CancellationToken cancel = default)
    {
        path = path.Replace('\\', '/');
        if (with == null && File.Exists(Edits.FileOf(entry.Folder, path))) return Edits.FileOf(entry.Folder, path);
        IReadOnlyList<string> files = Code(entry, say ?? (_ => { }), cancel);
        path = files.FirstOrDefault(f => f == path) ?? files.FirstOrDefault(f => f.Equals(path, StringComparison.OrdinalIgnoreCase)) ?? throw new Problem(Lang.Swaps.NoFile(path));
        string from = Path.Combine(entry.Folder.Source, path);
        if (!Files.Inside(entry.Folder.Source, from) || !Files.Straight(entry.Folder.Source, from)) throw new Problem(Lang.Download.Outside(path));
        if (with != null && !File.Exists(with)) throw new Problem(Lang.Source.No(with));
        if (with != null && !Path.GetExtension(with).Equals(Path.GetExtension(path), StringComparison.OrdinalIgnoreCase)) throw new Problem(Lang.Swaps.OtherKind(path, Path.GetExtension(path)));
        string mine = Edits.Begin(entry.Folder, path, from, with);
        Interlocked.Increment(ref changes);
        return mine;
    }

    /// <summary>Forgets a change. The next build is without it.</summary>
    public Entry Unedit(Entry entry, string path)
    {
        Edits.Drop(entry.Folder, path);
        Interlocked.Increment(ref changes);
        return Now(entry);
    }

    /// <summary>True if the version in use was built here with other changes to its code than there are now.</summary>
    public static bool Outdated(Entry entry) => entry.Installed is { File: null } built && !entry.Choices.Makers && built.Edits != Edits.Print(entry.Folder);

    /// <summary>
    /// For changes that don't fit a new version: puts both versions into one file each, for the user to sort out. Returns those
    /// files. Once they're sorted out, that version can be built.
    /// </summary>
    public List<string> Untangle(Entry entry)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (entry.Question?.Edits is not { } paths) return [];
        List<string> files = Edits.Open(entry.Folder, paths);
        File.Delete(entry.Folder.Question);
        Change(entry, c => c with { Failed = null });
        return files;
    }
}
