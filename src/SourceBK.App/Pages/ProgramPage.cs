using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>One program: how it's doing, and the few things to do with it. All there is in the light version, and otherwise its first tab.</summary>
sealed class ProgramPage(string id) : Page
{
    PixelBar bar = new();
    TextBlock detail = new();
    Job? drawn;
    string? remark;
    bool checking;
    DateTime tried;
    string drawnAs = "";
    IReadOnlyList<OpenDrive> held = [];
    (long All, long Program, long Build)? space;
    (string, string?, string?)? expect; // What a first build takes.
    bool moves; // There's another drive it could be on.
    (string Name, Saved About)? before; // After going back a version: its settings from back then.

    public string Id => id;
    public override string Title => Library.Find(id)?.Recipe.Name ?? "";

    public override void Opened()
    {
        if (Host != null) Measure();
        Settle();
        if (Shell.Still || Library.Find(id) is not { } entry || Shell.Work.Busy) return;
        if (Address.Local(entry.Recipe.Source) || entry.Choices.Checked is not { } last || DateTimeOffset.UtcNow - last > TimeSpan.FromMinutes(10)) Check(false);
    }

    string State(Entry entry) => $"{entry.Folder.Away} {entry.Recipe.Source} {entry.Installed?.Version} {entry.Installed?.Date} {entry.Waiting?.Version} {entry.Choices.Latest} {entry.Question?.Release} {entry.Choices.Gone} {entry.Choices.Closes} {string.Join('|', entry.Choices.Odd)} {Library.Busy && !Shell.Work.Busy}";

    public override void Refresh() => Check(true);

    /// <summary>A build that ended leaves more, or other, files behind.</summary>
    public override void Changed()
    {
        Redraw();
        if (Host != null) Measure();
        Settle();
    }

    async void Settle()
    {
        if (Library.Find(id, true) is not { } entry) return;
        (string, Saved)? found = await Task.Run(() => Backups.Before(entry));
        if (found == null && before == null) return;
        before = found;
        Redraw();
    }

    /// <summary>Shown after going back a version, until the user has decided.</summary>
    Border Older(Entry entry, (string Name, Saved About) old)
    {
        string newer = Backups.List(entry.Folder) is [var last, ..] ? Ui.Called(last.About.Version, false) : "";
        return Ui.Note(Ui.Text(Lang.Backups.StillNew(Ui.Called(entry.Installed!.Version, false), newer)), Ui.Quiet(Lang.Backups.Older(Ui.When(old.About.Date))), Ui.Flow(
            Ui.Button(Lang.Backups.Bring, async () => { await BackupsPage.Bring(Shell, entry, old.Name, old.About.Date); Settle(); }),
            Ui.Button(Lang.Backups.Leave, () => { Library.Change(entry, c => c with { Settled = Backups.List(entry.Folder).FirstOrDefault().Name }); before = null; Redraw(); })));
    }

    /// <summary>Shown when the version in use keeps closing by itself, until the user has decided.</summary>
    Border Shaky(Entry entry)
    {
        string before = Ui.Called(entry.Previous!.Version, false);
        return Ui.Note(Ui.Heading(Lang.Program.KeepsClosing(Ui.Named(entry, entry.Installed!.Version), entry.Choices.Closes)), Ui.Text(Lang.Program.KeepsClosingAbout(before)), Ui.Flow(
            Ui.Button(Lang.Program.BackTo(before), () => { string to = Library.GoBack(ref entry); Shell.Work.Start(entry, to); }, "main"),
            Ui.Button(Lang.Program.KeepUsing, () => { Library.Change(entry, c => c with { Calm = entry.Installed!.Version }); Redraw(); })));
    }

    /// <summary>Shown while the project can't be found on the internet.</summary>
    Border Gone(Entry entry)
    {
        bool kept = entry.Installed != null && Library.OnThisPc(entry).Contains(entry.Installed.Version);
        return Ui.Note(Ui.Heading(Lang.Program.ProjectGone), Ui.Text(Lang.Program.ProjectGoneAbout(new Uri(entry.Recipe.Source).Host, entry.Installed == null ? null : entry.Recipe.Name, kept)), Ui.Flow(
            Ui.Button(Lang.Pointing.Link, () => Shell.Open(new AddPage("", id)), "main"), !kept ? null : Ui.Button(Lang.Preferences.BuildAgain, () => Shell.Work.Start(entry, entry.Installed!.Version, true)), Ui.Button(Lang.Program.SeeProject, () => Shell.Show(entry.Recipe.Source))));
    }

    /// <summary>Only a newer version than the one in use can be done without, and only while newer ones go in by themselves or are offered.</summary>
    Button? Skip(Entry entry, string release) => entry.Installed == null || entry.Choices.Version != null || release.Length == 0 || release != entry.Choices.Latest || release == entry.Installed.Version || Address.Folder(entry.Recipe.Source) ? null
        : Ui.Button(Lang.Program.Skip, async () => { if (await Shell.Try(() => Library.Pass(entry, release))) Shell.Work.Clear(id); Redraw(); });

