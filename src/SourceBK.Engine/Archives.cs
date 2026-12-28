using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>What a zip, a download link and a folder have in common: there's one version, and it's whatever is there now.</summary>
public abstract class LooseSource : ISource
{
    readonly Dictionary<string, List<string>> came = [];

    public abstract bool Handles(string link);
    public List<string> Releases(string link, CancellationToken cancel) => [];
    public abstract string Newest(string link, IEnumerable<string> known, CancellationToken cancel);
    public abstract string Fetch(string link, string release, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel);
    public abstract IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel);
    public IReadOnlyList<string> Tracked(string folder) => came.GetValueOrDefault(folder) ?? throw new Problem("The source has to be fetched first.");

    /// <summary>Brings the source folder in line with "from", touching only what's different, and remembers which files came with it.</summary>
    protected void Put(string from, List<string> files, string folder, string keep, CancellationToken cancel)
    {
        string list = Path.Combine(keep, "files.txt"); // Kept out of the build's reach, because it says what gets deleted.
        Files.Match(from, files, folder, File.Exists(list) ? File.ReadAllLines(list) : [], cancel);
        Files.Write(list, string.Join('\n', files));
        came[folder] = [.. files.Select(f => f.Replace('\\', '/'))];
    }

    /// <summary>Unpacks next to the source folder first. Then unchanged files keep their time, and a build goes on from the last one.</summary>
    protected string Unpacked(string archive, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string print = Files.Hash(archive), fresh = Path.Combine(keep, "unpacked");
        log($"{Path.GetFileName(archive)} has the SHA-256 fingerprint {print}");
        say(new("Unpacking"));
        try
        {
            List<string> files = Archives.Unpack(archive, fresh, cancel, out string top);
            Put(top, files, folder, keep, cancel);
        }
        finally { Files.Delete(fresh); }
        return "sha256:" + print;
    }
}

/// <summary>A link to a zip or tar.gz.</summary>
public sealed class DownloadSource(Home home) : LooseSource
{
    public override bool Handles(string link) => link.StartsWith("https://", StringComparison.Ordinal) && Address.Archive(link);

    public override string Newest(string link, IEnumerable<string> known, CancellationToken cancel)
    {
        (DateTimeOffset? changed, string print) = Downloads.About(link, cancel) ?? throw new Problem("This link leads to a page, not to a file. Copy the address of the download itself.");
        return known.FirstOrDefault(k => Versions.Id(k) == print) ?? Versions.Code(changed ?? DateTimeOffset.UtcNow, print);
    }

    /// <summary>The file behind the link. The last one stays, because after looking at a project comes building it.</summary>
    string Get(string link, string release, Action<Progress> say, CancellationToken cancel)
    {
        string name = Archives.Name(link), file = Path.Combine(home.Downloaded, name), note = Path.Combine(home.Downloaded, "from.txt"), from = $"{link}\n{Versions.Id(release)}";
        if (File.Exists(file) && File.Exists(note) && File.ReadAllText(note) == from) return file;
        Files.Delete(home.Downloaded);
        Directory.CreateDirectory(home.Downloaded);
        Downloads.Whole(link, file, (done, size) => say(size is > 0 and var all ? new("Downloading the source", $"{done >> 20} of {all >> 20} MB", (int)(done * 100 / all)) : new("Downloading the source", $"{done >> 20} MB")), cancel);
        Files.Write(note, from);
        return file;
    }

    public override IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel) => Archives.Look(Get(link, release, say, cancel), folder, cancel);

    public override string Fetch(string link, string release, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string print = Unpacked(Get(link, release, say, cancel), folder, keep, say, log, cancel);
        Files.Delete(home.Downloaded); // It has done its job.
        return print;
    }
}

/// <summary>
/// A zip or a folder on this PC. Both are only ever read. Of a zip there's a copy with the program, so it can be built
/// again when the zip is long gone.
/// </summary>
public sealed class LocalSource(Home home) : LooseSource
{
    public override bool Handles(string link) => Address.Local(link);

    public override string Newest(string link, IEnumerable<string> known, CancellationToken cancel)
    {
        string place = Address.Place(link);
        if (!Address.Folder(link))
        {
            FileInfo file = new(place);
            return file.Exists ? Versions.Code(file.LastWriteTimeUtc, Print($"{file.LastWriteTimeUtc.Ticks} {file.Length}"))
                : known.FirstOrDefault() ?? throw new Problem($"{place} isn't there anymore.");
        }
        List<FileInfo> files = What(place, cancel);
        // The time and size of every file. Reading them all would take long, and this is asked often.
        return Versions.Code(files.Max(f => f.LastWriteTimeUtc), Print(string.Join('\n', files.Select(f => $"{Path.GetRelativePath(place, f.FullName)} {f.LastWriteTimeUtc.Ticks} {f.Length}").Order(StringComparer.Ordinal))));
    }

