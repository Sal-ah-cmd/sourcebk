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

    /// <summary>Gives each folder a letter, B: and T: if they're free. "ours" are the folders that old leftovers may point into.</summary>
    public Drives(IReadOnlyList<string> ours, params string[] folders)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (char c in Order)
            // One build runs at a time, so a drive that still points into our folder was left behind by a crash.
            if (Target($"{c}:") is { } there && there.StartsWith(@"\??\", StringComparison.Ordinal) && !Locking.Its(there[4..]) && ours.Any(o => Files.Inside(o, there[4..]))) DefineDosDeviceW(Remove | Exact | Quiet, $"{c}:", there[4..]);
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

    /// <summary>Shows one folder as a drive until it's hidden again, or the user signs out. Null if there's no letter left.</summary>
    public static string? Show(string folder)
    {
        if (!OperatingSystem.IsWindows()) return null;
        folder = Path.GetFullPath(folder);
        if (Shown(folder) is { } there) return there;
        foreach (char c in Order) if (Target($"{c}:") == null && DefineDosDeviceW(Quiet, $"{c}:", folder)) return $"{c}:";
        return null;
    }

    public static string? Shown(string folder) => !OperatingSystem.IsWindows() ? null : Order.Select(c => $"{c}:").FirstOrDefault(l => Files.Names.Equals(Target(l), @"\??\" + Path.GetFullPath(folder)));

    /// <summary>The usual path of a file that was found through a drive like that. Any other path stays as it is.</summary>
    public static string Real(string path) =>
        OperatingSystem.IsWindows() && path.Length > 3 && path[1] == ':' && Target(path[..2]) is { } there && there.StartsWith(@"\??\", StringComparison.Ordinal) ? Path.Combine(there[4..], path[3..]) : path;

    public static void Hide(string folder)
    {
        folder = Path.GetFullPath(folder);
        while (Shown(folder) is { } letter && DefineDosDeviceW(Remove | Exact | Quiet, letter, folder)) { }
    }

    /// <summary>
    /// What each drive is called, and the disk and folder that it stands for, the longest first: "B:=\Device\...\work;C:=\Device\...".
    /// For what's in a cage and can't ask Windows itself.
    /// </summary>
    public static string Told() => string.Join(';', Enumerable.Range('A', 26).Select(c => (Name: $"{(char)c}:", Place: Place($"{(char)c}:\\"))).Where(d => d.Place.StartsWith(@"\Device\", StringComparison.Ordinal)).OrderByDescending(d => d.Place.Length).Select(d => $"{d.Name}={d.Place}"));

    static unsafe string Place(string drive)
    {
        if (Target(drive[..2]) is not { } target || !target.StartsWith(@"\Device\HarddiskVolume", StringComparison.Ordinal) && !target.StartsWith(@"\??\", StringComparison.Ordinal)) return ""; // One in the network may take forever to answer.
        using Microsoft.Win32.SafeHandles.SafeFileHandle folder = CreateFileW(drive, 0, 7, 0, 3, 0x02000000, 0); // Only to ask about it. This is what opens a folder.
        char* room = stackalloc char[2048];
        return folder.IsInvalid || GetFinalPathNameByHandleW(folder, room, 2048, 2) is 0 or >= 2048 ? "" : new string(room).TrimEnd('\\');
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint how, uint flags, nint like);
    [LibraryImport("kernel32.dll")] private static unsafe partial uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle file, char* to, uint room, uint how);

    internal static unsafe string? Target(string letter)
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
