using System.Buffers.Binary;
using System.Text;
using SourceBK;

/// <summary>What isn't started by itself: extensions for browsers, add-ons for other programs, and fonts.</summary>
static class Used
{
    const string? No = null;
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    static string Have(string folder) => !Directory.Exists(folder) ? "" : string.Join('|', Files.List(folder).Select(f => f.Replace('\\', '/')).Where(f => f != ProgramFolder.Record).Order(StringComparer.Ordinal));

    static (string Type, string Kind, string Steps, string? GoesTo) Guess(Dictionary<string, string> files, string link = "https://example.com/someone/paint-box", string system = "windows-x64")
    {
        Recipe recipe = TypeBook.Known.Work(Guesses.Made(files, link), system);
        return (recipe.Type!, recipe.Kind, string.Join(" | ", recipe.Builds[system].Steps), recipe.Builds[system].GoesTo);
    }

    static string Manifest3(string more = "", string version = "1.0") => $$"""{ "manifest_version": 3, "name": "Dimmer", "version": "{{version}}", "background": { "service_worker": "back.js" }{{more}} }""";

    // ---- Browser extensions ----

    public static void Allowed(Action<string, object?, object?> equal)
    {
        Manifest all = Manifest.Read("""
            { // Chrome allows remarks in here
              "manifest_version": 3, "name": "Dimmer", "version": "1.2", "permissions": ["storage", "tabs", "nativeMessaging", "made-up"], "host_permissions": ["https://*.example.com/*"],
              "optional_permissions": ["history", "tabs"], "content_scripts": [{ "matches": ["*://b.org/x/*", "https://a.example.com/*"], "js": ["a.js"] }], "chrome_url_overrides": { "newtab": "tab.html" } }
            """)!;
        equal("reads what an extension may do", string.Join('|', all.Access), "instead newtab|made-up|nativeMessaging|site *.example.com|site a.example.com|site b.org|tabs");
        equal("and what it can ask for later", string.Join('|', all.Later), "history");
        equal("says it so that anyone understands", string.Join('|', Manifest.Say(all.Access)),
            string.Join('|', Lang.Extensions.OnSites(["example.com", "a.example.com", "b.org"]), "Talk to programs on your PC", Lang.Extensions.Unknown("made-up"), "See the addresses and titles of your open tabs", "Show its own page in new tabs"));
        Manifest every = Manifest.Read("""{ "manifest_version": 2, "name": "x", "version": "1", "permissions": ["<all_urls>", "https://a.com/*", "activeTab"] }""")!;
        equal("all websites are all of them", (string.Join('|', every.Access), string.Join('|', Manifest.Say(every.Access))), ("site *", Lang.Extensions.AllSites));
        equal("one of all sites isn't more", string.Join('|', Manifest.More(["site a.com", "tabs"], ["site *"])), "tabs");
        equal("one of a site's own isn't either", string.Join('|', Manifest.More(["site a.example.com", "site example.com", "site badexample.com", "site *"], ["site *.example.com"])), "site badexample.com|site *");
        equal("a web app's manifest isn't an extension's", Manifest.Read("""{ "name": "App", "start_url": "/" }""") == null && Manifest.Read("[1]") == null && Manifest.Read("oops") == null, true);
        equal("every word has something to say", Lang.Extensions.Can.All(c => c.Says.Length > 5) && Lang.Extensions.Can.Select(c => c.Word).Distinct().Count() == Lang.Extensions.Can.Length, true);
    }

