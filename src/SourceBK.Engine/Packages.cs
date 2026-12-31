using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// Packages from npm can bring scripts that want to run right after they were downloaded. npm's own list of a project's parts says
/// which ones do. Those of yarn and pnpm don't. So for them it's looked up in what was downloaded, before anything of it runs.
/// </summary>
public static partial class Packages
{
    // Only check whether everything is there, say thank you, or get something that a build does without.
    static readonly HashSet<string> Idle = new(StringComparer.Ordinal)
    {
        "electron", "electron-winstaller", "esbuild", "fsevents", "core-js", "core-js-pure", "es5-ext", "puppeteer", "playwright", "@playwright/browser-chromium", "chromedriver", "geckodriver",
        "spawn-sync", "nx", "husky", "unrs-resolver", "@swc/core", "@parcel/watcher", "@vscode/vsce-sign", "protobufjs", "@sentry/cli", "rs-module-lexer",
    };

    [GeneratedRegex(@"^(@[a-z0-9][\w.-]*/)?[a-z0-9][\w.-]*$", RegexOptions.IgnoreCase)] private static partial Regex Name();
    [GeneratedRegex(@"^\d[\w.+-]*$")] private static partial Regex Version();

    /// <summary>True for a step that ends with "*": which packages that means is only known once they're here.</summary>
    public static bool Open(Step? step) => step?.Run.EndsWith(" *", StringComparison.Ordinal) == true;

    /// <summary>Where that's written down. No build can get at it.</summary>
    public static string List(ProgramFolder program) => Path.Combine(program.Given, "scripts.txt");

    /// <summary>The step that runs the scripts of a program's parts, with their names. Null if there are none, or none are known yet.</summary>
    public static Step? Named(ProgramFolder program, Step? step) => !Open(step) ? step : File.Exists(List(program)) && File.ReadAllText(List(program)) is { Length: > 0 } run ? new(run) : null;

    /// <summary>True if the user has agreed to just the scripts that this program's parts bring.</summary>
    public static bool Allowed(Entry entry, BuildEntry build) => Named(entry.Folder, build.Scripts) is { } named && named.Run == entry.Choices.Scripts;

    /// <summary>Fills in the "*" from what was downloaded.</summary>
    public static Step? Fill(Step step, string source)
    {
        List<string> found = [.. WithScripts(source).Take(100)];
        return found.Count == 0 ? null : new($"{step.Run[..^1]}{string.Join(' ', found)}");
    }

    /// <summary>All packages in a project that have such a script, as "name@version".</summary>
    public static SortedSet<string> WithScripts(string source)
    {
        SortedSet<string> found = new(StringComparer.Ordinal);
        Stack<string> parts = new();
        void Own(string folder, int deep) // The project's own folders. Each can have parts of its own.
        {
            foreach (string inner in Folders(folder))
                if (Path.GetFileName(inner) == "node_modules") parts.Push(inner);
                else if (deep < 4 && Path.GetFileName(inner) != ".git") Own(inner, deep + 1);
        }
        Own(source, 0);
        while (parts.TryPop(out string? all))
            foreach (string package in Folders(all).SelectMany(p => Path.GetFileName(p)[0] == '@' ? Folders(p) : [p]))
            {
                if (Look(package) is { } one) found.Add(one);
                string more = Path.Combine(package, "node_modules");
                if (Directory.Exists(more) && !Files.Linked(more)) parts.Push(more);
            }
        return found;
    }

    /// <summary>Without links: those lead to other parts of the project, or out of it.</summary>
    static IEnumerable<string> Folders(string folder) => Directory.GetDirectories(folder).Where(d => (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0);

    static string? Look(string package)
    {
        string file = Path.Combine(package, "package.json");
        if (!File.Exists(file) || Files.Linked(file) || new FileInfo(file).Length > 4 << 20) return null;
        try
        {
            using JsonDocument all = JsonDocument.Parse(File.ReadAllText(file));
            string? Text(string key) => all.RootElement.ValueKind == JsonValueKind.Object && all.RootElement.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            if (Text("name") is not { } name || Text("version") is not { } version || Idle.Contains(name) || !Name().IsMatch(name) || !Version().IsMatch(version)) return null;
            HashSet<string> scripts = all.RootElement.TryGetProperty("scripts", out JsonElement list) && list.ValueKind == JsonValueKind.Object ? [.. list.EnumerateObject().Select(s => s.Name)] : [];
            // Without a script for it, npm compiles whatever has a plan for that.
            return scripts.Overlaps(["preinstall", "install", "postinstall"]) || File.Exists(Path.Combine(package, "binding.gyp")) ? $"{name}@{version}" : null;
        }
        catch (JsonException) { return null; }
    }
}
