using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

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
/// The public list of known security problems, from OSV. All of it that's about source code is kept on this PC and compared
/// here. So nobody learns which programs someone has: every copy of SourceBK asks for the same.
/// </summary>
public static class Holes
{
    /// <summary>One line of the list: these releases of this project have this problem.</summary>
    internal sealed record Line(string Project, string Id, string About, IReadOnlyList<string> Releases)
    {
        public override string ToString() => $"{Project}\t{Id}\t{About}\t{string.Join(' ', Releases)}";
        public static Line? Of(string text) => text.Split('\t') is [var project, var id, var about, var releases] ? new(project, id, about, releases.Split(' ', StringSplitOptions.RemoveEmptyEntries)) : null;
    }

    const string From = "https://osv-vulnerabilities.storage.googleapis.com/GIT/", Page = "https://osv.dev/vulnerability/";
    const int Few = 400; // More changed ones than this are gotten all at once.
    const long Most = 1L << 30;
    static readonly TimeSpan Day = TimeSpan.FromHours(20), Week = TimeSpan.FromDays(7);

    /// <summary>How the list is gotten: all of it as a zip into a file, the beginning of a text, and one record. Tests put something else here.</summary>
    internal static Action<string, string, CancellationToken> All { get; set; } = (url, file, cancel) => Downloads.Get(url, file, null, cancel);
    internal static Func<string, CancellationToken, byte[]> Start { get; set; } = (url, cancel) => Downloads.Beginning(url, 256 << 10, cancel);
    internal static Func<string, CancellationToken, byte[]> One { get; set; } = (url, cancel) => Downloads.Small(url, cancel, 8 << 20);

    static string List(Home home) => Path.Combine(home.Root, "known problems.gz");
    static string Until(Home home) => Path.Combine(home.Root, "known problems.txt"); // Up to when that list goes, when it was looked at last, and when all of it was gotten.

    /// <summary>Where one problem is described.</summary>
    public static string About(string id) => Page + Uri.EscapeDataString(id);

    /// <summary>The same for every way that people write the address of a project.</summary>
    internal static string Project(string link)
    {
        string plain = link.Trim().ToLowerInvariant();
        int at = plain.IndexOf("://", StringComparison.Ordinal);
        plain = (at < 0 ? plain : plain[(at + 3)..]).TrimEnd('/');
        return plain.EndsWith(".git", StringComparison.Ordinal) ? plain[..^4] : plain;
    }

