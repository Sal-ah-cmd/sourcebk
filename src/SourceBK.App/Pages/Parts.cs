using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>How a program is built: the parts to include, and every step.</summary>
sealed class BuildPart(string id) : Page
{
    List<(MakersRelease Release, MakersFile File)>? offers; // What its makers publish, once that's known.
    bool installer;
    bool? want; // The other way of getting it, before the user says to do so.
    string? like;

    public override async void Opened()
    {
        if (Shell.Still && offers != null || Library.Find(id, true) is not { } entry || !Makers.Asks(entry.Recipe.Source)) return;
        try
        {
            (offers, installer) = await Task.Run(() => (Library.Offers(entry.Recipe, entry.Choices with { Betas = true }), Library.OnlyInstaller(entry.Recipe, default)));
            Redraw();
        }
        catch (Problem) { } // Its site can't be asked right now. Then it stays the way it is.
    }

    /// <summary>Between an own build and the makers' download, for a program that has both.</summary>
    Control? Whose(Entry entry)
    {
        bool now = entry.Choices.Makers;
        if (!now && offers is not { Count: > 0 }) return !installer ? null : Ui.Quiet(Lang.Makers.OnlyInstaller);
        bool to = want ?? now, builds = entry.Recipe.For(Library.System) != null;
        List<Control> rows = [Ui.Setting(Lang.Makers.How, to ? Lang.Makers.TakeAbout : Lang.Makers.BuildAbout, !builds ? Ui.Quiet(Lang.Makers.Take) : Ui.Choice([(Lang.Makers.Build, false), (Lang.Makers.Take, true)], to, picked => { want = picked; Redraw(); }))];
        string? chosen = like ?? entry.Choices.Like;
        if (to && offers is [var newest, ..] && Library.Choice(entry.Recipe, newest.Release) is { Count: > 0 } files)
        {
            string shown = files.Exists(f => Makers.Like(f.Name) == chosen) ? chosen! : Makers.Like(files[0].Name);
            rows.Add(Ui.Setting(Lang.Makers.File, Lang.Makers.FileAbout, Ui.Dropdown(files.Select(f => (f.Name, Makers.Like(f.Name))).ToList(), shown, picked => { if (picked != shown) { like = picked; Redraw(); } })));
        }
        bool other = to != now || like != null && like != entry.Choices.Like;
        Button go = Ui.Button(to ? Lang.Makers.Download : Lang.Makers.SwitchBack, async () =>
        {
            Entry? changed = null;
            if (!await Shell.Try(() => changed = Library.Take(entry, to, to ? like ?? entry.Choices.Like : null))) return;
            (want, like) = (null, null);
            Done();
            Shell.Work.Start(changed!);
        }, "main");
        go.IsEnabled = !Shell.Work.Busy;
        return Ui.Column(16, Ui.Rows(rows), !other ? null : Ui.Note(entry.Installed == null ? null : Ui.Text(Lang.Makers.Changed), Ui.Flow(go, Ui.Button(Lang.Common.Cancel, () => { (want, like) = (null, null); Redraw(); }))));
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        Control? whose = Whose(entry);
        if (want ?? entry.Choices.Makers) return Ui.Column(16, whose, entry.Choices.Makers && Rows.Again(entry, () => { Done(); Shell.Work.Start(entry, entry.Installed!.Version, true); }) is { } once ? Ui.Rows([once]) : null);
        List<Control> rows = [.. Rows.Options(Library, entry)];
        if (!entry.Choices.Makers && Rows.Again(entry, () => { Done(); Shell.Work.Start(entry, entry.Installed!.Version, true); }) is { } again) rows.Add(again);
        StepsPage steps = new(entry.Recipe) { Shell = Shell, Host = this };
        return Ui.Column(16, whose, rows.Count > 0 ? Ui.Rows(rows) : null, Changes(entry), Sites(entry), steps.Body());
    }

