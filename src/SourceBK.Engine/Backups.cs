using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>What a backup says about itself. It lies in the zip, next to the files.</summary>
public sealed record Saved : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Version { get; set; } = "";    // The version that left the settings like this. Empty: from before SourceBK built it.
    public string Why { get; set; } = "";        // One of the names below.
    public DateTimeOffset Date { get; set; }
    public string Print { get; set; } = "";      // Of all the files. The same settings aren't saved twice.
    public List<string> Places { get; set; } = []; // The folders they came from, such as "{appdata}/Aseprite". Folder "0" in the zip is the first one.
    public int Files { get; set; }
    public long Bytes { get; set; }
    public int LeftOut { get; set; }             // Too large, or in use.
    public bool Locked { get; set; }             // The program was locked in then.

    public const string Update = "update", Back = "back", ByHand = "hand", Undo = "undo", OtherPc = "pc";
}

/// <summary>
/// A program's settings, saved before each update, so that a bad version can't ruin them. Most programs keep them in the
/// user's own folders, under their name. Some keep them next to the program, where they are among the build's files.
/// </summary>
public static partial class Backups
{
    const int Most = 5, MostFiles = 20_000;
    const long EachMost = 20L << 20, AllMost = 100L << 20;
    const string Stamp = "yyyyMMdd-HHmmss", Note = "backup.json", Beside = "app", OwnFolder = "{program}/settings", LockedFolder = "{program}/locked";

