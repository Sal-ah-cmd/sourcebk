using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// Programs that closed by themselves. Windows writes down each one, however it was started, so nothing has to run in the
/// background to notice them. Some programs catch their own crashes, and Windows never hears of those.
/// </summary>
public static partial class Crashes
{
    /// <summary>Every crash since then: the program file, and when it was. Tests put something else here.</summary>
    internal static Func<DateTimeOffset, IReadOnlyList<(string File, DateTimeOffset When)>> Read { get; set; } = Written;

    /// <summary>Older ones say nothing about how a program is doing now.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromDays(7);

    /// <summary>One can be bad luck.</summary>
    public const int Many = 2;

    /// <summary>The same crash can be noticed by Windows and by SourceBK, a moment apart.</summary>
    static readonly TimeSpan Same = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How often a version has closed by itself lately, or 0 if that's nothing new: before it went in, the version before did
    /// so just as often.
    /// </summary>
    public static int Count(IEnumerable<DateTimeOffset> crashes, DateTimeOffset since, DateTimeOffset now)
    {
        List<DateTimeOffset> all = [];
        foreach (DateTimeOffset one in crashes.Order()) if (all.Count == 0 || one - all[^1] > Same) all.Add(one);
        DateTimeOffset from = since > now - Recent ? since : now - Recent;
        int with = all.Count(c => c >= from && c <= now), before = all.Count(c => c >= since - Recent && c < since);
        return with > before ? with : 0;
    }

    static IReadOnlyList<(string File, DateTimeOffset When)> Written(DateTimeOffset since)
    {
        List<(string, DateTimeOffset)> all = [];
        if (!OperatingSystem.IsWindows()) return all;
        string wanted = $"*[System[Provider[@Name='Application Error'] and EventID=1000 and TimeCreated[@SystemTime>='{since.UtcDateTime:yyyy-MM-ddTHH:mm:ss.000Z}']]]";
        nint found = EvtQuery(0, "Application", wanted, 0x1 | 0x200, 0); // By the name of the log, the newest first.
        if (found == 0) return all;
        try
        {
            nint[] some = new nint[32];
            while (all.Count < 2000 && EvtNext(found, some.Length, some, 2000, 0, out int count))
                foreach (nint one in some[..count])
                {
                    if (Text(one) is { } text && Parse(text) is { } crash) all.Add(crash);
                    EvtClose(one);
                }
        }
        finally { EvtClose(found); }
        return all;
    }

    [GeneratedRegex("SystemTime=['\"]([^'\"]+)['\"]")] private static partial Regex Time();
    [GeneratedRegex(@"<Data(?:\s[^>]*)?>([^<]*)</Data>")] private static partial Regex Data();

    /// <summary>Takes the program file and the time out of what Windows has written down. The first path in it is the program's, the second that of the part it happened in.</summary>
    internal static (string File, DateTimeOffset When)? Parse(string xml) =>
        Time().Match(xml) is { Success: true } time && DateTimeOffset.TryParse(time.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset when) &&
        Data().Matches(xml).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).FirstOrDefault(d => d.Contains('\\')) is { } file ? (file, when) : null;

    static unsafe string? Text(nint one)
    {
        const int size = 32 << 10; // They're about 2 KB.
        char[] room = new char[size];
        fixed (char* to = room) return EvtRender(0, one, 1, size * sizeof(char), to, out int used, out _) ? new string(to, 0, used / sizeof(char)).TrimEnd('\0') : null;
    }

    [LibraryImport("wevtapi.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] private static partial nint EvtQuery(nint session, string path, string query, uint flags, nint unused);
    [LibraryImport("wevtapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EvtNext(nint found, int size, [Out] nint[] events, uint wait, uint flags, out int count);
    [LibraryImport("wevtapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static unsafe partial bool EvtRender(nint context, nint one, uint what, int size, char* room, out int used, out int properties);
    [LibraryImport("wevtapi.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EvtClose(nint handle);
}
