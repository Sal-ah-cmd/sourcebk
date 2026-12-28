using System.Text;

namespace SourceBK;

/// <summary>
/// Reads the part of YAML that build scripts on GitHub are written in. A value is a string, a list or a table.
/// Anything unusual is skipped rather than guessed at: these files are only ever read for hints.
/// </summary>
public sealed class Yaml
{
    readonly record struct Line(int Indent, string Text, string Raw);

    readonly List<Line> lines = [];
    int at, depth;

    Yaml(string text)
    {
        foreach (string raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            string trimmed = raw.TrimStart(' ');
            lines.Add(new(raw.Length - trimmed.Length, trimmed.TrimEnd(), raw));
        }
    }

    /// <summary>The whole file as a table. Empty if it isn't one.</summary>
    public static Dictionary<string, object> Read(string text)
    {
        try { return new Yaml(text).Block(0) as Dictionary<string, object> ?? []; }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException) { return []; }
    }

    static bool Nothing(string text) => text.Length == 0 || text[0] == '#' || text is "---" or "...";

    Line? Next()
    {
        while (at < lines.Count && Nothing(lines[at].Text)) at++;
        return at < lines.Count ? lines[at] : null;
    }

    static bool Item(string text) => text == "-" || text.StartsWith("- ", StringComparison.Ordinal);

    /// <summary>Everything that is indented at least this much.</summary>
    object Block(int least)
    {
        if (Next() is not { } first || first.Indent < least) return "";
        if (++depth > 50) throw new FormatException(); // Nobody writes this by hand.
        object all = Item(first.Text) ? List(first.Indent) : Split(first.Text) != null ? Table(first.Indent) : Scalar(first.Indent);
        depth--;
        return all;
    }

    List<object> List(int indent)
    {
        List<object> all = [];
        while (Next() is { } line && line.Indent == indent && Item(line.Text))
        {
            string rest = line.Text[1..].TrimStart();
            if (Nothing(rest)) { at++; all.Add(Block(indent + 1)); continue; }
            // "- name: x" starts a table whose other lines are indented as far as "name" is.
            int inner = indent + line.Text.Length - rest.Length;
            if (Item(rest) || Split(rest) != null)
            {
                lines[at] = new(inner, rest, new string(' ', inner) + rest);
                all.Add(Block(inner));
            }
            else
            {
                at++;
                all.Add(Value(rest, indent));
            }
        }
        return all;
    }

    Dictionary<string, object> Table(int indent)
    {
        Dictionary<string, object> all = [];
        while (Next() is { } line && line.Indent == indent && !Item(line.Text))
        {
            if (Split(line.Text) is not { } pair) throw new FormatException();
            at++;
            // A list under a key may start as far left as the key itself.
            all[pair.Key] = Nothing(pair.Value) ? Next() is { } below && below.Indent == indent && Item(below.Text) ? List(indent) : Block(indent + 1) : Value(pair.Value, indent);
        }
        return all;
    }

    /// <summary>What follows "key:" on the same line, and whatever of it continues below.</summary>
    object Value(string text, int indent)
    {
        if (text[0] is '|' or '>') return Text(text, indent);
        if (text[0] is '[' or '{')
        {
            StringBuilder flow = new(Bare(text));
            while (Open(flow.ToString()) && at < lines.Count) flow.Append(' ').Append(Bare(lines[at++].Text));
            int place = 0;
            return Flow(flow.ToString(), ref place);
        }
        if (text[0] is '"' or '\'')
        {
            StringBuilder quoted = new(text);
            while (Closed(quoted.ToString(), 0) < 0 && at < lines.Count) quoted.Append(' ').Append(lines[at++].Text);
            int place = 0;
            return Quoted(quoted.ToString(), ref place);
        }
        StringBuilder plain = new(Bare(text));
        while (Next() is { } more && more.Indent > indent) { plain.Append(' ').Append(Bare(more.Text)); at++; }
        return plain.ToString();
    }

    string Scalar(int indent)
    {
        StringBuilder text = new();
        while (Next() is { } line && line.Indent >= indent) { text.Append(text.Length > 0 ? " " : "").Append(Bare(line.Text)); at++; }
        return text.ToString();
    }

    /// <summary>"|" keeps line breaks, ">" turns them into spaces.</summary>
    string Text(string mark, int indent)
    {
        int inner = -1;
        List<string> all = [];
        for (; at < lines.Count; at++)
        {
            Line line = lines[at];
            if (line.Text.Length == 0) { all.Add(""); continue; }
            if (inner < 0) inner = line.Indent;
            if (line.Indent <= indent || line.Indent < inner) break;
            all.Add(line.Raw[inner..].TrimEnd());
        }
        while (all.Count > 0 && all[^1].Length == 0) all.RemoveAt(all.Count - 1);
        return string.Join(mark[0] == '|' ? '\n' : ' ', all);
    }

    /// <summary>Takes "key: rest" apart, or null if it isn't that.</summary>
    static (string Key, string Value)? Split(string text)
    {
        int from = 0;
        string? key = null;
        if (text[0] is '"' or '\'')
        {
            if (Closed(text, 0) < 0) return null;
            key = Quoted(text, ref from);
        }
        else if (text[0] is '{' or '[' or '|' or '>' or '#') return null;
        for (int i = from; i < text.Length; i++)
        {
            if (text[i] == '#' && i > 0 && text[i - 1] == ' ') return null;
            if (text[i] == ':' && (i + 1 == text.Length || text[i + 1] == ' ')) return (key ?? text[..i].Trim(), text[(i + 1)..].Trim());
            if (key != null && text[i] != ' ') return null;
        }
        return null;
    }

    static string Bare(string text)
    {
        for (int i = 1; i < text.Length; i++) if (text[i] == '#' && text[i - 1] == ' ' && !InQuotes(text, i)) return text[..i].TrimEnd();
        return text.StartsWith('#') ? "" : text;
    }

    static bool InQuotes(string text, int until)
    {
        char quote = '\0';
        for (int i = 0; i < until; i++)
            if (quote != 0) { if (text[i] == quote) quote = '\0'; }
            else if (text[i] is '"' or '\'') quote = text[i];
        return quote != 0;
    }

    static bool Open(string text)
    {
        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is '"' or '\'') { int end = Closed(text, i); if (end < 0) return true; i = end; }
            else if (text[i] is '[' or '{') depth++;
            else if (text[i] is ']' or '}') depth--;
        }
        return depth > 0;
    }

    /// <summary>Where the quote that starts here ends, or -1.</summary>
    static int Closed(string text, int from)
    {
        for (int i = from + 1; i < text.Length; i++)
        {
            if (text[from] == '"' && text[i] == '\\') { i++; continue; }
            if (text[i] != text[from]) continue;
            if (text[from] == '\'' && i + 1 < text.Length && text[i + 1] == '\'') { i++; continue; }
            return i;
        }
        return -1;
    }

    static string Quoted(string text, ref int place)
    {
        int end = Closed(text, place);
        if (end < 0) throw new FormatException();
        string inside = text[(place + 1)..end];
        char quote = text[place];
        place = end + 1;
        return quote == '\'' ? inside.Replace("''", "'") : inside.Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\"", "\"").Replace(@"\\", @"\");
    }

    static object Flow(string text, ref int place, int depth = 0)
    {
        Skip(text, ref place);
        if (place >= text.Length) return "";
        if (depth > 50) throw new FormatException();
        if (text[place] is '"' or '\'') return Quoted(text, ref place);
        if (text[place] == '[')
        {
            List<object> all = [];
            for (place++; ;)
            {
                Skip(text, ref place);
                if (place >= text.Length || text[place] == ']') { place++; return all; }
                if (text[place] == ',') { place++; continue; }
                all.Add(Flow(text, ref place, depth + 1));
            }
        }
        if (text[place] == '{')
        {
            Dictionary<string, object> all = [];
            for (place++; ;)
            {
                Skip(text, ref place);
                if (place >= text.Length || text[place] == '}') { place++; return all; }
                if (text[place] == ',') { place++; continue; }
                string key = text[place] is '"' or '\'' ? Quoted(text, ref place) : Word(text, ref place, true);
                Skip(text, ref place);
                if (place < text.Length && text[place] == ':') { place++; all[key] = Flow(text, ref place, depth + 1); }
                else all[key] = "";
            }
        }
        return Word(text, ref place, false);
    }

    static string Word(string text, ref int place, bool key)
    {
        int from = place;
        for (; place < text.Length && text[place] is not (',' or ']' or '}'); place++)
        {
            if (text.AsSpan(place).StartsWith("${{")) { int end = text.IndexOf("}}", place, StringComparison.Ordinal); if (end > 0) { place = end + 1; continue; } }
            if (key && text[place] == ':') break;
        }
        if (place == from) place++; // Never stand still.
        return text[from..Math.Min(place, text.Length)].Trim();
    }

    static void Skip(string text, ref int place)
    {
        while (place < text.Length && text[place] is (' ' or '\t')) place++;
    }
}
