using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>
/// Paste a link or pick a zip or a folder, see what would happen, build it. Without a recipe, SourceBK works the steps out
/// and says so.
/// </summary>
sealed class AddPage(string start = "") : Page
{
    string typed = "";
    string? address; // What was typed, as a link to build from.
    bool code;       // Its newest code, not its last release.
    Recipe? recipe;
    List<string>? releases;
    string? trouble;
    string? going; // What it's doing while it looks at a project that has no recipe.
    CancellationTokenSource looking = new();
    TextBox box = new();

    public override string Title => "Add a program";

    public override Control Body()
    {
        box = new() { Text = typed, PlaceholderText = "https://github.com/...", MinWidth = 200 };
        Avalonia.Automation.AutomationProperties.SetName(box, "Link to the source code");
        box.TextChanged += (_, _) => { if (box.Text != typed) Typed(box.Text ?? ""); };
        return Ui.Column(16, Ui.Column(4, Ui.Title("What do you want to build?"), Ui.Quiet("Paste a link to its source code, or drop a zip or a project's folder here.")),
            Ui.Column(8, box, recipe != null ? null : Ui.Flow(Ui.Button("Choose a folder", Folder), Ui.Button("Choose a file", Pick))), recipe != null ? Found(recipe) : typed.Trim().Length > 3 ? Unknown() : Start());
    }

