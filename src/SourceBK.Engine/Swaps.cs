namespace SourceBK;

/// <summary>Which files of a program the user has put their own in place of: their paths, and the fingerprints of the user's.</summary>
public sealed record Swapped : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public SortedDictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);

    /// <summary>In a version's folder: the ones that this version doesn't have.</summary>
    public List<string> Missing { get; set; } = [];
}

/// <summary>
/// The user's own files in place of the program's: a splash screen, a sound, a translation. They're kept apart from the
/// program and put into every version that comes in. The program's own files are kept next to it, so each can be had back.
/// </summary>
public static class Swaps
{
    const string List = "swapped.json", Room = "files";

    static string Of(ProgramFolder folder, string path) => Path.Combine(folder.Own, Room, path.Replace('/', Path.DirectorySeparatorChar));

    static Swapped Read(string file)
    {
        try { return File.Exists(file) ? Json.Read(File.ReadAllText(file), Json.Default.Swapped) : new(); }
        catch (Problem) { return new(); }
    }

    /// <summary>What the user wants to have, whichever version is in use.</summary>
    public static Swapped Wanted(ProgramFolder folder) => Read(Path.Combine(folder.Own, List));

    /// <summary>What one version has of it.</summary>
    public static Swapped In(string app) => Read(Path.Combine(app, Own.Originals, List));

    /// <summary>The user's file for this place, to look at.</summary>
    public static string FileOf(ProgramFolder folder, string path) => Of(folder, path);

    /// <summary>The program's own file, also while the user's is in its place.</summary>
    public static string Original(string app, string path)
    {
        string own = path.Replace('/', Path.DirectorySeparatorChar), kept = Path.Combine(app, Own.Originals, own);
        return File.Exists(kept) ? kept : Path.Combine(app, own);
    }

    /// <summary>Why a file can't take another one's place, or null if it can.</summary>
    public static string? Against(Built built, string path, string file)
    {
        if (!built.Files.ContainsKey(path)) return Lang.Swaps.NoFile(path);
        if (path == built.Start?.Replace('\\', '/')) return Lang.Swaps.Itself;
        if (!File.Exists(file)) return Lang.Source.No(file);
        string has = Path.GetExtension(path).ToLowerInvariant(), gets = Path.GetExtension(file).ToLowerInvariant();
        return has == gets || (has, gets) is (".jpg", ".jpeg") or (".jpeg", ".jpg") or (".htm", ".html") or (".html", ".htm") or (".tif", ".tiff") or (".tiff", ".tif") ? null : Lang.Swaps.OtherKind(path, has);
    }

    internal static void Add(ProgramFolder folder, string path, string file)
    {
        string to = Of(folder, path);
        if (!Files.Inside(Path.Combine(folder.Own, Room), to)) throw new Problem(Lang.Download.Outside(path));
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        // Only what's in it. Windows marks files from the internet, and the program's own have no such mark.
        using (FileStream input = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), output = File.Create(to + ".new")) input.CopyTo(output);
        File.Move(to + ".new", to, true);
        Swapped all = Wanted(folder);
        all.Files[path] = Files.Hash(to);
        Files.Write(Path.Combine(folder.Own, List), Json.Text(all));
    }

    internal static void Remove(ProgramFolder folder, string path)
    {
        Swapped all = Wanted(folder);
        all.Files.Remove(path);
        if (File.Exists(Of(folder, path))) File.Delete(Of(folder, path));
        if (all.Files.Count > 0) Files.Write(Path.Combine(folder.Own, List), Json.Text(all));
        else if (Directory.Exists(folder.Own)) { File.Delete(Path.Combine(folder.Own, List)); Files.Delete(Path.Combine(folder.Own, Room)); }
    }

    /// <summary>True if a version has all of the user's files that it can have, and no others.</summary>
    public static bool Fits(string app, Built? built, ProgramFolder folder)
    {
        if (built == null || !Directory.Exists(app)) return true;
        Swapped wanted = Wanted(folder), has = In(app);
        if (wanted.Files.Count == 0) return has.Files.Count == 0 && has.Missing.Count == 0;
        return wanted.Files.Count == has.Files.Count + has.Missing.Count && wanted.Files.All(w => has.Files.GetValueOrDefault(w.Key) == w.Value || has.Missing.Contains(w.Key));
    }

    /// <summary>
    /// Puts the user's files into a version, and the program's own back where the user doesn't want theirs anymore. Each one is
    /// replaced in one step, after its original is safe, so there's always a whole file there.
    /// </summary>
    internal static void Dress(string app, Built? built, ProgramFolder folder)
    {
        if (Fits(app, built, folder)) return;
        Swapped wanted = Wanted(folder), has = In(app), now = new();
        string note = Path.Combine(app, Own.Originals, List);
        foreach ((string path, _) in has.Files.Where(h => !wanted.Files.ContainsKey(h.Key)))
        {
            string kept = Path.Combine(app, Own.Originals, path.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(kept)) Files.Retry(() => File.Move(kept, Path.Combine(app, path.Replace('/', Path.DirectorySeparatorChar)), true));
        }
        foreach ((string path, string print) in wanted.Files)
        {
            string own = path.Replace('/', Path.DirectorySeparatorChar), at = Path.Combine(app, own), kept = Path.Combine(app, Own.Originals, own), mine = Of(folder, path);
            if (!built!.Files.ContainsKey(path) || path == built.Start?.Replace('\\', '/') || !File.Exists(mine) || !Files.Straight(app, at)) { now.Missing.Add(path); continue; }
            if (has.Files.GetValueOrDefault(path) != print)
            {
                if (!File.Exists(kept))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                    File.Copy(at, kept + ".new", true);
                    File.Move(kept + ".new", kept, true);
                }
                Files.Retry(() => { File.Copy(mine, at + ".new", true); File.Move(at + ".new", at, true); });
            }
            now.Files[path] = print;
            has.Files[path] = print; // If something goes wrong after this, the original is still known to be kept.
            Files.Write(note, Json.Text(has));
        }
        if (wanted.Files.Count > 0) Files.Write(note, Json.Text(now)); else if (File.Exists(note)) File.Delete(note);
        Own.Tidy(app);
    }
}

public sealed partial class Library
{
    /// <summary>
    /// Puts a file of the user's in place of one of the program's, now or as soon as the program is closed, and into every
    /// version from now on.
    /// </summary>
    public Entry Replace(Entry entry, string path, string file)
    {
        entry = Now(entry);
        if (entry.Installed is not { } built) throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        if (Swaps.Against(built, path, file) is { } why) throw new Problem(why);
        Swaps.Add(entry.Folder, path, file);
        Dress(entry);
        Interlocked.Increment(ref changes);
        return Now(entry);
    }

    /// <summary>Puts the program's own file back.</summary>
    public Entry Unreplace(Entry entry, string path)
    {
        entry = Now(entry);
        Swaps.Remove(entry.Folder, path);
        Dress(entry);
        Interlocked.Increment(ref changes);
        return Now(entry);
    }
}
