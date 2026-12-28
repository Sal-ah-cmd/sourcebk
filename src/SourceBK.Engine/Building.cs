using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Where a build runs. This PC for now; containers and GitHub plug in here.</summary>
public interface IBuildPlace
{
    string Name { get; }

    /// <summary>Runs one step inside the limits of this place and returns its exit code.</summary>
    int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel);

    /// <summary>Gets a program's folders ready before anything is put into them. Dispose the result once the build is over.</summary>
    IDisposable Enter(ProgramFolder program);

    /// <summary>Lets a finished program see what programs need to start, and a build doesn't. Until the result is disposed.</summary>
    IDisposable Try(ProgramFolder program);

    /// <summary>The path that a file of this program has from inside this place.</summary>
    string Seen(ProgramFolder program, string path);

    void Forget(ProgramFolder program);
}

/// <summary>Everything a step needs to know, whichever place it runs in.</summary>
public sealed record BuildRoom(ProgramFolder Program, Dictionary<string, string> Values, HashSet<string> Lists, Dictionary<string, string> Env, List<string> Path, List<string> Readable)
{
    /// <summary>Names of tools that are scripts, and what to start for them.</summary>
    public Dictionary<string, string> Commands { get; init; } = [];
}

/// <summary>Builds on this computer, locked into the program's own work folder.</summary>
public sealed class LocalBuild : IBuildPlace
{
    public string Name => OperatingSystem.IsWindows() ? "AppContainer" : "bubblewrap";

    static string Cage(ProgramFolder program) => $"SourceBK.{program.Id}";

    Drives? drives;

    public IDisposable Enter(ProgramFolder program)
    {
        Directory.CreateDirectory(program.Work);
        string home = Path.GetFullPath(Path.Combine(program.Root, "..", "..")), tools = Path.Combine(home, "tools");
        if (!OperatingSystem.IsWindows()) return new Drives(home);
        // First of all, while the folder is empty: everything that lands in it later inherits this.
        WindowsProcess.Allow(Cage(program), program.Work, true);
        Profile.Furnish(program.Temp);
        return drives = new(home, Directory.Exists(tools) ? [program.Work, tools] : [program.Work]);
    }

    public IDisposable Try(ProgramFolder program) => Profile.Glimpse(Cage(program));

    public string Seen(ProgramFolder program, string path) => drives?.Seen(path) ?? path;

    public void Forget(ProgramFolder program)
    {
        if (OperatingSystem.IsWindows()) WindowsProcess.Forget(Cage(program));
    }

