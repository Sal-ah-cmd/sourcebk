namespace SourceBK;

/// <summary>What was changed in one version of a program. It lies in that version's folder, next to the originals.</summary>
public sealed record Changed : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string? Icon { get; set; }   // Which of the user's icons it was made for.
    public string? File { get; set; }   // The program file that has it now.
    public string? Sha256 { get; set; } // And what that file is since then. The record of the build only knows the original.
    public string? Why { get; set; }    // What was in the way, if the program file couldn't take it.
}

/// <summary>
/// What the user made of a program: another icon, and files of their own (see Swaps). It's kept apart from the program and put back into every version that
/// comes in. The program's own file is kept too, so the original is always there.
/// </summary>
public static class Own
{
    internal const string Originals = ".sourcebk.originals";
    const string Note = "changed.json";

    /// <summary>True for a file that SourceBK put next to a program. It isn't part of the build, and not the user's either.</summary>
    public static bool Aside(string file) => file.StartsWith(Originals + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Extensions.Aside(file);

    static string Name(string icon) => $"icon-{icon}.ico";
    public static string PathOf(Entry entry, string icon) => Path.Combine(entry.Folder.Own, Name(icon));

    /// <summary>The user's icon for this program, if it's used now.</summary>
    public static string? Icon(Entry entry) => entry.Choices.Icon is { } icon && Path.Combine(entry.Folder.Own, Name(icon)) is var file && File.Exists(file) ? file : null;

    /// <summary>An icon the user had given it before and doesn't use now.</summary>
    public static string? Spare(Entry entry) =>
        entry.Choices.Icon != null || !Directory.Exists(entry.Folder.Own) ? null : Directory.GetFiles(entry.Folder.Own, Name("*")).OrderByDescending(File.GetLastWriteTimeUtc).Select(f => Path.GetFileNameWithoutExtension(f)[5..]).FirstOrDefault();

    /// <summary>Keeps an icon. Its name is its fingerprint, because Windows remembers pictures by their file's name.</summary>
    public static string Add(ProgramFolder folder, byte[] icon)
    {
        _ = Icons.Read(icon);
        string name = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(icon))[..12], file = Path.Combine(folder.Own, Name(name));
        Directory.CreateDirectory(folder.Own);
        if (!File.Exists(file)) { File.WriteAllBytes(file + ".new", icon); File.Move(file + ".new", file, true); }
        else File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
        return name;
    }

    /// <summary>The last few are kept. A shortcut that the user pinned somewhere still points to an older one, and would lose its picture.</summary>
    public static void Tidy(ProgramFolder folder)
    {
        foreach (string file in Directory.GetFiles(folder.Own, Name("*")).OrderByDescending(File.GetLastWriteTimeUtc).Skip(5))
            try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Takes the folder with the originals away once there's nothing in it anymore.</summary>
    internal static void Tidy(string app)
    {
        if (Path.Combine(app, Originals) is var all && Directory.Exists(all) && Files.List(all).Count == 0) Files.Delete(all);
    }

    public static Changed Of(string app)
    {
        string note = Path.Combine(app, Originals, Note);
        if (!File.Exists(note)) return new();
        try { return Json.Read(File.ReadAllText(note), Json.Default.Changed); }
        catch (Problem) { return new(); }
    }

    /// <summary>The program file as it was built.</summary>
    public static string Original(string app, string start) => Path.Combine(app, Originals, start) is var kept && File.Exists(kept) ? kept : Path.Combine(app, start);

    static string? Wanted(ProgramFolder folder, Choices choices) => choices.Icon is { } icon && choices.IconInside != false && File.Exists(Path.Combine(folder.Own, Name(icon))) ? icon : null;

    static bool Goes(Built? built) => built?.Start?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>True if a version has the icon it should have, or can't have it.</summary>
    public static bool Fits(string app, Built? built, ProgramFolder folder, Choices choices) => IconFits(app, built, folder, choices) && Swaps.Fits(app, built, folder);

    static bool IconFits(string app, Built? built, ProgramFolder folder, Choices choices) =>
        !Goes(built) || !Directory.Exists(app) || Wanted(folder, choices) is var wanted && Of(app).Icon == wanted && (wanted != null || !File.Exists(Path.Combine(app, Originals, built!.Start!)));

    /// <summary>
    /// Puts the user's icon into a program file, or the original back. The file is replaced in one step, by a changed copy of
    /// the original. So there's always a whole program there, whatever happens in between.
    /// </summary>
    public static void Dress(string app, Built? built, ProgramFolder folder, Choices choices)
    {
        Swaps.Dress(app, built, folder);
        if (IconFits(app, built, folder, choices)) return;
        string start = built!.Start!, exe = Path.Combine(app, start), kept = Path.Combine(app, Originals, start), fresh = exe + ".new";
        string? wanted = Wanted(folder, choices), why = null;
        try
        {
            if (wanted != null)
            {
                Files.Retry(() => File.Copy(File.Exists(kept) ? kept : exe, fresh, true));
                why = Executable.Put(fresh, File.ReadAllBytes(Path.Combine(folder.Own, Name(wanted))));
            }
            if (wanted == null || why != null)
            {
                if (File.Exists(kept)) Files.Retry(() => File.Move(kept, exe, true));
                if (File.Exists(Path.Combine(app, Originals, Note))) File.Delete(Path.Combine(app, Originals, Note));
                Tidy(app);
                if (why != null) Files.Write(Path.Combine(app, Originals, Note), Json.Text(new Changed { Icon = wanted, Why = why }));
                return;
            }
            if (!File.Exists(kept))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                File.Copy(exe, kept + ".new", true);
                File.Move(kept + ".new", kept, true);
            }
            Changed note = new() { Icon = wanted, File = start, Sha256 = Files.Hash(fresh) };
            Files.Retry(() => File.Move(fresh, exe, true));
            Files.Write(Path.Combine(app, Originals, Note), Json.Text(note));
        }
        finally { File.Delete(fresh); }
    }
}
