using Avalonia.Controls;

namespace SourceBK;

/// <summary>One program: how it's doing, and the few things to do with it.</summary>
sealed class ProgramPage(string id) : Page
{
    PixelBar bar = new();
    TextBlock detail = new();
    Job? drawn;
    string? remark;
    bool checking;
    DateTime tried;
    string drawnAs = "";

    public override string Title => Library.Find(id)?.Recipe.Name ?? "";

    public override void Opened()
    {
        if (Shell.Still || Library.Find(id) is not { } entry || Shell.Work.Busy) return;
        if (Address.Local(entry.Recipe.Source) || entry.Choices.Checked is not { } last || DateTimeOffset.UtcNow - last > TimeSpan.FromMinutes(10)) Check(false);
    }

    string State(Entry entry) => $"{entry.Installed?.Version} {entry.Installed?.Date} {entry.Waiting?.Version} {entry.Choices.Latest} {Library.Busy && !Shell.Work.Busy}";

    static string? Newer(Entry entry) => entry.Choices.Version == null && entry.Choices.Latest is { } latest && (entry.Waiting ?? entry.Installed)?.Version is { } have && Versions.Newer(have, latest) ? latest : null;

    async void Check(bool byHand)
    {
        if (checking || Library.Find(id) is not { } entry) return;
        checking = true;
        remark = null;
        Redraw();
        try { entry = (await Task.Run(() => Library.Look(entry))).Entry; }
        catch (Problem ex) { remark = ex.Message; }
        checking = false;
        Redraw();
        if (byHand && remark == null && Newer(entry) is { } release) Shell.Work.Start(entry, release);
    }

    public override Control Body()
    {
        if (Library.Find(id) is not { } entry) return Ui.Text("This program isn't in the library anymore.");
        string name = entry.Recipe.Name;
        string? found = Newer(entry);
        Job? job = drawn = Shell.Work.For(entry);
        string have = entry.Installed is { } built ? Ui.Called(built.Version, false) : "";
        string source = entry.Recipe.Source;
        drawnAs = State(entry);
        string title, about;
        List<Control> buttons = [];
        Control? note = null;
        bool busy = Shell.Work.Busy;
        bool git = !Address.Local(source) && !Address.Archive(source);
        bar = new();

        Button Main(string text, Action click, bool on = true)
        {
            Button button = Ui.Button(text, click, buttons.Count == 0 ? "main" : "");
            button.IsEnabled = on;
            buttons.Add(button);
            return button;
        }

        if (job is { Running: true })
        {
            title = $"{(entry.Installed == null ? "Building" : "Updating")} {(Versions.IsCode(job.Release) ? name : Ui.Named(entry, job.Release))}";
            about = "";
            if (entry.Installed != null) Main($"Open {name}", Launch);
            buttons.Add(Ui.Button("Stop", () => job.Stop.Cancel()));
        }
        else if (job?.Problem is { } problem)
        {
            title = job.Missing != null ? $"{name} needs one more thing" : $"{(Versions.IsCode(job.Release) ? name : Ui.Named(entry, job.Release))} didn't build";
            about = have.Length > 0 ? $"You still have {have}." : "Nothing was installed.";
            bool own = entry.Recipe.Type != null && job.Missing == null;
            note = Ui.Note(Ui.Text(problem), own ? Ui.Quiet("There's no recipe for this program. SourceBK worked the steps out by itself, and they can be wrong. The log has the details.") : null);
            if (job.Missing != null) Main("Install it", () => Install(job));
            Main("Try again", () => Shell.Work.Start(entry, job.Release));
            if (have.Length > 0) Main($"Open {name}", Launch);
            Main("View the log", Log);
            if (own) Main("See the steps", () => Shell.Open(new StepsPage(entry.Recipe)));
        }
        else if (entry.Waiting != null && entry.Installed != null)
        {
            title = Versions.IsCode(entry.Waiting.Version) ? $"The newer {name} is ready" : $"{Ui.Named(entry, entry.Waiting.Version)} is ready";
            about = $"It goes in as soon as you close {name}.";
            bar.Percent = 100;
            Main($"Open {name}", Launch);
        }
        else if (entry.Installed == null)
        {
            title = $"{name} isn't built yet";
            about = entry.Choices.Latest is { } latest ? Versions.IsCode(latest) ? $"The source is from {Versions.Pretty(latest)}." : $"The newest version is {Versions.Pretty(latest)}." : checking ? "Looking for versions..." : "";
            Main("Build it", () => Start(entry), !busy && !checking);
        }
        else
        {
            bool stays = entry.Choices.Version != null;
            bool code = Versions.IsCode(entry.Installed.Version);
            title = found == null ? stays ? $"{name} stays on {have}" : code ? $"{name} is up to date" : $"{name} {have} is up to date"
                : !Versions.IsCode(found) ? $"{Ui.Named(entry, found)} is out" : Address.Folder(source) ? $"{name}'s folder has changed" : !git ? $"There's a newer file for {name}" : $"There's newer code for {name}";
            string when = entry.Choices.Checked is { } last ? $"Checked {Ui.When(last)}. " : "";
            about = checking ? "Looking for a new version..." : found != null ? $"You have {have}. {Wait(entry, found)}" : stays ? "You picked this version. Go to Versions to follow the newest again." : $"{when}Built {Ui.When(entry.Installed.Date)}{(code ? $", from {have}" : "")}.";
            Main($"Open {name}", Launch);
            if (found != null) buttons.Add(Ui.Button("Update now", () => Shell.Work.Start(entry, found)));
            else if (!stays) buttons.Add(Ui.Button(Address.Folder(source) ? "Look for changes" : "Check for updates", () => Check(true)));
            foreach (Control button in buttons.Skip(1)) button.IsEnabled = !busy && !checking;
        }
        Button versions = Ui.Button("Versions", () => Shell.Open(new VersionsPage(id)));
        buttons.Add(versions);
        detail = Ui.Quiet(about);
        if (Library.Busy && !busy) detail = Ui.Quiet("SourceBK is busy in the background. This page shows the result once it's done.");
        if (remark != null) note = Ui.Note(Ui.Text(remark));
        if (job is { Running: true }) Tick();
        bar.IsVisible = job is not { Running: false } || note == null;
        return Ui.Column(16, Ui.Beside(new Tile(entry.Recipe, 60), Ui.Column(4, Ui.Title(title), detail)), bar, note, Ui.Ends(Ui.Flow([.. buttons]), Ui.Button("Settings", () => Shell.Open(new SettingsPage(id)))));
    }

