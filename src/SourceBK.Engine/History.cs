using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Something of SourceBK's that's somewhere on this PC, outside its own folder. "What" is one of the words below, "Where" which one: a kind of file, a command, a folder.</summary>
public sealed record Trace(string What, string Where)
{
    public const string Menu = "menu", Desktop = "desktop", Opens = "opens", Offers = "offers", Command = "command", Path = "path", Font = "font", AddOn = "add-on", Folder = "folder", Settings = "settings", Task = "task";
}

/// <summary>What was done, in one word.</summary>
public static class Did
{
    public const string Installed = "installed", Updated = "updated", Back = "back", Again = "again", Removed = "removed", Changed = "changed", Settings = "settings", Checks = "checks", Self = "self", Merged = "merged";
}

/// <summary>One thing that SourceBK did, with what it changed on this PC.</summary>
public sealed record Happened : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Id { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public string What { get; set; } = "";       // One of Did.
    public string Program { get; set; } = "";    // Its place in the library. Empty if it's about SourceBK itself.
    public string Name { get; set; } = "";
    public string? Source { get; set; }          // Of one that was removed, so that it can be added again.
    public string? From { get; set; }            // The version before, and the one since.
    public string? To { get; set; }
    public string? Fix { get; set; }             // A fix that the program has in it by itself now.
    public string? Saved { get; set; }           // The backup with the settings as they were before others were put back.
    public bool Alone { get; set; }              // In the background, without anyone asking for it.
    public List<Trace> Put { get; set; } = [];   // What's there since.
    public List<Trace> Taken { get; set; } = []; // What isn't there anymore.
}

/// <summary>
/// What SourceBK did, one line for each, in a file next to the library. It's only for the user of this PC. Nobody else gets it.
/// A line is only ever added at the end, so a window and a check in the background can both do that.
/// </summary>
public sealed partial class History(Home home)
{
    const int Most = 512 << 10; // Bytes. Then the older half goes.

    [GeneratedRegex(@"\r?\n\s*")] private static partial Regex Breaks();

