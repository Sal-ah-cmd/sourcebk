namespace SourceBK;

/// <summary>How a program is doing, in the same words on every page.</summary>
static class Say
{
    /// <summary>One line below a program's name, and its color.</summary>
    public static (string Text, string Color) State(Shelved one, Job? job)
    {
        (string text, string color) = Doing(one, job);
        return (one.Entry.Installed?.File != null && one.Status is Status.UpToDate or Status.Pinned or Status.NewerOut ? $"{text}, {Lang.Makers.Mark}" : text, color);
    }

    static (string Text, string Color) Doing(Shelved one, Job? job)
    {
        Entry entry = one.Entry;
        if (entry.Folder.Away && one.Status == Status.NeedsYou) return (Lang.Moving.NoDriveShort, "Problem");
        if (one.Status is Status.UpToDate or Status.Pinned && entry.Choices.Install is Installs.Try or Installs.Zip) return (entry.Choices.Install == Installs.Try ? Lang.Programs.ToTry(Ui.Called(entry.Installed!.Version)) : Lang.Programs.AsZip(Ui.Called(entry.Installed!.Version)), "Quiet");
        string have = entry.Installed is { } built ? Ui.Called(built.Version) : Lang.Programs.NotBuilt, tried = job is { Release.Length: > 0 } ? job.Release : entry.Choices.Failed ?? "";
        return one.Status switch
        {
            Status.Building => (tried.Length == 0 ? Lang.Build.GettingReady : Lang.Programs.Building(Ui.Called(tried, false)), "Quiet"),
            Status.InLine => (Lang.Shelf.State(Status.InLine), "Quiet"),
            Status.NeedsYou => (entry.Question is { } asked ? Lang.Programs.NeedsYou(Ui.Called(asked.Release)) : Library.Shaky(entry) ? Lang.Programs.KeepsClosing(have) : entry.Choices.Odd.Count > 0 ? Lang.Programs.Odd(have) : Lang.Programs.Risky(have), "Problem"),
            Status.DidntBuild => (Lang.Programs.DidntBuild(tried.Length == 0 ? entry.Recipe.Name : Ui.Called(tried)), "Problem"),
            Status.Ready => (Lang.Programs.GoesIn(Ui.Called(entry.Waiting!.Version)), "Quiet"),
            Status.Pinned => (Lang.Programs.Stays(have), "Quiet"),
            Status.NewerOut => (Versions.IsCode(entry.Choices.Latest!) ? Lang.Programs.Newer(have) : Lang.Programs.IsOut(have, Versions.Pretty(entry.Choices.Latest!)), "Quiet"),
            Status.NotBuilt => (have, "Quiet"),
            _ => (entry.Choices.Gone != null ? Lang.Programs.Gone(have) : Library.Skipped(entry) is { } not ? entry.Choices.Passed ? Lang.Programs.Passed(have, Ui.Called(not, false)) : Lang.Programs.Back(have) : Lang.Programs.UpToDate(have), "Quiet"),
        };
    }

    /// <summary>Where a build is. The title next to it says what's being built, so that isn't said again.</summary>
    public static string Doing(Progress now) => now.Detail.Length == 0 ? now.Text : now.Text.StartsWith(Lang.Build.Building(""), StringComparison.Ordinal) ? now.Detail : $"{now.Text}, {now.Detail}";

    /// <summary>What the updates page lists: whatever is newer than what's installed, however far it got.</summary>
    public static bool News(Shelved one) => one.Status is Status.NeedsYou or Status.NewerOut or Status.Ready || one.Status is Status.DidntBuild or Status.Building or Status.InLine && one.Entry.Installed != null;

    /// <summary>When a newer version goes in by itself, or why it doesn't.</summary>
    public static string Wait(Library library, Entry entry, string found)
    {
        if (!library.Auto(entry)) return Lang.Program.UpToYou;
        if (entry.Choices.Failed == found) return Lang.Program.FailedBefore;
        int days = library.WaitDays(entry);
        if (!entry.Choices.Seen.TryGetValue(found, out DateTimeOffset seen)) return "";
        if (Versions.IsCode(found) && !Address.Local(entry.Recipe.Source)) return Lang.Program.CodeWeekly;
        double left = (seen.AddDays(days) - DateTimeOffset.UtcNow).TotalDays;
        return left <= 0 ? Lang.Program.NextCheck : Lang.Program.GoesInAfter(left);
    }