    public override void Opened()
    {
        box.Focus();
        if (start.Length > 0) Use(start);
    }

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
        going = address = null;
        code = false;
        string? wrong = null;
        if (recipe == null) try { address = Address.Read(text); } catch (Problem ex) { wrong = ex.Message; }
        if (!now) try { await Task.Delay(recipe == null ? 700 : 50, stop); } catch (TaskCanceledException) { return; }
        if (recipe != before || recipe == null) { releases = null; trouble = null; }
        trouble ??= wrong;
        // Looking at a project can need a download first, and those only start with a button.
        if (address is { } link && First(link) == null) { WorkOut(link, stop); return; }
        Draw();
        if (recipe is not { } found || releases != null) return;
        try { releases = await Task.Run(() => Library.Releases(found, stop), stop); }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { trouble = ex.Message; }
        if (!stop.IsCancellationRequested) Draw();
    }

    static readonly Dictionary<string, string> Git = new() { ["git"] = "2+" };

    /// <summary>What has to be downloaded before SourceBK can look at a project. Null if nothing has to.</summary>
    string? First(string link) => Address.Local(link) ? null : Address.Archive(link) ? "It downloads the file for that." : Library.Tools.Needed(Git) is [var git, ..] ? $"It gets Git for that first ({git.Size})." : null;

    async void WorkOut(string link, CancellationToken stop)
    {
        trouble = null;
        going = "Looking at the project";
        (recipe, releases) = (null, null);
        Draw();
        try
        {
            (Recipe found, List<string> all) = await Task.Run(() => Library.WorkOut(link, p => going = p.Text, stop, code), stop);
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
            ("Recipe", found.Type == null ? Ui.Row(4, Ui.Text("✓", "Good", bold: true), Ui.Text("Comes with SourceBK", "Good", bold: true)) : Ui.Text($"None, but the project uses {found.Type}")),
            (newest != null && Versions.IsCode(newest) ? "Source" : "Version", newest != null ? Ui.Text(Kind(found.Source, newest) + (address != null && Versions.IsCode(newest) && !Address.Local(address) && !Address.Archive(address) && !releases!.Exists(Versions.IsRelease) ? ". This project has no releases." : "")) : trouble != null ? Ui.Text(trouble, "Problem") : Ui.Quiet("Looking...")),
            ("Builds on", Ui.Text(build.Get.Count == 0 ? "This PC, in a sandbox without internet" : "This PC, in a sandbox. Only the part that downloads has internet.")),
        ];
        if (once.Length > 0) fields.Add(("Also gets", Ui.Text($"{once}. Only the first time.")));
        if (needed.FirstOrDefault(n => n.Installer) is { Name: { } missing } big) fields.Add(("Needs", Ui.Text($"{missing}, {big.Size}. Windows will ask before installing.", "Problem")));
        if (found.License.Length > 0) fields.Add(("License", Ui.Text(found.License)));
        return Ui.Column(16,
            found.Type == null || there ? null : Ui.Note(Ui.Heading("Not tried yet"),
                Ui.Text("There's no recipe for this, so SourceBK worked the steps out by itself. They can fail, and then nothing on your PC has changed. If it works, the program runs like any other, with access to your files. Only build projects you trust.")),
            Ui.Card(Ui.Column(16, Ui.Beside(new Tile(found, 48), Ui.Column(2, Ui.Heading(found.Name), Ui.Quiet(found.Summary, "Small"))), Ui.Fields([.. fields]))),
            Ui.Quiet(there ? $"{found.Name} is in your library already." : Shell.Work.Busy ? "Another program is being built. This one can start after it." : After(found.Source, newest)));
    }

    static string Kind(string source, string newest) => !Versions.IsCode(newest) ? $"{Versions.Pretty(newest)}, the newest"
        : Address.Folder(source) ? $"This folder. Something in it last changed {Ui.When(Versions.When(newest))}." : Address.Local(source) || Address.Archive(source) ? $"This file, from {Versions.Pretty(newest)}"
        : $"The newest code, from {Versions.Pretty(newest)}";

    /// <summary>What to expect once it's built.</summary>
    static string After(string source, string? newest) =>
        Address.Folder(source) ? "SourceBK builds a copy. The folder is only read, never changed. After you've changed something in it, SourceBK can build it again."
        : Address.Local(source) ? "SourceBK keeps its own copy of the file. To update, put a newer one in its place." : Address.Archive(source) ? "You get your own copy. SourceBK looks now and then whether there's a newer file behind this link."
        : newest != null && Versions.IsCode(newest) ? "You get your own copy, built from the official source. It updates to newer code by itself, once a week at most." : "You get your own copy, built from the official source. It updates by itself.";

    /// <summary>Always in sight, however much there is to say about a program.</summary>
    public override Control? Foot()
    {
        if (recipe is not { } found) return null;
        Button go = Ui.Button(found.Type == null ? "Build it" : "Try it", Build, "main");
        go.IsEnabled = releases != null && Library.Find(found.Id) == null && !Shell.Work.Busy;
        return Ui.Sides(Ui.Flow(Ui.Button("See the steps", () => Shell.Open(new StepsPage(found))), found.Type != null && releases?.Exists(Versions.IsRelease) == true && Library.Find(found.Id) == null ? Other() : null), go);
    }

    /// <summary>A project's last release can be years old, while its code goes on.</summary>
    Button Other() => Ui.Button(code ? "Use its releases" : "Use its newest code", () => { code = !code; WorkOut(address!, looking.Token); });

    async void Build()
    {
        if (recipe is not { } chosen || releases == null) return;
        string release = Versions.Latest(releases, false) ?? releases[0];
        Entry? entry = null;
        if (!await Shell.Try(() => 
        {
            entry = Library.Add(chosen);
            entry = Library.Look(code ? Library.Change(entry, c => c with { Code = true }) : entry).Entry;
        })) return; // Looking marks what's out already, so later releases get their waiting time.
        InBackground.Sync(Library);
        Shell.Work.Start(entry!, release);
        Shell.Home();
        if (Library.Programs().Count > 1) Shell.Open(new ProgramPage(entry!.Id));
    }

    Control Unknown()
    {
        if (going != null) return Ui.Quiet($"There's no recipe for this. {going}...");
        if (trouble != null) return Ui.Note(Ui.Heading("SourceBK can't build this by itself"), Ui.Text(trouble), address != null && !Address.Local(address) ? Ui.Text("A recipe file can tell it how. Look at its steps first, because they run on your PC.") : null, address != null && !Address.Local(address) && !Address.Archive(address) ? Ui.Flow(Other()) : null);
        if (address is not { } link) return Ui.Note(Ui.Heading("That isn't a link to a project"), Ui.Text("Copy the address of the page that has the source code, for example on GitHub, GitLab or Codeberg. Links to a zip or tar.gz work too."));
        return Ui.Note(Ui.Heading("There's no recipe for this yet"), Ui.Text($"SourceBK can look at the project and try to work out the steps by itself. {First(link)}"), Ui.Flow(Ui.Button("Look at it", () => WorkOut(link, looking.Token), "main")));
    }

    async void Folder()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = "Pick the project's folder" });
        if (folders.Count > 0) Use(folders[0].TryGetLocalPath());
    }

    async void Pick()
    {
        FilePickerFileType known = new("Zips, project files and recipes") { Patterns = ["*.zip", "*.tar.gz", "*.tgz", "*.tar", "*.json", "CMakeLists.txt", "SConstruct", "project.godot", "*.sln", "*.slnx", "*.csproj"] };
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = "Pick a zip, a project file or a recipe", FileTypeFilter = [known, new("Everything") { Patterns = ["*"] }] });
        if (files.Count > 0) Use(files[0].TryGetLocalPath());
    }

    /// <summary>Something that was picked or dropped: a zip, a folder, a link or a recipe.</summary>
    void Use(string? from)
    {
        if (from == null) { Shell.Say("This isn't a normal file or folder on this PC."); return; }
        if (!from.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(from).Equals("package.json", StringComparison.OrdinalIgnoreCase) || !File.Exists(from)) { Typed(from, true); return; }
        try
        {
            if (new FileInfo(from).Length > 256 << 10) throw new Problem("This file is too large for a recipe.");
            Recipe own = Recipe.Parse(File.ReadAllText(from));
            if (own.For(Library.System) == null) throw new Problem($"{own.Name}'s recipe can't be built on this computer.");
            Shell.Open(new StepsPage(own, true));
        }
        catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Shell.Say(ex.Message); }
    }
}
