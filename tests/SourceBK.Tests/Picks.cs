using System.IO.Compression;
using SourceBK;

/// <summary>Picking a branch or a commit, two versions side by side, and the ways to install something.</summary>
static class Picks
{
    const string A = "0123456789012345678901234567890123456789", B = "8c5903ddf96717a94d1b4f227d1b968ad4f3fcb1", C = "c0ffee0000000000000000000000000000c0ffee";
    static readonly DateTimeOffset Then = new(2026, 12, 5, 9, 7, 0, TimeSpan.Zero);

    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    static string Have(string folder) => string.Join('|', Files.List(folder).Select(f => f.Replace('\\', '/')).Order(StringComparer.Ordinal));

    /// <summary>Links as the sites really write them.</summary>
    public static void Links(Action<string, object?, object?> equal)
    {
        foreach ((string link, string kind, string name) in new[]
        {
            ("https://github.com/a/b/tree/dev", "pages", "dev"), ("https://github.com/a/b/tree/feature/new-brush", "pages", "feature/new-brush"), ("github.com/a/b/tree/dev", "pages", "dev"),
            ("https://github.com/a/b/blob/dev/src/main.c", "pages", "dev/src/main.c"), ("https://github.com/a/b/commits/dev/", "pages", "dev"),
            ($"https://github.com/a/b/commit/{A}", "commit", A), ($"https://github.com/a/b/commit/{A}#diff-12", "commit", A), ($"https://github.com/a/b/pull/7/commits/{A}", "commit", A),
            ("https://github.com/a/b/releases/tag/v1.2", "release", "v1.2"), ("https://github.com/a/b/tree/fix%231", "pages", "fix#1"),
            ("https://gitlab.com/g/s/b/-/tree/dev?ref_type=heads", "pages", "dev"), ($"https://gitlab.com/g/s/b/-/commit/{A}", "commit", A), ("https://gitlab.com/g/b/-/tags/v2", "release", "v2"), ("https://gitlab.com/g/b/-/releases/v2", "release", "v2"),
            ("https://codeberg.org/a/b/src/branch/dev/x.c", "pages", "dev/x.c"), ($"https://codeberg.org/a/b/src/commit/{A}/x.c", "commit", A), ("https://codeberg.org/a/b/src/tag/v3", "release", "v3"), ($"https://codeberg.org/a/b/commit/{A}", "commit", A), ("https://codeberg.org/a/b/commits/branch/dev", "pages", "dev"),
        }) equal(link, Picking.In(link), (kind, name));
        foreach (string whole in new[] { "https://github.com/a/b", "https://github.com/a/b/", "https://github.com/a/b/releases", "https://github.com/a/b/issues/3", "https://gitlab.com/g/s/b", "https://github.com/a/b/archive/refs/heads/dev.zip" }) equal($"{whole} names no version", Picking.In(whole), null);
        equal("a pull request can't be added yet", Said(() => Picking.In("https://github.com/a/b/pull/7")), Lang.Picking.NoRequests);
        const string source = "https://github.com/a/b";
        equal("a name", Picking.Read(" dev ", source), ("", "dev"));
        equal("a link to this project", Picking.Read("https://github.com/A/B/tree/dev", source), ("pages", "dev"));
        equal("to another one", Said(() => Picking.Read("https://github.com/a/c/tree/dev", source)), Lang.Picking.OtherProject);
        equal("to the project itself", Said(() => Picking.Read(source, source)), Lang.Picking.WholeProject);
        equal("a branch with slashes is no link", Picking.Read("release-1.2/fix/x", source), ("", "release-1.2/fix/x"));
        equal("nothing, or something odd", (Said(() => Picking.Read("  ", source)), Said(() => Picking.Read("a\nb", source))), (Lang.Picking.Nothing, Lang.Picking.Nothing));
    }

    const string Hub = "https://api.github.com/repos/a/b";

