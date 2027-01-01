using System.Text.Json;

namespace SourceBK;

/// <summary>A build tool, as described in tools.json.</summary>
public sealed record Tool
{
    public string Name { get; set; } = "";
    public List<ToolVersion> Versions { get; set; } = [];
    public List<string> Find { get; set; } = [];
    public string? Special { get; set; }
    public string? Winget { get; set; }
    public string? Override { get; set; }
    public string? Size { get; set; }
    public List<string>? Sites { get; set; }                  // Where it gets packages from. A build that uses it can download from there.
    public List<string>? ScriptSites { get; set; }            // And where scripts of such packages usually get things from, once the user lets them run.
    public bool Nowhere { get; set; }                        // It needs NUL, and Windows keeps that from a sandbox.
    public int Room { get; set; }                             // In MB, once it is unpacked. Only for those that the download says nothing about.
}

public sealed record ToolVersion
{
    public string Version { get; set; } = "";
    public Dictionary<string, Portable> Get { get; set; } = [];
}

/// <summary>A copy that needs no installing: it's unpacked into the shared tools folder, once for all programs.</summary>
public sealed record Portable
{
    public string From { get; set; } = "";
    public string? Sha256 { get; set; }
    public Dictionary<string, string>? Parts { get; set; }
    public int Megabytes { get; set; }
    public List<More>? More { get; set; }                     // Other downloads that belong into it.
    public string Bin { get; set; } = ".";
    public string? Exe { get; set; }
    public Dictionary<string, string>? Links { get; set; }
    public Dictionary<string, string>? Env { get; set; }      // "{folder}" is where it was unpacked.
    public List<string>? Add { get; set; }                    // Files of our own that go into its folder: "bundled:from", or "bundled:from -> to".
    public Dictionary<string, string>? Patch { get; set; }    // Texts to replace in its program, by shorter ones.
    public Dictionary<string, string>? Commands { get; set; } // Scripts it brings, and how to start them.
    public Dictionary<string, Dictionary<string, string>>? Change { get; set; } // Lines to replace in its scripts, for each file.
}

/// <summary>One more part of a tool: what's in the folder "Take" of it goes into the folder "To" of the tool.</summary>
public sealed record More
{
    public string From { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Take { get; set; } = ".";
    public string To { get; set; } = ".";
}

/// <summary>A tool that's ready to use.</summary>
public sealed record ReadyTool(string Key, string Version, string Folder)
{
    public string? Exe { get; init; }

    /// <summary>Our own copy in the shared folder, all of it. Null for something installed on the PC.</summary>
    public string? Root { get; init; }
    public Dictionary<string, string> Env { get; set; } = [];
    public Dictionary<string, string> Links { get; set; } = [];
    public Dictionary<string, string> Commands { get; set; } = [];
}

public sealed class Toolbox(Home home, string system)
{
    const string Prints = ".fingerprints.json";

    /// <summary>The tools that SourceBK brings itself.</summary>
    public static readonly Dictionary<string, Tool> Own = Load();

    /// <summary>Those, and the ones of all plugins in use.</summary>
    public static IReadOnlyDictionary<string, Tool> Catalog => Plugins.Tools;

    static Dictionary<string, Tool> Load()
    {
        using StreamReader reader = new(typeof(Toolbox).Assembly.GetManifestResourceStream("tools.json")!);
        return Json.Read(reader.ReadToEnd(), Json.Default.DictionaryStringTool);
    }

    /// <summary>
    /// What goes into the cage besides a recipe's own tools: on Windows the stand-in for git, and the way out for a build
    /// that downloads something.
    /// </summary>
    public static Dictionary<string, string> Helpers(BuildEntry build)
    {
        Dictionary<string, string> own = [];
        if (OperatingSystem.IsWindows()) own["git-answers"] = "any";
        if (build.Online && (OperatingSystem.IsWindows() || Directory.Exists(Path.Combine(Home.Shipped("bundled"), "door")))) own["door"] = "any";
        return own;
    }

