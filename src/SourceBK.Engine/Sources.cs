using System.Text;

namespace SourceBK;

/// <summary>Where source code comes from. The engine asks only these questions.</summary>
public interface ISource
{
    bool Handles(string link);

    /// <summary>Which releases are there?</summary>
    List<string> Releases(string link, CancellationToken cancel);

    /// <summary>Puts one release into a folder and returns exactly which one it is.</summary>
    string Fetch(string link, string release, string folder, Action<Progress> say, Action<string> log, CancellationToken cancel);

    /// <summary>The files that came with a fetched release, without anything a build added since.</summary>
    IReadOnlyList<string> Tracked(string folder);

    /// <summary>Lists a release's files, and puts only the wanted ones into an empty folder. Quick, even for a huge project.</summary>
    IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel);
}

public sealed class GitSource(Toolbox tools) : ISource
{
    static readonly Dictionary<string, string> Wanted = new() { ["git"] = "2+" };
    string? git;

    public bool Handles(string link) => link.StartsWith("https://", StringComparison.Ordinal);

    string Git(Action<Progress> say, CancellationToken cancel) => git ??= tools.Prepare(Wanted, say, cancel)[0].Exe!;

    // Nothing from the project runs here: no hooks, no local or ext transports, no filters.
    static readonly string[] Safe =
        ["-c", "core.longpaths=true", "-c", "core.hooksPath=/dev/null", "-c", "protocol.allow=never", "-c", "protocol.https.allow=always", "-c", "core.fsmonitor=false", "-c", "advice.detachedHead=false"];

    // A link in a project could point anywhere on this PC. As on most PCs with Windows, it becomes a plain text file.
    static string[] Links => OperatingSystem.IsWindows() ? ["-c", "core.symlinks=false"] : [];

    int Run(string folder, Action<string>? line, TimeSpan patience, CancellationToken cancel, params string[] args)
    {
        Dictionary<string, string> env = Surroundings.Everything();
        env["GIT_TERMINAL_PROMPT"] = "0"; // Never stop to ask for a login behind a hidden window.
        env["GCM_INTERACTIVE"] = "never";
        env["GIT_HTTP_LOW_SPEED_LIMIT"] = "100"; // Give up on a connection that has gone quiet for a minute.
        env["GIT_HTTP_LOW_SPEED_TIME"] = "60";
        env["GIT_LFS_SKIP_SMUDGE"] = "1";
        return Runner.Run(new(git!, [.. Safe, .. args], folder, env) { Background = true, Patience = patience }, line, cancel);
    }

    public List<string> Releases(string link, CancellationToken cancel)
    {
        if (Ask(link, cancel) is { } answer) return answer;
        Git(_ => { }, cancel); // Behind a sign-in or an unusual server. Git knows more ways in.
        List<string> tags = [], other = [];
        int code = Run(Path.GetTempPath(), line =>
        {
            int at = line.IndexOf("\trefs/tags/", StringComparison.Ordinal);
            if (at > 0) tags.Add(line[(at + 11)..]);
            else other.Add(line);
        }, TimeSpan.FromMinutes(1), cancel, "ls-remote", "--tags", "--refs", "--", link);
        if (code != 0) throw new Problem($"{new Uri(link).Host} didn't show any versions. Check that the link is right, that the project is public, and that you're online.");
        return tags;
    }

    /// <summary>
    /// Asks the server for its tags the way git would, but without starting git. So checking for updates takes one small
    /// request, and someone new can see a program's versions before anything has been downloaded. Null if that didn't work.
    /// </summary>
    static List<string>? Ask(string link, CancellationToken cancel)
    {
        byte[] question = "0014command=ls-refs\n0001001aref-prefix refs/tags/\n0000"u8.ToArray();
        byte[]? answer = Downloads.Ask(link.TrimEnd('/') + "/git-upload-pack", question, "application/x-git-upload-pack-request", "application/x-git-upload-pack-result", new() { ["Git-Protocol"] = "version=2" }, cancel);
        return answer == null ? null : Tags(answer);
    }

    /// <summary>Each line starts with its own length in four hex digits: "003dHASH refs/tags/v1.0".</summary>
    public static List<string>? Tags(ReadOnlySpan<byte> answer)
    {
        List<string> tags = [];
        while (answer.Length >= 4)
        {
            if (!int.TryParse(answer[..4], System.Globalization.NumberStyles.HexNumber, null, out int length)) return null;
            if (length == 0) return tags; // The end.
            if (length < 4 || length > answer.Length) return null;
            string line = Encoding.UTF8.GetString(answer[4..length]).TrimEnd('\n');
            int at = line.IndexOf(" refs/tags/", StringComparison.Ordinal);
            if (at > 0) tags.Add(line[(at + 11)..].Split(' ')[0]);
            answer = answer[length..];
        }
        return null; // Cut off.
    }

    public IReadOnlyList<string> Tracked(string folder)
    {
        Git(_ => { }, default);
        List<string> files = [];
        if (Run(folder, files.Add, TimeSpan.FromMinutes(5), default, "-c", "core.quotePath=false", "ls-files") != 0) throw new Problem("Git couldn't list the project's files.");
        // Git names a project inside the project only by its folder. Nothing in there is what's being built, so everything counts.
        return [.. files.SelectMany(f => Path.Combine(folder, f) is var at && Directory.Exists(at) && !Files.IsLink(at) ? Files.List(at).Where(i => !i.StartsWith(".git", StringComparison.Ordinal)).Select(i => $"{f}/{i.Replace('\\', '/')}") : [f])];
    }

