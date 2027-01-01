using Avalonia.Controls;

namespace SourceBK;

/// <summary>The settings for everything. In the light version, those of the program are above them.</summary>
sealed class SettingsPage(string? id = null) : Page
{
    long? all;
    DateTimeOffset? last;

    public override string Title => Lang.Common.Settings;

    public override void Opened() => Measure();

    async void Measure()
    {
        all = await Task.Run(() =>
        {
            if (id != null) last = Backups.List(Library.Home.Program(id)).FirstOrDefault().About?.Date;
            return Storage.Measure(Library).All;
        });
        Redraw();
    }

    void Change(Func<Settings, Settings> change)
    {
        Library.Settings = change(Library.Settings);
        InBackground.Sync(Library);
    }

    public override Control Body()
    {
        Settings now = Library.Settings;
        Entry? entry = id == null ? null : Library.Find(id);
        List<Control?> parts = [];
        if (id != null && entry == null) return Ui.Text(Lang.Common.NotHere);
        if (entry != null) parts.AddRange(Ui.Heading(entry.Recipe.Name), Ui.Rows(About(entry)));
        if (Shell.Full) parts.Add(Ui.Title(Lang.Common.Settings));
        parts.AddRange(
            Ui.Heading(Lang.Preferences.Updates),
            Ui.Rows(
            [
                Ui.Setting(Lang.Program.Auto, Lang.Preferences.AutoAbout, Ui.Switch(Lang.Program.Auto, now.Auto, on => Change(s => s with { Auto = on }))),
                Ui.Setting(Lang.Preferences.Look, Lang.Preferences.LookAbout, Ui.Dropdown([(Lang.Preferences.EveryHour, 1), (Lang.Preferences.EverySixHours, 6), (Lang.Preferences.Daily, 24), (Lang.Preferences.Weekly, 168), (Lang.History.Never, 0)], now.CheckHours, hours => Change(s => s with { CheckHours = hours }))),
                Ui.Setting(Lang.Preferences.Wait, Lang.Preferences.WaitAbout, Ui.Dropdown([(Lang.Preferences.NoWait, 0), (Lang.Preferences.OneDay, 1), (Lang.Preferences.ThreeDays, 3), (Lang.Preferences.OneWeek, 7)], now.WaitDays, days => Change(s => s with { WaitDays = days }))),
                Ui.Setting(Lang.Preferences.Offer, Lang.Preferences.OfferAbout, Ui.Switch(Lang.Preferences.Offer, now.OfferPrevious, on => Change(s => s with { OfferPrevious = on }))),
                Ui.Setting(Lang.Preferences.Notify, Lang.Preferences.NotifyAbout, Ui.Switch(Lang.Preferences.Notify, now.Notify, on => Change(s => s with { Notify = on }))),
                Ui.Setting(Lang.Preferences.FullScreen, Lang.Preferences.FullScreenAbout, Ui.Switch(Lang.Preferences.FullScreen, now.WaitForFullScreen, on => Change(s => s with { WaitForFullScreen = on }))),
                Ui.Setting(Lang.Preferences.When, Lang.Preferences.WhenAbout(now.BuildWhen), Ui.Dropdown([(Lang.Preferences.AnyTime, Moment.Any), (Lang.Preferences.AtNight, Moment.Night), (Lang.Preferences.WhileAway, Moment.Idle)], now.BuildWhen, when => { Change(s => s with { BuildWhen = when }); Redraw(); })),
                .. now.BuildWhen != Moment.Night ? [] : new Control[] { Ui.Setting(Lang.Preferences.Night, Lang.Preferences.NightAbout, Ui.Row(8, Hour(Lang.Preferences.NightFrom, now.NightFrom, h => Change(s => s with { NightFrom = h })), Ui.Text("–"), Hour(Lang.Preferences.NightTo, now.NightTo, h => Change(s => s with { NightTo = h })))) },
                Ui.Setting(Lang.Preferences.Hotspot, Lang.Preferences.HotspotAbout, Ui.Switch(Lang.Preferences.Hotspot, now.WaitForHotspot, on => Change(s => s with { WaitForHotspot = on }))),
            ]),
            Ui.Heading(Lang.Preferences.Appearance),
            Ui.Rows(
            [
                Ui.Setting(Lang.Preferences.Theme, HighContrast.Now == null ? null : Lang.Preferences.Contrast, Ui.Dropdown([(Lang.Preferences.LikeWindows, "system"), (Lang.Preferences.Light, "light"), (Lang.Preferences.Dark, "dark"), .. Look.Own(Library.Home).Select(t => (t.Name, t.Name))], now.Theme, name => { Change(s => s with { Theme = name }); Shell.Paint(); })),
                Ui.Setting(Lang.Preferences.ShowLibrary, Lang.Preferences.ShowLibraryAbout, Ui.Switch(Lang.Preferences.ShowLibrary, Shell.Full, ShowLibrary)),
                Ui.Setting(Lang.Sorting.All, Lang.Sorting.Change, Ui.Button(Lang.Sorting.Edit, () => Shell.Open(new CategoriesPage()))),
                Ui.Setting(Lang.Preferences.OwnTheme, Lang.Preferences.OwnThemeAbout, Ui.Button(Lang.Preferences.Customize, () => Shell.Open(new ThemePage()))),
            ]),
            Ui.Heading(Lang.Preferences.Building),
            Ui.Rows(
            [
                Ui.Setting(Lang.Preferences.Processor, Lang.Preferences.ProcessorAbout, Ui.Dropdown([(Lang.Preferences.UseLight, "light"), (Lang.Preferences.UseBalanced, "balanced"), (Lang.Preferences.UseFull, "full")], now.Processor, use => Change(s => s with { Processor = use }))),
                Ui.Setting(Lang.Preferences.KeepFiles, Lang.Preferences.KeepFilesAbout, Ui.Switch(Lang.Preferences.KeepFiles, now.KeepBuildFiles, on => Change(s => s with { KeepBuildFiles = on }))),
                Ui.Setting(Lang.Preferences.Desktop, Lang.Preferences.DesktopAbout, Ui.Switch(Lang.Preferences.Desktop, now.DesktopShortcuts, on => { Change(s => s with { DesktopShortcuts = on }); Library.Shortcuts(); })),
            ]),
            Ui.Heading(Lang.Preferences.Space), Ui.Rows(Space()),
            Ui.Heading(Lang.History.Title), Ui.Rows([Ui.Setting(Lang.History.Title, Lang.History.About, Ui.Button(Lang.History.Open, () => Shell.Open(new HistoryPage())))]),
            Ui.Heading(Lang.Taking.Title),
            Ui.Rows([Ui.Setting(Lang.Taking.Save, Lang.Taking.About, Ui.Button(Lang.Taking.Save, () => Shell.Open(new SavePage()))), Ui.Setting(Lang.Taking.Bring, Lang.Taking.BringAbout, Ui.Button(Lang.Taking.Choose, () => Shell.Open(new BringPage())))]),
            Ui.Heading(Lang.Preferences.Safety), Rows.AppControl(Shell),
            Ui.Rows([Ui.Setting(Lang.Odd.Setting, Lang.Odd.SettingAbout, Ui.Switch(Lang.Odd.Setting, now.CheckFiles, on => Change(s => s with { CheckFiles = on }))),
                Ui.Setting(Lang.Holes.Setting, Lang.Holes.SettingAbout, Ui.Switch(Lang.Holes.Setting, now.KnownProblems, on => { Change(s => s with { KnownProblems = on }); Library.Compare(); }))]),
            Ui.Card(Ui.Column(12,
                Ui.Column(2, Ui.Text(Lang.Preferences.WhileBuilding, bold: true), Ui.Quiet(Lang.Preferences.WhileBuildingAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.Downloads, bold: true), Ui.Quiet(Lang.Preferences.DownloadsAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.Changes, bold: true), Ui.Quiet(Lang.Preferences.ChangesAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.BeforeInstall, bold: true), Ui.Quiet(Lang.Preferences.BeforeInstallAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.NotProtected, bold: true), Ui.Quiet(Lang.Preferences.NotProtectedAbout)))),
            now.Drives.Count == 0 ? null : Ui.Rows(now.Drives.Select(d => Ui.Setting(d.Value, Lang.Preferences.Allowed, Ui.Button(Lang.Preferences.NotAnymore, () => { Library.Allow(new("", d.Value, d.Key), false); Redraw(); })))),
            Ui.Heading(Lang.Preferences.About),
            Ui.Card(Ui.Column(4, Ui.Text($"SourceBK {SelfUpdate.Version}"), Ui.Quiet(SelfUpdate.On ? Lang.Preferences.SelfOn : Lang.Preferences.SelfOff, "Small"))));
        return Ui.Column(12, [.. parts]);
    }

