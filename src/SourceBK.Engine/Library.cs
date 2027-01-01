using System.Diagnostics;

namespace SourceBK;

public enum Outcome { UpToDate, Installed, Waiting }

/// <summary>One program in the library, as it is on disk right now.</summary>
public sealed record Entry(ProgramFolder Folder, Recipe Recipe, Choices Choices, Built? Installed, Built? Previous, Built? Waiting, Question? Question = null, Stop? Stopped = null)
{
    public string Id => Folder.Id;

    /// <summary>What it's for, and finer words for it: the user's, or else the project's.</summary>
    public List<string> Category => Choices.Category ?? Recipe.Category;
    public List<string> Tags => Choices.Tags ?? Recipe.Tags;

    /// <summary>What it is, one of Kinds: what the user says, or else the recipe, or else what the build turned out to be.</summary>
    public string Kind => Choices.Kind is { } mine && mine != Before ? mine : Recipe.Kind is not (Kinds.App or Before) ? Recipe.Kind : Opening.Needed(Installed?.Start) ? Kinds.Opened : (Installed ?? Waiting)?.Kind ?? Kinds.App;
    const string Before = "game"; // 0.16.0 had a kind of its own for these.
    public string? Exe => Installed?.Start == null ? null : Path.Combine(Folder.App, Installed.Start);
}

/// <summary>Adds, updates, swaps and removes programs. Everything it knows is in the files, so nothing can get out of step.</summary>
public sealed partial class Library
{
    public Home Home { get; }
    public Toolbox Tools { get; }
    public string System { get; }
    readonly Builder builder;
    readonly IBuildPlace place;
    readonly IReadOnlyList<IDestination> destinations;

    public Library(Home home, string? system = null, IBuildPlace? place = null, ISource? source = null)
    {
        Home = home;
        System = system ?? ThisSystem;
        Tools = new(home, ThisSystem);
        this.place = place ?? new LocalBuild();
        SourceBK.Plugins.Load(home, Settings);
        builder = new(Tools, source != null ? [source] : [new DownloadSource(home), new LocalSource(home), new GitSource(Tools)], this.place, System);
        destinations = [new ProgramDestination(home), new CommandDestination(home), new AddonDestination(home), new FontDestination(home)];
    }