    async void Seek(Entry entry)
    {
        bool there = false;
        if (await Shell.Try(() => there = Library.Seek(entry))) Shell.Say(there ? Lang.Moving.Found : Lang.Moving.NotFound, there);
        Redraw();
    }

    async void PointBack(Entry entry)
    {
        string? release = null;
        if (!await Shell.Try(() => (entry, release) = Library.PointBack(entry))) return;
        InBackground.Sync(Library);
        Shell.Work.Clear(id);
        if (release != null) Shell.Work.Start(entry, release.Length == 0 ? null : release);
        Redraw();
        Shell.Say(Lang.Pointing.Back(entry.Recipe.Name), true);
    }

    async void Measure()
    {
        if (Library.Find(id, true) is not { } entry) return;
        expect = entry.Installed == null && !entry.Folder.Away ? await Task.Run(() => Say.Expect(Library, entry.Recipe, entry)) : null;
        moves = await Task.Run(() => entry.Folder.Far != null || Moving.For(entry.Folder, Library.Home).Count > 0);
        space = await Task.Run(() => (Library.Space(entry), Files.Size(entry.Folder.App) + Files.Size(entry.Folder.Previous), Library.Building(entry.Folder) + Files.Size(entry.Folder.Given)));
        Redraw();
    }

    async void Check(bool byHand)
    {
        if (checking || Library.Find(id) is not { } entry) return;
        checking = true;
        remark = null;
        Redraw();
        try { entry = (await Task.Run(() => Library.Look(entry))).Entry; }
        catch (Problem ex) { remark = Library.Find(id)?.Choices.Gone == null ? ex.Message : null; } // The page has more to say about a project that's gone.
        checking = false;
        Redraw();
        if (byHand && remark == null && Library.Newer(entry) is { } release) Shell.Work.Start(entry, release);
    }

