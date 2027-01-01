using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SourceBK;

/// <summary>What a font file says it is. "Name" is what Windows calls it, such as "Pixelify Sans Bold".</summary>
public sealed record Face(string Family, string Style, string Name, bool Curves)
{
    /// <summary>Reads the names in a font file. Null if it isn't one that Windows takes, or if something in it makes no sense.</summary>
    public static Face? Read(string file)
    {
        if (!new FileInfo(file).Exists || new FileInfo(file).Length is < 12 or > 128 << 20) return null;
        byte[] all = File.ReadAllBytes(file);
        ReadOnlySpan<byte> data = all;
        uint kind = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (kind is not (0x00010000 or 0x4F54544F)) return null; // TrueType, or "OTTO". Not a collection, and not one that's packed for the web.
        int tables = BinaryPrimitives.ReadUInt16BigEndian(data[4..]);
        if (12 + tables * 16 > data.Length) return null;
        ReadOnlySpan<byte> names = default;
        bool shapes = false;
        for (int i = 0; i < tables; i++)
        {
            ReadOnlySpan<byte> table = data[(12 + i * 16)..];
            uint at = BinaryPrimitives.ReadUInt32BigEndian(table[8..]), length = BinaryPrimitives.ReadUInt32BigEndian(table[12..]);
            if (at > data.Length || length > data.Length - at) return null;
            string tag = Encoding.ASCII.GetString(table[..4]);
            if (tag == "name") names = data.Slice((int)at, (int)length);
            else if (tag is "glyf" or "CFF " or "CFF2" or "CBDT" or "sbix") shapes = true;
        }
        if (!shapes || names.Length < 6) return null;
        int count = BinaryPrimitives.ReadUInt16BigEndian(names[2..]), texts = BinaryPrimitives.ReadUInt16BigEndian(names[4..]);
        Dictionary<int, string> said = [];
        for (int i = 0; i < count && 6 + (i + 1) * 12 <= names.Length; i++)
        {
            ReadOnlySpan<byte> one = names[(6 + i * 12)..];
            int system = BinaryPrimitives.ReadUInt16BigEndian(one), language = BinaryPrimitives.ReadUInt16BigEndian(one[4..]), what = BinaryPrimitives.ReadUInt16BigEndian(one[6..]);
            int length = BinaryPrimitives.ReadUInt16BigEndian(one[8..]), at = texts + BinaryPrimitives.ReadUInt16BigEndian(one[10..]);
            if (system != 3 || what is not (1 or 2 or 4) || at + length > names.Length || said.ContainsKey(what) && language != 0x409) continue;
            string text = new([.. Encoding.BigEndianUnicode.GetString(names.Slice(at, length)).Where(c => !char.IsControl(c)).Take(120)]);
            if (text.Trim().Length > 0) said[what] = text.Trim();
        }
        return said.GetValueOrDefault(1) is { } family ? new(family, said.GetValueOrDefault(2) ?? "Regular", said.GetValueOrDefault(4) ?? family, kind == 0x4F54544F) : null;
    }
}

/// <summary>
/// Installs fonts for this user only, so no administrator rights are needed. Windows gets copies: it holds on to a font for as
/// long as any program uses it, and then the one in SourceBK's folder couldn't be updated.
/// </summary>
public sealed partial class FontDestination(Home home) : IDestination
{
    const string List = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";
    static string There => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");

    [GeneratedRegex(@"(^|/)(node_modules|\.git|tests?|proofs?|documentation|docs?)(/|$)", RegexOptions.IgnoreCase)] private static partial Regex Elsewhere();

