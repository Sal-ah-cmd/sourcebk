using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>
/// What a browser extension says about itself: its name, and what it wants to be allowed to do. "Access" are short words,
/// such as "tabs" or "site *.example.com", and "site *" is all of them.
/// </summary>
public sealed partial record Manifest(string Name, string Version, int Kind, List<string> Access, List<string> Later, bool Firefox)
{
    public const string File = "manifest.json", Everywhere = "site *";

    // Nothing that anyone has to be asked about: they only get to the extension's own things, or to the page that's clicked on.
    static readonly HashSet<string> Harmless =
    [
        "storage", "unlimitedStorage", "alarms", "contextMenus", "menus", "activeTab", "offscreen", "sidePanel", "idle", "theme", "power", "gcm", "favicon", "notifications", "commands", "action", "declarativeContent", "wallpaper",
        "tts", "fontSettings", "printerProvider", "background", "system.display", "tabGroups", "tabHide", "contextualIdentities", "declarativeNetRequestFeedback", "scripting", "webRequestAuthProvider", "accessibilityFeatures.read", "search",
    ];

    [GeneratedRegex(@"^(\*|https?|wss?|file|ftp)://([^/]*)(/.*)?$")] private static partial Regex Pattern();

    /// <summary>Reads the file in a folder. Null if there's none, or if it isn't one of an extension.</summary>
    public static Manifest? In(string folder) => Path.Combine(folder, File) is var at && global::System.IO.File.Exists(at) && new FileInfo(at).Length < 4 << 20 ? Read(global::System.IO.File.ReadAllText(at)) : null;

    public static Manifest? Read(string text)
    {
        try
        {
            using JsonDocument all = JsonDocument.Parse(text.TrimStart('\uFEFF'), new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            JsonElement top = all.RootElement;
            if (top.ValueKind != JsonValueKind.Object || !top.TryGetProperty("manifest_version", out JsonElement kind) || kind.ValueKind != JsonValueKind.Number || !kind.TryGetInt32(out int number)) return null;
            string Text(string key) => top.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
            SortedSet<string> access = new(StringComparer.Ordinal), later = new(StringComparer.Ordinal);
            foreach (string one in Texts(top, "permissions").Concat(Texts(top, "host_permissions"))) Add(access, one);
            // It runs its own code on these pages, and that's as good as a permission for them.
            if (top.TryGetProperty("content_scripts", out JsonElement scripts) && scripts.ValueKind == JsonValueKind.Array)
                foreach (JsonElement script in scripts.EnumerateArray()) foreach (string one in Texts(script, "matches")) Add(access, one);
            if (top.TryGetProperty("devtools_page", out _)) access.Add("devtools");
            foreach (string key in new[] { "chrome_url_overrides", "chrome_settings_overrides" })
                if (top.TryGetProperty(key, out JsonElement instead) && instead.ValueKind == JsonValueKind.Object) foreach (JsonProperty one in instead.EnumerateObject()) access.Add($"instead {(one.Name is "newtab" or "history" or "bookmarks" ? one.Name : "settings")}");
            foreach (string one in Texts(top, "optional_permissions").Concat(Texts(top, "optional_host_permissions"))) Add(later, one);
            if (access.Contains(Everywhere)) access.RemoveWhere(a => a.StartsWith("site ", StringComparison.Ordinal) && a != Everywhere);
            later.ExceptWith(access);
            return new(Text("name"), Text("version"), number, [.. access], [.. later], top.TryGetProperty("browser_specific_settings", out _) || top.TryGetProperty("applications", out _));
        }
        catch (JsonException) { return null; }
    }

    static IEnumerable<string> Texts(JsonElement from, string key) =>
        from.ValueKind == JsonValueKind.Object && from.TryGetProperty(key, out JsonElement list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Select(i => i.GetString()!) : [];

    static void Add(SortedSet<string> to, string one)
    {
        if (one == "<all_urls>") to.Add(Everywhere);
        else if (Pattern().Match(one) is { Success: true } site) to.Add(site.Groups[1].Value == "file" ? "files" : site.Groups[2].Value is "*" or "" or "*.*" ? Everywhere : $"site {Host(site.Groups[2].Value)}");
        else if (!Harmless.Contains(one)) to.Add(new([.. one.Where(c => !char.IsControl(c)).Take(60)]));
    }

    static string Host(string name) => new([.. name.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '*' or ':').Take(100)]);

    /// <summary>What of "now" goes beyond "before". One site of all of them isn't more.</summary>
    public static List<string> More(IEnumerable<string> now, IReadOnlyCollection<string> before) => [.. now.Where(n => !before.Contains(n) && !(n.StartsWith("site ", StringComparison.Ordinal) && before.Any(b => Covers(b, n))))];

    static bool Covers(string wide, string one) => wide == Everywhere || wide.StartsWith("site *.", StringComparison.Ordinal) && (one[5..].EndsWith(wide[6..], StringComparison.Ordinal) || one[5..] == wide[7..]);

    /// <summary>The same in words that anyone understands, what matters most first.</summary>
    public static List<string> Say(IReadOnlyCollection<string> access)
    {
        List<string> sites = [.. access.Where(a => a.StartsWith("site ", StringComparison.Ordinal)).Select(a => a[5..])], said = [];
        if (sites.Contains("*")) said.Add(Lang.Extensions.AllSites);
        else if (sites.Count > 0) said.Add(Lang.Extensions.OnSites([.. sites.Select(s => s.StartsWith("*.", StringComparison.Ordinal) ? s[2..] : s).Distinct()]));
        said.AddRange(access.Where(a => !a.StartsWith("site ", StringComparison.Ordinal)).Select(a => (Word: a, At: Array.FindIndex(Lang.Extensions.Can, c => c.Word == a))).OrderBy(a => a.At < 0 ? 5 : a.At).ThenBy(a => a.Word, StringComparer.Ordinal)
            .Select(a => a.At < 0 ? Lang.Extensions.Unknown(a.Word) : Lang.Extensions.Can[a.At].Says));
        return [.. said.Distinct()];
    }
}

/// <summary>A browser on this PC, and where it keeps what it knows about its extensions.</summary>
public sealed record Browser(string Name, string Exe, string Data, string Page)
{
    /// <summary>A way to test this without a browser.</summary>
    internal static Func<List<Browser>>? Instead { get; set; }

