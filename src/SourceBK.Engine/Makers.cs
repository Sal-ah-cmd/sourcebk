using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>A finished file that a project's makers put up for download. "Sha256" is what their site says it is, if it does.</summary>
public sealed record MakersFile(string Name, string Url, long Size, string? Sha256, string Id)
{
    /// <summary>What this very file is. If that's another one later, someone has put another file in its place.</summary>
    public string Print => $"{Name} {Sha256 ?? Id}";
}

/// <summary>One release with everything that hangs on it.</summary>
public sealed record MakersRelease(string Release, bool Early, List<MakersFile> Files, DateTimeOffset? Date = null)
{
    /// <summary>What its makers wrote about it, as they wrote it.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Many projects also publish a finished program. For those, the user can choose: build it here, or take theirs. What's
/// downloaded isn't built here, and that's said wherever it matters. Only files that SourceBK can look after are taken: a zip,
/// a tar.gz or a single program. An installer puts things all over the PC, and then nobody could go back a version or
/// remove it cleanly.
/// </summary>
public static partial class Makers
{
    /// <summary>The "type" of a recipe without steps, for a project that SourceBK can't build but that has a download.</summary>
    public const string Only = "download";

    /// <summary>How the sites are asked. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, byte[]> Get { get; set; } = (url, cancel) => Downloads.Small(url, cancel, 16 << 20);

    /// <summary>How a file is downloaded. Returns its fingerprint. Tests put something else here.</summary>
    internal static Func<MakersFile, string, Action<long, long>, CancellationToken, string> Fetch { get; set; } = (file, to, far, cancel) =>
    {
        try { return Downloads.Get(file.Url, to, far, cancel); }
        catch (Problem) when (!cancel.IsCancellationRequested) // Not every server sends files in parts.
        {
            Downloads.Whole(file.Url, to, (done, all) => far(done, all ?? Math.Max(done, file.Size)), cancel);
            return Files.Hash(to);
        }
    };

    /// <summary>How the beginning of a file is looked at without downloading all of it. Tests put something else here.</summary>
    internal static Func<MakersFile, CancellationToken, byte[]> Start { get; set; } = (file, cancel) => Downloads.Beginning(file.Url, 2 << 20, cancel);

    // Looking at a program comes before getting it, and the site only answers so many questions in an hour.
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);
    static readonly Lock gate = new();
    static (string Link, DateTime When, List<MakersRelease> All)? last;

    internal static void Forget() { lock (gate) last = null; }

    /// <summary>True if this project's site can say what its makers publish.</summary>
    public static bool Asks(string link) => SourceCheck.Asks(link);