    /// <summary>Which sites the build gets to while it downloads packages, and the ones it wanted to get to.</summary>
    Control? Sites(Entry entry)
    {
        if (entry.Recipe.For(Library.System) is not { } build || !build.Online) return null;
        Control Line(string site, string about, string says, bool on)
        {
            Button button = Ui.Button(says, async () => { if (await Shell.Try(() => Library.Allow(entry, site, on))) { Redraw(); Shell.Say(on ? Lang.Sites.Allowed(entry.Recipe.Name, site) : Lang.Sites.Forbidden(entry.Recipe.Name, site), true); } });
            AutomationProperties.SetName(button, $"{says}, {site}");
            return Ui.Sides(Ui.Column(2, Ui.Text(site, bold: true), Ui.Quiet(about, "Small")), button);
        }
        List<Control> rows = [.. entry.Choices.Sites.Select(s => Line(s, Lang.Sites.Yours, Lang.Sites.Forbid, false)), .. Library.Refused(entry).Select(s => Line(s, Lang.Sites.Refused, Lang.Sites.Allow, true))];
        return Ui.Column(8, Ui.Heading(Lang.Sites.Title), Ui.Quiet(Lang.Sites.About(Toolbox.Sites(build, entry.Choices with { Sites = [] }, Packages.Allowed(entry, build)))), rows.Count == 0 ? null : Ui.Rows(rows));
    }

    /// <summary>The user's own changes to the code, and whether they're in the program yet.</summary>
    StackPanel Changes(Entry entry)
    {
        if (Address.Folder(entry.Recipe.Source)) return Ui.Column(8, Ui.Heading(Lang.Edits.Title), Ui.Quiet(Lang.Edits.OwnFolder(Address.Place(entry.Recipe.Source))));
        List<Edit> all = Edits.All(entry.Folder);
        bool waits = Library.Outdated(entry);
        Control Line(Edit one)
        {
            Button open = Ui.Button(Lang.Edits.Open, () => Editor.Open(Shell, one.File)), show = Ui.Button(Lang.Edits.Folder, () => Shell.Show(Path.GetDirectoryName(one.File)!), "link"), undo = Ui.Button(Lang.Edits.Undo, async () =>
            {
                if (await Shell.Try(() => Library.Unedit(entry, one.Path))) { Redraw(); Shell.Say(Lang.Edits.Undone(one.Path), true); }
            });
            foreach (Button button in new[] { open, show, undo }) AutomationProperties.SetName(button, $"{button.Content}, {one.Path}");
            return Ui.Sides(Ui.Column(2, Ui.Text(one.Path, bold: true), Ui.Quiet(one.Same ? Lang.Edits.Same : waits || entry.Installed == null ? Lang.Edits.Waits : Lang.Edits.In, "Small")), Ui.Row(8, show, Edits.Readable(one.File) ? open : null, undo));
        }
        Button pick = Ui.Button(Lang.Edits.Pick, () => Shell.Open(new FindFilePage(id, true)));
        pick.IsEnabled = !Shell.Work.Busy;
        return Ui.Column(8, Ui.Heading(Lang.Edits.Title), Ui.Quiet(Lang.Edits.About), all.Count == 0 ? null : Ui.Rows(all.Select(Line)),
            Ui.Flow(!waits ? null : Ui.Button(Edits.Print(entry.Folder) == null ? Lang.Edits.BuildWithout : Lang.Edits.Build, () => { Done(); Shell.Work.Start(entry, entry.Installed!.Version); }, "main"), pick));
    }
}

/// <summary>What the user makes of a program: its icon.</summary>
sealed class CustomizePart : Page
{
    readonly string id;
    readonly TextBox category = new() { PlaceholderText = Lang.Sorting.Own, Width = 200, MaxLength = 40 }, tag = new() { PlaceholderText = Lang.Sorting.NewTag, Width = 200, MaxLength = 40 };
    bool working;

