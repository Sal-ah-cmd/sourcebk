using System.IO.Compression;
using SourceBK;

/// <summary>A program that comes from another address, one on another drive, a library that goes to another PC, and the user's own categories.</summary>
static class Moves
{
    const string? No = null;

    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    static Recipe Made(string name, string source, string more = "") =>
        Recipe.Parse($$$"""{"recipe":1,"name":"{{{name}}}","source":"{{{source}}}",{{{more}}}"builds":{"windows-x64":{"tools":{"godot":"4.8"},"steps":["godot --export-release {out}/{{{name.ToLowerInvariant()}}}.exe"],"start":"{{{name.ToLowerInvariant()}}}.exe"} } }""");

    static (Library Library, Pretend Project) Start(string home)
    {
        Pretend project = new() { Tags = ["v1.0"], Holds = true };
        Exported.Tools(new(home), "godot");
        return (new(new Home(home), "windows-x64", new Exported(project), project), project);
    }

    static Entry Build(Library library, string id, string version)
    {
        (Entry entry, _) = library.Look(library.Find(id)!);
        library.Build(entry, version, false, _ => { }, null, default);
        return library.Find(id)!;
    }

    public static void Pointed(Action<string, object?, object?> equal, string temp)
    {
        (Library library, Pretend project) = Start(temp);
        const string old = "https://example.com/first/demo", next = "https://example.com/second/demo", third = "https://example.com/third/demo";
        library.Add(Made("Demo", old, "\"category\":[\"Games\"],"));
        library.Change(library.Find("demo")!, c => c with { Origin = "1", Keeper = "first", Arguments = "--fast", Betas = true, Tags = ["mine"], Desktop = true });
        Entry entry = Build(library, "demo", "v1.0");
        project.Tags.Add("v1.1");
        entry = Build(library, "demo", "v1.1");
        equal("a build knows where it's from", (entry.Installed!.Source, entry.Previous!.Source), (old, old));

        // A copy of the project that had the same versions, and one more
        project.Tags = ["v1.0", "v1.1", "v1.2"];
        equal("not to the same address", Said(() => library.Point(library.Find("demo")!, Made("Demo", old), null)), Lang.Pointing.Same);
        entry = library.Point(entry, Made("Demo2", next), new() { Id = "2", Keeper = "second" });
        equal("what the user picked stays", (entry.Id, entry.Recipe.Name, entry.Recipe.Source, entry.Choices.Arguments, entry.Choices.Betas, entry.Choices.Desktop == true, entry.Tags[0], entry.Category[0]), ("demo", "Demo", next, "--fast", true, true, "mine", "Games"));
        equal("what's known about the project doesn't", (entry.Choices.Origin, entry.Choices.Keeper, entry.Choices.Latest, entry.Choices.Seen.Count, entry.Choices.Ids.Count), ("2", "second", No, 0, 0));
        equal("the version in use does", (entry.Installed!.Version, Library.Have(entry), Library.PointedFrom(entry)), ("v1.1", No, old));
        (entry, List<string> releases) = library.Look(entry);
        equal("everything from there is new", (Library.Newer(entry), library.Due(entry, releases, true)), ("v1.2", "v1.2"));
        int built = project.Asked;
        equal("the same number from there is another version", (library.Build(entry, "v1.1", false, _ => { }, null, default), project.Asked > built, library.Find("demo")!.Installed!.Source), (Outcome.Installed, true, next));
        entry = library.Find("demo")!;
        equal("the one from before can be gone back to", (entry.Previous!.Version, entry.Previous.Source, Library.Had(entry)), ("v1.1", old, No));

        // And back, in one go
        string to = library.GoBack(ref entry);
        equal("going back leads to the old address, too", (to, entry.Installed!.Source, entry.Recipe.Source, entry.Choices.Origin, Library.PointedFrom(entry)), ("v1.1", old, old, "1", next));
        equal("there's nothing to build then", library.Build(entry, to, false, _ => { }, null, default), Outcome.UpToDate);
        (entry, string? build) = library.PointBack(entry);
        equal("and that can be undone", (build, entry.Installed!.Source, entry.Recipe.Source), (No, next, next));

        // One that nothing was built from
        entry = library.Point(entry, Made("Demo", third), null);
        equal("a third one", Library.PointedFrom(entry), next);
        entry = library.Point(entry, Made("Demo", old), null);
        equal("a way back that leads nowhere isn't kept", Library.PointedFrom(entry), next);
        (entry, build) = library.PointBack(entry);
        equal("back to the one in use", (build, entry.Recipe.Source, entry.Installed!.Source, Library.PointedFrom(entry)), (No, next, next, No));
        equal("no way back without one", Said(() => library.PointBack(library.Find("demo")!)), Lang.Pointing.Never("Demo"));

        // Builds from before this was written down
        string record = Path.Combine(entry.Folder.App, ProgramFolder.Record);
        File.WriteAllText(record, File.ReadAllText(record).Replace($"\"source\": \"{next}\",", ""));
        equal("an older record", (library.Find("demo")!.Installed!.Source, Library.Have(library.Find("demo")!)), (No, "v1.1"));
        entry = library.Point(library.Find("demo")!, Made("Demo", third), null);
        equal("gets it when it matters", (entry.Installed!.Source, Library.Have(entry)), (next, No));
        equal("a waiting one from before isn't taken", Directory.Exists(entry.Folder.Work) || entry.Waiting != null, false);
    }

