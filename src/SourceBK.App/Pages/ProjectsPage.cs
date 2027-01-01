using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>What the user is making: folders of theirs, each with the programs that it needs.</summary>
sealed class ProjectsPage : Page
{
    public override bool Drop(string what)
    {
        if (!Directory.Exists(what)) return false;
        Add(what);
        return true;
    }

    async void Pick()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Projects.PickFolder });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } chosen) Add(chosen);
    }

    async void Add(string folder)
    {
        Making? made = null;
        if (await Shell.Try(() => made = Library.Begin(folder))) Shell.Open(new MakingPage(made!.Folder));
    }

    public override Control Body()
    {
        List<Making> all = Library.Makings();
        Button add = Ui.Button(Lang.Projects.Add, Pick, "main");
        if (all.Count == 0) return Ui.Column(16, Ui.Title(Lang.Pages.Projects), Ui.Note(Ui.Heading(Lang.Projects.Empty), Ui.Text(Lang.Projects.About), Ui.Flow(add)));
        return Ui.Column(16, Ui.Ends(Ui.Title(Lang.Pages.Projects), add), Ui.Quiet(Lang.Projects.About), Ui.Rows(all.Select(Row)));
    }

    Button Row(Making one)
    {
        List<Needed> needs = Library.Needs(one, Shell.Programs);
        int missing = needs.Count(n => n.State != Having.Here);
        TextBlock state = one.Problem != null ? Ui.Text(one.Problem, "Problem", "Small") : needs.Count == 0 ? Ui.Quiet(Lang.Projects.UsesNone, "Small") : missing > 0 ? Ui.Text(Lang.Projects.Gets(missing), "Problem", "Small")
            : Ui.Quiet(string.Join(", ", needs.Select(n => $"{n.Entry!.Choices.CopyOf ?? n.Entry.Recipe.Name} {Versions.Pretty(n.Entry.Installed!.Version)}")), "Small");
        Button row = new() { Content = Ui.Sides(Ui.Column(2, Ui.Text(one.Name, bold: true), Ui.Quiet(one.Folder, "Small"), state), Ui.Text("›", "Quiet", "Title")), Classes = { "row" } };
        AutomationProperties.SetName(row, one.Name);
        row.Click += (_, _) => Shell.Open(new MakingPage(one.Folder));
        return row;
    }
}

/// <summary>One of them: the programs it needs, in which versions, and what's here of those.</summary>
sealed class MakingPage(string folder) : Page
{
    List<Made>? made;

    public override string Title => Path.GetFileName(folder);

    public override async void Opened()
    {
        Library.Hold();
        made = await Task.Run(() => Makings.Look(folder));
        Redraw();
    }

    public override void Refresh() => Opened();

    async void Do(Action<Making> what, string? said = null)
    {
        if (Library.Making(folder) is not { } one) return;
        if (!await Shell.Try(() => what(one))) return;
        if (said != null) Shell.Say(said, true);
        Redraw();
    }

    /// <summary>The file of the project that a program opens it by, if one of its files says that it was made with it.</summary>
    string? FileFor(Entry entry) => made?.Find(m => RecipeBook.Link(entry.Recipe.Source) is { } link && link.Equals(m.From, StringComparison.OrdinalIgnoreCase))?.File;

    async void Open(Entry entry, string? file)
    {
        if (file == null) { Rows.Open(Shell, entry); return; }
        bool odd = false;
        await Shell.Try(() => { try { Library.Open(Library.Find(entry.Id)!, file); } catch (NotOurs) { odd = true; } });
        if (odd) Shell.Program(entry.Id);
    }