    static ComboBox Hour(string name, int now, Action<int> pick) => Ui.Small(name, [.. Enumerable.Range(0, 24).Select(h => (new TimeOnly(h, 0).ToString("h tt", System.Globalization.CultureInfo.InvariantCulture), h))], now, pick);

    /// <summary>The page stays, with or without the sidebar next to it.</summary>
    void ShowLibrary(bool on)
    {
        Change(s => s with { Library = on });
        Shell.Home();
        if (on) Shell.Go(Tab.Settings); else Shell.Open(new SettingsPage());
    }

    IEnumerable<Control> About(Entry entry)
    {
        foreach (Control option in Rows.Options(Library, entry)) yield return option;
        if (Rows.Betas(Library, entry, Lang.Preferences.Betas, Lang.Preferences.BetasAbout) is { } betas) yield return betas;
        if (entry.Recipe.For(Library.System) != null) yield return Ui.Setting(Lang.Preferences.How, Lang.Preferences.HowAbout, Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(entry.Recipe))));
        yield return BackupsPage.Row(Shell, entry.Id, last);
        yield return Ui.Setting(Lang.Preferences.More, Lang.Preferences.MoreAbout, Ui.Button(Lang.Programs.Open, () => Shell.Open(new TabsPage(entry.Id, Part.Customize))));
        if (Rows.Again(entry, () => { Shell.Back(); Shell.Work.Start(entry, entry.Installed!.Version, true); }) is { } again) yield return again;
        yield return Rows.Uninstall(Shell, entry);
    }

    IEnumerable<Control> Space()
    {
        yield return Ui.Setting(Lang.Storage.Title, all is { } bytes ? Lang.Storage.Used(Ui.Size(bytes), Library.Settings.SpaceLimit) : Lang.Preferences.Measuring, Ui.Button(Lang.Storage.Open, () => Shell.Open(new StoragePage())));
        bool empty = Shell.Programs.Count == 0 && !Shell.Work.Busy;
        yield return Ui.Setting(Lang.Preferences.Place, empty ? $"{Library.Home.Root}\n{Lang.Preferences.PlaceAbout}" : Library.Home.Root,
            Ui.Row(8, empty ? Ui.Button(Lang.Preferences.ChangePlace, () => Shell.Open(new SetupPage())) : null, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(Library.Home.Root))));
    }
}
