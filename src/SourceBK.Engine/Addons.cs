using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// A program that add-ons are for: how one is recognized, how its files have to lie, and where the program looks for them.
/// "Place" is where they go, "*" is each version of the program. With a "Mark", they go into a project of the user's that has
/// this in it. Plugins bring them. An add-on is recognized by the file "With", and "Called" finds its name in there.
/// </summary>
public sealed record Host
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Program { get; set; } = "";
    public string? Mark { get; set; }
    public string? With { get; set; }
    public string? Called { get; set; }
    public List<string> Files { get; set; } = []; // What belongs to it, next to that file. Without this, everything does.
    public string Place { get; set; } = "";
    public string Then { get; set; } = "";       // What the user still has to do in that program.

    /// <summary>Also those of plugins that are off. What's in a program already is looked after all the same.</summary>
    public static IEnumerable<Host> All => Plugins.All.SelectMany(p => p.About.Hosts);

    public static Host? Of(string? id) => All.FirstOrDefault(h => h.Id == id);
}

/// <summary>An add-on in the form that its program wants. "Place" is the folder that "Files" go into, as a pattern.</summary>
public sealed record Laid(Host Host, string Place, List<(string From, string To)> Files);

/// <summary>What was put into the folder of another program, so that exactly that can be taken out again.</summary>
public sealed record Put : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Version { get; set; } = "";
    public SortedDictionary<string, SortedDictionary<string, string>> Places { get; set; } = []; // The folder, then each file and its fingerprint.
}

/// <summary>How things are with one folder that an add-on can go into.</summary>
public enum There { No, Yes, Older, Foreign, Gone }