    public static void Drives(Action<string, object?, object?> equal, string temp)
    {
        Func<IReadOnlyList<Drive>> real = Moving.Known;
        string here = Path.Combine(temp, "c"), there = Path.Combine(temp, "d"), other = Path.Combine(temp, "e");
        foreach (string drive in new[] { here, there, other }) Directory.CreateDirectory(drive);
        List<Drive> known = [new(here, "", 1L << 40), new(there, "Games", 1L << 40)];
        Moving.Known = () => known;
        try { Work(); }
        finally { Moving.Known = real; }

        void Work()
        {
            (Library library, Pretend project) = Start(Path.Combine(here, "SourceBK"));
            library.Add(Made("Demo", "https://example.com/a/demo"));
            Entry entry = Build(library, "demo", "v1.0");
            project.Tags.Add("v1.1");
            entry = Build(library, "demo", "v1.1");
            Put(Path.Combine(entry.Folder.App, "saves", "one.txt"), "a save");
            string outside = Path.Combine(temp, "outside");
            Put(Path.Combine(outside, "x.txt"), "x");
            if (!OperatingSystem.IsWindows()) Directory.CreateSymbolicLink(Path.Combine(entry.Folder.App, "linked"), outside);
            equal("offers the other drives", string.Join('|', Moving.For(entry.Folder, library.Home).Select(d => d.Root)), OperatingSystem.IsWindows() ? "" : there);
            List<Progress> said = [];
            long before = Files.Size(entry.Folder.App);
            equal("moves", library.Move(entry, there, said.Add, default), null);
            entry = library.Find("demo")!;
            string far = Path.Combine(there, Moving.Name, "demo");
            equal("the program is there now", (entry.Folder.Far, entry.Folder.App, entry.Exe, entry.Installed?.Version, entry.Previous?.Version), (far, Path.Combine(far, "app"), Path.Combine(far, "app", "demo.exe"), "v1.1", "v1.0"));
            equal("with all that's in it", (File.ReadAllText(Path.Combine(entry.Folder.App, "saves", "one.txt")), Files.Size(entry.Folder.App)), ("a save", before));
            if (!OperatingSystem.IsWindows()) equal("links lead where they did", new DirectoryInfo(Path.Combine(entry.Folder.App, "linked")).ResolveLinkTarget(false)?.FullName, outside);
            equal("and gone from here", string.Join('|', Directory.GetFileSystemEntries(entry.Folder.Root).Select(Path.GetFileName).Order(StringComparer.Ordinal)), "choices.json|elsewhere.txt|log.txt|log.txt.old|recipe.json|times.json");
            equal("it says how far it is", (said[^1].Percent == 100, said.Count > 1), (true, true));
            equal("its size counts", library.Space(entry) > before, true);

            project.Tags.Add("v1.2");
            entry = Build(library, "demo", "v1.2");
            equal("updates go there", (entry.Installed!.Version, Directory.Exists(Path.Combine(entry.Folder.Root, "app")), Directory.Exists(entry.Folder.Work)), ("v1.2", false, true));
            equal("the user's files come along", File.Exists(Path.Combine(entry.Folder.App, "saves", "one.txt")), true);

            // The drive is taken out
            Directory.Move(there, there + " out");
            known.RemoveAt(1);
            entry = library.Find("demo")!;
            string away = Lang.Moving.Away("Demo", far);
            equal("without the drive", (entry.Folder.Away, entry.Installed?.Version, Shelf.Of(entry), Said(() => library.Open(entry)), Said(() => Build(library, "demo", "v1.2"))), (true, No, Status.NeedsYou, away, away));
            equal("nothing is built for it", library.Due(entry, project.Tags, true), null);
            equal("it can't be moved or pointed then", (Said(() => library.Move(entry, null, _ => { }, default)), Said(() => library.Point(entry, Made("Demo", "https://example.com/b/demo"), null))), (away, away));
            equal("it isn't found by itself", library.Seek(entry), false);
            Directory.Move(there + " out", Path.Combine(other, "x")); // The same drive with another letter.
            foreach (string folder in Directory.GetDirectories(Path.Combine(other, "x"))) Directory.Move(folder, Path.Combine(other, Path.GetFileName(folder)));
            known.Add(new(other, "Games", 1L << 40));
            equal("but under another letter", (library.Seek(entry), library.Find("demo")!.Installed?.Version, library.Find("demo")!.Folder.Far), (true, "v1.2", Path.Combine(other, Moving.Name, "demo")));

            entry = library.Find("demo")!;
            equal("back home", (library.Move(entry, null, _ => { }, default), library.Find("demo")!.Folder.Far, library.Find("demo")!.Installed?.Version, Directory.Exists(Path.Combine(other, Moving.Name))), (No, No, "v1.2", false));

            // Cut off in the middle
            using (CancellationTokenSource stop = new())
            {
                bool stopped = false;
                try { library.Move(library.Find("demo")!, other, _ => stop.Cancel(), stop.Token); } catch (OperationCanceledException) { stopped = true; }
                entry = library.Find("demo")!;
                equal("stopped, it stays where it was", (stopped, entry.Folder.Far, entry.Installed?.Version, Directory.Exists(Path.Combine(other, Moving.Name)), File.Exists(entry.Folder.Left)), (true, No, "v1.2", false, false));
            }
            string left = Path.Combine(other, Moving.Name, "demo");
            Put(Path.Combine(left, "app", "half.exe"), "x");
            File.WriteAllText(entry.Folder.Left, left);
            Build(library, "demo", "v1.1");
            equal("what a power cut left goes with the next build", (Directory.Exists(left), File.Exists(entry.Folder.Left)), (false, false));
            string mine = Path.Combine(other, "my work");
            Put(Path.Combine(mine, "a.txt"), "x");
            File.WriteAllText(entry.Folder.Left, mine);
            Build(library, "demo", "v1.2");
            equal("but never another folder", File.Exists(Path.Combine(mine, "a.txt")), true);
            File.WriteAllText(Path.Combine(entry.Folder.Root, "elsewhere.txt"), mine);
            equal("nor is one taken for the program", library.Find("demo")!.Folder.Far, null);
            File.Delete(Path.Combine(entry.Folder.Root, "elsewhere.txt"));

            // Given up, and removed
            library.Move(library.Find("demo")!, other, _ => { }, default);
            Files.Delete(Path.Combine(other, Moving.Name));
            entry = library.Return(library.Find("demo")!);
            equal("built here again", (entry.Folder.Far, entry.Installed?.Version, Build(library, "demo", "v1.2").Folder.App), (No, No, Path.Combine(entry.Folder.Root, "app")));
            library.Move(library.Find("demo")!, other, _ => { }, default);
            library.Remove(library.Find("demo")!, new());
            equal("removing it leaves nothing there", (Directory.Exists(Path.Combine(other, Moving.Name)), Directory.Exists(entry.Folder.Root)), (false, false));
            library.Add(Made("Demo", "https://example.com/a/demo"));
            Build(library, "demo", "v1.2");
            library.Move(library.Find("demo")!, other, _ => { }, default);
            Directory.Move(Path.Combine(other, Moving.Name), Path.Combine(other, "out"));
            library.Remove(library.Find("demo")!, new());
            equal("it can be removed without its drive", (library.Find("demo") == null, Directory.Exists(entry.Folder.Root)), (true, false));
            Files.Delete(Path.Combine(other, "out"));
            library.Add(Made("Demo", "https://example.com/a/demo"));
            Build(library, "demo", "v1.2");
            library.Move(library.Find("demo")!, other, _ => { }, default);
            Put(Path.Combine(library.Find("demo")!.Folder.App, "my file.txt"), "mine");
            library.Remove(library.Find("demo")!, new());
            equal("files of the user's stay", File.Exists(Path.Combine(other, Moving.Name, "demo", "app", "my file.txt")), true);
            equal("and are found again", (library.Remaining().Count, library.Remaining().FirstOrDefault()?.Bytes >= 4), (1, true));
            library.Add(Made("Demo", "https://example.com/a/demo"));
            equal("also by the next install", File.Exists(Path.Combine(Build(library, "demo", "v1.2").Folder.App, "my file.txt")), true);
        }
    }

