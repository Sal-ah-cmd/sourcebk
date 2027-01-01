using SourceBK;

/// <summary>What the user makes of a program: files of their own in it, changes to its code, and noticing changes by anyone else.</summary>
static class Mine
{
    const string? No = null;
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    /// <summary>"Builds" by copying the source, so that what's in the program shows what the source was.</summary>
    internal sealed class Copying : IBuildPlace
    {
        public string Name => "copying";
        public Action<string>? Now { get; set; }
        public IDisposable Enter(ProgramFolder program) { Directory.CreateDirectory(program.Work); return new MemoryStream(); }
        public IDisposable Try(ProgramFolder program) => new MemoryStream();
        public string Seen(ProgramFolder program, string path) => path;
        public void Forget(ProgramFolder program) { }
        public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
        {
            Now?.Invoke(step.Run);
            foreach (string file in Files.List(room.Program.Source).Where(f => !f.StartsWith(".git", StringComparison.Ordinal)))
            {
                string to = Path.Combine(room.Program.Out, file == "main.c" ? "demo.exe" : file);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(Path.Combine(room.Program.Source, file), to, true);
            }
            return 0;
        }
    }

    /// <summary>A real project on a made-up server, and a library that builds it by copying.</summary>
    internal static void Project(string temp, Action<Library, Copying, Action<string, (string File, string? Text)[]>> work, string site = "https://example.com/")
    {
        if ((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, OperatingSystem.IsWindows() ? "git.exe" : "git")).FirstOrDefault(File.Exists) is not { } git) return;
        string server = Path.Combine(temp, "server"), origin = Path.Combine(server, "a", "demo"), config = Path.Combine(temp, "gitconfig");
        Put(config, $"[protocol \"file\"]\n\tallow = always\n[url \"file:///{server.Replace('\\', '/').TrimStart('/').Replace(" ", "%20")}/\"]\n\tinsteadOf = \"{site}\"\n[user]\n\tname = x\n\temail = x@example.com\n[init]\n\tdefaultBranch = main\n[core]\n\tautocrlf = false\n");
        string? was = Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", config);
        void Do(params string[] args)
        {
            List<string> said = [];
            if (Runner.Run(new(git, args, origin, Surroundings.Everything()), said.Add) != 0) throw new Exception($"git {string.Join(' ', args)}: {string.Join('\n', said)}");
        }
        void Release(string tag, params (string File, string? Text)[] files)
        {
            foreach ((string file, string? text) in files) if (text == null) File.Delete(Path.Combine(origin, file)); else Put(Path.Combine(origin, file), text);
            Do("add", "-A");
            Do("commit", "-q", "-m", tag);
            Do("tag", tag);
        }
        try
        {
            Directory.CreateDirectory(origin);
            Do("init", "-q", ".");
            Copying place = new();
            Library library = new(new Home(Path.Combine(temp, "home")), "windows-x64", place);
            work(library, place, Release);
        }
        finally { Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", was); }
    }

    static Recipe Demo(string name = "Demo", string more = "") => Recipe.Parse($$$"""{"recipe":1,"name":"{{{name}}}","source":"https://example.com/a/demo","builds":{"windows-x64":{"tools":{},"steps":["copy{{{more}}}"],"start":"demo.exe"} } }""");

    internal static Entry Build(Library library, string version, string id = "demo", Action<string>? log = null)
    {
        (Entry entry, _) = library.Look(library.Find(id)!);
        library.Build(entry, version, false, _ => { }, log, default);
        return library.Find(id)!;
    }

    const string Ten = "one\ntwo\nthree\nfour\nfive\nsix\nseven\neight\nnine\nten\n";

