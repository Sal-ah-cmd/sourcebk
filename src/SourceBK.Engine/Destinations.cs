using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>Where a finished build belongs, besides its own folder. Browsers, fonts and add-ons plug in here later.</summary>
public interface IDestination
{
    bool Handles(Entry entry);
    void Place(Entry entry, Settings settings);
    void Remove(Entry entry);
}

/// <summary>Makes a program show up in Windows like any installed one. All per user, so no administrator rights.</summary>
public sealed class ProgramDestination(Home home) : IDestination
{
    const string Classes = @"Software\Classes\";
    static readonly string Menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SourceBK");

    public bool Handles(Entry entry) => OperatingSystem.IsWindows() && entry.Recipe.Kind is "app" or "game";

    static string Type(Entry entry) => $"SourceBK.{entry.Id}";
    static string Shortcut(Entry entry) => Path.Combine(Menu, Safe(entry.Recipe.Name) + ".lnk");
    /// <summary>Remembers the desktop shortcut it made, so it never replaces or removes one of the user's.</summary>
    static string Mark(Entry entry) => Path.Combine(entry.Folder.Root, "desktop.txt");

    static void OnDesktop(Entry entry, bool wanted)
    {
        string mark = Mark(entry), desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!wanted)
        {
            if (!File.Exists(mark)) return;
            File.Delete(Path.Combine(desktop, Path.GetFileName(File.ReadAllText(mark))));
            File.Delete(mark);
            return;
        }
        if (File.Exists(mark)) return; // Made before. If it's gone, the user deleted it on purpose.
        string name = Safe(entry.Recipe.Name) + ".lnk";
        if (File.Exists(Path.Combine(desktop, name))) name = $"{Safe(entry.Recipe.Name)} (SourceBK).lnk";
        WindowsShell.Shortcut(Path.Combine(desktop, name), entry.Exe!, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Lang.Common.BuiltBy(entry.Recipe.Name));
        Files.Write(mark, name);
    }

    static string Safe(string name) => string.Concat(name.Split(Path.GetInvalidFileNameChars()));

    public void Place(Entry entry, Settings settings)
    {
        if (entry.Exe == null) return;
        Directory.CreateDirectory(Menu);
        WindowsShell.Shortcut(Shortcut(entry), entry.Exe, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Lang.Common.BuiltBy(entry.Recipe.Name));
        OnDesktop(entry, settings.DesktopShortcuts);
        bool changed = false;
        if (entry.Recipe.Opens.Count > 0)
        {
            string command = $"\"{entry.Exe}\" \"%1\"";
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + Type(entry) + @"\shell\open\command"))
            {
                changed = key.GetValue("") as string != command;
                key.SetValue("", command);
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + Type(entry))) key.SetValue("", Lang.Common.FileType(entry.Recipe.Name));
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + Type(entry) + @"\DefaultIcon")) key.SetValue("", $"\"{entry.Exe}\",0");
            foreach (string extension in entry.Recipe.Opens)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + extension + @"\OpenWithProgids")) key.SetValue(Type(entry), "");
                // Only becomes the default if nothing else opens these files yet.
                if (Owner(Registry.CurrentUser, Classes + extension) == null && Owner(Registry.ClassesRoot, extension) == null)
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Classes + extension)) key.SetValue("", Type(entry));
            }
        }
        if (changed) WindowsShell.Refresh();
        _ = home;
    }

    static string? Owner(RegistryKey root, string path)
    {
        using RegistryKey? key = root.OpenSubKey(path);
        return key?.GetValue("") is string { Length: > 0 } owner ? owner : null;
    }

    public void Remove(Entry entry)
    {
        File.Delete(Shortcut(entry));
        OnDesktop(entry, false);
        if (Directory.Exists(Menu) && !Directory.EnumerateFileSystemEntries(Menu).Any()) Directory.Delete(Menu);
        foreach (string extension in entry.Recipe.Opens)
        {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(Classes + extension, true))
                if (key?.GetValue("") as string == Type(entry)) key!.DeleteValue("");
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(Classes + extension + @"\OpenWithProgids", true)) key?.DeleteValue(Type(entry), false);
        }
        Registry.CurrentUser.DeleteSubKeyTree(Classes + Type(entry), false);
        WindowsShell.Refresh();
    }
}

static partial class WindowsShell
{
    public static unsafe void Shortcut(string file, string target, string folder, string about)
    {
        Guid link = new("00021401-0000-0000-C000-000000000046"), face = typeof(IShellLink).GUID;
        Marshal.ThrowExceptionForHR(CoCreateInstance(link, 0, 1, face, out nint pointer));
        try
        {
            object shell = new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
            IShellLink item = (IShellLink)shell;
            item.SetPath(target);
            item.SetWorkingDirectory(folder);
            item.SetDescription(about);
            ((IPersistFile)shell).Save(file, true);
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
