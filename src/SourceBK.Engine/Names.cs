using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SourceBK;

/// <summary>
/// What the names of drives and devices mean to the programs in one cage. Windows keeps what's in a cage from NUL, the place
/// where output goes that nobody wants. Rust, Go and Python programs can't even start another one without it. So these
/// programs get a list of names of their own, on which NUL is a stand-in: nothing ever comes out of it, and what goes into
/// it is dropped. Nobody else on this PC sees that list, and NUL stays what it is for everyone else.
/// A program doesn't pass its list on to those it starts. So SourceBK has Windows stop each of them before its first step,
/// the way a debugger does, gives it the list, and lets it go on.
/// </summary>
sealed partial class Names : IDisposable
{
    const int Waiting = 64, Ends = 64;

    readonly CancellationTokenSource over = new();
    readonly string pipe = $"SourceBK.{Guid.NewGuid():N}", who;
    readonly List<nint> kept = []; // A name is gone as soon as nobody holds it anymore.
    readonly nint list;

    /// <summary>Null where Windows doesn't let SourceBK do that. Then it's without, and most builds work all the same.</summary>
    public static Names? For(string cage)
    {
        if (!OperatingSystem.IsWindows()) return null;
        Names names = new(cage);
        if (names.list != 0) return names;
        names.Dispose();
        return null;
    }

    unsafe Names(string cage)
    {
        who = WindowsProcess.Identity(cage).Value;
        string me = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{me})(A;;0x3;;;{who})S:(ML;;NW;;;LW)", 1, out nint rules, 0)) return; // In a cage they can be looked up, and not changed.
        try
        {
            About about = new() { Length = sizeof(About), Kind = 0x40, Rules = rules };
            if (NtCreateDirectoryObject(out nint made, 0xF000F, &about) < 0) return;
            kept.Add(made);
            for (int i = 0; i < Waiting; i++) _ = Listen(Pipe(i == 0));
            if (!Name("NUL", $@"\Device\NamedPipe\{pipe}")) return;
            // Drives that only this user has, such as the build's own B: and T:, aren't on it by themselves. All others are found anyway.
            foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ")
                if (Drives.Target($"{c}:") is { } target && target.StartsWith(@"\??\", StringComparison.Ordinal) && !Name($"{c}:", target)) return;
            list = made;

            bool Name(string name, string target)
            {
                fixed (char* n = name, t = target)
                {
                    Text called = new() { Length = (ushort)(name.Length * 2), Room = (ushort)(name.Length * 2), At = (nint)n }, means = new() { Length = (ushort)(target.Length * 2), Room = (ushort)(target.Length * 2), At = (nint)t };
                    About its = new() { Length = sizeof(About), In = made, Name = (nint)(&called), Kind = 0x40, Rules = rules };
                    if (NtCreateSymbolicLinkObject(out nint link, 0xF0001, &its, &means) < 0) return false;
                    kept.Add(link);
                    return true;
                }
            }
        }
        finally { LocalFree(rules); }
    }

    /// <summary>
    /// Starts a program and looks after it and all that it starts, until none of them is left. "start" must do it with the flag
    /// that's meant for debuggers, and says whether that went well. Windows tells only the thread that has started it.
    /// </summary>
    public bool Begin(Func<bool> start)
    {
        bool went = false;
        using ManualResetEventSlim done = new();
        new Thread(() =>
        {
            try { went = start(); }
            finally { done.Set(); }
            if (went) Follow();
        }) { IsBackground = true, Name = "Names", Priority = ThreadPriority.AboveNormal }.Start();
        done.Wait();
        return went;
    }

    unsafe void Follow()
    {
        const int exception = 1, begins = 3, ends = 5, loads = 6;
        byte* said = stackalloc byte[256]; // What happened, which program, which thread, and then 8 bytes each.
        for (int running = 1, first = 1; running > 0;)
        {
            if (!WaitForDebugEventEx(said, uint.MaxValue)) return;
            uint what = *(uint*)said, program = *(uint*)(said + 4), thread = *(uint*)(said + 8);
            nint file = *(nint*)(said + 16), its = *(nint*)(said + 24);
            uint answer = 0x00010002; // Go on.
            switch (what)
            {
                case begins:
                    if (first-- <= 0) running++;
                    Give(its);
                    if (file != 0) CloseHandle(file);
                    break;
                case ends: running--; break;
                case loads: if (file != 0) CloseHandle(file); break;
                case exception: answer = 0x80010001; break; // That's the program's own business.
            }
            ContinueDebugEvent(program, thread, answer);
        }
    }

    /// <summary>Has a program go by this list. To itself it looks like nobody is watching, or Windows would make it slow and careful.</summary>
    unsafe void Give(nint program)
    {
        nint folder = list, none = 0;
        NtSetInformationProcess(program, 23, &folder, sizeof(nint));
        nint* about = stackalloc nint[6];
        if (NtQueryInformationProcess(program, 0, about, 48, 0) >= 0 && about[1] != 0) WriteProcessMemory(program, about[1] + 2, &none, 1, 0);
        nint small = 0; // A 32-bit program has a second one of these.
        if (NtQueryInformationProcess(program, 26, &small, sizeof(nint), 0) >= 0 && small != 0) WriteProcessMemory(program, small + 2, &none, 1, 0);
    }

    async Task Listen(NamedPipeServerStream place)
    {
        while (true)
        {
            try { await place.WaitForConnectionAsync(over.Token).ConfigureAwait(false); }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException) { await place.DisposeAsync().ConfigureAwait(false); if (over.IsCancellationRequested) return; place = Pipe(false); continue; }
            NamedPipeServerStream next = Pipe(false); // First of all, so that whoever comes next doesn't stand before a closed door.
            _ = Drop(place);
            place = next;
        }
    }

