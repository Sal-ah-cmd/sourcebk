using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>One command from a build script, and the folder of the project it runs in.</summary>
public sealed record Command(string Folder, List<string> Words)
{
    public override string ToString() => string.Join(' ', Words.Select(w => w.Contains(' ') || w.Length == 0 ? $"\"{w}\"" : w));
}

/// <summary>What a project's own build scripts say about building it.</summary>
public sealed record Hints
{
    public string Msystem { get; init; } = "";
    public List<string> Packages { get; init; } = [];
    public Dictionary<string, string> Setup { get; init; } = [];
    public List<Command> Commands { get; init; } = [];
}

/// <summary>
/// Many projects build themselves on GitHub, and the exact steps are written down there. This looks for the job that
/// builds for this system and reads what it sets up and runs. Nothing from it is run as it is: it only fills in blanks.
/// </summary>
public static partial class Workflow
{
    [GeneratedRegex(@"\$\{\{(.*?)\}\}")] private static partial Regex Expression();
    [GeneratedRegex(@"\$\{([A-Za-z_]\w*)\}|\$env:([A-Za-z_]\w*)|\$([A-Za-z_]\w*)|%([A-Za-z_]\w*)%", RegexOptions.IgnoreCase)] private static partial Regex Variable();
    [GeneratedRegex(@"^(?:export\s+|set\s+""?|\$env:)?([A-Za-z_]\w*)\s*=\s*(.*?)\s*$", RegexOptions.IgnoreCase)] private static partial Regex Assignment();
    [GeneratedRegex(@"echo\s+[""']?([A-Za-z_]\w*)=(.*?)[""']?\s*>>\s*""?(?:\$GITHUB_ENV|\$env:GITHUB_ENV|%GITHUB_ENV%)", RegexOptions.IgnoreCase)] private static partial Regex ForLater();
    [GeneratedRegex(@"mingw-w64-(?:x86_64|ucrt-x86_64|clang-x86_64)-[\w.+-]+")] private static partial Regex Package();
    [GeneratedRegex(@"arm|aarch|i[36]86|\bx86\b(?!_)|win32|32[- _]?bit|\b32\b", RegexOptions.IgnoreCase)] private static partial Regex OtherProcessor();
    [GeneratedRegex(@"\b(cmake|scons|dotnet|npm|yarn|godot|msbuild|make|meson|ninja|cargo|electron-builder)\b|--export", RegexOptions.IgnoreCase)] private static partial Regex Builds();
    [GeneratedRegex(@"test|lint|doc|codeql|pages|static|check|format|stale|label|translat|sync|python|pypi|wheel|wasm|docker|snap|flatpak|android", RegexOptions.IgnoreCase)] private static partial Regex Chores();

    sealed record Candidate(int Score, Dictionary<string, object> Job, Dictionary<string, object> Known, bool Here);

    public static Hints Read(string system, IEnumerable<(string Name, string Text)> files)
    {
        Candidate? best = null;
        foreach ((string name, string text) in files)
            foreach (Candidate each in Candidates(system.Split('-')[0], name, Yaml.Read(text)))
                if (best == null || each.Score > best.Score) best = each;
        return best is { Score: >= 50 } ? Take(best) : new();
    }

    static Dictionary<string, object> Table(object? value) => value as Dictionary<string, object> ?? [];
    static string Plain(object? value) => value as string ?? "";