    public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
    {
        List<string> words = Runner.Fill(step.Command, room.Values, room.Lists);
        if (words.Count == 0) throw new Problem("The recipe has an empty step.");
        if (room.Commands.TryGetValue(words[0], out string? means)) words = [.. Runner.Fill(means, room.Values, room.Lists), .. words[1..]]; // "npm" is a script that Node.js runs.
        string source = Path.GetFullPath(Path.Combine(Seen(room.Program, room.Program.Source), Runner.Fill(step.Folder, room.Values))), exe = words[0];
        if (!Files.Inside(Seen(room.Program, room.Program.Work), source)) throw new Problem("The recipe has a step that runs outside the program's own folder.");
        if (!Directory.Exists(source)) throw new BuildProblem($"The build needs the folder {step.Folder}, which isn't there.");
        if (exe.Contains('/') || exe.Contains('\\'))
        {
            exe = Path.GetFullPath(Path.Combine(source, exe));
            if (!File.Exists(exe)) exe = Runner.Find(Path.GetFileName(exe), [Path.GetDirectoryName(exe)!]) ?? throw new BuildProblem($"The build needs {words[0]}, which isn't there.");
            if (!Files.Inside(Seen(room.Program, room.Program.Work), exe) && !room.Path.Concat(room.Readable).Any(p => Files.Inside(p, exe))) throw new Problem($"The recipe starts {exe}, which isn't part of the build.");
        }
        else exe = Runner.Find(exe, room.Path) ?? throw new Problem($"The build needs {words[0]}, which none of its tools include.");
        if (OperatingSystem.IsWindows() && Path.GetFileNameWithoutExtension(exe).Equals("cmake", StringComparison.OrdinalIgnoreCase)) words.InsertRange(1, CagedCMake(words));
        line($"> {string.Join(' ', words.Select(w => w.Contains(' ') ? $"\"{w}\"" : w))}");
        return Runner.Run(new(exe, words[1..], source, room.Env)
        {
            Background = true, Patience = TimeSpan.FromMinutes(internet ? 10 : 30), Cage = new(Cage(room.Program), internet, [room.Program.Work], room.Readable),
        }, line, cancel);
    }

    /// <summary>
    /// Microsoft's compiler writes a shared debug file through a helper program that it can't reach from inside a cage.
    /// So CMake is told to put debug details, where a project wants them, into each compiled piece instead. The last one
    /// is a helper of CMake's own, for resource files, that it can't find from in there and doesn't need for a clean build.
    /// </summary>
    public static string[] CagedCMake(IReadOnlyList<string> words) =>
        words.Skip(1).Any(w => w is "--build" or "--install" or "--open" or "--workflow" or "--version" or "-E" or "-P") ? [] :
            ["-DCMAKE_TRY_COMPILE_CONFIGURATION=Release", "-DCMAKE_POLICY_DEFAULT_CMP0141=NEW", "-DCMAKE_MSVC_DEBUG_INFORMATION_FORMAT=$<$<CONFIG:Debug,RelWithDebInfo>:Embedded>", "-DCMAKE_NINJA_CMCLDEPS_RC=0"];
}

/// <summary>Turns a recipe into a checked program in the "new" folder. Knows no program, no tool and no build system.</summary>
public sealed partial class Builder(Toolbox tools, IReadOnlyList<ISource> sources, IBuildPlace place, string system)
{
    [GeneratedRegex(@"^\[\s*(\d+)/(\d+)\]|^\[\s*(\d+)%\s*\]")] private static partial Regex Count();
    [GeneratedRegex(@"^[\w.-]{1,80}$")] private static partial Regex Plain();

    public ISource SourceOf(Recipe recipe) => sources.FirstOrDefault(s => s.Handles(recipe.Source)) ?? throw new Problem("SourceBK can't read this kind of link yet.");

