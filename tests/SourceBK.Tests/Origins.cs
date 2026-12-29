using System.Text;
using SourceBK;

/// <summary>Where a program comes from, with made-up answers from the sites, so none of this needs the internet.</summary>
static class Origins
{
    static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);

    static string Hub(string name, int id = 1, int owner = 10, string made = "2015-03-01T10:00:00Z", int stars = 3000, string? copy = null) =>
        $$"""{"id":{{id}},"full_name":"{{name}}","owner":{"login":"{{name.Split('/')[0]}}","id":{{owner}}},"created_at":"{{made}}","stargazers_count":{{stars}},"fork":{{(copy == null ? "false" : "true")}}{{(copy == null ? "" : $$""","parent":{"full_name":"{{copy}}"}""")}}}""";

    /// <summary>Answers from a list instead of from the internet. Anything else can't be reached.</summary>
    internal static void With(Dictionary<string, string> answers, Action check)
    {
        Func<string, CancellationToken, byte[]> real = SourceCheck.Get;
        SourceCheck.Get = (url, _) => answers.TryGetValue(url, out string? answer) ? Encoding.UTF8.GetBytes(answer) : throw new Problem($"nothing at {url}");
        try { check(); }
        finally { SourceCheck.Get = real; }
    }

    static string Say(string link, bool compare = true)
    {
        Origin? about = SourceCheck.Ask(link, default);
        if (about != null && compare) about = SourceCheck.Compare(link, about, Now, default);
        return string.Join('|', SourceCheck.Of(link, about, Now));
    }

    /// <summary>What's said about drives that a build can get at.</summary>
    public static void Drives(Action<string, object?, object?> equal)
    {
        equal("drives with permissions", string.Join(' ', new[] { "NTFS", "ReFS", "FAT32", "exFAT", "FAT", "UDF" }.Where(OpenDrives.Locks)), "NTFS ReFS");
        equal("one drive", Lang.Check.Unplug([new("U:", "BAIT", "1")]), "Unplug BAIT (U:) first");
        equal("three drives", Lang.Check.Standing([new("U:", "A", "1"), new("V:", "", "2"), new("W:", "", "3")]), "Waiting until A (U:), V: and W: are unplugged");
        equal("this PC's own drive isn't one", OpenDrives.Now().Any(d => d.Letter == "C:"), false);
    }

    public static void Warnings(Action<string, object?, object?> equal) => With(new()
    {
        ["https://api.github.com/repos/godotengine/godot"] = Hub("godotengine/godot", stars: 100000),
        ["https://api.github.com/repos/Godotengine/Godot"] = Hub("godotengine/godot", stars: 100000),
        ["https://api.github.com/repos/someone/godot"] = Hub("someone/godot", stars: 2),
        ["https://api.github.com/repos/me/godot"] = Hub("me/godot", stars: 0, made: "2026-12-20T10:00:00Z", copy: "godotengine/godot"),
        ["https://api.github.com/repos/someone/storm"] = Hub("someone/storm", stars: 1, made: "2026-12-28T10:00:00Z"),
        ["https://api.github.com/repos/old/paint"] = Hub("new/paint"),
        ["https://api.github.com/repos/same/before"] = Hub("same/after"),
        ["https://api.github.com/repos/hidden/tiny"] = Hub("hidden/tiny", stars: 0),
        ["https://api.github.com/search/repositories?q=storm+in:name&sort=stars&order=desc&per_page=10"] = $$"""{"items":[{{Hub("big/storm-tools", stars: 90000)}},{{Hub("apache/Storm", stars: 6600)}},{{Hub("x/storm", stars: 700)}}]}""",
        ["https://api.github.com/search/repositories?q=tiny+in:name&sort=stars&order=desc&per_page=10"] = $$"""{"items":[{{Hub("other/tiny", stars: 120)}}]}""",
        ["https://gitlab.com/api/v4/projects/good%2Fpeople%2Fpaint"] = """{"id":5,"path_with_namespace":"good/people/paint","namespace":{"id":7,"full_path":"good/people"},"created_at":"2019-01-01T00:00:00.000Z","star_count":80}""",
        ["https://codeberg.org/api/v1/repos/a/b"] = """{"id":8,"full_name":"a/b","owner":{"id":9,"login":"a"},"created_at":"2026-12-29T00:00:00Z","stars_count":60,"parent":null}""",
    }, () =>
    {
        equal("the real one is fine", Say("https://github.com/godotengine/godot"), "");
        equal("however it's written", Say("https://github.com/Godotengine/Godot"), "");
        equal("its name with someone else isn't", Say("https://github.com/someone/godot"), Lang.Check.SameName("godot", "github.com/godotengine"));
        equal("one's own copy of it is said to be one, and that it's new", Say("https://github.com/me/godot"), $"{Lang.Check.New(8)}|{Lang.Check.Copy("me/godot", "godotengine/godot")}");
        equal("a new project next to a well-known one of that name", Say("https://github.com/someone/storm"), $"{Lang.Check.New(0)}|{Lang.Check.Better("storm", "apache/Storm", 6600, 1)}");
        equal("a small one next to another small one is nothing to say", Say("https://github.com/hidden/tiny"), "");
        equal("a project that moved to someone else", Say("https://github.com/old/paint"), Lang.Check.Moved("old/paint", "new/paint"));
        equal("a new name with the same owner is nothing to say", Say("https://github.com/same/before"), "");
        equal("a link to a zip of a project is one to that project", Say("https://github.com/someone/godot/archive/refs/heads/main.zip"), Lang.Check.SameName("godot", "github.com/godotengine"));
        equal("GitLab, also with groups", (Say("https://gitlab.com/good/people/paint"), SourceCheck.Ask("https://gitlab.com/good/people/paint", default)!.Id), ("", "gitlab.com 5 7"));
        equal("Codeberg", (Say("https://codeberg.org/a/b"), SourceCheck.Ask("https://codeberg.org/a/b", default)!.Id), (Lang.Check.New(0), "codeberg.org 8 9"));

        // Without an answer there's still the link itself.
        equal("no answer isn't a clean one", SourceCheck.About("https://github.com/gone/away", SourceCheck.Ask("https://github.com/gone/away", default)), Lang.Check.NoAnswer("github.com"));
        equal("a typo", Say("https://github.com/someone/g0dot"), Lang.Check.NearName("godot", "github.com/godotengine"));
        equal("swapped letters", Say("https://github.com/someone/belnder"), Lang.Check.NearName("blender", "projects.blender.org/blender"));
        equal("every home of a project is a good one", (Say("https://projects.blender.org/blender/blender"), Say("https://invent.kde.org/graphics/krita"), Say("https://github.com/KDE/krita"), Say("https://gitlab.gnome.org/GNOME/gimp")), ("", "", "", ""));
        equal("a site that looks like another", Say("https://githud.com/godotengine/godot"), $"{Lang.Check.Site("githud.com", "github.com")}|{Lang.Check.SameName("godot", "github.com/godotengine")}");
        equal("or pretends to be a part of it", (Say("https://github.com.files.example/a/b"), Say("https://github-files.example/a/b")), (Lang.Check.Site("github.com.files.example", "github.com"), Lang.Check.Site("github-files.example", "github.com")));
        equal("also for a file from there", Say("https://qithub.com/paint-2.0.zip"), Lang.Check.Site("qithub.com", "github.com"));
        equal("another name is nothing to say", (Say("https://github.com/someone/my-paint-tool"), Say("https://git.example.org/a/thing")), ("", ""));
        equal("nor is what's on this PC", Say("file:///C:/games/godot/"), "");
        equal("a private server isn't asked, and nobody is asked about it", SourceCheck.Asks("https://git.example.org/team/secret"), false);
        equal("short names are too often close by chance", (SourceCheck.Near("vlc", "vlcj"), SourceCheck.Near("gimp", "gimps"), SourceCheck.Near("tiled", "tlied"), SourceCheck.Near("godot", "gdt")), (false, false, true, false));
    });

    public static void Release(Action<string, object?, object?> equal)
    {
        const string link = "https://github.com/a/paint", id = "0123456789012345678901234567890123456789";
        Func<string, string, CancellationToken, DateTimeOffset?> real = SourceCheck.Made;
        With(new() { ["https://api.github.com/repos/a/paint/releases/tags/v1.0"] = """{"published_at":"2026-05-01T12:00:00Z"}""", ["https://api.github.com/repos/a/paint/releases/tags/v1.1"] = """{"published_at":null}""" }, () =>
        {
            try
            {
                SourceCheck.Made = (_, _, _) => new(2026, 4, 30, 9, 0, 0, TimeSpan.Zero);
                equal("code from before the release is as it should be", SourceCheck.Moved(link, "v1.0", id, default), null);
                SourceCheck.Made = (_, _, _) => new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero);
                equal("code from after it was put there later", SourceCheck.Moved(link, "v1.0", id, default), Lang.Check.Changed("1.0", new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero), new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero)));
                equal("without a date there's nothing to compare", SourceCheck.Moved(link, "v1.1", id, default), null);
                equal("nor for a version without a page", SourceCheck.Moved(link, "v1.2", id, default), null);
            }
            finally { SourceCheck.Made = real; }
        });
    }

    /// <summary>A project that people already have, and then someone else has it.</summary>
    public static void Hands(Action<string, object?, object?> equal, string temp)
    {
        const string link = "https://github.com/good/paint", asked = "https://api.github.com/repos/good/paint";
        Pretend project = new() { Tags = ["v1.0"] };
        Library library = new(new Home(temp), "linux-x64", project, project);
        Entry entry = library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Paint","source":"{{link}}","builds":{"any":{"steps":["make {build}/paint"],"keep":["{build}/paint"],"start":"paint"} } }"""));
        Outcome Build(string release, bool again = false) { library.Look(library.Find("paint")!); return library.Build(library.Find("paint")!, release, false, _ => { }, null, default, again); }
        string Said(Action action) { try { action(); return "nothing"; } catch (Problem ex) { return ex.GetType().Name; } }
        Dictionary<string, string> site = new() { [asked] = Hub("good/paint", 1, 10) };
        With(site, () =>
        {
            equal("the first build remembers who it's from", (Build("v1.0"), library.Find("paint")!.Choices.Origin, library.Find("paint")!.Choices.Keeper), (Outcome.Installed, "github.com 1 10", "good"));
            project.Tags.Insert(0, "v1.1");
            site[asked] = Hub("good/painting", 1, 10);
            equal("another name doesn't matter", Build("v1.1"), Outcome.Installed);
            project.Tags.Insert(0, "v1.2");
            site[asked] = Hub("stranger/paint", 1, 66);
            string? before = project.Fetched;
            equal("another owner does", Said(() => Build("v1.2")), nameof(Unanswered));
            Question question = library.Find("paint")!.Question!;
            equal("it says who", (question.Was, question.Keeper, question.Release), ("good", "stranger", "v1.2"));
            equal("nothing of it was downloaded, and the old one stays", (project.Fetched, library.Find("paint")!.Installed!.Version), (before, "v1.1"));
            library.Agree(library.Find("paint")!);
            equal("unless the user is fine with it", (Build("v1.2"), library.Find("paint")!.Choices.Keeper), (Outcome.Installed, "stranger"));
            project.Tags.Insert(0, "v1.3");
            site[asked] = Hub("stranger/paint", 2, 66);
            equal("another project under the same name is asked about, too", Said(() => Build("v1.3")), nameof(Unanswered));
            library.Agree(library.Find("paint")!);
            site.Clear();
            equal("a site that doesn't answer doesn't stop updates", Build("v1.3"), Outcome.Installed);
            equal("and that's in the log", File.ReadAllText(library.Find("paint")!.Folder.Log).Contains("didn't say who keeps"), true);
        });
    }

    /// <summary>
    /// Only when asked for, because it needs the internet: are the homes in known.json right, and does anything stand out about
    /// projects where nothing should?
    /// </summary>
    public static void Real(Action<string, object?, object?> equal)
    {
        Func<string, CancellationToken, byte[]> real = SourceCheck.Get;
        using HttpClient client = new();
        client.DefaultRequestHeaders.UserAgent.Add(new("SourceBK", "0.1"));
        SourceCheck.Get = (url, cancel) =>
        {
            using HttpRequestMessage ask = new(HttpMethod.Get, url);
            if (url.StartsWith("https://api.github.com/", StringComparison.Ordinal) && Environment.GetEnvironmentVariable("GH_TOKEN") is { Length: > 0 } token) ask.Headers.Authorization = new("Bearer", token); // More questions an hour.
            using HttpResponseMessage answer = client.Send(ask, cancel);
            if (!answer.IsSuccessStatusCode) { Console.WriteLine($"     {(int)answer.StatusCode} {url}"); throw new Problem($"{answer.StatusCode}"); }
            using MemoryStream all = new();
            answer.Content.ReadAsStream(cancel).CopyTo(all);
            return all.ToArray();
        };
        try
        {
            foreach ((string name, List<string> homes) in SourceCheck.Names)
                foreach (string home in homes)
                {
                    string link = $"https://{home}/{name}";
                    if (!SourceCheck.Asks(link)) { Console.WriteLine($"     {link} can't be asked"); continue; }
                    Origin? about = SourceCheck.Ask(link, default);
                    equal($"{link}: {about?.Name}, {about?.Stars:N0} stars, since {about?.Since:yyyy}", about != null && $"{new Uri(link).Host}/{about.Name}".Equals($"{home}/{name}", StringComparison.OrdinalIgnoreCase), true);
                }
            // Small, large, old, new, and some with common names.
            foreach (string link in (Environment.GetEnvironmentVariable("SOURCES") ?? "").Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                Origin? about = SourceCheck.Ask(link, default);
                if (about != null) about = SourceCheck.Compare(link, about, now, default);
                Console.WriteLine($"     {link}: {SourceCheck.About(link, about)}{string.Concat(SourceCheck.Of(link, about, now).Select(w => $"\n          > {w}"))}");
                if (!link.StartsWith("https://github.com/", StringComparison.Ordinal)) continue;
                try
                {
                    Dictionary<string, string> ids = new GitSource(new Toolbox(new Home(Path.Combine(Path.GetTempPath(), "sourcebk tests", "real")), "linux-x64")).Releases(link, default);
                    foreach (string release in Versions.Buildable(ids.Keys, null).Where(Versions.IsRelease).Take(5))
                        if (SourceCheck.Moved(link, release, ids[release], default) is { } moved) Console.WriteLine($"          > {moved}");
                }
                catch (Problem ex) { Console.WriteLine($"          {ex.Message}"); }
            }
        }
        finally { SourceCheck.Get = real; }
    }
}
