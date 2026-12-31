using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>A security problem that's publicly known, in a version that's in use. "Fix" is the version that's out and doesn't have it, "Seen" if the user knows about it.</summary>
public sealed record Hole
{
    public string Id { get; set; } = "";
    public string About { get; set; } = "";
    public string? Fix { get; set; }
    public bool Seen { get; set; }
}

/// <summary>
/// Known security problems come from two places. The makers of a program can publish them on its page on GitHub, and
/// SourceBK asks there, as it does about new versions. The rest is in OSV, the public list that collects them for all
/// projects. That one is far too large for every PC, so a small one is made of it (see .github/workflows/known.yml), and
/// everyone gets the same. It's compared on this PC.
/// </summary>
public static partial class Holes
{
    /// <summary>These releases of this project have this problem.</summary>
    internal sealed record Line(string Project, string Id, string About, IReadOnlyList<string> Releases);

    /// <summary>What a program's makers have published themselves. "Range" says which versions have it, such as ">= 2.1.0, &lt; 2.8.0".</summary>
    public sealed record Told
    {
        public string Id { get; set; } = "";
        public string? Cve { get; set; }
        public string About { get; set; } = "";
        public List<string> Ranges { get; set; } = [];
    }

    const string From = "https://raw.githubusercontent.com/Sal-ah-cmd/sourcebk/known/";
    const int Most = 64 << 20;
    static readonly TimeSpan Day = TimeSpan.FromHours(20);

    /// <summary>How something is gotten, and how much it may be at most. Tests put something else here.</summary>
    internal static Func<string, int, CancellationToken, byte[]> Get { get; set; } = (url, most, cancel) => Downloads.Small(url, cancel, most);

    public static string List(Home home) => Path.Combine(home.Root, "known problems.gz");
    public static string About(Home home) => Path.Combine(home.Root, "known problems.txt"); // What the list says about itself, and when it was looked at last.
    static string TheirsFile(ProgramFolder program) => Path.Combine(program.Root, "problems.json");

    /// <summary>Where one problem is described.</summary>
    public static string Page(string id, string link) => id.StartsWith("GHSA-", StringComparison.Ordinal) ? $"{link}/security/advisories/{Uri.EscapeDataString(id)}" : $"https://osv.dev/vulnerability/{Uri.EscapeDataString(id)}";

    /// <summary>The same for every way that people write the address of a project.</summary>
    internal static string Project(string link)
    {
        string plain = link.Trim().ToLowerInvariant();
        int at = plain.IndexOf("://", StringComparison.Ordinal);
        plain = (at < 0 ? plain : plain[(at + 3)..]).TrimEnd('/');
        return plain.EndsWith(".git", StringComparison.Ordinal) ? plain[..^4] : plain;
    }

    // ---- The small list ----

