using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>What a locked-in program may reach. Everything not listed is off limits.</summary>
public sealed record Cage(string Name, bool Internet, IReadOnlyList<string> Write, IReadOnlyList<string> Read)
{
    /// <summary>What drives and devices are called in there. Without that, it's as for everyone else.</summary>
    internal Names? Names { get; init; }
}

/// <summary>One program to start. It's never handed to a shell, so nothing in it can turn into a second command.</summary>
public sealed record Launch(string Exe, IReadOnlyList<string> Args, string Folder, IReadOnlyDictionary<string, string> Env)
{
    public Cage? Cage { get; init; }

    /// <summary>Its way to the internet, if its cage has none.</summary>
    public Door? Door { get; init; }

    /// <summary>Freezes it while a drive is plugged in that the cage can't keep it from.</summary>
    public DriveGuard? Guard { get; init; }
    public bool Background { get; init; }

    /// <summary>How long it may stay silent before it counts as stuck. A stuck step would hold up everything after it.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(30);
}

public static partial class Runner
{
    /// <summary>Runs a program hidden, passes on what it prints line by line, and returns its exit code. -1: it got stuck.</summary>
    public static int Run(Launch launch, Action<string>? line = null, CancellationToken cancel = default)
    {
        cancel.ThrowIfCancellationRequested();
        object gate = new();
        int quiet = 0;
        void Heard(string text)
        {
            Interlocked.Exchange(ref quiet, 0);
            if (line == null) return;
            lock (gate) line(Clean(text));
        }

        // Counts waits instead of looking at the clock, so time the PC spends asleep isn't held against it.
        TimeSpan step = TimeSpan.FromMilliseconds(Math.Min(10_000, launch.Patience.TotalMilliseconds / 4));
        int limit = (int)(launch.Patience / step);
        using IRunning running = OperatingSystem.IsWindows() ? WindowsProcess.Start(launch, Heard) : LinuxProcess.Start(launch, Heard);
        using IDisposable? minded = launch.Guard?.Mind(running);
        using CancellationTokenRegistration stop = cancel.Register(running.Kill);
        while (!running.Wait(step))
        {
            if (launch.Guard is { Held.Count: > 0 }) { Interlocked.Exchange(ref quiet, 0); continue; } // It's silent because it's frozen.
            if (Interlocked.Increment(ref quiet) < limit) continue;
            running.Kill();
            running.Wait(TimeSpan.FromSeconds(10));
            Heard($"Stopped {Path.GetFileName(launch.Exe)}: nothing heard from it for {launch.Patience.TotalMinutes:0} minutes.");
            return -1;
        }
        cancel.ThrowIfCancellationRequested();
        return running.ExitCode;
    }

    /// <summary>
    /// Starts a program and watches it for a moment. If it's still running then, or has shown a window for a while, that's
    /// good enough, and it's ended together with everything it has started.
    /// </summary>
    public static Tried Try(Launch launch, TimeSpan most, Action<string>? line = null, CancellationToken cancel = default)
    {
        cancel.ThrowIfCancellationRequested();
        object gate = new();
        int left = 200; // Of what it prints. Some print without end.
        void Heard(string text) { lock (gate) if (left-- > 0) line?.Invoke(Clean(text)); }
        TimeSpan step = TimeSpan.FromMilliseconds(250), waited = TimeSpan.Zero, shown = TimeSpan.Zero;
        List<string> windows = [];
        using IRunning running = OperatingSystem.IsWindows() ? WindowsProcess.Start(launch, Heard) : LinuxProcess.Start(launch, Heard);
        using IDisposable? minded = launch.Guard?.Mind(running);
        using CancellationTokenRegistration stop = cancel.Register(running.Kill);
        while (!running.Wait(step))
        {
            if (launch.Guard is { Held.Count: > 0 }) continue; // Frozen.
            waited += step;
            foreach (string title in running.Windows()) if (!windows.Contains(title)) windows.Add(title);
            if (windows.Count > 0) shown += step;
            if (waited < most && shown < TimeSpan.FromSeconds(3)) continue;
            running.Kill();
            running.Wait(TimeSpan.FromSeconds(10));
            cancel.ThrowIfCancellationRequested();
            return new(null, windows);
        }
        cancel.ThrowIfCancellationRequested();
        return new(running.ExitCode, windows);
    }