    public CustomizePart(string id)
    {
        this.id = id;
        foreach ((TextBox box, string name, Action add) in new (TextBox, string, Action)[] { (category, Lang.Sorting.Own, AddCategory), (tag, Lang.Sorting.NewTag, AddTag) })
        {
            AutomationProperties.SetName(box, name);
            box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; add(); } };
        }
    }

    /// <summary>Someone may be typing.</summary>
    public override void Changed()
    {
        TextBox? typing = category.IsFocused ? category : tag.IsFocused ? tag : null;
        int caret = typing?.CaretIndex ?? 0;
        Redraw();
        if (typing != null) Shell.Focus(typing, caret);
    }

    void AddCategory() => Put(category, entry => Library.Sort(entry, [.. entry.Category, category.Text ?? ""]));
    void AddTag() => Put(tag, entry => Library.Tag(entry, [.. entry.Tags, tag.Text ?? ""]));

    void Put(TextBox box, Action<Entry> add)
    {
        if (string.IsNullOrWhiteSpace(box.Text) || Library.Find(id, true) is not { } entry) return;
        if (Categories.Tidy(box.Text, []) == null) { Shell.Say(Lang.Shelf.BadName); return; }
        add(entry);
        box.Text = "";
        Redraw();
        Shell.Focus(box, 0);
    }

    /// <summary>What it's for, as buttons that are on or off, and finer words that can be anything.</summary>
    StackPanel Sorting(Entry entry)
    {
        foreach (TextBox box in new[] { category, tag }) (box.Parent as Panel)?.Children.Remove(box);
        List<string> on = entry.Category, tags = entry.Tags;
        List<CategoryLook> looks = Library.Settings.Categories;
        Button Chip(string name)
        {
            bool now = on.Contains(name, StringComparer.OrdinalIgnoreCase);
            Button chip = Ui.Button(name, () => { Library.Sort(entry, now ? on.Where(c => !c.Equals(name, StringComparison.OrdinalIgnoreCase)) : [.. on, name]); Redraw(); }, "chip");
            chip.Classes.Set("here", now);
            if (CategoriesPage.Mark(looks, name, 10) is { } mark)
            {
                chip.Content = Ui.Row(8, mark, new TextBlock { Text = name });
                AutomationProperties.SetName(chip, name);
            }
            AutomationProperties.SetItemStatus(chip, now ? Lang.Sorting.Picked : "");
            return chip;
        }
        Button Group(Collection one)
        {
            bool now = one.Programs.Contains(entry.Id);
            Button chip = Ui.Button(one.Name, async () => { await Shell.Try(() => Library.Collect(one.Name, entry, !now)); Redraw(); }, "chip");
            chip.Classes.Set("here", now);
            AutomationProperties.SetItemStatus(chip, now ? Lang.Sorting.Picked : "");
            return chip;
        }
        Button Word(string name)
        {
            Button word = Ui.Button($"{name}  ×", () => { Library.Tag(entry, tags.Where(t => t != name)); Redraw(); }, "chip");
            AutomationProperties.SetName(word, Lang.Sorting.Remove(name));
            return word;
        }
        bool own = entry.Choices.Category != null || entry.Choices.Tags != null;
        return Ui.Column(8, Ui.Heading(Lang.Sorting.Categories), Ui.Quiet(Lang.Sorting.About), Ui.Flow([.. Library.AllCategories().Where(c => on.Contains(c, StringComparer.OrdinalIgnoreCase) || !Categories.Hidden(looks, c)).Select(Chip)]), Ui.Row(8, category, Ui.Button(Lang.Sorting.Add, AddCategory)), Ui.Flow(Ui.Button(Lang.Sorting.Change, () => Shell.Open(new CategoriesPage()), "link")),
            Ui.Heading(Lang.Collections.Title), Ui.Quiet(Lang.Collections.About), Ui.Flow([.. Library.Settings.Collections.Where(c => c.When == null).Select(Group), Ui.Button(Lang.Collections.New, () => Shell.Open(new CollectionPage(null, entry.Id)), "link")]),
            Ui.Heading(Lang.Sorting.Tags), tags.Count == 0 ? null : Ui.Flow([.. tags.Select(Word)]), Ui.Row(8, tag, Ui.Button(Lang.Sorting.AddTag, AddTag)),
            !own ? null : Ui.Flow(Ui.Button(Lang.Sorting.Usual, () => { Library.Tag(Library.Sort(entry, null), null); Redraw(); })));
    }

    public override Control Body()
    {
        if (Library.Find(id) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        bool own = Own.Icon(entry) != null;
        static StackPanel Shown(Control picture, string name, bool used)
        {
            picture.HorizontalAlignment = HorizontalAlignment.Center;
            picture.Opacity = used ? 1 : 0.45;
            TextBlock text = Ui.Text(name, used ? "Text" : "Quiet", "Small", used);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            return Ui.Column(8, picture, text);
        }
        Control? yours = Images.Yours(entry, 72);
        Button pick = Ui.Button(Lang.Own.Pick, Pick), back = own ? Ui.Button(Lang.Own.UseOriginal, () => Wear(e => Library.Wear(e, c => c with { Icon = null }))) : Ui.Button(Lang.Own.UseYours, () => Wear(e => Library.Wear(e, c => c with { Icon = Own.Spare(e) })));
        pick.IsEnabled = back.IsEnabled = !working;
        Border drop = Ui.Card(Ui.Column(8, Ui.Text(Lang.Own.Drop, bold: true), Ui.Quiet(Lang.Own.DropAbout), Ui.Flow(pick, own || yours != null ? back : null)), "Panel");
        Grid icons = Ui.Beside(Ui.Row(16, yours == null ? null : Shown(yours, Lang.Own.Yours, own), Shown(Images.Original(entry, 72), Lang.Own.Original, !own)), drop);
        Changed worn = Own.Of(entry.Folder.App);
        // The program file is changed right away, unless it's in use. It's said if that isn't done yet, or can't be.
        string? note = !own ? null : entry.Installed == null ? Lang.Own.NotBuilt : !Own.Fits(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices) ? Lang.Own.Later : worn.Why != null && entry.Choices.IconInside != false ? Lang.Own.OnlyOutside(Lang.Own.Why(worn.Why)) : null;
        return Ui.Column(16, Ui.Heading(Lang.Own.Icon), icons, note == null ? null : Ui.Note(Ui.Text(note)),
            !own ? null : Ui.Rows([Ui.Setting(Lang.Own.Inside, Lang.Own.InsideAbout, Ui.Switch(Lang.Own.Inside, entry.Choices.IconInside != false, on => Wear(e => Library.Wear(e, c => c with { IconInside = on ? null : false }))))]),
            Ui.Quiet(Lang.Own.Kept), Theirs(entry), Ui.Rows([Ui.Setting(Lang.Kind.Title, Lang.Kind.About, Ui.Dropdown([.. Kinds.All.Concat(entry.Kind == Kinds.Opened ? [Kinds.Opened] : []).Select(k => (Lang.Kind.One(k), k))], entry.Kind, Be))]), Sorting(entry));
    }

    /// <summary>The program's files that the user has put their own in place of.</summary>
    StackPanel Theirs(Entry entry)
    {
        Swapped wanted = Swaps.Wanted(entry.Folder), has = Swaps.In(entry.Folder.App);
        Control Line(string path)
        {
            Button back = Ui.Button(Lang.Swaps.Original, async () => { if (await Shell.Try(() => Library.Unreplace(entry, path))) { Redraw(); Shell.Say(Lang.Swaps.Back(path), true); } });
            AutomationProperties.SetName(back, $"{Lang.Swaps.Original}, {path}");
            string about = has.Files.GetValueOrDefault(path) == wanted.Files[path] ? Lang.Swaps.Yours : has.Missing.Contains(path) ? Lang.Swaps.Missing : Lang.Swaps.Later;
            return Ui.Sides(Ui.Column(2, Ui.Text(path, bold: true), Ui.Quiet(about, "Small")), back);
        }
        Button pick = Ui.Button(Lang.Swaps.Pick, () => Shell.Open(new FindFilePage(id, false)));
        pick.IsEnabled = entry.Installed != null;
        return Ui.Column(8, Ui.Heading(Lang.Swaps.Title), Ui.Quiet(entry.Installed == null ? Lang.Swaps.NotThere : Lang.Swaps.About), wanted.Files.Count == 0 ? null : Ui.Rows(wanted.Files.Keys.Select(Line)), Ui.Flow(pick));
    }

    async void Be(string kind)
    {
        if (Library.Find(id, true) is not { } entry || entry.Kind == kind) return;
        await Shell.Try(() => Library.Be(entry, kind));
        Redraw();
    }

    async void Wear(Func<Entry, Entry> change)
    {
        if (working || Library.Find(id) is not { } entry) return;
        working = true;
        Redraw();
        await Shell.Try(() => change(entry));
        working = false;
        Redraw();
    }

    async void Pick()
    {
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Own.PickTitle, FileTypeFilter = [new(Lang.Own.Pictures) { Patterns = [.. Images.Kinds.Select(k => $"*{k}")] }] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } file) Drop(file);
    }

    /// <summary>A picture that was dropped or picked. Anything else is left to the window, which may know what to do with it.</summary>
    public override bool Drop(string file)
    {
        if (!Images.Fits(file)) return false;
        Wear(entry => Library.Wear(entry, Images.Icon(file)));
        return true;
    }
}

