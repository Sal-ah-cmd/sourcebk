using Avalonia.Controls;

namespace SourceBK;

/// <summary>Settings and menus of one program that show up on more than one page.</summary>
static class Rows
{
    public static IEnumerable<Control> Options(Library library, Entry entry)
    {
        foreach ((string key, Option option) in entry.Recipe.Options)
            yield return Ui.Setting(option.Label, Lang.Preferences.NextBuild, Ui.Switch(option.Label, entry.Choices.Options.GetValueOrDefault(key, option.Default), on => library.Change(entry, c => c with { Options = new(c.Options) { [key] = on } })));
    }

    /// <summary>Only something that comes in versions can have early ones.</summary>
    public static Control? Betas(Library library, Entry entry, string name, string about) => Address.Local(entry.Recipe.Source) || Address.Archive(entry.Recipe.Source) ? null
        : Ui.Setting(name, about, Ui.Switch(name, entry.Choices.Betas, on => library.Change(entry, c => c with { Betas = on, Checked = null })));

    public static Control? Again(Entry entry, Action go) => entry.Installed == null || !Library.Ours(entry, entry.Installed) ? null : entry.Installed.File != null ? Ui.Setting(Lang.Makers.Again, Lang.Makers.AgainAbout, Ui.Button(Lang.Makers.Again, go)) : Ui.Setting(Lang.Preferences.Again, entry.Recipe.Options.Count > 0 ? Lang.Preferences.AgainAbout : Lang.Preferences.AgainPlain, Ui.Button(Lang.Preferences.BuildAgain, go));

    /// <summary>Leads to the window that asks what goes and what stays.</summary>
    public static Control Uninstall(Shell shell, Entry entry) => Ui.Setting(Lang.Preferences.Uninstall(entry.Recipe.Name), Lang.Preferences.UninstallAbout, Ui.Button(Lang.Common.Uninstall, () => shell.Open(new UninstallPage(entry.Id))));

    /// <summary>Says so if the drive with the library is almost full. Null if it isn't.</summary>
    public static Control? Low(Shell shell, Usage? usage = null)
    {
        if (Storage.Short(shell.Library.Home) is not { } free) return null;
        string title = Lang.Storage.Low(Ui.Size(free), Storage.Drive(shell.Library.Home));
        return usage != null ? Ui.Note(Ui.Heading(title), Ui.Text(Lang.Storage.LowAbout(Ui.Size(usage.OfBuilds)))) : Ui.Note(Ui.Ends(Ui.Heading(title), Ui.Button(Lang.Storage.Look, () => shell.Open(new StoragePage()))));
    }

    /// <summary>Says so if Windows would block what gets built. Null if it doesn't.</summary>
    public static Control? AppControl(Shell shell) => SourceBK.AppControl.On ? Ui.Note(Ui.Heading(Lang.Check.AppControlTitle), Ui.Text(Lang.Check.AppControl), Ui.Text(Lang.Check.AppControlWhere), Ui.Flow(Ui.Button(Lang.Check.OpenSecurity, () => shell.Show("windowsdefender:"))))
        : SourceBK.AppControl.Watching ? Ui.Quiet(Lang.Check.AppControlWatches, "Small") : null;

    /// <summary>What a running build stands still for, and how it can go on. Null while it runs.</summary>
    public static Control? Standing(Shell shell) => shell.Library.Held is not { Count: > 0 } drives ? null
        : Ui.Note(Ui.Heading(Lang.Check.Standing(drives)), Ui.Text(Lang.Check.StandingAbout(drives.Count)), Ui.Flow(Ui.Button(Lang.Check.GoOn, () => shell.Library.GoOn()), Allow(shell, drives, () => { })));

    /// <summary>What to do about a drive before anything is built.</summary>
    public static Control? Unplug(Shell shell, IReadOnlyList<OpenDrive> drives, Action then) => drives.Count == 0 ? null
        : Ui.Note(Ui.Heading(Lang.Check.Unplug(drives)), Ui.Text(Lang.Check.UnplugAbout(drives.Count)), Ui.Flow(Allow(shell, drives, then)));

    static Button Allow(Shell shell, IReadOnlyList<OpenDrive> drives, Action then) => Ui.Button(Lang.Check.AllowDrive(drives.Count), () => { foreach (OpenDrive drive in drives) shell.Library.Allow(drive); then(); });

    /// <summary>The "…" of a program, in the library and on its own page.</summary>
    public static Button Menu(Shell shell, Shelved one, Action<Part> show, bool page = false)
    {
        Entry entry = one.Entry;
        List<(string, Action)?> items = [];
        if (!page && entry.Installed != null && one.Status is not (Status.UpToDate or Status.NewerOut or Status.Pinned or Status.Ready)) items.Add((Lang.Kind.OpenFor(entry.Kind), () => Open(shell, entry)));
        if (one.Status == Status.NewerOut) items.Add((Lang.Program.UpdateNow, () => shell.Work.Start(entry)));
        if (!page) items.Add((Lang.Program.Versions, () => show(Part.Versions)));
        items.Add((Lang.Shelf.ChangeIcon, () => show(Part.Customize)));
        if (Say.Tell(shell, entry) is { } news) items.Add((Lang.Program.WhatsNew, news));
        if (entry.Installed != null) items.Add((Lang.Common.OpenFolder, () => shell.Show(entry.Folder.App)));
        items.Add((Lang.History.Title, () => shell.Open(new HistoryPage(entry.Id))));
        items.Add(null);
        items.Add((Lang.Common.Uninstall, () => shell.Open(new UninstallPage(entry.Id))));
        return Ui.Menu(Lang.Shelf.More(entry.Recipe.Name), items);
    }

    /// <summary>Starts a program. If a finished build waits for it, that goes in first.</summary>
    public static async void Open(Shell shell, Entry entry)
    {
        // These have a page of their own for it: an extension that isn't in a browser yet, the places of an add-on, and what a font looks like.
        if (entry.Kind is Kinds.AddOn or Kinds.Font || entry.Kind == Kinds.Extension && await Task.Run(() => Extensions.Loaded(entry).Count == 0))
        {
            shell.Where(entry);
            return;
        }
        bool odd = false, unopened = false;
        await shell.Try(() =>
        {
            if (entry.Waiting != null) shell.Library.Swap(entry);
            try { shell.Library.Open(shell.Library.Find(entry.Id)!); }
            catch (NotOurs) { odd = true; }
            catch (NothingOpens) { unopened = true; }
        });
        if (unopened) shell.Where(entry); // Where it's picked.
        if (odd) { shell.Program(entry.Id); shell.Say(null); } // Its page says what's odd, and what to do about it.
    }
}
