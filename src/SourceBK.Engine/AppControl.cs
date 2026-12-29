using Microsoft.Win32;

namespace SourceBK;

/// <summary>
/// Windows 11 can block every program that has no signature and that Microsoft doesn't know. What someone builds is always
/// one of those, and there are no exceptions. SourceBK only looks whether that's on. It never changes it.
/// </summary>
public static class AppControl
{
    /// <summary>What Windows has written down: 1 is on, 2 is watching whether it would be in the way. Tests put something else here.</summary>
    internal static Func<int> Read { get; set; } = Written;

    static int Written()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy");
            return key?.GetValue("VerifiedAndReputablePolicyState") is int state ? state : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return 0; }
    }

    public static bool On => Read() == 1;

    /// <summary>Nothing is blocked yet. Windows decides by itself whether it turns it on.</summary>
    public static bool Watching => Read() == 2;

    /// <summary>What there is to say about it before something is built, or null.</summary>
    public static string? About => Read() switch { 1 => Lang.Check.AppControl, 2 => Lang.Check.AppControlWatches, _ => null };

    /// <summary>The code Windows gives for a program that isn't allowed to start: ERROR_SYSTEM_INTEGRITY_POLICY_VIOLATION.</summary>
    internal const int Blocked = 4551;
}
