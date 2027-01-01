using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Where a build runs. This PC for now; containers and GitHub plug in here.</summary>
public interface IBuildPlace
{
    string Name { get; }

    /// <summary>Runs one step inside the limits of this place and returns its exit code.</summary>
    int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel);

    /// <summary>Starts a finished program for a moment, without the internet and with an empty folder for its settings. Null if this place can't.</summary>
    Tried? Start(ProgramFolder program, string exe, string settings, Action<string> line, CancellationToken cancel) => null;

    /// <summary>Gets a program's folders ready before anything is put into them. Dispose the result once the build is over.</summary>
    IDisposable Enter(ProgramFolder program);

    /// <summary>Only makes the folders ready to be filled, without anything that a build which is running at the same time would notice.</summary>
    void Ready(ProgramFolder program) => Directory.CreateDirectory(program.Work);

    /// <summary>Lets a finished program see what programs need to start, and a build doesn't. Until the result is disposed.</summary>
    IDisposable Try(ProgramFolder program);

    /// <summary>The path that a file of this program has from inside this place.</summary>
    string Seen(ProgramFolder program, string path);

    void Forget(ProgramFolder program);

    /// <summary>Keeps what's built there away from drives that Windows can't lock. Only for a place on this PC.</summary>
    DriveGuard? Guard { get => null; set { } }
}

/// <summary>Everything a step needs to know, whichever place it runs in.</summary>
public sealed record BuildRoom(ProgramFolder Program, Dictionary<string, string> Values, HashSet<string> Lists, Dictionary<string, string> Env, List<string> Path, List<string> Readable)
{
    /// <summary>Names of tools that are scripts, and what to start for them.</summary>
    public Dictionary<string, string> Commands { get; init; } = [];

    /// <summary>The sites that a step which downloads may reach, and where the way there begins. Without that, there's no lock on it.</summary>
    public IReadOnlyCollection<string> Sites { get; init; } = [];
    public string? Door { get; init; }

    /// <summary>Whether its tools have to start others while nobody wants to hear what those say. See Names.</summary>
    public bool Nowhere { get; init; }

    /// <summary>Where such steps wanted to go and weren't let.</summary>
    public SortedSet<string> Refused { get; } = new(StringComparer.Ordinal);
}

/// <summary>Builds on this computer, locked into the program's own work folder.</summary>
public sealed class LocalBuild : IBuildPlace
{
    public string Name => OperatingSystem.IsWindows() ? "AppContainer" : "bubblewrap";

    /// <summary>Windows takes up to 64 characters. A longer name is cut, with something at the end that keeps it apart from others.</summary>
    internal static string Cage(ProgramFolder program, string kind = "SourceBK.") =>
        $"{kind}{program.Id}" is { Length: <= 64 } name ? name : $"{kind}{program.Id[..(49 - kind.Length)]}.{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(program.Id)))[..12]}";

    Drives? drives;
    Names? names;

    sealed class Both(params IDisposable[] parts) : IDisposable { public void Dispose() { foreach (IDisposable part in parts) part.Dispose(); } }
    sealed class Later(Action end) : IDisposable { public void Dispose() => end(); }

    public DriveGuard? Guard { get; set; }

    public void Ready(ProgramFolder program)
    {
        Directory.CreateDirectory(program.Work);
        // What the last build left. From here on, SourceBK itself works in these folders again, without the cage.
        if (OperatingSystem.IsWindows()) Files.Unlink(program.Work);
        else foreach (string own in Parts(program)) if (Files.Linked(own)) File.Delete(own);
        if (!OperatingSystem.IsWindows()) return;
        // First of all, while the folder is empty: everything that lands in it later inherits this.
        WindowsProcess.AllowBuilds(Cage(program), program.Work);
    }

    public IDisposable Enter(ProgramFolder program)
    {
        Ready(program);
        string home = Path.GetFullPath(Path.Combine(program.Root, "..", "..")), tools = Path.Combine(home, "tools");
        if (!OperatingSystem.IsWindows()) return new Drives([home]);
        Profile.Furnish(program.Temp);
        Directory.CreateDirectory(tools); // Before there's anything in it: the first build of all needs its drive, too.
        drives = new([home, .. Library.Elsewhere(home)], program.Work, tools);
        names = null;
        return new Both(drives, new Later(() => names?.Dispose()));
    }

    public IDisposable Try(ProgramFolder program) => Profile.Glimpse(Cage(program));

    public string Seen(ProgramFolder program, string path) => drives?.Seen(path) ?? path;