    async Task Drop(NamedPipeServerStream from)
    {
        await using (from.ConfigureAwait(false))
            try
            {
                End(from.SafePipeHandle);
                byte[] room = new byte[4096];
                while (await from.ReadAsync(room, over.Token).ConfigureAwait(false) > 0) { }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException) { }
    }

    /// <summary>A message with nothing in it is what a reader takes for the end. Some ask more than once.</summary>
    static unsafe void End(SafePipeHandle pipe)
    {
        using ManualResetEvent done = new(false);
        for (int i = 0; i < Ends; i++)
        {
            NativeOverlapped over = new() { EventHandle = done.SafeWaitHandle.DangerousGetHandle() | 1 }; // The one at the end keeps it away from .NET's own.
            byte none = 0;
            if (!WriteFile(pipe, &none, 0, null, &over) && Marshal.GetLastPInvokeError() != 997 || !GetOverlappedResult(pipe, &over, out _, true)) return;
        }
    }

    unsafe NamedPipeServerStream Pipe(bool first)
    {
        string me = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{me})(A;;0x12019f;;;{who})S:(ML;;NW;;;LW)", 1, out nint rules, 0)) throw new Problem(Lang.Build.PrepareSandbox);
        try
        {
            SecurityAttributes attributes = new() { Length = (uint)sizeof(SecurityAttributes), Descriptor = rules };
            // Both ways, without waiting, and nobody else can have the name already. In messages, and not from other PCs.
            SafePipeHandle made = CreateNamedPipeW($@"\\.\pipe\{pipe}", 3u | 0x40000000 | (first ? 0x80000u : 0), 4 | 8, 255, 4096, 65536, 0, &attributes);
            return made.IsInvalid ? throw new Problem(Lang.Build.Windows(Lang.Build.PrepareSandbox, new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError()).Message)) : new(PipeDirection.InOut, true, false, made);
        }
        finally { LocalFree(rules); }
    }

    public void Dispose()
    {
        over.Cancel();
        foreach (nint handle in kept) CloseHandle(handle);
        kept.Clear();
    }

    struct Text { public ushort Length, Room; public nint At; }
    struct About { public int Length; public nint In, Name; public uint Kind; public nint Rules, Quality; }
    [StructLayout(LayoutKind.Sequential)] struct SecurityAttributes { public uint Length; public nint Descriptor; public int Inherit; }
    [LibraryImport("ntdll.dll")] private static unsafe partial int NtCreateDirectoryObject(out nint folder, uint access, About* about);
    [LibraryImport("ntdll.dll")] private static unsafe partial int NtCreateSymbolicLinkObject(out nint link, uint access, About* about, Text* target);
    [LibraryImport("ntdll.dll")] private static unsafe partial int NtSetInformationProcess(nint process, int what, void* value, int size);
    [LibraryImport("ntdll.dll")] private static unsafe partial int NtQueryInformationProcess(nint process, int what, void* value, int size, nint returned);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static unsafe partial bool WriteProcessMemory(nint process, nint at, void* from, nint size, nint written);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static unsafe partial bool WaitForDebugEventEx(void* said, uint time);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ContinueDebugEvent(uint process, uint thread, uint answer);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(nint handle);
    [LibraryImport("kernel32.dll")] private static partial nint LocalFree(nint pointer);
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] private static unsafe partial SafePipeHandle CreateNamedPipeW(string name, uint open, uint mode, uint most, uint output, uint input, uint time, SecurityAttributes* attributes);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out nint rules, nint size);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static unsafe partial bool WriteFile(SafePipeHandle file, byte* from, uint size, uint* got, NativeOverlapped* over);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static unsafe partial bool GetOverlappedResult(SafePipeHandle file, NativeOverlapped* over, out uint got, [MarshalAs(UnmanagedType.Bool)] bool wait);
}