    // Colors and cursor moves that tools print for a terminal.
    [GeneratedRegex(@"\x1B\[[0-9;?]*[A-Za-z]|\x1B\][^\x07]*\x07|[\x00-\x08\x0B-\x1F]")] private static partial Regex Codes();
    static string Clean(string text) => Codes().Replace(text, "");

    /// <summary>Splits a command into words. Quotes keep words together; a backslash is just a backslash.</summary>
    public static List<string> Words(string command)
    {
        List<string> words = [];
        StringBuilder word = new();
        char quote = '\0';
        bool open = false;
        foreach (char c in command)
        {
            if (quote != 0)
            {
                if (c == quote) quote = '\0';
                else word.Append(c);
            }
            else if (c is '"' or '\'') { quote = c; open = true; }
            else if (char.IsWhiteSpace(c))
            {
                if (word.Length > 0 || open) words.Add(word.ToString());
                word.Clear();
                open = false;
            }
            else word.Append(c);
        }
        if (quote != 0) throw new Problem(Lang.Recipe.OpenQuote(command));
        if (word.Length > 0 || open) words.Add(word.ToString());
        return words;
    }

    [GeneratedRegex(@"\{([a-z][a-z0-9_-]*)\}")] private static partial Regex Placeholder();

    /// <summary>
    /// Splits first and fills in afterwards, so a value with spaces stays one word. A word that is only a placeholder may
    /// become several words, or none: that's how a part's extra options get in.
    /// </summary>
    public static List<string> Fill(string command, IReadOnlyDictionary<string, string> values, IReadOnlySet<string> lists)
    {
        List<string> words = [];
        foreach (string word in Words(command))
        {
            if (word.Length > 2 && word[0] == '{' && word[^1] == '}' && lists.Contains(word[1..^1])) words.AddRange(Words(values[word[1..^1]]));
            else words.Add(Fill(word, values));
        }
        return words;
    }

    public static string Fill(string text, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(text, m => values.TryGetValue(m.Groups[1].Value, out string? value) ? value
            : throw new Problem(Lang.Recipe.Undefined(m.Value)));

    /// <summary>Finds a program by name in the given folders only.</summary>
    public static string? Find(string name, IEnumerable<string> folders)
    {
        string[] endings = !OperatingSystem.IsWindows() || Path.HasExtension(name) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? [""] : [".exe", ".cmd", ".bat"];
        foreach (string folder in folders)
            foreach (string ending in endings)
                if (File.Exists(Path.Combine(folder, name + ending))) return Path.Combine(folder, name + ending);
        return null;
    }
}

interface IRunning : IDisposable
{
    bool Wait(TimeSpan time);
    void Kill();

    /// <summary>Stops it and everything it has started where they are, until it's thawed. Doing it twice changes nothing.</summary>
    void Freeze();
    void Thaw();

    /// <summary>The titles of the windows it shows on the screen of its own that it has in a cage.</summary>
    IReadOnlyList<string> Windows() => [];
    int ExitCode { get; }
}

/// <summary>Linux: bubblewrap builds the cage from namespaces.</summary>
sealed partial class LinuxProcess : IRunning
{
    readonly Process process;

    LinuxProcess(Process process) => this.process = process;

    public static LinuxProcess Start(Launch launch, Action<string> heard)
    {
        ProcessStartInfo info = new()
        {
            FileName = launch.Exe, WorkingDirectory = launch.Folder, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
        };
        if (launch.Cage is { } cage)
        {
            info.FileName = "/usr/bin/bwrap";
            foreach (string part in Bars(cage)) info.ArgumentList.Add(part);
            if (launch.Door is { } door) foreach (string part in new[] { "--ro-bind", Path.GetDirectoryName(door.Channel)!, Path.GetDirectoryName(door.Channel)! }) info.ArgumentList.Add(part);
            foreach (string part in new[] { "--chdir", launch.Folder, "--" }) info.ArgumentList.Add(part);
            foreach (string part in launch.Door is { } way ? new[] { way.Exe, way.Channel, launch.Exe, launch.Exe } : [launch.Exe]) info.ArgumentList.Add(part);
        }
        foreach (string arg in launch.Args) info.ArgumentList.Add(arg);
        info.Environment.Clear();
        foreach ((string key, string value) in launch.Env) info.Environment[key] = value;
        Process process = new() { StartInfo = info };
        process.OutputDataReceived += (_, e) => { if (e.Data != null) heard(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) heard(e.Data); };
        try { process.Start(); }
        catch (Win32Exception ex) { throw new Problem(Lang.Build.CouldntStart(launch.Exe, ex.Message)); }
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new(process);
    }