    static string Print(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..40];

    // What tools leave in a project's folder. It isn't source, there can be a lot of it, and it's often tied to where it was made.
    static readonly HashSet<string> Leftovers = new([".git", ".hg", ".svn", ".vs", ".idea", ".godot", ".import", ".gradle", "node_modules", "__pycache__", ".sconf_temp"], StringComparer.OrdinalIgnoreCase);

    /// <summary>The files that make up a project, without what building it before has left there, and without following links out of it.</summary>
    List<FileInfo> What(string place, CancellationToken cancel)
    {
        DirectoryInfo top = new(place);
        if (!top.Exists) throw new Problem($"{place} isn't there anymore.");
        if (Files.Inside(place, home.Root) || Files.Inside(home.Root, place)) throw new Problem("That's SourceBK's own folder.");
        List<FileInfo> files = [];
        try { Collect(top, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem($"SourceBK couldn't read this folder. {ex.Message}"); }
        return files.Count > 0 ? files : throw new Problem("There are no files in this folder.");

        void Collect(DirectoryInfo dir, bool first)
        {
            cancel.ThrowIfCancellationRequested();
            List<FileInfo> here = [.. dir.EnumerateFiles().Where(f => !Link(f) && f.Name != ".git" && !f.Name.StartsWith(".sconsign", StringComparison.Ordinal))];
            if (!first && here.Any(f => f.Name == "CMakeCache.txt")) return; // A folder CMake built in.
            files.AddRange(here);
            if (files.Count > 300_000) throw new Problem("There are more than 300,000 files in this folder. Pick the folder of one project.");
            bool dotnet = here.Any(f => f.Extension is ".csproj" or ".fsproj" or ".vbproj");
            foreach (DirectoryInfo sub in dir.EnumerateDirectories())
                if (!Link(sub) && !Leftovers.Contains(sub.Name) && !(dotnet && sub.Name.ToLowerInvariant() is "bin" or "obj")) Collect(sub, false);
        }

        // OneDrive marks its files in the same way, but those lead nowhere else.
        static bool Link(FileSystemInfo info) => (info.Attributes & FileAttributes.ReparsePoint) != 0 && info.LinkTarget != null;
    }

    public override IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel)
    {
        string place = Address.Place(link);
        if (!Address.Folder(link)) return Archives.Look(place, folder, cancel);
        say(new("Looking at the folder"));
        List<string> files = [.. What(place, cancel).Select(f => Path.GetRelativePath(place, f.FullName).Replace('\\', '/'))];
        List<System.Text.RegularExpressions.Regex> fits = [.. wanted.Select(Project.Pattern)];
        try { Files.Match(place, [.. files.Where(f => fits.Any(p => p.IsMatch(f))).OrderBy(f => f.Count(c => c == '/')).Take(400)], folder, [], cancel); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem($"SourceBK couldn't read this folder. {ex.Message}"); }
        return files;
    }

    public override string Fetch(string link, string release, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string place = Address.Place(link);
        Directory.CreateDirectory(keep);
        try
        {
            if (Address.Folder(link))
            {
                say(new("Copying the folder"));
                Put(place, What(place, cancel).ConvertAll(f => Path.GetRelativePath(place, f.FullName)), folder, keep, cancel);
                return "folder:" + Versions.Id(release);
            }
            string own = Path.Combine(keep, Archives.Name(link));
            if (File.Exists(place))
            {
                say(new("Copying the file"));
                using (FileStream input = new(place, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), output = File.Create(own + ".new")) input.CopyTo(output);
                File.Move(own + ".new", own, true);
            }
            else if (File.Exists(own)) log($"{place} isn't there anymore. Using the copy.");
            else throw new Problem($"{place} isn't there anymore.");
            return Unpacked(own, folder, keep, say, log, cancel);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem($"SourceBK couldn't copy {place}. {ex.Message}"); }
    }
}

/// <summary>Opens zip and tar files that anyone could have made.</summary>
public static class Archives
{
    /// <summary>What to call a downloaded or copied archive here: only its kind counts.</summary>
    public static string Name(string link) => Address.Archive(link) && link.Contains(".zip", StringComparison.OrdinalIgnoreCase) ? "source.zip" : link.Contains(".tar", StringComparison.OrdinalIgnoreCase) && !link.Contains(".tar.gz", StringComparison.OrdinalIgnoreCase) ? "source.tar" : "source.tar.gz";

