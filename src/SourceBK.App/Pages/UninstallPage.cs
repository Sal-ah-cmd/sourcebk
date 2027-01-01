using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>Asks what goes and what stays when a program is uninstalled. Nothing of the user's is ticked by itself.</summary>
sealed class UninstallPage(string id) : Page
{
    Parting what = new() { Choices = false };
    Facts? facts;
    bool busy;

    /// <summary>What there is to delete, once it's been looked at.</summary>
    sealed record Facts(long Program, long Build, long Saved, int Copies, List<string> Places, long Settings, List<string> Own, bool Icon, List<string> Sharing);

    public override string Title => Lang.Preferences.Uninstall(Library.Find(id, true)?.Recipe.Name ?? "");

    public override async void Opened()
    {
        if (Library.Find(id) is not { } entry) return;
        facts = await Task.Run(() =>
        {
            ProgramFolder f = entry.Folder;
            List<string> places = Backups.Places(entry);
            return new Facts(Files.Size(f.App) + Files.Size(f.Previous) + Files.Size(f.Fresh), Files.Size(f.Work) + Files.Size(f.Given), Files.Size(f.Backups), Backups.List(f).Count,
                places, places.Sum(Files.Size), Library.Theirs(entry), entry.Choices.Icon != null, Library.Sharing(entry));
        });
        Redraw();
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        static string Size(long? bytes) => bytes is { } known ? Ui.Size(known) : Lang.Preferences.Measuring;
        List<Control> rows =
        [
            Row(Lang.Parting.Program, null, Size(facts?.Program), true, null),
            Row(Lang.Parting.Shortcuts, null, "", true, null),
            Row(Lang.Parting.Builds, null, Size(facts?.Build), what.Build, on => what = what with { Build = on }),
            Row(facts?.Icon == true ? Lang.Parting.Choices : Lang.Parting.OnlyChoices, Lang.Parting.ChoicesAbout, "", what.Choices, on => what = what with { Choices = on }),
        ];
        if (facts is { Copies: > 0 } saved) rows.Add(Row(Lang.Parting.Saved, Lang.Parting.Copies(saved.Copies), Size(saved.Saved), what.Saved, on => what = what with { Saved = on }));
        // From here on, it's the user's. It goes to the Recycle Bin, and it's always said where it is.
        if (facts is { Places.Count: > 0, Sharing.Count: > 0 } shared) rows.Add(Row(Lang.Parting.Settings(name), $"{string.Join('\n', shared.Places)}\n{Lang.Installing.SharedWith(shared.Sharing)}", "", false, null, true));
        else if (facts is { Places.Count: > 0 } own) rows.Add(Row(Lang.Parting.Settings(name), $"{string.Join('\n', own.Places)}\n{Lang.Parting.Bin}", Size(own.Settings), what.Settings, on => what = what with { Settings = on }));
        if (facts is { Own.Count: > 0 } files) rows.Add(Row(Lang.Parting.Own(files.Own.Count), $"{string.Join(", ", files.Own.Take(4))}{(files.Own.Count > 4 ? ", ..." : "")}\n{Lang.Parting.Bin}", "", what.Own, on => what = what with { Own = on }));
        return Ui.Column(16, Ui.Column(4, Ui.Title(Lang.Parting.Title(name)), Ui.Quiet(Lang.Parting.About)), entry.Choices.HeldBy.Count == 0 ? null : Ui.Note(Ui.Text(Lang.Projects.Needs(name, entry.Choices.HeldBy), "Problem")), Ui.Rows(rows), entry.Kind == Kinds.Extension ? Ui.Text(Lang.Extensions.RemoveFirst) : null);
    }

    /// <summary>A tick, what it's about, and how much that is. Without anything to change, it always goes.</summary>
    static Grid Row(string name, string? about, string size, bool on, Action<bool>? changed, bool stays = false)
    {
        CheckBox tick = new() { IsChecked = on, IsEnabled = changed != null };
        AutomationProperties.SetName(tick, name);
        tick.IsCheckedChanged += (_, _) => changed?.Invoke(tick.IsChecked == true);
        Grid row = Ui.Sides(Ui.Beside(tick, Ui.Column(2, Ui.Text(name), about == null ? null : Ui.Quiet(about, "Small"))), Ui.Quiet(changed == null && size.Length == 0 && !stays ? Lang.Parting.Always : size, "Small"));
        row.Background = Avalonia.Media.Brushes.Transparent; // So that all of it can be clicked.
        if (changed != null) row.PointerPressed += (_, e) => { if (!e.Handled) tick.IsChecked = tick.IsChecked != true; };
        return row;
    }

    public override Control? Foot()
    {
        Button go = Ui.Button(Lang.Common.Uninstall, Remove, "main");
        go.IsEnabled = facts != null && !busy;
        return Ui.Sides(Ui.Text(""), Ui.Row(8, go, Ui.Button(Lang.Parting.Cancel, () => Shell.Back())));
    }

    async void Remove()
    {
        if (Shell.Work.Busy) { Shell.Say(Lang.Preferences.StillBuilding); return; }
        if (Library.Find(id) is not { } entry) return;
        string? left = null;
        busy = true;
        Redraw();
        bool done = await Shell.Try(() => left = Library.Remove(entry, what));
        busy = false;
        if (!done) { Redraw(); return; }
        Shell.Work.Clear(id);
        InBackground.Sync(Library);
        Shell.Home();
        Shell.Say(Lang.Preferences.Removed(entry.Recipe.Name, left) + (what.Choices ? "" : Lang.Parting.KeptChoices), true);
    }
}
