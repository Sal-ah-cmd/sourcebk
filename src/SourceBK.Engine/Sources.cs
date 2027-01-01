using System.Text;

namespace SourceBK;

/// <summary>Where source code comes from. The engine asks only these questions.</summary>
public interface ISource
{
    bool Handles(string link);

    /// <summary>Which releases are there, and what does each one point to? None, for a zip or a folder.</summary>
    Dictionary<string, string> Releases(string link, CancellationToken cancel);

    /// <summary>Its branches, and the commit that each one is at. None, for a zip or a folder.</summary>
    Dictionary<string, string> Branches(string link, CancellationToken cancel) => [];

    /// <summary>The code as it is right now, named by Versions.Code. "branch" is null for the main one, and "known" is what it was before.</summary>
    string Newest(string link, string? branch, IEnumerable<string> known, CancellationToken cancel);

    /// <summary>One exact commit, named by Versions.Code. Null if the project's server doesn't have it.</summary>
    string? Commit(string link, string id, CancellationToken cancel) => null;

    /// <summary>True if code that isn't the newest anymore can still be had.</summary>
    bool KeepsOld => false;

    /// <summary>
    /// Puts one release into a folder and returns exactly which one it is. "keep" is a folder outside the program's sandbox,
    /// for what can't be had a second time. "id" is what the release has to point to, or null if that isn't known. Throws
    /// Unanswered if it points to something else, before anything of it is used.
    /// </summary>
    string Fetch(string link, string release, string? id, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel);

    /// <summary>
    /// True if this PC still has the source of a version that was built here. Then it can be built again without the
    /// internet, also if the project isn't there anymore. "commit" is what Fetch said it was.
    /// </summary>
    bool Has(string link, string commit, string folder, string keep) => false;

    /// <summary>Puts that source into the folder again. False if it isn't whole anymore.</summary>
    bool Again(string link, string commit, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel) => false;

    /// <summary>Said before another version is fetched: the source of these stays, and that of older ones may go.</summary>
    void Hold(IReadOnlyCollection<string> commits, string keep) { }

    /// <summary>The files that came with a fetched release, without anything a build added since.</summary>
    IReadOnlyList<string> Tracked(string folder, string keep);

    /// <summary>Lists a release's files, and puts only the wanted ones into an empty folder. Quick, even for a huge project.</summary>
    IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel);
}

public sealed class GitSource(Toolbox tools, string? use = null) : ISource
{
    const string Here = "refs/sourcebk/code"; // What a commit without a tag is called on this PC.
    const string Kept = "refs/sourcebk/kept/"; // And here follows the commit of a version whose source stays.

    static readonly TimeSpan Patience = TimeSpan.FromMinutes(30);

    static readonly Dictionary<string, string> Wanted = new() { ["git"] = "2+" };
    string? git = use;

    public bool Handles(string link) => link.StartsWith("https://", StringComparison.Ordinal);

    string Git(Action<Progress> say, CancellationToken cancel) => git ??= tools.Prepare(Wanted, say, cancel)[0].Exe!;

    // Nothing from the project runs here: no hooks, no local or ext transports, no filters.
    static readonly string[] Safe =
        ["-c", "core.longpaths=true", "-c", "core.hooksPath=/dev/null", "-c", "protocol.allow=never", "-c", "protocol.https.allow=always",
         // Parts of older projects have addresses without a lock. GitHub has the same behind one.
         "-c", "url.https://github.com/.insteadOf=http://github.com/", "-c", "url.https://github.com/.insteadOf=git://github.com/", "-c", "core.fsmonitor=false", "-c", "core.hideDotFiles=false", "-c", "advice.detachedHead=false"];

    // A link in a project could point anywhere on this PC. As on most PCs with Windows, it becomes a plain text file, and
    // then a copy of what it leads to, if that's in the project.
    internal static bool Plain { get; set; } = OperatingSystem.IsWindows();
    internal static bool Alone { get; set; } // Only git itself asks. For tests, whose server is a folder.
    static string[] Links => Plain ? ["-c", "core.symlinks=false"] : [];
    const string Copied = "links.txt"; // Which of them are copies, next to what git knows.

