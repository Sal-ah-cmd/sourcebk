using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>For a game that another program plays: which one that is. It holds for all games of the same console.</summary>
sealed class PlayPart(string id) : Page
{
    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override Control Body() => Library.Find(id, true) is not { Exe: { } file } entry ? Ui.Text(Lang.Common.NotHere) : Body(Redraw, Shell, entry, file);

    public static Control Body(Action redraw, Shell shell, Entry entry, string file)
    {
        string console = Games.Console(file);
        var now = shell.Library.Player(file);
        async void Take(string? program, string? id)
        {
            if (await shell.Try(() => { shell.Library.Plays(file, program, id); shell.Library.Shortcuts(); })) redraw();
        }
        async void Pick()
        {
            IReadOnlyList<IStorageFile> files = await shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Games.PickTitle, FileTypeFilter = [new(Lang.Games.Programs) { Patterns = [OperatingSystem.IsWindows() ? "*.exe" : "*"] }] });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } program) Take(program, null);
        }
        List<(string Name, string Value)> choices = [.. shell.Library.Players().Select(p => (p.Recipe.Name, p.Id))];
        if (now is { Id: null }) choices.Insert(0, (now.Value.Name, ""));
        else if (now == null) choices.Insert(0, (Lang.Games.None, ""));
        Control with = choices.Count == 1 && now == null ? Ui.Quiet(Lang.Games.None) : Ui.Dropdown(choices, now?.Id ?? "", picked => { if (picked.Length > 0 && picked != now?.Id) Take(null, picked); });
        Button play = Ui.Button(Lang.Games.Play, () => Rows.Open(shell, entry), "main"), pick = Ui.Button(Lang.Games.Pick, Pick, now == null ? "main" : "");
        play.IsEnabled = now != null;
        return Ui.Column(16,
            now != null ? null : Ui.Note(Ui.Heading(Lang.Games.PlaysIn(console)), Ui.Text(Lang.Games.PlaysAbout(console))),
            Ui.Rows([Ui.Setting(Lang.Games.With, now == null ? Lang.Games.None : Lang.Games.PlaysAbout(console), with)]),
            Ui.Flow(now == null ? null : play, pick),
            Ui.Quiet(Lang.Games.Saves));
    }
}
