using Avalonia.Controls;

namespace SourceBK;

/// <summary>Every version that can be built. Picking one makes the program stay on it.</summary>
sealed class VersionsPage(string id) : Page
{
    const int Few = 15;
    List<string>? releases;
    string? trouble;
    bool all, betas;

    public override string Title => Lang.Picking.Title(Library.Find(id)?.Recipe.Name);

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
        if (Library.Find(id) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        if (trouble != null) return Without(entry);
        if (releases == null) return Ui.Quiet(Lang.Program.LookingForVersions);
        // Of a zip or a folder there's only what it is now, and the version before if that's still on this PC.
        List<string> shown = [.. releases.Where(r => betas || !Versions.IsBeta(r) || r == Library.Have(entry))];
        foreach (string mine in new[] { Library.Have(entry), Library.Had(entry) }.OfType<string>().Where(Versions.IsCode)) if (!shown.Contains(mine)) shown.Add(mine);
        string source = entry.Recipe.Source;
        bool git = !Address.Local(source) && !Address.Archive(source) && !entry.Choices.Makers, tagged = releases.Exists(Versions.IsRelease), code = entry.Choices.Code == true;
        List<string> held = entry.Choices.HeldBy; // The projects that need this version. Another one goes next to it then.
        List<Control> rows = [];
        foreach (string release in all ? shown : shown.Take(Few))
        {
            bool here = Library.Have(entry) == release, before = Library.Had(entry) == release;
            string about = here ? Lang.Picking.Installed : before ? Lang.Picking.Before : entry.Waiting?.Version == release ? Lang.Picking.Waiting : Versions.IsBeta(release) ? Lang.Picking.Beta : release == shown[0] ? Lang.Picking.Newest : "";
            if (git && Versions.IsCode(release)) about = Lang.Picking.Commit(about, Versions.Id(release)[..7]);
            Button? pick = here ? null : Ui.Button(before ? Lang.Picking.GoBack : entry.Choices.Makers ? Lang.Makers.Get : Lang.Picking.Build, () => Pick(entry, release));
            Button? both = here || entry.Installed == null || !git ? null : Ui.Button(held.Count > 0 ? Lang.Projects.Keep(Versions.IsCode(release) ? Lang.Installing.Code : Versions.Pretty(release)) : Lang.Installing.KeepBoth, () => Shell.Open(new BesidePage(id, Versions.IsCode(release) ? new(Picked.Commit, Versions.Id(release)[..7], release) : new(Picked.Release, Versions.Pretty(release), release))), "link");
            if (pick != null) Avalonia.Automation.AutomationProperties.SetName(pick, $"{pick.Content}, {Versions.Pretty(release)}");
            if (both != null) Avalonia.Automation.AutomationProperties.SetName(both, $"{both.Content}, {Versions.Pretty(release)}");
            rows.Add(Ui.Sides(Ui.Beside(new Border { MinWidth = 90, Child = Ui.Text(Versions.Pretty(release), bold: true) }, Ui.Quiet(about, "Small")), both == null ? pick : Ui.Row(12, both, held.Count > 0 && !before ? null : pick)));
        }
        Control? stays = held.Count > 0 && entry.Installed != null ? Ui.Note(Ui.Text(Lang.Projects.Holds(held, Versions.Pretty(entry.Installed.Version)))) : entry.Choices.Version is { } picked ? Ui.Note(Ui.Sides(Ui.Text(Lang.Picking.Stays(entry.Recipe.Name, Versions.Pretty(picked))), Ui.Button(Lang.Picking.Follow, () =>
        {
            Library.Change(entry, c => c with { Version = null });
            Redraw();
        }))) : null;
        if (stays == null && code && entry.Choices.Branch is { } branch) stays = Ui.Note(Ui.Sides(Ui.Text(Lang.Picking.Followed(entry.Recipe.Name, branch)), Ui.Button(tagged ? Lang.Picking.BackToReleases : Lang.Picking.BackToMain, () => Follow(entry, false))));
        List<Control> choices = [];
        if (tagged) choices.Add(Ui.Setting(Lang.Picking.Betas, Lang.Picking.BetasAbout, Ui.Switch(Lang.Picking.Betas, betas, on => { betas = on; Redraw(); })));
        if (Host != null && tagged && !code && Rows.Betas(Library, entry, Lang.Tabs.Betas, Lang.Tabs.BetasAbout) is { } follow) choices.Add(follow);
        if (git && entry.Choices.Branch == null && (Library.TakesCode(entry.Recipe) && tagged || code)) choices.Add(Ui.Setting(Lang.Picking.Code, Lang.Picking.CodeAbout, Ui.Switch(Lang.Picking.Code, code, on => Follow(entry, on))));
        string? why = Address.Folder(source) ? Lang.Picking.OneFolder : entry.Choices.Makers ? Lang.Makers.Mark1 : !git ? Lang.Picking.OneFile : !tagged ? Lang.Picking.NoReleases : null;
        return Ui.Column(16, stays, why == null ? null : Ui.Quiet(why), choices.Count > 0 ? Ui.Rows(choices) : null, FixesPart.Body(Shell, entry, Redraw, Done),
            git ? Ui.Flow(Ui.Button(Lang.Picking.Other, () => Shell.Open(new PickPage(id))), !Library.Fixable(entry) ? null : Ui.Button(Lang.Fixes.Add, () => Shell.Open(new AddFixPage(id)))) : null, Ui.Rows(rows),
            !all && shown.Count > Few ? Ui.Button(Lang.Picking.ShowAll(shown.Count), () => { all = true; Redraw(); }) : null);
    }

    /// <summary>The project can't be reached. What's left are the versions that are on this PC.</summary>
    StackPanel Without(Entry entry)
    {
        List<Control> rows = [];
        foreach (string release in Library.OnThisPc(entry))
        {
            bool here = Library.Have(entry) == release, before = Library.Had(entry) == release;
            Button go = Ui.Button(here ? Lang.Preferences.BuildAgain : before ? Lang.Picking.GoBack : Lang.Picking.Build, () =>
            {
                if (!here) Library.Change(entry, c => c with { Version = release });
                Done();
                Shell.Work.Start(entry, release, here);
            });
            Avalonia.Automation.AutomationProperties.SetName(go, $"{go.Content}, {Versions.Pretty(release)}");
            rows.Add(Ui.Sides(Ui.Beside(new Border { MinWidth = 90, Child = Ui.Text(Versions.Pretty(release), bold: true) }, Ui.Quiet(here ? Lang.Picking.InstalledKept : before ? Lang.Picking.Before : Lang.Picking.Waiting, "Small")), go));
        }
        return Ui.Column(16, Ui.Note(Ui.Text(trouble!)), rows.Count == 0 ? null : Ui.Heading(Lang.Picking.OnThisPc), rows.Count == 0 ? null : Ui.Rows(rows));
    }

    async void Follow(Entry entry, bool code)
    {
        Library.Follow(entry, code);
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
        Done();
        Shell.Work.Start(entry, release);
    }
}