    /// <summary>The last releases with their files, the way the site lists them. Throws a Problem if it doesn't answer.</summary>
    public static List<MakersRelease> Releases(string link, CancellationToken cancel)
    {
        lock (gate) if (last is { } had && had.Link == link && DateTime.UtcNow - had.When < Fresh) return had.All;
        if (SourceCheck.Parts(link) is not { Name.Length: > 0 } parts || !Asks(link)) return [];
        string path = $"{parts.Owner}/{parts.Name}";
        byte[] answer = Get(parts.Site switch
        {
            "github.com" => $"https://api.github.com/repos/{path}/releases?per_page=30",
            "gitlab.com" => $"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(path)}/releases?per_page=30",
            _ => $"https://codeberg.org/api/v1/repos/{path}/releases?limit=30",
        }, cancel);
        List<MakersRelease> all;
        try { all = Read(answer, parts.Site); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { throw new Problem(Lang.Makers.NoSense(parts.Site)); }
        lock (gate) last = (link, DateTime.UtcNow, all);
        return all;
    }

    static List<MakersRelease> Read(byte[] answer, string site)
    {
        using JsonDocument document = JsonDocument.Parse(answer);
        List<MakersRelease> all = [];
        if (document.RootElement.ValueKind != JsonValueKind.Array) return all;
        foreach (JsonElement release in document.RootElement.EnumerateArray())
        {
            if (SourceCheck.Text(release, "tag_name") is not { Length: > 0 and < 200 } tag || Yes(release, "draft") || Yes(release, "upcoming_release")) continue;
            JsonElement? files = SourceCheck.Part(release, "assets");
            if (site == "gitlab.com") files = files is { } more ? SourceCheck.Part(more, "links") : null;
            List<MakersFile> found = [];
            if (files is { ValueKind: JsonValueKind.Array } list)
                foreach (JsonElement one in list.EnumerateArray())
                {
                    string? name = SourceCheck.Text(one, "name"), url = SourceCheck.Text(one, "browser_download_url") ?? SourceCheck.Text(one, "direct_asset_url") ?? SourceCheck.Text(one, "url");
                    if (name == null || url == null) continue;
                    if (site == "gitlab.com" && Uri.TryCreate(url, UriKind.Absolute, out Uri? to)) name = Uri.UnescapeDataString(to.AbsolutePath.Split('/')[^1]) is { Length: > 0 } real && Kind(real) != null ? real : name; // There, a link can be called anything.
                    if (!Plain().IsMatch(name) || !url.StartsWith("https://", StringComparison.Ordinal)) continue;
                    long size = long.TryParse(SourceCheck.Text(one, "size"), out long bytes) ? bytes : 0;
                    string? digest = SourceCheck.Text(one, "digest") is { } said && Digest().Match(said) is { Success: true } match ? match.Groups[1].Value : null;
                    found.Add(new(name, url, size, digest, $"{SourceCheck.Text(one, "id")} {size} {SourceCheck.Text(one, "updated_at") ?? SourceCheck.Text(one, "created_at")}".Trim()));
                }
            string? when = SourceCheck.Text(release, "published_at") ?? SourceCheck.Text(release, "released_at");
            all.Add(new(tag, Yes(release, "prerelease"), found, DateTimeOffset.TryParse(when, System.Globalization.CultureInfo.InvariantCulture, out DateTimeOffset date) ? date : null) { Notes = SourceCheck.Text(release, "body") ?? SourceCheck.Text(release, "description") });
        }
        return all;

        static bool Yes(JsonElement from, string name) => SourceCheck.Part(from, name) is { ValueKind: JsonValueKind.True };
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 ._+()\[\]~@,-]{0,180}$")] private static partial Regex Plain();
    [GeneratedRegex(@"^sha256:([0-9a-f]{64})$")] private static partial Regex Digest();

    // ---- Which file ----

    [GeneratedRegex(@"(?<![a-z])win(dows)?([-_. ]?(x?64|x?86|32|arm64|10|11|7|8))?(?![a-z])|(?<![a-z])(w64|w32|mingw\d*|msvc\d*|winnt)(?![a-z])")] private static partial Regex Windows();
    [GeneratedRegex(@"(?<![a-z])(linux(32|64)?|ubuntu|debian|fedora|centos|rhel|musl\w*|manylinux\w*|steamos)(?![a-z])")] private static partial Regex Linux();
    [GeneratedRegex(@"(?<![a-z])(mac(os|osx)?|osx|darwin|apple|android|ios|web|html5|wasm\d*|freebsd|openbsd|netbsd|dragonfly|solaris|illumos|haiku|flatpak|ps[345v]|switch|wii\w*|n?3ds|xbox\w*)(?![a-z])")] private static partial Regex Elsewhere();
    [GeneratedRegex(@"(?<![a-z])(arm(64|32|v\d\w*|hf|el)?|aarch64|riscv\w*|ppc\w*|powerpc\w*|s390x?|mips\w*|loong\w*)(?![a-z])")] private static partial Regex Arm();
    [GeneratedRegex(@"(?<![a-z0-9])(x64|x86[-_.]64|amd64|win[-_]?x?64|w64|windows[-_]?x?64|64[-_ ]?bits?|64)(?![0-9])")] private static partial Regex Wide();
    [GeneratedRegex(@"(?<![a-z0-9])(x86(?![-_.]?64)|win[-_]?x?(32|86)|w32|windows[-_]?(32|x86)|i[3-6]86|ia32|32[-_ ]?bits?|32)(?![0-9])")] private static partial Regex Narrow();
    [GeneratedRegex(@"(?<![a-z])(src|sources?|source[-_ ]?code|symbols?|pdbs?|dbg|dsym|debug\w*|templates?|sdk|devel|dev|headers?|docs?|documentation|manual|patch|diff|sbom|licen[cs]es?|test[-_ ]?(data|suite)|(unit)?tests?|assets)(?![a-z])")] private static partial Regex Aside();
    [GeneratedRegex(@"(?<![a-z])(set[-_ ]?up|install(er)?|inst|unattended|msi|msix|appx|update[rs]?|upgrade|delta)(?![a-z])")] private static partial Regex Setup();
    [GeneratedRegex(@"(?<![a-z])(portable|standalone|no[-_ ]?install(er)?)(?![a-z])")] private static partial Regex Carried();
    [GeneratedRegex(@"(?<![a-z])(mono|dotnet|net\d+|console|cli|servers?|headless|nightly|canary|legacy|old|demo|min(imal)?|lite|light|steam|egs|gog|cuda\w*|rocm\w*|opencl|directml|avx\w*|sse\d*|gles\d*|examples?|samples?|plugins?|add-?ons?|extras?|themes?|fonts?|lang(uage)?s?|translations?|tools?|utils?|lib(s|rary|raries)?)(?![a-z])")] private static partial Regex Variant();
    [GeneratedRegex(@"(?<![a-z])gnu(?![a-z])")] private static partial Regex Gnu();

    /// <summary>What a name says about the system it's for: this one, another one, or nothing.</summary>
    static bool? Ours(string name, string system)
    {
        bool windows = system.StartsWith("windows", StringComparison.Ordinal), linux = system.StartsWith("linux", StringComparison.Ordinal), forWindows = Windows().IsMatch(name), forLinux = Linux().IsMatch(name);
        return windows && forWindows || linux && forLinux ? true : forWindows || forLinux || Elsewhere().IsMatch(name) ? false : null;
    }

    /// <summary>How a file is packed, for those that SourceBK takes: "zip", "tar" or "exe".</summary>
    public static string? Kind(string name) => name.ToLowerInvariant() is var n && n.EndsWith(".zip", StringComparison.Ordinal) ? "zip"
        : n.EndsWith(".tar.gz", StringComparison.Ordinal) || n.EndsWith(".tgz", StringComparison.Ordinal) || n.EndsWith(".tar", StringComparison.Ordinal) ? "tar" : n.EndsWith(".exe", StringComparison.Ordinal) ? "exe" : null;

    /// <summary>True for a file that says it installs something.</summary>
    static bool Installs(string name) => name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) || Kind(name) != null && Setup().IsMatch(name.ToLowerInvariant()) && !Carried().IsMatch(name.ToLowerInvariant());

