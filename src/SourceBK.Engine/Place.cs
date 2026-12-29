using System.Security.AccessControl;
using System.Security.Principal;

namespace SourceBK;

/// <summary>Which folder the library lives in. The usual one keeps a note if the user chose another.</summary>
public static class Place
{
    const string Note = "where.txt", Name = "SourceBK";
    const int Longest = 100; // Some compilers still stop at paths of 260, and projects have deep folders.

    public static string Usual => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

    /// <summary>
    /// The folder with the library. If the user's own choice isn't there, this throws. An empty library in its place would look
    /// as if everything was gone, and the next build would start a second one.
    /// </summary>
    public static string Chosen(string usual)
    {
        string note = Path.Combine(usual, Note);
        if (!File.Exists(note)) return usual;
        string there = File.ReadAllText(note).Trim();
        return Path.IsPathFullyQualified(there) && Directory.Exists(there) ? there : throw new Elsewhere(there);
    }

    /// <summary>Goes back to the usual folder. What's in the other one stays there.</summary>
    public static void Forget(string usual) => File.Delete(Path.Combine(usual, Note));

    /// <summary>Where a library would go if the user picks this folder. Throws, with the reason, if it can't live there. Changes nothing.</summary>
    public static string Check(string picked, string usual)
    {
        picked = picked.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(picked) || picked.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new Problem(Lang.Place.NotAFolder);
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked)), root = Path.GetPathRoot(folder)!;
        if (Files.Names.Equals(folder, usual)) return usual;
        if (folder.StartsWith(@"\\", StringComparison.Ordinal)) throw new Problem(Lang.Place.NotLocal);
        if (OperatingSystem.IsWindows())
        {
            DriveInfo drive = new(root);
            if (!drive.IsReady) throw new Problem(Lang.Place.NoDrive(root));
            if (drive.DriveType != DriveType.Fixed) throw new Problem(Lang.Place.NotLocal);
            if (drive.DriveFormat is not ("NTFS" or "ReFS")) throw new Problem(Lang.Place.NoLocks(drive.DriveFormat));
        }
        if (File.Exists(folder)) throw new Problem(Lang.Place.NotAFolder);
        // A folder that has something in it already isn't ours to fill.
        if ((folder == root || Used(folder)) && !Files.Names.Equals(Path.GetFileName(folder), Name)) folder = Path.Combine(folder, Name);
        if (Used(folder)) throw new Problem(Lang.Place.Full(folder));
        if (Taken(usual).Any(t => Files.Inside(t, folder))) throw new Problem(Lang.Place.Taken);
        if (Clouds().Any(c => Files.Inside(c, folder))) throw new Problem(Lang.Place.Cloud);
        if (!Files.Straight(root, Path.Combine(folder, "x"))) throw new Problem(Lang.Place.Link);
        return folder.Length <= Longest ? folder : throw new Problem(Lang.Place.TooLong);
    }

    /// <summary>Makes that folder, so that only this user gets in, and notes it down. Returns where the library is from now on.</summary>
    public static string Choose(string picked, string usual)
    {
        string folder = Check(picked, usual);
        try
        {
            Directory.CreateDirectory(folder);
            if (folder == usual) { Forget(usual); return usual; }
            // Outside of the user's own folders, Windows lets everyone on the PC change files. Programs that someone else can swap aren't safe to start.
            if (OperatingSystem.IsWindows()) OnlyOurs(folder);
            Files.Write(Path.Combine(usual, Note), folder);
            return folder;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Place.NoAccess(folder, ex.Message)); }
    }

    public static long Free(string folder)
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return 0; }
    }

    /// <summary>The drive a folder is on, "D:".</summary>
    public static string Drive(string folder) => Path.GetPathRoot(Path.GetFullPath(folder))!.TrimEnd('\\');

    /// <summary>Where browsers put things. The user can have moved it.</summary>
    public static string Downloads
    {
        get
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (OperatingSystem.IsWindows())
                using (Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                    if (key?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") is string { Length: > 0 } moved && Path.IsPathFullyQualified(moved)) return moved;
            return Path.Combine(profile, "Downloads");
        }
    }

    static bool Used(string folder) => Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();

    static IEnumerable<string> Taken(string usual) => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppContext.BaseDirectory, usual,
    }.Where(f => f.Length > 0);

    /// <summary>OneDrive says where its folders are. It would upload every build.</summary>
    static IEnumerable<string> Clouds() => new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }.Select(Environment.GetEnvironmentVariable).OfType<string>().Where(f => f.Length > 0);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    internal static void OnlyOurs(string folder)
    {
        DirectorySecurity rules = new();
        rules.SetAccessRuleProtection(true, false);
        foreach (SecurityIdentifier who in new[] { WindowsIdentity.GetCurrent().User!, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) })
            rules.AddAccessRule(new(who, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(folder).SetAccessControl(rules);
    }
}
