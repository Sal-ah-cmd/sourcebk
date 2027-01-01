using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>What a plugin says about itself, in its "plugin.json".</summary>
public sealed record PluginFile
{
    public const int Newest = 1;

    [JsonPropertyName("plugin")] public int Version { get; set; } = Newest;
    public string Name { get; set; } = "";
    public string About { get; set; } = "";
    public string By { get; set; } = "";
    public string Number { get; set; } = "";
    public Dictionary<string, string> Opens { get; set; } = []; // Files that need another program, and what they are: ".gb" and "Game Boy games".
    public List<Host> Hosts { get; set; } = [];                 // Programs that add-ons are for.
    [JsonPropertyName("made with")] public List<MadeWith> Made { get; set; } = []; // How programs write into a file of someone's work that it was made with them.
}

/// <summary>
/// One plugin: a folder of text files that teaches SourceBK something new. Recipes, kinds of projects, tools to build them
/// with, and what its files are opened with. Nothing in it runs by itself. "Ours" came with SourceBK.
/// </summary>
public sealed record Plugin(string Id, string Folder, bool Ours, PluginFile About)
{
    public Dictionary<string, Tool> Tools { get; init; } = [];

    /// <summary>Whether SourceBK uses it. One of ours that the user has removed can only be put back.</summary>
    public bool On { get; init; }
    public bool Gone { get; init; }

    /// <summary>What's wrong with it. Then it isn't used.</summary>
    public string? Broken { get; init; }

    public string Types => Path.Combine(Folder, "types");
    public string Recipes => Path.Combine(Folder, "recipes");

    /// <summary>Every site that its tools and recipes get something from.</summary>
    public List<string> Reaches() => [.. Tools.Values.SelectMany(t => t.Versions).SelectMany(v => v.Get.Values).Select(g => g.From)
        .Concat(new RecipeBook([(Recipes, Id)]).All().SelectMany(r => r.Builds.Values.SelectMany(b => b.Files.Values.Select(f => f.From).Concat((b.Sites ?? []).Select(s => $"https://{s}"))).Append(r.Source)))
        .Concat(new TypeBook([Types]).All().SelectMany(t => t.Builds.Values).SelectMany(b => b.Files.Values.Select(f => f.From).Concat((b.Sites ?? []).Select(s => $"https://{s}"))))
        .Select(a => Uri.TryCreate(a, UriKind.Absolute, out Uri? uri) ? uri.Host : a).Distinct().Order(StringComparer.Ordinal)];
}

/// <summary>
/// The plugins there are, and which of them are in use. Everything that looks for a recipe, a kind of project or a tool
/// asks here, so switching one off takes all of it away at once. Programs that are built already go on working.
/// </summary>
public static partial class Plugins
{
    public const string Off = "off", Removed = "removed", Note = "plugin.json", ToolsFile = "tools.json";
    const int Most = 400, Largest = 2 << 20;

    sealed record State(IReadOnlyList<Plugin> All, Dictionary<string, Tool> Tools);

    static readonly Lock gate = new();
    static volatile State? now;

    /// <summary>All of them, also those that are off.</summary>
    public static IReadOnlyList<Plugin> All => Now.All;
    public static IEnumerable<Plugin> On => Now.All.Where(p => p.On);

    /// <summary>SourceBK's own tools, and those of the plugins in use.</summary>
    public static IReadOnlyDictionary<string, Tool> Tools => Now.Tools;

    static State Now { get { if (now is { } there) return there; lock (gate) return now ??= Read(null, new Dictionary<string, string>()); } }

    /// <summary>Looks at the folders again. Once at the start, and whenever the user has changed something.</summary>
    public static void Load(Home home, Settings settings) { lock (gate) now = Read(home.Plugins, settings.Plugins); }

