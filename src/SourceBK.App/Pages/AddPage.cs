using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>Paste a link, see what would happen, build it. Without a recipe, SourceBK works the steps out and says so.</summary>
sealed class AddPage : Page
{
    string typed = "";
    Recipe? recipe;
    List<string>? releases;
    string? trouble;
    string? going; // What it's doing while it looks at a project that has no recipe.
    CancellationTokenSource looking = new();
    TextBox box = new();

    public override string Title => "Add a program";

    public override Control Body()
    {
        box = new() { Text = typed, PlaceholderText = "https://github.com/..." };
        Avalonia.Automation.AutomationProperties.SetName(box, "Link to the source code");
        box.TextChanged += (_, _) => { if (box.Text != typed) Typed(box.Text ?? ""); };
        return Ui.Column(16, Ui.Column(4, Ui.Title("What do you want to build?"), Ui.Quiet("Paste a link to its source code.")), box, recipe != null ? Found(recipe) : typed.Trim().Length > 3 ? Unknown() : Start());
    }

    public override void Opened() => box.Focus();

    /// <summary>What to offer before anything is typed.</summary>
    Control Start()
    {
        List<Control> rows = [];
        if (TakeOver.Found(TakeOver.Folder) is { } version && Library.Find("aseprite")?.Installed == null)
            rows.Add(Ui.Sides(Ui.Column(2, Ui.Text("Aseprite is already on this PC", bold: true), Ui.Quiet($"Aseprite Updater built {Versions.Pretty(version)}. SourceBK can take it over, with your settings.", "Small")), Ui.Button("Move it here", Take, "main")));
        foreach (Recipe each in RecipeBook.Bundled.All().Where(r => r.For(Library.System) != null && Library.Find(r.Id) == null && !(rows.Count > 0 && r.Id == "aseprite")).ToList())
        {
            Grid row = Ui.Sides(Ui.Beside(new Tile(each, 36), Ui.Column(2, Ui.Text(each.Name, bold: true), Ui.Quiet(each.Summary, "Small"))), Ui.Text("›", "Quiet", "Title"));
            Button button = new() { Content = row, Classes = { "row" } };
            Avalonia.Automation.AutomationProperties.SetName(button, each.Name);
            button.Click += (_, _) => Typed(each.Source, true);
            rows.Add(button);
        }
        if (rows.Count == 0) return Ui.Quiet("Every program with a recipe is in your library already.");
        return Ui.Column(8, Ui.Quiet("Or pick one that has a recipe:"), Ui.Rows(rows));
    }

    async void Take()
    {
        Recipe aseprite = RecipeBook.Bundled.For("Aseprite")!;
        if (!await Shell.Try(() => TakeOver.Take(Library, aseprite, TakeOver.Folder, _ => { }))) return;
        InBackground.Sync(Library);
        Shell.Paint();
        Shell.Home();
        Shell.Say("Aseprite is here now, with your settings. SourceBK keeps it updated from now on. Aseprite Updater isn't needed anymore: you can uninstall it in Windows' settings, under Installed apps. That only removes its own copy.", true);
    }

    async void Typed(string text, bool now = false)
    {
        typed = text;
        looking.Cancel();
        CancellationToken stop = (looking = new()).Token;
        Recipe? before = recipe;
        recipe = RecipeBook.Bundled.For(text);
        if (recipe?.For(Library.System) == null) recipe = null;
        going = null;
        if (!now) try { await Task.Delay(recipe == null ? 700 : 50, stop); } catch (TaskCanceledException) { return; }
        if (recipe != before || recipe == null) { releases = null; trouble = null; }
        // Looking at a project needs Git. Where it isn't here yet, that's a download, and those only start with a button.
        if (recipe == null && RecipeBook.Link(text) is { } link && NeedsGit == null) { WorkOut(link, stop); return; }
        Draw();
        if (recipe is not { } found || releases != null) return;
        try { releases = await Task.Run(() => Library.Releases(found, stop), stop); }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { trouble = ex.Message; }
        if (!stop.IsCancellationRequested) Draw();
    }

    static readonly Dictionary<string, string> Git = new() { ["git"] = "2+" };
    string? NeedsGit => Library.Tools.Needed(Git) is [var git, ..] ? git.Size : null;

    async void WorkOut(string link, CancellationToken stop)
    {
        trouble = null;
        going = "Looking at the project";
        Draw();
        try
        {
            (Recipe found, string _) = await Task.Run(() => Library.WorkOut(link, p => going = p.Text, stop), stop);
            List<string> all = await Task.Run(() => Library.Releases(found, stop), stop);
            if (stop.IsCancellationRequested) return;
            (recipe, releases) = (found, all);
        }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { if (stop.IsCancellationRequested) return; trouble = ex.Message; }
        going = null;
        Draw();
    }

    public override void Changed() => Draw();

    void Draw()
    {
        int caret = box.CaretIndex;
        bool focus = box.IsFocused;
        Redraw();
        if (!focus) return;
        box.Focus();
        box.CaretIndex = caret;
    }

