using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>How the user wants a program built, instead of how its recipe or its own files say.</summary>
public sealed partial record OwnSteps
{
    public Dictionary<string, string> Tools { get; set; } = [];
    public Dictionary<string, string> Set { get; set; } = [];
    public List<Step> Get { get; set; } = [];
    public List<Step> Steps { get; set; } = [];
    public string? Start { get; set; }

    /// <summary>The recipe as it was, for going back. Not there if the program came from another PC.</summary>
    public Recipe? Before { get; set; }

    /// <summary>True if there's something to go back to, or SourceBK can work it out again.</summary>
    public bool Undoes(Recipe recipe) => Before != null || recipe.Type != null;

    public static OwnSteps Of(BuildEntry build) => new() { Tools = new(build.Tools), Set = new(build.Set), Get = [.. build.Get], Steps = [.. build.Steps], Start = build.Start };

    /// <summary>A recipe with these steps in the place of its own. What it says about anything else stays.</summary>
    public Recipe Into(Recipe recipe, string system)
    {
        BuildEntry old = recipe.For(system) ?? new();
        BuildEntry made = old with { Tools = new(Tools), Set = new(Set), Get = [.. Get], Steps = [.. Steps], Start = Start };
        return SourceBK.Recipe.Parse(Json.Text(recipe with { Builds = new(recipe.Builds) { [recipe.Builds.ContainsKey(system) || !recipe.Builds.ContainsKey("any") ? system : "any"] = made }, Found = null }), true);
    }

    /// <summary>The same, but one of the steps that build gets internet.</summary>
    public static OwnSteps Online(BuildEntry build, int step)
    {
        OwnSteps own = Of(build);
        if (step < own.Steps.Count && own.Steps[step] is { Online: false } it) own.Steps[step] = new($"{(it.MayFail ? "try: " : it.Otherwise ? "or: " : "")}online: {(it.Folder.Length > 0 ? $"in \"{it.Folder}\": " : "")}{it.Command}");
        return own;
    }

    public static OwnSteps With(BuildEntry build, string tool)
    {
        OwnSteps own = Of(build);
        own.Tools[tool] = "any";
        return own;
    }

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_.()-]*)\s*=(.*)$")] private static partial Regex Variable();
    [GeneratedRegex(@"\{([a-z][a-z0-9_-]*)\}")] private static partial Regex Blank();

    // Every step finds these.
    public static readonly string[] Always = ["source", "build", "out", "files", "sample", "temp", "version", "jobs", "strict"];

    /// <summary>
    /// Reads what the user has typed, one thing on each line. Throws a Problem that says what's wrong with which line, so that
    /// this isn't found out in the middle of a build.
    /// </summary>
    public static OwnSteps Read(string tools, string get, string steps, string set, string start, Recipe recipe, string system)
    {
        static IEnumerable<string> Lines(string text) => text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);
        OwnSteps own = new() { Start = start.Trim().Replace('\\', '/') is { Length: > 0 } typed ? typed : null };
        foreach (string line in Lines(tools))
        {
            string[] words = line.Split((char[])[' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string key = words[0].ToLowerInvariant();
            if (!Toolbox.Catalog.ContainsKey(key) || Toolbox.Helper(key)) throw new Problem(Lang.Fixing.NoTool(words[0], Known()));
            own.Tools[key] = words.ElementAtOrDefault(1) ?? "any";
            if (!Toolbox.Has(key, own.Tools[key], Library.ThisSystem)) throw new Problem(Lang.Fixing.NoVersion(key, own.Tools[key], Toolbox.Versions(key, Library.ThisSystem)));
        }
        foreach (string line in Lines(set))
        {
            if (Variable().Match(line) is not { Success: true } m) throw new Problem(Lang.Fixing.BadVariable(line));
            own.Set[m.Groups[1].Value] = m.Groups[2].Value.Trim();
        }
        HashSet<string> known = [.. Always, .. own.Tools.Keys, .. recipe.Options.Keys, .. recipe.Read.Keys];
        foreach (string text in Lines(get).Concat(Lines(steps)).Concat(own.Set.Values))
            if (Blank().Matches(text).Select(m => m.Groups[1].Value).FirstOrDefault(b => !known.Contains(b)) is { } blank) throw new Problem(Lang.Fixing.NoBlank(blank, Always));
        own.Get = [.. Lines(get).Select(l => new Step(l))];
        own.Steps = [.. Lines(steps).Select(l => new Step(l))];
        if (own.Get.Concat(own.Steps).FirstOrDefault(s => new Step(s.Run + " x").Command == "x") is { } empty) throw new Problem(Lang.Fixing.EmptyStep(empty.Run));
        if (own.Steps.Count == 0) throw new Problem(Lang.Fixing.NoSteps);
        own.Into(recipe, system); // Through the same checks as any other recipe.
        return own;
    }

    /// <summary>Names of the tools that SourceBK can get.</summary>
    public static IEnumerable<string> Known() => Toolbox.Catalog.Keys.Where(k => !Toolbox.Helper(k)).Order(StringComparer.Ordinal);
}