    static readonly (string Name, string Program, bool Roaming, string Data, string Page)[] Known =
    [
        ("Chrome", "chrome.exe", false, @"Google\Chrome\User Data", "chrome://extensions"), ("Edge", "msedge.exe", false, @"Microsoft\Edge\User Data", "edge://extensions"), ("Brave", "brave.exe", false, @"BraveSoftware\Brave-Browser\User Data", "brave://extensions"),
        ("Vivaldi", "vivaldi.exe", false, @"Vivaldi\User Data", "vivaldi://extensions"), ("Opera", "opera.exe", true, @"Opera Software\Opera Stable", "opera://extensions"),
    ];

    public bool IsFirefox => Page.StartsWith("about:", StringComparison.Ordinal);

    /// <summary>Those that are here, the usual one first.</summary>
    public static List<Browser> Here()
    {
        if (Instead != null) return Instead();
        if (!OperatingSystem.IsWindows()) return [];
        string usual = Usual() ?? "";
        List<Browser> all = [];
        foreach ((string name, string program, bool roaming, string data, string page) in Known)
            if (Program(program) is { } exe) all.Add(new(name, exe, Path.Combine(Environment.GetFolderPath(roaming ? Environment.SpecialFolder.ApplicationData : Environment.SpecialFolder.LocalApplicationData), data), page));
        if (Program("firefox.exe") is { } fox) all.Add(new("Firefox", fox, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mozilla", "Firefox"), "about:debugging#/runtime/this-firefox"));
        return [.. all.OrderByDescending(b => usual.Contains(b.Name, StringComparison.OrdinalIgnoreCase))];
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static string? Program(string name)
    {
        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            using (RegistryKey? key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name))
                if ((key?.GetValue("") as string)?.Trim('"') is { Length: > 0 } exe && File.Exists(exe)) return exe;
        return null;
    }

    /// <summary>What links open with: "ChromeHTML", "MSEdgeHTM", "FirefoxURL-308046B0AF4A39CB".</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static string? Usual()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
        return key?.GetValue("ProgId") as string;
    }

    /// <summary>
    /// True if this browser has loaded the extension in this folder. Its own list says so, in the settings of each of its
    /// profiles. SourceBK only looks for the folder's name in there and keeps nothing.
    /// </summary>
    public bool Has(string folder)
    {
        if (IsFirefox || !Directory.Exists(Data)) return false;
        string wanted = JsonEncodedText.Encode(Path.GetFullPath(folder), System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping).Value;
        foreach (string profile in new[] { Data }.Concat(Directory.GetDirectories(Data)))
            foreach (string name in new[] { "Secure Preferences", "Preferences" })
                try
                {
                    FileInfo file = new(Path.Combine(profile, name));
                    if (!file.Exists || file.Length > 64 << 20) continue;
                    using StreamReader read = new(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                    if (read.ReadToEnd().Contains($"\"path\":\"{wanted}\"", StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return false;
    }

    /// <summary>True while it's open, also without a window.</summary>
    public bool Open
    {
        get
        {
            foreach (global::System.Diagnostics.Process process in global::System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)))
                using (process)
                {
                    try { if (process.MainModule?.FileName is { } file && Files.Names.Equals(file, Exe)) return true; }
                    catch (Exception ex) when (ex is global::System.ComponentModel.Win32Exception or InvalidOperationException) { }
                }
            return false;
        }
    }

    public void Start()
    {
        try { using (global::System.Diagnostics.Process.Start(new global::System.Diagnostics.ProcessStartInfo(Exe) { UseShellExecute = true })) { } }
        catch (global::System.ComponentModel.Win32Exception ex) { throw new Problem(Lang.Library.CouldntOpen(Name, ex.Message)); }
    }
}

/// <summary>Finds an extension among the files of a project, or of what was built from it.</summary>
public static partial class Extensions
{
    [GeneratedRegex(@"(^|/)(node_modules|\.git|tests?|__tests__|fixtures?|examples?|samples?|docs?)(/|$)", RegexOptions.IgnoreCase)] private static partial Regex Elsewhere();
    [GeneratedRegex(@"(?<![a-z])(chrome|chromium|crx)(?![a-z])", RegexOptions.IgnoreCase)] private static partial Regex Chrome();
    [GeneratedRegex(@"(?<![a-z])(firefox|gecko|moz|safari|thunderbird|opera|edge|xpi)(?![a-z])", RegexOptions.IgnoreCase)] private static partial Regex Others();
    [GeneratedRegex(@"(?<![a-z])(dev|development|debug|watch)(?![a-z])", RegexOptions.IgnoreCase)] private static partial Regex Unfinished();

    /// <summary>The folder that a browser can load, given as a path in "folder", and "" for that one itself. Null if there's none.</summary>
    public static string? Best(string folder, IEnumerable<string> files)
    {
        (string Where, double Score)? best = null;
        foreach (string file in files.Select(f => f.Replace('\\', '/')).Where(f => f == Manifest.File || f.EndsWith("/" + Manifest.File, StringComparison.Ordinal)))
        {
            string where = file == Manifest.File ? "" : file[..^(Manifest.File.Length + 1)];
            if (Elsewhere().IsMatch(where) || Manifest.In(Path.Combine(folder, where)) is not { } manifest || !Whole(Path.Combine(folder, where))) continue;
            double score = (Chrome().IsMatch(where) ? 40 : 0) - (Others().IsMatch(where) ? 60 : 0) - (Unfinished().IsMatch(where) ? 30 : 0) + (manifest.Kind >= 3 ? 20 : 0) - (manifest.Firefox && manifest.Kind < 3 ? 5 : 0) - where.Count(c => c == '/');
            if (best == null || score > best.Value.Score) best = (where, score);
        }
        return best?.Where;
    }

    [GeneratedRegex(@"""(?:service_worker|default_popup|options_page|page|devtools_page)""\s*:\s*""([^""?#]+)|""(?:js|css|scripts)""\s*:\s*\[([^\]]*)\]")] private static partial Regex Named();

    /// <summary>
    /// True if the files are there that its manifest names. In the source of a project they often aren't yet, or they're
    /// called ".ts" there and only become ".js" when it's built.
    /// </summary>
    public static bool Whole(string folder)
    {
        foreach (Match part in Named().Matches(File.ReadAllText(Path.Combine(folder, Manifest.File))))
            foreach (string name in part.Groups[1].Success ? [part.Groups[1].Value] : part.Groups[2].Value.Split(',').Select(p => p.Trim().Trim('"')))
            {
                string at = Path.GetFullPath(Path.Combine(folder, name.TrimStart('/', '.')));
                if (name.Length > 0 && !name.Contains("://") && (!Files.Inside(folder, at) || !File.Exists(at) || name.EndsWith(".ts", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tsx", StringComparison.OrdinalIgnoreCase))) return false;
            }
        return true;
    }

    /// <summary>What the browser itself puts into the folder of an extension: an index of its rules. It makes a new one for each version.</summary>
    public static bool Aside(string file) => file.StartsWith("_metadata" + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    /// <summary>The browsers that have loaded an extension.</summary>
    public static List<Browser> Loaded(Entry entry) => entry.Kind != Kinds.Extension || entry.Installed == null ? [] : [.. Browser.Here().Where(b => b.Has(entry.Folder.App))];

    /// <summary>What a finished version waits for.</summary>
    public static string Waits(Entry entry) => Using(entry) is { Count: > 0 } open ? Lang.Extensions.OnceClosed([.. open.Select(b => b.Name)]) : Lang.Program.OnceClosed(entry.Recipe.Name);

    /// <summary>Of those, the ones that are open. A new version waits until they're closed: half of the old one and half of the new one would be neither.</summary>
    public static List<Browser> Using(Entry entry) => [.. Loaded(entry).Where(b => b.Open)];
}