    public override Control Body()
    {
        if (Library.Find(id) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        string? found = Library.Newer(entry);
        Job? job = drawn = Shell.Work.For(id);
        string have = entry.Installed is { } built ? Ui.Called(built.Version, false) : "";
        string source = entry.Recipe.Source;
        drawnAs = State(entry);
        string title, about;
        List<Control> buttons = [];
        Control? note = null;
        bool busy = Shell.Work.Busy, asks = false, tab = Host != null; // As a tab, the name, the picture and "Open" are above it.
        bool git = !Address.Local(source) && !Address.Archive(source);
        Control? more = null; // What takes more room than a note.
        bar = new();

        Button Main(string text, Action click, bool on = true)
        {
            Button button = Ui.Button(text, click, buttons.Count == 0 && !(tab && entry.Installed != null) ? "main" : "");
            button.IsEnabled = on;
            buttons.Add(button);
            return button;
        }
        void Start()
        {
            if (!tab) Main(Lang.Kind.For(entry.Kind, name), Launch);
        }

        if (job is { Running: true })
        {
            title = entry.Installed != null ? Lang.Program.Updating(job.Name) : entry.Choices.Makers ? Lang.Makers.Getting(job.Name) : Lang.Program.Building(job.Name);
            about = "";
            if (entry.Installed != null) Start();
            buttons.Add(Ui.Button(Lang.Program.Stop, () => job.Stop.Cancel()));
        }
        else if (job is { InLine: true })
        {
            title = Lang.Program.InLine(job.Name);
            about = Lang.Program.InLineAbout;
            if (entry.Installed != null) Start();
            if (job.Held)
            {
                (title, about) = (Lang.Builds.HeldTitle(job.Name), Lang.Builds.HeldAbout);
                Main(Lang.Builds.Anyway, () => Shell.Work.Anyway(job));
            }
            buttons.Add(Ui.Button(Lang.Builds.TakeOut, () => Shell.Work.Drop(job)));
        }
        else if (entry.Folder.Away)
        {
            title = Lang.Moving.Missing(name);
            about = Lang.Moving.Away(name, entry.Folder.Far!);
            note = Ui.Note(Ui.Text(Lang.Moving.ReturnAbout));
            Main(Lang.Moving.Again, () => Seek(entry));
            Main(Lang.Moving.Return, () => { entry = Library.Return(entry); Shell.Work.Start(entry); });
        }
        else if (entry.Question is { } asked && job is not { Problem: null } && job?.Missing == null)
        {
            string what = Versions.IsCode(asked.Release) ? name : Ui.Named(entry, asked.Release);
            asks = true;
            bool others = asked.Scripts != null && entry.Choices.Scripts != null;
            title = asked.Access != null ? Lang.Extensions.Wants(what) : asked.Trial != null ? Lang.Program.ClosesAtOnce(what) : asked.Origin != null ? Lang.Program.OtherKeeper(name) : asked.Moved != null ? Lang.Program.Moved(what) : asked.Steps != null ? Lang.Program.OtherWay(what) : asked.Fixes != null ? Lang.Fixes.Question(what) : asked.Edits != null ? Lang.Edits.Heading1(what) : asked.Sites != null ? Lang.Sites.Question(what) : others ? Lang.Program.OtherScripts(what) : Lang.Program.DidntBuild(what);
            about = have.Length > 0 ? Lang.Program.StillHave(have) : Lang.Program.NothingInstalled;
            if (asked.Steps != null) Main(Lang.Program.SeeDifferent, () => Shell.Open(new StepsPage(asked.Steps, false, entry)));
            if (have.Length > 0) Start();
            if (asked.Origin != null)
            {
                note = Ui.Note(Ui.Text(Lang.Program.OtherKeeperAbout(asked.Was, asked.Keeper ?? "")));
                Main(Lang.Program.SeeProject, () => Shell.Show(source));
                Main(Lang.Program.BuildAnyway, () => Agree(entry, asked));
            }
            else if (asked.Moved != null)
            {
                note = Ui.Note(Ui.Text(Lang.Program.MovedAbout));
                if (Say.Tell(Shell, entry) is { } tell) Main(Lang.Program.WhatsNew, tell);
                Main(Lang.Program.BuildAnyway, () => Agree(entry, asked));
            }
            else if (asked.Steps != null) note = Ui.Note(Ui.Text(Lang.Program.OtherWayAbout));
            else if (asked.Fixes is { } odd)
            {
                note = Ui.Note([.. entry.Choices.Fixes.Where(f => odd.Contains(f.Id)).Select(f => Ui.Text(Lang.Fixes.Heading(f), bold: true)), Ui.Text(Lang.Fixes.DontFitAbout)]);
                Main(Lang.Fixes.Without(odd.Count), () => Agree(entry, asked));
                if (entry.Choices.Fixes.Find(f => odd.Contains(f.Id)) is { } fix) Main(Lang.Fixes.Newer, () => Shell.Open(new AddFixPage(id, fix.Link)));
            }
            else if (asked.Edits is { } stuck)
            {
                bool open = stuck.All(f => Edits.Open(entry.Folder, f));
                note = Ui.Note([.. stuck.Select(f => Ui.Text(Edits.Open(entry.Folder, f) ? f : $"{f} {Lang.Edits.Gone}")), Ui.Quiet(open ? Lang.Edits.DontFitAbout : Lang.Edits.GoneAbout)]);
                if (open) Main(Lang.Edits.Sort, () => Untangle(entry));
                Main(Lang.Edits.Without, () => Agree(entry, asked));
            }
            else if (asked.Sites is { } sites)
            {
                note = Ui.Note(Ui.Text(Lang.Sites.Wants(sites)), Ui.Quiet(Lang.Sites.QuestionAbout));
                Main(Lang.Sites.Allow, () => Agree(entry, asked));
                Main(Lang.Program.SeeProject, () => Shell.Show(source));
                Main(Lang.Program.ViewLog, Log);
            }
            else if (asked.Access is { } wanted)
            {
                note = Ui.Note([.. Manifest.Say(wanted).Select(m => Ui.Text(m)), Ui.Quiet(Lang.Extensions.WantsAbout)]);
                Main(Lang.Extensions.Allow, () => Agree(entry, asked));
                if (Say.Tell(Shell, entry) is { } tell) Main(Lang.Program.WhatsNew, tell);
                Main(Lang.Program.SeeProject, () => Shell.Show(source));
            }
            else if (asked.Trial != null)
            {
                note = Ui.Note(Ui.Text(Lang.Program.ClosesAtOnceAbout(asked.Trial, have.Length > 0)));
                Main(Lang.Program.UseAnyway, () => Agree(entry, asked));
                Main(Lang.Program.ViewLog, Log);
            }
            else
            {
                note = Ui.Note(others || job?.Problem == null ? null : Ui.Text(job.Problem), Ui.Text(others ? Lang.Program.NewScripts(asked.Parts) : Lang.Program.Scripts(asked.Parts)), Ui.Quiet(Lang.Program.ScriptsAbout));
                Main(Lang.Program.Allow, () => Agree(entry, asked));
                if (!others) Main(Lang.Program.ViewLog, Log);
            }
            if (Skip(entry, asked.Release) is { } skip) buttons.Add(skip);
        }
        else if ((job == null ? entry.Stopped?.Said : job.Problem) is { } problem) // Also one that stopped before SourceBK was closed.
        {
            string release = job?.Release ?? entry.Stopped!.Release;
            title = job?.Missing != null ? Lang.Program.NeedsMore(name) : Lang.Program.DidntBuild(Versions.IsCode(release) || release.Length == 0 ? name : Ui.Named(entry, release));
            about = have.Length > 0 ? Lang.Program.StillHave(have) : Lang.Program.NothingInstalled;
            bool own = entry.Recipe.Type != null && job?.Missing == null && !entry.Choices.Makers && entry.Choices.Steps == null;
            Stop? stopped = entry.Stopped is { } last && last.Release == release && job?.Missing == null ? last : null;
            note = Ui.Note(Ui.Text(problem), own ? Ui.Quiet(Lang.Program.OwnSteps) : null);
            if (job?.Missing != null) Main(Lang.Common.InstallIt, () => Install(job));
            Main(Lang.Program.TryAgain, () => Shell.Work.Start(entry, release.Length == 0 ? null : release));
            if (have.Length > 0) Start();
            if (job?.Missing == null && Skip(entry, release) is { } skip) buttons.Add(skip);
            if (!entry.Choices.Makers && job?.Missing == null) Main(Lang.Fixing.Edit, () => Shell.Open(new FixPage(entry.Recipe, id)));
            Main(stopped != null ? Lang.Fixing.FullLog : Lang.Program.ViewLog, Log);
            if (stopped != null)
            {
                Main(Lang.Fixing.Copy, () => Failed.Copy(Shell, entry, stopped));
                more = Failed.Body(Library, entry, stopped, async steps =>
                {
                    if (!await Shell.Try(() => entry = Library.Way(entry, steps))) return;
                    Shell.Work.Clear(id);
                    Shell.Work.Start(entry, release, true);
                });
            }
        }
        else if (entry.Waiting != null && entry.Installed != null)
        {
            title = Versions.IsCode(entry.Waiting.Version) ? Lang.Program.NewerReady(name) : Lang.Program.Ready(Ui.Named(entry, entry.Waiting.Version));
            about = Extensions.Waits(entry);
            bar.Percent = 100;
            Start();
        }
        else if (entry.Installed == null)
        {
            title = entry.Choices.Makers ? Lang.Makers.NotHere(name) : Lang.Program.NotBuilt(name);
            about = entry.Choices.Latest is { } latest ? Versions.IsCode(latest) ? Lang.Program.SourceFrom(Versions.Pretty(latest)) : Lang.Program.NewestIs(Versions.Pretty(latest)) : checking ? Lang.Program.LookingForVersions : "";
            Main(entry.Choices.Makers ? Lang.Makers.Download : Lang.Common.BuildIt, () => Shell.Work.Start(entry), !checking);
        }
        else if (entry.Choices.Install == Installs.Try)
        {
            title = Lang.Installing.ToTry(Ui.Named(entry, entry.Installed.Version));
            about = entry.Choices.Own != null ? Lang.Installing.ToTryAbout : Lang.Installing.ToTryShared;
            Start();
            buttons.Add(Ui.Button(Lang.Installing.KeepIt, () => Install(entry, null)));
        }
        else if (entry.Choices.Install == Installs.Zip && found == null && !checking)
        {
            title = Lang.Installing.IsPacked(Ui.Named(entry, entry.Installed.Version));
            about = entry.Choices.Packed is { } zip && File.Exists(zip) ? Lang.Installing.PackedAt(zip) : Lang.Installing.ZipAbout;
            if (entry.Choices.Packed is { } file && File.Exists(file)) buttons.Add(Ui.Button(Lang.Installing.ShowZip, () => Shell.Show(Path.GetDirectoryName(file)!), tab ? "" : "main"));
            else buttons.Add(Ui.Button(Lang.Installing.SaveZip, async () => { if (await Shell.Try(() => Library.Pack(entry))) Redraw(); }, tab ? "" : "main"));
            buttons.Add(Ui.Button(Lang.Installing.InstallToo, () => Install(entry, null)));
            buttons.Add(Ui.Button(Lang.Program.CheckForUpdates, () => Check(true)));
        }
        else
        {
            bool stays = entry.Choices.Version != null;
            bool code = Versions.IsCode(entry.Installed.Version);
            string? not = Library.Skipped(entry);
            bool back = not != null, passed = back && entry.Choices.Passed;
            title = passed ? Lang.Program.Passed(Ui.Named(entry, entry.Installed.Version), Ui.Called(not!, false)) : back ? Lang.Program.WentBack(Ui.Named(entry, entry.Installed.Version)) : found == null ? stays ? Lang.Program.Stays(name, have) : code ? Lang.Program.UpToDate(name) : Lang.Program.UpToDate(Ui.Named(entry, entry.Installed.Version))
                : !Versions.IsCode(found) ? Lang.Program.IsOut(Ui.Named(entry, found)) : Address.Folder(source) ? Lang.Program.FolderChanged(name) : !git ? Lang.Program.NewerFile(name) : Lang.Program.NewerCode(name);
            about = checking ? Lang.Program.LookingForNew : passed ? Lang.Program.PassedAbout(Ui.Called(not!, false)) : back ? Lang.Program.Skipped(Ui.Called(not!, false)) : found != null ? Lang.Program.YouHave(have, Say.Wait(Library, entry, found)) : entry.Choices.HeldBy.Count > 0 ? Lang.Projects.Holds(entry.Choices.HeldBy, have) : stays ? Lang.Program.Picked : entry.Installed.File != null ? Lang.Makers.Downloaded(entry.Choices.Checked is { } seen ? Ui.When(seen) : null, Ui.When(entry.Installed.Date)) : Lang.Program.Built(entry.Choices.Checked is { } last ? Ui.When(last) : null, Ui.When(entry.Installed.Date), code ? have : null);
            Start();
            if (found != null)
            {
                buttons.Add(Ui.Button(Lang.Program.UpdateNow, () => Shell.Work.Start(entry, found)));
                if (Skip(entry, found) is { } skip) buttons.Add(skip);
            }
            else if (!stays) buttons.Add(Ui.Button(Address.Folder(source) ? Lang.Program.LookForChanges : Lang.Program.CheckForUpdates, () => Check(true)));
            if (back) buttons.Add(Ui.Button(Lang.Program.Unskip, () => { Library.Unpass(entry); Redraw(); }));
            foreach (Control button in buttons.Skip(tab ? 0 : 1)) button.IsEnabled = !checking;
        }
        if (!tab) buttons.Add(Ui.Button(Lang.Program.Versions, () => Shell.Open(new VersionsPage(id))));
        detail = Ui.Quiet(about);
        if (Library.Busy && !busy) detail = Ui.Quiet(Lang.Program.BusyElsewhere);
        if (remark != null) note = Ui.Note(Ui.Text(remark));
        bool idle = job is not ({ Running: true } or { InLine: true });
        if (note == null && idle && Library.Shaky(entry)) note = Shaky(entry);
        if (idle && entry.Installed != null && entry.Choices.Odd.Count > 0) note = Odd(entry);
        if (note == null && idle && Library.Risks(entry) is { Count: > 0 } holes) note = Risky(entry, holes, Library.Newer(entry) != null);
        if (note == null && before is { } old && entry.Installed != null && idle) note = Older(entry, old);
        if (note == null && idle && Library.Outdated(entry)) note = Ui.Note(Ui.Text(Lang.Edits.NotYet), Ui.Quiet(Lang.Edits.Paused, "Small"), Ui.Flow(Ui.Button(Edits.Print(entry.Folder) == null ? Lang.Edits.BuildWithout : Lang.Edits.Build, () => Shell.Work.Start(entry, entry.Installed!.Version))));
        if (note == null && idle && entry.Installed != null && Library.Unmended(entry)) note = Ui.Note(Ui.Text(entry.Choices.Fixes.FindAll(f => entry.Installed.Fixes?.Exists(x => x.Print == f.Print) != true) is { Count: > 0 } missing ? Lang.Fixes.NotIn(missing) : Lang.Fixes.NotAnymore), Ui.Flow(Ui.Button(Lang.Fixes.BuildNow, () => Shell.Work.Start(entry, entry.Installed!.Version))));
        if (note == null && idle && entry.Choices.Gone != null) note = Gone(entry);
        if (note == null && idle && entry.Installed == null) note = Rows.AppControl(Shell);
        held = Library.Held;
        if (job is { Running: true }) { note = Rows.Standing(Shell) as Border ?? note; Tick(); }
        bar.IsVisible = !asks && !Library.Shaky(entry) && entry.Choices.Odd.Count == 0 && Library.Risks(entry).Count == 0 && (job is not { Running: false } || note == null);
        if (tab) return Ui.Column(16, Ui.Column(4, Ui.Heading(title), detail), job is { Running: true } || entry.Waiting != null ? bar : null, note, buttons.Count > 0 ? Ui.Flow([.. buttons]) : null, more, Ui.Rule(), Ui.Fields(Facts(entry)), entry.Installed == null ? null : How(entry, entry.Installed));
        return Ui.Column(16, Ui.Beside(Images.For(entry, 60), Ui.Column(4, Ui.Title(title), detail)), bar, note, Ui.Ends(Ui.Flow([.. buttons]), Ui.Button(Lang.Common.Settings, () => Shell.Open(new SettingsPage(id)))), more);
    }

    /// <summary>What there is to know about a program, and to decide.</summary>
    (string, Control)[] Facts(Entry entry)
    {
        string source = entry.Recipe.Source;
        List<(string, Control)> facts = entry.Choices.Install == Installs.Try ? [] : [(Lang.Tabs.Updates, Updates(entry))];
        if (expect is { } first0 && entry.Installed == null && !entry.Choices.Makers) facts.Insert(0, (Lang.Add.Takes, AddPage.Takes(first0)));
        string own = entry.Choices.Own != null ? entry.Choices.Install == Installs.Portable ? Lang.Installing.OwnFolder : Lang.Installing.OwnSettings : entry.Choices.Install == Installs.Portable ? Lang.Installing.SharedFolder : "";
        if (entry.Choices.Install != null || own.Length > 0) facts.Add((Lang.Installing.How, Ui.Text(Lang.Installing.Named(entry.Choices.Install, own))));
        if (entry.Choices.Locked is { } locked) facts.Add((Lang.Locked.Field, Ui.Text(Lang.Locked.Reach(locked.Folders.Count, locked.Internet))));
        if (entry.Kind == Kinds.Extension && Manifest.In(entry.Folder.App) is { } manifest) facts.Insert(0, (Lang.Extensions.May, BrowserPart.May(manifest)));
        if (AddonDestination.HostOf(entry) is { } host) facts.Insert(0, (Lang.Addons.Title, Ui.Text($"{Lang.Addons.For(host.Name)}. {(host.Mark != null ? Lang.Addons.Projects(AddonDestination.In(entry).Count) : Lang.Addons.Into(AddonDestination.In(entry).Count))}")));
        if (Opening.Needed(entry.Exe)) facts.Insert(0, (Lang.Opening.With, Ui.Row(12, Ui.Text(Library.Opener(entry.Exe!)?.Name ?? (Opening.Usual(entry.Exe!) ? Lang.Opening.Usual : Lang.Opening.None)), Ui.Button(Lang.Opening.Change, () => Shell.Where(entry)))));
        if (entry.Kind == Kinds.Font && FontDestination.Of(entry) is { Count: > 0 } fonts) facts.Insert(0, (Lang.Fonts.Title, Ui.Text(string.Join(", ", fonts.Take(8).Select(f => f.Face.Name)) + (fonts.Count > 8 ? $", {Lang.Odd.More(fonts.Count - 8)}" : ""))));
        if (entry.Kind == Kinds.Command && entry.Installed != null) facts.Add((Lang.Kind.Commands, Ui.Text(string.Join(", ", CommandDestination.Of(entry)) is { Length: > 0 } names ? names : Lang.Kind.NoCommands)));
        if (entry.Installed?.Fixes is { Count: > 0 } on) facts.Add((Lang.Fixes.Title, Ui.Column(2, [.. on.Select(f => Ui.Text(Lang.Fixes.Heading(f)))])));
        if (entry.Previous is { } before) facts.Add((Lang.Tabs.Before, Ui.Row(12, Ui.Text(Ui.Called(before.Version)), Ui.Button(Lang.Tabs.GoBack, () =>
        {
            if (!Library.FromHere(entry, before)) { PointBack(entry); return; }
            if (!Library.Ours(entry, before)) { string to = Library.GoBack(ref entry); Shell.Work.Start(entry, to); return; }
            entry = Library.Change(entry, c => c with { Version = Versions.Same(before.Version, c.Latest ?? "") ? null : before.Version });
            Shell.Work.Start(entry, before.Version);
        }))));
        facts.Add((Lang.Tabs.Space, space is { } s ? Ui.Text(Lang.Tabs.Sizes(Ui.Size(s.All), Ui.Size(s.Program), Ui.Size(s.Build))) : Ui.Quiet(Lang.Preferences.Measuring)));
        string shown = Address.Show(source).Replace("https://", "");
        Button link = Ui.Button(shown, () => Shell.Show(Address.Local(source) ? Address.Folder(source) ? Address.Place(source) : Path.GetDirectoryName(Address.Place(source))! : source), "link");
        link.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        if (moves) facts.Add((Lang.Moving.Title, Ui.Row(12, Ui.Text(entry.Folder.Far ?? Lang.Moving.Here), entry.Folder.Away ? null : Ui.Button(Lang.Moving.Move, () => Shell.Open(new MovePage(id))))));
        string? first = Library.PointedFrom(entry);
        Button change = Ui.Button(Lang.Pointing.Change, () => Shell.Open(new AddPage("", id)));
        facts.Add((Lang.Tabs.Source, Ui.Column(8, Ui.Column(2, link, Directory.Exists(entry.Folder.Source) ? Ui.Quiet(Lang.Tabs.KeptHere, "Small") : null, first == null ? null : Ui.Quiet(Lang.Pointing.Was(Address.Show(first).Replace("https://", "")), "Small")),
            entry.Folder.Away ? null : Ui.Flow(change, first == null ? null : Ui.Button(Lang.Pointing.Undo, () => PointBack(entry))))));
        facts.Add((Lang.History.Title, Ui.Flow(Ui.Button(Lang.History.Open, () => Shell.Open(new HistoryPage(id))))));
        facts.Add((Lang.Tabs.License, entry.Recipe.License.Length > 0 ? Ui.Text(entry.Recipe.License) : Ui.Quiet(Lang.Tabs.NoLicense)));
        return [.. facts];
    }

    /// <summary>When newer versions go in. The first choice is what the settings say for all programs.</summary>
    Control Updates(Entry entry)
    {
        if (entry.Choices.HeldBy.Count > 0 && entry.Installed != null) return Ui.Text(Lang.Projects.Holds(entry.Choices.HeldBy, Versions.Pretty(entry.Installed.Version)));
        if (entry.Choices.Version != null) return Ui.Row(12, Ui.Text(Lang.Tabs.ByHand), Ui.Button(Lang.Picking.Follow, () => { Library.Change(entry, c => c with { Version = null }); Redraw(); }));
        List<(string, (bool?, int?))> options;
        if (Address.Local(entry.Recipe.Source)) options = [(Lang.Tabs.ByHand, (null, null)), (Lang.Tabs.WhenChanged, (true, null))];
        else
        {
            Settings all = Library.Settings;
            options = [(Lang.Tabs.LikeOthers(all.Auto ? Lang.Tabs.AfterDays(all.WaitDays) : Lang.Tabs.ByHand), (null, null)), .. new[] { 0, 1, 3, 7 }.Select(d => (Lang.Tabs.AfterDays(d), ((bool?)true, (int?)d))), (Lang.Tabs.ByHand, (false, null))];
        }
        (bool?, int?) now = (entry.Choices.Auto, entry.Choices.WaitDays);
        if (now is (false, _)) now = (false, null);
        else if (now is (true, null) && !Address.Local(entry.Recipe.Source)) now = Library.Settings.Auto ? (null, null) : (true, Library.Settings.WaitDays); // The switch in the light version only says yes or no.
        ComboBox box = Ui.Small(Lang.Tabs.Updates, options, now, value => { Library.Change(entry, c => c with { Auto = value.Item1, WaitDays = value.Item2 }); Redraw(); });
        box.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        return box;
    }

    /// <summary>Only what's known to have happened. Older builds didn't write all of it down.</summary>
    Border How(Entry entry, Built built)
    {
        BuildEntry? build = entry.Recipe.For(Library.System);
        List<Control?> done = [];
        void Done(string text, bool good = true) => done.Add(Ui.Row(4, Ui.Text(good ? "✓" : "–", good ? "Good" : "Quiet", bold: true), Ui.Quiet(text)));
        if (built.Sandbox is "AppContainer" or "bubblewrap")
        {
            Done(Lang.Tabs.LockedIn);
            Done(build?.Online == true ? Lang.Tabs.PartlyOnline : Lang.Tabs.Offline);
        }
        if (built.File != null) Done(built.Proven == true ? Lang.Makers.Proven : Lang.Makers.NotProven, built.Proven == true);
        if (built.Scanned is { } scanned) Done(scanned ? Lang.Tabs.Scanned : Lang.Tabs.NotScanned, scanned);
        if (built.Tried == true) Done(Lang.Tabs.Tried);
        if (built.Trial is { } trial and not Trial.Never) Done(trial == Trial.Good ? Lang.Tabs.Started : Lang.Tabs.NotStarted, trial == Trial.Good);
        string tools = string.Join(", ", built.Tools.Select(t => $"{Toolbox.Catalog.GetValueOrDefault(t.Key)?.Name ?? t.Key} {t.Value}"));
        string? commit = built.Commit.Length >= 40 && built.Commit.All(char.IsAsciiHexDigit) ? built.Commit[..7] : null;
        WrapPanel line = Ui.Flow([.. done]);
        line.ItemSpacing = 16;
        if (built.File is { } file) return Ui.Note(Ui.Text(Lang.Makers.Mark0, bold: true), Ui.Text(Lang.Makers.From(file)), line);
        return Ui.Note(Ui.Text(Lang.Tabs.How, bold: true), done.Count > 0 ? line : null, tools.Length > 0 ? Ui.Quiet(Lang.Tabs.With(tools, Ui.Long(TimeSpan.FromSeconds(built.Seconds)), commit), "Small") : null);
    }

    public override Control? Foot()
    {
        if (Host != null || Library.Find(id) is not { } entry) return null;
        bool on = Library.Auto(entry);
        int hours = Library.Settings.CheckHours;
        return Ui.Ends(
            Ui.Beside(Ui.Switch(Lang.Program.Auto, on, value => { Library.Change(entry, c => c with { Auto = value }); Redraw(); }),
                Ui.Column(2, Ui.Text(Lang.Program.Auto, bold: true), Ui.Quiet(on ? Lang.Program.AutoOn(hours) : Address.Local(entry.Recipe.Source) ? Lang.Program.OnlyByHand : Lang.Program.AutoOff(hours), "Small"))),
            Ui.Row(16, Address.Local(entry.Recipe.Source) ? Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(Address.Folder(entry.Recipe.Source) ? Address.Place(entry.Recipe.Source) : Path.GetDirectoryName(Address.Place(entry.Recipe.Source))!), "link")
                : Say.Tell(Shell, entry) is { } news ? Ui.Button(Lang.Program.WhatsNew, news, "link") : null, Ui.Button(Lang.Program.ViewLog, Log, "link"), Ui.Button(Lang.Add.Title, () => Shell.Open(new AddPage()), "link")));
    }

