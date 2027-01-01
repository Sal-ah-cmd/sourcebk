using Avalonia.Controls;

namespace SourceBK;

/// <summary>Every newer version in one place, and what doesn't update.</summary>
sealed class UpdatesPage : Page
{
    string? going;
    IReadOnlyList<OpenDrive> drives = [];

    public override void Opened() => Watch();
    public override void Changed() { Redraw(); Watch(); }

    /// <summary>Updates in the background wait while a drive is plugged in that Windows can't lock.</summary>
    async void Watch()
    {
        IReadOnlyList<OpenDrive> now = await Task.Run(Library.InTheWay);
        if (now.SequenceEqual(drives)) return;
        drives = now;
        Redraw();
    }
    List<string> trouble = [];

    public override void Refresh() => Check();

    /// <summary>Asks every project, one after the other. Those that can't be reached are named, and the others go on.</summary>
    async void Check()
    {
        if (going != null) return;
        List<Entry> programs = [.. Shell.Programs];
        int watched = Library.Watching.Count;
        List<string> missed = [];
        trouble = [];
        foreach (Entry entry in programs)
        {
            going = Lang.Updates.Checking(entry.Recipe.Name);
            Redraw();
            try { await Task.Run(() => Library.Look(entry)); }
            catch (Problem ex) { missed.Add($"{entry.Recipe.Name}: {ex.Message}"); }
        }
        if (watched > 0)
        {
            going = Lang.Watching.Looking;
            Redraw();
            try { await Task.Run(() => Library.Listen(_ => { }, default, missed)); }
            catch (Problem ex) { missed.Add(ex.Message); }
        }
        going = null;
        trouble = missed;
        Redraw();
    }

    public override Control Body()
    {
        List<Shelved> all = Shell.Shelved();
        DateTimeOffset? last = all.Count == 0 ? null : all.Min(s => s.Entry.Choices.Checked ?? DateTimeOffset.MinValue);
        Button check = Ui.Button(Lang.Updates.CheckNow, Check);
        List<Watched> watching = Library.Watching, heard = [.. watching.Where(w => w.News)];
        check.IsEnabled = going == null && all.Count + watching.Count > 0;
        List<Shelved> fresh = [.. all.Where(Say.News)];
        List<Shelved> ready = [.. fresh.Where(s => s.Status == Status.NewerOut)];
        List<Shelved> stay = [.. all.Where(s => s.Status == Status.Pinned)], without = [.. all.Where(s => s.Status == Status.UpToDate && Library.Skipped(s.Entry) != null)];
        string about = going ?? (all.Count == 0 ? Lang.Updates.Nothing : last > DateTimeOffset.MinValue ? Lang.Updates.Checked(all.Count, Ui.When(last.Value)) : Lang.Updates.NotChecked);
        return Ui.Column(16,
            Ui.Ends(Ui.Column(2, Ui.Title(Lang.Pages.Updates), Ui.Quiet(about)), Ui.Row(8, Ui.Button(Lang.Watching.Title, () => Shell.Open(new WatchPage())), check, ready.Count < 2 ? null : Ui.Button(Lang.Updates.All(ready.Count), () => { foreach (Shelved one in ready) Shell.Work.Start(one.Entry); }, "main"))),
            trouble.Count == 0 ? null : Ui.Note([Ui.Heading(Lang.Updates.Missed), .. trouble.Select(t => Ui.Text(t))]),
            fresh.Count == 0 ? null : Rows.Unplug(Shell, drives, Watch),
            fresh.Count > 0 ? Ui.Rows(fresh.Select(Row)) : all.Count > 0 && going == null ? Ui.Note(Ui.Text(Lang.Updates.AllCurrent)) : null,
            heard.Count == 0 ? null : Ui.Heading(Lang.Watching.Title),
            heard.Count == 0 ? null : Ui.Rows(heard.Select(w => WatchPage.Row(Shell, w, Redraw))),
            without.Count == 0 ? null : Ui.Heading(Lang.Updates.Skipped),
            without.Count == 0 ? null : Ui.Rows(without.Select(Without)),
            stay.Count == 0 ? null : Ui.Heading(Lang.Updates.Staying),
            stay.Count == 0 ? null : Ui.Rows(stay.Select(Stays)));
    }

