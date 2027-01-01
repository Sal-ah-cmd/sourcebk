using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SourceBK;

/// <summary>
/// Windows: starts programs directly, so that the cage and the leash are in place before their first instruction runs.
/// The cage is an AppContainer: no internet, and no file outside Windows, Program Files and the folders it was given.
/// The leash is a job: when SourceBK ends, however it ends, Windows ends everything it had started.
/// </summary>
sealed unsafe partial class WindowsProcess : IRunning
{
    const uint NoWindow = 0x08000000, UnicodeEnvironment = 0x400, ExtendedInfo = 0x80000, BelowNormal = 0x4000, Watched = 1;
    const nuint HandleList = 0x20002, SecurityCapabilities = 0x20009, JobList = 0x2000D;

    readonly SafeProcessHandle process;
    readonly nint job, screen;
    readonly Thread[] readers;

    WindowsProcess(nint process, nint job, nint screen, Thread[] readers)
    {
        this.screen = screen;
        this.process = new(process, true);
        this.job = job;
        this.readers = readers;
    }

    public static WindowsProcess Start(Launch launch, Action<string> heard)
    {
        (string exe, string command) = CommandLine(launch);
        if (launch.Door is { } door) (exe, command) = (door.Exe, $"{Quote(door.Exe)} {door.Channel} {Quote(exe)} {command}");
        nint job = Job(launch.Cage != null), sid = 0, attributes = 0, screen = 0, lesser = 0;
        List<nint> free = [];
        nint outRead = 0, outWrite = 0, errRead = 0, errWrite = 0, nul = 0;
        try
        {
            SecurityAttributes inherit = new() { Length = (uint)sizeof(SecurityAttributes), Inherit = 1 };
            Must(CreatePipe(out outRead, out outWrite, inherit, 0) && CreatePipe(out errRead, out errWrite, inherit, 0), Lang.Build.PrepareOutput);
            Must(SetHandleInformation(outRead, 1, 0) && SetHandleInformation(errRead, 1, 0), Lang.Build.PrepareOutput);
            nul = CreateFileW("NUL", 0x80000000, 3, inherit, 3, 0, 0);

            nuint size = 0;
            InitializeProcThreadAttributeList(0, 3, 0, ref size);
            attributes = Marshal.AllocHGlobal((nint)size);
            Must(InitializeProcThreadAttributeList(attributes, 3, 0, ref size), Lang.Build.PrepareStart);

            nint* handles = stackalloc nint[] { outWrite, errWrite, nul };
            Must(UpdateProcThreadAttribute(attributes, 0, HandleList, handles, (nuint)(3 * sizeof(nint)), 0, 0), Lang.Build.PrepareStart);
            Must(UpdateProcThreadAttribute(attributes, 0, JobList, &job, (nuint)sizeof(nint), 0, 0), Lang.Build.PrepareLeash);

            Capabilities capabilities = default;
            SidAndAttributes* internet = stackalloc SidAndAttributes[1];
            if (launch.Cage is { } cage)
            {
                sid = Container(cage.Name);
                capabilities.AppContainer = sid;
                // Windows points TEMP inside a cage to this folder and leaves making it to others. Compilers fail without it.
                if (launch.Env.TryGetValue("LOCALAPPDATA", out string? local)) Directory.CreateDirectory(Path.Combine(local, "Packages", cage.Name, "AC", "Temp"));
                if (cage.Internet)
                {
                    Must(ConvertStringSidToSidW("S-1-15-3-1", out nint client), Lang.Build.AllowInternet); // internetClient: outgoing only.
                    free.Add(client);
                    internet[0] = new() { Sid = client, Attributes = 4 };
                    capabilities.List = internet;
                    capabilities.Count = 1;
                }
                Must(UpdateProcThreadAttribute(attributes, 0, SecurityCapabilities, &capabilities, (nuint)sizeof(Capabilities), 0, 0), Lang.Build.PrepareSandbox);
            }

            StartupInfo info = new() { Size = (uint)sizeof(StartupInfo), Flags = 0x100, Input = nul, Output = outWrite, Error = errWrite, Attributes = attributes };
            string place = "";
            if (launch.Cage != null) { (screen, place) = Screen(sid); lesser = Lesser(); }
            uint flags = NoWindow | UnicodeEnvironment | ExtendedInfo | (launch.Background ? BelowNormal : 0);
            char[] line = [.. command, '\0'], environment = Block(launch.Cage?.Names == null ? launch.Env : Names.Calm(launch.Env)), desktop = [.. place, '\0'];
            ProcessInformation started;
            bool ok;
            int why;
            fixed (char* c = line, e = environment, d = desktop)
            {
                if (screen != 0) info.Desktop = (nint)d;
                nint text = (nint)c, env = (nint)e, about = (nint)(&info), made = (nint)(&started);
                (nint token, int wrong) = (lesser, 0);
                bool Create(uint how)
                {
                    lock (gate)
                    {
                        // A program gets this from the one that starts it: if something is wrong, end with a code. Otherwise Windows
                        // shows a message about it and waits for someone to press OK. Programs that the user opens don't get it.
                        uint usual = SetErrorMode(0x8003);
                        bool went = token != 0 ? CreateProcessAsUserW(token, exe, (char*)text, 0, 0, true, how, (char*)env, launch.Folder, (StartupInfo*)about, (ProcessInformation*)made)
                            : CreateProcessW(exe, (char*)text, 0, 0, true, how, (char*)env, launch.Folder, (StartupInfo*)about, (ProcessInformation*)made);
                        wrong = Marshal.GetLastPInvokeError();
                        SetErrorMode(usual);
                        return went;
                    }
                }
                ok = launch.Cage?.Names is { } names ? names.Begin(() => Create(flags | Watched)) : Create(flags);
                why = wrong;
            }
            if (!ok && why == NoCage.Fixed && launch.Cage != null) throw new NoCage(Lang.Build.CouldntStart(exe, new Win32Exception(why).Message));
            if (!ok) throw new Problem(why == AppControl.Blocked ? Lang.Build.NotAllowed(Path.GetFileName(exe)) : Lang.Build.CouldntStart(exe, new Win32Exception(why).Message));
            CloseHandle(started.Thread);

            Thread[] readers = [Reader(outRead, heard), Reader(errRead, heard)];
            outRead = errRead = 0; // The readers own these now.
            WindowsProcess running = new(started.Process, job, screen, readers);
            job = screen = 0;
            return running;
        }
        finally
        {
            foreach (nint handle in new[] { outWrite, errWrite, outRead, errRead, nul, job }) if (handle is not 0 and not -1) CloseHandle(handle);
            if (screen != 0) CloseDesktop(screen);
            if (lesser != 0) CloseHandle(lesser);
            if (attributes != 0) { DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
            foreach (nint pointer in free) LocalFree(pointer);
            if (sid != 0) FreeSid(sid);
        }
    }

    /// <summary>
    /// Starts a finished program in a cage on the user's own screen, and leaves it alone. It isn't ended when SourceBK
    /// ends, and nothing of what it prints is read.
    /// </summary>
    public static System.Diagnostics.Process Open(Launch launch)
    {
        (string exe, string command) = CommandLine(launch);
        Cage cage = launch.Cage!;
        nint sid = Container(cage.Name), attributes = 0, lesser = 0, client = 0;
        try
        {
            if (launch.Env.TryGetValue("LOCALAPPDATA", out string? local)) Directory.CreateDirectory(Path.Combine(local, "Packages", cage.Name, "AC", "Temp"));
            nuint size = 0;
            InitializeProcThreadAttributeList(0, 1, 0, ref size);
            attributes = Marshal.AllocHGlobal((nint)size);
            Must(InitializeProcThreadAttributeList(attributes, 1, 0, ref size), Lang.Build.PrepareStart);
            Capabilities capabilities = new() { AppContainer = sid };
            SidAndAttributes* internet = stackalloc SidAndAttributes[1];
            if (cage.Internet)
            {
                Must(ConvertStringSidToSidW("S-1-15-3-1", out client), Lang.Build.AllowInternet);
                internet[0] = new() { Sid = client, Attributes = 4 };
                capabilities.List = internet;
                capabilities.Count = 1;
            }
            Must(UpdateProcThreadAttribute(attributes, 0, SecurityCapabilities, &capabilities, (nuint)sizeof(Capabilities), 0, 0), Lang.Build.PrepareSandbox);
            StartupInfo info = new() { Size = (uint)sizeof(StartupInfo), Attributes = attributes };
            lesser = Lesser(true);
            char[] line = [.. command, '\0'], environment = Block(launch.Env);
            ProcessInformation started;
            bool ok;
            fixed (char* c = line, e = environment) ok = CreateProcessAsUserW(lesser, exe, c, 0, 0, false, UnicodeEnvironment | ExtendedInfo, e, launch.Folder, &info, &started);
            if (!ok) throw new Win32Exception(Marshal.GetLastPInvokeError());
            try { return System.Diagnostics.Process.GetProcessById((int)started.ProcessId); }
            finally { CloseHandle(started.Thread); CloseHandle(started.Process); }
        }
        finally
        {
            if (lesser != 0) CloseHandle(lesser);
            if (attributes != 0) { DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
            if (client != 0) LocalFree(client);
            FreeSid(sid);
        }
    }

    static Thread Reader(nint pipe, Action<string> heard)
    {
        Thread thread = new(() =>
        {
            using StreamReader reader = new(new FileStream(new SafeFileHandle(pipe, true), FileAccess.Read, 4096), Encoding.UTF8);
            try { while (reader.ReadLine() is { } text) heard(text); }
            catch (IOException) { } // The program ended mid-line.
        }) { IsBackground = true, Name = "Output" };
        thread.Start();
        return thread;
    }

    public bool Wait(TimeSpan time)
    {
        if (WaitForSingleObject(process, (uint)time.TotalMilliseconds) != 0) return false;
        // A helper that lives on would keep the pipes open forever. Give the rest of the output a moment, then end them all.
        foreach (Thread reader in readers)
            if (!reader.Join(2000)) { TerminateJobObject(job, 1); reader.Join(2000); }
        return true;
    }

    public void Kill() => TerminateJobObject(job, 1);

    readonly Dictionary<nint, nint> frozen = []; // Process numbers, and the handles to wake them with.

    /// <summary>Windows can't stop a job as a whole, only one program after the other. New ones may start meanwhile, so it looks until there are none.</summary>
    public void Freeze()
    {
        nint* list = stackalloc nint[1 + 1024];
        for (int round = 0, found = 1; found > 0 && round < 50; round++)
        {
            found = 0;
            if (!QueryInformationJobObject(job, 3, list, (1 + 1024) * (uint)sizeof(nint), 0)) return; // Two numbers, then the ids.
            for (int i = 0; i < ((uint*)list)[1]; i++)
            {
                nint id = list[1 + i];
                if (frozen.ContainsKey(id) || OpenProcess(0x0800 | 0x1000, false, (uint)id) is var one && one == 0) continue; // To stop it, and to ask about it.
                if (!IsProcessInJob(one, job, out bool ours) || !ours) { CloseHandle(one); continue; } // Ended, and its number is another program's now.
                NtSuspendProcess(one);
                frozen[id] = one;
                found++;
            }
        }
    }

    public void Thaw()
    {
        foreach (nint one in frozen.Values) { NtResumeProcess(one); CloseHandle(one); }
        frozen.Clear();
    }

    public IReadOnlyList<string> Windows()
    {
        List<string> titles = [];
        if (screen == 0) return titles;
        GCHandle list = GCHandle.Alloc(titles);
        try { EnumDesktopWindows(screen, &Seen, GCHandle.ToIntPtr(list)); }
        finally { list.Free(); }
        return titles;

        [UnmanagedCallersOnly]
        static int Seen(nint window, nint list)
        {
            // Nothing counts as visible on a screen that nobody sees. So it's by what a window that's meant for people has: a title
            // bar, a title and some size. Programs also have windows for themselves, which are tiny or have no title.
            int* at = stackalloc int[4];
            if ((GetWindowLongW(window, -16) & 0x00C00000) != 0x00C00000 || !GetWindowRect(window, at) || at[2] - at[0] < 60 || at[3] - at[1] < 40) return 1;
            char* text = stackalloc char[200];
            int length = GetWindowTextW(window, text, 200);
            if (length > 0) ((List<string>)GCHandle.FromIntPtr(list).Target!).Add(new(text, 0, length));
            return 1;
        }
    }

    public int ExitCode => GetExitCodeProcess(process, out uint code) ? unchecked((int)code) : -1;

    public void Dispose()
    {
        process.Dispose();
        // Ends whatever is still running in it, and waits for that. What comes next works in the same folders without the cage.
        TerminateJobObject(job, 1);
        Thaw();
        uint* about = stackalloc uint[12];
        for (int i = 0; i < 500 && QueryInformationJobObject(job, 1, about, 48, 0) && about[10] > 0; i++) Thread.Sleep(10);
        CloseHandle(job);
        if (screen != 0) CloseDesktop(screen);
    }

    // ---- The cage ----

    static readonly Lock gate = new();
    static nint station; // Stays open until SourceBK ends. It's the same one for all of its builds.
    static int screens;

    /// <summary>
    /// A screen of its own that nobody sees, for what's in a cage. A job keeps it from the windows of other programs, but not
    /// from taking a picture of the screen they're on. It's on a window station of its own, too: that's what Windows calls the
    /// place with the screens, the keyboard and the clipboard of a user.
    /// </summary>
    static (nint Screen, string Name) Screen(nint cage)
    {
        string me = WindowsIdentity.GetCurrent().User!.Value, name = $"SourceBK-{Environment.ProcessId}-{Interlocked.Increment(ref screens)}";
        lock (gate)
        {
            if (station == 0) station = With($"D:(A;;GA;;;{me})(A;;GA;;;S-1-15-2-1)S:(ML;;NW;;;LW)", rules => Station(rules));
            char* room = stackalloc char[256];
            Must(GetUserObjectInformationW(station, 2, room, 512, out _), Lang.Build.PrepareScreen);
            // A new screen always lands on the station that the program is on at the moment.
            nint home = GetProcessWindowStation();
            Must(SetProcessWindowStation(station), Lang.Build.PrepareScreen);
            try { return (With($"D:(A;;GA;;;{me})(A;;GA;;;{Text(cage)})S:(ML;;NW;;;LW)", rules => CreateDesktopW(name, 0, 0, 0, 0x02000000, rules)), $"{new string(room)}\\{name}"); }
            finally { SetProcessWindowStation(home); }
        }

        // The user may use it and what's in a cage, and programs of low trust, which everything in a cage is, may write to it.
        static nint With(string who, Func<SecurityAttributes, nint> make)
        {
            Must(ConvertStringSecurityDescriptorToSecurityDescriptorW(who, 1, out nint rules, 0), Lang.Build.PrepareScreen);
            try
            {
                nint made = make(new() { Length = (uint)sizeof(SecurityAttributes), Descriptor = rules });
                Must(made != 0, Lang.Build.PrepareScreen);
                return made;
            }
            finally { LocalFree(rules); }
        }
    }

    /// <summary>
    /// Without administrator rights, Windows itself names a station, after the user's sign-in. Browsers and many other programs
    /// make one for what they lock in, too. Then this would get theirs, which nothing in our cage may use, and every program
    /// that needs a screen would end before it begins. So it's made under a sign-in of its own, which ends right away. That one
    /// only stands for the user on this PC, needs no password and opens nothing.
    /// </summary>
    static nint Station(SecurityAttributes rules)
    {
        nint made = 0;
        if (LogonUserW(Environment.UserName, Environment.UserDomainName, "", 9, 3, out nint other))
        {
            if (ImpersonateLoggedOnUser(other))
                try { made = CreateWindowStationW(null, 1, 0x02000000, rules); } // 1: never one that's there already.
                finally { if (!RevertToSelf()) Environment.FailFast(Lang.Build.PrepareScreen); }
            CloseHandle(other);
        }
        return made != 0 ? made : CreateWindowStationW(null, 0, 0x02000000, rules);
    }

    static string Text(nint sid) => new SecurityIdentifier(sid).Value;

    /// <summary>
    /// The user's sign-in without most of its rights: no administrator, no privileges, and without the part that opens the
    /// user's own screen. Windows lets anything in a cage go there that has it. A program that's "shown" to the user keeps that.
    /// </summary>
    static nint Lesser(bool shown = false)
    {
        const uint disableMost = 1, primary = 0x0001 | 0x0002 | 0x0008 | 0x0080; // Assign, duplicate, query, change its defaults.
        Must(OpenProcessToken(GetCurrentProcess(), primary, out nint own), Lang.Build.PrepareSandbox);
        nint groups = 0, administrators = 0, me = 0, rules = 0;
        try
        {
            GetTokenInformation(own, 28, 0, 0, out uint size); // The sign-in's own identity.
            groups = Marshal.AllocHGlobal((nint)Math.Max(size, 64));
            Must(GetTokenInformation(own, 28, groups, size, out _), Lang.Build.PrepareSandbox);
            Must(ConvertStringSidToSidW("S-1-5-32-544", out administrators), Lang.Build.PrepareSandbox);
            SidAndAttributes* without = stackalloc SidAndAttributes[2];
            without[0] = new() { Sid = administrators };
            uint count = 1;
            if (!shown && *(uint*)groups > 0) without[count++] = new() { Sid = ((SidAndAttributes*)((byte*)groups + sizeof(nint)))->Sid };
            Must(CreateRestrictedToken(own, disableMost, count, without, 0, 0, 0, 0, out nint lesser), Lang.Build.PrepareSandbox);
            // If SourceBK itself runs as administrator, what it starts belongs to the administrators. Without that group, it couldn't even get at itself.
            string user = WindowsIdentity.GetCurrent().User!.Value;
            if (!ConvertStringSidToSidW(user, out me) || !SetTokenInformation(lesser, 4, &me, (uint)sizeof(nint)) ||
                !ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{user})(A;;GA;;;SY)", 1, out rules, 0) || !GetSecurityDescriptorDacl(rules, out _, out nint list, out _) || !SetTokenInformation(lesser, 6, &list, (uint)sizeof(nint)))
            {
                int why = Marshal.GetLastPInvokeError();
                CloseHandle(lesser);
                throw new Problem(Lang.Build.Windows(Lang.Build.PrepareSandbox, new Win32Exception(why).Message));
            }
            return lesser;
        }
        finally
        {
            CloseHandle(own);
            if (groups != 0) Marshal.FreeHGlobal(groups);
            foreach (nint pointer in new[] { administrators, me, rules }) if (pointer != 0) LocalFree(pointer);
        }
    }

    /// <summary>One identity per program, so that one program's build can't touch another program's folder.</summary>
    static nint Container(string name)
    {
        int result = CreateAppContainerProfile(name, "SourceBK build", "Building software from source", 0, 0, out nint sid);
        if (result == unchecked((int)0x800700B7)) result = DeriveAppContainerSidFromAppContainerName(name, out sid); // It exists already.
        if (result != 0) throw new Problem(Lang.Build.NoSandbox(result));
        return sid;
    }

    public static SecurityIdentifier Identity(string name)
    {
        nint sid = Container(name);
        try { return new(sid); }
        finally { FreeSid(sid); }
    }

    public static void Forget(string name) => DeleteAppContainerProfile(name);

    /// <summary>Lets one cage into a folder. Set while the folder is still empty, so that all files in it inherit it.</summary>
    public static void Allow(string name, string folder, bool write)
    {
        Allow(Identity(name), folder, write);
    }

    /// <summary>
    /// Opens a folder to the builds of one program. They need a little more than files do: Node.js only makes a linked folder
    /// where it could also change who gets to it, and the parts of a project in several pieces are such links. And what
    /// SourceBK puts there as an administrator belongs to all of those, who don't count in a cage. So the user is let in by name.
    /// </summary>
    public static void AllowBuilds(string name, string folder)
    {
        Allow(name, folder, true);
        const InheritanceFlags all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        DirectoryInfo info = new(folder);
        DirectorySecurity security = info.GetAccessControl(AccessControlSections.Access);
        SecurityIdentifier who = Identity(name), user = WindowsIdentity.GetCurrent().User!;
        const FileSystemRights links = FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        List<FileSystemAccessRule> there = [.. security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()], more = [];
        if (!there.Any(r => r.IdentityReference == user && r.AccessControlType == AccessControlType.Allow && r.FileSystemRights == FileSystemRights.FullControl && r.InheritanceFlags == all))
            more.Add(new(user, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        if (!there.Any(r => r.IdentityReference == who && (r.FileSystemRights & links) == links))
            more.Add(new(who, links, InheritanceFlags.ContainerInherit, PropagationFlags.InheritOnly, AccessControlType.Allow)); // For the folders in there, not for this one.
        if (more.Count == 0) return;
        foreach (FileSystemAccessRule rule in more) security.AddAccessRule(rule);
        info.SetAccessControl(security);
    }

    /// <summary>Lets every cage read a folder: the shared tools, which hold nothing private.</summary>
    public static void AllowAll(string folder) => Allow(new SecurityIdentifier("S-1-15-2-1"), folder, false);

    /// <summary>
    /// Lets one cage put new files and folders into a folder and do what it wants with those. What's in there already stays
    /// as it is for it. So this may not be handed on to that, as Windows usually does.
    /// </summary>
    public static void AllowNew(string name, string folder)
    {
        const int add = 0x2 | 0x4; // Files, and folders.
        SecurityIdentifier who = Identity(name);
        RawSecurityDescriptor rules = Rules(folder);
        RawAcl list = rules.DiscretionaryAcl!;
        if (list.Cast<GenericAce>().Any(a => a is CommonAce { AceType: AceType.AccessAllowed } own && own.SecurityIdentifier == who && (own.AccessMask & add) == add && (own.AceFlags & AceFlags.InheritOnly) == 0)) return;
        int at = 0; // After refusals, before what was inherited.
        while (at < list.Count && (list[at].AceFlags & AceFlags.Inherited) == 0 && list[at].AceType != AceType.AccessAllowed) at++;
        list.InsertAce(at, new CommonAce(AceFlags.None, AceQualifier.AccessAllowed, add, who, false, null));
        list.InsertAce(at, new CommonAce(AceFlags.ContainerInherit | AceFlags.ObjectInherit | AceFlags.InheritOnly, AceQualifier.AccessAllowed, (int)(FileSystemRights.Modify | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.Synchronize), who, false, null));
        Set(folder, rules);
    }

    /// <summary>
    /// Makes sure that one cage can't change these files and folders. What SourceBK puts into a folder with "AllowNew" is
    /// new there, too, and Windows opens that to the cage like anything else that's new.
    /// </summary>
    public static void ForbidChanges(string name, IEnumerable<string> paths)
    {
        SecurityIdentifier who = Identity(name);
        Parallel.ForEach(paths, path =>
        {
            RawSecurityDescriptor rules = Rules(path);
            RawAcl list = rules.DiscretionaryAcl!;
            bool open = false;
            const int look = (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize);
            foreach (GenericAce one in list)
                if (one is CommonAce { AceType: AceType.AccessAllowed } own && own.SecurityIdentifier == who && (own.AccessMask & ~look) != 0) { own.AccessMask &= look; open = true; } // Not taken out: .NET sums up what Windows has in several, so this can also be what lets it read.
            if (open) Set(path, rules);
        });
    }

    static RawSecurityDescriptor Rules(string path) =>
        new((File.Exists(path) ? new FileInfo(path).GetAccessControl(AccessControlSections.Access) : (FileSystemSecurity)new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access)).GetSecurityDescriptorBinaryForm(), 0);

    static void Set(string path, RawSecurityDescriptor rules)
    {
        if ((rules.ControlFlags & ControlFlags.DiscretionaryAclAutoInherited) != 0) rules.SetFlags(rules.ControlFlags | ControlFlags.DiscretionaryAclAutoInheritRequired);
        byte[] bytes = new byte[rules.BinaryLength];
        rules.GetBinaryForm(bytes, 0);
        Must(SetFileSecurityW(path, 4, bytes), Lang.Build.PrepareSandbox); // The plain function. It touches only this one.
    }

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFileSecurityW(string file, uint what, byte[] rules);

    /// <summary>Takes back whatever one cage may do in a folder, or with a file.</summary>
    public static void Disallow(string name, string path)
    {
        SecurityIdentifier who = Identity(name);
        if (File.Exists(path))
        {
            FileInfo file = new(path);
            FileSecurity rules = file.GetAccessControl(AccessControlSections.Access);
            rules.PurgeAccessRules(who);
            file.SetAccessControl(rules);
            return;
        }
        DirectoryInfo folder = new(path);
        DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
        security.PurgeAccessRules(who);
        folder.SetAccessControl(security);
    }

    static void Allow(SecurityIdentifier who, string folder, bool write)
    {
        if (File.Exists(folder))
        {
            FileInfo file = new(folder);
            FileSecurity rules = file.GetAccessControl(AccessControlSections.Access);
            rules.AddAccessRule(new(who, write ? FileSystemRights.Modify : FileSystemRights.ReadAndExecute, AccessControlType.Allow));
            file.SetAccessControl(rules);
            return;
        }
        DirectoryInfo info = new(folder);
        DirectorySecurity security = info.GetAccessControl(AccessControlSections.Access);
        FileSystemRights rights = write ? FileSystemRights.Modify | FileSystemRights.DeleteSubdirectoriesAndFiles : FileSystemRights.ReadAndExecute;
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (rule.IdentityReference == who && (rule.FileSystemRights & rights) == rights && rule.InheritanceFlags == (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)) return;
        security.AddAccessRule(new(who, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        info.SetAccessControl(security);
    }

    // ---- The leash ----

    static nint Job(bool caged)
    {
        nint job = CreateJobObjectW(0, 0);
        Limits limits = new() { Flags = 0x2000 }; // Everything in it ends when the last handle closes.
        Must(job != 0 && SetInformationJobObject(job, 9, &limits, sizeof(Limits)), Lang.Build.PrepareLeash);
        // No clipboard, no windows of other programs, no logging off or changing the display.
        uint screen = 0x1 | 0x2 | 0x4 | 0x8 | 0x10 | 0x20 | 0x40 | 0x80;
        if (caged) Must(SetInformationJobObject(job, 4, &screen, sizeof(uint)), Lang.Build.PrepareLeash);
        return job;
    }

    // ---- Starting ----

    static (string Exe, string Command) CommandLine(Launch launch)
    {
        StringBuilder line = new(Quote(launch.Exe));
        foreach (string arg in launch.Args) line.Append(' ').Append(Quote(arg));
        if (!launch.Exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) && !launch.Exe.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)) return (launch.Exe, line.ToString());
        // Batch files need cmd.exe, which gives some characters a meaning of their own. None of them belong in a build step.
        if (launch.Args.Any(a => a.AsSpan().IndexOfAny("\"%&|<>^!\r\n") >= 0)) throw new Problem(Lang.Build.Characters(Path.GetFileName(launch.Exe)));
        return (Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"cmd.exe /d /s /c \"{line}\"");
    }

    /// <summary>Quotes a word the way Windows programs take it apart again.</summary>
    internal static string Quote(string word)
    {
        if (word.Length > 0 && word.AsSpan().IndexOfAny(" \t\n\v\"") < 0) return word;
        StringBuilder text = new("\"");
        int slashes = 0;
        foreach (char c in word)
        {
            if (c == '\\') { slashes++; continue; }
            text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
            slashes = 0;
        }
        return text.Append('\\', slashes * 2).Append('"').ToString();
    }

    static char[] Block(IReadOnlyDictionary<string, string> env)
    {
        StringBuilder block = new();
        foreach ((string key, string value) in env.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)) block.Append(key).Append('=').Append(value).Append('\0');
        return [.. block.Append('\0').ToString(), '\0'];
    }

    static void Must(bool ok, string what)
    {
        if (!ok) throw new Problem(Lang.Build.Windows(what, new Win32Exception(Marshal.GetLastPInvokeError()).Message));
    }

    [StructLayout(LayoutKind.Sequential)] struct SecurityAttributes { public uint Length; public nint Descriptor; public int Inherit; }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInformation { public nint Process, Thread; public uint ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Sequential)] struct SidAndAttributes { public nint Sid; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential)] struct Capabilities { public nint AppContainer; public SidAndAttributes* List; public uint Count, Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfo
    {
        public uint Size; public nint Reserved, Desktop, Title;
        public uint X, Y, Width, Height, Columns, Rows, Fill, Flags;
        public ushort Show, Reserved2Size; public nint Reserved2, Input, Output, Error, Attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Limits
    {
        public long ProcessTime, JobTime; public uint Flags; public nuint Smallest, Largest; public uint Active; public nuint Affinity; public uint Priority, Scheduling;
        public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes; public nuint ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }

    [LibraryImport("kernel32.dll")] private static partial uint SetErrorMode(uint mode);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EnumDesktopWindows(nint screen, delegate* unmanaged<nint, nint, int> each, nint with);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint window, int* at);
    [LibraryImport("user32.dll")] private static partial int GetWindowLongW(nint window, int which);
    [LibraryImport("user32.dll")] private static partial int GetWindowTextW(nint window, char* text, int size);
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessW(string exe, char* line, nint process, nint thread, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint flags, char* env, string folder, StartupInfo* info, ProcessInformation* started);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreatePipe(out nint read, out nint write, in SecurityAttributes attributes, uint size);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetHandleInformation(nint handle, uint mask, uint flags);
    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateFileW(string name, uint access, uint share, in SecurityAttributes attributes, uint creation, uint flags, nint template);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InitializeProcThreadAttributeList(nint list, uint count, uint flags, ref nuint size);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateProcThreadAttribute(nint list, uint flags, nuint attribute, void* value, nuint size, nint previous, nint returned);
    [LibraryImport("kernel32.dll")] private static partial void DeleteProcThreadAttributeList(nint list);
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial uint WaitForSingleObject(SafeProcessHandle handle, uint time);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(SafeProcessHandle handle, out uint code);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseHandle(nint handle);
    [LibraryImport("kernel32.dll")] private static partial nint LocalFree(nint pointer);
    [LibraryImport("kernel32.dll", SetLastError = true)] private static partial nint CreateJobObjectW(nint attributes, nint name);
    [LibraryImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(nint job, int kind, void* info, int size);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool QueryInformationJobObject(nint job, int kind, void* info, uint size, nint returned);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool TerminateJobObject(nint job, uint code);
    [LibraryImport("kernel32.dll")] private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint id);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsProcessInJob(nint process, nint job, [MarshalAs(UnmanagedType.Bool)] out bool result);
    [LibraryImport("ntdll.dll")] private static partial int NtSuspendProcess(nint process);
    [LibraryImport("ntdll.dll")] private static partial int NtResumeProcess(nint process);
    [LibraryImport("userenv.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CreateAppContainerProfile(string name, string display, string description, nint capabilities, uint count, out nint sid);
    [LibraryImport("userenv.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int DeriveAppContainerSidFromAppContainerName(string name, out nint sid);
    [LibraryImport("userenv.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int DeleteAppContainerProfile(string name);
    [LibraryImport("advapi32.dll")] private static partial nint FreeSid(nint sid);
    [LibraryImport("user32.dll")] private static partial nint GetProcessWindowStation();
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetUserObjectInformationW(nint thing, int what, void* room, uint size, out uint needed);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool LogonUserW(string user, string domain, string password, uint kind, uint provider, out nint token);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ImpersonateLoggedOnUser(nint token);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool RevertToSelf();
    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access, in SecurityAttributes attributes);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseDesktop(nint screen);
    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateWindowStationW(string? name, uint flags, uint access, in SecurityAttributes attributes);
    [LibraryImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetProcessWindowStation(nint station);
    [LibraryImport("kernel32.dll")] private static partial nint GetCurrentProcess();
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenProcessToken(nint process, uint access, out nint token);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetTokenInformation(nint token, int what, nint room, uint size, out uint needed);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetTokenInformation(nint token, int what, void* value, uint size);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSecurityDescriptorDacl(nint rules, [MarshalAs(UnmanagedType.Bool)] out bool there, out nint list, [MarshalAs(UnmanagedType.Bool)] out bool usual);
    [LibraryImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateRestrictedToken(nint token, uint flags, uint count, SidAndAttributes* without, uint privileges, nint which, uint only, nint those, out nint lesser);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessAsUserW(nint token, string exe, char* line, nint process, nint thread, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint flags, char* env, string folder, StartupInfo* info, ProcessInformation* started);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out nint rules, nint size);
    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSidToSidW(string text, out nint sid);
}