    /// <summary>True if there's something for this PC, but only in a form that SourceBK can't look after.</summary>
    public static bool OnlyInstaller(MakersRelease release, IReadOnlyList<string> names, string system) =>
        system.StartsWith("windows", StringComparison.Ordinal) && Fitting(release.Files, names, system, Kinds.App).Count == 0 && release.Files.Any(f => Installs(f.Name) && Ours(f.Name.ToLowerInvariant(), system) != false);

    /// <summary>
    /// The files that are most likely the program for this PC, the best one first. All there is to go by are their names, so
    /// this can be wrong. Then the user picks another one. "names" is what the program is called.
    /// </summary>
    public static List<MakersFile> Fitting(IReadOnlyList<MakersFile> files, IReadOnlyList<string> names, string system, string kind = Kinds.App)
    {
        if (Kinds.Used(kind)) return [.. files.Select(f => (File: f, Worth: Loose(f.Name.ToLowerInvariant(), names, kind))).Where(f => f.Worth != null).OrderByDescending(f => f.Worth).Select(f => f.File)];
        bool windows = system.StartsWith("windows", StringComparison.Ordinal), arm = system.EndsWith("arm64", StringComparison.Ordinal), sorted = files.Any(f => Ours(f.Name.ToLowerInvariant(), system) != null);
        // A name can have words in it that mean something here: "Command Line Tools", "Legacy Update".
        string Rest(string name) => names.Aggregate(name.ToLowerInvariant(), (all, n) => n.Length > 2 ? all.Replace(n.ToLowerInvariant(), " ").Replace(n.ToLowerInvariant().Replace(' ', '-'), " ").Replace(n.ToLowerInvariant().Replace(' ', '_'), " ") : all);
        double? Worth(MakersFile file)
        {
            string name = file.Name.ToLowerInvariant(), rest = Rest(file.Name);
            bool? ours = Ours(rest, system);
            if (Kind(name) is not { } kind || kind == "exe" && !windows || Setup().IsMatch(rest) && !Carried().IsMatch(rest) || Aside().IsMatch(rest)) return null;
            if (ours == false || ours == null && sorted && kind != "exe") return null; // If the others say what they're for, this one would, too.
            if (Arm().IsMatch(rest) && !arm) return null;
            return (ours == true ? 20 : 0) + (Wide().IsMatch(rest) ? 15 : Narrow().IsMatch(rest) ? -15 : 0) + (arm && Arm().IsMatch(rest) ? 40 : 0) + (Carried().IsMatch(rest) ? 20 : 0) + (kind == "zip" ? 6 : kind == "tar" ? 3 : 0)
                - 12 * Variant().Count(rest) - (windows && Gnu().IsMatch(rest) ? 2 : 0) + names.Max(n => Finder.Alike(Path.GetFileNameWithoutExtension(name), n)) / 5.0 + Math.Min(3, Math.Log2(Math.Max(1, file.Size >> 20))) / 2 - name.Length / 50.0;
        }
        return [.. files.Select(f => (File: f, Worth: Worth(f))).Where(f => f.Worth != null).OrderByDescending(f => f.Worth).Select(f => f.File)];
    }