    /// <summary>True for those. They don't change what's built.</summary>
    public static bool Helper(string key) => key is "git-answers" or "door";

    /// <summary>The sites that a build may download from: those of its tools, those its recipe names, and those the user has let it to.</summary>
    public static HashSet<string> Sites(BuildEntry build, Choices choices, bool scripts) =>
        new(build.Tools.Keys.Select(k => Catalog.GetValueOrDefault(k)).OfType<Tool>().SelectMany(t => (t.Sites ?? []).Concat(scripts ? t.ScriptSites ?? [] : [])).Concat(build.Sites ?? []).Concat(choices.Sites), StringComparer.OrdinalIgnoreCase);

    static Tool Named(string key) => Catalog.GetValueOrDefault(key) ?? throw new Problem(Plugins.With(p => p.Tools.ContainsKey(key)) is { } off ? Lang.Plugins.NeededFor(off.Tools[key].Name, off.About.Name) : Lang.Tools.Unknown(key));

    static (ToolVersion Version, Portable Get)? Pick(Tool tool, string wanted, string system, bool closest = false)
    {
        // "8.0^" is 8.0, or the closest newer one if that's not to be had anymore. If a project is ahead of all of them, it gets the newest.
        IEnumerable<ToolVersion> order = tool.Versions.OrderByDescending(v => v.Version, Comparer<string>.Create(SourceBK.Versions.Compare));
        if (wanted.EndsWith('^')) return Pick(tool, wanted.TrimEnd('^'), system) ?? Pick(tool, wanted.TrimEnd('^') + "+", system, true) ?? Pick(tool, "any", system);
        if (closest) order = order.Reverse();
        foreach (ToolVersion version in order)
            if (Fits(version.Version, wanted) && (version.Get.GetValueOrDefault(system) ?? version.Get.GetValueOrDefault("any")) is { } get) return (version, get);
        return null;
    }

    /// <summary>"3.20+" is that or newer, "4.8" is 4.8 and 4.8.x, "any" is anything.</summary>
    public static bool Fits(string version, string wanted) =>
        wanted is "" or "any" || (wanted.EndsWith('+') ? SourceBK.Versions.Compare(version, wanted.TrimEnd('+')) >= 0
            : version == wanted || version.StartsWith(wanted + ".", StringComparison.Ordinal));

    /// <summary>True if there's such a version of a tool. "wanted" is written as in a recipe.</summary>
    public static bool Has(string key, string wanted, string system) => Named(key) is var tool && (tool.Special != null || tool.Versions.Count == 0 || Pick(tool, wanted, system) != null);

    /// <summary>The versions of a tool, the newest first.</summary>
    public static IEnumerable<string> Versions(string key, string system) => Named(key).Versions.Where(v => v.Get.ContainsKey(system) || v.Get.ContainsKey("any")).Select(v => v.Version).OrderByDescending(v => v, Comparer<string>.Create(SourceBK.Versions.Compare));

    string Folder(string key, string version) => Path.Combine(home.Tools, $"{key}-{version}");

    /// <summary>What still has to be downloaded or installed for these tools, in words.</summary>
    public List<(string Name, string Size, bool Installer)> Needed(IReadOnlyDictionary<string, string> tools)
    {
        List<(string, string, bool)> needed = [];
        foreach ((string key, string wanted) in tools)
        {
            Tool tool = Named(key);
            if (tool.Special == "visual-studio") { if (!VisualStudio.There) needed.Add((tool.Name, tool.Size ?? "", true)); }
            else if (tool.Special == "msys2") { if (Lacking(tool, wanted).Count > 0) needed.Add((tool.Name, tool.Size ?? "", false)); }
            else if (OnPath(tool) == null && Pick(tool, wanted, system) is { } pick && !File.Exists(Path.Combine(Folder(key, pick.Version.Version), Prints)))
                needed.Add((tool.Name, $"{Math.Max(1, pick.Get.Megabytes)} MB", false));
        }
        return needed;
    }

