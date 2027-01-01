using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SourceBK;

public enum NoteKind { Text, Heading, Item, Code }

/// <summary>One line of what a project says about a version. "Level" is how far in an item is.</summary>
public sealed record NoteLine(NoteKind Kind, string Text, int Level = 0);

/// <summary>What a project says about one version of it.</summary>
public sealed record ReleaseNotes(string Release, DateTimeOffset? Date, IReadOnlyList<NoteLine> Lines);

/// <summary>What comes with an update. "Changes" are the first lines of what was changed in the code, for a project that writes no notes. "More" if there are others.</summary>
public sealed record WhatsNew(IReadOnlyList<ReleaseNotes> Releases, IReadOnlyList<string> Changes, bool More);

/// <summary>
/// Makes plain lines of the notes that a project writes for a version. They come from strangers, so nothing of them is
/// ever more than text here: no pictures, which would tell someone who looks at them, and no links that lead elsewhere
/// than they say.
/// </summary>
public static partial class Notes
{
    const int Most = 300, Longest = 1000, AllMost = 60_000; // Of lines, of letters in one, and of letters in all.

    [GeneratedRegex("<img\\b[^<>]*>", RegexOptions.IgnoreCase)] private static partial Regex Image();
    [GeneratedRegex("<br\\s*/?>|</(?:p|div|li|tr|summary|h[1-6])>", RegexOptions.IgnoreCase)] private static partial Regex Ends();
    [GeneratedRegex("</?[A-Za-z][A-Za-z0-9-]*(?:\\s[^<>]*)?/?>")] private static partial Regex Tag();
    [GeneratedRegex("^\\s{0,3}#{1,6}\\s+(.*?)\\s*#*$")] private static partial Regex Heading();
    [GeneratedRegex(@"^(\s*)(?:[-*+•]|\d{1,3}[.)])\s+(?:\[([ xX])\]\s+)?(.*)$")] private static partial Regex Item();
    [GeneratedRegex(@"^\s*(?:[-=_*]\s*){3,}$|^\s*\|?[\s:|-]*-[\s:|-]*\|[\s:|-]*$")] private static partial Regex Rule();
    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)|!\[[^\]]*\]\[[^\]]*\]")] private static partial Regex Picture();
    [GeneratedRegex(@"\[((?:[^\[\]]|\[[^\[\]]*\])*)\]\((?:[^()\s]|\([^()]*\))*(?:\s+""[^""]*"")?\)")] private static partial Regex Linked();
    [GeneratedRegex(@"<(https?://[^\s<>]+)>")] private static partial Regex Bare();
    [GeneratedRegex(@"https://(?:github\.com|gitlab\.com|codeberg\.org)/[^\s/]+/[^\s/]+/(?:-/)?(?:pull|pulls|issues|merge_requests)/(\d+)[^\s),.;]*")] private static partial Regex Ticket();
    [GeneratedRegex(@"https://(?:github\.com|gitlab\.com|codeberg\.org)/[^\s/]+/[^\s/]+/(?:-/)?commit/([0-9a-f]{7})[0-9a-f]*")] private static partial Regex Commit();
    [GeneratedRegex(@"(\*\*|__)(?=\S)(.+?)(?<=\S)\1")] private static partial Regex Strong();
    [GeneratedRegex(@"(?<![\w*])\*(?=\S)([^*]+?)(?<=\S)\*(?![\w*])|(?<![\w_])_(?=\S)([^_]+?)(?<=\S)_(?![\w_])")] private static partial Regex Slanted();
    [GeneratedRegex(@"\\([\\`*_{}\[\]()#+.!<>|~-])")] private static partial Regex Escaped();
    [GeneratedRegex(@"^\W*Full Changelog\W+https?://\S+$", RegexOptions.IgnoreCase)] private static partial Regex Whole();

    // Characters that nobody sees, and those that turn the direction of a text around so that it reads as something else.
    static bool Plain(char c) => !char.IsControl(c) && c is not (>= '\u200B' and <= '\u200F' or >= '\u202A' and <= '\u202E' or >= '\u2060' and <= '\u2069' or '\uFEFF');

    static string Inline(string text)
    {
        text = Linked().Replace(Picture().Replace(text, ""), "$1");
        text = Commit().Replace(Ticket().Replace(Bare().Replace(text, "$1"), "#$1"), "$1");
        text = Slanted().Replace(Strong().Replace(text, "$2"), "$1$2").Replace("~~", "").Replace("`", "");
        return Clean(Escaped().Replace(Tag().Replace(text, ""), "$1"));
    }

    static string Clean(string text)
    {
        text = string.Concat(WebUtility.HtmlDecode(text).Replace('\t', ' ').Where(Plain)).Trim();
        return text.Length > Longest ? text[..Longest] + "…" : text;
    }

    /// <summary>One line that someone else wrote, without anything that nobody would see.</summary>
    internal static string Plain(string text) => Clean(text) is var line && line.Length > 200 ? line[..200] + "…" : Clean(text);

    /// <summary>The beginning of a text in one line.</summary>
    internal static string Short(string text, int most)
    {
        string said = string.Join(' ', Read(text.Length > 4000 ? text[..4000] : text).Select(l => l.Text)).Replace('\n', ' ');
        if (said.Length <= most) return said;
        int at = said.LastIndexOf(' ', most);
        return said[..(at > most / 2 ? at : most)] + "…";
    }

    public static List<NoteLine> Read(string? text)
    {
        List<NoteLine> lines = [];
        bool code = false;
        text = (text ?? "").Replace("\r\n", "\n");
        if (text.Length > AllMost) text = text[..AllMost] + "…";
        foreach (string raw in Ends().Replace(Image().Replace(Uncomment(text), ""), "\n").Split('\n'))
        {
            if (lines.Count >= Most) { lines.Add(new(NoteKind.Text, "…")); break; }
            string line = (raw.Length > 2 * Longest ? raw[..(2 * Longest)] : raw).TrimEnd(); // What a stranger writes shouldn't take long to read, whatever it is.
            while (line.TrimStart() is ['>', .. string rest]) line = rest;
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) || line.TrimStart().StartsWith("~~~", StringComparison.Ordinal)) { code = !code; continue; }
            if (code) { if (string.Concat(line.Replace("\t", "    ").Where(Plain)) is { Length: > 0 } typed) lines.Add(new(NoteKind.Code, typed.Length > Longest ? typed[..Longest] : typed)); continue; }
            if (Rule().IsMatch(line) || Whole().IsMatch(Inline(line))) continue;
            if (Heading().Match(line) is { Success: true } heading) Add(NoteKind.Heading, heading.Groups[1].Value);
            else if (Item().Match(line) is { Success: true } item) Add(NoteKind.Item, item.Groups[3].Value, Math.Min(3, item.Groups[1].Value.Replace("\t", "    ").Length / 2));
            else Add(NoteKind.Text, line.Trim() is ['|', .. string cells] ? string.Join("   ", cells.TrimEnd('|').Split('|').Select(c => c.Trim())) : line);
        }
        return lines;

        static string Uncomment(string text)
        {
            StringBuilder left = new();
            int at = 0;
            while (text.IndexOf("<!--", at, StringComparison.Ordinal) is >= 0 and int from)
            {
                left.Append(text, at, from - at);
                if (text.IndexOf("-->", from, StringComparison.Ordinal) is >= 0 and int to) at = to + 3; else return left.ToString();
            }
            return left.Append(text, at, text.Length - at).ToString();
        }

        void Add(NoteKind kind, string said, int level = 0) { if (Inline(said) is { Length: > 0 } plain) lines.Add(new(kind, plain, level)); }
    }

    /// <summary>How a site is asked about changes in the code. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, byte[]> Get { get; set; } = (url, cancel) => Downloads.Small(url, cancel, 4 << 20);

    /// <summary>
    /// What was changed in the code between a commit and a later one, or a tag, the last change first: the first line that was written about each.
    /// Null if its site can't say. "More" if it goes further back than one answer does.
    /// </summary>
    public static (List<string> Changes, bool More)? Between(string link, string from, string to, CancellationToken cancel)
    {
        if (!Makers.Asks(link) || SourceCheck.Parts(link) is not { } parts || !from.All(char.IsAsciiHexDigit) || from.Length < 7 || to.Length == 0) return null;
        string path = $"{parts.Owner}/{parts.Name}", at = Uri.EscapeDataString(to);
        byte[] answer = Get(parts.Site switch
        {
            "github.com" => $"https://api.github.com/repos/{path}/commits?sha={at}&per_page=100",
            "gitlab.com" => $"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(path)}/repository/commits?ref_name={at}&per_page=100",
            _ => $"https://codeberg.org/api/v1/repos/{path}/commits?sha={at}&limit=50&stat=false&verification=false&files=false",
        }, cancel);
        try
        {
            using JsonDocument document = JsonDocument.Parse(answer);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return null;
            List<string> changes = [];
            foreach (JsonElement one in document.RootElement.EnumerateArray())
            {
                if (((SourceCheck.Text(one, "sha") ?? SourceCheck.Text(one, "id")) ?? "").StartsWith(from, StringComparison.OrdinalIgnoreCase)) return (changes, false);
                string said = SourceCheck.Text(one, "title") ?? (SourceCheck.Part(one, "commit") is { } commit ? SourceCheck.Text(commit, "message") : null) ?? "";
                if (Clean(said.Split('\n')[0]) is { Length: > 0 } first && !first.StartsWith("Merge ", StringComparison.Ordinal)) changes.Add(first.Length > 200 ? first[..200] + "…" : first);
            }
            return (changes, changes.Count > 0);
        }
        catch (JsonException) { throw new Problem(Lang.Makers.NoSense(parts.Site)); }
    }
}