/// <summary>How a program is started, from where, and what opens with it.</summary>
sealed class LaunchPart : Page
{
    readonly string id;
    readonly TextBox options = new() { MinWidth = 240 };
    CancellationTokenSource typing = new();
    string? saved;

    public LaunchPart(string id)
    {
        this.id = id;
        AutomationProperties.SetName(options, Lang.Tabs.Options);
        options.TextChanged += (_, _) => Typed();
    }

    /// <summary>Saved a moment after the last letter, so that every shortcut isn't written again for each of them.</summary>
    async void Typed()
    {
        string? said = options.Text?.Trim() is { Length: > 0 and < 1000 } text && !text.Any(char.IsControl) ? text : null;
        if (said == saved) return;
        typing.Cancel();
        CancellationToken stop = (typing = new()).Token;
        try { await Task.Delay(600, stop); } catch (TaskCanceledException) { return; }
        saved = said;
        Change(c => c with { Arguments = said });
    }

    async void Change(Func<Choices, Choices> change, bool redraw = false)
    {
        if (Library.Find(id) is not { } entry) return;
        await Shell.Try(() => Library.Launch(entry, change));
        if (redraw) Redraw();
    }

    public override void Opened()
    {
        saved = Library.Find(id, true)?.Choices.Arguments;
        options.Text = saved ?? "";
    }

