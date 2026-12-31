using Avalonia.Controls;
using Avalonia.Media;

namespace SourceBK;

/// <summary>
/// Everything a recipe downloads and runs, before it does so. Also where a foreign recipe is approved ("ask"), or a version of
/// a program that's built in another way than before ("asked").
/// </summary>
sealed class StepsPage(Recipe recipe, bool ask = false, Entry? asked = null) : Page
{
    public override string Title => Lang.Steps.Title(recipe.Name);

    static SelectableTextBlock Code(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace"),
        [!TextBlock.FontSizeProperty] = Look.Of("Small"), [!TextBlock.ForegroundProperty] = Look.Of("Text"),
    };

    static string May(Step step) => string.Join(' ', new[] { step.Online ? Lang.Steps.OnlineToo : "", step.MayFail ? Lang.Steps.MayFail : step.Otherwise ? Lang.Steps.Otherwise : "" }.Where(t => t.Length > 0));

    public override Control Body()
    {
        BuildEntry build = recipe.For(Library.System)!;
        bool own = Address.Local(recipe.Source); // A recipe is for passing on, and nobody else has this folder.
        Entry? there = ask || asked != null || Library.Find(recipe.Id, true) is not { } found || found.Recipe.Source != recipe.Source ? null : found;
        List<(string, Control)> gets = [(Lang.Steps.Source, Code(Address.Show(recipe.Source)))];
        foreach ((string key, Download file) in build.Files) gets.Add((key, Ui.Column(2, Code(file.From), Ui.Quiet(file.Sums != null ? Lang.Steps.Published : Lang.Steps.Known(file.Sha256.Count), "Small"))));
        foreach ((string key, string version) in build.Tools)
            gets.Add((Toolbox.Catalog.GetValueOrDefault(key)?.Name ?? key, Ui.Text(version == "any" ? Lang.Steps.AnyVersion : Lang.Steps.Version(version))));
        return Ui.Column(16,
            asked == null ? null : Different(asked),
            asked != null ? null : there?.Choices.Steps != null ? Ui.Quiet(Lang.Fixing.Yours) : recipe.Type != null ? Ui.Quiet(there == null ? Lang.Steps.WorkedOut(recipe.Type) : $"{Lang.Steps.WorkedOut(recipe.Type)} {Lang.Steps.CorrectThem}") : null,
            ask ? Ui.Note(Ui.Heading(Lang.Steps.Trust), Ui.Text(Lang.Steps.TrustAbout),
                Ui.Flow(Ui.Button(Lang.Steps.Add(recipe.Name), Add, "main"), Ui.Button(Lang.Common.Cancel, Shell.Back))) : null,
            Ui.Heading(own ? Lang.Steps.Uses : Lang.Steps.Downloads), Ui.Card(Ui.Fields([.. gets])),
            there == null ? Ui.Heading(Lang.Steps.Runs) : Ui.Sides(Ui.Heading(Lang.Steps.Runs), Ui.Button(Lang.Fixing.Edit, () => Shell.Open(new FixPage(there.Recipe, there.Id)))),
            Ui.Card(Ui.Column(12, [.. build.Get.Select(s => Ui.Column(2, Code(s.Command), Ui.Quiet($"{Lang.Steps.Online} {May(s)}".TrimEnd(), "Small"))), Scripts(build, Library.Find(recipe.Id)), .. build.Steps.Select(s => s.MayFail || s.Otherwise || s.Online ? Ui.Column(2, Code(s.Command), Ui.Quiet(May(s), "Small")) : (Control)Code(s.Command)),
                build.Check == null ? null : Ui.Column(2, Code(build.Check.Run), Ui.Quiet(Lang.Steps.TriesOut, "Small"))])),
            Ui.Heading(Lang.Steps.Reach),
            Ui.Card(Ui.Column(8, Ui.Text(Address.Folder(recipe.Source) ? Lang.Steps.ReachCopy : Lang.Steps.ReachOwn), Ui.Text(build.Online ? Lang.Steps.PartlyOnline : Lang.Steps.Offline))),
            own ? null : Ui.Flow(Ui.Button(Lang.Steps.Save, Save)));
    }