    public static void Swapping(Action<string, object?, object?> equal, string temp) => Project(temp, (library, place, release) =>
    {
        release("v1.0", [("main.c", "program 1"), ("data/splash.png", "their splash 1"), ("data/hello.txt", "hello"), ("lib.dll", "library")]);
        library.Add(Demo());
        Entry entry = Build(library, "v1.0");
        string app = entry.Folder.App, splash = Path.Combine(app, "data", "splash.png"), mine = Path.Combine(temp, "mine.png"), other = Path.Combine(temp, "mine.txt");
        Put(mine, "my splash");
        Put(other, "my hello");
        equal("only for the same kind of file", Said(() => library.Replace(entry, "data/splash.png", other)), Lang.Swaps.OtherKind("data/splash.png", ".png"));
        equal("only for one that's there", Said(() => library.Replace(entry, "data/none.png", mine)), Lang.Swaps.NoFile("data/none.png"));
        equal("not for the program itself", Said(() => library.Replace(entry, "demo.exe", mine)), Lang.Swaps.Itself);
        entry = library.Replace(entry, "data/splash.png", mine);
        equal("mine is in its place", (File.ReadAllText(splash), File.ReadAllText(Swaps.Original(app, "data/splash.png")), Swaps.Fits(app, entry.Installed, entry.Folder)), ("my splash", "their splash 1", true));
        (List<string> changed, List<string> missing, int own, _) = Library.Inspect(entry);
        equal("that's no damage", (changed.Count, missing.Count, own, Library.Odd(entry).Count), (0, 0, 0, 0));
        Put(splash, "broken");
        equal("but anything else is", string.Join(' ', Library.Inspect(entry).Changed), "data/splash.png");
        Put(splash, "my splash");

        release("v1.1", [("main.c", "program 2"), ("data/splash.png", "their splash 2")]);
        entry = Build(library, "v1.1");
        equal("it's in the next version, too", (File.ReadAllText(splash), File.ReadAllText(Swaps.Original(app, "data/splash.png")), File.ReadAllText(Path.Combine(app, "demo.exe"))), ("my splash", "their splash 2", "program 2"));
        entry = library.Wear(entry, Icon());
        equal("next to an icon", (Own.Fits(app, entry.Installed, entry.Folder, entry.Choices), File.ReadAllText(splash)), (true, "my splash"));
        entry = library.Wear(entry, c => c with { Icon = null });
        equal("taking the icon back leaves it alone", (File.ReadAllText(splash), Swaps.In(app).Files.Count), ("my splash", 1));

        release("v1.2", [("data/splash.png", null)]);
        entry = Build(library, "v1.2");
        equal("a version without that file", (File.Exists(splash), string.Join(' ', Swaps.In(app).Missing), Own.Fits(app, entry.Installed, entry.Folder, entry.Choices)), (false, "data/splash.png", true));
        library.Build(entry, "v1.1", false, _ => { }, null, default);
        entry = library.Find("demo")!;
        equal("and back with it", (entry.Installed!.Version, File.ReadAllText(splash)), ("v1.1", "my splash"));
        entry = library.Unreplace(entry, "data/splash.png");
        equal("the original comes back", (File.ReadAllText(splash), Directory.Exists(Path.Combine(app, Own.Originals)), Swaps.Wanted(entry.Folder).Files.Count), ("their splash 2", false, 0));
        entry = library.Replace(entry, "data/hello.txt", other);
        library.Remove(entry, new() { Choices = false });
        library.Add(Demo());
        entry = Build(library, "v1.1");
        equal("it's kept for a program that comes back", File.ReadAllText(Path.Combine(app, "data", "hello.txt")), "my hello");
    });

    static byte[] Icon() => Icons.From(new Picture(64, 64, [.. Enumerable.Repeat((byte)200, 64 * 64 * 4)]));