    /// <summary>Puts copies in place of the links that lead to something in the project.</summary>
    void Twin(string folder, string own, Action<string> log, CancellationToken cancel)
    {
        if (!Plain) return;
        List<string> said = [];
        // "120000 0123... 0	name" is a link.
        if (Run(folder, own, said.Add, TimeSpan.FromMinutes(5), cancel, "-c", "core.quotePath=false", "ls-files", "--stage", "--recurse-submodules") != 0) return;
        List<string> links = [.. said.Where(l => l.StartsWith("120000 ", StringComparison.Ordinal)).Select(l => l[(l.IndexOf('\t') + 1)..])];
        if (links.Count > 0) Files.Write(Path.Combine(Path.GetDirectoryName(own)!, Copied), string.Join('\n', links)); // Before, in case it ends halfway.
        Twins.Fill(folder, links, log);
    }

    int Run(string folder, Action<string>? line, TimeSpan patience, CancellationToken cancel, params string[] args) => Run(folder, null, line, patience, cancel, args);

    int Run(string folder, string? own, Action<string>? line, TimeSpan patience, CancellationToken cancel, params string[] args)
    {
        Dictionary<string, string> env = Surroundings.Everything();
        env["GIT_TERMINAL_PROMPT"] = "0"; // Never stop to ask for a login behind a hidden window.
        env["GCM_INTERACTIVE"] = "never";
        env["GIT_HTTP_LOW_SPEED_LIMIT"] = "100"; // Give up on a connection that has gone quiet for a minute.
        env["GIT_HTTP_LOW_SPEED_TIME"] = "60";
        env["GIT_LFS_SKIP_SMUDGE"] = "1";
        env["GIT_DEFAULT_REF_FORMAT"] = "files"; // Whatever Git makes the usual way one day: what's kept is looked up without it.
        return Runner.Run(new(git!, [.. Safe, .. own == null ? (string[])[] : [$"--git-dir={own}", $"--work-tree={folder}"], .. args], folder, env) { Background = true, Patience = patience }, line, cancel);
    }

    public Dictionary<string, string> Releases(string link, CancellationToken cancel) => Have(link, "refs/tags/", "--tags", cancel);
    public Dictionary<string, string> Branches(string link, CancellationToken cancel) => Have(link, "refs/heads/", "--heads", cancel);

    /// <summary>Everything a server has under one prefix. Behind a sign-in or an unusual server, git itself knows more ways in.</summary>
    Dictionary<string, string> Have(string link, string prefix, string which, CancellationToken cancel) =>
        (Names(Ask(link, ["command=ls-refs\n", "", $"ref-prefix {prefix}\n"], cancel)) ?? List(link, cancel, which, "--refs"))
            .Select(n => n.Split(' ')).Where(n => n.Length > 1 && n[1].StartsWith(prefix, StringComparison.Ordinal)).GroupBy(n => n[1][prefix.Length..]).ToDictionary(n => n.Key, n => n.First()[0]);

    public bool KeepsOld => true;

    public string Newest(string link, string? branch, IEnumerable<string> known, CancellationToken cancel)
    {
        string wanted = branch == null ? "HEAD" : $"refs/heads/{branch}";
        if (wanted.Any(char.IsControl)) throw new Problem(Lang.Source.NoBranch(branch!));
        List<string> names = Names(Ask(link, ["command=ls-refs\n", "", $"ref-prefix {wanted}\n"], cancel)) ?? List(link, cancel);
        string commit = names.Select(n => n.Split(' ')).FirstOrDefault(n => n.Length > 1 && n[1] == wanted)?[0] ?? throw new Problem(branch == null ? Lang.Source.NoCode : Lang.Source.NoBranch(branch));
        return known.FirstOrDefault(k => Versions.Id(k) == commit) ?? Versions.Code(Born(link, commit, cancel) ?? DateTimeOffset.UtcNow, commit);
    }

    /// <summary>The server only sends it if it has it, so its date also says that it's there.</summary>
    public string? Commit(string link, string id, CancellationToken cancel) => Born(link, id, cancel) is { } born ? Versions.Code(born, id) : null;

    /// <summary>When a commit was made, or a release was tagged.</summary>
    public static DateTimeOffset? Born(string link, string id, CancellationToken cancel) =>
        Born(Ask(link, ["command=fetch\n", "", "no-progress\n", "deepen 1\n", "filter tree:0\n", $"want {id}\n", "done\n"], cancel));

    /// <summary>What a server has, asked through git itself, as "HASH name".</summary>
    List<string> List(string link, CancellationToken cancel, params string[] which)
    {
        Git(_ => { }, cancel);
        List<string> names = [];
        if (Run(Path.GetTempPath(), line => names.Add(line.Replace('\t', ' ')), TimeSpan.FromMinutes(1), cancel, ["ls-remote", .. which, "--", link]) == 0) return names;
        throw new Problem(Lang.Source.NoVersions(new Uri(link).Host));
    }

