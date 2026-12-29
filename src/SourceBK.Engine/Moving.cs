using System.Security.Principal;

namespace SourceBK;

/// <summary>A drive of this PC that a program can go to.</summary>
public sealed record Drive(string Root, string Name, long Free);

public static partial class Moving
{
    /// <summary>What the folder is called that programs go into on another drive.</summary>
    internal const string Name = "SourceBK programs";

    /// <summary>True for a folder that a program can have on another drive. Nothing else is ever read or deleted there.</summary>
    internal static bool Ours(string folder) => Path.IsPathFullyQualified(folder) && Path.GetFullPath(folder) == folder && Path.GetFileName(Path.GetDirectoryName(folder)) == Name;

    /// <summary>How the drives of this PC are found. Tests put something else here.</summary>
    internal static Func<IReadOnlyList<Drive>> Known { get; set; } = There;

    static List<Drive> There()
    {
        List<Drive> all = [];
        foreach (DriveInfo drive in OperatingSystem.IsWindows() ? DriveInfo.GetDrives() : [])
            try
            {
                // Without Windows' file permissions, a build couldn't be locked in there. And a stick isn't always there.
                if (drive is { IsReady: true, DriveType: DriveType.Fixed, DriveFormat: "NTFS" or "ReFS" }) all.Add(new(drive.Name, drive.VolumeLabel, drive.AvailableFreeSpace));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Locked, or just being unplugged.
        return all;
    }

    /// <summary>The drives that a program could go to, without the one it's on.</summary>
    public static List<Drive> For(ProgramFolder program, Home home) => [.. Known().Where(d => !Files.Names.Equals(Root(d.Root), Root(program.Large)) && !Files.Names.Equals(Root(d.Root), Root(home.Root)))];

    /// <summary>The drive that a folder is on. On Linux, where the tests also run, it's the longest of the known ones.</summary>
    static string Root(string folder) => OperatingSystem.IsWindows() ? Path.GetPathRoot(Path.GetFullPath(folder))! : Known().Select(d => d.Root).Where(r => Files.Inside(r, folder)).MaxBy(r => r.Length) ?? "/";

    /// <summary>An empty folder for one program on that drive, which only this user gets into.</summary>
    internal static string Room(string drive, string id)
    {
        string all = Path.Combine(drive, Name);
        try
        {
            Directory.CreateDirectory(all);
            if (Files.IsLink(all) || !Mine(all)) throw new Problem(Lang.Moving.NotOurs(all));
            // At the top of a drive, Windows lets everyone on the PC change files. Programs that someone else can swap aren't safe to start.
            if (OperatingSystem.IsWindows()) Place.OnlyOurs(all);
            for (int i = 1; ; i++)
                if (Path.Combine(all, i == 1 ? id : $"{id}-{i}") is var folder && !Path.Exists(folder)) return Directory.CreateDirectory(folder).FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Place.NoAccess(all, ex.Message)); }
    }

    /// <summary>Whoever made a folder can always change who gets in. So it has to be this user, or Windows itself.</summary>
    internal static bool Mine(string folder)
    {
        if (!OperatingSystem.IsWindows()) return true;
        IdentityReference? owner = new DirectoryInfo(folder).GetAccessControl(System.Security.AccessControl.AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
        return owner is SecurityIdentifier who && (who == WindowsIdentity.GetCurrent().User || who.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || who.IsWellKnown(WellKnownSidType.LocalSystemSid));
    }

    /// <summary>
    /// Copies a folder and makes sure that every file arrived as it was. Folders that only lead somewhere else do so in the
    /// new place, too.
    /// </summary>
    internal static void Copy(string from, string to, Action<long> done, CancellationToken cancel)
    {
        List<string> links = [];
        Directory.CreateDirectory(to);
        foreach (string file in Files.List(from, links))
        {
            cancel.ThrowIfCancellationRequested();
            string source = Path.Combine(from, file), target = Path.Combine(to, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
            if (!Files.Equal(source, target)) throw new Problem(Lang.Moving.NotWhole(file));
            done(new FileInfo(source).Length);
        }
        foreach (string link in links)
            if (new DirectoryInfo(Path.Combine(from, link)).ResolveLinkTarget(false)?.FullName is { } leads)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(to, link))!);
                Links.Create(Path.Combine(to, link), leads);
            }
    }
}

