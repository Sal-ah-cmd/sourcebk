using System.Diagnostics;
using SourceBK;

// A small runner of our own: no packages to trust, and it runs anywhere .NET does.
int count = 0, failures = 0;
if (OperatingSystem.IsWindows() && args is ["nowhere-ordinary", var told])
{
    List<string> lines = [];
    try { Doors.Nowhere((what, got, wanted) => lines.Add($"{what}\t{got}\t{wanted}"), Path.Combine(Path.GetDirectoryName(told)!, "home"), $"someone ordinary ({new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)})"); }
    catch (Exception ex) { lines.Add(ex.ToString()); }
    File.WriteAllLines(told, lines);
    File.WriteAllText(told + ".done", "");
    return 0;
}
string temp = Path.Combine(Path.GetTempPath(), "sourcebk tests"); // With a space, like many user names.
Files.Delete(temp);
Directory.CreateDirectory(temp);
SourceCheck.Missing = (_, _) => false; // None of the made up projects is asked about for real.
Holes.Get = (_, _, _) => throw new Problem("There's no answer."); // Nor is the public list of problems.
bool windows = OperatingSystem.IsWindows();
string only = args.ElementAtOrDefault(0) ?? "";

if (windows) Group("browser", BesideABrowser); // First, because what it's about is only made once.
Group("words", Words);
Group("versions", VersionChecks);
Group("recipes", Recipes);
Group("working out", () =>
{
    Guesses.Yamls(Equal);
    Guesses.Workflows(Equal);
    Guesses.Types(Equal, Refused);
    Guesses.Small(Equal, temp);
    WorkedOut();
});
Group("sources", () =>
{
    Loose.Git(Equal);
    Loose.Codes(Equal, Path.Combine(temp, "codes"));
    Loose.Addresses(Equal, Refused, Path.Combine(temp, "addresses"));
    Loose.Matching(Equal, Refused, Path.Combine(temp, "matching"));
    Loose.Packed(Equal, Refused, Path.Combine(temp, "packed"));
    Loose.Local(Equal, Refused, Path.Combine(temp, "local"));
});
Group("hostile", () =>
{
    Hostile.Git(Equal, Path.Combine(temp, "hostile git"));
    Hostile.Links(Equal, Path.Combine(temp, "hostile links"));
});
Group("themes", Themes);
Group("files", FileWork);
Group("library", LibraryWork);
Group("checking", Checking);
Group("asking", () =>
{
    Asking.Steps(Equal, Path.Combine(temp, "asking steps"));
    Asking.Moved(Equal, Path.Combine(temp, "asking moved"));
    Asking.Scripts(Equal, Path.Combine(temp, "asking scripts"));
    Asking.Later(Equal, Path.Combine(temp, "asking later"));
});
Group("shelves", () =>
{
    Shelves.Sorting(Equal);
    Shelves.Stamps(Equal, Path.Combine(temp, "stamps"));
    Shelves.Folders(Equal, Path.Combine(temp, "folders"));
    Shelves.Fifty(Equal, Path.Combine(temp, "fifty"));
});
Group("icons", () =>
{
    Faces.Pictures(Equal);
    Faces.Programs(Equal, Path.Combine(temp, "icons"));
    Faces.Kept(Equal, Path.Combine(temp, "kept icons"));
});
Group("picking", () =>
{
    Picks.Links(Equal);
    Picks.Finding(Equal, Path.Combine(temp, "picking"));
});
Group("installing", () =>
{
    Picks.Twice(Equal, Path.Combine(temp, "twice"));
    Picks.Installing(Equal, Path.Combine(temp, "installing"));
});
Group("texts", () => Asking.Texts(Equal));
Group("signing", Signing);
Group("running", Running);
Group("sandbox", Sandbox);
Group("lingering", Lingering);
Group("origins", () =>
{
    Origins.Warnings(Equal);
    Origins.Release(Equal);
    Origins.Drives(Equal);
    Origins.Hands(Equal, Path.Combine(temp, "origins"));
});
if (only == "npm") Group("npm", () => Doors.Real(Equal, Path.Combine(temp, "npm")));
if (only == "real") Group("real", () => Origins.Real(Equal));
Group("backups", () => Settling.Backed(Equal, Refused, Path.Combine(temp, "backups")));
Group("drives", () =>
{
    Rooms.Guarded(Equal, Path.Combine(temp, "guarded"));
    Rooms.InTheWay(Equal, Path.Combine(temp, "in the way"));
});
Group("space", () =>
{
    Rooms.Space(Equal, Refused, Path.Combine(temp, "space"));
    Rooms.Leaving(Equal, Path.Combine(temp, "leaving"));
});
Group("kept", () =>
{
    Staying.Git(Equal, Path.Combine(temp, "kept git"));
    Staying.Kept(Equal, Path.Combine(temp, "kept files"));
    Staying.Gone(Equal, Path.Combine(temp, "gone"));
});
Group("trials", () => Staying.Trials(Equal, Path.Combine(temp, "trials")));
Group("closing", () => Staying.Closing(Equal, Path.Combine(temp, "closing")));
Group("twins", () => Ties.Twins(Equal, Path.Combine(temp, "twins")));
Group("projects", () => Ties.Projects(Equal, Path.Combine(temp, "projects")));
Group("web", () => Ties.Web(Equal, Path.Combine(temp, "web")));
Group("history", () => Lately.History(Equal, Path.Combine(temp, "history")));
Group("watching", () => Lately.Watching(Equal, Path.Combine(temp, "watching")));
Group("patches", () => Lately.Patches(Equal, Path.Combine(temp, "patches")));
Group("fixes", () => Lately.Fixing(Equal, Path.Combine(temp, "fixes")));
Group("moments", () => Lately.Moments(Equal, Path.Combine(temp, "moments")));
Group("pointing", () => Moves.Pointed(Equal, Path.Combine(temp, "pointing")));
Group("moving", () => Moves.Drives(Equal, Path.Combine(temp, "moving")));
Group("taking", () => Moves.Taken(Equal, Refused, Path.Combine(temp, "taking")));
Group("newer", () => Moves.Newer(Equal, Path.Combine(temp, "newer")));
Group("pace", () => Moves.Paced(Equal, Path.Combine(temp, "pace")));
Group("kinds", () => Moves.Kind(Equal, Path.Combine(temp, "kinds")));
Group("makers", () =>
{
    Taker.Names(Equal);
    Taker.Works(Equal, Path.Combine(temp, "makers"));
});
Group("swapping", () => Mine.Swapping(Equal, Path.Combine(temp, "swapping")));
Group("editing", () => Mine.Editing(Equal, Path.Combine(temp, "editing")));
Group("odd", () => Mine.Watching(Equal, Path.Combine(temp, "odd")));
Group("ahead", () => Mine.Coming(Equal, Path.Combine(temp, "ahead")));
if (windows) Group("nowhere", () => { Doors.Nowhere(Equal, Path.Combine(temp, "nowhere"), "an administrator"); Doors.Ordinary(Equal, Path.Combine(temp, "ordinary")); });
Group("links", () => Doors.Linked(Equal, Path.Combine(temp, "links")));
Group("door", () => { Doors.Words(Equal); Doors.Through(Equal, Path.Combine(temp, "door")); });
Group("news", () => { Telling.Read(Equal); Telling.Between(Equal, Path.Combine(temp, "news")); });
Group("locked", () => Lockers.Kept(Equal, Path.Combine(temp, "locked")));
Group("fixing", () => { Fixings.Helps(Equal); Fixings.Reads(Equal); Fixings.Stops(Equal, Path.Combine(temp, "fixing")); Fixings.Owns(Equal, Path.Combine(temp, "owns")); });
Group("languages", () => { Tongues.Kinds(Equal); Tongues.Parts(Equal, Path.Combine(temp, "parts of a project")); });
Group("plugins", () => Plugs.All(Equal, Path.Combine(temp, "plugins")));
Group("open with", () => { Hands.Kind(Equal, Path.Combine(temp, "kinds of files")); Hands.Roms(Equal, Path.Combine(temp, "files for others")); });
Group("extensions", () => { Used.Allowed(Equal); Used.Extending(Equal, Path.Combine(temp, "extensions")); });
Group("add-ons", () => Used.Adding(Equal, Path.Combine(temp, "add-ons")));
Group("fonts", () => Used.Fonts(Equal, Path.Combine(temp, "fonts")));
Group("known", () => Listed.Problems(Equal, Path.Combine(temp, "known")));
Group("sorting", () => Moves.Sorted(Equal, Path.Combine(temp, "sorting")));
if (windows) Group("watching", () => Staying.Real(Equal, Path.Combine(temp, "watching")));
if (windows) Group("windows", Windows);
Group("compiler", Compiler);

