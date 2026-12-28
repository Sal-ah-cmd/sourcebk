using Avalonia.Controls;

namespace SourceBK;

/// <summary>What this SourceBK knows and brings along. Adding to it comes later, and the page says so.</summary>
sealed class PluginsPage : Page
{
    public override Control Body()
    {
        List<Recipe> recipes = [.. RecipeBook.Bundled.All()];
        List<string> types = [.. TypeBook.Bundled.All().Select(t => t.Name.Split(" with ")[0]).Distinct().Order(StringComparer.OrdinalIgnoreCase)];
        bool command = File.Exists(Path.Combine(AppContext.BaseDirectory, "command", OperatingSystem.IsWindows() ? "sourcebk.exe" : "sourcebk"));
        static Control Line(string name, string about, bool there) => Ui.Sides(Ui.Column(2, Ui.Text(name, bold: true), Ui.Quiet(about, "Small")), Ui.Text(there ? Lang.Plugins.On : Lang.Plugins.Off, there ? "Good" : "Quiet", "Small"));
        return Ui.Column(16, Ui.Title(Lang.Pages.Plugins),
            Ui.Heading(Lang.Plugins.Parts),
            Ui.Rows([Line(Lang.Plugins.Command, Lang.Plugins.CommandAbout, command)]),
            Ui.Heading(Lang.Plugins.Packs),
            Ui.Rows([
                Line(Lang.Plugins.Recipes, recipes.Count == 0 ? Lang.Plugins.NoRecipes : Lang.Plugins.RecipesFor(recipes.Select(r => r.Name)), recipes.Count > 0),
                Line(Lang.Plugins.Types, Lang.Plugins.TypesFor(types), types.Count > 0)]),
            Ui.Note(Ui.Heading(Lang.Plugins.Later), Ui.Text(Lang.Plugins.LaterAbout)));
    }
}
