using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace SourceBK;

/// <summary>All programs: found, filtered, grouped and sorted the way the user likes.</summary>
sealed class LibraryPage : Page
{
    readonly TextBox search = new() { PlaceholderText = Lang.Shelf.Search, Width = 220, VerticalAlignment = VerticalAlignment.Center };
    readonly Border shown = new();
    Dictionary<string, long> sizes = [];
    Filter filter = new();
    List<Shelved> all = [];
    bool measuring;

    public LibraryPage()
    {
        AutomationProperties.SetName(search, Lang.Shelf.Search);
        // Only the programs are drawn again while someone types, never the box itself.
        search.TextChanged += (_, _) => { filter = filter with { Search = search.Text ?? "" }; Fill(); };
    }

    public void Find()
    {
        Shell.Focus(search, 0);
        search.SelectAll();
    }

    public override void Opened()
    {
        if (Library.Settings.Sort == "size") Measure();
    }

    public override void Changed()
    {
        bool typing = search.IsFocused;
        int caret = search.CaretIndex;
        Redraw();
        if (Library.Settings.Sort == "size") Measure();
        if (typing) Shell.Focus(search, caret);
    }

    public override void Refresh()
    {
        Shell.Go(Tab.Updates);
        Shell.Refresh();
    }

    public override Control Body()
    {
        Settings now = Library.Settings;
        all = Shell.Shelved();
        Button add = Ui.Button(Lang.Add.Title, () => Shell.Open(new AddPage()), "main");
        (search.Parent as Panel)?.Children.Remove(search);
        (shown.Parent as Panel)?.Children.Remove(shown);
        if (all.Count == 0) return Ui.Column(16, Ui.Title(Lang.Pages.Library), Ui.Note(Ui.Heading(Lang.Shelf.Empty), Ui.Text(Lang.Shelf.EmptyAbout), Ui.Flow(add)));

        // What isn't there anymore can't be picked anymore.
        var kinds = Shelf.Kinds(all);
        var categories = Shelf.Categories(all);
        var tags = Shelf.Tags(all);
        List<Status> states = Shelf.States(all);
        static string? Still(string? picked, List<(string Name, int)> there) => there.Exists(t => t.Name == picked) ? picked : null;
        filter = filter with { Kind = Still(filter.Kind, kinds), Category = Still(filter.Category, categories), Tag = Still(filter.Tag, tags), Status = filter.Status is { } s && states.Contains(s) ? s : null };
        Fill();
        Control top = Ui.Ends(Ui.Title(Lang.Pages.Library), Ui.Row(8, all.Count > 1 ? search : null, add));
        if (all.Count == 1) return Ui.Column(16, top, shown);

        Control Pick<T>(string name, List<(string, T)> options, T picked, Action<T> pick) => Ui.Small(name, options, picked, value => { pick(value); Fill(); });
        void Keep(Func<Settings, Settings> change) => Library.Settings = change(Library.Settings);
        return Ui.Column(16, top,
            kinds.Count < 2 ? null : Ui.Flow([.. kinds.Select(k => ((string?)k.Name, Lang.Shelf.Kinds(k.Name), k.Count)).Prepend((null, Lang.Shelf.All, all.Count)).Select(k => Chip(k.Item1, $"{k.Item2} {k.Item3}"))]),
            Ui.Ends(
                Ui.Flow(
                    categories.Count == 0 ? null : Pick(Lang.Shelf.Category, [(Lang.Shelf.AnyCategory, null), .. categories.Select(c => (c.Name, (string?)c.Name))], filter.Category, c => filter = filter with { Category = c }),
                    tags.Count == 0 ? null : Pick(Lang.Shelf.Tag, [(Lang.Shelf.AnyTag, null), .. tags.Select(t => (t.Name, (string?)t.Name))], filter.Tag, t => filter = filter with { Tag = t }),
                    Pick(Lang.Shelf.Doing, [(Lang.Shelf.AnyStatus, null), .. states.Select(state => (Lang.Shelf.State(state), (Status?)state))], filter.Status, state => filter = filter with { Status = state })),
                Ui.Flow(
                    Pick(Lang.Shelf.Group, [(Lang.Shelf.NoGroups, "none"), (Lang.Shelf.ByCategory, "category"), (Lang.Shelf.ByKind, "kind"), (Lang.Shelf.ByStatus, "status")], now.Group, group => Keep(s => s with { Group = group })),
                    Pick(Lang.Shelf.Sort, [(Lang.Shelf.ByName, "name"), (Lang.Shelf.ByOpened, "opened"), (Lang.Shelf.BySize, "size")], now.Sort, sort => { Keep(s => s with { Sort = sort }); if (sort == "size") Measure(); }),
                    Pick(Lang.Shelf.View, [(Lang.Shelf.List, "list"), (Lang.Shelf.Compact, "compact"), (Lang.Shelf.Grid, "grid")], now.View, view => Keep(s => s with { View = view })))),
            shown);
    }

    Button Chip(string? kind, string text)
    {
        Button chip = Ui.Button(text, () => { filter = filter with { Kind = kind }; Redraw(); }, "chip");
        chip.Classes.Set("here", filter.Kind == kind);
        AutomationProperties.SetItemStatus(chip, Lang.Pages.Status(filter.Kind == kind, 0));
        return chip;
    }