    public Tried? Start(ProgramFolder program, string exe, string settings, Action<string> line, CancellationToken cancel)
    {
        // Nothing of the tools: on the user's own screen it won't have them either.
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Surroundings.SystemPath;
        foreach (string key in new[] { "TEMP", "TMP", "TMPDIR", "HOME", "USERPROFILE" }) env[key] = Seen(program, program.Temp);
        foreach (string key in new[] { "APPDATA", "LOCALAPPDATA", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME" }) env[key] = Seen(program, settings);
        exe = Seen(program, exe);
        if (!Files.Inside(Seen(program, program.Work), exe)) throw new Problem(Lang.Recipe.StepOutside);
        Guard?.Pass(cancel);
        try { return Runner.Try(new(exe, Locking.Chromium(exe) ? Locking.Browsers : [], Path.GetDirectoryName(exe)!, env) { Guard = Guard, Cage = new(Cage(program), false, [program.Work], []) { Names = names } }, Trial.Most, line, cancel); }
        catch (NoCage ex) { line(ex.Message); return new(Trial.NeverCode, []); }
        catch (Problem ex) { line(ex.Message); return null; } // It wants to be an administrator, for example.
        finally { Guard?.Check(); }
    }

    public void Forget(ProgramFolder program)
    {
        if (!OperatingSystem.IsWindows()) return;
        WindowsProcess.Forget(Cage(program));
        WindowsProcess.Forget(Locking.Cage(program));
    }

    public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
    {
        List<string> words = Runner.Fill(step.Command, room.Values, room.Lists);
        if (words.Count == 0) throw new Problem(Lang.Recipe.EmptyStep);
        if (room.Commands.TryGetValue(words[0], out string? means)) words = [.. Runner.Fill(means, room.Values, room.Lists), .. words[1..]]; // "npm" is a script that Node.js runs.
        string source = Path.GetFullPath(Path.Combine(Seen(room.Program, room.Program.Source), Runner.Fill(step.Folder, room.Values))), exe = words[0];
        if (!Files.Inside(Seen(room.Program, room.Program.Work), source)) throw new Problem(Lang.Recipe.StepOutside);
        if (!Directory.Exists(source)) throw new BuildProblem(step.Folder.Length == 0 ? Lang.Build.BuildFirst : Lang.Build.NeedsFolder(step.Folder));
        if (exe.Contains('/') || exe.Contains('\\'))
        {
            exe = Path.GetFullPath(Path.Combine(source, exe));
            if (!File.Exists(exe)) exe = Runner.Find(Path.GetFileName(exe), [Path.GetDirectoryName(exe)!]) ?? throw new BuildProblem(Lang.Build.NeedsFile(words[0]));
            if (!Files.Inside(Seen(room.Program, room.Program.Work), exe) && !room.Path.Concat(room.Readable).Any(p => Files.Inside(p, exe))) throw new Problem(Lang.Recipe.Starts(exe));
        }
        else if (Runner.Find(exe, room.Path) is { } there) exe = there;
        else if (room.Commands.TryGetValue("npm", out string? npm) && File.Exists(Path.Combine(source, "node_modules", ".bin", exe)))
        {
            // A tool that came with the project's parts. In npm's own scripts those can be called by their name alone.
            words = [.. Runner.Fill(npm, room.Values, room.Lists), "exec", "--offline", "--", .. words];
            exe = Runner.Find(words[0], room.Path) ?? words[0];
        }
        else throw new Problem(Lang.Build.NeedsTool(words[0]));
        if (OperatingSystem.IsWindows() && Path.GetFileNameWithoutExtension(exe).Equals("cmake", StringComparison.OrdinalIgnoreCase)) words.InsertRange(1, CagedCMake(words));
        line($"> {string.Join(' ', words.Select(w => w.Contains(' ') ? $"\"{w}\"" : w))}");
        IReadOnlyDictionary<string, string> env = room.Env;
        // In a cage, the command prompt can't start a program by its full path on C:, because it wants to look at C: itself.
        // CMake writes such a call for what a project does right after linking, unless it's told to leave out the path.
        if (OperatingSystem.IsWindows() && Path.GetFileNameWithoutExtension(exe).Equals("cmake", StringComparison.OrdinalIgnoreCase)) env = new Dictionary<string, string>(room.Env, StringComparer.OrdinalIgnoreCase) { ["COMSPEC"] = "cmd.exe" };
        if (OperatingSystem.IsWindows() && room.Nowhere) env = new Dictionary<string, string>(env, StringComparer.OrdinalIgnoreCase) { ["SOURCEBK_DRIVES"] = Drives.Told() };
        if (internet && room.Door == null) line(Lang.Sites.NoLimit);
        if (internet && room.Door != null) env = new Dictionary<string, string>(env, StringComparer.OrdinalIgnoreCase) { ["NO_PROXY"] = "127.0.0.1,localhost", ["NODE_USE_ENV_PROXY"] = "1" }; // Node.js only looks for a proxy if it's told to.
        Guard?.Pass(cancel);
        int code;
        using (Doorkeeper? keeper = internet && room.Door != null ? new(room.Sites, Cage(room.Program), line) : null)
        {
            code = Runner.Run(new(exe, words[1..], source, env)
            {
                Guard = Guard, Background = true, Patience = TimeSpan.FromMinutes(internet ? 10 : 30), Cage = new(Cage(room.Program), internet && keeper == null, [room.Program.Work], room.Readable) { Names = room.Nowhere ? names ??= Names.For(Cage(room.Program)) : null },
                Door = keeper == null ? null : new(Path.GetFullPath(room.Door!), keeper.Channel),
            }, line, cancel);
            room.Refused.UnionWith(keeper?.Refused ?? []);
        }
        if (code != 0) line(Lang.Build.EndedWith(code));
        if (OperatingSystem.IsWindows() && unchecked((uint)code) == 0xC0000142) throw new Problem(Lang.Build.NoScreen(Path.GetFileName(exe)));
        Guard?.Check();
        foreach (string own in Parts(room.Program)) if (Files.Linked(own)) throw new BuildProblem(Lang.Build.Swapped(Path.GetFileName(own)));
        return code;
    }

    static string[] Parts(ProgramFolder program) => [program.Source, program.Build, program.Out, program.Downloads, program.Sample, program.Temp];

    /// <summary>
    /// Microsoft's compiler writes a shared debug file through a helper program that it can't reach from inside a cage.
    /// So CMake is told to put debug details, where a project wants them, into each compiled piece instead. The last one
    /// is a helper of CMake's own, for resource files, that it can't find from in there and doesn't need for a clean build.
    /// </summary>
    public static string[] CagedCMake(IReadOnlyList<string> words) =>
        words.Skip(1).Any(w => w is "--build" or "--install" or "--open" or "--workflow" or "--version" or "-E" or "-P") ? [] :
            ["-DCMAKE_TRY_COMPILE_CONFIGURATION=Release", "-DCMAKE_POLICY_DEFAULT_CMP0141=NEW", "-DCMAKE_MSVC_DEBUG_INFORMATION_FORMAT=$<$<CONFIG:Debug,RelWithDebInfo>:Embedded>", "-DCMAKE_NINJA_CMCLDEPS_RC=0"];
}

/// <summary>What was kept of a version's source isn't whole anymore.</summary>
public sealed class Damaged() : Exception(Lang.Source.NotWhole);

