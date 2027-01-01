using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>Why something in the background waits.</summary>
public enum Later { No, Battery, Metered, Day, Here }

/// <summary>When updates may be built in the background, as it's written in the settings.</summary>
public static class Moment
{
    public const string Any = "any", Night = "night", Idle = "idle";

    /// <summary>Someone who has just stopped typing isn't away yet. A little less than what Windows calls idle, or its own sign could come just too early.</summary>
    internal static readonly TimeSpan Quiet = TimeSpan.FromMinutes(3);

    /// <summary>True between two hours of the day. The night can begin on the day before.</summary>
    public static bool Between(int hour, int from, int to) => from == to || (from < to ? hour >= from && hour < to : hour >= from || hour < to);

    /// <summary>Whether an update can be built now, or what it waits for. "loads" says whether it has to be downloaded.</summary>
    public static Later Now(Settings settings, DateTime now, bool loads) =>
        Power.OnBattery ? Later.Battery
        : settings.BuildWhen == Night && !Between(now.Hour, settings.NightFrom, settings.NightTo) ? Later.Day
        : settings.BuildWhen == Idle && Power.Away() < Quiet ? Later.Here
        : loads && settings.WaitForHotspot && Network.Metered ? Later.Metered : Later.No;
}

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

    /// <summary>How long nobody has touched the mouse or the keyboard. Tests put something else here.</summary>
    internal static Func<TimeSpan> Away { get; set; } = () =>
    {
        LastInput last = new() { Size = 8 };
        return OperatingSystem.IsWindows() && GetLastInputInfo(ref last) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.Time)) : TimeSpan.Zero;
    };

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] struct Status { public byte Line, Battery, Percent, Saver; public uint Left, Full; }

    [LibraryImport("kernel32.dll")] private static partial uint SetThreadExecutionState(uint flags);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetSystemPowerStatus(out Status status);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetLastInputInfo(ref LastInput last);
    [LibraryImport("shell32.dll")] private static partial int SHQueryUserNotificationState(out int state);
}
