using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>
/// Shows a build its own folder as a drive, such as B:, and the tools as another, for as long as it runs. A caged program
/// can't look at the folders above its own, and Windows' command prompt, Node.js and others insist on that. Seen as a
/// drive, there's nothing above. It also keeps paths short and free of spaces, which many build scripts can't handle.
/// </summary>
public sealed partial class Drives : IDisposable
{
    const uint Remove = 2, Exact = 4, Quiet = 8;
    const string Order = "BTZYXWVUSRQPONMLKJIHGFED";

    readonly List<(string Letter, string Folder)> all = [];

    /// <summary>Gives each folder a letter, B: and T: if they're free. "ours" is the folder that old leftovers may point into.</summary>
    public Drives(string ours, params string[] folders)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (char c in Order)
            // One build runs at a time, so a drive that still points into our folder was left behind by a crash.
            if (Target($"{c}:") is { } there && there.StartsWith(@"\??\", StringComparison.Ordinal) && Files.Inside(ours, there[4..])) DefineDosDeviceW(Remove | Exact | Quiet, $"{c}:", there[4..]);
        foreach (string folder in folders.Select(Path.GetFullPath))
            foreach (char c in Order)
                if (Target($"{c}:") == null && DefineDosDeviceW(Quiet, $"{c}:", folder)) { all.Add(($"{c}:", folder)); break; } // If every letter is taken: most builds work without one.
    }

    /// <summary>The path that a file has on one of these drives. One that's on none of them keeps its own.</summary>
    public string Seen(string path)
    {
        foreach ((string letter, string folder) in all)
            if (Files.Inside(folder, path)) return Path.GetRelativePath(folder, path) is var rest && rest == "." ? letter + "\\" : Path.Combine(letter + "\\", rest);
        return path;
    }

    static unsafe string? Target(string letter)
    {
        char* room = stackalloc char[1024];
        return QueryDosDeviceW(letter, room, 1024) == 0 ? null : new string(room);
    }

    public void Dispose()
    {
        foreach ((string letter, string folder) in all) DefineDosDeviceW(Remove | Exact | Quiet, letter, folder);
        all.Clear();
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DefineDosDeviceW(uint flags, string name, string target);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static unsafe partial uint QueryDosDeviceW(string name, char* target, uint room);
}

/// <summary>
/// The lock around a build is made of Windows' own file permissions. Files on most USB sticks have none, so a build can get
/// at them. SourceBK can't change that, but it can say so while there's still time to unplug one.
/// </summary>
public static class OpenDrives
{
    /// <summary>How the drives are listed. Tests put something else here.</summary>
    internal static Func<IReadOnlyList<string>> List { get; set; } = Here;

    /// <summary>The drives of this PC that a build can reach, such as "PHOTOS (E:)".</summary>
    public static IReadOnlyList<string> Now() => List();

    static List<string> Here()
    {
        List<string> all = [];
        if (!OperatingSystem.IsWindows()) return all;
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is DriveType.Removable or DriveType.Fixed && drive.IsReady && !Locks(drive.DriveFormat)) all.Add(drive.VolumeLabel is { Length: > 0 } name ? $"{name} ({drive.Name[..2]})" : drive.Name[..2]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Unplugged a moment ago, or locked by BitLocker.
        }
        return all;
    }

    /// <summary>True for the file systems that know who may do what with a file.</summary>
    internal static bool Locks(string format) => format is "NTFS" or "ReFS" or "CSVFS";
}
