using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>What SourceBK brings along, and the plugins that teach it more. Each can be switched off or removed, and the user can add others.</summary>
sealed class PluginsPage : Page
{
    public override Control Body()
    {
        List<string> types = [.. new TypeBook([Home.Shipped("types")]).All().Where(t => !t.Later).Select(t => t.Name.Split(" with ")[0]).Distinct().Order(StringComparer.OrdinalIgnoreCase)];
        bool command = File.Exists(Path.Combine(AppContext.BaseDirectory, "command", OperatingSystem.IsWindows() ? "sourcebk.exe" : "sourcebk"));
        static Control Line(string name, string about, bool there) => Ui.Sides(Ui.Column(2, Ui.Text(name, bold: true), Ui.Quiet(about, "Small")), Ui.Text(there ? Lang.Plugins.On : Lang.Plugins.Off, there ? "Good" : "Quiet", "Small"));
        return Ui.Column(16, Ui.Title(Lang.Pages.Plugins), Ui.Quiet(Lang.Plugins.About),
            Ui.Rows(Plugins.All.OrderBy(p => !p.Ours).ThenBy(p => p.About.Name, StringComparer.OrdinalIgnoreCase).Select(Row)),
            Ui.Heading(Lang.Plugins.Add), Ui.Flow(Ui.Button(Lang.Plugins.FromFolder, Folder), Ui.Button(Lang.Plugins.FromZip, Zip)),
            Ui.Heading(Lang.Plugins.Parts),
            Ui.Rows([Line(Lang.Plugins.Types, Lang.Plugins.TypesFor(types), types.Count > 0), Line(Lang.Plugins.Command, Lang.Plugins.CommandAbout, command)]));
    }

    Control Row(Plugin plugin)
    {
        string name = plugin.About.Name;
        Button more = Ui.Button(Lang.Plugins.More, () => Shell.Open(new PluginPage(plugin.Id)), "link");
        AutomationProperties.SetName(more, Lang.Plugins.MoreAbout(name));
        Control state = plugin.Broken != null ? Ui.Text(Lang.Plugins.Broken, "Problem", "Small") : plugin.Gone ? Ui.Button(Lang.Plugins.PutBack, () => Change(() => Library.Switch(plugin, true))) : Ui.Switch(Lang.Plugins.Switch(name), plugin.On, on => Change(() => Library.Switch(plugin, on)));
        return Ui.Sides(Ui.Column(2, Ui.Text(name, plugin.On ? "Text" : "Quiet", bold: true), Ui.Quiet(plugin.Broken ?? plugin.About.About, "Small"), plugin.Ours ? null : Ui.Quiet($"{Lang.Plugins.By}: {plugin.About.By}", "Small")), Ui.Row(12, more, state));
    }

    async void Change(Action change) { await Shell.Try(change); Redraw(); }

    async void Folder()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Plugins.PickFolder });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } folder) Look(folder);
    }

    async void Zip()
    {
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Plugins.PickZip, FileTypeFilter = [new(Lang.Plugins.Zips) { Patterns = ["*.zip"] }] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } file) Look(file);
    }

    async void Look(string from)
    {
        Plugin? plugin = null;
        if (await Shell.Try(() => plugin = Plugins.Peek(Library.Home, from))) Shell.Open(new PluginPage(plugin!, from));
    }
}

/// <summary>What's in one plugin, and what it can get at. Before it's added, the same page asks whether it should be.</summary>
sealed class PluginPage : Page
{
    readonly string id;
    readonly string? from;
    readonly Plugin? fresh;

    public PluginPage(string id) => this.id = id;
    public PluginPage(Plugin plugin, string from) => (fresh, this.from, id) = (plugin, from, plugin.Id);

    public override string Title => (fresh ?? Plugins.All.FirstOrDefault(p => p.Id == id))?.About.Name ?? "";

    public override Control Body()
    {
        if ((fresh ?? Plugins.All.FirstOrDefault(p => p.Id == id)) is not { } plugin) return Ui.Text(Lang.Plugins.Gone);
        static string Names(IEnumerable<string> names) => string.Join(", ", names.Distinct().Order(StringComparer.OrdinalIgnoreCase));
        (string Name, string Value)[] facts = plugin.Broken != null ? [] :
        [
            (Lang.Plugins.By, plugin.Ours ? Lang.Plugins.Ours : plugin.About.By), (Lang.Plugins.Number, plugin.Ours ? "" : plugin.About.Number),
            (Lang.Plugins.Programs, Names(new RecipeBook([(plugin.Recipes, null)]).All().Select(r => r.Name))), (Lang.Plugins.Kinds, Names(new TypeBook([plugin.Types]).All().Select(t => t.Name))),
            (Lang.Plugins.Hosts, Names(plugin.About.Hosts.Select(h => h.Name))), (Lang.Plugins.Opens, Names(plugin.About.Opens.Values)), (Lang.Plugins.Made, Names(plugin.About.Made.Select(m => m.Name))), (Lang.Plugins.Tools, Names(plugin.Tools.Values.Select(t => t.Name))), (Lang.Plugins.Sites, string.Join(", ", plugin.Reaches())),
        ];
        return Ui.Column(16, plugin.About.About.Length == 0 ? null : Ui.Text(plugin.About.About),
            plugin.Broken == null ? null : Ui.Note(Ui.Heading(Lang.Plugins.Broken), Ui.Text(plugin.Broken)),
            plugin.Ours ? null : Ui.Note(Ui.Heading(Lang.Plugins.NotOurs), Ui.Text(Lang.Plugins.NotOursAbout)),
            facts.Length == 0 ? null : Ui.Fields([.. facts.Where(f => f.Value.Length > 0).Select(f => (f.Name, (Control)Ui.Text(f.Value)))]),
            fresh != null || plugin.Gone ? null : Ui.Quiet(Lang.Plugins.GoesOn),
            fresh != null ? Ui.Flow(Ui.Button(Lang.Plugins.AddIt, Add, "main"), Ui.Button(Lang.Common.Cancel, Shell.Back))
                : plugin.Gone ? Ui.Flow(Ui.Button(Lang.Plugins.PutBack, () => Change(() => Library.Switch(plugin, true)), "main"))
                : Ui.Flow(Ui.Button(Lang.Common.Remove, async () => { if (await Shell.Try(() => Library.Remove(plugin))) Shell.Back(); })));
    }

    async void Change(Action change) { await Shell.Try(change); Redraw(); }

    async void Add()
    {
        if (!await Shell.Try(() => Library.Plug(from!))) return;
        Shell.Back();
        Shell.Say(Lang.Plugins.Added(Title), true);
    }
}