    public static void Taken(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        IReadOnlyList<(string, string)> real = Backups.Homes;
        string roaming = Path.Combine(temp, "one", "Roaming"), second = Path.Combine(temp, "two", "Roaming");
        Backups.Homes = [("{appdata}", roaming)];
        try { Work(); }
        finally { Backups.Homes = real; }

        void Work()
        {
            (Library library, Pretend project) = Start(Path.Combine(temp, "one", "home"));
            library.Settings = library.Settings with { WaitDays = 5, Drives = new() { ["{x}"] = "Stick" }, KeyFile = "C:\\key", Notify = false };
            library.Add(Made("Demo", "https://example.com/a/demo", "\"category\":[\"Games\"],"));
            library.Add(Made("Other", "https://example.com/a/other"));
            Put(Path.Combine(temp, "my project", "x"), "x");
            library.Add(Recipe.Parse($$$"""{"recipe":1,"name":"Mine","source":"{{{Address.For(Path.Combine(temp, "my project"))}}}","builds":{"any":{"steps":["x"],"start":"x"} } }""", true));
            library.Change(library.Find("demo")!, c => c with { Arguments = "--fast", StartIn = "C:\\Users\\me", Scripts = "npm rebuild a", Trust = "v1.0", Tags = ["pixel art"], Auto = false, Origin = "77", Keeper = "a" });
            library.Change(library.Find("other")!, c => c with { SettingsAt = "C:\\Users\\me\\x" });
            Build(library, "demo", "v1.0");
            Put(Path.Combine(roaming, "Demo", "settings.ini"), "volume=5");
            Put(Path.Combine(roaming, "Demo", "brushes", "a.txt"), "soft");
            Put(Path.Combine(roaming, "Demo", "run.bat"), "echo");
            string file = Path.Combine(temp, "library.sourcebk");
            equal("saves what another PC can build", Taking.Save(library, file, true, _ => { }, default), 2);
            equal("a folder of this PC stays", Taking.Stays(library.Find("mine")!) != null, true);
            string note;
            using (ZipArchive zip = ZipFile.OpenRead(file))
            using (StreamReader reader = new(zip.GetEntry("library.json")!.Open())) note = reader.ReadToEnd();
            equal("nothing that's only for this PC is in it", new[] { "C:\\\\", "npm rebuild", "Stick", "trust", "scripts", temp }.Where(w => note.Contains(w, StringComparison.Ordinal)).FirstOrDefault(), null);

            (Library pc, _) = Start(Path.Combine(temp, "two", "home"));
            Backups.Homes = [("{appdata}", second)];
            (Taken taken, List<string> left) = Taking.Read(file, "windows-x64");
            equal("reads it", (taken.Programs.Count, left.Count, taken.Programs[0].Recipe.Name, taken.Programs[0].Version, taken.Programs[0].Settings != null), (2, 0, "Demo", "v1.0", true));
            equal("reading changes nothing", pc.Programs().Count, 0);
            Brought brought = Taking.Bring(pc, file, taken, ["demo", "other"], true, true);
            Entry entry = pc.Find("demo")!;
            equal("they're here", (string.Join('|', brought.Added.Select(e => e.Id)), brought.Problems.Count, entry.Installed?.Version), ("demo|other", 0, No));
            equal("as the user had them", (entry.Choices.Arguments, entry.Tags[0], entry.Choices.Auto == true, entry.Choices.Origin, entry.Recipe.Source), ("--fast", "pixel art", false, "77", "https://example.com/a/demo"));
            equal("but nothing is allowed yet", (entry.Choices.Scripts, entry.Choices.Trust, entry.Choices.StartIn, pc.Find("other")!.Choices.SettingsAt), (No, No, No, No));
            equal("SourceBK's own settings", (pc.Settings.WaitDays, pc.Settings.Notify, pc.Settings.Drives.Count, pc.Settings.KeyFile), (5, false, 0, No));
            equal("the program's wait", (entry.Choices.Bring != null, Directory.Exists(Path.Combine(second, "Demo")), Backups.List(entry.Folder)[0].About.Why), (true, false, Saved.OtherPc));
            entry = Build(pc, "demo", "v1.0");
            equal("until it's built", (File.ReadAllText(Path.Combine(second, "Demo", "settings.ini")), File.ReadAllText(Path.Combine(second, "Demo", "brushes", "a.txt")), entry.Choices.Bring), ("volume=5", "soft", No));
            equal("without what Windows would start", File.Exists(Path.Combine(second, "Demo", "run.bat")), false);
            equal("once is enough", Taking.Bring(pc, file, taken, ["demo", "other"], true, true).Added.Count, 0);

            // A PC with settings of its own
            (Library own, _) = Start(Path.Combine(temp, "three", "home"));
            Backups.Homes = [("{appdata}", Path.Combine(temp, "three", "Roaming"))];
            Put(Path.Combine(temp, "three", "Roaming", "Demo", "settings.ini"), "volume=1");
            Taking.Bring(own, file, taken, ["demo"], true, false);
            entry = Build(own, "demo", "v1.0");
            equal("settings that are there already stay", (File.ReadAllText(Path.Combine(temp, "three", "Roaming", "Demo", "settings.ini")), entry.Choices.Bring, Backups.List(entry.Folder).Any(b => b.About.Why == Saved.OtherPc)), ("volume=1", No, true));
            equal("and nothing else was set", own.Settings.WaitDays, new Settings().WaitDays);

            Bad(file, entry, own);
        }

        // Files that someone else made
        void Bad(string file, Entry entry, Library library)
        {
            byte[] Zip(params (string Name, string Text)[] files)
            {
                using MemoryStream all = new();
                using (ZipArchive zip = new(all, ZipArchiveMode.Create, true))
                    foreach ((string name, string text) in files) { using StreamWriter to = new(zip.CreateEntry(name).Open()); to.Write(text); }
                return all.ToArray();
            }
            string Note(params string[] places) => Json.Text(new Saved { Version = "1", Places = [.. places] });
            string bad = Path.Combine(temp, "bad.sourcebk");
            string Read() => Said(() => Taking.Read(bad, "windows-x64"));
            File.WriteAllText(bad, "not a zip");
            equal("something else", Read().StartsWith(Lang.Taking.CouldntRead(""), StringComparison.Ordinal), true);
            File.WriteAllBytes(bad, Zip(("x.txt", "x")));
            equal("another zip", Read(), Lang.Taking.NotOne);
            File.WriteAllBytes(bad, Zip(("library.json", "{\"format\":9}")));
            equal("from a newer SourceBK", Read(), Lang.Taking.Newer);
            string folder = Address.For(temp);
            File.WriteAllBytes(bad, Zip(("library.json", """
                {"format":1,"programs":[
                {"recipe":{"recipe":1,"name":"Local","source":"FOLDER","builds":{"any":{"steps":["x"],"start":"x"} } },"choices":{}},
                {"recipe":{"recipe":1,"name":"Out","source":"https://example.com/a/b","builds":{"any":{"steps":["x"],"start":"../../x"} } },"choices":{}},
                {"recipe":{"recipe":1,"name":"Fine","source":"https://example.com/a/fine","builds":{"any":{"steps":["x"],"start":"x"} } },"choices":{"scripts":"npm rebuild evil","approved":"x","trust":"v1","startIn":"C:\\Windows","settingsAt":"C:\\","arguments":"a\nb","shapes":["y"],"install":"try","bring":"../../x"},"settings":"../../x"}]}
                """.Replace("FOLDER", folder))));
            (Taken taken, List<string> left) = Taking.Read(bad, "windows-x64");
            Choices c = taken.Programs[0].Choices;
            equal("what can't be is left out", (taken.Programs.Count, left.Count, taken.Programs[0].Recipe.Name), (1, 2, "Fine"));
            equal("and so is what nobody allowed", (c.Scripts, c.Approved, c.Trust, c.StartIn, c.SettingsAt, c.Arguments, c.Shapes.Count, c.Install, c.Bring, taken.Programs[0].Settings), (No, No, No, No, No, No, 0, No, No, No));

            string[] never = ["{appdata}", "{appdata}/", "{appdata}/Microsoft/Demo", "{appdata}/Microsoft/Windows/Start Menu/Programs/Startup", "{appdata}/../Demo", "C:/Windows/Demo", "/etc/demo", "{appdata}/Someone Else", "{user}/Demo", "{home}/Demo", "{appdata}/a/b/Demo"];
            foreach (string place in never) equal($"settings never go to {place}", Backups.Import(entry, Zip(("backup.json", Note(place)), ("0/a.txt", "x"))), null);
            string? name = Backups.Import(entry, Zip(("backup.json", Note("{appdata}/Demo")), ("0/a.txt", "x"), ("0/../b.txt", "x"), ("0/x.exe", "x"), ("0/x.lnk", "x"), ("1/c.txt", "x"), ("app/d.txt", "x"), ("0/a:b", "x"), ("0/run.cmd.", "x"), ("0//e", "x"), ("0/dir\\f.txt", "x")));
            using (ZipArchive zip = ZipFile.OpenRead(Path.Combine(entry.Folder.Backups, name + ".zip"))) equal("only plain files are taken", string.Join('|', zip.Entries.Select(e => e.FullName)), "0/a.txt|backup.json");
            refused("the same file twice", () => Backups.Import(entry, Zip(("backup.json", Note("{appdata}/Demo")), ("0/a.txt", "x"), ("0/a.txt", "y"))));
            refused("settings without a note", () => Backups.Import(entry, Zip(("0/a.txt", "x"))));
        }
    }

