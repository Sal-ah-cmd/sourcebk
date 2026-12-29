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

    public static Control? Again(Entry entry, Action go) => entry.Installed == null ? null : Ui.Setting(Lang.Preferences.Again, entry.Recipe.Options.Count > 0 ? Lang.Preferences.AgainAbout : Lang.Preferences.AgainPlain, Ui.Button(Lang.Preferences.BuildAgain, go));

    /// <summary>Uninstalling takes two presses. The second one says what it's about.</summary>
    public static Control Uninstall(Shell shell, Entry entry, bool sure, Action<bool> ask)
    {
        string name = entry.Recipe.Name;
        return !sure ? Ui.Setting(Lang.Preferences.Uninstall(name), Lang.Preferences.UninstallAbout, Ui.Button(Lang.Common.Uninstall, () => ask(true)))
            : Ui.Sides(Ui.Text(Lang.Preferences.Sure(name), bold: true), Ui.Row(8, Ui.Button(Lang.Preferences.Keep, () => ask(false)), Ui.Button(Lang.Common.Uninstall, () => Remove(shell, entry), "main")));
    }

    static async void Remove(Shell shell, Entry entry)
    {
        string? left = null;
        if (shell.Work.Busy) { shell.Say(Lang.Preferences.StillBuilding); return; }
        if (!await shell.Try(() => left = shell.Library.Remove(entry))) return;
        shell.Work.Clear(entry.Id);
        InBackground.Sync(shell.Library);
        shell.Home();
        if (left != null) shell.Say(Lang.Preferences.Removed(entry.Recipe.Name, left));
    }

    /// <summary>The "…" of a program, in the library and on its own page.</summary>
    public static Button Menu(Shell shell, Shelved one, Action<Part> show, Action uninstall, bool page = false)
    {
        Entry entry = one.Entry;
        List<(string, Action)?> items = [];
        if (!page && entry.Installed != null && one.Status is not (Status.UpToDate or Status.NewerOut or Status.Pinned or Status.Ready)) items.Add((Lang.Programs.Open, () => Open(shell, entry)));
        if (one.Status == Status.NewerOut) items.Add((Lang.Program.UpdateNow, () => shell.Work.Start(entry)));
        if (!page) items.Add((Lang.Program.Versions, () => show(Part.Versions)));
        items.Add((Lang.Shelf.ChangeIcon, () => show(Part.Customize)));
        if (Say.News(entry) is { } news) items.Add((Lang.Program.WhatsNew, () => shell.Show(news)));
        if (entry.Installed != null) items.Add((Lang.Common.OpenFolder, () => shell.Show(entry.Folder.App)));
        items.Add(null);
        items.Add((Lang.Common.Uninstall, uninstall));
        return Ui.Menu(Lang.Shelf.More(entry.Recipe.Name), items);
    }

    /// <summary>Starts a program. If a finished build waits for it, that goes in first.</summary>
    public static async void Open(Shell shell, Entry entry) =>
        await shell.Try(() => { if (entry.Waiting != null) shell.Library.Swap(entry); shell.Library.Open(shell.Library.Find(entry.Id)!); });
}
