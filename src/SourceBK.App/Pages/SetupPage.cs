using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>The first start: where everything goes, and what to build first. Nothing happens before the button at the end.</summary>
sealed class SetupPage : Page
{
    readonly HashSet<string> picked = [];
    readonly TextBlock room = Ui.Quiet("", "Small"), gets = Ui.Quiet("", "Small");
    readonly Button go = new() { Classes = { "main" } };
    readonly TextBox box = new() { MinWidth = 200 };
    List<Recipe> recipes = [];
    bool going;

    public SetupPage()
    {
        Avalonia.Automation.AutomationProperties.SetName(box, Lang.Setup.Folder);
        box.TextChanged += (_, _) => Look();
        go.Click += (_, _) => Go(false);
    }

    public override bool Alone => true;

    public override void Opened()
    {
        box.Text = Library.Home.Root;
        Look();
    }

    public override Control Body()
    {
        recipes = [.. RecipeBook.Bundled.All().Where(r => r.For(Library.System) != null)];
        foreach (Control kept in new Control[] { box, room, gets }) (kept.Parent as Panel)?.Children.Remove(kept);
        List<Control> rows = [];
        foreach (Recipe recipe in recipes)
            rows.Add(Ui.Sides(
                Ui.Beside(new Tile(recipe, 40), Ui.Column(2, Ui.Text(recipe.Name, bold: true), Ui.Quiet($"{recipe.Summary}. {recipe.License}", "Small"))),
                Ui.Row(16, Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(recipe)), "link"), Ui.Switch(recipe.Name, picked.Contains(recipe.Id), on => { if (on) picked.Add(recipe.Id); else picked.Remove(recipe.Id); Look(); }))));
        return Ui.Column(16, Ui.Column(4, Ui.Title(Lang.Setup.Title), Ui.Quiet(Lang.Setup.About)),
            Rows.AppControl(Shell),
            Ui.Column(8, Ui.Heading(Lang.Setup.Folder), Ui.Sides(box, Ui.Button(Lang.Add.Folder, Pick)), room),
            Ui.Rows([Ui.Setting(Lang.Taking.From, Lang.Taking.BringAbout, Ui.Button(Lang.Taking.Bring, () => Go(true)))]),
            Ui.Column(8, Ui.Heading(Lang.Setup.First), rows.Count > 0 ? Ui.Rows(rows) : Ui.Quiet(Lang.Setup.NoRecipes), gets));
    }

    public override Control Foot()
    {
        (go.Parent as Panel)?.Children.Remove(go);
        return Ui.Sides(Ui.Quiet(Lang.Setup.Nothing), go);
    }

    /// <summary>Says what would happen with what's picked now.</summary>
    void Look()
    {
        string? trouble = null, folder = null;
        try { folder = Same() ? Library.Home.Root : Place.Check(box.Text ?? "", Place.Usual); }
        catch (Problem ex) { trouble = ex.Message; }
        room.Text = trouble ?? Lang.Setup.Room(Ui.Size(Place.Free(folder!)), folder == (box.Text ?? "").Trim() ? null : folder);
        room[!TextBlock.ForegroundProperty] = SourceBK.Look.Of(trouble == null ? "Quiet" : "Problem");
        List<Recipe> chosen = [.. recipes.Where(r => picked.Contains(r.Id))];
        (string once, (string Name, string Size)? big) = Say.Needs(Library, chosen);
        gets.Text = string.Join(' ', new[] { once.Length > 0 ? Lang.Setup.Gets(once) : null, big is { } b ? Lang.Setup.Asks(b.Name, b.Size) : null }.OfType<string>());
        gets.IsVisible = gets.Text.Length > 0;
        go.Content = chosen.Count switch { 0 => Lang.Setup.Empty, 1 => Lang.Setup.BuildOne(chosen[0].Name), int many => Lang.Setup.BuildSome(many) };
        go.IsEnabled = trouble == null && !going;
    }

    bool Same() => Files.Names.Equals(Path.TrimEndingDirectorySeparator((box.Text ?? "").Trim()), Library.Home.Root);

    async void Pick()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Setup.PickFolder });
        if (folders.Count > 0) box.Text = folders[0].TryGetLocalPath();
    }

    async void Go(bool bring)
    {
        if (going || !go.IsEnabled) return;
        going = true;
        go.IsEnabled = false;
        string wanted = box.Text ?? "", root = "";
        List<Recipe> chosen = [.. recipes.Where(r => picked.Contains(r.Id) && !bring)];
        if (!Same())
        {
            if (!await Shell.Try(() => root = Place.Choose(wanted, Place.Usual))) { going = false; Look(); return; }
            Settings settings = Library.Settings;
            Shell.Use(new Home(root));
            Library.Settings = settings;
        }
        List<Entry> added = [];
        bool good = await Shell.Try(() =>
        {
            Library.Settings = Library.Settings; // From now on, this isn't the first start anymore.
            foreach (Recipe recipe in chosen) added.Add(Library.Add(recipe));
        });
        going = false;
        if (!good) { Look(); return; }
        InBackground.Sync(Library);
        if (bring) { Shell.Home(); Shell.Open(new BringPage()); return; }
        foreach (Entry entry in added) Shell.Work.Start(entry);
        if (added.Count == 0) Shell.Home(); else if (Shell.Full) Shell.Go(Tab.Building); else Shell.Program(added[0].Id);
    }
}

/// <summary>The folder with the library isn't there, for example because its drive isn't connected.</summary>
sealed class LostPage(string folder) : Page
{
    bool sure;

    public override bool Alone => true;

    public override Control Body() => Ui.Column(16, Ui.Title(Lang.Setup.Lost), Ui.Text(Lang.Place.Gone(folder)), Ui.Quiet(Lang.Setup.LostAbout),
        Ui.Flow(Ui.Button(Lang.Program.TryAgain, Again, "main"), sure ? null : Ui.Button(Lang.Setup.StartOver, () => { sure = true; Redraw(); })),
        !sure ? null : Ui.Note(Ui.Text(Lang.Setup.StartOverAbout), Ui.Flow(Ui.Button(Lang.Common.Cancel, () => { sure = false; Redraw(); }), Ui.Button(Lang.Setup.StartOver, Over))));

    void Again()
    {
        try { Shell.Use(new Home()); }
        catch (Elsewhere) { Shell.Say(Lang.Setup.StillGone); return; }
        Shell.Paint();
        Shell.Begin();
    }

    async void Over()
    {
        if (!await Shell.Try(() => Place.Forget(Place.Usual))) return;
        Again();
    }
}

/// <summary>The library was used with a newer SourceBK. This one doesn't touch it.</summary>
sealed class NewerPage : Page
{
    public override bool Alone => true;

    public override Control Body() => Ui.Column(16, Ui.Title(Lang.Setup.Newer), Ui.Text(Lang.Setup.NewerAbout), Ui.Quiet(Library.Home.Root),
        Ui.Flow(Ui.Button(Lang.Setup.Newest, () => Shell.Show(SelfUpdate.Releases), "main"), Ui.Button(Lang.Program.TryAgain, Shell.Begin)));
}