    public static void Finding(Action<string, object?, object?> equal, string temp)
    {
        string main = Versions.Code(Then, A), dev = Versions.Code(Then.AddDays(2), B), odd = Versions.Code(Then.AddDays(3), C);
        Pretend project = new() { Tags = ["v1.0", "v1.1", "nightly"], Code = main, Heads = { ["dev"] = dev, ["dev/old"] = odd, ["v1.1"] = odd } };
        project.Ids["nightly"] = B;
        Library library = new(new Home(temp), "linux-x64", project, project);
        Recipe recipe = Recipe.Parse("""{"recipe":1,"name":"Paint","source":"https://github.com/a/b","versions":"1.0+","builds":{"any":{"steps":["make {build}/paint"],"keep":["{build}/paint"],"start":"paint"} } }""");
        Pick Find(string text) => library.Pick(recipe, text, default);
        Origins.With(new()
        {
            [$"{Hub}/compare/HEAD...{A}?per_page=1&page=2"] = """{"status":"identical"}""",
            [$"{Hub}/compare/HEAD...{B}?per_page=1&page=2"] = """{"status":"diverged"}""", [$"{Hub}/commits/{B}/branches-where-head"] = """[{"name":"dev"}]""",
            [$"{Hub}/compare/HEAD...{C}?per_page=1&page=2"] = """{"status":"diverged"}""", [$"{Hub}/commits/{C}/branches-where-head"] = "[]",
            [$"{Hub}/commits/{B[..8]}?per_page=1&page=2"] = $$"""{"sha":"{{B}}"}""", [$"{Hub}/commits/fffffff?per_page=1&page=2"] = $$"""{"sha":"{{B}}"}""",
        }, () =>
        {
            equal("a branch", Find("dev"), new Pick(Picked.Branch, "dev", dev));
            equal("a page of a file in it", Find("https://github.com/a/b/blob/dev/src/x.c"), new Pick(Picked.Branch, "dev", dev));
            equal("the longer name fits better", Find("https://github.com/a/b/tree/dev/old/src"), new Pick(Picked.Branch, "dev/old", odd));
            equal("a release by its number", Find("1.1"), new Pick(Picked.Release, "1.1", "v1.1"));
            equal("a release goes before a branch of the same name", Find("https://github.com/a/b/tree/v1.1"), new Pick(Picked.Release, "1.1", "v1.1"));
            equal("a tag that isn't a version is one piece of code", Find("nightly"), new Pick(Picked.Commit, "nightly", dev));
            equal("a commit", Find($"https://github.com/a/b/commit/{A}"), new Pick(Picked.Commit, A[..7], main));
            equal("only the start of one", Find(B[..8].ToUpperInvariant()), new Pick(Picked.Commit, B[..7], dev));
            equal("one that could be a stranger's", Find(C).Belongs, false);
            equal("an answer about something else doesn't count", Said(() => Find("fffffff")), Lang.Picking.NotThere("fffffff"));
            equal("a branch that isn't there", Said(() => Find("nope")), Lang.Picking.NotThere("nope"));
            equal("a commit that isn't there", Said(() => Find(new string('9', 40))), Lang.Picking.NoCommit("9999999"));
        });
        Origins.With([], () => equal("without an answer, nobody claims to know", Find(A).Belongs, null));
        Recipe other = recipe with { Source = "https://git.example.org/a/b" };
        equal("other servers only know whole ids", Said(() => library.Pick(other, B[..8], default)), Lang.Picking.WholeId);

        // Following a branch
        Entry entry = library.Add(recipe);
        Outcome Build() { (entry, List<string> all) = library.Look(library.Find("paint")!); return library.Build(entry, library.Due(entry, all, true) ?? all[0], false, _ => { }, null, default); }
        Origins.With([], () =>
        {
            equal("releases as usual", (Build(), library.Find("paint")!.Installed!.Version), (Outcome.Installed, "v1.1"));
            library.Follow(library.Find("paint")!, true, "dev");
            equal("its branch from now on, though the recipe is for releases", (Build(), project.Fetched), (Outcome.Installed, dev));
            string later = Versions.Code(Then.AddDays(4), C);
            project.Heads["dev"] = later;
            project.Code = odd;
            library.Look(library.Find("paint")!);
            equal("newer code in it is news", Library.Newer(library.Find("paint")!), later);
            equal("the main branch isn't", (Build(), project.Fetched), (Outcome.Installed, later));
            project.Heads.Remove("dev");
            equal("a branch that's gone is said to be", Said(() => library.Look(library.Find("paint")!)), Lang.Source.NoBranch("dev"));
            library.Follow(library.Find("paint")!, false);
            equal("and back to releases", (library.Find("paint")!.Choices.Branch, Build(), project.Fetched), ((string?)null, Outcome.Installed, "v1.1"));
            library.Change(library.Find("paint")!, c => c with { Version = main });
            equal("a commit stays", (library.Build(library.Find("paint")!, main, false, _ => { }, null, default), Library.Newer(library.Find("paint")!), library.Due(library.Find("paint")!, ["v1.1"], true)), (Outcome.Installed, (string?)null, (string?)null));
        });
    }

