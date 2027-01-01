using System.Text;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// Gets the parts of a Rust project. Its own tool, Cargo, can't do that in Windows' sandbox: it asks Windows for the real path
/// of what it unpacks, and there Windows doesn't tell. So SourceBK gets exactly what the project's Cargo.lock names, checks
/// each part against the fingerprint in there, and puts them where Cargo looks first. Nothing of it runs while that happens,
/// and the build itself needs no way to the internet at all.
/// </summary>
static partial class Crates
{
    sealed record Part(string Name, string Version, string Source, string Print);

    [GeneratedRegex(@"^\[\[package\]\]\r?\n((?:(?!\r?\n\r?\n).)*)", RegexOptions.Multiline | RegexOptions.Singleline)] private static partial Regex Packages();
    [GeneratedRegex(@"^(name|version|source|checksum) = ""([^""]*)""", RegexOptions.Multiline)] private static partial Regex Facts();
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$")] private static partial Regex Called();
    [GeneratedRegex(@"^[0-9][0-9A-Za-z.+-]{0,60}$")] private static partial Regex Numbered();
    [GeneratedRegex("^[0-9a-f]{64}$")] private static partial Regex Printed();
    [GeneratedRegex(@"^git\+(https://[^?#""\s]+)(\?[^#""]*)?#([0-9a-f]{40})$")] private static partial Regex Git();
    [GeneratedRegex(@"^source = ""git\+[^""]*""\r?\n", RegexOptions.Multiline)] private static partial Regex GitLine();
    [GeneratedRegex(@" \(git\+[^)""]*\)")] private static partial Regex GitMark();
    [GeneratedRegex(@"^\[package\]((?:(?!^\[).)*)", RegexOptions.Multiline | RegexOptions.Singleline)] private static partial Regex About();
    [GeneratedRegex(@"^name\s*=\s*""([^""]+)""", RegexOptions.Multiline)] private static partial Regex NameLine();

    static List<Part> Read(string text) => [.. Packages().Matches(text).Select(m => Facts().Matches(m.Groups[1].Value).DistinctBy(f => f.Groups[1].Value).ToDictionary(f => f.Groups[1].Value, f => f.Groups[2].Value))
        .Where(f => f.ContainsKey("source")).Select(f => new Part(f.GetValueOrDefault("name", ""), f.GetValueOrDefault("version", ""), f["source"], f.GetValueOrDefault("checksum", "")))];

    static string Plain(string text) => GitMark().Replace(GitLine().Replace(text, ""), "");

    /// <summary>Downloading the source again brings the project's own list back. If its parts are still here, only that has to be changed again.</summary>
    public static void Again(ProgramFolder program)
    {
        string file = Path.Combine(program.Source, "Cargo.lock"), kept = Path.Combine(program.Given, "crates"), old = Path.Combine(kept, "Cargo.lock"), changed = Path.Combine(kept, "changed.txt");
        if (File.Exists(changed) && File.Exists(file) && File.ReadAllText(changed) != Files.Hash(file) && File.Exists(old)) Files.Write(file, Plain(File.ReadAllText(old)));
    }

    /// <summary>True for the step that this takes the place of.</summary>
    public static bool Does(Step step) => OperatingSystem.IsWindows() && step.Command.StartsWith("cargo fetch", StringComparison.Ordinal);

