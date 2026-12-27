using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>
/// The user folder a caged program gets instead of the real one. Many programs won't start without a desktop folder,
/// so there is one, and it's empty.
/// </summary>
static partial class Profile
{
    const string Places = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", Own = "%USERPROFILE%";

    /// <summary>Makes every folder that Windows would look for in there: Desktop, Documents and so on.</summary>
    public static void Furnish(string folder)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (string place in Raw().Values.Where(p => p.StartsWith(Own, StringComparison.OrdinalIgnoreCase)))
        {
            string at = Path.GetFullPath(folder + place[Own.Length..]);
            if (Files.Inside(folder, at)) Directory.CreateDirectory(at);
        }
    }

    static Dictionary<string, string> Raw()
    {
        Dictionary<string, string> all = [];
        if (!OperatingSystem.IsWindows()) return all;
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(Places);
        foreach (string name in key?.GetValueNames() ?? [])
            if (key!.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string { Length: > 0 } place) all[name] = place;
        return all;
    }

    /// <summary>
    /// With OneDrive, Windows looks for the desktop at its real place, where a caged program may not even see that it exists.
    /// This lets it see just that, for as long as the result isn't disposed. Not what's in the folder, and nothing below it.
    /// </summary>
    public static IDisposable Glimpse(string cage)
    {
        List<Glimpsed> seen = [];
        if (OperatingSystem.IsWindows())
        {
            Dictionary<string, string> places = Raw();
            foreach (string name in new[] { "Desktop", "Personal" })
                if (places.GetValueOrDefault(name) is { } place && !place.StartsWith(Own, StringComparison.OrdinalIgnoreCase) && Environment.ExpandEnvironmentVariables(place) is var real && Directory.Exists(real) && Glimpsed.Of(real, cage) is { } one) seen.Add(one);
        }
        return new All(seen);
    }

    sealed class All(List<Glimpsed> seen) : IDisposable
    {
        public void Dispose() { foreach (Glimpsed one in seen) one.Dispose(); }
    }

    /// <summary>One entry in one folder's permissions, taken out again afterwards. Everything else in there stays as it was.</summary>
    sealed class Glimpsed(string folder, byte[] before) : IDisposable
    {
        const uint Permissions = 4;
        const int SeeThatItExists = 0x100080; // FILE_READ_ATTRIBUTES and SYNCHRONIZE

        public static Glimpsed? Of(string folder, string cage)
        {
            if (!OperatingSystem.IsWindows()) return null;
            byte[] room = new byte[64 << 10];
            if (!GetFileSecurityW(folder, Permissions, room, (uint)room.Length, out uint length)) return null;
            RawSecurityDescriptor rules = new(room[..(int)length], 0);
            if (rules.DiscretionaryAcl == null) return null; // No permissions at all means that everyone may.
            byte[] before = Bytes(rules);
            SecurityIdentifier who = WindowsProcess.Identity(cage);
            for (int i = rules.DiscretionaryAcl.Count - 1; i >= 0; i--)
                if (rules.DiscretionaryAcl[i] is CommonAce old && old.SecurityIdentifier == who) { rules.DiscretionaryAcl.RemoveAce(i); before = Bytes(rules); } // Left behind by a crash.
            int at = 0; // Windows wants refusals first, then what was set here, then what was inherited.
            while (at < rules.DiscretionaryAcl.Count && rules.DiscretionaryAcl[at] is { } ace && (ace.AceFlags & AceFlags.Inherited) == 0 && ace.AceType != AceType.AccessAllowed) at++;
            rules.DiscretionaryAcl.InsertAce(at, new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, SeeThatItExists, who, false, null));
            return SetFileSecurityW(folder, Permissions, Bytes(rules)) ? new(folder, before) : null;
        }

        static byte[] Bytes(RawSecurityDescriptor rules)
        {
            // Without this Windows forgets that part of the permissions came from the folder above.
            if ((rules.ControlFlags & ControlFlags.DiscretionaryAclAutoInherited) != 0) rules.SetFlags(rules.ControlFlags | ControlFlags.DiscretionaryAclAutoInheritRequired);
            byte[] bytes = new byte[rules.BinaryLength];
            rules.GetBinaryForm(bytes, 0);
            return bytes;
        }

        // The plain functions: they touch this one folder. The newer ones go through everything below it, which can be a lot.
        public void Dispose() => SetFileSecurityW(folder, Permissions, before);
    }

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileSecurityW(string file, uint what, [Out] byte[] rules, uint room, out uint needed);
    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFileSecurityW(string file, uint what, byte[] rules);
}
