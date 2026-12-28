using Avalonia.Controls;
using Avalonia.Media;

namespace SourceBK;

/// <summary>Everything a recipe downloads and runs, before it does so. Also where a changed or foreign recipe is approved.</summary>
sealed class StepsPage(Recipe recipe, bool ask = false) : Page
{
    public override string Title => $"How {recipe.Name} is built";

    static SelectableTextBlock Code(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace"),
        [!TextBlock.FontSizeProperty] = Look.Of("Small"), [!TextBlock.ForegroundProperty] = Look.Of("Text"),
    };

    static string May(Step step) => step.MayFail ? " If this one fails, the build goes on." : step.Otherwise ? " Only if the one before it failed." : "";

    public override Control Body()
    {
        BuildEntry build = recipe.For(Library.System)!;
        bool own = Address.Local(recipe.Source); // A recipe is for passing on, and nobody else has this folder.
        List<(string, Control)> gets = [("Source", Code(Address.Show(recipe.Source)))];
        foreach ((string key, Download file) in build.Files) gets.Add((key, Ui.Column(2, Code(file.From), Ui.Quiet(file.Sums != null ? "Only used if it has the fingerprint its makers publish" : $"Only used if its fingerprint is one of {file.Sha256.Count} known ones", "Small"))));
        foreach ((string key, string version) in build.Tools)
            gets.Add((Toolbox.Catalog.GetValueOrDefault(key)?.Name ?? key, Ui.Text(version == "any" ? "Any version" : $"Version {version.Replace("+", " or newer")}")));
        return Ui.Column(16,
            recipe.Type != null ? Ui.Quiet($"This project uses {recipe.Type}. SourceBK worked these steps out from its files, and does so again for each new version.{(own ? "" : " If they're wrong, save them as a recipe, change that and add it instead.")}") : null,
            ask ? Ui.Note(Ui.Heading("Do you trust this recipe?"), Ui.Text("It didn't come with SourceBK. While building it's locked in, but the finished program runs like any other, with access to your files. Check that the source is the project you mean."),
                Ui.Flow(Ui.Button($"Add {recipe.Name}", Add, "main"), Ui.Button("Cancel", Shell.Back))) : null,
            Ui.Heading(own ? "What it uses" : "What it downloads"), Ui.Card(Ui.Fields([.. gets])),
            Ui.Heading("What it runs"),
            Ui.Card(Ui.Column(12, [.. build.Get.Select(s => Ui.Column(2, Code(s.Command), Ui.Quiet("Downloads parts. With internet." + May(s), "Small"))), .. build.Steps.Select(s => s.MayFail || s.Otherwise ? Ui.Column(2, Code(s.Command), Ui.Quiet(May(s).Trim(), "Small")) : (Control)Code(s.Command)),
                build.Check == null ? null : Ui.Column(2, Code(build.Check.Run), Ui.Quiet("Tries the finished program out", "Small"))])),
            Ui.Heading("What these steps can reach"),
            Ui.Card(Ui.Column(8, Ui.Text(Address.Folder(recipe.Source) ? "Only a copy of this folder. Not the folder itself, your other files, your passwords or other programs." : "Only this program's own build folder. Not your files, your passwords or other programs."), Ui.Text(build.Get.Count > 0 ? "No internet, apart from the steps that download parts." : "No internet."))),
            own ? null : Ui.Flow(Ui.Button("Save as a recipe file", Save)));
    }

    /// <summary>A recipe that can be edited, kept and passed on. It's nobody's guess anymore, so it doesn't change by itself.</summary>
    async void Save()
    {
        if (await Shell.StorageProvider.SaveFilePickerAsync(new() { Title = "Save the recipe", SuggestedFileName = recipe.Id, DefaultExtension = "json", FileTypeChoices = [new("Recipes") { Patterns = ["*.json"] }] }) is not { } file) return;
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
        Shell.Home();
        if (Library.Programs().Count > 1) Shell.Open(new ProgramPage(recipe.Id));
    }
}