    static State Read(string? added, IReadOnlyDictionary<string, string> said)
    {
        List<Plugin> all = [];
        foreach ((string root, bool ours) in new[] { (Home.Shipped("plugins"), true), (added ?? "", false) })
        {
            if (!Directory.Exists(root)) continue;
            foreach (string folder in Directory.GetDirectories(root).Order(StringComparer.Ordinal))
            {
                string id = Path.GetFileName(folder);
                if (id[0] == '.' || all.Exists(p => p.Id == id)) continue;
                string state = said.GetValueOrDefault(id, "");
                Plugin one;
                try { one = Look(folder, ours, all) with { Id = id }; }
                catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { one = new(id, folder, ours, new() { Name = id }) { Broken = ex.Message }; }
                all.Add(one with { On = one.Broken == null && state.Length == 0, Gone = ours && state == Removed });
            }
        }
        return new(all, Toolbox.Own.Concat(all.Where(p => p.On).SelectMany(p => p.Tools)).DistinctBy(t => t.Key).ToDictionary());
    }

    [GeneratedRegex(@"^\.[a-z0-9_-]{1,20}$")] private static partial Regex Ending();
    [GeneratedRegex(@"^[a-z][a-z0-9-]{1,40}$")] private static partial Regex Key();
    [GeneratedRegex("^[0-9a-f]{64}$")] private static partial Regex Print();
    [GeneratedRegex(@"^\{appdata\}(/[A-Za-z0-9][A-Za-z0-9 ._-]*|/\*)+$")] private static partial Regex Place();

