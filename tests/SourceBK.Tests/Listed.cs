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
        static string Said(string json) { using JsonDocument all = JsonDocument.Parse(json); return string.Join(" | ", Holes.Read(all.RootElement).Select(l => $"{l.Project};{l.Id};{l.About};{string.Join(' ', l.Releases)}")); }
        equal("a record is read", Said(Record("CVE-2026-1", "https://github.com/a/Demo.git", "A **bad** picture\\nlets `anyone` in", "v1.0", "v1.1")), "github.com/a/demo;CVE-2026-1;A bad picture lets anyone in;v1.0 v1.1");
        equal("one that was taken back isn't", Said("""{"id":"CVE-1","withdrawn":"2026-01-01T00:00:00Z","affected":[{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}],"versions":["1"]}]}"""), "");
        equal("nor is one about a package, or one that names no version", Said("""{"id":"CVE-1","affected":[{"ranges":[{"type":"SEMVER","events":[]}],"versions":["1"]},{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}]}]}"""), "");
        equal("nothing in it gets into another line", Said("""{"id":"CVE-1","summary":"a\tb\nc\td","affected":[{"ranges":[{"type":"GIT","repo":"https://github.com/a/b"}],"versions":["1","2 3","4\t5","6"]}]}"""), "github.com/a/b;CVE-1;a b c d;1 6");

        // What the makers write
        string Ranges(string release) => string.Join(' ', new[] { "<= 8.9.8", "8.9.8", "= v8.9.8", ">= 2.1.0, < 2.8.0", ">=2.3.0,<=2.7.12", "< 1.0 || >= 8, < 9", "> 8.9.8", "all versions", "< 9, before Tuesday" }.Select((r, at) => Holes.Within(r, release) ? $"{at}" : "").Where(r => r.Length > 0));
        equal("a range that people wrote is understood", (Ranges("v8.9.8"), Ranges("v2.7.12"), Ranges("9.0")), ("0 1 2 5", "0 3 4", "6"));
        Func<string, int, CancellationToken, byte[]> was = Holes.Get;
        Dictionary<string, string> server = new() { ["https://api.github.com/repos/a/demo/security-advisories?per_page=100"] = "[]" };
        List<string> asked = [];
        byte[] list = [];
        Holes.Get = (url, _, _) => { asked.Add(url.Split('/')[^1].Split('?')[0]); return url.EndsWith("known.gz", StringComparison.Ordinal) ? list : Encoding.UTF8.GetBytes(server.GetValueOrDefault(url) ?? throw new Problem("There's no answer.")); };
        string Asked() { string said = string.Join(' ', asked); asked.Clear(); return said; }
        void Publish(DateTimeOffset day, params string[] records)
        {
            string zip = Path.Combine(temp, "all.zip"), folder = Path.Combine(temp, "list");
            Directory.CreateDirectory(temp);
            File.Delete(zip);
            using (ZipArchive all = ZipFile.Open(zip, ZipArchiveMode.Create)) for (int i = 0; i < records.Length; i++) { using StreamWriter to = new(all.CreateEntry($"{i}.json").Open()); to.Write(records[i]); }
            Holes.Make(zip, folder, day);
            list = File.ReadAllBytes(Path.Combine(folder, "known.gz"));
            server["https://raw.githubusercontent.com/Sal-ah-cmd/sourcebk/known/known.txt"] = File.ReadAllText(Path.Combine(folder, "known.txt"));
        }
        static string Advisory(string id, string? cve, string about, string range) => $$"""{"ghsa_id":"{{id}}","cve_id":{{(cve == null ? "null" : $"\"{cve}\"")}},"summary":"{{about}}","vulnerabilities":[{"vulnerable_version_range":"{{range}}","patched_versions":""}]}""";
        try
        {
            Library library = new(new Home(Path.Combine(temp, "library")));
            DateTimeOffset now = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
            Entry entry = library.Add(Recipe.Parse("""{ "name": "Demo", "source": "https://github.com/a/demo", "builds": { "any": { "steps": ["x"] } } }"""));
            void Have(string version) => Files.Write(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = "Demo", Version = version, Source = entry.Recipe.Source, Start = "demo.exe" }));
            string Its() => string.Join(' ', library.Find("demo")!.Choices.Holes.OrderBy(h => h.Id, StringComparer.Ordinal).Select(h => $"{h.Id}:{h.Fix ?? "none"}"));
            Have("v1.1");
            string first = Record("CVE-2026-1", "https://github.com/a/demo", "Bad pictures", "v1.0", "v1.1"), other = Record("CVE-2026-2", "https://github.com/a/other", "Something else", "v1.1"), kernel = Record("CVE-2026-9", "https://git.kernel.org/pub/scm/linux/kernel/git/stable/linux", "Not here", "v6.1");
            Publish(now, first, other, kernel, Record("CVE-2026-5", "https://github.com/a/many", "Many", "v1.10", "v1.2", "v0.9", "v0.9-beta1"), Record("CVE-2026-6", "https://github.com/a/many", "Fewer", "v1.0", "v1.10"));
            equal("the small list has no Linux kernel in it", server.Values.Last().Split('\n')[2], "4");
            equal("without a list, nothing is said", library.Compare().Count, 0);
            Holes.Refresh(library, now, _ => { }, default);
            Holes.Line whole = Holes.For(library.Home, ["https://github.com/A/Many"])["github.com/a/many"].First();
            equal("releases come out of it as they went in", (whole.Id, whole.About, string.Join(' ', whole.Releases)), ("CVE-2026-5", "Many", "v0.9-beta1 v0.9 v1.2 v1.10"));
            equal("the makers' own page is asked, and the list comes", Asked(), "security-advisories known.txt known.gz");
            equal("a program that has a problem is found", (library.Compare().Count, library.Find("demo")!.Choices.Holes is [{ Id: "CVE-2026-1", About: "Bad pictures", Fix: null }]), (1, true));
            equal("and that's said once", library.Compare().Count, 0);
            Holes.Refresh(library, now.AddHours(5), _ => { }, default);
            equal("the same day, nobody is asked again", Asked(), "");
            Holes.Refresh(library, now.AddDays(1), _ => { }, default);
            equal("the next day, the same list isn't gotten again", Asked(), "security-advisories known.txt");
            Publish(now.AddDays(2), first, other, Record("CVE-2026-3", "https://github.com/a/other", "One more", "v1.2"));
            byte[] good = list;
            list = [.. list, 0];
            equal("one that isn't what it should be isn't taken", (Said1(() => Holes.Refresh(library, now.AddDays(3), _ => { }, default)), Holes.Made(library.Home)?.Day), (Lang.Holes.BadList, (int?)10));
            list = good;
            Asked();

            entry = library.Change(library.Find("demo")!, c => c with { Latest = "v1.2", Checked = now, Seen = new() { ["v1.1"] = DateTimeOffset.UnixEpoch, ["v1.2"] = DateTimeOffset.UtcNow } });
            equal("a new version waits a few days", library.Due(entry, ["v1.2", "v1.1"], false), No);
            library.Compare();
            entry = library.Find("demo")!;
            equal("but not if it ends a known problem", (entry.Choices.Holes[0].Fix, library.Due(entry, ["v1.2", "v1.1"], false)), ("v1.2", "v1.2"));
            entry = library.Change(entry, c => c with { Version = "v1.1" });
            equal("one that the user picked stays, and is still said to have it", (library.Due(entry, ["v1.2", "v1.1"], false), Library.Risks(entry).Count), (No, 1));
            entry = library.Change(entry, c => c with { Version = null });

            server["https://api.github.com/repos/a/demo/security-advisories?per_page=100"] = $"[{Advisory("GHSA-aaaa-bbbb-cccc", "CVE-2026-1", "Bad pictures, by its makers", "<= 1.2")},{Advisory("GHSA-dddd-eeee-ffff", null, "Bad sounds", ">= 1.0, < 1.2")},{Advisory("GHSA-gggg-hhhh-iiii", null, "Not here", "< 1.0")},{Advisory("../../evil", null, "x", "<= 9")}]";
            Holes.Refresh(library, now.AddDays(4), _ => { }, default);
            equal("what the makers have published is new", library.Compare().Count, 1);
            equal("it counts more than the list, and each knows whether the new version ends it", Its(), "GHSA-aaaa-bbbb-cccc:none GHSA-dddd-eeee-ffff:v1.2");
            equal("each has a page", (Holes.Page("GHSA-dddd-eeee-ffff", entry.Recipe.Source), Holes.Page("CVE-2026-1", entry.Recipe.Source)), ("https://github.com/a/demo/security/advisories/GHSA-dddd-eeee-ffff", "https://osv.dev/vulnerability/CVE-2026-1"));
            entry = library.Bear(library.Find("demo")!);
            equal("the user can know about them", (Library.Risks(entry).Count, library.Compare().Count, Library.Risks(library.Find("demo")!).Count), (0, 0, 0));
            Have("v1.3");
            library.Compare();
            equal("a version without them has none", Its(), "");
            Have("v1.1");
            library.Settings = library.Settings with { KnownProblems = false };
            equal("turned off, nothing is compared", library.Compare().Count, 0);
        }
        finally { Holes.Get = was; }

        static string Said1(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    }
}