    /// <summary>Nothing on here changes by itself, and someone may be typing.</summary>
    public override void Changed() { }

    IReadOnlyList<OpenDrive>? drives; // Those that Windows can't lock.

    async void Lock(Func<Entry, Entry> change, string? say = null)
    {
        if (Library.Find(id) is not { } entry || !await Shell.Try(() => change(entry))) { Redraw(); return; }
        if (say != null) Shell.Say(say, true);
        if (drives == null) try { drives = await Task.Run(OpenDrives.Now); } catch (Problem) { }
        Redraw();
    }

    async void Let()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Locked.PickTitle });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } chosen) Lock(entry => Library.Let(entry, chosen, true));
    }

    /// <summary>Whether the program only gets to what the user has picked, and what that is.</summary>
    StackPanel Locks(Entry entry)
    {
        Locked? now = entry.Choices.Locked;
        string name = entry.Recipe.Name;
        List<Control> rows = [Ui.Setting(Lang.Locked.Lock, now != null ? Lang.Locked.LockAbout : Lang.Locked.Open, Ui.Switch(Lang.Locked.Lock, now != null, on => Lock(e => Library.Lock(e, on ? new() : null), Lang.Locked.Now(name, on))))];
        if (now != null)
        {
            rows.Add(Ui.Setting(Lang.Locked.Internet, now.Internet ? Lang.Locked.InternetOn : Lang.Locked.InternetOff, Ui.Switch(Lang.Locked.Internet, now.Internet, on => Lock(e => Library.Lock(e, e.Choices.Locked! with { Internet = on })))));
            foreach (string folder in now.Folders)
            {
                Button away = Ui.Button(Lang.Locked.Remove, () => Lock(e => Library.Let(e, folder, false)));
                rows.Add(Ui.Setting(folder, Directory.Exists(folder) ? Lang.Locked.FolderAbout : Lang.Locked.FolderGone, away));
                AutomationProperties.SetName(away, $"{Lang.Locked.Remove}, {folder}"); // Not only the folder's name.
            }
        }
        if (now == null && entry.Installed?.Trial == Trial.Never) rows[0].IsEnabled = false;
        string home = Locking.Home(entry.Folder);
        if (Directory.Exists(home)) rows.Add(Ui.Setting(Lang.Locked.Own, Lang.Locked.OwnAbout, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(home))));
        string? tried = entry.Installed?.Trial;
        return Ui.Column(8, Ui.Heading(Lang.Locked.Title), Ui.Rows(rows), now == null ? null : Ui.Flow(Ui.Button(Lang.Locked.Add, Let)),
            Ui.Quiet(tried == Trial.Never ? Lang.Locked.CantStart(name) : tried == Trial.Good ? Lang.Locked.Good : tried != null ? Lang.Locked.Bad : Lang.Locked.Unknown),
            now == null ? null : Ui.Quiet($"{Lang.Locked.Still} {Lang.Locked.Settings}"),
            now != null && drives is { Count: > 0 } open ? Ui.Note(Ui.Text(Lang.Locked.Drives(OpenDrive.Names(open)))) : null);
    }

    /// <summary>What can be typed for a command line tool, and where it's typed.</summary>
    StackPanel Terminal(Entry entry)
    {
        List<(string Name, string? Before)> commands = Library.Commands(entry);
        Control Line(string name, string? before)
        {
            StackPanel about = Ui.Column(2, Ui.Text(name, bold: true), before == null ? null : Ui.Text(Lang.Kind.Before(name, before), "Problem", "Small"));
            string not = $"{Trace.Command} {name}";
            return entry.Choices.Install != null ? about : Ui.Sides(about, Ui.Switch(name, !Library.Not(entry, Trace.Command, name), on => Change(c => c with { Not = on ? [.. c.Not.Where(n => n != not)] : [.. c.Not, not] })));
        }
        return Ui.Column(16, Ui.Heading(Lang.Kind.Commands), Ui.Quiet(entry.Choices.Install == null ? Lang.Kind.InTerminals : Lang.Kind.OnlyHere),
            Ui.Rows(commands.Count == 0 ? [Ui.Text(entry.Installed == null ? Lang.Program.NotBuilt(entry.Recipe.Name) : Lang.Kind.NoCommands)] : commands.Select(c => Line(c.Name, c.Before))),
            Ui.Rows([Ui.Setting(Lang.Tabs.StartIn, Library.StartIn(entry), Ui.Row(8, entry.Choices.StartIn == null ? null : Ui.Button(Lang.Tabs.Documents, () => Change(c => c with { StartIn = null }, true)), Ui.Button(Lang.Tabs.ChooseFolder, Pick)))]));
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        if (entry.Kind == Kinds.Files) return Ui.Note(Ui.Text(Lang.Kind.NothingToStart), Ui.Flow(Ui.Button(Lang.Kind.OpenFolder, () => Rows.Open(Shell, entry))));
        if (Opening.Needed(entry.Exe)) return OpenWithPart.Body(Redraw, Shell, entry, entry.Exe!);
        if (entry.Kind == Kinds.Command) return Terminal(entry);
        (options.Parent as Panel)?.Children.Remove(options);
        Choices now = entry.Choices;
        Grid text = Ui.Setting(Lang.Tabs.Options, Lang.Tabs.OptionsAbout, options);
        Grid folder = Ui.Setting(Lang.Tabs.StartIn, Library.StartIn(entry), Ui.Row(8, now.StartIn == null ? null : Ui.Button(Lang.Tabs.Documents, () => Change(c => c with { StartIn = null }, true)), Ui.Button(Lang.Tabs.ChooseFolder, Pick)));
        List<Control> types = [.. entry.Recipe.Opens.Select(type =>
        {
            bool on = !now.NotOpens.Contains(type);
            string about = !on ? Lang.Tabs.OpensNot : !OperatingSystem.IsWindows() || entry.Installed == null || ProgramDestination.Opens(entry, type) ? Lang.Tabs.Opens : Lang.Tabs.OpensOther;
            return (Control)Ui.Setting(type, about, Ui.Switch(type, on, value => Change(c => c with { NotOpens = value ? [.. c.NotOpens.Where(t => t != type)] : [.. c.NotOpens, type] }, true)));
        })];
        return Ui.Column(16, Ui.Rows([text, folder]), Locks(entry),
            Ui.Heading(Lang.Tabs.Shortcuts), now.Install != null ? Ui.Quiet(Lang.Tabs.NoShortcuts) : Ui.Rows([
                Ui.Setting(Lang.Tabs.Menu, Lang.Tabs.MenuAbout, Ui.Switch(Lang.Tabs.Menu, now.Menu != false, on => Change(c => c with { Menu = on ? null : false }))),
                Ui.Setting(Lang.Tabs.Desktop, Lang.Tabs.DesktopAbout, Ui.Switch(Lang.Tabs.Desktop, now.Desktop ?? Library.Settings.DesktopShortcuts, on => Change(c => c with { Desktop = on })))]),
            now.Install != null ? null : Ui.Heading(Lang.Tabs.Types), now.Install != null ? null : types.Count > 0 ? Ui.Rows(types) : Ui.Quiet(Lang.Tabs.TypesNone));
    }

    async void Pick()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Tabs.StartIn });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } chosen) Change(c => c with { StartIn = chosen }, true);
    }
}

