using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>Puts a program on another drive, or back into the library.</summary>
sealed class MovePage(string id) : Page
{
    List<Drive>? drives;
    CancellationTokenSource? stop;
    Progress? now;
    string? done;
    TextBlock where = new();
    ProgressBar bar = new();

    public override string Title => Lang.Moving.Named(Library.Find(id, true)?.Recipe.Name ?? "");

    public override void Opened() => Look();

    async void Look()
    {
        if (Library.Find(id, true) is not { } entry) return;
        drives = await Task.Run(() => Moving.For(entry.Folder, Library.Home));
        Redraw();
    }

    public override void Tick()
    {
        if (now is not { } at) return;
        where.Text = at.Detail;
        bar.Value = at.Percent;
    }

    /// <summary>While it moves, only Tick changes something.</summary>
    public override void Changed() { if (stop == null) Redraw(); }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        if (stop is { } going)
        {
            (where, bar) = (Ui.Quiet(now?.Detail ?? ""), new() { Value = now?.Percent ?? 0 });
            AutomationProperties.SetName(bar, Lang.Moving.Going(name));
            return Ui.Column(16, Ui.Heading(Lang.Moving.Going(name)), bar, where, Ui.Flow(Ui.Button(Lang.Program.Stop, going.Cancel)));
        }
        string? far = entry.Folder.Far;
        List<Control> rows = [];
        if (far != null) rows.Add(Row(entry, null, Lang.Moving.Here, $"{Library.Home.Root}\n{Lang.Moving.Free(Ui.Size(Place.Free(Library.Home.Root)))}", Lang.Moving.Back));
        foreach (Drive drive in drives ?? []) rows.Add(Row(entry, drive.Root, Lang.Moving.Drive(drive.Root, drive.Name), Lang.Moving.Free(Ui.Size(drive.Free)), Lang.Moving.Move));
        return Ui.Column(16, done != null ? Ui.Note(Ui.Text(done)) : Ui.Text(far == null ? Lang.Moving.IsHere(name) : Lang.Moving.IsIn(name, far)), drives == null ? Ui.Quiet(Lang.Preferences.Measuring) : rows.Count == 0 ? Ui.Note(Ui.Text(Lang.Moving.None)) : Ui.Rows(rows), Ui.Quiet(Lang.Moving.About));
    }

    Grid Row(Entry entry, string? to, string place, string about, string text)
    {
        Button go = Ui.Button(text, () => Go(entry, to));
        go.IsEnabled = !entry.Folder.Away && !Shell.Work.Busy;
        Grid row = Ui.Setting(place, about, go);
        AutomationProperties.SetName(go, $"{text}, {place}"); // There's one like it for each drive.
        return row;
    }

    async void Go(Entry entry, string? to)
    {
        if (stop != null) return;
        using CancellationTokenSource mine = stop = new();
        (now, done) = (null, null);
        Redraw();
        string? left = null;
        bool good = await Shell.Try(() => left = Library.Move(entry, to, p => now = p, mine.Token));
        stop = null;
        if (good) done = Lang.Moving.Done(entry.Recipe.Name, Library.Find(id, true)!.Folder.Large) + (left == null ? "" : $" {Lang.Moving.Left(left)}");
        Look();
    }
}

/// <summary>Another name for a category or a tag, for all programs that have it.</summary>
sealed class RenamePage : Page
{
    readonly string name;
    readonly bool tag;
    readonly TextBox box = new() { MinWidth = 240, MaxLength = 40 };

    public RenamePage(string name, bool tag)
    {
        (this.name, this.tag) = (name, tag);
        AutomationProperties.SetName(box, Lang.Sorting.Rename);
        box.Text = name;
    }

    public override string Title => tag ? Lang.Sorting.RenameTag : Lang.Sorting.RenameThis;

    public override void Opened()
    {
        Shell.Focus(box, name.Length);
        box.SelectAll();
    }

    /// <summary>Nothing on here changes by itself, and someone is typing.</summary>
    public override void Changed() { }

    public override Control Body()
    {
        (box.Parent as Panel)?.Children.Remove(box);
        Button go = Ui.Button(Lang.Sorting.Rename, Go, "main");
        go.IsDefault = true;
        return Ui.Column(16, Ui.Sides(box, go), Ui.Quiet(Lang.Sorting.Same));
    }

    async void Go()
    {
        int programs = 0;
        string to = box.Text ?? "";
        if (!await Shell.Try(() => programs = Library.Rename(name, to, tag))) return;
        Shell.Go(Tab.Library);
        Shell.Say(Lang.Sorting.Renamed(name, to.Trim(), programs), true);
    }
}

/// <summary>Saves the library to one file, for another PC.</summary>
sealed class SavePage : Page
{
    bool settings, working;
    string? done, at;
    Progress? now;
    TextBlock where = new();

    public override string Title => Lang.Taking.SaveTitle;

    public override void Tick() { if (now is { } p) where.Text = p.Text; }