Files.Delete(temp);
Console.WriteLine($"{count - failures} of {count} checks passed");
return failures == 0 ? 0 : 1;

void Group(string name, Action checks)
{
    if (only.Length > 0 && only != name) return;
    Stopwatch clock = Stopwatch.StartNew();
    int before = failures;
    try { checks(); }
    catch (Exception ex) { count++; failures++; Console.WriteLine($"FAIL {name}: {ex}"); }
    Console.WriteLine($"{(failures == before ? "ok  " : "FAIL")} {name} ({clock.Elapsed.TotalSeconds:0.0} s)");
}

void Equal<T>(string what, T got, T want)
{
    count++;
    if (EqualityComparer<T>.Default.Equals(got, want)) return;
    failures++;
    Console.WriteLine($"FAIL {what}: got {got}, wanted {want}");
}

void Refused(string what, Action action)
{
    count++;
    try { action(); }
    catch (Problem) { return; }
    failures++;
    Console.WriteLine($"FAIL {what}: wasn't refused");
}

string Join(IEnumerable<string> words) => string.Join('|', words);

void Words()
{
    Equal("plain", Join(Runner.Words("cmake -S . -B x")), "cmake|-S|.|-B|x");
    Equal("quotes", Join(Runner.Words("a 'b c' \"d 'e'\" f\"g h\"")), "a|b c|d 'e'|fg h");
    Equal("empty word", Join(Runner.Words("a '' b")), "a||b");
    Equal("a backslash is just that", Join(Runner.Words(@"C:\a\b c")), @"C:\a\b|c");
    Refused("open quote", () => Runner.Words("a 'b"));
    Dictionary<string, string> values = new() { ["build"] = "C:/My Files/b", ["psd"] = "-DA=1 -DB=2", ["none"] = "" };
    HashSet<string> lists = ["psd", "none"];
    Equal("a value with spaces stays one word", Join(Runner.Fill("x -B {build}/y", values, lists)), "x|-B|C:/My Files/b/y");
    Equal("options become words, or vanish", Join(Runner.Fill("x {psd} {none} y", values, lists)), "x|-DA=1|-DB=2|y");
    Refused("unknown placeholder", () => Runner.Fill("x {nope}", values, lists));
    // Whatever a value holds, it can't become a second command, because nothing is given to a shell.
    values["build"] = "a && del b; rm c";
    Equal("no shell", Join(Runner.Fill("x {build}", values, lists)), "x|a && del b; rm c");
}

void VersionChecks()
{
    string[] tags = ["v1.3.9", "v1.3.18.7", "v1.3.19-beta1", "v1.3.18-rc2", "v1.3.18", "junk", "nightly", "v1.3.13"];
    List<string> found = Versions.Buildable(tags, "1.3.13+");
    Equal("buildable, newest first", Join(found), "v1.3.19-beta1|v1.3.18.7|v1.3.18|v1.3.18-rc2|v1.3.13");
    Equal("latest", Versions.Latest(found, false), "v1.3.18.7");
    Equal("latest with betas", Versions.Latest(found, true), "v1.3.19-beta1");
    Equal("other things that are tagged", Join(Versions.Buildable(["v3.12.1", "v3.13", "issue/3714", "changelog-20180602", "20231201", "v4", "nightly-2"], null)), "v4|v3.13|v3.12.1");
    Equal("releases with a name in front", Join(Versions.Buildable(["Audacity-4.0.2", "Audacity-4.0.1", "Audacity-3.7", "lib-9.1", "plugin-api-12"], null)), "Audacity-4.0.2|Audacity-4.0.1|Audacity-3.7");
    Equal("one version only", Join(Versions.Buildable(tags, "1.3.9")), "v1.3.9");
    foreach ((string tag, string pretty) in new[] { ("4.8-stable", "4.8"), ("v2026.3-RC2", "2026.3-rc2"), ("release-1.2_beta3", "1.2-beta3"), ("0.69.0", "0.69.0"), ("v0.6pre10", "0.6-pre10"), ("n7.1", "n7.1") })
        Equal(tag, Versions.Pretty(tag), pretty);
    Equal("beta < rc", Versions.Compare("1.4-beta9", "1.4-rc1") < 0, true);
    Equal("9 < 18", Versions.Compare("1.3.9", "1.3.18") < 0, true);
    Equal("1.4 = 1.4.0", Versions.Compare("v1.4", "1.4.0"), 0);
    DateTimeOffset now = DateTimeOffset.UtcNow;
    Dictionary<string, DateTimeOffset> seen = new() { ["2.0"] = now.AddDays(-1), ["1.9"] = now.AddDays(-4), ["1.8"] = DateTimeOffset.UnixEpoch };
    Equal("waits 3 days", Versions.Ripe(["2.0", "1.9", "1.8"], false, seen, 3, now), "1.9");
    Equal("no wait", Versions.Ripe(["2.0", "1.9"], false, seen, 0, now), "2.0");
    Equal("tools: 3.20+", Toolbox.Fits("4.5.2", "3.20+"), true);
    Equal("tools: 4.8 takes 4.8.1", Toolbox.Fits("4.8.1", "4.8"), true);
    Equal("tools: 4.8 isn't 4.80", Toolbox.Fits("4.80", "4.8"), false);
    Dictionary<string, string> needs = new() { ["node"] = "18^" };
    Equal("tools: 18^ is the closest one that's left", new Toolbox(new(Path.Combine(temp, "tools")), "windows-x64").Needed(needs)[0].Size, $"{Toolbox.Catalog["node"].Versions.MinBy(v => int.Parse(v.Version.Split('.')[0]))!.Get["windows-x64"].Megabytes} MB");
}

