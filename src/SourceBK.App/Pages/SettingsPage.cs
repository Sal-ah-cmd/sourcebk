using Avalonia.Controls;

namespace SourceBK;

/// <summary>The settings for everything. In the light version, those of the program are above them.</summary>
sealed class SettingsPage(string? id = null) : Page
{
    long? toolBytes;
    DateTimeOffset? last;
    readonly Dictionary<string, (long All, long Leftovers)> space = [];
    bool sure;

    public override string Title => Lang.Common.Settings;

    public override void Opened() => Measure();

    async void Measure()
    {
        List<Entry> programs = Library.Programs();
        Dictionary<string, (long, long)> sizes = [];
        long tools = await Task.Run(() =>
        {
            if (id != null) last = Backups.List(Library.Home.Program(id)).FirstOrDefault().About?.Date;
            foreach (Entry entry in programs) sizes[entry.Id] = (Library.Space(entry), Library.Building(entry.Folder));
            return Library.Tools.Installed().Sum(t => t.Bytes);
        });
        space.Clear();
        foreach ((string key, (long, long) size) in sizes) space[key] = size;
        toolBytes = tools;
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
                Ui.Setting(Lang.Preferences.Look, Lang.Preferences.LookAbout, Ui.Dropdown([(Lang.Preferences.EveryHour, 1), (Lang.Preferences.EverySixHours, 6), (Lang.Preferences.Daily, 24), (Lang.Preferences.Weekly, 168)], now.CheckHours, hours => Change(s => s with { CheckHours = hours }))),
                Ui.Setting(Lang.Preferences.Wait, Lang.Preferences.WaitAbout, Ui.Dropdown([(Lang.Preferences.NoWait, 0), (Lang.Preferences.OneDay, 1), (Lang.Preferences.ThreeDays, 3), (Lang.Preferences.OneWeek, 7)], now.WaitDays, days => Change(s => s with { WaitDays = days }))),
                Ui.Setting(Lang.Preferences.Notify, Lang.Preferences.NotifyAbout, Ui.Switch(Lang.Preferences.Notify, now.Notify, on => Change(s => s with { Notify = on }))),
                Ui.Setting(Lang.Preferences.Games, Lang.Preferences.GamesAbout, Ui.Switch(Lang.Preferences.Games, now.WaitForFullScreen, on => Change(s => s with { WaitForFullScreen = on }))),
            ]),
            Ui.Heading(Lang.Preferences.Appearance),
            Ui.Rows(
            [
                Ui.Setting(Lang.Preferences.Theme, null, Ui.Dropdown([(Lang.Preferences.LikeWindows, "system"), (Lang.Preferences.Light, "light"), (Lang.Preferences.Dark, "dark"), .. Look.Own(Library.Home).Select(t => (t.Name, t.Name))], now.Theme, name => { Change(s => s with { Theme = name }); Shell.Paint(); })),
                Ui.Setting(Lang.Preferences.ShowLibrary, Lang.Preferences.ShowLibraryAbout, Ui.Switch(Lang.Preferences.ShowLibrary, Shell.Full, ShowLibrary)),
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
            Ui.Heading(Lang.Preferences.Safety),
            Ui.Card(Ui.Column(12,
                Ui.Column(2, Ui.Text(Lang.Preferences.WhileBuilding, bold: true), Ui.Quiet(Lang.Preferences.WhileBuildingAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.Downloads, bold: true), Ui.Quiet(Lang.Preferences.DownloadsAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.Changes, bold: true), Ui.Quiet(Lang.Preferences.ChangesAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.BeforeInstall, bold: true), Ui.Quiet(Lang.Preferences.BeforeInstallAbout)),
                Ui.Column(2, Ui.Text(Lang.Preferences.NotProtected, bold: true), Ui.Quiet(Lang.Preferences.NotProtectedAbout)))),
            Ui.Heading(Lang.Preferences.About),
            Ui.Card(Ui.Column(4, Ui.Text($"SourceBK {SelfUpdate.Version}"), Ui.Quiet(SelfUpdate.On ? Lang.Preferences.SelfOn : Lang.Preferences.SelfOff, "Small"))));
        return Ui.Column(12, [.. parts]);
    }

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
        yield return Ui.Setting(Lang.Preferences.How, Lang.Preferences.HowAbout, Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(entry.Recipe))));
        yield return BackupsPage.Row(Shell, entry.Id, last);
        yield return Ui.Setting(Lang.Preferences.More, Lang.Preferences.MoreAbout, Ui.Button(Lang.Programs.Open, () => Shell.Open(new TabsPage(entry.Id, Part.Customize))));
        if (Rows.Again(entry, () => { Shell.Back(); Shell.Work.Start(entry, entry.Installed!.Version, true); }) is { } again) yield return again;
        yield return Rows.Uninstall(Shell, entry, sure, on => { sure = on; Redraw(); });
    }

    IEnumerable<Control> Space()
    {
        bool busy = Shell.Work.Busy;
        foreach (Entry entry in Shell.Programs)
        {
            (long all, long leftovers) = space.GetValueOrDefault(entry.Id);
            Button clear = Ui.Button(Lang.Preferences.ClearFiles, async () => { if (await Shell.Try(() => Library.Clear(entry.Folder))) Measure(); });
            clear.IsEnabled = !busy && leftovers > 0;
            yield return Ui.Setting(entry.Recipe.Name, toolBytes == null ? Lang.Preferences.Measuring : Lang.Preferences.Size(Ui.Size(all), leftovers > 0 ? Ui.Size(leftovers) : null), clear);
        }
        Button tools = Ui.Button(Lang.Common.Remove, async () => { if (await Shell.Try(() => Files.Delete(Library.Home.Tools))) Measure(); });
        tools.IsEnabled = !busy && toolBytes > 0;
        yield return Ui.Setting(Lang.Preferences.Tools, toolBytes == null ? Lang.Preferences.Measuring : Lang.Preferences.ToolsSize(Ui.Size(toolBytes.Value)), tools);
        bool empty = Shell.Programs.Count == 0 && !busy;
        yield return Ui.Setting(Lang.Preferences.Place, empty ? $"{Library.Home.Root}\n{Lang.Preferences.PlaceAbout}" : Library.Home.Root,
            Ui.Row(8, empty ? Ui.Button(Lang.Preferences.ChangePlace, () => Shell.Open(new SetupPage())) : null, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(Library.Home.Root))));
    }
}