    /// <summary>What's said about a program with how long its build takes behind it, "Waits for its turn. Takes about 3 minutes". Without that if nobody knows, or if nothing is built for it.</summary>
    public static string Takes(Library library, Entry entry, string about) => entry.Choices.Makers || Expected.Of(library, entry.Recipe, entry) is not { Most: { TotalSeconds: >= 1 } } e ? about : about.Length == 0 ? Lang.Builds.Takes(Time(e)) : $"{about.TrimEnd('.')}. {Lang.Builds.Takes(Time(e))}";

    static string Time(Expected e) => e.Mine || e.Least == e.Most ? Ui.Long(e.Most!.Value) : Lang.Builds.Between((int)e.Least!.Value.TotalMinutes, (int)Math.Ceiling(e.Most!.Value.TotalMinutes));

    /// <summary>How long several builds take together. Null for a single one, or if it's only a guess for one of them.</summary>
    public static string? All(Library library, IReadOnlyList<Job> jobs)
    {
        if (jobs.Count < 2) return null;
        TimeSpan all = default;
        foreach (Job job in jobs) if (Expected.Of(library, job.Entry.Recipe, job.Entry) is { Most: { } most } && !job.Entry.Choices.Makers) all += most; else return null;
        return Lang.Builds.Together(Ui.Long(all));
    }

    /// <summary>The tools that have to be downloaded first, once for all programs, and the one that Windows asks about.</summary>
    public static (string Once, (string Name, string Size)? Big) Needs(Library library, IEnumerable<Recipe> recipes)
    {
        List<(string Name, string Size, bool Installer)> needed = [.. recipes.SelectMany(r => library.Tools.Needed(r.For(library.System)!.Tools)).Distinct()];
        return (string.Join(", ", needed.Where(n => !n.Installer).Select(n => $"{n.Name} ({n.Size})")), needed.Where(n => n.Installer).Select(n => ((string, string)?)(n.Name, n.Size)).FirstOrDefault());
    }

    /// <summary>How long a build takes and how much room it needs, in up to three lines. The last one is only there if there isn't enough.</summary>
    public static (string Time, string? Room, string? Short) Expect(Library library, Recipe recipe, Entry? entry = null)
    {
        Expected e = Expected.Of(library, recipe, entry);
        string time = e.Least is not { } least ? Lang.Add.NoTime : e.Mine ? Lang.Add.Mine(Ui.Long(least)) : e.Tuned ? Lang.Add.Tuned((int)Math.Round(least.TotalMinutes), (int)Math.Ceiling(e.Most!.Value.TotalMinutes)) : Lang.Add.Time((int)least.TotalMinutes, (int)e.Most!.Value.TotalMinutes, recipe.Tested);
        string? room = e.Room == 0 ? null : Lang.Add.Room(Ui.Size(e.Room), e.Tools == 0 ? null : Ui.Size(e.Tools), e.Build == 0 ? null : Ui.Size(e.Build));
        if (room != null && Needs(library, [recipe]).Big is { } big) room += " " + Lang.Add.Besides(big.Name, big.Size);
        return (time, room, e.Fits ? null : Lang.Add.NoRoom(Ui.Size(e.Free), Storage.Drive(library.Home)));
    }

    /// <summary>Shows what's new in a program: in here if its site can be asked, or else that page. Null if there's nothing to show.</summary>
    public static Action? Tell(Shell shell, Entry entry) => Makers.Asks(entry.Recipe.Source) ? () => shell.Open(new NewsPage(entry.Id)) : News(entry) is { } page ? () => shell.Show(page) : null;

    /// <summary>The page with what's new in a project, or null if there's none, such as for a folder.</summary>
    public static string? News(Entry entry) => Address.News(entry.Recipe.Source, Versions.IsCode(entry.Choices.Latest ?? ""));
}
