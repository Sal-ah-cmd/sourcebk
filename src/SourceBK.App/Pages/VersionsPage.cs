using Avalonia.Controls;

namespace SourceBK;

/// <summary>Every version that can be built. Picking one makes the program stay on it.</summary>
sealed class VersionsPage(string id) : Page
{
    const int Few = 15;
    List<string>? releases;
    string? trouble;
    bool all, betas;

    public override string Title => $"Versions of {Library.Find(id)?.Recipe.Name}";

    public override async void Opened()
    {
        if (Library.Find(id) is not { } entry) return;
        betas = entry.Choices.Betas;
        try { releases = (await Task.Run(() => Library.Look(entry))).Releases; }
        catch (Problem ex) { trouble = ex.Message; }
        Redraw();
    }

    public override Control Body()
    {
        if (Library.Find(id) is not { } entry) return Ui.Text("This program isn't in the library anymore.");
        if (trouble != null) return Ui.Note(Ui.Text(trouble));
        if (releases == null) return Ui.Quiet("Looking for versions...");
        // Of a zip or a folder there's only what it is now, and the version before if that's still on this PC.
        List<string> shown = [.. releases.Where(r => betas || !Versions.IsBeta(r) || r == entry.Installed?.Version)];
        foreach (string mine in new[] { entry.Installed?.Version, entry.Previous?.Version }.OfType<string>().Where(Versions.IsCode)) if (!shown.Contains(mine)) shown.Add(mine);
        string source = entry.Recipe.Source;
        bool git = !Address.Local(source) && !Address.Archive(source), tagged = releases.Exists(Versions.IsRelease), code = entry.Choices.Code == true;
        List<Control> rows = [];
        foreach (string release in all ? shown : shown.Take(Few))
        {
            bool here = entry.Installed?.Version == release, before = entry.Previous?.Version == release;
            string about = here ? "Installed" : before ? "The one before. Still here, so it goes back in seconds." : entry.Waiting?.Version == release ? "Built. Goes in when you close the program." : Versions.IsBeta(release) ? "Beta" : release == shown[0] ? "The newest" : "";
            if (git && Versions.IsCode(release)) about = $"{(about.Length > 0 ? about.TrimEnd('.') + ". " : "")}Commit {Versions.Id(release)[..7]}.";
            Button? pick = here ? null : Ui.Button(before ? "Go back" : "Build", () => Pick(entry, release));
            if (pick != null) pick.IsEnabled = !Shell.Work.Busy;
            rows.Add(Ui.Sides(Ui.Row(16, new Border { MinWidth = 90, Child = Ui.Text(Versions.Pretty(release), bold: true) }, Ui.Quiet(about, "Small")), pick));
        }
        Control? stays = entry.Choices.Version is { } picked ? Ui.Note(Ui.Sides(Ui.Text($"{entry.Recipe.Name} stays on {Versions.Pretty(picked)}, because you picked it."), Ui.Button("Follow the newest", () =>
        {
            Library.Change(entry, c => c with { Version = null });
            Redraw();
        }))) : null;
        List<Control> choices = [];
        if (tagged) choices.Add(Ui.Setting("Show betas", "Early versions, which may still have problems.", Ui.Switch("Show betas", betas, on => { betas = on; Redraw(); })));
        if (git && Library.TakesCode(entry.Recipe) && (tagged || code)) choices.Add(Ui.Setting("Newest code instead of releases", "What the makers are working on right now. It can be broken.", Ui.Switch("Newest code instead of releases", code, on => Follow(entry, on))));
        string? why = Address.Folder(source) ? "SourceBK builds the folder as it is right now." : !git ? "There's one version, the file as it is right now." : !tagged ? "This project has no releases, so SourceBK follows its newest code." : null;
        return Ui.Column(16, stays, why == null ? null : Ui.Quiet(why), choices.Count > 0 ? Ui.Rows(choices) : null, Ui.Rows(rows),
            !all && shown.Count > Few ? Ui.Button($"Show all {shown.Count}", () => { all = true; Redraw(); }) : null);
    }

    async void Follow(Entry entry, bool code)
    {
        Library.Change(entry, c => c with { Code = code ? true : null, Version = null });
        releases = null;
        Redraw();
        try { releases = (await Task.Run(() => Library.Look(Library.Find(id)!))).Releases; }
        catch (Problem ex) { trouble = ex.Message; }
        Redraw();
    }

    void Pick(Entry entry, string release)
    {
        bool newest = release == Versions.Latest(releases!, entry.Choices.Betas);
        entry = Library.Change(entry, c => c with { Version = newest ? null : release });
        Shell.Back();
        Shell.Work.Start(entry, release);
    }
}