public sealed partial class Library
{
    /// <summary>
    /// Moves a program to another drive, or without one back to the library. Its shortcuts and file types follow. Until all of
    /// it has arrived, the old one stays as it is. Build files don't come along, because they're made again. Returns what
    /// couldn't be deleted in the old place, or null.
    /// </summary>
    public string? Move(Entry entry, string? drive, Action<Progress> say, CancellationToken cancel)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        ProgramFolder old = entry.Folder;
        string name = entry.Recipe.Name;
        if (old.Away) throw new Problem(Lang.Moving.Away(name, old.Far!));
        if (InUse(old.App)) throw new Problem(Lang.Library.CloseFirst(name));
        if (drive == null && old.Far == null) return null;
        Recover(old);
        string[] parts = [.. new[] { old.App, old.Previous, old.Fresh, old.Given }.Where(Directory.Exists)];
        long all = parts.Sum(Files.Size), done = 0;
        string at = drive ?? Home.Root;
        const long spare = 1L << 30;
        if (Place.Free(at) < all + spare) throw new Problem(Lang.Moving.NoRoom(Lang.Common.Size(all + spare), Place.Drive(at)));
        string far = drive == null ? old.Root : Moving.Room(drive, entry.Id);
        if (drive != null) Files.Write(old.Left, far); // If the PC loses power now, what's there already goes with the next build.
        ProgramFolder to = old with { Far = drive == null ? null : far };
        bool good = false;
        try
        {
            foreach (string part in parts)
                Moving.Copy(part, Path.Combine(far, Path.GetFileName(part)), bytes => { done += bytes; say(new(Lang.Moving.Going(name), Lang.Common.Size(done), all == 0 ? 100 : (int)(done * 100 / all))); }, cancel);
            good = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Moving.Couldnt(name, ex.Message)); }
        finally { if (!good) try { if (drive == null) Leave(to); else Recover(old); } catch (Problem) { } }
        old.Point(to.Far); // From here on, it's in the new place.
        if (old.Far != null) Files.Write(old.Left, old.Far); else File.Delete(old.Left);
        Interlocked.Increment(ref changes);
        entry = Now(entry);
        if (entry.Installed != null) foreach (IDestination destination in destinations.Where(d => d.Handles(entry))) destination.Place(entry, Settings);
        Recover(entry.Folder);
        return Directory.Exists(old.App) ? old.App : null;
    }

    /// <summary>Gives up on a drive that isn't there anymore. The program is built again in the library, with everything that was picked for it.</summary>
    public Entry Return(Entry entry)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        if (!entry.Folder.Away) return entry;
        entry.Folder.Point(null);
        Interlocked.Increment(ref changes);
        return Now(entry);
    }

    /// <summary>
    /// Looks for a program whose drive isn't there anymore on the others. Windows may have given the same drive another
    /// letter. True if it's found. Its shortcuts then lead there.
    /// </summary>
    public bool Seek(Entry entry)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        ProgramFolder f = entry.Folder;
        if (!f.Away) return true;
        foreach (Drive drive in Moving.Known())
        {
            string far = Path.Combine(drive.Root, Moving.Name, Path.GetFileName(f.Far!));
            if (ProgramFolder.BuiltIn(Path.Combine(far, "app"), true)?.Name != entry.Recipe.Name || !Moving.Mine(Path.GetDirectoryName(far)!)) continue;
            f.Point(far);
            Interlocked.Increment(ref changes);
            entry = Now(entry);
            foreach (IDestination destination in destinations.Where(d => d.Handles(entry))) destination.Place(entry, Settings);
            return true;
        }
        return false;
    }

    /// <summary>Deletes what moving a program couldn't, because it was still open or the PC lost power.</summary>
    static void Tidy(ProgramFolder f)
    {
        if (f.Far != null) Leave(f with { Far = null });
        if (!File.Exists(f.Left)) return;
        string left = File.ReadAllText(f.Left).Trim();
        if (left == f.Far || !Moving.Ours(left)) { File.Delete(f.Left); return; }
        if (!Directory.Exists(Path.GetPathRoot(left))) return; // That drive isn't there now.
        Vacate(left);
        File.Delete(f.Left);
    }

    /// <summary>Deletes the large part of a program from the library's own folder. What the user picked stays.</summary>
    static void Leave(ProgramFolder f)
    {
        foreach (string folder in new[] { f.App, f.Previous, f.Replaced, f.Fresh, f.Given, f.Work }) Files.Delete(folder);
    }

    /// <summary>Deletes a program's folder on another drive, and the one around it if it was the last.</summary>
    static void Vacate(string far)
    {
        Files.Delete(far);
        string all = Path.GetDirectoryName(far)!;
        if (Directory.Exists(all) && !Directory.EnumerateFileSystemEntries(all).Any()) Directory.Delete(all);
    }

    /// <summary>Every folder on another drive that a program of this library is in.</summary>
    internal static List<string> Elsewhere(string home)
    {
        string programs = Path.Combine(home, "programs");
        return !Directory.Exists(programs) ? [] : [.. Directory.GetDirectories(programs).Select(f => ProgramFolder.At(f).Far).OfType<string>()];
    }
}