/// <summary>Puts add-ons where their program finds them, and takes out only what it has put there.</summary>
public sealed partial class AddonDestination(Home home) : IDestination
{
    [GeneratedRegex(@"^\s*id\s*=\s*""([A-Za-z_][A-Za-z0-9_]{0,80})""", RegexOptions.Multiline)] private static partial Regex Id();
    [GeneratedRegex(@"^bl_info\s*=\s*\{", RegexOptions.Multiline)] private static partial Regex Old();
    [GeneratedRegex(@"^X-KDE-Library\s*=\s*([A-Za-z0-9_]{1,80})\s*$", RegexOptions.Multiline)] private static partial Regex Library();
    [GeneratedRegex(@"[^A-Za-z0-9_]+")] private static partial Regex NotWord();
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._ -]{0,80}$")] private static partial Regex Named();
    [GeneratedRegex(@"(^|/)(\.[^/]*|__pycache__|node_modules|tests?|docs?|examples?)(/|$)", RegexOptions.IgnoreCase)] private static partial Regex Aside();
    [GeneratedRegex(@"""res://([^""]+)""")] private static partial Regex Library2();

    static string Read(string file) => File.Exists(file) && new FileInfo(file).Length < 4 << 20 ? File.ReadAllText(file) : "";

    /// <summary>
    /// Looks through a folder for an add-on and says which of its files go where. "name" is what the project is called, for
    /// one that has no folder of its own. Null if there's none for this program, or for any if "host" is null.
    /// </summary>
    public static Laid? Lay(string folder, string name, string? host)
    {
        List<string> files = [.. Files.List(folder).Select(f => f.Replace('\\', '/')).Where(f => f != ProgramFolder.Record).OrderBy(f => f.Count(c => c == '/')).ThenBy(f => f, StringComparer.Ordinal)];
        static string In(string file) => file.LastIndexOf('/') is >= 0 and int at ? file[..at] : "";
        List<(string, string)> All(string from, string to) => [.. files.Where(f => (from.Length == 0 || f.StartsWith(from + "/", StringComparison.Ordinal)) && !Aside().IsMatch(from.Length == 0 ? f : f[(from.Length + 1)..]))
            .Select(f => (f, $"{to}/{(from.Length == 0 ? f : f[(from.Length + 1)..])}"))];
        bool For(string id) => host == null || host == id;
        string word = NotWord().Replace(name.ToLowerInvariant(), "_").Trim('_');

        if (For("godot") && files.Where(f => Regex.IsMatch(f, "(^|/)addons/[^/]+/plugin\\.cfg$")).OrderByDescending(f => Akin(In(f).Split('/')[^1], name)).FirstOrDefault() is { } plugin)
        {
            string from = In(plugin), called = from.Split('/')[^1];
            return new(Host.Of("godot")!, "", All(from, $"addons/{called}"));
        }
        if (For("blender"))
        {
            const string at = "{appdata}/Blender Foundation/Blender/*/";
            if (files.Find(f => f.Split('/')[^1] == "blender_manifest.toml") is { } manifest && Id().Match(Read(Path.Combine(folder, manifest))) is { Success: true } id)
                return new(Host.Of("blender")!, at + "extensions/user_default", All(In(manifest), id.Groups[1].Value));
            foreach (string file in files.Where(f => f.EndsWith(".py", StringComparison.Ordinal)).Take(200))
                if (Old().IsMatch(Read(Path.Combine(folder, file))))
                    return new(Host.Of("blender")!, at + "scripts/addons", !file.EndsWith("__init__.py", StringComparison.Ordinal) ? [(file, file.Split('/')[^1])]
                        : All(In(file), In(file).Length == 0 ? word : NotWord().Replace(In(file).Split('/')[^1], "_")));
        }
        if (For("krita"))
            foreach (string file in files.Where(f => f.EndsWith(".desktop", StringComparison.Ordinal)).Take(20))
                if (Read(Path.Combine(folder, file)) is var text && text.Contains("Krita/PythonPlugin", StringComparison.Ordinal) && Library().Match(text) is { Success: true } library)
                {
                    string near = In(file), its = (near.Length == 0 ? "" : near + "/") + library.Groups[1].Value;
                    List<(string, string)> parts = All(its, "pykrita/" + library.Groups[1].Value);
                    if (parts.Count == 0) continue;
                    parts.Add((file, "pykrita/" + file.Split('/')[^1]));
                    parts.AddRange(files.Where(f => f.EndsWith(".action", StringComparison.Ordinal)).Select(f => (f, "actions/" + f.Split('/')[^1])).DistinctBy(f => f.Item2));
                    return new(Host.Of("krita")!, "{appdata}/krita", parts);
                }
        if (For("vscode") && files.Find(f => f.EndsWith(".vsix", StringComparison.OrdinalIgnoreCase)) is { } packed) return new(Host.Of("vscode")!, "", [(packed, packed.Split('/')[^1])]);
        if (For("aseprite"))
            foreach (string file in files.Where(f => f.Split('/')[^1] == "package.json").Take(20))
                if (Aseprite(Read(Path.Combine(folder, file))) is { } called) return new(Host.Of("aseprite")!, "{appdata}/Aseprite/extensions", All(In(file), called));
        // All others, as a plugin describes them.
        foreach (Host one in Host.All.Where(h => h is { With.Length: > 0, Called: not null } && For(h.Id)))
            foreach (string file in files.Where(f => f.Split('/')[^1] == one.With).Take(20))
            {
                string its;
                try { its = Regex.Match(Read(Path.Combine(folder, file)), one.Called!, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)) is { Success: true } m ? m.Groups.Cast<Group>().Skip(1).FirstOrDefault(g => g.Success)?.Value ?? "" : ""; }
                catch (RegexMatchTimeoutException) { continue; }
                if (!Named().IsMatch(its) || its.EndsWith('.')) continue;
                List<(string, string)> parts = All(In(file), one.Mark == null ? its : $"{one.Place}/{its}");
                if (one.Files.Count > 0) parts = [.. parts.Where(p => Path.GetDirectoryName(p.Item1)!.Replace('\\', '/') == In(file) && one.Files.Contains(Path.GetFileName(p.Item1), StringComparer.OrdinalIgnoreCase))];
                if (one.Files.Count > 0 && !parts.Exists(p => Path.GetFileName(p.Item1).Equals(one.Files[0], StringComparison.OrdinalIgnoreCase))) continue; // The first one is what it can't be without.
                return new(one, one.Mark == null ? one.Place : "", parts);
            }
        return null;
    }

    /// <summary>The name of an Aseprite extension, or null if a package.json is one of something else.</summary>
    static string? Aseprite(string text)
    {
        try
        {
            using JsonDocument all = JsonDocument.Parse(text);
            if (all.RootElement.ValueKind != JsonValueKind.Object || !all.RootElement.TryGetProperty("contributes", out JsonElement gives) || gives.ValueKind != JsonValueKind.Object || all.RootElement.TryGetProperty("engines", out _)) return null;
            return gives.EnumerateObject().Any(g => g.Name is "scripts" or "themes" or "palettes" or "languages" or "ditheringMatrices" or "keys") && all.RootElement.TryGetProperty("name", out JsonElement name) && name.GetString() is { Length: > 0 and < 80 } called
                && Regex.IsMatch(called, @"^[A-Za-z0-9][A-Za-z0-9 ._-]*$") && !called.EndsWith('.') ? called : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>How much two names have to do with each other: "dialogue_manager" is a part of "godot_dialogue_manager".</summary>
    public static int Akin(string a, string b)
    {
        (a, b) = (NotWord().Replace(a.ToLowerInvariant(), "").Replace("_", ""), NotWord().Replace(b.ToLowerInvariant(), "").Replace("_", ""));
        return a.Length == 0 || b.Length == 0 ? 0 : a == b ? 100 : a.Length > 2 && b.Contains(a, StringComparison.Ordinal) || b.Length > 2 && a.Contains(b, StringComparison.Ordinal) ? 60 : 0;
    }

    /// <summary>Leaves only the add-on in a folder, in the form that its program wants. Throws if a part is missing that has to be built first.</summary>
    public static Laid Arrange(string folder, string name, string? host)
    {
        Laid laid = Lay(folder, name, host) ?? throw new BuildProblem(Lang.Addons.None(Host.Of(host)?.Name));
        // A Godot add-on in C++ says in a small file which libraries it needs. In its source they aren't there.
        foreach ((string from, _) in laid.Files.Where(f => f.From.EndsWith(".gdextension", StringComparison.Ordinal)))
            if (Library2().Matches(Read(Path.Combine(folder, from))).Select(m => m.Groups[1].Value).Where(l => l.Contains("windows", StringComparison.OrdinalIgnoreCase) || l.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) is var libraries
                && libraries.Any() && !libraries.Any(l => laid.Files.Any(f => f.To == l))) throw new BuildProblem(Lang.Addons.NeedsBuilding);
        string other = folder + ".laid";
        Files.Delete(other);
        foreach ((string from, string to) in laid.Files)
        {
            string at = Path.GetFullPath(Path.Combine(other, to));
            if (!Files.Inside(other, at)) throw new Problem(Lang.Recipe.PutsOutside);
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            File.Copy(Path.Combine(folder, from), at, true); // One can go to two places.
        }
        Files.Delete(folder);
        Files.Retry(() => Directory.Move(other, folder));
        return laid;
    }

    // ---- Where it goes ----

    /// <summary>Which program the add-on that's installed is for, and the folder of that one it goes into, as a pattern.</summary>
    static (Host Host, string Place)? For(Entry entry) => entry.Installed?.For?.Split(' ', 2) is [var id, .. var rest] && Host.Of(id) is { } host ? (host, rest.FirstOrDefault() ?? "") : null;

    public static Host? HostOf(Entry entry) => For(entry)?.Host;

    /// <summary>The folders on this PC that it can go into, and whose they are. The newest version of a program comes first.</summary>
    public static List<(string Name, string Folder)> Found(Entry entry, IEnumerable<Entry> library)
    {
        if (For(entry)?.Host.Id == VsCode.Id) return VsCode.Here();
        if (For(entry) is not { Place.Length: > 0 } target) return [];
        List<(string Name, string Folder)> all = [];
        void Look(string name, string appdata)
        {
            string[] parts = target.Place.Replace("{appdata}/", "").Split('/');
            int each = Array.IndexOf(parts, "*");
            if (each < 0) { if (Directory.Exists(Path.Combine(appdata, parts[0]))) all.Add((name, Path.Combine([appdata, .. parts]))); return; }
            string top = Path.Combine([appdata, .. parts[..each]]);
            if (!Directory.Exists(top)) return;
            foreach (string version in Directory.GetDirectories(top).Select(d => Path.GetFileName(d)).Where(v => Regex.IsMatch(v, @"^\d+(\.\d+)*$")).OrderByDescending(v => v, Comparer<string>.Create((a, b) => SourceBK.Versions.Compare(a, b))))
                if (!target.Place.Contains("/extensions/") || SourceBK.Versions.Compare(version, "4.2") >= 0) all.Add(($"{name} {version}", Path.Combine([top, version, .. parts[(each + 1)..]])));
        }
        Look(target.Host.Name, Backups.Homes.FirstOrDefault(h => h.Name == "{appdata}").Folder ?? "");
        // One that SourceBK manages can have its settings somewhere else: next to itself, or in its own folder while it's locked in.
        foreach (Entry one in library.Where(e => e.Kind == Kinds.App && e.Exe != null && Path.GetFileName(e.Exe).Equals(target.Host.Program, StringComparison.OrdinalIgnoreCase)))
        {
            if (one.Choices.Own?.Set?.ContainsKey("APPDATA") == true) Look(Lang.Addons.Apart(one.Recipe.Name), Apart.At(one));
            if (one.Choices.Locked != null) Look(Lang.Addons.LockedIn(one.Recipe.Name), Path.Combine(Locking.Home(one.Folder), OperatingSystem.IsWindows() ? Path.Combine("AppData", "Roaming") : ".config"));
        }
        return [.. all.DistinctBy(a => a.Folder, Files.Names)];
    }

    /// <summary>Those that it goes into: what the user picked, or else the newest version of its program.</summary>
    static List<string> Wanted(Entry entry, IEnumerable<Entry> library) => entry.Choices.Places ?? [.. Found(entry, library).Take(1).Select(f => f.Folder)];

    static string Note(Entry entry) => Path.Combine(entry.Folder.Root, "put.json");
    static Put Noted(Entry entry) => File.Exists(Note(entry)) ? Json.Read(File.ReadAllText(Note(entry)), Json.Default.Put) : new();

    /// <summary>The library's pages have programs without the lists of their files. Here, every one of them counts.</summary>
    static Entry Whole(Entry entry) => entry.Installed is { Brief: true } ? entry with { Installed = ProgramFolder.BuiltIn(entry.Folder.App) } : entry;

    static IEnumerable<string> Its(Entry entry) => entry.Installed is { Brief: false } built ? built.Files.Keys : [];

    /// <summary>How it is with one folder: whether the add-on is in there, and whether that's this version.</summary>
    public static There State(Entry entry, string folder)
    {
        entry = Whole(entry);
        if (For(entry)?.Host.Id == VsCode.Id) return Noted(entry).Places.GetValueOrDefault(folder) is not { } there ? There.No : !VsCode.Has(Path.Combine(entry.Folder.App, there.Keys.First())) ? There.Gone : Noted(entry).Version == entry.Installed!.Version ? There.Yes : There.Older;
        if (Noted(entry).Places.GetValueOrDefault(folder) is { } put) return !Directory.Exists(folder) || put.Keys.All(f => !File.Exists(Path.Combine(folder, f))) ? There.Gone : Its(entry).All(f => put.GetValueOrDefault(f) == entry.Installed!.Files[f]) ? There.Yes : There.Older;
        return Its(entry).Any(f => File.Exists(Path.Combine(folder, f))) ? There.Foreign : There.No;
    }

    /// <summary>Every folder it's in.</summary>
    public static List<string> In(Entry entry) => [.. Noted(entry).Places.Keys];

    public bool Handles(Entry entry) => entry.Kind == Kinds.AddOn && entry.Installed?.For != null;
    public bool Placed(Entry entry) => File.Exists(Note(entry));
    public IEnumerable<Trace> Traces(Entry entry) => In(entry).Select(p => new Trace(Trace.AddOn, p));
    public void Refresh() { }

    public void Place(Entry entry, Settings settings)
    {
        List<string> wanted = Wanted(entry, new Library(home).Programs());
        foreach (string gone in In(entry).Where(p => !wanted.Contains(p, Files.Names))) Take(entry, gone);
        foreach (string folder in wanted)
            try { Give(entry, folder, false); }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { } // Its page says how it is with each folder.
    }

    /// <summary>
    /// Puts it into one folder. What's there already and isn't from SourceBK stays, unless the user wants it "instead". Then
    /// that goes into the Recycle Bin, and so does a file of it that someone has changed since.
    /// </summary>
    internal static void Give(Entry entry, string folder, bool instead)
    {
        if (For(entry) is not { } target) throw new Problem(Lang.Addons.NoProgram);
        if (target.Host.Mark is { } mark && !Path.Exists(Path.Combine(folder, mark))) throw new Problem(Lang.Addons.NoProject(folder, target.Host.Name));
        entry = Whole(entry);
        Put noted = Noted(entry);
        if (target.Host.Id == VsCode.Id)
        {
            VsCode.Install(folder, Path.Combine(entry.Folder.App, entry.Installed!.Files.Keys.First(f => f.EndsWith(".vsix", StringComparison.OrdinalIgnoreCase))));
            (noted.Places[folder], noted.Version) = (new(entry.Installed.Files, StringComparer.Ordinal), entry.Installed.Version);
            Files.Write(Note(entry), Json.Text(noted));
            return;
        }
        SortedDictionary<string, string> had = noted.Places.GetValueOrDefault(folder) ?? new(StringComparer.Ordinal), now = new(StringComparer.Ordinal);
        List<string> theirs = [], files = [.. Its(entry)];
        foreach (string file in files.Union(had.Keys))
        {
            string at = Path.GetFullPath(Path.Combine(folder, file));
            if (!Files.Inside(folder, at) || !Files.Straight(folder, at)) throw new Problem(Lang.Addons.LeadsAway(file));
            if (File.Exists(at) && Files.Hash(at) is var print && print != had.GetValueOrDefault(file) && print != entry.Installed!.Files.GetValueOrDefault(file)) { if (!had.ContainsKey(file) && !instead) throw new Problem(Lang.Addons.Foreign(at)); theirs.Add(at); }
        }
        Files.Recycle(theirs);
        foreach (string file in had.Keys.Where(f => !entry.Installed!.Files.ContainsKey(f))) Drop(folder, file);
        foreach (string file in files)
        {
            string at = Path.Combine(folder, file), from = Path.Combine(entry.Folder.App, file);
            if (!File.Exists(from)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            if (!File.Exists(at) || Files.Hash(at) != entry.Installed!.Files[file]) File.Copy(from, at, true);
            now[file] = entry.Installed!.Files[file];
        }
        (noted.Places[folder], noted.Version) = (now, entry.Installed!.Version);
        Files.Write(Note(entry), Json.Text(noted));
    }

    /// <summary>Takes it out of one folder. A file that someone has changed since goes into the Recycle Bin.</summary>
    internal static void Take(Entry entry, string folder)
    {
        Put noted = Noted(entry);
        if (noted.Places.GetValueOrDefault(folder) is not { } had) return;
        if (For(entry)?.Host.Id == VsCode.Id) VsCode.Uninstall(folder, Path.Combine(entry.Folder.App, had.Keys.First()));
        else if (Directory.Exists(folder))
        {
            Files.Recycle([.. had.Where(f => Path.Combine(folder, f.Key) is var at && Files.Straight(folder, at) && File.Exists(at) && Files.Hash(at) != f.Value).Select(f => Path.Combine(folder, f.Key))]);
            foreach (string file in had.Keys) Drop(folder, file);
        }
        noted.Places.Remove(folder);
        if (noted.Places.Count > 0) Files.Write(Note(entry), Json.Text(noted)); else File.Delete(Note(entry));
    }

    /// <summary>One file, and the folders that were only there for it.</summary>
    static void Drop(string folder, string file)
    {
        string at = Path.GetFullPath(Path.Combine(folder, file));
        if (!Files.Inside(folder, at) || !Files.Straight(folder, at)) return;
        if (File.Exists(at)) File.Delete(at);
        for (string? dir = Path.GetDirectoryName(at); dir != null && dir.Length > folder.Length && Directory.Exists(dir); dir = Path.GetDirectoryName(dir))
        {
            // Python leaves its own compiled copies there.
            if (Path.Combine(dir, "__pycache__") is var cache && Directory.Exists(cache) && !Directory.GetFiles(dir, "*.py").Any()) Files.Delete(cache);
            if (Directory.EnumerateFileSystemEntries(dir).Any()) break;
            Directory.Delete(dir);
        }
    }

    public void Remove(Entry entry) { foreach (string folder in In(entry)) Take(entry, folder); }
}

public sealed partial class Library
{
    /// <summary>Every folder that an add-on is in or can go into, whose it is, and how it is with it.</summary>
    public List<(string Name, string Folder, There State)> Places(Entry entry)
    {
        entry = Now(entry);
        List<(string Name, string Folder)> found = AddonDestination.Found(entry, Programs());
        found.AddRange(AddonDestination.In(entry).Concat(entry.Choices.Places ?? []).Distinct(Files.Names).Where(p => !found.Exists(f => Files.Names.Equals(f.Folder, p))).Select(p => (Path.GetFileName(Path.TrimEndingDirectorySeparator(p)), p)));
        return [.. found.Select(f => (f.Name, f.Folder, AddonDestination.State(entry, f.Folder)))];
    }

    /// <summary>Puts an add-on into one more folder, or takes it out of one. "instead" also if there's one that isn't from SourceBK. Updates go to the same folders from then on.</summary>
    public Entry Into(Entry entry, string folder, bool on, bool instead = false)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (entry.Kind != Kinds.AddOn || entry.Installed == null || AddonDestination.HostOf(entry) is not { } host) throw new Problem(Lang.Addons.NoProgram);
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (on && host.Mark == null && host.Id != "vscode") Directory.CreateDirectory(folder);
        List<Trace> before = Traces(entry);
        List<string> now = [.. AddonDestination.In(entry).Where(p => !Files.Names.Equals(p, folder))];
        if (on) AddonDestination.Give(entry, folder, instead); else AddonDestination.Take(entry, folder);
        entry = Change(entry, c => c with { Places = on ? [.. now, folder] : now });
        Remember(entry, before, Traces(entry));
        Interlocked.Increment(ref changes);
        return entry;
    }
}

/// <summary>VS Code keeps a list of its extensions, so it has to put them in and take them out itself. "Place" is its own command for that.</summary>
static partial class VsCode
{
    public const string Id = "vscode";
    internal static Func<string, string[], (int Code, string Said)> Run { get; set; } = Start;

    public static List<(string Name, string Folder)> Here()
    {
        if (!OperatingSystem.IsWindows()) return [];
        string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"), all = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return [.. new[] { ("VS Code", "Microsoft VS Code", "code.cmd"), ("VS Code Insiders", "Microsoft VS Code Insiders", "code-insiders.cmd"), ("VSCodium", "VSCodium", "codium.cmd") }
            .SelectMany(k => new[] { own, all }.Select(r => (k.Item1, Path.Combine(r, k.Item2, "bin", k.Item3)))).Where(p => File.Exists(p.Item2)).DistinctBy(p => p.Item1)];
    }

    /// <summary>"publisher.name", as VS Code calls it. Null if the file isn't an extension.</summary>
    public static string? Name(string package)
    {
        try
        {
            using System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.OpenRead(package);
            if (zip.GetEntry("extension/package.json") is not { Length: < 4 << 20 } about) return null;
            using StreamReader read = new(about.Open());
            using JsonDocument all = JsonDocument.Parse(read.ReadToEnd());
            string name = $"{all.RootElement.GetProperty("publisher").GetString()}.{all.RootElement.GetProperty("name").GetString()}";
            return Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9_-]*\.[A-Za-z0-9][A-Za-z0-9._-]*$") ? name.ToLowerInvariant() : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    /// <summary>True if it's still there. Each one has a folder that's called like it, with its version.</summary>
    public static bool Has(string package) => Name(package) is not { } name || Directory.Exists(Folder) && Directory.GetDirectories(Folder, name + "-*").Length > 0;
    internal static string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vscode", "extensions");

    public static void Install(string command, string package)
    {
        if (Name(package) == null) throw new Problem(Lang.Addons.NotForCode);
        (int code, string said) = Run(command, ["--install-extension", package, "--force"]);
        if (code != 0) throw new Problem(Lang.Addons.CodeSaid(said));
    }

    public static void Uninstall(string command, string package)
    {
        if (File.Exists(command) && Name(package) is { } name) Run(command, ["--uninstall-extension", name]); // If it isn't there anymore, there's nothing to do.
    }

    static (int, string) Start(string command, string[] words)
    {
        ProcessStartInfo info = new(command) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (string word in words) info.ArgumentList.Add(word);
        try
        {
            using Process process = Process.Start(info)!;
            Task<string> bad = process.StandardError.ReadToEndAsync(), good = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(120_000)) { process.Kill(true); return (1, ""); }
            return (process.ExitCode, (bad.Result + good.Result).Trim());
        }
        catch (System.ComponentModel.Win32Exception ex) { return (1, ex.Message); }
    }
}
