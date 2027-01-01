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
}
