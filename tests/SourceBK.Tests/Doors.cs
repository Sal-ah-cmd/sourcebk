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

        BuildEntry node = TypeBook.Bundled.All().First(t => t.Name == "Electron").Builds["windows-x64"];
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