    /// <summary>Starts a finished program in a cage and leaves it alone.</summary>
    public static Process? Open(Launch launch)
    {
        ProcessStartInfo info = new() { FileName = "/usr/bin/bwrap", WorkingDirectory = launch.Folder, UseShellExecute = false };
        foreach (string part in Bars(launch.Cage!).Skip(1).Concat(["--chdir", launch.Folder, "--", launch.Exe, .. launch.Args])) info.ArgumentList.Add(part); // All but the end that comes with SourceBK's own.
        info.Environment.Clear();
        foreach ((string key, string value) in launch.Env) info.Environment[key] = value;
        return Process.Start(info);
    }

    static IEnumerable<string> Bars(Cage cage)
    {
        foreach (string part in new[] { "--die-with-parent", "--new-session", "--unshare-all" }) yield return part;
        if (cage.Internet) yield return "--share-net";
        foreach (string dir in new[] { "/usr", "/etc", "/opt" })
            if (Directory.Exists(dir)) foreach (string part in new[] { "--ro-bind", dir, dir }) yield return part;
        foreach (string dir in new[] { "bin", "sbin", "lib", "lib64" })
            if (Directory.Exists("/" + dir)) foreach (string part in new[] { "--symlink", "usr/" + dir, "/" + dir }) yield return part;
        foreach (string part in new[] { "--proc", "/proc", "--dev", "/dev", "--tmpfs", "/tmp" }) yield return part;
        // DNS often sits behind a link into /run.
        if (cage.Internet && File.Exists("/run/systemd/resolve/stub-resolv.conf")) foreach (string part in new[] { "--ro-bind", "/run/systemd/resolve", "/run/systemd/resolve" }) yield return part;
        foreach (string dir in cage.Read) foreach (string part in new[] { "--ro-bind", dir, dir }) yield return part;
        foreach (string dir in cage.Write) foreach (string part in new[] { "--bind", dir, dir }) yield return part;
    }

    public bool Wait(TimeSpan time)
    {
        if (!process.WaitForExit(time)) return false;
        process.WaitForExit(); // Also drains the output that is still on its way.
        return true;
    }

    public void Kill()
    {
        try { process.Kill(true); }
        catch (InvalidOperationException) { } // Already gone.
        catch (Win32Exception) { }
    }

    bool frozen;
    public void Freeze() { if (!frozen) Signal(19); frozen = true; }
    public void Thaw() { if (frozen) Signal(18); frozen = false; }

    /// <summary>Tells it and everything below it to stop, or to go on.</summary>
    void Signal(int what)
    {
        if (process.HasExited) return;
        Dictionary<int, int> parents = [];
        foreach (string folder in Directory.GetDirectories("/proc"))
            try { if (int.TryParse(Path.GetFileName(folder), out int id) && File.ReadAllText(Path.Combine(folder, "stat")) is var stat) parents[id] = int.Parse(stat[(stat.LastIndexOf(')') + 2)..].Split(' ')[1]); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Ended meanwhile.
        List<int> all = [process.Id];
        for (int i = 0; i < all.Count; i++) all.AddRange(parents.Where(p => p.Value == all[i]).Select(p => p.Key));
        foreach (int id in all) kill(id, what);
    }

    [System.Runtime.InteropServices.LibraryImport("libc")] private static partial int kill(int process, int signal);

    public int ExitCode => process.ExitCode;
    public void Dispose() => process.Dispose();
}