    async void Install(Entry entry, string? how)
    {
        await Shell.Try(() => Library.Install(entry, how));
        Redraw();
    }

    async void Agree(Entry entry, Question asked)
    {
        if (await Shell.Try(() => entry = Library.Agree(entry))) Shell.Work.Start(entry, asked.Release);
    }

    void Launch()
    {
        if (Library.Find(id, true) is { } entry) Rows.Open(Shell, entry);
    }

    /// <summary>Shown while files of the program aren't what was installed, until the user has decided.</summary>
    Border Risky(Entry entry, List<Hole> holes, bool offered)
    {
        string? fix = holes.All(h => h.Fix != null) ? holes[0].Fix : null;
        Control Line(Hole one)
        {
            Button see = Ui.Button(Lang.Holes.See, () => Shell.Show(Holes.Page(one.Id, entry.Recipe.Source)), "link");
            AutomationProperties.SetName(see, $"{Lang.Holes.See}, {one.Id}");
            return Ui.Sides(Ui.Text(Lang.Holes.Line(one.Id, one.About)), see);
        }
        Button bear = Ui.Button(Lang.Holes.Fine, () => { Library.Bear(entry); Redraw(); });
        return Ui.Note([Ui.Heading(Lang.Holes.Several(Ui.Named(entry, entry.Installed!.Version), holes.Count)), .. holes.Take(4).Select(Line), holes.Count > 4 ? Ui.Text(Lang.Holes.More(holes.Count - 4)) : null,
            Ui.Quiet($"{(fix != null ? Lang.Holes.Without(Versions.Pretty(fix)) : Lang.Holes.NoFix)} {Lang.Holes.Advice(fix)}"),
            Ui.Flow(fix == null || offered ? null : Ui.Button(Lang.Notes.Update(Versions.Pretty(fix)), () => { if (entry.Choices.Version != null) Library.Change(entry, c => c with { Version = null }); Shell.Work.Start(entry, fix); }, "main"), bear)]);
    }