    static Entry Get(Library library, string id) => library.Find(id)!;

    /// <summary>With settings in made-up folders of a made-up user.</summary>
    static void At(string temp, Action<string> check)
    {
        IReadOnlyList<(string, string)> real = Backups.Homes;
        string roaming = Path.Combine(temp, "Roaming");
        Directory.CreateDirectory(roaming);
        Backups.Homes = [("{appdata}", roaming)];
        try { check(roaming); }
        finally { Backups.Homes = real; }
    }

    const string Box = """{"recipe":1,"name":"Box","source":"https://example.com/a/box","opens":[".box"],"builds":{"any":{"steps":["make {build}/box"],"keep":["{build}/box"],"start":"box","own settings":{"set":{"APPDATA":"{settings}"}}} } }""";

    public static void Twice(Action<string, object?, object?> equal, string temp) => At(temp, roaming =>
    {
        Pretend project = new() { Tags = ["v1.0", "v2.0"], Heads = { ["dev"] = Versions.Code(Then, B) } };
        Library library = new(new Home(Path.Combine(temp, "library")), "linux-x64", project, project);
        Entry first = library.Add(Recipe.Parse(Box));
        Outcome Build(string id, string release) => library.Build(library.Look(Get(library, id)).Entry, release, false, _ => { }, null, default);
        Put(Path.Combine(roaming, "Box", "box.ini"), "volume=5");
        Put(Path.Combine(roaming, "Box", "Cache", "x.bin"), "passing");
        Build("box", "v2.0");
        first = Get(library, "box");
        Put(Path.Combine(first.Folder.Given, "git", "HEAD"), "already downloaded");

        equal("names", (library.NameBeside(first, "1.0"), library.NameBeside(first, "dev"), library.NameBeside(first, Lang.Installing.Code)), ("Box 1.0", "Box (dev)", "Box (newest code)"));
        Entry second = library.Beside(first, "Box 1.0", true, c => c with { Version = "v1.0" });
        equal("it's a program of its own", (second.Id, second.Choices.CopyOf, second.Choices.Version, second.Choices.NotOpens.Count, library.Programs().Count), ("box-1-0", "Box", "v1.0", 1, 2));
        equal("it doesn't ask again about steps the user has seen", Build("box-1-0", "v1.0"), Outcome.Installed);
        second = Get(library, "box-1-0");
        equal("its version isn't said twice", (Versions.Named(second.Recipe.Name, "v1.0"), Versions.Named(second.Recipe.Name, "v2.0"), Versions.Named("Box", "v1.0")), ("Box 1.0", "Box 1.0 2.0", "Box 1.0"));
        equal("both are there", (Get(library, "box").Installed!.Version, second.Installed!.Version), ("v2.0", "v1.0"));
        equal("the source came from the first", File.Exists(Path.Combine(second.Folder.Given, "git", "HEAD")), true);
        equal("with a copy of the settings, without the cache", (File.ReadAllText(Path.Combine(Apart.At(second), "Box", "box.ini")), Directory.Exists(Path.Combine(Apart.At(second), "Box", "Cache"))), ("volume=5", false));
        equal("that's where they are from now on", string.Join('|', Backups.Places(second)), Apart.At(second));
        equal("they aren't files of the user's in its folder", Library.Theirs(second).Count, 0);
        equal("it's told so", string.Join('|', Apart.Variables(second)), $"(APPDATA, {Apart.At(second)})");
        equal("the first one isn't", Apart.Variables(first).Count(), 0);
        equal("nobody shares anything", library.Sharing(Get(library, "box")).Count, 0);

        // An update keeps them, and a saved copy goes back to where they are.
        Put(Path.Combine(Apart.At(second), "Box", "box.ini"), "volume=9");
        library.Follow(second, false);
        equal("another version", Build("box-1-0", "v2.0"), Outcome.Installed);
        second = Get(library, "box-1-0");
        equal("they came along", File.ReadAllText(Path.Combine(Apart.At(second), "Box", "box.ini")), "volume=9");
        (string name, Saved about) = Backups.List(second.Folder)[0];
        equal("they were saved before", (about.Places[0], about.Files), ("{program}/settings", 1));
        Put(Path.Combine(Apart.At(second), "Box", "box.ini"), "broken");
        library.RestoreSettings(second, name);
        equal("and come back", (File.ReadAllText(Path.Combine(Apart.At(second), "Box", "box.ini")), File.ReadAllText(Path.Combine(roaming, "Box", "box.ini"))), ("volume=9", "volume=5"));

        equal("a name that's taken", Said(() => library.Beside(first, "BOX 1.0", true, c => c)), Lang.Installing.Taken("BOX 1.0"));
        equal("a name that's none", Said(() => library.Beside(first, " !? ", true, c => c)), Lang.Installing.BadName);
        equal("a third one goes by the first one's name, too", library.NameBeside(second, "1.0"), "Box 1.0 2");
        library.Remove(second, new() { Settings = true });
        equal("removing it leaves the first one and its settings alone", (Directory.Exists(second.Folder.Root), File.Exists(Path.Combine(roaming, "Box", "box.ini")), Get(library, "box").Installed!.Version), (false, true, "v2.0"));

        // One that nobody knows how to tell
        library.Add(Recipe.Parse(Box.Replace(",\"own settings\":{\"set\":{\"APPDATA\":\"{settings}\"}}", "").Replace("Box", "Bag").Replace("/box\"", "/bag\"").Replace("\"box\"", "\"bag\"")));
        Put(Path.Combine(roaming, "Bag", "bag.ini"), "x");
        Build("bag", "v2.0");
        Entry same = library.Beside(Get(library, "bag"), "Bag (dev)", true, c => c with { Code = true, Branch = "dev" });
        Build(same.Id, project.Heads["dev"]);
        same = Get(library, same.Id);
        equal("they share their settings", (same.Choices.Own, string.Join(',', library.Sharing(same)), string.Join(',', library.Sharing(Get(library, "bag")))), ((OwnSettings?)null, "Bag", "Bag (dev)"));
        library.Remove(same, new() { Settings = true });
        equal("so those stay, even if someone wants them gone", File.Exists(Path.Combine(roaming, "Bag", "bag.ini")), true);
        library.Remove(Get(library, "bag"), new() { Settings = true });
        equal("until the last one goes", File.Exists(Path.Combine(roaming, "Bag", "bag.ini")), false);
        equal("a long name still makes a sandbox of its own", (LocalBuild.Cage(new(new string('a', 60))).Length, LocalBuild.Cage(new(new string('a', 59) + "b")) == LocalBuild.Cage(new(new string('a', 60)))), (62, false));
    });

