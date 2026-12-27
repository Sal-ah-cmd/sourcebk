using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>A Windows notification, without anything staying near the clock afterwards.</summary>
public static unsafe partial class Notice
{
    const uint Own = 0x8001, Clicked = 0x405, TimedOut = 0x404, Hidden = 0x403;
    static bool clicked, done;

    /// <summary>Shows it and waits until it's gone. True if the user clicked on it.</summary>
    public static bool Show(string title, string text, TimeSpan patience)
    {
        if (!OperatingSystem.IsWindows()) return false;
        clicked = done = false;
        nint self = GetModuleHandleW(0), window;
        fixed (char* name = "SourceBK.Notice")
        {
            WindowClass type = new() { Size = (uint)sizeof(WindowClass), Handler = &Handle, Instance = self, Name = name };
            RegisterClassExW(&type);
            window = CreateWindowExW(0, name, name, 0, 0, 0, 0, 0, 0, 0, self, 0);
        }
        if (window == 0) return false;
        IconData data = new() { Size = (uint)sizeof(IconData), Window = window, Id = 1, Flags = 1 | 2 | 4 | 0x10, Message = Own, InfoFlags = 4 | 0x20 | 0x80 }; // Own picture, large, quiet in focus time.
        ushort index = 0;
        fixed (char* path = new string(Environment.ProcessPath ?? "") + new string('\0', 260)) data.Icon = data.Balloon = ExtractAssociatedIconW(self, path, &index);
        Put(title, data.InfoTitle, 64);
        Put(text, data.Info, 256);
        Put("SourceBK", data.Tip, 128);
        try
        {
            if (Shell_NotifyIconW(0, &data) == 0) return false;
            long end = Environment.TickCount64 + (long)patience.TotalMilliseconds;
            while (!done && Environment.TickCount64 < end)
            {
                Message message;
                while (PeekMessageW(&message, 0, 0, 0, 1) != 0) { TranslateMessage(&message); DispatchMessageW(&message); }
                Thread.Sleep(50);
            }
            Shell_NotifyIconW(2, &data);
        }
        finally
        {
            DestroyWindow(window);
            if (data.Icon != 0) DestroyIcon(data.Icon);
        }
        return clicked;
    }

    static void Put(string text, char* to, int room)
    {
        int length = Math.Min(text.Length, room - 1);
        text.AsSpan(0, length).CopyTo(new Span<char>(to, room));
        to[length] = '\0';
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static nint Handle(nint window, uint message, nint w, nint l)
    {
        if (message != Own) return DefWindowProcW(window, message, w, l);
        uint what = (uint)l & 0xFFFF;
        if (what == Clicked) clicked = done = true;
        if (what is TimedOut or Hidden) done = true;
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct WindowClass
    {
        public uint Size, Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint> Handler;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public char* Menu, Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        public fixed char Tip[128];
        public uint State, StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint Balloon;
    }

    [StructLayout(LayoutKind.Sequential)] struct Message { public nint Window; public uint Id; public nint W, L; public uint Time; public int X, Y; public uint More; }

    [LibraryImport("kernel32.dll")] private static partial nint GetModuleHandleW(nint name);
    [LibraryImport("user32.dll")] private static partial ushort RegisterClassExW(WindowClass* type);
    [LibraryImport("user32.dll")] private static partial nint CreateWindowExW(uint extended, char* type, char* name, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcW(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll")] private static partial int DestroyWindow(nint window);
    [LibraryImport("user32.dll")] private static partial int DestroyIcon(nint icon);
    [LibraryImport("user32.dll")] private static partial int PeekMessageW(Message* message, nint window, uint first, uint last, uint remove);
    [LibraryImport("user32.dll")] private static partial int TranslateMessage(Message* message);
    [LibraryImport("user32.dll")] private static partial nint DispatchMessageW(Message* message);
    [LibraryImport("shell32.dll")] private static partial int Shell_NotifyIconW(uint what, IconData* data);
    [LibraryImport("shell32.dll")] private static partial nint ExtractAssociatedIconW(nint self, char* path, ushort* index);
}