    public IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel)
    {
        Git(say, cancel);
        say(new("Looking at the project"));
        List<string> files = [], said = [];
        Dictionary<string, string> ids = [];
        void Do(Action<string>? line, params string[] args)
        {
            said.Clear();
            if (Run(folder, line ?? (text => { if (text.Trim().Length > 0) said.Add(text.Trim()); }), TimeSpan.FromMinutes(2), cancel, args) != 0)
                throw new Problem($"Couldn't look at the project on {new Uri(link).Host}{(said.Count > 0 ? $": {string.Join(" ", said.Take(3))}" : ".")}");
        }
        // Git can get the list of files without what's in them, and then only those that are asked for.
        string tag = $"refs/tags/{release}";
        Do(null, "init", "--quiet", ".");
        Do(null, "remote", "add", "origin", link);
        Do(null, "fetch", "--quiet", "--depth", "1", "--no-tags", "--filter=blob:none", "origin", $"{tag}:{tag}");
        Do(line =>
        {
            if (line.Split('\t', 2) is not [var about, var name]) return; // "100644 blob 0123... name"
            files.Add(name);
            ids[name] = about.Split(' ')[^1];
        }, "-c", "core.quotePath=false", "ls-tree", "-r", tag);
        List<System.Text.RegularExpressions.Regex> fits = [.. wanted.Select(Project.Pattern)];
        List<string> ask = [.. files.Where(f => fits.Any(p => p.IsMatch(f))).OrderBy(f => f.Count(c => c == '/')).Take(400)];
        if (ask.Count == 0) return files;
        Do(null, ["-c", "fetch.negotiationAlgorithm=noop", "fetch", "--quiet", "--no-tags", "--no-write-fetch-head", "--filter=blob:none", "origin", .. ask.Select(f => ids[f]).Distinct()]);
        string list = Path.Combine(folder, ".git", "wanted");
        File.WriteAllText(list, string.Join('\0', ask.Select(f => ":(literal)" + f)));
        Do(null, "-c", "core.symlinks=false", "checkout", "--quiet", tag, $"--pathspec-from-file={list}", "--pathspec-file-nul");
        return files;
    }

    public string Fetch(string link, string release, string folder, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        Git(say, cancel);
        string title = $"Downloading the source of {Versions.Pretty(release)}";
        say(new(title));
        TimeSpan patience = TimeSpan.FromMinutes(30);
        string tag = $"refs/tags/{release}";
        string? unusable = null;
        void Watch(string line)
        {
            log(line);
            const string invalid = "error: invalid path ";
            if (line.StartsWith(invalid, StringComparison.Ordinal)) unusable = line[invalid.Length..].Trim();
        }
        // Fetching into what's already there touches only the files that changed, which is what keeps updates quick.
        if (!Directory.Exists(Path.Combine(folder, ".git"))) Start();
        else foreach (string stale in Directory.GetFiles(Path.Combine(folder, ".git"), "*.lock", SearchOption.AllDirectories)) File.Delete(stale);
        if (!Get())
        {
            log("Updating the source failed. Downloading it again.");
            Start();
            if (!Get()) throw new Problem(unusable != null ? $"This project has a file whose name Windows doesn't allow, so it can't be built here: {unusable}" : $"Couldn't download the source from {new Uri(link).Host}.");
        }
        string commit = "";
        Run(folder, line => commit = line.Trim(), patience, cancel, "rev-parse", "HEAD");
        return commit;

        void Start()
        {
            // The folder itself stays: the sandbox's permission hangs on it.
            Directory.CreateDirectory(folder);
            foreach (string dir in Directory.GetDirectories(folder)) if (Files.IsLink(dir)) Directory.Delete(dir, false); else Files.Delete(dir);
            foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
            if (Run(folder, log, patience, cancel, "init", "--quiet", ".") != 0) throw new Problem("Git couldn't start here. The log has the details.");
        }

        bool Get() =>
            Run(folder, log, patience, cancel, "fetch", "--depth", "1", "--force", "--no-tags", "--", link, $"{tag}:{tag}") == 0 &&
            Run(folder, Watch, patience, cancel, [.. Links, "checkout", "--force", "--detach", tag]) == 0 && Parts();

        // Many projects are made of dozens of smaller repositories. Git gets those one after another, so ask for several at once.
        bool Parts()
        {
            if (!File.Exists(Path.Combine(folder, ".gitmodules"))) return true;
            string[] update = ["submodule", "update", "--init", "--recursive", "--force", "--depth", "1"];
            if (Run(folder, log, patience, cancel, "submodule", "sync", "--recursive", "--quiet") != 0 || Run(folder, log, patience, cancel, "submodule", "init", "--quiet") != 0) return false;
            List<string> parts = [];
            Run(folder, line => { int space = line.IndexOf(' '); if (space > 0) parts.Add(line[(space + 1)..].Trim()); }, patience, cancel, "config", "--file", ".gitmodules", "--get-regexp", @"\.path$");
            int done = 0;
            say(new(title, $"0 of {parts.Count} parts", 0));
            Parallel.ForEach(parts, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = cancel }, part =>
            {
                if (Run(folder, log, patience, cancel, [.. update, "--", part]) != 0) log($"Will retry {part}");
                int now = Interlocked.Increment(ref done);
                say(new(title, $"{now} of {parts.Count} parts", now * 100 / parts.Count));
            });
            return Run(folder, log, patience, cancel, update) == 0; // Has nothing left to do unless one of those failed.
        }
    }
}
