namespace SourceBK;

/// <summary>What came of starting a program for a moment. Without a code, it was still running at the end. "Windows" are the titles of what it showed.</summary>
public sealed record Tried(int? Code, IReadOnlyList<string> Windows);

/// <summary>
/// A new version is started once before it takes the place of the one that works. That happens in the sandbox, on a screen
/// that nobody sees, and some programs don't like it there. So what the new one does only counts if the one that's in use
/// now does better in the same place, or if a part of it is missing, because then it can't start anywhere.
/// </summary>
public static class Trial
{
    /// <summary>It stayed open, or did what it had to and ended without an error.</summary>
    public const string Good = "good";

    /// <summary>It ended by itself and said that something went wrong.</summary>
    public const string Ended = "ended";

    /// <summary>It crashed.</summary>
    public const string Crashed = "crashed";

    /// <summary>Windows can't start it in the sandbox at all. That says nothing about how it does outside of it.</summary>
    public const string Never = "never";

    internal const int NeverCode = unchecked((int)0xC0000269);

    /// <summary>How long a program is watched that shows no window. With one, it only takes a moment longer than that needs to come up.</summary>
    internal static TimeSpan Most { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// True for the codes that Windows ends a program with if it does something it can't go on from, such as using memory
    /// that isn't its own. Programs also have codes of their own, for "that file isn't there" and the like. Those are small.
    /// </summary>
    public static bool Crash(int code) => OperatingSystem.IsWindows()
        ? unchecked((uint)code) is >= 0xC0000001 and < 0xF0000000 and not 0xC000013A or 0x80000003 or 0x80131506 or 0x80131623 // Not if it was asked to stop, and also if it stopped itself. The last two are .NET's.
        : code is >= 132 and <= 139 and not 137;

    /// <summary>True if Windows, or .NET, couldn't even begin, because a file is missing that the program needs, or it's the wrong one.</summary>
    public static bool Incomplete(int code) => OperatingSystem.IsWindows()
        ? unchecked((uint)code) is 0xC0000135 or 0xC0000138 or 0xC0000139 or 0xC000007B or (>= 0x80008080 and <= 0x800080AF)
        : code == 127;

    public static string Of(Tried tried) => tried.Code is null or 0 ? Good : tried.Code == NeverCode ? Never : Crash(tried.Code.Value) || Incomplete(tried.Code.Value) ? Crashed : Ended;

    static int Rank(string how) => how == Good ? 2 : how == Ended ? 1 : 0;

    /// <summary>True if the new version did worse than the one in use, "before". Without one there's nothing to compare it with.</summary>
    public static bool Worse(string now, string? before) => before != null && Rank(now) < Rank(before);
}