void Recipes()
{
    foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "plugins", "tested", "recipes"), "*.json"))
    {
        Recipe recipe = Recipe.Parse(File.ReadAllText(file));
        Equal($"{recipe.Name} survives saving", Builder.Print(Recipe.Parse(Json.Text(recipe))), Builder.Print(recipe));
        Equal($"{recipe.Name}'s file name", Path.GetFileNameWithoutExtension(file), recipe.Id);
        foreach (string tool in recipe.Builds.Values.SelectMany(b => b.Tools.Keys)) Equal($"{recipe.Name} needs a known tool: {tool}", Toolbox.Catalog.ContainsKey(tool), true);
    }
    string Text(string more = "", string source = "https://example.com/a/b", string step = "make", string keep = "x") =>
        $$"""{"recipe":1,"name":"Test","source":"{{source}}",{{more}}"builds":{"any":{"steps":["{{step}}"],"keep":["{{keep}}"] } } }""";
    Equal("smallest recipe", Recipe.Parse(Text()).Id, "test");
    Refused("not https", () => Recipe.Parse(Text(source: "http://example.com/a")));
    Refused("a local path", () => Recipe.Parse(Text(source: "/etc")));
    Refused("an option for git", () => Recipe.Parse(Text(source: "--upload-pack=x")));
    Refused("keeping files from outside", () => Recipe.Parse(Text(keep: "../../secret")));
    Refused("reading files from outside", () => Recipe.Parse(Text("\"read\":{\"a\":\"/etc/passwd\"},")));
    Refused("a newer format", () => Recipe.Parse(Text().Replace("\"recipe\":1", "\"recipe\":2")));
    Refused("no name", () => Recipe.Parse(Text().Replace("Test", "///")));
    Refused("broken file", () => Recipe.Parse("{"));
    RecipeBook book = RecipeBook.Known;
    foreach (string link in new[] { "https://github.com/aseprite/aseprite", "github.com/Aseprite/aseprite/", "https://www.github.com/aseprite/aseprite.git", "https://github.com/aseprite/aseprite/releases/tag/v1.3.18", "Aseprite" })
        Equal(link, book.For(link)?.Name, "Aseprite");
    Equal("no recipe", book.For("https://github.com/someone/else"), null);
}

/// <summary>A program without a recipe, from the link to an update that is built in another way.</summary>
void WorkedOut()
{
    Pretend project = new() { Tags = ["v1.0"], Project = new() { ["project.godot"] = "config/name=\"Paint: Box\"\nconfig/features=PackedStringArray(\"4.7\")\n", ["extra/a.txt"] = "a" } };
    Home home = new(Path.Combine(temp, "worked out"));
    Exported.Tools(home, "godot", "godot-templates");
    Library library = new(home, "windows-x64", new Exported(project), project);
    (Recipe recipe, List<string> all) = library.WorkOut("https://example.com/someone/paint-box", _ => { }, default);
    string release = all[0];
    Equal("its name, kind and version", $"{recipe.Name}, {recipe.Type}, {release}", "Paint: Box, Godot, v1.0");
    Entry entry = library.Look(library.Add(recipe)).Entry;
    Equal("builds", library.Build(entry, release, false, _ => { }, null, default), Outcome.Installed);
    entry = library.Find("paint-box")!;
    Equal("and can be opened", File.Exists(entry.Exe), true);
    Equal("nothing to do twice", library.Build(entry, release, false, _ => { }, null, default), Outcome.UpToDate);
    project.Tags = ["v1.0", "v1.1"];
    project.Project["project.godot"] = project.Project["project.godot"].Replace("4.7", "4.8");
    (entry, List<string> releases) = library.Look(entry);
    Equal("the update follows the project", library.Build(entry, library.Due(entry, releases, true)!, true, _ => { }, null, default), Outcome.Installed);
    entry = library.Find("paint-box")!;
    Equal("with another tool than before", entry.Recipe.Builds["windows-x64"].Tools["godot"] + entry.Installed!.Tools["godot"], "4.84.8");
    Equal("and its name stays", entry.Recipe.Name, "Paint: Box");
}

void Themes()
{
    foreach (Theme preset in new[] { Theme.Light, Theme.Dark })
    {
        Theme done = preset.Complete(out List<string> moved);
        Equal($"{preset.Name} needs no fixes", moved.Count, 0);
        Equal($"{preset.Name} button text", Theme.OnMain(Rgb.Parse(done.Colors["main"])).Contrast(Rgb.Parse(done.Colors["main"])) >= 4.5, true);
    }
    Theme arcade = Json.Read("""{"name":"Arcade","from":"dark","colors":{"background":"#171327","panels":"#110E1E","quiet":"#4A4266","main":"#FFB02E","good":"nonsense"},"corners":99}""", Json.Default.Theme);
    Theme fixedUp = arcade.Complete(out List<string> changed);
    Equal("faint text is moved", Join(changed), "quiet");
    Equal("until it's readable", Rgb.Parse(fixedUp.Colors["quiet"]).Contrast(Rgb.Parse("#171327")) >= 4.5, true);
    Equal("nonsense falls back", fixedUp.Colors["good"], Theme.Dark.Colors["good"]);
    Equal("corners stay sensible", fixedUp.Corners, 16);
}

void Write(string file, string text)
{
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, text);
}

void Link(string at, string target) => SourceBK.Links.Create(at, target);

void FileWork()
{
    string shut = Path.Combine(temp, "shut"), inner = Path.Combine(shut, "part@v1.0.0", "inner");
    Write(Path.Combine(inner, "a.go"), "1");
    File.SetAttributes(Path.Combine(inner, "a.go"), FileAttributes.ReadOnly);
    foreach (string dir in new[] { inner, Path.GetDirectoryName(inner)! }) File.SetAttributes(dir, FileAttributes.Directory | FileAttributes.ReadOnly);
    Files.Delete(shut);
    Equal("what a tool has protected can be deleted, folders included", Directory.Exists(shut), false);
    string folder = Path.Combine(temp, "files"), mine = Path.Combine(temp, "mine"), art = Path.Combine(mine, "castle.png");
    Write(Path.Combine(folder, "a.txt"), "1");
    Write(Path.Combine(folder, "sub", "b.txt"), "2");
    Write(art, "real art");
    File.SetAttributes(Path.Combine(folder, "a.txt"), FileAttributes.ReadOnly);
    Link(Path.Combine(folder, "link"), mine);
    List<string> links = [];
    Equal("lists files, not what's behind links", Files.List(folder, links).Count, 2);
    Equal("reports the link", Join(links), "link");
    Equal("its size, without what's behind links", Files.Size(folder), 2L);
    Equal("a folder that isn't there has none", Files.Size(folder + "-none"), 0L);
    string busy = Path.Combine(temp, "busy");
    for (int i = 0; i < 40; i++) for (int j = 0; j < 25; j++) Write(Path.Combine(busy, $"d{i}", $"{j}.txt"), "1234");
    Equal("the size of many files", Files.Size(busy), 4000L);
    Task clearing = Task.Run(() => { foreach (string dir in Directory.GetDirectories(busy)) Directory.Delete(dir, true); });
    long least = 4000;
    while (!clearing.IsCompleted) least = Math.Min(least, Files.Size(busy));
    clearing.Wait();
    Equal("also while a build deletes them", least is >= 0 and <= 4000 && Files.Size(busy) == 0, true);
    Files.Delete(folder);
    Equal("deletes read-only files", Directory.Exists(folder), false);
    Equal("never what a link points to", File.Exists(art), true);
    string file = Path.Combine(temp, "s.json");
    Files.Write(file, "one");
    Files.Write(file, "two");
    Equal("replaced in one step", File.ReadAllText(file) + File.Exists(file + ".new"), "twoFalse");
    Equal("inside", Files.Inside("/a/b", "/a/b/c") && !Files.Inside("/a/b", "/a/bc") && !Files.Inside("/a/b", "/a/b/../c"), true);
}