/// <summary>Where a program's files are, whether they're whole, and getting rid of them.</summary>
sealed class FilesPart(string id) : Page
{
    long? build;
    DateTimeOffset? last;
    bool checking;
    string? result;
    bool damaged, working;

    async void Install(Entry entry, string? how)
    {
        if (working || entry.Choices.Install == how) return;
        working = true;
        Redraw();
        if (await Shell.Try(() => Library.Install(entry, how)) && how == null && entry.Choices.Own != null && Library.Find(id, true)?.Choices.Own == null) Shell.Say(Lang.Installing.BackToNormal, true);
        working = false;
        Redraw();
    }

    async void Zip(Entry entry)
    {
        working = true;
        Redraw();
        string? file = null;
        bool done = await Shell.Try(() => file = Library.Pack(entry));
        working = false;
        Redraw();
        if (!done) return;
        Shell.Say(Lang.Installing.PackedAt(file!), true);
        if (!Shell.Still) Shell.Show(Path.GetDirectoryName(file)!);
    }

    public override void Opened() => Measure();
    public override void Changed() => Measure();

    async void Measure()
    {
        if (Library.Find(id, true) is not { } entry) return;
        (build, last) = await Task.Run(() => (Library.Building(entry.Folder), Backups.List(entry.Folder).FirstOrDefault().About?.Date));
        Redraw();
    }