    public override Control Body()
    {
        List<Entry> all = [.. Library.Programs()];
        List<(string Name, string Why)> stay = [.. all.Select(e => (e.Recipe.Name, Why: Taking.Stays(e))).Where(e => e.Why != null).Select(e => (e.Name, e.Why!))];
        where = Ui.Quiet(now?.Text ?? "");
        return Ui.Column(16, Ui.Text(Lang.Taking.About), done == null ? null : Ui.Note(Ui.Text(done), Ui.Flow(Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(Path.GetDirectoryName(at!)!)))),
            Ui.Card(Ui.Column(8, Ui.Text(Lang.Taking.In), Ui.Quiet(Lang.Taking.NotIn))),
            Ui.Rows([Ui.Setting(Lang.Taking.WithSettings, Lang.Taking.WithAbout, Ui.Switch(Lang.Taking.WithSettings, settings, on => settings = on))]),
            stay.Count == 0 ? null : Ui.Column(8, Ui.Heading(Lang.Taking.Stays), Ui.Rows(stay.Select(s => Ui.Column(2, Ui.Text(s.Name, bold: true), Ui.Quiet(s.Why, "Small"))))),
            working ? where : null, all.Count > stay.Count ? null : Ui.Quiet(Lang.Taking.NothingToSave));
    }

    public override Control Foot()
    {
        Button go = Ui.Button(Lang.Taking.Save, Pick, "main");
        go.IsEnabled = !working && Library.Programs().Exists(e => Taking.Stays(e) == null);
        return Ui.Sides(Ui.Quiet(settings ? Lang.Taking.Private : ""), go);
    }

    async void Pick()
    {
        IStorageFile? file = await Shell.StorageProvider.SaveFilePickerAsync(new() { Title = Lang.Taking.SaveTitle, SuggestedFileName = Lang.Taking.Name, DefaultExtension = Taking.Extension[1..], FileTypeChoices = [new(Lang.Taking.File) { Patterns = [$"*{Taking.Extension}"] }] });
        if (file?.TryGetLocalPath() is { } to) Save(to);
    }

    public async void Save(string file)
    {
        if (working) return;
        (working, done) = (true, null);
        Redraw();
        int programs = 0;
        if (await Shell.Try(() => programs = Taking.Save(Library, file, settings, p => now = p, default))) (done, at) = (Lang.Taking.Saved(programs, Ui.Size(new FileInfo(file).Length)), file);
        (working, now) = (false, null);
        Redraw();
    }
}

/// <summary>Brings in a library from another PC. Everything in the file is shown before anything is done with it.</summary>
sealed class BringPage(string? start = null) : Page
{
    string? file;
    Taken? taken;
    List<string> left = [];
    readonly HashSet<string> wanted = [];
    readonly Dictionary<string, List<string>> odd = []; // What stands out about where a program comes from.
    bool settings = true, own = true, working, looked;
    DateTime began;
    Brought? done;

    public override string Title => Lang.Taking.BringTitle;

    public override void Opened()
    {
        if (start != null) Read(start);
    }

    public override bool Drop(string what)
    {
        if (!what.EndsWith(Taking.Extension, StringComparison.OrdinalIgnoreCase) || working) return false;
        Read(what);
        return true;
    }

