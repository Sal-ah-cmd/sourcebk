using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace SourceBK;

/// <summary>How a program in a cage gets to the internet: through "Exe", which reaches a doorkeeper over "Channel".</summary>
public sealed record Door(string Exe, string Channel);

/// <summary>
/// Stands at a build's only way out while its packages are downloaded. The cage itself has no internet at all then. A small
/// program in there takes every connection to here, and only those to known package sites go on. It works like any proxy,
/// so npm, NuGet and the like need nothing special. What they send is encrypted, and it stays that way: this only looks at
/// where a connection is going.
/// </summary>
public sealed partial class Doorkeeper : IDisposable
{
    const int Waiting = 4, Longest = 16 << 10;
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    readonly HashSet<string> allowed;
    readonly Action<string> log;
    readonly CancellationTokenSource over = new();
    readonly SortedSet<string> refused = new(StringComparer.Ordinal), reached = new(StringComparer.Ordinal);
    readonly string? folder; // Linux only: with the socket in it.
    readonly Socket? socket;

    public string Channel { get; }

    /// <summary>Where it wanted to go and couldn't.</summary>
    public IReadOnlyList<string> Refused { get { lock (refused) return [.. refused]; } }
    public IReadOnlyList<string> Reached { get { lock (reached) return [.. reached]; } }

    /// <summary>How a site is reached. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, Task<Stream>> Connect { get; set; } = Out;

    public Doorkeeper(IEnumerable<string> sites, string cage, Action<string> log)
    {
        allowed = new(sites, StringComparer.OrdinalIgnoreCase);
        this.log = log;
        string name = $"SourceBK.{Guid.NewGuid():N}";
        if (OperatingSystem.IsWindows())
        {
            Channel = name;
            string who = WindowsProcess.Identity(cage).Value;
            for (int i = 0; i < Waiting; i++) _ = Listen(Pipe(name, who, i == 0), name, who);
            return;
        }
        folder = Path.Combine(Path.GetTempPath(), name[..20]);
        Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Channel = Path.Combine(folder, "door");
        socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Bind(new UnixDomainSocketEndPoint(Channel));
        socket.Listen(64);
        _ = Accept();
    }

