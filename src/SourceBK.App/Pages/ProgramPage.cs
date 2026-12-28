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

    string State(Entry entry) => $"{entry.Installed?.Version} {entry.Installed?.Date} {entry.Waiting?.Version} {entry.Choices.Latest} {entry.Question?.Release} {Library.Busy && !Shell.Work.Busy}";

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
        if (Library.Find(id) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        string? found = Newer(entry);
        Job? job = drawn = Shell.Work.For(entry);
        string have = entry.Installed is { } built ? Ui.Called(built.Version, false) : "";
        string source = entry.Recipe.Source;
        drawnAs = State(entry);
        string title, about;
        List<Control> buttons = [];
        Control? note = null;
        bool busy = Shell.Work.Busy, asks = false;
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
            string what = Versions.IsCode(job.Release) ? name : Ui.Named(entry, job.Release);
            title = entry.Installed == null ? Lang.Program.Building(what) : Lang.Program.Updating(what);
            about = "";
            if (entry.Installed != null) Main(Lang.Common.Open(name), Launch);
            buttons.Add(Ui.Button(Lang.Program.Stop, () => job.Stop.Cancel()));
        }
        else if (entry.Question is { } asked && job is not { Problem: null } && job?.Missing == null)
        {
            string what = Versions.IsCode(asked.Release) ? name : Ui.Named(entry, asked.Release);
            asks = true;
            bool others = asked.Scripts != null && entry.Choices.Scripts != null;
            title = asked.Moved != null ? Lang.Program.Moved(what) : asked.Steps != null ? Lang.Program.OtherWay(what) : others ? Lang.Program.OtherScripts(what) : Lang.Program.DidntBuild(what);
            about = have.Length > 0 ? Lang.Program.StillHave(have) : Lang.Program.NothingInstalled;
            if (asked.Steps != null) Main(Lang.Program.SeeDifferent, () => Shell.Open(new StepsPage(asked.Steps, false, entry)));
            if (have.Length > 0) Main(Lang.Common.Open(name), Launch);
            if (asked.Moved != null)
            {
                note = Ui.Note(Ui.Text(Lang.Program.MovedAbout));
                if (Address.News(source, false) is { } page) Main(Lang.Program.WhatsNew, () => Shell.Show(page));
                Main(Lang.Program.BuildAnyway, () => Agree(entry, asked), !busy);
            }
            else if (asked.Steps != null) note = Ui.Note(Ui.Text(Lang.Program.OtherWayAbout));
            else
            {
                note = Ui.Note(others || job?.Problem == null ? null : Ui.Text(job.Problem), Ui.Text(others ? Lang.Program.NewScripts(asked.Parts) : Lang.Program.Scripts(asked.Parts)), Ui.Quiet(Lang.Program.ScriptsAbout));
                Main(Lang.Program.Allow, () => Agree(entry, asked), !busy);
                if (!others) Main(Lang.Program.ViewLog, Log);
            }
        }
        else if (job?.Problem is { } problem)
        {
            title = job.Missing != null ? Lang.Program.NeedsMore(name) : Lang.Program.DidntBuild(Versions.IsCode(job.Release) ? name : Ui.Named(entry, job.Release));
            about = have.Length > 0 ? Lang.Program.StillHave(have) : Lang.Program.NothingInstalled;
            bool own = entry.Recipe.Type != null && job.Missing == null;
            note = Ui.Note(Ui.Text(problem), own ? Ui.Quiet(Lang.Program.OwnSteps) : null);
            if (job.Missing != null) Main(Lang.Common.InstallIt, () => Install(job));
            Main(Lang.Program.TryAgain, () => Shell.Work.Start(entry, job.Release));
            if (have.Length > 0) Main(Lang.Common.Open(name), Launch);
            Main(Lang.Program.ViewLog, Log);
            if (own) Main(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(entry.Recipe)));
        }
        else if (entry.Waiting != null && entry.Installed != null)
        {
            title = Versions.IsCode(entry.Waiting.Version) ? Lang.Program.NewerReady(name) : Lang.Program.Ready(Ui.Named(entry, entry.Waiting.Version));
            about = Lang.Program.OnceClosed(name);
            bar.Percent = 100;
            Main(Lang.Common.Open(name), Launch);
        }
        else if (entry.Installed == null)
        {
            title = Lang.Program.NotBuilt(name);
            about = entry.Choices.Latest is { } latest ? Versions.IsCode(latest) ? Lang.Program.SourceFrom(Versions.Pretty(latest)) : Lang.Program.NewestIs(Versions.Pretty(latest)) : checking ? Lang.Program.LookingForVersions : "";
            Main(Lang.Common.BuildIt, () => Start(entry), !busy && !checking);
        }
        else
        {
            bool stays = entry.Choices.Version != null;
            bool code = Versions.IsCode(entry.Installed.Version);
            title = found == null ? stays ? Lang.Program.Stays(name, have) : code ? Lang.Program.UpToDate(name) : Lang.Program.UpToDate($"{name} {have}")
                : !Versions.IsCode(found) ? Lang.Program.IsOut(Ui.Named(entry, found)) : Address.Folder(source) ? Lang.Program.FolderChanged(name) : !git ? Lang.Program.NewerFile(name) : Lang.Program.NewerCode(name);
            about = checking ? Lang.Program.LookingForNew : found != null ? Lang.Program.YouHave(have, Wait(entry, found)) : stays ? Lang.Program.Picked : Lang.Program.Built(entry.Choices.Checked is { } last ? Ui.When(last) : null, Ui.When(entry.Installed.Date), code ? have : null);
            Main(Lang.Common.Open(name), Launch);
            if (found != null) buttons.Add(Ui.Button(Lang.Program.UpdateNow, () => Shell.Work.Start(entry, found)));
            else if (!stays) buttons.Add(Ui.Button(Address.Folder(source) ? Lang.Program.LookForChanges : Lang.Program.CheckForUpdates, () => Check(true)));
            foreach (Control button in buttons.Skip(1)) button.IsEnabled = !busy && !checking;
        }
        Button versions = Ui.Button(Lang.Program.Versions, () => Shell.Open(new VersionsPage(id)));
        buttons.Add(versions);
        detail = Ui.Quiet(about);
        if (Library.Busy && !busy) detail = Ui.Quiet(Lang.Program.BusyElsewhere);
        if (remark != null) note = Ui.Note(Ui.Text(remark));
        if (job is { Running: true }) Tick();
        bar.IsVisible = !asks && (job is not { Running: false } || note == null);
        return Ui.Column(16, Ui.Beside(new Tile(entry.Recipe, 60), Ui.Column(4, Ui.Title(title), detail)), bar, note, Ui.Ends(Ui.Flow([.. buttons]), Ui.Button(Lang.Common.Settings, () => Shell.Open(new SettingsPage(id)))));
    }

    string Wait(Entry entry, string found)
    {
        if (!Library.Auto(entry)) return Lang.Program.UpToYou;
        if (entry.Choices.Failed == found) return Lang.Program.FailedBefore;
        int days = Library.WaitDays(entry);
        if (!entry.Choices.Seen.TryGetValue(found, out DateTimeOffset seen)) return "";
        if (Versions.IsCode(found) && !Address.Local(entry.Recipe.Source)) return Lang.Program.CodeWeekly;
        double left = (seen.AddDays(days) - DateTimeOffset.UtcNow).TotalDays;
        return left <= 0 ? Lang.Program.NextCheck : Lang.Program.GoesInAfter(left);
    }

    public override Control? Foot()
    {
        if (Library.Find(id) is not { } entry) return null;
        bool on = Library.Auto(entry);
        int hours = Library.Settings.CheckHours;
        return Ui.Ends(
            Ui.Beside(Ui.Switch(Lang.Program.Auto, on, value => { Library.Change(entry, c => c with { Auto = value }); Redraw(); }),
                Ui.Column(2, Ui.Text(Lang.Program.Auto, bold: true), Ui.Quiet(on ? Lang.Program.AutoOn(hours) : Address.Local(entry.Recipe.Source) ? Lang.Program.OnlyByHand : Lang.Program.AutoOff(hours), "Small"))),
            Ui.Row(16, Address.Local(entry.Recipe.Source) ? Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(Address.Folder(entry.Recipe.Source) ? Address.Place(entry.Recipe.Source) : Path.GetDirectoryName(Address.Place(entry.Recipe.Source))!), "link")
                : Address.News(entry.Recipe.Source, Versions.IsCode(entry.Choices.Latest ?? "")) is { } news ? Ui.Button(Lang.Program.WhatsNew, () => Shell.Show(news), "link") : null, Ui.Button(Lang.Program.ViewLog, Log, "link"), Ui.Button(Lang.Add.Title, () => Shell.Open(new AddPage()), "link")));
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

    async void Agree(Entry entry, Question asked)
    {
        if (await Shell.Try(() => entry = Library.Agree(entry))) Shell.Work.Start(entry, asked.Release);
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
        else Shell.Say(Lang.Program.NoLog);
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
            string text = now.Detail.Length == 0 ? now.Text : now.Text.StartsWith(Lang.Build.Building(""), StringComparison.Ordinal) ? now.Detail : $"{now.Text}, {now.Detail}"; // The title says what's being built.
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