    /// <summary>
    /// Asks the server the way git would, but without starting git. So checking for updates takes one small request, and
    /// someone new can see a program's versions before anything has been downloaded. Null if that didn't work.
    /// An empty line in the question stands for the mark between a command and what goes with it.
    /// </summary>
    static byte[]? Ask(string link, string[] question, CancellationToken cancel)
    {
        if (Alone) return null;
        string text = string.Concat(question.Select(line => line.Length == 0 ? "0001" : $"{line.Length + 4:x4}{line}")) + "0000";
        return Downloads.Ask(link.TrimEnd('/') + "/git-upload-pack", Encoding.ASCII.GetBytes(text), "application/x-git-upload-pack-request", "application/x-git-upload-pack-result", new() { ["Git-Protocol"] = "version=2" }, cancel);
    }

    /// <summary>Each part of an answer starts with its own length in four hex digits: "003dHASH refs/tags/v1.0". Null if it was cut off.</summary>
    static List<byte[]>? Parts(ReadOnlySpan<byte> answer)
    {
        List<byte[]> parts = [];
        while (answer.Length >= 4)
        {
            if (!int.TryParse(answer[..4], System.Globalization.NumberStyles.HexNumber, null, out int length)) return null;
            if (length == 0) return parts; // The end.
            if (length > answer.Length) return null;
            if (length > 4) parts.Add(answer[4..length].ToArray());
            answer = answer[Math.Max(length, 4)..]; // 1 to 3 are marks between parts.
        }
        return null;
    }

    /// <summary>What a server has, as "HASH name".</summary>
    public static List<string>? Names(byte[]? answer) => answer == null ? null : Parts(answer)?.ConvertAll(p => Encoding.UTF8.GetString(p).TrimEnd('\n'));

    /// <summary>
    /// When a commit was made. The server sends it the way git stores things: a pack with one thing in it. Null if there's
    /// something else in the answer, and then the date is when SourceBK first saw it.
    /// </summary>
    public static DateTimeOffset? Born(byte[]? answer)
    {
        if (answer == null || Parts(answer) is not { } parts) return null;
        int from = parts.FindIndex(p => p.AsSpan().SequenceEqual("packfile\n"u8));
        if (from < 0) return null;
        byte[] pack = [.. parts.Skip(from + 1).Where(p => p[0] == 1).SelectMany(p => p.Skip(1))]; // 1 is the pack, 2 is talk, 3 is trouble.
        if (pack.Length < 14 || !pack.AsSpan(0, 4).SequenceEqual("PACK"u8) || (pack[12] >> 4 & 7) is not (1 or 4)) return null; // 1 is a commit, 4 a tag with a text of its own.
        int at = 12;
        while (at < pack.Length && pack[at++] >= 128) { } // Its size.
        try
        {
            using System.IO.Compression.ZLibStream stream = new(new MemoryStream(pack, at, pack.Length - at), System.IO.Compression.CompressionMode.Decompress);
            byte[] room = new byte[64 << 10];
            string text = Encoding.UTF8.GetString(room, 0, stream.ReadAtLeast(room, room.Length, false));
            string? line = text.Split('\n').TakeWhile(l => l.Length > 0).FirstOrDefault(l => l.StartsWith("committer ", StringComparison.Ordinal) || l.StartsWith("tagger ", StringComparison.Ordinal));
            return line?.Split(' ') is { Length: > 3 } words && long.TryParse(words[^2], out long seconds) && seconds is > 0 and < 250_000_000_000 ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException) { return null; }
    }

    /// <summary>What to ask git for, and what it's called here afterwards.</summary>
    static (string There, string Here) Names(string release) => Versions.IsCode(release) ? (Versions.Id(release), Here) : ($"refs/tags/{release}", $"refs/tags/{release}");

    /// <summary>
    /// Where git keeps what it knows about a source: next to the folder a build may write to, never in it. Git runs without
    /// the sandbox and obeys what's written there, down to commands it should start. A build could leave some of those behind
    /// for the next update.
    /// </summary>
    static string Own(string keep) => Path.Combine(keep, "git");