    static IEnumerable<Candidate> Candidates(string system, string file, Dictionary<string, object> workflow)
    {
        string[] names = system == "windows" ? ["windows", "win64", "mingw", "win-x64"] : [system, "ubuntu"];
        foreach ((string key, object job) in Table(workflow.GetValueOrDefault("jobs")))
            foreach (Dictionary<string, object> matrix in Matrix(Table(Table(job).GetValueOrDefault("strategy")).GetValueOrDefault("matrix")))
            {
                Dictionary<string, object> body = Table(job), known = [];
                known["matrix"] = matrix;
                known["inputs"] = Table(Table(Table(workflow.GetValueOrDefault("on")).GetValueOrDefault("workflow_dispatch")).GetValueOrDefault("inputs"))
                    .Where(i => Table(i.Value).ContainsKey("default")).ToDictionary(i => i.Key, i => Table(i.Value)["default"]);
                known["github"] = new Dictionary<string, object> { ["event"] = new Dictionary<string, object> { ["inputs"] = known["inputs"] } };
                Dictionary<string, object> env = [];
                known["env"] = env;
                foreach (Dictionary<string, object> more in new[] { Table(workflow.GetValueOrDefault("env")), Table(body.GetValueOrDefault("env")) })
                    foreach ((string name, object value) in more) env[name] = Fill(Plain(value), known);

                string runner = Fill(body.GetValueOrDefault("runs-on") is List<object> many ? string.Join(' ', many.Select(Plain)) : Plain(body.GetValueOrDefault("runs-on")), known);
                string said = $"{key} {Fill(Plain(body.GetValueOrDefault("name")), known)} {string.Join(' ', Strings(matrix))}";
                bool here = names.Any(n => runner.Contains(n, StringComparison.OrdinalIgnoreCase));
                known["runner"] = new Dictionary<string, object> { ["os"] = runner.Contains("windows", StringComparison.OrdinalIgnoreCase) ? "Windows" : runner.Contains("macos", StringComparison.OrdinalIgnoreCase) ? "macOS" : "Linux" };
                int score = here ? 100 : names.Any(n => said.Contains(n, StringComparison.OrdinalIgnoreCase) || file.Contains(n, StringComparison.OrdinalIgnoreCase)) ? 60 : 0;
                if (score == 0) continue;
                if (OtherProcessor().IsMatch($"{runner} {said}")) score -= 30;
                if (Chores().IsMatch(file) || Chores().IsMatch(key)) score -= 25;
                if (Steps(body).Any(s => Builds().IsMatch(Plain(s.GetValueOrDefault("run"))))) score += 10;
                if (Steps(body).Any(s => Plain(s.GetValueOrDefault("uses")).Contains("setup-msys2", StringComparison.Ordinal))) score += 5;
                yield return new(score, body, known, here);
            }
    }

    static IEnumerable<Dictionary<string, object>> Steps(Dictionary<string, object> job) => (job.GetValueOrDefault("steps") as List<object> ?? []).OfType<Dictionary<string, object>>();

    static IEnumerable<string> Strings(object value) => value switch
    {
        string text => [text],
        List<object> list => list.SelectMany(Strings),
        Dictionary<string, object> table => table.Values.SelectMany(Strings),
        _ => [],
    };

    /// <summary>One job can stand for several, one for each combination in its "matrix".</summary>
    static List<Dictionary<string, object>> Matrix(object? value)
    {
        Dictionary<string, object> matrix = Table(value);
        List<Dictionary<string, object>> all = [[]];
        foreach ((string key, object values) in matrix)
            if (key is not ("include" or "exclude") && values is List<object> { Count: > 0 } list)
                all = [.. all.SelectMany(one => list.Select(v => new Dictionary<string, object>(one) { [key] = v })).Take(200)];
        List<Dictionary<string, object>> plain = all[0].Count == 0 ? [] : [.. all];
        List<Dictionary<string, object>> extra = [];
        foreach (Dictionary<string, object> more in (matrix.GetValueOrDefault("include") as List<object> ?? []).OfType<Dictionary<string, object>>())
        {
            // An entry adds to every combination it doesn't contradict. If there's none, it's a combination of its own.
            List<Dictionary<string, object>> fits = plain.FindAll(one => more.All(m => !matrix.ContainsKey(m.Key) || Equals(one.GetValueOrDefault(m.Key), m.Value)));
            if (fits.Count == 0) extra.Add(more);
            foreach (Dictionary<string, object> one in fits) foreach ((string key, object v) in more) one[key] = v;
        }
        plain.AddRange(extra);
        return plain.Count > 0 ? plain : [[]];
    }

