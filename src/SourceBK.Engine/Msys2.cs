using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// MSYS2: a collection of ready-made libraries and the GCC compiler for Windows. Many open source projects build with it.
/// SourceBK has a copy of its own. MSYS2's package manager fills it, and checks the signature of every package.
/// Builds only ever read it, and only use the parts of it that are ordinary Windows programs.
/// </summary>
public static partial class Msys2
{
    [GeneratedRegex(@"^mingw-w64-(?:ucrt-|clang-)?x86_64-(cmake|make|ninja|nodejs|scons|ccache|gdb|git|toolchain|python-pip|7zip|nsis|imagemagick|doxygen)$")] private static partial Regex Ours();
    [GeneratedRegex(@"^mingw-w64-(ucrt-|clang-)?x86_64-[\w.+-]+$")] private static partial Regex Package();

    const string Old = "mingw-w64-x86_64-";

    /// <summary>How package names start. MSYS2 is giving up its oldest collection, mingw64, and has moved everything to ucrt64.</summary>
    public static string Prefix(string system) => system.ToLowerInvariant() == "clang64" ? "mingw-w64-clang-x86_64-" : "mingw-w64-ucrt-x86_64-";

    /// <summary>The packages to get for a list from a project: today's names, and two small helpers that most builds expect.</summary>
    public static List<string> Complete(string wanted)
    {
        List<string> all = [.. wanted.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(Wanted).Select(p => p.StartsWith(Old, StringComparison.Ordinal) ? Prefix("ucrt64") + p[Old.Length..] : p)];
        return all.Count == 0 ? all : [.. all.Append(Prefix(System(all)) + "pkgconf").Append(Prefix(System(all)) + "gettext-tools").Distinct()];
    }

    /// <summary>Libraries and compilers. What SourceBK has already, or what doesn't run in a sandbox, isn't fetched again.</summary>
    public static bool Wanted(string package) => Package().IsMatch(package) && !Ours().IsMatch(package);

    /// <summary>Which collection a list of packages belongs to.</summary>
    public static string System(IEnumerable<string> packages) => packages.Any(p => p.StartsWith("mingw-w64-clang-", StringComparison.Ordinal)) ? "clang64" : "ucrt64";

    /// <summary>Puts the packages into "root", which holds a fresh or an older copy of MSYS2.</summary>
    public static void Fill(string root, List<string> packages, Action<string> line, CancellationToken cancel)
    {
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Path.Combine(root, "usr", "bin") + ";" + env["PATH"];
        env["MSYSTEM"] = "MSYS";
        env["CHERE_INVOKING"] = "1";
        List<string> wrong = [];
        int Run(string exe, params string[] args) => Runner.Run(new(Path.Combine(root, "usr", "bin", exe), args, root, env) { Background = true }, text =>
        {
            if (text.StartsWith("error:", StringComparison.Ordinal)) wrong.Add(text["error:".Length..].Trim());
            line(text);
        }, cancel);
        // The first start makes the list of keys that MSYS2 signs its packages with.
        if (!Directory.Exists(Path.Combine(root, "etc", "pacman.d", "gnupg")) && Run("bash.exe", "--login", "-c", "true") != 0) throw new Problem("MSYS2 couldn't be set up.");
        // Everything moves to the same day's versions, apart from MSYS2's own parts, which would have to be restarted for that.
        bool Get() => Run("pacman.exe", ["-Syu", "--noconfirm", "--needed", "--noprogressbar", "--ignore", "msys2-runtime,pacman,pacman-mirrors,bash,filesystem,mintty,msys2-keyring", .. packages]) == 0;
        if (!Get())
        {
            // Packages get renamed. One that was built from a project's newest source ("-git") often has a normal release by now.
            const string unknown = "target not found: ";
            HashSet<string> gone = [.. wrong.Where(w => w.StartsWith(unknown, StringComparison.Ordinal)).Select(w => w[unknown.Length..].Trim())];
            packages = [.. packages.Select(p => gone.Contains(p) && p.EndsWith("-git", StringComparison.Ordinal) ? p[..^4] : p)];
            string first = wrong.FirstOrDefault() ?? "";
            wrong.Clear();
            if (gone.Count == 0 || !gone.All(g => g.EndsWith("-git", StringComparison.Ordinal)) || !Get())
                throw new Problem($"MSYS2 couldn't get what this program needs: {(wrong.FirstOrDefault() ?? first) switch { "" => string.Join(", ", packages.Select(Short)), var why => why }}.");
        }
        foreach (string old in Directory.GetFiles(Path.Combine(root, "var", "cache", "pacman", "pkg"))) File.Delete(old); // The downloads. Their contents are unpacked now.
    }

    public static string Short(string package) => package.Replace(Prefix(System([package])), "").Replace(Old, "");

    [GeneratedRegex(@"msys64[\\/]+(ucrt64|clang64)[\\/]+(?:\.\.[\\/]+\1[\\/]+)?bin[\\/]+([\w.+-]+\.(?:dll|exe))", RegexOptions.IgnoreCase)] private static partial Regex Named();

    /// <summary>Notes every library of MSYS2 that a line of output names.</summary>
    public static void Lost(string line, HashSet<string> files)
    {
        if (line.Contains("msys64", StringComparison.Ordinal)) foreach (Match m in Named().Matches(line)) files.Add($"{m.Groups[1].Value.ToLowerInvariant()}/bin/{m.Groups[2].Value}");
    }

    /// <summary>Which packages some files are in. MSYS2 can look that up for everything it has, not only for what's here.</summary>
    public static List<string> Owners(string root, IEnumerable<string> files, CancellationToken cancel)
    {
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Path.Combine(root, "usr", "bin") + ";" + env["PATH"];
        env["MSYSTEM"] = "MSYS";
        List<string> said = [];
        int Run(params string[] args) => Runner.Run(new(Path.Combine(root, "usr", "bin", "pacman.exe"), args, root, env) { Background = true }, said.Add, cancel);
        if (Run("-Fy", "--noprogressbar") != 0) return [];
        List<string> owners = [];
        foreach (string file in files)
        {
            said.Clear();
            Run("-Fq", "/" + file); // "clang64/mingw-w64-clang-x86_64-curl"
            // Some libraries come in several variants, which exclude each other. The normal one has the shortest name.
            if (said.Select(l => l.Trim().Split('/')[^1]).Where(Wanted).MinBy(o => o.Length) is { } owner) owners.Add(owner);
        }
        return [.. owners.Distinct()];
    }

    /// <summary>What's in there, as "name-version". Read from the folder that MSYS2 keeps its records in.</summary>
    public static List<string> Installed(string root)
    {
        string records = Path.Combine(root, "var", "lib", "pacman", "local");
        return Directory.Exists(records) ? [.. Directory.GetDirectories(records).Select(d => Path.GetFileName(d))] : [];
    }
}