/// <summary>Where a build stopped, and why. Stays with the program until a build works.</summary>
public sealed record Stop : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Release { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public string Part { get; set; } = Source;  // One of the words below.
    public int Step { get; set; }               // For "get" and "steps": which of them, from 0.
    public string? Command { get; set; }
    public string Said { get; set; } = "";      // What the user was told.

    public const string Source = "source", Get = "get", Steps = "steps", Collect = "collect", Try = "try";
}

/// <summary>What could help, if what a step said is something that SourceBK knows.</summary>
public sealed partial record Help(string Text, string? Tool = null, bool Online = false)
{
    [GeneratedRegex(@"ENOTFOUND|EAI_AGAIN|getaddrinfo|Could not resolve host|Temporary failure in name resolution|No such host is known|Name or service not known|network is unreachable|NU1301|WinError 11001|WINHTTP_|Failed to connect to|unable to access 'http", RegexOptions.IgnoreCase)] private static partial Regex Away();
    [GeneratedRegex(@"(?:^|[\s'""])([\w.+-]+?)(?:\.exe)?['""]? is not recognized as an internal|(?:^|[\s/])([\w.+-]+): (?:command )?not found\s*$|spawn ([\w.+-]+?)(?:\.exe|\.cmd)? ENOENT|The build needs ([\w.+-]+), which none", RegexOptions.IgnoreCase)] private static partial Regex Missing();

    // Tools that look for another one themselves and say so in their own words.
    [GeneratedRegex(@"(?<python>Could not find any Python installation|Can't find Python executable|Could NOT find Python)|(?<msvc>Could not find any Visual Studio installation|No CMAKE_CX{0,2}_COMPILER could be found)|(?<ninja>build program corresponding to ""Ninja"")|(?<cmake>CMake executable is not found)")] private static partial Regex Wanted();

    [GeneratedRegex(@"EPERM: operation not permitted, symlink")] private static partial Regex Unlinked();

    // What a tool is called when it's started, where that's another name than in the list.
    static readonly Dictionary<string, string> Other = new(StringComparer.OrdinalIgnoreCase) { ["npm"] = "node", ["npx"] = "node", ["python3"] = "python", ["py"] = "python", ["pip"] = "python", ["cl"] = "msvc", ["nmake"] = "msvc", ["msbuild"] = "msvc", ["clang-cl"] = "clang", ["pnpx"] = "pnpm" };

    // What every Linux and Mac has. Scripts often count on it, and one small download brings all of these to Windows.
    static readonly HashSet<string> Usual = new(["make", "gcc", "g++", "cc", "c++", "sh", "bash", "rm", "cp", "mv", "cat", "ls", "touch", "sed", "awk", "grep", "tar", "gzip", "unzip", "find", "xargs", "head", "tail", "cut", "tr", "chmod", "ln", "test", "true", "false", "env", "which", "uname", "pwd", "seq", "wc", "patch", "diff", "install", "dirname", "basename", "realpath", "nasm"], StringComparer.OrdinalIgnoreCase);

    public static Help? For(Stop stop, IReadOnlyList<string> said, IReadOnlyDictionary<string, string> tools)
    {
        if (stop.Part is not (Stop.Steps or Stop.Get)) return null;
        if (said.Any(l => Unlinked().IsMatch(l))) return new(Lang.Fixing.NoLinks);
        foreach (string line in said)
        {
            if (stop.Part == Stop.Steps && Away().IsMatch(line)) return new(Lang.Fixing.Away, Online: true);
            if (Wanted().Match(line) is { Success: true } w && w.Groups.Cast<Group>().Skip(1).First(g => g.Success).Name is var wanted && !tools.ContainsKey(wanted)) return new(Lang.Fixing.NeedsTool(Toolbox.Catalog[wanted].Name, Toolbox.Catalog[wanted].Name), Tool: wanted);
            if (Missing().Match(line) is not { Success: true } m) continue;
            string name = m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value;
            string key = Usual.Contains(name) ? "w64devkit" : Other.GetValueOrDefault(name, name).ToLowerInvariant();
            if (Toolbox.Catalog.ContainsKey(key) && !Toolbox.Helper(key) && !tools.ContainsKey(key)) return new(Lang.Fixing.NeedsTool(name, Toolbox.Catalog[key].Name), Tool: key);
            return new(Lang.Fixing.NeedsOther(name));
        }
        return null;
    }
}

