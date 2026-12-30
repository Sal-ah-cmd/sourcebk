using System.Diagnostics;
using System.IO.Compression;
using SourceBK;

/// <summary>What stays when a project disappears, a new version that doesn't start, and one that keeps closing.</summary>
static class Staying
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    static string? Tool() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, OperatingSystem.IsWindows() ? "git.exe" : "git")).FirstOrDefault(File.Exists);

    /// <summary>A real project with a part that's a project of its own, on a server that goes away.</summary>
    public static void Git(Action<string, object?, object?> equal, string temp)
    {
        if (Tool() is not { } git) return;
        string server = Path.Combine(temp, "server"), away = Path.Combine(temp, "away"), config = Path.Combine(temp, "gitconfig"), origin = Path.Combine(server, "origin"), part = Path.Combine(server, "part");
        Put(config, $"[protocol \"file\"]\n\tallow = always\n[url \"file:///{server.Replace('\\', '/').TrimStart('/').Replace(" ", "%20")}/\"]\n\tinsteadOf = \"https://example.com/\"\n[user]\n\tname = x\n\temail = x@example.com\n[init]\n\tdefaultBranch = main\n");
        string? was = Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", config);
        string Do(string folder, params string[] args)
        {
            List<string> said = [];
            if (Runner.Run(new(git, args, folder, Surroundings.Everything()), said.Add) != 0) throw new Exception($"git {string.Join(' ', args)}: {string.Join('\n', said)}");
            return string.Join('\n', said);
        }
        void Save(string folder, string tag) { Do(folder, "add", "-A"); Do(folder, "commit", "-q", "-m", tag); Do(folder, "tag", tag); }
        void Version(string tag, string text)
        {
            Put(Path.Combine(part, "sound.c"), $"sound {text}");
            Save(part, tag);
            Do(Path.Combine(origin, "parts", "sound"), "fetch", "-q", "--tags");
            Do(Path.Combine(origin, "parts", "sound"), "checkout", "-q", tag);
            Put(Path.Combine(origin, "main.c"), text);
            Save(origin, tag);
        }
        try
        {
            foreach (string folder in new[] { origin, part }) { Directory.CreateDirectory(folder); Do(folder, "init", "-q", "."); }
            Put(Path.Combine(part, "sound.c"), "sound one");
            Save(part, "v1");
            Put(Path.Combine(origin, "main.c"), "one");
            Do(origin, "submodule", "add", "-q", "https://example.com/part", "parts/sound");
            Save(origin, "v1");

            const string link = "https://example.com/origin";
            ProgramFolder program = new Home(Path.Combine(temp, "home")).Program("demo");
            GitSource source = new(new Toolbox(new Home(Path.Combine(temp, "home")), Library.ThisSystem), git);
            List<string> log = [];
            string Get(string release, string? id = null) => source.Fetch(link, release, id, program.Source, program.Given, _ => { }, log.Add, default);
            bool Has(string commit) => source.Has(link, commit, program.Source, program.Given);
            bool Again(string commit) => source.Again(link, commit, program.Source, program.Given, _ => { }, log.Add, default);
            string Now() => string.Join('|', new[] { "main.c", "parts/sound/sound.c" }.Select(f => Path.Combine(program.Source, f)).Select(f => File.Exists(f) ? File.ReadAllText(f) : "(gone)"));
            // What git does by itself after a while, only right now and with everything.
            void Tidy()
            {
                foreach (string config in Directory.GetFiles(program.Git, "config", SearchOption.AllDirectories))
                {
                    string own = $"--git-dir={Path.GetDirectoryName(config)}", tree = $"--work-tree={temp}";
                    Do(temp, own, tree, "reflog", "expire", "--expire=now", "--expire-unreachable=now", "--all");
                    Do(temp, own, tree, "gc", "-q", "--prune=now");
                }
            }

            string one = Get("v1");
            equal("a version that was fetched is kept", (Has(one), Has(new string('a', 40)), Has("../../x")), (true, false, false));
            Version("v2", "two");
            Version("v3", "three");
            string code = Versions.Code(DateTimeOffset.UtcNow, Do(origin, "rev-parse", "v2"));
            source.Hold([one], program.Given);
            string two = Get(code);
            source.Hold([one, two], program.Given);
            string three = Get("v3");
            source.Hold([one, two], program.Given);
            Tidy();
            equal("so are the versions in use, whatever came after them", (Has(one), Has(two)), (true, true));

            Directory.Move(server, away);
            Files.Delete(program.Work);
            log.Clear();
            Stopwatch clock = Stopwatch.StartNew();
            equal($"without its server, the first one is back ({log.LastOrDefault()})", (Again(one), Now()), (true, "one|sound one"));
            equal("a build that looks finds the commit", File.ReadAllText(Path.Combine(program.Source, ".git", "HEAD")).Trim(), one);
            equal("and what came with it is known", source.Tracked(program.Source, program.Given).Contains("main.c"), true);
            equal("and the second one", (Again(two), Now()), (true, "two|sound two"));
            equal("a new version can't be had", Said(() => Get("v4")), "Couldn't download the source from example.com.");
            equal("trying that costs nothing that's here", (Has(one), Has(two), Again(one), Now()), (true, true, true, "one|sound one"));
            equal("and is over soon", clock.Elapsed.TotalSeconds < 60, true);

            // The server is back, but that version isn't there.
            Directory.Move(away, server);
            equal("nor does a version cost anything that doesn't exist", (Said(() => Get("v4")), Again(two), Now(), Directory.Exists(program.Git + ".old")), ("Couldn't download the source from example.com.", true, "two|sound two", false));
            source.Hold([two], program.Given);
            equal("what isn't in use anymore isn't held on to", (Has(one), Has(two)), (false, true));
            source.Hold([two], program.Given);
            Get("v1");
            Tidy();
            equal("also after git has tidied up", (Has(two), Again(two), Now()), (true, true, "two|sound two"));

            // SourceBK ended in the middle of starting over.
            Directory.Move(program.Git, program.Git + ".old");
            Put(Path.Combine(program.Git, "HEAD"), "ref: refs/heads/main\n");
            equal("a half finished new start is undone", (Get("v3") == three, Has(two), Now()), (true, true, "three|sound three"));

            // Something in it is broken.
            foreach (string pack in Directory.GetFiles(program.Git, "*", SearchOption.AllDirectories).Where(f => f.Contains($"{Path.DirectorySeparatorChar}objects{Path.DirectorySeparatorChar}"))) { File.SetAttributes(pack, FileAttributes.Normal); File.WriteAllText(pack, "x"); }
            Files.Delete(program.Work);
            equal("notices when it isn't whole", Again(two), false);
            equal("and gets it again", (Get(code) == two, Now()), (true, "two|sound two"));

            // Versions of SourceBK before 0.10.0 gave it no name of its own.
            Files.Delete(program.Git);
            Get(code);
            foreach (string names in Directory.GetDirectories(program.Git, "sourcebk", SearchOption.AllDirectories)) Files.Delete(names);
            equal("one from before counts, too", Has(two), true);
            source.Hold([two], program.Given);
            log.Clear();
            Get("v3");
            Tidy();
            Directory.Move(server, away);
            equal("and stays", (Has(two), Again(two), Now()), (true, true, "two|sound two"));

            // The program gets another address: a project with the same numbers, and another one in the place of its part.
            Directory.Move(away, server);
            string fork = Path.Combine(server, "fork"), other = Path.Combine(server, "other part");
            foreach (string folder in new[] { fork, other }) { Directory.CreateDirectory(folder); Do(folder, "init", "-q", "."); }
            Put(Path.Combine(other, "sound.c"), "sound of the fork");
            Save(other, "v1");
            Put(Path.Combine(fork, "main.c"), "fork");
            Do(fork, "submodule", "add", "-q", "https://example.com/other%20part", "parts/sound");
            Save(fork, "v2");
            Files.Delete(program.Work);
            string forked = source.Fetch("https://example.com/fork", "v2", null, program.Source, program.Given, _ => { }, log.Add, default);
            equal("the same number from another address is another version", (forked != two, Now()), (true, "fork|sound of the fork"));
            source.Hold([two, forked], program.Given);
            Tidy();
            equal("the one from the old address stays as long as it's in use", (Has(two), Again(two), Now()), (true, true, "two|sound two"));
            equal("and so does the new one", (Again(forked), Now()), (true, "fork|sound of the fork"));
        }
        finally { Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", was); }
    }

    static void Zip(string file, params (string Name, string Text)[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.Delete(file);
        using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create);
        foreach ((string name, string text) in entries)
        {
            using StreamWriter writer = new(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
    }

    /// <summary>The same through the library, for what isn't in Git: a zip, a folder and a link to a zip.</summary>
    public static void Kept(Action<string, object?, object?> equal, string temp)
    {
        const string project = "config/name=\"NAME\"\nconfig/features=PackedStringArray(\"4.7\")\n";
        Pretend pretend = new();
        Library library = new(new Home(Path.Combine(temp, "home")), "windows-x64", new Exported(pretend));
        Exported.Tools(library.Home);
        Outcome Build(string id, bool again = false, string? release = null) => library.Build(library.Find(id)!, release ?? library.Find(id)!.Installed!.Version, false, _ => { }, null, default, again);

        string zip = Path.Combine(temp, "Kite-1.zip");
        Zip(zip, ("kite/project.godot", project.Replace("NAME", "Kite")), ("kite/a.gd", "one"));
        (Recipe recipe, List<string> found) = library.WorkOut(Address.For(zip), _ => { }, default);
        Entry kite = library.Look(library.Add(recipe)).Entry;
        Build("kite", release: found[0]);
        string first = found[0];
        Zip(zip, ("kite/project.godot", project.Replace("NAME", "Kite")), ("kite/a.gd", "two"));
        File.SetLastWriteTimeUtc(zip, DateTime.UtcNow.AddMinutes(3));
        string second = library.Look(library.Find("kite")!).Releases[0];
        Build("kite", release: second);
        string Source(string id, string file = "a.gd") => File.ReadAllText(Path.Combine(library.Home.Program(id).Source, file));
        equal("both versions are on this PC", string.Join('|', library.OnThisPc(library.Find("kite")!)) == first && Source("kite") == "two", true); // The newest is where it always was.
        File.Delete(zip);
        library.ClearBuilds([library.Find("kite")!]);
        equal("without the zip, the second one is built again", (Build("kite", true), Source("kite"), library.Find("kite")!.Installed!.Version == second), (Outcome.Installed, "two", true));
        equal("and the first one", (Build("kite", true, first), Source("kite"), library.Find("kite")!.Installed!.Version == first), (Outcome.Installed, "one", true));
        equal("both can still be had", string.Join('|', library.OnThisPc(library.Find("kite")!).Order()), string.Join('|', new[] { first, second }.Order()));
        foreach (string kept in Directory.GetFiles(Path.Combine(kite.Folder.Given, "kept"), "source.zip", SearchOption.AllDirectories)) File.AppendAllText(kept, "x");
        equal("a copy that was changed isn't used", Said(() => Build("kite", true)).Contains("isn't there anymore"), true);

        string folder = Path.Combine(temp, "Boat");
        Put(Path.Combine(folder, "project.godot"), project.Replace("NAME", "Boat"));
        Put(Path.Combine(folder, "a.gd"), "boat");
        (recipe, found) = library.WorkOut(Address.For(folder), _ => { }, default);
        library.Look(library.Add(recipe));
        Build("boat", release: found[0]);
        Put(Path.Combine(folder, "a.gd"), "boat two");
        equal("of a folder that's still there, it's what's in it now", (Build("boat", true), Source("boat")), (Outcome.Installed, "boat two"));
        Files.Delete(folder);
        equal("of one that's gone, it's what was built last", (Build("boat", true), Source("boat")), (Outcome.Installed, "boat two"));
        library.ClearBuilds([library.Find("boat")!]);
        equal("as long as that wasn't cleared", Said(() => Build("boat", true)).Contains("isn't there anymore"), true);

        // As versions before 0.10.0 left it: one archive, right in the folder.
        string web = Path.Combine(temp, "source.zip"), old = Path.Combine(temp, "given"), source = Path.Combine(temp, "source");
        Zip(web, ("sail/a.gd", "sail"));
        DownloadSource download = new(library.Home);
        const string link = "https://example.com/files/sail-1.zip";
        string commit = "sha256:" + Files.Hash(web);
        Directory.CreateDirectory(old);
        File.Copy(web, Path.Combine(old, "source.zip"));
        equal("a download that wasn't kept", download.Has(link, commit, source, old), false);
        download.Hold([commit], old);
        equal("and one that was", (download.Has(link, commit, source, old), download.Again(link, commit, source, old, _ => { }, _ => { }, default), File.ReadAllText(Path.Combine(source, "a.gd"))), (true, true, "sail"));
        equal("its files are known", string.Join('|', download.Tracked(source, old)), "a.gd");
        for (int i = 0; i < 3; i++) { Directory.CreateDirectory(Path.Combine(old, "kept", new string((char)('0' + i), 64))); Directory.SetLastWriteTimeUtc(Path.Combine(old, "kept", new string((char)('0' + i), 64)), DateTime.UtcNow.AddHours(i)); }
        download.Hold([commit], old);
        equal("others go, but not the last one", string.Join('|', Directory.GetDirectories(Path.Combine(old, "kept")).Select(d => Path.GetFileName(d)[..3]).Order()), string.Join('|', new[] { commit[7..10], "222" }.Order()));
        equal("no way out of the folder", download.Has(link, "sha256:../../../x", source, old), false);
    }

    /// <summary>What SourceBK says once a project can't be found anymore, and what still works.</summary>
    public static void Gone(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0"], Holds = true };
        Library library = new(new Home(temp), null, project, project);
        string start = OperatingSystem.IsWindows() ? "test.exe" : "test";
        library.Look(library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"get":["fetch {out}/parts"],"steps":["make {out}/{{start}}"],"start":"{{start}}" } } }""")));
        Outcome Build(string release, bool again = false) => library.Build(library.Find("test")!, release, false, _ => { }, null, default, again);
        library.Settings = new() { WaitForFullScreen = false, WaitDays = 0 };
        Build("v1.0");
        int asked = project.Asked;
        project.Ran.Clear();
        equal("the same version again needs no internet", (Build("v1.0", true), project.Asked, project.Ran.Any(r => r.StartsWith("internet", StringComparison.Ordinal))), (Outcome.Installed, asked, false));
        library.ClearBuilds(library.Programs());
        project.Ran.Clear();
        equal("its parts do, once the build files are cleared", (Build("v1.0", true), project.Asked, project.Ran.Count(r => r.StartsWith("internet", StringComparison.Ordinal))), (Outcome.Installed, asked, 1));
        // Part of what the last build left is gone. The build notices, and gets the parts again.
        project.Needs = "fetch";
        project.Ran.Clear();
        Files.Delete(library.Home.Program("test").Build);
        equal("parts that aren't whole are fetched again", (Build("v1.0", true), project.Ran.Count(r => r.StartsWith("internet", StringComparison.Ordinal))), (Outcome.Installed, 1));
        project.Needs = null;
        project.Whole = false;
        equal("what's kept isn't whole, so it's downloaded again", (Build("v1.0", true), project.Asked), (Outcome.Installed, asked + 1));
        project.Whole = true;

        Func<string, CancellationToken, bool> real = SourceCheck.Missing;
        try
        {
            SourceCheck.Missing = (_, _) => false;
            project.Away = true;
            equal("offline isn't gone", (Checker.Run(library, _ => { }, default).Count, library.Find("test")!.Choices.Gone == null), (0, true));
            SourceCheck.Missing = (_, _) => true;
            equal("a project that's gone is said once", (string.Join('|', Checker.Run(library, _ => { }, default).Select(n => n.Title)), Checker.Run(library, _ => { }, default).Count), (Lang.News.ProjectGone("Test"), 0));
            equal("and why nothing can be looked up", Said(() => library.Look(library.Find("test")!)), "Test's project isn't on example.com anymore, or it's private now.");
            equal("the program can still be built", (string.Join('|', library.OnThisPc(library.Find("test")!)), Build("v1.0", true)), ("v1.0", Outcome.Installed));
            project.Away = false;
            library.Look(library.Find("test")!);
            equal("it's back", library.Find("test")!.Choices.Gone, null);
        }
        finally { SourceCheck.Missing = real; }

        // Leftovers of a version that the user goes back from don't get into the older one.
        project.Tags.Add("v1.1");
        library.Look(library.Find("test")!);
        Build("v1.1");
        Put(Path.Combine(library.Home.Program("test").Build, "left.o"), "x");
        Build("v1.1", true);
        equal("the same version goes on from the last build", File.Exists(Path.Combine(library.Home.Program("test").Build, "left.o")), true);
        Build("v1.0", true);
        equal("an older one starts clean", File.Exists(Path.Combine(library.Home.Program("test").Build, "left.o")), false);
    }

    public static void Trials(Action<string, object?, object?> equal, string temp)
    {
        // The codes that Windows and Linux end a program with.
        bool windows = OperatingSystem.IsWindows();
        int crash = windows ? unchecked((int)0xC0000005) : 139, missing = windows ? unchecked((int)0xC0000135) : 127;
        equal("which codes are a crash", (Trial.Crash(crash), Trial.Crash(1), Trial.Crash(-1), Trial.Crash(0), Trial.Crash(windows ? unchecked((int)0xC000013A) : 143)), (true, false, false, false, false));
        equal("how it went", (Trial.Of(new(null, [])), Trial.Of(new(0, [])), Trial.Of(new(2, [])), Trial.Of(new(crash, [])), Trial.Of(new(missing, []))), (Trial.Good, Trial.Good, Trial.Ended, Trial.Crashed, Trial.Crashed));
        equal("only worse than the one in use counts", (Trial.Worse(Trial.Crashed, Trial.Good), Trial.Worse(Trial.Ended, Trial.Good), Trial.Worse(Trial.Crashed, Trial.Crashed), Trial.Worse(Trial.Crashed, null), Trial.Worse(Trial.Good, Trial.Good)), (true, true, false, false, false));

        // Real programs. This is only about watching them, so they're not in a sandbox.
        Directory.CreateDirectory(temp);
        TimeSpan most = Trial.Most;
        Trial.Most = TimeSpan.FromSeconds(2);
        try
        {
            string shell = windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh";
            Tried Run(string command) => Runner.Try(new(shell, windows ? ["/d", "/c", command] : ["-c", command], temp, Surroundings.Everything()), Trial.Most);
            equal("one that ends", $"{Run("exit 0").Code} {Run("exit 3").Code}", "0 3");
            Stopwatch clock = Stopwatch.StartNew();
            equal("one that stays", (Run(windows ? "ping -n 60 127.0.0.1" : "sleep 60").Code, clock.Elapsed.TotalSeconds is > 1.5 and < 15), ((int?)null, true));

            // In the library: the new one crashes, and the one in use doesn't.
            Pretend project = new() { Tags = ["v1.0"], Starts = _ => new(null, ["Test"]) };
            Library library = new(new Home(Path.Combine(temp, "library")), null, project, project);
            string start = windows ? "test.exe" : "test";
            library.Look(library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["make {out}/{{start}}"],"start":"{{start}}" } } }""")));
            Outcome Build(string release, bool again = false) => library.Build(library.Find("test")!, release, false, _ => { }, null, default, again);
            Build("v1.0");
            equal("it's started once before it goes in", (project.Started, library.Find("test")!.Installed!.Trial), (1, Trial.Good));
            project.Tags.Add("v1.1");
            library.Look(library.Find("test")!);
            project.Starts = _ => new(crash, []);
            project.Started = 0;
            string said = Said(() => Build("v1.1"));
            Entry entry = library.Find("test")!;
            equal("a new one that crashes doesn't go in", (said.StartsWith("Test 1.1 was built, but it closes right after it starts, with code ", StringComparison.Ordinal), entry.Installed!.Version, entry.Question?.Release, entry.Question?.Trial != null, entry.Waiting == null), (true, "v1.0", "v1.1", true, true));
            equal("it gets a second try first", project.Started, 2);
            library.Settings = new() { WaitForFullScreen = false, WaitDays = 0 };
            equal("nor is it tried again by itself", (Checker.Run(library, _ => { }, default).Count, project.Started), (0, 2));
            entry = library.Agree(entry);
            equal("unless the user wants it anyway", (Build("v1.1"), library.Find("test")!.Installed!.Trial, library.Find("test")!.Question == null), (Outcome.Installed, Trial.Crashed, true));
            project.Tags.Add("v1.2");
            library.Look(library.Find("test")!);
            equal("if the one in use crashed there as well, it says nothing", Build("v1.2"), Outcome.Installed);
            project.Tags.Add("v1.3");
            library.Look(library.Find("test")!);
            project.Starts = _ => new(missing, []);
            equal("a missing part always counts", Said(() => Build("v1.3")).Contains("closes right after it starts"), true);
            project.Starts = _ => null;
            equal("a place that can't try it doesn't stop it", (Build("v1.3"), library.Find("test")!.Installed!.Trial == null), (Outcome.Installed, true));

            // One from before 0.10.0 wasn't tried back then, so that's done now.
            string record = Path.Combine(entry.Folder.App, ProgramFolder.Record);
            project.Tags.Add("v1.4");
            library.Look(library.Find("test")!);
            List<string> tried = [];
            project.Starts = file => { tried.Add(File.ReadAllText(file)); return new(tried.Count < 3 ? crash : 0, []); };
            File.WriteAllText(Path.Combine(entry.Folder.App, start), "the old one");
            equal("both are compared", (Said(() => Build("v1.4")).Contains("wasn't installed"), string.Join('|', tried)), (true, "program|program|the old one"));
        }
        finally { Trial.Most = most; }
    }

    public static void Closing(Action<string, object?, object?> equal, string temp)
    {
        // As Windows 11 and Windows Server write it down, and as older ones do.
        const string head = "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Application Error' Guid='{a0e9b465-b939-57d7-b27d-95d8e925ff57}'/><EventID>1000</EventID><TimeCreated SystemTime='2026-12-28T10:11:12.1234567Z'/><Channel>Application</Channel></System><EventData>";
        DateTimeOffset when = new DateTimeOffset(2026, 12, 28, 10, 11, 12, TimeSpan.Zero).AddTicks(1234567);
        equal("reads a crash", Crashes.Parse($"{head}<Data Name='AppName'>krita.exe</Data><Data Name='AppVersion'>5.2</Data><Data Name='ExceptionCode'>c0000005</Data><Data Name='AppPath'>D:\\Apps &amp; more\\krita\\app\\krita.exe</Data><Data Name='ModulePath'>C:\\Windows\\SYSTEM32\\ntdll.dll</Data></EventData></Event>"), (@"D:\Apps & more\krita\app\krita.exe", when));
        equal("as older ones write it", Crashes.Parse($"{head}<Data>krita.exe</Data><Data>5.2.0.0</Data><Data>1234abcd</Data><Data>C:\\x\\krita.exe</Data><Data>C:\\Windows\\ntdll.dll</Data></EventData></Event>"), (@"C:\x\krita.exe", when));
        equal("and leaves out what it doesn't understand", Crashes.Parse($"{head}</EventData></Event>") ?? Crashes.Parse("nothing"), null);

        DateTimeOffset now = DateTimeOffset.UtcNow, since = now.AddDays(-2);
        DateTimeOffset[] At(params double[] days) => [.. days.Select(d => now.AddDays(-d))];
        equal("counts only this version, and only lately", (Crashes.Count(At(1, 0.5), since, now), Crashes.Count(At(11, 10, 1), since, now), Crashes.Count(At(12, 11, 1), now.AddDays(-30), now)), (2, 1, 1));
        equal("one that was noticed twice is one", Crashes.Count([now.AddDays(-1), now.AddDays(-1).AddSeconds(4)], since, now), 1);
        equal("nothing new if the one before did so as well", Crashes.Count(At(3, 4, 5, 1, 0.5), since, now), 0);

        Pretend project = new() { Tags = ["v1.0", "v1.1"] };
        Library library = new(new Home(temp), null, project, project);
        string start = OperatingSystem.IsWindows() ? "test.exe" : "test";
        library.Look(library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["make {out}/{{start}}"],"start":"{{start}}" } } }""")));
        Outcome Build(string release) => library.Build(library.Find("test")!, release, false, _ => { }, null, default);
        Entry Now() => library.Find("test")!;
        library.Settings = new() { WaitForFullScreen = false, WaitDays = 0 };
        Build("v1.0");
        Build("v1.1");
        Func<DateTimeOffset, IReadOnlyList<(string File, DateTimeOffset When)>> real = Crashes.Read;
        List<(string File, DateTimeOffset When)> noted = [];
        try
        {
            Crashes.Read = from => [.. noted.Where(n => n.When >= from)];
            string exe = Path.Combine(Now().Folder.App, start);
            noted.Add((exe, DateTimeOffset.UtcNow));
            noted.Add((Path.Combine(temp, "other", start), DateTimeOffset.UtcNow.AddMinutes(1)));
            now = DateTimeOffset.UtcNow.AddHours(3);
            equal("closing once is no reason yet", (library.Watch(now).Count, Now().Choices.Closes, Library.Shaky(Now())), (0, 1, false));
            library.Ended(Now(), 0, DateTimeOffset.UtcNow.AddHours(1));
            library.Ended(Now(), 1, DateTimeOffset.UtcNow.AddHours(1));
            equal("nor is a program that was closed", library.Watch(now).Count, 0);
            library.Ended(Now(), OperatingSystem.IsWindows() ? unchecked((int)0xC0000409) : 134, DateTimeOffset.UtcNow.AddHours(1));
            library.Settings = library.Settings with { OfferPrevious = false };
            equal("not if the user doesn't want to hear it", (library.Watch(now).Count, Library.Shaky(Now())), (0, false));
            library.Settings = library.Settings with { OfferPrevious = true };
            equal("the second time it's offered", (string.Join('|', library.Watch(now).Select(e => e.Id)), Now().Choices.Closes, Shelf.Of(Now())), ("test", 2, Status.NeedsYou));
            equal("and said only once", library.Watch(now).Count, 0);
            library.Change(Now(), c => c with { Calm = "v1.1" });
            equal("the user can keep it", (Library.Shaky(Now()), Shelf.Of(Now())), (false, Status.UpToDate));
            library.Change(Now(), c => c with { Calm = null });

            Entry entry = Now();
            string before = library.GoBack(ref entry);
            equal("going back", (before, Build(before), Now().Installed!.Version, Now().Choices.Version == null, Library.Shaky(Now())), ("v1.0", Outcome.Installed, "v1.0", true, false));
            (entry, List<string> releases) = library.Look(Now());
            equal("the bad one isn't offered again", Library.Newer(entry) ?? library.Due(entry, releases, false) ?? library.Due(entry, releases, true), null);
            project.Tags.Add("v1.2");
            (entry, releases) = library.Look(entry);
            equal("the next one is", (Library.Newer(entry), library.Due(entry, releases, false)), ("v1.2", "v1.2"));
            noted.Add((exe, DateTimeOffset.UtcNow.AddMinutes(5)));
            noted.Add((exe, DateTimeOffset.UtcNow.AddMinutes(9)));
            library.Watch(now);
            equal("what the bad one did isn't held against the one before", Now().Choices.Closes, 2);

            // One that the user never wanted
            library.Pass(Now(), "v1.2");
            (entry, releases) = library.Look(Now());
            equal("a version can be skipped", (Library.Skipped(entry), entry.Choices.Passed, Library.Newer(entry) ?? library.Due(entry, releases, true)), ("v1.2", true, (string?)null));
            project.Tags.Add("v1.3");
            (entry, releases) = library.Look(entry);
            equal("the next one isn't", (Library.Skipped(entry), Library.Newer(entry)), ((string?)null, "v1.3"));
            library.Pass(entry, "v1.3");
            equal("and it can be had after all", Library.Newer(library.Unpass(Now())), "v1.3");
        }
        finally { Crashes.Read = real; }
    }

    /// <summary>With real programs of Windows, in the real sandbox and the real log.</summary>
    public static void Real(Action<string, object?, object?> equal, string temp)
    {
        ProgramFolder program = new Home(Path.Combine(temp, "home")).Program("trial");
        LocalBuild place = new();
        string system = Environment.SystemDirectory, settings = Path.Combine(program.Temp, "trial");
        List<string> log = [];
        try
        {
            using (place.Enter(program))
            {
                Directory.CreateDirectory(settings);
                Tried? Start(string from) { Files.Delete(program.Out); Directory.CreateDirectory(program.Out); string to = Path.Combine(program.Out, Path.GetFileName(from)); File.Copy(from, to); return place.Start(program, to, settings, log.Add, default); }
                equal("a program that ends", Start(Path.Combine(system, "hostname.exe"))?.Code, 0);

                // The same program, once it needs a library that isn't there. Windows would show a message and wait.
                byte[] bytes = File.ReadAllBytes(Path.Combine(system, "charmap.exe"));
                int at = bytes.AsSpan().IndexOf("COMCTL32.dll"u8);
                if (at > 0)
                {
                    "NOTTHERE.dll"u8.CopyTo(bytes.AsSpan(at));
                    string broken = Path.Combine(temp, "broken.exe");
                    File.WriteAllBytes(broken, bytes);
                    Stopwatch clock = Stopwatch.StartNew();
                    Tried? tried = Start(broken);
                    equal("one that lacks a part ends at once, without a message", (tried?.Code is { } code && Trial.Incomplete(code), clock.Elapsed.TotalSeconds < 9), (true, true));
                    Console.WriteLine($"     broken: {tried?.Code:X8}");
                }
                else Console.WriteLine("     charmap.exe doesn't name COMCTL32.dll");
            }
        }
        finally { place.Forget(program); }

        // Windows' own log. The program crashes for real, and not as a child that was told to keep quiet.
        DateTimeOffset began = DateTimeOffset.UtcNow.AddSeconds(-2);
        string shell = Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        using Process process = Process.Start(new ProcessStartInfo(shell, ["-NoProfile", "-Command", "[Runtime.InteropServices.Marshal]::ReadByte([IntPtr]0x123456789)"]) { UseShellExecute = false, CreateNoWindow = true })!;
        process.WaitForExit(60_000);
        Console.WriteLine($"     it ended with {process.ExitCode:X8}");
        equal("it's seen as a crash", Trial.Crash(process.ExitCode), true);
        (string File, DateTimeOffset When) crash = default;
        for (int i = 0; i < 60 && crash.File == null; i++) { Thread.Sleep(500); crash = Crashes.Read(began).FirstOrDefault(c => c.File.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase)); }
        equal("Windows has written it down", (shell.Equals(crash.File, StringComparison.OrdinalIgnoreCase), Math.Abs((crash.When - DateTimeOffset.UtcNow).TotalMinutes) < 3), (true, true));
        equal("and not for a time before that", Crashes.Read(DateTimeOffset.UtcNow.AddMinutes(5)).Count, 0);
        Console.WriteLine($"     Smart App Control here: {AppControl.Read()}");
    }
}
