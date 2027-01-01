using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using SourceBK;

/// <summary>Links inside a project, projects with the exact programs they need, web apps, and the user's own groups.</summary>
static class Ties
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    static string? Tool() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, OperatingSystem.IsWindows() ? "git.exe" : "git")).FirstOrDefault(File.Exists);

    /// <summary>Links between a project's own folders become copies. Links to anywhere else stay the small text files that they are on Windows.</summary>
    public static void Twins(Action<string, object?, object?> equal, string temp)
    {
        string folder = Path.Combine(temp, "plain");
        Put(Path.Combine(temp, "secret.txt"), "the user's own");
        void Lay()
        {
            Files.Delete(folder);
            Put(Path.Combine(folder, "LICENSE"), "free");
            Put(Path.Combine(folder, "parts", "core", "core.rs"), "core");
            Put(Path.Combine(folder, "parts", "core", "LICENSE"), "../../LICENSE");   // A file.
            Put(Path.Combine(folder, "vendor", "core"), "../parts/core");             // A folder, with a link in it.
            Put(Path.Combine(folder, "again"), "vendor/core/core.rs");                // Through a link.
            Put(Path.Combine(folder, "a", "b"), "../b");                              // Two that lead to each other.
            Put(Path.Combine(folder, "b", "a"), "../a");
            Put(Path.Combine(folder, "b", "b.txt"), "b");
            Put(Path.Combine(folder, "self"), "self");
            Put(Path.Combine(folder, "parts", "up"), "..");                           // What it's in itself.
            Put(Path.Combine(folder, "out"), "../secret.txt");
            Put(Path.Combine(folder, "far"), Path.Combine(temp, "secret.txt"));
            Put(Path.Combine(folder, "drive"), "C:secret.txt");
            Put(Path.Combine(folder, "gone"), "nowhere");
            Put(Path.Combine(folder, "git"), ".git/config");
            Put(Path.Combine(folder, ".git", "config"), "x");
        }
        string[] links = ["parts/core/LICENSE", "vendor/core", "again", "a/b", "b/a", "self", "parts/up", "out", "far", "drive", "gone", "git", "../secret.txt"];
        string Of(string name) => Path.Combine(folder, name) is var at && File.Exists(at) ? File.ReadAllText(at) : Directory.Exists(at) ? "folder" : "-";
        Lay();
        List<string> log = [], done = SourceBK.Twins.Fill(folder, links, log.Add);
        equal("a link to a file is a copy of it", Of("parts/core/LICENSE"), "free");
        equal("a link to a folder, too, with the links in there", (Of("vendor/core/core.rs"), Of("vendor/core/LICENSE")), ("core", "free"));
        equal("and one that leads through another", Of("again"), "core");
        equal("two that lead to each other come to an end", (Of("a/b/b.txt"), Of("b/a")), ("b", "folder"));
        equal("nothing from outside the project is copied", string.Join('|', new[] { "out", "drive", "gone", "git", "self", "parts/up" }.Select(Of)), "../secret.txt|C:secret.txt|nowhere|.git/config|self|..");
        equal("not with a full path either", Of("far").Contains("own"), false);
        equal("and the file outside is as it was", File.ReadAllText(Path.Combine(temp, "secret.txt")), "the user's own");
        equal("the log says what was done", log.Count, 2);
        SourceBK.Twins.Clear(folder, done);
        equal("the copies can be taken away again", (Of("vendor/core"), Of("parts/core/core.rs"), Of("LICENSE")), ("-", "core", "free"));

        // A zip with links, the way GitHub makes them.
        string zip = Path.Combine(temp, "project.zip"), into = Path.Combine(temp, "unpacked");
        using (ZipArchive file = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            void Add(string name, string text, int mode) { ZipArchiveEntry one = file.CreateEntry(name); one.ExternalAttributes = mode << 16; using StreamWriter to = new(one.Open()); to.Write(text); }
            Add("demo-1/real/a.txt", "a", 0x81A4);
            Add("demo-1/linked", "real", 0xA1FF);
            Add("demo-1/out", "../../secret.txt", 0xA1FF);
        }
        List<string> files = Archives.Unpack(zip, into, default, out string top);
        equal("links in a zip are copies, too", string.Join('|', files.Select(f => f.Replace('\\', '/')).Order(StringComparer.Ordinal)), "linked/a.txt|out|real/a.txt");
        equal("but not one that leads out of it", File.ReadAllText(Path.Combine(top, "out")), "../../secret.txt");
        Git(equal, Path.Combine(temp, "git"));
    }

    static void Git(Action<string, object?, object?> equal, string temp)
    {
        if (Tool() is not { } git) return;
        string server = Path.Combine(temp, "server"), origin = Path.Combine(server, "origin"), config = Path.Combine(temp, "gitconfig");
        Put(config, $"[protocol \"file\"]\n\tallow = always\n[url \"file:///{server.Replace('\\', '/').TrimStart('/').Replace(" ", "%20")}/\"]\n\tinsteadOf = \"https://example.com/\"\n[user]\n\tname = x\n\temail = x@example.com\n[init]\n\tdefaultBranch = main\n");
        string? was = Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL");
        bool plain = GitSource.Plain;
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", config);
        string Do(params string[] args)
        {
            List<string> said = [];
            if (Runner.Run(new(git, args, origin, Surroundings.Everything()), said.Add) != 0) throw new Exception($"git {string.Join(' ', args)}: {string.Join('\n', said)}");
            return string.Join('\n', said);
        }
        // Without making a link here, which Windows doesn't let everyone do.
        void Link(string at, string to)
        {
            Put(Path.Combine(temp, "to.txt"), to);
            Do("update-index", "--add", "--cacheinfo", $"120000,{Do("hash-object", "-w", Path.Combine(temp, "to.txt"))},{at}");
        }
        try
        {
            GitSource.Plain = true;
            Directory.CreateDirectory(origin);
            Do("init", "-q", ".");
            Put(Path.Combine(origin, "core", "lib.rs"), "one");
            Do("add", "-A");
            Link("app/core", "../core");
            Do("commit", "-q", "-m", "1");
            Do("tag", "v1");
            Put(Path.Combine(origin, "core", "lib.rs"), "two");
            Put(Path.Combine(origin, "core", "more.rs"), "more");
            Do("add", "core");
            Do("commit", "-q", "-m", "2");
            Do("tag", "v2");
            Do("rm", "-q", "--cached", "app/core");
            Put(Path.Combine(origin, "app", "core"), "a file now");
            Do("add", "-A");
            Do("commit", "-q", "-m", "3");
            Do("tag", "v3");
            ProgramFolder program = new Home(Path.Combine(temp, "home")).Program("demo");
            GitSource source = new(new Toolbox(new Home(Path.Combine(temp, "home")), Library.ThisSystem), git);
            List<string> log = [];
            string Get(string release) => source.Fetch("https://example.com/origin", release, null, program.Source, program.Given, _ => { }, log.Add, default);
            string Now() => string.Join('|', Files.List(program.Source).Select(f => f.Replace('\\', '/')).Where(f => !f.StartsWith(".git/", StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(f => $"{f}={File.ReadAllText(Path.Combine(program.Source, f))}"));
            string one = Get("v1");
            equal("git's links are copies", Now(), "app/core/lib.rs=one|core/lib.rs=one");
            equal("and count as files of the project", string.Join('|', source.Tracked(program.Source, program.Given).Select(f => f.Replace('\\', '/'))), "app/core/lib.rs|core/lib.rs");
            Put(Path.Combine(program.Source, "app", "core", "left.txt"), "left by a build");
            Get("v2");
            equal("the next version brings its own", Now(), "app/core/lib.rs=two|app/core/more.rs=more|core/lib.rs=two|core/more.rs=more");
            Get("v3");
            equal("also one without the link", Now(), "app/core=a file now|core/lib.rs=two|core/more.rs=more");
            equal("and going back to a version that's still here", (source.Again("https://example.com/origin", one, program.Source, program.Given, _ => { }, log.Add, default), Now()), (true, "app/core/lib.rs=one|core/lib.rs=one"));
        }
        finally
        {
            GitSource.Plain = plain;
            Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", was);
        }
    }

    // ---- Web apps ----

    static (int Code, Dictionary<string, string> Head, string Body) Ask(int port, string what, params string[] more)
    {
        using System.Net.Sockets.TcpClient client = new();
        client.Connect(System.Net.IPAddress.Loopback, port);
        client.ReceiveTimeout = 5000;
        System.Net.Sockets.NetworkStream stream = client.GetStream();
        stream.Write(Encoding.ASCII.GetBytes($"{what} HTTP/1.1\r\n{string.Concat(more.Select(m => m + "\r\n"))}Connection: close\r\n\r\n"));
        using MemoryStream all = new();
        try { stream.CopyTo(all); } catch (IOException) { }
        string said = Encoding.UTF8.GetString(all.ToArray());
        int end = said.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        if (end < 0) return (0, [], said);
        string[] lines = said[..end].Split("\r\n");
        return (int.Parse(lines[0].Split(' ')[1]), lines.Skip(1).ToDictionary(l => l[..l.IndexOf(':')], l => l[(l.IndexOf(':') + 2)..]), said[(end + 4)..]);
    }

    /// <summary>A program made of pages: which files count as its pages, who gets them, and who doesn't.</summary>
    public static void Web(Action<string, object?, object?> equal, string temp)
    {
        equal("the finished pages, not what they're made from", SourceBK.Web.Best(["index.html", "src/main.ts", "dist/index.html", "dist/a.js", "node_modules/x/dist/index.html", "coverage/index.html"]), "dist");
        equal("in a project of several", SourceBK.Web.Best(["packages/docs/index.html", "packages/app/build/index.html", "packages/app/build/x.js", "README.md"]), "packages/app/build");
        equal("pages that nobody has to build", SourceBK.Web.Best(["index.html", "game.js", "docs/index.html", "docs/x.js"], false), "");
        equal("none", SourceBK.Web.Best(["server.js", "views/index.ejs"]), null);

        string slides = Path.Combine(temp, "slides");
        void Page(string text) => Put(Path.Combine(slides, "index.html"), text);
        Put(Path.Combine(slides, "dist", "show.js"), "x");
        Put(Path.Combine(slides, "src", "main.ts"), "x");
        string Whole(string text) { Page(text); return SourceBK.Web.Whole(slides).ToString(); }
        equal("a page that only needed its scripts put together", string.Join(' ', new[]
        {
            "<script src=\"dist/show.js\"></script><script src=\"https://example.com/x.js\"></script>", "<script src=\"/src/main.ts\"></script>", "<script src=\"dist/gone.js\"></script>", "<script src=\"../../secret.js\"></script>", "<p>nothing",
        }.Select(Whole)), "True False False False False");

        string app = Path.Combine(temp, "pages");
        Put(Path.Combine(app, "index.html"), "<html><head><link rel=\"icon\" href=\"/studio/icon.png\"><script src=\"/studio/assets/a%20b.js\"></script>");
        Put(Path.Combine(app, "assets", "a b.js"), "0123456789");
        Put(Path.Combine(app, "help", "index.html"), "help");
        Put(Path.Combine(app, ".env"), "secret");
        Put(Path.Combine(app, ".sourcebk.json"), "{}");
        Put(Path.Combine(temp, "outside.txt"), "the user's own");
        Pages pages = new(app);
        equal("pages made for a folder of a site are there", pages.Base, "/studio");
        string? At(string path, bool page = false) => pages.Find(path, page, out string? moved) is { } file ? Path.GetRelativePath(app, file).Replace('\\', '/') : moved == null ? null : "> " + moved;
        equal("addresses", string.Join('|', new[] { "/", "/studio", "/studio/", "/studio/assets/a b.js", "/studio/help", "/studio/help/" }.Select(a => At(a))), "> /studio/|> /studio/|index.html|assets/a b.js|> /studio/help/|help/index.html");
        equal("an address that the program made up is its first page", (At("/studio/project/7", true), At("/studio/project/7"), At("/studio/gone.js", true)), ("index.html", (string?)null, (string?)null));
        equal("nothing that's hidden, and nothing from outside", string.Join('|', new[] { "/.env", "/studio/.env", "/.sourcebk.json", "/../outside.txt", "/studio/../../outside.txt", "/studio/..\\..\\outside.txt", "/C:/x" }.Select(a => At(a) ?? "-")), "-|-|-|-|-|-|-");

        // With a library, a helper and a browser that only writes down where it should go.
        Library library = new(new Home(Path.Combine(temp, "home")), "windows-x64");
        Entry entry = library.Add(Recipe.Parse("""{ "recipe": 1, "name": "Studio", "kind": "web app", "source": "https://example.com/studio", "builds": { "any": {} } }"""));
        Files.Copy(app, entry.Folder.App);
        Files.Write(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = "Studio", Version = "v1.0", Source = entry.Recipe.Source, Files = Files.Fingerprints(entry.Folder.App, ".sourcebk.json") }));
        entry = library.Find("studio")!;
        equal("it's a web app", (entry.Kind, entry.Exe, Kinds.Used(entry.Kind)), (Kinds.Web, (string?)null, true));
        List<string> opened = [];
        using CancellationTokenSource stop = new();
        List<Task<bool>> helpers = [];
        (Action<Entry> helper, Action<string> browse) = (Library.Helper, Library.Browse);
        Library.Browse = opened.Add;
        Library.Helper = e => helpers.Add(Task.Run(() => SourceBK.Web.Serve(library.Find(e.Id)!, TimeSpan.FromMinutes(1), stop.Token)));
        try
        {
            library.Open(entry);
            entry = library.Find("studio")!;
            int port = entry.Choices.Port!.Value;
            string host = $"Host: studio.localhost:{port}";
            equal("it opens under a name of its own that never leaves this PC", opened[0], $"http://studio.localhost:{port}/studio/");
            library.Open(entry);
            equal("a second time without a second helper, and in the same place", (opened[1] == opened[0], helpers.Count, Library.Serving(entry)), (true, 1, true));
            var first = Ask(port, "GET /studio/", host, "Accept: text/html");
            equal("the first page", (first.Code, first.Head["Content-Type"], first.Body.StartsWith("<html>")), (200, "text/html; charset=utf-8", true));
            equal("no other site may show it or read it", (first.Head["Cross-Origin-Resource-Policy"], first.Head["Content-Security-Policy"], first.Head["X-Content-Type-Options"]), ("same-origin", "frame-ancestors 'self'", "nosniff"));
            var script = Ask(port, "GET /studio/assets/a%20b.js?v=1", host);
            equal("a script", (script.Code, script.Head["Content-Type"], script.Body), (200, "text/javascript; charset=utf-8", "0123456789"));
            equal("only asked about", (Ask(port, "HEAD /studio/assets/a%20b.js", host) is var head ? (head.Code, head.Head["Content-Length"], head.Body) : default), (200, "10", ""));
            equal("not sent again if it's the same", Ask(port, "GET /studio/assets/a%20b.js", host, $"If-None-Match: {script.Head["ETag"]}").Code, 304);
            (int, string, string) Piece(string range) => Ask(port, "GET /studio/assets/a%20b.js", host, $"Range: {range}") is var p ? (p.Code, p.Head.GetValueOrDefault("Content-Range", ""), p.Body) : default;
            equal("pieces of it", string.Join('|', new[] { "bytes=2-4", "bytes=7-", "bytes=-2", "bytes=5-99", "bytes=10-", "bytes=4-2", "bytes=x" }.Select(r => Piece(r).ToString())),
                "(206, bytes 2-4/10, 234)|(206, bytes 7-9/10, 789)|(206, bytes 8-9/10, 89)|(206, bytes 5-9/10, 56789)|(416, bytes */10, Range Not Satisfiable)|(200, , 0123456789)|(200, , 0123456789)");
            equal("a name that someone else leads here gets nothing", string.Join('|', new[] { "Host: evil.example", $"Host: evil.example:{port}", $"Host: 127.0.0.1:{port}", $"Host: localhost:{port}", "X: y" }.Select(h => Ask(port, "GET /studio/", h).Code)), "421|421|421|421|421");
            equal("another site's page can't read it, but a link works", (Ask(port, "GET /studio/", host, "Sec-Fetch-Site: cross-site", "Sec-Fetch-Mode: no-cors").Code, Ask(port, "GET /studio/", host, "Sec-Fetch-Site: cross-site", "Sec-Fetch-Mode: navigate").Code), (403, 200));
            equal("nobody gets to other files", string.Join('|', new[] { "/../outside.txt", "/studio/%2e%2e/%2e%2e/outside.txt", "/studio/..%5c..%5coutside.txt", "/.env", "/%2eenv", "/studio/.sourcebk.json", "/studio/assets/", "/studio/a%00b" }.Select(a => Ask(port, $"GET {a}", host).Code)), "404|404|404|404|404|404|404|400");
            equal("and nobody changes anything", string.Join('|', new[] { "POST", "PUT", "DELETE", "OPTIONS", "TRACE" }.Select(m => Ask(port, $"{m} /studio/", host).Code)), "405|405|405|405|405");
            equal("nonsense is refused", (Ask(port, "GET", host).Code, Ask(port, "GET http://studio/", host).Code, Ask(port, "GET /" + new string('a', 40000), host).Code), (400, 400, 431));
            equal("it isn't on the network", System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()).Where(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a)).Any(a => { try { using System.Net.Sockets.TcpClient c = new(); return c.ConnectAsync(a, port).Wait(500) && c.Connected; } catch (AggregateException) { return false; } }), false);

            library.Alone(entry, true);
            entry = library.Find("studio")!;
            var alone = Ask(port, "GET /studio/", host);
            equal("kept off the internet, the browser is told so", (alone.Code, alone.Head["Content-Security-Policy"].Contains("connect-src 'self' data: blob:;"), entry.Choices.Port == port, helpers.Count), (200, true, true, 2));

            Put(Path.Combine(entry.Folder.App, "index.html"), "second");
            File.SetLastWriteTimeUtc(Path.Combine(entry.Folder.App, ProgramFolder.Record), DateTime.UtcNow.AddMinutes(1));
            equal("a new version shows without a new helper", (Ask(port, "GET /", host, "Accept: text/html").Body, Ask(port, "GET /assets/a%20b.js", host).Code), ("second", 200));

            Library.Close(entry);
            equal("it can be closed", (Library.Serving(entry), helpers[1].Wait(5000), File.Exists(SourceBK.Web.Note(entry.Folder))), (false, true, false));
            using System.Net.Sockets.TcpListener other = new(System.Net.IPAddress.Loopback, port);
            other.Start();
            _ = Task.Run(() => { try { while (true) using (System.Net.Sockets.TcpClient c = other.AcceptTcpClient()) c.GetStream().Write("HTTP/1.1 200 OK\r\n\r\nhi"u8); } catch (System.Net.Sockets.SocketException) { } catch (IOException) { } });
            equal("if something else has its place, that's said, and it isn't opened there", (Said(() => library.Serve(library.Find("studio")!)), opened.Count), (Lang.Web.Taken("Studio", port), 2));
            other.Stop();
            library.Serve(entry);
            library.Remove(library.Find("studio")!);
            equal("removing it closes it, too", (helpers[^1].Wait(5000), library.Find("studio") == null), (true, true));
        }
        finally { stop.Cancel(); (Library.Helper, Library.Browse) = (helper, browse); }
        Kind(equal);
    }

    /// <summary>Which projects are taken for web apps.</summary>
    static void Kind(Action<string, object?, object?> equal)
    {
        (string?, string) Guess(Dictionary<string, string> files)
        {
            Project project = new("https://example.com/demo", "v1.0", [.. files.Keys], files.GetValueOrDefault);
            try { Recipe recipe = TypeBook.Known.Work(project, "windows-x64"); return (recipe.Type, string.Join(" && ", recipe.For("windows-x64")!.Steps.Select(s => s.Run))); }
            catch (Problem ex) { return (null, ex.Message[..Math.Min(30, ex.Message.Length)]); }
        }
        const string json = "{ \"scripts\": { \"build\": \"vite build\" } }";
        equal("a web app", Guess(new() { ["package.json"] = json, ["package-lock.json"] = "{}", ["index.html"] = "<body>" }), ("Web app", "npm run build"));
        equal("not one for a desktop", Guess(new() { ["package.json"] = json.Replace("}", ", \"electron\": \"1\" }"), ["package-lock.json"] = "{}", ["index.html"] = "<body>" }).Item1, null);
        equal("without a list of its parts, that's said, and the raw pages aren't taken for it", Guess(new() { ["package.json"] = json, ["index.html"] = "<body>" }).Item2, "This project doesn't say which");
        equal("pages that are ready", Guess(new() { ["index.html"] = "<script src=\"game.js\">", ["game.js"] = "", ["package.json"] = "{ \"scripts\": { \"test\": \"x\" } }" }), ("Web app without a build", ""));
        equal("a program with pages about it is still that program", Guess(new() { ["CMakeLists.txt"] = "project(demo)", ["index.html"] = "<body>" }).Item1 is "Web app" or "Web app without a build", false);
        equal("a tool for terminals isn't one", Guess(new() { ["package.json"] = json, ["package-lock.json"] = "{}" }).Item1, null);
    }

    // ---- Projects ----

    /// <summary>A program in a library that only looks as if it was built.</summary>
    static Entry Have(Library library, string name, string source, string version)
    {
        Entry entry = library.Add(Recipe.Parse($$"""{ "recipe": 1, "name": "{{name}}", "source": "{{source}}", "builds": { "windows-x64": { "on": ["windows", "linux"], "steps": ["cmake --version"] } } }"""));
        Install(library, entry, version);
        return library.Find(entry.Id)!;
    }

    static void Install(Library library, Entry entry, string version)
    {
        Files.Delete(entry.Folder.App);
        Put(Path.Combine(entry.Folder.App, "x.exe"), "x");
        Put(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = entry.Recipe.Name, Version = version, Source = entry.Recipe.Source, Start = "x.exe", Date = DateTimeOffset.UtcNow.AddDays(-1) }));
        library.Change(entry, c => c);
    }

    public static void Projects(Action<string, object?, object?> equal, string temp)
    {
        bool Fits(string wanted, string release) => new Need { Version = wanted }.Fits(release);
        string code = Versions.Code(DateTimeOffset.UtcNow, "0123456789abcdef0123456789abcdef01234567");
        equal("the version that's asked for, and fixes of it", string.Join(' ', new[] { "4.8-stable", "v4.8.1", "4.8.0", "4.9", "4.80", "4.8-rc1", "3.9" }.Select(r => Fits("4.8", r))), "True True True False False False False");
        equal("or anything newer", string.Join(' ', new[] { "1.11.2", "v1.11", "2.0", "1.10.9" }.Select(r => Fits("1.11+", r))), "True True True False");
        equal("code goes by its commit", (Fits("0123456789ab", code), Fits("1123456789ab", code), Fits("1.0+", code)), (true, false, false));

        string List(string programs) => $$"""{ "sourcebk": 1, "programs": { {{programs}} } }""";
        equal("a list that someone else made is checked", string.Join('|', new[]
        {
            List(""" "../x": { "version": "1", "from": "https://github.com/a/b" }"""), List(""" "x": { "version": "1; rm", "from": "https://github.com/a/b" }"""), List(""" "x": { "version": "1", "from": "file:///C:/secret" }"""),
            List(""" "x": { "version": "1", "from": "C:\\secret" }"""), List(""" "x": { "version": "1" }"""), "{ \"sourcebk\": 2 }", "{\n\"sourcebk\": 1,,\n}", "[]",
        }.Select(t => Said(() => Makings.Read(t)))), string.Join('|', Lang.Projects.BadName, Lang.Projects.BadVersion("x"), Lang.Projects.BadSource("x"), Lang.Projects.BadSource("x"), Lang.Projects.BadSource("x"), Lang.Projects.Newer, Lang.Projects.Mistake(2), Lang.Projects.Mistake(1)));

        Library library = new(new Home(Path.Combine(temp, "home")), "windows-x64");
        string folder = Path.Combine(temp, "my game"), file = Path.Combine(folder, "sourcebk.json");
        Put(Path.Combine(folder, "project.godot"), "config_version=5\n\n[application]\nconfig/name=\"Game\"\nconfig/features=PackedStringArray(\"Forward Plus\", \"4.8\")\n");
        Put(Path.Combine(folder, "maps", "one.tmx"), "<?xml version=\"1.0\"?>\n<map version=\"1.10\" tiledversion=\"1.11.2\" />");
        Put(Path.Combine(folder, "a", "b", "c", "deep.tmx"), "<map tiledversion=\"9.9\" />");
        equal("what its files say that they were made with", string.Join('|', Makings.Look(folder).Select(m => $"{m.Name} {m.Version} {Path.GetFileName(m.File)}").Order()), "Godot 4.8 project.godot|Tiled 1.11.2 one.tmx");
        equal("not a folder of SourceBK's own, and one that's there", (Said(() => library.Begin(library.Home.Programs + "/..")), Said(() => library.Begin(folder + "x")).Length > 0), (Lang.Projects.Ours, true));

        Making game = library.Begin(folder);
        equal("adding a folder changes nothing in it", (game.Name, game.Needs.Programs.Count, File.Exists(file), library.Makings().Count), ("my game", 0, false, 1));
        Entry paint = Have(library, "Paint", "https://github.com/demo/paint", "v1.4"), maps = Have(library, "Maps", "https://github.com/demo/maps", "1.11.2");
        game = library.Tie(game, paint);
        game = library.Tie(game, maps, true);
        equal("the list says what it needs, and from where", string.Join('|', File.ReadAllLines(file).Select(l => l.Trim())), "{|\"sourcebk\": 1,|\"programs\": {|\"paint\": {|\"version\": \"1.4\",|\"from\": \"https://github.com/demo/paint\"|},|\"maps\": {|\"version\": \"1.11.2+\",|\"from\": \"https://github.com/demo/maps\"|}|}|}");
        string State(Making? making = null) => string.Join('|', library.Needs(making ?? library.Makings()[0]).Select(n => $"{n.Name} {n.State} {n.Entry?.Id}"));
        equal("and both are here", State(), "maps Here maps|paint Here paint");
        (string?, string, string?) Due(string id) => library.Find(id)! is var e ? (e.Choices.Version, string.Join(",", e.Choices.HeldBy), library.Due(e, ["v9.0", "v1.5", "v1.4"], true)) : default;
        equal("an update doesn't replace the exact one, and does the other", (Due("paint"), Due("maps")), (("v1.4", "my game", (string?)null), ((string?)null, "", "v9.0")));
        equal("and the library says that it stays", Shelf.Of(library.Find("paint")!), Status.Pinned);

        // What others keep in that file stays there.
        Put(file, File.ReadAllText(file).Replace("\"sourcebk\": 1,", "\"sourcebk\": 1,\n  \"note\": [1, 2],").Replace("\"version\": \"1.4\",", "\"version\": \"1.4\", \"why\": \"brushes\","));
        game = library.Needs(library.Makings()[0], "maps", null);
        equal("what others wrote into the list stays", (File.ReadAllText(file).Contains("\"note\": ["), File.ReadAllText(file).Contains("\"why\": \"brushes\""), State()), (true, true, "paint Here paint"));

        library.Change(library.Find("paint")!, c => c with { Version = null }); // As when someone picks the newest version by hand.
        Install(library, library.Find("paint")!, "v1.5");
        library.Hold();
        equal("with another version, that's said", (State(), library.Find("paint")!.Choices.HeldBy.Count), ("paint Other paint", 0));
        Entry beside = library.Beside(library.Find("paint")!, "Paint 1.4", false, c => c with { Version = "v1.4" });
        equal("the right one can come next to it", State(), "paint NotBuilt paint-1-4");
        Install(library, beside, "v1.4");
        library.Hold();
        equal("and then that one counts", (State(), string.Join(",", library.Find("paint-1-4")!.Choices.HeldBy), library.Find("paint")!.Choices.Version), ("paint Here paint-1-4", "my game", null as string));
        equal("another list asks for it by the same name", library.Tie(game, library.Find("paint-1-4")!).Needs.Programs.Single().Key, "paint");

        // The user's own pin isn't the project's.
        library.Forget(library.Makings()[0]);
        equal("a project that's taken out holds nothing, and its list stays", (library.Makings().Count, library.Find("paint-1-4")!.Choices.Version, library.Find("paint-1-4")!.Choices.HeldBy.Count, File.Exists(file), File.Exists(library.Home.Projects)), (0, "v1.4", 0, true, false));
        Entry mine = Have(library, "Sound", "https://github.com/demo/sound", "3.0");
        Put(Path.Combine(temp, "song", "sourcebk.json"), List(""" "sound": { "version": "3.0", "from": "https://www.github.com/demo/sound.git" }, "gone": { "version": "2+", "from": "https://github.com/demo/gone" }"""));
        library.Begin(Path.Combine(temp, "song"));
        equal("a list that came with the folder counts right away", (State(), library.Find("sound")!.Choices.Version, library.Find("sound")!.Choices.Held), ("gone Missing |sound Here sound", "3.0", true));
        Directory.Move(Path.Combine(temp, "song"), Path.Combine(temp, "away"));
        library.Hold();
        Making away = library.Makings()[0];
        equal("while its folder isn't there, its programs still stay", (away.Problem, State(), library.Find("sound")!.Choices.HeldBy.Count), (Lang.Projects.Away, "gone Missing |sound Here sound", 1));
        Directory.Move(Path.Combine(temp, "away"), Path.Combine(temp, "song"));
        Put(Path.Combine(temp, "song", "sourcebk.json"), "{ broken");
        equal("a broken list is left alone, and so are the programs", (library.Makings()[0].Problem != null, Said(() => library.Tie(library.Makings()[0], mine)).Length > 0, File.ReadAllText(Path.Combine(temp, "song", "sourcebk.json")), library.Find("sound")!.Choices.Held), (true, true, "{ broken", true));
        library.Forget(library.Makings()[0]);
        equal("then it gets updates again", (library.Find("sound")!.Choices.Version, library.Find("sound")!.Choices.Held), (null as string, false));
        Entry local = library.Add(Recipe.Parse("""{ "recipe": 1, "name": "Local", "source": "file:///tmp/local", "builds": { "windows-x64": { "on": "linux", "steps": ["x"] } } }""", true));
        Install(library, local, "2026.1.1.0101+0123456789abcdef");
        equal("one that only this PC has can't go on a list", Said(() => library.Tie(library.Begin(folder), library.Find("local")!)), Lang.Projects.OnlyHere("Local"));
        Entry got = library.Add(new Obtainable(new Needed("brush", new() { Version = "2.0", From = "https://github.com/demo/brush" }, null, Having.Missing), Recipe.Parse("""{ "recipe": 1, "name": "Brush", "source": "https://github.com/demo/brush", "builds": { "windows-x64": { "steps": ["x"] } } }"""), "v2.0", null, null));
        game = library.Needs(library.Making(folder)!, "brush", new() { Version = "2.0", From = "https://github.com/demo/brush" });
        equal("one that was added for a project is its own from the start", (library.Find("brush")!.Choices.Version, string.Join(",", library.Find("brush")!.Choices.HeldBy)), ("v2.0", "my game"));
        library.Needs(game, "brush", null);
        equal("and follows the newest once no project needs it", (got.Choices.Version, library.Find("brush")!.Choices.Version), ("v2.0", null as string));
        Groups(equal, library);
    }

    /// <summary>The user's own groups, and those that fill themselves.</summary>
    static void Groups(Action<string, object?, object?> equal, Library library)
    {
        Entry paint = library.Find("paint")!, maps = library.Find("maps")!;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string In(string name) => string.Join('|', library.Programs().Where(p => Library.In(library.Collection(name)!, p, now)).Select(p => p.Id));
        library.Collect(null, new() { Name = " My   game ", Programs = ["paint"] });
        library.Collect("my game", maps, true);
        equal("a group of one's own", (library.Settings.Collections[0].Name, In("MY GAME")), ("My game", "maps|paint"));
        library.Collect("my game", paint, false);
        library.Collect("My game", library.Collection("My game")! with { Name = "Map" });
        equal("with another name, and one less", (In("map"), library.Collection("My game")), ("maps", null as Collection));
        equal("one name for one group", (Said(() => library.Collect(null, new() { Name = "MAP" })), Said(() => library.Collect(null, new() { Name = "a,b" })), Said(() => library.Collect("x", paint, true))), (Lang.Collections.There("MAP"), Lang.Shelf.BadName, Lang.Collections.None("x")));
        library.Sort(paint, ["Graphics and design"]);
        library.Change(library.Find("sound")!, c => c with { Opened = now.AddDays(-100) });
        library.Change(library.Find("maps")!, c => c with { Opened = now.AddDays(-10) });
        library.Collect(null, new() { Name = "Old", When = new() { Unopened = 90 } });
        library.Collect(null, new() { Name = "Art", When = new() { Category = "graphics and design", Kind = Kinds.App } });
        equal("by when something was last opened", In("Old"), "sound");
        equal("or what it's for", In("Art"), "paint");
        equal("nobody puts something into those", (Said(() => library.Collect("Old", paint, true)), Said(() => library.Collect(null, new() { Name = "None", When = new() }))), (Lang.Collections.Itself("Old"), Lang.Collections.NoRule));
        Filter filter = new(Collection: library.Collection("Map"));
        equal("the library can show only that", string.Join('|', Shelf.Arrange(library.Programs().Select(p => new Shelved(p, Shelf.Of(p))), filter, "none", "name").SelectMany(g => g.Programs).Select(p => p.Entry.Id)), "maps");
        library.Remove(maps);
        equal("a program that's removed isn't in it anymore", library.Collection("Map")!.Programs.Count, 0);
        library.Uncollect("Map");
        equal("a group that's deleted leaves its programs", (library.Settings.Collections.Count, library.Find("paint") != null), (2, true));
    }
}
