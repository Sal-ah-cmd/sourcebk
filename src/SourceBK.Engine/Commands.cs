using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>What kinds of software there are a place for so far. Others are shown, but treated like a program.</summary>
public static class Kinds
{
    public const string App = "app", Command = "command line", Files = "files", Extension = "browser extension", AddOn = "add-on", Font = "font", Web = "web app", Opened = "opened with another program";
    public static readonly IReadOnlyList<string> All = [App, Command, Web, Files, Extension, AddOn, Font];

    /// <summary>What isn't started by itself. A browser, another program or Windows uses it.</summary>
    public static bool Used(string kind) => kind is Files or Extension or AddOn or Font or Web;

    /// <summary>What some finished files are that have no program among them, if they say so themselves.</summary>
    public static string Of(string folder) => Manifest.In(folder) != null ? Extension : FontDestination.Best(folder, Directory.GetFiles(folder).Select(f => Path.GetFileName(f))).Count > 0 ? Font : File.Exists(Path.Combine(folder, SourceBK.Web.First)) ? Web : Files;
}

/// <summary>
/// Puts command line tools into one folder that every terminal can find. What's in there is a small stand-in for each command,
/// which starts the real one where that is, among its own libraries and files.
/// </summary>
public sealed partial class CommandDestination(Home home) : IDestination
{
    const string Note = ".shim";

    // It becomes something people type, so it has to look like that.
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._+-]{0,60}$")] private static partial Regex Typed();

    public bool Handles(Entry entry) => OperatingSystem.IsWindows() && entry.Kind == Kinds.Command && entry.Choices.Install == null;

    /// <summary>The commands that a program brings: every program for terminals that's next to the main one, without tests.</summary>
    public static List<string> Of(Entry entry)
    {
        if (entry.Exe is not { } exe || !File.Exists(exe)) return [];
        string main = Path.GetFileNameWithoutExtension(exe);
        return [.. Directory.GetFiles(Path.GetDirectoryName(exe)!, "*.exe").Where(f => f.Equals(exe, StringComparison.OrdinalIgnoreCase) || Finder.InConsole(f)).Select(f => Path.GetFileNameWithoutExtension(f))
            .Where(n => Typed().IsMatch(n) && !n.Equals("sourcebk", StringComparison.OrdinalIgnoreCase) && (n == main || !Finder.IsTest(n + ".exe"))).OrderBy(n => n != main).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).Take(60)];
    }

    /// <summary>Where another command of this name is that terminals find first, or null.</summary>
    public string? Before(string name)
    {
        foreach (string folder in UserPath.All())
        {
            if (Files.Names.Equals(Path.TrimEndingDirectorySeparator(folder), home.Commands)) continue;
            foreach (string end in new[] { ".com", ".exe", ".bat", ".cmd" })
                try { if (Path.Combine(folder, name + end) is var file && File.Exists(file)) return file; }
                catch (ArgumentException) { } // People have all sorts of things in there.
        }
        return null;
    }

    /// <summary>The stand-ins there are, and whose they are.</summary>
    List<(string Name, string Id)> There() => !Directory.Exists(home.Commands) ? []
        : [.. Directory.GetFiles(home.Commands, "*" + Note).Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllLines(f).ElementAtOrDefault(1) ?? ""))];

    public bool Placed(Entry entry) => There().Exists(t => t.Id == entry.Id);

    public IEnumerable<Trace> Traces(Entry entry)
    {
        foreach ((string name, string id) in There()) if (id == entry.Id) yield return new(Trace.Command, name);
        if (UserPath.All().Exists(f => Files.Names.Equals(Path.TrimEndingDirectorySeparator(f), home.Commands))) yield return new(Trace.Path, home.Commands); // Whoever's commands are in there.
    }

    public void Place(Entry entry, Settings settings)
    {
        List<string> wanted = [.. Of(entry).Where(n => !Library.Not(entry, Trace.Command, n))];
        List<(string Name, string Id)> there = There();
        foreach ((string name, _) in there.Where(t => t.Id == entry.Id && !wanted.Contains(t.Name, StringComparer.OrdinalIgnoreCase))) Drop(name);
        if (wanted.Count == 0) { Close(); return; }
        Directory.CreateDirectory(home.Commands);
        string shim = Path.Combine(Home.Shipped("bundled"), "shim", "shim.exe"), folder = Path.GetDirectoryName(entry.Exe)!;
        foreach (string name in wanted.Where(n => !there.Exists(t => t.Id != entry.Id && t.Name.Equals(n, StringComparison.OrdinalIgnoreCase)))) // Whoever came first keeps it.
        {
            string stand = Path.Combine(home.Commands, name + ".exe");
            Files.Write(Path.Combine(home.Commands, name + Note), $"{Path.Combine(folder, name + ".exe")}\n{entry.Id}\n");
            if (!File.Exists(stand) || !Files.Equal(shim, stand)) File.Copy(shim, stand, true);
        }
        if (OperatingSystem.IsWindows()) UserPath.Add(home.Commands);
    }

    public void Remove(Entry entry)
    {
        foreach ((string name, string id) in There()) if (id == entry.Id) Drop(name);
        Close();
    }

    /// <summary>Terminals don't look into the folder anymore once there's nothing in it.</summary>
    void Close()
    {
        if (Directory.Exists(home.Commands) && Directory.EnumerateFileSystemEntries(home.Commands).Any()) return;
        if (Directory.Exists(home.Commands)) Directory.Delete(home.Commands);
        if (OperatingSystem.IsWindows()) UserPath.Remove(home.Commands);
    }

    void Drop(string name)
    {
        File.Delete(Path.Combine(home.Commands, name + ".exe"));
        File.Delete(Path.Combine(home.Commands, name + Note));
    }

    public void Refresh() { }
}