    Border Odd(Entry entry)
    {
        static Wrong What(Entry entry, string file) => !File.Exists(Path.Combine(entry.Folder.App, file)) ? Wrong.Missing : entry.Installed!.Files.ContainsKey(file) ? Wrong.Changed : Wrong.New;
        List<string> odd = entry.Choices.Odd;
        return Ui.Note([Ui.Heading(Lang.Odd.Title), .. odd.Take(5).Select(f => Ui.Text(Lang.Odd.Line(f, What(entry, f)))), odd.Count > 5 ? Ui.Text(Lang.Odd.More(odd.Count - 5)) : null, Ui.Quiet(Lang.Odd.About), Ui.Flow(
            Ui.Button(Lang.Odd.Mend, async () => { string? version = null; if (await Shell.Try(() => version = Library.Mend(entry))) Shell.Work.Start(Library.Find(id)!, version, true); }, "main"),
            Ui.Button(Lang.Odd.Fine, async () => { await Shell.Try(() => Library.Fine(entry)); Redraw(); }))]);
    }

    /// <summary>Both versions of each file that doesn't fit go into one, and that's opened.</summary>
    async void Untangle(Entry entry)
    {
        List<string> files = [];
        if (!await Shell.Try(() => files = Library.Untangle(entry))) return;
        Shell.Work.Clear(id);
        foreach (string file in files) Editor.Open(Shell, file);
        Redraw();
        Shell.Say(Lang.Edits.Sorting(files.Count), true);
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
            if (!held.SequenceEqual(Library.Held)) { Redraw(); return; }
            Progress now = job.Latest;
            bar.Percent = now.Percent;
            string text = Library.Pace?.Left is { } left ? $"{Say.Doing(now)}. {Lang.Builds.Left(left)}" : Say.Doing(now);
            if (detail.Text != text) detail.Text = text;
            return;
        }
        if (DateTime.Now - tried < TimeSpan.FromSeconds(4) || Library.Find(id) is not { } entry) return;
        tried = DateTime.Now;
        // The background check may have done something meanwhile.
        if (State(entry) != drawnAs) Redraw();
        // Its icon, or a finished build, may be waiting for the program to close.
        if (!Shell.Work.Busy && !Own.Fits(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices)) _ = Task.Run(() => Library.Dress(entry));
        if (entry is { Waiting: not null } waiting && !Shell.Work.Busy) _ = Task.Run(() => { try { return Library.Swap(waiting); } catch (Problem) { return Outcome.Waiting; } })
            .ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion && t.Result == Outcome.Installed) { Shell.Work.Clear(id); Redraw(); } }, TaskScheduler.FromCurrentSynchronizationContext());
    }
}