    static StackPanel? Scripts(BuildEntry build, Entry? entry)
    {
        Step? parts = entry == null ? Packages.Open(build.Scripts) ? null : build.Scripts : Packages.Named(entry.Folder, build.Scripts);
        return parts != null ? Ui.Column(2, Code(parts.Command), Ui.Quiet(entry?.Choices.Scripts == parts.Run ? Lang.Steps.PartsAllowed : Lang.Steps.PartsScripts, "Small")) : entry?.Installed == null && Packages.Open(build.Scripts) ? Ui.Column(2, Ui.Quiet(Lang.Steps.PartsLater, "Small")) : null;
    }

    /// <summary>Only what's new and what's gone. Everything else is further down.</summary>
    Border Different(Entry entry)
    {
        (List<string> fresh, List<string> gone) = entry.Recipe.Changes(recipe, Library.System);
        static StackPanel? Lines(string title, List<string> lines, List<string> others) => lines.Count == 0 ? null : Ui.Column(4, [Ui.Quiet(title, "Small"), .. lines.Select(l => new Step(l)).Select(s => s.Online ? Ui.Column(2, Marked(s.Command, others), Ui.Text(Lang.Steps.OnlineToo, "Problem", "Small")) : (Control)Marked(s.Command, others))]);
        Button go = Ui.Button(Lang.Common.BuildIt, Agree, "main");
        return Ui.Note(Ui.Heading(Lang.Steps.Different), Lines(Lang.Steps.New, fresh, gone), Lines(Lang.Steps.Gone, gone, fresh), Ui.Text(fresh.Count + gone.Count == 0 ? Lang.Steps.DifferentElsewhere : Lang.Steps.DifferentAbout),
            Ui.Flow(go, Ui.Button(Lang.Steps.NotNow, Shell.Back)));
    }

    /// <summary>A long command that only differs in one word looks the same at a glance. So the words that the others don't have stand out.</summary>
    static SelectableTextBlock Marked(string text, List<string> others)
    {
        HashSet<string> known = [.. others.SelectMany(o => o.Split(' '))];
        SelectableTextBlock line = Code("");
        line.Inlines = [];
        foreach (string word in text.Split(' '))
        {
            Avalonia.Controls.Documents.Run run = new(word);
            if (others.Count > 0 && !known.Contains(word)) { run.FontWeight = FontWeight.Bold; run[!Avalonia.Controls.Documents.TextElement.ForegroundProperty] = Look.Of("Problem"); }
            line.Inlines.Add(run);
            line.Inlines.Add(new Avalonia.Controls.Documents.Run(" "));
        }
        return line;
    }

    async void Agree()
    {
        Entry entry = asked!;
        string release = entry.Question!.Release;
        if (!await Shell.Try(() => entry = Library.Agree(entry))) return;
        Shell.Back();
        Shell.Work.Start(entry, release);
    }

    /// <summary>A recipe that can be edited, kept and passed on. It's nobody's guess anymore, so it doesn't change by itself.</summary>
    async void Save()
    {
        if (await Shell.StorageProvider.SaveFilePickerAsync(new() { Title = Lang.Steps.SaveTitle, SuggestedFileName = recipe.Id, DefaultExtension = "json", FileTypeChoices = [new(Lang.Steps.Recipes) { Patterns = ["*.json"] }] }) is not { } file) return;
        await Shell.Try(() =>
        {
            using Stream stream = file.OpenWriteAsync().GetAwaiter().GetResult();
            using StreamWriter writer = new(stream);
            writer.Write(Json.Text(recipe with { Type = null }));
        });
    }

    async void Add()
    {
        if (!await Shell.Try(() => Library.Add(recipe))) return;
        InBackground.Sync(Library);
        Shell.Program(recipe.Id);
    }
}
