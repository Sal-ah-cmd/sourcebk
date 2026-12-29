using System.Globalization;
using System.IO.Compression;

namespace SourceBK;

/// <summary>
/// A snapshot of a program's own settings, taken before each update, so that a bad update can't ruin them for good. Only
/// the files that are the user's, not the ones that came with the build. The last few are kept.
/// </summary>
public static class Backups
{
    const int Keep = 5;
    const long EachMost = 20L << 20, AllMost = 60L << 20;
    const string When = "yyyyMMdd-HHmmss";

    /// <summary>Saves the user's own files from the app folder before it's replaced. Does nothing if there are none.</summary>
    public static void Save(ProgramFolder folder, Built installed)
    {
        if (installed.Brief) return; // Needs the list of files to tell the user's from the build's.
        long total = 0;
        List<string> take = [];
        foreach (string file in SourceBK.Keep.Others(folder.App, installed))
        {
            long size = new FileInfo(Path.Combine(folder.App, file)).Length;
            if (size > EachMost || total + size > AllMost) continue; // A snapshot of settings, not of a program's whole data.
            total += size;
            take.Add(file);
        }
        if (take.Count == 0) return;
        Directory.CreateDirectory(folder.Backups);
        string zip = Path.Combine(folder.Backups, DateTimeOffset.UtcNow.ToString(When, CultureInfo.InvariantCulture) + ".zip");
        if (File.Exists(zip)) return; // One a second is plenty.
        File.Delete(zip + ".new");
        using (ZipArchive archive = ZipFile.Open(zip + ".new", ZipArchiveMode.Create))
            foreach (string file in take) archive.CreateEntryFromFile(Path.Combine(folder.App, file), file.Replace('\\', '/'));
        Files.Retry(() => File.Move(zip + ".new", zip, true));
        foreach (string old in Zips(folder).Skip(Keep)) File.Delete(old);
    }

    static List<string> Zips(ProgramFolder folder) =>
        Directory.Exists(folder.Backups) ? [.. Directory.GetFiles(folder.Backups, "*.zip").OrderByDescending(Path.GetFileName, StringComparer.Ordinal)] : [];

    /// <summary>The saved snapshots, newest first: the name to restore by, when it was taken, and how many files it holds.</summary>
    public static List<(string Name, DateTimeOffset When, int Count)> List(ProgramFolder folder)
    {
        List<(string, DateTimeOffset, int)> all = [];
        foreach (string zip in Zips(folder))
        {
            string name = Path.GetFileNameWithoutExtension(zip);
            DateTimeOffset at = DateTimeOffset.TryParseExact(name, When, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset parsed) ? parsed : File.GetLastWriteTimeUtc(zip);
            try { using ZipArchive archive = ZipFile.OpenRead(zip); all.Add((name, at, archive.Entries.Count)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { }
        }
        return all;
    }

    /// <summary>Puts a snapshot's files back into the app folder, overwriting what's there now.</summary>
    public static void Restore(ProgramFolder folder, string name)
    {
        string zip = Path.Combine(folder.Backups, name + ".zip");
        if (!File.Exists(zip)) throw new Problem(Lang.Tabs.BackupGone);
        using ZipArchive archive = ZipFile.OpenRead(zip);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (entry.FullName.EndsWith('/')) continue;
            string to = Path.GetFullPath(Path.Combine(folder.App, entry.FullName));
            if (!Files.Inside(folder.App, to)) throw new Problem(Lang.Tabs.BackupBad);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            entry.ExtractToFile(to, true);
        }
    }
}