    /// <summary>Puts the programs that fit on the page.</summary>
    void Fill()
    {
        Settings now = Library.Settings;
        var groups = Shelf.Arrange(now.Sort == "size" ? all.Select(s => s with { Bytes = sizes.GetValueOrDefault(s.Entry.Id) }) : all, filter, now.Group, now.Sort);
        if (groups.Count == 0)
        {
            shown.Child = Ui.Note(Ui.Text(Lang.Shelf.NoMatch), Ui.Flow(Ui.Button(Lang.Shelf.ShowAll, () => { filter = new(); search.Text = ""; Redraw(); })));
            return;
        }
        shown.Child = Ui.Column(16, [.. groups.Select(g =>
        {
            Control programs = now.View switch
            {
                "grid" => Ui.Flow([.. g.Programs.Select(Card)]),
                "compact" => Ui.Rows(g.Programs.Select(p => Row(p, 22, true))),
                _ => Ui.Rows(g.Programs.Select(p => Row(p, 40, false))),
            };
            return g.Title.Length == 0 ? programs : Ui.Column(8, Ui.Text(g.Title, "Quiet", bold: true), programs);
        })]);
    }

    /// <summary>The program's state. Sorted by size, that's what someone wants to see.</summary>
    (string Text, string Color) About(Shelved one) =>
        Library.Settings.Sort == "size" ? (sizes.TryGetValue(one.Entry.Id, out long bytes) ? Ui.Size(bytes) : Lang.Preferences.Measuring, "Quiet") : Say.State(one, Shell.Work.For(one.Entry.Id));

    Button Row(Shelved one, double tile, bool compact)
    {
        (string text, string color) = About(one);
        Entry entry = one.Entry;
        Control about = compact ? Ui.Sides(Ui.Text(entry.Recipe.Name, bold: true), Ui.Text(text, color, "Small")) : Ui.Column(2, Ui.Text(entry.Recipe.Name, bold: true), Ui.Text(text, color, "Small"));
        Button first = First(one);
        return Whole(entry, Ui.Sides(Ui.Beside(new Tile(entry.Recipe, tile), about), Ui.Row(8, first, More(one))), first, compact ? "tight" : "row");
    }

    Button Card(Shelved one)
    {
        (string text, string color) = About(one);
        TextBlock name = Ui.Text(one.Entry.Recipe.Name, bold: true), state = Ui.Text(text, color, "Small");
        name.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        name.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        Tile tile = new(one.Entry.Recipe, 56) { HorizontalAlignment = HorizontalAlignment.Left };
        Button more = More(one);
        more.VerticalAlignment = VerticalAlignment.Top;
        DockPanel inside = new() { LastChildFill = true };
        Button first = First(one);
        Control buttons = Ui.Row(8, first);
        DockPanel.SetDock(buttons, Dock.Bottom);
        inside.Children.Add(buttons);
        inside.Children.Add(Ui.Column(8, Ui.Sides(tile, more), Ui.Column(2, name, state)));
        return Whole(one.Entry, inside, first, "card");
    }

    /// <summary>
    /// A row or a card. Clicking it opens the program's page. The buttons on it do what they say, and only that. On the
    /// keyboard, Enter is the first of those buttons, and the space bar opens the page.
    /// </summary>
    Button Whole(Entry entry, Control inside, Button first, string kind)
    {
        Button whole = new() { Content = inside, Classes = { kind } };
        AutomationProperties.SetName(whole, entry.Recipe.Name);
        whole.Click += (_, e) => { if (e.Source == whole) Shell.Open(new ProgramPage(entry.Id)); };
        whole.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter || e.Source != whole) return;
            e.Handled = true;
            first.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        return whole;
    }

    /// <summary>The one thing someone most likely wants to do with it now.</summary>
    Button First(Shelved one)
    {
        Entry entry = one.Entry;
        return one.Status switch
        {
            Status.Building or Status.InLine => Ui.Button(Lang.Program.Stop, () => { if (Shell.Work.For(entry.Id) is { } job) Shell.Work.Drop(job); }),
            Status.NeedsYou or Status.DidntBuild => Ui.Button(Lang.Shelf.Fix, () => Shell.Open(new ProgramPage(entry.Id))),
            Status.NotBuilt => Ui.Button(Lang.Common.BuildIt, () => Shell.Work.Start(entry)),
            _ => Ui.Button(Lang.Programs.Open, () => Open(entry)),
        };
    }

    async void Open(Entry entry) => await Shell.Try(() => { if (entry.Waiting != null) Library.Swap(entry); Library.Open(Library.Find(entry.Id)!); });

    Button More(Shelved one)
    {
        Entry entry = one.Entry;
        List<(string, Action)?> items = [];
        if (entry.Installed != null && one.Status is not (Status.UpToDate or Status.NewerOut or Status.Pinned or Status.Ready)) items.Add((Lang.Programs.Open, () => Open(entry)));
        if (one.Status == Status.NewerOut) items.Add((Lang.Program.UpdateNow, () => Shell.Work.Start(entry)));
        items.Add((Lang.Program.Versions, () => Shell.Open(new VersionsPage(entry.Id))));
        items.Add((Lang.Common.Settings, () => Shell.Open(new SettingsPage(entry.Id))));
        if (Say.News(entry) is { } news) items.Add((Lang.Program.WhatsNew, () => Shell.Show(news)));
        if (entry.Installed != null) items.Add((Lang.Common.OpenFolder, () => Shell.Show(entry.Folder.App)));
        items.Add(null);
        items.Add((Lang.Common.Uninstall, () => Shell.Open(new SettingsPage(entry.Id, true))));
        return Ui.Menu(Lang.Shelf.More(entry.Recipe.Name), items);
    }

    /// <summary>Going through every folder takes a moment, so it's only done when someone sorts by size.</summary>
    async void Measure()
    {
        if (measuring) return;
        measuring = true;
        List<Entry> programs = [.. Shell.Programs];
        sizes = await Task.Run(() => programs.ToDictionary(e => e.Id, Library.Space));
        measuring = false;
        Fill();
    }
}