    // Made again by the program itself, and often much larger than its settings.
    [System.Text.RegularExpressions.GeneratedRegex(@"cache|^(temp|tmp|logs?|crash(pad|es)?|crash ?reports?|blob_storage|gpu|shaders?|service worker|updates?|updater)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Passing();

    // Not a program's settings, whatever a program is called.
    static readonly HashSet<string> Shared = new(["microsoft", "packages", "programs", "temp", "connecteddevicesplatform", "crashdumps", "virtualstore"], StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> Code = new([".exe", ".dll", ".sys", ".msi", ".pak", ".asar", ".pdb", ".so"], StringComparer.OrdinalIgnoreCase);

    // ---- Where a program keeps its settings ----

    /// <summary>The folders of this user that programs keep settings in, by the name they have in a backup.</summary>
    public static IReadOnlyList<(string Name, string Folder)> Homes { get; internal set; } = Known();

    static List<(string, string)> Known()
    {
        string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        List<(string, string)> all = [("{appdata}", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)), ("{localappdata}", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))];
        if (OperatingSystem.IsWindows()) all.Add(("{locallow}", Path.Combine(user, "AppData", "LocalLow")));
        all.Add(("{user}", user));
        // Where many games save.
        if (OperatingSystem.IsWindows()) all.AddRange([("{savedgames}", Path.Combine(user, "Saved Games")), ("{mygames}", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games"))]);
        return all;
    }

    static string Plain(string? name) => new([.. (name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>
    /// The user's choice, or else every folder that is called like the program: directly in there, in a folder of its
    /// makers', or where Godot puts those of its games.
    /// </summary>
    public static List<string> Places(Entry entry)
    {
        if (entry.Choices.Own != null) return Directory.Exists(Apart.At(entry)) ? [Apart.At(entry)] : [];
        if (entry.Choices.Locked != null) return Locking.Used(entry.Folder) ? [Locking.Home(entry.Folder)] : [];
        return Usual(entry);
    }

    /// <summary>What a folder with this program's settings can be called.</summary>
    static HashSet<string> NamesOf(Entry entry) => [.. new[] { entry.Choices.CopyOf ?? entry.Recipe.Name, Path.GetFileNameWithoutExtension((entry.Installed ?? entry.Waiting)?.Start), Address.Name(entry.Recipe.Source) }.Select(Plain).Where(n => n.Length > 1)];

    /// <summary>Where they'd be without any help from SourceBK.</summary>
    public static List<string> Usual(Entry entry)
    {
        if (entry.Choices.SettingsAt is { } chosen) return Directory.Exists(chosen) ? [chosen] : [];
        HashSet<string> names = NamesOf(entry);
        string library = Path.GetFullPath(Path.Combine(entry.Folder.Root, "..", ".."));
        List<string> found = [];
        foreach ((string home, string folder) in Homes)
        {
            bool user = home == "{user}";
            int from = found.Count;
            foreach (DirectoryInfo dir in Inside(folder))
            {
                if (Shared.Contains(dir.Name) || user && !dir.Name.StartsWith('.')) continue;
                Take(dir);
                if (user) continue;
                foreach (DirectoryInfo sub in Inside(dir.FullName))
                {
                    Take(sub);
                    if (sub.Name == "app_userdata") foreach (DirectoryInfo game in Inside(sub.FullName)) Take(game);
                }
            }
            found.Sort(from, found.Count - from, StringComparer.Ordinal);
        }
        return [.. found.Where(f => !found.Any(o => o.Length < f.Length && Files.Inside(o, f)))];

        void Take(DirectoryInfo dir)
        {
            if (names.Contains(Plain(dir.Name)) && !Passing().IsMatch(dir.Name) && !Files.Inside(dir.FullName, library) && !Files.Inside(library, dir.FullName)) found.Add(dir.FullName);
        }
    }

    static IEnumerable<DirectoryInfo> Inside(string folder)
    {
        try { return new DirectoryInfo(folder) is { Exists: true } dir ? dir.GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0) : []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Checks a folder the user has picked. Throws a Problem if it can't be one with a program's settings.</summary>
    public static void Fits(string folder, Entry entry)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)), library = Path.GetFullPath(Path.Combine(entry.Folder.Root, "..", ".."));
        string[] never = [.. Homes.Select(h => h.Folder), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Windows), Path.GetPathRoot(full)!];
        if (!Directory.Exists(full) || never.Any(n => n.Length > 0 && Files.Inside(full, n)) || Files.Inside(full, library) || Files.Inside(library, full)) throw new Problem(Lang.Backups.NotThis);
        if (Settings(full, out _).Count >= MostFiles) throw new Problem(Lang.Backups.TooMuch);
    }

    /// <summary>A folder's files without what passes, such as caches, and without following links.</summary>
    internal static List<FileInfo> Settings(string folder, out int left)
    {
        List<FileInfo> files = [];
        int skipped = 0;
        Collect(new(folder));
        left = skipped;
        return files;

        void Collect(DirectoryInfo dir)
        {
            FileSystemInfo[] all;
            try { all = dir.GetFileSystemInfos(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; return; }
            foreach (FileSystemInfo item in all)
            {
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0 || files.Count >= MostFiles) continue;
                if (item is DirectoryInfo sub) { if (!Passing().IsMatch(sub.Name)) Collect(sub); }
                else if (item is FileInfo file && !Code.Contains(file.Extension) && file.Extension != ".log" && file.Name != "lockfile") files.Add(file);
            }
        }
    }

    /// <summary>What the user or the program itself has put next to it or changed there.</summary>
    static IEnumerable<FileInfo> Around(Entry entry)
    {
        string app = entry.Folder.App;
        if (entry.Installed is not { Brief: false } built || !Directory.Exists(app)) yield break;
        foreach (string file in Library.Theirs(entry)) if (!Code.Contains(Path.GetExtension(file))) yield return new(Path.Combine(app, file));
        foreach ((string file, string print) in built.Files)
            if (new FileInfo(Path.Combine(app, file)) is { Exists: true, Length: < 1 << 20 } came && !Code.Contains(came.Extension) && Files.Hash(came.FullName) != print) yield return came;
    }

    // ---- Saving ----

    /// <summary>Saves a program's settings as they are now. Null if there are none, or if they're the same as the last time.</summary>
    public static string? Save(Entry entry, string why)
    {
        string folder = entry.Folder.Backups;
        List<string> places = Places(entry);
        int left = 0;
        List<(string Name, FileInfo File)> all = [.. Around(entry).Select(f => (Name(Beside, entry.Folder.App, f), f))];
        for (int i = 0; i < places.Count; i++)
        {
            all.AddRange(Settings(places[i], out int skipped).Select(f => (Name($"{i}", places[i], f), f)));
            left += skipped;
        }
        if (all.Count == 0) return null;
        Directory.CreateDirectory(folder);
        string fresh = Path.Combine(folder, "new");
        File.Delete(fresh);
        Saved about;
        using (ZipArchive zip = ZipFile.Open(fresh, ZipArchiveMode.Create))
        {
            long total = 0;
            SortedDictionary<string, string> prints = new(StringComparer.Ordinal);
            // The small ones first: if something has to stay out, it's the large files, and those are rarely settings.
            foreach ((string name, FileInfo file) in all.OrderBy(f => f.File.Length).ThenBy(f => f.Name, StringComparer.Ordinal))
            {
                byte[] bytes;
                try
                {
                    if (file.Length > EachMost || total + file.Length > AllMost) { left++; continue; }
                    using FileStream open = new(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    bytes = new byte[open.Length];
                    open.ReadExactly(bytes);
                    ZipArchiveEntry item = zip.CreateEntry(name, CompressionLevel.Fastest);
                    item.LastWriteTime = file.LastWriteTimeUtc.Year is > 1980 and < 2107 ? file.LastWriteTimeUtc : DateTimeOffset.UtcNow;
                    using Stream into = item.Open();
                    into.Write(bytes);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { left++; continue; }
                total += bytes.Length;
                prints[name] = Convert.ToHexStringLower(SHA256.HashData(bytes));
            }
            about = new()
            {
                Version = entry.Installed?.Version ?? "", Why = why, Date = DateTimeOffset.UtcNow, Places = places.ConvertAll(p => Short(p, entry)), Files = prints.Count, Bytes = total, LeftOut = left, Locked = entry.Choices.Locked != null,
                Print = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', prints.Select(p => $"{p.Value} {p.Key}"))))),
            };
            using StreamWriter note = new(zip.CreateEntry(Note).Open());
            note.Write(Json.Text(about));
        }
        List<(string Name, Saved About)> before = List(entry.Folder);
        // Without a change there's nothing new to keep, unless it's another version that left them like this.
        if (about.Files == 0 || before.FirstOrDefault().About is { } last && last.Print == about.Print && last.Places.SequenceEqual(about.Places) && (Versions.Same(last.Version, about.Version) || why is Saved.ByHand or Saved.Undo)) { File.Delete(fresh); return null; }
        string at = about.Date.ToString(Stamp, CultureInfo.InvariantCulture), final = at;
        for (int i = 2; File.Exists(Path.Combine(folder, final + ".zip")); i++) final = $"{at}-{i}";
        Files.Retry(() => File.Move(fresh, Path.Combine(folder, final + ".zip")));
        return final;
    }

    // ---- To another PC ----

    // Windows starts these when they're opened, or by themselves in some folders. No program's settings need them.
    static readonly HashSet<string> Starts = new(Code.Concat([".lnk", ".url", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".jse", ".wsf", ".wsh", ".hta", ".scr", ".com", ".cpl", ".reg", ".pif", ".application", ".msc", ".jar"]), StringComparer.OrdinalIgnoreCase);

    /// <summary>Saves the settings as they are now into a file. False if there are none.</summary>
    public static bool Export(Entry entry, string file)
    {
        File.Delete(file);
        string? name = Save(entry, Saved.ByHand);
        if (name == null && Places(entry).Count == 0) return false; // Not the ones of a program that isn't used anymore.
        if ((name ?? List(entry.Folder).FirstOrDefault().Name) is not { } last) return false;
        File.Copy(Path.Combine(entry.Folder.Backups, last + ".zip"), file);
        Tidy(entry.Folder);
        return true;
    }

    /// <summary>
    /// Takes in settings that were saved on another PC, among the saved ones of this program. Only folders where a program of
    /// this name would have its settings count, and nothing that Windows would start. Returns its name, or null if nothing's left.
    /// </summary>
    public static string? Import(Entry entry, byte[] zip)
    {
        using ZipArchive from = new(new MemoryStream(zip), ZipArchiveMode.Read);
        if (from.GetEntry(Note) is not { Length: < 1 << 20 } said) throw new Problem(Lang.Backups.Damaged);
        Saved about;
        using (StreamReader reader = new(said.Open())) about = Json.Read(reader.ReadToEnd(), Json.Default.Saved);
        HashSet<string> names = NamesOf(entry);
        List<string> places = [];
        string name = $"{DateTimeOffset.UtcNow.ToString(Stamp, CultureInfo.InvariantCulture)}-pc", file = Path.Combine(entry.Folder.Backups, name + ".zip");
        Directory.CreateDirectory(entry.Folder.Backups);
        SortedDictionary<string, string> prints = new(StringComparer.Ordinal);
        long total = 0;
        int left = 0;
        try
        {
            using (ZipArchive to = ZipFile.Open(file + ".new", ZipArchiveMode.Create))
            {
                foreach (ZipArchiveEntry item in from.Entries)
                {
                    string[] parts = item.FullName.Split('/');
                    if (item.FullName == Note || item.FullName.EndsWith('/')) continue;
                    if (parts.Length < 2 || !int.TryParse(parts[0], NumberStyles.None, null, out int at) || at >= about.Places.Count || !Usable(about.Places[at], names, entry) || parts.Skip(1).Any(p => p.Length == 0 || p is "." or ".." || p.IndexOfAny(['\\', ':']) >= 0 || p.Any(char.IsControl) || Path.GetInvalidFileNameChars().Any(p.Contains)) || Starts.Contains(Path.GetExtension(item.Name.TrimEnd('.', ' '))) || prints.Count >= MostFiles) { left++; continue; }
                    if (!places.Contains(about.Places[at])) places.Add(about.Places[at]);
                    string key = $"{places.IndexOf(about.Places[at])}/{string.Join('/', parts.Skip(1))}";
                    using MemoryStream bytes = new();
                    using (Stream open = item.Open())
                    {
                        byte[] room = new byte[1 << 16];
                        while (open.Read(room) is > 0 and int got) { bytes.Write(room, 0, got); if (bytes.Length > EachMost || total + bytes.Length > AllMost) throw new Problem(Lang.Backups.Damaged); }
                    }
                    total += bytes.Length;
                    if (!prints.TryAdd(key, Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray())))) throw new Problem(Lang.Backups.Damaged);
                    ZipArchiveEntry made = to.CreateEntry(key, CompressionLevel.Fastest);
                    made.LastWriteTime = item.LastWriteTime;
                    using Stream into = made.Open();
                    bytes.WriteTo(into);
                }
                using StreamWriter note = new(to.CreateEntry(Note).Open());
                note.Write(Json.Text(new Saved
                {
                    Version = about.Version.Length < 100 ? about.Version : "", Why = Saved.OtherPc, Date = DateTimeOffset.UtcNow, Places = places, Files = prints.Count, Bytes = total, LeftOut = left + about.LeftOut, Locked = about.Locked,
                    Print = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', prints.Select(p => $"{p.Value} {p.Key}"))))),
                }));
            }
            if (prints.Count == 0) return null;
            File.Move(file + ".new", file, true);
            return name;
        }
        finally { if (File.Exists(file + ".new")) File.Delete(file + ".new"); }
    }

    /// <summary>True for a folder that a program of this name would have in the user's own ones, such as "{appdata}/Aseprite", "{user}/.aseprite" or "{appdata}/Godot/app_userdata/Pixelorama".</summary>
    static bool Usable(string place, HashSet<string> names, Entry entry)
    {
        if (place == OwnFolder) return entry.Choices.Own != null;
        if (place == LockedFolder) return entry.Choices.Locked != null;
        string[] parts = place.Split('/');
        if (parts.Length is < 2 or > 4 || !Homes.Any(h => h.Name == parts[0]) || parts.Skip(1).Any(p => p.Length == 0 || p is "." or ".." || p.IndexOfAny(['\\', ':']) >= 0 || p.Any(char.IsControl) || p.EndsWith('.') || p.EndsWith(' '))) return false;
        if (Shared.Contains(parts[1]) || !names.Contains(Plain(parts[^1])) || Passing().IsMatch(parts[^1])) return false;
        return parts[0] == "{user}" ? parts.Length == 2 && parts[1].StartsWith('.') : parts.Length < 4 || parts[2] == "app_userdata";
    }

    static string Name(string key, string folder, FileInfo file) => $"{key}/{Path.GetRelativePath(folder, file.FullName).Replace('\\', '/')}";

    /// <summary>A folder written so that it's found again if the user's folder is called something else one day.</summary>
    static string Short(string folder, Entry entry) => folder == Apart.At(entry) ? OwnFolder : folder == Locking.Home(entry.Folder) ? LockedFolder :
        Homes.FirstOrDefault(h => h.Folder.Length > 0 && Files.Inside(h.Folder, folder)) is { Name: { } name } home ? $"{name}/{Path.GetRelativePath(home.Folder, folder).Replace('\\', '/')}" : folder;

    static string Long(string place, Entry entry) => place == OwnFolder ? Apart.At(entry) : place == LockedFolder ? Locking.Home(entry.Folder) : Homes.FirstOrDefault(h => place.StartsWith(h.Name + "/", StringComparison.Ordinal)) is { Name: { } name } home ? Path.GetFullPath(Path.Combine(home.Folder, place[(name.Length + 1)..])) : place;

    /// <summary>Only the last few are kept. "but" are ones that are needed right now.</summary>
    public static void Tidy(ProgramFolder folder, params string?[] but)
    {
        foreach ((string name, _) in List(folder).Skip(Most)) if (!but.Contains(name)) File.Delete(Path.Combine(folder.Backups, name + ".zip"));
    }

    // ---- Going back to them ----

    /// <summary>What was saved, the last one first.</summary>
    public static List<(string Name, Saved About)> List(ProgramFolder folder)
    {
        List<(string, Saved)> all = [];
        if (!Directory.Exists(folder.Backups)) return all;
        foreach (string file in Directory.GetFiles(folder.Backups, "*.zip"))
        {
            try
            {
                using ZipArchive zip = ZipFile.OpenRead(file);
                if (zip.GetEntry(Note) is not { Length: < 1 << 20 } note) continue;
                using StreamReader reader = new(note.Open());
                all.Add((Path.GetFileNameWithoutExtension(file), Json.Read(reader.ReadToEnd(), Json.Default.Saved)));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or Problem) { } // Damaged. The others are still good.
        }
        return [.. all.OrderByDescending(b => b.Item2.Date)];
    }

    /// <summary>
    /// After going back a version, the settings are still as the newer one left them, and the older one may not understand
    /// that. This is the backup from when it was last in use, or null if there's nothing to decide.
    /// </summary>
    public static (string Name, Saved About)? Before(Entry entry)
    {
        List<(string Name, Saved About)> all = List(entry.Folder);
        if (entry.Installed is not { } now || all.FirstOrDefault() is not { About.Why: Saved.Back } last || entry.Choices.Settled == last.Name) return null;
        return all.Skip(1).Where(b => Versions.Same(b.About.Version, now.Version) && b.About.Print != last.About.Print).Select(b => ((string, Saved)?)b).FirstOrDefault();
    }

    /// <summary>
    /// Puts saved settings back. How they are now is saved first, so this can be undone, too. Files that weren't there back
    /// then stay. Returns how many it put back.
    /// </summary>
    public static int Restore(Entry entry, string name)
    {
        string file = Path.Combine(entry.Folder.Backups, name + ".zip");
        Saved about = List(entry.Folder).FirstOrDefault(b => b.Name == name).About ?? throw new Problem(Lang.Backups.Gone);
        Save(entry, Saved.Undo);
        int count = 0;
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(file);
            // What it had next to itself, too, is kept apart from what it has there with the lock, or without.
            string at = about.Locked == (entry.Choices.Locked != null) ? entry.Folder.App : about.Locked ? Locking.Beside(entry.Folder) : Locking.Before(entry.Folder);
            foreach (ZipArchiveEntry item in zip.Entries)
            {
                string[] parts = item.FullName.Split('/', 2);
                if (item.FullName == Note || parts.Length < 2 || parts[1].Length == 0) continue;
                string folder = parts[0] == Beside ? at : int.TryParse(parts[0], out int place) && place >= 0 && place < about.Places.Count ? Long(about.Places[place], entry) : throw new Problem(Lang.Backups.Damaged);
                string to = Path.GetFullPath(Path.Combine(folder, parts[1]));
                if (!Files.Inside(folder, to) || to.Length <= folder.Length) throw new Problem(Lang.Backups.Damaged);
                if (!Files.Straight(folder, to) || Files.Linked(to)) continue; // Leads somewhere else by now.
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                item.ExtractToFile(to + ".sourcebk", true);
                Files.Retry(() => File.Move(to + ".sourcebk", to, true));
                count++;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { throw new Problem(Lang.Backups.Couldnt(ex.Message)); }
        Tidy(entry.Folder, name);
        return count;
    }
}