    public override Control Body()
    {
        if (Library.Making(folder) is not { } one) return Ui.Text(Lang.Projects.NoProject(Title));
        List<Needed> needs = Library.Needs(one, Shell.Programs);
        List<Needed> missing = [.. needs.Where(n => n.State is Having.Missing or Having.Other)];
        bool fine = one.Problem == null;
        List<Made> more = !fine ? [] : [.. (made ?? []).Where(m => !needs.Exists(n => n.Need.From.Equals(m.From, StringComparison.OrdinalIgnoreCase)))];
        Button add = Ui.Button(Lang.Projects.AddProgram, () => Shell.Open(new OntoListPage(folder)));
        add.IsEnabled = fine;
        return Ui.Column(16, Ui.Ends(Ui.Column(2, Ui.Title(one.Name), Ui.Quiet(one.Folder)), Ui.Row(8, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(folder)), missing.Count == 0 || !fine ? null : Ui.Button(Lang.Projects.Get, () => Shell.Open(new GetPage(folder)), "main"))),
            fine ? null : Ui.Note(Ui.Text(one.Problem!, "Problem")),
            more.Count == 0 ? null : Ui.Column(8, [.. more.Select(m => Ui.Note(Ui.Ends(Ui.Text(Lang.Projects.Made(m.Name, m.Version, Path.GetRelativePath(folder, m.File))), On(m))))]),
            Ui.Ends(Ui.Heading(Lang.Projects.Uses), add), needs.Count == 0 ? Ui.Quiet(Lang.Projects.UsesNone) : Ui.Rows(needs.Select(n => Row(n, fine))),
            Ui.Quiet(Lang.Projects.List), Ui.Rows([Ui.Setting(Lang.Projects.Out, Lang.Projects.OutAbout, Ui.Button(Lang.Projects.Out, async () => { if (await Shell.Try(() => Library.Forget(one))) Shell.Back(); }))]));
    }

    Button On(Made made)
    {
        Button on = Ui.Button(Lang.Projects.OnList, () => Do(one => Library.Needs(one, new Recipe { Name = made.Name }.Id, new() { Version = made.Version, From = made.From })));
        AutomationProperties.SetName(on, $"{Lang.Projects.OnList}, {made.Name}");
        return on;
    }

    Control Row(Needed one, bool fine)
    {
        string name = one.Entry?.Recipe.Name ?? made?.Find(m => m.From.Equals(one.Need.From, StringComparison.OrdinalIgnoreCase))?.Name ?? one.Name, wants = Lang.Projects.Wants(one.Need.Version);
        Job? job = one.Entry is { } there ? Shell.Work.For(there.Id) : null;
        (string text, string color) = one.State switch
        {
            Having.Here => (one.Need.Open ? $"{Lang.Projects.Has(Versions.Pretty(one.Entry!.Installed!.Version))}. {Lang.Projects.OrNewer}: {wants}" : $"{Lang.Projects.Here}: {Versions.Pretty(one.Entry!.Installed!.Version)}. {Lang.Projects.Kept}", "Quiet"),
            Having.NotBuilt => (job is { Problem: null } ? $"{wants}. {Lang.Shelf.State(job.Running ? Status.Building : Status.InLine)}" : $"{wants}. {Lang.Projects.NotBuilt}", "Quiet"),
            Having.Other => ($"{wants}. {Lang.Projects.Has(Versions.Pretty(one.Entry!.Installed!.Version))}", "Problem"),
            _ => ($"{wants}. {Lang.Projects.Missing}", "Problem"),
        };
        string? file = one.Entry == null ? null : FileFor(one.Entry);
        Button? first = one.State switch
        {
            Having.Here => Ui.Button(file != null ? Lang.Projects.OpenIn : Lang.Kind.OpenFor(one.Entry!.Kind), () => Open(one.Entry!, file)),
            Having.NotBuilt => job is { Problem: null } ? null : Ui.Button(Lang.Common.BuildIt, () => Shell.Work.Start(one.Entry!)),
            Having.Other => Ui.Button(Lang.Projects.Beside(one.Need.Version.TrimEnd('+')), () => Shell.Open(new GetPage(folder, one.Name))),
            _ => Ui.Button(Lang.Projects.Get, () => Shell.Open(new GetPage(folder, one.Name))),
        };
        if (first != null) { AutomationProperties.SetName(first, $"{first.Content}, {name}"); first.IsEnabled = fine || one.State is Having.Here or Having.NotBuilt; }
        List<(string, Action)?> items = [];
        if (fine)
        {
            string version = one.Need.Version.TrimEnd('+');
            if (one.State == Having.Other) items.Add((Lang.Projects.Use, () => Do(m => Library.Tie(m, one.Entry!), Lang.Projects.Tied(Title, name, Versions.Pretty(one.Entry!.Installed!.Version)))));
            if (Versions.IsRelease(version)) items.Add((one.Need.Open ? Lang.Projects.Exactly : Lang.Projects.OrNewer, () => Do(m => Library.Needs(m, one.Name, one.Need with { Version = one.Need.Open ? one.Entry?.Installed is { } have && one.Need.Fits(have.Version) ? Versions.Pretty(have.Version) : version : version + "+" }))));
        }
        if (one.Entry != null) items.Add((Lang.Updates.Look, () => Shell.Open(Shell.PageOf(one.Entry.Id))));
        if (fine) { items.Add(null); items.Add((Lang.Projects.TakeOff, () => Do(m => Library.Needs(m, one.Name, null)))); }
        Control tile = one.Entry != null ? Images.For(one.Entry, 40) : new Tile(new() { Name = name, Source = one.Need.From }, 40);
        return Ui.Ends(Ui.Beside(tile, Ui.Column(2, Ui.Text(name, bold: true), Ui.Text(text, color, "Small"))), Ui.Row(8, first, items.Count == 0 ? null : Ui.Menu(Lang.Shelf.More(name), items)));
    }
}