    [GeneratedRegex(@"(?<![a-z])(chrome|chromium|crx|mv3)(?![a-z])")] private static partial Regex Chrome();
    [GeneratedRegex(@"(?<![a-z])(firefox|gecko|xpi|safari|edge|opera|thunderbird)(?![a-z])")] private static partial Regex OtherBrowser();
    [GeneratedRegex(@"(?<![a-z])(web[-_ ]?fonts?|woff2?|variable|vf|mac|linux)(?![a-z])")] private static partial Regex NotDesktop();

    /// <summary>The same for what no program is in: a zip for any PC.</summary>
    static double? Loose(string name, IReadOnlyList<string> names, string kind) =>
        !name.EndsWith(".zip", StringComparison.Ordinal) || Aside().IsMatch(name) || kind == Kinds.Extension && OtherBrowser().IsMatch(name) && !Chrome().IsMatch(name) ? null
            : (kind == Kinds.Extension && Chrome().IsMatch(name) ? 40 : 0) - (kind == Kinds.Font && NotDesktop().IsMatch(name) ? 20 : 0) + names.Max(n => Finder.Alike(Path.GetFileNameWithoutExtension(name), n)) / 5.0 - name.Length / 50.0;

    // A number of its own, or one with dots. Not the one in "x64", "win32", "qt6" or "64bit", because those tell files apart.
    [GeneratedRegex(@"(?<!\d\.?)(?:(?<![A-Za-z])v?\d+(?:\.\d+)*|(?<=[A-Za-z])\d+(?:\.\d+)+)(?!\d|\.\d|[-_ ]?bits?(?![a-z]))", RegexOptions.IgnoreCase)] private static partial Regex Version();

    /// <summary>A file's name without its version. So the same one is found again in the next release.</summary>
    public static string Like(string name) => Version().Replace(name, "#");

    /// <summary>The file to take from a release: the one that's like what the user picked before, or else the best guess.</summary>
    public static MakersFile? Pick(MakersRelease release, IReadOnlyList<string> names, string system, string? like, string kind = Kinds.App)
    {
        List<MakersFile> all = Fitting(release.Files, names, system, kind);
        return like == null ? all.FirstOrDefault() : all.Find(f => Like(f.Name) == like) ?? all.FirstOrDefault();
    }

    // ---- What it should be ----

    [GeneratedRegex(@"^([0-9a-fA-F]{64})(?:\s+[ *]?(.+?))?\s*$", RegexOptions.Multiline)] private static partial Regex Sum();
    [GeneratedRegex(@"sha[-_ ]?256|check[-_ ]?sums?|^sums", RegexOptions.IgnoreCase)] private static partial Regex Sums();

    /// <summary>The fingerprint in a list that the makers put next to their files, or null if there's none for this file.</summary>
    public static string? Published(MakersRelease release, MakersFile file, CancellationToken cancel)
    {
        MakersFile? own = release.Files.Find(f => f.Name.Equals(file.Name + ".sha256", StringComparison.OrdinalIgnoreCase) || f.Name.Equals(file.Name + ".sha256sum", StringComparison.OrdinalIgnoreCase) || f.Name.Equals(file.Name + ".sha256.txt", StringComparison.OrdinalIgnoreCase));
        MakersFile? list = own ?? release.Files.Find(f => f.Size < 1 << 20 && Kind(f.Name) == null && Sums().IsMatch(f.Name) && !f.Name.EndsWith(".sig", StringComparison.OrdinalIgnoreCase) && !f.Name.EndsWith(".asc", StringComparison.OrdinalIgnoreCase));
        if (list == null) return null;
        try
        {
            string text = Encoding.UTF8.GetString(Get(list.Url, cancel));
            foreach (Match line in Sum().Matches(text))
                if (line.Groups[2].Success ? line.Groups[2].Value.Replace('\\', '/').Split('/')[^1] == file.Name : own != null) return line.Groups[1].Value.ToLowerInvariant();
        }
        catch (Problem) { cancel.ThrowIfCancellationRequested(); } // Then there's only what the site says.
        return null;
    }

