using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// A program made of pages. Browsers don't let those do much when they're opened as files, so SourceBK hands them out itself:
/// only to this PC, each under a name of its own. So nothing that one of them saves in the browser mixes with another's.
/// </summary>
public static partial class Web
{
    public const string First = "index.html";

    /// <summary>Folders that tools put the finished pages into. Everywhere else, pages are more likely examples or reports.</summary>
    static readonly string[] Usual = ["dist", "build", "out", "public", "www", "_site", "site", "release", "docs", "browser", "app", "web"];

    [GeneratedRegex(@"(^|/)(node_modules|\.[^/]+|coverage|tests?|__tests__|e2e|specs?|storybook-static|reports?|playwright-report|examples?|demos?|fixtures?|templates?)(/|$)", RegexOptions.IgnoreCase)] private static partial Regex Elsewhere();

    /// <summary>The folder among some files that has the finished pages. "" is the folder itself, null is none. Of what was "built", the names of folders say something.</summary>
    public static string? Best(IEnumerable<string> files, bool built = true)
    {
        List<string> all = [.. files.Select(f => f.Replace('\\', '/'))];
        return all.Where(f => (f == First || f.EndsWith("/" + First, StringComparison.Ordinal)) && !Elsewhere().IsMatch(f)).Select(f => f == First ? "" : f[..^(First.Length + 1)])
            .OrderByDescending(d => (built && Usual.Contains(d.Split('/')[^1]) ? 20 : 0) + (all.Exists(f => Of(d, f) && f.EndsWith(".js", StringComparison.Ordinal)) ? 10 : 0) - 3 * (d.Length == 0 ? 0 : d.Count(c => c == '/') + 1)).ThenBy(d => d, StringComparer.Ordinal).FirstOrDefault();
        static bool Of(string folder, string file) => folder.Length == 0 || file.StartsWith(folder + "/", StringComparison.Ordinal);
    }

    /// <summary>True if the page on top of a folder has all of its scripts and styles there, in a way that browsers understand.</summary>
    internal static bool Whole(string folder)
    {
        string first = Path.Combine(folder, First);
        if (!File.Exists(first) || new FileInfo(first).Length > 4 << 20) return false;
        int there = 0;
        try
        {
            foreach (Match part in Pages.Parts().Matches(File.ReadAllText(first)))
            {
                string name = Uri.UnescapeDataString(part.Groups[1].Value);
                if (name.Contains(':') || name.StartsWith("//", StringComparison.Ordinal)) continue; // From elsewhere.
                string at = Path.GetFullPath(Path.Combine(folder, name.TrimStart('/')));
                if (!Files.Inside(folder, at) || !File.Exists(at) || name.Contains("node_modules/") || Path.GetExtension(name).ToLowerInvariant() is not (".js" or ".mjs" or ".css" or ".ico" or ".png" or ".svg" or ".json" or ".webmanifest")) return false;
                there++;
            }
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or IOException or UriFormatException or ArgumentException) { return false; }
        return there > 0;
    }

    /// <summary>What the browser shows as its address. Names that end in "localhost" never leave this PC.</summary>
    public static string Address(Entry entry, int port) => $"http://{Named(entry)}:{port}{new Pages(entry.Folder.App).Base}/";
    internal static string Named(Entry entry) => $"{entry.Id}.localhost";

    /// <summary>The note of the one that hands out the pages right now: which process, and where. Without it, that one ends.</summary>
    public static string Note(ProgramFolder program) => Path.Combine(program.Root, "serving.txt");

