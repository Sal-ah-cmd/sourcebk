using SourceBK;

/// <summary>What happens when a build fails: where it stopped, what could help, the report, and steps of the user's own.</summary>
static class Fixings
{
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    /// <summary>Says something for each command, and fails where it's told to.</summary>
    sealed class Talking : IBuildPlace
    {
        public Dictionary<string, (int Code, string[] Says)> On { get; } = [];
        public List<string> Ran { get; } = [];
        public string? Refuses { get; set; }
        public string Name => "talking";
        public IDisposable Enter(ProgramFolder program) { Directory.CreateDirectory(program.Work); return new MemoryStream(); }
        public IDisposable Try(ProgramFolder program) => new MemoryStream();
        public string Seen(ProgramFolder program, string path) => path;
        public void Forget(ProgramFolder program) { }
        public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
        {
            Ran.Add((internet ? "internet: " : "") + step.Command);
            line($"> {step.Command}");
            string word = step.Command.Split(' ')[0];
            (int code, string[] says) = On.GetValueOrDefault(word, (0, []));
            foreach (string one in says) line(one.Replace("{source}", room.Program.Source));
            if (internet && Refuses != null) room.Refused.Add(Refuses);
            if (code == 0 && word is "pack" or "make") File.WriteAllText(Path.Combine(room.Program.Out, "box.exe"), "MZ");
            return code;
        }
    }

    const string Three = """{"recipe":1,"name":"Box","source":"https://example.com/someone/box","builds":{"any":{"tools":{},"get":["fetch parts"],"steps":["prepare","make all","pack"],"start":"box.exe"} } }""";