    public Built Build(ProgramFolder program, Recipe recipe, string release, IReadOnlyDictionary<string, bool> picked, string processor, Action<Progress> say, Action<string> log, CancellationToken cancel, Func<IReadOnlyList<string>, Recipe>? work = null)
    {
        DateTimeOffset began = DateTimeOffset.Now;
        BuildEntry entry = recipe.For(system) ?? throw new Problem($"{recipe.Name}'s recipe can't be built on this computer yet.");
        string name = $"{recipe.Name} {Versions.Pretty(release)}";
        log($"SourceBK building {name} for {system}, {began:yyyy-MM-dd HH:mm}");
        Room(program);
        using IDisposable inside = place.Enter(program);

        // Tools first: if one can't be had, that's better known before a long download. Without a recipe, only the source knows them.
        List<ReadyTool> ready = work == null ? Prepare(entry, say, cancel) : [];
        ISource source = SourceOf(recipe);
        string commit = source.Fetch(recipe.Source, release, program.Source, program.Given, say, log, cancel);
        log($"Source is {(commit.Contains(':') ? commit : $"commit {commit}")}");
        Files.Write(CommitFile(program), commit);
        IReadOnlyList<string> came = work != null || entry.Start == null ? source.Tracked(program.Source) : [];
        if (work != null)
        {
            say(new($"Working out how to build {name}"));
            recipe = work(came);
            entry = recipe.For(system)!;
            foreach (Step step in entry.Get.Concat(entry.Steps)) log($"Worked out: {step}");
            ready = Prepare(entry, say, cancel);
        }
        foreach (ReadyTool tool in ready) log($"Using {tool.Key} {tool.Version}{(tool.Root != null && tool.Key != "msvc" ? "" : " from this PC")}");
        foreach ((string file, string text) in entry.Write ?? [])
        {
            bool instead = file.StartsWith("instead: ", StringComparison.Ordinal);
            string needed = instead ? file[9..] : file, at = Path.Combine(program.Source, needed);
            if (File.Exists(at) && !instead || !Files.Straight(program.Source, at)) continue;
            log(File.Exists(at) ? $"Using another {needed}, because the project's own has nothing for Windows" : $"Adding {needed}, which the project doesn't have");
            Files.Write(at, text);
        }

        Dictionary<string, bool> options = recipe.Options.ToDictionary(o => o.Key, o => picked.GetValueOrDefault(o.Key, o.Value.Default));
        BuildRoom room = Furnish(program, recipe, entry, ready, release, options, processor);
        GetFiles(program, entry, room, say, log, cancel);

        // Files that only a build may write start empty. Compiled leftovers stay, as long as they were made the same way.
        string stamp = string.Join('\n', [recipe.For(system)!.Steps.Aggregate("", (all, s) => all + s.Run), string.Join(',', options), .. ready.Where(t => t.Key != "git-answers").Select(t => $"{t.Key} {t.Version}"), place.Seen(program, program.Build)]);
        string stampFile = Path.Combine(program.Work, "stamp.txt");
        bool reuse = File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp && Directory.Exists(program.Build);
        bool mended = false;
        for (int attempt = reuse ? 1 : 2; ; attempt++)
        {
            if (attempt == 2 && !mended)
            {
                Empty(program.Build);
                Files.Write(stampFile, stamp);
            }
            Empty(program.Out);
            HashSet<string> lost = [];
            Reason reason = new();
            string? stopped = Steps(entry, room, name, say, line => { log(line); reason.Hear(line); if (!mended) Msys2.Lost(line, lost); }, cancel);
            if (stopped == null) break;
            if (!mended && tools.Mend(ready, lost, say, log, cancel)) { mended = true; attempt--; continue; }
            if (attempt == 2) throw new BuildProblem($"{name} didn't build. It stopped at: {Short(stopped)}{(reason.Text.Length > 0 ? $"\nIt says: {reason.Text}" : "")}{Lacking(program.Source, recipe.Source)}");
            log("Building on top of the last version failed. Starting clean.");
        }

        say(new($"Collecting {name}"));
        Files.Delete(program.Fresh);
        string? start = Collect(program, recipe, entry, room, options, ready, came, log);
        Test(program, recipe, entry, room, name, say, log, cancel);
        Scan(program.Fresh, name, say, log, cancel);

        Built built = new()
        {
            Name = recipe.Name, Version = release, Commit = commit, System = system, Recipe = Print(recipe), Sandbox = place.Name, Start = start, Date = began,
            Seconds = (int)(DateTimeOffset.Now - began).TotalSeconds, Options = options, Tools = ready.Where(t => t.Key != "git-answers").ToDictionary(t => t.Key, t => t.Version), Files = Files.Fingerprints(program.Fresh),
        };
        Files.Write(Path.Combine(program.Fresh, ProgramFolder.Record), Json.Text(built)); // Last: a folder without it counts as unfinished.
        log($"Finished in {built.Seconds} seconds");
        return built;
    }