    /// <summary>A place that nothing else uses now. What's saved in the browser belongs to it, so it's kept for good.</summary>
    internal static int Free(string id, IReadOnlyCollection<int> taken)
    {
        int first = (int)(BitConverter.ToUInt32(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(id))) % Span);
        for (int i = 0; i < Span; i++)
            if (Lowest + (first + i) % Span is var port && !taken.Contains(port) && Opened(port) is { } there) { there.Stop(); return port; }
        throw new Problem(Lang.Web.NoPlace);
    }
    const int Lowest = 41000, Span = 7000; // Windows gives programs that don't care others than these.

    /// <summary>Only for this PC. Nobody else in the network can even connect.</summary>
    static TcpListener? Opened(int port)
    {
        TcpListener there = new(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
        try { there.Start(); return there; }
        catch (SocketException) { return null; }
    }

    /// <summary>Who answers there: this program's own pages, something else, or nobody.</summary>
    internal static async Task<bool?> Asks(Entry entry, int port)
    {
        try
        {
            using CancellationTokenSource enough = new(TimeSpan.FromSeconds(3));
            using TcpClient client = new();
            await client.ConnectAsync(IPAddress.Loopback, port, enough.Token);
            NetworkStream stream = client.GetStream();
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HEAD / HTTP/1.1\r\nHost: {Named(entry)}:{port}\r\nConnection: close\r\n\r\n"), enough.Token);
            using StreamReader reader = new(stream, Encoding.ASCII);
            return (await reader.ReadToEndAsync(enough.Token)).Contains($"\r\n{Says}: {entry.Id}\r\n", StringComparison.Ordinal);
        }
        catch (SocketException) { return null; }
        catch (Exception ex) when (ex is IOException or OperationCanceledException) { return false; }
    }
    internal const string Says = "X-SourceBK";

    /// <summary>
    /// Hands out a program's pages until nobody has asked for any in a long time, its note is gone or the program is. Returns
    /// false if something else has its place.
    /// </summary>
    public static bool Serve(Entry entry, TimeSpan patience, CancellationToken cancel)
    {
        if (entry.Choices.Port is not { } port || Opened(port) is not { } listener) return false;
        string note = Note(entry.Folder), mine = $"{Environment.ProcessId} {port} {Guid.NewGuid():N}";
        using Server server = new(entry.Folder.App, entry.Id, $"{Named(entry)}:{port}", entry.Choices.Alone);
        // Browsers ask there first on some PCs. It's as private as the other one.
        TcpListener? also = null;
        if (Socket.OSSupportsIPv6) try { also = new(IPAddress.IPv6Loopback, port) { ExclusiveAddressUse = true }; also.Start(); } catch (SocketException) { also = null; }
        try
        {
            Files.Write(note, mine);
            _ = server.Listen(listener);
            if (also != null) _ = server.Listen(also);
            while (!cancel.WaitHandle.WaitOne(500))
            {
                if (DateTime.UtcNow - server.Asked > patience) break;
                if (!Mine()) break;
            }
        }
        finally
        {
            listener.Stop();
            also?.Stop();
            if (Mine()) File.Delete(note);
        }
        return true;

        bool Mine()
        {
            try { return File.ReadAllText(note) == mine; }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; } // Someone is just looking at it.
        }
    }

    static string Own(string app) => Path.Combine(app, SourceBK.Own.Originals, "page.ico");

    /// <summary>Its icon as Windows wants it, for shortcuts. Null if it has none that fits.</summary>
    public static string? Mark(Entry entry) => entry.Kind == Kinds.Web && Own(entry.Folder.App) is var file && File.Exists(file) ? file : null;

    /// <summary>Keeps a picture of its own as an icon file, next to the pages.</summary>
    internal static void Wear(string app, string picture)
    {
        byte[] data = File.ReadAllBytes(picture);
        try
        {
            // A PNG fits into an icon as it is. It begins with how wide and how high it is.
            if (data.AsSpan().StartsWith(Picture.PngStart) && data.Length > 33)
            {
                int wide = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16)), high = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20));
                if (wide != high || wide is < 48 or > 1024) return;
                data = Icons.Write([new(Math.Min(wide, 256), Math.Min(high, 256), 0, 1, 32, data)]);
            }
            _ = Icons.Read(data);
            Directory.CreateDirectory(Path.GetDirectoryName(Own(app))!);
            File.WriteAllBytes(Own(app), data);
        }
        catch (Problem) { } // Then it has SourceBK's.
    }

    /// <summary>The picture that stands for it: what it names for a phone's home screen, or the largest of the usual ones. Null if there's none that can be used.</summary>
    public static string? Icon(string folder)
    {
        string first = Path.Combine(folder, First);
        if (!File.Exists(first) || new FileInfo(first).Length > 4 << 20) return null;
        List<(string File, int Size)> found = [];
        void Add(string from, string name, int size)
        {
            name = name.Split('?', '#')[0];
            if (name.Contains("://") || name.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || !Pictures.Contains(Path.GetExtension(name).ToLowerInvariant())) return;
            string at = Path.GetFullPath(Path.Combine(name.StartsWith('/') ? folder : from, Uri.UnescapeDataString(name).TrimStart('/')));
            if (Files.Inside(folder, at) && Files.Straight(folder, at) && File.Exists(at) && new FileInfo(at).Length < 8 << 20) found.Add((at, size));
        }
        try
        {
            foreach (Match link in Links().Matches(File.ReadAllText(first)))
            {
                string tag = link.Value;
                if (Place().Match(tag) is not { Success: true } place || Role().Match(tag) is not { Success: true } role) continue;
                string what = role.Groups[1].Value.ToLowerInvariant(), name = place.Groups[1].Value;
                if (what == "manifest") { string at = Path.GetFullPath(Path.Combine(folder, name.TrimStart('/'))); if (Files.Inside(folder, at) && File.Exists(at) && new FileInfo(at).Length < 1 << 20) foreach ((string src, int size) in Icons(File.ReadAllText(at))) Add(Path.GetDirectoryName(at)!, src, size); }
                else if (what.Contains("icon")) Add(folder, name, Size().Match(tag) is { Success: true } s ? int.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture) : what.Contains("apple") ? 180 : 32);
            }
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or IOException or UriFormatException or ArgumentException) { }
        foreach (string name in new[] { "apple-touch-icon.png", "icon.png", "logo.png", "favicon.png", "favicon.ico" }) Add(folder, name, 16);
        return found.OrderBy(f => f.Size > 512).ThenByDescending(f => f.Size).Select(f => f.File).FirstOrDefault();

        static IEnumerable<(string, int)> Icons(string manifest)
        {
            List<(string, int)> named = [];
            try
            {
                using JsonDocument all = JsonDocument.Parse(manifest.TrimStart('\uFEFF'));
                if (all.RootElement.ValueKind == JsonValueKind.Object && all.RootElement.TryGetProperty("icons", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement one in list.EnumerateArray().Where(o => o.ValueKind == JsonValueKind.Object).Take(50))
                        if (one.TryGetProperty("src", out JsonElement src) && src.ValueKind == JsonValueKind.String)
                            named.Add((src.GetString()!, one.TryGetProperty("sizes", out JsonElement sizes) && sizes.ValueKind == JsonValueKind.String && int.TryParse(sizes.GetString()!.Split('x', 'X')[0], out int size) ? size : 32));
            }
            catch (JsonException) { }
            return named;
        }
    }
    static readonly string[] Pictures = [".png", ".ico", ".webp", ".jpg", ".jpeg"];
    [GeneratedRegex(@"<link\b[^>]{1,2000}>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)] private static partial Regex Links();
    [GeneratedRegex(@"\bhref\s*=\s*[""']?([^""'\s>]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)] private static partial Regex Place();
    [GeneratedRegex(@"\brel\s*=\s*[""']?([a-z -]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)] private static partial Regex Role();
    [GeneratedRegex(@"\bsizes\s*=\s*[""']?(\d{1,4})x", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)] private static partial Regex Size();
}

/// <summary>The files of such a program by the address that a browser asks for. What isn't in this list doesn't exist for it.</summary>
public sealed partial class Pages
{
    readonly Dictionary<string, string> files = new(StringComparer.Ordinal);

    /// <summary>Some are made to live in a folder of a site, "/editor", and ask for their parts there. Empty for all others.</summary>
    public string Base { get; } = "";

    public Pages(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (string file in Files.List(folder))
            if (!file.Split(Path.DirectorySeparatorChar).Any(p => p.StartsWith('.'))) files["/" + file.Replace('\\', '/')] = Path.Combine(folder, file);
        if (!files.TryGetValue("/" + Web.First, out string? first) || new FileInfo(first).Length > 4 << 20) return;
        try
        {
            foreach (Match part in Parts().Matches(File.ReadAllText(first)))
            {
                string name = Uri.UnescapeDataString(part.Groups[1].Value);
                if (name[0] != '/' || name.StartsWith("//", StringComparison.Ordinal)) continue;
                if (files.ContainsKey(name)) return;
                for (int at = name.IndexOf('/', 1); at > 0; at = name.IndexOf('/', at + 1))
                    if (files.ContainsKey(name[at..])) { Base = name[..at]; return; }
            }
        }
        catch (Exception ex) when (ex is RegexMatchTimeoutException or IOException) { }
    }

    public bool Any => files.ContainsKey("/" + Web.First);

    /// <summary>
    /// The file for an address. "moved" is where it really is, for a folder without its slash. A page that isn't there is the
    /// first one's: many of these programs make up addresses of their own.
    /// </summary>
    public string? Find(string path, bool page, out string? moved)
    {
        moved = null;
        if (Base.Length > 0)
        {
            if (path is "/" || path == Base) { moved = Base + "/"; return null; }
            if (path.StartsWith(Base + "/", StringComparison.Ordinal)) path = path[Base.Length..];
        }
        if (files.TryGetValue(path, out string? file)) return file;
        if (path.EndsWith('/') && files.TryGetValue(path + Web.First, out file)) return file;
        if (!path.EndsWith('/') && files.ContainsKey($"{path}/{Web.First}")) { moved = $"{Base}{path}/"; return null; }
        if (files.TryGetValue(path + ".html", out file)) return file;
        return page && !Path.HasExtension(path) ? files.GetValueOrDefault("/" + Web.First) : null;
    }

    [GeneratedRegex(@"<(?:script|link)\b[^>]{0,2000}?\b(?:src|href)\s*=\s*[""']?([^""'\s>?#]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 2000)] internal static partial Regex Parts();
}

/// <summary>As much of a web server as it takes to hand out files. It reads nothing but addresses, and changes nothing.</summary>
sealed class Server(string folder, string id, string host, bool alone) : IDisposable
{
    const int Longest = 32 << 10, Open = 64;
    readonly SemaphoreSlim room = new(Open);
    readonly CancellationTokenSource over = new();
    readonly Lock gate = new();
    Pages pages = new(folder);
    DateTime made = Made(folder);

    /// <summary>When something was last asked for.</summary>
    public DateTime Asked { get; private set; } = DateTime.UtcNow;

    static DateTime Made(string folder) => File.GetLastWriteTimeUtc(Path.Combine(folder, ProgramFolder.Record));

    /// <summary>A new version can go in while the old one's pages are still open.</summary>
    Pages Now()
    {
        lock (gate)
        {
            if (Made(folder) is var now && now != made) (pages, made) = (new(folder), now);
            return pages;
        }
    }

    public async Task Listen(TcpListener listener)
    {
        while (!over.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(over.Token); }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException) { return; }
            await room.WaitAsync(CancellationToken.None);
            _ = Task.Run(async () =>
            {
                try { using (client) { client.NoDelay = true; await Talk(client.GetStream()); } }
                catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException) { } // The browser went away, or the file did.
                finally { room.Release(); }
            });
        }
    }

    async Task Talk(NetworkStream stream)
    {
        byte[] buffer = new byte[Longest];
        int there = 0;
        while (true)
        {
            int end;
            using (CancellationTokenSource quiet = CancellationTokenSource.CreateLinkedTokenSource(over.Token))
            {
                quiet.CancelAfter(TimeSpan.FromSeconds(there == 0 ? 60 : 10));
                while ((end = buffer.AsSpan(0, there).IndexOf("\r\n\r\n"u8)) < 0)
                {
                    if (there == buffer.Length) { await Say(stream, 431, false, null, false); return; }
                    int got = await stream.ReadAsync(buffer.AsMemory(there), quiet.Token);
                    if (got == 0) return;
                    there += got;
                }
            }
            string[] lines = Encoding.Latin1.GetString(buffer, 0, end).Split("\r\n");
            buffer.AsSpan(end + 4, there - end - 4).CopyTo(buffer);
            there -= end + 4;
            Asked = DateTime.UtcNow;
            if (!await Answer(stream, lines)) return;
        }
    }

    /// <summary>Answers one question. False if the connection ends with it.</summary>
    async Task<bool> Answer(NetworkStream stream, string[] lines)
    {
        string[] asked = lines[0].Split(' ');
        Dictionary<string, string> about = new(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines.Skip(1)) if (line.IndexOf(':') is > 0 and int at) about[line[..at].Trim()] = line[(at + 1)..].Trim();
        if (asked.Length != 3 || !asked[2].StartsWith("HTTP/1.", StringComparison.Ordinal)) { await Say(stream, 400, false, null, false); return false; }
        bool only = asked[0] == "HEAD", stays = asked[2] == "HTTP/1.1" && !about.GetValueOrDefault("Connection", "").Contains("close", StringComparison.OrdinalIgnoreCase);
        // Something with a body would have to be read to the end first. Nothing here takes any.
        if (about.ContainsKey("Transfer-Encoding") || about.GetValueOrDefault("Content-Length", "0") != "0") stays = false;
        // Another site can make up a name that leads to this PC, and would then be allowed to read what it gets.
        if (!about.GetValueOrDefault("Host", "").Equals(host, StringComparison.OrdinalIgnoreCase)) { await Say(stream, 421, only, null, false); return false; }
        if (asked[0] is not ("GET" or "HEAD")) { await Say(stream, 405, only, "Allow: GET, HEAD\r\n", stays); return stays; }
        // Other sites may lead here with a link, and nothing else.
        if (about.GetValueOrDefault("Sec-Fetch-Site") is "cross-site" && about.GetValueOrDefault("Sec-Fetch-Mode") is not "navigate") { await Say(stream, 403, only, null, stays); return stays; }
        string path;
        try { path = Uri.UnescapeDataString(asked[1].Split('?', '#')[0]); }
        catch (UriFormatException) { path = ""; }
        if (!path.StartsWith('/') || path.Any(char.IsControl)) { await Say(stream, 400, only, null, false); return false; }
        bool page = about.GetValueOrDefault("Accept", "").Contains("text/html", StringComparison.OrdinalIgnoreCase);
        string? file = Now().Find(path, page, out string? moved);
        if (moved != null) { await Say(stream, 302, only, $"Location: {string.Join('/', moved.Split('/').Select(Uri.EscapeDataString))}\r\n", stays); return stays; }
        if (file == null || !File.Exists(file)) { await Say(stream, 404, only, null, stays); return stays; }

        using FileStream from = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        long all = from.Length, start = 0, last = all - 1;
        string print = $"\"{all:x}-{File.GetLastWriteTimeUtc(file).Ticks:x}{(alone ? "-a" : "")}\"", type = Type(Path.GetExtension(file).ToLowerInvariant());
        StringBuilder head = new();
        head.Append($"Content-Type: {type}\r\nETag: {print}\r\nCache-Control: no-cache\r\nAccept-Ranges: bytes\r\n");
        if (about.GetValueOrDefault("If-None-Match") == print) { await Send(stream, 304, head, null, 0, stays); return stays; }
        int code = 200;
        // Sounds and videos are asked for in pieces.
        if (about.GetValueOrDefault("Range") is { } range && (about.GetValueOrDefault("If-Range") ?? print) == print && Piece(range, all, ref start, ref last))
        {
            if (start >= all) { await Say(stream, 416, only, $"Content-Range: bytes */{all}\r\n", stays); return stays; }
            code = 206;
            head.Append(CultureInfo.InvariantCulture, $"Content-Range: bytes {start}-{last}/{all}\r\n");
        }
        from.Position = start;
        await Send(stream, code, head, only ? null : from, last - start + 1, stays);
        return stays;
    }

    /// <summary>"bytes=0-99", "bytes=100-" or "bytes=-100". Anything else gets the whole file.</summary>
    static bool Piece(string range, long all, ref long start, ref long last)
    {
        if (!range.StartsWith("bytes=", StringComparison.Ordinal) || range[6..].Split('-') is not [var a, var b] || a.Length + b.Length is 0 or > 36) return false;
        long x = 0, y = 0;
        if (a.Length > 0 && !long.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out x) || b.Length > 0 && !long.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out y)) return false;
        if (a.Length == 0) { start = Math.Max(0, all - y); return y > 0; }
        if (b.Length > 0 && y < x) return false;
        (start, last) = (x, b.Length > 0 ? Math.Min(y, all - 1) : all - 1);
        return true;
    }

    Task Say(NetworkStream stream, int code, bool only, string? more, bool stays)
    {
        byte[] said = Encoding.ASCII.GetBytes(Named(code));
        return Send(stream, code, new StringBuilder($"Content-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\n{more}"), only ? null : new MemoryStream(said), said.Length, stays);
    }

    static string Named(int code) => code switch { 200 => "OK", 206 => "Partial Content", 302 => "Found", 304 => "Not Modified", 400 => "Bad Request", 403 => "Forbidden", 404 => "Not Found", 405 => "Method Not Allowed", 416 => "Range Not Satisfiable", 421 => "Misdirected Request", _ => "Request Header Fields Too Large" };

    async Task Send(NetworkStream stream, int code, StringBuilder more, Stream? body, long length, bool stays)
    {
        string name = Named(code);
        // No other site may show it inside itself or read from it, and browsers take a file for what it is.
        string rules = alone ? $"Content-Security-Policy: {Inside}\r\n" : "Content-Security-Policy: frame-ancestors 'self'\r\n";
        string head = $"HTTP/1.1 {code} {name}\r\n{more}{(code == 304 ? "" : $"Content-Length: {length}\r\n")}{Web.Says}: {id}\r\n{rules}X-Content-Type-Options: nosniff\r\nCross-Origin-Resource-Policy: same-origin\r\nReferrer-Policy: same-origin\r\nConnection: {(stays ? "keep-alive" : "close")}\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), over.Token);
        if (body == null) return;
        byte[] part = new byte[1 << 16];
        for (long left = length; left > 0;)
        {
            int got = await body.ReadAsync(part.AsMemory(0, (int)Math.Min(part.Length, left)), over.Token);
            if (got == 0) throw new IOException("the file is shorter now");
            await stream.WriteAsync(part.AsMemory(0, got), over.Token);
            left -= got;
        }
    }

    /// <summary>For a program that shouldn't get to the internet: the browser itself then refuses whatever isn't from here.</summary>
    const string Inside = "default-src 'self' 'unsafe-inline' 'unsafe-eval' data: blob:; connect-src 'self' data: blob:; form-action 'self'; base-uri 'self'; frame-ancestors 'self'; webrtc 'block'";

    static string Type(string ending) => ending switch
    {
        ".html" or ".htm" => "text/html; charset=utf-8", ".js" or ".mjs" or ".cjs" => "text/javascript; charset=utf-8", ".css" => "text/css; charset=utf-8", ".json" or ".map" => "application/json; charset=utf-8",
        ".webmanifest" => "application/manifest+json; charset=utf-8", ".svg" => "image/svg+xml", ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".gif" => "image/gif", ".webp" => "image/webp", ".avif" => "image/avif", ".ico" => "image/x-icon",
        ".woff" => "font/woff", ".woff2" => "font/woff2", ".ttf" => "font/ttf", ".otf" => "font/otf", ".wasm" => "application/wasm", ".txt" or ".md" => "text/plain; charset=utf-8", ".xml" => "text/xml; charset=utf-8", ".csv" => "text/csv; charset=utf-8",
        ".mp3" => "audio/mpeg", ".ogg" or ".oga" => "audio/ogg", ".wav" => "audio/wav", ".flac" => "audio/flac", ".m4a" => "audio/mp4", ".mp4" => "video/mp4", ".webm" => "video/webm", ".pdf" => "application/pdf", ".zip" => "application/zip",
        _ => "application/octet-stream",
    };

    public void Dispose()
    {
        over.Cancel();
    }
}

public sealed partial class Library
{
    /// <summary>How a helper that hands out pages is started. Tests put something else here.</summary>
    internal static Action<Entry> Helper { get; set; } = entry =>
    {
        // Started the way Explorer does it. Otherwise it would hold on to what this process writes to, and whoever reads that would wait for the helper to end.
        ProcessStartInfo info = new(Home.Window) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetDirectoryName(Home.Window)! };
        foreach (string arg in new[] { "--serve", entry.Id, Path.GetDirectoryName(Path.GetDirectoryName(entry.Folder.Root))! }) info.ArgumentList.Add(arg);
        try { using (Process.Start(info)) { } }
        catch (global::System.ComponentModel.Win32Exception ex) { throw new Problem(Lang.Library.CouldntOpen(entry.Recipe.Name, ex.Message)); }
    };

    /// <summary>Opens an address in the user's browser.</summary>
    internal static Action<string> Browse { get; set; } = address => { using (Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })) { } };

    /// <summary>True while its pages can be opened in the browser.</summary>
    public static bool Serving(Entry entry) => entry.Kind == Kinds.Web && File.Exists(Web.Note(entry.Folder)) && entry.Choices.Port is { } port && Web.Asks(entry, port).GetAwaiter().GetResult() == true;

    /// <summary>Makes sure that its pages can be opened, and returns their address.</summary>
    public string Serve(Entry entry)
    {
        entry = Now(entry);
        if (entry.Installed == null || !new Pages(entry.Folder.App).Any) throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        if (entry.Choices.Port is not { } port)
        {
            port = Web.Free(entry.Id, [.. Programs().Select(p => p.Choices.Port).OfType<int>()]);
            entry = Change(entry, c => c with { Port = port });
        }
        bool? there = Web.Asks(entry, port).GetAwaiter().GetResult();
        if (there == null)
        {
            Helper(entry);
            for (Stopwatch wait = Stopwatch.StartNew(); there == null && wait.Elapsed < TimeSpan.FromSeconds(20); there = Web.Asks(entry, port).GetAwaiter().GetResult()) Thread.Sleep(50);
        }
        return there == true ? Web.Address(entry, port) : throw new Problem(there == null ? Lang.Web.NoAnswer(entry.Recipe.Name) : Lang.Web.Taken(entry.Recipe.Name, port));
    }

    /// <summary>Stops handing out its pages. The helper ends by itself once its note is gone.</summary>
    public static void Close(Entry entry)
    {
        File.Delete(Web.Note(entry.Folder));
        if (entry.Choices.Port is { } port) for (int i = 0; i < 100 && Web.Asks(entry, port).GetAwaiter().GetResult() == true; i++) Thread.Sleep(50);
    }

    /// <summary>Whether its pages get to the internet. The browser keeps to that, and the helper tells it.</summary>
    public Entry Alone(Entry entry, bool alone)
    {
        if (entry.Choices.Alone == alone) return entry;
        bool on = Serving(entry);
        if (on) Close(entry);
        entry = Change(entry, c => c with { Alone = alone });
        if (on) Serve(entry);
        return entry;
    }
}