/// <summary>The folders in which this user's terminals look for commands.</summary>
public static partial class UserPath
{
    const string Place = "Environment", Name = "Path";

    /// <summary>All of them as a new terminal sees them: first those for everyone on this PC, then the user's own.</summary>
    public static List<string> All()
    {
        if (!OperatingSystem.IsWindows()) return [];
        using RegistryKey? all = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"), own = Registry.CurrentUser.OpenSubKey(Place);
        return [.. $"{all?.GetValue(Name)};{own?.GetValue(Name)}".Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    /// <summary>Adds a folder at the very end, so that nothing that's there already is found later than before.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void Add(string folder) => Change(all => all.Exists(f => Files.Names.Equals(Path.TrimEndingDirectorySeparator(f), folder)) ? null : [.. all[^1].Length == 0 ? all[..^1] : all, folder]);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void Remove(string folder) => Change(all => all.Exists(f => Files.Names.Equals(Path.TrimEndingDirectorySeparator(f), folder)) ? [.. all.Where(f => !Files.Names.Equals(Path.TrimEndingDirectorySeparator(f), folder))] : null);

    /// <summary>The other entries stay letter by letter as they are, also names such as %USERPROFILE% in them.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static void Change(Func<List<string>, List<string>?> change)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(Place);
        object? now = key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (now is not (null or string)) return; // Something else than a text isn't ours to touch.
        RegistryValueKind kind = now == null ? RegistryValueKind.ExpandString : key.GetValueKind(Name);
        string text = now as string ?? "";
        if (change([.. text.Split(';')]) is not { } next) return;
        key.SetValue(Name, string.Join(';', next), kind);
        SendMessageTimeout(0xFFFF, 0x001A, 0, Place, 2, 1000, out _); // Has Explorer look, so that new terminals know.
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SendMessageTimeout(nint window, uint message, nint a, string b, uint flags, uint patience, out nint result);
}

public sealed partial class Library
{
    /// <summary>Puts a program where its kind belongs, and takes it away from where it doesn't anymore. What that changed is written down, and "what" it was for.</summary>
    void Put(Entry entry, Happened? what = null, List<Trace>? before = null)
    {
        List<Trace>? had = before == null ? Traces(entry) : null;
        foreach (IDestination destination in destinations)
            if (destination.Handles(entry)) destination.Place(entry, Settings);
            else if (destination.Placed(entry)) destination.Remove(entry);
        Remember(entry, before ?? had!, Traces(entry), what);
    }

    /// <summary>Says what a program is. Null goes back to what SourceBK found out.</summary>
    public Entry Be(Entry entry, string? kind)
    {
        using FileStream only = OnlyOne();
        if (kind != null && !Kinds.All.Contains(kind)) throw new Problem(Lang.Command.NoWord(kind));
        entry = Change(entry, c => c with { Kind = null });
        if (kind != null && kind != entry.Kind) entry = Change(entry, c => c with { Kind = kind });
        if (entry.Installed != null) Put(entry);
        return Now(entry);
    }

    /// <summary>The commands a program brings, and for each one where another of the same name is that terminals find first.</summary>
    public List<(string Name, string? Before)> Commands(Entry entry) => new CommandDestination(Home) is var destination ? [.. CommandDestination.Of(entry).Select(n => (n, destination.Before(n)))] : [];

    /// <summary>A terminal that knows a program's commands. One that's opened by Windows itself does, too, but not one from before the first of them.</summary>
    ProcessStartInfo Terminal(Entry entry)
    {
        ProcessStartInfo info = new(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { UseShellExecute = false, WorkingDirectory = StartIn(entry) };
        info.Environment["PATH"] = $"{info.Environment["PATH"]?.TrimEnd(';')};{(entry.Choices.Install == null ? Home.Commands : Path.GetDirectoryName(entry.Exe))}";
        return info;
    }
}
