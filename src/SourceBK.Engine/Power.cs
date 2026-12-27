using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>Whether this is a good moment to build, and keeping the PC awake while it happens.</summary>
public static partial class Power
{
    /// <summary>Keeps the PC from going to sleep halfway through. The screen may still turn off.</summary>
    public static void StayAwake(bool on)
    {
        if (OperatingSystem.IsWindows()) SetThreadExecutionState(on ? 0x80000001 : 0x80000000);
    }

    public static bool OnBattery => OperatingSystem.IsWindows() && GetSystemPowerStatus(out Status status) && status.Line == 0;

    /// <summary>The same signal Windows uses to hold back notifications during games, videos and presentations.</summary>
    public static bool FullScreen => OperatingSystem.IsWindows() && SHQueryUserNotificationState(out int state) == 0 && state is >= 2 and <= 4;

    [StructLayout(LayoutKind.Sequential)] struct Status { public byte Line, Battery, Percent, Saver; public uint Left, Full; }

    [LibraryImport("kernel32.dll")] private static partial uint SetThreadExecutionState(uint flags);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetSystemPowerStatus(out Status status);
    [LibraryImport("shell32.dll")] private static partial int SHQueryUserNotificationState(out int state);
}
