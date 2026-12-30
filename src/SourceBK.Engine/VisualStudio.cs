using System.Globalization;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Finds Microsoft's C++ compiler. The one tool that can't be a portable copy.</summary>
public static partial class VisualStudio
{
    [GeneratedRegex(@"^(installationPath|installationVersion): (.+)$")] private static partial Regex Line();

    static ReadyTool? found;

    /// <summary>How long Visual Studio took to say where everything is. It goes into the log, because that can be a minute, and then someone wonders.</summary>
    internal static TimeSpan Took { get; private set; }

    static readonly Lock gate = new(), place = new();
    static string? folder; // Where it is, once that's known.

    /// <summary>True if it's installed. That's known at once, unlike everything that a build needs of it.</summary>
    public static bool There => found != null || Vars() != null;

    /// <summary>Everything a build needs of it, or null if it isn't there. Only asked once, also if two ask at the same time.</summary>
    public static ReadyTool? Find()
    {
        lock (gate) return found ??= Ask();
    }

    /// <summary>The script that says where everything is.</summary>
    static string? Vars()
    {
        if (!OperatingSystem.IsWindows()) return null;
        lock (place) return folder ??= Look();
    }

    static string? Look()
    {
        string where = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(where)) return null;
        List<string> lines = [];
        Runner.Run(new(where, ["-products", "*", "-format", "text", "-nologo", "-utf8", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64"], Path.GetTempPath(), Surroundings.Clean()), lines.Add);
        if (Pick(lines) is not { } pick) return null;
        string vars = Path.Combine(pick.Path, @"VC\Auxiliary\Build\vcvars64.bat");
        return File.Exists(vars) ? vars : null;
    }

    static ReadyTool? Ask()
    {
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        if (Vars() is not { } vars) return null;
        Dictionary<string, string> env = Surroundings.Clean();
        env["PATH"] = Surroundings.SystemPath;
        env["VSCMD_SKIP_SENDTELEMETRY"] = "1";
        Dictionary<string, string> after = new(StringComparer.OrdinalIgnoreCase);
        // Our own fixed command, with no input from a recipe. /d skips AutoRun hooks such as the one "conda init" installs.
        string script = Path.Combine(Path.GetTempPath(), $"sourcebk-{Guid.NewGuid():N}.cmd");
        File.WriteAllText(script, $"@call \"{vars}\" >nul 2>&1\r\n@set\r\n");
        try
        {
            Runner.Run(new(script, [], Path.GetTempPath(), env), line =>
            {
                int eq = line.IndexOf('=', line.Length > 0 ? 1 : 0);
                if (eq > 0) after[line[..eq]] = line[(eq + 1)..];
            });
        }
        finally { File.Delete(script); }
        if (!after.ContainsKey("INCLUDE") || !after.TryGetValue("VCToolsVersion", out string? compiler)) return null;
        string sdk = after.GetValueOrDefault("WindowsSDKVersion", "").TrimEnd('\\');
        if (sdk.Length == 0) return null;
        // Only what the compiler added, so nothing else from the user's setup slips in.
        Dictionary<string, string> added = after.Where(p => !env.TryGetValue(p.Key, out string? before) || before != p.Value)
            .Where(p => p.Key != "PROMPT").ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        Took = clock.Elapsed;
        return new("msvc", $"{compiler} with SDK {sdk}", "") { Env = added };
    }

    /// <summary>2022 (version 17) is what most projects are tested with. Newer ones are a fallback, older ones are too old.</summary>
    public static (string Path, int Major)? Pick(IEnumerable<string> output)
    {
        string path = "";
        (string Path, int Major)? best = null;
        foreach (string line in output)
        {
            Match m = Line().Match(line.Trim());
            if (!m.Success) continue;
            if (m.Groups[1].Value == "installationPath") { path = m.Groups[2].Value.Trim(); continue; }
            if (!int.TryParse(m.Groups[2].Value.Split('.')[0], NumberStyles.None, null, out int major) || major < 17) continue;
            if (best is not { } b || b.Major != 17 && (major == 17 || major > b.Major)) best = (path, major);
        }
        return best;
    }
}

/// <summary>What a build may see of the user's environment: only what the system sets by itself. Keys and tokens stay out.</summary>
public static class Surroundings
{
    static readonly HashSet<string> Passed = new(StringComparer.OrdinalIgnoreCase)
    {
        "SystemRoot", "SystemDrive", "windir", "ComSpec", "PATHEXT", "OS", "DriverData", "ProgramData", "ALLUSERSPROFILE", "ProgramFiles", "ProgramFiles(x86)",
        "ProgramW6432", "CommonProgramFiles", "CommonProgramFiles(x86)", "CommonProgramW6432", "NUMBER_OF_PROCESSORS", "PROCESSOR_ARCHITECTURE", "PROCESSOR_IDENTIFIER",
        "PROCESSOR_LEVEL", "PROCESSOR_REVISION", "TEMP", "TMP", "LANG",
    };

    public static bool Reaches(string name) => Passed.Contains(name);

    public static string SystemPath
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return "/usr/local/bin:/usr/bin:/bin";
            string system = Environment.SystemDirectory;
            return $@"{system};{Environment.GetFolderPath(Environment.SpecialFolder.Windows)};{system}\Wbem;{system}\WindowsPowerShell\v1.0";
        }
    }

    public static Dictionary<string, string> Clean()
    {
        Dictionary<string, string> env = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            if (Passed.Contains((string)e.Key)) env[(string)e.Key] = (string)e.Value!;
        env["PATH"] = SystemPath;
        return env;
    }

    /// <summary>For git, which may need the user's proxy or sign-in. It only downloads; it never runs anything from a project.</summary>
    public static Dictionary<string, string> Everything()
    {
        Dictionary<string, string> env = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables()) env[(string)e.Key] = (string)e.Value!;
        return env;
    }
}