    /// <summary>
    /// The fonts to install out of many files. Projects often have the same ones in several forms. Then it's the kind that
    /// looks best on Windows, one file for each style, and the one with all styles in it only if there's nothing else.
    /// </summary>
    public static List<(string File, Face Face)> Best(string folder, IEnumerable<string> files)
    {
        List<(string File, Face Face)> all = [];
        foreach (string file in files.Select(f => f.Replace('\\', '/')).Where(f => (f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)) && !Elsewhere().IsMatch(f)).Take(2000))
            if (Face.Read(Path.Combine(folder, file)) is { } face) all.Add((file, face));
        static bool Variable(string file) => file.Contains('[') || Regex.IsMatch(file, @"(^|[/_-])(variable|vf)([/_.-]|$)", RegexOptions.IgnoreCase);
        static int Worth((string File, Face Face) f) => (Variable(f.File) ? -20 : 0) + (f.File.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ? 5 : 0) + (f.File.Contains("hinted", StringComparison.OrdinalIgnoreCase) && !f.File.Contains("unhinted", StringComparison.OrdinalIgnoreCase) ? 2 : 0) - f.File.Count(c => c == '/');
        List<(string File, Face Face)> best = [.. all.GroupBy(f => f.Face.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.OrderByDescending(Worth).First())];
        // Where there's a file for each style, the variable one would only be the same family once more.
        HashSet<string> plain = new(best.Where(f => !Variable(f.File)).Select(f => f.Face.Family), StringComparer.OrdinalIgnoreCase);
        return [.. best.Where(f => !Variable(f.File) || !plain.Any(p => p.StartsWith(f.Face.Family, StringComparison.OrdinalIgnoreCase))).OrderBy(f => f.Face.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The fonts of an installed one.</summary>
    public static List<(string File, Face Face)> Of(Entry entry) =>
        entry.Kind != Kinds.Font || entry.Installed == null || !Directory.Exists(entry.Folder.App) ? [] : [.. Directory.GetFiles(entry.Folder.App).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ttf" or ".otf").Select(f => (Path.GetFileName(f), Face.Read(f))).Where(f => f.Item2 != null).Select(f => (f.Item1, f.Item2!)).OrderBy(f => f.Item2.Name, StringComparer.OrdinalIgnoreCase)];

    static string Entry(Face face) => $"{face.Name} ({(face.Curves ? "OpenType" : "TrueType")})";
    static string Note(Entry entry) => Path.Combine(entry.Folder.Root, "fonts.json"); // Not the one of the add-ons, or that would think they are its.
    static SortedDictionary<string, string> Noted(Entry entry) => File.Exists(Note(entry)) ? Json.Read(File.ReadAllText(Note(entry)), Json.Default.Put).Places.GetValueOrDefault("fonts") ?? new() : new(); // What Windows calls it, and its file.

    public bool Handles(Entry entry) => OperatingSystem.IsWindows() && entry.Kind == Kinds.Font && entry.Choices.Install == null;
    public bool Placed(Entry entry) => OperatingSystem.IsWindows() && Noted(entry).Count > 0;
    public IEnumerable<Trace> Traces(Entry entry) => OperatingSystem.IsWindows() ? Noted(entry).Keys.Select(n => new Trace(Trace.Font, Plain(n))) : [];

    /// <summary>A font's name without the kind that Windows writes behind it.</summary>
    static string Plain(string name) => name.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var at ? name[..at] : name;

    /// <summary>The ones that Windows has already from somewhere else. Those stay as they are.</summary>
    public static List<string> Taken(Entry entry)
    {
        if (!OperatingSystem.IsWindows()) return [];
        SortedDictionary<string, string> ours = Noted(entry);
        using RegistryKey? user = Registry.CurrentUser.OpenSubKey(List), all = Registry.LocalMachine.OpenSubKey(List);
        return [.. Of(entry).Where(f => Entry(f.Face) is var name && !ours.ContainsKey(name) && (user?.GetValue(name) != null || all?.GetValue(name) != null)).Select(f => f.Face.Name)];
    }

    public static bool Installed(Entry entry) => OperatingSystem.IsWindows() && Noted(entry) is { Count: > 0 } ours && ours.Values.Any(File.Exists);

    public void Place(Entry entry, Settings settings)
    {
        if (!OperatingSystem.IsWindows()) return;
        SortedDictionary<string, string> had = Noted(entry), now = new(StringComparer.Ordinal);
        Directory.CreateDirectory(There);
        List<string> taken = Taken(entry);
        List<(string From, string To, string Name)> all = [];
        foreach ((string file, Face face) in Of(entry).Where(f => !taken.Contains(f.Face.Name) && !Library.Not(entry, Trace.Font, f.Face.Name)))
        {
            // Each version has a file of its own. The old one can't be written over while something shows text with it.
            string from = Path.Combine(entry.Folder.App, file), to = Path.Combine(There, $"{Path.GetFileNameWithoutExtension(file)}-{Files.Hash(from)[..8]}{Path.GetExtension(file)}");
            all.Add((from, to, Entry(face)));
        }
        List<string> old = [.. had.Values.Except(all.Select(f => f.To), Files.Names)];
        Unload(old);
        using (RegistryKey list = Registry.CurrentUser.CreateSubKey(List))
        {
            foreach ((string from, string to, string name) in all)
            {
                if (!File.Exists(to)) File.Copy(from, to);
                if (list.GetValue(name) as string != to) list.SetValue(name, to);
                if (had.GetValueOrDefault(name) != to) AddFontResourceW(to);
                now[name] = to;
            }
            foreach ((string name, string file) in had.Where(h => !now.ContainsKey(h.Key))) if (list.GetValue(name) as string == file) list.DeleteValue(name, false);
        }
        Drop(old);
        Write(entry, now);
        Sweep(now.Values);
        Refresh();
    }

    static void Write(Entry entry, SortedDictionary<string, string> now)
    {
        if (now.Count == 0) File.Delete(Note(entry));
        else Files.Write(Note(entry), Json.Text(new Put { Version = entry.Installed?.Version ?? "", Places = new() { ["fonts"] = now } }));
    }

    /// <summary>Font files that couldn't be deleted yet, because something still used them.</summary>
    public static string Left(Home home) => Path.Combine(home.Root, "fonts left.txt");

    /// <summary>Has Windows forget them. It counts how often each was added.</summary>
    static void Unload(IEnumerable<string> files)
    {
        foreach (string file in files.Where(f => Files.Inside(There, f))) for (int i = 0; i < 20 && RemoveFontResourceW(file); i++) { }
    }

    /// <summary>
    /// Deletes their files. Windows also looks at the list in the registry by itself, a little later, and does the same with what's
    /// gone from there. It needs the files for that. A program that still shows text with one keeps its file for now, and that's written down.
    /// </summary>
    void Drop(List<string> files)
    {
        if (files.Count == 0) return;
        Thread.Sleep(500);
        Unload(files);
        List<string> still = [.. files.Where(f => Files.Inside(There, f) && !Gone(f))];
        if (still.Count > 0) Files.Write(Left(home), string.Join('\n', [.. File.Exists(Left(home)) ? File.ReadAllLines(Left(home)) : [], .. still]));
    }

    static bool Gone(string file)
    {
        try { File.Delete(file); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Files of fonts that are long gone, but were in use at the time.</summary>
    void Sweep(IEnumerable<string> used)
    {
        if (!File.Exists(Left(home))) return;
        List<string> still = [.. File.ReadAllLines(Left(home)).Except(used, Files.Names).Where(f => Files.Inside(There, f) && File.Exists(f) && !Gone(f))];
        if (still.Count > 0) Files.Write(Left(home), string.Join('\n', still)); else File.Delete(Left(home));
    }

    public void Remove(Entry entry)
    {
        if (!OperatingSystem.IsWindows()) return;
        SortedDictionary<string, string> had = Noted(entry);
        Unload(had.Values);
        using (RegistryKey list = Registry.CurrentUser.CreateSubKey(List))
            foreach ((string name, string file) in had) if (list.GetValue(name) as string == file) list.DeleteValue(name, false);
        Drop([.. had.Values]);
        File.Delete(Note(entry));
        Sweep([]);
        Refresh();
    }

    /// <summary>Tells every open program that there are other fonts now.</summary>
    public void Refresh()
    {
        if (OperatingSystem.IsWindows()) SendMessageTimeoutW(0xFFFF, 0x001D, 0, 0, 2, 1000, out _);
    }

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int AddFontResourceW(string file);
    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool RemoveFontResourceW(string file);
    [LibraryImport("user32.dll")] private static partial nint SendMessageTimeoutW(nint window, uint message, nint a, nint b, uint flags, uint patience, out nint result);
}