    /// <summary>
    /// Many projects keep parts of themselves in other projects. Git gets those, but the zips GitHub makes leave them out, and
    /// so does a folder where nobody asked Git for them. That's the usual reason why such a build fails, so it's worth saying.
    /// </summary>
    static string Lacking(string folder, string source)
    {
        string list = Path.Combine(folder, ".gitmodules");
        if (!File.Exists(list)) return "";
        string? part = Regex.Matches(File.ReadAllText(list), @"^\s*path\s*=\s*(\S+)\s*$", RegexOptions.Multiline).Select(m => m.Groups[1].Value)
            .FirstOrDefault(p => Files.Inside(folder, Path.Combine(folder, p)) && (!Directory.Exists(Path.Combine(folder, p)) || !Directory.EnumerateFileSystemEntries(Path.Combine(folder, p)).Any()));
        return part == null ? "" : $"\nParts of the project are missing, such as {part}. {(Address.Folder(source) ? "In the folder, \"git submodule update --init --recursive\" gets them." : "Zips often leave them out. A link to the project itself gets them.")}";
    }

    static string CommitFile(ProgramFolder program) => Path.Combine(program.Work, "commit.txt");

    /// <summary>A recipe's tools, and on Windows the stand-in for git that every caged build gets.</summary>
    List<ReadyTool> Prepare(BuildEntry entry, Action<Progress> say, CancellationToken cancel) =>
        tools.Prepare(OperatingSystem.IsWindows() ? new Dictionary<string, string>(entry.Tools) { ["git-answers"] = "any" } : entry.Tools, say, cancel);

    /// <summary>Runs one command the way a step of the last build ran. For finding out why a step fails.</summary>
    public int Inside(ProgramFolder program, Recipe recipe, string release, IReadOnlyDictionary<string, bool> picked, string command, Action<string> log, CancellationToken cancel)
    {
        BuildEntry entry = recipe.For(system) ?? throw new Problem($"{recipe.Name}'s recipe can't be built on this computer yet.");
        using IDisposable inside = place.Enter(program), trying = place.Try(program);
        Dictionary<string, bool> options = recipe.Options.ToDictionary(o => o.Key, o => picked.GetValueOrDefault(o.Key, o.Value.Default));
        return place.Run(Furnish(program, recipe, entry, Prepare(entry, _ => { }, cancel), release, options, "full"), new(command), false, log, cancel);
    }

    /// <summary>A recipe's fingerprint: tells whether its steps are the ones the user has seen.</summary>
    public static string Print(Recipe recipe) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Json.Text(recipe))))[..16];

    static void Room(ProgramFolder program)
    {
        const long need = 2L << 30;
        string full = Path.GetFullPath(program.Root);
        if (!Directory.Exists(program.Build) && new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(full)! : full).AvailableFreeSpace < need)
            throw new Problem("Building needs at least 2 GB of free space on this drive.");
    }

    static void Empty(string folder)
    {
        Files.Delete(folder);
        Directory.CreateDirectory(folder);
    }

    BuildRoom Furnish(ProgramFolder program, Recipe recipe, BuildEntry entry, List<ReadyTool> ready, string release, Dictionary<string, bool> options, string processor)
    {
        string data = Path.Combine(program.Temp, "data");
        foreach (string folder in new[] { program.Build, program.Out, program.Downloads, program.Sample, program.Temp, data }) Directory.CreateDirectory(folder);
        // CMake and others read a backslash as the start of a special character. Windows takes forward slashes just as well.
        string Slash(string path) => place.Seen(program, path).Replace('\\', '/');
        Dictionary<string, string> values = new()
        {
            ["source"] = Slash(program.Source), ["build"] = Slash(program.Build), ["out"] = Slash(program.Out), ["files"] = Slash(program.Downloads), ["sample"] = Slash(program.Sample),
            ["temp"] = Slash(program.Temp), ["version"] = Versions.Number(release), ["jobs"] = Jobs(Environment.ProcessorCount, processor).ToString(),
        };
        Dictionary<string, string> env = Surroundings.Clean();
        // For the stand-in for git. A zip or a folder isn't in Git, and then it says so. Without a tag, git names a commit by its start.
        if (File.Exists(CommitFile(program)) && File.ReadAllText(CommitFile(program)) is var commit && !commit.Contains(':'))
            (env["SOURCEBK_TAG"], env["SOURCEBK_COMMIT"]) = (Versions.IsCode(release) ? commit[..Math.Min(7, commit.Length)] : release, commit);
        List<string> path = [], readable = [];
        Dictionary<string, string> commands = [];
        foreach (ReadyTool tool in ready)
        {
            // A tool's own folder also has another name in there.
            string Swap(string text) => tool.Root == null ? text : text.Replace(tool.Root.Replace('\\', '/'), Slash(tool.Root)).Replace(tool.Root, place.Seen(program, tool.Root));
            foreach ((string name, string means) in tool.Commands) commands[name] = Swap(means);
            if (tool.Exe != null) values.TryAdd(tool.Key, Slash(tool.Exe));
            foreach ((string key, string value) in tool.Env)
                if (key.Equals("PATH", StringComparison.OrdinalIgnoreCase)) path.AddRange(value.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(d => place.Seen(program, d)));
                else env[key] = Swap(value);
            if (tool.Folder.Length > 0) path.Insert(0, place.Seen(program, tool.Folder));
            if (tool.Root != null) readable.AddRange(new[] { tool.Root, place.Seen(program, tool.Root) }.Distinct());
            foreach ((string link, string target) in tool.Links)
            {
                // Some tools insist on finding things in the user's profile. Inside the sandbox that's a folder of its own.
                string at = Path.GetFullPath(link.Replace("{data}", data).Replace("{godot-folder}", OperatingSystem.IsWindows() ? "Godot" : "godot"));
                if (!Files.Inside(program.Temp, at)) throw new Problem("A tool asks for a link outside the build folder.");
                Files.Delete(at);
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                Links.Create(at, target);
            }
        }
        path.AddRange(Surroundings.SystemPath.Split(Path.PathSeparator));
        env["PATH"] = string.Join(Path.PathSeparator, path.Distinct(Files.Names));
        foreach (string key in new[] { "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE" }) env[key] = place.Seen(program, program.Temp);
        foreach (string key in new[] { "APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME" }) env[key] = place.Seen(program, data);
        foreach ((string key, string file) in recipe.Read)
        {
            string at = Path.Combine(program.Source, file);
            string value = File.Exists(at) ? File.ReadAllText(at).Trim() : "";
            if (!Plain().IsMatch(value)) throw new BuildProblem($"{file} doesn't hold what the recipe expects.");
            values[key] = value;
        }
        HashSet<string> lists = [];
        foreach ((string key, Option option) in recipe.Options)
        {
            values[key] = options[key] ? option.On : option.Off;
            lists.Add(key);
        }
        foreach ((string key, string value) in entry.Set) env[key] = Runner.Fill(value, values);
        return new(program, values, lists, env, [.. path.Distinct(Files.Names)], readable) { Commands = commands };
    }

    void GetFiles(ProgramFolder program, BuildEntry entry, BuildRoom room, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        foreach ((string key, Download file) in entry.Files)
        {
            string version = room.Values.GetValueOrDefault(key, "any"), folder = Path.Combine(program.Downloads, key), mark = Path.Combine(program.Downloads, key + ".txt");
            string url = Runner.Fill(file.From, room.Values);
            string? known = file.Sha256.GetValueOrDefault(version) ?? file.Sha256.GetValueOrDefault("any");
            // A file that was checked once doesn't need the internet again.
            if (known == null && file.Sums != null && Directory.Exists(folder) && File.Exists(mark) && File.ReadAllText(mark).EndsWith(' ' + url, StringComparison.Ordinal)) continue;
            string print = known ?? (file.Sums == null ? null : Published(Runner.Fill(file.Sums, room.Values), url, cancel)) ??
                throw new BuildProblem($"This version needs {key} {version}, and the recipe doesn't know its fingerprint yet.");
            if (Directory.Exists(folder) && File.Exists(mark) && File.ReadAllText(mark) == print) continue;
            string archive = folder + ".download", title = $"Downloading {key} {(version == "any" ? "" : version)}".TrimEnd();
            say(new(title));
            try
            {
                string got = Downloads.Get(url, archive, (done, all) => say(new(title, $"{done >> 20} of {Math.Max(1, all >> 20)} MB", (int)(done * 100 / all))), cancel);
                if (got != print) throw new BuildProblem($"The download of {key} isn't the file it should be, so nothing was built.");
                log($"{key} {version} has the expected fingerprint {print[..16]}");
                Downloads.Unpack(archive, new Uri(url).AbsolutePath, folder);
                Files.Write(mark, known == null ? $"{print} {url}" : print);
            }
            finally { File.Delete(archive); }
        }
        foreach (Step step in entry.Get)
        {
            say(new("Downloading parts"));
            if (place.Run(room, step, true, log, cancel) != 0 && !step.MayFail) throw new Problem($"Downloading the project's parts failed at: {Short(step.Command)}");
        }
    }

    /// <summary>Finds a file in a list like "0123... *name.zip".</summary>
    static string? Published(string list, string url, CancellationToken cancel) =>
        System.Text.Encoding.UTF8.GetString(Downloads.Small(list, cancel)).Split('\n').Select(l => l.Split((char[])[' ', '*', '\r'], StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(l => l.Length == 2 && l[0].Length == 64 && l[1] == url.Split('/')[^1])?[0].ToLowerInvariant();

    string? Steps(BuildEntry entry, BuildRoom room, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        bool failed = false; // The step before, if it was one that may.
        for (int i = 0; i < entry.Steps.Count; i++)
        {
            if (entry.Steps[i].Otherwise && !failed) continue;
            string title = $"Building {name}", part = entry.Steps.Count == 1 ? "" : $"Step {i + 1} of {entry.Steps.Count}";
            int last = -1;
            say(new(title, part));
            int code = place.Run(room, entry.Steps[i], false, line =>
            {
                log(line);
                Match m = Count().Match(line);
                if (!m.Success) return;
                bool percent = m.Groups[3].Success;
                int step = percent ? int.Parse(m.Groups[3].Value) : int.Parse(m.Groups[1].Value), all = percent ? 100 : Math.Max(1, int.Parse(m.Groups[2].Value));
                int now = (int)(100L * step / all);
                if (now == last && step % 10 != 0) return;
                last = now;
                say(new(title, percent ? part : $"{step:N0} of {all:N0} pieces", now));
            }, cancel);
            if (code != 0 && !entry.Steps[i].MayFail) return entry.Steps[i].Command;
            failed = code != 0;
            if (failed) log("That step may fail. Going on without it.");
        }
        return null;
    }

    /// <summary>Puts together what belongs to the program, and returns what to start.</summary>
    string? Collect(ProgramFolder program, Recipe recipe, BuildEntry entry, BuildRoom room, Dictionary<string, bool> options, List<ReadyTool> ready, IReadOnlyList<string> came, Action<string> log)
    {
        // Whatever the steps put into {out} belongs to the program. "keep" adds things from elsewhere.
        if (Directory.EnumerateFileSystemEntries(program.Out).Any()) Files.Copy(program.Out, program.Fresh);
        Directory.CreateDirectory(program.Fresh);
        string? start = entry.Start ?? (recipe.Type != null ? Look(program, recipe, came, log) : null);
        foreach (string line in entry.Keep)
        {
            (string what, string name, string? part, bool optional) = Keep.Parse(line);
            if (part != null && !options.GetValueOrDefault(part)) continue;
            string from = Path.GetFullPath(Path.Combine(place.Seen(program, program.Source), Runner.Fill(what, room.Values)));
            if (!Files.Inside(place.Seen(program, program.Work), from)) throw new Problem("The recipe tries to take files from outside its own folder.");
            string to = Path.GetFullPath(Path.Combine(program.Fresh, Runner.Fill(name, room.Values)));
            if (!Files.Inside(program.Fresh, to)) throw new Problem("The recipe tries to put files outside its own folder.");
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (File.Exists(from)) File.Copy(from, to, true);
            else if (Directory.Exists(from)) Files.Copy(from, to);
            else if (optional) log($"There's no {what}. Going on without it.");
            else throw new BuildProblem($"The build finished without making {Path.GetFileName(from)}.");
        }
        start ??= Look(program, recipe, came, log);
        string exe = Path.Combine(program.Fresh, start);
        if (!File.Exists(exe)) throw new BuildProblem($"The build finished without making {start}.");
        if (!system.StartsWith("windows", StringComparison.Ordinal) || !OperatingSystem.IsWindows()) return start;
        Bring(program, exe, ready, log);
        if (Imports.Missing(exe, Environment.SystemDirectory) is { Count: > 0 } missing)
            throw new BuildProblem($"The build used something that's installed on this PC but not part of the program, so it wouldn't start: {string.Join(", ", missing)}. The recipe has to leave that out or bring it along.");
        return start;
    }

    /// <summary>Finds the program if the recipe doesn't name it: in "out", then in the build folder, then among the new files in the source.</summary>
    string Look(ProgramFolder program, Recipe recipe, IReadOnlyList<string> came, Action<string> log)
    {
        string[] names = [recipe.Name, Address.Name(recipe.Source)];
        bool windows = system.StartsWith("windows", StringComparison.Ordinal);
        if (Finder.Best(program.Fresh, Files.List(program.Fresh), names, windows) is { } there)
        {
            // An install step can sort everything into "bin" and "share", as Linux wants it. On Windows most programs look for
            // their files next to them, so if the build has it that way, that's the one to take.
            bool sorted = windows && there.StartsWith("bin/", StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.Combine(program.Fresh, "share"));
            if (!sorted || Finder.Best(program.Build, Files.List(program.Build), names, windows) is not { } other || !Finder.Furnished(program.Build, other)) { log($"The program is {there}"); return there; }
            log("The installed copy is sorted the way Linux does it. Taking the one from the build folder.");
            Empty(program.Fresh);
        }
        HashSet<string> old = new(came, Files.Names);
        foreach (string folder in new[] { program.Build, program.Source })
        {
            if (Finder.Best(folder, Files.List(folder).Where(f => folder == program.Build || !old.Contains(f.Replace('\\', '/'))), names, windows) is not { } found) continue;
            log($"The program is {found} in {(folder == program.Build ? "the build folder" : "the source folder")}");
            foreach (string item in Finder.Around(folder, found, !found.Contains('/')))
            {
                string to = Path.Combine(program.Fresh, Path.GetFileName(item));
                if (File.Exists(item)) File.Copy(item, to, true); else Files.Copy(item, to);
            }
            return Path.GetFileName(found);
        }
        throw new BuildProblem($"The steps ran without an error, but there's no finished program in the result.");
    }

    /// <summary>Puts libraries next to the program that it needs and that came from the build or from one of our own tools.</summary>
    static void Bring(ProgramFolder program, string exe, List<ReadyTool> ready, Action<string> log)
    {
        Dictionary<string, string>? built = null;
        string beside = Path.GetDirectoryName(exe)!;
        List<string> own = [.. ready.Where(t => t.Root != null).Select(t => t.Folder)];
        Queue<string> brought = [];
        void Take(string from)
        {
            string to = Path.Combine(beside, Path.GetFileName(from));
            if (File.Exists(to)) return;
            log($"Bringing {Path.GetFileName(from)} along");
            File.Copy(from, to);
            // Some libraries only look for others once they run. All that shows is a name somewhere in them.
            if (own.Any(o => Files.Inside(o, from))) brought.Enqueue(from);
        }
        while (Imports.Missing(exe, Environment.SystemDirectory) is { Count: > 0 } missing)
        {
            built ??= new[] { program.Build, program.Source }.SelectMany(f => Files.List(f).Where(n => n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Select(n => Path.Combine(f, n)))
                .Where(Imports.For64).GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            int before = missing.Count;
            foreach (string name in missing)
            {
                string? from = built.GetValueOrDefault(name) ?? own.Select(o => Path.Combine(o, name)).FirstOrDefault(File.Exists);
                if (from == null) continue;
                Take(from);
                before--;
            }
            if (before == missing.Count) break; // None of them could be found.
        }
        while (brought.TryDequeue(out string? library))
            foreach (string name in Imports.Mentioned(File.ReadAllBytes(library)))
                if (Path.Combine(Path.GetDirectoryName(library)!, name) is var near && File.Exists(near)) Take(near);
    }

    /// <summary>Has the new version do a small job before it replaces the one that works. In the sandbox, like the build.</summary>
    void Test(ProgramFolder program, Recipe recipe, BuildEntry entry, BuildRoom room, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (entry.Check is not { } check) return;
        say(new($"Testing {name}"));
        Empty(program.Sample);
        Empty(program.Out);
        Files.Copy(program.Fresh, program.Out); // The sandbox can't see "new", so it tries out a copy.
        Samples.Picture(Path.Combine(program.Sample, "picture.png"));
        int code;
        using (place.Try(program)) code = place.Run(room, new(check.Run), false, log, cancel);
        if (code != 0) log($"It ended with code {code} (0x{code:X8})");
        bool good = code == 0;
        if (good && check.Makes != null) good = new FileInfo(Path.Combine(program.Sample, check.Makes)) is { Exists: true, Length: > 0 };
        Empty(program.Out);
        if (good) return;
        Files.Delete(program.Fresh);
        throw new BuildProblem($"{name} was built but failed its test, so it wasn't installed.");
    }

    static void Scan(string folder, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (!OperatingSystem.IsWindows()) return;
        string defender = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        if (!File.Exists(defender)) { log("Windows Defender isn't here, so the program wasn't scanned."); return; }
        say(new($"Scanning {name}"));
        List<string> said = [];
        int code = Runner.Run(new(defender, ["-Scan", "-ScanType", "3", "-File", folder, "-DisableRemediation"], Path.GetTempPath(), Surroundings.Clean()), said.Add, cancel);
        if (code == 0) { log("Windows Defender found nothing."); return; }
        foreach (string line in said) log(line);
        // 2 also means that the scan couldn't run, for example because another antivirus is in charge.
        if (!said.Any(l => l.Contains("Threat", StringComparison.OrdinalIgnoreCase) && !l.Contains("no threats", StringComparison.OrdinalIgnoreCase))) { log("The scan couldn't run."); return; }
        Files.Delete(folder);
        throw new BuildProblem($"Windows Defender objects to {name}, so it wasn't installed. The log names the file.");
    }

    public static int Jobs(int processors, string use) => Math.Max(1, use switch { "light" => processors / 4, "full" => processors, _ => processors / 2 });

    static string Short(string command) => command.Length <= 90 ? command : command[..87] + "...";
}

static class Links
{
    /// <summary>A folder that points to another. On Windows a junction, which needs no administrator rights.</summary>
    public static void Create(string at, string target)
    {
        if (!OperatingSystem.IsWindows()) { Directory.CreateSymbolicLink(at, target); return; }
        // Fixed command, own paths only.
        int code = Runner.Run(new(Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/d", "/c", "mklink", "/J", at, target], Path.GetTempPath(), Surroundings.Clean()));
        if (code != 0) throw new Problem("Windows couldn't prepare a tool for the sandbox.");
    }
}

/// <summary>Small files for trying a new build out.</summary>
static class Samples
{
    public static void Picture(string file)
    {
        // An 8 by 8 picture in one color. Written by hand, so no imaging library is needed.
        byte[] rows = [.. Enumerable.Range(0, 8).SelectMany(_ => new byte[] { 0 }.Concat(Enumerable.Repeat(new byte[] { 0xEF, 0x63, 0x51 }, 8).SelectMany(p => p)))];
        using MemoryStream packed = new();
        using (System.IO.Compression.ZLibStream zip = new(packed, System.IO.Compression.CompressionLevel.Optimal, true)) zip.Write(rows);
        using FileStream png = File.Create(file);
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk("IHDR", [0, 0, 0, 8, 0, 0, 0, 8, 8, 2, 0, 0, 0]);
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);

        void Chunk(string type, byte[] data)
        {
            byte[] body = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
            png.Write(Big((uint)data.Length));
            png.Write(body);
            png.Write(Big(Crc(body)));
        }
        static byte[] Big(uint n) => [(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n];
        static uint Crc(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ crc >> 1 : crc >> 1;
            }
            return ~crc;
        }
    }
}