    /// <summary>
    /// Takes the source folder back from the last build: nothing in it that looks like git's is trusted, and no link in it is
    /// followed. The parts of a project that are projects themselves each need a file that says where git keeps theirs. Those
    /// are written again from what git has.
    /// </summary>
    internal static void Reclaim(string folder, string own)
    {
        Directory.CreateDirectory(folder);
        Files.Unlink(folder);
        Clear(folder);
        string parts = Path.Combine(own, "modules");
        if (!Directory.Exists(parts)) return;
        foreach (string config in Directory.GetFiles(parts, "config", SearchOption.AllDirectories))
        {
            string part = Path.GetDirectoryName(config)!;
            if (!File.Exists(Path.Combine(part, "HEAD")) || File.ReadLines(config).Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("worktree = ", StringComparison.Ordinal)) is not { } line) continue;
            string at = Path.GetFullPath(Path.Combine(part, line[11..].Trim('"')));
            if (Files.Inside(folder, at) && at.Length > folder.Length && Directory.Exists(at)) File.WriteAllText(Path.Combine(at, ".git"), $"gitdir: {Path.GetRelativePath(at, part).Replace('\\', '/')}\n");
        }

        static void Clear(string dir)
        {
            foreach (string file in Directory.GetFiles(dir)) if (Path.GetFileName(file).Equals(".git", StringComparison.OrdinalIgnoreCase)) { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
            foreach (string sub in Directory.GetDirectories(dir)) if (Path.GetFileName(sub).Equals(".git", StringComparison.OrdinalIgnoreCase)) Files.Delete(sub); else Clear(sub);
        }
    }

    /// <summary>Some projects only build where there's a ".git", or read the commit from it. This one has nothing else in it, and git never looks at it.</summary>
    static void Pretend(string folder, string commit)
    {
        foreach (string name in new[] { "objects", "refs" }) Directory.CreateDirectory(Path.Combine(folder, ".git", name));
        File.WriteAllText(Path.Combine(folder, ".git", "HEAD"), commit + "\n");
    }

    public IReadOnlyList<string> Tracked(string folder, string keep)
    {
        Git(_ => { }, default);
        List<string> files = [];
        if (Run(folder, Own(keep), files.Add, TimeSpan.FromMinutes(5), default, "-c", "core.quotePath=false", "ls-files") != 0) throw new Problem(Lang.Source.GitList);
        // Git names a project inside the project only by its folder. Nothing in there is what's being built, so everything counts.
        return [.. files.SelectMany(f => Path.Combine(folder, f) is var at && Directory.Exists(at) && !Files.IsLink(at) ? Files.List(at).Where(i => !i.StartsWith(".git", StringComparison.Ordinal)).Select(i => $"{f}/{i.Replace('\\', '/')}") : [f])];
    }