    async void Check()
    {
        if (checking || Library.Find(id) is not { } entry) return;
        checking = true;
        result = null;
        Redraw();
        await Shell.Try(() =>
        {
            (List<string> changed, List<string> missing, int own, int same) = Library.Inspect(entry);
            damaged = changed.Count + missing.Count > 0;
            List<string> names = [.. changed, .. missing];
            result = damaged ? Lang.Tabs.Damaged(changed.Count, missing.Count, string.Join(", ", names.Take(5)) + (names.Count > 5 ? ", ..." : "")) : Lang.Tabs.Whole(same, own);
        });
        checking = false;
        Redraw();
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        List<Control> rows = [Ui.Setting(Lang.Tabs.Folder, entry.Folder.App, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(entry.Installed == null ? entry.Folder.Root : entry.Folder.App)))];
        Button clear = Ui.Button(Lang.Preferences.ClearFiles, async () => { if (await Shell.Try(() => Library.ClearBuilds([entry]))) Measure(); });
        clear.IsEnabled = !Shell.Work.Busy && build > 0;
        rows.Add(Ui.Setting(Lang.Tabs.Clear, build == null ? Lang.Preferences.Measuring : $"{Ui.Size(build.Value)}. {Lang.Tabs.ClearAbout}", clear));
        if (entry.Installed != null)
        {
            Choices now = entry.Choices;
            string how = Lang.Installing.About(now.Install) + (now.Install != Installs.Portable ? "" : now.Own == null ? $" {Lang.Installing.SharedFolder}" : $" {Lang.Installing.OwnFolder} {Lang.Installing.StartWith(Carry.Script(entry.Recipe.Name))}");
            Control pick = Ui.Choice<string?>([(Lang.Installing.Normal, null), (Lang.Installing.Portable, Installs.Portable)], now.Install, to => Install(entry, to));
            pick.IsEnabled = !working && !Shell.Work.Busy;
            rows.Add(Ui.Setting(Lang.Installing.How, how, pick));
            Button zip = Ui.Button(Lang.Installing.SaveZip, () => Zip(entry));
            zip.IsEnabled = !working && !Shell.Work.Busy;
            rows.Add(Ui.Setting(Lang.Installing.Zip, Lang.Installing.SaveZipAbout(entry.Recipe.License), zip));
            Button check = Ui.Button(Lang.Tabs.CheckNow, Check);
            check.IsEnabled = !checking;
            rows.Add(Ui.Setting(Lang.Tabs.Check, checking ? Lang.Tabs.Checking : Lang.Tabs.CheckAbout, check));
            rows.Add(BackupsPage.Row(Shell, id, last));
        }
        return Ui.Column(16, Ui.Rows(rows),
            result == null ? null : Ui.Note(Ui.Text(result, damaged ? "Problem" : "Good"), !damaged ? null : Ui.Text(Lang.Tabs.Repair), !damaged ? null : Ui.Flow(Ui.Button(entry.Choices.Makers ? Lang.Makers.Again : Lang.Preferences.BuildAgain, () => { result = null; Done(); Shell.Work.Start(entry, entry.Installed!.Version, true); }))),
            Ui.Rows([Rows.Uninstall(Shell, entry)]));
    }
}