    public static void Installing(Action<string, object?, object?> equal, string temp) => At(temp, roaming =>
    {
        Pretend project = new() { Tags = ["v1.0", "v2.0"] };
        Library library = new(new Home(Path.Combine(temp, "library")), "linux-x64", project, project);
        Outcome Build(string id, string release) => library.Build(library.Look(Get(library, id)).Entry, release, false, _ => { }, null, default);
        Put(Path.Combine(roaming, "Box", "box.ini"), "volume=5");
        library.Add(Recipe.Parse(Box));
        Build("box", "v1.0");
        Put(Path.Combine(Get(library, "box").Folder.App, "my drawing.txt"), "work");

        // Portable, and back
        Entry box = library.Install(Get(library, "box"), Installs.Portable);
        const string script = "Start Box.cmd";
        equal("what's in the folder then", Have(box.Folder.App), $".sourcebk.json|Start Box.cmd|box|my drawing.txt|settings/Box/box.ini");
        string text = File.ReadAllText(Path.Combine(box.Folder.App, script));
        equal("the script only knows its own folder", (text.Contains("@set \"APPDATA=%~dp0settings\""), text.Contains("@start \"\" \"%~dp0box\" %*"), text.Contains(temp)), (true, true, false));
        equal("it belongs to the program", (box.Installed!.Files.ContainsKey(script), Library.Inspect(box).Missing.Count + Library.Inspect(box).Changed.Count, string.Join('|', Library.Theirs(box))), (true, 0, "my drawing.txt"));
        Build("box", "v2.0");
        box = Get(library, "box");
        equal("an update keeps all of it", (box.Installed!.Version, Have(box.Folder.App)), ("v2.0", $".sourcebk.json|Start Box.cmd|box|my drawing.txt|settings/Box/box.ini"));
        Put(Path.Combine(Apart.At(box), "Box", "box.ini"), "volume=7");
        box = library.Install(box, null);
        equal("back to normal, the script goes and nothing of the user's", (Have(box.Folder.App), box.Choices.Own, string.Join('|', Backups.Places(box))), ($".sourcebk.json|box|my drawing.txt|settings/Box/box.ini", (OwnSettings?)null, Path.Combine(roaming, "Box")));
        box = library.Install(box, Installs.Portable);
        equal("portable again, with the settings it had there", File.ReadAllText(Path.Combine(Apart.At(box), "Box", "box.ini")), "volume=7");

        // Files that stayed when it was uninstalled are still the user's when it comes back.
        library.Remove(box);
        library.Add(Recipe.Parse(Box));
        Build("box", "v1.0");
        Build("box", "v2.0");
        equal("they're there after coming back and an update", File.Exists(Path.Combine(Get(library, "box").Folder.App, "my drawing.txt")), true);

        // A zip
        string downloads = Path.Combine(temp, "downloads");
        string zip = library.Pack(Get(library, "box"), downloads), again = library.Pack(Get(library, "box"), downloads);
        using (ZipArchive open = ZipFile.OpenRead(zip)) equal("only the program is in it", string.Join('|', open.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal)), "Box/box");
        equal("another one doesn't take its place", (Path.GetFileName(zip), Path.GetFileName(again), Get(library, "box").Choices.Packed), ("Box 2.0.zip", "Box 2.0 (2).zip", again));
        equal("nothing half-finished is left", Have(downloads), "Box 2.0 (2).zip|Box 2.0.zip");
        equal("a folder that can't be used", Said(() => library.Pack(Get(library, "box"), Path.Combine(zip, "x"))).StartsWith("The zip couldn't be made", StringComparison.Ordinal), true);

        // Only to try
        string program = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "PING.EXE") : "/bin/sleep";
        library.Add(Recipe.Parse(Box.Replace("Box", "Toy").Replace("/box", "/toy").Replace("\"box\"", "\"toy.exe\"").Replace("[\"{build}/toy\"]", "[\"{build}/toy -> toy.exe\"]")));
        library.Install(Get(library, "toy"), Installs.Try);
        library.Change(Get(library, "toy"), c => c with { Arguments = OperatingSystem.IsWindows() ? "-n 4 127.0.0.1" : "3" });
        Build("toy", "v1.0");
        Entry toy = Get(library, "toy");
        Library.Settled = TimeSpan.Zero;
        try
        {
            equal("it stays until it was opened", (library.Sweep().Count, library.Due(toy, ["v2.0"], false), library.Auto(toy)), (0, (string?)null, false));
            File.Copy(program, toy.Exe!, true);
            library.Open(toy, sure: true);
            Thread.Sleep(500);
            equal("and while it's open", library.Sweep().Count, 0);
            Put(Path.Combine(Apart.At(toy), "Toy", "toy.ini"), "x");
            Thread.Sleep(4000);
            equal("then it's gone, with all of its folder", (string.Join('|', library.Sweep()), Directory.Exists(toy.Folder.Root)), ("(toy, Toy)", false));
        }
        finally { Library.Settled = TimeSpan.FromSeconds(10); }

