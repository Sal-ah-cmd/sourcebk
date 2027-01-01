using System.Diagnostics;

namespace SourceBK;

/// <summary>What a finished program may get to, if the user locks it in: its own files, a folder of its own for its settings, and this.</summary>
public sealed record Locked
{
    public List<string> Folders { get; set; } = []; // The user's, in which it may read and change everything.
    public bool Internet { get; set; }
}

/// <summary>
/// Opens a finished program in the same kind of cage that builds run in, but on the user's own screen. It's told that the
/// user's folders are somewhere else, in a folder that's only its own, and that's where it keeps its settings. It has
/// another identity than its builds, so neither gets to what the other one may.
/// </summary>
public static class Locking
{
    const string Given = "given.txt";

    /// <summary>The folder that it takes for the user's.</summary>
    public static string Home(ProgramFolder program) => Path.Combine(program.Locked, "home");
    public static string Documents(ProgramFolder program) => Path.Combine(Home(program), "Documents");

    /// <summary>True if there's anything of it in there, also while the program isn't locked in anymore.</summary>
    public static bool Used(ProgramFolder program) => Any(Home(program));

    /// <summary>True also if there's only something that it had next to itself.</summary>
    internal static bool Left(ProgramFolder program) => Used(program) || Any(Beside(program)) || Any(Before(program));

    static bool Any(string folder) => Directory.Exists(folder) && Files.List(folder).Count > 0;

    /// <summary>What it had next to itself while it was locked in. Only there while it isn't.</summary>
    public static string Beside(ProgramFolder program) => Path.Combine(program.Locked, "beside");

    /// <summary>What was next to it before it was locked in. Only there while it is.</summary>
    public static string Before(ProgramFolder program) => Path.Combine(program.Locked, "before");