/// <summary>Turns a recipe into a checked program in the "new" folder. Knows no program, no tool and no build system.</summary>
public sealed partial class Builder(Toolbox tools, IReadOnlyList<ISource> sources, IBuildPlace place, string system)
{
    [GeneratedRegex(@"^\[\s*(\d+)/(\d+)\]|^\[\s*(\d+)%\s*\]")] private static partial Regex Count();
    [GeneratedRegex(@"^[\w.-]{1,80}$")] private static partial Regex Plain();

    bool windows; // The program that was just built has shown one.

    /// <summary>How far the build got: one of the words of "Stop", which step, and its command.</summary>
    public (string Part, int Step, string? Command) At { get; private set; } = (Stop.Source, 0, null);

    public ISource SourceOf(Recipe recipe) => sources.FirstOrDefault(s => s.Handles(recipe.Source)) ?? throw new Problem(Lang.Source.UnknownLink);

    /// <summary>"here" is the commit of a version whose source is still on this PC. Then nothing has to be downloaded for it. Throws Damaged if that turns out to be of no use.</summary>
    public Built Build(ProgramFolder program, Recipe recipe, string release, Choices choices, string processor, Action<Progress> say, Action<string> log, CancellationToken cancel, Func<IReadOnlyList<string>, Recipe>? work = null, string? here = null)
    {
        At = (Stop.Source, 0, null);
        DateTimeOffset began = DateTimeOffset.Now;
        BuildEntry entry = recipe.For(system) ?? throw new Problem(Lang.Recipe.NotHere(recipe.Name));
        string name = Versions.Named(recipe.Name, release);
        log($"SourceBK building {name} for {system}, {began:yyyy-MM-dd HH:mm}");
        Room(program);
        string last = Path.Combine(program.Given, "last.txt");
        if (Fresh(program, release) && Directory.Exists(program.Work))
        {
            log("Starting clean, because this goes back to an older version");
            Files.Delete(program.Work);
        }
        using IDisposable inside = place.Enter(program);

        // Tools first: if one can't be had, that's better known before a long download. Without a recipe, only the source knows them.
        List<ReadyTool> ready = work == null ? Prepare(entry, say, cancel) : [];
        ISource source = SourceOf(recipe);
        Fixes.Clear(program);
        string? commit = here != null && source.Again(recipe.Source, here, program.Source, program.Given, say, log, cancel) ? here : null;
        if (commit == null && here != null) throw new Damaged();
        Files.Write(last, release);
        commit ??= source.Fetch(recipe.Source, release, choices.Ids.GetValueOrDefault(release), program.Source, program.Given, say, log, cancel);
        log($"Source is {(commit.Contains(':') ? commit : $"commit {commit}")}");
        Files.Write(CommitFile(program), commit);
        (List<Fix> on, List<string> brought, List<string> gone) = Mend(program, recipe, release, choices.Fixes, log, cancel);
        List<(string, string, string)> edited = [];
        string? edits = Edits.Print(program);
        if (edits != null && Edits.Apply(program, program.Source, Versions.Pretty(release), (mine, before, theirs) => Merge(mine, before, theirs, Versions.Pretty(release), say, cancel), log, out edited) is { Count: > 0 } stuck)
            throw new Unanswered(new() { Release = release, Edits = stuck }, Lang.Edits.DontFit(Versions.Pretty(release), stuck));
        IReadOnlyList<string> came = work != null || entry.Start == null ? [.. source.Tracked(program.Source, program.Given).Except(gone).Concat(brought).Distinct()] : [];
        if (work != null)
        {
            say(new(Lang.Build.WorkingOut(name)));
            recipe = work(came);
            entry = recipe.For(system)!;
            foreach (Step step in entry.Get.Concat(entry.Steps)) log($"Worked out: {step}");
            ready = Prepare(entry, say, cancel);
        }
        if (VisualStudio.Took.TotalSeconds > 3 && ready.Exists(t => t.Key == "msvc")) log($"Visual Studio took {VisualStudio.Took.TotalSeconds:0} seconds to say where its compiler is");
        foreach (ReadyTool tool in ready) log($"Using {tool.Key} {tool.Version}{(tool.Root != null && tool.Key != "msvc" ? "" : " from this PC")}");
        foreach ((string file, string text) in entry.Write ?? [])
        {
            bool instead = file.StartsWith("instead: ", StringComparison.Ordinal);
            string needed = instead ? file[9..] : file, at = Path.Combine(program.Source, needed);
            if (File.Exists(at) && !instead || !Files.Straight(program.Source, at)) continue;
            log(File.Exists(at) ? $"Using another {needed}, because the project's own has nothing for Windows" : $"Adding {needed}, which the project doesn't have");
            Files.Write(at, text);
        }

        Dictionary<string, bool> options = recipe.Options.ToDictionary(o => o.Key, o => choices.Options.GetValueOrDefault(o.Key, o.Value.Default));
        // With yarn and pnpm, only what's downloaded says which parts bring scripts.
        bool open = Packages.Open(entry.Scripts);
        Step? named = Packages.Named(program, entry.Scripts);
        bool scripts = named != null && named.Run == choices.Scripts;
        BuildRoom room = Furnish(program, recipe, entry, ready, release, options, processor, scripts, choices);
        GetFiles(program, entry, room, say, log, cancel);
        // The parts that a project names itself. For the very same code they're the same as last time, so they can be used again,
        // also without the internet. That's written down where no build can get at it. MSYS2 has nothing to do with them, and it's
        // another one as soon as any program needs one more library from it.
        string partsFile = Path.Combine(program.Given, "parts.txt"), partsOf = string.Join('\n', [commit, .. on.Select(f => f.Print), .. entry.Get, .. open ? choices.Scripts is { } agreed ? [new Step(agreed)] : (Step[])[] : scripts ? [entry.Scripts!] : [], .. choices.Sites.Order(StringComparer.Ordinal), .. ready.Where(t => t.Key != "msys2" && !Toolbox.Helper(t.Key)).Select(t => $"{t.Key} {t.Version}")]);
        bool had = (entry.Get.Count > 0 || scripts) && File.Exists(partsFile) && File.ReadAllText(partsFile) == partsOf && File.Exists(Path.Combine(program.Work, "stamp.txt"));
        if (had) { log("Its parts are still here from last time."); Crates.Again(program); }
        else GetParts();
        void GetParts()
        {
            File.Delete(partsFile);
            File.Delete(RefusedFile(program));
            room.Refused.Clear();
            void Get(IEnumerable<Step> steps)
            {
                bool before = false; // The one before failed, and may.
                foreach (Step step in steps)
                {
                    if (step.Otherwise && !before) continue;
                    At = (Stop.Get, entry.Get.IndexOf(step) is >= 0 and int at ? at : entry.Get.Count, step.Command);
                    say(new(Lang.Build.DownloadingParts));
                    if (Crates.Does(step)) { log($"> {step.Command}"); Crates.Get(program, sources.OfType<GitSource>().FirstOrDefault() ?? new(tools), path => place.Seen(program, path), say, log, cancel); before = false; continue; }
                    before = place.Run(room, step, true, log, cancel) != 0;
                    if (room.Refused.Count > 0) Refuse(room, release, name, before && !step.MayFail);
                    if (before && !step.MayFail) throw new Problem(Lang.Build.PartsFailed(Short(step.Command)));
                }
            }
            Get(entry.Get);
            if (open)
            {
                named = Packages.Fill(entry.Scripts!, program.Source);
                Files.Write(Packages.List(program), named?.Run ?? "");
                // What was allowed is one version of these scripts. Others are asked about before they run.
                if (named != null && choices.Scripts != null && named.Run != choices.Scripts) throw new Unanswered(new() { Release = release, Scripts = named.Run }, Lang.Build.OtherScripts(name));
                scripts = named != null && named.Run == choices.Scripts;
                room = room with { Sites = Toolbox.Sites(entry, choices, scripts) };
                room.Values["strict"] = scripts ? "false" : "true";
            }
            if (scripts) Get([named!]);
            if (entry.Get.Count > 0 || scripts) Files.Write(partsFile, partsOf);
        }
        if (named != null && !scripts) log($"Not run, because nobody has agreed to it: {named}");
        // Some projects have the finished file among their own. Without that one, it's the build's that's taken, or none.
        if (recipe.Kind == Kinds.Opened) foreach (string made in came.Where(Opening.Known).Select(f => Path.Combine(program.Source, f)).Where(File.Exists)) { log($"Leaving out {Path.GetFileName(made)}, which was made before"); File.Delete(made); }

        // Files that only a build may write start empty. Compiled leftovers stay, as long as they were made the same way.
        string stamp = string.Join('\n', [recipe.For(system)!.Steps.Aggregate("", (all, s) => all + s.Run), string.Join(',', options), $"{scripts}", .. ready.Where(t => !Toolbox.Helper(t.Key)).Select(t => $"{t.Key} {t.Version}"), place.Seen(program, program.Build)]);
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
            string? stopped = Steps(entry, room, release, name, say, line => { log(line); reason.Hear(line); if (!mended) Msys2.Lost(line, lost); }, cancel);
            if (stopped == null) break;
            if (!mended && tools.Mend(ready, lost, say, log, cancel)) { mended = true; attempt--; continue; }
            bool fresh = false;
            if (had)
            {
                had = false;
                log("That was with the parts from last time. Getting them again.");
                try { GetParts(); fresh = true; }
                catch (Problem ex) { log(ex.Message); }
            }
            if (attempt == 2 && !fresh) throw new BuildProblem(Lang.Build.Failed(name, Short(stopped), reason.Text, Lacking(program.Source, recipe.Source)));
            attempt = 1; // The next one starts clean.
            log("Building on top of the last version failed. Starting clean.");
        }