    /// <summary>A library that a newer SourceBK has worked with.</summary>
    public static void Newer(Action<string, object?, object?> equal, string temp)
    {
        (Library library, _) = Start(temp);
        library.Settings = library.Settings with { WaitDays = 5 };
        library.Add(Made("Demo", "https://example.com/a/demo"));
        ProgramFolder f = Build(library, "demo", "v1.0").Folder;
        equal("one's own library", library.FromNewer(), false);
        foreach (string file in new[] { library.Home.Settings, f.Choices, f.Recipe, Path.Combine(f.App, ProgramFolder.Record) })
        {
            string was = File.ReadAllText(file), next = was.Replace("\"format\": 1,", "\"format\": 2, \"checkHours\": \"often\", \"options\": 7,").Replace("\"recipe\": 1,", "\"recipe\": 2,");
            File.WriteAllText(file, next);
            equal($"a newer {Path.GetFileName(file)} is noticed", (next != was, library.FromNewer()), (true, true));
            if (file == library.Home.Settings) equal("and never written over", (Said(() => library.Settings = new()), File.ReadAllText(file) == next), (Lang.Common.TooNew, true));
            if (file == f.Choices) equal("nor are choices", (Said(() => library.Change(new(f, new(), new(), null, null, null, null), c => c)).Length > 0, File.ReadAllText(file) == next), (true, true));
            File.WriteAllText(file, was);
        }
        equal("it's the user's own again", (library.FromNewer(), library.Settings.WaitDays, library.Find("demo")?.Installed?.Version), (false, 5, "v1.0"));
        equal("something that isn't readable is only that", (Json.FromNewer("{ nothing"), Json.FromNewer("[2]"), Json.FromNewer("{\"format\":\"2\"}")), (false, false, false));
    }