    public static void Editing(Action<string, object?, object?> equal, string temp) => Project(temp, (library, place, release) =>
    {
        release("v1.0", [("main.c", Ten), ("data/a.bin", "a\0b"), ("readme.txt", "x")]);
        library.Add(Demo());
        Entry entry = Build(library, "v1.0");
        string exe = Path.Combine(entry.Folder.App, "demo.exe");
        equal("its files", string.Join(' ', library.Code(entry, _ => { }, default).Order(StringComparer.Ordinal)), "data/a.bin main.c readme.txt");
        equal("one that isn't there", Said(() => library.Edit(entry, "none.c")), Lang.Swaps.NoFile("none.c"));
        string file = library.Edit(entry, "main.c");
        equal("opened, but the same", (File.ReadAllText(file), Edits.All(entry.Folder)[0].Same, Library.Outdated(entry), library.Build(entry, "v1.0", false, _ => { }, null, default)), (Ten, true, false, Outcome.UpToDate));
        File.WriteAllText(file, Ten.Replace("two", "my two"));
        equal("changed, but not in yet", (Library.Outdated(entry), File.ReadAllText(exe)), (true, Ten));
        entry = Build(library, "v1.0");
        equal("in with the next build of the same version", (File.ReadAllText(exe), Library.Outdated(entry), entry.Installed!.Edits != null), (Ten.Replace("two", "my two"), false, true));

        // The project goes on somewhere else in the same file
        release("v1.1", [("main.c", Ten.Replace("nine", "their nine"))]);
        List<string> log = [];
        entry = Build(library, "v1.1", log: log.Add);
        equal("put together with what's new", (File.ReadAllText(exe), Library.Outdated(entry)), (Ten.Replace("two", "my two").Replace("nine", "their nine"), false));
        equal("the change is kept as what it became", File.ReadAllText(file), Ten.Replace("two", "my two").Replace("nine", "their nine"));
        equal("and the version before is still here to go back to", (library.Build(entry, "v1.0", false, _ => { }, null, default), File.ReadAllText(exe)), (Outcome.Installed, Ten.Replace("two", "my two")));
        entry = Build(library, "v1.1");

        // And then in the same line
        release("v1.2", [("main.c", Ten.Replace("two", "their two").Replace("nine", "their nine"))]);
        Question? asked = null;
        try { Build(library, "v1.2"); } catch (Unanswered ex) { asked = ex.Question; }
        entry = library.Find("demo")!;
        equal("the user is asked", (asked?.Release, string.Join(' ', asked?.Edits ?? []), entry.Installed!.Version, Edits.Open(entry.Folder, "main.c")), ("v1.2", "main.c", "v1.1", true));
        equal("nothing of theirs is lost by that", File.ReadAllText(file), Ten.Replace("two", "my two").Replace("nine", "their nine"));
        List<string> open = library.Untangle(entry);
        equal("both are in one file then", (open.Count, Edits.Marked(open[0]), File.ReadAllText(open[0]).Contains("my two") && File.ReadAllText(open[0]).Contains("their two")), (1, true, true));
        equal("which isn't built like that", Said(() => Build(library, "v1.2")), Lang.Edits.Marked("main.c"));
        File.WriteAllText(open[0], Ten.Replace("two", "our two").Replace("nine", "their nine"));
        entry = Build(library, "v1.2");
        equal("once it's sorted out, it is", (entry.Installed!.Version, File.ReadAllText(exe)), ("v1.2", Ten.Replace("two", "our two").Replace("nine", "their nine")));

        // Without the change
        release("v1.3", [("main.c", Ten.Replace("two", "their other two").Replace("nine", "their nine"))]);
        try { Build(library, "v1.3"); } catch (Unanswered) { }
        entry = library.Agree(library.Find("demo")!);
        library.Build(entry, "v1.3", false, _ => { }, null, default);
        entry = library.Find("demo")!;
        equal("or it goes in without", (File.ReadAllText(exe), Edits.All(entry.Folder).Count, File.Exists(Path.Combine(entry.Folder.Own, "code left out", "main.c"))), (Ten.Replace("two", "their other two").Replace("nine", "their nine"), 0, true));

        // Another file in its place, and an editor that ends lines in another way
        string bin = Path.Combine(temp, "b.bin");
        Put(bin, "c\0d");
        library.Edit(entry, "data/a.bin", bin);
        file = library.Edit(entry, "main.c");
        File.WriteAllText(file, File.ReadAllText(file).Replace("ten", "my ten").Replace("\n", "\r\n"));
        entry = Build(library, "v1.3");
        equal("a file of the user's own", File.ReadAllText(Path.Combine(entry.Folder.App, "data", "a.bin")), "c\0d");
        release("v1.4", [("main.c", Ten.Replace("two", "their other two").Replace("nine", "their nine").Replace("one", "their one")), ("data/a.bin", "e\0f")]);
        entry = Build(library, "v1.4");
        equal("other ends of lines are no reason not to fit", (File.ReadAllText(exe).Contains("my ten\n") && File.ReadAllText(exe).Contains("their one"), File.ReadAllText(Path.Combine(entry.Folder.App, "data", "a.bin"))), (true, "c\0d"));

        // Not by itself while someone is working on it
        release("v1.5", [("readme.txt", "y")]);
        library.Settings = library.Settings with { WaitDays = 0 };
        File.AppendAllText(file, "half a tho");
        (entry, List<string> releases) = library.Look(entry);
        equal("half a change isn't built by itself", (library.Due(entry, releases, false), library.Due(entry, releases, true)), (No, "v1.5"));
        library.Unedit(entry, "main.c");
        library.Unedit(entry, "data/a.bin");
        entry = Build(library, "v1.4");
        equal("taken back", (File.ReadAllText(exe).Contains("my ten"), entry.Installed!.Edits), (false, No));
        release("v1.6", [("readme.txt", null)]);
        File.WriteAllText(library.Edit(entry, "readme.txt"), "mine");
        try { Build(library, "v1.6"); } catch (Unanswered ex) { asked = ex.Question; }
        equal("a file that isn't there anymore can't be sorted out", (string.Join(' ', asked!.Edits!), Edits.Open(entry.Folder, "readme.txt"), library.Untangle(library.Find("demo")!).Count), ("readme.txt", false, 0));
        equal("nor in the makers' download", Said(() => library.Edit(library.Take(library.Find("demo")!, true), "main.c")), Lang.Edits.NotTheirs);
    });