    /// <summary>What a record says about projects in Git. One that was taken back says nothing.</summary>
    internal static List<Line> Read(JsonElement record)
    {
        List<Line> lines = [];
        if (SourceCheck.Text(record, "id") is not { Length: > 0 and < 60 } id || id.Any(char.IsWhiteSpace) || SourceCheck.Text(record, "withdrawn") != null || SourceCheck.Part(record, "affected") is not { ValueKind: JsonValueKind.Array } affected) return lines;
        string about = Notes.Short(SourceCheck.Text(record, "summary") ?? SourceCheck.Text(record, "details") ?? "", 240);
        foreach (JsonElement one in affected.EnumerateArray())
        {
            if (SourceCheck.Part(one, "versions") is not { ValueKind: JsonValueKind.Array } versions || SourceCheck.Part(one, "ranges") is not { ValueKind: JsonValueKind.Array } ranges) continue;
            List<string> releases = [.. versions.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).Where(v => v.Length is > 0 and < 100 && !v.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))];
            if (releases.Count == 0) continue;
            foreach (string project in ranges.EnumerateArray().Where(r => SourceCheck.Text(r, "type") == "GIT").Select(r => SourceCheck.Text(r, "repo")).OfType<string>().Where(r => r.Length < 300 && !r.Any(char.IsWhiteSpace)).Select(Project).Distinct())
                lines.Add(new(project, id, about, releases));
        }
        return lines;
    }

    static List<Line> Read(Stream json)
    {
        try { using JsonDocument document = JsonDocument.Parse(json); return Read(document.RootElement); }
        catch (JsonException) { return []; }
    }

    static (DateTimeOffset Until, DateTimeOffset Looked, DateTimeOffset Whole) State(Home home)
    {
        string[] said = File.Exists(Until(home)) && File.Exists(List(home)) ? File.ReadAllLines(Until(home)) : [];
        DateTimeOffset At(int i) => DateTimeOffset.TryParse(said.ElementAtOrDefault(i), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset time) ? time : DateTimeOffset.MinValue;
        return (At(0), At(1), At(2));
    }

    /// <summary>When the list was last brought up to date, or null if there's none yet.</summary>
    public static DateTimeOffset? Looked(Home home) => State(home).Looked is var looked && looked > DateTimeOffset.MinValue ? looked : null;

    /// <summary>
    /// Brings the list up to date, once a day. The first time it gets all of it, and later only what has changed since. Its
    /// makers say which those are, for everyone, the last one first.
    /// </summary>
    public static void Refresh(Home home, DateTimeOffset now, Action<string> log, CancellationToken cancel, bool atOnce = false)
    {
        (DateTimeOffset until, DateTimeOffset looked, DateTimeOffset whole) = State(home);
        if (!atOnce && now - looked < Day) return;
        List<(DateTimeOffset When, string Id)> changed = [];
        bool all = until == DateTimeOffset.MinValue, end = false;
        foreach (string line in Encoding.UTF8.GetString(Start(From + "modified_id.csv", cancel)).Split('\n')[..^1]) // The last one is cut off, or empty.
        {
            if (line.Trim().Split(',') is not [var when, var id] || !DateTimeOffset.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset time)) continue;
            if (time <= until) { end = true; break; }
            changed.Add((time, id.Split('/')[^1]));
        }
        if (changed.Count == 0 && !all) { Note(until, now, whole); return; }
        if (!all && (!end || changed.Count > Few))
        {
            if (now - whole < Week) { log($"{changed.Count} known problems have changed. That's many, so they wait until the whole list is due again."); return; }
            all = true;
        }
        DateTimeOffset newest = changed.Count > 0 ? changed[0].When : now;
        if (all) Everything(); else Some();
        Note(newest, now, all ? now : whole);

        void Note(DateTimeOffset until, DateTimeOffset looked, DateTimeOffset whole) => Files.Write(Until(home), string.Join('\n', new[] { until, looked, whole }.Select(t => t.ToString("O", CultureInfo.InvariantCulture))));

        void Everything()
        {
            string zip = List(home) + ".zip";
            try
            {
                All(From + "all.zip", zip, cancel);
                if (new FileInfo(zip).Length > Most) throw new Problem(Lang.Download.TooLarge(From));
                int count = 0;
                using ZipArchive from = ZipFile.OpenRead(zip);
                Save(from.Entries.Where(e => e.Name.EndsWith(".json", StringComparison.Ordinal) && e.Length < 32 << 20).SelectMany(e =>
                {
                    cancel.ThrowIfCancellationRequested();
                    using Stream open = e.Open();
                    List<Line> lines = Read(open);
                    count += lines.Count;
                    return lines;
                }));
                log($"Got the list of known problems, {count} of them in programs that are built from source");
            }
            catch (InvalidDataException ex) { throw new Problem(Lang.Download.CouldntUnpack("all.zip", ex.Message)); }
            finally { File.Delete(zip); }
        }

        void Some()
        {
            Dictionary<string, List<Line>> fresh = [];
            Parallel.ForEach(changed.Select(c => c.Id).Distinct(), new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = cancel }, id =>
            {
                List<Line> lines;
                try { lines = Read(new MemoryStream(One($"{From}{Uri.EscapeDataString(id)}.json", cancel))); }
                catch (Problem) { return; } // Not there anymore. What's known about it stays until the whole list comes again.
                lock (fresh) fresh[id] = lines;
            });
            Save(Lines(home).Where(l => !fresh.ContainsKey(l.Id)).Concat(fresh.Values.SelectMany(l => l)));
            log($"{changed.Count} known problems have changed since the last time");
        }

        void Save(IEnumerable<Line> lines)
        {
            string part = List(home) + ".new";
            using (StreamWriter to = new(new GZipStream(File.Create(part), CompressionLevel.Fastest))) foreach (Line line in lines) to.WriteLine(line);
            Files.Retry(() => File.Move(part, List(home), true));
        }
    }

    static IEnumerable<Line> Lines(Home home, IReadOnlySet<string>? projects = null)
    {
        if (!File.Exists(List(home))) yield break;
        using StreamReader from = new(new GZipStream(File.OpenRead(List(home)), CompressionMode.Decompress));
        while (from.ReadLine() is { } text)
            if ((projects == null || text.IndexOf('\t') is > 0 and var end && projects.Contains(text[..end])) && Line.Of(text) is { } line) yield return line;
    }

    /// <summary>What's known about these projects.</summary>
    internal static ILookup<string, Line> For(Home home, IEnumerable<string> links) => Lines(home, links.Select(Project).ToHashSet()).ToLookup(l => l.Project);

    /// <summary>True if a release is among those that have a problem, however its name is written.</summary>
    internal static bool Has(Line line, string release) => line.Releases.Contains(release) || line.Releases.Any(r => Versions.IsRelease(r) && Versions.IsRelease(release) && Versions.Pretty(r) == Versions.Pretty(release));

    public static void Forget(Home home) { File.Delete(List(home)); File.Delete(Until(home)); }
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
        ILookup<string, Holes.Line>? known = wanted && Holes.Looked(Home) != null ? Holes.For(Home, all.Select(p => p.Recipe.Source)) : null;
        foreach (Entry entry in all)
        {
            List<Hole> now = [];
            if (known != null && FromHere(entry, entry.Installed) && Versions.IsRelease(entry.Installed!.Version))
                foreach (Holes.Line line in known[Holes.Project(entry.Recipe.Source)].Where(l => Holes.Has(l, entry.Installed.Version)).DistinctBy(l => l.Id))
                {
                    string? newest = entry.Choices.Latest is { } latest && Versions.IsRelease(latest) && Versions.Compare(entry.Installed.Version, latest) < 0 && !Holes.Has(line, latest) ? latest : null;
                    now.Add(new() { Id = line.Id, About = line.About, Fix = newest, Seen = entry.Choices.Holes.Exists(h => h.Id == line.Id && h.Seen) });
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
