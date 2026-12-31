using System.Text.RegularExpressions;
using SourceBK;

/// <summary>What SourceBK doesn't do without asking, and where it says things.</summary>
static partial class Asking
{
    static string Said(Action action)
    {
        try { action(); return "nothing"; }
        catch (Problem ex) { return ex.GetType().Name; }
    }

    static Outcome Build(Library library, string id, string release) => library.Build(library.Find(id)!, release, false, _ => { }, null, default);

    public static void Steps(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["project.godot"] = "config/name=\"Box\"\nconfig/features=PackedStringArray(\"4.7\")\n", ["export_presets.cfg"] = "name=\"Win 64\"\nplatform=\"Windows Desktop\"" } };
        Home home = new(temp);
        Exported.Tools(home, "godot", "godot-templates");
        Library library = new(home, "windows-x64", new Exported(project), project);
        Entry entry = library.Look(library.Add(library.WorkOut("https://example.com/someone/box", _ => { }, default).Recipe)).Entry;
        equal("built the way the user has seen", Build(library, "box", "v1.0"), Outcome.Installed);

        // A number may change. That's a newer Godot.
        project.Tags.Add("v1.1");
        project.Project["project.godot"] = project.Project["project.godot"].Replace("4.7", "4.8");
        library.Look(library.Find("box")!);
        equal("another number isn't another way", Build(library, "box", "v1.1"), Outcome.Installed);

        // Another command isn't run before the user has seen it.
        project.Tags.Add("v1.2");
        project.Project["export_presets.cfg"] = "name=\"Win 64 --script other.gd\"\nplatform=\"Windows Desktop\"";
        entry = library.Change(library.Look(library.Find("box")!).Entry, c => c with { WaitDays = 0 });
        project.Ran.Clear();
        library.Settings = new() { WaitForFullScreen = false };
        List<News> news = Checker.Run(library, _ => { }, default);
        entry = library.Find("box")!;
        equal("the background check says that it needs an answer", string.Join('|', news.Select(n => n.Title)), Lang.News.NeedsYou("Box 1.2"));
        equal("nothing was run, and the old one is still there", (project.Ran.Count, entry.Installed?.Version), (0, "v1.1"));
        equal("it's asked once, not every few hours", Checker.Run(library, _ => { }, default).Count, 0);
        equal("the question stays", entry.Question?.Release, "v1.2");
        (List<string> fresh, List<string> gone) = entry.Recipe.Changes(entry.Question!.Steps!, "windows-x64");
        equal("only the command that's different is shown", (fresh.Count, gone.Count, fresh[0].Contains("other.gd"), gone[0].Contains("other.gd")), (1, 1, true, false));
        library.Agree(entry);
        equal("once agreed to, it's built", (Build(library, "box", "v1.2"), library.Find("box")!.Question == null), (Outcome.Installed, true));

        // Both ways are known now, so going back and forth doesn't ask again.
        project.Project["export_presets.cfg"] = "name=\"Win 64\"\nplatform=\"Windows Desktop\"";
        equal("back to one that was seen before", library.Build(library.Find("box")!, "v1.0", false, _ => { }, null, default, true), Outcome.Installed);
    }

    public static void Moved(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0"] };
        Library library = new(new Home(temp), null, project, project);
        string start = OperatingSystem.IsWindows() ? "test.exe" : "test";
        library.Look(library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["make {out}/{{start}}"],"start":"{{start}}" } } }""")));
        Build(library, "test", "v1.0");
        project.Tags.Add("v1.1");
        library.Look(library.Find("test")!);
        project.Ids["v1.1"] = "2222";
        library.Look(library.Find("test")!);
        equal("a release that was changed after it came out isn't built", Said(() => Build(library, "test", "v1.1")), nameof(Unanswered));
        Entry entry = library.Find("test")!;
        equal("the old one stays", (entry.Installed!.Version, entry.Question!.Moved), ("v1.0", "2222"));
        library.Agree(entry);
        equal("unless the user wants it", Build(library, "test", "v1.1"), Outcome.Installed);
        project.Ids["v1.1"] = "3333";
        equal("changed once more, it's asked once more", Said(() => library.Build(library.Find("test")!, "v1.1", false, _ => { }, null, default, true)), nameof(Unanswered));

        // Taken back, then out again as something else.
        project.Tags.Add("v1.2");
        library.Look(library.Find("test")!);
        project.Tags.Remove("v1.2");
        library.Look(library.Find("test")!);
        project.Tags.Add("v1.2");
        project.Ids["v1.2"] = "4444";
        library.Look(library.Find("test")!);
        equal("taking a release back in between doesn't help", Said(() => Build(library, "test", "v1.2")), nameof(Unanswered));
    }

    const string Package = """{ "scripts": { "start": "electron .", "postinstall": "patch-package", "dist": "npm run a && electron-builder" }, "devDependencies": { "install": "^1.0.0", "electron-builder": "^26.0.0", "electron": "^40.0.0" } }""";

    static string Lock(string more) => $$"""
        { "packages": {
          "node_modules/electron": { "version": "40.1.2", "dev": true, "hasInstallScript": true, "bin": { "electron": "cli.js" } },
          "node_modules/electron-builder": { "version": "26.15.7", "dev": true, "bin": { "x": "y" } },
          "node_modules/plain": { "version": "1.0.0", "license": "MIT" },
          {{more}}
          "node_modules/last": { "version": "3.0.0" } } }
        """;

    public static void Scripts(Action<string, object?, object?> equal, string temp)
    {
        const string sound = """
            "node_modules/a/node_modules/@tiny/sound-box": {
              "version": "2.1.0-beta.3",
              "resolved": "https://registry.npmjs.org/x.tgz",
              "hasInstallScript": true,
              "dependencies": { "b": "1" }
            },
            """;
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["package.json"] = Package, ["package-lock.json"] = Lock(sound) } };
        Home home = new(temp);
        Exported.Tools(home, "node");
        Library library = new(home, "windows-x64", project, project);
        Recipe recipe = library.WorkOut("https://example.com/someone/box", _ => { }, default).Recipe;
        BuildEntry entry = recipe.Builds["windows-x64"];
        equal("parts are downloaded without running their scripts", string.Join('|', entry.Get), "npm ci --no-audit --no-fund --ignore-scripts");
        equal("the project's own go on, without internet", entry.Steps[0].Run, "try: npm run postinstall");
        equal("and it's known which parts have some", entry.Scripts?.Run, "npm rebuild @tiny/sound-box@2.1.0-beta.3");
        equal("a project without any", Guesses.Work(new() { ["package.json"] = Package, ["package-lock.json"] = Lock("") }).Scripts, null);

        library.Look(library.Add(recipe));
        string files = Path.Combine(home.Program("box").Downloads, "electron"), url = entry.Files["electron"].From;
        Files.Write(Path.Combine(files, "electron.exe"), "x"); // As if it had been downloaded before.
        Files.Write(files + ".txt", "print " + url);
        project.Needs = "npm rebuild";
        equal("it doesn't build without them", Said(() => Build(library, "box", "v1.0")), nameof(BuildProblem));
        equal("they weren't run", project.Ran.Any(r => r.Contains("npm rebuild")), false);
        equal("the user is asked", library.Find("box")!.Question?.Scripts, entry.Scripts!.Run);
        equal("electron-builder does it by itself meanwhile", project.Ran.Any(r => r.Contains("-c.npmRebuild=true")), true);
        project.Ran.Clear();
        library.Agree(library.Find("box")!);
        equal("then they are", Build(library, "box", "v1.0"), Outcome.Installed);
        equal("with internet, and nothing else is", string.Join('|', project.Ran.Where(r => r.StartsWith("internet: ", StringComparison.Ordinal))), "internet: npm ci --no-audit --no-fund --ignore-scripts|internet: npm rebuild @tiny/sound-box@2.1.0-beta.3");
        equal("and electron-builder leaves them alone", project.Ran.Any(r => r.Contains("-c.npmRebuild=false")), true);

        // Allowed was one version of them. A stolen account would put its own into the next one.
        project.Tags.Add("v1.1");
        project.Project["package-lock.json"] = Lock(sound.Replace("2.1.0-beta.3", "2.1.1"));
        library.Look(library.Find("box")!);
        project.Ran.Clear();
        equal("newer scripts are asked about first", (Said(() => Build(library, "box", "v1.1")), project.Ran.Count), (nameof(Unanswered), 0));
        equal("by name and version", library.Find("box")!.Question?.Scripts, "npm rebuild @tiny/sound-box@2.1.1");
    }

    /// <summary>The lists of yarn and pnpm don't say which parts bring scripts. That only shows once they're here.</summary>
    public static void Later(Action<string, object?, object?> equal, string temp)
    {
        string look = Path.Combine(temp, "look");
        foreach ((string file, string text) in new Dictionary<string, string>
        {
            ["node_modules/plain/package.json"] = """{ "name": "plain", "version": "1.0.0", "scripts": { "test": "x" } }""", ["node_modules/esbuild/package.json"] = """{ "name": "esbuild", "version": "1.0.0", "scripts": { "postinstall": "x" } }""",
            ["node_modules/@tiny/sound-box/package.json"] = """{ "name": "@tiny/sound-box", "version": "2.1.0-beta.3", "scripts": { "install": "x" } }""", ["node_modules/@tiny/sound-box/lib/node_modules/no/package.json"] = """{ "name": "no", "version": "1.0.0", "scripts": { "install": "x" } }""",
            ["node_modules/plain/node_modules/deep/package.json"] = """{ "name": "deep", "version": "3.0.0" }""", ["node_modules/plain/node_modules/deep/binding.gyp"] = "{}", ["apps/one/node_modules/other/package.json"] = """{ "name": "other", "version": "1.2.3", "scripts": { "preinstall": "x" } }""",
            ["node_modules/bad/package.json"] = """{ "name": "--global", "version": "1.0.0", "scripts": { "install": "x" } }""", ["node_modules/worse/package.json"] = """{ "name": "worse", "version": "1 && x", "scripts": { "install": "x" } }""", ["node_modules/broken/package.json"] = "{",
            ["node_modules/.bin/x"] = "", ["node_modules/lists/package.json"] = """{ "name": ["x"], "scripts": [] }""",
        }) Files.Write(Path.Combine(look, file), text);
        equal("packages that want to run something", string.Join(' ', Packages.WithScripts(look)), "@tiny/sound-box@2.1.0-beta.3 deep@3.0.0 other@1.2.3");

        string Part(string version) => $$"""{ "name": "sound", "version": "{{version}}", "scripts": { "install": "x" } }""";
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["package.json"] = Package, ["pnpm-lock.yaml"] = "lockfileVersion: '9.0'\n\npackages:\n\n  electron@40.1.2:\n    x: 1\n", ["node_modules/sound/package.json"] = Part("1.0.0") } };
        Home home = new(Path.Combine(temp, "home"));
        Exported.Tools(home, "node", "pnpm");
        Library library = new(home, "windows-x64", project, project);
        Recipe recipe = library.WorkOut("https://example.com/someone/box", _ => { }, default).Recipe;
        library.Look(library.Add(recipe));
        string files = Path.Combine(home.Program("box").Downloads, "electron");
        Files.Write(Path.Combine(files, "electron.exe"), "x");
        Files.Write(files + ".txt", "print " + recipe.Builds["windows-x64"].Files["electron"].From);
        project.Needs = "npm rebuild";
        equal("it doesn't build without them", Said(() => Build(library, "box", "v1.0")), nameof(BuildProblem));
        equal("the user is asked, by name and version", library.Find("box")!.Question?.Scripts, "npm rebuild sound@1.0.0");
        equal("nothing of them has run", project.Ran.Any(r => r.Contains("rebuild")), false);
        project.Ran.Clear();
        library.Agree(library.Find("box")!);
        equal("then they do", Build(library, "box", "v1.0"), Outcome.Installed);
        equal("with internet, and nothing else does", string.Join('|', project.Ran.Where(r => r.StartsWith("internet: ", StringComparison.Ordinal))), "internet: pnpm install --frozen-lockfile --ignore-scripts|internet: npm rebuild sound@1.0.0");
        equal("electron-builder leaves them alone", project.Ran.Any(r => r.Contains("-c.npmRebuild=false")), true);
        project.Tags.Add("v1.1");
        project.Project["node_modules/sound/package.json"] = Part("1.0.1");
        void Other() => File.Delete(Path.Combine(home.Program("box").Given, "parts.txt")); // Here every version is the same commit.
        Other();
        library.Look(library.Find("box")!);
        project.Ran.Clear();
        equal("other ones are asked about before they run", (Said(() => Build(library, "box", "v1.1")), string.Join('|', project.Ran)), (nameof(Unanswered), "internet: pnpm install --frozen-lockfile --ignore-scripts"));
        equal("by name and version, too", library.Find("box")!.Question?.Scripts, "npm rebuild sound@1.0.1");
        library.Agree(library.Find("box")!);
        equal("and go on from there", Build(library, "box", "v1.1"), Outcome.Installed);
        project.Tags.Add("v1.2");
        project.Project["node_modules/sound/package.json"] = """{ "name": "sound", "version": "1.0.2" }""";
        project.Needs = null;
        Other();
        library.Look(library.Find("box")!);
        project.Ran.Clear();
        equal("a version without any needs no answer", (Build(library, "box", "v1.2"), project.Ran.Any(r => r.Contains("rebuild"))), (Outcome.Installed, false));
    }

    [GeneratedRegex("""\$?"(?:[A-Z][a-z']+|\{[^}"]*\})(?:'s)? [a-z]""")] private static partial Regex Sentence();
    [GeneratedRegex("""(?:Ui\.(?:Text|Quiet|Title|Heading|Button|Setting|Switch|Note)|Problem|News|SetName|Progress|say\(new)\(\$?"[^"]*[A-Za-z]{2}""")] private static partial Regex Shown();

    /// <summary>What isn't said to people: names that Windows or a compiler want, texts to look for in a project, and the name of the app.</summary>
    static readonly string[] Fine = ["\"SourceBK build\"", "with SDK {sdk}", "\"Second start\"", "\"Permission is hereby", "$\"SourceBK {SelfUpdate.Version}\"", "is still here\""];

    /// <summary>All text is in Lang.cs. This finds what was written somewhere else.</summary>
    public static void Texts(Action<string, object?, object?> equal)
    {
        string? repo = AppContext.BaseDirectory;
        while (repo != null && !File.Exists(Path.Combine(repo, "Directory.Build.props"))) repo = Path.GetDirectoryName(repo);
        string[] files = [.. Directory.GetFiles(Path.Combine(repo!, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/obj/") && Path.GetFileName(f) != "Lang.cs")];
        equal("finds the code", files.Length > 30, true);
        foreach (string file in files)
            foreach ((int number, string line) in File.ReadLines(file).Index())
            {
                string code = line.TrimStart();
                if (code.StartsWith("//", StringComparison.Ordinal) || code.Contains("log(", StringComparison.OrdinalIgnoreCase) || Fine.Any(line.Contains)) continue;
                code = Regex.Replace(Regex.Replace(code, "//[^\"]*$", ""), "[{][^{}]*[}]", "{}");
                if (Sentence().IsMatch(code) || Shown().IsMatch(code)) equal($"{Path.GetFileName(file)}, line {number + 1}, has a text that belongs into Lang.cs", code, "");
            }
    }
}