/// <summary>What the last builds said. While one is running, it's read along.</summary>
sealed class LogPart(string id) : Page
{
    const int Lines = 400;
    SelectableTextBlock text = new();
    string end = "";
    long length = -1;
    DateTime looked;

    string? File(string which) => Library.Find(id, true)?.Folder.Log + which is var file && System.IO.File.Exists(file) ? file : null;

    /// <summary>The last lines of a file that a build may still be writing. A log can be many megabytes long.</summary>
    static string Tail(string file)
    {
        try
        {
            using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Position = Math.Max(0, stream.Length - (128 << 10));
            using StreamReader reader = new(stream);
            string[] lines = reader.ReadToEnd().TrimEnd().Split('\n');
            return string.Join('\n', lines.TakeLast(Lines).Select(l => l.TrimEnd('\r')));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ex.Message; }
    }

    public override Control Body()
    {
        if (File(end) == null) end = "";
        if (File(end) is not { } shown) return Ui.Note(Ui.Text(Lang.Tabs.Empty));
        length = new FileInfo(shown).Length;
        text = new()
        {
            Text = Tail(shown), TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace"),
            [!TextBlock.FontSizeProperty] = Look.Of("Small"), [!TextBlock.ForegroundProperty] = Look.Of("Text"),
        };
        List<(string, string)> which = [.. new[] { (Lang.Tabs.Last, ""), (Lang.Tabs.Second, ".old"), (Lang.Tabs.Third, ".older") }.Where(w => File(w.Item2) != null)];
        return Ui.Column(16, Ui.Ends(which.Count > 1 ? Ui.Choice(which, end, picked => { end = picked; Redraw(); }) : Ui.Quiet(Lang.Tabs.Cut(Lines), "Small"), Ui.Button(Lang.Tabs.WholeFile, () => Shell.Show(shown))),
            Ui.Card(text, "Panel"));
    }

    public override void Tick()
    {
        if (DateTime.Now - looked < TimeSpan.FromSeconds(1) || File(end) is not { } file) return;
        looked = DateTime.Now;
        long now = new FileInfo(file).Length;
        if (now == length) return;
        length = now;
        text.Text = Tail(file);
    }
}
