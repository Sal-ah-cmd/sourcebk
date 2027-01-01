using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>File work that has to survive antivirus, power cuts, read-only files and linked folders.</summary>
public static partial class Files
{
    public static readonly StringComparer Names = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Replaces a file in one step, so a full disk or a power cut leaves the old one, never half a new one.</summary>
    public static void Write(string file, string text)
    {
        string fresh = file + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.Delete(fresh); // Never write through a link that something left there.
        using (FileStream stream = File.Create(fresh))
        {
            stream.Write(new UTF8Encoding(false).GetBytes(text));
            stream.Flush(true);
        }
        Retry(() => File.Move(fresh, file, true));
    }

    /// <summary>Antivirus, or a program that is just closing, can hold on to a file for a moment. Tries for 10 seconds.</summary>
    public static void Retry(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 20) { }
            Thread.Sleep(500);
        }
    }

    /// <summary>A folder that only points to another one. What's behind it belongs to someone else, so nothing looks inside.</summary>
    public static bool IsLink(string dir) => (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0;

    /// <summary>True if no folder on the way from "folder" to "path" is a link that leads somewhere else.</summary>
    public static bool Straight(string folder, string path)
    {
        for (string? at = Path.GetDirectoryName(path); at != null && at.Length > folder.Length; at = Path.GetDirectoryName(at)) if (Directory.Exists(at) && IsLink(at)) return false;
        return true;
    }

    /// <summary>Every file in a folder as a path relative to it. Linked folders are reported, not entered.</summary>
    public static List<string> List(string folder, List<string>? links = null)
    {
        List<string> files = [];
        Collect(folder);
        return files;

        void Collect(string dir)
        {
            foreach (string file in Directory.GetFiles(dir)) files.Add(Path.GetRelativePath(folder, file));
            foreach (string sub in Directory.GetDirectories(dir))
                if (IsLink(sub)) links?.Add(Path.GetRelativePath(folder, sub));
                else Collect(sub);
        }
    }

    /// <summary>What a folder takes up, linked folders left out. A build may be changing it meanwhile, so what disappears while looking isn't counted.</summary>
    public static long Size(string folder)
    {
        long bytes = 0;
        foreach (FileInfo file in new DirectoryInfo(folder) is { Exists: true } dir ? dir.EnumerateFiles("*", Everything) : [])
            try { bytes += file.Length; }
            catch (IOException) { }
        return bytes;
    }

    static readonly EnumerationOptions Everything = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };

    /// <summary>Puts files and folders of the user's into the Recycle Bin. Where there's none, Windows asks before it deletes them for good.</summary>
    public static unsafe void Recycle(IReadOnlyList<string> paths)
    {
        List<string> there = [.. paths.Where(Path.Exists).Select(Path.GetFullPath)];
        if (there.Count == 0) return;
        if (!OperatingSystem.IsWindows()) { foreach (string path in there) if (File.Exists(path)) File.Delete(path); else Delete(path); return; }
        const ushort undo = 0x40, noQuestions = 0x10, silent = 0x4, noErrors = 0x400, warnIfForGood = 0x4000;
        int result;
        bool stopped;
        fixed (char* from = string.Join('\0', there) + "\0\0")
        {
            FileOperation what = new() { Do = 3, From = from, Flags = undo | noQuestions | silent | noErrors | warnIfForGood };
            result = SHFileOperationW(&what);
            stopped = what.Aborted != 0;
        }
        if (result != 0 || stopped) throw new Problem(Lang.Storage.NotRecycled(string.Join(", ", there)));
    }

    [StructLayout(LayoutKind.Sequential)] unsafe struct FileOperation { public nint Window; public uint Do; public char* From, To; public ushort Flags; public int Aborted; public nint Names; public char* Title; }
    [LibraryImport("shell32.dll")] private static unsafe partial int SHFileOperationW(FileOperation* what);

    /// <summary>Some tools protect what they've made from changes, folders included. Go does that with every part that it downloads. Windows deletes nothing that's marked like that.</summary>
    public static void Loose(string path)
    {
        FileAttributes now = File.GetAttributes(path);
        if ((now & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, (now & FileAttributes.Directory) != 0 ? FileAttributes.Directory : FileAttributes.Normal);
    }

    /// <summary>Deletes a folder with everything in it. A link inside is removed, what it points to stays.</summary>
    public static void Delete(string folder)
    {
        bool link = new DirectoryInfo(folder).LinkTarget != null; // Also one that leads nowhere anymore.
        if (!link && !Directory.Exists(folder)) return;
        try { Retry(() => { if (!link) Remove(folder); else if (OperatingSystem.IsWindows()) Directory.Delete(folder, false); else File.Delete(folder); }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new Problem(Lang.Download.CouldntClear(folder));
        }

        static void Remove(string dir)
        {
            Loose(dir);
            foreach (string file in Directory.GetFiles(dir))
            {
                Loose(file);
                File.Delete(file);
            }
            foreach (string sub in Directory.GetDirectories(dir))
                if (IsLink(sub)) Directory.Delete(sub, false);
                else Remove(sub);
            Directory.Delete(dir, false);
        }
    }

    /// <summary>
    /// Makes a folder hold these files, as they are in "from". Leaves alone what's the same already, so that a build goes on
    /// from where the last one was, and takes away what was in "before" and isn't there anymore. A build could have left links
    /// in the folder that lead out of it. Those are removed first, so nothing is ever written through one.
    /// </summary>
    public static void Match(string from, IReadOnlyList<string> files, string to, IEnumerable<string> before, CancellationToken cancel)
    {
        Directory.CreateDirectory(to);
        Unlink(to);
        HashSet<string> now = new(files, Names);
        foreach (string gone in before) if (!now.Contains(gone) && Path.Combine(to, gone) is var old && Inside(to, old) && File.Exists(old)) Gone(old);
        foreach (string file in files)
        {
            cancel.ThrowIfCancellationRequested();
            string source = Path.Combine(from, file), target = Path.Combine(to, file);
            if (!Inside(to, target)) throw new Problem(Lang.Download.Outside(file));
            if (Equal(source, target)) continue;
            if (Directory.Exists(target)) Delete(target); // Was a folder before.
            Clear(Path.GetDirectoryName(target)!);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (File.Exists(target)) Gone(target);
            // Only what's in it. Windows also marks files that came from the internet, and some build tools refuse those. The
            // time is now, because build tools go by the time, and for them this file is new.
            using (FileStream input = new(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), output = File.Create(target)) input.CopyTo(output);
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(source) & UnixFileMode.UserExecute) != 0) File.SetUnixFileMode(target, File.GetUnixFileMode(target) | UnixFileMode.UserExecute);
        }

        static void Gone(string file)
        {
            if ((File.GetAttributes(file) & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) == FileAttributes.ReadOnly) File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }

        // Where there's to be a folder now, a file may be in the way.
        void Clear(string dir)
        {
            for (string at = dir; Inside(to, at) && at.Length > to.Length; at = Path.GetDirectoryName(at)!) if (File.Exists(at)) Gone(at);
        }
    }

    /// <summary>Takes every link out of a folder. What they lead to stays as it is.</summary>
    public static void Unlink(string dir)
    {
        foreach (FileSystemInfo item in new DirectoryInfo(dir).GetFileSystemInfos())
        {
            bool folder = item is DirectoryInfo;
            if ((item.Attributes & FileAttributes.ReparsePoint) == 0) { if (folder) Unlink(item.FullName); }
            else if (folder && OperatingSystem.IsWindows()) Directory.Delete(item.FullName, false);
            else if (folder || item.LinkTarget != null) File.Delete(item.FullName); // Windows marks some plain files in the same way.
        }
    }

    /// <summary>True if both are files with the same content.</summary>
    public static bool Equal(string a, string b)
    {
        if (!File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length) return false;
        using FileStream x = new(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16), y = new(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16);
        byte[] m = new byte[1 << 16], n = new byte[1 << 16];
        while (x.ReadAtLeast(m, m.Length, false) is > 0 and int got)
            if (y.ReadAtLeast(n, n.Length, false) != got || !m.AsSpan(0, got).SequenceEqual(n.AsSpan(0, got))) return false;
        return true;
    }

    /// <summary>
    /// Copies a folder, without what linked folders in it lead to. "within" is for one that a stranger's build has filled:
    /// then a linked file only counts if it leads to another one in there, and not to one of the user's.
    /// </summary>
    public static void Copy(string from, string to, string? within = null)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) if (within == null || Stays(file, within)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        foreach (string dir in Directory.GetDirectories(from)) if (!IsLink(dir)) Copy(dir, Path.Combine(to, Path.GetFileName(dir)), within);
    }

    /// <summary>False for a file or folder that is a link out of "within", or that can only be reached through one.</summary>
    public static bool Stays(string path, string within)
    {
        if (!Straight(within, path)) return false;
        if (!Linked(path)) return true;
        if (Directory.Exists(path)) return false;
        return new FileInfo(path).ResolveLinkTarget(true) is { Exists: true } real && Inside(within, real.FullName) && Straight(within, real.FullName);
    }

    /// <summary>True for a link, also if it leads nowhere anymore. False if there's nothing.</summary>
    public static bool Linked(string path)
    {
        try { return IsLink(path); }
        catch (IOException) { return false; }
    }

    public static string Hash(string file)
    {
        using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>The fingerprint of every file in a folder, except the ones named in "skip".</summary>
    public static SortedDictionary<string, string> Fingerprints(string folder, params string[] skip)
    {
        List<string> files = List(folder);
        files.RemoveAll(f => skip.Contains(f, Names));
        string[] prints = new string[files.Count];
        Parallel.For(0, files.Count, i => prints[i] = Hash(Path.Combine(folder, files[i])));
        SortedDictionary<string, string> all = new(StringComparer.Ordinal);
        for (int i = 0; i < prints.Length; i++) all[files[i].Replace('\\', '/')] = prints[i];
        return all;
    }

    /// <summary>True if "path" lies inside "folder". Used wherever a name comes from a recipe or an archive.</summary>
    public static bool Inside(string folder, string path)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Path.EndsInDirectorySeparator(root)) root += Path.DirectorySeparatorChar; // A whole drive ends in one already.
        return (Path.GetFullPath(path) + Path.DirectorySeparatorChar).StartsWith(root,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
