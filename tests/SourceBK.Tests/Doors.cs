using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using SourceBK;

/// <summary>The way out of the sandbox for builds that download packages: where it leads, and where it doesn't.</summary>
static class Doors
{
    const string? No = null;

    /// <summary>Notes the first thing a program says, and doesn't answer.</summary>
    sealed class Deaf : Stream
    {
        public MemoryStream Said { get; } = new();
        public override void Write(byte[] buffer, int offset, int count) => Said.Write(buffer, offset, count);
        public override int Read(byte[] buffer, int offset, int count) => 0;
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => 0;
        public override long Position { get => 0; set { } }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => 0;
        public override void SetLength(long value) { }
    }

    static byte[] Hello(string host)
    {
        Deaf deaf = new();
        using SslStream secure = new(deaf);
        try { secure.AuthenticateAsClient(host); } catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException) { }
        return deaf.Said.ToArray();
    }

    /// <summary>The same hello with one more piece in it.</summary>
    static byte[] With(byte[] hello, int kind)
    {
        int at = 5 + 4 + 34; // To where the pieces are counted.
        at += 1 + hello[at];
        at += 2 + (hello[at] << 8 | hello[at + 1]);
        at += 1 + hello[at];
        List<byte> all = [.. hello, (byte)(kind >> 8), (byte)kind, 0, 1, 0];
        void Add(int where, int bytes) { int value = 0; for (int i = 0; i < bytes; i++) value = value << 8 | all[where + i]; value += 5; for (int i = bytes - 1; i >= 0; i--) { all[where + i] = (byte)value; value >>= 8; } }
        Add(3, 2); Add(6, 3); Add(at, 2);
        return [.. all];
    }

    public static void Words(Action<string, object?, object?> equal)
    {
        equal("a question for one site is read", Doorkeeper.Wanted("CONNECT registry.npmjs.org:443 HTTP/1.1"), "registry.npmjs.org");
        equal("however it's written", Doorkeeper.Wanted("CONNECT Registry.NPMjs.org.:443 HTTP/1.1"), "registry.npmjs.org");
        equal("not one for another port", Doorkeeper.Wanted("CONNECT registry.npmjs.org:22 HTTP/1.1"), No);
        equal("and none without encryption", Doorkeeper.Wanted("GET http://registry.npmjs.org/left-pad HTTP/1.1"), No);
        byte[] hello = Hello("registry.npmjs.org");
        equal("the name in a hello is found", Doorkeeper.Named(hello), "registry.npmjs.org");
        equal("one more piece in it changes nothing", Doorkeeper.Named(With(hello, 0x1234)), "registry.npmjs.org");
        equal("unless it says that the name is only for show", Doorkeeper.Named(With(hello, 0xfe0d)), No);
        equal("a hello without a name isn't enough", Doorkeeper.Named(Hello("127.0.0.1")), No);
        int bad = 0;
        for (int i = 0; i < hello.Length; i++) try { _ = Doorkeeper.Named(hello[..i]); } catch { bad++; }
        for (int i = 5; i < hello.Length; i++) try { byte[] other = [.. hello]; other[i] ^= 0xff; _ = Doorkeeper.Named(other); } catch { bad++; }
        equal("a broken one does no harm", bad, 0);
        equal("a site is a name and nothing else", string.Join(' ', new[] { "example.com", "a-b.example.co.uk", "*.example.com", "example.com/x", "example", "1.2.3.4", "example.com:80", "-a.com", "" }.Where(Recipe.Site)), "example.com a-b.example.co.uk");

        BuildEntry node = TypeBook.Known.All().First(t => t.Name == "Electron").Builds["windows-x64"];
        equal("a build with npm gets to npm's site, and with nothing allowed not to where scripts get things", (Toolbox.Sites(node, new(), false).Contains("registry.npmjs.org"), Toolbox.Sites(node, new(), false).Contains("artifacts.electronjs.org"), Toolbox.Sites(node, new(), true).Contains("artifacts.electronjs.org")), (true, false, true));
        equal("and to what the user allows", Toolbox.Sites(node, new() { Sites = ["example.com"] }, false).Contains("example.com"), true);
    }

    static string? Program(string name) => OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, name + ".exe") is var there && File.Exists(there) ? there : null : File.Exists("/usr/bin/" + name) ? "/usr/bin/" + name : null;

    /// <summary>Compiles it where there's a compiler and nothing to install from. On Windows it's there already.</summary>
    internal static bool Ready(Action<string> say)
    {
        string there = Path.Combine(AppContext.BaseDirectory, "bundled", "door");
        if (Directory.Exists(there)) return true;
        if (OperatingSystem.IsWindows() || Program("cc") is not { } cc) { say("skipped: there's no door here"); return false; }
        string? up = AppContext.BaseDirectory;
        while (up != null && !File.Exists(Path.Combine(up, "tools", "door", "door.c"))) up = Path.GetDirectoryName(up);
        if (up == null) return false;
        Directory.CreateDirectory(there);
        List<string> said = [];
        if (Runner.Run(new(cc, ["-O2", "-o", Path.Combine(there, "door"), Path.Combine(up, "tools", "door", "door.c"), "-lpthread"], there, Surroundings.Everything()), said.Add) == 0) return true;
        Directory.Delete(there, true);
        throw new Exception(string.Join('\n', said));
    }

    /// <summary>Real packages from the real npm. Only by name, because it needs the internet and an npm that's installed.</summary>
    public static void Real(Action<string, object?, object?> equal, string temp)
    {
        if (OperatingSystem.IsWindows() || !Ready(Console.WriteLine) || (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').FirstOrDefault(p => File.Exists(Path.Combine(p, "npm"))) is not { } node) return;
        Home home = new(Path.Combine(temp, "library"));
        ProgramFolder folder = home.Program("demo");
        LocalBuild place = new();
        ReadyTool door = new Toolbox(home, Library.ThisSystem).Prepare(new Dictionary<string, string> { ["door"] = "any" }, _ => { }, default)[0];
        using IDisposable inside = place.Enter(folder);
        foreach (string needed in new[] { folder.Source, folder.Temp }) Directory.CreateDirectory(needed);
        File.WriteAllText(Path.Combine(folder.Source, "package.json"), """{ "name": "demo", "version": "1.0.0", "dependencies": { "left-pad": "1.3.0", "express": "4.21.2" } }""");
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = $"{node}:{Surroundings.SystemPath}";
        if (Environment.GetEnvironmentVariable("NODE_EXTRA_CA_CERTS") is { } own) { File.Copy(own, Path.Combine(folder.Temp, "own.pem"), true); env["NODE_EXTRA_CA_CERTS"] = Path.Combine(folder.Temp, "own.pem"); }
        foreach (string name in new[] { "TEMP", "TMP", "TMPDIR", "HOME" }) env[name] = folder.Temp;
        BuildRoom room = new(folder, [], [], env, [node, "/usr/bin"], [node, door.Root!]) { Sites = Toolbox.Sites(new() { Tools = { ["node"] = "any" } }, new(), false), Door = door.Exe! };
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        int code = place.Run(room, new("npm install --no-audit --no-fund --ignore-scripts"), true, line => Console.WriteLine($"     {line}"), default);
        Console.WriteLine($"     {clock.Elapsed.TotalSeconds:0.0} seconds, {Directory.GetDirectories(Path.Combine(folder.Source, "node_modules")).Length} packages");
        equal("npm gets real packages through the door", (code, File.Exists(Path.Combine(folder.Source, "node_modules", "left-pad", "index.js")), room.Refused.Count), (0, true, 0));
    }

    /// <summary>
    /// Projects in several pieces link those to each other, and package managers keep links of their own. With the real Node.js,
    /// where there's one, because the way it makes them is what has to work.
    /// </summary>
    public static void Linked(Action<string, object?, object?> equal, string temp)
    {
        string name = OperatingSystem.IsWindows() ? "node.exe" : "node";
        if ((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, name)).FirstOrDefault(File.Exists) is not { } node) { Console.WriteLine("skipped: there's no Node.js here"); return; }
        ProgramFolder folder = new Home(Path.Combine(temp, "library")).Program("demo");
        LocalBuild place = new();
        using IDisposable inside = place.Enter(folder);
        foreach (string needed in new[] { folder.Temp, folder.Build, Path.Combine(folder.Source, "packages", "one") }) Directory.CreateDirectory(needed);
        File.Copy(new FileInfo(node).ResolveLinkTarget(true)?.FullName ?? node, Path.Combine(folder.Source, name));
        File.WriteAllText(Path.Combine(folder.Source, "packages", "one", "index.js"), "module.exports = 1");
        File.WriteAllText(Path.Combine(folder.Source, ".settings"), "before");
        File.WriteAllText(Path.Combine(folder.Source, "try.js"), """
            const fs = require('fs'), path = require('path'), here = process.cwd(), temp = process.env.TEMP;
            const tried = (name, what) => { try { what(); console.log('good: ' + name); } catch (e) { console.log(`bad: ${name}: ${e.code} ${e.syscall} ${e.message}`); } };
            const link = (to, at) => () => { fs.mkdirSync(path.dirname(at), { recursive: true }); fs.symlinkSync(to, at, 'junction'); fs.readdirSync(at); };
            tried('changes a file of the project', () => fs.writeFileSync('.settings', 'after'));
            tried('a piece of the project', link(path.join(here, 'packages', 'one'), path.join(here, 'node_modules', 'one')));
            tried('and it is found there', () => { if (require(path.join(here, 'node_modules', 'one')) !== 1) throw new Error('no'); });
            tried('the build folder', link(path.join(here, '..', 'build'), path.join(temp, 'a', 'build')));
            tried('a new folder', () => { fs.mkdirSync(path.join(here, 'fresh')); link(path.join(here, 'fresh'), path.join(temp, 'b', 'fresh'))(); });
            tried('the project itself', link(here, path.join(temp, 'c', 'project')));
            """);
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Surroundings.SystemPath;
        foreach (string one in new[] { "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA" }) env[one] = place.Seen(folder, folder.Temp);
        List<string> said = [];
        int code = place.Run(new(folder, [], [], env, [], []), new($"./{name} try.js"), false, said.Add, default);
        equal("Node.js runs in the sandbox", code, 0);
        foreach (string bad in said.Where(s => !s.StartsWith("good: ", StringComparison.Ordinal) && !s.StartsWith("> ", StringComparison.Ordinal))) Console.WriteLine($"     {bad}");
        equal("it can do all of that", (said.Count(s => s.StartsWith("good: ", StringComparison.Ordinal)), said.Count(s => s.StartsWith("bad: ", StringComparison.Ordinal))), (6, 0));
        place.Ready(folder);
        if (OperatingSystem.IsWindows()) equal("and nothing of it is a way out once it has ended", Directory.Exists(Path.Combine(folder.Source, "node_modules", "one")), false);
        equal("while what it led to is still there", File.Exists(Path.Combine(folder.Source, "packages", "one", "index.js")), true);
    }

    /// <summary>What programs in the sandbox find under NUL. Windows itself keeps them away from it.</summary>
    public static void Nowhere(Action<string, object?, object?> equal, string temp, string who)
    {
        ProgramFolder folder = new Home(temp).Program("demo");
        LocalBuild place = new();
        using IDisposable inside = place.Enter(folder);
        foreach (string needed in new[] { folder.Temp, folder.Source }) Directory.CreateDirectory(needed);
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Surroundings.SystemPath;
        foreach (string one in new[] { "TEMP", "TMP", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA" }) env[one] = place.Seen(folder, folder.Temp);
        string Say(string command)
        {
            List<string> said = [];
            place.Run(new(folder, [], [], env, [Environment.SystemDirectory], []) { Nowhere = true }, new($"cmd.exe /d /c \"{command}\""), false, line => { lock (said) said.Add(line.Trim()); }, new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token);
            return string.Join('|', said.Skip(1).Where(l => l.Length > 0));
        }
        equal($"{who}: what nobody wants goes nowhere", Say("echo hi>nul && echo fine"), "fine");
        equal($"{who}: and for what that starts", Say("cmd /d /c cmd /d /c echo hi^^^>nul && echo fine"), "fine");
        equal($"{who}: nothing comes out of it", Say("findstr x <nul & echo end"), "end");
        Say("copy /y nul empty.txt");
        equal($"{who}: an empty file can be made with it", File.Exists(Path.Combine(folder.Source, "empty.txt")) ? new FileInfo(Path.Combine(folder.Source, "empty.txt")).Length : -1, 0L);
        equal($"{who}: many at once", Say("for /l %i in (1,1,60) do @start /b cmd /d /c echo number%i^>nul"), "");
        equal($"{who}: drives are where they were", Say("cd"), place.Seen(folder, folder.Source));
        // GitHub's machine has signed in an administrator. Someone ordinary under that same sign-in can't see or make any drives, and builds go on without.
        if (Drives.Target("C:") != null) equal($"{who}: what drives stand for is known", (Drives.Told().Contains($"{place.Seen(folder, folder.Work)[..2]}=\\Device\\"), Drives.Told().Contains("C:=\\Device\\")), (true, true));
        equal($"{who}: outside, it's what it always was", File.Exists(Path.Combine(temp, "NUL")), false);
        using FileStream real = new("NUL", FileMode.Open, FileAccess.Write);
        equal($"{who}: and can be written to", real.CanWrite, true);
    }

    /// <summary>The same as someone who isn't an administrator, as most people are. Windows starts that one by itself.</summary>
    public static void Ordinary(Action<string, object?, object?> equal, string temp)
    {
        Directory.CreateDirectory(temp);
        string said = Path.Combine(temp, "said.txt"), me = Environment.ProcessPath!;
        string command = Path.GetFileNameWithoutExtension(me) == "dotnet" ? $"\\\"{me}\\\" \\\"{typeof(Doors).Assembly.Location}\\\"" : $"\\\"{me}\\\"";
        using (Process? started = Process.Start(new ProcessStartInfo("runas.exe") { Arguments = $"/trustlevel:0x20000 \"{command} nowhere-ordinary \\\"{said}\\\"\"", UseShellExecute = false })) started?.WaitForExit();
        for (int i = 0; i < 240 && !(File.Exists(said + ".done")); i++) Thread.Sleep(500);
        foreach (string line in File.Exists(said) ? File.ReadAllLines(said) : ["nothing|ran|at all"]) if (line.Split('\t') is [var what, var got, var wanted]) equal(what, got, wanted); else equal("it ran", line, "");
    }

    /// <summary>With a real program in the real sandbox, and a site that's made up.</summary>
    public static void Through(Action<string, object?, object?> equal, string temp)
    {
        if (!Ready(Console.WriteLine) || Program("curl") is not { } curl) return;
        Home home = new(Path.Combine(temp, "library"));
        ProgramFolder folder = home.Program("demo");
        LocalBuild place = new();
        ReadyTool door = new Toolbox(home, Library.ThisSystem).Prepare(new Dictionary<string, string> { ["door"] = "any" }, _ => { }, default)[0];
        using RSA key = RSA.Create(2048);
        using X509Certificate2 made = new CertificateRequest("CN=made up", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
        using X509Certificate2 own = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
        TcpListener site = new(IPAddress.Loopback, 0);
        site.Start();
        List<string> asked = [];
        byte[] large = RandomNumberGenerator.GetBytes(3 << 20);
        _ = Task.Run(async () => { while (true) _ = Answer(await site.AcceptTcpClientAsync()); });
        async Task Answer(TcpClient one)
        {
            using (one)
                try
                {
                    using SslStream secure = new(one.GetStream());
                    await secure.AuthenticateAsServerAsync(own);
                    using StreamReader reader = new(secure);
                    string what = await reader.ReadLineAsync() ?? "";
                    while (await reader.ReadLineAsync() is { Length: > 0 }) { }
                    lock (asked) asked.Add(what);
                    byte[] body = what.Contains("large") ? large : Encoding.UTF8.GetBytes("a package");
                    await secure.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"));
                    await secure.WriteAsync(body);
                }
                catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException) { }
        }
        int port = ((IPEndPoint)site.LocalEndpoint).Port;
        Func<string, CancellationToken, Task<Stream>> was = Doorkeeper.Connect;
        List<string> went = [];
        Doorkeeper.Connect = async (host, cancel) =>
        {
            lock (went) went.Add(host);
            Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(IPAddress.Loopback, port, cancel);
            return new NetworkStream(socket, true);
        };
        try
        {
            using IDisposable inside = place.Enter(folder);
            foreach (string needed in new[] { folder.Source, folder.Temp }) Directory.CreateDirectory(needed);
            Dictionary<string, string> env = Surroundings.Clean();
            env["PATH"] = Surroundings.SystemPath;
            foreach (string name in new[] { "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA" }) env[name] = place.Seen(folder, folder.Temp);
            string free = OperatingSystem.IsWindows() ? "--ssl-no-revoke " : "";
            (int Code, List<string> Said, BuildRoom Room) Try(string what, bool internet = true)
            {
                BuildRoom room = new(folder, [], [], env, [Path.GetDirectoryName(curl)!], [Path.GetDirectoryName(curl)!, place.Seen(folder, door.Root!), door.Root!]) { Sites = ["packages.example"], Door = place.Seen(folder, door.Exe!) };
                List<string> said = [];
                return (place.Run(room, new($"curl -sS -k {free}--max-time 40 {what}"), internet, said.Add, default), said, room);
            }
            string Got(string name) => File.Exists(Path.Combine(folder.Source, name)) ? File.ReadAllText(Path.Combine(folder.Source, name)) : "nothing";

            (int code, List<string> said, BuildRoom room) = Try("-o one.txt https://packages.example/one");
            equal("a package comes in through the door", (code, Got("one.txt"), room.Refused.Count), (0, "a package", 0));
            if (code != 0) foreach (string line in said) Console.WriteLine($"     {line}");
            equal("and it's said where it went", said.Contains("Connected to packages.example"), true);
            (code, said, room) = Try("-o large.bin https://packages.example/large");
            equal("so does a large one, unchanged", code == 0 && File.ReadAllBytes(Path.Combine(folder.Source, "large.bin")).AsSpan().SequenceEqual(large), true);
            (code, _, room) = Try("--parallel -o a1 https://packages.example/1 -o a2 https://packages.example/2 -o a3 https://packages.example/3 -o a4 https://packages.example/4 -o a5 https://packages.example/5 -o a6 https://packages.example/6 -o a7 https://packages.example/7 -o a8 https://packages.example/8");
            equal("and many at once", (code, Enumerable.Range(1, 8).Count(i => Got($"a{i}") == "a package")), (0, 8));

            went.Clear();
            (code, said, room) = Try("-o two.txt https://elsewhere.example/two");
            equal("another site is refused, and that's noted", (code != 0, Got("two.txt"), string.Join(' ', room.Refused), went.Count), (true, "nothing", "elsewhere.example", 0));
            equal("the log names it", said.Exists(l => l.Contains("elsewhere.example isn't one of the sites")), true);
            (code, said, room) = Try("-o three.txt --connect-to elsewhere.example:443:packages.example:443 https://elsewhere.example/three");
            equal("one site can't be asked for while another one is meant", (code != 0, Got("three.txt"), string.Join(' ', room.Refused)), (true, "nothing", "elsewhere.example"));
            (code, _, room) = Try("-f -o four.txt http://packages.example/four");
            equal("nothing goes out without encryption", (code != 0, Got("four.txt"), string.Join(' ', room.Refused)), (true, "nothing", "packages.example"));

            lock (asked) asked.Clear();
            (code, _, _) = Try($"--noproxy * -o five.txt https://127.0.0.1:{port}/five");
            equal("around the door, there's nothing on this PC to reach", (code != 0, Got("five.txt"), asked.Count), (true, "nothing", 0));
            (code, _, _) = Try("--noproxy * --connect-timeout 5 -o six.txt https://140.82.121.4/six");
            equal("and nothing in the internet", (code != 0, Got("six.txt")), (true, "nothing"));
            (code, _, _) = Try("-o seven.txt https://packages.example/seven", false);
            equal("a step that only builds has no door", (code != 0, Got("seven.txt")), (true, "nothing"));
        }
        finally
        {
            Doorkeeper.Connect = was;
            site.Stop();
            place.Forget(folder);
        }
    }
}

/// <summary>What a project writes about its versions, and what of that is shown.</summary>
static class Telling
{
    static string Plain(string text) => string.Join(" | ", Notes.Read(text).Select(l => $"{l.Kind.ToString()[0]}{(l.Level > 0 ? l.Level : "")} {l.Text}"));

    public static void Read(Action<string, object?, object?> equal)
    {
        equal("headings, items and text are told apart", Plain("## What's new\r\n\r\nA lot.\r\n\r\n- One\r\n  - Two\r\n1. Three\r\n* [x] Four"), "H What's new | T A lot. | I One | I1 Two | I Three | I Four");
        equal("marks for how it looks go", Plain("**Bold** and *slanted* and `code_with_marks` and __both__ and snake_case_name, 2 * 3 * 4"), "T Bold and slanted and code_with_marks and both and snake_case_name, 2 * 3 * 4");
        equal("a link is only its text", Plain("See [the notes](https://example.com/a(b)c) and <https://example.com>"), "T See the notes and https://example.com");
        equal("pictures and hidden parts aren't there", Plain("![logo](https://example.com/track.png)<!-- secret\nmore --><img src=\"https://example.com/x.png\" width=3>Text"), "T Text");
        equal("nor is a picture that's a link", Plain("[![badge](https://example.com/b.svg)](https://example.com) Hello"), "T Hello");
        equal("other code becomes text", Plain("<details><summary>More</summary><b>Bold</b> &amp; <kbd>Ctrl</kbd></details>"), "T More | T Bold & Ctrl");
        equal("but not what only looks like code", Plain("if a < b and c > d"), "T if a < b and c > d");
        equal("links to a project's own pages get short", Plain("* Fix it by @someone in https://github.com/a/b/pull/123\n* https://github.com/a/b/commit/0123456789abcdef"), "I Fix it by @someone in #123 | I 0123456");
        equal("the line with all changes isn't news", Plain("**Full Changelog**: https://github.com/a/b/compare/v1...v2"), "");
        equal("a table is read line by line", Plain("| Name | What |\n|---|:-:|\n| a | b |"), "T Name   What | T a   b");
        equal("code stays as it is", Plain("```c\nint *a = **b;\n```\nafter"), "C int *a = **b; | T after");
        equal("a line in between is none", Plain("One\n---\nTwo"), "T One | T Two");
        equal("nothing turns the text around", Plain("exe\u202Egpj.\u200B"), "T exegpj.");
        equal("it ends somewhere", (Notes.Read(string.Join('\n', Enumerable.Repeat("x", 5000))).Count, Notes.Read(new string('x', 100000))[0].Text.Length), (301, 1001));
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (string evil in new[] { new string('[', 20000), new string('*', 20000), string.Concat(Enumerable.Repeat("[a](", 5000)), string.Concat(Enumerable.Repeat("<a ", 8000)), new string('_', 20000), string.Concat(Enumerable.Repeat("- | ", 5000)), string.Concat(Enumerable.Repeat("**a ", 5000)), new string(' ', 20000) + "x", string.Concat(Enumerable.Repeat("<!--", 5000)), string.Concat(Enumerable.Repeat("<img ", 5000)), string.Concat(Enumerable.Repeat("[a](x ", 5000)) })
        {
            TimeSpan before = clock.Elapsed;
            Notes.Read(evil);
            if ((clock.Elapsed - before).TotalSeconds > 0.5) Console.WriteLine($"     {evil[..6]} {(clock.Elapsed - before).TotalSeconds}");
        }
        equal("and nobody can keep it busy for long", clock.Elapsed.TotalSeconds < 5, true);
        if (clock.Elapsed.TotalSeconds >= 5) Console.WriteLine($"     {clock.Elapsed.TotalSeconds}");
    }

    /// <summary>With a made-up site.</summary>
    public static void Between(Action<string, object?, object?> equal, string temp)
    {
        Func<string, CancellationToken, byte[]> was = Makers.Get, had = Notes.Get;
        string asked = "";
        static byte[] Bytes(string text) => System.Text.Encoding.UTF8.GetBytes(text.Replace('\'', '"'));
        static string One(string tag, string? body, bool early = false) => $"{{'tag_name':'{tag}','prerelease':{(early ? "true" : "false")},'published_at':'2026-12-0{tag[^1]}T00:00:00Z','body':{(body == null ? "null" : $"'{body}'")},'assets':[]}}";
        try
        {
            Makers.Get = (_, _) => Bytes($"[{One("v1.4", "Four")},{One("v1.4-beta.1", "Beta", true)},{One("v1.3", "")},{One("v1.2", "# Two\\r\\n- Fixed")},{One("v1.1", "One")}]");
            Notes.Get = (url, _) => { asked = url; return Bytes("[{'sha':'cccccccc','commit':{'message':'Third\\n\\nmore'}},{'sha':'bbbbbbbb','commit':{'message':'Merge pull request #1'}},{'sha':'abababab','commit':{'message':'Second'}},{'sha':'aaaaaaaa','commit':{'message':'First'}}]"); };
            Library library = new(new Home(temp));
            Entry Have(string version, string? latest, string commit = "aaaaaaaa")
            {
                Makers.Forget();
                Recipe recipe = Recipe.Parse("""{ "name": "Demo", "source": "https://github.com/a/demo", "builds": { "any": { "steps": ["x"] } } }""");
                Entry entry = library.Change(library.Add(recipe), c => c with { Latest = latest });
                Files.Write(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = "Demo", Version = version, Commit = commit, Source = recipe.Source, Start = "demo.exe" }));
                return library.Find(entry.Id)!;
            }
            string Said(WhatsNew? news) => news == null ? "null" : string.Join(", ", news.Releases.Select(r => $"{r.Release}: {string.Join('/', r.Lines.Select(l => l.Text))}").Concat(news.Changes.Select(c => $"+{c}")).Append(news.More ? "more" : "")).TrimEnd(' ', ',');
            equal("everything since the version in use is shown, the newest first", Said(library.News(Have("v1.1", "v1.4"))), "v1.4: Four, v1.2: Two/Fixed");
            equal("without a newer one, it's what came with this one", Said(library.News(Have("v1.2", "v1.2"))), "v1.2: Two/Fixed");
            Makers.Get = (_, _) => Bytes($"[{One("v1.4", null)},{One("v1.3", null)}]");
            equal("without any notes, it's what was changed in the code", Said(library.News(Have("v1.3", "v1.4"))), "+Third, +Second");
            equal("up to the version that's out", asked, "https://api.github.com/repos/a/demo/commits?sha=v1.4&per_page=100");
            equal("and if that goes too far back, it's said", Said(library.News(Have("v1.3", "v1.4", "dddddddd"))), "+Third, +Second, +First, more");
            Notes.Get = (_, _) => Bytes("{'message':'no'}");
            equal("a site that can't say leaves nothing", Said(library.News(Have("v1.3", "v1.4"))), "");
        }
        finally { Makers.Get = was; Notes.Get = had; Makers.Forget(); }
    }
}
