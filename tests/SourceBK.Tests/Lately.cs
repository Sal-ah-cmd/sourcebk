using System.Text;
using SourceBK;

/// <summary>What SourceBK remembers of what it did, projects that are only watched, fixes that aren't released yet, and good moments to build.</summary>
static class Lately
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    // ---- History ----

    public static void History(Action<string, object?, object?> equal, string temp)
    {
        Home home = new(Path.Combine(temp, "home"));
        History history = new(home);
        equal("nothing at first", history.All().Count, 0);
        history.Add(new() { What = Did.Installed, Program = "demo", Name = "Demo \"one\"\n  two", To = "v1.0", Put = [new(Trace.Opens, ".x")] });
        history.Add(new() { What = Did.Checks, Put = [new(Trace.Task, "SourceBK updates")], Alone = true });
        File.AppendAllText(home.History, "{ \"what\": \"cut o");
        File.AppendAllText(home.History, "\n{\"format\":99,\"what\":\"newer\"}\n");
        history.Add(new() { What = Did.Removed, Program = "demo", Name = "Demo" });
        List<Happened> all = history.All();
        equal("the last first, without what nobody can read", string.Join(' ', all.Select(h => h.What)), "removed checks installed");
        equal("one line for each, whatever is in its name", (File.ReadAllLines(home.History).Length, all[2].Name, all[2].Put[0]), (5, "Demo \"one\"\n  two", new Trace(Trace.Opens, ".x")));
        equal("each can be told from the others", (all.Select(h => h.Id).Distinct().Count(), all.All(h => h.Id.Length == 12 && h.Date > DateTimeOffset.UtcNow.AddMinutes(-1))), (3, true));
        for (int i = 0; i < 6; i++) history.Add(new() { What = Did.Changed, Name = new string('x', 100_000), To = $"{i}" });
        equal("it doesn't grow forever, and the newest stay", (new FileInfo(home.History).Length < 512 << 10, history.All()[0].To), (true, "5"));
        history.Clear();
        equal("it can be emptied", (history.All().Count, File.Exists(home.History)), (0, false));

        Happened done = new() { Put = [new(Trace.Menu, "Demo"), new(Trace.Opens, ".a"), new(Trace.Command, "demo"), new(Trace.Path, "C:\\x")], Taken = [new(Trace.Desktop, "Demo")] };
        string Can(params (string What, string Where)[] now) => string.Join(' ', done.Put.Concat(done.Taken).Where(t => Library.Undoes(done, t, [.. now.Select(n => new Trace(n.What, n.Where))])).Select(t => t.What));
        equal("what's still as it was left can be taken back", Can((Trace.Menu, "Demo"), (Trace.Opens, ".a"), (Trace.Command, "demo"), (Trace.Path, "C:\\x")), "menu opens command desktop");
        equal("also if Windows opens those files with something else by now", Can((Trace.Offers, ".a")), "opens desktop");
        equal("nothing that someone has changed since", Can((Trace.Desktop, "Demo")), "");
        equal("nor of a program that isn't there", Library.Undoes(done, done.Put[0], null), false);
        foreach (string what in new[] { Did.Installed, Did.Updated, Did.Back, Did.Again, Did.Removed, Did.Changed, Did.Settings, Did.Checks, Did.Self, Did.Merged })
            equal($"{what} has words", Lang.History.What(new() { What = what, Name = "Demo", From = "v1", To = "v2", Fix = "#1 x" }).Length > 8, true);

        Mine.Project(Path.Combine(temp, "project"), (library, _, release) =>
        {
            release("v1.0", [("main.c", "1")]);
            release("v1.1", [("main.c", "2")]);
            library.Add(Recipe.Parse("""{"recipe":1,"name":"Demo","source":"https://example.com/a/demo","opens":[".zzdemo"],"builds":{"windows-x64":{"tools":{},"steps":["copy"],"start":"demo.exe"}}}"""));
            Mine.Build(library, "v1.0");
            Mine.Build(library, "v1.1");
            equal("installing and updating are in it", string.Join('|', library.History.All().Select(h => $"{h.What} {h.From} {h.To} {h.Alone}")), "updated v1.0 v1.1 False|installed  v1.0 False");
            Happened update = library.History.All()[0];
            equal("an update can be undone while the version before is here", library.Returns(update), true);
            Mine.Build(library, "v1.0");
            equal("and not anymore after something else", (library.Returns(update), library.History.All()[0].What), (false, Did.Back));
            library.Unattended = true;
            Mine.Build(library, "v1.1");
            equal("what nobody asked for is marked", library.History.All()[0].Alone, true);
            library.Unattended = false;
            equal("or only what happened with one program", (library.Past("demo").Count, library.Past("other").Count), (library.History.All().Count, 0));
            if (OperatingSystem.IsWindows())
            {
                Entry entry = library.Find("demo")!;
                Happened first = library.History.All()[^1];
                equal("what's on this PC since", string.Join('|', first.Put.Select(t => $"{t.What} {t.Where}")), "menu Demo|opens .zzdemo");
                equal("and it can be taken back", library.Undoable(first).Count, 2);
                equal("the whole list knows that, too", string.Join(' ', library.Past("demo").Select(p => p.Can.Count)), string.Join(' ', library.History.All().Select(h => library.Undoable(h).Count)));
                entry = library.Undo(first, [first.Put[1]]);
                equal("one thing alone", (string.Join('|', library.Traces(entry).Select(t => t.What)), entry.Choices.NotOpens.Single(), library.Undoable(first).Count), ("menu", ".zzdemo", 1));
                equal("not twice", Said(() => library.Undo(first, [first.Put[1]])), Lang.History.Different);
                Happened gone = library.History.All()[0];
                equal("taking it back is a change like any other", (gone.What, string.Join('|', gone.Taken.Select(t => t.What))), (Did.Changed, "opens"));
                library.Undo(gone, gone.Taken);
                entry = library.Undo(first, [first.Put[0]]);
                equal("so that can be undone, too", string.Join('|', library.Traces(entry).Select(t => t.What)), "opens");
                equal("the next version goes by that", string.Join('|', library.Traces(Mine.Build(library, "v1.0")).Select(t => t.What)), "opens");
                library.Undo(library.History.All().Find(h => h.Taken.Exists(t => t.What == Trace.Menu))!, [first.Put[0]]);
            }
            library.Remove(library.Find("demo")!);
            Happened last = library.History.All()[0];
            equal("removing it says where it was from", (last.What, last.From is "v1.0" or "v1.1", last.Source), (Did.Removed, true, "https://example.com/a/demo"));
            equal("and nothing of it is left to undo", (library.Undoable(last).Count, OperatingSystem.IsWindows() ? last.Taken.Count : 2), (0, 2));
        });
    }

    // ---- Watching ----

    public static void Watching(Action<string, object?, object?> equal, string temp)
    {
        Pretend project = new() { Tags = ["v1.0", "v0.9"] };
        Library library = new(new Home(temp), "windows-x64", project, project);
        (Func<string, CancellationToken, byte[]> get, Func<string, CancellationToken, bool> missing) = (SourceCheck.Get, SourceCheck.Missing);
        SourceCheck.Get = (_, _) => throw new Problem("quiet");
        bool away = false;
        SourceCheck.Missing = (_, _) => away;
        try
        {
            Watched one = library.Hear("https://github.com/demo/paint");
            equal("it's on the list, and nothing of it is here", (one.Name, one.Latest, one.News, library.Watching.Count, library.Programs().Count, project.Asked), ("paint", "v1.0", false, 1, 0, 0));
            library.Hear("https://github.com/demo/paint/");
            equal("once is enough", library.Watching.Count, 1);
            equal("only a project can be watched", (Said(() => library.Hear(temp)), Said(() => library.Hear("https://example.com/x.zip"))), (Lang.Watching.NoVersions, Lang.Watching.NoVersions));
            List<string> log = [];
            List<News> Check() => Checker.Run(library, log.Add, default);
            equal("nothing new, nothing said", Check().Count, 0);
            project.Tags = ["v1.1-beta1", "v1.0", "v0.9"];
            equal("a beta isn't news", Check().Count, 0);
            project.Tags = ["v1.1", "v1.1-beta1", "v1.0", "v0.9"];
            equal("a release is", string.Join('|', Check().Select(n => $"{n.Title}: {n.Text}")), $"{Lang.News.IsOut("paint 1.1")}: {Lang.Watching.OnlyWatched}");
            equal("said once", (Check().Count, library.Watching[0].News), (0, true));
            library.Heard("https://github.com/demo/paint");
            equal("until the user has seen it", library.Watching[0].News, false);
            (project.Away, away) = (true, true);
            Check();
            equal("one that's gone stays on the list, and that's said there", library.Watching[0].Gone, true);
            (project.Away, away) = (false, false);
            (project.Tags, project.Code) = ([], Versions.Code(DateTimeOffset.UtcNow, "0123456789abcdef0123456789abcdef01234567"));
            library.Hear("https://github.com/demo/young");
            project.Code = Versions.Code(DateTimeOffset.UtcNow.AddHours(1), "1123456789abcdef0123456789abcdef01234567");
            equal("new code of a project without releases isn't news", (Check().Count(n => n.Title.Contains("young")), library.Watching.Count), (0, 2));
            project.Tags = ["v0.1"];
            equal("its first release is", Check().Count(n => n.Title == Lang.News.IsOut("young 0.1")), 1);
            library.Add(Recipe.Parse("""{ "recipe": 1, "name": "Paint", "source": "https://github.com/demo/paint", "builds": { "windows-x64": { "steps": ["cmake"], "start": "x.exe" } } }"""));
            equal("in the library, it's not on the list anymore", string.Join('|', library.Watching.Select(w => w.Name)), "young");
            equal("and doesn't go there", Said(() => library.Hear("https://github.com/demo/paint")), Lang.Watching.HaveIt("Paint"));
            library.Unhear("https://github.com/demo/young");
            equal("without any, there's no list", File.Exists(library.Home.Watching), false);
        }
        finally { (SourceCheck.Get, SourceCheck.Missing) = (get, missing); }
    }

    // ---- Changes as text ----

    const string Ten = "one\ntwo\nthree\nfour\nfive\nsix\nseven\neight\nnine\nten\n";

    static string Diff(string name, string spots, string head = "index 1..2 100644") => $"diff --git a/{name} b/{name}\n{head}\n--- a/{name}\n+++ b/{name}\n{spots}";

    public static void Patches(Action<string, object?, object?> equal, string temp)
    {
        int count = 0;
        (Fit Fit, string Files, string Stuck) Apply(string diff, params (string Name, string Text)[] files)
        {
            string folder = Path.Combine(temp, $"{count++}", "source");
            Directory.CreateDirectory(folder);
            foreach ((string name, string text) in files) Put(Path.Combine(folder, name), text);
            Fit fit = Patch.Apply(folder, Patch.Read(Bytes(diff)), out List<string> stuck, out _);
            return (fit, string.Join('|', Files.List(folder).Select(f => f.Replace('\\', '/')).Order(StringComparer.Ordinal).Select(f => $"{f}={File.ReadAllText(Path.Combine(folder, f)).Replace("\r", "~").Replace('\n', ' ').TrimEnd(' ')}")), string.Join(',', stuck));
        }
        string five = Diff("a.txt", "@@ -3,5 +3,5 @@ two\n three\n four\n-five\n+5\n six\n seven\n");
        equal("a line", Apply(five, ("a.txt", Ten)), (Fit.Yes, "a.txt=one two three four 5 six seven eight nine ten", ""));
        equal("somewhere else in the file by now", Apply(five, ("a.txt", "zero\nzero\nzero\n" + Ten)), (Fit.Yes, "a.txt=zero zero zero one two three four 5 six seven eight nine ten", ""));
        equal("already in it", Apply(five, ("a.txt", "zero\n" + Ten.Replace("five", "5"))).Fit, Fit.Already);
        string tail = Diff("a.txt", "@@ -8,3 +8,5 @@ seven\n eight\n nine\n ten\n+eleven\n+twelve\n"), less = Diff("a.txt", "@@ -7,4 +7,2 @@ six\n seven\n eight\n-nine\n-ten\n");
        equal("more at the end, and not twice", (Apply(tail, ("a.txt", Ten)).Files, Apply(tail, ("a.txt", Ten + "eleven\ntwelve\n")).Fit), ("a.txt=one two three four five six seven eight nine ten eleven twelve", Fit.Already));
        equal("less at the end", (Apply(less, ("a.txt", Ten)).Files, Apply(less, ("a.txt", Ten.Replace("nine\nten\n", ""))).Fit), ("a.txt=one two three four five six seven eight", Fit.Already));
        equal("someone else has changed the same line", Apply(five, ("a.txt", Ten.Replace("five", "V"))), (Fit.No, "a.txt=one two three four V six seven eight nine ten", "a.txt"));
        equal("the file is gone", Apply(five, ("b.txt", "x")), (Fit.No, "b.txt=x", "a.txt"));
        equal("lines that end the way Windows does it stay like that", Apply(five, ("a.txt", Ten.Replace("\n", "\r\n"))).Files, "a.txt=one~ two~ three~ four~ 5~ six~ seven~ eight~ nine~ ten~");
        string two = Diff("a.txt", "@@ -1,2 +1,3 @@\n+zero\n one\n two\n@@ -9,2 +10,2 @@ eight\n nine\n-ten\n+10\n");
        equal("two places", Apply(two, ("a.txt", Ten)).Files, "a.txt=zero one two three four five six seven eight nine 10");
        equal("one of them is there already", Apply(two, ("a.txt", "zero\n" + Ten)), (Fit.Yes, "a.txt=zero one two three four five six seven eight nine 10", ""));
        equal("of several files, all or none", Apply(five + Diff("b.txt", "@@ -1 +1 @@\n-x\n+y\n"), ("a.txt", Ten), ("b.txt", "z\n")), (Fit.No, "a.txt=one two three four five six seven eight nine ten|b.txt=z", "b.txt"));
        string made = Diff("new/c.txt", "@@ -0,0 +1,2 @@\n+1\n+2\n\\ No newline at end of file\n", "new file mode 100644\nindex 0..1").Replace("--- a/new/c.txt", "--- /dev/null");
        equal("a new file", Apply(made), (Fit.Yes, "new/c.txt=1 2", ""));
        equal("that's there already, the same or another", (Apply(made, ("new/c.txt", "1\n2")).Fit, Apply(made, ("new/c.txt", "3")).Fit), (Fit.Already, Fit.No));
        string gone = Diff("a.txt", "@@ -1,2 +0,0 @@\n-1\n-2\n", "deleted file mode 100644\nindex 1..0").Replace("+++ b/a.txt", "+++ /dev/null");
        equal("a file that goes", (Apply(gone, ("a.txt", "1\n2\n")), Apply(gone).Fit, Apply(gone, ("a.txt", "1\n2\n3\n")).Fit), ((Fit.Yes, "", ""), Fit.Already, Fit.No));
        string moved = "diff --git a/old name.txt b/new name.txt\nsimilarity index 90%\nrename from old name.txt\nrename to new name.txt\nindex 1..2 100644\n--- a/old name.txt\t\n+++ b/new name.txt\t\n@@ -1,2 +1,2 @@\n 1\n-2\n+II\n";
        equal("one with another name", (Apply(moved, ("old name.txt", "1\n2\n")), Apply(moved, ("new name.txt", "1\nII\n")).Fit, Apply(moved, ("old name.txt", "1\n2\n"), ("new name.txt", "x")).Fit), ((Fit.Yes, "new name.txt=1 II", ""), Fit.Already, Fit.No));
        equal("a line that looks like the beginning of something", Apply(Diff("a.txt", "@@ -1,2 +1,2 @@\n 1\n--- a/b\n+++ b/b\n"), ("a.txt", "1\n-- a/b\n")).Files, "a.txt=1 ++ b/b");
        equal("names with other letters", Apply("diff --git \"a/\\303\\244.txt\" \"b/\\303\\244.txt\"\nindex 1..2 100644\n--- \"a/\\303\\244.txt\"\n+++ \"b/\\303\\244.txt\"\n@@ -1 +1 @@\n-x\n+y\n", ("ä.txt", "x\n")).Files, "ä.txt=y");
        equal("without a line break at the end, before or after", (Apply(Diff("a.txt", "@@ -1,2 +1,2 @@\n 1\n-2\n\\ No newline at end of file\n+3\n"), ("a.txt", "1\n2")).Fit, File.ReadAllText(Path.Combine(temp, $"{count - 1}", "source", "a.txt"))), (Fit.Yes, "1\n3\n"));
        equal("a picture isn't in a text", (Apply("diff --git a/a.png b/a.png\nindex 1..2 100644\nBinary files a/a.png and b/a.png differ\n", ("a.png", "x")).Fit, Patch.Read(Bytes("diff --git a/a.png b/a.png\nindex 1..2 100644\nBinary files a/a.png and b/a.png differ\n"))[0].Opaque), (Fit.No, true));
        equal("a link or another project isn't a file", string.Join(' ', new[] { "new file mode 120000", "new file mode 160000", "index 1..2 120000" }.Select(m => Patch.Read(Bytes(Diff("x", "@@ -0,0 +1 @@\n+../../secret\n", m)))[0].Opaque)), "True True True");

        // From someone who means harm.
        string Bad(string name) => Said(() => Patch.Read(Bytes($"diff --git a/x b/x\nindex 1..2 100644\n--- a/{name}\n+++ b/{name}\n@@ -1 +1 @@\n-x\n+y\n")));
        foreach (string name in new[] { "../x", "a/../../x", "/etc/passwd", "C:/x", ".git/config", "a/.GIT/hooks/x", "a\\..\\x", "x:stream", "a//x", "x.", "x ", "./x", "con\u0001x", "aux.c", "a/NUL", "GIT~1/config" }) equal($"no file called {name.Replace("\u0001", "(1)")}", Bad(name).Length > 0, true);
        foreach (string odd in new[] { "@@ -1,5 +1,5 @@\n x\n", "@@ -x +1 @@\n", "@@ nonsense\n", "@@ -1,-1 +1 @@\n", "@@ -1 +1 @@\n!x\n", "@@ -99999999999 +1 @@\n-x\n+y\n", "@@ -1,2147483647 +1,2147483647 @@\n x\n" }) equal("what makes no sense is refused", Said(() => Patch.Read(Bytes(Diff("x", odd)))), Lang.Fixes.NoSense);
        equal("something else entirely", (Patch.Read(Bytes("<html>Sign in</html>")).Count, Patch.Read([]).Count), (0, 0));
        string folder = Path.Combine(temp, "linked", "source"), outside = Path.Combine(temp, "linked", "outside");
        Put(Path.Combine(outside, "a.txt"), "x\n");
        Directory.CreateDirectory(folder);
        bool links = true;
        try { Directory.CreateSymbolicLink(Path.Combine(folder, "way"), outside); File.CreateSymbolicLink(Path.Combine(folder, "file.txt"), Path.Combine(outside, "a.txt")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { links = false; } // Windows doesn't let everyone.
        if (links)
        {
            equal("never through a link", Said(() => Patch.Apply(folder, Patch.Read(Bytes(Diff("way/a.txt", "@@ -1 +1 @@\n-x\n+y\n"))), out _, out _)).Length > 0, true);
            equal("nor into one", (Patch.Apply(folder, Patch.Read(Bytes(Diff("file.txt", "@@ -1 +1 @@\n-x\n+y\n"))), out _, out _), File.ReadAllText(Path.Combine(outside, "a.txt"))), (Fit.No, "x\n"));
        }
    }

    // ---- Fixes ----

    public static void Fixing(Action<string, object?, object?> equal, string temp)
    {
        (string, string)? In(string link) => Picking.In(link);
        equal("links to changes", string.Join('|', new[] { "https://github.com/a/b/pull/12", "https://github.com/a/b/pull/12/files", "https://gitlab.com/a/c/b/-/merge_requests/3/diffs", "https://codeberg.org/a/b/pulls/7", "https://github.com/a/b/pull/12/commits/0123456789abcdef", "https://github.com/a/b/pulls" }.Select(l => In(l)?.ToString() ?? "-")),
            "(request, 12)|(request, 12)|(request, 3)|(request, 7)|(commit, 0123456789abcdef)|-");
        equal("files that steer the build", string.Join(' ', new[] { "CMakeLists.txt", "src/main.c", "sub/package.json", ".github/workflows/x.yml", "docs/make.md", "a/build.ps1", "Cargo.lock", "packages/x.ts" }.Select(Fixes.Steers)), "True False True True False True True False");

        const string source = "https://github.com/a/demo";
        Dictionary<string, string> site = [];
        List<string> asked = [];
        byte[] Get(string url, CancellationToken cancel) { asked.Add(url); return site.TryGetValue(url.Split('?')[0], out string? text) ? Bytes(text) : throw new Problem("quiet"); }
        (Func<string, CancellationToken, byte[]> fixes, Func<string, CancellationToken, byte[]> check) = (Fixes.Get, SourceCheck.Get);
        (Fixes.Get, SourceCheck.Get, GitSource.Alone) = (Get, Get, true);
        string api = "https://api.github.com/repos/a/demo/pulls/5", diff = Diff("main.c", "@@ -3,5 +3,5 @@ two\n three\n four\n-five\n+5\n six\n seven\n") + Diff("more/new.txt", "@@ -0,0 +1 @@\n+new\n", "new file mode 100644\nindex 0..1").Replace("--- a/more/new.txt", "--- /dev/null");
        try
        {
            Mine.Project(temp, (library, place, release) =>
            {
                release("v1.0", [("main.c", Ten), ("other.txt", "x")]);
                library.Add(Recipe.Parse("{\"recipe\":1,\"name\":\"Demo\",\"source\":\"" + source + "\",\"builds\":{\"windows-x64\":{\"tools\":{},\"steps\":[\"copy\"],\"start\":\"demo.exe\"}}}"));
                Entry entry = Mine.Build(library, "v1.0");
                string Now() => string.Join('|', Files.List(entry.Folder.App).Select(f => f.Replace('\\', '/')).Where(f => f is "demo.exe" or "more/new.txt" or "other.txt").Order(StringComparer.Ordinal).Select(f => $"{f}={File.ReadAllText(Path.Combine(entry.Folder.App, f)).Replace('\n', ' ').Trim()}"));
                string plain = Now();

                equal("nothing there", Said(() => Fixes.Ask(source, source + "/pull/5", default)), "quiet");
                equal("only this project's own", Said(() => Fixes.Ask(source, "https://github.com/b/demo/pull/5", default)), Lang.Picking.OtherProject);
                equal("not a branch", Said(() => Fixes.Ask(source, source + "/tree/main", default)), Lang.Fixes.OnlyThose);
                equal("picking a version says where it belongs", Said(() => library.Pick(entry.Recipe, source + "/pull/5", default)), Lang.Picking.IsRequest);
                site[source + "/pull/5.diff"] = diff;
                Offered offered = Fixes.Ask(source, source + "/pull/5/files", default);
                equal("without its page, there's still what it does", (offered.Fix.Called, offered.Fix.Title, offered.Files.Count, offered.Files.Sum(f => f.Added), offered.Files.Sum(f => f.Gone), offered.Steering.Count), ("#5", "", 2, 2, 1, 0));
                site[api] = """{ "title": "Fix\u202e five", "user": { "login": "someone" }, "merged": false, "author_association": "NONE", "updated_at": "2027-01-01T10:00:00Z" }""";
                offered = Fixes.Ask(source, source + "/pull/5", default);
                equal("with it, who and what", (Lang.Fixes.Heading(offered.Fix), offered.Fix.Role, offered.Fix.Taken), ("Fix five (#5)", Fixes.Newcomer, false));
                entry = library.Mend(entry, offered);
                equal("it's only noted down", (Now() == plain, Library.Unmended(entry), entry.Choices.Fixes.Count), (true, true, 1));
                equal("the same version is built again for it", (library.Build(entry, "v1.0", false, _ => { }, null, default), entry = library.Find("demo")!) is var (outcome, _) ? outcome : default, Outcome.Installed);
                equal("and it's in", (Now(), Library.Unmended(entry), entry.Installed!.Fixes!.Single().Called), ("demo.exe=one two three four 5 six seven eight nine ten|more/new.txt=new|other.txt=x", false, "#5"));
                equal("nothing to build again", library.Build(entry, "v1.0", false, _ => { }, null, default), Outcome.UpToDate);

                // Whoever made it changes it.
                site[source + "/pull/5.diff"] = diff.Replace("+5", "+evil");
                release("v1.1", [("other.txt", "y")]);
                entry = Mine.Build(library, "v1.1");
                equal("it goes on top of the next version, as the user has seen it", Now(), "demo.exe=one two three four 5 six seven eight nine ten|more/new.txt=new|other.txt=y");
                string kept = Directory.GetFiles(Path.Combine(entry.Folder.Own, "fixes")).Single();
                string was = File.ReadAllText(kept);
                File.WriteAllText(kept, was.Replace("+5", "+evil"));
                release("v1.2", [("other.txt", "z")]);
                equal("something else in its place isn't built", Said(() => Mine.Build(library, "v1.2")), Lang.Fixes.Lost("#5"));
                File.WriteAllText(kept, was);

                // The project has changed the same line.
                release("v1.3", [("main.c", Ten.Replace("five", "V"))]);
                string said = Said(() => Mine.Build(library, "v1.3"));
                entry = library.Find("demo")!;
                equal("if it doesn't fit, the user is asked", (said, string.Join(',', entry.Question!.Fixes!), entry.Installed!.Version), (Lang.Fixes.DontFit("1.3", 1), "5", "v1.1"));
                equal("nothing is half in it", File.Exists(Path.Combine(entry.Folder.Source, "more", "new.txt")), false);
                site[api] = """{ "title": "Fix five", "merged": true, "merge_commit_sha": "abcdefabcdefabcdefabcdefabcdefabcdefabcd" }""";
                site["https://api.github.com/repos/a/demo/compare/abcdefabcdefabcdefabcdefabcdefabcdefabcd...v1.3"] = """{ "status": "diverged" }""";
                equal("taken in, but not in this version", Said(() => Mine.Build(library, "v1.3")), Lang.Fixes.DontFit("1.3", 1));
                site["https://api.github.com/repos/a/demo/compare/abcdefabcdefabcdefabcdefabcdefabcdefabcd...v1.3"] = """{ "status": "ahead" }""";
                entry = Mine.Build(library, "v1.3");
                equal("the project has it in its own way, so it drops off", (entry.Installed!.Version, entry.Choices.Fixes.Count, entry.Installed.Fixes == null, Directory.Exists(Path.Combine(entry.Folder.Own, "fixes"))), ("v1.3", 0, true, false));
                equal("and that's in the history", library.History.All().Exists(h => h.What == Did.Merged && h.To == "v1.3" && h.Fix!.StartsWith("#5")), true);

                // Released the way it was written.
                site[source + "/pull/5.diff"] = diff;
                release("v1.4", [("main.c", Ten)]);
                entry = library.Mend(Mine.Build(library, "v1.4"), Fixes.Ask(source, source + "/pull/5", default));
                release("v1.5", [("main.c", Ten.Replace("five", "5")), ("more/new.txt", "new\n")]);
                int questions = asked.Count(a => a.Contains("/compare/"));
                entry = Mine.Build(library, "v1.5");
                equal("or exactly like that, without asking anyone", (Now(), entry.Choices.Fixes.Count, asked.Count(a => a.Contains("/compare/")) - questions), ("demo.exe=one two three four 5 six seven eight nine ten|more/new.txt=new|other.txt=z", 0, 0));

                // Left out again.
                release("v1.6", [("main.c", Ten), ("more/new.txt", null)]);
                entry = library.Mend(Mine.Build(library, "v1.6"), Fixes.Ask(source, source + "/pull/5", default));
                library.Build(entry, "v1.6", false, _ => { }, null, default);
                entry = library.Find("demo")!;
                equal("in", Now().Contains("more/new.txt=new"), true);
                entry = library.Unmend(entry, "5");
                equal("not on top of a zip", (Library.Fixable(entry), Library.Fixable(entry with { Recipe = entry.Recipe with { Source = source + "/archive/refs/tags/v1.6.zip" } })), (true, false));
                equal("taking it out needs a build, too", (Library.Unmended(entry), Said(() => library.Unmend(entry, "5"))), (true, Lang.Fixes.None("5")));
                library.Build(entry, "v1.6", false, _ => { }, null, default);
                entry = library.Find("demo")!;
                equal("and nothing of it stays, also not its new files", Now(), "demo.exe=one two three four five six seven eight nine ten|other.txt=z");

                // Together with the user's own.
                string mine = library.Edit(entry, "main.c");
                File.WriteAllText(mine, Ten.Replace("ten", "X"));
                entry = library.Mend(library.Find("demo")!, Fixes.Ask(source, source + "/pull/5", default));
                library.Build(entry, "v1.6", false, _ => { }, null, default);
                equal("the user's own changes go on top of it", Now(), "demo.exe=one two three four 5 six seven eight nine X|more/new.txt=new|other.txt=z");
                release("v1.7", [("main.c", Ten.Replace("five", "V"))]);
                Said(() => Mine.Build(library, "v1.7"));
                entry = library.Agree(library.Find("demo")!);
                library.Build(entry, "v1.7", false, _ => { }, null, default);
                equal("without it if the user says so, and still with their own", (Now(), library.Find("demo")!.Choices.Fixes.Count), ("demo.exe=one two three four V six seven eight nine X|other.txt=z", 0));
                site[source + "/commit/0123456789.diff"] = "diff --git a/a.png b/a.png\nindex 1..2 100644\nBinary files a/a.png and b/a.png differ\n";
                equal("one with pictures can be looked at, but not added", Said(() => library.Mend(entry, Fixes.Ask(source, source + "/commit/0123456789", default))), Lang.Fixes.Opaque);
            }, "https://github.com/");
        }
        finally { (Fixes.Get, SourceCheck.Get, GitSource.Alone) = (fixes, check, false); }
    }

    // ---- When to build ----

    public static void Moments(Action<string, object?, object?> equal, string temp)
    {
        equal("what Windows says about a connection", string.Join(' ', new uint[] { 0, 1, 2, 4, 0x10001, 0x40001, 0x20001, 0x80002 }.Select(Network.Costs)), "False False True True True True False True");
        equal("a phone's hotspot", (Network.IsPhone(["172.20.10.1"], []), Network.IsPhone(["192.168.43.1"], [43, 0, 15, .. "ANDROID_METERED"u8]), Network.IsPhone(["192.168.1.1"], [1, 2, 3])), (true, true, false));
        if (OperatingSystem.IsWindows()) equal("a test machine at GitHub isn't on one", Network.Metered, false);
        equal("the night goes past midnight", string.Join(' ', new[] { 21, 22, 23, 0, 6, 7, 12 }.Select(h => Moment.Between(h, 22, 7))), "False True True True True False False");
        equal("or not", (Moment.Between(3, 1, 5), Moment.Between(5, 1, 5), Moment.Between(9, 8, 8)), (true, false, true));
        string xml = Schedule.Xml("C:\\a & b.exe", new() { CheckHours = 6, BuildWhen = Moment.Night, NightFrom = 23 }, "me", new DateTime(2027, 1, 2, 10, 0, 0));
        System.Xml.Linq.XElement triggers = System.Xml.Linq.XDocument.Parse(xml.Replace("encoding=\"UTF-16\"", "")).Root!.Elements().First(x => x.Name.LocalName == "Triggers");
        equal("Windows also starts it when the night begins", string.Join('|', triggers.Elements().Select(x => $"{x.Name.LocalName} {x.Elements().FirstOrDefault(y => y.Name.LocalName == "StartBoundary")?.Value}")), "TimeTrigger 2027-01-02T10:10:00|CalendarTrigger 2027-01-02T23:05:00");
        equal("or when nobody uses the PC, and otherwise neither", (Schedule.Xml("x", new() { BuildWhen = Moment.Idle }, "me", DateTime.Now).Contains("<IdleTrigger"), Schedule.Xml("x", new(), "me", DateTime.Now).Contains("IdleTrigger"), Schedule.Xml("x", new(), "me", DateTime.Now).Contains("Calendar")), (true, false, false));

        Pretend project = new() { Tags = ["v1.0"] };
        Library library = new(new Home(temp), "windows-x64", project, project);
        Entry entry = library.Add(Recipe.Parse("""{ "recipe": 1, "name": "Demo", "source": "https://example.com/demo", "builds": { "windows-x64": { "tools": {}, "steps": ["cc {out}/x.exe"], "start": "x.exe" } } }"""));
        (Func<bool> look, Func<TimeSpan> away) = (Network.Look, Power.Away);
        bool metered = true;
        TimeSpan gone = TimeSpan.Zero;
        (Network.Look, Power.Away) = (() => metered, () => gone);
        try
        {
            library.Settings = new() { WaitDays = 0 };
            string Check() { Network.Forget(); Checker.Run(library, _ => { }, default); return $"{library.Find("demo")!.Installed?.Version} {File.Exists(library.Home.Later)}"; }
            library.Look(entry);
            equal("nothing big over a metered connection", Check(), " True");
            library.Settings = library.Settings with { WaitForHotspot = false };
            equal("unless that's alright", Check(), "v1.0 False");
            (project.Tags, library.Settings) = (["v1.1", "v1.0"], library.Settings with { BuildWhen = Moment.Idle });
            equal("not while someone is here", Check(), "v1.0 True");
            gone = TimeSpan.FromMinutes(20);
            equal("but once they're away", Check(), "v1.1 False");
            int hour = DateTime.Now.Hour;
            (project.Tags, library.Settings) = (["v1.2", "v1.1", "v1.0"], library.Settings with { BuildWhen = Moment.Night, NightFrom = (hour + 2) % 24, NightTo = (hour + 4) % 24 });
            equal("not by day", Check(), "v1.1 True");
            library.Settings = library.Settings with { NightFrom = hour, NightTo = (hour + 2) % 24 };
            equal("but at night", Check(), "v1.2 False");
            project.Holds = true;
            entry = library.Find("demo")!;
            metered = true;
            equal("what's here needs no connection", (library.Loads(entry, "v1.2"), library.Loads(entry, "v1.1"), library.Loads(entry, "v1.3"), library.Loads(entry, null)), (false, false, true, true));
        }
        finally { (Network.Look, Power.Away) = (look, away); Network.Forget(); }

        // What a build takes, on this PC.
        equal("nothing that says how long it should take, nothing to go by", Expected.Speed(library), null);
        Entry Took(string name, int said, int seconds, bool full = true)
        {
            Entry one = library.Add(Recipe.Parse($$"""{ "recipe": 1, "name": "{{name}}", "source": "https://example.com/{{name}}", "builds": { "windows-x64": { "takes": { "minutes": [{{said}}] }, "steps": ["cc {out}/x.exe"], "start": "x.exe" } } }"""));
            if (seconds > 0) Files.Write(one.Folder.Times, Json.Text(new Times { Whole = new() { Full = full, Stages = [new() { Name = "Building", Seconds = seconds }] } }));
            return one;
        }
        Took("a", 10, 300);
        Took("b", 10, 240);
        Took("c", 10, 6000);
        Took("d", 10, 60, false);
        equal("this PC is twice as fast, one odd build and one with half of the processor aside", Expected.Speed(library), 0.5);
        Entry fresh = Took("e", 20, 0);
        Expected expect = Expected.Of(library, fresh.Recipe, fresh);
        equal("so something new takes half as long", (expect.Least, expect.Tuned, expect.Mine), ((TimeSpan?)TimeSpan.FromMinutes(10), true, false));
        equal("and one that was built before what it took", Expected.Of(library, library.Find("a")!.Recipe, library.Find("a")) is var known ? (known.Least, known.Tuned, known.Mine) : default, ((TimeSpan?)TimeSpan.FromMinutes(5), false, true));
    }
}