    /// <summary>How long a build takes, and what's said about it before and meanwhile.</summary>
    public static void Paced(Action<string, object?, object?> equal, string temp)
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        Pace Go(Course? before) => new(before, () => now);
        void Wait(double seconds) => now = now.AddSeconds(seconds);
        Pace first = Go(null);
        first.Take(new("Downloading Demo 1.0"));
        Wait(20);
        first.Take(new("Checking"));
        Wait(0.2);
        first.Take(new("Building Demo 1.0", "Step 1 of 2") { Step = "Step 1 of 2" });
        Wait(100);
        first.Take(new("Building Demo 1.0", "5 of 10 pieces", 50) { Step = "Step 2 of 2" });
        equal("the first time, nothing is guessed", first.Left, null);
        Wait(300);
        string Told(Pace pace) => string.Join('|', pace.Parts.Select(p => $"{p.Name} {p.Took.TotalSeconds:0}{(p.Now ? " now" : "")}"));
        equal("each part has its time", Told(first), "Downloading Demo 1.0 20|Building Demo 1.0, step 1 of 2 100|Building Demo 1.0, step 2 of 2 300 now");
        Course course = first.Course(true);
        equal("and is written down without its numbers", (string.Join('|', course.Stages.Select(s => $"{s.Name} {s.Seconds}")), course.Total.TotalSeconds), ("Downloading Demo # 20|Building Demo #, step 1 of 2 100|Building Demo #, step 2 of 2 300", 420.0));