    /// <summary>What a record of OSV says about projects in Git. One that was taken back says nothing.</summary>
    internal static List<Line> Read(JsonElement record)
    {
        List<Line> lines = [];
        if (SourceCheck.Text(record, "id") is not { Length: > 0 and < 60 } id || id.Any(char.IsWhiteSpace) || SourceCheck.Text(record, "withdrawn") != null || SourceCheck.Part(record, "affected") is not { ValueKind: JsonValueKind.Array } affected) return lines;
        string about = Notes.Short(SourceCheck.Text(record, "summary") ?? SourceCheck.Text(record, "details") ?? "", 140);
        foreach (JsonElement one in affected.EnumerateArray())
        {
            if (SourceCheck.Part(one, "versions") is not { ValueKind: JsonValueKind.Array } versions || SourceCheck.Part(one, "ranges") is not { ValueKind: JsonValueKind.Array } ranges) continue;
            List<string> releases = [.. versions.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).Where(v => v.Length < 100 && !v.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) && Versions.IsRelease(v))];
            if (releases.Count == 0) continue;
            foreach (string project in ranges.EnumerateArray().Where(r => SourceCheck.Text(r, "type") == "GIT").Select(r => SourceCheck.Text(r, "repo")).OfType<string>().Where(r => r.Length < 300 && !r.Any(char.IsWhiteSpace)).Select(Project).Distinct())
                lines.Add(new(project, id, about, releases));
        }
        return lines;
    }

    /// <summary>
    /// Makes the small list of all that OSV has about projects in Git, and a note with its date and fingerprint. Not for the
    /// Linux kernel: nobody builds that with this, and it would be a third of it.
    /// </summary>
    public static int Make(string zip, string folder, DateTimeOffset now)
    {
        List<Line> all = [];
        using (ZipArchive from = ZipFile.OpenRead(zip))
            foreach (ZipArchiveEntry entry in from.Entries.Where(e => e.Name.EndsWith(".json", StringComparison.Ordinal)))
            {
                using Stream open = entry.Open();
                try { using JsonDocument document = JsonDocument.Parse(open); all.AddRange(Read(document.RootElement).Where(l => !l.Project.StartsWith("git.kernel.org/", StringComparison.Ordinal) && !l.Project.EndsWith("/linux", StringComparison.Ordinal))); }
                catch (JsonException) { }
            }
        Directory.CreateDirectory(folder);
        string list = Path.Combine(folder, "known.gz");
        using (StreamWriter to = new(new GZipStream(File.Create(list), CompressionLevel.SmallestSize)))
            foreach (IGrouping<string, Line> project in all.GroupBy(l => l.Project).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                // Most problems of a project are in a hundred of its releases or more, and in nearly the same ones. So those are written down once, in order, and each problem says from which to which.
                List<string> releases = [.. project.SelectMany(l => l.Releases).Distinct().OrderBy(r => r, Comparer<string>.Create((a, b) => Versions.Compare(a, b) is not 0 and var way ? way : string.CompareOrdinal(a, b)))];
                Dictionary<string, int> at = releases.Select((r, i) => (r, i)).ToDictionary(r => r.r, r => r.i);
                to.Write($"{project.Key}\t{string.Join(' ', releases)}\n");
                foreach (Line line in project.OrderBy(l => l.Id, StringComparer.Ordinal)) to.Write($"\t{line.Id}\t{line.About}\t{string.Join(' ', Spans(line.Releases.Select(r => at[r])))}\n");
            }
        File.WriteAllText(Path.Combine(folder, "known.txt"), $"{now:yyyy-MM-dd}\n{Files.Hash(list)}\n{all.Count}\n");
        return all.Count;
    }

    /// <summary>"3-58" for all from 3 to 58.</summary>
    static IEnumerable<string> Spans(IEnumerable<int> numbers)
    {
        int from = -1, to = -2;
        foreach (int number in numbers.Distinct().Order())
        {
            if (number == to + 1) { to = number; continue; }
            if (from >= 0) yield return from == to ? $"{from}" : $"{from}-{to}";
            from = to = number;
        }
        if (from >= 0) yield return from == to ? $"{from}" : $"{from}-{to}";
    }

    /// <summary>The same back again. What makes no sense is left out.</summary>
    static List<string> Those(string spans, string[] releases) => [.. spans.Split(' ').SelectMany(span => span.Split('-') is var ends && int.TryParse(ends[0], out int from) && int.TryParse(ends[^1], out int to) && from >= 0 && to < releases.Length && from <= to ? releases[from..(to + 1)] : [])];

    /// <summary>The day the list on this PC was made, or null if there's none yet.</summary>
    public static DateTimeOffset? Made(Home home) => File.Exists(List(home)) && File.Exists(About(home)) && DateTimeOffset.TryParse(File.ReadLines(About(home)).FirstOrDefault(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset made) ? made : null;

    static DateTimeOffset Looked(Home home) => File.Exists(About(home)) && DateTimeOffset.TryParse(File.ReadAllLines(About(home)).ElementAtOrDefault(3), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset looked) ? looked : DateTimeOffset.MinValue;

    /// <summary>Asks both places, once a day.</summary>
    public static void Refresh(Library library, DateTimeOffset now, Action<string> log, CancellationToken cancel, bool atOnce = false)
    {
        Home home = library.Home;
        if (!atOnce && now - Looked(home) < Day) return;
        foreach (Entry entry in library.Programs().Where(p => p.Installed != null))
        {
            cancel.ThrowIfCancellationRequested();
            try { if (Theirs(entry.Recipe.Source, cancel) is { } told) Files.Write(TheirsFile(entry.Folder), Json.Text(told)); }
            catch (Problem ex) { log($"What the makers of {entry.Recipe.Name} say about its security: {ex.Message}"); if (ex.Message == Lang.Download.TooOften("api.github.com")) break; }
        }
        string[] about = File.Exists(About(home)) ? File.ReadAllLines(About(home)) : [], fresh = Encoding.UTF8.GetString(Get(From + "known.txt", 4096, cancel)).Split('\n');
        if (fresh is not [_, { Length: 64 }, _, ..]) throw new Problem(Lang.Holes.BadList);
        if (!File.Exists(List(home)) || about.ElementAtOrDefault(1) != fresh[1])
        {
            byte[] list = Get(From + "known.gz", Most, cancel);
            if (Convert.ToHexStringLower(SHA256.HashData(list)) != fresh[1]) throw new Problem(Lang.Holes.BadList); // Changed just now, for example. The next time, then.
            string part = List(home) + ".new";
            File.WriteAllBytes(part, list);
            Files.Retry(() => File.Move(part, List(home), true));
            log($"Got the list of known security problems of {fresh[0]}, with {fresh[2]} of them");
        }
        Files.Write(About(home), $"{fresh[0]}\n{fresh[1]}\n{fresh[2]}\n{now:O}\n");
    }

    /// <summary>What's known about these projects.</summary>
    internal static ILookup<string, Line> For(Home home, IEnumerable<string> links)
    {
        HashSet<string> projects = links.Select(Project).ToHashSet();
        return Lines().ToLookup(l => l.Project);

        IEnumerable<Line> Lines()
        {
            if (!File.Exists(List(home))) yield break;
            using StreamReader from = new(new GZipStream(File.OpenRead(List(home)), CompressionMode.Decompress));
            string project = "";
            string[]? releases = null;
            while (from.ReadLine() is { } text)
                if (text.Length > 0 && text[0] != '\t')
                {
                    project = text[..Math.Max(0, text.IndexOf('\t'))];
                    releases = projects.Contains(project) ? text[(project.Length + 1)..].Split(' ') : null;
                }
                else if (releases != null && text.Split('\t') is [_, var id, var said, var spans]) yield return new(project, id, said, Those(spans, releases));
        }
    }

    /// <summary>True if a release is among those that have a problem, however its name is written.</summary>
    internal static bool Has(Line line, string release) => line.Releases.Contains(release) || line.Releases.Any(r => Versions.Pretty(r) == Versions.Pretty(release));

    // ---- What the makers say ----

    /// <summary>The problems that a project on GitHub has published. Null for other sites, which have no such page.</summary>
    internal static List<Told>? Theirs(string link, CancellationToken cancel)
    {
        if (SourceCheck.Parts(link) is not { Site: "github.com", Name.Length: > 0 } parts) return null;
        List<Told> all = [];
        try
        {
            using JsonDocument answer = JsonDocument.Parse(Get($"https://api.github.com/repos/{parts.Owner}/{parts.Name}/security-advisories?per_page=100", 8 << 20, cancel));
            if (answer.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (JsonElement one in answer.RootElement.EnumerateArray())
            {
                if (SourceCheck.Text(one, "ghsa_id") is not { } id || !Advisory().IsMatch(id) || SourceCheck.Text(one, "withdrawn_at") != null) continue;
                List<string> ranges = SourceCheck.Part(one, "vulnerabilities") is { ValueKind: JsonValueKind.Array } parts0 ? [.. parts0.EnumerateArray().Select(v => SourceCheck.Text(v, "vulnerable_version_range")).OfType<string>().Where(r => r.Trim().Length is > 0 and < 200)] : [];
                if (ranges.Count > 0) all.Add(new() { Id = id, Cve = SourceCheck.Text(one, "cve_id") is { Length: < 40 } cve && cve.StartsWith("CVE-", StringComparison.Ordinal) ? cve : null, About = Notes.Short(SourceCheck.Text(one, "summary") ?? "", 200), Ranges = ranges });
            }
            return all;
        }
        catch (JsonException) { throw new Problem(Lang.Makers.NoSense(parts.Site)); }
    }

    internal static List<Told> Theirs(ProgramFolder program)
    {
        try { return File.Exists(TheirsFile(program)) ? Json.Read(File.ReadAllText(TheirsFile(program)), Json.Default.ListTold) : []; }
        catch (Problem) { return []; }
    }

    [GeneratedRegex(@"^GHSA(-[0-9a-z]{4}){3}$")] private static partial Regex Advisory();
    [GeneratedRegex(@"^\s*(<=|>=|<|>|=|)\s*(\S+)\s*$")] private static partial Regex Bound();

    /// <summary>
    /// True if a release is within what someone wrote, such as "&lt;= 8.9.8" or ">= 2.1.0, &lt; 2.8.0". Everybody writes that by
    /// hand, so what can't be read says nothing about any version.
    /// </summary>
    internal static bool Within(string range, string release) => range.Split("||").Any(part => part.Split(',') is var bounds && bounds.All(bound =>
        Bound().Match(bound) is { Success: true } match && Versions.IsRelease(match.Groups[2].Value) && Versions.Compare(release, match.Groups[2].Value) is var way && match.Groups[1].Value switch { "<" => way < 0, "<=" => way <= 0, ">" => way > 0, ">=" => way >= 0, _ => way == 0 }));
}

public sealed partial class Library
{
    /// <summary>
    /// Looks up which programs have a version with a known security problem. Only releases can be looked up, not a piece of
    /// code in between. Returns the ones for which there's something that wasn't known yet.
    /// </summary>
    public List<Entry> Compare()
    {
        List<Entry> fresh = [], all = [.. Programs().Where(p => p.Installed != null)];
        bool wanted = Settings.KnownProblems;
        ILookup<string, Holes.Line>? known = wanted ? Holes.For(Home, all.Select(p => p.Recipe.Source)) : null;
        foreach (Entry entry in all)
        {
            List<Hole> now = [];
            if (known != null && FromHere(entry, entry.Installed) && Versions.IsRelease(entry.Installed!.Version))
            {
                string have = entry.Installed.Version;
                string? latest = entry.Choices.Latest is { } newest && Versions.IsRelease(newest) && Versions.Compare(have, newest) < 0 ? newest : null;
                List<Holes.Told> told = Holes.Theirs(entry.Folder);
                foreach (Holes.Told one in told.Where(t => t.Ranges.Exists(r => Holes.Within(r, have)))) Add(one.Id, one.About, latest != null && !one.Ranges.Exists(r => Holes.Within(r, latest)));
                // The makers know better about their own versions than whoever filled in the public list.
                foreach (Holes.Line line in known[Holes.Project(entry.Recipe.Source)].Where(l => Holes.Has(l, have) && !told.Exists(t => t.Id == l.Id || t.Cve == l.Id)).DistinctBy(l => l.Id)) Add(line.Id, line.About, latest != null && !Holes.Has(line, latest));

                void Add(string id, string about, bool ends) => now.Add(new() { Id = id, About = about, Fix = ends ? latest : null, Seen = entry.Choices.Holes.Exists(h => h.Id == id && h.Seen) });
            }
            if (now.SequenceEqual(entry.Choices.Holes)) continue;
            Entry changed = Change(entry, c => c with { Holes = now });
            if (now.Exists(h => !h.Seen && !entry.Choices.Holes.Exists(o => o.Id == h.Id))) fresh.Add(changed);
        }
        return fresh;
    }

    /// <summary>The problems of the version in use that the user hasn't said anything about.</summary>
    public static List<Hole> Risks(Entry entry) => [.. entry.Choices.Holes.Where(h => !h.Seen)];

    /// <summary>The user knows about these.</summary>
    public Entry Bear(Entry entry) => Change(entry, c => c with { Holes = c.Holes.ConvertAll(h => h with { Seen = true }) });

    /// <summary>True if a release is out that ends a known problem. There's no reason to wait with that one.</summary>
    static bool Mends(Entry entry, string release) => entry.Choices.Holes.Exists(h => h.Fix == release);
}
