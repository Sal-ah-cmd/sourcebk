using System.IO.Compression;
using System.Text;
using SourceBK;

/// <summary>The finished programs that makers publish: which file is the right one, and taking it instead of building.</summary>
static class Taker
{
    const string? No = null;
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    static MakersFile F(string name, long size = 30 << 20) => new(name, "https://example.com/" + name, size, null, "1");
    static string Best(string project, params string[] files) => Makers.Pick(new("v1.0", false, [.. files.Select(f => F(f))]), [project], "windows-x64", null)?.Name ?? "";

    /// <summary>Names as projects really use them.</summary>
    public static void Names(Action<string, object?, object?> equal)
    {
        equal("furnace", Best("Furnace", "furnace-0.6.8.3-linux-x86_64.AppImage", "furnace-0.6.8.3-linux-x86_64.tar.gz", "furnace-0.6.8.3-mac-arm64.dmg", "furnace-0.6.8.3-mac-x86_64.dmg", "furnace-0.6.8.3-win32.zip", "furnace-0.6.8.3-win32-xp.zip", "furnace-0.6.8.3-win64.zip"), "furnace-0.6.8.3-win64.zip");
        equal("pixelorama", Best("Pixelorama", "Pixelorama-Linux-64bit.tar.gz", "Pixelorama-Linux-ARM64.tar.gz", "Pixelorama-Mac.dmg", "Pixelorama-Web.zip", "Pixelorama-Windows-32bit.zip", "Pixelorama-Windows-64bit.zip", "Pixelorama-Windows-64bit-setup.exe"), "Pixelorama-Windows-64bit.zip");
        equal("blockbench", Best("Blockbench", "Blockbench_5.0.7.AppImage", "Blockbench_5.0.7.deb", "Blockbench_arm64_5.0.7.dmg", "Blockbench_x64_5.0.7.exe", "Blockbench_x64_5.0.7.exe.blockmap", "Blockbench_x64_5.0.7_portable.exe", "latest.yml"), "Blockbench_x64_5.0.7_portable.exe");
        equal("only its source", Best("Aseprite", "Aseprite-v1.3.16-Source.zip"), "");
        equal("godot", Best("Godot", "Godot_v4.6-stable_android_editor.aab", "Godot_v4.6-stable_export_templates.tpz", "Godot_v4.6-stable_linux.x86_64.zip", "Godot_v4.6-stable_macos.universal.zip", "Godot_v4.6-stable_mono_win64.zip", "Godot_v4.6-stable_web_editor.zip", "Godot_v4.6-stable_win32.exe.zip", "Godot_v4.6-stable_win64.exe.zip", "Godot_v4.6-stable_windows_arm64.exe.zip", "godot-4.6-stable.tar.xz", "SHA512-SUMS.txt"), "Godot_v4.6-stable_win64.exe.zip");
        equal("ripgrep", Best("ripgrep", "ripgrep-15.1.0-aarch64-apple-darwin.tar.gz", "ripgrep-15.1.0-x86_64-pc-windows-gnu.zip", "ripgrep-15.1.0-x86_64-pc-windows-msvc.zip", "ripgrep-15.1.0-x86_64-pc-windows-msvc.zip.sha256", "ripgrep-15.1.0-x86_64-unknown-linux-musl.tar.gz", "ripgrep-15.1.0-i686-pc-windows-msvc.zip") is var rg && rg.Contains("x86_64-pc-windows"), true);
        equal("an installer alone", Best("Tiled", "Tiled-1.11.2_Linux_Qt-6_x86_64.AppImage", "Tiled-1.11.2_macOS-11+.zip", "Tiled-1.11.2_Windows-10+_x86_64-setup.exe", "Tiled-1.11.2_Windows-10+_x86_64.msi"), "");
        equal("a plain name, and nothing says for what", Best("Demo", "Demo-1.2.zip"), "Demo-1.2.zip");
        equal("a plain name next to others that do", Best("Demo", "Demo-1.2.zip", "Demo-1.2-linux.zip"), "");
        equal("one program", Best("jq", "jq-linux-amd64", "jq-macos-arm64", "jq-windows-amd64.exe", "jq-windows-i386.exe", "jq-1.8.1.zip"), "jq-windows-amd64.exe");
        equal("ARM isn't for this PC", Best("Demo", "demo-windows-arm64.zip"), "");
        equal("on an ARM PC it is", Makers.Pick(new("v1", false, [F("demo-windows-arm64.zip"), F("demo-windows-x64.zip")]), ["Demo"], "windows-arm64", null)?.Name, "demo-windows-arm64.zip");
        equal("on Linux", string.Join(' ', Makers.Fitting([F("demo-linux-x64.tar.gz"), F("demo-windows-x64.zip"), F("demo.exe"), F("demo-macos.zip")], ["Demo"], "linux-x64").Select(f => f.Name)), "demo-linux-x64.tar.gz");
        equal("symbols and debug builds", Best("Demo", "demo-win64-debug.zip", "demo-win64-symbols.zip", "demo-win64-pdb.zip"), "");
        equal("a word in the program's own name", Best("Setup Studio", "Setup-Studio-2.0-win64.zip"), "Setup-Studio-2.0-win64.zip");
        equal("the one with windows, not the server", Best("Demo", "demo-server-win64.zip", "demo-win64.zip", "demo-cli-win64.zip"), "demo-win64.zip");
        equal("names without their versions", string.Join(' ', new[] { "Pixelorama-Windows-64bit.zip", "Pixelorama-Windows-32bit.zip", "furnace-0.6.8.3-win64.zip", "npp.8.9.9.1.portable.x64.zip", "Blockbench_5.2.4_portable.exe", "audacity-win-3.7.9-64bit.zip", "tool_v12_windows_x86_64.zip", "app1.2.3.zip", "app-qt6-2.0.zip", "Godot_v4.8-stable_win64.exe.zip" }.Select(Makers.Like)),
            "Pixelorama-Windows-64bit.zip Pixelorama-Windows-32bit.zip furnace-#-win64.zip npp.#.portable.x64.zip Blockbench_#_portable.exe audacity-win-#-64bit.zip tool_#_windows_x86_#.zip app#.zip app-qt6-#.zip Godot_#-stable_win64.exe.zip");
        MakersRelease next = new("v2.0", false, [F("demo-2.0-win64.zip"), F("demo-server-2.0-win64.zip")]);
        equal("the one that was picked before", Makers.Pick(next, ["Demo"], "windows-x64", Makers.Like("demo-server-1.9.1-win64.zip"))?.Name, "demo-server-2.0-win64.zip");
        equal("one that isn't there anymore", Makers.Pick(next, ["Demo"], "windows-x64", "demo-mono-#-win64.zip")?.Name, "demo-2.0-win64.zip");
        equal("said to be only an installer", (Makers.OnlyInstaller(new("v1", false, [F("Tiled-1.11_Windows_x64.msi")]), ["Tiled"], "windows-x64"), Makers.OnlyInstaller(new("v1", false, [F("Tiled-1.11-macos-installer.zip")]), ["Tiled"], "windows-x64")), (true, false));
    }

