namespace SourceBK;

/// <summary>What one program takes up.</summary>
public sealed record ProgramShare(Entry Entry, long Program, long Source, long Build)
{
    /// <summary>When its build files were last of use.</summary>
    public DateTimeOffset Used { get; init; }
}

/// <summary>One shared tool, and which programs need it for their next build.</summary>
public sealed record ToolShare(string Folder, string Name, string Version, long Bytes, List<string> UsedBy);

/// <summary>What stays of a program that was removed.</summary>
public sealed record Remains(string Id, string Name, string Folder, long Bytes);

/// <summary>Everything that SourceBK has on this PC, by what it is.</summary>
public sealed record Usage(List<ProgramShare> Programs, List<ToolShare> Tools, List<Remains> Kept, long Other)
{
    public long OfPrograms => Programs.Sum(p => p.Program) + Kept.Sum(k => k.Bytes);
    public long OfSource => Programs.Sum(p => p.Source) + Other;
    public long OfBuilds => Programs.Sum(p => p.Build);
    public long OfTools => Tools.Sum(t => t.Bytes);
    public long All => OfPrograms + OfSource + OfBuilds + OfTools;
}

/// <summary>
/// What takes up space, and getting some of it back. Only build files are ever cleared by themselves: they can be made
/// again. Programs, the versions before, their source and whatever is the user's never are.
/// </summary>
public static class Storage
{
    /// <summary>Build files that nobody needed for this long are worth clearing.</summary>
    public static readonly TimeSpan Rest = TimeSpan.FromDays(60);

    /// <summary>With less room than this, builds start to fail and Windows gets slow.</summary>
    public const long Low = 5L << 30;

    public static Usage Measure(Library library, CancellationToken cancel = default)
    {
        List<Entry> programs = library.Programs();
        Dictionary<string, List<string>> users = [];
        foreach (Entry entry in programs)
            foreach (string folder in library.Tools.Uses(entry.Choices.Makers ? null : entry.Recipe.For(library.System)))
                (users.TryGetValue(folder, out List<string>? names) ? names : users[folder] = []).Add(entry.Recipe.Name);
        List<ProgramShare> shares = [];
        foreach (Entry entry in programs)
        {
            cancel.ThrowIfCancellationRequested();
            ProgramFolder f = entry.Folder;
            long source = Files.Size(f.Given), build = Files.Size(f.Work);
            shares.Add(new(entry, f.Size() - source - build, source, build) { Used = Used(entry) });
        }
        return new(shares, [.. library.Tools.Installed().Select(t => new ToolShare(t.Folder, t.Name, t.Version, t.Bytes, users.GetValueOrDefault(t.Folder) ?? []))], library.Remaining(),
            Files.Size(library.Home.Downloaded));
    }

    /// <summary>The log is written during every build, also one that failed.</summary>
    static DateTimeOffset Used(Entry entry) => File.Exists(entry.Folder.Log) ? File.GetLastWriteTimeUtc(entry.Folder.Log) : (entry.Waiting ?? entry.Installed)?.Date ?? DateTimeOffset.UnixEpoch;

    /// <summary>Programs whose build files have gone unused for long, the longest first.</summary>
    public static List<ProgramShare> Idle(Usage usage, DateTimeOffset now) => [.. usage.Programs.Where(p => p.Build > 0 && now - p.Used > Rest).OrderBy(p => p.Used)];

    /// <summary>
    /// Clears build files, the ones that have gone unused the longest first, until everything fits into the limit. Returns
    /// what's still too much, which is nothing most of the time.
    /// </summary>
    internal static long Fit(Library library, long most, Action<string> log)
    {
        if (most <= 0) return 0;
        Usage usage = Measure(library);
        long over = usage.All - most;
        foreach (ProgramShare share in usage.Programs.Where(p => p.Build > 0 && library.Still(p.Entry.Folder)).OrderBy(p => p.Used))
        {
            if (over <= 0) return 0;
            Library.Clear(share.Entry.Folder);
            long left = Files.Size(share.Entry.Folder.Work);
            over -= share.Build - left;
            log(Lang.Storage.Cleared(share.Entry.Recipe.Name, share.Build - left));
        }
        return Math.Max(0, over);
    }

    /// <summary>How room on a drive is found out. Tests put something else here.</summary>
    public static Func<string, long> Room { get; internal set; } = Place.Free;

    /// <summary>How much room is left on the drive with the library, if that's little. Otherwise null.</summary>
    public static long? Short(Home home) => Room(home.Root) is > 0 and < Low and var free ? free : null;

    /// <summary>The drive with the library, "D:".</summary>
    public static string Drive(Home home) => Path.GetPathRoot(home.Root)!.TrimEnd('\\');

    /// <summary>True once a week while room is short, so that the notification doesn't come with every check.</summary>
    internal static bool Say(Home home, DateTimeOffset now)
    {
        string mark = Path.Combine(home.Root, "low");
        if (Short(home) == null) { File.Delete(mark); return false; }
        if (File.Exists(mark) && now - File.GetLastWriteTimeUtc(mark) < TimeSpan.FromDays(7)) return false;
        File.WriteAllText(mark, "");
        File.SetLastWriteTimeUtc(mark, now.UtcDateTime);
        return true;
    }
}
