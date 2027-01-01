namespace SourceBK;

/// <summary>Something worth telling the user once, for example as a Windows notification.</summary>
public sealed record News(string Title, string Text, string? Program = null);

/// <summary>What happens every few hours, without a window: look for new versions, build them, put them in place.</summary>
public static class Checker
{
    public static List<News> Run(Library library, Action<string> log, CancellationToken cancel)
    {
        List<News> news = [];
        Settings settings = library.Settings;
        bool later = false;
        library.Unattended = true;
        if (settings.WaitForFullScreen && Power.FullScreen) { log("Something is running in full screen. Trying again next time."); return news; }
        HashSet<string> before = [.. library.Programs().SelectMany(p => p.Choices.Holes.Select(h => $"{p.Id} {h.Id}"))]; // What was said already.
        library.Leave();
        library.Hold(); // Someone may have changed what a project needs.
        foreach ((_, string name) in library.Sweep()) log($"{name}: it was only there to try, and is gone again");
        foreach (Entry shaky in library.Watch(DateTimeOffset.UtcNow))
        {
            log($"{shaky.Recipe.Name}: {Versions.Pretty(shaky.Installed!.Version)} closed by itself {shaky.Choices.Closes} times");
            news.Add(new(Lang.News.KeepsClosing(Versions.Named(shaky.Recipe.Name, shaky.Installed.Version)), Lang.News.OpenToGoBack, shaky.Id));
        }
        foreach (Entry old in library.Programs().Where(p => settings.CheckFiles && p.Installed != null && !p.Folder.Away && (p.Choices.Looked is not { } last || DateTimeOffset.UtcNow - last > TimeSpan.FromHours(20))))
        {
            cancel.ThrowIfCancellationRequested();
            try
            {
                List<(string File, Wrong What)> odd = library.LookOver(old, cancel);
                foreach ((string file, Wrong what) in odd) log($"{old.Recipe.Name}: {file} isn't as it was installed ({what})");
                if (odd.Exists(o => !old.Choices.Odd.Contains(o.File))) news.Add(new(Lang.News.NotAsInstalled(old.Recipe.Name), Lang.News.OpenToDecide, old.Id)); // Said once.
            }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { log($"{old.Recipe.Name}: {ex.Message}"); }
        }
        if (settings.KnownProblems && library.Programs().Exists(p => p.Installed != null))
            try { Holes.Refresh(library, DateTimeOffset.UtcNow, log, cancel); }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { log($"Known security problems: {ex.Message}"); }
        library.Compare(); // Before anything is built: a version that ends a problem doesn't have to wait.
        foreach (Entry program in library.Programs())
        {
            cancel.ThrowIfCancellationRequested();
            string name = program.Recipe.Name;
            if (program.Folder.Away) { log($"{name}: {program.Folder.Far} isn't there"); continue; }
            try
            {
                if (program.Waiting != null && library.Swap(program) == Outcome.Installed) news.Add(new(Lang.News.Installed(Versions.Named(name, program.Waiting.Version)), Lang.News.WaitedForYou, program.Id));
                library.Dress(program); // Its icon was changed while it was open.
                string? known = program.Choices.Latest;
                (Entry entry, List<string> releases) = library.Look(program, cancel);
                if (entry.Choices.Latest != known && entry.Choices.Holes.Count > 0) { library.Compare(); entry = library.Find(entry.Id) ?? entry; } // Maybe that one ends it.
                if (library.Due(entry, releases, false) is not { } release) { log($"{name}: nothing new"); continue; }
                string version = Versions.Pretty(release);
                if (!library.Auto(entry))
                {
                    log($"{name}: {version} is out");
                    if (release != known && !Versions.IsCode(release)) news.Add(new(Lang.News.IsOut(Versions.Named(name, release)), Lang.News.OpenToBuild, entry.Id)); // Said once, not every few hours.
                    continue;
                }
                if (Moment.Now(settings, DateTime.Now, library.Loads(entry, release)) is not Later.No and var why)
                {
                    log($"{name}: {version} is out, but {why switch { Later.Battery => "this PC runs on battery", Later.Metered => "this connection is metered", Later.Day => $"it's only built between {settings.NightFrom}:00 and {settings.NightTo}:00", _ => "someone is using this PC" }}");
                    later = true;
                    continue;
                }
                if (library.InTheWay() is { Count: > 0 } drives)
                {
                    // Nobody is there to unplug it. It's said once per version, and tried again the next time.
                    log($"{name}: {version} is out, but {OpenDrive.Names(drives)} is plugged in");
                    if (release != known) news.Add(new(Lang.News.IsOut(Versions.Named(name, release)), Lang.News.DriveIn(OpenDrive.Names(drives)), entry.Id));
                    continue;
                }
                log($"{name}: building {version}");
                List<Fix> fixes = entry.Choices.Fixes;
                Outcome outcome = library.Build(entry, release, true, _ => { }, null, cancel);
                fixes = [.. fixes.Where(f => library.Find(entry.Id, true)?.Choices.Fixes.Exists(x => x.Id == f.Id) == false)];
                news.Add(outcome == Outcome.Waiting ? new(Lang.News.Ready(Versions.Named(name, release)), Extensions.Waits(library.Find(entry.Id) ?? entry), entry.Id) : new(Lang.News.Installed(Versions.Named(name, release)), entry.Choices.Makers ? Lang.Makers.FromMakers : fixes.Count > 0 ? Lang.Fixes.NowIn(fixes) : Lang.News.FromSource, entry.Id));
                log($"{name}: {version} {(outcome == Outcome.Waiting ? "waits for the program to close" : "installed")}");
            }
            catch (Unanswered ex)
            {
                log($"{name}: {ex.Message}");
                news.Add(new(Lang.News.NeedsYou(Versions.Named(name, ex.Question.Release)), ex.Question.Trial != null ? Lang.News.WontStay : ex.Question.Moved != null ? Lang.News.Moved : ex.Question.Origin != null ? Lang.News.OtherKeeper : ex.Question.Fixes != null ? Lang.News.OtherFixes : ex.Question.Edits != null ? Lang.News.OtherEdits : Lang.News.OtherSteps, program.Id));
            }
            catch (BuildProblem ex)
            {
                log($"{name}: {ex.Message}");
                news.Add(new(Lang.News.CouldntUpdate(name), program.Installed is { } have ? Lang.News.StillHave(Versions.Pretty(have.Version)) : Lang.News.LogSays, program.Id));
            }
            catch (Problem ex)
            {
                log($"{name}: {ex.Message}"); // Offline, busy and the like. Next time will do.
                if (program.Choices.Gone == null && library.Find(program.Id, true)?.Choices.Gone != null) news.Add(new(Lang.News.ProjectGone(name), Lang.News.ProjectGoneAbout, program.Id));
            }
        }
        foreach (Watched one in library.Listen(log, cancel)) news.Add(new(Lang.News.IsOut(Versions.Named(one.Name, one.Latest!)), Lang.Watching.OnlyWatched));
        if (later) Files.Write(library.Home.Later, ""); else File.Delete(library.Home.Later);
        library.Compare(); // What was updated just now has other problems, or none.
        foreach (Entry risky in library.Programs().Where(p => Library.Risks(p) is { Count: > 0 } open && open.Exists(h => !before.Contains($"{p.Id} {h.Id}"))))
        {
            Hole worst = Library.Risks(risky)[0];
            log($"{risky.Recipe.Name}: {Versions.Pretty(risky.Installed!.Version)} has a known security problem, {string.Join(", ", Library.Risks(risky).Select(h => h.Id))}");
            news.Add(new(Lang.Holes.Has(Versions.Named(risky.Recipe.Name, risky.Installed.Version)), worst.Fix is { } fix ? Lang.Holes.Without(Versions.Pretty(fix)) : Lang.Holes.NoFix, risky.Id));
        }
        try
        {
            if (Storage.Say(library.Home, DateTimeOffset.UtcNow) && Storage.Short(library.Home) is { } free)
                news.Add(new(Lang.News.LowSpace(Lang.Common.Size(free), Storage.Drive(library.Home)), Lang.News.LowSpaceAbout(Lang.Common.Size(Storage.Measure(library, cancel).OfBuilds))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log(ex.Message); }
        return news;
    }
}
