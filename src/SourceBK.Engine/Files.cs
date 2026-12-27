using System.Security.Cryptography;
using System.Text;

namespace SourceBK;

/// <summary>File work that has to survive antivirus, power cuts, read-only files and linked folders.</summary>
public static class Files
{
    public static readonly StringComparer Names = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>Replaces a file in one step, so a full disk or a power cut leaves the old one, never half a new one.</summary>
    public static void Write(string file, string text)
    {
        string fresh = file + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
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

    /// <summary>Deletes a folder with everything in it. A link inside is removed, what it points to stays.</summary>
    public static void Delete(string folder)
    {
        if (!Directory.Exists(folder)) return;
        try { Retry(() => Remove(folder)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new Problem($"Couldn't clear {folder}. Close anything using it and try again.");
        }

        static void Remove(string dir)
        {
            foreach (string file in Directory.GetFiles(dir))
            {
                FileAttributes attributes = File.GetAttributes(file);
                if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            foreach (string sub in Directory.GetDirectories(dir))
                if (IsLink(sub)) Directory.Delete(sub, false);
                else Remove(sub);
            Directory.Delete(dir, false);
        }
    }

    public static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        foreach (string dir in Directory.GetDirectories(from)) if (!IsLink(dir)) Copy(dir, Path.Combine(to, Path.GetFileName(dir)));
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