    public static void Watching(Action<string, object?, object?> equal, string temp) => Project(temp, (library, place, release) =>
    {
        release("v1.0", [("main.c", "program"), ("lib.dll", "library"), ("data/config.ini", "x"), ("data/run.js", "script")]);
        library.Add(Demo());
        Entry entry = Build(library, "v1.0");
        string app = entry.Folder.App;
        string Odd() => string.Join('|', Library.Odd(library.Find("demo")!).Select(o => $"{o.File} {o.What}").Order(StringComparer.Ordinal));
        equal("as it was installed", Odd(), "");
        Put(Path.Combine(app, "data", "config.ini"), "y");
        Put(Path.Combine(app, "saves", "plugin.dll"), "z");
        equal("its settings may change, and what the user puts somewhere else", Odd(), "");
        Put(Path.Combine(app, "lib.dll"), "another library");
        Put(Path.Combine(app, "version.dll"), "a stranger");
        File.Delete(Path.Combine(app, "data", "run.js"));
        equal("what it runs may not", Odd(), "data/run.js Missing|lib.dll Changed|version.dll New");
        string said = "";
        try { library.Open(library.Find("demo")!); } catch (NotOurs ex) { said = ex.Message; }
        entry = library.Find("demo")!;
        equal("so it isn't opened", (said, entry.Choices.Odd.Count, Shelf.Of(entry)), (Lang.Odd.Stopped("Demo", 3), 3, Status.NeedsYou));
        entry = library.Fine(entry);
        equal("until the user knows about it", (Odd(), entry.Choices.Odd.Count, Shelf.Of(entry)), ("", 0, Status.UpToDate));
        Put(Path.Combine(app, "version.dll"), "another stranger");
        equal("and it's asked again if it changes once more", Odd(), "version.dll New");
        string version = library.Mend(library.Find("demo")!);
        library.Build(library.Find("demo")!, version, false, _ => { }, null, default, true);
        equal("the right ones are back", (Odd(), File.ReadAllText(Path.Combine(app, "lib.dll")), File.Exists(Path.Combine(app, "version.dll")), File.ReadAllText(Path.Combine(app, "saves", "plugin.dll"))), ("", "library", false, "z"));
        List<string> log = [];
        library.Settings = library.Settings with { Auto = false, WaitForFullScreen = false };
        Checker.Run(library, log.Add, default);
        Put(Path.Combine(app, "lib.dll"), "a virus");
        library.Change(library.Find("demo")!, c => c with { Looked = DateTimeOffset.UtcNow.AddDays(-2) });
        List<News> news = Checker.Run(library, log.Add, default);
        equal("it's noticed without opening it", string.Join('|', news.Select(n => n.Title)), Lang.News.NotAsInstalled("Demo"));
        library.Change(library.Find("demo")!, c => c with { Looked = DateTimeOffset.UtcNow.AddDays(-2) });
        equal("and said once", Checker.Run(library, log.Add, default).Count, 0);
        library.Settings = library.Settings with { CheckFiles = false };
        File.Delete(Path.Combine(app, "demo.exe"));
        equal("not if the user doesn't want that", Said(() => library.Open(library.Find("demo")!)), Lang.Library.NotInstalled("Demo"));
    });

    public static void Coming(Action<string, object?, object?> equal, string temp) => Project(temp, (library, place, release) =>
    {
        release("v1.0", [("main.c", "one")]);
        library.Add(Demo());
        library.Add(Demo("Other"));
        string? got = null, busy = null, cleared = null;
        place.Now = _ =>
        {
            place.Now = null;
            // Another one is being built right now.
            got = library.Ahead(library.Find("other")!, "", p =>
            {
                busy ??= Said(() => library.ClearBuilds([library.Find("other")!]));
                cleared ??= library.Still(library.Find("other")!.Folder).ToString();
            }, default);
        };
        Build(library, "v1.0");
        Entry other = library.Find("other")!;
        equal("the next one's source comes meanwhile", (got, File.ReadAllText(Path.Combine(other.Folder.Source, "main.c")), other.Installed == null), ("v1.0", "one", true));
        equal("and nothing touches it while it does", (busy, cleared), (Lang.Library.Busy, "False"));
        equal("the build finds it there", (Build(library, "v1.0", "other").Installed?.Version, library.Ahead(library.Find("other")!, "v1.0", _ => { }, default)), ("v1.0", "v1.0"));
        equal("nothing stays behind", File.Exists(Path.Combine(library.Home.Root, "ahead")), false);
    });
}