    /// <summary>What programs that make installers leave in them.</summary>
    static readonly byte[][] Marks = [.. new[] { "JR.Inno.Setup", "Nullsoft.NSIS", "NullsoftInst", ".wixburn", "InstallShield", "SquirrelTemp", "SquirrelSetup", "Caphyon.AdvancedInstaller", "BitRock Installer", "Setup Factory" }.SelectMany(m => new[] { Encoding.ASCII.GetBytes(m), Encoding.Unicode.GetBytes(m) })];

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> seen = [];

    /// <summary>
    /// Many installers are called like the program itself. They say what they are near their beginning, so a small part of the
    /// file is enough to know, before anyone downloads all of it.
    /// </summary>
    internal static bool Hidden(MakersFile file, CancellationToken cancel)
    {
        if (Kind(file.Name) != "exe" || Portable(file.Name)) return false;
        if (seen.TryGetValue(file.Print, out bool known)) return known;
        try
        {
            byte[] start = Start(file, cancel);
            return seen[file.Print] = Marks.Any(m => start.AsSpan().IndexOf(m) >= 0);
        }
        catch (Exception ex) when (ex is Problem or HttpRequestException or IOException or TaskCanceledException) { cancel.ThrowIfCancellationRequested(); return false; } // Then it's found out once it's here.
    }

    /// <summary>True for a program that turns out to be an installer, whatever it's called.</summary>
    public static bool IsInstaller(string exe)
    {
        const int most = 16 << 20, overlap = 64;
        using FileStream stream = new(exe, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] room = new byte[(1 << 20) + overlap];
        int kept = 0;
        for (long far = 0; far < most;)
        {
            int got = stream.ReadAtLeast(room.AsSpan(kept), room.Length - kept, false);
            if (got == 0) return false;
            Span<byte> now = room.AsSpan(0, kept + got);
            foreach (byte[] mark in Marks) if (now.IndexOf(mark) >= 0) return true;
            far += got;
            kept = Math.Min(overlap, now.Length);
            now[^kept..].CopyTo(room);
        }
        return false;
    }

    /// <summary>Some portable programs unpack themselves with an installer's tools. Those say that they're portable.</summary>
    public static bool Portable(string name) => Carried().IsMatch(name.ToLowerInvariant());

