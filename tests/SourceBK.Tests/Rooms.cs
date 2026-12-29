using System.Diagnostics;
using SourceBK;

/// <summary>Drives that Windows can't lock, what takes up space, and what goes when a program is uninstalled.</summary>
static class Rooms
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }

    static readonly OpenDrive Stick = new("U:", "PHOTOS", "12345678"), Other = new("V:", "", "aaaa0000");

    static void With(Action<Action<OpenDrive[]>> check)
    {
        IReadOnlyList<OpenDrive> there = [];
        Func<IReadOnlyList<OpenDrive>> real = OpenDrives.List;
        OpenDrives.List = () => there;
        try { check(now => there = now); }
        finally { OpenDrives.List = real; }
    }

    static bool Soon(Func<bool> what, double seconds = 8)
    {
        for (Stopwatch clock = Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < seconds; Thread.Sleep(50)) if (what()) return true;
        return what();
    }

    /// <summary>A program that writes all the time, and has started another one that does, too.</summary>
    static Launch Busy(string folder, DriveGuard guard)
    {
        Directory.CreateDirectory(folder);
        Dictionary<string, string> env = Surroundings.Everything();
        if (!OperatingSystem.IsWindows()) return new("/bin/sh", ["-c", "(while true; do echo x >> child.txt; sleep 0.02; done) & while true; do echo x >> own.txt; echo x; sleep 0.02; done"], folder, env) { Guard = guard };
        Put(Path.Combine(folder, "write.ps1"), "while ($true) { [IO.File]::AppendAllText(\"$PSScriptRoot\\$($args[0])\", 'x'); 'x'; Start-Sleep -Milliseconds 20 }");
        Put(Path.Combine(folder, "busy.cmd"), "@start /b powershell -NoProfile -ExecutionPolicy Bypass -File write.ps1 child.txt\r\n@powershell -NoProfile -ExecutionPolicy Bypass -File write.ps1 own.txt\r\n");
        return new(Path.Combine(folder, "busy.cmd"), [], folder, env) { Guard = guard };
    }

    public static void Guarded(Action<string, object?, object?> equal, string temp) => With(plug =>
    {
        long Size(string name) => new FileInfo(Path.Combine(temp, name)) is { Exists: true } file ? file.Length : 0;
        (long, long) Both() => (Size("own.txt"), Size("child.txt"));
        List<string> log = [];
        void Log(string line) { lock (log) log.Add(line); }

        // One that someone started stands still, and goes on.
        using CancellationTokenSource stop = new();
        using (DriveGuard guard = new([Other.Id], true, Log))
        {
            plug([Other]);
            guard.Pass(default);
            equal("a drive the user allows isn't in the way", guard.Held.Count, 0);
            Task<int> run = Task.Run(() => Runner.Run(Busy(temp, guard) with { Patience = TimeSpan.FromSeconds(OperatingSystem.IsWindows() ? 20 : 4) }, null, stop.Token));
            equal("it runs, and what it started, too", Soon(() => Size("own.txt") > 3 && Size("child.txt") > 3, 30), true);
            plug([Other, Stick]);
            equal("a stick is noticed", Soon(() => guard.Held.Count == 1), true);
            Thread.Sleep(300);
            (long, long) then = Both();
            Thread.Sleep(OperatingSystem.IsWindows() ? 24_000 : 6000); // Longer than it may stay silent.
            equal("everything stands still", Both(), then);
            equal("and isn't taken for stuck", run.IsCompleted, false);
            plug([Other]);
            equal("it goes on once the stick is gone", Soon(() => Size("own.txt") > then.Item1 && Size("child.txt") > then.Item2), true);
            plug([Stick]);
            Soon(() => guard.Held.Count == 1);
            Thread.Sleep(300);
            then = Both();
            guard.GoOn();
            equal("or once the user says so", (guard.Held.Count, Soon(() => Size("own.txt") > then.Item1)), (0, true));
            plug([Stick, new("W:", "", "bbbb1111")]);
            equal("another drive is asked about again", Soon(() => guard.Held.Count == 1 && guard.Held[0].Letter == "W:"), true);
            guard.GoOn();
            Soon(() => Size("own.txt") > then.Item1);
            OpenDrives.Arrive(); // A disk came, and nobody knows yet what's on it.
            Thread.Sleep(300);
            then = Both();
            Thread.Sleep(1200);
            equal("with any new disk it stops first", Both(), then);
            equal("and goes on if that's no problem", Soon(() => Size("own.txt") > then.Item1), true);
            plug([Other]);
            Soon(() => guard.Held.Count == 0);
            plug([Stick, new("X:", "", "cccc2222")]);
            Soon(() => guard.Held.Count > 0);
            stop.Cancel();
            try { run.Wait(TimeSpan.FromSeconds(10)); } catch (AggregateException) { }
            equal("it can be stopped while it stands still", run.IsCompleted, true);
            then = Both();
            Thread.Sleep(500);
            equal("and then nothing of it is left", Both(), then);
            equal("the log says when and why", (log.Exists(l => l.Contains("PHOTOS (U:)")), log.Contains(Lang.Build.GoesOn)), (true, true));
        }

        // Before a step starts.
        plug([Stick]);
        using (DriveGuard guard = new([], true, Log))
        {
            Task pass = Task.Run(() => guard.Pass(default));
            Thread.Sleep(600);
            equal("nothing starts while a stick is there", pass.IsCompleted, false);
            plug([]);
            equal("and does as soon as it's gone", pass.Wait(TimeSpan.FromSeconds(5)), true);
        }

        // One in the background has nobody who could unplug anything.
        Files.Delete(temp);
        using (DriveGuard guard = new([], false, Log))
        {
            Task<int> run = Task.Run(() => Runner.Run(Busy(temp, guard)));
            Soon(() => Size("own.txt") > 3, 30);
            plug([Stick]);
            equal("in the background it's stopped instead", run.Wait(TimeSpan.FromSeconds(10)), true);
            string said = "";
            try { guard.Check(); } catch (Problem ex) { said = ex.Message; }
            equal("which isn't a failed build", said, Lang.Build.DriveIn("PHOTOS (U:)"));
        }
    });

    /// <summary>The check that runs every few hours leaves everything as it is while a drive is in the way.</summary>
    public static void InTheWay(Action<string, object?, object?> equal, string temp) => With(plug =>
    {
        Pretend project = new() { Tags = ["v1"] };
        Library library = new(new Home(temp), "linux-x64", project, project);
        Entry entry = library.Add(Recipe.Parse("""{"recipe":1,"name":"Paint","source":"https://example.com/a/paint","builds":{"any":{"steps":["write {out}/paint"],"start":"paint"} } }"""));
        entry = library.Change(library.Look(entry).Entry, c => c with { WaitDays = 0 });
        library.Build(entry, "v1", false, _ => { }, null, default);
        project.Tags.Add("v2");
        List<News> Check() => Checker.Run(library, _ => { }, default);
        plug([Stick]);
        List<News> news = Check();
        equal("a new version isn't built", (library.Find("paint")!.Installed!.Version, news.Count, news[0].Text), ("v1", 1, Lang.News.DriveIn("PHOTOS (U:)")));
        equal("that's said once", Check().Count, 0);
        equal("it's not a version that failed", library.Find("paint")!.Choices.Failed, null);
        library.Allow(Stick);
        equal("allowed, it's not in the way anymore", library.InTheWay().Count, 0);
        equal("and it's built", (Check().Count, library.Find("paint")!.Installed!.Version), (1, "v2"));
        library.Allow(Stick, false);
        equal("until it isn't allowed anymore", library.InTheWay().Count, 1);
        plug([]);
        equal("nothing is in the way without one", library.InTheWay().Count, 0);
    });

    static Entry Made(Library library, string name, string version, int program, int build, int source, DateTimeOffset used, string tools = "")
    {
        Entry entry = library.Add(Recipe.Parse($$"""{"recipe":1,"name":"{{name}}","source":"https://example.com/a/{{name.ToLowerInvariant()}}","builds":{"any":{"tools":{ {{tools}} },"steps":["x"],"start":"{{name}}.exe"} } }"""));
        Put(Path.Combine(entry.Folder.Fresh, name + ".exe"), new string('p', program));
        Files.Write(Path.Combine(entry.Folder.Fresh, ProgramFolder.Record), Json.Text(new Built { Name = name, Version = version, Start = name + ".exe", Recipe = Builder.Print(entry.Recipe), Files = Files.Fingerprints(entry.Folder.Fresh) }));
        library.Swap(library.Find(entry.Id)!);
        Put(Path.Combine(entry.Folder.Build, "a.obj"), new string('b', build));
        Put(Path.Combine(entry.Folder.Git, "pack"), new string('s', source));
        Put(entry.Folder.Log, "built");
        File.SetLastWriteTimeUtc(entry.Folder.Log, used.UtcDateTime);
        return library.Find(entry.Id)!;
    }

    public static void Space(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Library library = new(new Home(temp), "windows-x64", new Pretend(), new Pretend());
        Exported.Tools(library.Home, "ninja", "godot", "godot-templates");
        Entry old = Made(library, "Old", "v1", 1000, 30_000, 500, now.AddDays(-100)), mid = Made(library, "Mid", "v1", 1000, 20_000, 500, now.AddDays(-61), "\"godot\":\"4.8\""), young = Made(library, "Young", "v1", 1000, 10_000, 500, now.AddDays(-1), "\"godot\":\"4.8\",\"ninja\":\"any\"");
        Usage usage = Storage.Measure(library);
        equal("build files and source, apart", (usage.OfBuilds, usage.OfSource), (60_000L, 1500L));
        equal("all of it is what's in the folder", usage.All, Files.Size(library.Home.Programs) + usage.OfTools);
        string By(string tool) => usage.Tools.First(t => t.Folder == tool) is var t ? $"{t.Name} {t.Version}: {string.Join(' ', t.UsedBy)}" : "";
        equal("who uses a tool", (By("godot-4.8"), By("ninja-1.13.2"), By("godot-4.3")), ("Godot 4.8: Mid Young", "Ninja 1.13.2: Young", "Godot 4.3: "));
        equal("two names that begin alike", By("godot-templates-4.8"), "Godot's export templates 4.8: ");
        equal("unused for long, the longest first", string.Join(' ', Storage.Idle(usage, now).Select(p => p.Entry.Id)), "old mid");
        library.RemoveTools(["godot-4.3"]);
        equal("one tool goes, the others stay", (Directory.Exists(Path.Combine(library.Home.Tools, "godot-4.3")), Directory.Exists(Path.Combine(library.Home.Tools, "godot-4.4.1"))), (false, true));
        refused("only a tool can be removed like that", () => library.RemoveTools([".."]));
        refused("nothing somewhere else", () => library.RemoveTools([Path.Combine("..", "programs")]));

        // The limit
        List<string> log = [];
        long all = Storage.Measure(library).All;
        equal("nothing goes while there's room", (Storage.Fit(library, all, log.Add), log.Count), (0L, 0));
        equal("no limit, nothing to do", (Storage.Fit(library, 0, log.Add), log.Count), (0L, 0));
        Storage.Fit(library, all - 35_000, log.Add);
        equal("only as much as needed, the ones unused the longest first", string.Join(' ', library.Programs().Select(p => $"{p.Id}:{Library.Building(p.Folder)}")), "mid:0 old:0 young:10000");
        equal("source and programs stay", (Storage.Measure(library).OfSource, File.Exists(Path.Combine(old.Folder.App, "Old.exe"))), (1500L, true));
        long over = Storage.Fit(library, 1, log.Add);
        equal("what's still too much is said, and nothing else goes", (over, library.Programs().Count(p => p.Installed != null)), (Storage.Measure(library).All - 1, 3));
        Put(Path.Combine(young.Folder.Build, "a.obj"), "again");
        library.ClearBuilds([young]);
        equal("one program's build files", (Directory.Exists(young.Folder.Work), Files.Size(young.Folder.Git)), (false, 500L));
        equal("the limit is remembered", (library.Limit(20), library.Settings.SpaceLimit), (0L, 20));

        // Almost full
        Func<string, long> real = Storage.Room;
        long left = 3L << 30;
        Storage.Room = _ => left;
        try
        {
            equal("a full drive is said once a week", (Storage.Say(library.Home, now), Storage.Say(library.Home, now.AddDays(6)), Storage.Say(library.Home, now.AddDays(8))), (true, false, true));
            left = 80L << 30;
            equal("not with room", (Storage.Short(library.Home), Storage.Say(library.Home, now.AddDays(20))), ((long?)null, false));
            left = 1L << 30;
            equal("and right away the next time", Storage.Say(library.Home, now.AddDays(21)), true);
        }
        finally { Storage.Room = real; }
    }

    public static void Leaving(Action<string, object?, object?> equal, string temp)
    {
        IReadOnlyList<(string, string)> real = Backups.Homes;
        string roaming = Path.Combine(temp, "Roaming");
        Backups.Homes = [("{appdata}", roaming)];
        try
        {
            Library library = new(new Home(Path.Combine(temp, "home")), "windows-x64", new Pretend(), new Pretend());
            Entry Fresh()
            {
                Entry made = Made(library, "Paint", "v1", 10, 10, 10, DateTimeOffset.UtcNow);
                Put(Path.Combine(roaming, "Paint", "settings.ini"), "volume=5");
                Put(Path.Combine(made.Folder.App, "tree.png"), "mine");
                Put(Path.Combine(made.Folder.Own, "icon-abc.ico"), "icon");
                library.SaveSettings(made);
                return library.Change(made, c => c with { Icon = "abc", Arguments = "--small", Version = "v1", Failed = "v2", Latest = "v2" });
            }
            bool There(string path) => Path.Exists(Path.Combine(temp, path));

            Entry paint = Fresh();
            string? left = library.Remove(paint);
            equal("without asking, everything but the user's own goes", (left, There("Roaming/Paint/settings.ini"), string.Join(' ', Files.List(paint.Folder.Root).Select(f => f.Replace('\\', '/')))), (paint.Folder.App, true, "app/tree.png"));
            equal("what's left is known", string.Join(' ', library.Remaining().Select(r => r.Name)), "paint");
            library.Forget(library.Remaining()[0]);
            equal("and can go, too", (library.Remaining().Count, Directory.Exists(paint.Folder.Root)), (0, false));

            paint = Fresh();
            left = library.Remove(paint, new() { Choices = false, Own = true });
            equal("the user's files, if they want that", (left, Directory.Exists(paint.Folder.App)), ((string?)null, false));
            equal("the choices stay", (library.Programs().Count, library.Remaining().Single().Name, library.KeptFor(paint.Recipe)?.Choices.Arguments), (0, "Paint", "--small"));
            equal("but not for another project of that name", library.KeptFor(paint.Recipe with { Source = "https://example.com/b/paint" }), null);
            paint = library.Add(paint.Recipe);
            equal("and are back with the program", (paint.Choices.Icon, paint.Choices.Arguments, File.Exists(Path.Combine(paint.Folder.Own, "icon-abc.ico")), File.Exists(paint.Folder.Kept)), ("abc", "--small", true, false));
            equal("without what's out of date", (paint.Choices.Failed, paint.Choices.Latest), ((string?)null, (string?)null));
            library.Remove(paint);

            paint = Fresh();
            library.Remove(paint, new() { Settings = true, Own = true });
            equal("its settings, if they want that", (There("Roaming/Paint"), There("Roaming"), Directory.Exists(paint.Folder.Root)), (false, true, false));

            paint = Fresh();
            library.Remove(paint, new() { Build = false, Saved = false, Choices = false });
            equal("or almost nothing", string.Join(' ', Files.List(paint.Folder.Root).Select(f => f.Replace('\\', '/')).Select(f => f.StartsWith("backups/", StringComparison.Ordinal) ? "backup" : f).Order(StringComparer.Ordinal)), "app/tree.png backup given/git/pack kept.json own/icon-abc.ico work/build/a.obj");
            library.DropKept();
            equal("when SourceBK goes, only the user's files stay", string.Join(' ', Files.List(library.Home.Programs).Select(f => f.Replace('\\', '/'))), "paint/app/tree.png");
        }
        finally { Backups.Homes = real; }
    }
}