    /// <summary>Real ones, in and out of Windows. Made from one that's there, under names that nothing else has.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static void InWindows(Action<string, object?, object?> equal, string temp)
    {
        Home home = new(temp);
        ProgramFolder folder = home.Program("boxes");
        Directory.CreateDirectory(folder.App);
        string[] names = ["Boxaa", "Boxab", "Boxac", "Boxad"];
        byte[] real = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf")), was = Encoding.BigEndianUnicode.GetBytes("Arial");
        foreach (string name in names)
        {
            byte[] own = [.. real], called = Encoding.BigEndianUnicode.GetBytes(name);
            for (int at = 0; own.AsSpan(at).IndexOf(was) is >= 0 and var next; at += next + was.Length) called.CopyTo(own, at + next);
            File.WriteAllBytes(Path.Combine(folder.App, $"{name}.ttf"), own);
        }
        Entry entry = new(folder, Recipe.Parse("""{ "recipe": 1, "name": "Boxes", "kind": "font", "source": "https://example.com/someone/boxes", "builds": { "any": {} } }"""), new(), new() { Version = "1.0" }, null, null);
        string There() // Each program looks once, when it starts.
        {
            using System.Diagnostics.Process one = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell", "-NoProfile -Command \"Add-Type -AssemblyName System.Drawing; ([System.Drawing.Text.InstalledFontCollection]::new().Families.Name -like 'Boxa*') -join ' '\"") { RedirectStandardOutput = true })!;
            string said = one.StandardOutput.ReadToEnd().Trim();
            one.WaitForExit();
            return said;
        }
        FontDestination fonts = new(home);
        List<string> seen = [];
        for (int round = 0; round < 3; round++)
        {
            fonts.Place(entry, new());
            seen.Add(There());
            fonts.Remove(entry);
            seen.Add(There());
        }
        equal("fonts go into Windows and leave it again", string.Join('|', seen), string.Join('|', Enumerable.Repeat($"{string.Join(' ', names)}|", 3)));
    }

    public static void Extending(Action<string, object?, object?> equal, string temp)
    {
        const string package = """{ "name": "dimmer", "description": "Dims pages", "scripts": { "test": "x", "build": "vite build", "build:firefox": "y", "build:chrome": "z" }, "devDependencies": { "@types/chrome": "1" } }""";
        equal("one that has to be built", Guess(new() { ["package.json"] = package, ["package-lock.json"] = "{}", ["src/manifest.json"] = Manifest3() }), ("Browser extension", Kinds.Extension, "npm run build:chrome", No));
        equal("one that's made with a framework has no manifest yet", Guess(new() { ["package.json"] = package.Replace("build:", "x:"), ["package-lock.json"] = "{}" }).Steps, "npm run build");
        equal("on every system", Guess(new() { ["package.json"] = package, ["package-lock.json"] = "{}", ["src/manifest.json"] = Manifest3() }, system: "linux-x64").Kind, Kinds.Extension);
        equal("one that can be used as it is", Guess(new() { ["manifest.json"] = Manifest3(), ["back.js"] = "", ["package.json"] = """{ "scripts": { "test": "x" } }""" }), ("Browser extension without a build", Kinds.Extension, "", No));
        equal("one with yarn", Guess(new() { ["package.json"] = package, ["yarn.lock"] = "# yarn lockfile v1\n" }).Steps, "yarn run build:chrome");
        equal("one with pnpm", Guess(new() { ["package.json"] = package, ["pnpm-lock.yaml"] = "lockfileVersion: '9.0'\n" }).Steps, "pnpm run build:chrome");
        equal("one that doesn't say which parts it needs", Said(() => Guess(new() { ["package.json"] = package })).Contains("npm, yarn and pnpm"), true);
        equal("a web app isn't an extension", Said(() => Guess(new() { ["package.json"] = """{ "scripts": { "build": "vite build" } }""", ["package-lock.json"] = "{}", ["public/manifest.json"] = """{ "name": "App" }""" })).Length > 0, true);

        string made = Path.Combine(temp, "made");
        Put(Path.Combine(made, "src", "manifest.json"), Manifest3().Replace("back.js", "back.ts")); Put(Path.Combine(made, "src", "back.ts"), "");
        Put(Path.Combine(made, "dist", "firefox", "manifest.json"), Manifest3()); Put(Path.Combine(made, "dist", "firefox", "back.js"), "");
        equal("the source isn't finished, and Firefox's is better than nothing", Extensions.Best(made, Files.List(made)), "dist/firefox");
        Put(Path.Combine(made, "dist", "chrome-dev", "manifest.json"), Manifest3()); Put(Path.Combine(made, "dist", "chrome-dev", "back.js"), "");
        Put(Path.Combine(made, "dist", "chrome", "manifest.json"), Manifest3()); Put(Path.Combine(made, "dist", "chrome", "back.js"), "");
        Put(Path.Combine(made, "node_modules", "x", "chrome", "manifest.json"), Manifest3()); Put(Path.Combine(made, "node_modules", "x", "chrome", "back.js"), "");
        equal("Chrome's is the one", Extensions.Best(made, Files.List(made)), "dist/chrome");
        File.Delete(Path.Combine(made, "dist", "chrome", "back.js"));
        equal("but only if it's whole", Extensions.Best(made, Files.List(made)), "dist/chrome-dev");

        // From the project into the library, and on to the next version
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["manifest.json"] = Manifest3(), ["back.js"] = "one", [".gitignore"] = "x" } };
        Library library = new(new Home(Path.Combine(temp, "library")), "windows-x64", project, project);
        library.Add(TypeBook.Known.Work(Guesses.Made(project.Project, "https://example.com/someone/dimmer"), "windows-x64"));
        Entry entry = library.Find("dimmer")!;
        library.Build(entry, "v1.0", false, _ => { }, null, default);
        entry = library.Find("dimmer")!;
        equal("it's in the library, ready to be loaded", (entry.Kind, entry.Exe, Have(entry.Folder.App), Shelf.Of(entry)), (Kinds.Extension, No, "back.js|manifest.json", Status.UpToDate));
        string data = Path.Combine(temp, "browser"), exe = Environment.ProcessPath!;
        Browser.Instead = () => [new("Chrome", Path.Combine(temp, "none.exe"), data, "chrome://extensions")];
        try
        {
            equal("no browser has it", Extensions.Loaded(entry).Count, 0);
            Put(Path.Combine(data, "Profile 2", "Secure Preferences"), """{"extensions":{"settings":{"abc":{"location":4,"path":"HERE"}}}}""".Replace("HERE", entry.Folder.App.Replace("\\", "\\\\")));
            equal("one has", string.Join(' ', Extensions.Loaded(entry).Select(b => b.Name)), "Chrome");
            Put(Path.Combine(entry.Folder.App, "_metadata", "generated_indexed_rulesets", "_ruleset1"), "x");
            equal("what the browser leaves in its folder is nobody's own", Library.Theirs(entry).Count, 0);

            Pretend newer = project;
            newer.Tags = ["v1.0", "v1.1"];
            newer.Project = new() { ["manifest.json"] = Manifest3(""", "permissions": ["cookies"], "host_permissions": ["<all_urls>"]""", "1.1"), ["back.js"] = "two" };
            string asked = Said(() => library.Build(library.Find("dimmer")!, "v1.1", false, _ => { }, null, default));
            entry = library.Find("dimmer")!;
            equal("one that wants to be allowed more waits for the user", (asked, string.Join('|', entry.Question?.Access ?? []), entry.Installed!.Version, Shelf.Of(entry)), (Lang.Extensions.WantsMore("dimmer 1.1", Manifest.Say(["cookies", "site *"])), "cookies|site *", "v1.0", Status.NeedsYou));
            library.Agree(entry);
            Browser.Instead = () => [new("Chrome", exe, data, "chrome://extensions")];
            equal("while its browser is open, it waits", (library.Build(library.Find("dimmer")!, "v1.1", false, _ => { }, null, default), File.ReadAllText(Path.Combine(entry.Folder.App, "back.js"))), (Outcome.Waiting, "one"));
            Browser.Instead = () => [new("Chrome", Path.Combine(temp, "none.exe"), data, "chrome://extensions")];
            equal("and then it goes in, in the same folder", (library.Swap(library.Find("dimmer")!), Have(entry.Folder.App), File.ReadAllText(Path.Combine(entry.Folder.App, "back.js"))), (Outcome.Installed, "back.js|manifest.json", "two"));
            equal("it isn't asked twice", library.Find("dimmer")!.Question == null, true);
            equal("it can't be locked in", Said(() => library.Lock(library.Find("dimmer")!, new())), Lang.Locked.OnlyPrograms);
            equal("and it goes without a trace", (library.Remove(library.Find("dimmer")!), Directory.Exists(entry.Folder.Root)), (No, false));
        }
        finally { Browser.Instead = null; }

        equal("out of all files, the one for Chrome", string.Join('|', Makers.Fitting([.. new[] { "dimmer-1.0-firefox.zip", "dimmer-1.0-src.zip", "dimmer-1.0.zip", "dimmer-1.0-chrome.zip", "dimmer.crx" }.Select(n => new MakersFile(n, "https://example.com/" + n, 1, null, n))], ["Dimmer"], "windows-x64", Kinds.Extension).Select(f => f.Name)), "dimmer-1.0-chrome.zip|dimmer-1.0.zip");
    }

    // ---- Add-ons ----

    public static void Adding(Action<string, object?, object?> equal, string temp)
    {
        const string plugin = "[plugin]\nname=\"Talker\"\ndescription=\"Dialogs\"\nversion=\"1.0\"\n";
        equal("a Godot add-on with a game to show it", Guess(new() { ["project.godot"] = "", ["addons/paint_box/plugin.cfg"] = plugin, ["addons/gut/plugin.cfg"] = plugin }), ("Godot add-on", Kinds.AddOn, "", "godot"));
        equal("a game with the add-ons of others is a game", Guess(new() { ["project.godot"] = "config/name=\"Cave\"\nconfig/features=PackedStringArray(\"4.7\")\n", ["addons/gut/plugin.cfg"] = plugin }).Type, "Godot");
        equal("without a game, any will do", Guess(new() { ["addons/talker/plugin.cfg"] = plugin }).GoesTo, "godot");
        equal("Blender's new way", Guess(new() { ["blender_manifest.toml"] = "schema_version = \"1.0.0\"\nid = \"boxes\"\nname = \"Boxes\"\n", ["__init__.py"] = "" }), ("Blender add-on", Kinds.AddOn, "", "blender"));
        equal("and its old one", Guess(new() { ["__init__.py"] = "import bpy\nbl_info = {\n  \"name\": \"Boxes\",\n}\n" }).GoesTo, "blender");
        equal("Krita", Guess(new() { ["ref/ref.desktop"] = "[Desktop Entry]\nServiceTypes=Krita/PythonPlugin\nX-KDE-Library=ref\nName=Ref\n" }).GoesTo, "krita");
        equal("Aseprite", Guess(new() { ["package.json"] = """{ "name": "more-palettes", "contributes": { "palettes": [ { "id": "x" } ] } }""" }).GoesTo, "aseprite");
        equal("VS Code", Guess(new() { ["package.json"] = """{ "name": "x", "engines": { "vscode": "^1.90.0" }, "contributes": { "themes": [] } }""", ["package-lock.json"] = """{ "node_modules/@vscode/vsce": { "version": "3.6.0" } }""" }).Steps, "node node_modules/@vscode/vsce/vsce package --allow-missing-repository --skip-license --allow-star-activation -o {out}/paint-box.vsix");

        string Laid(Dictionary<string, string> files, string name)
        {
            string at = Path.Combine(temp, "lay");
            Files.Delete(at);
            foreach ((string file, string text) in files) Put(Path.Combine(at, file), text);
            Laid laid = AddonDestination.Arrange(at, name, null);
            return $"{laid.Host.Id} {laid.Place}: {Have(at)}";
        }
        equal("Godot wants it in \"addons\"", Laid(new() { ["demo/addons/talker/plugin.cfg"] = plugin, ["demo/addons/talker/a.gd"] = "", ["README.md"] = "" }, "talker"), "godot : addons/talker/a.gd|addons/talker/plugin.cfg");
        equal("Blender by its id", Laid(new() { ["blender_manifest.toml"] = "id = \"boxes\"", ["__init__.py"] = "", ["tests/x.py"] = "", [".github/x"] = "" }, "blender-boxes"), "blender {appdata}/Blender Foundation/Blender/*/extensions/user_default: boxes/__init__.py|boxes/blender_manifest.toml");
        equal("the old way by the project's name", Laid(new() { ["__init__.py"] = "bl_info = {}" }, "Blender-Boxes"), "blender {appdata}/Blender Foundation/Blender/*/scripts/addons: blender_boxes/__init__.py");
        equal("one file is enough", Laid(new() { ["boxes.py"] = "bl_info = {}", ["README.md"] = "" }, "x"), "blender {appdata}/Blender Foundation/Blender/*/scripts/addons: boxes.py");
        equal("Krita in two places", Laid(new() { ["p/ref.desktop"] = "ServiceTypes=Krita/PythonPlugin\nX-KDE-Library=ref\n", ["p/ref/__init__.py"] = "", ["p/ref/ref.action"] = "" }, "x"), "krita {appdata}/krita: actions/ref.action|pykrita/ref.desktop|pykrita/ref/__init__.py|pykrita/ref/ref.action");
        const string vault = """{ "id": "daily-notes", "name": "Daily notes", "version": "1.0.0", "minAppVersion": "1.5.0" }""";
        equal("Obsidian is one that a plugin describes", Laid(new() { ["manifest.json"] = vault, ["main.js"] = "", ["main.ts"] = "", ["styles.css"] = "", ["package.json"] = "{}" }, "x"), "obsidian : .obsidian/plugins/daily-notes/main.js|.obsidian/plugins/daily-notes/manifest.json|.obsidian/plugins/daily-notes/styles.css");
        equal("without what it's made of, it's none", Said(() => Laid(new() { ["manifest.json"] = vault, ["main.ts"] = "" }, "x")), Lang.Addons.None(null));
        equal("Kodi is another", Laid(new() { ["addon.xml"] = "<?xml version=\"1.0\"?>\n<addon id=\"plugin.video.birds\" name=\"Birds\" version=\"1.0\">", ["resources/a.png"] = "", [".git"] = "" }, "x"), "kodi {appdata}/Kodi/addons: plugin.video.birds/addon.xml|plugin.video.birds/resources/a.png");
        equal("an extension for Chrome isn't one for Obsidian", Said(() => Laid(new() { ["manifest.json"] = """{ "manifest_version": 3, "id": "x" }""", ["main.js"] = "" }, "x")), Lang.Addons.None(null));
        equal("their projects are known", (Guess(new() { ["manifest.json"] = vault, ["package.json"] = """{ "scripts": { "build": "node esbuild.config.mjs production" } }""", ["package-lock.json"] = "{}" }).GoesTo, Guess(new() { ["addon.xml"] = "<addon id=\"plugin.video.birds\" name=\"Birds\">" }).GoesTo), ("obsidian", "kodi"));
        equal("parts in C++ have to be there", Said(() => Laid(new() { ["addons/fast/plugin.cfg"] = plugin, ["addons/fast/fast.gdextension"] = "windows.release.x86_64 = \"res://addons/fast/bin/fast.windows.dll\"\n" }, "fast")), Lang.Addons.NeedsBuilding);
        equal("and then it's fine", Laid(new() { ["addons/fast/plugin.cfg"] = plugin, ["addons/fast/bin/fast.windows.dll"] = "", ["addons/fast/fast.gdextension"] = "windows.release.x86_64 = \"res://addons/fast/bin/fast.windows.dll\"\n" }, "fast").StartsWith("godot", StringComparison.Ordinal), true);

        // Into two of the user's projects
        string one = Path.Combine(temp, "one"), two = Path.Combine(temp, "two"), other = Path.Combine(temp, "other");
        foreach (string game in new[] { one, two }) Put(Path.Combine(game, "project.godot"), "");
        Directory.CreateDirectory(other);
        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["addons/talker/plugin.cfg"] = plugin, ["addons/talker/a.gd"] = "one", ["addons/talker/old/b.gd"] = "b" } };
        Library library = new(new Home(Path.Combine(temp, "library")), "windows-x64", project, project);
        library.Add(TypeBook.Known.Work(Guesses.Made(project.Project, "https://example.com/someone/talker"), "windows-x64"));
        Entry Now() => library.Find("talker")!;
        library.Build(Now(), "v1.0", false, _ => { }, null, default);
        string States() => string.Join(' ', library.Places(Now()).Select(p => $"{p.Name}:{p.State}"));
        equal("nobody but the user knows which project", (Now().Kind, AddonDestination.HostOf(Now())?.Id, library.Places(Now()).Count), (Kinds.AddOn, "godot", 0));
        equal("not into just any folder", Said(() => library.Into(Now(), other, true)), Lang.Addons.NoProject(other, "Godot"));
        library.Into(Now(), one, true);
        equal("into one project", (States(), Have(one)), ("one:Yes", "addons/talker/a.gd|addons/talker/old/b.gd|addons/talker/plugin.cfg|project.godot"));
        Put(Path.Combine(two, "addons", "talker", "a.gd"), "the user's own");
        equal("what isn't from SourceBK stays", (Said(() => library.Into(Now(), two, true)), File.ReadAllText(Path.Combine(two, "addons", "talker", "a.gd")), Have(two)), (Lang.Addons.Foreign(Path.Combine(two, "addons", "talker", "a.gd")), "the user's own", "addons/talker/a.gd|project.godot"));
        library.Into(Now(), two, true, true);
        equal("unless the user wants that", (States(), File.ReadAllText(Path.Combine(two, "addons", "talker", "a.gd"))), ("one:Yes two:Yes", "one"));

        project.Tags = ["v1.0", "v1.1"];
        project.Project = new() { ["addons/talker/plugin.cfg"] = plugin, ["addons/talker/a.gd"] = "two" };
        Put(Path.Combine(one, "addons", "talker", "mine.gd"), "mine");
        Files.Delete(Now().Folder.Source);
        library.Build(Now(), "v1.1", false, _ => { }, null, default);
        equal("a new version goes into both", (States(), File.ReadAllText(Path.Combine(one, "addons", "talker", "a.gd")), File.ReadAllText(Path.Combine(two, "addons", "talker", "a.gd"))), ("one:Yes two:Yes", "two", "two"));
        equal("what it doesn't have anymore goes, and what's the user's stays", Have(one), "addons/talker/a.gd|addons/talker/mine.gd|addons/talker/plugin.cfg|project.godot");
        library.Into(Now(), two, false);
        equal("out of one project", (States(), Have(two), Directory.Exists(Path.Combine(two, "addons"))), ("one:Yes", "project.godot", false));
        Files.Delete(Path.Combine(one, "addons"));
        equal("it's noticed if someone removed it", States(), "one:Gone");
        library.Into(Now(), one, true);
        library.Remove(Now());
        equal("uninstalled, it's nowhere", Have(one), "project.godot");

        // One that goes into a program's own folder, for each version of it
        string roaming = Path.Combine(temp, "roaming"), blender = Path.Combine(roaming, "Blender Foundation", "Blender");
        IReadOnlyList<(string, string)> was = Backups.Homes;
        Backups.Homes = [("{appdata}", roaming)];
        try
        {
            foreach (string version in new[] { "3.6", "4.5", "5.1", "5.10" }) Directory.CreateDirectory(Path.Combine(blender, version));
            Pretend boxes = new() { Tags = ["v1"], Project = new() { ["blender_manifest.toml"] = "schema_version = \"1.0.0\"\nid = \"boxes\"\nname = \"Boxes\"\n", ["__init__.py"] = "x" } };
            library = new(new Home(Path.Combine(temp, "library 2")), "windows-x64", boxes, boxes);
            library.Add(TypeBook.Known.Work(Guesses.Made(boxes.Project, "https://example.com/someone/boxes"), "windows-x64"));
            library.Build(library.Find("boxes")!, "v1", false, _ => { }, null, default);
            equal("it goes into the newest version by itself, and not into one that's too old", string.Join(' ', library.Places(library.Find("boxes")!).Select(p => $"{p.Name}:{p.State}")), "Blender 5.10:Yes Blender 5.1:No Blender 4.5:No");
            equal("in the place where Blender looks", File.Exists(Path.Combine(blender, "5.10", "extensions", "user_default", "boxes", "__init__.py")), true);
            Put(Path.Combine(blender, "5.10", "extensions", "user_default", "boxes", "__pycache__", "x.pyc"), "");
            library.Remove(library.Find("boxes")!);
            equal("and leaves nothing there", Have(roaming), "");
        }
        finally { Backups.Homes = was; }
    }

    // ---- Fonts ----

    /// <summary>The least that a font file needs to be told apart: its names, and something to draw.</summary>
    static byte[] Font(string family, string style, bool curves = false)
    {
        (int Id, string Text)[] names = [(1, family), (2, style), (4, style == "Regular" ? family : $"{family} {style}")];
        List<byte> table = [], texts = [];
        void Two(List<byte> to, int value) { to.Add((byte)(value >> 8)); to.Add((byte)value); }
        Two(table, 0); Two(table, names.Length); Two(table, 6 + names.Length * 12);
        foreach ((int id, string text) in names)
        {
            byte[] letters = Encoding.BigEndianUnicode.GetBytes(text);
            foreach (int value in new[] { 3, 1, 0x409, id, letters.Length, texts.Count }) Two(table, value);
            texts.AddRange(letters);
        }
        table.AddRange(texts);
        byte[] file = new byte[12 + 32 + 4 + table.Count];
        BinaryPrimitives.WriteUInt32BigEndian(file, curves ? 0x4F54544Fu : 0x00010000u);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(4), 2);
        void Tag(int at, string tag, int offset, int length) { Encoding.ASCII.GetBytes(tag).CopyTo(file, at); BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(at + 8), (uint)offset); BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(at + 12), (uint)length); }
        Tag(12, curves ? "CFF " : "glyf", 44, 4);
        Tag(28, "name", 48, table.Count);
        table.ToArray().CopyTo(file, 48);
        return file;
    }

    public static void Fonts(Action<string, object?, object?> equal, string temp)
    {
        void Make(string file, byte[] bytes) { string at = Path.Combine(temp, "all", file); Directory.CreateDirectory(Path.GetDirectoryName(at)!); File.WriteAllBytes(at, bytes); }
        string all = Path.Combine(temp, "all");
        Make("fonts/ttf/Box-Bold.ttf", Font("Box", "Bold"));
        equal("reads what a font is called", Face.Read(Path.Combine(all, "fonts/ttf/Box-Bold.ttf")), new Face("Box", "Bold", "Box Bold", false));
        byte[] broken = Font("Box", "Bold");
        BinaryPrimitives.WriteUInt32BigEndian(broken.AsSpan(28 + 12), 0xFFFFFFF0);
        Make("broken/Box.ttf", broken); Make("broken/Web.ttf", [.. "wOF2"u8, .. new byte[60]]); Make("broken/Short.ttf", [0, 1, 0, 0]);
        equal("a broken one is none", (Face.Read(Path.Combine(all, "broken/Box.ttf")), Face.Read(Path.Combine(all, "broken/Web.ttf")), Face.Read(Path.Combine(all, "broken/Short.ttf"))), ((Face?)null, (Face?)null, (Face?)null));
        Make("fonts/ttf/Box-Regular.ttf", Font("Box", "Regular")); Make("fonts/otf/Box-Regular.otf", Font("Box", "Regular", true)); Make("fonts/variable/Box[wght].ttf", Font("Box", "Regular")); Make("fonts/webfonts/Box.woff2", [1]); Make("tests/Other.ttf", Font("Other", "Regular"));
        equal("one file for each style", string.Join('|', FontDestination.Best(all, Files.List(all)).Select(f => f.File)), "fonts/ttf/Box-Regular.ttf|fonts/ttf/Box-Bold.ttf");
        Make("fonts/variable/Line[wght].ttf", Font("Line", "Regular"));
        equal("the variable one if there's nothing else", string.Join('|', FontDestination.Best(all, Files.List(all)).Select(f => f.Face.Name)), "Box|Box Bold|Line");

        (string type, string kind, string steps, _) = Guess(new() { ["sources/Box.glyphs"] = "", ["sources/Box Italic.glyphs"] = "", ["sources/old/Box.glyphs"] = "", ["fonts/ttf/Box.ttf"] = "" });
        equal("a font is built from what it was drawn in", (type, kind, steps.Split(" | ").Length, steps.Contains("\"sources/Box Italic.glyphs\" -i"), steps.Contains("old")), ("Font", Kinds.Font, 4, true, false));
        equal("a font that's only there as a font", Guess(new() { ["fonts/ttf/Box.ttf"] = "", ["OFL.txt"] = "" }), ("Finished font", Kinds.Font, "", No));
        equal("a program's own font doesn't make it one", Said(() => Guess(new() { ["fonts/Other.ttf"] = "", ["main.py"] = "" })).Length > 0, true);
        equal("also if the program is further down", Said(() => Guess(new() { ["app/Box/Box.App/Box.App.csproj"] = "", ["app/Box/Box.sln"] = "", ["browser/manifest.json"] = Manifest3(), ["browser/back.js"] = "" })).Contains("doesn't recognize") || Guess(new() { ["app/Box/Box.App/Box.App.csproj"] = "", ["app/Box/Box.sln"] = "", ["browser/manifest.json"] = Manifest3(), ["browser/back.js"] = "" }).Kind == Kinds.App, true);
        equal("nor does an extension or an add-on that a program brings along", (Guess(new() { ["CMakeLists.txt"] = "project(Box)\nadd_executable(Box main.c)", ["browser/manifest.json"] = Manifest3(), ["browser/back.js"] = "", ["export/__init__.py"] = "bl_info = {" }, system: "windows-x64").Kind), Kinds.App);

        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["fonts/ttf/x"] = "", ["OFL.txt"] = "terms" } };
        Library library = new(new Home(Path.Combine(temp, "library")), "linux-x64", project, project); // Not for this system, so that nothing gets into Windows.
        library.Add(Recipe.Parse("""{ "recipe": 1, "name": "Box", "kind": "font", "source": "https://example.com/someone/box", "builds": { "any": {} } }"""));
        equal("without a font in it, that's said", Said(() => library.Build(library.Find("box")!, "v1.0", false, _ => { }, null, default)), Lang.Fonts.None);
        if (OperatingSystem.IsWindows()) InWindows(equal, Path.Combine(temp, "windows"));
    }
}
