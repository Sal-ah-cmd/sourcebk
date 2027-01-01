using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>Where a finished build belongs, besides its own folder. Browsers, fonts and add-ons plug in here later.</summary>
public interface IDestination
{
    bool Handles(Entry entry);

    /// <summary>True if something of it is in Windows, whatever kind it is by now.</summary>
    bool Placed(Entry entry);
    void Place(Entry entry, Settings settings);
    void Remove(Entry entry);

    /// <summary>What there is of it on this PC right now, one by one.</summary>
    IEnumerable<Trace> Traces(Entry entry);

    /// <summary>Has Windows look at the icons again.</summary>
    void Refresh();
}

/// <summary>Makes a program show up in Windows like any installed one. All per user, so no administrator rights.</summary>
public sealed class ProgramDestination(Home home) : IDestination
{
    const string Classes = @"Software\Classes\";
    static readonly string Menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SourceBK");

    public bool Handles(Entry entry) => OperatingSystem.IsWindows() && entry.Kind != Kinds.Command && (!Kinds.Used(entry.Kind) || entry.Kind == Kinds.Web);
    public bool Placed(Entry entry) => OperatingSystem.IsWindows() && (File.Exists(Shortcut(entry)) || File.Exists(Mark(entry)) || Registry.CurrentUser.OpenSubKey(Classes + Type(entry)) is { } key && Closed(key));
    static bool Closed(RegistryKey key) { key.Dispose(); return true; }

    static string Type(Entry entry) => $"SourceBK.{entry.Id}";
    static string Shortcut(Entry entry) => Path.Combine(Menu, Safe(entry.Recipe.Name) + ".lnk");
    /// <summary>Remembers the desktop shortcut it made, so it never replaces or removes one of the user's.</summary>
    static string Mark(Entry entry) => Path.Combine(entry.Folder.Root, "desktop.txt");

    static void OnDesktop(Entry entry, bool wanted)
    {
        string mark = Mark(entry), desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), now = $"{Apart.Starts(entry).File}|{Apart.Starts(entry).Arguments}|{Library.StartIn(entry)}|{Own.Icon(entry)}";
        string[] made = File.Exists(mark) ? File.ReadAllLines(mark) : [];
        if (!wanted)
        {
            if (made.Length == 0) return;
            File.Delete(Path.Combine(desktop, Path.GetFileName(made[0])));
            File.Delete(mark);
            return;
        }
        string name = Safe(entry.Recipe.Name) + ".lnk";
        if (made.Length > 0)
        {
            // If it's gone, the user deleted it on purpose. And if nothing about it is different, it stays as the user may have changed it.
            name = Path.GetFileName(made[0]);
            string before = made.ElementAtOrDefault(1) ?? $"{entry.Exe}||{Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}|";
            if (before == now || !File.Exists(Path.Combine(desktop, name))) return;
        }
        else if (File.Exists(Path.Combine(desktop, name))) name = $"{Safe(entry.Recipe.Name)} (SourceBK).lnk";
        Link(entry, Path.Combine(desktop, name));
        Files.Write(mark, $"{name}\n{now}");
    }

    static void Link(Entry entry, string file)
    {
        (string target, string arguments) = Apart.Starts(entry);
        WindowsShell.Shortcut(file, target, arguments, Library.StartIn(entry), Lang.Common.BuiltBy(entry.Recipe.Name), Own.Icon(entry) ?? Web.Mark(entry) ?? (target == entry.Exe || Opening.Needed(entry.Exe) ? null : entry.Exe));
    }

    public void Refresh() => WindowsShell.Refresh();

    static string Safe(string name) => string.Concat(name.Split(Path.GetInvalidFileNameChars()));

    public void Place(Entry entry, Settings settings)
    {
        if (entry.Installed == null || entry.Exe == null && entry.Kind != Kinds.Web) return;
        if (entry.Kind == Kinds.Web && Apart.Alone) { Remove(entry); return; } // Without SourceBK, nobody hands out its pages.
        if (entry.Choices.Install != null)
        {
            if (File.Exists(Shortcut(entry)) || File.Exists(Mark(entry))) Remove(entry); // It was installed the usual way before.
            return;
        }
        if (entry.Choices.Menu == false) Unlink(entry);
        else
        {
            Directory.CreateDirectory(Menu);
            Link(entry, Shortcut(entry));
        }
        OnDesktop(entry, entry.Choices.Desktop ?? settings.DesktopShortcuts);
        foreach (string extension in entry.Recipe.Opens.Where(entry.Choices.NotOpens.Contains)) Leave(entry, extension);
        bool changed = false;
        List<string> opens = entry.Kind == Kinds.Web ? [] : [.. entry.Recipe.Opens.Except(entry.Choices.NotOpens)];
        if (opens.Count > 0)
        {
            (string opener, string with) = Apart.Starts(entry);
            Set(Type(entry) + @"\shell\open\command", $"\"{opener}\" {(opener == entry.Exe ? entry.Choices.Own?.Start == null ? "" : Apart.Told(entry) + " " : with.Length > 0 ? with + " " : "")}\"%1\"");
            Set(Type(entry), Lang.Common.FileType(entry.Recipe.Name));
            Set(Type(entry) + @"\DefaultIcon", $"\"{Own.Icon(entry) ?? entry.Exe}\",0");
            foreach (string extension in opens)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + extension + @"\OpenWithProgids")) key.SetValue(Type(entry), "");
                // Only becomes the default if nothing else opens these files yet.
                if (OpenedBy(extension) == null) Set(extension, Type(entry));
            }
        }
        if (changed) WindowsShell.Refresh();
        _ = home;

        void Set(string place, string value)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + place);
            if (key.GetValue("") as string == value) return;
            key.SetValue("", value);
            changed = true;
        }
    }

    static string? OpenedBy(string extension) => OperatingSystem.IsWindows() ? Owner(Registry.CurrentUser, Classes + extension) ?? Owner(Registry.ClassesRoot, extension) : null;

    /// <summary>True if a kind of file opens with this program when nobody picked another one in Windows itself.</summary>
    public static bool Opens(Entry entry, string extension) => OpenedBy(extension) == Type(entry);

    static string? Owner(RegistryKey root, string path)
    {
        using RegistryKey? key = root.OpenSubKey(path);
        return key?.GetValue("") is string { Length: > 0 } owner ? owner : null;
    }

    public IEnumerable<Trace> Traces(Entry entry)
    {
        if (!OperatingSystem.IsWindows()) yield break;
        if (File.Exists(Shortcut(entry))) yield return new(Trace.Menu, Safe(entry.Recipe.Name));
        if (File.Exists(Mark(entry)) && Path.GetFileName(File.ReadAllLines(Mark(entry))[0]) is var made && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), made))) yield return new(Trace.Desktop, Path.GetFileNameWithoutExtension(made));
        foreach (string extension in entry.Recipe.Opens) if (Offered(entry, extension)) yield return new(Opens(entry, extension) ? Trace.Opens : Trace.Offers, extension);
    }

    /// <summary>True if Windows has this program in the list of those that can open a kind of file.</summary>
    static bool Offered(Entry entry, string extension)
    {
        if (!OperatingSystem.IsWindows()) return false;
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Classes + extension + @"\OpenWithProgids");
        return key?.GetValue(Type(entry)) != null;
    }

    static void Unlink(Entry entry)
    {
        if (File.Exists(Shortcut(entry))) File.Delete(Shortcut(entry)); // There's no folder either, before the first one.
        if (Directory.Exists(Menu) && !Directory.EnumerateFileSystemEntries(Menu).Any()) Directory.Delete(Menu);
    }

    public void Remove(Entry entry)
    {
        OnDesktop(entry, false);
        Unlink(entry);
        foreach (string extension in entry.Recipe.Opens) Leave(entry, extension);
        Registry.CurrentUser.DeleteSubKeyTree(Classes + Type(entry), false);
        WindowsShell.Refresh();
    }

    /// <summary>Doesn't open a kind of file anymore.</summary>
    static void Leave(Entry entry, string extension)
    {
        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(Classes + extension, true))
            if (key?.GetValue("") as string == Type(entry)) key!.DeleteValue("");
        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(Classes + extension + @"\OpenWithProgids", true)) key?.DeleteValue(Type(entry), false);
    }
}

