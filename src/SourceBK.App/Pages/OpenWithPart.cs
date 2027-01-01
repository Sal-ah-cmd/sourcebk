using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>For a file that another program opens: which one that is. It holds for all files of the same kind.</summary>
sealed class OpenWithPart(string id) : Page
{
    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override Control Body() => Library.Find(id, true) is not { Exe: { } file } entry ? Ui.Text(Lang.Common.NotHere) : Body(Redraw, Shell, entry, file);

    public static Control Body(Action redraw, Shell shell, Entry entry, string file)
    {
        string what = Opening.What(file), none = Opening.Usual(file) ? Lang.Opening.Usual : Lang.Opening.None;
        var now = shell.Library.Opener(file);
        bool ready = now != null || Opening.Usual(file);
        async void Take(string? program, string? id)
        {
            if (await shell.Try(() => { shell.Library.OpenWith(file, program, id); shell.Library.Shortcuts(); })) redraw();
        }
        async void Pick()
        {
            IReadOnlyList<IStorageFile> files = await shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Opening.PickTitle, FileTypeFilter = [new(Lang.Opening.Programs) { Patterns = [OperatingSystem.IsWindows() ? "*.exe" : "*"] }] });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } program) Take(program, null);
        }
        List<(string Name, string Value)> choices = [.. shell.Library.Openers().Select(p => (p.Recipe.Name, p.Id))];
        if (now is { Id: null }) choices.Insert(0, (now.Value.Name, ""));
        else if (now == null) choices.Insert(0, (none, ""));
        Control with = choices.Count == 1 && now == null ? Ui.Quiet(none) : Ui.Dropdown(choices, now?.Id ?? "", picked => { if (picked.Length > 0 && picked != now?.Id) Take(null, picked); });
        return Ui.Column(16,
            ready ? null : Ui.Note(Ui.Heading(Lang.Opening.Title(what)), Ui.Text(Lang.Opening.About(what))),
            Ui.Rows([Ui.Setting(Lang.Opening.With, ready ? Lang.Opening.About(what) : null, with)]),
            Ui.Flow(ready ? Ui.Button(Lang.Programs.Open, () => Rows.Open(shell, entry), "main") : null, Ui.Button(Lang.Opening.Pick, Pick, ready ? "" : "main")),
            Ui.Quiet(Lang.Opening.Saves));
    }
}