    /// <summary>For finding out what kind of project is in one.</summary>
    public static IReadOnlyList<string> Look(string archive, string folder, CancellationToken cancel)
    {
        string fresh = Path.Combine(folder, "unpacked");
        List<string> files = Unpack(archive, fresh, cancel, out string top);
        Files.Match(top, files, folder, [], cancel);
        Files.Delete(fresh);
        return [.. files.Select(f => f.Replace('\\', '/'))];
    }

    /// <summary>
    /// Unpacks into a new folder. Most archives have everything in one folder of their own, "goxel-0.15.1/...". "top" is where
    /// the project really starts, and the files are named from there.
    /// </summary>
    public static List<string> Unpack(string archive, string folder, CancellationToken cancel, out string top)
    {
        Files.Delete(folder);
        Directory.CreateDirectory(folder);
        long left = Math.Min(40L << 30, new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(Path.GetFullPath(folder))! : folder).AvailableFreeSpace - (1L << 30));
        byte[] room = new byte[1 << 17];

        // Never through a link, never outside the folder, and never more than there's room for, whatever the archive says.
        string Spot(string name)
        {
            string[] parts = name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".").ToArray();
            string at = Path.Combine([folder, .. parts]);
            if (name.StartsWith('/') || parts.Contains("..") || !Files.Inside(folder, at)) throw new Problem("This archive tries to put files outside its folder, so it wasn't used.");
            if (OperatingSystem.IsWindows() && parts.FirstOrDefault(Forbidden) is { } bad) throw new Problem($"This project has a file whose name Windows doesn't allow, so it can't be built here: {bad}");
            return at;
        }
        void Fill(Stream input, string at, bool runs)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            using (FileStream output = File.Create(at))
                while (input.Read(room) is > 0 and int got)
                {
                    cancel.ThrowIfCancellationRequested();
                    if ((left -= got) < 0) throw new Problem("There isn't enough room on this drive for what's in this archive.");
                    output.Write(room, 0, got);
                }
            if (runs && !OperatingSystem.IsWindows()) File.SetUnixFileMode(at, File.GetUnixFileMode(at) | UnixFileMode.UserExecute);
        }

        try
        {
            if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using ZipArchive zip = ZipFile.OpenRead(archive);
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (entry.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal)) continue; // What a Mac adds for itself.
                    if (entry.IsEncrypted) throw new Problem("This zip has a password. Unpack it and pick the folder instead.");
                    string at = Spot(entry.FullName);
                    if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')) { Directory.CreateDirectory(at); continue; }
                    using Stream input = entry.Open();
                    Fill(input, at, (entry.ExternalAttributes >> 16 & 0x49) != 0); // Links end up as small text files, as Git does it on Windows.
                }
            }
            else
            {
                using FileStream file = File.OpenRead(archive);
                using Stream plain = archive.EndsWith(".tar", StringComparison.OrdinalIgnoreCase) ? file : new GZipStream(file, CompressionMode.Decompress);
                using TarReader tar = new(plain);
                while (tar.GetNextEntry() is { } entry)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (entry.EntryType is TarEntryType.Directory) Directory.CreateDirectory(Spot(entry.Name));
                    else if (entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile) Fill(entry.DataStream ?? Stream.Null, Spot(entry.Name), (entry.Mode & UnixFileMode.UserExecute) != 0);
                    else if (entry.EntryType is TarEntryType.SymbolicLink) Fill(new MemoryStream(Encoding.UTF8.GetBytes(entry.LinkName)), Spot(entry.Name), false);
                    else if (entry.EntryType is TarEntryType.HardLink && Spot(entry.LinkName) is var same && File.Exists(same)) { using FileStream input = File.OpenRead(same); Fill(input, Spot(entry.Name), false); }
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { throw new Problem($"This archive can't be unpacked. {ex.Message}"); }

        top = folder;
        while (Directory.GetFileSystemEntries(top) is [var only] && Directory.Exists(only)) top = only;
        List<string> files = Files.List(top);
        return files.Count > 0 ? files : throw new Problem("There's nothing in this archive.");
    }

    static readonly char[] Never = ['<', '>', ':', '"', '|', '?', '*'];

    /// <summary>Names Windows can't have, or gives another meaning, such as "aux.c".</summary>
    static bool Forbidden(string name) =>
        name.IndexOfAny(Never) >= 0 || name.Any(c => c < ' ') || name.EndsWith('.') || name.EndsWith(' ') ||
        name.Split('.')[0].ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" or ['C', 'O', 'M', >= '1' and <= '9'] or ['L', 'P', 'T', >= '1' and <= '9'];
}