    public void Add(Happened one)
    {
        // In a text, a new line is always written as "\n", so those that are left are only there to look nice.
        string line = Breaks().Replace(Json.Text(one with { Id = Guid.NewGuid().ToString("N")[..12], Date = one.Date == default ? DateTimeOffset.UtcNow : one.Date }), "") + "\n";
        try
        {
            Files.Retry(() => File.AppendAllText(home.History, line));
            if (new FileInfo(home.History).Length <= Most) return;
            List<string> kept = [];
            int size = 0;
            foreach (string old in File.ReadAllLines(home.History).Reverse()) if ((size += old.Length) < Most / 2 || kept.Count == 0) kept.Add(old); else break;
            kept.Reverse();
            Files.Write(home.History, string.Join('\n', kept) + "\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { } // What it's about was done anyway.
    }

    /// <summary>Everything that's still written down, the last first.</summary>
    public List<Happened> All()
    {
        if (!File.Exists(home.History)) return [];
        List<Happened> all = [];
        using StreamReader reader = new(new FileStream(home.History, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is { } line)
            try { if (line.Length > 0) all.Add(Json.Read(line, Json.Default.Happened)); }
            catch (Problem) { } // Cut off by a power cut, or from a newer SourceBK.
        all.Reverse();
        return all;
    }

    public void Clear() => File.Delete(home.History);
}

public sealed partial class Library
{
    History? history;
    public History History => history ??= new(Home);

    /// <summary>True in the background, where nobody asked for what's done.</summary>
    public bool Unattended { get; set; }

    /// <summary>What there is of a program outside SourceBK's folder, as it is right now.</summary>
    public List<Trace> Traces(Entry entry)
    {
        List<Trace> all = [.. destinations.SelectMany(d => d.Traces(entry))];
        foreach (string folder in entry.Choices.Locked?.Folders ?? []) all.Add(new(Trace.Folder, folder));
        return all;
    }

    /// <summary>Writes down what was done. Without a word for it, only if something is different than before.</summary>
    void Remember(Entry entry, List<Trace> before, List<Trace> after, Happened? what = null)
    {
        List<Trace> put = [.. after.Except(before)], taken = [.. before.Except(after)];
        // What opens a kind of file is offered for it, too. One that did and doesn't anymore is still told from one that never did.
        taken.RemoveAll(t => t.What is Trace.Opens or Trace.Offers && put.Exists(p => p.What is Trace.Opens or Trace.Offers && p.Where == t.Where));
        if (what == null && put.Count == 0 && taken.Count == 0) return;
        History.Add((what ?? new() { What = Did.Changed }) with { Program = entry.Id, Name = entry.Recipe.Name, Alone = Unattended, Put = put, Taken = taken });
    }

    /// <summary>Says what was done with the versions of a program.</summary>
    static Happened Versioned(Entry was, Built now) => new()
    {
        What = was.Installed is not { } had ? Did.Installed : had.Version == now.Version ? Did.Again : Versions.Newer(now.Version, had.Version) ? Did.Back : Did.Updated, From = was.Installed?.Version, To = now.Version,
    };

    /// <summary>Notes that Windows starts the check by itself now, or doesn't anymore.</summary>
    public void Checks(bool on) => History.Add(new() { What = Did.Checks, Put = on ? [new(Trace.Task, Schedule.Name)] : [], Taken = on ? [] : [new(Trace.Task, Schedule.Name)] });

    /// <summary>Notes that there's another version of SourceBK since the last time it ran.</summary>
    public void Ran()
    {
        if (!File.Exists(Home.Settings) || Settings.Ran == SelfUpdate.Version || FromNewer()) return;
        if (Settings.Ran is { } was) History.Add(new() { What = Did.Self, From = was, To = SelfUpdate.Version, Alone = Unattended });
        Settings = Settings with { Ran = SelfUpdate.Version };
    }

    // ---- Undoing ----

    /// <summary>
    /// True if one change can be taken back: it's still as that left it, and SourceBK is the one that decides about it. "now"
    /// is what there is of its program at the moment.
    /// </summary>
    public static bool Undoes(Happened done, Trace trace, List<Trace>? now)
    {
        if (now == null || trace.What is Trace.Path or Trace.Settings or Trace.Task) return false; // The folder with the commands goes with the last one of them.
        bool there = now.Exists(t => t.Where == trace.Where && (t.What == trace.What || trace.What is Trace.Opens or Trace.Offers && t.What is Trace.Opens or Trace.Offers));
        return done.Put.Contains(trace) ? there : done.Taken.Contains(trace) && !there;
    }

    /// <summary>What can be taken back of something that was done.</summary>
    public List<Trace> Undoable(Happened done) => Still(done) is { } now ? [.. done.Put.Concat(done.Taken).Where(t => Undoes(done, t, now))] : [];

    List<Trace>? Still(Happened done) => done.Program.Length > 0 && Find(done.Program, true) is { Installed: not null } entry && entry.Recipe.Name == done.Name ? Traces(entry) : null;

    /// <summary>The last things that were done, with what can be taken back of each. Of every program, Windows is only asked once. With "id", only about one program.</summary>
    public List<(Happened Done, List<Trace> Can)> Past(string? id = null, int most = 500)
    {
        Dictionary<(string, string), List<Trace>?> there = [];
        List<(Happened, List<Trace>)> all = [];
        foreach (Happened done in History.All().Where(h => id == null || h.Program == id).Take(most))
        {
            List<Trace>? now = null;
            if (done.Put.Count + done.Taken.Count > 0 && !there.TryGetValue((done.Program, done.Name), out now)) there[(done.Program, done.Name)] = now = Still(done);
            all.Add((done, now == null ? [] : [.. done.Put.Concat(done.Taken).Where(t => Undoes(done, t, now))]));
        }
        return all;
    }

    /// <summary>True if the version before can go in again, because nothing has been installed since.</summary>
    public bool Returns(Happened done) => done.What is Did.Updated or Did.Back && Find(done.Program, true) is { Folder.Away: false } entry && entry.Installed?.Version == done.To && entry.Previous?.Version == done.From;

    /// <summary>True if the settings from before can be put back, because that backup is still here.</summary>
    public bool Resets(Happened done) => done is { What: Did.Settings, Saved: { } name } && Find(done.Program, true) is { Folder.Away: false } entry && SourceBK.Backups.List(entry.Folder).Any(b => b.Name == name);

    /// <summary>Takes back some of the changes that came with something. That's a choice like any other, so it also holds for the next versions.</summary>
    public Entry Undo(Happened done, IReadOnlyCollection<Trace> traces)
    {
        Entry entry = Find(done.Program) ?? throw new Problem(Lang.Library.Gone(done.Name));
        List<Trace> can = Undoable(done);
        if (traces.Count == 0 || traces.Any(t => !can.Contains(t))) throw new Problem(Lang.History.Different);
        foreach (Trace trace in traces.Where(t => t.What == Trace.AddOn)) entry = Into(entry, trace.Where, !done.Put.Contains(trace));
        if (traces.Where(t => t.What == Trace.Folder).ToList() is { Count: > 0 } folders && entry.Choices.Locked is { } locked)
            entry = Lock(entry, locked with { Folders = [.. locked.Folders.Where(f => !folders.Exists(t => t.Where == f)), .. folders.Where(done.Taken.Contains).Select(t => t.Where)] });
        List<Trace> shown = [.. traces.Where(t => t.What is Trace.Menu or Trace.Desktop or Trace.Opens or Trace.Offers or Trace.Command or Trace.Font)];
        return shown.Count == 0 ? entry : Launch(entry, c => shown.Aggregate(c, (now, trace) => Without(now, trace, done.Put.Contains(trace))));
    }

    /// <summary>The choices with one thing not being put anywhere anymore, or again.</summary>
    static Choices Without(Choices c, Trace trace, bool off) => trace.What switch
    {
        Trace.Menu => c with { Menu = off ? false : null },
        Trace.Desktop => c with { Desktop = !off },
        Trace.Opens or Trace.Offers => c with { NotOpens = off ? [.. c.NotOpens.Append(trace.Where).Distinct()] : [.. c.NotOpens.Where(t => t != trace.Where)] },
        _ => c with { Not = off ? [.. c.Not.Append($"{trace.What} {trace.Where}").Distinct()] : [.. c.Not.Where(n => n != $"{trace.What} {trace.Where}")] },
    };

    /// <summary>True if the user took this one away. Others of its kind are still put there.</summary>
    public static bool Not(Entry entry, string what, string where) => entry.Choices.Not.Contains($"{what} {where}");
}