/// <summary>Puts programs of the library on a project's list.</summary>
sealed class OntoListPage(string folder) : Page
{
    public override string Title => Lang.Projects.AddProgram;

    public override Control Body()
    {
        if (Library.Making(folder) is not { Problem: null } one) return Ui.Text(Lang.Projects.NoProject(Path.GetFileName(folder)));
        List<Needed> needs = Library.Needs(one, Shell.Programs);
        List<Entry> all = [.. Shell.Programs.Where(p => p.Installed != null)], local = [.. all.Where(p => Address.Local(p.Recipe.Source) || RecipeBook.Link(p.Recipe.Source) == null)];
        List<Control> rows = [];
        foreach (Entry entry in all.Except(local))
        {
            Needed? there = needs.Find(n => n.Entry?.Id == entry.Id && n.State == Having.Here);
            rows.Add(Ui.Sides(Ui.Beside(Images.For(entry, 40), Ui.Column(2, Ui.Text(entry.Recipe.Name, bold: true), Ui.Quiet(Versions.Pretty(entry.Installed!.Version), "Small"))),
                Ui.Switch(entry.Recipe.Name, there != null, async on => { await Shell.Try(() => { if (Library.Making(folder) is { } now) _ = on ? Library.Tie(now, entry) : Library.Needs(now, there!.Name, null); }); Redraw(); })));
        }
        return Ui.Column(16, rows.Count == 0 ? Ui.Note(Ui.Text(Lang.Projects.Nothing)) : Ui.Quiet(Lang.Projects.AddAbout), rows.Count == 0 ? null : Ui.Rows(rows),
            local.Count == 0 ? null : Ui.Quiet($"{Lang.Projects.NotThese} {string.Join(", ", local.Select(l => l.Recipe.Name))}"));
    }
}

/// <summary>Finds what a project needs and isn't here. Each program is shown with where it's from and its steps before anything of it is added.</summary>
sealed class GetPage(string folder, string? only = null) : Page
{
    readonly List<(Needed Wanted, Obtainable? Found, string? Problem)> all = [];
    readonly HashSet<string> wanted = [];
    readonly CancellationTokenSource stop = new();
    bool looked, working;