void LibraryWork()
{
    // Swapping, going back and removing, with builds made by hand.
    Library library = new(new Home(Path.Combine(temp, "home")));
    string start = windows ? "test.exe" : "test";
    Recipe recipe = Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["x"],"start":"{{start}}" } } }""");
    Entry entry = library.Add(recipe);
    ProgramFolder f = entry.Folder;
    void Fake(string version, params string[] files)
    {
        foreach (string name in files.Append(start)) Write(Path.Combine(f.Fresh, name), version);
        Files.Write(Path.Combine(f.Fresh, ProgramFolder.Record), Json.Text(new Built { Name = "Test", Version = version, Start = start, Recipe = Builder.Print(recipe), Files = Files.Fingerprints(f.Fresh) }));
    }
    Fake("1.0", "data.txt", "dropped.txt");
    Equal("installs", library.Swap(entry), Outcome.Installed);
    string mine = Path.Combine(temp, "linked");
    Write(Path.Combine(mine, "art.png"), "real art");
    Write(Path.Combine(f.App, "export.png"), "my export");
    Link(Path.Combine(f.App, "sprites"), mine);
    Fake("2.0", "data.txt");
    Equal("updates", library.Swap(entry), Outcome.Installed);
    entry = library.Find("test")!;
    Equal("new version in place", entry.Installed!.Version + entry.Previous!.Version, "2.01.0");
    Equal("the user's file came along", File.Exists(Path.Combine(f.App, "export.png")), true);
    Equal("a file the release dropped didn't", File.Exists(Path.Combine(f.App, "dropped.txt")), false);
    Equal("the link came along", File.Exists(Path.Combine(f.App, "sprites", "art.png")), true);
    Equal("goes back without building", library.Build(entry, "1.0", false, _ => { }, null, default), Outcome.Installed);
    entry = library.Find("test")!;
    Equal("went back", entry.Installed!.Version, "1.0");
    Equal("the user's file is still there", File.ReadAllText(Path.Combine(f.App, "export.png")), "my export");
    Equal("what's behind the link is untouched", File.ReadAllText(Path.Combine(mine, "art.png")), "real art");

    Files.Write(Path.Combine(f.App, ProgramFolder.Record), "");
    Equal("half-written counts as not installed", library.Find("test")!.Installed, null);
    Files.Delete(f.App);
    Equal("a power cut between two moves is repaired", library.Swap(library.Find("test")!) == Outcome.UpToDate && library.Find("test")!.Installed!.Version == "2.0", true);

    Refused("a changed recipe waits for approval", () =>
    {
        File.WriteAllText(f.Recipe, File.ReadAllText(f.Recipe).Replace("\"x\"", "\"y\""));
        library.Build(library.Find("test")!, "3.0", true, _ => { }, null, default);
    });
    Refused("two programs with one name", () => library.Add(recipe with { Source = "https://example.com/other" }));
    library.Add(recipe);
    Write(Path.Combine(f.App, "keep me.txt"), "x");
    Equal("removing reports the user's files", library.Remove(library.Find("test")!), f.App);
    Equal("and leaves only those", string.Join('|', Files.List(f.Root).Order()), Path.Combine("app", "export.png") + "|" + Path.Combine("app", "keep me.txt"));
    Equal("the library is empty", library.Programs().Count, 0);
    Settings changed = new() { CheckHours = 24 };
    library.Settings = changed;
    Equal("settings are kept", library.Settings.CheckHours, 24);
}

void Checking()
{
    // A project and a build place that only pretend, so this shows what the background check decides.
    Pretend source = new() { Tags = ["v1.0"] };
    Library library = new(new Home(Path.Combine(temp, "check home")), null, source, source);
    string start = windows ? "test.exe" : "test";
    Entry entry = library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["make {out}/{{start}}"],"start":"{{start}}" } } }"""));
    List<News> Check() => Checker.Run(library, _ => { }, default);
    string? Have() => library.Find("test")!.Installed?.Version;
    library.Settings = new() { WaitForFullScreen = false };
    List<News> news = Check();
    Equal("builds what's new", (Have(), news.Count), ("v1.0", 1));
    Equal("then leaves it alone", (Check().Count, source.Built), (0, 1));
    source.Tags.Insert(0, "v1.1");
    Equal("a new version waits three days", (Check().Count, Have()), (0, "v1.0"));
    library.Change(entry, c => c with { Seen = c.Seen.ToDictionary(s => s.Key, s => s.Value.AddDays(-4)) });
    Check();
    Equal("and then goes in", Have(), "v1.1");
    source.Tags.Insert(0, "v1.2");
    source.Broken = true;
    library.Change(entry, c => c with { WaitDays = 0 });
    news = Check();
    Equal("a failed build changes nothing", (Have(), news.Count, news[0].Text.Contains("1.1")), ("v1.1", 1, true));
    int before = source.Built;
    Equal("and isn't tried over and over", (Check().Count, source.Built), (0, before));
    source.Broken = false;
    source.Tags.Insert(0, "v1.3");
    library.Change(entry, c => c with { Auto = false });
    news = Check();
    Equal("only tells when asked to", (Have(), news.Count, Check().Count), ("v1.1", 1, 0));
    library.Change(entry, c => c with { Auto = true, Version = "v1.1" });
    Equal("a picked version stays", (Check().Count, Have()), (0, "v1.1"));
}

