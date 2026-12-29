using System.Runtime.InteropServices;

namespace SourceBK;

/// <summary>A drive whose files have no permissions, such as "PHOTOS (E:)". The id stays the same wherever it's plugged in.</summary>
public sealed record OpenDrive(string Letter, string Label, string Id)
{
    public string Name => Label.Length > 0 ? $"{Label} ({Letter})" : Letter;
    public static string Names(IEnumerable<OpenDrive> drives) => string.Join(", ", drives.Select(d => d.Name));
}

/// <summary>
/// The lock around a build is made of Windows' own file permissions. Files on most USB sticks have none, so a build could
/// get at them. Windows' stricter sandbox doesn't change that for every drive, and with it many programs don't build.
/// </summary>
public static partial class OpenDrives
{
    /// <summary>How the drives are listed. Tests put something else here.</summary>
    internal static Func<IReadOnlyList<OpenDrive>> List { get; set; } = Here;

    /// <summary>The drives of this PC that a build could reach.</summary>
    public static IReadOnlyList<OpenDrive> Now() => List();

    static List<OpenDrive> Here()
    {
        List<OpenDrive> all = [];
        if (!OperatingSystem.IsWindows()) return all;
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is not (DriveType.Removable or DriveType.Fixed) || !drive.IsReady || Locks(drive.DriveFormat)) continue;
                string letter = drive.Name[..2], label = drive.VolumeLabel ?? "";
                all.Add(new(letter, label, Serial(drive.Name) is { } serial ? $"{serial:x8}" : letter));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // Unplugged a moment ago, or locked by BitLocker.
        }
        return all;
    }

    /// <summary>True for the file systems that know who may do what with a file.</summary>
    internal static bool Locks(string format) => format is "NTFS" or "ReFS" or "CSVFS";

    /// <summary>Another number as soon as a drive letter comes or goes. Asking costs next to nothing.</summary>
    internal static uint Letters() => OperatingSystem.IsWindows() ? GetLogicalDrives() : 0;

    static unsafe uint? Serial(string root)
    {
        uint serial;
        return GetVolumeInformationW(root, null, 0, &serial, null, null, null, 0) ? serial : null;
    }

    [LibraryImport("kernel32.dll")] private static partial uint GetLogicalDrives();
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool GetVolumeInformationW(string root, char* name, uint room, uint* serial, uint* longest, uint* flags, char* format, uint more);
}

/// <summary>
/// Stands between a build and the drives that Windows can't lock. While one is plugged in, nothing of a project runs. A
/// build that's running when one comes is frozen until it's gone again, or until the user lets the build go on.
/// </summary>
public sealed class DriveGuard : IDisposable
{
    readonly Lock gate = new();
    readonly HashSet<string> allowed;
    readonly bool waits;
    readonly Action<string> log;
    readonly List<IRunning> running = [];
    readonly ManualResetEventSlim over = new();
    volatile IReadOnlyList<OpenDrive> held = [];
    string? broken;

    /// <summary>What the build stands still for right now. Empty while it runs.</summary>
    public IReadOnlyList<OpenDrive> Held => held;

    /// <summary>"waits" is for a build that someone started. One in the background is stopped instead, and tried again the next time.</summary>
    public DriveGuard(IEnumerable<string> allowed, bool waits, Action<string> log)
    {
        (this.allowed, this.waits, this.log) = ([.. allowed], waits, log);
        new Thread(Watch) { IsBackground = true, Name = "Drives" }.Start();
    }

    void Watch()
    {
        uint letters = OpenDrives.Letters();
        for (int i = 1; !over.Wait(50); i++)
        {
            uint now = OpenDrives.Letters();
            if (now == letters && i % 20 != 0) continue; // A card reader keeps its letter, so now and then it looks closer.
            if ((now & ~letters) != 0) Freeze(); // First stop, then look what it is.
            letters = now;
            Look();
        }
    }

    void Freeze()
    {
        lock (gate) foreach (IRunning one in running) one.Freeze();
    }

    void Look()
    {
        IReadOnlyList<OpenDrive> there = OpenDrives.Now();
        lock (gate)
        {
            bool stood = held.Count > 0;
            held = [.. there.Where(d => !allowed.Contains(d.Id))];
            if (held.Count == 0)
            {
                foreach (IRunning one in running) one.Thaw();
                if (stood) log(Lang.Build.GoesOn);
                return;
            }
            foreach (IRunning one in running) if (waits) one.Freeze(); else one.Kill();
            if (!waits && running.Count > 0) broken = OpenDrive.Names(held);
            if (!stood) log(Lang.Build.StandsStill(OpenDrive.Names(held)));
        }
    }

    /// <summary>Called before something of a project starts. Returns once nothing is in the way.</summary>
    internal void Pass(CancellationToken cancel)
    {
        for (Look(); held.Count > 0; Look())
        {
            if (!waits) throw new Problem(Lang.Build.DriveIn(OpenDrive.Names(held)));
            cancel.WaitHandle.WaitOne(200);
            cancel.ThrowIfCancellationRequested();
        }
    }

    /// <summary>From here on, this program is frozen while a drive is in the way. Until the result is disposed.</summary>
    internal IDisposable Mind(IRunning one)
    {
        lock (gate)
        {
            running.Add(one);
            if (held.Count > 0) one.Freeze();
        }
        return new Minded(this, one);
    }

    sealed class Minded(DriveGuard guard, IRunning one) : IDisposable
    {
        public void Dispose() { lock (guard.gate) guard.running.Remove(one); }
    }

    /// <summary>Throws if the last program was stopped because of a drive. That's not a failed build.</summary>
    internal void Check()
    {
        if (broken is { } names) throw new Problem(Lang.Build.DriveIn(names));
    }

    /// <summary>The user lets this build go on with the drives that are there now.</summary>
    public void GoOn()
    {
        lock (gate) allowed.UnionWith(held.Select(d => d.Id));
        Look();
    }

    public void Dispose() => over.Set();
}