    public static string ThisSystem => (OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux") +
        (global::System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == global::System.Runtime.InteropServices.Architecture.Arm64 ? "-arm64" : "-x64");

    // ---- Settings ----

    public Settings Settings
    {
        get
        {
            if (!File.Exists(Home.Settings)) return new();
            try { return Json.Read(File.ReadAllText(Home.Settings), Json.Default.Settings); }
            catch (Problem) { return new(); }
        }
        set
        {
            if (File.Exists(Home.Settings) && Json.FromNewer(File.ReadAllText(Home.Settings))) throw new TooNew();
            Files.Write(Home.Settings, Json.Text(value));
            SourceBK.Plugins.Load(Home, value);
        }
    }

    /// <summary>
    /// True if a newer SourceBK has worked with this library, for example before someone installed an older one over it. Asked
    /// once, at the start. Then nothing is done with the library, because this one would lose what it doesn't know about.
    /// </summary>
    public bool FromNewer()
    {
        List<string> files = [Home.Settings];
        if (Directory.Exists(Home.Programs))
            foreach (string folder in Directory.GetDirectories(Home.Programs))
                if (ProgramFolder.At(folder) is var f) files.AddRange(f.Recipe, f.Choices, f.Question, f.Stopped, f.Kept, Path.Combine(f.App, ProgramFolder.Record));
        return files.Any(f => File.Exists(f) && Json.FromNewer(File.ReadAllText(f)));
    }

    // ---- What's there ----

    /// <summary>All programs by name. Without the lists of their files, which would take most of the time and memory.</summary>
    public List<Entry> Programs()
    {
        List<Entry> all = [];
        if (Directory.Exists(Home.Programs))
            foreach (string folder in Directory.GetDirectories(Home.Programs))
                if (Find(Path.GetFileName(folder), true) is { } entry) all.Add(entry);
        all.Sort((a, b) => string.Compare(a.Recipe.Name, b.Recipe.Name, StringComparison.OrdinalIgnoreCase));
        return all;
    }

    public Entry? Find(string id, bool brief = false)
    {
        ProgramFolder folder = Home.Program(id);
        if (!File.Exists(folder.Recipe)) return null;
        try
        {
            Recipe recipe = Recipe.Parse(File.ReadAllText(folder.Recipe), true);
            Choices choices = File.Exists(folder.Choices) ? Json.Read(File.ReadAllText(folder.Choices), Json.Default.Choices) : new();
            Question? question = File.Exists(folder.Question) ? Json.Read(File.ReadAllText(folder.Question), Json.Default.Question) : null;
            Stop? stopped = File.Exists(folder.Stopped) ? Json.Read(File.ReadAllText(folder.Stopped), Json.Default.Stop) : null;
            return new(folder, recipe, choices, ProgramFolder.BuiltIn(folder.App, brief), ProgramFolder.BuiltIn(folder.Previous, brief), ProgramFolder.BuiltIn(folder.Fresh, brief), question, stopped);
        }
        catch (Problem) { return null; }
    }

    int changes;

    /// <summary>
    /// Another number whenever something about a program changed, by this SourceBK or by the one in the background. It only
    /// looks at the dates of the folders, so it can be asked all the time, unlike reading the whole library.
    /// </summary>
    public int Stamp()
    {
        HashCode all = new();
        all.Add(Volatile.Read(ref changes));
        if (Directory.Exists(Home.Programs))
            foreach (DirectoryInfo folder in new DirectoryInfo(Home.Programs).EnumerateDirectories())
            {
                all.Add((folder.Name, folder.LastWriteTimeUtc));
                if (ProgramFolder.At(folder.FullName).Far is { } far) all.Add(Directory.GetLastWriteTimeUtc(far)); // Also when that drive comes or goes.
            }
        return all.ToHashCode();
    }

    /// <summary>A newer version than the one that's here, or null. There's none for a program that was told to stay on its version, and one that the user went back from isn't offered again.</summary>
    public static string? Newer(Entry entry) =>
        entry.Choices.Version == null && entry.Choices.Install != Installs.Try && entry.Choices.Latest is { } latest && latest != entry.Choices.Skip && (entry.Waiting ?? entry.Installed) is { } have && (!Ours(entry, have) || Versions.Newer(have.Version, latest)) ? latest : null;

    /// <summary>True if a build comes from the address that the program has now. Two projects can both have a 1.0.</summary>
    public static bool FromHere(Entry entry, Head? built) => built != null && (built.Source == null || built.Source == entry.Recipe.Source);

    /// <summary>
    /// The same, and it also came in the way that the user wants now: built on this PC, or as its makers' download. One of
    /// each can have the same number and still be another program.
    /// </summary>
    public static bool Ours(Entry entry, Head? built) => FromHere(entry, built) && (built!.File != null) == entry.Choices.Makers;

    /// <summary>The version in use, and the one before it, if they come from the address that the program has now.</summary>
    public static string? Have(Entry entry) => Ours(entry, entry.Installed) ? entry.Installed!.Version : null;
    public static string? Had(Entry entry) => Ours(entry, entry.Previous) ? entry.Previous!.Version : null;

    Entry Now(Entry entry) => Find(entry.Id) ?? throw new Problem(Lang.Library.Gone(entry.Recipe.Name));

    /// <summary>Adding a program, or approving a changed recipe. Either way the user has seen these steps.</summary>
    public Entry Add(Recipe recipe)
    {
        ProgramFolder folder = Home.Program(recipe.Id);
        if (Find(recipe.Id) is { } there && there.Recipe.Source != recipe.Source)
            throw new Problem(Lang.Library.Taken(there.Recipe.Name));
        if (!File.Exists(folder.Choices) && KeptFor(recipe) is { } kept)
        {
            Files.Write(folder.Choices, Json.Text(kept.Choices));
            File.Delete(folder.Kept);
        }
        Files.Write(folder.Recipe, Json.Text(recipe));
        if (Watching.Exists(w => Same(w.Source, recipe.Source))) Unhear(recipe.Source); // From here on, the library tells about it.
        Entry entry = Find(recipe.Id)!;
        string shape = recipe.Shape(System);
        return Change(entry, c => c with { Approved = Builder.Print(recipe), Shapes = c.Shapes.Contains(shape) ? c.Shapes : [.. c.Shapes, shape], Failed = null });
    }

    /// <summary>
    /// Builds a program with steps of the user's own from now on. Null goes back to those that SourceBK or its recipe had. If
    /// those aren't known, because the program came from another PC, they're worked out by the next build, which asks first.
    /// </summary>
    public Entry Way(Entry entry, OwnSteps? steps)
    {
        entry = Now(entry);
        if (steps == null && entry.Choices.Steps == null) return entry;
        // It can have got another name or address since, as a copy or because the project moved.
        Recipe before = (entry.Choices.Steps?.Before ?? entry.Recipe) with { Name = entry.Recipe.Name, Source = entry.Recipe.Source };
        entry = Add(steps?.Into(before, System) ?? before);
        File.Delete(entry.Folder.Stopped);
        return Change(entry, c => c with { Steps = steps == null ? null : steps with { Before = entry.Choices.Steps is { Before: null } ? null : before } });
    }

    /// <summary>The user has seen what's different about a version and wants it. It can be built now.</summary>
    public Entry Agree(Entry entry)
    {
        entry = Now(entry);
        if (entry.Question is not { } asked) return entry;
        if (asked.Steps != null) entry = Add(asked.Steps);
        foreach (string path in asked.Edits ?? []) Edits.Drop(entry.Folder, path); // This version goes without them.
        entry = Change(entry, c => c with { Fixes = [.. c.Fixes.Where(f => asked.Fixes?.Contains(f.Id) != true)], Scripts = asked.Scripts ?? c.Scripts, Sites = [.. c.Sites.Union(asked.Sites ?? [])], Access = [.. c.Access.Union(asked.Access ?? [])], Ids = asked.Moved == null || c.Makers ? c.Ids : new(c.Ids) { [asked.Release] = asked.Moved }, Prints = asked.Moved == null || !c.Makers ? c.Prints : new(c.Prints) { [asked.Release] = asked.Moved }, Trust = asked.Trial == null ? c.Trust : asked.Release, Origin = asked.Origin ?? c.Origin, Keeper = asked.Origin == null ? c.Keeper : asked.Keeper, Failed = null });
        Fixes.Tidy(entry.Folder, entry.Choices.Fixes);
        File.Delete(entry.Folder.Question);
        Interlocked.Increment(ref changes);
        return Now(entry);
    }

    /// <summary>Lets a program's builds download from one more site, or not anymore.</summary>
    public Entry Allow(Entry entry, string site, bool on)
    {
        if (!Recipe.Site(site)) throw new Problem(Lang.Recipe.BadSite(site));
        return Change(entry, c => c with { Sites = on ? [.. c.Sites.Append(site).Distinct()] : [.. c.Sites.Where(s => s != site)] });
    }

    /// <summary>Where its last build wanted to download from and still can't.</summary>
    public static List<string> Refused(Entry entry) => [.. (Builder.Refused(entry.Folder) ?? []).Except(entry.Choices.Sites).Where(Recipe.Site)];

    public Entry Change(Entry entry, Func<Choices, Choices> change)
    {
        Files.Write(entry.Folder.Choices, Json.Text(change(Now(entry).Choices)));
        Interlocked.Increment(ref changes);
        return Now(entry);
    }

    // ---- Versions ----

    /// <summary>
    /// What can be built, newest first: the releases, or without any, the code as it is now. The newest code also goes
    /// before the releases if the user follows that.
    /// </summary>
    public List<string> Releases(Recipe recipe, CancellationToken cancel = default, Choices? choices = null, IEnumerable<string?>? had = null) => Ask(recipe, cancel, choices, had).Releases;

    (List<string> Releases, Dictionary<string, string> Ids) Ask(Recipe recipe, CancellationToken cancel, Choices? choices, IEnumerable<string?>? had)
    {
        if (choices?.Makers == true)
        {
            Dictionary<string, string> files = Offers(recipe, choices, cancel).ToDictionary(o => o.Release.Release, o => o.File.Print);
            return Versions.Buildable(files.Keys, null) is { Count: > 0 } all ? (all, files) : throw new Problem(Lang.Makers.None(recipe.Name));
        }
        ISource source = builder.SourceOf(recipe);
        Dictionary<string, string> ids = source.Releases(recipe.Source, cancel);
        List<string> releases = Versions.Buildable(ids.Keys, recipe.Versions);
        if (choices?.Code != true)
        {
            if (releases.Count > 0) return (releases, ids);
            if (!TakesCode(recipe)) throw new Problem(Lang.Library.NoReleases(recipe.Name));
        }
        Dictionary<string, DateTimeOffset> seen = choices?.Seen ?? [];
        List<string> old = [.. (had ?? []).OfType<string>().Concat(seen.Keys.OrderByDescending(k => seen[k])).Where(Versions.IsCode).Distinct()];
        string newest = source.Newest(recipe.Source, choices?.Code == true ? choices.Branch : null, old, cancel);
        if (source.KeepsOld) releases.InsertRange(0, old.Where(o => !Versions.Same(o, newest)).OrderByDescending(Versions.When));
        return ([newest, .. releases], ids);
    }

    /// <summary>Says so if a release was changed after it came out, or null. Only a project's own site knows when that was.</summary>
    public string? Changed(Recipe recipe, string release, CancellationToken cancel) =>
        SourceCheck.Asks(recipe.Source) && Versions.IsRelease(release) ? SourceCheck.Moved(recipe.Source, release, builder.SourceOf(recipe).Releases(recipe.Source, cancel).GetValueOrDefault(release), cancel) : null;

    /// <summary>A recipe that names the versions it's for isn't used for other code by itself. Someone can still ask for that. Then it may not fit.</summary>
    public static bool TakesCode(Recipe recipe) => string.IsNullOrWhiteSpace(recipe.Versions);

    /// <summary>Its branches by name, the most usual names of a main one first.</summary>
    public List<string> Branches(Recipe recipe, CancellationToken cancel = default)
    {
        string[] first = ["main", "master", "trunk", "develop", "dev", "beta"];
        return [.. builder.SourceOf(recipe).Branches(recipe.Source, cancel).Keys.OrderBy(b => Array.IndexOf(first, b) is >= 0 and int at ? at : first.Length).ThenBy(b => b, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Finds the version that someone typed or pasted a link to. Throws a Problem if there's none like it.</summary>
    public Pick Pick(Recipe recipe, string text, CancellationToken cancel)
    {
        string link = recipe.Source;
        ISource source = builder.SourceOf(recipe);
        if (!source.KeepsOld) throw new Problem(Lang.Picking.NoVersions);
        (string kind, string name) = Picking.Read(text, link);
        if (kind == "request") throw new Problem(Lang.Picking.IsRequest);
        // A link to a page of a file has the file's own path after the branch, and only the project knows where one ends.
        static string? Fits(IEnumerable<string> there, string name, bool pages) => there.FirstOrDefault(t => t == name) ?? (pages ? there.Where(t => name.StartsWith(t + "/", StringComparison.Ordinal)).MaxBy(t => t.Length) : null);
        if (kind != "commit")
        {
            Dictionary<string, string> tags = source.Releases(link, cancel);
            string? tag = Fits(tags.Keys, name, kind == "pages") ?? tags.Keys.FirstOrDefault(t => Versions.IsRelease(t) && Versions.Pretty(t) == name);
            string? branch = kind == "release" ? null : Fits(source.Branches(link, cancel).Keys, name, kind == "pages");
            if (branch != null && !(tag?.Length >= branch.Length)) return new(Picked.Branch, branch, source.Newest(link, branch, [], cancel));
            // Not every tag is a version. Others are taken for the piece of code they stand for.
            if (tag != null) return Versions.IsRelease(tag) ? new(Picked.Release, Versions.Pretty(tag), tag) : new(Picked.Commit, tag, source.Commit(link, tags[tag], cancel) ?? throw new Problem(Lang.Picking.NoCommit(tag)));
            if (kind == "pages") name = name.Split('/')[0]; // Or it's of one commit.
        }
        if (!Picking.IsHash(name)) throw new Problem(Lang.Picking.NotThere(name));
        name = name.ToLowerInvariant();
        string id = name.Length is 40 or 64 ? name : SourceCheck.Whole(link, name, cancel) ?? throw new Problem(SourceCheck.Asks(link) ? Lang.Picking.NotThere(name) : Lang.Picking.WholeId);
        return new(Picked.Commit, id[..7], source.Commit(link, id, cancel) ?? throw new Problem(Lang.Picking.NoCommit(id[..7]))) { Belongs = SourceCheck.Belongs(link, id, cancel) };
    }

    /// <summary>A branch is followed from now on. A release or a commit stays.</summary>
    public Entry Stay(Entry entry, Pick pick) => pick.Kind == Picked.Branch ? Follow(entry, true, pick.Name) : Change(entry, c => c with { Version = pick.Release, Held = false, Failed = null });

    /// <summary>Follows the releases, the newest code, or that of one branch. What's known of other code says nothing about this one.</summary>
    public Entry Follow(Entry entry, bool code, string? branch = null) =>
        Change(entry, c => c with { Code = code ? true : null, Branch = code ? branch : null, Makers = false, Version = null, Held = false, Latest = null, Checked = null, Failed = null, Seen = c.Seen.Where(s => !Versions.IsCode(s.Key)).ToDictionary() });

    /// <summary>What's on this PC is the user's own work. It's only built again when they say so.</summary>
    public bool Auto(Entry entry) => entry.Choices.Install != Installs.Try && (entry.Choices.Auto ?? (entry.Choices.Install != Installs.Zip && !Address.Local(entry.Recipe.Source) && Settings.Auto));

    /// <summary>How long something new waits before it's built by itself, so that problems with it, or a hijacked project, come out first.</summary>
    public int WaitDays(Entry entry) => Address.Local(entry.Recipe.Source) ? 0 : entry.Choices.WaitDays ?? Settings.WaitDays;

    /// <summary>Code can change every day. Building it by itself once a week is plenty.</summary>
    static readonly TimeSpan Rest = TimeSpan.FromDays(7);

    /// <summary>Every release this recipe can build, newest first. Also notes when each one was first seen.</summary>
    public (Entry Entry, List<string> Releases) Look(Entry entry, CancellationToken cancel = default)
    {
        List<string> releases;
        Dictionary<string, string> ids;
        try { (releases, ids) = Ask(entry.Recipe, cancel, entry.Choices, [entry.Waiting?.Version, entry.Installed?.Version, entry.Previous?.Version]); }
        catch (Problem) when (SourceCheck.Gone(entry.Recipe.Source, cancel))
        {
            entry = Change(entry, c => c with { Gone = c.Gone ?? DateTimeOffset.UtcNow });
            throw new Problem(Lang.Library.ProjectGone(entry.Recipe.Name, new Uri(entry.Recipe.Source).Host));
        }
        DateTimeOffset now = DateTimeOffset.UtcNow;
        entry = Change(entry, c =>
        {
            // On the first look everything already there counts as old. From then on, each new release starts its own wait.
            Dictionary<string, DateTimeOffset> seen = new(c.Seen);
            foreach (string release in releases) seen.TryAdd(release, c.Checked == null ? DateTimeOffset.UnixEpoch : now);
            List<string> worth = Versions.Worth(seen, WaitDays(entry), now);
            foreach (string gone in seen.Keys.Where(k => !releases.Contains(k) || Versions.IsCode(k) && k != releases[0] && !worth.Contains(k)).ToList()) seen.Remove(gone);
            // Only ever added to. A release that's taken back and comes again as something else isn't a new one.
            Dictionary<string, string> first = new(c.Makers ? c.Prints : c.Ids);
            foreach (string release in releases) if (ids.TryGetValue(release, out string? id) && id.Length > 0) first.TryAdd(release, id);
            c = c with { Checked = now, Gone = null, Latest = Versions.Latest(releases, c.Betas) ?? releases[0], Seen = seen };
            return c.Makers ? c with { Prints = first } : c with { Ids = first };
        });
        return (entry, releases);
    }

    /// <summary>What an automatic check should build, or null. Follows the user's choice, the waiting period and earlier failures.</summary>
    public string? Due(Entry entry, List<string> releases, bool byHand)
    {
        if (entry.Folder.Away) return null; // There's no place to put it.
        if (entry.Choices.Version != null || entry.Choices.Install == Installs.Try && entry.Installed != null) return null; // Picked on purpose, so it stays. Or gone soon.
        string? next = byHand || Versions.Latest(releases, entry.Choices.Betas) is { } fix && Mends(entry, fix) ? Versions.Latest(releases, entry.Choices.Betas)
            : Versions.Ripe(releases, entry.Choices.Betas, entry.Choices.Seen, WaitDays(entry), DateTimeOffset.UtcNow);
        if (!byHand && Outdated(entry)) return null; // Someone is working on its code. Half a change is no good in a new version.
        if (next == null || next == entry.Choices.Skip || !byHand && entry.Choices.Failed == next) return null;
        if ((entry.Waiting ?? entry.Installed) is not { } have) return next;
        if (!byHand && Versions.IsCode(have.Version) && Versions.IsCode(next) && !Address.Local(entry.Recipe.Source) && DateTimeOffset.Now - have.Date < Rest) return null;
        return !Ours(entry, have) || Versions.Newer(have.Version, next) ? next : null;
    }

    // ---- Drives that Windows can't lock ----

    DriveGuard? guard;

    DriveGuard Watch(bool waits, Action<string> log) => guard = place.Guard = new(Settings.Drives.Keys, waits, log);

    /// <summary>The drives that the build of this SourceBK stands still for right now.</summary>
    public IReadOnlyList<OpenDrive> Held => guard?.Held ?? [];

    /// <summary>The drives that a build would stand still for.</summary>
    public IReadOnlyList<OpenDrive> InTheWay() => [.. OpenDrives.Now().Where(d => !Settings.Drives.ContainsKey(d.Id))];

    /// <summary>The user lets the build go on, although it could get at what's on these drives.</summary>
    public void GoOn() => guard?.GoOn();

    /// <summary>The user doesn't mind builds getting at this drive, also in the future. Or does again.</summary>
    public void Allow(OpenDrive drive, bool on = true)
    {
        Dictionary<string, string> drives = new(Settings.Drives);
        if (on) drives[drive.Id] = drive.Name; else drives.Remove(drive.Id);
        Settings = Settings with { Drives = drives };
        if (on && Held.All(d => drives.ContainsKey(d.Id))) guard?.GoOn();
        Interlocked.Increment(ref changes);
    }

    // ---- Building ----

    /// <summary>What a version that was built here was built from, if this PC still has that. Then it needs no internet and no project anymore.</summary>
    string? Here(Entry entry, string release) =>
        new[] { entry.Installed, entry.Previous, entry.Waiting }.FirstOrDefault(b => b?.Version == release && Ours(entry, b))?.Commit is not { Length: > 0 } commit ? null
            : entry.Choices.Makers ? Makers.Kept(entry.Folder, commit) != null ? commit : null : builder.SourceOf(entry.Recipe).Has(entry.Recipe.Source, commit, entry.Folder.Source, entry.Folder.Given) ? commit : null;

    /// <summary>True if this version can't be built with what's on this PC: its source isn't here, or a tool that it needs.</summary>
    public bool Loads(Entry entry, string? release)
    {
        entry = Now(entry);
        bool source = !Address.Local(entry.Recipe.Source) && !(!string.IsNullOrEmpty(release) && (entry.Waiting?.Version == release || entry.Previous?.Version == release && Ours(entry, entry.Previous) || Here(entry, release) != null));
        return source || !entry.Choices.Makers && entry.Recipe.For(System) is { } build && Tools.Needed(build.Tools).Count > 0;
    }

    /// <summary>The versions that can be had without the internet: finished ones, and those whose source is still here.</summary>
    public List<string> OnThisPc(Entry entry) =>
        [.. new[] { entry.Waiting, entry.Installed, entry.Previous }.Where(b => Ours(entry, b)).Select(b => b?.Version).OfType<string>().Distinct().Where(v => v == entry.Previous?.Version || Here(entry, v) != null)];

    /// <summary>How the build that's running gets on, or null if there's none.</summary>
    public Pace? Pace { get; private set; }

    /// <summary>Builds one release and installs it, or leaves it waiting while the program is open.</summary>
    public Outcome Build(Entry entry, string release, bool background, Action<Progress> say, Action<string>? also, CancellationToken cancel, bool again = false)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (entry.Folder.Away) throw new Problem(Lang.Moving.Away(entry.Recipe.Name, entry.Folder.Far!));
        bool makers = entry.Choices.Makers;
        if (!makers && entry.Choices.Approved != Builder.Print(entry.Recipe)) throw new Problem(Lang.Library.RecipeChanged(entry.Recipe.Name));
        if (!again && entry.Installed?.Version == release && Ours(entry, entry.Installed) && Same(entry, entry.Installed)) return Outcome.UpToDate;
        File.Delete(entry.Folder.Question); // If it still matters, it comes up again.
        File.Delete(entry.Folder.Stopped);
        void Stopped(string message) => Files.Write(entry.Folder.Stopped, Json.Text(new Stop { Release = release, Date = DateTimeOffset.Now, Part = builder.At.Part, Step = builder.At.Step, Command = builder.At.Command, Said = message }));
        using StreamWriter log = StartLog(entry.Folder);
        object gate = new();
        void Write(string line)
        {
            lock (gate) log.WriteLine($"{DateTime.Now:HH:mm:ss} {line}");
            also?.Invoke(line);
        }
        try
        {
            if (again || entry.Waiting?.Version != release || !Ours(entry, entry.Waiting) || !Same(entry, entry.Waiting))
            {
                ISource source = builder.SourceOf(entry.Recipe);
                bool gone = Versions.IsCode(release) && !source.KeepsOld; // Of a zip or a folder there's only what it is now.
                if (!makers) source.Hold([.. new[] { entry.Installed, entry.Previous, entry.Waiting }.Where(b => b?.File == null).Select(b => b?.Commit).OfType<string>()], entry.Folder.Given);
                // Steps that were worked out differ from version to version, and that's how it should be.
                if (!again && entry.Previous?.Version == release && Ours(entry, entry.Previous) && (entry.Recipe.Type != null || gone || Same(entry, entry.Previous, false)))
                {
                    // The version from before is still here, so there's nothing to build.
                    Write($"{Versions.Pretty(release)} is still here");
                    Keep.DropOwn(entry.Folder.Previous, entry.Previous); // Copies. The current ones are in the app folder.
                    Files.Delete(entry.Folder.Fresh);
                    Files.Retry(() => Directory.Move(entry.Folder.Previous, entry.Folder.Fresh));
                }
                else
                {
                    string? here = Here(entry, release);
                    bool whole = !makers && Builder.Fresh(entry.Folder, release);
                    Times times = Times.Of(entry.Folder);
                    Pace pace = Pace = new(makers ? null : whole ? times.Whole : times.Quick);
                    Action<Progress> tell = say;
                    say = p => { pace.Take(p); tell(p); };
                    if (!makers) Share(entry, Write);
                    if (OpenDrives.Now().Where(d => Settings.Drives.ContainsKey(d.Id)).ToList() is { Count: > 0 } open) Write(Lang.Check.NotLocked(OpenDrive.Names(open)));
                    Power.StayAwake(true);
                    using DriveGuard watch = Watch(!background, line => { Write(line); say(new(line)); });
                    void Go()
                    {
                        // What's here already was looked at when it came. For anything else, the project is asked first.
                        if (makers)
                        {
                            if (here == null) entry = Kept(entry, release, Write, cancel);
                            (MakersRelease? from, MakersFile? file) = here == null ? Offered(entry, release, Write, cancel) : (null, null);
                            builder.Take(entry.Folder, entry.Recipe, release, from, file, entry.Choices, say, Write, cancel, here);
                            return;
                        }
                        if (here == null && gone) release = source.Newest(entry.Recipe.Source, null, [release], cancel);
                        if (here == null) entry = Kept(entry, release, Write, cancel);
                        builder.Build(entry.Folder, entry.Recipe, release, entry.Choices, background ? Settings.Processor : "full", say, Write, cancel, entry.Recipe.Type == null ? null : files => { (entry, Recipe recipe) = Fresh(entry, release, files); return recipe; }, here);
                    }
                    try
                    {
                        try { Go(); }
                        catch (Damaged ex) { Write(ex.Message); here = null; Go(); }
                    }
                    finally { Power.StayAwake(false); guard = place.Guard = null; }
                    if (!makers && builder.Included is { Count: > 0 } had)
                    {
                        entry = Change(entry, c => c with { Fixes = [.. c.Fixes.Where(f => !had.Exists(h => h.Id == f.Id))] });
                        Fixes.Tidy(entry.Folder, entry.Choices.Fixes);
                        foreach (Fix fix in had) History.Add(new() { What = Did.Merged, Program = entry.Id, Name = entry.Recipe.Name, To = release, Fix = $"{fix.Called} {fix.Title}", Alone = Unattended });
                    }
                    // A build in the background, with less of the processor, says little about one that someone waits for.
                    Course course = pace.Course(!background || Settings.Processor == "full");
                    if (!makers && (course.Full || (whole ? times.Whole : times.Quick)?.Full != true))
                        try { Files.Write(entry.Folder.Times, Json.Text(whole ? times with { Whole = course } : times with { Quick = course })); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Write(ex.Message); } // Only good for guessing. The build is done.
                }
            }
            Change(entry, c => c with { Failed = null });
            return PutIn(entry, Write);
        }
        catch (Unanswered ex)
        {
            Write(ex.Message);
            Files.Write(entry.Folder.Question, Json.Text(ex.Question));
            Change(entry, c => c with { Failed = release }); // Asked once. Not every few hours.
            throw;
        }
        catch (BuildProblem ex)
        {
            Write(ex.Message);
            // Its parts wanted to run something, and that was left out. If they need it, this is why.
            if (!makers && Builder.Refused(entry.Folder) is { Count: > 0 } sites) Files.Write(entry.Folder.Question, Json.Text(new Question { Release = release, Sites = sites }));
            else if (!makers && Packages.Named(entry.Folder, entry.Recipe.For(System)?.Scripts) is { } scripts && scripts.Run != entry.Choices.Scripts) Files.Write(entry.Folder.Question, Json.Text(new Question { Release = release, Scripts = scripts.Run }));
            Change(entry, c => c with { Failed = release }); // Only tried again by hand, not every few hours.
            if (!makers) Stopped(ex.Message);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Write(ex is Problem ? ex.Message : ex.ToString());
            if (!makers && ex is Problem and not MissingTool && builder.At.Part != Stop.Source) Stopped(ex.Message); // Before that, it's about the internet, the room on the drive and such.
            throw;
        }
        finally
        {
            Pace = null;
            if (!Settings.KeepBuildFiles) Clear(entry.Folder);
            try { if (Storage.Fit(this, (long)Settings.SpaceLimit << 30, Write) is > 0 and var over) Write(Lang.Storage.StillOver(over)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Write(ex.Message); } // The build itself went as it went.
        }
    }

    /// <summary>
    /// A project can end up with someone else: handed over, sold, or because its old name was free and somebody took it.
    /// Everyone who had it then gets that one's next version. So before a new version is built, its site is asked whether
    /// it's still the same project with the same owner.
    /// </summary>
    Entry Kept(Entry entry, string release, Action<string> log, CancellationToken cancel)
    {
        if (!SourceCheck.Asks(entry.Recipe.Source)) return entry;
        if (SourceCheck.Ask(entry.Recipe.Source, cancel) is not { } now) { log("Its site didn't say who keeps this project."); return entry; }
        if (entry.Choices.Origin == null) return Change(entry, c => c with { Origin = now.Id, Keeper = now.Keeper });
        if (entry.Choices.Origin == now.Id) return entry;
        log($"The project was {entry.Choices.Origin} ({entry.Choices.Keeper}) and is {now.Id} ({now.Keeper}) now");
        throw new Unanswered(new() { Release = release, Origin = now.Id, Keeper = now.Keeper, Was = entry.Choices.Keeper }, Lang.Build.OtherKeeper(Versions.Pretty(release), entry.Choices.Keeper, now.Keeper));
    }

    /// <summary>
    /// Steps that SourceBK worked out by itself are worked out again from each version's own files. If the project makes them
    /// different from all that the user has seen, for example with another script or a download from somewhere else, the user
    /// is asked first.
    /// </summary>
    (Entry Entry, Recipe Recipe) Fresh(Entry entry, string release, IReadOnlyList<string> files)
    {
        Recipe recipe;
        if (entry.Choices.Steps == null && TypeBook.Known.All().TrueForAll(t => t.Name != entry.Recipe.Type) && SourceBK.Plugins.With(p => new TypeBook([p.Types]).All().Exists(t => t.Name == entry.Recipe.Type)) is { } off) throw new Problem(Lang.Plugins.NeededFor(entry.Recipe.Name, off.About.Name));
        try { recipe = TypeBook.Known.Work(Project.In(entry.Folder.Source, entry.Recipe.Source, release, files), System); }
        catch (Problem) when (entry.Choices.Steps != null) { recipe = entry.Recipe; } // Then the user's steps are all that's needed.
        recipe = recipe with { Name = entry.Recipe.Name, Summary = entry.Recipe.Summary, Category = recipe.Category.Count > 0 ? recipe.Category : entry.Recipe.Category, Tags = entry.Recipe.Tags, Opens = entry.Recipe.Opens };
        if (entry.Choices.Steps is { } own) recipe = own.Into(recipe, System);
        if (!entry.Choices.Shapes.Contains(recipe.Shape(System))) throw new Unanswered(new() { Release = release, Steps = recipe }, Lang.Build.OtherSteps(Versions.Pretty(release)));
        string? scripts = recipe.For(System)?.Scripts is { } step && !Packages.Open(step) ? step.Run : null;
        if (scripts != null && entry.Choices.Scripts != null && scripts != entry.Choices.Scripts) throw new Unanswered(new() { Release = release, Scripts = scripts }, Lang.Build.OtherScripts(Versions.Pretty(release)));
        return (Add(recipe), recipe);
    }

    /// <summary>
    /// Looks at a project that has no recipe and works out how it could be built. Gets only the few files that say so.
    /// The result hasn't been tried by anyone, and it can be wrong. "code" looks at the newest code instead of the last release,
    /// and "wanted" at one exact version.
    /// </summary>
    public (Recipe Recipe, List<string> Releases) WorkOut(string link, Action<Progress> say, CancellationToken cancel, bool code = false, string? wanted = null)
    {
        Recipe ask = new() { Name = Lang.Library.ThisProject, Source = link };
        List<string> releases = Releases(ask, cancel, new() { Code = code });
        string release = wanted ?? Versions.Latest(releases, false) ?? releases[0];
        string folder = Path.Combine(Home.Root, "look");
        Files.Delete(folder);
        Directory.CreateDirectory(folder);
        try
        {
            Recipe recipe = TypeBook.Known.Work(Project.In(folder, link, release, builder.SourceOf(ask).Peek(link, release, folder, TypeBook.Known.Wanted(), say, cancel)), System);
            return (recipe with { Name = Free(recipe.Name, link) }, releases);
        }
        finally { Files.Delete(folder); }
    }

    /// <summary>
    /// People also build their own copy of a program they have already, for example one they changed. It gets a name of its
    /// own, so the two live next to each other.
    /// </summary>
    string Free(string name, string link)
    {
        string[] parts = Address.Local(link) ? [] : new Uri(link).AbsolutePath.Trim('/').Split('/');
        string whose = parts.Length > 1 && !Address.Archive(link) ? parts[^2] : Lang.Library.MyCopy;
        for (int i = 0; ; i++)
        {
            string tried = i == 0 ? name : i == 1 ? $"{name} ({whose})" : $"{name} ({whose} {i})";
            if (Find(new Recipe { Name = tried }.Id) is not { } there || there.Recipe.Source == link) return tried;
        }
    }

    /// <summary>Runs a command inside a program's sandbox, with the same tools and folders its steps get.</summary>
    public int Inside(Entry entry, string command, Action<string> log, CancellationToken cancel)
    {
        using FileStream only = OnlyOne();
        using DriveGuard watch = Watch(true, log);
        try { return builder.Inside(entry.Folder, entry.Recipe, entry.Installed?.Version ?? entry.Choices.Latest ?? "0", entry.Choices, command, log, cancel); }
        finally { guard = place.Guard = null; }
    }

    /// <summary>A build only counts as the same if the recipe and the chosen parts are the same too.</summary>
    static bool Same(Entry entry, Built built, bool edits = true) => entry.Choices.Makers ? built.File != null && (entry.Choices.Like == null || Makers.Like(built.File) == entry.Choices.Like) :
        built.Recipe == Builder.Print(entry.Recipe) && (!edits || built.Edits == Edits.Print(entry.Folder) && Fixes.Print(built.Fixes) == Fixes.Print(entry.Choices.Fixes)) && entry.Recipe.Options.All(o => built.Options.GetValueOrDefault(o.Key) == entry.Choices.Options.GetValueOrDefault(o.Key, o.Value.Default));

    string BusyFile => Path.Combine(Home.Root, "busy");

    /// <summary>True while any SourceBK is building or moving something. The file goes away by itself, even after a crash.</summary>
    public bool Busy => File.Exists(BusyFile);

    /// <summary>Nothing of it was ever built, so whatever is being built right now has nothing to do with it.</summary>
    static bool Untouched(ProgramFolder f) => !Directory.Exists(f.App) && !Directory.Exists(f.Fresh) && !Directory.Exists(f.Previous) && !Directory.Exists(f.Work);

    /// <summary>The window and the background check can both want to build. Only one may.</summary>
    FileStream OnlyOne()
    {
        if (Coming != null) throw new Problem(Lang.Library.Busy); // Something is being downloaded for the build after the one that just ended.
        try { return new(BusyFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Library.Busy); }
    }

    static StreamWriter StartLog(ProgramFolder folder)
    {
        // The last three builds can still be read.
        if (File.Exists(folder.Log + ".old")) File.Move(folder.Log + ".old", folder.Log + ".older", true);
        if (File.Exists(folder.Log)) File.Move(folder.Log, folder.Log + ".old", true);
        return new(new FileStream(folder.Log, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    }

    // ---- Swapping ----

    public static bool Running(Entry entry)
    {
        if (entry.Exe == null) return false;
        string folder = entry.Folder.App;
        foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(entry.Exe)))
            using (process)
            {
                try { if (process.MainModule?.FileName is { } file && Files.Inside(folder, Drives.Real(file))) return true; }
                catch (Exception ex) when (ex is global::System.ComponentModel.Win32Exception or InvalidOperationException) { } // Ended meanwhile, or not ours to look at.
            }
        return false;
    }

    /// <summary>Puts a finished build in place. Does nothing while the program is open, so no work is ever interrupted.</summary>
    public Outcome Swap(Entry entry)
    {
        if (entry.Folder.Away) return Outcome.Waiting;
        FileStream only;
        try { only = OnlyOne(); }
        catch (Problem) { return Outcome.Waiting; }
        using (only) return PutIn(entry, null);
    }

    Outcome PutIn(Entry entry, Action<string>? log)
    {
        ProgramFolder f = entry.Folder;
        Recover(f);
        entry = Now(entry);
        if (entry.Waiting == null) return Outcome.UpToDate;
        Happened done = Versioned(entry, entry.Waiting);
        if (Running(entry) || Extensions.Using(entry).Count > 0) return Outcome.Waiting;
        // The same version once more only takes the place of itself. The one before stays, or there'd be nothing to go back to.
        bool same = entry is { Installed: { } now, Previous: { } before } && now.Version == entry.Waiting.Version && Ours(entry, now) && Ours(entry, entry.Waiting) && (before.Version != now.Version || (before.File == null) != (now.File == null));
        string old = same ? f.Replaced : f.Previous;
        try
        {
            SaveSettings(entry, entry.Installed == null || Versions.Newer(entry.Installed.Version, entry.Waiting.Version) ? Saved.Update : Saved.Back, log);
            // Files of the user's come along, also those that stayed when it was uninstalled before.
            if (Directory.Exists(f.App)) Keep.CopyOwn(f.App, entry.Installed ?? new(), f.Fresh, entry.Waiting);
            if (entry is { Installed: null, Choices: { TakeSettings: true, Own: { } own } } && !Directory.Exists(Path.Combine(f.Fresh, Apart.Folder))) Take(entry, own, Path.Combine(f.Fresh, Apart.Folder), log);
            Carry.Dress(f.Fresh, entry.Recipe.Name, entry.Choices);
            // The user's icon goes in before anyone sees this version. Without it, it's still the program they wanted.
            try { Own.Dress(f.Fresh, entry.Waiting, f, entry.Choices); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { if (log != null) log($"The icon couldn't go in: {ex.Message}"); }
            Files.Delete(old);
            if (Directory.Exists(f.App)) Directory.Move(f.App, old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { return Outcome.Waiting; } // Something in it is still open.
        try { Files.Retry(() => Directory.Move(f.Fresh, f.App)); }
        catch
        {
            Recover(f);
            throw;
        }
        Keep.MoveLinks(old, f.App);
        if (same) Recover(f);
        entry = Change(entry, c => c with { Since = DateTimeOffset.UtcNow, Closes = 0, Closed = [], Odd = [], Looked = null, Holes = [] }); // What the one before did says nothing about this one.
        if (entry.Choices.Bring is { } bring) entry = Bring(entry, bring, log);
        Put(entry, done);
        log?.Invoke($"Installed {Versions.Pretty(entry.Installed!.Version)}");
        if (File.Exists(Home.Projects)) Hold(); // This may be the version that a project needs.
        if (entry.Choices.Install != Installs.Zip) return Outcome.Installed;
        string zip = Packed(entry, null);
        if (log != null) log($"Packed it into {zip}");
        return Outcome.Installed;
    }

    /// <summary>Saves a program's settings before another version gets to them. That it didn't work is no reason not to update.</summary>
    static void SaveSettings(Entry entry, string why, Action<string>? log)
    {
        if (entry.Choices.NoBackups) return;
        try
        {
            if (Backups.Save(entry, why) == null) return;
            Backups.Tidy(entry.Folder);
            if (log != null) log($"Saved the settings: {Backups.List(entry.Folder)[0].About.Files} files");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { if (log != null) log($"The settings couldn't be saved: {ex.Message}"); }
    }

    /// <summary>Saves a program's settings because the user wants that. False if nothing has changed since the last time.</summary>
    public bool SaveSettings(Entry entry)
    {
        string? name;
        try { name = Backups.Save(Now(entry), Saved.ByHand); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Backups.CouldntSave(ex.Message)); }
        Backups.Tidy(entry.Folder);
        Interlocked.Increment(ref changes);
        return name != null;
    }

    /// <summary>Puts saved settings back, unless the program is open. It would write its own over them when it closes.</summary>
    public int RestoreSettings(Entry entry, string name)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (Running(entry)) throw new Problem(Lang.Backups.CloseFirst(entry.Recipe.Name));
        string? last = SourceBK.Backups.List(entry.Folder).FirstOrDefault(b => b.About.Why == Saved.Undo).Name;
        int count = Backups.Restore(entry, name);
        string? was = SourceBK.Backups.List(entry.Folder).FirstOrDefault(b => b.About.Why == Saved.Undo).Name;
        History.Add(new() { What = Did.Settings, Program = entry.Id, Name = entry.Recipe.Name, Saved = was == last ? null : was });
        Change(entry, c => c with { Settled = Backups.List(entry.Folder).FirstOrDefault().Name }); // That was the user's decision, if there was one to make.
        Interlocked.Increment(ref changes);
        return count;
    }

    /// <summary>If the PC lost power between the two moves above, brings the old version back.</summary>
    static void Recover(ProgramFolder f)
    {
        try { Tidy(f); } catch (Problem) { } // Still open. The next time, then.
        if (Directory.Exists(f.Replaced) && !Directory.Exists(f.App)) Files.Retry(() => Directory.Move(f.Replaced, f.App));
        try { Files.Delete(f.Replaced); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { } // Something still looks at it. The next time will do.
        if (!Directory.Exists(f.App) && Directory.Exists(f.Previous)) Files.Retry(() => Directory.Move(f.Previous, f.App));
    }

    /// <summary>
    /// Starts a program the way Explorer would, in the user's documents folder, with a file of theirs if there's one. Throws
    /// NotOurs if its files aren't what was installed, unless the user is "sure".
    /// </summary>
    public void Open(Entry entry, string? file = null, bool sure = false)
    {
        if (entry.Folder.Away) throw new Problem(Lang.Moving.Away(entry.Recipe.Name, entry.Folder.Far!));
        if (entry.Installed is { Brief: true } && entry.Choices.Locked != null) entry = Now(entry); // The library's pages have programs without their lists of files.
        if (Kinds.Used(entry.Kind) && entry.Installed != null && file == null)
        {
            if (entry.Kind == Kinds.Web)
            {
                if (Settings.CheckFiles && !sure && LookOver(entry) is { Count: > 0 } other) throw new NotOurs(entry.Recipe.Name, other);
                Browse(Serve(entry));
                Change(entry, c => c with { Opened = DateTimeOffset.UtcNow });
                return;
            }
            // A browser, Windows' own window for fonts, or the folder.
            if (entry.Kind == Kinds.Extension && (Extensions.Loaded(entry).Concat(Browser.Here())).FirstOrDefault() is { } browser) browser.Start();
            else using (Process.Start(new ProcessStartInfo(entry.Kind == Kinds.Font && FontDestination.Of(entry) is [var first, ..] ? Path.Combine(entry.Folder.App, first.File) : entry.Kind == Kinds.AddOn && AddonDestination.In(entry).Find(Directory.Exists) is { } place ? place : entry.Folder.App) { UseShellExecute = true })) { }
            Change(entry, c => c with { Opened = DateTimeOffset.UtcNow });
            return;
        }
        if (Settings.CheckFiles && !sure && entry.Installed != null && LookOver(entry) is { Count: > 0 } odd) throw new NotOurs(entry.Recipe.Name, odd);
        if (entry.Exe == null || !File.Exists(entry.Exe)) throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        if (Opening.Needed(entry.Exe)) { Hand(entry, sure); return; }
        if (entry.Kind == Kinds.Command)
        {
            using (Process.Start(Terminal(entry))) { }
            Change(entry, c => c with { Opened = DateTimeOffset.UtcNow });
            return;
        }
        if (!Own.Fits(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices)) Dress(entry); // It was open when its icon was changed.
        List<(string Name, string Value)> told = [.. Apart.Variables(entry)];
        ProcessStartInfo info = new(entry.Exe) { UseShellExecute = told.Count == 0, WorkingDirectory = StartIn(entry), Arguments = $"{Apart.Arguments(entry)}{(file == null ? "" : $" \"{file}\"")}".Trim() };
        foreach ((string name, string value) in told) info.Environment[name] = value;
        if (entry.Choices.Own != null) Directory.CreateDirectory(Apart.At(entry));
        // Settings that weren't there before a program was tried go again with it.
        bool none = entry.Choices is { Install: Installs.Try, Own: null, Opened: null } && SourceBK.Backups.Usual(entry).Count == 0;
        try { if ((entry.Choices.Locked != null ? Locking.Start(entry, file, info.WorkingDirectory) : Process.Start(info)) is { } started) Mind(entry, started); }
        catch (global::System.ComponentModel.Win32Exception ex) { throw new Problem(ex.NativeErrorCode == AppControl.Blocked ? Lang.Build.NotAllowed(entry.Recipe.Name) : Lang.Library.CouldntOpen(entry.Recipe.Name, ex.Message)); }
        Change(entry, c => c with { Opened = DateTimeOffset.UtcNow, NoSettings = c.NoSettings || none });
    }

    // ---- Programs that keep closing ----

    /// <summary>Some programs catch their own crashes, and then Windows doesn't write them down. While SourceBK is open, it sees how those that it has opened end.</summary>
    async void Mind(Entry entry, Process process)
    {
        using (process)
        {
            int code;
            try { await process.WaitForExitAsync(); code = process.ExitCode; }
            catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception) { return; } // It handed over to one that was open already.
            if (entry.Choices.Locked != null) try { await Leave(entry); } catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { }
            try { Ended(entry, code, DateTimeOffset.UtcNow); }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { }
        }
    }

    internal void Ended(Entry entry, int code, DateTimeOffset now)
    {
        if (Trial.Crash(code) && Find(entry.Id, true) is { Installed: { } have } && have.Version == entry.Installed?.Version)
        {
            Change(entry, c => c with { Closed = [.. c.Closed.TakeLast(19), now] });
            Watch(now);
        }
    }

    /// <summary>True if the version in use keeps closing by itself, there's another one to go back to, and the user hasn't said that it's fine.</summary>
    public static bool Shaky(Entry entry) => entry is { Installed: { } have, Previous: not null } && entry.Choices.Closes >= Crashes.Many && entry.Choices.Calm != have.Version;

    /// <summary>
    /// Looks up which programs have closed by themselves since their version went in. Returns the ones that weren't known to
    /// keep doing so.
    /// </summary>
    public List<Entry> Watch(DateTimeOffset now)
    {
        List<Entry> fresh = [], all = [.. Programs().Where(p => p.Installed != null)];
        bool wanted = Settings.OfferPrevious;
        if (all.Count == 0 || !wanted && !all.Exists(p => p.Choices.Closes > 0)) return fresh;
        IReadOnlyList<(string File, DateTimeOffset When)> crashes = wanted ? Crashes.Read(now - 2 * Crashes.Recent) : [];
        foreach (Entry entry in all)
        {
            int count = wanted ? Crashes.Count([.. crashes.Where(c => Files.Inside(entry.Folder.App, c.File)).Select(c => c.When), .. entry.Choices.Closed], entry.Choices.Since ?? entry.Installed!.Date, now) : 0;
            if (count == entry.Choices.Closes) continue;
            Entry changed = Change(entry, c => c with { Closes = count });
            if (Shaky(changed) && !Shaky(entry)) fresh.Add(changed);
        }
        return fresh;
    }

    /// <summary>
    /// Gets everything ready for going back from a version that doesn't work. That one isn't offered again, but the next one
    /// is. Returns the version to build, which takes no building if it's still here.
    /// </summary>
    public string GoBack(ref Entry entry)
    {
        string before = entry.Previous?.Version ?? throw new Problem(Lang.Command.NoEarlier(entry.Recipe.Name)), bad = entry.Installed!.Version;
        if (FromHere(entry, entry.Previous) && !Ours(entry, entry.Previous))
        {
            bool newest = entry.Choices.Version == null && entry.Choices.Latest == before;
            entry = Take(entry, !entry.Choices.Makers, entry.Previous.File == null ? null : Makers.Like(entry.Previous.File)); // It was built here and the newer one wasn't, or the other way around.
            entry = Change(entry, c => c with { Version = newest ? null : before });
            return before;
        }
        if (!Ours(entry, entry.Previous))
        {
            (entry, string? build) = PointBack(entry); // The one before came from another address, and so does what comes after it.
            return build ?? entry.Installed!.Version;
        }
        entry = Change(entry, c => c with { Version = c.Version == null ? null : before, Skip = bad, Passed = false });
        return before;
    }

    /// <summary>A newer version that's out and that the user doesn't want, by their own choice or because the one before was better.</summary>
    public static string? Skipped(Entry entry) =>
        entry.Choices.Version == null && entry.Choices.Skip is { } not && not == entry.Choices.Latest && entry.Installed != null && not != entry.Installed.Version ? not : null;

    /// <summary>Doesn't offer a version anymore. What SourceBK wanted to know about it doesn't matter then. The next one is offered again.</summary>
    public Entry Pass(Entry entry, string release)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (entry.Waiting?.Version == release) Files.Delete(entry.Folder.Fresh);
        File.Delete(entry.Folder.Question);
        return Change(entry, c => c with { Skip = release, Passed = true, Failed = null });
    }

    public Entry Unpass(Entry entry) => Change(entry, c => c with { Skip = null, Passed = false });

    // ---- How it's installed ----

    /// <summary>
    /// Makes a program portable, or a normal one again, and right away if it's there already. Its settings go into its folder
    /// if it can be told so, beginning with a copy of what it had.
    /// </summary>
    public Entry Install(Entry entry, string? how)
    {
        using FileStream? only = Untouched(entry.Folder) ? null : OnlyOne();
        entry = Now(entry);
        if (entry.Choices.Install == how) return entry;
        if (entry.Installed != null && Running(entry)) throw new Problem(Lang.Library.CloseFirst(entry.Recipe.Name));
        // One that was only there to try keeps the settings it has by now.
        OwnSettings? own = entry.Choices.CopyOf != null || how is Installs.Portable or Installs.Try || how == null && entry.Choices.Install == Installs.Try ? entry.Choices.Own ?? (how == null ? null : Apart.Way(entry.Recipe, System)) : null;
        bool take = own != null && entry.Choices.Own == null && !Directory.Exists(Apart.At(entry)) && how != Installs.Try;
        if (take && entry.Installed != null) Take(entry, own!, Apart.At(entry), null);
        entry = Change(entry, c => c with { Install = how, Own = own, TakeSettings = take && c.Install == null && !Directory.Exists(entry.Folder.App), NoSettings = false });
        if (entry.Installed == null) return entry;
        Carry.Dress(entry.Folder.App, entry.Recipe.Name, entry.Choices);
        entry = Now(entry);
        Put(entry);
        return entry;
    }

    /// <summary>Copies the settings that a program, or the one it's another version of, has right now.</summary>
    void Take(Entry entry, OwnSettings own, string to, Action<string>? log)
    {
        Entry from = entry.Choices.CopyOf is { } first && Find(IdOf(first)) is { } there ? there : entry;
        int count = Apart.Take(from.Choices.Own != null ? SourceBK.Backups.Places(from) : SourceBK.Backups.Usual(from), own, to);
        log?.Invoke($"Copied {count} files with settings");
        if (entry.Choices.TakeSettings) Change(entry, c => c with { TakeSettings = false });
    }

    static string IdOf(string name) => new Recipe { Name = name }.Id;

    /// <summary>What another version of a program would be called, next to the one that's there.</summary>
    public string NameBeside(Entry entry, string which)
    {
        string name = entry.Choices.CopyOf ?? entry.Recipe.Name, plain = which.Length > 0 && char.IsAsciiDigit(which[0]) ? $"{name} {which}" : $"{name} ({which})";
        for (int i = 1; ; i++) if ((i == 1 ? plain : $"{plain} {i}") is var tried && Find(IdOf(tried)) == null) return tried;
    }

    /// <summary>
    /// Adds another version of a program next to the one that's there. It's built the same way and from the same source, which
    /// the user has seen already. From then on it's a program of its own.
    /// </summary>
    public Entry Beside(Entry entry, string name, bool take, Func<Choices, Choices> pick)
    {
        entry = Now(entry);
        Recipe recipe = entry.Recipe with { Name = name.Trim() };
        if (recipe.Id.Length is 0 or > 60 || recipe.Name.Length > 60 || recipe.Name.Any(char.IsControl)) throw new Problem(Lang.Installing.BadName);
        if (Find(recipe.Id) != null) throw new Problem(Lang.Installing.Taken(recipe.Name));
        ProgramFolder folder = Home.Program(recipe.Id);
        if (File.Exists(folder.Kept)) File.Delete(folder.Kept); // What was picked for one that had this name before.
        Choices had = entry.Choices;
        OwnSettings? own = had.Own ?? Apart.Way(entry.Recipe, System);
        Entry made = Add(recipe);
        if (Own.Icon(entry) is { } icon)
        {
            Directory.CreateDirectory(folder.Own);
            File.Copy(icon, Path.Combine(folder.Own, Path.GetFileName(icon)), true);
        }
        return Change(made, c => pick(c with
        {
            CopyOf = had.CopyOf ?? entry.Recipe.Name, Own = own, TakeSettings = take && own != null, SettingsAt = had.SettingsAt, NoBackups = had.NoBackups,
            Options = new(had.Options), Steps = had.Steps, Shapes = [.. had.Shapes.Union(c.Shapes)], Scripts = had.Scripts, Sites = [.. had.Sites], Origin = had.Origin, Keeper = had.Keeper, Ids = new(had.Ids),
            Auto = had.Auto, WaitDays = had.WaitDays, Betas = had.Betas, Icon = had.Icon, IconInside = had.IconInside, Arguments = had.Arguments, StartIn = had.StartIn,
            NotOpens = [.. entry.Recipe.Opens], // A double click still opens the one that did before.
        }));
    }

    /// <summary>The source of a program that's here twice doesn't have to be downloaded twice.</summary>
    void Share(Entry entry, Action<string> log)
    {
        if (entry.Choices.CopyOf is not { } first || Directory.Exists(entry.Folder.Given) || Find(IdOf(first), true) is not { } there || there.Recipe.Source != entry.Recipe.Source || !Directory.Exists(there.Folder.Given)) return;
        string part = entry.Folder.Given + ".part";
        try
        {
            Files.Delete(part);
            Files.Copy(there.Folder.Given, part);
            Directory.Move(part, entry.Folder.Given);
            log(Lang.Installing.FromCopy(first));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log(ex.Message); Files.Delete(part); } // Then it's downloaded.
    }

    /// <summary>Other programs that use the same settings, by name.</summary>
    public List<string> Sharing(Entry entry)
    {
        if (entry.Choices.Own != null || SourceBK.Backups.Places(entry) is not { Count: > 0 } places) return [];
        return [.. Programs().Where(p => p.Id != entry.Id && p.Installed != null && p.Choices.Own == null && SourceBK.Backups.Places(p).Intersect(places, Files.Names).Any()).Select(p => p.Recipe.Name)];
    }

    /// <summary>Puts the program into a zip for another PC: into this folder, or else the downloads. Returns where it is.</summary>
    public string Pack(Entry entry, string? folder = null)
    {
        using FileStream only = OnlyOne();
        return Packed(Now(entry), folder);
    }

    string Packed(Entry entry, string? folder)
    {
        string file = Carry.Zip(Now(entry), folder ?? Place.Downloads);
        Change(entry, c => c with { Packed = file });
        return file;
    }

    /// <summary>
    /// Removes the programs that were only there to be tried, once they were opened and closed again. What they saved goes to
    /// the Recycle Bin. Returns their names.
    /// </summary>
    public List<(string Id, string Name)> Sweep()
    {
        List<(string, string)> gone = [];
        foreach (Entry entry in Programs().Where(p => p.Choices is { Install: Installs.Try, Opened: { } opened } && p.Kind != Kinds.Command && !Kinds.Used(p.Kind) && DateTimeOffset.UtcNow - opened > Settled))
        {
            if (InUse(entry.Folder.App)) continue;
            try { Remove(entry, new() { Settings = entry.Choices.Own != null || entry.Choices.NoSettings, Own = true }); }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { continue; } // Next time, then.
            gone.Add((entry.Id, entry.Recipe.Name));
        }
        return gone;
    }

    /// <summary>A program that was just started may not be seen yet.</summary>
    internal static TimeSpan Settled { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>True if anything runs from this folder, whatever it's called.</summary>
    internal static bool InUse(string folder)
    {
        foreach (Process process in Process.GetProcesses())
            using (process)
            {
                try { if (process.Id > 4 && process.MainModule?.FileName is { } file && Files.Inside(folder, Drives.Real(file))) return true; }
                catch (Exception ex) when (ex is global::System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        return false;
    }

    /// <summary>The folder a program is started in: the one the user chose, or their documents.</summary>
    public static string StartIn(Entry entry) => entry.Choices.StartIn is { } chosen && Directory.Exists(chosen) ? chosen : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <summary>Changes how a program is started, or which files it opens. Its shortcuts follow.</summary>
    public Entry Launch(Entry entry, Func<Choices, Choices> change)
    {
        entry = Change(entry, change);
        if (entry.Installed != null) Put(entry);
        return entry;
    }

    /// <summary>Gives a program the user's own icon: in the library, on its shortcuts and in the program itself.</summary>
    public Entry Wear(Entry entry, byte[] icon)
    {
        string name = Own.Add(entry.Folder, icon);
        entry = Wear(entry, c => c with { Icon = name });
        Own.Tidy(entry.Folder);
        return entry;
    }

    /// <summary>Goes back to the original icon, or to the user's own from before, or takes it out of the program file.</summary>
    public Entry Wear(Entry entry, Func<Choices, Choices> change)
    {
        entry = Launch(entry, change);
        Dress(entry);
        foreach (IDestination destination in destinations.Where(d => d.Handles(entry))) destination.Refresh();
        return Now(entry);
    }

    /// <summary>
    /// Sees to it that the program file has the icon it should have. False if that has to wait, because the program is open or
    /// something is being built. It's tried again when the program is opened, updated or looked at.
    /// </summary>
    public bool Dress(Entry entry)
    {
        if (Own.Fits(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices)) return true;
        FileStream only;
        try { only = OnlyOne(); }
        catch (Problem) { return false; }
        using (only)
        {
            entry = Now(entry);
            if (Running(entry)) return false;
            try { Own.Dress(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { return false; }
            Interlocked.Increment(ref changes);
            return true;
        }
    }

    /// <summary>Compares every file of a program with what was built. "own" are files that the user or the program itself put there.</summary>
    public static (List<string> Changed, List<string> Missing, int Own, int Same) Inspect(Entry entry, CancellationToken cancel = default)
    {
        List<string> changed = [], missing = [];
        int same = 0;
        if (entry.Installed is not { } built) return (changed, missing, 0, 0);
        string app = entry.Folder.App;
        Changed worn = Own.Of(app);
        Swapped swapped = Swaps.In(app);
        foreach ((string file, string print) in built.Files)
        {
            cancel.ThrowIfCancellationRequested();
            string at = Path.Combine(app, file.Replace('/', Path.DirectorySeparatorChar));
            // With the user's icon in it, the program file is another one. Then its original has to be whole, and the changed one as it was made.
            bool dressed = worn.File != null && Files.Names.Equals(worn.File.Replace('\\', '/'), file);
            if (!File.Exists(at)) missing.Add(file);
            else if (swapped.Files.TryGetValue(file, out string? theirs)) { if (Files.Hash(at) != theirs || Files.Hash(Swaps.Original(app, file)) != print) changed.Add(file); else same++; }
            else if (dressed ? Files.Hash(at) != worn.Sha256 || Files.Hash(Own.Original(app, worn.File!)) != print : Files.Hash(at) != print) changed.Add(file);
            else same++;
        }
        return (changed, missing, Keep.Others(app, built).Count, same);
    }

    /// <summary>Removes a program, and what else the user wants gone. Returns the folder with the user's own files if there are still any in it, otherwise null.</summary>
    public string? Remove(Entry entry, Parting? what = null)
    {
        what ??= new();
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (Running(entry)) throw new Problem(Lang.Library.CloseFirst(entry.Recipe.Name));
        if (File.Exists(Web.Note(entry.Folder))) Close(entry);
        // What's the user's goes first, into the Recycle Bin. If that doesn't work, everything is still there.
        List<string> theirs = [];
        if (what.Settings && Sharing(entry).Count == 0) theirs.AddRange(SourceBK.Backups.Places(entry));
        List<Trace> before = [.. Traces(entry), .. theirs.Select(p => new Trace(Trace.Settings, p))];
        if (what.Own) theirs.AddRange([.. Theirs(entry).Select(f => Path.Combine(entry.Folder.App, f)), Locking.Beside(entry.Folder), Locking.Before(entry.Folder)]);
        if (Directory.Exists(Locking.Home(entry.Folder))) Files.Unlink(Locking.Home(entry.Folder)); // Nothing in there leads to the user's own folders anymore.
        Files.Recycle(theirs);
        if (entry.Choices.Locked is { } locked)
        {
            Locking.Leave(entry.Folder);
            Locking.Exit(entry);
            Locking.Return(entry.Folder);
            foreach (string folder in locked.Folders) try { Locking.Shut(entry.Folder, folder); } catch (Problem) { } // There's no program anymore that could go there.
        }
        if (!what.Choices)
        {
            // Not what only made sense for this copy: what's out, and which version didn't build.
            Choices picked = entry.Choices with { Failed = null, Checked = null, Latest = null, Seen = [], Settled = null, Opened = null, Install = null, Own = null, Locked = null, Packed = null };
            Files.Write(entry.Folder.Kept, Json.Text(new Kept { Name = entry.Recipe.Name, Source = entry.Recipe.Source, Date = DateTimeOffset.UtcNow, Choices = picked }));
        }
        foreach (IDestination destination in destinations.Where(d => d.Placed(entry))) destination.Remove(entry);
        if (entry.Installed != null) Remember(entry, before, [.. destinations.SelectMany(d => d.Traces(entry))], new() { What = Did.Removed, From = entry.Installed.Version, Source = entry.Recipe.Source });
        Interlocked.Increment(ref changes);
        ProgramFolder f = entry.Folder;
        bool empty = entry.Installed == null || Keep.RemoveOurs(f.App, entry.Installed), own = Locking.Left(f);
        if (!own) Files.Delete(f.Locked);
        foreach (string folder in new[] { f.Fresh, f.Previous, f.Replaced }) Files.Delete(folder);
        if (what.Build) foreach (string folder in new[] { f.Work, f.Given }) Files.Delete(folder);
        if (what.Choices) { Files.Delete(f.Own); File.Delete(f.Kept); }
        if (what.Saved) Files.Delete(f.Backups);
        if (what.Build) place.Forget(f);
        if (what.Choices && Settings.Collections.Exists(c => c.Programs.Contains(f.Id))) Settings = Settings with { Collections = [.. Settings.Collections.Select(c => c with { Programs = [.. c.Programs.Where(p => p != f.Id)] })] };
        foreach (string file in new[] { f.Recipe, f.Choices, f.Question, f.Stopped, f.Before, f.Times, Path.Combine(f.Root, "problems.json"), f.Log, f.Log + ".old", f.Log + ".older" }) File.Delete(file);
        if (f.Far != null && (!Directory.Exists(f.Far) || Files.List(f.Far).Count == 0)) { Vacate(f.Far); f.Point(null); }
        if (what is { Build: true, Choices: true, Saved: true } && empty && !own) Files.Delete(f.Root);
        return !empty ? f.App : own ? Locking.Used(f) ? Locking.Home(f) : f.Locked : null;
    }

    /// <summary>Files in a program's folder that didn't come with it, but from the user or the program itself. Without its settings, if those are in there.</summary>
    public static List<string> Theirs(Entry entry) => entry.Installed == null ? []
        : entry.Choices.Own == null ? Keep.Others(entry.Folder.App, entry.Installed) : [.. Keep.Others(entry.Folder.App, entry.Installed).Where(f => !f.StartsWith(Apart.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))];

    /// <summary>Deletes what was kept of removed programs, but not files of the user's. For when SourceBK itself goes.</summary>
    public void DropKept()
    {
        using FileStream only = OnlyOne();
        foreach (Remains left in Remaining())
        {
            ProgramFolder f = Home.Program(left.Id);
            foreach (string folder in new[] { f.Own, f.Backups, f.Work, f.Given }) Files.Delete(folder);
            File.Delete(f.Kept);
            if (f.Far != null && (!Directory.Exists(f.Far) || Files.List(f.Far).Count == 0)) { Vacate(f.Far); f.Point(null); }
            if (!Directory.EnumerateFileSystemEntries(f.Root).Any()) Directory.Delete(f.Root);
        }
    }

    /// <summary>What programs left that aren't here anymore: what the user wanted to keep, and files of theirs.</summary>
    public List<Remains> Remaining()
    {
        List<Remains> all = [];
        if (!Directory.Exists(Home.Programs)) return all;
        foreach (string folder in Directory.GetDirectories(Home.Programs))
        {
            ProgramFolder f = Home.Program(Path.GetFileName(folder));
            if (!File.Exists(f.Recipe)) all.Add(new(f.Id, KeptOf(f)?.Name ?? f.Id, folder, f.Size()));
        }
        return [.. all.Where(r => r.Bytes > 0)];
    }

    /// <summary>What the user had picked for this source before the program was removed, or null.</summary>
    public Kept? KeptFor(Recipe recipe) => KeptOf(Home.Program(recipe.Id)) is { } kept && kept.Source == recipe.Source ? kept : null;

    static Kept? KeptOf(ProgramFolder folder)
    {
        try { return File.Exists(folder.Kept) ? Json.Read(File.ReadAllText(folder.Kept), Json.Default.Kept) : null; }
        catch (Problem) { return null; }
    }

    /// <summary>Puts what's left of a removed program into the Recycle Bin.</summary>
    public void Forget(Remains left)
    {
        using FileStream only = OnlyOne();
        ProgramFolder f = Home.Program(left.Id);
        if (File.Exists(f.Recipe)) return; // It's back.
        Files.Recycle(f.Far == null ? [left.Folder] : [f.Far, left.Folder]);
        if (f.Far != null) Vacate(f.Far);
        Interlocked.Increment(ref changes);
    }

    // ---- Space ----

    /// <summary>Clears the build files of these programs. Their next version takes longer.</summary>
    public void ClearBuilds(IEnumerable<Entry> programs)
    {
        using FileStream only = OnlyOne();
        foreach (Entry entry in programs) Clear(entry.Folder);
        Interlocked.Increment(ref changes);
    }

    /// <summary>Removes shared tools, by their folders' names. The next build that needs one downloads it again.</summary>
    public void RemoveTools(IEnumerable<string> folders)
    {
        using FileStream only = OnlyOne();
        foreach (string folder in folders) Tools.Remove(folder);
    }

    /// <summary>Sets how much room everything may take, and clears what's too much right away. Returns what's still too much.</summary>
    public long Limit(int gigabytes)
    {
        Settings = Settings with { SpaceLimit = gigabytes };
        if (gigabytes <= 0) return 0;
        using FileStream only = OnlyOne();
        return Storage.Fit(this, (long)gigabytes << 30, _ => { });
    }

    /// <summary>Adds or removes shortcuts after a setting changed.</summary>
    public void Shortcuts()
    {
        foreach (Entry entry in Programs().Where(e => e.Installed != null))
            Put(entry);
    }

    public long Space(Entry entry) => entry.Folder.Size();

    /// <summary>What a program's build files take up.</summary>
    public static long Building(ProgramFolder program) => Files.Size(program.Work);

    /// <summary>Deletes a program's build files. Its source stays, packed: git or our copy of the zip can lay it out again.</summary>
    internal static void Clear(ProgramFolder program) => Files.Delete(program.Work);

    /// <summary>True if a program's build files can go: nothing is being downloaded into them.</summary>
    internal bool Still(ProgramFolder program) => Coming != program.Id;
}

/// <summary>
/// Tells files that came with a build from files that are the user's, such as an export saved next to the program.
/// The user's are kept through updates and uninstalling.
/// </summary>
static class Keep
{
    /// <summary>A line of a recipe's "keep": "folder", "folder -> new name", either with "?part" for something that belongs to a part, or "try: ..." for something that may be missing.</summary>
    public static (string From, string To, string? Part, bool MayFail) Parse(string line)
    {
        bool optional = line.StartsWith("try:", StringComparison.Ordinal);
        if (optional) line = line[4..].Trim();
        string[] part = line.Split('?', 2), names = part[0].Split("->", 2, StringSplitOptions.TrimEntries);
        return (names[0], names.Length == 2 ? names[1] : names[0].TrimEnd('/').Split('/', '\\')[^1], part.ElementAtOrDefault(1), optional);
    }

    static HashSet<string> Ours(Built built) => built.Brief ? throw new InvalidOperationException("the list of files is missing") : new(built.Files.Keys.Select(k => k.Replace('/', Path.DirectorySeparatorChar)), Files.Names) { ProgramFolder.Record };

    /// <summary>What's in a program's folder and didn't come with it.</summary>
    public static List<string> Others(string folder, Built built) => Ours(built) is var ours ? [.. Files.List(folder).Where(f => !ours.Contains(f) && !Own.Aside(f))] : [];

    public static void CopyOwn(string from, Built old, string to, Built fresh)
    {
        HashSet<string> before = Ours(old), after = Ours(fresh);
        foreach (string file in Files.List(from))
        {
            if (before.Contains(file) || after.Contains(file) || Own.Aside(file)) continue;
            string target = Path.Combine(to, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(from, file), target, true);
        }
    }

    public static void DropOwn(string folder, Built built)
    {
        HashSet<string> ours = Ours(built);
        foreach (string file in Files.List(folder)) if (!ours.Contains(file) && !Own.Aside(file)) File.Delete(Path.Combine(folder, file));
    }

    /// <summary>Hands linked folders to the build that takes over. Only the links move, not what they point to.</summary>
    public static void MoveLinks(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        List<string> links = [];
        Files.List(from, links);
        foreach (string link in links)
        {
            string target = Path.Combine(to, link);
            if (Directory.Exists(target) || File.Exists(target)) continue; // Comes with the new build.
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            try { Directory.Move(Path.Combine(from, link), target); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Stays with the previous version.
        }
    }

    /// <summary>Deletes what came with the build. True if that left the folder empty.</summary>
    public static bool RemoveOurs(string folder, Built built)
    {
        if (!Directory.Exists(folder)) return true;
        HashSet<string> ours = Ours(built);
        foreach (string file in Files.List(folder)) if (ours.Contains(file) || Own.Aside(file)) { Files.Loose(Path.Combine(folder, file)); File.Delete(Path.Combine(folder, file)); }
        return Prune(folder);

        static bool Prune(string dir)
        {
            bool empty = Directory.GetFiles(dir).Length == 0;
            foreach (string sub in Directory.GetDirectories(dir)) empty &= !Files.IsLink(sub) && Prune(sub);
            if (empty) { Files.Loose(dir); Directory.Delete(dir); }
            return empty;
        }
    }
}