    /// <summary>
    /// Reads a plugin and checks all of it. What others have made is checked more strictly than our own: its tools need a
    /// fingerprint, and it can't bring one under a name that's taken, reach sites in their name or have something installed.
    /// </summary>
    public static Plugin Look(string folder, bool ours, IReadOnlyList<Plugin> others)
    {
        if (!File.Exists(Path.Combine(folder, Note))) throw new Problem(Lang.Plugins.NoFile);
        PluginFile about = Json.Read(Text(folder, Note), Json.Default.PluginFile);
        if (about.Version > PluginFile.Newest) throw new Problem(Lang.Plugins.TooNew);
        string id = new Recipe { Name = about.Name }.Id;
        if (id.Length is 0 or > 60 || new[] { about.Name, about.About, about.By, about.Number }.Any(t => t.Length > 300 || t.Any(char.IsControl))) throw new Problem(Lang.Plugins.NoName);
        foreach ((string ending, string what) in about.Opens)
            if (!Ending().IsMatch(ending) || Opening.Starts("x" + ending) || what.Length is 0 or > 60 || what.Any(char.IsControl)) throw new Problem(Lang.Plugins.BadEnding(ending));
        foreach (MadeWith way in about.Made)
        {
            if (way.Name.Length is 0 or > 60 || way.Name.Any(char.IsControl) || way.File.Length is 0 or > 100 || way.File.Contains('/') || RecipeBook.Link(way.From) != way.From) throw new Problem(Lang.Plugins.BadMade(way.Name));
            _ = Checked(way.Find);
        }
        foreach (Host host in about.Hosts)
        {
            if (!Key().IsMatch(host.Id) || host.Name.Length is 0 or > 60 || host.Name.Any(char.IsControl)) throw new Problem(Lang.Plugins.BadHost(host.Id));
            if (ours) continue;
            // Add-ons go where their program looks for them, and never where Windows itself does.
            if (Host.All.Any(h => h.Id == host.Id) && !others.Any(o => !o.Ours && o.About.Hosts.Exists(h => h.Id == host.Id))) throw new Problem(Lang.Plugins.Taken(host.Id));
            if (host.With is not { Length: > 0 } || host.With.Contains('/') || host.Called is not { Length: > 0 } || (host.Mark == null ? !Place().IsMatch(host.Place) || host.Place.StartsWith("{appdata}/Microsoft", StringComparison.OrdinalIgnoreCase) : !Inner(host.Place) || !Inner(host.Mark))) throw new Problem(Lang.Plugins.BadHost(host.Id));
            _ = Checked(host.Called);
        }
        Dictionary<string, Tool> tools = File.Exists(Path.Combine(folder, ToolsFile)) ? Json.Read(Text(folder, ToolsFile), Json.Default.DictionaryStringTool) : [];
        foreach ((string key, Tool tool) in tools)
        {
            if (!Key().IsMatch(key) || tool.Name.Length is 0 or > 60) throw new Problem(Lang.Plugins.BadTool(key));
            if (Toolbox.Own.ContainsKey(key) || Toolbox.Helper(key) || others.Any(o => o.Tools.ContainsKey(key))) throw new Problem(Lang.Plugins.Taken(key));
            if (ours) continue;
            if (tool.Special != null || tool.Winget != null || tool.Override != null || tool.Find.Count > 0 || tool.Nowhere || tool.Sites != null || tool.ScriptSites != null || tool.Versions.Count == 0) throw new Problem(Lang.Plugins.BadTool(key));
            foreach (Portable get in tool.Versions.SelectMany(v => v.Get.Values))
                if (!get.From.StartsWith("https://", StringComparison.Ordinal) || get.Sha256 == null || !Print().IsMatch(get.Sha256) || get.Parts != null || get.More != null || get.Add != null || get.Patch != null || get.Change != null
                    || new[] { get.Bin, get.Exe ?? "." }.Concat(get.Links?.Values ?? Enumerable.Empty<string>()).Concat(get.Commands?.Values ?? Enumerable.Empty<string>()).Any(p => !Inner(p))) throw new Problem(Lang.Plugins.BadTool(key));
        }
        Plugin plugin = new(id, folder, ours, about) { Tools = tools };
        if (Directory.Exists(plugin.Recipes)) foreach (string file in Directory.GetFiles(plugin.Recipes, "*.json")) In(file, () => Known(Recipe.Parse(File.ReadAllText(file)).Builds.Values));
        foreach (ProjectType type in new TypeBook([plugin.Types]).All())
        {
            if (type.Name.Length is 0 or > 60 || !ours && (new TypeBook([Home.Shipped("types"), .. others.Where(o => o.Ours).Select(o => o.Types)]).All().Exists(t => t.Name == type.Name))) throw new Problem(Lang.Plugins.Taken(type.Name));
            foreach (string find in type.Read.Values.SelectMany(r => r.First.Prepend(r)).SelectMany(r => r.Find)) _ = Checked(Regex.Replace(find, "<([a-z][a-z0-9-]*)>", "x"));
            Known(type.Builds.Values);
        }
        if (about.Opens.Count + about.Hosts.Count + tools.Count == 0 && !Directory.Exists(plugin.Recipes) && !Directory.Exists(plugin.Types)) throw new Problem(Lang.Plugins.Empty);
        return plugin;

        void Known(IEnumerable<BuildEntry> builds)
        {
            foreach (string key in builds.SelectMany(b => b.Tools.Keys)) if (!Toolbox.Own.ContainsKey(key) && !tools.ContainsKey(key)) throw new Problem(Lang.Tools.Unknown(key));
        }
        static void In(string file, Action check) { try { check(); } catch (Problem ex) { throw new Problem(Lang.Plugins.In(Path.GetFileName(file), ex.Message)); } }
    }

    static string Text(string folder, string name) => new FileInfo(Path.Combine(folder, name)) is { Length: <= Largest } file ? File.ReadAllText(file.FullName) : throw new Problem(Lang.Plugins.TooLarge);

    /// <summary>A path that stays where it starts.</summary>
    static bool Inner(string path) => path.Length > 0 && !Path.IsPathRooted(path) && !path.Contains(':') && !path.Split('/', '\\').Contains("..");