    string Wait(Entry entry, string found)
    {
        if (!Library.Auto(entry)) return "Updating is up to you.";
        int days = Library.WaitDays(entry);
        if (!entry.Choices.Seen.TryGetValue(found, out DateTimeOffset seen)) return "";
        if (Versions.IsCode(found) && !Address.Local(entry.Recipe.Source)) return "Newer code goes in by itself, once a week at most.";
        double left = (seen.AddDays(days) - DateTimeOffset.UtcNow).TotalDays;
        return left <= 0 ? "It goes in at the next check." : $"It goes in by itself in {(left < 1 ? "less than a day" : Math.Ceiling(left) == 1 ? "a day" : $"{Math.Ceiling(left):0} days")}, unless there's a problem with it.";
    }

    public override Control? Foot()
    {
        if (Library.Find(id) is not { } entry) return null;
        bool on = Library.Auto(entry);
        int hours = Library.Settings.CheckHours;
        string every = hours switch { 1 => "every hour", 24 => "once a day", 168 => "once a week", _ => $"every {hours} hours" };
        return Ui.Ends(
            Ui.Beside(Ui.Switch("Update automatically", on, value => { Library.Change(entry, c => c with { Auto = value }); Redraw(); }),
                Ui.Column(2, Ui.Text("Update automatically", bold: true), Ui.Quiet(on ? $"Checks {every}. Nothing runs in between." : Address.Local(entry.Recipe.Source) ? "Only when you say so." : $"Checks {every} and tells you.", "Small"))),
            Ui.Row(16, Address.Local(entry.Recipe.Source) ? Ui.Button("Open the folder", () => Shell.Show(Address.Folder(entry.Recipe.Source) ? Address.Place(entry.Recipe.Source) : Path.GetDirectoryName(Address.Place(entry.Recipe.Source))!), "link")
                : Address.News(entry.Recipe.Source, Versions.IsCode(entry.Choices.Latest ?? "")) is { } news ? Ui.Button("What's new", () => Shell.Show(news), "link") : null, Ui.Button("View the log", Log, "link"), Ui.Button("Add a program", () => Shell.Open(new AddPage()), "link")));
    }

    async void Start(Entry entry)
    {
        string? release = null;
        if (!await Shell.Try(() =>
        {
            (entry, List<string> releases) = Library.Look(entry);
            release = entry.Choices.Version ?? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0];
        })) return;
        Shell.Work.Start(entry, release!);
    }

    async void Launch()
    {
        if (Library.Find(id) is not { } entry) return;
        await Shell.Try(() => { if (entry.Waiting != null) Library.Swap(entry); Library.Open(Library.Find(id)!); });
        Redraw();
    }

    void Log()
    {
        if (Library.Find(id) is { } entry && File.Exists(entry.Folder.Log)) Shell.Show(entry.Folder.Log);
        else Shell.Say("There's no log yet.");
    }

    async void Install(Job job)
    {
        if (await Shell.Try(() => Toolbox.Install(job.Missing!.Tool))) Shell.Work.Start(Library.Find(id)!, job.Release);
    }

    public override void Tick()
    {
        if (drawn is { Running: true } job)
        {
            Progress now = job.Latest;
            bar.Percent = now.Percent;
            string text = now.Detail.Length == 0 ? now.Text : now.Text.StartsWith("Building ", StringComparison.Ordinal) ? now.Detail : $"{now.Text}, {now.Detail}"; // The title says what's being built.
            if (detail.Text != text) detail.Text = text;
            return;
        }
        if (DateTime.Now - tried < TimeSpan.FromSeconds(4) || Library.Find(id) is not { } entry) return;
        tried = DateTime.Now;
        // The background check may have done something meanwhile.
        if (State(entry) != drawnAs) Redraw();
        // A finished build may be waiting for the program to close.
        if (entry is { Waiting: not null } waiting && !Shell.Work.Busy) _ = Task.Run(() => { try { return Library.Swap(waiting); } catch (Problem) { return Outcome.Waiting; } })
            .ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion && t.Result == Outcome.Installed) { Shell.Work.Clear(); Redraw(); } }, TaskScheduler.FromCurrentSynchronizationContext());
    }
}
