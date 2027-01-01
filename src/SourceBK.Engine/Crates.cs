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
    [GeneratedRegex(@"^\s*name\s*=\s*""([^""]+)""", RegexOptions.Multiline)] private static partial Regex NameLine();
    [GeneratedRegex(@"^[ \t]*\[patch\.(?:(?!^[ \t]*\[).)*", RegexOptions.Multiline | RegexOptions.Singleline)] private static partial Regex Patches();
    [GeneratedRegex(@"^([ \t]*""?([A-Za-z0-9_-]+)""?\s*=\s*)\{([^{}\r\n]*\bgit\s*=\s*""([^""]+)""[^{}\r\n]*)\}", RegexOptions.Multiline)] private static partial Regex PatchLine();
    [GeneratedRegex(@"\bpackage\s*=\s*""([^""]+)""")] private static partial Regex Package();

    static List<Part> Read(string text) => [.. Packages().Matches(text).Select(m => Facts().Matches(m.Groups[1].Value).DistinctBy(f => f.Groups[1].Value).ToDictionary(f => f.Groups[1].Value, f => f.Groups[2].Value))
        .Where(f => f.ContainsKey("source")).Select(f => new Part(f.GetValueOrDefault("name", ""), f.GetValueOrDefault("version", ""), f["source"], f.GetValueOrDefault("checksum", "")))];

    static string Plain(string text) => GitMark().Replace(GitLine().Replace(text, ""), "");

    // Both are changed further down. What they were before and after that is kept, because downloading the source again brings the project's own back.
    static readonly string[] Changed = ["Cargo.lock", "Cargo.toml"];
    static string Kept(ProgramFolder program) => Path.Combine(program.Given, "crates");

    /// <summary>What the project itself has in one of its files.</summary>
    static string Own(ProgramFolder program, string name)
    {
        string now = File.ReadAllText(Path.Combine(program.Source, name)), before = Path.Combine(Kept(program), name + ".before"), after = Path.Combine(Kept(program), name + ".after");
        return File.Exists(after) && File.Exists(before) && File.ReadAllText(after) == now ? File.ReadAllText(before) : now;
    }

    static void Change(ProgramFolder program, string name, string before, string after)
    {
        Files.Write(Path.Combine(Kept(program), name + ".before"), before);
        Files.Write(Path.Combine(Kept(program), name + ".after"), after);
        Files.Write(Path.Combine(program.Source, name), after);
    }

    /// <summary>If its parts are still here from last time, only those files have to be changed again.</summary>
    public static void Again(ProgramFolder program)
    {
        foreach (string name in Changed)
            if (Path.Combine(program.Source, name) is var file && Path.Combine(Kept(program), name + ".before") is var before && File.Exists(file) && File.Exists(before) && File.ReadAllText(file) == File.ReadAllText(before)) File.Copy(Path.Combine(Kept(program), name + ".after"), file, true);
    }

    /// <summary>True for the step that this takes the place of.</summary>
    public static bool Does(Step step) => OperatingSystem.IsWindows() && step.Command.StartsWith("cargo fetch", StringComparison.Ordinal);

    /// <summary>"seen" is what a path is called inside the sandbox.</summary>
    public static void Get(ProgramFolder program, GitSource git, Func<string, string> seen, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        string home = Path.Combine(program.Downloads, "cargo"), all = Path.Combine(home, "parts"), kept = Kept(program);
        if (!File.Exists(Path.Combine(program.Source, "Cargo.lock")) || !File.Exists(Path.Combine(program.Source, "Cargo.toml"))) throw new BuildProblem(Lang.Build.NoLock);
        string text = Own(program, "Cargo.lock"), sheet = Own(program, "Cargo.toml");
        List<Part> parts = Read(text), theirs = parts.FindAll(p => Git().IsMatch(p.Source)), usual = parts.FindAll(p => p.Source is "registry+https://github.com/rust-lang/crates.io-index" or "sparse+https://index.crates.io/");
        if (parts.Except(theirs).Except(usual).FirstOrDefault() is { } odd) throw new BuildProblem(Lang.Build.OddPart(odd.Name, odd.Source));
        if (parts.Find(p => !Called().IsMatch(p.Name) || !Numbered().IsMatch(p.Version) || !p.Source.StartsWith("git+", StringComparison.Ordinal) && !Printed().IsMatch(p.Print)) is { } bad) throw new BuildProblem(Lang.Build.OddPart(bad.Name, bad.Version));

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
        Dictionary<(string Link, string Name), string> places = [];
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
            foreach (string name in group.Select(p => p.Name).Distinct()) places[(link, name)] = Seen(at.GetValueOrDefault(name) ?? throw new BuildProblem(Lang.Build.OddPart(name, link)));
        }
        foreach (string name in Changed) foreach (string state in new[] { ".before", ".after" }) File.Delete(Path.Combine(kept, name + state));
        if (theirs.Count > 0)
        {
            // What the project itself puts in the place of other parts has to be a folder right there. For all others, Cargo is told.
            string Here(Match line)
            {
                string called = Package().Match(line.Groups[3].Value) is { Success: true } real ? real.Groups[1].Value : line.Groups[2].Value;
                if (!places.TryGetValue((line.Groups[4].Value, called), out string? place)) return line.Value;
                return $"{line.Groups[1].Value}{{ package = \"{called}\", path = \"{place}\" }}";
            }
            string now = Patches().Replace(sheet, p => PatchLine().Replace(p.Value, Here));
            if (now != sheet) Change(program, "Cargo.toml", sheet, now);
            // And its list has to say the same: they're folders on this PC now.
            Change(program, "Cargo.lock", text, Plain(text));
            List<string> sheets = [.. new[] { program.Source, repos }.SelectMany(r => Files.List(r).Where(f => Path.GetFileName(f) == "Cargo.toml").Select(f => File.ReadAllText(Path.Combine(r, f))))];
            foreach (var group in places.GroupBy(p => p.Key.Link).Where(g => sheets.Exists(s => s.Contains($"\"{g.Key}\"", StringComparison.Ordinal))))
                config.Append($"\n[patch.\"{group.Key}\"]\n{string.Concat(group.Select(p => $"{p.Key.Name} = {{ path = \"{p.Value}\" }}\n"))}");
        }
        if (Directory.Exists(repos)) foreach (string there in Directory.GetDirectories(repos)) if (!used.Contains(Path.GetFileName(there))) Files.Delete(there);
        Files.Write(Path.Combine(home, "config.toml"), config.ToString());

        static string Folder(Part part) => $"{part.Name}-{part.Version}";
        string Seen(string path) => seen(path).Replace('\\', '/');
    }
}