    public override string Title => Lang.Projects.GetTitle;

    public override async void Opened()
    {
        if (Library.Making(folder) is not { } one) return;
        foreach (Needed need in Library.Needs(one).Where(n => n.State is Having.Missing or Having.Other && (only == null || n.Name == only))) all.Add((need, null, null));
        Redraw();
        for (int i = 0; i < all.Count; i++)
        {
            Needed need = all[i].Wanted;
            try
            {
                Obtainable found = await Task.Run(() => Library.Obtain(need, _ => { }, stop.Token));
                all[i] = (need, found, null);
                wanted.Add(need.Name);
            }
            catch (Problem ex) { all[i] = (need, null, ex.Message); }
            catch (OperationCanceledException) { return; }
            Redraw();
        }
        looked = true;
        Redraw();
    }

    public override Control Body()
    {
        List<Control> rows = [];
        foreach ((Needed need, Obtainable? found, string? problem) in all)
        {
            List<Control?> lines = [Ui.Text(found?.Recipe.Name ?? need.Name, bold: true), Ui.Quiet($"{need.Need.From.Replace("https://", "")}. {(found != null ? Ui.Called(found.Release) : Lang.Projects.Wants(need.Need.Version))}", "Small")];
            if (found != null)
            {
                if (found.Origin != null) lines.Add(Ui.Quiet(SourceCheck.About(need.Need.From, found.Origin), "Small"));
                lines.AddRange(SourceCheck.Of(need.Need.From, found.Origin, DateTimeOffset.UtcNow).Select(o => Ui.Text(o, "Problem", "Small")));
                if (!found.Recipe.Tested && found.Beside == null) lines.Add(Ui.Quiet(Lang.Add.NotTried, "Small"));
            }
            else lines.Add(problem != null ? Ui.Text(problem, "Problem", "Small") : Ui.Quiet(Lang.Common.Looking, "Small"));
            Button? steps = found == null || found.Recipe.For(Library.System) == null ? null : Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(found.Recipe)), "link");
            if (steps != null) AutomationProperties.SetName(steps, $"{Lang.Common.SeeSteps}, {found!.Recipe.Name}");
            Control? right = found != null ? Ui.Row(16, steps, Ui.Switch(found.Recipe.Name, wanted.Contains(need.Name), on => { if (on) wanted.Add(need.Name); else wanted.Remove(need.Name); Redraw(); }))
                : problem != null ? Ui.Button(Lang.Projects.ByHand, () => Shell.Open(new AddPage(need.Need.From))) : null;
            rows.Add(Ui.Sides(Ui.Beside(new Tile(found?.Recipe ?? new() { Name = need.Name, Source = need.Need.From }, 36), Ui.Column(2, [.. lines])), right));
        }
        return Ui.Column(16, Ui.Quiet(Lang.Projects.GetAbout), rows.Count == 0 ? null : Ui.Rows(rows));
    }

    public override Control? Foot()
    {
        if (all.Count == 0) return null;
        Button go = Ui.Button(Lang.Projects.Build, () => Go(true), "main"), later = Ui.Button(Lang.Projects.Later, () => Go(false));
        go.IsEnabled = later.IsEnabled = looked && !working && wanted.Count > 0;
        return Ui.Sides(Ui.Quiet(looked ? "" : Lang.Projects.Working), Ui.Row(8, go, later));
    }

    async void Go(bool build)
    {
        if (working) return;
        working = true;
        Redraw();
        List<Entry> added = [];
        await Shell.Try(() => { foreach ((Needed need, Obtainable? found, _) in all) if (found != null && wanted.Contains(need.Name)) added.Add(Library.Add(found)); });
        working = false;
        InBackground.Sync(Library);
        if (added.Count == 0) { Redraw(); return; }
        if (build) foreach (Entry entry in added) Shell.Work.Start(entry);
        Shell.Back();
    }
}
