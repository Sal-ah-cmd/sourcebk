using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>A program's saved settings: where they come from, which there are, and putting them back.</summary>
sealed class BackupsPage(string id) : Page
{
    List<string>? places;
    List<(string Name, Saved About)> saved = [];
    bool busy;

    public override string Title => Lang.Backups.Title(Library.Find(id, true)?.Recipe.Name ?? "");

    public override void Opened() => Look();
    public override void Changed() => Look();

    async void Look()
    {
        if (Library.Find(id, true) is not { } entry) { Redraw(); return; }
        (places, saved) = await Task.Run(() => (Backups.Places(entry), Backups.List(entry.Folder)));
        Redraw();
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        Button now = Ui.Button(Lang.Backups.Now, () => Save(entry));
        now.IsEnabled = !busy;
        List<Control> rows =
        [
            Ui.Setting(Lang.Backups.Do, null, Ui.Switch(Lang.Backups.Do, !entry.Choices.NoBackups, on => Library.Change(entry, c => c with { NoBackups = !on }))),
            Ui.Setting(Lang.Backups.Where, places == null ? Lang.Common.Looking : $"{(places.Count > 0 ? string.Join('\n', places) : entry.Choices.SettingsAt ?? Lang.Backups.NotFound)}{(entry.Installed == null ? "" : $"\n{Lang.Backups.Next}")}",
                entry.Choices.Own != null ? Ui.Text("") : Ui.Row(8, entry.Choices.SettingsAt == null ? null : Ui.Button(Lang.Backups.Find, () => At(entry, null)), Ui.Button(Lang.Backups.ChooseFolder, () => Pick(entry)))),
        ];
        return Ui.Column(16, Ui.Quiet(Lang.Backups.About), Ui.Rows(rows), Ui.Sides(Ui.Heading(Lang.Backups.Saved), now),
            saved.Count == 0 ? Ui.Quiet(Lang.Backups.Nothing) : Ui.Rows(saved.Select(Row)));

        Control Row((string Name, Saved About) one)
        {
            Button restore = Ui.Button(Lang.Backups.Restore, () => Restore(entry, one.Name, one.About.Date));
            Avalonia.Automation.AutomationProperties.SetName(restore, $"{Lang.Backups.Restore}, {Ui.When(one.About.Date)}");
            restore.IsEnabled = !busy && !Shell.Work.Busy;
            string from = one.About.Version.Length == 0 ? "" : Ui.Called(one.About.Version, false);
            return Ui.Setting($"{Lang.Backups.From(from)}, {Ui.When(one.About.Date)}", Lang.Backups.Holds(Lang.Backups.Why(one.About.Why), one.About.Files, Ui.Size(one.About.Bytes), one.About.LeftOut), restore);
        }
    }

    async void Save(Entry entry)
    {
        bool done = false;
        busy = true;
        Redraw();
        if (await Shell.Try(() => done = Library.SaveSettings(entry))) Shell.Say(done ? Lang.Backups.Done : saved.Count == 0 ? Lang.Backups.Empty : Lang.Backups.Same, true);
        busy = false;
        Look();
    }

    async void Restore(Entry entry, string name, DateTimeOffset date)
    {
        busy = true;
        Redraw();
        await Bring(Shell, entry, name, date);
        busy = false;
        Look();
    }

    /// <summary>Puts saved settings back and says what happened. Also offered after going back a version.</summary>
    public static async Task Bring(Shell shell, Entry entry, string name, DateTimeOffset date)
    {
        int count = 0;
        if (await shell.Try(() => count = shell.Library.RestoreSettings(entry, name))) shell.Say(Lang.Backups.Restored(count, Ui.When(date)), true);
    }

    async void Pick(Entry entry)
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Backups.Pick });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } folder && await Shell.Try(() => Backups.Fits(folder, entry))) At(entry, Path.TrimEndingDirectorySeparator(folder));
    }

    void At(Entry entry, string? folder)
    {
        Library.Change(entry, c => c with { SettingsAt = folder });
        places = null;
        Look();
    }

    /// <summary>The way to this page, from the program's files or from the settings of the light version.</summary>
    public static Control Row(Shell shell, string id, DateTimeOffset? last) =>
        Ui.Setting(Lang.Backups.Name, last is { } when ? Lang.Backups.Last(Ui.When(when)) : Lang.Backups.None, Ui.Button(Lang.Backups.See, () => shell.Open(new BackupsPage(id))));
}
