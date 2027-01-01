using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace SourceBK;

/// <summary>Gets files from the internet. Nothing is used unless its fingerprint is the expected one.</summary>
public static class Downloads
{
    static readonly HttpClient Client = Create();

    static HttpClient Create()
    {
        HttpClient client = new(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None, ConnectTimeout = TimeSpan.FromSeconds(30), MaxConnectionsPerServer = 8,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        }) { Timeout = TimeSpan.FromSeconds(100) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SourceBK", "0.1"));
        return client;
    }

    /// <summary>A small file, straight into memory.</summary>
    public static byte[] Small(string url, CancellationToken cancel, int most = 64 << 10)
    {
        try
        {
            using HttpResponseMessage answer = Client.Send(new(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancel);
            answer.EnsureSuccessStatusCode();
            using Stream stream = answer.Content.ReadAsStream(cancel);
            byte[] room = new byte[most];
            int got = stream.ReadAtLeast(room, room.Length, false);
            return got < room.Length ? room[..got] : throw new Problem(Lang.Download.TooLarge(url));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    /// <summary>
    /// True if a project's server says that there's nothing at its address. False if it says anything else, or nothing at
    /// all. Of a project in Git, its page has to be gone as well as what git asks for. Some servers never have a page there.
    /// </summary>
    public static bool Missing(string link, CancellationToken cancel) =>
        State(link, cancel) is HttpStatusCode.NotFound or HttpStatusCode.Gone && (Address.Archive(link) || State($"{link.TrimEnd('/')}/info/refs?service=git-upload-pack", cancel) is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

    static HttpStatusCode? State(string url, CancellationToken cancel)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            using HttpResponseMessage answer = Client.Send(new(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, limit.Token);
            return answer.StatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return null; }
    }

    /// <summary>Sends a question and returns the answer, or null if this server doesn't answer it like that.</summary>
    public static byte[]? Ask(string url, byte[] question, string type, string wanted, Dictionary<string, string> headers, CancellationToken cancel)
    {
        const int most = 16 << 20;
        try
        {
            using HttpRequestMessage message = new(HttpMethod.Post, url) { Content = new ByteArrayContent(question) { Headers = { ContentType = new(type) } } };
            foreach ((string name, string value) in headers) message.Headers.Add(name, value);
            using HttpResponseMessage answer = Client.Send(message, HttpCompletionOption.ResponseHeadersRead, cancel);
            if (!answer.IsSuccessStatusCode || answer.Content.Headers.ContentType?.MediaType != wanted) return null;
            using Stream stream = answer.Content.ReadAsStream(cancel);
            using MemoryStream all = new();
            byte[] room = new byte[64 << 10];
            while (stream.Read(room) is > 0 and int got)
            {
                all.Write(room, 0, got);
                if (all.Length > most) return null;
            }
            return all.ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) { return null; }
        catch (TaskCanceledException) { cancel.ThrowIfCancellationRequested(); return null; }
    }

    /// <summary>Downloads to a file in several parts at once. Returns the fingerprint.</summary>
    public static string Get(string url, string file, Action<long, long>? progress, CancellationToken cancel)
    {
        try
        {
            (Uri real, long size) = Probe(url, cancel);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using (FileStream create = File.Create(file)) create.SetLength(size);
            const int parts = 6;
            long done = 0;
            Parallel.For(0, parts, new ParallelOptions { MaxDegreeOfParallelism = parts, CancellationToken = cancel }, i =>
                Part(real, file, size * i / parts, size * (i + 1) / parts, n => progress?.Invoke(Interlocked.Add(ref done, n), size), cancel));
            return Files.Hash(file);
        }
        catch (AggregateException ex) when (ex.InnerException is { } inner) { throw Explain(inner, url, cancel); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    /// <summary>A small file, in one go. Tried again twice if the connection drops. For many of them at once.</summary>
    public static void Fetch(string url, string file, CancellationToken cancel)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        for (int attempt = 1; ; attempt++)
            try
            {
                using HttpRequestMessage ask = new(HttpMethod.Get, url);
                using HttpResponseMessage answer = Client.Send(ask, HttpCompletionOption.ResponseHeadersRead, cancel);
                answer.EnsureSuccessStatusCode();
                if (answer.RequestMessage!.RequestUri!.Scheme != "https") throw new Problem(Lang.Download.NotSafe(new Uri(url).Host));
                using Stream from = answer.Content.ReadAsStream(cancel);
                using FileStream to = File.Create(file);
                from.CopyTo(to);
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && attempt < 3 && !cancel.IsCancellationRequested) { Thread.Sleep(attempt * 1000); }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    static Exception Explain(Exception ex, string url, CancellationToken cancel) =>
        cancel.IsCancellationRequested ? new OperationCanceledException(cancel) : ex as Problem ?? (ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests } && url.StartsWith("https://api.", StringComparison.Ordinal) ? new Problem(Lang.Download.TooOften(new Uri(url).Host[4..])) : null) ?? new Problem(Lang.Download.Couldnt(new Uri(url).Host, ex.Message));

    /// <summary>Follows redirects, and asks how big the file is.</summary>
    internal static (Uri Real, long Size) Probe(string url, CancellationToken cancel)
    {
        using HttpRequestMessage ask = new(HttpMethod.Get, url) { Headers = { Range = new(0, 0) } };
        using HttpResponseMessage answer = Client.Send(ask, HttpCompletionOption.ResponseHeadersRead, cancel);
        answer.EnsureSuccessStatusCode();
        if (answer.RequestMessage!.RequestUri!.Scheme != "https") throw new Problem(Lang.Download.NotSafe(new Uri(url).Host));
        if (answer.StatusCode != HttpStatusCode.PartialContent || answer.Content.Headers.ContentRange?.Length is not { } size)
            throw new Problem(Lang.Download.NoSize(new Uri(url).Host));
        return (answer.RequestMessage.RequestUri, size);
    }

    /// <summary>The first bytes of a file, without the rest.</summary>
    public static byte[] Beginning(string url, int most, CancellationToken cancel)
    {
        try
        {
            (Uri real, long size) = Probe(url, cancel);
            byte[] room = new byte[Math.Min(size, most)];
            if (room.Length == 0) return room;
            using Stream input = Open(real, 0, room.Length, cancel);
            return room[..input.ReadAtLeast(room, room.Length, false)];
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    static void Part(Uri url, string file, long from, long to, Action<int> got, CancellationToken cancel)
    {
        byte[] buffer = new byte[1 << 17];
        using FileStream output = new(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        output.Position = from;
        for (int attempt = 1; from < to; attempt++)
        {
            try
            {
                using Stream input = Open(url, from, to, cancel);
                int n;
                while (from < to && (n = Read(input, buffer.AsMemory(0, (int)Math.Min(buffer.Length, to - from)), cancel)) > 0)
                {
                    output.Write(buffer, 0, n);
                    from += n;
                    got(n);
                }
                if (from < to) throw new IOException(Lang.Download.ClosedEarly);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && attempt < 4 && !cancel.IsCancellationRequested) { Thread.Sleep(1000 * attempt); }
        }
    }

    /// <summary>A read that gives up on a connection that has gone quiet for a minute.</summary>
    static int Read(Stream input, Memory<byte> buffer, CancellationToken cancel)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromMinutes(1));
        try { return input.ReadAsync(buffer, limit.Token).AsTask().GetAwaiter().GetResult(); }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException(Lang.Download.WentQuiet); }
    }

    internal static Stream Open(Uri url, long from, long to, CancellationToken cancel)
    {
        HttpRequestMessage ask = new(HttpMethod.Get, url) { Headers = { Range = new(from, to - 1) } };
        HttpResponseMessage answer = Client.Send(ask, HttpCompletionOption.ResponseHeadersRead, cancel);
        answer.EnsureSuccessStatusCode();
        if (answer.StatusCode != HttpStatusCode.PartialContent) throw new Problem(Lang.Download.WholeFile);
        return answer.Content.ReadAsStream(cancel);
    }

    /// <summary>
    /// Takes single files out of a zip that stays on the server. Godot's templates are 1.35 GB; a Windows build needs 36 MB of them.
    /// </summary>
    public static void GetParts(string url, IReadOnlyDictionary<string, string> parts, string folder, Action<long, long>? progress, CancellationToken cancel)
    {
        try
        {
            (Uri real, long size) = Probe(url, cancel);
            using RemoteFile remote = new(real, size, cancel);
            using ZipArchive zip = new(remote, ZipArchiveMode.Read);
            long all = parts.Keys.Sum(name => zip.GetEntry(name)?.CompressedLength ?? 0), before = remote.Fetched;
            remote.Progress = fetched => progress?.Invoke(Math.Min(fetched - before, all), Math.Max(all, 1));
            foreach ((string name, string print) in parts)
            {
                ZipArchiveEntry entry = zip.GetEntry(name) ?? throw new Problem(Lang.Download.NotInThere(name));
                string target = Path.Combine(folder, name);
                if (!Files.Inside(folder, target)) throw new Problem(Lang.Download.LeadsOut);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, true);
                if (Files.Hash(target) != print) throw new Problem(Lang.Download.WrongFile(name));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    /// <summary>
    /// What a server says about a file without sending it: when it last changed, and a fingerprint of what was said. The
    /// fingerprint is another one once the file is another one. Null if that link doesn't lead to a file.
    /// </summary>
    public static (DateTimeOffset? Changed, string Print)? About(string url, CancellationToken cancel)
    {
        try
        {
            using HttpResponseMessage answer = Client.Send(new(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancel);
            answer.EnsureSuccessStatusCode();
            HttpContentHeaders head = answer.Content.Headers;
            if (head.ContentType?.MediaType == "text/html") return null;
            string said = head is { LastModified: { } changed, ContentLength: { } size } ? $"{changed.ToUnixTimeSeconds()} {size}" : answer.Headers.ETag?.Tag ?? $"{head.LastModified} {head.ContentLength}";
            return (head.LastModified, Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(said)))[..40]);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { throw Explain(ex, url, cancel); }
    }

    /// <summary>Downloads a file in one go, from a server that may not know its size. For source code, which has no known fingerprint.</summary>
    public static void Whole(string url, string file, Action<long, long?> progress, CancellationToken cancel)
    {
        const long most = 8L << 30;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using HttpResponseMessage answer = Client.Send(new(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancel);
                answer.EnsureSuccessStatusCode();
                if (answer.RequestMessage!.RequestUri!.Scheme != "https") throw new Problem(Lang.Download.NotSafe(new Uri(url).Host));
                long? size = answer.Content.Headers.ContentLength;
                if (size > most) throw new Problem(Lang.Download.Over8);
                using Stream input = answer.Content.ReadAsStream(cancel);
                using FileStream output = File.Create(file);
                byte[] room = new byte[1 << 17];
                while (Read(input, room, cancel) is > 0 and int got)
                {
                    output.Write(room, 0, got);
                    if (output.Length > most) throw new Problem(Lang.Download.Over8);
                    progress(output.Length, size);
                }
                if (size != null && output.Length != size) throw new IOException(Lang.Download.ClosedEarly);
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
            {
                if (attempt == 3 || cancel.IsCancellationRequested || ex is HttpRequestException { StatusCode: not null }) throw Explain(ex, url, cancel);
                Thread.Sleep(1000 * attempt);
            }
        }
    }

    public static void Unpack(string archive, string name, string folder)
    {
        Files.Delete(folder);
        Directory.CreateDirectory(folder);
        try
        {
            // Both refuse entries that would land outside the folder.
            if (name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase))
            {
                using GZipStream stream = new(File.OpenRead(archive), CompressionMode.Decompress);
                TarFile.ExtractToDirectory(stream, folder, true);
            }
            else ZipFile.ExtractToDirectory(archive, folder, true);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException) { throw new Problem(Lang.Download.CouldntUnpack(name, ex.Message)); }
    }

    /// <summary>A file on a server that can be read from any position, like one on disk. Reads ahead in blocks of 1 MB.</summary>
    sealed class RemoteFile(Uri url, long size, CancellationToken cancel) : Stream
    {
        const int Block = 1 << 20;
        byte[] block = [];
        long at, start = -1;
        public long Fetched { get; private set; }
        public Action<long>? Progress { get; set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (at >= size) return 0;
            if (start < 0 || at < start || at >= start + block.Length)
            {
                start = at;
                block = new byte[(int)Math.Min(Block, size - at)];
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        using Stream input = Open(url, start, start + block.Length, cancel);
                        input.ReadExactly(block);
                        break;
                    }
                    catch (Exception ex) when (ex is HttpRequestException or IOException && attempt < 4 && !cancel.IsCancellationRequested) { Thread.Sleep(1000 * attempt); }
                }
                Fetched += block.Length;
                Progress?.Invoke(Fetched);
            }
            int n = (int)Math.Min(count, start + block.Length - at);
            Array.Copy(block, at - start, buffer, offset, n);
            at += n;
            return n;
        }

        public override long Seek(long offset, SeekOrigin origin) => at = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => at + offset, _ => size + offset };
        public override long Position { get => at; set => at = value; }
        public override long Length => size;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