    static Hints Take(Candidate from)
    {
        Dictionary<string, object> env = Table(from.Known["env"]);
        List<Command> commands = [];
        List<string> packages = [];
        Dictionary<string, string> setup = [];
        string msystem = "", folder = Fill(Plain(Table(Table(from.Job.GetValueOrDefault("defaults")).GetValueOrDefault("run")).GetValueOrDefault("working-directory")), from.Known);
        foreach (Dictionary<string, object> step in Steps(from.Job))
        {
            if (step.GetValueOrDefault("if") is string condition && Judge(condition, from.Known) is false) continue;
            Dictionary<string, object> with = Table(step.GetValueOrDefault("with"));
            string With(string key) => Fill(Plain(with.GetValueOrDefault(key)), from.Known);
            string uses = Plain(step.GetValueOrDefault("uses"));
            if (uses.Contains("setup-msys2", StringComparison.Ordinal))
            {
                msystem = With("msystem").ToLowerInvariant();
                packages.AddRange(With("install").Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));
                // The short form: "gcc:p" is the package for the chosen system, "git:" is not.
                packages.AddRange(With("pacboy").Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Where(p => !p.EndsWith(':')).Select(p => Msys2.Prefix(msystem) + p.Split(':')[0]));
            }
            foreach (string kind in new[] { "dotnet", "node", "python", "godot" })
                if (uses.Contains($"setup-{kind}", StringComparison.OrdinalIgnoreCase) && With($"{kind}-version") is { Length: > 0 } version) setup.TryAdd(kind, version);
            if (step.GetValueOrDefault("run") is not string script) continue;
            Dictionary<string, object> own = new(env);
            foreach ((string name, object value) in Table(step.GetValueOrDefault("env"))) own[name] = Fill(Plain(value), from.Known);
            string place = step.TryGetValue("working-directory", out object? dir) ? Fill(Plain(dir), from.Known) : folder;
            commands.AddRange(Lines(Fill(script, from.Known), place, own, env));
        }
        packages.AddRange(commands.SelectMany(c => c.Words).SelectMany(w => Package().Matches(w)).Select(m => m.Value));
        return new() { Msystem = msystem, Packages = [.. packages.Distinct()], Setup = setup, Commands = commands };
    }

    /// <summary>Takes a script apart into its commands. Follows "cd" and simple variables; everything else that shells can do is left out.</summary>
    public static List<Command> Lines(string script, string folder, Dictionary<string, object> env, Dictionary<string, object>? later = null)
    {
        List<Command> all = [];
        Stack<string> before = new();
        Stack<bool?> open = new(); // The "if"s around a line. Null: it can't be told here.
        string joined = Regex.Replace(script.ReplaceLineEndings("\n"), @"[ \t]*[\\^`]\n[ \t]*", " ");
        foreach (string raw in joined.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is '#' or ':' || line.StartsWith("REM ", StringComparison.OrdinalIgnoreCase)) continue;
            line = Variable().Replace(line, m => env.GetValueOrDefault(m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value) as string ?? m.Value);
            if (ForLater().Match(line) is { Success: true } kept) { if (later != null) later[kept.Groups[1].Value] = env[kept.Groups[1].Value] = kept.Groups[2].Value; continue; }
            if (Assignment().Match(line) is { Success: true } set && !set.Groups[2].Value.Contains("$(", StringComparison.Ordinal)) { env[set.Groups[1].Value] = set.Groups[2].Value.Trim('"', '\''); continue; }
            if (Branch().Match(line) is { Success: true } branch)
            {
                bool more = branch.Groups[1].Value == "elif";
                if (more && open.TryPop(out bool? earlier)) open.Push(earlier is true ? false : Compare(branch.Groups[2].Value));
                else open.Push(Compare(branch.Groups[2].Value));
                if (branch.Groups[2].Value.TrimStart()[0] == '[') continue;
            }
            else if (line is "else" && open.TryPop(out bool? was)) { open.Push(!was); continue; }
            else if (line is "fi" or "fi;") { open.TryPop(out _); continue; }
            if (open.Contains(false)) continue; // The part of an "if" that doesn't run for this system.
            List<string> words;
            try { words = Runner.Words(line); }
            catch (Problem) { continue; } // A quote that goes on in the next line.
            foreach (List<string> part in Parts(words))
            {
                switch (part[0].ToLowerInvariant())
                {
                    case "cd" or "chdir" or "set-location" or "pushd" when part.Count > 1:
                        if (part[0].Equals("pushd", StringComparison.OrdinalIgnoreCase)) before.Push(folder);
                        folder = Join(folder, part[^1]);
                        break;
                    case "popd":
                        if (before.TryPop(out string? back)) folder = back;
                        break;
                    case "echo" or "fi" or "for" or "done" or "exit" or "case" or "esac" or "[" or "[[" or "test": break;
                    default: all.Add(new(folder, part)); break;
                }
            }
        }
        return all;
    }

    [GeneratedRegex(@"^(if|elif)\s+(.+?)\s*;?\s*(?:;\s*then)?$")] private static partial Regex Branch();
    [GeneratedRegex(@"^\[\[?\s+(?:""([^""$]*)""|'([^'$]*)'|([^\s""'$]+))\s+(==?|!=)\s+(?:""([^""$]*)""|'([^'$]*)'|([^\s""'$]+))\s+\]\]?$")] private static partial Regex Same();

    /// <summary>Whether a comparison of two fixed words is true. Those are what's left of conditions about the system.</summary>
    static bool? Compare(string condition)
    {
        Match m = Same().Match(condition.Trim());
        if (!m.Success) return null;
        string Side(int from) => m.Groups.Cast<Group>().Skip(from).Take(3).FirstOrDefault(g => g.Success)?.Value ?? "";
        return Side(1) == Side(5) == m.Groups[4].Value.StartsWith('=');
    }

    /// <summary>"a &amp;&amp; b | c > d" is a and b: what comes after a pipe or an arrow isn't a command of its own here.</summary>
    static IEnumerable<List<string>> Parts(List<string> words)
    {
        List<string> part = [];
        bool skip = false;
        foreach (string each in words)
        {
            string word = each;
            bool ends = word is "&&" or "||" or ";" or "&", last = !ends && word.EndsWith(';');
            if (last) word = word[..^1];
            if (word == "|" || word.StartsWith('>') || word.StartsWith("2>", StringComparison.Ordinal)) skip = true;
            else if (!ends && !skip && word.Length > 0 && !(part.Count == 0 && word is "if" or "elif" or "then" or "else" or "while" or "do" or "!" or "sudo" or "call" or "@call" or "exec" or "&")) part.Add(word);
            if (!ends && !last) continue;
            if (part.Count > 0) yield return part;
            part = [];
            skip = false;
        }
        if (part.Count > 0) yield return part;
    }

    /// <summary>Puts two paths together the way "cd" does. A path that starts elsewhere, or isn't known, stays as it is.</summary>
    public static string Join(string folder, string path)
    {
        path = path.Replace('\\', '/');
        if (path.StartsWith('/') || path.StartsWith('~') || path.Contains(":/") || path.Contains('$') || path.Contains('%')) return path;
        List<string> parts = [];
        foreach (string part in $"{folder.Replace('\\', '/')}/{path}".Split('/'))
            if (part == ".." && parts.Count > 0 && parts[^1] != "..") parts.RemoveAt(parts.Count - 1);
            else if (part is not ("" or ".")) parts.Add(part);
        return (folder.StartsWith('/') ? "/" : "") + string.Join('/', parts);
    }

    // ---- ${{ expressions }} ----

    /// <summary>Fills in what's known. An expression that depends on something else stays as it is, so nobody mistakes it for a value.</summary>
    static string Fill(string text, Dictionary<string, object> known) =>
        Expression().Replace(text, m => new Reader(m.Groups[1].Value, known).Whole() switch { string s => s, true => "true", false => "false", _ => m.Value });

    static bool? Judge(string condition, Dictionary<string, object> known)
    {
        Match m = Expression().Match(condition);
        object? result = new Reader(m.Success && m.Value.Length == condition.Trim().Length ? m.Groups[1].Value : condition.Replace("${{", " ").Replace("}}", " "), known).Whole();
        return Reader.Truth(result);
    }

    /// <summary>Works out conditions such as "runner.os == 'Windows' &amp;&amp; matrix.arch != 'arm64'". Null means it can't be known here.</summary>
    ref struct Reader(string text, Dictionary<string, object> known)
    {
        readonly string text = text;
        int at, depth;

        public object? Whole()
        {
            try
            {
                object? value = Either();
                Skip();
                return at == text.Length ? value : null;
            }
            catch (FormatException) { return null; }
        }

        public static bool? Truth(object? value) => value switch { bool b => b, string s => s is not ("" or "false" or "0"), _ => null };

        object? Either()
        {
            if (++depth > 50) throw new FormatException();
            object? left = Both();
            while (Sign("||"))
            {
                object? right = Both();
                left = Truth(left) switch { true => left, false => right, _ => Truth(right) is true ? true : null };
            }
            depth--;
            return left;
        }

        object? Both()
        {
            object? left = Same();
            while (Sign("&&"))
            {
                object? right = Same();
                left = Truth(left) switch { true => right, false => left, _ => Truth(right) is false ? false : null };
            }
            return left;
        }

        object? Same()
        {
            object? left = One();
            bool equal = Sign("==");
            if (!equal && !Sign("!=")) return left;
            object? right = One();
            if (left == null || right == null) return null;
            bool same = string.Equals(Text(left), Text(right), StringComparison.OrdinalIgnoreCase);
            return equal ? same : !same;
        }

        static string Text(object value) => value is bool b ? b ? "true" : "false" : value as string ?? "";

        object? One()
        {
            Skip();
            if (at >= text.Length) throw new FormatException();
            if (text[at] == '!' && (at + 1 >= text.Length || text[at + 1] != '=')) { at++; if (++depth > 50) throw new FormatException(); return Truth(One()) is { } b ? !b : null; }
            if (Sign("("))
            {
                object? inside = Either();
                return Sign(")") ? inside : throw new FormatException();
            }
            if (text[at] == '\'')
            {
                int end = text.IndexOf('\'', at + 1);
                if (end < 0) throw new FormatException();
                string word = text[(at + 1)..end];
                at = end + 1;
                return word;
            }
            int from = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '_' or '-' or '.')) at++;
            if (at == from) throw new FormatException();
            string name = text[from..at];
            if (!Sign("(")) return name is "true" or "false" ? name == "true" : char.IsDigit(name[0]) ? name : Known(name);
            List<object?> given = [];
            while (!Sign(")"))
            {
                given.Add(Either());
                if (!Sign(",") && (at >= text.Length || text[at] != ')')) throw new FormatException();
            }
            if (given.Count != 2 || given[0] == null || given[1] == null) return null;
            string a = Text(given[0]!), b2 = Text(given[1]!);
            return name.ToLowerInvariant() switch
            {
                "contains" => a.Contains(b2, StringComparison.OrdinalIgnoreCase),
                "startswith" => a.StartsWith(b2, StringComparison.OrdinalIgnoreCase),
                "endswith" => a.EndsWith(b2, StringComparison.OrdinalIgnoreCase),
                _ => null,
            };
        }

        readonly object? Known(string path)
        {
            object? value = known;
            string[] parts = path.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                if (value is not Dictionary<string, object> table) return null;
                // A matrix without an entry has an empty one. Anything else that's missing is unknown.
                if (!table.TryGetValue(parts[i], out value)) return i > 0 && parts[0] == "matrix" ? "" : null;
            }
            return value is string or bool ? value : null;
        }

        bool Sign(string sign)
        {
            Skip();
            if (!text.AsSpan(at).StartsWith(sign)) return false;
            at += sign.Length;
            return true;
        }

        void Skip() { while (at < text.Length && char.IsWhiteSpace(text[at])) at++; }
    }
}