        At = (Stop.Collect, 0, null);
        say(new(Lang.Build.Collecting(name)));
        Files.Delete(program.Fresh);
        string? start = Collect(program, choices.CopyOf == null ? recipe : recipe with { Name = choices.CopyOf }, entry, room, options, ready, came, log); // The copy's name says nothing about its files.
        if (recipe.Kind == Kinds.Extension) Wants(program, name, release, choices, log);
        bool scanned = Scan(program.Fresh, name, say, log, cancel);
        At = (Stop.Try, 0, null);
        Test(program, recipe, entry, room, name, say, log, cancel);
        windows = false;
        string? trial = start == null || Opening.Needed(start) ? null : Begin(program, start, release, choices.Trust == release, name, say, log, cancel);

        Built built = new()
        {
            Name = recipe.Name, Version = release, Commit = commit, Source = recipe.Source, System = system, Recipe = Print(recipe), Sandbox = place.Name, Start = start, Date = began,
            // Made for a terminal, and nothing to see when it was started: that's a tool to type commands for.
            For = goes, Kind = start == null ? Kinds.Used(recipe.Kind) ? null : Kinds.Of(program.Fresh) : recipe.Type != null && !windows && trial is Trial.Good or Trial.Ended && Finder.InConsole(Path.Combine(program.Fresh, start)) ? Kinds.Command : null,
            Seconds = (int)(DateTimeOffset.Now - began).TotalSeconds, Options = options, Edits = edits, Fixes = on.Count == 0 ? null : on, Refused = Refused(program), Tools = ready.Where(t => !Toolbox.Helper(t.Key)).ToDictionary(t => t.Key, t => t.Version), Files = Files.Fingerprints(program.Fresh), Scanned = scanned, Tried = entry.Check != null, Trial = trial,
        };
        if (edited.Count > 0) { Edits.GoOn(program, edited); built.Edits = Edits.Print(program); }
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
        return part == null ? "" : Lang.Build.Lacking(part, Address.Folder(source));
    }

    /// <summary>The sites that a project wanted to download from the last time and that it wasn't let to. Kept where no build can get at it.</summary>
    static string RefusedFile(ProgramFolder program) => Path.Combine(program.Given, "refused.txt");
    public static List<string>? Refused(ProgramFolder program) => File.Exists(RefusedFile(program)) ? [.. File.ReadAllLines(RefusedFile(program))] : null;

    static string CommitFile(ProgramFolder program) => Path.Combine(program.Work, "commit.txt");

    /// <summary>A recipe's tools, and the small ones of SourceBK's own that go into the cage with them.</summary>
    List<ReadyTool> Prepare(BuildEntry entry, Action<Progress> say, CancellationToken cancel) =>
        tools.Prepare(new Dictionary<string, string>([.. entry.Tools, .. Toolbox.Helpers(entry)]), say, cancel);

    /// <summary>Runs one command the way a step of the last build ran. For finding out why a step fails.</summary>
    public int Inside(ProgramFolder program, Recipe recipe, string release, Choices choices, string command, Action<string> log, CancellationToken cancel)
    {
        BuildEntry entry = recipe.For(system) ?? throw new Problem(Lang.Recipe.NotHere(recipe.Name));
        using IDisposable inside = place.Enter(program), trying = place.Try(program);
        Dictionary<string, bool> options = recipe.Options.ToDictionary(o => o.Key, o => choices.Options.GetValueOrDefault(o.Key, o.Value.Default));
        return place.Run(Furnish(program, recipe, entry, Prepare(entry, _ => { }, cancel), release, options, "full", Packages.Named(program, entry.Scripts) is { } parts && parts.Run == choices.Scripts, choices), new(command), false, log, cancel);
    }

    /// <summary>A recipe's fingerprint: tells whether its steps are the ones the user has seen.</summary>
    public static string Print(Recipe recipe) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Json.Text(recipe.Builds.Values.All(b => b.Takes == null) ? recipe : recipe with { Builds = recipe.Builds.ToDictionary(b => b.Key, b => b.Value with { Takes = null }) }))))[..16]; // How long it takes changes nothing about how it's built.

    /// <summary>
    /// True if this version is built with nothing to begin from. What a version leaves behind makes the next one quicker. If it
    /// was a bad one, that's no help to the good one before it.
    /// </summary>
    public static bool Fresh(ProgramFolder program, string release) =>
        !Directory.Exists(program.Work) || Path.Combine(program.Given, "last.txt") is var last && File.Exists(last) && Versions.Back(File.ReadAllText(last), release);

    static void Room(ProgramFolder program)
    {
        const long need = 2L << 30;
        string full = Path.GetFullPath(program.Large);
        if (!Directory.Exists(program.Build) && new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(full)! : full).AvailableFreeSpace < need)
            throw new Problem(Lang.Build.NoSpace);
    }

    static void Empty(string folder)
    {
        Files.Delete(folder);
        Directory.CreateDirectory(folder);
    }

    BuildRoom Furnish(ProgramFolder program, Recipe recipe, BuildEntry entry, List<ReadyTool> ready, string release, Dictionary<string, bool> options, string processor, bool scripts, Choices choices)
    {
        string data = Path.Combine(program.Temp, "data");
        foreach (string folder in new[] { program.Build, program.Out, program.Downloads, program.Sample, program.Temp, data }) Directory.CreateDirectory(folder);
        // CMake and others read a backslash as the start of a special character. Windows takes forward slashes just as well.
        string Slash(string path) => place.Seen(program, path).Replace('\\', '/');
        Dictionary<string, string> values = new()
        {
            ["source"] = Slash(program.Source), ["build"] = Slash(program.Build), ["out"] = Slash(program.Out), ["files"] = Slash(program.Downloads), ["sample"] = Slash(program.Sample),
            ["temp"] = Slash(program.Temp), ["version"] = Versions.Number(release), ["jobs"] = Jobs(Environment.ProcessorCount, processor).ToString(), ["strict"] = scripts ? "false" : "true",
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
                if (!Files.Inside(program.Temp, at)) throw new Problem(Lang.Build.LinkOutside);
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
            if (!Plain().IsMatch(value)) throw new BuildProblem(Lang.Build.BadValue(file));
            values[key] = value;
        }
        HashSet<string> lists = [];
        foreach ((string key, Option option) in recipe.Options)
        {
            values[key] = options[key] ? option.On : option.Off;
            lists.Add(key);
        }
        foreach ((string key, string value) in entry.Set) env[key] = Runner.Fill(value, values);
        return new(program, values, lists, env, [.. path.Distinct(Files.Names)], readable) { Commands = commands, Nowhere = ready.Exists(t => Toolbox.Catalog.GetValueOrDefault(t.Key)?.Nowhere == true), Door = ready.Find(t => t.Key == "door")?.Exe is { } door ? place.Seen(program, door) : null, Sites = Toolbox.Sites(entry, choices, scripts) };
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
                throw new BuildProblem(Lang.Build.NoFingerprint(key, version));
            if (Directory.Exists(folder) && File.Exists(mark) && File.ReadAllText(mark) == print) continue;
            string archive = folder + ".download", title = Lang.Build.Downloading($"{key} {(version == "any" ? "" : version)}".TrimEnd());
            say(new(title));
            try
            {
                string got = Downloads.Get(url, archive, (done, all) => say(new(title, Lang.Download.Far(done, all), (int)(done * 100 / all))), cancel);
                if (got != print) throw new BuildProblem(Lang.Build.WrongDownload(key));
                log($"{key} {version} has the expected fingerprint {print[..16]}");
                Downloads.Unpack(archive, new Uri(url).AbsolutePath, folder);
                Files.Write(mark, known == null ? $"{print} {url}" : print);
            }
            finally { File.Delete(archive); }
        }
    }

    /// <summary>Finds a file in a list like "0123... *name.zip".</summary>
    static string? Published(string list, string url, CancellationToken cancel) =>
        System.Text.Encoding.UTF8.GetString(Downloads.Small(list, cancel)).Split('\n').Select(l => l.Split((char[])[' ', '*', '\r'], StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(l => l.Length == 2 && l[0].Length == 64 && l[1] == url.Split('/')[^1])?[0].ToLowerInvariant();

    /// <summary>Notes which sites a step wasn't let into, and asks about them if that's why it failed.</summary>
    static void Refuse(BuildRoom room, string release, string name, bool failed)
    {
        Files.Write(RefusedFile(room.Program), string.Join('\n', room.Refused));
        if (failed) throw new Unanswered(new() { Release = release, Sites = [.. room.Refused] }, Lang.Build.OtherSites(name, [.. room.Refused]));
    }

    string? Steps(BuildEntry entry, BuildRoom room, string release, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        bool failed = false; // The step before, if it was one that may.
        for (int i = 0; i < entry.Steps.Count; i++)
        {
            if (entry.Steps[i].Otherwise && !failed) continue;
            At = (Stop.Steps, i, entry.Steps[i].Command);
            string title = Lang.Build.Building(name), part = entry.Steps.Count == 1 ? "" : Lang.Build.Step(i + 1, entry.Steps.Count);
            int last = -1;
            string? count = part.Length == 0 ? null : part;
            say(new(title, part) { Step = count });
            int code = place.Run(room, entry.Steps[i], entry.Steps[i].Online, line =>
            {
                log(line);
                Match m = Count().Match(line);
                if (!m.Success) return;
                bool percent = m.Groups[3].Success;
                int step = percent ? int.Parse(m.Groups[3].Value) : int.Parse(m.Groups[1].Value), all = percent ? 100 : Math.Max(1, int.Parse(m.Groups[2].Value));
                int now = (int)(100L * step / all);
                if (now == last && step % 10 != 0) return;
                last = now;
                say(new(title, percent ? part : Lang.Build.Pieces(step, all), now) { Step = count });
            }, cancel);
            if (entry.Steps[i].Online && room.Refused.Count > 0) Refuse(room, release, name, code != 0 && !entry.Steps[i].MayFail);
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
        if (Directory.EnumerateFileSystemEntries(program.Out).Any()) Files.Copy(program.Out, program.Fresh, program.Work);
        Directory.CreateDirectory(program.Fresh);
        string? start = entry.Start ?? (recipe.Type != null && !Kinds.Used(recipe.Kind) ? Look(program, recipe, came, log) : null);
        foreach (string line in entry.Keep)
        {
            (string what, string name, string? part, bool optional) = Keep.Parse(line);
            if (part != null && !options.GetValueOrDefault(part)) continue;
            string from = Path.GetFullPath(Path.Combine(place.Seen(program, program.Source), Runner.Fill(what, room.Values)));
            string work = place.Seen(program, program.Work);
            if (!Files.Inside(work, from)) throw new Problem(Lang.Recipe.TakesOutside);
            if (Path.Exists(from) && !Files.Stays(from, work)) throw new BuildProblem(Lang.Build.LeadsAway(what));
            string to = Path.GetFullPath(Path.Combine(program.Fresh, Runner.Fill(name, room.Values)));
            if (!Files.Inside(program.Fresh, to)) throw new Problem(Lang.Recipe.PutsOutside);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (File.Exists(from)) File.Copy(from, to, true);
            else if (Directory.Exists(from)) Files.Copy(from, to, work);
            else if (optional) log($"There's no {what}. Going on without it.");
            else throw new BuildProblem(Lang.Build.NotMade(Path.GetFileName(from)));
        }
        if (Kinds.Used(recipe.Kind)) { Settle(program, recipe, entry.GoesTo, came, log); return null; }
        start ??= Look(program, recipe, came, log);
        if (start == null) return null;
        string exe = Path.Combine(program.Fresh, start);
        if (!File.Exists(exe)) throw new BuildProblem(Lang.Build.NotMade(start));
        if (!system.StartsWith("windows", StringComparison.Ordinal) || !OperatingSystem.IsWindows() || Opening.Needed(start)) return start;
        Bring(program, exe, ready, log);
        Complete(program.Fresh, exe, [.. ready.Where(t => t.Root != null && t.Folder.Length > 0).Select(t => t.Folder)], Environment.SystemDirectory, log);
        if (Imports.Missing(exe, Environment.SystemDirectory) is { Count: > 0 } missing)
            throw new BuildProblem(Lang.Build.NotIncluded(missing));
        return start;
    }

    string? goes; // What the add-on that was just built is for.

    /// <summary>Leaves only what a browser, another program or Windows wants of it: an extension with its manifest on top, an add-on the way its program has it, or the fonts.</summary>
    void Settle(ProgramFolder program, Recipe recipe, string? goesTo, IReadOnlyList<string> came, Action<string> log)
    {
        goes = null;
        bool any = Directory.EnumerateFileSystemEntries(program.Fresh).Any();
        if (recipe.Kind == Kinds.Files && !any) throw new BuildProblem(Lang.Build.NoResult);
        if (recipe.Kind == Kinds.Files) return;
        if (recipe.Kind == Kinds.AddOn)
        {
            if (!any) Files.Copy(program.Source, program.Fresh, program.Work);
            Laid laid = AddonDestination.Arrange(program.Fresh, Address.Name(recipe.Source), goesTo);
            goes = $"{laid.Host.Id} {laid.Place}".Trim();
            log($"It's an add-on for {laid.Host.Name} with {laid.Files.Count} files");
            return;
        }
        // What was put together for it, then what the build has made, and only then what was in the source already.
        HashSet<string> old = new(came, Files.Names);
        foreach ((string folder, bool made) in new[] { (program.Fresh, false), (program.Out, false), (program.Build, false), (program.Source, true), (program.Source, false) }.Where(f => Directory.Exists(f.Item1)))
        {
            bool pages = recipe.Kind == Kinds.Web;
            // Some projects keep their finished pages among their files, and the build writes them again.
            bool New(string file) => !old.Contains(file.Replace('\\', '/')) || pages && File.GetLastWriteTimeUtc(Path.Combine(folder, file)) > File.GetLastWriteTimeUtc(CommitFile(program));
            IEnumerable<string> files = Files.List(folder).Where(f => !made || New(f));
            string other = program.Fresh + ".laid";
            if (recipe.Kind == Kinds.Font)
            {
                List<(string File, Face Face)> fonts = FontDestination.Best(folder, files);
                if (fonts.Count == 0) continue;
                Empty(other);
                foreach ((string file, Face face) in fonts)
                {
                    string to = Path.Combine(other, Path.GetFileName(file));
                    if (File.Exists(to)) to = Path.Combine(other, string.Concat(face.Name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.') + Path.GetExtension(file)); // From another folder, and called the same.
                    File.Copy(Path.Combine(folder, file), to, true);
                }
                foreach (string terms in new[] { program.Source, program.Fresh }.Where(Directory.Exists).SelectMany(Directory.GetFiles).Where(f => Regex.IsMatch(Path.GetFileName(f), "^(ofl|licen[sc]e|copying)", RegexOptions.IgnoreCase))) File.Copy(terms, Path.Combine(other, Path.GetFileName(terms)), true);
                log($"Found {fonts.Count} fonts: {string.Join(", ", fonts.Take(12).Select(f => f.Face.Name))}");
            }
            else
            {
                // Of a project that isn't built, the pages are in its source. Of any other, those are only what they're made from.
                // Unless they need nothing more: some only have their scripts put together, next to a page that's ready.
                bool raw = pages && !made && folder == program.Source && recipe.For(system)!.Steps.Count > 0;
                if (raw && !Web.Whole(folder)) continue;
                if ((raw ? "" : pages ? Web.Best(files, folder != program.Source || made) : Extensions.Best(folder, files)) is not { } where) continue;
                if (folder == program.Fresh && where.Length == 0 && !pages) return;
                Files.Delete(other);
                Files.Copy(Path.Combine(folder, where), other, folder == program.Fresh ? program.Fresh : program.Work);
                if (pages) Files.Delete(Path.Combine(other, "node_modules"));
                foreach (string hidden in Directory.GetFileSystemEntries(other, ".*")) if (Directory.Exists(hidden)) Files.Delete(hidden); else File.Delete(hidden); // ".git" and the like.
                log($"{(pages ? "Its pages are" : "The extension is")} in {(where.Length == 0 ? "the folder itself" : where)}");
                if (pages && Web.Icon(other) is { } icon) Web.Wear(other, icon);
            }
            Files.Delete(program.Fresh);
            Files.Retry(() => Directory.Move(other, program.Fresh));
            return;
        }
        throw new BuildProblem(recipe.Kind switch { Kinds.Font => Lang.Fonts.None, Kinds.Web => Lang.Web.None, _ => Lang.Extensions.None });
    }

    /// <summary>
    /// An extension that's built here skips the review of the browser's store. So if a new version wants to be allowed more than
    /// the one in use, the user is asked first. That's also what a project does that someone has hijacked.
    /// </summary>
    static void Wants(ProgramFolder program, string name, string release, Choices choices, Action<string> log)
    {
        if (Manifest.In(program.Fresh) is not { } now) return;
        log($"It wants to be allowed: {(now.Access.Count == 0 ? "nothing" : string.Join(", ", now.Access))}");
        if (Manifest.In(program.App) is not { } before || Manifest.More(now.Access, [.. before.Access, .. choices.Access]) is not { Count: > 0 } more) return;
        Files.Delete(program.Fresh);
        throw new Unanswered(new() { Release = release, Access = more }, Lang.Extensions.WantsMore(name, Manifest.Say(more)));
    }

    /// <summary>Finds the program if the recipe doesn't name it: in "out", then in the build folder, then among the new files in the source.</summary>
    string? Look(ProgramFolder program, Recipe recipe, IReadOnlyList<string> came, Action<string> log)
    {
        string[] names = [recipe.Name, Address.Name(recipe.Source)];
        bool windows = system.StartsWith("windows", StringComparison.Ordinal);
        HashSet<string> old = new(came, Files.Names);
        if (recipe.Kind == Kinds.Opened && Other() is { } made) return made; // Whatever tools of the project came out next to it.
        if (Finder.Best(program.Fresh, Files.List(program.Fresh), names, windows) is { } there)
        {
            // An install step can sort everything into "bin" and "share", as Linux wants it. On Windows most programs look for
            // their files next to them, so if the build has it that way, that's the one to take.
            bool sorted = windows && there.StartsWith("bin/", StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.Combine(program.Fresh, "share"));
            if (!sorted || Finder.Best(program.Build, Files.List(program.Build), names, windows) is not { } other || !Finder.Furnished(program.Build, other)) { log($"The program is {there}"); return there; }
            log("The installed copy is sorted the way Linux does it. Taking the one from the build folder.");
            Empty(program.Fresh);
        }
        foreach (string folder in new[] { program.Build, program.Source })
        {
            if (Finder.Best(folder, Files.List(folder).Where(f => folder == program.Build || !old.Contains(f.Replace('\\', '/'))), names, windows) is not { } found) continue;
            log($"The program is {found} in {(folder == program.Build ? "the build folder" : "the source folder")}");
            foreach (string item in Finder.Around(folder, found, !found.Contains('/')).Where(i => Files.Stays(i, program.Work)))
            {
                string to = Path.Combine(program.Fresh, Path.GetFileName(item));
                if (File.Exists(item)) File.Copy(item, to, true); else Files.Copy(item, to, program.Work);
            }
            return Path.GetFileName(found);
        }
        if (Other() is { } only) return only;
        // A library, for example, or a font. It has no kind of its own yet, but someone may want its files.
        if (Files.List(program.Fresh).Any(f => !Finder.IsLeftover(Path.GetFileName(f)) || f.EndsWith(".lib", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".a", StringComparison.Ordinal))) { log("There's no program in it, only files"); return null; }
        throw new BuildProblem(Lang.Build.NoResult);

        // A file for another program, of a kind that a plugin knows.
        string? Other()
        {
            foreach (string folder in new[] { program.Fresh, program.Build, program.Source })
            {
                if (Opening.Best(Files.List(folder), names) is not { } file || !Files.Stays(Path.Combine(folder, file), program.Work)) continue;
                log($"It's one of those that another program opens, {Opening.What(file)}: {file}");
                if (folder == program.Fresh) return file;
                File.Copy(Path.Combine(folder, file), Path.Combine(program.Fresh, Path.GetFileName(file)), true);
                return Path.GetFileName(file);
            }
            return null;
        }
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
                .Where(f => Files.Stays(f, program.Work) && Imports.For64(f)).GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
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

    /// <summary>
    /// Some programs only load their libraries once they run, so nothing in the program itself says what those need. Projects
    /// then keep a list of what to copy, and that gets old: the libraries go on, and one day need another one. This brings
    /// what's missing from the tools they came from.
    /// </summary>
    internal static void Complete(string folder, string exe, List<string> tools, string system, Action<string> log)
    {
        if (tools.Count == 0) return;
        string beside = Path.GetDirectoryName(exe)!;
        Queue<string> open = new(Files.List(folder).Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Select(f => Path.Combine(folder, f)));
        while (open.TryDequeue(out string? library))
        {
            if (!Imports.For64(library)) continue;
            foreach (string name in Imports.Lacking(library, beside, system))
            {
                if (Path.GetFileName(name) != name || tools.Select(t => Path.Combine(t, name)).FirstOrDefault(File.Exists) is not { } from) continue; // Not every one is needed. Some are for other PCs.
                string to = Path.Combine(beside, name);
                log($"{Path.GetFileName(library)} needs {name}. Bringing it along");
                File.Copy(from, to);
                open.Enqueue(to);
            }
        }
    }

    /// <summary>Has the new version do a small job before it replaces the one that works. In the sandbox, like the build.</summary>
    void Test(ProgramFolder program, Recipe recipe, BuildEntry entry, BuildRoom room, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (entry.Check is not { } check) return;
        say(new(Lang.Build.Testing(name)));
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
        throw new BuildProblem(Lang.Build.FailedTest(name));
    }

    /// <summary>Starts the new version once, and returns how that went. Throws Unanswered if the user should know before it replaces anything.</summary>
    string? Begin(ProgramFolder program, string start, string release, bool trusted, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (!system.StartsWith(OperatingSystem.IsWindows() ? "windows" : "linux", StringComparison.Ordinal)) return null;
        say(new(Lang.Build.Starting(name)));
        if (Once(program.Fresh, start, null) is not { } now) return null;
        string how = Trial.Of(now);
        if (how == Trial.Never) return how;
        if (how != Trial.Good && Once(program.Fresh, start, null) is { } again) (now, how) = (again, Trial.Of(again)); // Once more, in case that was bad luck.
        if (how == Trial.Good || trusted) return how;
        string code = Lang.Common.Code(now.Code!.Value);
        bool incomplete = Trial.Incomplete(now.Code.Value);
        if (!incomplete && ProgramFolder.BuiltIn(program.App) is { Start: { } before } have)
        {
            string? then = have.Trial;
            if (then == null) { log("For comparison, the version in use:"); then = Once(program.App, before, [.. have.Files.Keys]) is { } old ? Trial.Of(old) : null; }
            if (Trial.Worse(how, then)) incomplete = true;
        }
        if (!incomplete) { log("That may only be so in the sandbox, so it's no reason not to install it."); return how; }
        Files.Delete(program.Fresh);
        throw new Unanswered(new() { Release = release, Trial = code }, Lang.Build.WontStay(name, code));

        // Of the one in use only what was built. The user's own files in its folder are none of anyone's business.
        Tried? Once(string from, string exe, List<string>? only)
        {
            string settings = Path.Combine(program.Temp, "trial");
            Empty(program.Out);
            Empty(settings);
            if (only == null) Files.Copy(from, program.Out); // The sandbox can't see where it really is.
            else foreach (string file in only.Where(f => File.Exists(Path.Combine(from, f))))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(program.Out, file))!);
                File.Copy(Path.Combine(from, file), Path.Combine(program.Out, file));
            }
            using IDisposable seen = place.Try(program);
            Tried? tried = place.Start(program, Path.Combine(program.Out, exe), settings, log, cancel);
            if (only == null) windows |= tried?.Windows.Count > 0;
            if (tried is { Code: not Trial.NeverCode }) log($"Started {exe}: {(tried.Code is { } ended ? $"it ended with {Lang.Common.Code(ended)}" : "it stayed open")}{(tried.Windows.Count > 0 ? $", with a window called \"{string.Join("\", \"", tried.Windows)}\"" : "")}");
            Empty(program.Out);
            Empty(settings);
            return tried;
        }
    }

    /// <summary>True if Windows Defender looked through it. Throws if it found something.</summary>
    static bool Scan(string folder, string name, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        if (!OperatingSystem.IsWindows()) return false;
        string defender = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        if (!File.Exists(defender)) { log("Windows Defender isn't here, so the program wasn't scanned."); return false; }
        say(new(Lang.Build.Scanning(name)));
        List<string> said = [];
        int code = Runner.Run(new(defender, ["-Scan", "-ScanType", "3", "-File", folder, "-DisableRemediation"], Path.GetTempPath(), Surroundings.Clean()), said.Add, cancel);
        if (code == 0) { log("Windows Defender found nothing."); return true; }
        foreach (string line in said) log(line);
        // 2 also means that the scan couldn't run, for example because another antivirus is in charge.
        if (!said.Any(l => l.Contains("Threat", StringComparison.OrdinalIgnoreCase) && !l.Contains("no threats", StringComparison.OrdinalIgnoreCase))) { log("The scan couldn't run."); return false; }
        Files.Delete(folder);
        throw new BuildProblem(Lang.Build.Defender(name));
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
        if (code != 0) throw new Problem(Lang.Build.NoLink);
    }
}

/// <summary>Small files for trying a new build out.</summary>
static class Samples
{
    public static void Picture(string file)
    {
        // An 8 by 8 picture in one color.
        byte[] rows = [.. Enumerable.Range(0, 8).SelectMany(_ => new byte[] { 0 }.Concat(Enumerable.Repeat(new byte[] { 0xEF, 0x63, 0x51 }, 8).SelectMany(p => p)))];
        File.WriteAllBytes(file, SourceBK.Picture.Png([0, 0, 0, 8, 0, 0, 0, 8, 8, 2, 0, 0, 0], rows));
    }
}
