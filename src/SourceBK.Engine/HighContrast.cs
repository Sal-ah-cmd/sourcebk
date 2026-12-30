using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>The colors someone has picked in Windows because they can't read others well. They come before any theme.</summary>
public sealed record WindowsColors(Rgb Back, Rgb Text, Rgb Picked, Rgb OnPicked, Rgb Button, Rgb OnButton, Rgb Link, Rgb Off);

public static unsafe partial class HighContrast
{
    /// <summary>Those colors, or null while high contrast is off. Tests put something else here.</summary>
    internal static Func<WindowsColors?> Read { get; set; } = Ask;

    public static WindowsColors? Now => Read();

    static WindowsColors? Ask()
    {
        if (!OperatingSystem.IsWindows()) return null;
        Setting setting = new() { Size = (uint)sizeof(Setting) };
        if (!SystemParametersInfo(0x0042, setting.Size, &setting, 0) || (setting.Flags & 1) == 0) return null;
        return new(Color(5), Color(8), Color(13), Color(14), Color(15), Color(18), Color(26), Color(17));
    }

    /// <summary>Windows writes the red part last.</summary>
    static Rgb Color(int which) => GetSysColor(which) is var c ? new((byte)c, (byte)(c >> 8), (byte)(c >> 16)) : default;

    struct Setting { public uint Size, Flags; public nint Scheme; }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool SystemParametersInfo(uint what, uint size, Setting* value, uint how);
    [LibraryImport("user32.dll")] private static partial uint GetSysColor(int which);
}
