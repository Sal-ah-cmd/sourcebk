using System.Diagnostics;

namespace SourceBK;

/// <summary>What SourceBK does without its window.</summary>
static class InBackground
{
    static Home? home;
    static readonly Lock gate = new();
    static Home Here => home ??= new();

    /// <summary>The library is in this folder now, and so is the log.</summary>
    public static void Moved(Home to) => home = to;

    /// <summary>One short log for everything that isn't about a single program. Keeps the newest half once it gets long.</summary>
    public static void Log(string text)
    {
        try
        {
            string file = Path.Combine(Here.Root, "sourcebk.log");
            if (File.Exists(file) && new FileInfo(file).Length > 256 << 10) File.WriteAllLines(file, File.ReadAllLines(file)[^1000..]);
            File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Elsewhere) { }
    }

    /// <summary>Has Windows run the check while there's something to check, and stops it when there isn't.</summary>
    public static void Sync(Library library)
    {
        if (!OperatingSystem.IsWindows() || Shell.Still) return;
        Task.Run(() =>
        {
            lock (gate)
                try
                {
                    Settings settings = library.Settings; // Only now: if several changes wait here, the last one to get through knows about all of them.
                    bool wanted = settings.CheckHours > 0 && (library.Programs().Count > 0 || library.Watching.Count > 0);
                    bool had = Schedule.Exists();
                    if (wanted) Schedule.Set(Environment.ProcessPath!, settings); else if (had) Schedule.Remove();
                    if (had != wanted) library.Checks(wanted);
                }
                catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Log(ex.Message); }
        });
    }

    public static int Run()
    {
        using Mutex only = new(true, "SourceBK.Check", out bool first);
        if (!first) return 0;
        if (!Reachable()) return 0; // The window says so when it's opened.
        Library library = new(Here);
        if (library.FromNewer()) { Log(Lang.Common.TooNew); return 0; }
        if (!Due(library.Settings)) return 0;
        library.Ran();
        Log("Checking");
        List<News> news = [];
        try
        {
            if (SelfUpdate.On && library.Settings.Auto && !(library.Settings.WaitForHotspot && Network.Metered) && SelfUpdate.Look(default) is { } release && !Mutex.TryOpenExisting("SourceBK.Window", out _))
            {
                Log($"Installing SourceBK {release.Version}");
                SelfUpdate.Install(release, Here, false, _ => { }, default);
                return 0; // The installer closes and replaces this program. The programs get their turn next time.
            }
        }
        catch (Problem ex) { Log(ex.Message); }
        try { news = Checker.Run(library, Log, default); }
        catch (Exception ex) { Log(ex.ToString()); }
        if (news.Count == 0 || !library.Settings.Notify) return 0;
        News said = news.Count == 1 ? news[0] : new(Lang.News.Several(news.Count), string.Join(". ", news.Select(n => n.Title)));
        if (Notice.Show(said.Title, said.Text, TimeSpan.FromSeconds(20))) using (Process.Start(Environment.ProcessPath!)) { }
        return 0;
    }

    /// <summary>
    /// Windows also starts this each time nobody uses the PC, if updates wait for that. Then there's nothing to do unless
    /// one does wait, or the last check was a while ago.
    /// </summary>
    static bool Due(Settings settings)
    {
        string file = Path.Combine(Here.Root, "checked");
        try
        {
            if (settings.BuildWhen != Moment.Any && !File.Exists(Here.Later) && File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromMinutes(50)) return false;
            File.WriteAllText(file, "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return true;
    }

    /// <summary>False if the drive with the library isn't there. Until it's back, the log goes into the usual folder.</summary>
    static bool Reachable()
    {
        try { _ = Here; return true; }
        catch (Elsewhere ex) { home = new(Place.Usual); Log(ex.Message); return false; }
    }

    /// <summary>What a shortcut calls for a program that has to be told where its settings are.</summary>
    public static int Open(string id, string? file)
    {
        try
        {
            if (id != new Recipe { Name = id }.Id) throw new Problem(Lang.Library.Gone(id)); // Only ever the name of a program's folder.
            Library library = new(Here);
            if (library.FromNewer()) throw new TooNew();
            Entry entry = library.Find(id) ?? throw new Problem(Lang.Library.Gone(id));
            if (entry.Waiting != null) library.Swap(entry);
            library.Open(library.Find(id)!, file);
            if (library.Find(id, true) is { Choices.Locked: not null } locked) Library.Leave(locked).GetAwaiter().GetResult(); // Without a window, and only until it's closed.
            return 0;
        }
        catch (Problem ex) { Notice.Show("SourceBK", ex.Message, TimeSpan.FromSeconds(10)); return 1; }
    }

    /// <summary>Hands out the pages of a program that's made of them, for as long as someone looks at them. Ends by itself.</summary>
    public static int Serve(string id, string folder)
    {
        if (!Directory.Exists(folder)) return 1;
        Moved(new(folder));
        if (id != new Recipe { Name = id }.Id || new Library(Here).Find(id, true) is not { Installed: not null } entry) return 1;
        return Web.Serve(entry, TimeSpan.FromHours(12), default) ? 0 : 1;
    }

    /// <summary>What the uninstaller calls. The programs stay and go on working, unless the user wants them gone too.</summary>
    public static int Goodbye(bool everything)
    {
        Schedule.Remove();
        if (!Reachable()) return everything ? 1 : 0;
        Library library = new(Here);
        if (library.FromNewer()) return everything ? 1 : 0;
        foreach (Entry pages in library.Programs().Where(p => File.Exists(Web.Note(p.Folder)))) Library.Close(pages);
        if (!everything)
        {
            foreach (Entry locked in library.Programs().Where(p => p.Choices.Locked != null))
                try { library.Lock(locked, null); }
                catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Log($"{locked.Recipe.Name} couldn't be let out: {ex.Message}"); }
            Apart.Alone = true; // Their shortcuts have to do without SourceBK from now on.
            library.Shortcuts();
            if (!Directory.EnumerateFileSystemEntries(Here.Root).Any()) Directory.Delete(Here.Root); // Nothing was ever built, or all of it is gone already.
            return 0;
        }
        foreach (Entry entry in library.Programs())
            try { library.Remove(entry); }
            catch (Problem ex) { Log($"{entry.Recipe.Name} stays: {ex.Message}"); } // Still open, for example.
        if (library.Programs().Count > 0) return 1;
        library.DropKept();
        foreach (string folder in new[] { Here.Tools, Here.Themes, Here.Plugins, Here.Downloaded, Path.Combine(Here.Root, "update") }) Files.Delete(folder);
        foreach (string file in new[] { Here.Settings, Here.Projects, Here.History, Here.Watching, Here.Later, Path.Combine(Here.Root, "checked"), Path.Combine(Here.Root, "low"), Path.Combine(Here.Root, "sourcebk.log"), Holes.List(Here), Holes.About(Here), FontDestination.Left(Here) }) File.Delete(file);
        // Only goes if nothing of the user's is left in it.
        if (Directory.Exists(Here.Programs) && !Directory.EnumerateFileSystemEntries(Here.Programs).Any()) Directory.Delete(Here.Programs);
        if (!Directory.EnumerateFileSystemEntries(Here.Root).Any()) Directory.Delete(Here.Root);
        // While its drive was away, SourceBK wrote its log into the usual folder.
        Place.Forget(Place.Usual);
        File.Delete(Path.Combine(Place.Usual, "sourcebk.log"));
        if (Directory.Exists(Place.Usual) && !Directory.EnumerateFileSystemEntries(Place.Usual).Any()) Directory.Delete(Place.Usual);
        return 0;
    }
}