    /// <summary>"seen" is what a path is called inside the sandbox.</summary>
    public static void Get(ProgramFolder program, GitSource git, Func<string, string> seen, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string file = Path.Combine(program.Source, "Cargo.lock"), home = Path.Combine(program.Downloads, "cargo"), all = Path.Combine(home, "parts"), kept = Path.Combine(program.Given, "crates"), old = Path.Combine(kept, "Cargo.lock"), changed = Path.Combine(kept, "changed.txt");
        if (!File.Exists(file)) throw new BuildProblem(Lang.Build.NoLock);
        // Further down, this changes the list. If that's still the changed one, the project's own is here.
        bool ours = File.Exists(changed) && File.Exists(old) && File.ReadAllText(changed) == Files.Hash(file);
        string text = File.ReadAllText(ours ? old : file);
        List<Part> parts = Read(text), theirs = parts.FindAll(p => Git().IsMatch(p.Source)), usual = parts.FindAll(p => p.Source is "registry+https://github.com/rust-lang/crates.io-index" or "sparse+https://index.crates.io/");
        if (parts.Except(theirs).Except(usual).FirstOrDefault() is { } odd) throw new BuildProblem(Lang.Build.OddPart(odd.Name, odd.Source));
        if (usual.Find(p => !Called().IsMatch(p.Name) || !Numbered().IsMatch(p.Version) || !Printed().IsMatch(p.Print)) is { } bad) throw new BuildProblem(Lang.Build.OddPart(bad.Name, bad.Version));

        // What was there for another version and isn't needed anymore goes. All others stay where they are.
        HashSet<string> wanted = [.. usual.Select(Folder)];
        Directory.CreateDirectory(all);
        Directory.CreateDirectory(kept);
        foreach (string there in Directory.GetDirectories(all)) if (!wanted.Contains(Path.GetFileName(there))) Files.Delete(there);
        int done = 0;
        void Said() => say(new(Lang.Build.DownloadingParts, Lang.Build.PartsSoFar(Math.Min(done + 1, parts.Count), parts.Count), done * 100 / Math.Max(1, parts.Count)));
        if (parts.Count > 0) Said();
        try
        {
            Parallel.ForEach(usual, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = cancel }, part =>
            {
                string to = Path.Combine(all, Folder(part)), note = Path.Combine(to, ".cargo-checksum.json"), packed = Path.Combine(kept, $"{Folder(part)}.crate");
                string says = $$"""{"files":{},"package":"{{part.Print}}"}""";
                if (!File.Exists(note) || File.ReadAllText(note) != says)
                {
                    Downloads.Fetch($"https://static.crates.io/crates/{part.Name}/{Folder(part)}.crate", packed, cancel);
                    if (Files.Hash(packed) != part.Print) throw new Problem(Lang.Download.WrongFile(Folder(part)));
                    Files.Delete(to);
                    Downloads.Unpack(packed, ".tar.gz", to + ".new");
                    Files.Retry(() => Directory.Move(Path.Combine(to + ".new", Folder(part)), to));
                    Files.Delete(to + ".new");
                    Files.Write(note, says);
                    File.Delete(packed);
                }
                Interlocked.Increment(ref done);
                Said();
            });
        }
        catch (AggregateException ex) when (ex.InnerException is { } inner) { throw inner as Problem ?? new Problem(Lang.Download.Couldnt("crates.io", inner.Message)); }
        log($"{usual.Count} parts from crates.io, each with the fingerprint that Cargo.lock names");

        // Parts that come right from a project somewhere, at one exact commit.
        StringBuilder config = new($"[source.crates-io]\nreplace-with = \"here\"\n\n[source.here]\ndirectory = \"{Seen(all)}\"\n");
        string repos = Path.Combine(home, "projects");
        HashSet<string> used = [];
        foreach (IGrouping<string, Part> group in theirs.GroupBy(p => p.Source))
        {
            Match from = Git().Match(group.Key);
            string link = from.Groups[1].Value, commit = from.Groups[3].Value, called = $"{Address.Name(link)}-{commit[..10]}", to = Path.Combine(repos, called), keep = Path.Combine(kept, called);
            if (RecipeBook.Link(link) == null) throw new BuildProblem(Lang.Build.OddPart(group.First().Name, link));
            used.Add(called);
            log($"Getting {string.Join(", ", group.Select(p => p.Name).Distinct())} from {link} at {commit}");
            Directory.CreateDirectory(to);
            if (git.Fetch(link, Versions.Code(DateTimeOffset.UnixEpoch, commit), commit, to, keep, say, log, cancel) != commit) throw new Problem(Lang.Download.WrongFile(called));
            Dictionary<string, string> at = [];
            foreach (string own in Files.List(to).Where(f => Path.GetFileName(f) == "Cargo.toml").OrderBy(f => f.Length))
                if (About().Match(File.ReadAllText(Path.Combine(to, own))) is { Success: true } about && NameLine().Match(about.Groups[1].Value) is { Success: true } name) at.TryAdd(name.Groups[1].Value, Path.GetDirectoryName(Path.Combine(to, own))!);
            config.Append($"\n[patch.\"{link}\"]\n");
            foreach (string name in group.Select(p => p.Name).Distinct())
                config.Append($"{name} = {{ path = \"{Seen(at.GetValueOrDefault(name) ?? throw new BuildProblem(Lang.Build.OddPart(name, link)))}\" }}\n");
        }
        if (Directory.Exists(repos)) foreach (string there in Directory.GetDirectories(repos)) if (!used.Contains(Path.GetFileName(there))) Files.Delete(there);
        Files.Write(Path.Combine(home, "config.toml"), config.ToString());

        // For Cargo those are folders on this PC now, and its list has to say the same.
        File.Delete(changed);
        if (theirs.Count == 0) return;
        Files.Write(old, text);
        Files.Write(file, Plain(text));
        Files.Write(changed, Files.Hash(file));

        static string Folder(Part part) => $"{part.Name}-{part.Version}";
        string Seen(string path) => seen(path).Replace('\\', '/');
    }
}
