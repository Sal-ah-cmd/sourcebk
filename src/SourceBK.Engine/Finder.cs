using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Finds the program that a build made, when nobody said what it's called or where it ends up.</summary>
public static partial class Finder
{
    [GeneratedRegex(@"(^|[^a-z])(unit)?(tests?|bench(mark)?|examples?|demo|gen|setup|install(er)?|uninst\w*|unins\d*|crashpad|crash\w*|updater?|helper|console|cli|server|service|worker|tool|compiler|deploy|launcher|sample|sandbox)([^a-z]|$)", RegexOptions.IgnoreCase)] private static partial Regex Side();
    [GeneratedRegex(@"(^|/)(CMakeFiles|node_modules|\.git|_deps|vcpkg_installed|obj|tests?|\.sconf_temp|win-unpacked/resources|site-packages|python/pythonw?\.exe|python/Lib)(/|$)", RegexOptions.IgnoreCase)] private static partial Regex Elsewhere();
    [GeneratedRegex(@"\.(obj|o|ninja|ilk|exp|lib|a|pdb|iobj|ipdb|recipe|tlog|log|pch|gch|d|dblite)$|^(CMakeCache\.txt|cmake_install\.cmake|Makefile|CMakeFiles|CTestTestfile\.cmake|compile_commands\.json|\.ninja_\w+|obj|build_deps|lib_cache|\.sconsign.*)$", RegexOptions.IgnoreCase)] private static partial Regex Leftover();

    [GeneratedRegex(@"(^|[-_.])(unit)?tests?\.exe$", RegexOptions.IgnoreCase)] private static partial Regex Test();
    public static bool IsTest(string name) => Test().IsMatch(name);

    public static bool IsLeftover(string name) => Leftover().IsMatch(name);

    /// <summary>True for the name of something that belongs to a project without being its program: a test, a tool, a helper.</summary>
    public static bool IsSide(string name) => Side().IsMatch(name);

    static string Letters(string name) => new([.. name.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    /// <summary>How much one name is like the other. "godot.windows.editor.x86_64" is quite like "godot".</summary>
    public static int Alike(string name, string wanted)
    {
        string a = Letters(name), b = Letters(wanted);
        if (a.Length == 0 || b.Length == 0) return 0;
        return a == b ? 100 : a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal) && a.Length > 3 ? 60 : a.Contains(b, StringComparison.Ordinal) ? 40 : 0;
    }

    /// <summary>The most likely program among some files, given as paths in a folder. Null if there's none.</summary>
    public static string? Best(string folder, IEnumerable<string> files, IReadOnlyList<string> names, bool windows)
    {
        string? best = null;
        double most = double.MinValue;
        foreach (string file in files.Select(f => f.Replace('\\', '/')))
        {
            if (Elsewhere().IsMatch(file)) continue;
            string at = Path.Combine(folder, file), name = windows ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(file);
            if (windows ? !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) : !Starts(at)) continue;
            double score = names.Max(n => Alike(name, n)) - 2 * file.Count(c => c == '/') + Math.Log2(Math.Max(1, new FileInfo(at).Length >> 10));
            if (Side().IsMatch(name)) score -= 50;
            if (windows && Windowed(at)) score += 15;
            if (score > most) (best, most) = (file, score);
        }
        return best;
    }

    /// <summary>Linux: something that runs, not a library and not a script.</summary>
    static bool Starts(string file)
    {
        if (OperatingSystem.IsWindows() || (File.GetUnixFileMode(file) & UnixFileMode.UserExecute) == 0 || Path.GetFileName(file).Contains(".so")) return false;
        using FileStream stream = File.OpenRead(file);
        Span<byte> start = stackalloc byte[4];
        return stream.ReadAtLeast(start, 4, false) == 4 && start.SequenceEqual("\u007fELF"u8);
    }

    /// <summary>True for a program with windows, false for one that belongs into a command prompt.</summary>
    static bool Windowed(string file) => Subsystem(file) == 2;

    /// <summary>True for one that belongs into a command prompt. Some of those open windows all the same.</summary>
    public static bool InConsole(string file) => Subsystem(file) == 3;

    static int Subsystem(string file)
    {
        using FileStream stream = File.OpenRead(file);
        Span<byte> start = stackalloc byte[1024];
        int got = stream.ReadAtLeast(start, start.Length, false);
        if (got < 64 || start[0] != 'M' || start[1] != 'Z') return 0;
        int pe = BinaryPrimitives.ReadInt32LittleEndian(start[0x3C..]);
        return pe > 0 && pe + 94 <= got ? start[pe + 92] : 0;
    }

    /// <summary>True if a program has files of its own around it, not just other programs and leftovers.</summary>
    public static bool Furnished(string folder, string file) =>
        file.Contains('/') && Around(folder, file, false).Any(f => Directory.Exists(f) || !f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What belongs to a program that was found outside "out". A folder with nothing but finished files in it is taken whole;
    /// from one that is also the build's workbench, only the program and its libraries.
    /// </summary>
    public static List<string> Around(string folder, string file, bool top)
    {
        string dir = Path.GetDirectoryName(Path.Combine(folder, file))!;
        bool workbench = top || Directory.EnumerateFileSystemEntries(dir).Select(Path.GetFileName).Any(n => n is "CMakeFiles" or "CMakeCache.txt" or "Makefile" or "cmake_install.cmake" || n!.EndsWith(".obj", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".o", StringComparison.Ordinal));
        return workbench ? [Path.Combine(folder, file), .. Directory.GetFiles(dir).Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))]
            : [.. Directory.GetFileSystemEntries(dir).Where(f => !IsLeftover(Path.GetFileName(f)) && !IsTest(Path.GetFileName(f)))];
    }
}