    public IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel)
    {
        Git(say, cancel);
        say(new(Lang.Source.Looking));
        List<string> files = [], said = [];
        Dictionary<string, string> ids = [];
        void Do(Action<string>? line, params string[] args)
        {
            said.Clear();
            if (Run(folder, line ?? (text => { if (text.Trim().Length > 0) said.Add(text.Trim()); }), TimeSpan.FromMinutes(2), cancel, args) != 0)
                throw new Problem(Lang.Source.CouldntLook(new Uri(link).Host, said.Take(3)));
        }
        // Git can get the list of files without what's in them, and then only those that are asked for.
        (string there, string tag) = Names(release);
        Do(null, "init", "--quiet", ".");
        Do(null, "remote", "add", "origin", link);
        Do(null, "fetch", "--quiet", "--depth", "1", "--no-tags", "--filter=blob:none", "origin", $"{there}:{tag}");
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

    /// <summary>What git knows of a source, and of the projects inside it. Those have a place of their own in there.</summary>
    static IEnumerable<string> Repositories(string own)
    {
        yield return own;
        string parts = Path.Combine(own, "modules");
        if (!Directory.Exists(parts)) yield break;
        foreach (string config in Directory.GetFiles(parts, "config", SearchOption.AllDirectories))
            if (Path.GetDirectoryName(config)! is var part && File.Exists(Path.Combine(part, "HEAD"))) yield return part;
    }

    static bool Hash(string text) => text.Length is 40 or 64 && text.All(char.IsAsciiHexDigitLower);

    /// <summary>The commit that a repository is at, or null if it's at none.</summary>
    static string? At(string repository) => Path.Combine(repository, "HEAD") is var file && File.Exists(file) && File.ReadAllText(file).Trim() is var commit && Hash(commit) ? commit : null;

    static string Packed(string repository) => Path.Combine(repository, "packed-refs"); // Where git tidies names away to.

    public bool Has(string link, string commit, string folder, string keep)
    {
        string own = Own(keep);
        return Hash(commit) && (File.Exists(Path.Combine(own, Kept + commit)) || At(own) == commit || File.Exists(Packed(own)) && File.ReadLines(Packed(own)).Any(l => l.EndsWith(' ' + Kept + commit, StringComparison.Ordinal)));
    }

    /// <summary>Gives the commit that's in the folder right now a name that stays, in the project and in each one inside it. What has a name isn't tidied away.</summary>
    static void Name(string own)
    {
        if (At(own) is not { } commit) return;
        foreach (string repository in Repositories(own))
            if (At(repository) is { } at) Files.Write(Path.Combine(repository, Kept + commit), at + "\n");
    }

    public void Hold(IReadOnlyCollection<string> commits, string keep)
    {
        string own = Own(keep);
        if (At(own) is not { } now) return;
        if (commits.Contains(now)) Name(own); // Versions before 0.10.0 didn't.
        foreach (string repository in Repositories(own))
        {
            string names = Path.Combine(repository, Kept);
            if (Directory.Exists(names)) foreach (string name in Directory.GetFiles(names)) if (!commits.Contains(Path.GetFileName(name))) File.Delete(name);
            if (!File.Exists(Packed(repository))) continue;
            string[] lines = File.ReadAllLines(Packed(repository)), rest = [.. lines.Where(l => l.IndexOf(' ' + Kept, StringComparison.Ordinal) is var at && (at < 0 || commits.Contains(l[(at + 1 + Kept.Length)..])))];
            if (rest.Length < lines.Length) Files.Write(Packed(repository), string.Join('\n', rest) + "\n");
        }
    }

    public bool Again(string link, string commit, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        Git(say, cancel);
        say(new(Lang.Source.FromHere));
        string own = Own(keep);
        Open(folder, own);
        if (Run(folder, own, log, Patience, cancel, [.. Links, "checkout", "--force", "--detach", commit]) != 0 || !Rest(folder, own, Lang.Source.FromHere, false, say, log, cancel)) return false;
        Twin(folder, own, log, cancel);
        Pretend(folder, commit);
        Name(own);
        return true;
    }

    /// <summary>Goes on in a source folder that's there already.</summary>
    static void Open(string folder, string own)
    {
        Reclaim(folder, own);
        string twins = Path.Combine(Path.GetDirectoryName(own)!, Copied);
        if (File.Exists(twins)) { Twins.Clear(folder, File.ReadAllLines(twins)); File.Delete(twins); }
        foreach (string stale in Directory.GetFiles(own, "*.lock", SearchOption.AllDirectories)) File.Delete(stale);
    }

    public string Fetch(string link, string release, string? id, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        Git(say, cancel);
        string title = Versions.IsCode(release) ? Lang.Source.DownloadingCode : Lang.Source.DownloadingOf(Versions.Pretty(release));
        say(new(title));
        (string there, string tag) = Names(release);
        string own = Own(keep), before = own + ".old", host = new Uri(link).Host;
        string? unusable = null;
        void Watch(string line)
        {
            log(line);
            const string invalid = "error: invalid path ";
            if (line.StartsWith(invalid, StringComparison.Ordinal)) unusable = line[invalid.Length..].Trim();
        }
        if (Directory.Exists(before)) Back(); // SourceBK ended while it was starting over.
        // Fetching into what's already there touches only the files that changed, which is what keeps updates quick.
        if (File.Exists(Path.Combine(own, "HEAD"))) Open(folder, own); else Start();
        if (!Take())
        {
            if (unusable != null) throw new Problem(Lang.Source.BadName(unusable));
            // What's here may be the last copy there is. It only makes way for one that's whole.
            if (!Answers()) throw new Problem(Lang.Source.CouldntDownload(host));
            log("Updating the source failed. Downloading it again.");
            bool good = false;
            if (Directory.Exists(own)) Files.Retry(() => Directory.Move(own, before));
            try { Start(); good = Take(); }
            finally { if (good) Files.Delete(before); else if (Directory.Exists(before)) Back(); }
            if (!good) throw new Problem(unusable != null ? Lang.Source.BadName(unusable) : Lang.Source.CouldntDownload(host));
        }
        string commit = At(own) ?? throw new Problem(Lang.Source.CouldntDownload(host));
        Twin(folder, own, log, cancel);
        Pretend(folder, commit);
        Name(own);
        return commit;

        void Back()
        {
            Files.Delete(own);
            Files.Retry(() => Directory.Move(before, own));
        }

        void Start()
        {
            Files.Delete(own);
            Directory.CreateDirectory(keep);
            // The folder itself stays: the sandbox's permission hangs on it.
            Directory.CreateDirectory(folder);
            foreach (string dir in Directory.GetDirectories(folder)) if (Files.IsLink(dir)) Directory.Delete(dir, false); else Files.Delete(dir);
            foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
            if (Run(folder, own, log, Patience, cancel, "init", "--quiet") != 0) throw new Problem(Lang.Source.GitStart);
        }

        bool Answers()
        {
            try { List(link, cancel, "--heads"); return true; }
            catch (Problem) { return false; }
        }

        bool Take() =>
            Run(folder, own, log, Patience, cancel, "fetch", "--depth", "1", "--force", "--no-tags", "--", link, $"{there}:{tag}") == 0 && Same() &&
            Run(folder, own, Watch, Patience, cancel, [.. Links, "checkout", "--force", "--detach", tag]) == 0 && Rest(folder, own, title, true, say, log, cancel);

        // A release is a name for one exact piece of code. Whoever gets into a project can make it mean another one.
        bool Same()
        {
            if (id == null || Versions.IsCode(release)) return true;
            string now = "";
            if (Run(folder, own, line => now = line.Trim(), Patience, cancel, "rev-parse", "--verify", tag) != 0 || now.Length == 0) return false;
            if (now == id) return true;
            log($"{release} was {id} and is {now} now");
            throw new Unanswered(new() { Release = release, Moved = now }, Lang.Build.Moved(Versions.Pretty(release)));
        }
    }

    /// <summary>
    /// The projects inside a project. Many are made of dozens of them. Git gets those one after another, so it's asked for
    /// several at once. Without "online", it takes what's here first, and only goes online for what's missing.
    /// </summary>
    /// <summary>
    /// Has what git knows about each part come from the part's address of now. Git only does so by itself while the part is
    /// checked out. Otherwise it would ask the old address, and everything would have to be downloaded again.
    /// </summary>
    void Lead(string folder, string own, CancellationToken cancel)
    {
        List<string> said = [];
        Run(folder, own, said.Add, Patience, cancel, "config", "--get-regexp", @"^submodule\..*\.url$");
        foreach (string line in said)
        {
            int at = line.IndexOf(".url https://", StringComparison.Ordinal);
            if (at < 11) continue;
            string part = Path.GetFullPath(Path.Combine(own, "modules", line[10..at])), link = line[(at + 5)..];
            if (Files.Inside(Path.Combine(own, "modules"), part) && File.Exists(Path.Combine(part, "HEAD"))) Run(folder, part, _ => { }, Patience, cancel, "config", "remote.origin.url", link);
        }
    }

    bool Rest(string folder, string own, string title, bool online, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (!File.Exists(Path.Combine(folder, ".gitmodules"))) return true;
        string[] update = ["submodule", "update", "--init", "--recursive", "--force", "--depth", "1"];
        if (Run(folder, own, log, Patience, cancel, "submodule", "sync", "--recursive", "--quiet") != 0 || Run(folder, own, log, Patience, cancel, "submodule", "init", "--quiet") != 0) return false;
        if (online) Lead(folder, own, cancel);
        if (!online && Run(folder, own, log, Patience, cancel, [.. update, "--no-fetch"]) == 0) return true;
        List<string> parts = [];
        Run(folder, own, line => { int space = line.IndexOf(' '); if (space > 0) parts.Add(line[(space + 1)..].Trim()); }, Patience, cancel, "config", "--file", ".gitmodules", "--get-regexp", @"\.path$");
        int done = 0;
        say(new(title, Lang.Source.Parts(0, parts.Count), 0));
        Parallel.ForEach(parts, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = cancel }, part =>
        {
            if (Run(folder, own, log, Patience, cancel, [.. update, "--", part]) != 0) log($"Will retry {part}");
            int now = Interlocked.Increment(ref done);
            say(new(title, Lang.Source.Parts(now, parts.Count), now * 100 / parts.Count));
        });
        return Run(folder, own, log, Patience, cancel, update) == 0; // Has nothing left to do unless one of those failed.
    }
}