    /// <summary>
    /// Tells Windows that a program came from the internet, as every browser does. Then Windows looks at it when it's opened
    /// the first time, and asks if hardly anyone has it. What was built here has no such note, because it came from nowhere.
    /// </summary>
    internal static void Note(string exe, string url)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { File.WriteAllText(exe + ":Zone.Identifier", $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={url}\r\n"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { } // Some drives can't hold it.
    }

    // ---- What stays on this PC ----

    const string Sha = "sha256:";
    static string Folder(ProgramFolder program) => Path.Combine(program.Given, "makers");

    /// <summary>The download that a version came from, if it's still here.</summary>
    internal static string? Kept(ProgramFolder program, string commit) =>
        commit.StartsWith(Sha, StringComparison.Ordinal) && commit[Sha.Length..] is { Length: 64 } print && print.All(char.IsAsciiHexDigitLower) && Path.Combine(Folder(program), print) is var folder && Directory.Exists(folder) ? Directory.GetFiles(folder).FirstOrDefault() : null;

    static string Got(ProgramFolder program) => Path.Combine(Folder(program), "ahead.txt");

    /// <summary>Gets a file that's needed for a later build, and writes down what it was.</summary>
    internal static void Ahead(ProgramFolder program, MakersRelease release, MakersFile file, Action<Progress> say, CancellationToken cancel)
    {
        (_, string commit, bool proven) = Take(program, release, file, say, _ => { }, cancel);
        Files.Write(Got(program), $"{file.Print}\n{commit}\n{proven}");
    }

    /// <summary>Gets the file, compares it with what it should be, and puts it where it stays. "Proven" is false if nobody published what it should be.</summary>
    internal static (string File, string Commit, bool Proven) Take(ProgramFolder program, MakersRelease release, MakersFile file, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string title = Lang.Build.Downloading(file.Name), part = Path.Combine(Folder(program), "part");
        if (File.Exists(Got(program)) && File.ReadAllLines(Got(program)) is [var print0, var commit0, var proven0] && print0 == file.Print && Kept(program, commit0) is { } there && Sha + Files.Hash(there) == commit0)
        {
            log($"{file.Name} was downloaded while another program was being built");
            return (there, commit0, proven0 == bool.TrueString);
        }
        Files.Delete(part);
        Directory.CreateDirectory(part);
        string fresh = Path.Combine(part, file.Name);
        say(new(title));
        log($"Downloading {file.Url}");
        if (file.Size > 8L << 30) throw new Problem(Lang.Download.Over8);
        string print = Fetch(file, fresh, (done, all) => say(new(title, Lang.Download.Far(done, all), all > 0 ? (int)Math.Min(100, done * 100 / all) : -1)), cancel);
        log($"{file.Name} has the SHA-256 fingerprint {print}");
        string? listed = Published(release, file, cancel);
        foreach ((string? said, string who) in new[] { (file.Sha256, "its site"), (listed, "its makers") })
        {
            if (said == null) continue;
            if (said != print) { Files.Delete(part); log($"But {who} published {said}"); throw new BuildProblem(Lang.Makers.WrongFile(file.Name)); }
            log($"That's the one that {who} published");
        }
        if (file.Sha256 == null && listed == null) log("Nobody published what it should be");
        string to = Path.Combine(Folder(program), print);
        Files.Delete(to);
        Files.Retry(() => Directory.Move(part, to));
        return (Path.Combine(to, file.Name), Sha + print, file.Sha256 != null || listed != null);
    }

    /// <summary>Only the download of the version that goes in stays. The one before is still there as a whole program.</summary>
    internal static void Hold(ProgramFolder program, string commit)
    {
        if (!Directory.Exists(Folder(program))) return;
        File.Delete(Got(program));
        foreach (string old in Directory.GetDirectories(Folder(program))) if (Sha + Path.GetFileName(old) != commit) Files.Delete(old);
    }
}

public sealed partial class Builder
{
    /// <summary>
    /// Turns the makers' download into a program in the "new" folder, checked like one that was built here as far as that goes.
    /// None of it runs outside the sandbox before it's installed. "here" is what a version came from whose download is still on this PC.
    /// </summary>
    public Built Take(ProgramFolder program, Recipe recipe, string release, MakersRelease? from, MakersFile? file, Choices choices, Action<Progress> say, Action<string> log, CancellationToken cancel, string? here = null)
    {
        DateTimeOffset began = DateTimeOffset.Now;
        string name = Versions.Named(recipe.Name, release);
        log($"SourceBK getting {name} from its makers for {system}, {began:yyyy-MM-dd HH:mm}");
        Room(program);
        using IDisposable inside = place.Enter(program);
        string archive, commit;
        bool? proven = null;
        if (here != null)
        {
            archive = Makers.Kept(program, here) ?? throw new Damaged();
            commit = "sha256:" + Files.Hash(archive);
            if (commit != here) throw new Damaged();
            log($"{Path.GetFileName(archive)} is still here from the last time");
            if (ProgramFolder.BuiltIn(program.App, true) is { } have && have.Commit == here) proven = have.Proven;
        }
        else (archive, commit, proven) = Makers.Take(program, from!, file!, say, log, cancel);

        say(new(Lang.Source.Unpacking));
        string called = Path.GetFileName(archive), unpacked = Path.Combine(program.Given, "unpacked");
        Files.Delete(program.Fresh);
        try
        {
            if (Makers.Kind(called) == "exe")
            {
                Directory.CreateDirectory(program.Fresh);
                File.Copy(archive, Path.Combine(program.Fresh, string.Concat(recipe.Name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.') + ".exe")); // Without the version, so that shortcuts go on working.
            }
            else
            {
                Archives.Unpack(archive, unpacked, cancel, out string top);
                Files.Retry(() => Directory.Move(top, program.Fresh));
            }
        }
        finally { Files.Delete(unpacked); }
        File.Delete(Path.Combine(program.Fresh, ProgramFolder.Record)); // Never one that someone else wrote.
        Files.Delete(Path.Combine(program.Fresh, Own.Originals));

        goes = null;
        string? found = null;
        // For a project without steps nobody knows what it is yet. If there's no program in the download, it can still be one of the others.
        if (!Kinds.Used(recipe.Kind) && Files.List(program.Fresh) is var there && Finder.Best(program.Fresh, there, [recipe.Name], system.StartsWith("windows", StringComparison.Ordinal)) == null)
        {
            found = Extensions.Best(program.Fresh, there) != null ? Kinds.Extension : AddonDestination.Lay(program.Fresh, Address.Name(recipe.Source), null) != null ? Kinds.AddOn : FontDestination.Best(program.Fresh, there).Count > 0 ? Kinds.Font : Web.Best(there) != null ? Kinds.Web : null;
            if (found != null) { recipe = recipe with { Kind = found }; log($"There's no program in it, but it's this: {found}"); }
        }
        if (Kinds.Used(recipe.Kind))
        {
            Settle(program, recipe, recipe.For(system)?.GoesTo, [], log);
            if (recipe.Kind == Kinds.Extension) Wants(program, name, release, choices, log);
            Built other = new()
            {
                Name = recipe.Name, Version = release, Commit = commit, Source = recipe.Source, File = called, Proven = proven, System = system, Date = began, For = goes, Kind = found,
                Scanned = Scan(program.Fresh, name, say, log, cancel), Files = Files.Fingerprints(program.Fresh),
            };
            other.Seconds = (int)(DateTimeOffset.Now - began).TotalSeconds;
            return Done(other);
        }
        string? known = recipe.For(system)?.Start?.Replace('\\', '/');
        string? start = known != null && File.Exists(Path.Combine(program.Fresh, known)) ? known : Finder.Best(program.Fresh, Files.List(program.Fresh), [recipe.Name, Address.Name(recipe.Source)], system.StartsWith("windows", StringComparison.Ordinal));
        if (start == null) { Files.Delete(program.Fresh); throw new BuildProblem(Lang.Makers.NoProgram(called)); }
        log($"The program is {start}");
        string exe = Path.Combine(program.Fresh, start);
        if (!Makers.Portable(called) && Makers.IsInstaller(exe)) { Files.Delete(program.Fresh); throw new BuildProblem(Lang.Makers.IsInstaller(called)); }
        bool scanned = Scan(program.Fresh, name, say, log, cancel);
        if (file != null) Makers.Note(exe, file.Url);
        windows = false;
        string? trial = Begin(program, start, release, choices.Trust == release, name, say, log, cancel);
        Built built = new()
        {
            Name = recipe.Name, Version = release, Commit = commit, Source = recipe.Source, File = called, Proven = proven, System = system, Start = start, Date = began,
            Kind = recipe.Type != null && !windows && trial is Trial.Good or Trial.Ended && Finder.InConsole(exe) ? Kinds.Command : null,
            Seconds = (int)(DateTimeOffset.Now - began).TotalSeconds, Files = Files.Fingerprints(program.Fresh), Scanned = scanned, Trial = trial,
        };
        return Done(built);

        Built Done(Built built)
        {
            Files.Write(Path.Combine(program.Fresh, ProgramFolder.Record), Json.Text(built));
            Makers.Hold(program, commit);
            log($"Finished in {built.Seconds} seconds");
            return built;
        }
    }
}

public sealed partial class Library
{
    static List<string> Names(Recipe recipe) => [.. new[] { recipe.Name, Address.Name(recipe.Source) }.Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The releases that have a finished program for this PC, with the file that would be taken. Empty if its makers publish none, or none that SourceBK can look after.</summary>
    public List<(MakersRelease Release, MakersFile File)> Offers(Recipe recipe, Choices? choices = null, CancellationToken cancel = default)
    {
        if (!Makers.Asks(recipe.Source)) return [];
        List<string> names = Names(choices?.CopyOf is { } first ? recipe with { Name = first } : recipe);
        List<(MakersRelease Release, MakersFile File)> all = [];
        // If the newest one only has an installer, there can still be something else from years ago. That's nothing to offer.
        DateTimeOffset? since = OnlyInstaller(recipe, cancel) ? (Newest(recipe, cancel)?.Date ?? DateTimeOffset.MaxValue.AddYears(-1)).AddYears(-1) : null;
        foreach (MakersRelease one in Makers.Releases(recipe.Source, cancel).Where(r => since == null || r.Date > since))
            // What its makers call an early version is one, also if its name doesn't say so.
            if (Versions.IsRelease(one.Release) && (!one.Early || Versions.IsBeta(one.Release) || choices?.Betas == true) && Makers.Pick(one, names, System, choices?.Like, recipe.Kind) is { } file && !all.Exists(a => a.Release.Release == one.Release) && (since == null || Makers.Kind(file.Name) != "exe" || Makers.Portable(file.Name))) all.Add((one, file));
        return all;
    }

    /// <summary>All files of a release that could be the program, the best guess first.</summary>
    public List<MakersFile> Choice(Recipe recipe, MakersRelease release) => Makers.Fitting(release.Files, Names(recipe), System, recipe.Kind);

    static MakersRelease? Newest(Recipe recipe, CancellationToken cancel)
    {
        List<MakersRelease> all = [.. Makers.Releases(recipe.Source, cancel).Where(r => !r.Early && r.Files.Count > 0)];
        return Versions.Latest(Versions.Buildable(all.Select(r => r.Release), null), false) is { } newest ? all.Find(r => r.Release == newest) : null;
    }

    /// <summary>True if the newest release has something for this PC, but only an installer.</summary>
    public bool OnlyInstaller(Recipe recipe, CancellationToken cancel) =>
        !Kinds.Used(recipe.Kind) && Makers.Asks(recipe.Source) && Newest(recipe, cancel) is { } newest && (Makers.OnlyInstaller(newest, Names(recipe), System) || Makers.Pick(newest, Names(recipe), System, null) is { } file && Makers.Hidden(file, cancel));

    /// <summary>The file behind a release, if it's still the one that was there when SourceBK first saw it. Otherwise the user is asked.</summary>
    (MakersRelease, MakersFile) Offered(Entry entry, string release, Action<string> log, CancellationToken cancel)
    {
        (MakersRelease from, MakersFile file) = Offers(entry.Recipe, entry.Choices with { Betas = true }, cancel).Find(o => o.Release.Release == release);
        if (file == null) throw new BuildProblem(Lang.Makers.NotFor(Versions.Named(entry.Recipe.Name, release)));
        if (entry.Choices.Prints.GetValueOrDefault(release) is not { } first) Change(entry, c => c with { Prints = new(c.Prints) { [release] = file.Print } });
        else if (first != file.Print && first.StartsWith(file.Name + " ", StringComparison.Ordinal)) // Another name means that the user picked another file.
        {
            log($"{file.Name} was {first} and is {file.Print} now");
            throw new Unanswered(new() { Release = release, Moved = file.Print }, Lang.Build.Moved(Versions.Pretty(release)));
        }
        return (from, file);
    }

    /// <summary>
    /// Takes the makers' download from now on, or builds it here again. The version in use stays until the other one is in.
    /// "like" is one of their files, by its name without the version.
    /// </summary>
    public Entry Take(Entry entry, bool makers, string? like = null)
    {
        using (Untouched(entry.Folder) ? null : OnlyOne())
        {
            entry = Now(entry);
            if (!makers && entry.Recipe.For(System) == null) throw new Problem(Lang.Makers.CantBuild(entry.Recipe.Name));
            if (entry.Choices.Makers == makers && entry.Choices.Like == like) return entry;
            Files.Delete(entry.Folder.Fresh); // It would still go in, although it isn't wanted anymore.
            File.Delete(entry.Folder.Question);
            bool same = entry.Choices.Makers == makers;
            return Change(entry, c => (same ? c : c with { Version = null, Code = null, Branch = null, Latest = null, Checked = null, Skip = null, Passed = false, Seen = [] }) with { Makers = makers, Like = makers ? like : null, Failed = null });
        }
    }

    /// <summary>For a project that SourceBK can't build but whose makers publish a finished program.</summary>
    public Recipe Unbuilt(string link)
    {
        string name = Address.Name(link);
        return new() { Name = Free(name == name.ToLowerInvariant() && name.Length > 1 ? char.ToUpperInvariant(name[0]) + name[1..] : name, link), Source = link, Type = Makers.Only };
    }

    /// <summary>Adds a program that its makers' download is taken of. No step of it ever runs here, so there's none to agree to.</summary>
    public Entry Add(Recipe recipe, string? like) => Take(Add(recipe), true, like);
}