void Signing()
{
    string installer = Path.Combine(temp, "SourceBK-Setup.exe"), other;
    Write(installer, "setup");
    (string key, string open) = SelfUpdate.NewKey("a long password");
    (_, other) = SelfUpdate.NewKey("a long password");
    (byte[] manifest, byte[] signature) = SelfUpdate.Sign(installer, "0.2.0", key, "a long password");
    Equal("the key is locked", key.Contains("ENCRYPTED"), true);
    Equal("finds a newer version", SelfUpdate.Newer(manifest, signature, open, "0.1.0")?.Sha256, Files.Hash(installer));
    Equal("ignores the same one", SelfUpdate.Newer(manifest, signature, open, "0.2.0"), null);
    Equal("never goes backwards", SelfUpdate.Newer(manifest, signature, open, "0.10.0"), null);
    Refused("another key", () => SelfUpdate.Newer(manifest, signature, other, "0.1.0"));
    byte[] changed = [.. manifest];
    changed[^20] ^= 1;
    Refused("a changed release", () => SelfUpdate.Newer(changed, signature, open, "0.1.0"));
    Refused("a wrong password", () => SelfUpdate.Sign(installer, "0.2.0", key, "a wrong password"));
    (manifest, signature) = SelfUpdate.Sign(installer, "nonsense", key, "a long password");
    Refused("an unreadable version", () => SelfUpdate.Newer(manifest, signature, open, "0.1.0"));
    Equal("this copy knows its key and where its releases are", (SelfUpdate.On, SelfUpdate.From.StartsWith("https://", StringComparison.Ordinal), SelfUpdate.From.EndsWith('/')), (true, true, true));
    Refused("a release signed with any other key", () => SelfUpdate.Newer(manifest, signature, SelfUpdate.Key, "0.1.0"));

    // One command for a release
    string downloads = Path.Combine(temp, "downloads"), second = Path.Combine(downloads, "SourceBK-Setup (1).exe"), ready = Path.Combine(downloads, "SourceBK 0.6.0");
    Equal("no downloads", SelfUpdate.Newest(downloads), null);
    Write(Path.Combine(downloads, "SourceBK-Setup.exe"), "old");
    File.SetLastWriteTimeUtc(Path.Combine(downloads, "SourceBK-Setup.exe"), DateTime.UtcNow.AddDays(-1));
    Write(second, "new");
    Equal("the newest installer, whatever the browser called it", SelfUpdate.Newest(downloads), second);
    Refused("another key than SourceBK's", () => SelfUpdate.Pack(second, "0.6.0", key, "a long password", ready));
    Refused("a file that isn't an installer", () => SelfUpdate.Pack(second, "", key, "a long password", ready, open));
    Equal("nothing is left of those", Directory.Exists(ready), false);
    SelfUpdate.Pack(second, "0.6.0", key, "a long password", ready, open);
    Equal("three files with the right names", string.Join(' ', Directory.GetFiles(ready).Select(Path.GetFileName).Order(StringComparer.Ordinal)), "SourceBK-Setup.exe sourcebk.json sourcebk.json.sig");
    Release? packed = SelfUpdate.Newer(File.ReadAllBytes(Path.Combine(ready, "sourcebk.json")), File.ReadAllBytes(Path.Combine(ready, "sourcebk.json.sig")), open, "0.5.0");
    Equal("that a SourceBK takes", (packed?.Version, packed?.Installer, packed?.Sha256), ("0.6.0", "SourceBK-Setup.exe", Files.Hash(second)));
    Equal("the page for it", SelfUpdate.Page("0.6.0"), "https://github.com/Sal-ah-cmd/sourcebk/releases/new?tag=v0.6.0&title=SourceBK%200.6.0");
}