    async Task Listen(NamedPipeServerStream pipe, string name, string who)
    {
        while (true)
        {
            try { await pipe.WaitForConnectionAsync(over.Token).ConfigureAwait(false); }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException) { await pipe.DisposeAsync().ConfigureAwait(false); if (over.IsCancellationRequested) return; pipe = Pipe(name, who, false); continue; }
            _ = Serve(pipe);
            pipe = Pipe(name, who, false);
        }
    }

    async Task Accept()
    {
        try { while (true) _ = Serve(new NetworkStream(await socket!.AcceptAsync(over.Token).ConfigureAwait(false), true)); }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
    }

    /// <summary>One connection from the cage, from beginning to end.</summary>
    async Task Serve(Stream from)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(over.Token);
        limit.CancelAfter(Patience);
        await using (from.ConfigureAwait(false))
            try
            {
                if (await Head(from, limit.Token).ConfigureAwait(false) is not { } asked) return;
                string? host = Wanted(asked);
                if (host == null || !allowed.Contains(host))
                {
                    Refuse(host ?? (Uri.TryCreate(asked.Split(' ').ElementAtOrDefault(1), UriKind.Absolute, out Uri? to) && to.Host.Length is > 0 and < 254 ? to.Host.ToLowerInvariant() : "?"));
                    await Say(from, "403 Not a known package site", limit.Token).ConfigureAwait(false);
                    return;
                }
                Stream site;
                try { site = await Connect(host, limit.Token).ConfigureAwait(false); }
                catch (Exception ex) when (ex is SocketException or IOException) { log($"{host} doesn't answer: {ex.Message}"); await Say(from, "502 It doesn't answer", limit.Token).ConfigureAwait(false); return; }
                await using (site.ConfigureAwait(false))
                {
                    await Say(from, "200 Connection established", limit.Token).ConfigureAwait(false);
                    // Many sites share the same servers. Those go by the name that's asked for next, so that one has to be the same.
                    byte[]? hello = await Record(from, limit.Token).ConfigureAwait(false);
                    if (hello == null) return;
                    if (Named(hello) is var name && !host.Equals(name, StringComparison.OrdinalIgnoreCase)) { Refuse(name ?? "?", host); return; }
                    lock (reached) if (reached.Add(host)) log($"Connected to {host}");
                    limit.CancelAfter(Timeout.InfiniteTimeSpan);
                    await site.WriteAsync(hello, limit.Token).ConfigureAwait(false);
                    Task there = from.CopyToAsync(site, limit.Token), back = site.CopyToAsync(from, limit.Token);
                    await Task.WhenAny(there, back).ConfigureAwait(false);
                    if (there.IsCompletedSuccessfully) await Task.WhenAny(back, Task.Delay(Patience, limit.Token)).ConfigureAwait(false); // It has said everything. The answer may still be coming.
                    limit.Cancel();
                    foreach (Task one in new[] { there, back }) try { await one.ConfigureAwait(false); } catch (Exception ex) when (Ordinary(ex)) { }
                }
            }
            catch (Exception ex) when (Ordinary(ex)) { }

        static bool Ordinary(Exception ex) => ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException;
    }

    void Refuse(string host, string? pretended = null)
    {
        lock (refused) if (!refused.Add(host)) return;
        log(pretended == null ? $"Refused: {host} isn't one of the sites that packages come from" : $"Refused: it asked for {pretended}, and then for {host}");
    }

    static ValueTask Say(Stream to, string what, CancellationToken cancel) => to.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {what}\r\n{(what[0] == '2' ? "" : "Content-Length: 0\r\nConnection: close\r\n")}\r\n"), cancel);

    // ---- What it asks for ----

    [GeneratedRegex(@"^CONNECT ([A-Za-z0-9.-]{1,253}):443 HTTP/1\.[01]$")] private static partial Regex Ask();

    /// <summary>The site in "CONNECT example.com:443 HTTP/1.1". Null for anything else: without encryption, nobody knows who answers.</summary>
    internal static string? Wanted(string line) => Ask().Match(line) is { Success: true } match ? match.Groups[1].Value.TrimEnd('.').ToLowerInvariant() : null;

    /// <summary>The first line of a question. Everything up to the empty line is read. Byte by byte, because what comes after it isn't part of it.</summary>
    static async Task<string?> Head(Stream from, CancellationToken cancel)
    {
        byte[] one = new byte[1];
        List<byte> all = [];
        while (all.Count < Longest)
        {
            if (await from.ReadAsync(one, cancel).ConfigureAwait(false) == 0) return null;
            all.Add(one[0]);
            if (all.Count >= 4 && all[^1] == '\n' && all[^2] == '\r' && all[^3] == '\n') return Encoding.ASCII.GetString([.. all]).Split('\r')[0];
        }
        return null;
    }

    /// <summary>The first piece of an encrypted connection, in which a program says hello. Null if it isn't one.</summary>
    static async Task<byte[]?> Record(Stream from, CancellationToken cancel)
    {
        byte[] head = new byte[5];
        if (await from.ReadAtLeastAsync(head, 5, false, cancel).ConfigureAwait(false) < 5) return null;
        int length = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(3));
        if (head[0] != 22 || head[1] != 3 || length is 0 or > Longest) return head;
        byte[] all = new byte[5 + length];
        head.CopyTo(all, 0);
        await from.ReadExactlyAsync(all.AsMemory(5), cancel).ConfigureAwait(false);
        return all;
    }

    /// <summary>The site that a program names when it says hello. Null if it names none, or hides that the real one is another.</summary>
    internal static string? Named(byte[] record)
    {
        try
        {
            ReadOnlySpan<byte> at = record.AsSpan(5);
            if (at[0] != 1) return null;
            int length = at[1] << 16 | at[2] << 8 | at[3];
            at = at.Slice(4, length)[34..];                                                 // Its version and a random number.
            at = at[(1 + at[0])..];                                                         // The session.
            at = at[(2 + BinaryPrimitives.ReadUInt16BigEndian(at))..];                      // How it can encrypt.
            at = at[(1 + at[0])..];                                                         // And compress.
            at = at.Slice(2, BinaryPrimitives.ReadUInt16BigEndian(at));
            string? name = null;
            while (at.Length > 0)
            {
                int kind = BinaryPrimitives.ReadUInt16BigEndian(at), size = BinaryPrimitives.ReadUInt16BigEndian(at[2..]);
                ReadOnlySpan<byte> part = at.Slice(4, size);
                at = at[(4 + size)..];
                if (kind == 0xfe0d) return null; // An encrypted hello. The name that can be read isn't the one that counts.
                if (kind != 0) continue;
                if (name != null || part[2] != 0 || BinaryPrimitives.ReadUInt16BigEndian(part) != part.Length - 2 || BinaryPrimitives.ReadUInt16BigEndian(part[3..]) != part.Length - 5) return null;
                name = Encoding.ASCII.GetString(part[5..]);
            }
            return name;
        }
        catch (ArgumentOutOfRangeException) { return null; }
        catch (IndexOutOfRangeException) { return null; }
    }

    // ---- Out ----

    /// <summary>Straight there, or through the proxy that this PC uses itself.</summary>
    static async Task<Stream> Out(string host, CancellationToken cancel)
    {
        Uri site = new($"https://{host}/");
        Uri? through = System.Net.Http.HttpClient.DefaultProxy.IsBypassed(site) ? null : System.Net.Http.HttpClient.DefaultProxy.GetProxy(site);
        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(through?.Host ?? host, through?.Port ?? 443, cancel).ConfigureAwait(false);
            NetworkStream stream = new(socket, true);
            if (through == null) return stream;
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"CONNECT {host}:443 HTTP/1.1\r\nHost: {host}:443\r\n\r\n"), cancel).ConfigureAwait(false);
            string? said = await Head(stream, cancel).ConfigureAwait(false);
            return said?.Split(' ').ElementAtOrDefault(1) == "200" ? stream : throw new IOException(said ?? "nothing");
        }
        catch { socket.Dispose(); throw; }
    }

    // ---- Windows ----

    /// <summary>One place for one connection, that only the user and this one cage can open. It's marked for programs of low trust, which everything in a cage is.</summary>
    static unsafe NamedPipeServerStream Pipe(string name, string who, bool first)
    {
        string me = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{me})(A;;0x12019b;;;{who})S:(ML;;NW;;;LW)", 1, out nint rules, 0)) throw new Problem(Lang.Build.PrepareSandbox);
        try
        {
            SecurityAttributes attributes = new() { Length = (uint)sizeof(SecurityAttributes), Descriptor = rules };
            // Both ways, without waiting, and nobody else can have the name already. In bytes, and not from other PCs.
            SafePipeHandle pipe = CreateNamedPipeW($@"\\.\pipe\{name}", 3u | 0x40000000 | (first ? 0x80000u : 0), 8, 255, 65536, 65536, 0, &attributes);
            return pipe.IsInvalid ? throw new Problem(Lang.Build.Windows(Lang.Build.PrepareSandbox, new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError()).Message)) : new(PipeDirection.InOut, true, false, pipe);
        }
        finally { LocalFree(rules); }
    }

    [StructLayout(LayoutKind.Sequential)] struct SecurityAttributes { public uint Length; public nint Descriptor; public int Inherit; }
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial SafePipeHandle CreateNamedPipeW(string name, uint open, uint mode, uint most, uint output, uint input, uint time, SecurityAttributes* attributes);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out nint rules, nint size);
    [LibraryImport("kernel32.dll")] private static partial nint LocalFree(nint pointer);

    public void Dispose()
    {
        over.Cancel();
        socket?.Dispose();
        if (folder != null) try { Directory.Delete(folder, true); } catch (IOException) { }
    }
}