    /// <summary>How much room those take that aren't here yet. Unpacked, they need about 2.7 times as much as their download.</summary>
    public long Room(IReadOnlyDictionary<string, string> tools)
    {
        long megabytes = 0;
        foreach ((string key, string wanted) in tools)
        {
            Tool tool = Named(key);
            if (tool.Special == "visual-studio") continue; // Windows installs those, and only it knows.
            if (tool.Special == "msys2") { if (Lacking(tool, wanted).Count > 0) megabytes += tool.Room; }
            else if (OnPath(tool) == null && Pick(tool, wanted, system) is { } pick && !File.Exists(Path.Combine(Folder(key, pick.Version.Version), Prints))) megabytes += pick.Get.Megabytes * 27 / 10;
        }
        return megabytes << 20;
    }

    string? OnPath(Tool tool)
    {
        if (tool.Find.Count == 0) return null;
        List<string> folders = [.. (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Where(d => d.Length > 0 && !Foreign(d) && !Files.Names.Equals(Path.TrimEndingDirectorySeparator(d), home.Commands))]; // What was built here is no tool of ours.
        if (OperatingSystem.IsWindows()) folders.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "cmd"));
        return tool.Find.Select(name => Runner.Find(name, folders)).FirstOrDefault(f => f != null);
    }