    public static void Stops(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["readme.md"] = "x" } };
        Talking place = new();
        Library Open() => new(new Home(temp), "windows-x64", place, project);
        Library library = Open();
        library.Look(library.Add(Recipe.Parse(Three)));
        string Build(string release = "v1.0") => Said(() => library.Build(library.Find("box")!, release, false, _ => { }, null, default, true));

        place.On["make"] = (2, ["compiling a.c", "{source}/a.c:3: error: no such thing, ask anna@example.com", "esbuild@0.25.3 is fine"]);
        equal("it fails", Build().Contains("make all"), true);
        library = Open(); // As after a restart.
        Stop? stop = library.Find("box")!.Stopped;
        equal("where it stopped is kept", $"{stop?.Release} {stop?.Part} {stop?.Step} {stop?.Command}", "v1.0 steps 1 make all");
        equal("with what was said", stop!.Said.Contains("make all"), true);
        equal("the step's own words", string.Join('|', Report.Said(library.Find("box")!, stop)).Contains("compiling a.c|"), true);
        equal("and nothing of the ones before it", Report.Said(library.Find("box")!, stop)[0], "> make all");

        string report = Report.Of(library, library.Find("box")!, stop);
        equal("the report says where", report.Contains(Lang.Fixing.StoppedAt(2, 3, "make all")), true);
        equal("what it's about", report.Contains("Box 1.0") && report.Contains("https://example.com/someone/box"), true);
        equal("and the line that matters", report.Contains("/a.c:3: error: no such thing"), true);
        equal("no folder of the user is in it", report.Contains(Path.GetFullPath(temp)) || report.Contains(Path.GetFullPath(temp).Replace('\\', '/')), false);
        equal("and no mail address", report.Contains("anna@"), false);
        equal("but a package keeps its version", report.Contains("esbuild@0.25.3"), true);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 3) equal("nor the user's own folder", Report.Clean($"at {home}{Path.DirectorySeparatorChar}notes.txt, {home.Replace('\\', '/')}/x", temp).Contains(home), false);
        equal("a long one is cut in the middle", Long(library.Find("box")!, stop), (40, true));

        Files.Delete(library.Find("box")!.Folder.Work); // With it goes what was downloaded.
        place.On["fetch"] = (1, ["getaddrinfo ENOTFOUND files.example.com"]);
        Build();
        stop = library.Find("box")!.Stopped;
        equal("a step that downloads", $"{stop?.Part} {stop?.Step} {stop?.Command}", "get 0 fetch parts");
        equal("isn't told to go online", Help.For(stop!, ["getaddrinfo ENOTFOUND files.example.com"], new Dictionary<string, string>()), null);
        place.On.Clear();
        place.On["pack"] = (0, []);
        equal("once it works", Build(), "");
        equal("nothing is left of that", (library.Find("box")!.Stopped, File.Exists(library.Find("box")!.Folder.Stopped)), ((Stop?)null, false));
        project.Away = true;
        project.Tags.Add("v1.1");
        Build("v1.1");
        equal("no internet isn't a step that failed", library.Find("box")!.Stopped, null);
        project.Away = false;
        place.On["make"] = (2, []);
        Build();
        equal("one is there again", library.Find("box")!.Stopped != null, true);
        library.Remove(library.Find("box")!, new());
        equal("and goes with the program", File.Exists(Path.Combine(new Home(temp).Program("box").Root, "stopped.json")), false);
    }

    static (int, bool) Long(Entry entry, Stop stop)
    {
        string log = File.ReadAllText(entry.Folder.Log);
        File.AppendAllLines(entry.Folder.Log, Enumerable.Range(0, 500).Select(i => $"12:00:00 line {i}"));
        List<string> said = Report.Said(entry, stop);
        File.WriteAllText(entry.Folder.Log, log);
        return (said.Count - 1, said[^1] == "line 499" && said[0] == "> make all");
    }

    public static void Helps(Action<string, object?, object?> equal)
    {
        Stop stop = new() { Part = Stop.Steps, Step = 1, Command = "npm run build" };
        Dictionary<string, string> tools = new() { ["node"] = "24" };
        Help? For(params string[] said) => Help.For(stop, said, tools);
        foreach (string away in new[] { "Error: getaddrinfo ENOTFOUND github.com", "fatal: unable to access 'https://github.com/a/b/': Could not resolve host: github.com", "error NU1301: Unable to load the service index", "npm error code EAI_AGAIN" })
            equal($"wants the internet: {away[..18]}", For("fine so far", away)?.Online, true);
        foreach ((string said, string tool) in new[]
        {
            ("'cmake' is not recognized as an internal or external command,", "cmake"), ("/bin/sh: 1: ninja: not found", "ninja"), ("Error: spawn python ENOENT", "python"), ("'cl.exe' is not recognized as an internal or external command", "msvc"),
            (Lang.Build.NeedsTool("cmake"), "cmake"), ("make: command not found", "w64devkit"), ("Error: Could not find any Python installation to use", "python"), ("gyp ERR! find VS Could not find any Visual Studio installation to use", "msvc"), ("'rm' is not recognized as an internal or external command,", "w64devkit"),
        }) equal($"needs {tool}", For(said)?.Tool, tool);
        equal("one that SourceBK doesn't have", (For("'frobnicate' is not recognized as an internal or external command")?.Text, For("'frobnicate' is not recognized as an internal or external command")?.Tool), (Lang.Fixing.NeedsOther("frobnicate"), (string?)null));
        equal("one that's there already isn't offered again", For("'npm' is not recognized as an internal or external command")?.Tool, null);
        equal("a header that's missing isn't a tool", For("fatal error C1083: Cannot open include file: 'zlib.h': No such file or directory"), null);
        equal("a drive where nothing can be linked", For("[EPERM] EPERM: operation not permitted, symlink 'B:\\source\\a' -> 'B:\\source\\node_modules\\a'")?.Text, Lang.Fixing.NoLinks);
        equal("nothing to say about a plain error", For("src/a.ts(3,1): error TS2304: Cannot find name 'x'."), null);
    }

    public static void Reads(Action<string, object?, object?> equal)
    {
        Recipe recipe = Recipe.Parse(Three);
        OwnSteps Read(string tools = "", string get = "", string steps = "make", string set = "", string start = "") => OwnSteps.Read(tools, get, steps, set, start, recipe, "windows-x64");
        OwnSteps own = Read("node 24\r\n\r\n  CMake any  ", "npm ci", "try: online: in web: npm run a\nmake -j {jobs} {out}", "MODE = release\nEMPTY=", "bin\\box.exe");
        equal("tools", string.Join('|', own.Tools.Select(t => $"{t.Key} {t.Value}")), "node 24|cmake any");
        equal("commands", $"{string.Join('|', own.Get)} / {string.Join('|', own.Steps)}", "npm ci / try: online: in web: npm run a|make -j {jobs} {out}");
        Step step = own.Steps[0];
        equal("a command with everything in front", (step.MayFail, step.Online, step.Folder, step.Command), (true, true, "web", "npm run a"));
        equal("variables", string.Join('|', own.Set.Select(t => $"{t.Key}={t.Value}")), "MODE=release|EMPTY=");
        equal("the program", own.Start, "bin/box.exe");
        equal("a tool that isn't there", Said(() => Read(tools: "nodde 24")), Lang.Fixing.NoTool("nodde", OwnSteps.Known()));
        equal("not one of SourceBK's own", Said(() => Read(tools: "door")), Lang.Fixing.NoTool("door", OwnSteps.Known()));
        equal("a version that isn't there", Said(() => Read(tools: "cmake 1.0")).StartsWith("There's no cmake 1.0.", StringComparison.Ordinal), true);
        equal("a variable without a value", Said(() => Read(set: "just words")), Lang.Fixing.BadVariable("just words"));
        equal("a blank that nothing fills", Said(() => Read(steps: "make {prefix}")), Lang.Fixing.NoBlank("prefix", OwnSteps.Always));
        equal("no command that builds", Said(() => Read(steps: " \n")), Lang.Fixing.NoSteps);
        equal("only the word in front", Said(() => Read(steps: "make\ntry: ")), Lang.Fixing.EmptyStep("try:"));
        equal("also with several", Said(() => Read(get: "online: in web:")), Lang.Fixing.EmptyStep("online: in web:"));
        equal("a program outside of its folder", Said(() => Read(start: "../../Windows/cmd.exe")).Length > 0, true);
        equal("a tool's own folder can be used", Read(tools: "cmake any", steps: "make {cmake}").Steps.Count, 1);

        BuildEntry build = recipe.Builds["any"];
        equal("internet for one step", string.Join('|', OwnSteps.Online(build, 1).Steps), "prepare|online: make all|pack");
        equal("which keeps what it had in front", OwnSteps.Online(build with { Steps = [new("try: in \"a b\": make")] }, 0).Steps[0].Run, "try: online: in \"a b\": make");
        equal("not twice", OwnSteps.Online(build with { Steps = [new("online: make")] }, 0).Steps[0].Run, "online: make");
        equal("one more tool", OwnSteps.With(build, "cmake").Tools["cmake"], "any");
    }

    public static void Owns(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["project.godot"] = "config/name=\"Box\"\nconfig/features=PackedStringArray(\"4.7\")\n", ["export_presets.cfg"] = "name=\"Win 64\"\nplatform=\"Windows Desktop\"" } };
        Home home = new(temp);
        Exported.Tools(home, "godot", "godot-templates", "door");
        Talking place = new();
        Library library = new(home, "windows-x64", place, project);
        Entry entry = library.Look(library.Add(library.WorkOut("https://example.com/someone/box", _ => { }, default).Recipe)).Entry;
        Recipe first = entry.Recipe;
        string Build(string release, string id = "box") { place.Ran.Clear(); return Said(() => library.Build(library.Find(id)!, release, false, _ => { }, null, default, true)); }

        OwnSteps own = OwnSteps.Read("", "", "prepare\nonline: make it", "", "box.exe", entry.Recipe, "windows-x64");
        entry = library.Way(entry, own);
        equal("built the user's way", (Build("v1.0"), string.Join('|', place.Ran)), ("", "prepare|internet: make it"));
        project.Tags.Add("v1.1");
        project.Project["project.godot"] = project.Project["project.godot"].Replace("4.7", "4.8");
        library.Look(library.Find("box")!);
        equal("a new version, too, without asking", (Build("v1.1"), string.Join('|', place.Ran)), ("", "prepare|internet: make it"));
        project.Project.Remove("project.godot");
        project.Tags.Add("v1.2");
        library.Look(library.Find("box")!);
        equal("and one that SourceBK wouldn't recognize anymore", (Build("v1.2"), string.Join('|', place.Ran)), ("", "prepare|internet: make it"));
        project.Project["project.godot"] = "config/name=\"Box\"\nconfig/features=PackedStringArray(\"4.7\")\n";

        place.Refuses = "files.example.com";
        place.On["make"] = (1, []);
        Build("v1.2");
        equal("a site that isn't known is asked about", string.Join('|', library.Find("box")!.Question?.Sites ?? []), "files.example.com");
        (place.Refuses, _) = (null, place.On.Remove("make"));

        // Another version next to it is built the same way, and its way back is its own.
        Entry copy = library.Beside(library.Find("box")!, "Box old", false, c => c with { Version = "v1.0" });
        library.Look(copy);
        equal("a copy has the same steps", (Build("v1.0", "box-old"), string.Join('|', place.Ran)), ("", "prepare|internet: make it"));
        copy = library.Way(library.Find("box-old")!, null);
        equal("taken back, it's still the copy", (copy.Id, copy.Choices.Steps, copy.Recipe.For("windows-x64")!.Steps[0].Run == first.For("windows-x64")!.Steps[0].Run), ("box-old", (OwnSteps?)null, true));

        // From another PC. What the steps were before isn't taken along, because nobody has seen it there.
        string file = Path.Combine(temp, "library.sourcebk");
        Taking.Save(library, file, false, _ => { }, default);
        Taken taken = Taking.Read(file, "windows-x64").Taken;
        TakenProgram there = taken.Programs.First(p => p.Recipe.Id == "box");
        equal("own steps go along to another PC", (there.Choices.Steps?.Steps.Count ?? 0, there.Choices.Steps?.Before), (2, (Recipe?)null));

        entry = library.Way(library.Find("box")!, null);
        equal("back to SourceBK's own", (entry.Choices.Steps, entry.Recipe.For("windows-x64")!.Steps[0].Run), ((OwnSteps?)null, first.For("windows-x64")!.Steps[0].Run));
        library.Change(entry, c => c with { Steps = own with { Before = null } });
        entry = library.Way(library.Find("box")!, null);
        equal("without the ones from before, the next build works them out", entry.Choices.Steps, null);

        // A project that SourceBK doesn't recognize at all.
        Recipe bare = new() { Name = "Odd", Source = "https://example.com/someone/odd" };
        library.Look(library.Add(OwnSteps.Read("", "", "make it", "", "box.exe", bare, "windows-x64").Into(bare, "windows-x64")));
        equal("steps for a project that isn't recognized", (Build("v1.2", "odd"), string.Join('|', place.Ran)), ("", "make it"));
    }
}