    /// <summary>True for what's shown as a drive for as long as a program that's locked in is open.</summary>
    internal static bool Its(string folder) => Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) is "locked" or "app";

    internal static bool Shown(ProgramFolder program) => Drives.Shown(program.Locked) != null || Drives.Shown(program.App) != null;

    internal static string Cage(ProgramFolder program) => LocalBuild.Cage(program, "SourceBK.Locked.");

    static (string Name, string Folder)[] Places(ProgramFolder program) => OperatingSystem.IsWindows()
        ? [("{appdata}", Path.Combine(Home(program), "AppData", "Roaming")), ("{localappdata}", Path.Combine(Home(program), "AppData", "Local")), ("{locallow}", Path.Combine(Home(program), "AppData", "LocalLow")), ("{user}", Home(program))]
        : [("{appdata}", Path.Combine(Home(program), ".config")), ("{localappdata}", Path.Combine(Home(program), ".local", "share")), ("{user}", Home(program))];

    // ---- Which folders ----

    /// <summary>Why the user can't give a folder to a program, or null. Some hold what the lock is there for, such as the passwords in a browser.</summary>
    public static string? Against(string folder, string library)
    {
        if (!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal)) return Lang.Locked.NotLocal;
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)), user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!Directory.Exists(full)) return Lang.Source.No(folder);
        if (full == Path.TrimEndingDirectorySeparator(Path.GetPathRoot(full)!)) return Lang.Locked.WholeDrive;
        string[] never =
        [
            library, Place.Usual, AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Path.Combine(user, OperatingSystem.IsWindows() ? "AppData" : ".local"), Path.Combine(user, ".ssh"), Path.Combine(user, ".gnupg"),
        ];
        foreach (string place in never.Where(n => n.Length > 0)) if (Files.Inside(full, place) || Files.Inside(place, full)) return Lang.Locked.TooMuch(place);
        return Files.Inside(full, user) ? Lang.Locked.TooMuch(user) : null;
    }

    // ---- Getting ready ----

    /// <summary>
    /// Makes its folder, and lets it into what it may use. Takes every link out of its folder first, because what's behind
    /// one is where the program wants it to be, and SourceBK works in there without a lock.
    /// </summary>
    internal static void Furnish(Entry entry)
    {
        ProgramFolder f = entry.Folder;
        string home = Home(f), cage = Cage(f);
        Directory.CreateDirectory(home);
        if (OperatingSystem.IsWindows()) WindowsProcess.Allow(cage, home, true); // Before there's anything in it, so that all of it inherits this.
        Files.Unlink(home);
        foreach ((_, string folder) in Places(f)) Directory.CreateDirectory(folder);
        Directory.CreateDirectory(Documents(f));
        Directory.CreateDirectory(Temp(f));
        Profile.Furnish(home);
        // What it's asked to open is usually looked for in the documents. So that's where the user's folders are, too.
        foreach (string folder in Folders(entry))
        {
            string name = Path.GetFileName(folder), at = Path.Combine(Documents(f), name);
            for (int i = 2; Path.Exists(at); i++) at = Path.Combine(Documents(f), $"{name} ({i})");
            Links.Create(at, folder);
        }
        if (!OperatingSystem.IsWindows()) return;
        WindowsProcess.Allow(cage, f.Locked, false);
        // Its own files stay as they are. Many programs keep their settings next to themselves, so it can put new ones there, and change those.
        WindowsProcess.Allow(cage, f.App, false);
        WindowsProcess.AllowNew(cage, f.App);
        HashSet<string> its = new(entry.Installed == null ? [] : Keep.Others(f.App, entry.Installed), Files.Names);
        foreach (string file in its.Where(t => !Library.Code(t))) WindowsProcess.Allow(cage, Path.Combine(f.App, file), true);
        string[] ours = [.. Files.List(f.App).Where(o => !its.Contains(o))];
        WindowsProcess.ForbidChanges(cage, ours.Concat(ours.Select(o => Path.GetDirectoryName(o)!).Where(d => d.Length > 0).Distinct(Files.Names)).Select(o => Path.Combine(f.App, o)));
        if (entry.Choices.Own != null) { Directory.CreateDirectory(Apart.At(entry)); WindowsProcess.Allow(cage, Apart.At(entry), true); }
        foreach (string folder in Folders(entry)) Let(cage, folder);
    }

    static string Temp(ProgramFolder program) => Path.Combine(OperatingSystem.IsWindows() ? Path.Combine(Home(program), "AppData", "Local") : Home(program), "Temp");

    static IEnumerable<string> Folders(Entry entry) => entry.Choices.Locked!.Folders.Where(Directory.Exists);

    /// <summary>On a drive without permissions, everyone gets in anyway.</summary>
    static void Let(string cage, string path)
    {
        if (!OperatingSystem.IsWindows() || !OpenDrives.Locks(new DriveInfo(Path.GetPathRoot(path)!).DriveFormat)) return;
        try { WindowsProcess.Allow(cage, path, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { throw new Problem(Lang.Locked.CouldntLet(path, ex.Message)); }
    }

    /// <summary>A program doesn't get into this folder, or to this file, anymore.</summary>
    internal static void Shut(ProgramFolder program, string path)
    {
        if (!OperatingSystem.IsWindows() || !Path.Exists(path)) return;
        try { WindowsProcess.Disallow(Cage(program), path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { throw new Problem(Lang.Locked.CouldntLet(path, ex.Message)); }
    }

    /// <summary>For one start or one end at a time, also in another SourceBK. Otherwise one could take away the drive that another has just made.</summary>
    static T Alone<T>(ProgramFolder program, Func<T> what)
    {
        using Mutex one = new(false, Cage(program));
        bool ours;
        try { ours = one.WaitOne(TimeSpan.FromSeconds(20)); }
        catch (AbandonedMutexException) { ours = true; } // The one before was ended.
        if (!ours) throw new Problem(Lang.Locked.Busy);
        try { return what(); }
        finally { one.ReleaseMutex(); }
    }

    /// <summary>Clears up if the program is closed, with everything it has started. False if it isn't.</summary>
    internal static bool Closed(Entry entry)
    {
        try { return Alone(entry.Folder, () => { if (Library.InUse(entry.Folder.App)) return false; Leave(entry.Folder); return true; }); }
        catch (Problem) { return false; } // It's being opened again.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; } // The next start does the rest.
    }

    /// <summary>It's closed. Its drive goes, and the files it was opened with are closed to it again.</summary>
    internal static void Leave(ProgramFolder program)
    {
        Drives.Hide(program.Locked);
        Drives.Hide(program.App);
        TakeBack(program);
    }

    /// <summary>The files it was opened with before are closed to it again.</summary>
    internal static void TakeBack(ProgramFolder program)
    {
        string list = Path.Combine(program.Locked, Given);
        if (!File.Exists(list)) return;
        foreach (string file in File.ReadAllLines(list)) try { Shut(program, file); } catch (Problem) { } // It's not the user's anymore, for example.
        File.Delete(list);
    }

    /// <summary>Copies the settings that a program has now to where it will look for them. Not if it was locked in before: then it has its own.</summary>
    internal static int Bring(Entry entry)
    {
        int count = 0;
        if (Used(entry.Folder) || entry.Choices.Own != null) return count;
        foreach (string place in Backups.Usual(entry))
        {
            if (Backups.Homes.Where(h => h.Folder.Length > 0 && Files.Inside(h.Folder, place)).OrderByDescending(h => h.Folder.Length).FirstOrDefault() is not { Name: { } name } from) continue; // Somewhere the user has picked. It won't look there.
            string into = Path.Combine(Places(entry.Folder).First(p => p.Name == name).Folder, Path.GetRelativePath(from.Folder, place));
            foreach (FileInfo file in Backups.Settings(place, out _))
            {
                string at = Path.Combine(into, Path.GetRelativePath(place, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                try { file.CopyTo(at, true); count++; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // In use. The program makes a new one.
            }
        }
        return count;
    }

    // ---- What's next to the program ----

    // Programs find a lot next to themselves: settings, extensions, libraries. Any of it can decide what they do, or even
    // runs. So what's there while a program is locked in is kept apart from what's there while it isn't, like its settings.

    /// <summary>The program gets locked in. It begins with a copy, or goes on with what it had the last time.</summary>
    internal static void Enter(Entry entry)
    {
        if (entry.Installed == null) return;
        ProgramFolder f = entry.Folder;
        List<string> links = [], there = Keep.Others(f.App, entry.Installed);
        Files.List(f.App, links);
        bool again = Directory.Exists(Beside(f));
        foreach (string file in there) Take(f.App, file, Before(f), !again);
        if (again)
        {
            foreach (string file in Files.List(Beside(f))) Take(Beside(f), file, f.App, false);
            Files.Delete(Beside(f));
        }
        Files.Write(Path.Combine(f.Locked, Linked), string.Join('\n', links));
    }

    /// <summary>The program gets let out. What it has next to itself goes away.</summary>
    internal static void Exit(Entry entry)
    {
        if (entry.Installed == null) return;
        ProgramFolder f = entry.Folder;
        List<string> links = [];
        Files.List(f.App, links);
        string known = Path.Combine(f.Locked, Linked);
        foreach (string link in links.Except(File.Exists(known) ? File.ReadAllLines(known) : [], Files.Names)) Files.Delete(Path.Combine(f.App, link)); // Only the link.
        Directory.CreateDirectory(Beside(f));
        foreach (string file in Keep.Others(f.App, entry.Installed)) Take(f.App, file, Beside(f), false);
    }

    /// <summary>And what was there before comes back.</summary>
    internal static void Return(ProgramFolder program)
    {
        if (!Directory.Exists(Before(program))) return;
        foreach (string file in Files.List(Before(program))) Take(Before(program), file, program.App, false);
        Files.Delete(Before(program));
    }

    const string Linked = "links.txt";

    static void Take(string from, string file, string to, bool copy)
    {
        string source = Path.Combine(from, file), target = Path.Combine(to, file), folder = Path.GetDirectoryName(source)!;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (!Files.Straight(to, target)) return; // Never through a link.
        if (copy) { File.Copy(source, target, true); return; }
        try { Files.Retry(() => File.Move(source, target, true)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Locked.InTheWay(source, ex.Message)); }
        while (folder.Length > from.Length && !Directory.EnumerateFileSystemEntries(folder).Any()) { Directory.Delete(folder); folder = Path.GetDirectoryName(folder)!; }
    }

    // ---- Starting ----

    /// <summary>
    /// What it's started with. Of the user's own surroundings it gets nothing. Its own folder is on a drive of its own: many
    /// programs look at every folder on the way to theirs, and what's above it is closed to them. On a drive, nothing is.
    /// </summary>
    internal static Dictionary<string, string> Surrounded(Entry entry, string? letter, Func<string, string> near)
    {
        ProgramFolder f = entry.Folder;
        string Seen(string path) => letter == null ? path : Path.Combine(letter + "\\", Path.GetRelativePath(f.Locked, path));
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Surroundings.SystemPath;
        foreach (string key in new[] { "HOME", "USERPROFILE" }) env[key] = Seen(Home(f));
        foreach (string key in new[] { "TEMP", "TMP", "TMPDIR" }) env[key] = Seen(Temp(f));
        Dictionary<string, string> places = Places(f).ToDictionary(p => p.Name, p => Seen(p.Folder));
        foreach (string key in new[] { "APPDATA", "XDG_CONFIG_HOME" }) env[key] = places["{appdata}"];
        foreach (string key in new[] { "LOCALAPPDATA", "XDG_DATA_HOME" }) env[key] = places["{localappdata}"];
        foreach ((string name, string value) in Apart.Variables(entry)) env[name] = near(value);
        return env;
    }

    /// <summary>
    /// True for a program made with a whole browser, such as one with Electron. Those lock parts of themselves in, too, and
    /// Windows doesn't let them do that from inside of a cage. All of it is in this one anyway.
    /// </summary>
    internal static bool Chromium(string exe) => Path.GetDirectoryName(exe) is { } folder && File.Exists(Path.Combine(folder, "icudtl.dat")) && (File.Exists(Path.Combine(folder, "chrome_100_percent.pak")) || File.Exists(Path.Combine(folder, "resources", "app.asar")));

    /// <summary>What those are started with in a cage. The second one is for Electron. It wants to open "NUL", and Windows has that closed there.</summary>
    internal static readonly string[] Browsers = ["--no-sandbox", "--no-stdio-init"];

    /// <summary>Starts it, with a file of the user's if there's one. That one file is let in, too, until it's opened with another.</summary>
    internal static Process? Start(Entry entry, string? file, string startIn)
    {
        ProgramFolder f = entry.Folder;
        string cage = Cage(f);
        return Alone(f, () => Begin(entry, file, startIn, f, cage));
    }

    static Process? Begin(Entry entry, string? file, string startIn, ProgramFolder f, string cage)
    {
        if (!Library.Running(entry)) // What's open already has everything it needs, and works in there right now.
        {
            Leave(f);
            Furnish(entry);
        }
        string? letter = Drives.Show(f.Locked);
        if (file != null && Path.GetFullPath(file) is var full && File.Exists(full) && !Folders(entry).Any(d => Files.Inside(d, full)))
        {
            Let(cage, full);
            File.AppendAllLines(Path.Combine(f.Locked, Given), [full]);
        }
        string exe = entry.Exe!;
        // One with Node.js in it looks at every folder on the way to its own files, and others do that on the way to their settings.
        string? its = Chromium(exe) || entry.Choices.Own != null ? Drives.Show(f.App) : null;
        string Near(string text) => its == null ? text : text.Replace(Apart.At(entry), Path.Combine(its + "\\", Apart.Folder));
        List<string> write = [Home(f), .. Folders(entry)], words = [.. Runner.Words(Apart.Arguments(entry)).Select(Near)];
        if (entry.Choices.Own != null) write.Add(Apart.At(entry));
        if (Chromium(exe))
        {
            words.InsertRange(0, Browsers);
            if (its != null) exe = Path.Combine(its + "\\", Path.GetRelativePath(f.App, exe));
        }
        if (file != null) words.Add(Path.GetFullPath(file));
        string folder = startIn.Length > 0 && Folders(entry).Any(d => Files.Inside(d, startIn)) ? startIn : letter == null ? Documents(f) : Path.Combine(letter + "\\", Path.GetRelativePath(f.Locked, Documents(f)));
        Launch launch = new(exe, words, folder, Surrounded(entry, letter, Near)) { Cage = new(cage, entry.Choices.Locked!.Internet, write, file != null && File.Exists(file) ? [f.App, Path.GetFullPath(file)] : [f.App]) };
        try { return OperatingSystem.IsWindows() ? WindowsProcess.Open(launch) : LinuxProcess.Open(launch); }
        catch (global::System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == NoCage.Fixed) { throw new Problem($"{Lang.Locked.CantStart(entry.Recipe.Name)} {Lang.Locked.LetOut}"); }
    }
}

public sealed partial class Library
{
    /// <summary>
    /// Locks a program in, changes what it may get to, or lets it out again. It begins with a copy of its settings. What it
    /// has saved while it was locked in stays in its own folder.
    /// </summary>
    public Entry Lock(Entry entry, Locked? how)
    {
        entry = Now(entry);
        if (entry.Kind == Kinds.Command || Kinds.Used(entry.Kind)) throw new Problem(Lang.Locked.OnlyPrograms);
        if (Opening.Needed(entry.Exe)) throw new Problem(Lang.Opening.LockThat);
        foreach (string folder in how?.Folders ?? []) if (entry.Choices.Locked?.Folders.Contains(folder) != true && Locking.Against(folder, Home.Root) is { } why) throw new Problem(why);
        if (how != null && entry.Installed?.Trial == Trial.Never) throw new Problem(Lang.Locked.CantStart(entry.Recipe.Name));
        bool enters = how != null && entry.Choices.Locked == null, exits = how == null && entry.Choices.Locked != null;
        if ((enters || exits) && Running(entry)) throw new Problem(Lang.Library.CloseFirst(entry.Recipe.Name));
        List<Trace> before = Traces(entry);
        if (enters) { Locking.Bring(entry); Locking.Enter(Now(entry)); }
        foreach (string gone in (entry.Choices.Locked?.Folders ?? []).Except(how?.Folders ?? [], Files.Names)) Locking.Shut(entry.Folder, gone);
        if (exits) { Locking.Closed(entry); Locking.Exit(Now(entry)); }
        entry = Change(entry, c => c with { Locked = how });
        if (exits) Locking.Return(entry.Folder);
        if (entry.Installed != null) Put(entry, before: before); // Its shortcuts have to go through SourceBK now, or not anymore.
        return entry;
    }

    /// <summary>Waits until a program that's locked in is closed, with everything it has started, and clears up after it.</summary>
    public static async Task Leave(Entry entry)
    {
        while (!Locking.Closed(entry)) await Task.Delay(3000).ConfigureAwait(false);
    }

    /// <summary>Clears up after programs that were closed while no SourceBK was there to see it.</summary>
    public void Leave()
    {
        foreach (Entry entry in Programs()) if (Locking.Shown(entry.Folder)) Locking.Closed(entry);
    }

    /// <summary>One more folder that a program may get into, or one less.</summary>
    public Entry Let(Entry entry, string folder, bool on)
    {
        Locked now = Now(entry).Choices.Locked ?? throw new Problem(Lang.Locked.Not(entry.Recipe.Name));
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return Lock(entry, now with { Folders = on ? [.. now.Folders.Append(folder).Distinct(Files.Names)] : [.. now.Folders.Where(f => !Files.Names.Equals(f, folder))] });
    }
}