    // Anaconda, MSYS and friends bring their own versions of everything, which breaks builds in confusing ways.
    static bool Foreign(string dir) => new[] { "conda", "miniforge", "mingw", "msys", "cygwin", "strawberry" }.Any(n => dir.Contains(n, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets every tool ready. Downloads what's missing and checks that nothing was tampered with since.</summary>
    public List<ReadyTool> Prepare(IReadOnlyDictionary<string, string> tools, Action<Progress> say, CancellationToken cancel)
    {
        List<ReadyTool> ready = [];
        Directory.CreateDirectory(home.Tools);
        if (OperatingSystem.IsWindows()) WindowsProcess.AllowAll(home.Tools); // Sandboxed builds may read the tools, not change them. Each time, because a restored backup loses it.
        foreach ((string key, string wanted) in tools)
        {
            Tool tool = Named(key);
            if (tool.Special == "visual-studio")
            {
                ready.Add(Quick(VisualStudio.Find() ?? throw new MissingTool(tool, Lang.Tools.Several(tool.Name, tool.Size)), say));
                continue;
            }
            if (tool.Special == "msys2") { ready.Add(Packages(tool, wanted, say, cancel)); continue; }
            if (OnPath(tool) is { } found) { ready.Add(new(key, "installed", Path.GetDirectoryName(found)!) { Exe = found }); continue; }
            if (Pick(tool, wanted, system) is not { } pick)
                throw new Problem(tool.Find.Count > 0 ? Lang.Tools.NotInstalled(tool.Name) : Lang.Tools.None($"{tool.Name} {wanted}"));
            ready.Add(Unpacked(key, tool, pick.Version.Version, pick.Get, say, cancel));
        }
        return ready;
    }

    /// <summary>True if this copy is complete and nothing in it changed since it was made. Never build with one that did.</summary>
    static bool Untouched(string folder, string name, Action<Progress> say)
    {
        string prints = Path.Combine(folder, Prints);
        if (!File.Exists(prints)) return false;
        say(new(Lang.Tools.Checking(name)));
        if (new SortedDictionary<string, string>(Json.Read(File.ReadAllText(prints), Json.Default.SortedDictionaryStringString), StringComparer.Ordinal).SequenceEqual(Files.Fingerprints(folder, Prints))) return true;
        say(new(Lang.Tools.Changed(name)));
        return false;
    }

    void Seal(string temp, string folder)
    {
        Files.Write(Path.Combine(temp, Prints), Json.Text(Files.Fingerprints(temp)));
        Files.Delete(folder);
        Files.Retry(() => Directory.Move(temp, folder));
    }

    string Empty(string folder)
    {
        Files.Delete(folder + ".tmp");
        return folder + ".tmp";
    }

    /// <summary>
    /// With every file it compiles, Microsoft's compiler starts a second program that reports to Microsoft how it's used.
    /// Inside the sandbox that program can't get anywhere, but the compiler still waits for it, half a second or more each
    /// time. So builds use a copy of the compiler that doesn't have it.
    /// </summary>
    ReadyTool Quick(ReadyTool studio, Action<Progress> say)
    {
        const string name = Lang.Tools.Compiler, reporter = "vctip.exe";
        string from = Path.Combine(studio.Env["VCToolsInstallDir"], "bin", "Hostx64", "x64"), folder = Folder("msvc", studio.Env["VCToolsVersion"]);
        if (!File.Exists(Path.Combine(from, "cl.exe"))) return studio;
        if (!Untouched(folder, name, say))
        {
            say(new(Lang.Tools.Preparing(name)));
            string temp = Empty(folder);
            Files.Copy(from, temp);
            File.Delete(Path.Combine(temp, reporter));
            Seal(temp, folder);
            foreach (string older in Directory.GetDirectories(home.Tools, "msvc-*")) if (older != folder) Files.Delete(older); // From before Visual Studio was updated.
        }
        Dictionary<string, string> env = new(studio.Env, StringComparer.OrdinalIgnoreCase);
        env["PATH"] = string.Join(';', env["PATH"].Split(';').Where(d => !d.TrimEnd('\\').Equals(from, StringComparison.OrdinalIgnoreCase)));
        return studio with { Folder = folder, Root = folder, Env = env };
    }

    /// <summary>
    /// Changes one text inside a program, in our own copy of it. Node.js gives its pipes a name that Windows doesn't allow in
    /// a sandbox, and then keeps trying forever. Its makers have fixed that, but not in a version that's out yet.
    /// </summary>
    public static void Patch(string file, string find, string put)
    {
        byte[] all = File.ReadAllBytes(file), old = [.. global::System.Text.Encoding.ASCII.GetBytes(find), 0], fresh = new byte[old.Length];
        int at = all.AsSpan().IndexOf(old);
        if (put.Length > find.Length || at < 0 || all.AsSpan(at + 1).IndexOf(old) >= 0) throw new Problem(Lang.Tools.Unexpected(Path.GetFileName(file)));
        global::System.Text.Encoding.ASCII.GetBytes(put, fresh);
        fresh.CopyTo(all, at);
        File.WriteAllBytes(file, all);
    }

    /// <summary>
    /// The same for a tool that's a script. pnpm wants exactly the version of Node.js or of itself that a project names, and stops
    /// over words of the version after it, even if none of that matters for getting what the project's list says.
    /// </summary>
    static void Change(string file, Dictionary<string, string> lines)
    {
        string text = File.ReadAllText(file);
        foreach ((string find, string put) in lines)
        {
            int at = text.IndexOf(find, StringComparison.Ordinal);
            if (at < 0 || text.IndexOf(find, at + 1, StringComparison.Ordinal) >= 0) throw new Problem(Lang.Tools.Unexpected(Path.GetFileName(file)));
            text = string.Concat(text.AsSpan(0, at), put, text.AsSpan(at + find.Length));
        }
        File.WriteAllText(file, text);
    }

    ReadyTool Unpacked(string key, Tool tool, string version, Portable get, Action<Progress> say, CancellationToken cancel)
    {
        string folder = Folder(key, version), title = Lang.Tools.Getting($"{tool.Name} {version}");
        // "bundled:node/cage.js" goes next to it, and with "-> bin/x.js" after that into a folder of its own. "own:" is a file of the tool that's to be there under another name, too.
        (string From, string To, bool Own)[] add = [.. (get.Add ?? []).Select(a => (Parts: a[(a.IndexOf(':') + 1)..].Split(" -> "), Own: a.StartsWith("own:", StringComparison.Ordinal))).Select(a => (a.Parts[0], a.Parts.ElementAtOrDefault(1) ?? Path.GetFileName(a.Parts[0]), a.Own))];
        string From((string From, string To, bool Own) one, string root) => Path.Combine(one.Own ? root : Home.Shipped("bundled"), one.From);
        // One that an earlier SourceBK got can be without the files that this one adds, or have older ones.
        bool Has((string From, string To, bool Own) one) => Path.Combine(folder, one.To) is var there && File.Exists(there) && From(one, folder) is var ours && (!File.Exists(ours) || Files.Hash(ours) == Files.Hash(there));
        if (!Untouched(folder, tool.Name, say) || !add.All(Has))
        {
            say(new(title));
            string temp = Empty(folder), archive = folder + ".download";
            Progress Far(long done, long all) => new(title, Lang.Download.Far(done, all), (int)(done * 100 / Math.Max(1, all)));
            if (get.From.StartsWith("bundled:", StringComparison.Ordinal))
            {
                // Comes with SourceBK. Copied, because a sandboxed build can read the tools folder but not the app's own.
                string own = Path.Combine(Home.Shipped("bundled"), get.From["bundled:".Length..]);
                if (!Directory.Exists(own)) throw new Problem(Lang.Tools.Missing(tool.Name));
                Files.Copy(own, temp);
            }
            else if (get.Parts != null)
            {
                Directory.CreateDirectory(temp);
                Downloads.GetParts(get.From, get.Parts, temp, (done, all) => say(Far(done, all)), cancel);
            }
            else
            {
                try
                {
                    if (Downloads.Get(get.From, archive, (done, all) => say(Far(done, all)), cancel) != get.Sha256)
                        throw new Problem(Lang.Download.WrongDownload(tool.Name));
                    say(new(Lang.Tools.Unpacking(tool.Name)));
                    Downloads.Unpack(archive, new Uri(get.From).AbsolutePath, temp);
                }
                finally { File.Delete(archive); }
                foreach (More more in get.More ?? []) Join(more);
            }
            foreach (var one in add) File.Copy(From(one, temp), Path.Combine(temp, one.To), true);
            foreach ((string find, string put) in get.Patch ?? []) Patch(Path.Combine(temp, get.Bin, get.Exe!), find, put);
            foreach ((string file, Dictionary<string, string> lines) in get.Change ?? []) Change(Path.Combine(temp, file), lines);
            if (!OperatingSystem.IsWindows() && get.Exe != null) File.SetUnixFileMode(Path.Combine(temp, get.Bin, get.Exe), (UnixFileMode)0b111_101_101);
            Seal(temp, folder);

            void Join(More more)
            {
                string apart = Empty(folder + ".more");
                try
                {
                    if (Downloads.Get(more.From, archive, (done, all) => say(Far(done, all)), cancel) != more.Sha256) throw new Problem(Lang.Download.WrongDownload(tool.Name));
                    say(new(Lang.Tools.Unpacking(tool.Name)));
                    Downloads.Unpack(archive, new Uri(more.From).AbsolutePath, apart);
                    string from = Path.Combine(apart, more.Take);
                    foreach (string file in Files.List(from))
                    {
                        string to = Path.Combine(temp, more.To, file);
                        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                        File.Move(Path.Combine(from, file), to, true);
                    }
                }
                finally { File.Delete(archive); Files.Delete(apart); }
            }
        }
        string bin = Path.GetFullPath(Path.Combine(folder, get.Bin)), root = Path.GetFullPath(folder);
        Dictionary<string, string> Own(Dictionary<string, string>? texts) => texts?.ToDictionary(t => t.Key, t => t.Value.Replace("{folder}", root.Replace('\\', '/'))) ?? [];
        return new(key, version, bin)
        {
            Exe = get.Exe == null ? null : Path.Combine(bin, get.Exe), Root = root, Env = Own(get.Env), Commands = Own(get.Commands),
            Links = get.Links?.ToDictionary(l => l.Key, l => Path.GetFullPath(Path.Combine(folder, l.Value))) ?? [],
        };
    }

    // ---- MSYS2 ----

    const string Asked = "asked.txt"; // Every package a build has asked for so far.

    List<string> Lacking(Tool tool, string wanted)
    {
        string asked = Path.Combine(Folder("msys2", tool.Versions[0].Version), Asked);
        return [.. Msys2.Complete(wanted).Except(File.Exists(asked) ? File.ReadAllLines(asked) : [])];
    }

    /// <summary>
    /// A project can count on a library that came with another one when it was released, and today doesn't anymore. If a
    /// build stopped over files like that, this gets them. True if it's worth trying again.
    /// </summary>
    public bool Mend(List<ReadyTool> ready, IReadOnlyCollection<string> named, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        int at = ready.FindIndex(t => t.Key == "msys2");
        if (at < 0) return false;
        Tool tool = Named("msys2");
        string root = Path.Combine(Folder("msys2", tool.Versions[0].Version), "msys64");
        List<string> lost = [.. named.Where(f => !File.Exists(Path.Combine(root, f)))];
        if (lost.Count is 0 or > 200) return false;
        say(new(Lang.Build.FindingLibraries));
        string prints = Path.Combine(Folder("msys2", tool.Versions[0].Version), Prints);
        string[] had = [.. File.ReadAllLines(Path.Combine(Folder("msys2", tool.Versions[0].Version), Asked))];
        List<string> owners = Msys2.Owners(root, lost, cancel);
        Files.Write(prints, Json.Text(Files.Fingerprints(Folder("msys2", tool.Versions[0].Version), Prints))); // Looking them up left a few new files.
        owners = [.. owners.Except(had)];
        if (owners.Count == 0) return false;
        log($"The build asked for {string.Join(", ", lost.Select(l => Path.GetFileName(l)))}. That's in {string.Join(", ", owners.Select(Msys2.Short))}");
        string own = Path.GetFileName(ready[at].Exe!);
        ReadyTool more = Packages(tool, string.Join(' ', owners), say, cancel);
        if (Path.GetFileName(more.Exe!) == own) ready[at] = more;
        return true;
    }

    /// <summary>One copy of MSYS2 for all programs. It grows when a program needs a library that isn't in it yet.</summary>
    ReadyTool Packages(Tool tool, string wanted, Action<Progress> say, CancellationToken cancel)
    {
        ToolVersion version = tool.Versions[0];
        if (!version.Get.TryGetValue(system, out Portable? get)) throw new Problem(Lang.Tools.None(tool.Name));
        string folder = Folder("msys2", version.Version), root = Path.Combine(folder, "msys64"), title = Lang.Tools.Getting(tool.Name);
        if (!Untouched(folder, tool.Name, say))
        {
            say(new(title));
            string temp = Empty(folder), archive = folder + ".exe";
            try
            {
                if (Downloads.Get(get.From, archive, (done, all) => say(new(title, Lang.Download.Far(done, all), (int)(done * 100 / Math.Max(1, all)))), cancel) != get.Sha256)
                    throw new Problem(Lang.Download.WrongDownload(tool.Name));
                say(new(Lang.Tools.Unpacking(tool.Name)));
                Directory.CreateDirectory(temp);
                if (Runner.Run(new(archive, ["-y", $"-o{temp}"], temp, Surroundings.Clean()), null, cancel) != 0) throw new Problem(Lang.Tools.CouldntUnpack(tool.Name));
            }
            finally { File.Delete(archive); }
            Seal(temp, folder);
        }
        List<string> packages = Msys2.Complete(wanted), lacking = Lacking(tool, wanted);
        if (lacking.Count > 0)
        {
            string libraries = Lang.Tools.Libraries(tool.Name);
            say(new(libraries, string.Join(", ", lacking.Select(Msys2.Short))));
            string asked = Path.Combine(folder, Asked);
            List<string> before = File.Exists(asked) ? [.. File.ReadAllLines(asked)] : [];
            File.Delete(Path.Combine(folder, Prints)); // Without it this copy counts as broken, should this be interrupted.
            Msys2.Fill(root, lacking, line => say(new(libraries, line)), cancel);
            Files.Write(asked, string.Join('\n', before.Concat(lacking)));
            Files.Write(Path.Combine(folder, Prints), Json.Text(Files.Fingerprints(folder, Prints)));
        }
        string own = Path.GetFullPath(Path.Combine(root, Msys2.System(packages))), records = string.Join(' ', Msys2.Installed(root).Order(StringComparer.Ordinal));
        string print = Convert.ToHexStringLower(global::System.Security.Cryptography.SHA256.HashData(global::System.Text.Encoding.UTF8.GetBytes(records)))[..8];
        return new("msys2", $"{version.Version} {print}", Path.Combine(own, "bin"))
        {
            Exe = own, Root = folder, // "{msys2}" in a step is the folder with everything in it, not a program.
            Env = new() { ["MINGW_PREFIX"] = own.Replace('\\', '/'), ["CMAKE_PREFIX_PATH"] = own.Replace('\\', '/') },
        };
    }

    /// <summary>Has Windows' own package manager install a tool that can't be a portable copy. It shows its progress and asks for permission.</summary>
    public static void Install(Tool tool)
    {
        string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
        if (tool.Winget == null || !File.Exists(winget)) throw new Problem(Lang.Tools.ByHand(tool.Name));
        List<string> args = ["install", "--exact", "--id", tool.Winget, "--source", "winget", "--accept-source-agreements", "--accept-package-agreements"];
        if (tool.Override != null) args.AddRange(["--override", tool.Override]);
        using global::System.Diagnostics.Process process = global::System.Diagnostics.Process.Start(new global::System.Diagnostics.ProcessStartInfo(winget, args) { UseShellExecute = false })!;
        process.WaitForExit();
        if (tool.Special == "visual-studio" && !VisualStudio.There) throw new Problem(Lang.Tools.NotYet(tool.Name));
    }

    /// <summary>Our own copies of tools and their sizes. The folder's name is what they're known by here.</summary>
    public IEnumerable<(string Folder, string Name, string Version, long Bytes)> Installed()
    {
        if (!Directory.Exists(home.Tools)) yield break;
        foreach (string folder in Directory.GetDirectories(home.Tools).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(Path.Combine(folder, Prints))) continue;
            string own = Path.GetFileName(folder);
            // "godot-templates-4.8" also begins with "godot".
            string? key = Catalog.Keys.Where(k => own.StartsWith(k + "-", StringComparison.Ordinal)).MaxBy(k => k.Length);
            yield return (own, key == null ? own : key == "msvc" ? Lang.Tools.Compiler : Catalog[key].Name, key == null ? "" : own[(key.Length + 1)..], Files.Size(folder));
        }
    }

    /// <summary>The copies that a build would use, by their folders' names. Tools that are installed on this PC aren't among them.</summary>
    public IEnumerable<string> Uses(BuildEntry? build)
    {
        if (build == null) yield break;
        foreach (string own in Helpers(build).Keys) yield return $"{own}-{Catalog[own].Versions[0].Version}";
        foreach ((string key, string wanted) in build.Tools)
        {
            if (Catalog.GetValueOrDefault(key) is not { } tool) continue;
            if (tool.Special == "visual-studio") { if (Directory.Exists(home.Tools)) foreach (string copy in Directory.GetDirectories(home.Tools, "msvc-*")) yield return Path.GetFileName(copy); }
            else if (tool.Special == "msys2") yield return $"{key}-{tool.Versions[0].Version}";
            else if (OnPath(tool) == null && Pick(tool, wanted, system) is { } pick) yield return $"{key}-{pick.Version.Version}";
        }
    }

    /// <summary>Removes one copy. The next build that needs it downloads it again.</summary>
    internal void Remove(string folder)
    {
        if (folder != Path.GetFileName(folder) || folder is "" or "." or "..") throw new Problem(Lang.Tools.Unknown(folder));
        Files.Delete(Path.Combine(home.Tools, folder));
    }
}

/// <summary>How far something is. Percent is -1 when that can't be known.</summary>
public readonly record struct Progress(string Text, string Detail = "", int Percent = -1)
{
    /// <summary>"Step 2 of 4", if each one is timed for itself.</summary>
    public string? Step { get; init; }
}
