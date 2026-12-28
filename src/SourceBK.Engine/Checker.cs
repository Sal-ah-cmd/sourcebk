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
        if (settings.WaitForFullScreen && Power.FullScreen) { log("Something is running in full screen. Trying again next time."); return news; }
        foreach (Entry program in library.Programs())
        {
            cancel.ThrowIfCancellationRequested();
            string name = program.Recipe.Name;
            try
            {
                if (program.Waiting != null && library.Swap(program) == Outcome.Installed) news.Add(new($"{name} {Versions.Pretty(program.Waiting.Version)} is installed", "It was waiting for you to close the old one.", program.Id));
                string? known = program.Choices.Latest;
                (Entry entry, List<string> releases) = library.Look(program, cancel);
                if (library.Due(entry, releases, false) is not { } release) { log($"{name}: nothing new"); continue; }
                string version = Versions.Pretty(release);
                if (!library.Auto(entry))
                {
                    log($"{name}: {version} is out");
                    if (release != known && !Versions.IsCode(release)) news.Add(new($"{name} {version} is out", "Open SourceBK to build it.", entry.Id)); // Said once, not every few hours.
                    continue;
                }
                if (Power.OnBattery) { log($"{name}: {version} is out, but this PC runs on battery"); continue; }
                log($"{name}: building {version}");
                Outcome outcome = library.Build(entry, release, true, _ => { }, null, cancel);
                news.Add(outcome == Outcome.Waiting ? new($"{name} {version} is ready", $"It goes in once you close {name}.", entry.Id) : new($"{name} {version} is installed", "Built from its source on this PC.", entry.Id));
                log($"{name}: {version} {(outcome == Outcome.Waiting ? "waits for the program to close" : "installed")}");
            }
            catch (BuildProblem ex)
            {
                log($"{name}: {ex.Message}");
                news.Add(new($"{name} couldn't be updated", program.Installed is { } have ? $"You still have {Versions.Pretty(have.Version)}. The log says why." : "The log says why.", program.Id));
            }
            catch (Problem ex) { log($"{name}: {ex.Message}"); } // Offline, busy and the like. Next time will do.
        }
        return news;
    }
}
