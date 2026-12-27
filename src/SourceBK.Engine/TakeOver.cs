using Microsoft.Win32;

namespace SourceBK;

/// <summary>
/// Moves an Aseprite that Aseprite Updater built into the library, with its settings, so nothing has to be built again.
/// Only copies. Aseprite Updater and its files stay as they are until the user removes them.
/// </summary>
public static class TakeOver
{
    const string Autostart = @"Software\Microsoft\Windows\CurrentVersion\Run", Value = "AsepriteUpdater";

    public static string Folder => Environment.GetEnvironmentVariable("ASEPRITE_UPDATER_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AsepriteUpdater");

    static string Exe => OperatingSystem.IsWindows() ? "aseprite.exe" : "aseprite";

    /// <summary>The version found there, or null if there's nothing to take over.</summary>
    public static string? Found(string folder)
    {
        string app = Path.Combine(folder, "Aseprite"), stamp = Path.Combine(app, ".version");
        return File.Exists(stamp) && File.Exists(Path.Combine(app, Exe)) && File.ReadAllText(stamp).Trim() is { Length: > 0 } version ? version : null;
    }

    public static Entry Take(Library library, Recipe recipe, string folder, Action<Progress> say)
    {
        string version = Found(folder) ?? throw new Problem("There's no Aseprite from Aseprite Updater here.");
        Dictionary<string, string> theirs = Read(Path.Combine(folder, "settings.ini"));
        say(new("Copying Aseprite"));
        Entry entry = library.Add(recipe);
        if (entry.Installed != null) return entry;
        entry = library.Change(entry, c => c with
        {
            Betas = theirs.GetValueOrDefault("channel") == "beta",
            Auto = theirs.GetValueOrDefault("auto") == "0" || theirs.GetValueOrDefault("found") == "tell" ? false : null,
            Version = theirs.GetValueOrDefault("hold") == version ? version : null,
        });
        if (!File.Exists(library.Home.Settings)) library.Settings = Translate(theirs); // Only for someone new to SourceBK.

        string app = Path.Combine(folder, "Aseprite"), list = Path.Combine(app, ".files");
        Files.Delete(entry.Folder.Fresh);
        Files.Copy(app, entry.Folder.Fresh);
        List<string> links = [];
        Files.List(app, links);
        foreach (string link in links)
        {
            // A folder of the user's that only points somewhere else. The copy points to the same place.
            string at = Path.Combine(entry.Folder.Fresh, link);
            if (new DirectoryInfo(Path.Combine(app, link)).LinkTarget is not { } target || Directory.Exists(at)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            Links.Create(at, target);
        }
        foreach (string own in new[] { ".files", ".version" }) File.Delete(Path.Combine(entry.Folder.Fresh, own));
        // Its list tells the build's files from the user's own, such as an export saved next to the program.
        HashSet<string>? ours = File.Exists(list) ? new(File.ReadAllLines(list).Select(l => l.Replace('\\', '/')), Files.Names) : null;
        SortedDictionary<string, string> prints = Files.Fingerprints(entry.Folder.Fresh);
        if (ours != null) foreach (string file in prints.Keys.Where(f => !ours.Contains(f)).ToList()) prints.Remove(file);
        Built built = new()
        {
            Name = recipe.Name, Version = version, System = library.System, Recipe = Builder.Print(recipe), Sandbox = "none, built by Aseprite Updater", Start = Exe,
            Date = File.GetLastWriteTimeUtc(Path.Combine(app, Exe)), Options = recipe.Options.ToDictionary(o => o.Key, o => o.Value.Default), Files = prints,
        };
        Files.Write(Path.Combine(entry.Folder.Fresh, ProgramFolder.Record), Json.Text(built));
        library.Swap(library.Find(entry.Id)!);
        if (OperatingSystem.IsWindows())
        {
            // From here on SourceBK does the updating. Two programs doing it would get in each other's way.
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Autostart, true);
            key?.DeleteValue(Value, false);
            // Double-clicking a sprite would otherwise still open the old copy.
            foreach (string extension in recipe.Opens)
                using (RegistryKey? type = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + extension, true))
                    if (type?.GetValue("") as string == "AsepriteUpdater.Sprite") type!.SetValue("", $"SourceBK.{entry.Id}");
        }
        return library.Find(entry.Id)!;
    }

    static Settings Translate(Dictionary<string, string> theirs) => new()
    {
        CheckHours = int.TryParse(theirs.GetValueOrDefault("check"), out int hours) ? hours : 6,
        Processor = theirs.GetValueOrDefault("cpu") is { } use and ("light" or "full") ? use : "balanced",
        WaitForFullScreen = theirs.GetValueOrDefault("fullscreen") != "0",
        Notify = theirs.GetValueOrDefault("notify") != "0",
        KeepBuildFiles = theirs.GetValueOrDefault("keep") != "0",
        DesktopShortcuts = theirs.GetValueOrDefault("desktop") == "1",
        Theme = theirs.GetValueOrDefault("theme") is { } theme and ("light" or "dark") ? theme : "system",
    };

    static Dictionary<string, string> Read(string file)
    {
        Dictionary<string, string> values = [];
        if (File.Exists(file))
            foreach (string line in File.ReadAllLines(file))
                if (line.IndexOf('=') is > 0 and int at) values[line[..at]] = line[(at + 1)..].Trim();
        return values;
    }
}