static partial class WindowsShell
{
    public static unsafe void Shortcut(string file, string target, string arguments, string folder, string about, string? icon)
    {
        Guid link = new("00021401-0000-0000-C000-000000000046"), face = typeof(IShellLink).GUID;
        Marshal.ThrowExceptionForHR(CoCreateInstance(link, 0, 1, face, out nint pointer));
        try
        {
            object shell = new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
            IShellLink item = (IShellLink)shell;
            item.SetPath(target);
            if (arguments.Length > 0) item.SetArguments(arguments);
            if (icon != null) item.SetIconLocation(icon, 0);
            item.SetWorkingDirectory(folder);
            item.SetDescription(about);
            // Windows may be reading the old one at the same moment, for the Start menu or its search.
            for (int i = 0; ; i++)
                try { ((IPersistFile)shell).Save(file, true); break; }
                catch (Exception ex) when (i < 20 && (ex is COMException or IOException)) { Thread.Sleep(100); }
        }
        finally { Marshal.Release(pointer); }
    }

    public static void Refresh() => SHChangeNotify(0x08000000, 0, 0, 0);

    [LibraryImport("ole32.dll")] private static partial int CoCreateInstance(in Guid type, nint outer, uint context, in Guid face, out nint pointer);
    [LibraryImport("shell32.dll")] private static partial void SHChangeNotify(int what, uint flags, nint a, nint b);
}

// Only the setters are used, but the order has to match Windows' own definition.
[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16), Guid("000214F9-0000-0000-C000-000000000046")]
partial interface IShellLink
{
    void GetPath(nint file, int size, nint data, int flags);
    void GetIDList(out nint list);
    void SetIDList(nint list);
    void GetDescription(nint text, int size);
    void SetDescription(string text);
    void GetWorkingDirectory(nint dir, int size);
    void SetWorkingDirectory(string dir);
    void GetArguments(nint args, int size);
    void SetArguments(string args);
    void GetHotkey(out short key);
    void SetHotkey(short key);
    void GetShowCmd(out int command);
    void SetShowCmd(int command);
    void GetIconLocation(nint path, int size, out int index);
    void SetIconLocation(string path, int index);
    void SetRelativePath(string path, int reserved);
    void Resolve(nint window, int flags);
    void SetPath(string file);
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16), Guid("0000010b-0000-0000-C000-000000000046")]
partial interface IPersistFile
{
    void GetClassID(out Guid type);
    [PreserveSig] int IsDirty();
    void Load(string file, int mode);
    void Save(string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
    void SaveCompleted(string file);
    void GetCurFile(out nint file);
}
