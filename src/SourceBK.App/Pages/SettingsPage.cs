using Avalonia.Controls;

namespace SourceBK;

sealed class SettingsPage(string? id = null) : Page
{
    long? toolBytes;
    readonly Dictionary<string, (long All, long Leftovers)> space = [];
    bool sure;

    public override string Title => "Settings";

    public override void Opened() => Measure();

    async void Measure()
    {
        List<Entry> programs = Library.Programs();
        Dictionary<string, (long, long)> sizes = [];
        long tools = await Task.Run(() =>
        {
            foreach (Entry entry in programs) sizes[entry.Id] = (Library.Space(entry), Library.Size(entry.Folder.Work));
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
        if (entry != null) parts.AddRange(Ui.Heading(entry.Recipe.Name), Ui.Rows(About(entry)));
        parts.AddRange(
            Ui.Heading("Updates"),
            Ui.Rows(
            [
                Ui.Setting("Update automatically", "For every program that doesn't say otherwise.", Ui.Switch("Update automatically", now.Auto, on => Change(s => s with { Auto = on }))),
                Ui.Setting("Look for new versions", "Windows starts the check. Nothing runs in between.", Ui.Dropdown([("Every hour", 1), ("Every 6 hours", 6), ("Once a day", 24), ("Once a week", 168)], now.CheckHours, hours => Change(s => s with { CheckHours = hours }))),
                Ui.Setting("Wait before installing", "Time for others to notice a broken or tampered version. Updating by hand never waits.", Ui.Dropdown([("Don't wait", 0), ("1 day", 1), ("3 days", 3), ("A week", 7)], now.WaitDays, days => Change(s => s with { WaitDays = days }))),
                Ui.Setting("Notifications", "When something was installed, or couldn't be.", Ui.Switch("Notifications", now.Notify, on => Change(s => s with { Notify = on }))),
                Ui.Setting("Not during games", "Waits while something runs in full screen.", Ui.Switch("Not during games", now.WaitForFullScreen, on => Change(s => s with { WaitForFullScreen = on }))),
            ]),
            Ui.Heading("Look"),
            Ui.Rows(
            [
                Ui.Setting("Theme", null, Ui.Dropdown([("Like Windows", "system"), ("Light", "light"), ("Dark", "dark"), .. Look.Own(Library.Home).Select(t => (t.Name, t.Name))], now.Theme, name => { Change(s => s with { Theme = name }); Shell.Paint(); })),
                Ui.Setting("Your own theme", "Colors, corners, spacing, text size and font.", Ui.Button("Customize", () => Shell.Open(new ThemePage()))),
            ]),
            Ui.Heading("Building"),
            Ui.Rows(
            [
                Ui.Setting("Processor", "For updates in the background. Building by hand uses all of it.", Ui.Dropdown([("Light", "light"), ("Balanced", "balanced"), ("Full", "full")], now.Processor, use => Change(s => s with { Processor = use }))),
                Ui.Setting("Keep build files", "Updates are quicker, because only what changed is compiled again. Takes more space.", Ui.Switch("Keep build files", now.KeepBuildFiles, on => Change(s => s with { KeepBuildFiles = on }))),
                Ui.Setting("Shortcuts on the desktop", "The Start menu always gets one.", Ui.Switch("Shortcuts on the desktop", now.DesktopShortcuts, on => { Change(s => s with { DesktopShortcuts = on }); Library.Shortcuts(); })),
            ]),
            Ui.Heading("Space"), Ui.Rows(Space()),
            Ui.Heading("Safety"),
            Ui.Card(Ui.Column(12,
                Ui.Column(2, Ui.Text("While building", bold: true), Ui.Quiet("Each program is locked into its own folder, without internet. It can't reach your files, your passwords or other programs.")),
                Ui.Column(2, Ui.Text("What it downloads", bold: true), Ui.Quiet("Tools and extra files are only used if their fingerprint is the expected one. Tools are checked again before every build.")),
                Ui.Column(2, Ui.Text("Before it installs", bold: true), Ui.Quiet("The new version has to pass a small test and a Windows Defender scan. The version before stays, so you can go back.")),
                Ui.Column(2, Ui.Text("What isn't protected", bold: true), Ui.Quiet("Once installed, a program runs like any other, with access to your files. If a project itself turns bad, no sandbox changes that. Only build projects you trust.")))),
            Ui.Heading("About"),
            Ui.Card(Ui.Column(4, Ui.Text($"SourceBK {SelfUpdate.Version}"), Ui.Quiet(SelfUpdate.On ? "Keeps itself current. Updates have to be signed." : "This copy doesn't update itself yet.", "Small"))));
        return Ui.Column(12, [.. parts]);
    }

    IEnumerable<Control> About(Entry entry)
    {
        string name = entry.Recipe.Name;
        bool busy = Shell.Work.Busy;
        foreach ((string key, Option option) in entry.Recipe.Options)
            yield return Ui.Setting(option.Label, "Takes effect with the next build.", Ui.Switch(option.Label, entry.Choices.Options.GetValueOrDefault(key, option.Default), on => Library.Change(entry, c => c with { Options = new(c.Options) { [key] = on } })));
        if (!Address.Local(entry.Recipe.Source) && !Address.Archive(entry.Recipe.Source)) yield return Ui.Setting("Betas", "Also follow early versions, which may still have problems.", Ui.Switch("Betas", entry.Choices.Betas, on => Library.Change(entry, c => c with { Betas = on, Checked = null })));
        yield return Ui.Setting("How it's built", "Everything that gets downloaded and run.", Ui.Button("See the steps", () => Shell.Open(new StepsPage(entry.Recipe))));
        if (entry.Installed != null)
        {
            Button again = Ui.Button("Build it again", () => { Shell.Back(); Shell.Work.Start(entry, entry.Installed.Version, true); });
            again.IsEnabled = !busy;
            yield return Ui.Setting("Build again", "For example after changing something above.", again);
        }
        if (!sure) yield return Ui.Setting($"Uninstall {name}", "Your own files are kept, also those saved in its folder.", Ui.Button("Uninstall", () => { sure = true; Redraw(); }));
        else
            yield return Ui.Sides(Ui.Text($"Remove {name} from this PC?", bold: true), Ui.Row(8, Ui.Button("Keep it", () => { sure = false; Redraw(); }), Ui.Button("Uninstall", () => Remove(entry), "main")));
    }

    async void Remove(Entry entry)
    {
        string? left = null;
        if (Shell.Work.Busy) { Shell.Say("Something is being built. Try again when it's done."); return; }
        if (!await Shell.Try(() => left = Library.Remove(entry))) return;
        Shell.Work.Clear();
        InBackground.Sync(Library);
        Shell.Home();
        if (left != null) Shell.Say($"{entry.Recipe.Name} was removed. Files you had saved in its folder are still in {left}");
    }

    IEnumerable<Control> Space()
    {
        bool busy = Shell.Work.Busy;
        foreach (Entry entry in Library.Programs())
        {
            (long all, long leftovers) = space.GetValueOrDefault(entry.Id);
            Button clear = Ui.Button("Clear build files", async () => { if (await Shell.Try(() => Files.Delete(entry.Folder.Work))) Measure(); });
            clear.IsEnabled = !busy && leftovers > 0;
            yield return Ui.Setting(entry.Recipe.Name, toolBytes == null ? "Measuring..." : Ui.Size(all) + (leftovers > 0 ? $", including {Ui.Size(leftovers)} of build files" : ""), clear);
        }
        Button tools = Ui.Button("Remove", async () => { if (await Shell.Try(() => Files.Delete(Library.Home.Tools))) Measure(); });
        tools.IsEnabled = !busy && toolBytes > 0;
        yield return Ui.Setting("Build tools", toolBytes == null ? "Measuring..." : $"{Ui.Size(toolBytes.Value)}, shared by all programs. Downloaded again when needed.", tools);
        yield return Ui.Setting("Everything", Library.Home.Root, Ui.Button("Open the folder", () => Shell.Show(Library.Home.Root)));
    }
}
