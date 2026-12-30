using System.IO.Compression;
using System.Text;
using System.Text.Json;
using SourceBK;

/// <summary>The public list of known security problems, and what it says about the programs that are there. The site is made up, the records look like the real ones.</summary>
static class Listed
{
    const string? No = null;

    static string Record(string id, string repo, string about, params string[] versions) => $$"""
        {"id":"{{id}}","details":"{{about}}","modified":"2026-12-01T00:00:00Z","published":"2026-11-01T00:00:00Z","affected":[{"ranges":[{"type":"GIT","repo":"{{repo}}","events":[{"introduced":"0"},{"fixed":"abc"}]}],"versions":[{{string.Join(',', versions.Select(v => $"\"{v}\""))}}]}],"schema_version":"1.7.3"}
        """;

    public static void Problems(Action<string, object?, object?> equal, string temp)
    {
        equal("an address is the same however it's written", string.Join(' ', new[] { "https://github.com/Godot/Demo", "https://github.com/godot/demo.git", "https://github.com/godot/demo/", "git://github.com/godot/demo" }.Select(Holes.Project).Distinct()), "github.com/godot/demo");
        static string Said(string json) { using JsonDocument all = JsonDocument.Parse(json); return string.Join(" | ", Holes.Read(all.RootElement).Select(l => l.ToString().Replace('\t', ';'))); }
        equal("a record is read", Said(Record("CVE-2026-1", "https://github.com/a/Demo.git", "A **bad** picture\\nlets `anyone` in", "v1.0", "v1.1")), "github.com/a/demo;CVE-2026-1;A bad picture lets anyone in;v1.0 v1.1");
        equal("one that was taken back isn't", Said("""{"id":"CVE-1","withdrawn":"2026-01-01T00:00:00Z","affected":[{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}],"versions":["1"]}]}"""), "");
        equal("nor is one about a package, or one that names no version", Said("""{"id":"CVE-1","affected":[{"ranges":[{"type":"SEMVER","events":[]}],"versions":["1"]},{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}]}]}"""), "");
        equal("nothing in it gets into another line", Said("""{"id":"CVE-1","summary":"a\tb\nc\td","affected":[{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}],"versions":["1","2 3","4\t5","6"]}]}"""), "github.com/a/b;CVE-1;a b c d;1 6");

        (Action<string, string, CancellationToken> all, Func<string, CancellationToken, byte[]> start, Func<string, CancellationToken, byte[]> one) = (Holes.All, Holes.Start, Holes.One);
        Dictionary<string, string> records = new() { ["CVE-2026-1"] = Record("CVE-2026-1", "https://github.com/a/demo", "Bad pictures", "v1.0", "v1.1"), ["CVE-2026-2"] = Record("CVE-2026-2", "https://github.com/a/other", "Something else", "v1.1") };
        List<string> changes = ["2026-12-02T00:00:00Z,CVE-2026-2", "2026-12-01T00:00:00Z,CVE-2026-1"], asked = [];
        Holes.All = (url, file, _) =>
        {
            asked.Add("all");
            using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create);
            foreach ((string id, string text) in records) { using StreamWriter to = new(zip.CreateEntry(id + ".json").Open()); to.Write(text); }
        };
        Holes.Start = (_, _) => { asked.Add("changes"); return Encoding.UTF8.GetBytes(string.Join('\n', changes) + "\n"); };
        Holes.One = (url, _) => { string id = Path.GetFileNameWithoutExtension(new Uri(url).AbsolutePath); lock (asked) asked.Add(id); return Encoding.UTF8.GetBytes(records.TryGetValue(id, out string? text) ? text : throw new Problem("gone")); };
        string Asked() { string said = string.Join(' ', asked); asked.Clear(); return said; }
        try
        {
            Home home = new(temp);
            Library library = new(home);
            DateTimeOffset now = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
            Entry entry = library.Add(Recipe.Parse("""{ "name": "Demo", "source": "https://github.com/a/demo", "builds": { "any": { "steps": ["x"] } } }"""));
            void Have(string version) => Files.Write(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = "Demo", Version = version, Source = entry.Recipe.Source, Start = "demo.exe" }));
            Have("v1.1");
            equal("without a list, nothing is said", library.Compare().Count, 0);
            Holes.Refresh(home, now, _ => { }, default);
            equal("the first time, all of it comes", Asked(), "changes all");
            equal("a program that has a problem is found", (library.Compare().Count, library.Find("demo")!.Choices.Holes is [{ Id: "CVE-2026-1", About: "Bad pictures", Fix: null }]), (1, true));
            equal("and that's said once", library.Compare().Count, 0);
            Holes.Refresh(home, now.AddHours(5), _ => { }, default);
            equal("the same day, nobody is asked again", Asked(), "");
            Holes.Refresh(home, now.AddDays(1), _ => { }, default);
            equal("the next day, only whether something changed", Asked(), "changes");

            entry = library.Change(library.Find("demo")!, c => c with { Latest = "v1.2", Checked = now, Seen = new() { ["v1.1"] = DateTimeOffset.UnixEpoch, ["v1.2"] = DateTimeOffset.UtcNow } });
            equal("a new version waits a few days", library.Due(entry, ["v1.2", "v1.1"], false), null);
            library.Compare();
            entry = library.Find("demo")!;
            equal("but not if it ends a known problem", (entry.Choices.Holes[0].Fix, library.Due(entry, ["v1.2", "v1.1"], false)), ("v1.2", "v1.2"));
            entry = library.Change(entry, c => c with { Version = "v1.1" });
            equal("one that the user picked stays, and is still said to have it", (library.Due(entry, ["v1.2", "v1.1"], false), Library.Risks(entry).Count), (No, 1));
            entry = library.Change(entry, c => c with { Version = null });

            records["CVE-2026-1"] = Record("CVE-2026-1", "https://github.com/a/demo", "Bad pictures", "v1.0", "v1.1", "v1.2");
            records["CVE-2026-3"] = Record("CVE-2026-3", "https://github.com/a/demo", "Bad sounds", "1.1");
            changes.InsertRange(0, ["2026-12-12T00:00:00Z,CVE-2026-3", "2026-12-11T12:00:00Z,CVE-2026-1", "2026-12-11T00:00:00Z,CVE-2026-9"]);
            Holes.Refresh(home, now.AddDays(3), _ => { }, default);
            equal("only what changed is gotten", string.Join(' ', Asked().Split(' ').Order()), "CVE-2026-1 CVE-2026-3 CVE-2026-9 changes");
            equal("another one is new", library.Compare().Count, 1);
            entry = library.Find("demo")!;
            equal("each knows whether the new version ends it", string.Join(' ', entry.Choices.Holes.OrderBy(h => h.Id).Select(h => $"{h.Id}:{h.Fix ?? "none"}")), "CVE-2026-1:none CVE-2026-3:v1.2");
            entry = library.Bear(entry);
            equal("the user can know about them", (Library.Risks(entry).Count, library.Compare().Count, Library.Risks(library.Find("demo")!).Count), (0, 0, 0));

            changes.InsertRange(0, Enumerable.Range(0, 500).Select(i => $"2026-12-14T00:00:00Z,CVE-2027-{i}"));
            Holes.Refresh(home, now.AddDays(5), _ => { }, default);
            equal("many changes wait until all of it is due again", Asked(), "changes");
            Holes.Refresh(home, now.AddDays(8), _ => { }, default);
            equal("and then it all comes", Asked(), "changes all");
            Have("v1.3");
            library.Compare();
            equal("a version without them has none", library.Find("demo")!.Choices.Holes.Count, 0);
            Have("v1.1");
            library.Settings = library.Settings with { KnownProblems = false };
            equal("turned off, nothing is compared", library.Compare().Count, 0);
        }
        finally { (Holes.All, Holes.Start, Holes.One) = (all, start, one); }
    }
}