public sealed partial class Library
{
    /// <summary>
    /// What comes with the version that's out, compared with the one in use, or what came with the one in use if there's no
    /// newer one. Without anything written about it, it's what was changed in the code. Null if its site can't be asked.
    /// </summary>
    public WhatsNew? News(Entry entry, CancellationToken cancel = default)
    {
        string link = entry.Recipe.Source;
        if (!Makers.Asks(link)) return null;
        string? to = entry.Question?.Release ?? Newer(entry) ?? (entry.Waiting?.Version is { } waiting ? waiting : null), have = FromHere(entry, entry.Installed) ? entry.Installed!.Version : null;
        string wanted = to ?? have ?? entry.Choices.Latest ?? "";
        List<ReleaseNotes> notes = [];
        if (Versions.IsRelease(wanted))
        {
            bool betas = entry.Choices.Betas || Versions.IsBeta(wanted);
            List<MakersRelease> all = [.. Makers.Releases(link, cancel).Where(r => Versions.IsRelease(r.Release) && (betas || !r.Early && !Versions.IsBeta(r.Release)) && Versions.Compare(r.Release, wanted) <= 0)];
            all = [.. to != null && have != null && Versions.IsRelease(have) ? all.Where(r => Versions.Compare(r.Release, have) > 0) : all.Where(r => r.Release == wanted)];
            notes = [.. all.OrderByDescending(r => r.Release, Comparer<string>.Create(Versions.Compare)).Select(r => new ReleaseNotes(r.Release, r.Date, Notes.Read(r.Notes))).Where(n => n.Lines.Count > 0)];
        }
        if (notes.Count > 0 || to == null || entry.Installed is not { File: null, Commit: { } from } || from.Contains(':')) return new(notes, [], false);
        return Notes.Between(link, from, Versions.IsCode(to) ? Versions.Id(to) : to, cancel) is { } changed ? new(notes, changed.Changes, changed.More) : new(notes, [], false);
    }
}