    static Regex Checked(string find)
    {
        try { return new(find, RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)); }
        catch (ArgumentException) { throw new Problem(Lang.Plugins.BadPattern(find)); }
    }

    /// <summary>
    /// Takes in a plugin from a folder or a zip. Only its text files are copied, and nothing else that's in there. One with the
    /// same name takes the place of the one that's there.
    /// </summary>
    public static Plugin Add(Home home, string from, CancellationToken cancel = default, bool only = false)
    {
        string fresh = Path.Combine(home.Plugins, ".new"), unpacked = Path.Combine(home.Plugins, ".unpacked");
        Files.Delete(fresh);
        try
        {
            string folder = from;
            if (File.Exists(from) && !Path.GetFileName(from).Equals(Note, StringComparison.OrdinalIgnoreCase)) Archives.Unpack(from, unpacked, cancel, out folder);
            else if (File.Exists(from)) folder = Path.GetDirectoryName(Path.GetFullPath(from))!;
            if (!Directory.Exists(folder)) throw new Problem(Lang.Plugins.NoFile);
            List<string> files = [.. new[] { "", "recipes", "types", Path.Combine("types", "shared") }.Where(f => Directory.Exists(Path.Combine(folder, f)) && Files.Straight(folder, Path.Combine(folder, f, "x")))
                .SelectMany(f => Directory.GetFiles(Path.Combine(folder, f), "*.json").Where(p => f.Length > 0 || Path.GetFileName(p) is Note or ToolsFile)).Where(p => (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0)];
            if (!files.Exists(f => Path.GetFileName(f) == Note)) throw new Problem(Lang.Plugins.NoFile);
            if (files.Count > Most || files.Exists(f => new FileInfo(f).Length > Largest)) throw new Problem(Lang.Plugins.TooLarge);
            foreach (string file in files)
            {
                string to = Path.Combine(fresh, Path.GetRelativePath(folder, file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.WriteAllBytes(to, File.ReadAllBytes(file)); // Without its marks and rights.
            }
            string id = new Recipe { Name = Json.Read(Text(fresh, Note), Json.Default.PluginFile).Name }.Id;
            Plugin plugin = Look(fresh, false, [.. All.Where(p => p.Ours || p.Id != id)]);
            if (All.Any(p => p.Ours && p.Id == plugin.Id)) throw new Problem(Lang.Plugins.Taken(plugin.About.Name));
            if (only) return plugin with { About = plugin.About };
            string at = Path.Combine(home.Plugins, plugin.Id);
            Files.Delete(at);
            Files.Retry(() => Directory.Move(fresh, at));
            return plugin with { Folder = at };
        }
        finally { Files.Delete(unpacked); if (!only) Files.Delete(fresh); }
    }

    /// <summary>What an added plugin has in it, before it's added.</summary>
    public static Plugin Peek(Home home, string from, CancellationToken cancel = default) => Add(home, from, cancel, true);

    /// <summary>What the plugin is called that a recipe or its kind of project comes from, if someone else has made that.</summary>
    public static string? Of(Recipe recipe) => recipe.Plugin ?? (recipe.Type == null ? null : On.FirstOrDefault(p => !p.Ours && new TypeBook([p.Types]).All().Exists(t => t.Name == recipe.Type))?.About.Name);

    /// <summary>The plugin that something comes from that isn't in use right now, or null.</summary>
    public static Plugin? With(Func<Plugin, bool> has) => All.FirstOrDefault(p => !p.On && p.Broken == null && has(p));
}

public sealed partial class Library
{
    /// <summary>Switches a plugin on or off. What was built with it goes on working, but can't be built again while it's off.</summary>
    public void Switch(Plugin plugin, bool on) => Turn(plugin.Id, on ? null : SourceBK.Plugins.Off);

    /// <summary>Takes a plugin out. One that the user added is deleted, and one that came with SourceBK can be put back.</summary>
    public void Remove(Plugin plugin)
    {
        if (!plugin.Ours) Files.Delete(plugin.Folder);
        Turn(plugin.Id, plugin.Ours ? SourceBK.Plugins.Removed : null);
    }

    public Plugin Plug(string from, CancellationToken cancel = default)
    {
        Plugin plugin = SourceBK.Plugins.Add(Home, from, cancel);
        Turn(plugin.Id, null);
        return SourceBK.Plugins.All.First(p => p.Id == plugin.Id);
    }

    void Turn(string id, string? state)
    {
        Dictionary<string, string> plugins = new(Settings.Plugins);
        if (state == null) plugins.Remove(id); else plugins[id] = state;
        Settings = Settings with { Plugins = plugins };
        Interlocked.Increment(ref changes);
    }
}