    Control Found(Recipe found)
    {
        BuildEntry build = found.For(Library.System)!;
        List<(string Name, string Size, bool Installer)> needed = Library.Tools.Needed(build.Tools);
        string once = string.Join(", ", needed.Where(n => !n.Installer).Select(n => $"{n.Name} ({n.Size})"));
        string? newest = releases == null ? null : Versions.Latest(releases, false) ?? releases[0];
        bool there = Library.Find(found.Id) != null;
        List<(string, Control)> fields =
        [
            ("Recipe", found.Type == null ? Ui.Row(4, Ui.Text("✓", "Good", bold: true), Ui.Text("Comes with SourceBK", "Good", bold: true)) : Ui.Text($"None. Worked out from the project's own files: {found.Type}")),
            ("Version", newest != null ? Ui.Text($"{Versions.Pretty(newest)}, the newest") : trouble != null ? Ui.Text(trouble, "Problem") : Ui.Quiet("Looking...")),
            ("Builds on", Ui.Text(build.Get.Count == 0 ? "This PC, in a sandbox without internet" : "This PC, in a sandbox. Only the part that downloads has internet.")),
        ];
        if (once.Length > 0) fields.Add(("Also gets", Ui.Text($"{once}. Only the first time.")));
        if (needed.FirstOrDefault(n => n.Installer) is { Name: { } missing } big) fields.Add(("Needs", Ui.Text($"{missing}, {big.Size}. Windows will ask before installing.", "Problem")));
        if (found.License.Length > 0) fields.Add(("License", Ui.Text(found.License)));
        return Ui.Column(16,
            Ui.Card(Ui.Column(16, Ui.Beside(new Tile(found, 48), Ui.Column(2, Ui.Heading(found.Name), Ui.Quiet(found.Summary))), Ui.Fields([.. fields]))),
            found.Type == null || there ? null : Ui.Note(Ui.Heading("Not tried yet"),
                Ui.Text("Nobody has tested these steps. They can fail, and then nothing is installed and nothing else on your PC has changed."),
                Ui.Text("While it's being built, the project is locked into its own folder. The finished program runs like any other, with access to your files. So only build projects you trust.")),
            Ui.Quiet(there ? $"{found.Name} is in your library already." : Shell.Work.Busy ? "Another program is being built. This one can start after it." : "You get your own copy, built from the official source. It updates by itself."));
    }

    /// <summary>Always in sight, however much there is to say about a program.</summary>
    public override Control? Foot()
    {
        if (recipe is not { } found) return null;
        Button go = Ui.Button(found.Type == null ? "Build it" : "Try it", Build, "main");
        go.IsEnabled = releases != null && Library.Find(found.Id) == null && !Shell.Work.Busy;
        return Ui.Sides(Ui.Flow(Ui.Button("See the steps", () => Shell.Open(new StepsPage(found)))), go);
    }

    async void Build()
    {
        if (recipe is not { } chosen || releases == null) return;
        string release = Versions.Latest(releases, false) ?? releases[0];
        Entry? entry = null;
        if (!await Shell.Try(() => entry = Library.Look(Library.Add(chosen)).Entry)) return; // Looking marks what's out already, so later releases get their waiting time.
        InBackground.Sync(Library);
        Shell.Work.Start(entry!, release);
        Shell.Home();
        if (Library.Programs().Count > 1) Shell.Open(new ProgramPage(entry!.Id));
    }

    Control Unknown()
    {
        if (going != null) return Ui.Quiet($"There's no recipe for this. {going}...");
        Control own = Ui.Button("Use a recipe file", Pick);
        if (RecipeBook.Link(typed) is not { } link) return Ui.Note(Ui.Heading("That isn't a link to a project"), Ui.Text("Copy the address of the page that has the source code, for example on GitHub, GitLab or Codeberg."), Ui.Flow(own));
        if (trouble != null) return Ui.Note(Ui.Heading("SourceBK can't build this by itself"), Ui.Text(trouble), Ui.Text("A recipe file can tell it how. Look at its steps first, because they run on your PC."), Ui.Flow(own));
        return Ui.Note(Ui.Heading("There's no recipe for this yet"), Ui.Text($"SourceBK can look at the project and try to work out the steps by itself. It gets Git for that first ({NeedsGit})."),
            Ui.Flow(Ui.Button("Look at it", () => WorkOut(link, looking.Token), "main"), own));
    }

    async void Pick()
    {
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = "Pick a recipe", FileTypeFilter = [new("Recipes") { Patterns = ["*.json"] }] });
        if (files.Count == 0) return;
        try
        {
            await using Stream stream = await files[0].OpenReadAsync();
            using StreamReader reader = new(stream);
            char[] room = new char[256 << 10];
            int length = await reader.ReadBlockAsync(room);
            Recipe own = Recipe.Parse(length < room.Length ? new string(room, 0, length) : throw new Problem("This file is too large for a recipe."));
            if (own.For(Library.System) == null) throw new Problem($"{own.Name}'s recipe can't be built on this computer.");
            Shell.Open(new StepsPage(own, true));
        }
        catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Shell.Say(ex.Message); }
    }
}