        equal("a recipe can't change just anything", new[] { "PATH", "x", "A B" }.Select(n => Said(() => Recipe.Parse(Box.Replace("\"APPDATA\"", $"\"{n}\"")))).Distinct().Single(), Lang.Recipe.BadSettings);
        equal("nor start with just anything", new[] { "--x={settings} & calc", "\\\"--x={settings}", "{settings}", "--x=y" }.Select(s => Said(() => Recipe.Parse(Box.Replace("{\"set\":{\"APPDATA\":\"{settings}\"}}", $"{{\"start\":\"{s}\"}}")))).Distinct().Single(), Lang.Recipe.BadSettings);
        equal("every recipe and kind of project that says how is fine", RecipeBook.Bundled.All().SelectMany(r => r.Builds.Values).Concat(TypeBook.Bundled.All().SelectMany(t => t.Builds.Values)).Count(b => b.OwnSettings is { Fine: true }) >= 5, true);
        equal("a recipe from before is looked up", Apart.Way(Recipe.Parse(Box.Replace("https://example.com/a/box", "https://github.com/aseprite/aseprite").Replace(",\"own settings\":{\"set\":{\"APPDATA\":\"{settings}\"}}", "")), "windows-x64")?.Set?.Keys.Single(), "ASEPRITE_USER_FOLDER");
    });
}