    static byte[] Zip(params (string Name, string Text)[] files)
    {
        MemoryStream all = new();
        using (ZipArchive zip = new(all, ZipArchiveMode.Create, true))
            foreach ((string name, string text) in files) { using StreamWriter to = new(zip.CreateEntry(name).Open()); to.Write(text); }
        return all.ToArray();
    }

    static string Print(byte[] bytes) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));

    public static void Works(Action<string, object?, object?> equal, string temp)
    {
        var (get, fetch, ask, start) = (Makers.Get, Makers.Fetch, SourceCheck.Get, Makers.Start);
        Dictionary<string, byte[]> server = [];
        string releases = "[]";
        int downloads = 0;
        Makers.Get = (url, _) => url.StartsWith("https://api.github.com/", StringComparison.Ordinal) ? Encoding.UTF8.GetBytes(releases) : server.GetValueOrDefault(url) ?? throw new Problem("There's no answer.");
        Makers.Fetch = (file, to, far, _) => { downloads++; File.WriteAllBytes(to, server[file.Url]); far(1, 1); return Files.Hash(to); };
        Makers.Start = (_, _) => throw new Problem("There's no answer.");
        SourceCheck.Get = (_, _) => throw new Problem("There's no answer.");
        try { Work(); }
        finally { (Makers.Get, Makers.Fetch, SourceCheck.Get, Makers.Start) = (get, fetch, ask, start); Makers.Forget(); }

        // One release, as GitHub describes it.
        string Release(string tag, bool early, params (string Name, byte[] Bytes, string? Digest)[] files)
        {
            foreach ((string name, byte[] bytes, _) in files) server[$"https://github.com/a/demo/releases/download/{tag}/{name}"] = bytes;
            return $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":{{(early ? "true" : "false")}},"published_at":"2026-01-01T00:00:00Z","assets":[{{string.Join(',', files.Select((f, i) => $$"""{"id":{{i + tag.Length * 100}},"name":"{{f.Name}}","size":{{f.Bytes.Length}},"digest":{{(f.Digest == null ? "null" : $"\"sha256:{f.Digest}\"")}},"updated_at":"2026-01-01T00:00:00Z","browser_download_url":"https://github.com/a/demo/releases/download/{{tag}}/{{f.Name}}"}"""))}}]}""";
        }
        void Say(params string[] all) { releases = $"[{string.Join(',', all)}]"; Makers.Forget(); }

        void Work()
        {
            Pretend project = new() { Tags = ["v1.0", "v1.1"], Holds = true };
            Home home = new(temp);
            Exported.Tools(home, "godot");
            Library library = new(home, "windows-x64", new Exported(project), project);
            const string link = "https://github.com/a/demo";
            Recipe recipe = Recipe.Parse($$$"""{"recipe":1,"name":"Demo","source":"{{{link}}}","builds":{"windows-x64":{"tools":{"godot":"4.8"},"steps":["godot --export-release {out}/demo.exe"],"start":"demo.exe"} } }""");

            byte[] first = Zip(("demo-1.1/demo.exe", "theirs 1.1"), ("demo-1.1/data/a.txt", "a"), ("demo-1.1/.sourcebk.json", "{}")), old = Zip(("demo.exe", "theirs 1.0"));
            equal("nothing published", (library.Offers(recipe).Count, Said(() => library.Look(library.Take(library.Add(recipe), true)))), (0, Lang.Makers.None("Demo")));
            string one = Release("v1.1", false, ("demo-1.1-win64.zip", first, Print(first)), ("demo-1.1-linux.tar.gz", old, null)), two = Release("v1.0", false, ("demo-1.0-win64.zip", old, null));
            Say(Release("v1.2-pre", false, ("demo-1.2-win64.zip", old, null)), Release("v1.2", true, ("demo-1.2-win64.zip", old, null)), one, two, Release("v0.9", false, ("source.zip", old, null)));
            equal("what there is", string.Join('|', library.Offers(recipe).Select(o => $"{o.Release.Release} {o.File.Name}")), "v1.2-pre demo-1.2-win64.zip|v1.1 demo-1.1-win64.zip|v1.0 demo-1.0-win64.zip");

            // Built here first
            Entry entry = library.Take(library.Find("demo")!, false);
            (entry, _) = library.Look(entry);
            library.Build(entry, "v1.1", false, _ => { }, null, default);
            entry = library.Find("demo")!;
            equal("built here", (entry.Installed!.File, File.ReadAllText(entry.Exe!), Library.Newer(entry)), (No, "program", No));

            // Then theirs, with the same number
            entry = library.Take(entry, true);
            equal("that's not the one in use anymore", (Library.Have(entry), entry.Choices.Latest), (No, No));
            (entry, List<string> all) = library.Look(entry);
            equal("what can be taken", string.Join(' ', all), "v1.2-pre v1.1 v1.0");
            equal("the same number is another program", (Library.Newer(entry), library.Due(entry, all, true)), ("v1.1", "v1.1"));
            List<string> log = [];
            equal("takes it", library.Build(entry, "v1.1", false, _ => { }, log.Add, default), Outcome.Installed);
            entry = library.Find("demo")!;
            equal("it's theirs", (entry.Installed!.File, entry.Installed.Proven == true, entry.Installed.Commit, File.ReadAllText(entry.Exe!), entry.Installed.Start), ("demo-1.1-win64.zip", true, "sha256:" + Print(first), "theirs 1.1", "demo.exe"));
            equal("with everything in it, but not a record of someone else's", (File.Exists(Path.Combine(entry.Folder.App, "data", "a.txt")), entry.Installed.Files.Count), (true, 2));
            equal("it's said where it's from", log.Exists(l => l == "That's the one that its site published"), true);
            equal("nothing is newer now", (Library.Newer(entry), library.Build(entry, "v1.1", false, _ => { }, null, default)), (No, Outcome.UpToDate));
            equal("times for building aren't for downloads", Times.Of(entry.Folder).Quick == null || Times.Of(entry.Folder).Quick!.Stages.All(s => !s.Name.Contains("demo-1.1-win", StringComparison.Ordinal)), true);

            // The very same once more needs no internet
            int had = downloads;
            string was = releases;
            releases = "nothing";
            Makers.Forget();
            equal("the same again from this PC", (library.Build(entry, "v1.1", false, _ => { }, null, default, true), downloads - had, library.Find("demo")!.Installed!.Proven == true), (Outcome.Installed, 0, true));
            releases = was;
            Makers.Forget();

            // Back to the one that was built here
            entry = library.Find("demo")!;
            equal("the one before was built here", (entry.Previous!.File, Library.Had(entry)), (No, No));
            string to = library.GoBack(ref entry);
            equal("going back means building again", (to, entry.Choices.Makers, library.Build(entry, to, false, _ => { }, null, default), File.ReadAllText(library.Find("demo")!.Exe!)), ("v1.1", false, Outcome.Installed, "program"));
            entry = library.Find("demo")!;
            to = library.GoBack(ref entry);
            equal("and the other way around", (to, entry.Choices.Makers, entry.Choices.Like, library.Build(entry, to, false, _ => { }, null, default), File.ReadAllText(library.Find("demo")!.Exe!)), ("v1.1", true, "demo-#-win64.zip", Outcome.Installed, "theirs 1.1"));

            // A file that was swapped after it came out
            byte[] bad = Zip(("demo.exe", "something else"));
            Say(Release("v1.1", false, ("demo-1.1-win64.zip", bad, Print(bad))), two);
            entry = library.Find("demo")!;
            Files.Delete(Path.Combine(entry.Folder.Given, "makers"));
            Question? asked = null;
            try { library.Build(entry, "v1.1", false, _ => { }, null, default, true); } catch (Unanswered ex) { asked = ex.Question; }
            equal("another file in its place is asked about", (asked?.Release, asked?.Moved?.StartsWith("demo-1.1-win64.zip ", StringComparison.Ordinal) == true, File.ReadAllText(entry.Exe!)), ("v1.1", true, "theirs 1.1"));
            library.Agree(library.Find("demo")!);
            equal("and goes in once the user agrees", (library.Build(library.Find("demo")!, "v1.1", false, _ => { }, null, default, true), File.ReadAllText(library.Find("demo")!.Exe!)), (Outcome.Installed, "something else"));

            // One that isn't what the site says, and one with a list next to it
            Say(Release("v1.3", false, ("demo-1.3-win64.zip", first, Print(old))));
            (entry, _) = library.Look(library.Find("demo")!);
            equal("the wrong file isn't used", (Said(() => library.Build(entry, "v1.3", false, _ => { }, null, default)), library.Find("demo")!.Installed!.Version), (Lang.Makers.WrongFile("demo-1.3-win64.zip"), "v1.1"));
            byte[] sums = Encoding.UTF8.GetBytes($"{Print(old)}  other.zip\n{Print(first).ToUpperInvariant()} *demo-1.4-win64.zip\n");
            Say(Release("v1.4", false, ("demo-1.4-win64.zip", first, null), ("SHA256SUMS", sums, null)));
            (entry, _) = library.Look(library.Find("demo")!);
            library.Build(entry, "v1.4", false, _ => { }, null, default);
            equal("a list of its makers counts, too", (library.Find("demo")!.Installed!.Version, library.Find("demo")!.Installed!.Proven == true), ("v1.4", true));
            Say(Release("v1.5", false, ("demo-1.5-win64.zip", first, null)));
            (entry, _) = library.Look(library.Find("demo")!);
            library.Build(entry, "v1.5", false, _ => { }, null, default);
            equal("without either, that's said", (library.Find("demo")!.Installed!.Version, library.Find("demo")!.Installed!.Proven == false), ("v1.5", true));
            equal("only the last download stays", Directory.GetDirectories(Path.Combine(entry.Folder.Given, "makers")).Length, 1);

            // Not a program, or an installer that doesn't say so
            Say(Release("v1.6", false, ("demo-1.6-win64.zip", Zip(("readme.txt", "x")), null)));
            (entry, _) = library.Look(library.Find("demo")!);
            equal("no program in it", (Said(() => library.Build(entry, "v1.6", false, _ => { }, null, default)), library.Find("demo")!.Waiting?.Version), (Lang.Makers.NoProgram("demo-1.6-win64.zip"), No));
            Say(Release("v1.7", false, ("demo-1.7-win64.exe", Encoding.Unicode.GetBytes(new string('x', 1 << 20) + "JR.Inno.Setup"), null)));
            (entry, _) = library.Look(library.Find("demo")!);
            equal("an installer isn't taken", Said(() => library.Build(entry, "v1.7", false, _ => { }, null, default)), Lang.Makers.IsInstaller("demo-1.7-win64.exe"));
            Makers.Start = (file, _) => server[file.Url][..Math.Min(server[file.Url].Length, 4 << 20)];
            byte[] hidden = Encoding.Unicode.GetBytes("JR.Inno.Setup"), before = Zip(("demo.exe", "1.6"));
            Say(Release("v1.7.1", false, ("demo-win64.exe", hidden, null)), Release("v1.7", false, ("demo-win64.exe", hidden, null)), Release("v1.6.1", false, ("demo-1.6.1-win64.zip", before, null)));
            equal("one that shows at its beginning isn't even offered", (string.Join(' ', library.Offers(recipe).Select(o => o.Release.Release)), library.OnlyInstaller(recipe, default)), ("v1.6.1", true));
            Say(Release("v1.7.1", false, ("demo-win64.exe", hidden, null)), Release("v1.6.1", false, ("demo-1.6.1-win64.zip", before, null)).Replace("2026-01-01", "2014-01-01"));
            equal("and then nor is something from long ago", library.Offers(recipe).Count, 0);
            Say(Release("v1.8", false, ("demo-1.8-win64_portable.exe", Encoding.ASCII.GetBytes("Nullsoft.NSIS.exehead"), null)));
            (entry, _) = library.Look(library.Find("demo")!);
            library.Build(entry, "v1.8", false, _ => { }, null, default);
            equal("a single program gets a name that stays", library.Find("demo")!.Installed!.Start?.ToLowerInvariant(), "demo.exe");
            byte[] trap = Zip(("../../trap.txt", "x"), ("demo.exe", "x"));
            Say(Release("v1.9", false, ("demo-1.9-win64.zip", trap, null)));
            (entry, _) = library.Look(library.Find("demo")!);
            equal("a zip that leads out isn't unpacked", (Said(() => library.Build(entry, "v1.9", false, _ => { }, null, default)), Directory.GetFiles(temp, "trap.txt", SearchOption.AllDirectories).Length), (Lang.Source.LeadsOut, 0));

            // Ahead of its turn
            byte[] later = Zip(("demo.exe", "theirs 1.9.1"));
            Say(Release("v1.9.1", false, ("demo-1.9.1-win64.zip", later, Print(later))));
            had = downloads;
            string origin = """{"id":7,"full_name":"a/demo","owner":{"login":"a","id":1}}""";
            SourceCheck.Get = (_, _) => Encoding.UTF8.GetBytes(origin);
            library.Change(library.Find("demo")!, c => c with { Origin = "github.com 7 1", Keeper = "a", Version = null });
            origin = origin.Replace("\"id\":1", "\"id\":2");
            equal("nothing is downloaded from someone who took it over, also not ahead", (Said(() => library.Ahead(library.Find("demo")!, null, _ => { }, default)).Length > 0, downloads - had), (true, 0));
            origin = origin.Replace("\"id\":2", "\"id\":1");
            equal("otherwise it's here before its turn", (library.Ahead(library.Find("demo")!, null, _ => { }, default), downloads - had, library.Find("demo")!.Installed!.Version), ("v1.9.1", 1, "v1.8"));
            library.Build(library.Find("demo")!, "v1.9.1", false, _ => { }, null, default);
            equal("and the build takes that one", (downloads - had, File.ReadAllText(library.Find("demo")!.Exe!), library.Find("demo")!.Installed!.Proven == true), (1, "theirs 1.9.1", true));
            SourceCheck.Get = (_, _) => throw new Problem("There's no answer.");

            // Pointing, and another PC
            entry = library.Point(library.Find("demo")!, recipe with { Source = "https://github.com/b/demo" }, null);
            equal("another address is built here again", (entry.Choices.Makers, entry.Choices.Prints.Count, Library.PointedFrom(entry)), (false, 0, link));
            (entry, _) = library.PointBack(entry);
            equal("and back it's theirs again", (entry.Choices.Makers, entry.Choices.Prints.Count > 0), (true, true));

            // A project that SourceBK can't build
            Say(Release("v2.0", false, ("tool-2.0-win64.zip", old, null)));
            Recipe only = library.Unbuilt("https://github.com/a/tool");
            equal("has a recipe without steps", (only.Name, only.Type, only.For("windows-x64")), ("Tool", Makers.Only, null as BuildEntry));
            entry = library.Add(only, null);
            (entry, _) = library.Look(entry);
            library.Build(entry, "v2.0", false, _ => { }, null, default);
            entry = library.Find("tool")!;
            equal("and is there all the same", (entry.Installed!.Version, entry.Recipe.Type, Said(() => library.Take(entry, false))), ("v2.0", Makers.Only, Lang.Makers.CantBuild("Tool")));
            string file = Path.Combine(temp, "x.sourcebk");
            Taking.Save(library, file, false, _ => { }, default);
            (Taken taken, List<string> left) = Taking.Read(file, "windows-x64");
            equal("both can go to another PC", (string.Join(' ', taken.Programs.Select(p => $"{p.Recipe.Id} {p.Choices.Makers}")), left.Count), ("demo True tool True", 0));
            Library other = new(new(Path.Combine(temp, "other")), "windows-x64", new Exported(project), project);
            Taking.Bring(other, file, taken, ["demo", "tool"], false, false);
            equal("and come from their makers there", (other.Find("tool")!.Choices.Makers, other.Find("demo")!.Choices.Makers), (true, true));
            equal("a recipe without steps from a file isn't built", Said(() => other.Build(other.Change(other.Find("tool")!, c => c with { Makers = false }), "v2.0", false, _ => { }, null, default)), Lang.Recipe.NotHere("Tool"));
        }
    }
}