    async void Pick()
    {
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Taking.PickTitle, FileTypeFilter = [new(Lang.Taking.File) { Patterns = [$"*{Taking.Extension}"] }] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } from) Read(from);
    }

    async void Read(string from)
    {
        (Taken Taken, List<string> Left) got = (null!, []);
        if (!await Shell.Try(() => got = Taking.Read(from, Library.System))) return;
        (file, taken, left, done) = (from, got.Taken, got.Left, null);
        wanted.Clear();
        foreach (TakenProgram one in taken.Programs.Where(p => !There(p))) wanted.Add(one.Recipe.Id);
        Inspect(taken);
        Redraw();
    }

    /// <summary>Looks at every address the way it does when a program is added. Whoever made the file, it could lead anywhere.</summary>
    async void Inspect(Taken all)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (looked, began) = (false, DateTime.UtcNow);
        odd.Clear();
        List<Recipe> strange = [.. all.Programs.Where(p => !There(p)).Select(p => p.Recipe).Where(r => RecipeBook.Bundled.For(r.Source) == null)];
        foreach (Recipe one in strange) odd[one.Id] = SourceCheck.Of(one.Source, null, now);
        System.Collections.Concurrent.ConcurrentDictionary<string, List<string>> found = [];
        await Task.Run(() => Parallel.ForEach(strange.Where(r => SourceCheck.Asks(r.Source)), new ParallelOptions { MaxDegreeOfParallelism = 4 }, one =>
        {
            try { if (SourceCheck.Ask(one.Source, default) is { } about) found[one.Id] = SourceCheck.Of(one.Source, SourceCheck.Compare(one.Source, about, now, default), now); }
            catch (Problem) { } // Then only its address was looked at.
        }));
        if (taken != all) return;
        foreach ((string id, List<string> what) in found) odd[id] = what;
        looked = true;
        Redraw();
    }

    public override void Tick()
    {
        if (looked || taken == null || done != null || DateTime.UtcNow - began < TimeSpan.FromSeconds(15)) return;
        looked = true; // A site that doesn't answer is no reason to wait forever.
        Redraw();
    }

    bool There(TakenProgram one) => Library.Find(one.Recipe.Id, true) != null;

    public override Control Body()
    {
        if (done is { } brought) return After(brought);
        if (taken == null) return Ui.Column(16, Ui.Text(Lang.Taking.About), Ui.Note(Ui.Text(Lang.Taking.Only)), Ui.Flow(Ui.Button(Lang.Taking.Choose, Pick, "main")));
        List<Control> rows = [];
        foreach (TakenProgram one in taken.Programs)
        {
            Recipe recipe = one.Recipe;
            bool there = There(one), mixed = recipe.Type == null && RecipeBook.Bundled.For(recipe.Source) == null;
            string about = string.Join(". ", new[] { recipe.Source.Replace("https://", ""), one.Version == null ? null : Ui.Called(one.Version), one.Choices.Arguments is { } said ? Lang.Taking.Starts(said) : null, mixed ? Lang.Taking.Mixed : null }.OfType<string>());
            Button steps = Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(recipe)), "link");
            AutomationProperties.SetName(steps, $"{Lang.Common.SeeSteps}, {recipe.Name}");
            List<Control> lines = [Ui.Text(recipe.Name, bold: true), Ui.Quiet(about, "Small"), .. odd.GetValueOrDefault(recipe.Id, []).Select(o => Ui.Text(o, "Problem", "Small"))];
            rows.Add(Ui.Sides(Ui.Beside(new Tile(recipe, 36), Ui.Column(2, [.. lines])),
                Ui.Row(16, steps, there ? Ui.Quiet(Lang.Taking.There, "Small") : Ui.Switch(recipe.Name, wanted.Contains(recipe.Id), on => { if (on) wanted.Add(recipe.Id); else wanted.Remove(recipe.Id); Redraw(); }))));
        }
        List<Control> more = [];
        if (taken.Programs.Exists(p => p.Settings != null && !There(p))) more.Add(Ui.Setting(Lang.Taking.SettingsToo, Lang.Taking.SettingsAbout, Ui.Switch(Lang.Taking.SettingsToo, settings, on => settings = on)));
        if (taken.Settings != null) more.Add(Ui.Setting(Lang.Taking.OwnToo, Lang.Taking.OwnAbout, Ui.Switch(Lang.Taking.OwnToo, own, on => own = on)));
        return Ui.Column(16, Ui.Column(4, Ui.Heading(Path.GetFileName(file!)), Ui.Quiet(Lang.Taking.Made(Ui.When(taken.Date), taken.Programs.Count))), Ui.Note(Ui.Text(Lang.Taking.Only)),
            rows.Count == 0 ? Ui.Quiet(Lang.Taking.Nothing) : Ui.Rows(rows), more.Count == 0 ? null : Ui.Rows(more), Problems(left));
    }

    static Border? Problems(List<string> all) => all.Count == 0 ? null : Ui.Note([Ui.Heading(Lang.Taking.LeftOut), .. all.Select(p => Ui.Text(p))]);

    public override Control? Foot()
    {
        if (taken == null || done != null) return null;
        Button go = Ui.Button(Lang.Taking.BringThese, Go, "main");
        go.IsEnabled = !working && looked && (wanted.Count > 0 || taken.Settings != null);
        return Ui.Sides(Ui.Quiet(looked ? Lang.Taking.Building : Lang.Taking.LookingAt), go);
    }

    async void Go()
    {
        if (working) return;
        working = true;
        Redraw();
        Brought? got = null;
        await Shell.Try(() => got = Taking.Bring(Library, file!, taken!, wanted, settings, own && taken!.Settings != null));
        (working, done) = (false, got);
        Shell.Paint();
        InBackground.Sync(Library);
        Redraw();
    }

    StackPanel After(Brought brought) => Ui.Column(16, Ui.Heading(Lang.Taking.Brought(brought.Added.Count)), Problems(brought.Problems), brought.Added.Count < 2 ? null : Ui.Text(Lang.Taking.Building),
        Ui.Flow(brought.Added.Count == 0 ? null : Ui.Button(brought.Added.Count == 1 ? Lang.Common.BuildIt : Lang.Taking.BuildAll, () => { foreach (Entry entry in brought.Added) Shell.Work.Start(entry); if (Shell.Full) Shell.Go(Tab.Building); else Shell.Home(); }, "main"),
            Ui.Button(brought.Added.Count == 0 ? Lang.Taking.Library : brought.Added.Count == 1 ? Lang.Taking.LaterOne : Lang.Taking.Later, Shell.Home)));
}