        double Left(Pace pace) => Math.Round(pace.Left!.Value.TotalSeconds);
        Course last = new() { Stages = [new() { Name = "Get #", Seconds = 20 }, new() { Name = "Build #", Seconds = 200 }, new() { Name = "Test", Seconds = 10 }] };
        Pace second = Go(last);
        second.Take(new("Preparing something new"));
        equal("something that wasn't there before", Left(second), 230.0);
        second.Take(new("Get 2.0"));
        Wait(5);
        equal("then what's left of it all", Left(second), 225.0);
        second.Take(new("Build 2.0", "", 0));
        Wait(50);
        equal("in the middle", Left(second), 160.0);
        second.Take(new("Build 2.0", "", 20));
        equal("some of it done, both count", Left(second), Math.Round((200.0 + 150) / 2 + 10));
        Wait(50);
        second.Take(new("Build 2.0", "", 80));
        equal("most of it done, only this build does", Left(second), 35.0);
        second.Take(new("Test"));
        Wait(60);
        equal("never less than nothing", Left(second), 0.0);

        // With a real library
        (Library library, _) = Start(temp);
        Recipe recipe = Made("Demo", "https://example.com/a/demo"), takes = recipe with { Builds = recipe.Builds.ToDictionary(b => b.Key, b => b.Value with { Takes = new() { Minutes = [3, 8], Megabytes = 500 } }) };
        equal("how long it takes is no other way of building", Builder.Print(takes), Builder.Print(recipe));
        Expected before = Expected.Of(library, takes);
        equal("before the first time", (before.Least?.TotalMinutes, before.Most?.TotalMinutes, before.Mine, before.Build, before.Tools), ((double?)3, (double?)8, false, 500L << 20, 0L));
        equal("nothing is made up", Expected.Of(library, recipe).Least, null);
        library.Add(takes);
        Entry entry = Build(library, "demo", "v1.0");
        equal("after that, from this PC", (File.Exists(entry.Folder.Times), Expected.Of(library, takes, entry).Mine, library.Pace == null), (true, true, true));
    }

    /// <summary>Command line tools, and what has nothing to start.</summary>
    public static void Kind(Action<string, object?, object?> equal, string temp)
    {
        (Library library, _) = Start(temp);
        library.Add(Made("Demo", "https://example.com/a/demo"));
        Entry entry = Build(library, "demo", "v1.0");
        equal("a program", (entry.Kind, entry.Installed!.Kind), (Kinds.App, (string?)null));
        library.Be(entry, Kinds.Command);
        equal("the user knows better", (library.Find("demo")!.Kind, library.Find("demo")!.Choices.Kind), (Kinds.Command, Kinds.Command));
        library.Be(entry, Kinds.App);
        equal("the same as SourceBK's idea is left to it", (library.Find("demo")!.Kind, library.Find("demo")!.Choices.Kind), (Kinds.App, (string?)null));
        equal("not just anything", Said(() => library.Be(entry, "banana")), Lang.Command.NoWord("banana"));

        // A build that only makes files
        Recipe files = Recipe.Parse("""{"recipe":1,"name":"Parts","kind":"files","source":"https://example.com/a/parts","builds":{"windows-x64":{"tools":{"godot":"4.8"},"steps":["godot --export-release {out}/part.txt"]}}}""");
        library.Add(files);
        Entry parts = Build(library, "parts", "v1.0");
        equal("only files are fine if that's what it is", (parts.Kind, parts.Exe, File.Exists(Path.Combine(parts.Folder.App, "part.txt")), Shelf.Of(parts)), (Kinds.Files, (string?)null, true, Status.UpToDate));
        equal("and it has no commands", library.Commands(parts).Count, 0);

        // What it turned out to be is written down with the build, and the user's word still counts more.
        string record = Path.Combine(entry.Folder.App, ProgramFolder.Record);
        File.WriteAllText(record, File.ReadAllText(record).Replace("\"start\":", "\"kind\": \"command line\", \"start\":"));
        equal("found out by building", (library.Find("demo")!.Kind, library.Be(entry, Kinds.App).Kind), (Kinds.Command, Kinds.App));
        if (!OperatingSystem.IsWindows()) return;
        equal("programs for terminals are known", (Finder.InConsole(Path.Combine(Environment.SystemDirectory, "hostname.exe")), Finder.InConsole(Path.Combine(Environment.SystemDirectory, "notepad.exe"))), (true, false));
    }

    public static void Sorted(Action<string, object?, object?> equal, string temp)
    {
        string Of(params (string File, string Text)[] files)
        {
            Dictionary<string, string> all = files.ToDictionary(f => f.File, f => f.Text);
            return string.Join('|', Categories.Of(new("https://example.com/a/b", "1.0", [.. all.Keys], f => all.GetValueOrDefault(f, ""))));
        }
        equal("a desktop file", Of(("data/x.desktop", "[Desktop Entry]\nName=X\nCategories=Graphics;2DGraphics;RasterGraphics;GTK;\n")), "Graphics and design");
        equal("3D before the rest", Of(("x.desktop.in", "Categories=Graphics;3DGraphics;Engineering;")), "3D|Graphics and design");
        equal("music", Of(("x.desktop", "Categories=AudioVideo;Audio;Sequencer;")), "Audio and music");
        equal("video", Of(("x.desktop", "Categories=AudioVideo;Video;")), "Video and animation");
        equal("a store's file", Of(("x.metainfo.xml", "<component><categories><category>Game</category><category>Education</category></categories></component>")), "Games|Education");
        equal("a Mac word in package.json", Of(("package.json", "{\"build\":{\"mac\":{\"category\":\"public.app-category.developer-tools\"}}}")), "Development");
        equal("nothing said", Of(("README.md", "Categories=Game;")), "");
        equal("an unknown word", Of(("x.desktop", "Categories=Qt;X-Something;")), "");

        (Library library, _) = Start(temp);
        library.Add(Made("One", "https://example.com/a/one", "\"category\":[\"Games\"],\"tags\":[\"fun\"],"));
        library.Add(Made("Two", "https://example.com/a/two"));
        Entry one = library.Find("one")!;
        equal("the project's own", (string.Join('|', one.Category), string.Join('|', one.Tags)), ("Games", "fun"));
        one = library.Sort(one, ["game development", " My   things ", "GAMES", "", "a,b"]);
        equal("the user's", string.Join('|', one.Category), "Game development|My things|Games");
        library.Tag(library.Find("two")!, ["Fun", "offline"]);
        equal("written like the others", string.Join('|', library.Find("two")!.Tags), "fun|offline");
        equal("all there are", (library.AllCategories().Contains("My things"), string.Join('|', library.AllTags())), (true, "fun|offline"));
        equal("found by them", Shelf.Arrange(library.Programs().Select(p => new Shelved(p, Shelf.Of(p), 0)), new() { Category = "My things" }, "", "").Sum(g => g.Programs.Count), 1);
        equal("another name for all", (library.Rename("fun", "nice", true), string.Join('|', library.AllTags())), (2, "nice|offline"));
        equal("two become one", (library.Rename("My things", "games", false), string.Join('|', library.Find("one")!.Category)), (1, "Game development|Games"));
        equal("not without a name", Said(() => library.Rename("nice", " ", true)), Lang.Shelf.BadName);
        library.Sort(library.Find("one")!, ["Games"]);
        equal("the same as the project's follows the project", library.Find("one")!.Choices.Category, null);
        library.Tag(library.Find("one")!, []);
        equal("none at all is a choice, too", (library.Find("one")!.Tags.Count, library.Find("one")!.Choices.Tags == null), (0, false));
        // Their order, their colors, and which ones show
        library.Sort(library.Find("one")!, ["3D", "Work", "Games"]);
        library.Sort(library.Find("two")!, ["Audio and music"]);
        string Groups() => string.Join('|', Shelf.Arrange(library.Programs().Select(p => new Shelved(p, Shelf.Of(p))), new(), "category", "name", library.Settings.Categories).Select(g => g.Title));
        equal("by name at first", Groups(), "3D|Audio and music");
        library.Show("Audio and music", l => l with { Color = "blue" });
        equal("a color changes no order", (string.Join('|', library.AllCategories().Take(4)), library.AllCategories()[^1]), ("Graphics and design|3D|Video and animation|Audio and music", "Work"));
        library.Shift("Audio and music", true);
        library.Shift("Audio and music", true);
        library.Shift("Graphics and design", true);
        equal("the user's order", (Groups(), string.Join('|', library.AllCategories().Take(3))), ("Audio and music|3D", "Graphics and design|Audio and music|3D"));
        library.Show("3D", l => l with { Hidden = true });
        equal("a hidden one makes way for the next", (Groups(), string.Join('|', Shelf.Categories(library.Programs().Select(p => new Shelved(p, Shelf.Of(p))), library.Settings.Categories).Select(c => c.Name))), ("Audio and music|Work", "Audio and music|Games|Work"));
        library.Rename("Audio and music", "Sound", false);
        equal("a new name keeps color and place", (Categories.Look(library.Settings.Categories, "Sound")?.Color, library.AllCategories().IndexOf("Sound"), Groups()), ("blue", 1, "Sound|Work"));
        library.ResetCategories();
        equal("all as at first", (Groups(), library.Settings.Categories.Count), ("3D|Sound", 0));
        library.Tag(library.Find("one")!, null);
        equal("and it can be taken back", string.Join('|', library.Find("one")!.Tags), "fun");
    }
}
