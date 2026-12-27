using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>
/// Shows a build its own folder as a drive, such as B:, for as long as it runs. A caged program can't look at the folders
/// above its own, and Windows' command prompt insists on that before it changes folder. Seen as a drive, there's nothing
/// above. It also keeps paths short and free of spaces, which many build scripts can't handle.
/// </summary>
public sealed partial class Drive(string letter, string folder) : IDisposable
{
    const uint Remove = 2, Exact = 4, Quiet = 8;

    public string Letter => letter;

    /// <summary>B: if it's free, otherwise the last free letter. "ours" is the folder that old leftovers may point into.</summary>
    public static Drive Map(string folder, string ours)
    {
        folder = Path.GetFullPath(folder);
        foreach (char c in "BZYXWVUTSRQPONMLKJIHGFEDA")
        {
            string letter = $"{c}:";
            // One build runs at a time, so a drive that still points into our folder was left behind by a crash.
            if (Target(letter) is { } there && there.StartsWith(@"\??\", StringComparison.Ordinal) && Files.Inside(ours, there[4..])) DefineDosDeviceW(Remove | Exact | Quiet, letter, there[4..]);
        }
        foreach (char c in "BZYXWVUTSRQPONMLKJIHGFED")
        {
            string letter = $"{c}:";
            if (Target(letter) == null && DefineDosDeviceW(Quiet, letter, folder)) return new(letter, folder);
        }
        return new("", ""); // Every letter is taken. Most builds work without one.
    }

    static unsafe string? Target(string letter)
    {
        char* room = stackalloc char[1024];
        return QueryDosDeviceW(letter, room, 1024) == 0 ? null : new string(room);
    }

    public void Dispose()
    {
        if (letter.Length > 0) DefineDosDeviceW(Remove | Exact | Quiet, letter, folder);
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DefineDosDeviceW(uint flags, string name, string target);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] private static unsafe partial uint QueryDosDeviceW(string name, char* target, uint room);
}