    Control Line(Entry entry, string name, string about, string color, params Control?[] buttons) =>
        Ui.Ends(Ui.Beside(Images.For(entry, 40), Ui.Column(2, Ui.Text(name, bold: true), Ui.Text(about, color, "Small"))), Ui.Row(8, buttons));

    Control Row(Shelved one)
    {
        Entry entry = one.Entry;
        Job? job = Shell.Work.For(entry.Id);
        string? found = Library.Newer(entry);
        string name = one.Status == Status.NewerOut && !Versions.IsCode(found!) ? Lang.Updates.From(Ui.Named(entry, found!), Ui.Called(entry.Installed!.Version, false)) : entry.Recipe.Name;
        (string text, string color) = one.Status == Status.NewerOut ? (Say.Takes(Library, entry, Versions.IsCode(found!) ? $"{Lang.Program.NewerCode(entry.Recipe.Name)}. {Say.Wait(Library, entry, found!)}" : Say.Wait(Library, entry, found!)), "Quiet") : Say.State(one, job);
        Button page = Ui.Button(one.Status is Status.NeedsYou or Status.DidntBuild ? Lang.Shelf.Fix : Lang.Updates.Look, () => Shell.Open(Shell.PageOf(entry.Id)));
        return one.Status == Status.NewerOut
            ? Line(entry, name, text, color, Say.Tell(Shell, entry) is { } news ? Ui.Button(Lang.Program.WhatsNew, news) : null, Address.Folder(entry.Recipe.Source) ? null : Ui.Button(Lang.Program.Skip, async () => { await Shell.Try(() => Library.Pass(entry, found!)); Redraw(); }), Ui.Button(Lang.Program.UpdateNow, () => Shell.Work.Start(entry)))
            : Line(entry, name, text, color, page);
    }

    Control Without(Shelved one)
    {
        Entry entry = one.Entry;
        string not = Ui.Called(Library.Skipped(entry)!, false), have = Ui.Called(entry.Installed!.Version);
        return Line(entry, entry.Recipe.Name, entry.Choices.Passed ? Lang.Programs.Passed(have, not) : Lang.Programs.Back(have), "Quiet", Ui.Button(Lang.Program.Unskip, () => { Library.Unpass(entry); Redraw(); }));
    }

    Control Stays(Shelved one)
    {
        Entry entry = one.Entry;
        string have = Ui.Called(entry.Installed!.Version);
        string about = entry.Choices.Latest is { } latest && Versions.Newer(entry.Installed.Version, latest) && !Versions.IsCode(latest) ? Lang.Updates.StaysBehind(have, Versions.Pretty(latest)) : Lang.Updates.Stays(have);
        List<string> held = entry.Choices.HeldBy;
        string? newer = entry.Choices.Latest is { } out1 && Versions.Newer(entry.Installed.Version, out1) && !Versions.IsCode(out1) ? out1 : null;
        if (held.Count > 0) return Line(entry, entry.Recipe.Name, $"{Lang.Projects.Holds(held, Versions.Pretty(entry.Installed.Version))}{(newer == null ? "" : $" {Lang.Projects.IsOut(Versions.Pretty(newer))}")}", "Quiet",
            newer == null ? null : Ui.Button(Lang.Projects.Keep(Versions.Pretty(newer)), () => Shell.Open(new BesidePage(entry.Id, new(Picked.Release, Versions.Pretty(newer), newer)))));
        return Line(entry, entry.Recipe.Name, about, "Quiet", Ui.Button(Lang.Program.Versions, () => Shell.Open(Shell.PageOf(entry.Id, Part.Versions))));
    }
}