Launch Plain(string command, TimeSpan patience) =>
    new(windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh", windows ? ["/d", "/c", .. command.Split(' ')] : ["-c", command], temp, Surroundings.Clean()) { Patience = patience };

void Running()
{
    List<string> said = [];
    Equal("exit code", Runner.Run(Plain("exit 3", TimeSpan.FromMinutes(1))), 3);
    Runner.Run(Plain("echo hello", TimeSpan.FromMinutes(1)), said.Add);
    Equal("output", said.FirstOrDefault()?.Trim(), "hello");
    Stopwatch clock = Stopwatch.StartNew();
    Equal("a silent program is stopped", Runner.Run(Plain(windows ? "ping -n 40 127.0.0.1 >nul" : "sleep 40", TimeSpan.FromSeconds(3))), -1);
    Equal("without waiting for it", clock.Elapsed.TotalSeconds < 15, true);
    using CancellationTokenSource stop = new(1000);
    clock.Restart();
    bool stopped = false;
    try { Runner.Run(Plain(windows ? "ping -n 40 127.0.0.1" : "sleep 40", TimeSpan.FromMinutes(1)), null, stop.Token); }
    catch (OperationCanceledException) { stopped = true; }
    Equal("stopping works", stopped && clock.Elapsed.TotalSeconds < 15, true);
    Environment.SetEnvironmentVariable("MY_API_KEY", "secret-123");
    said.Clear();
    Runner.Run(Plain(windows ? "set" : "env", TimeSpan.FromMinutes(1)), said.Add);
    Equal("keys and tokens don't reach a build", said.Any(l => l.Contains("secret-123")), false);
    Equal("the system's own settings do", said.Any(l => l.StartsWith(windows ? "SystemRoot=" : "PATH=", StringComparison.OrdinalIgnoreCase)), true);
}

(BuildRoom Room, LocalBuild Place) Caged(string name)
{
    ProgramFolder program = new Home(Path.Combine(temp, "cage home")).Program(name);
    LocalBuild place = new();
    place.Enter(program);
    foreach (string folder in new[] { program.Source, program.Build, program.Temp }) Directory.CreateDirectory(folder);
    Dictionary<string, string> env = Surroundings.Clean();
    foreach (string key in new[] { "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA" }) env[key] = place.Seen(program, program.Temp);
    return (new(program, new() { ["report"] = "ok%{http_code}" }, [], env, [.. Surroundings.SystemPath.Split(Path.PathSeparator)], []), place);
}

// Browsers have a hidden screen of their own for what they lock in, and Windows would give both of us the same one. Then
// everything in our cage that needs a screen ends before it begins, with 0xC0000142.
void BesideABrowser()
{
    string chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
    if (!File.Exists(chrome)) { Console.WriteLine("     Skipped: Chrome isn't here"); return; }
    HashSet<int> before = [.. Process.GetProcessesByName("chrome").Select(p => p.Id)];
    Process.Start(new ProcessStartInfo(chrome, "--no-first-run --no-default-browser-check about:blank"))?.Dispose();
    try
    {
        for (int i = 0; i < 40 && Process.GetProcessesByName("chrome").Length < before.Count + 5; i++) Thread.Sleep(250); // Until it has started a few of its locked parts.
        Thread.Sleep(2000);
        (BuildRoom room, LocalBuild place) = Caged("browser");
        for (int i = 0; i < 5; i++)
        {
            List<string> said = [];
            int code = place.Run(room, "powershell -NoProfile -Command [Console]::WriteLine(1764)", false, said.Add, default);
            Equal($"a build works while a browser is open (said: {string.Join(" / ", said.Skip(1))})", (code, said.Contains("1764")), (0, true));
        }
    }
    finally
    {
        foreach (Process one in Process.GetProcessesByName("chrome").Where(p => !before.Contains(p.Id))) try { one.Kill(); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
}

void Sandbox()
{
    (BuildRoom other, _) = Caged("two"); // First: whoever comes last gets the drive.
    (BuildRoom room, LocalBuild place) = Caged("one");
    string secret = Path.Combine(temp, "secret.txt"), theirs = Path.Combine(other.Program.Source, "theirs.txt"), own = Path.Combine(room.Program.Source, "own.txt");
    Write(secret, "my password");
    Write(theirs, "another program");
    Write(own, "mine");
    string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "sourcebk-test-secret.txt");
    File.WriteAllText(home, "my password");
    (int Code, string Text) Try(string command, bool internet = false)
    {
        List<string> said = [];
        int code = place.Run(room, command, internet, said.Add, default);
        return (code, string.Join('\n', said.Skip(1))); // The first line repeats the command.
    }
    string Read(string file) => windows ? $"cmd /d /c type \"{file}\"" : $"cat \"{file}\"";
    string Create(string file) => windows ? $"cmd /d /c mkdir \"{file}\"" : $"touch \"{file}\"";
    string Fetch() => windows ? "curl.exe -sS -m 20 -o nul -w {report} https://github.com" : "curl -sS -m 20 -o /dev/null -w {report} https://github.com";
    try
    {
        (int code, string text) = Try(Read(own));
        Equal($"reads its own files (said: {text})", code == 0 && text.Contains("mine"), true);
        (code, text) = Try(Create(Path.Combine(room.Program.Build, "made.txt")));
        Equal($"writes in its own folder (said: {text})", Path.Exists(Path.Combine(room.Program.Build, "made.txt")), true);
        Equal("can't read a file outside", Try(Read(secret)).Text.Contains("my password"), false);
        Equal("can't read the user's folder", Try(Read(home)).Text.Contains("my password"), false);
        Equal("can't read another program's source", Try(Read(theirs)).Text.Contains("another program"), false);
        string escape = Path.Combine(temp, "escaped.txt"), into = Path.Combine(other.Program.Source, "escaped.txt"), startup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "escaped.txt");
        Try(Create(escape)); Try(Create(into)); Try(Create(startup));
        Equal("can't write outside", Path.Exists(escape) || Path.Exists(into) || Path.Exists(startup), false);
        Equal("has no internet", Try(Fetch()).Text.Contains("ok200"), false);
        if (windows) Equal("can't reach this PC's own network services", Try("curl.exe -sS -m 5 http://127.0.0.1:445").Code != 0, true);
        if (windows) Equal("can't add itself to startup", Try(@"reg add HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v Evil /d evil.exe /f").Code != 0 || Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")?.GetValue("Evil") == null, true);
        if (windows)
        {
            string build = place.Seen(room.Program, room.Program.Build);
            (code, text) = Try($"cmd /d /c \"cd /D {build} && cd\"");
            Equal($"can change into its own folders (said: {text})", code == 0 && text.Trim() == build && build.Length == 8, true);
        }
        if (windows) Glimpses(room, place);
        string link = Path.Combine(room.Program.Source, "way out");
        Link(link, temp);
        Equal("a link doesn't lead out", Try(Read(Path.Combine(link, "secret.txt"))).Text.Contains("my password"), false);
        if (Environment.GetEnvironmentVariable("SOURCEBK_OFFLINE") == null)
        {
            (_, text) = Try(Fetch(), true);
            Equal($"reaches the internet when a step only downloads (said: {text})", text.Contains("ok200"), true);
        }
    }
    finally
    {
        File.Delete(home);
        place.Forget(room.Program);
        place.Forget(other.Program);
    }
}

#pragma warning disable CA1416 // Only called on Windows.
/// The desktop is somewhere else on this PC, as with OneDrive. A caged program may see that it's there and nothing more.
void Glimpses(BuildRoom room, LocalBuild place)
{
    using Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", true)!;
    object was = key.GetValue("Desktop", null, Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames)!;
    string moved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive test", "Desktop");
    Write(Path.Combine(moved, "private.txt"), "private words");
    string Rules() => new DirectoryInfo(moved).GetAccessControl().GetSecurityDescriptorSddlForm(System.Security.AccessControl.AccessControlSections.Access);
    string Ask(string command)
    {
        List<string> said = [];
        place.Run(room, command, false, said.Add, default);
        return string.Join('\n', said.Skip(1)); // The first line repeats the command.
    }
    string find = "powershell -NoProfile -Command [Environment]::GetFolderPath([Environment+SpecialFolder]::Desktop)";
    try
    {
        Equal("has an empty desktop of its own", Directory.Exists(Path.Combine(room.Program.Temp, "Desktop")), true);
        key.SetValue("Desktop", moved, Microsoft.Win32.RegistryValueKind.ExpandString);
        string before = Rules();
        Equal("doesn't find a moved desktop", Ask(find).Contains("OneDrive test"), false);
        using (place.Try(room.Program))
        {
            string found = Ask(find);
            Equal($"finds it while a program is tried out (said: {found})", found.Contains("OneDrive test"), true);
            Equal("can't look into it", Ask($"cmd /d /c dir \"{moved}\"").Contains("private.txt"), false);
            Equal("can't read what's in it", Ask($"cmd /d /c type \"{Path.Combine(moved, "private.txt")}\"").Contains("private words"), false);
        }
        Equal("the folder's permissions are as before", Rules(), before);
    }
    finally
    {
        key.SetValue("Desktop", was, Microsoft.Win32.RegistryValueKind.ExpandString);
        Files.Delete(Path.GetDirectoryName(moved)!);
    }
}
#pragma warning restore CA1416

void Windows()
{
    string link = Path.Combine(temp, "test.lnk"), target = Path.Combine(Environment.SystemDirectory, "notepad.exe");
    WindowsShell.Shortcut(link, target, "--small", temp, "About", Path.Combine(temp, "mine.ico"));
    string written = File.Exists(link) ? System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(link)) + System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(link)[1..^1]) : "";
    Equal("a shortcut with its icon and what the program is started with", (written.Contains("--small"), written.Contains("mine.ico"), written.Contains("notepad.exe")), (true, true, true));
    Equal("quoting", string.Join(' ', new[] { "a", "b c", "d\"e", @"f g\", "" }.Select(WindowsProcess.Quote)), "a \"b c\" \"d\\\"e\" \"f g\\\\\" \"\"");
    ReadyTool? studio = VisualStudio.Find();
    Equal("finds Visual Studio", studio != null && studio.Env.ContainsKey("INCLUDE"), true);
    Console.WriteLine($"     {studio?.Version}");
    Equal("reads what a program needs", Imports.Of(File.ReadAllBytes(target)).Contains("KERNEL32.dll", StringComparer.OrdinalIgnoreCase) || Imports.Of(File.ReadAllBytes(target)).Any(n => n.StartsWith("api-ms-", StringComparison.OrdinalIgnoreCase)), true);
    Equal("nothing missing from a part of Windows", string.Join(' ', Imports.Missing(target, Environment.SystemDirectory)), "");
    File.Copy(target, Path.Combine(temp, "alone.exe"));
    Equal("notices a missing library", Imports.Missing(Path.Combine(temp, "alone.exe"), temp).Count > 0, true);
    foreach (string when in new[] { Moment.Any, Moment.Night, Moment.Idle })
    {
        Schedule.Set(Path.Combine(temp, "a & b", "SourceBK.exe"), new() { BuildWhen = when });
        Equal($"Windows takes the schedule, {when}", Schedule.Exists(), true);
    }
    Schedule.Remove();
    Equal("and forgets it again", Schedule.Exists(), false);
    Notice.Show("SourceBK", "A test", TimeSpan.FromSeconds(2)); // Only that it doesn't crash: nobody is there to look.
}

/// A tiny C++ project through CMake and Ninja, inside the sandbox: the question is whether compilers put up with it.
void Compiler()
{
    if (Environment.GetEnvironmentVariable("SOURCEBK_NO_COMPILER") != null) return;
    Toolbox tools = new(new Home(Path.Combine(temp, "cage home")), Library.ThisSystem);
    List<ReadyTool> ready = tools.Prepare(new Dictionary<string, string> { [windows ? "msvc" : "clang"] = "any", ["cmake"] = "any", ["ninja"] = "any", [windows ? "git-answers" : "ninja"] = "any" }, _ => { }, default);
    (BuildRoom room, LocalBuild place) = Caged("three");
    List<string> path = [];
    foreach (ReadyTool tool in ready)
    {
        foreach ((string key, string value) in tool.Env) if (key.Equals("PATH", StringComparison.OrdinalIgnoreCase)) path.AddRange(value.Split(';')); else room.Env[key] = value;
        if (tool.Folder.Length > 0) path.Insert(0, tool.Folder);
        if (tool.Root != null) room.Readable.Add(tool.Root);
    }
    room.Path.InsertRange(0, path);
    room.Env["PATH"] = string.Join(Path.PathSeparator, room.Path);
    room.Env["CC"] = windows ? "cl" : "clang";
    room.Env["CXX"] = windows ? "cl" : "clang++";
    room.Values["build"] = place.Seen(room.Program, room.Program.Build).Replace('\\', '/');
    Write(Path.Combine(room.Program.Source, "CMakeLists.txt"), "cmake_minimum_required(VERSION 3.20)\nproject(hello CXX)\nif(WIN32)\n  enable_language(RC)\n  set(extra hello.rc)\nendif()\nadd_executable(hello a.cpp b.cpp ${extra})\nif(WIN32)\n  add_executable(shows shows.cpp)\nendif()\n");
    Write(Path.Combine(room.Program.Source, "shows.cpp"), """
        #include <windows.h>
        #include <cstdio>
        int main() {
            WNDCLASSA look{}; look.lpfnWndProc = DefWindowProcA; look.hInstance = GetModuleHandleA(nullptr); look.lpszClassName = "Shows";
            ATOM known = RegisterClassA(&look);
            HWND window = CreateWindowA("Shows", "A window", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 10, 10, 300, 200, nullptr, nullptr, look.hInstance, nullptr);
            printf("class %d, window %d, error %lu, visible %d\n", known != 0, window != nullptr, GetLastError(), IsWindowVisible(window));
            fflush(stdout);
            for (MSG m; GetMessageA(&m, nullptr, 0, 0) > 0;) DispatchMessageA(&m);
            return 7;
        }
        """);
    Write(Path.Combine(room.Program.Source, "hello.rc"), "1 VERSIONINFO\nFILEVERSION 1,0,0,0\nBEGIN\nEND\n");
    Write(Path.Combine(room.Program.Source, "a.cpp"), "#include <iostream>\nint two();\nint main() { std::cout << \"built \" << two() << std::endl; }\n");
    Write(Path.Combine(room.Program.Source, "b.cpp"), "int two() { return 2; }\n");
    List<string> said = [];
    try
    {
        int configure = place.Run(room, "cmake -G Ninja -S . -B {build} -DCMAKE_BUILD_TYPE=Release", false, said.Add, default);
        int build = configure == 0 ? place.Run(room, "cmake --build {build} --verbose", false, said.Add, default) : -1;
        if (build == 0) place.Run(room, windows ? "{build}/hello.exe" : "{build}/hello", false, said.Add, default);
        Equal("CMake, Ninja and the compiler work in the sandbox", said.Contains("built 2"), true);
        if (windows && build == 0)
        {
            File.Copy(Path.Combine(room.Program.Build, "shows.exe"), Path.Combine(Directory.CreateDirectory(room.Program.Out).FullName, "shows.exe"), true);
            List<string> shown = [];
            Stopwatch clock = Stopwatch.StartNew();
            Tried? tried = place.Start(room.Program, Path.Combine(room.Program.Out, "shows.exe"), Directory.CreateDirectory(Path.Combine(room.Program.Temp, "trial")).FullName, shown.Add, default);
            Console.WriteLine($"     {string.Join(" / ", shown)}. {tried}, {string.Join("|", tried?.Windows ?? [])} after {clock.Elapsed.TotalSeconds:0.0} s");
            Equal("a window on the screen that nobody sees is noticed", (tried?.Code, string.Join('|', tried?.Windows ?? []), clock.Elapsed.TotalSeconds < 9), ((int?)null, "A window", true));
            room.Env["SOURCEBK_TAG"] = "v1.2.3";
            room.Env["SOURCEBK_COMMIT"] = "0123456789012345678901234567890123456789";
            said.Clear();
            foreach (string question in new[] { "describe --tags --always --dirty", "rev-parse --short HEAD", "log" }) place.Run(room, "git " + question, false, said.Add, default);
            Equal("a project can ask git for its version", string.Join(' ', said.Where(l => l[0] != '>')), "v1.2.3 0123456 fatal: SourceBK can't answer \"git log\" while building It ended with 128.");
            said.Add("built 2");
            room.Values["build"] += "-debug";
            configure = place.Run(room, "cmake -G Ninja -S . -B {build} -DCMAKE_BUILD_TYPE=RelWithDebInfo", false, said.Add, default);
            Equal("also with debug details", configure == 0 && place.Run(room, "cmake --build {build}", false, said.Add, default) == 0, true);
        }
        if (windows) Equal("the compiler doesn't start its reporter", File.Exists(Path.Combine(ready[0].Root ?? "", "cl.exe")) && !File.Exists(Path.Combine(ready[0].Root ?? "", "vctip.exe")), true);
        if (!said.Contains("built 2")) foreach (string line in said.TakeLast(60)) Console.WriteLine("     " + line);
    }
    finally { place.Forget(room.Program); }
}

/// <summary>What a build starts must end with it. Afterwards SourceBK works in the same folders without the cage.</summary>
void Lingering()
{
    (BuildRoom room, LocalBuild place) = Caged("lingerer");
    string live = Path.Combine(room.Program.Source, "live.txt");
    if (windows) Write(Path.Combine(room.Program.Source, "linger.cmd"),
        "@echo off\r\nstart \"\" /b cmd /d /c \"for /l %%i in (1,1,100000) do (>>live.txt echo .& ping -n 2 127.0.0.1 >nul)\"\r\nping -n 3 127.0.0.1 >nul\r\n");
    else Write(Path.Combine(room.Program.Source, "linger.sh"), "#!/bin/sh\n(i=0; while [ $i -lt 100000 ]; do echo . >> live.txt; sleep 0.3; i=$((i+1)); done) &\nsleep 1.5\n");
    long Size() => File.Exists(live) ? new FileInfo(live).Length : 0;
    try
    {
        place.Run(room, windows ? "cmd /d /c linger.cmd" : "sh linger.sh", false, _ => { }, default);
        long wrote = Size();
        Thread.Sleep(1500);
        Equal($"a helper ran (wrote {wrote} bytes)", wrote > 0, true);
        Equal("and ended with the build that started it", Size(), wrote);

        // Swapping a whole folder for a link to another one. Windows only lets a caged program link to where it may write anyway.
        string victim = room.Program.Build, sample = room.Program.Sample;
        Write(Path.Combine(victim, "own.txt"), "the user's own");
        Directory.CreateDirectory(sample);
        string seen = place.Seen(room.Program, sample);
        if (windows) Write(Path.Combine(room.Program.Source, "swap.cmd"), $"rmdir \"{seen}\"\r\nmklink /J \"{seen}\" \"{place.Seen(room.Program, victim)}\"\r\n");
        List<string> said = [];
        string swap = windows ? "cmd /d /c swap.cmd" : $"sh -c \"rmdir '{sample}'; ln -s '{victim}' '{sample}'\"";
        try { place.Run(room, swap, false, said.Add, default); Equal("a swapped folder stops the build", $"it went on: {string.Join('|', said)}", "stopped"); }
        catch (BuildProblem) { Equal("a swapped folder stops the build", Files.Linked(sample), true); }
        using (place.Enter(room.Program)) Equal("the next one starts without it", (Files.Linked(sample), File.Exists(Path.Combine(victim, "own.txt"))), (false, true));
    }
    finally { place.Forget(room.Program); }
}

/// <summary>A project whose builds only write one file.</summary>
sealed class Pretend : ISource, IBuildPlace
{
    public List<string> Tags { get; set; } = [];
    public string? Code { get; set; }
    public string? Fetched { get; private set; }
    public Dictionary<string, string> Project { get; set; } = [];
    public bool Broken { get; set; }
    public int Built { get; private set; }
    public List<string> Ran { get; } = [];     // Every command, "internet: " in front of those that had it.
    public string? Needs { get; set; }         // Without this command before it, the last step fails.
    public bool Holds { get; set; }            // Whether what was fetched stays on this PC.
    public bool Whole { get; set; } = true;    // Whether that's of any use.
    public bool Away { get; set; }             // The project can't be reached.
    public int Asked { get; private set; }     // How often something was downloaded.
    public Func<string, Tried?> Starts { get; set; } = _ => null; // What comes of starting a finished program.
    public int Started { get; set; }
    readonly HashSet<string> had = [];

    public bool Handles(string link) => true;
    public Dictionary<string, string> Ids { get; } = [];
    public Dictionary<string, string> Releases(string link, CancellationToken cancel) => Away ? throw new Problem("There's no answer.") : Tags.ToDictionary(t => t, t => Ids.GetValueOrDefault(t, "1111"));
    public bool Has(string link, string commit, string folder, string keep) => Holds && had.Contains(commit);
    public bool Again(string link, string commit, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel) => Whole;
    public Tried? Start(ProgramFolder program, string exe, string settings, Action<string> line, CancellationToken cancel) { Started++; return Starts(exe); }
    public Dictionary<string, string> Heads { get; } = []; // Branches, and the name of their newest code.
    public Dictionary<string, string> Branches(string link, CancellationToken cancel) => Heads.ToDictionary(h => h.Key, h => Versions.Id(h.Value));
    public string? Commit(string link, string id, CancellationToken cancel) => Heads.Values.Append(Code).FirstOrDefault(c => c != null && Versions.Id(c) == id);
    public string Newest(string link, string? branch, IEnumerable<string> known, CancellationToken cancel) => (branch == null ? Code : Heads.GetValueOrDefault(branch)) ?? throw new Problem(branch == null ? "There's no code." : Lang.Source.NoBranch(branch));
    public bool KeepsOld => true;
    public string Fetch(string link, string release, string? id, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (id != null && Ids.GetValueOrDefault(release, "1111") is var now && now != id) throw new Unanswered(new() { Release = release, Moved = now }, "moved");
        if (Away) throw new Problem("There's no answer.");
        Fetched = release;
        Asked++;
        had.Add("0000");
        Directory.CreateDirectory(folder);
        foreach ((string file, string text) in Project) Files.Write(Path.Combine(folder, file), text);
        return "0000";
    }

    public IReadOnlyList<string> Tracked(string folder, string keep) => [.. Project.Keys];
    public IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel)
    {
        Fetch(link, release, null, folder, folder, say, _ => { }, cancel);
        // Like the real one: a list of everything, but only the files that were asked for.
        List<System.Text.RegularExpressions.Regex> fits = wanted.Select(SourceBK.Project.Pattern).ToList();
        foreach (string file in Project.Keys.Where(f => !fits.Any(p => p.IsMatch(f)))) File.Delete(Path.Combine(folder, file));
        return Tracked(folder, folder);
    }

    public string Name => "pretend";
    public IDisposable Enter(ProgramFolder program) => Directory.CreateDirectory(program.Work) is { } ? new MemoryStream() : null!;
    public IDisposable Try(ProgramFolder program) => new MemoryStream();
    public string Seen(ProgramFolder program, string path) => path;
    public void Forget(ProgramFolder program) { }
    public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
    {
        Built++;
        List<string> words = Runner.Fill(step.Command, room.Values, room.Lists);
        Ran.Add((internet ? "internet: " : "") + string.Join(' ', words));
        if (Broken) return 1;
        if (words[0] is "npm" or "node" or "pnpm" or "yarn")
        {
            if (words[0] != "node") return words.Contains("--immutable") ? 1 : 0;
            if (Needs != null && !Ran.Any(r => r.Contains(Needs))) return 1;
            string app = Path.Combine(room.Program.Build, "app", "win-unpacked"); // As electron-builder would do it.
            Files.Write(Path.Combine(app, "box.exe"), "MZ");
            Files.Write(Path.Combine(app, "resources.pak"), "x");
            return 0;
        }
        if (words[0] == "make" && Needs != null && !Ran.Any(r => r.Contains(Needs))) return 1;
        File.WriteAllText(words[1], "program");
        return 0;
    }
}

/// <summary>Stands in for Godot: "exports" by writing the file it's asked for.</summary>
sealed class Exported(Pretend pretend) : IBuildPlace
{
    /// <summary>Makes it look as if Godot had been downloaded already.</summary>
    public static void Tools(Home home, params string[] tools)
    {
        foreach (string tool in tools)
            foreach (ToolVersion version in Toolbox.Catalog[tool].Versions)
            {
                string folder = Path.Combine(home.Tools, $"{tool}-{version.Version}");
                Files.Write(Path.Combine(folder, "x"), "x");
                foreach (string[] own in version.Get.Values.SelectMany(g => g.Add ?? []).Where(a => !a.StartsWith("own:", StringComparison.Ordinal)).Distinct().Select(a => a["bundled:".Length..].Split(" -> "))) Files.Write(Path.Combine(folder, own.ElementAtOrDefault(1) ?? Path.GetFileName(own[0])), File.ReadAllText(Path.Combine(Home.Shipped("bundled"), own[0])));
                Files.Write(Path.Combine(folder, ".fingerprints.json"), Json.Text(Files.Fingerprints(folder)));
            }
    }

    public string Name => "pretend";
    public IDisposable Enter(ProgramFolder program) => pretend.Enter(program);
    public IDisposable Try(ProgramFolder program) => pretend.Try(program);
    public string Seen(ProgramFolder program, string path) => path;
    public void Forget(ProgramFolder program) { }
    public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
    {
        if (pretend.Broken) return 1;
        List<string> words = Runner.Fill(step.Command, room.Values, room.Lists);
        pretend.Ran.Add(string.Join(' ', words));
        if (words.Contains("--export-release")) File.WriteAllText(words[^1], "program");
        return 0;
    }
}