/// <summary>A short text about a failed build, for a bug report or a chat. Without anything that says whose PC it was.</summary>
public static partial class Report
{
    const int Most = 40;

    [GeneratedRegex(@"^\d\d:\d\d:\d\d ")] private static partial Regex Time();
    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")] private static partial Regex Mail();

    /// <summary>What the step that failed has said, its command first. If that's long, the beginning and the end.</summary>
    public static List<string> Said(Entry entry, Stop stop, int most = Most)
    {
        if (!File.Exists(entry.Folder.Log)) return [];
        List<string> all;
        try
        {
            using FileStream stream = new(entry.Folder.Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Position = Math.Max(0, stream.Length - (512 << 10));
            using StreamReader reader = new(stream);
            all = [.. reader.ReadToEnd().TrimEnd().Split('\n').Select(l => Time().Replace(l.TrimEnd('\r'), ""))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return [ex.Message]; }
        int last = all.FindLastIndex(l => l.StartsWith("> ", StringComparison.Ordinal));
        if (stop.Part is Stop.Get or Stop.Steps && last >= 0) all = all[last..];
        string[] told = stop.Said.Split('\n');
        while (all.Count > 1 && (all[^1].Trim().Length == 0 || told.Contains(all[^1]))) all.RemoveAt(all.Count - 1); // That's said above it already.
        return all.Count <= most ? all : [.. all.Take(6), Lang.Fixing.Left(all.Count - most), .. all.TakeLast(most - 6)];
    }

    public static string Of(Library library, Entry entry, Stop stop)
    {
        BuildEntry? build = entry.Recipe.For(library.System);
        StringBuilder text = new();
        text.Append(Lang.Fixing.ReportTitle(SelfUpdate.Version)).Append('\n');
        text.Append(Lang.Fixing.ReportProgram(Versions.Named(entry.Recipe.Name, stop.Release), Address.Local(entry.Recipe.Source) ? null : entry.Recipe.Source)).Append('\n');
        text.Append(Lang.Fixing.ReportSystem(Environment.OSVersion.VersionString, library.System)).Append('\n');
        text.Append(Lang.Fixing.ReportWay(entry.Recipe.Type, entry.Choices.Steps != null, build == null ? "" : string.Join(", ", build.Tools.Select(t => $"{t.Key} {t.Value}")))).Append('\n');
        text.Append(Where(entry, stop, build)).Append("\n\n");
        foreach (string line in Said(entry, stop)) text.Append(line).Append('\n');
        if (stop.Part is not (Stop.Get or Stop.Steps)) text.Append('\n').Append(stop.Said).Append('\n');
        return Clean(text.ToString(), library.Home.Root);
    }

    /// <summary>"Stopped at step 2 of 4: npm run build".</summary>
    public static string Where(Entry entry, Stop stop, BuildEntry? build)
    {
        int count = stop.Part == Stop.Get ? build?.Get.Count ?? 0 : build?.Steps.Count ?? 0;
        return stop.Part switch
        {
            Stop.Get => Lang.Fixing.StoppedGetting(stop.Step + 1, Math.Max(count, stop.Step + 1), stop.Command ?? ""), Stop.Steps => Lang.Fixing.StoppedAt(stop.Step + 1, Math.Max(count, stop.Step + 1), stop.Command ?? ""),
            Stop.Collect => Lang.Fixing.StoppedCollecting, Stop.Try => Lang.Fixing.StoppedTrying, _ => Lang.Fixing.StoppedBefore,
        };
    }

    /// <summary>Takes out the user's name, their folders, the PC's name and mail addresses.</summary>
    public static string Clean(string text, string root)
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach ((string find, string put) in new[] { (root, "<library>"), (profile, "<me>") })
            foreach (string form in new[] { find, find.Replace('\\', '/'), find.Replace("\\", "\\\\") }.Where(f => f.Trim('/', '\\').Length > 3).Distinct())
                text = text.Replace(form, put, StringComparison.OrdinalIgnoreCase);
        text = Mail().Replace(text, m => m.Value.StartsWith("git@", StringComparison.Ordinal) || Regex.IsMatch(m.Value, @"@\d") ? m.Value : "<mail>"); // "esbuild@0.25.3" is a package.
        foreach ((string name, string put) in new[] { (Environment.UserName, "<me>"), (Environment.MachineName, "<pc>") })
            if (name.Length > 2 && name is not ("root" or "user" or "admin")) text = Regex.Replace(text, $@"(?<![\w-]){Regex.Escape(name)}(?![\w-])", put, RegexOptions.IgnoreCase);
        return text;
    }
}
