using System.Globalization;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Makes sense of release tags: "v1.3.18.7", "4.8-stable", "v2026.3-RC2", "release-1.2_beta3".</summary>
public static partial class Versions
{
    [GeneratedRegex(@"^(?:[A-Za-z][A-Za-z-]*[-_/])?[vV]?(\d{1,9}(?:[._]\d{1,9})*)(?:[-._]?(alpha|beta|rc|pre|preview|dev|a|b)[-._]?(\d{0,6}))?(?:[-._]?(?:stable|final|release))?$", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    public static bool IsRelease(string tag) => Tag().IsMatch(tag);
    public static bool IsBeta(string tag) => Tag().Match(tag).Groups[2].Success;

    // ---- Code without a release ----

    [GeneratedRegex(@"^(\d{4})\.(\d\d)\.(\d\d)\.(\d\d)(\d\d)\+([0-9a-f]{12,64})$")] private static partial Regex Dated();

    /// <summary>
    /// Not everything has releases: a project may never have made one, and a zip or a folder is just what it is. Such code
    /// is called by its date and by what it is exactly, which is a commit or a fingerprint: "2026.12.28.1432+0123abcd...".
    /// </summary>
    public static string Code(DateTimeOffset when, string id) => $"{when.ToUniversalTime().ToString("yyyy.MM.dd.HHmm", CultureInfo.InvariantCulture)}+{id}";

    public static bool IsCode(string release) => Dated().IsMatch(release);

    /// <summary>What a piece of code is exactly. Empty for a release.</summary>
    public static string Id(string release) => Dated().Match(release).Groups[6].Value;

    public static DateTimeOffset When(string code) => DateTimeOffset.ParseExact(code[..15], "yyyy.MM.dd.HHmm", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    /// <summary>The version as numbers and dots, which is what build scripts want.</summary>
    public static string Number(string release) => IsCode(release) ? string.Join('.', release.Split('+')[0].Split('.').Select(int.Parse)) : Pretty(release);

    /// <summary>
    /// True if "found" should take the place of "have". Releases have an order. Of code there's only what's there now, so
    /// anything else is newer, also when someone goes from code to releases or back.
    /// </summary>
    public static bool Newer(string have, string found) => IsCode(have) || IsCode(found) ? !Same(have, found) : Compare(have, found) < 0;

    /// <summary>True if "to" came out before "from".</summary>
    public static bool Back(string from, string to) => IsCode(from) && IsCode(to) ? When(to) < When(from) : !IsCode(from) && !IsCode(to) && Compare(to, from) < 0;

    public static bool Same(string a, string b) => a == b || IsCode(a) && Id(a) == Id(b);

    /// <summary>
    /// Code can change every hour. Of all that was noticed, this is what's worth remembering: one a day while they wait, and
    /// the newest one that has waited long enough.
    /// </summary>
    public static List<string> Worth(IReadOnlyDictionary<string, DateTimeOffset> seen, int days, DateTimeOffset now)
    {
        List<string> kept = [];
        foreach (string code in seen.Keys.Where(IsCode).OrderBy(c => seen[c]))
        {
            if (kept.Count > 0 && now - seen[code] >= TimeSpan.FromDays(days)) kept.Clear();
            if (kept.Count == 0 || seen[code] - seen[kept[^1]] >= TimeSpan.FromDays(1)) kept.Add(code);
        }
        kept.Reverse();
        return kept;
    }

    // ---- Releases ----

    /// <summary>The tag as people say it: "v1.3.18.7" is 1.3.18.7. Code goes by its date, in the time of this PC.</summary>
    public static string Pretty(string tag)
    {
        if (IsCode(tag)) return When(tag).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        Match m = Tag().Match(tag);
        if (!m.Success) return tag;
        string number = m.Groups[1].Value.Replace('_', '.');
        return m.Groups[2].Success ? $"{number}-{m.Groups[2].Value.ToLowerInvariant()}{m.Groups[3].Value}" : number;
    }

    /// <summary>A program with its version, "Furnace 0.6.8". One of two versions side by side can have it in its name already.</summary>
    public static string Named(string program, string release) => Pretty(release) is var version && program.EndsWith(" " + version, StringComparison.Ordinal) ? program : $"{program} {version}";

    public static int Compare(string a, string b)
    {
        Match x = Tag().Match(a), y = Tag().Match(b);
        string[] m = x.Groups[1].Value.Split('.', '_'), n = y.Groups[1].Value.Split('.', '_');
        for (int i = 0; i < Math.Max(m.Length, n.Length); i++)
        {
            int order = Part(m, i).CompareTo(Part(n, i));
            if (order != 0) return order;
        }
        return Stage(x).CompareTo(Stage(y));

        static long Part(string[] parts, int i) => i < parts.Length && long.TryParse(parts[i], out long value) ? value : 0;
    }

    // alpha < beta < rc < the release itself.
    static long Stage(Match m)
    {
        if (!m.Groups[2].Success) return long.MaxValue;
        long number = m.Groups[3].Length > 0 ? long.Parse(m.Groups[3].Value) : 0;
        int step = m.Groups[2].Value.ToLowerInvariant() switch { "dev" or "alpha" or "a" => 0, "beta" or "b" or "pre" or "preview" => 1, _ => 2 };
        return step * 10_000_000L + number;
    }

    [GeneratedRegex(@"^(?:v|ver|version|rel|release)?[-_/.]?(?=\d)", RegexOptions.IgnoreCase)] private static partial Regex Bare();

    /// <summary>
    /// Projects also tag other things, such as "issue/3714" or "changelog-20180602". The program's own releases are plain
    /// numbers with dots, or if there are hardly any, whichever kind of tag there's most of.
    /// </summary>
    static List<string> Family(List<string> tags)
    {
        static string Kind(string tag) => (Bare().IsMatch(tag) ? "" : new string([.. tag.TakeWhile(c => !char.IsAsciiDigit(c))]).ToLowerInvariant()) + (Tag().Match(tag).Groups[1].Value.AsSpan().IndexOfAny('.', '_') > 0 ? "." : "");
        List<IGrouping<string, string>> kinds = [.. tags.GroupBy(Kind).OrderByDescending(k => k.Count())];
        IGrouping<string, string>? plain = kinds.FirstOrDefault(k => k.Key == ".");
        if (kinds.Count < 2) return tags;
        IGrouping<string, string> best = plain != null && plain.Count() * 10 >= kinds[0].Count() ? plain : kinds[0];
        // "v2" next to "v1.9" is a release like any other. "20180602" isn't.
        return [.. best, .. best.Key == "." ? tags.Where(t => Kind(t) == "" && Tag().Match(t).Groups[1].Length <= 3) : []];
    }

    /// <summary>The releases a recipe can build, newest first. "range" is empty, "1.3+" or one version.</summary>
    public static List<string> Buildable(IEnumerable<string> tags, string? range)
    {
        List<string> found = Family([.. tags.Where(IsRelease)]);
        if (!string.IsNullOrWhiteSpace(range))
        {
            bool newer = range.EndsWith('+');
            string from = range.TrimEnd('+');
            if (!IsRelease(from)) throw new Problem(Lang.Recipe.BadVersion(range));
            found.RemoveAll(t => newer ? Compare(t, from) < 0 : Compare(t, from) != 0);
        }
        found.Sort((a, b) => Compare(b, a));
        return found;
    }

    public static string? Latest(IEnumerable<string> newestFirst, bool betas) => newestFirst.FirstOrDefault(t => betas || !IsBeta(t));

    /// <summary>
    /// The release to build by itself: the newest one that has been out long enough, or null. A newer one that came
    /// out meanwhile doesn't restart the wait.
    /// </summary>
    public static string? Ripe(IEnumerable<string> newestFirst, bool betas, IReadOnlyDictionary<string, DateTimeOffset> seen, int days, DateTimeOffset now) =>
        newestFirst.FirstOrDefault(t => (betas || !IsBeta(t)) && (days == 0 || seen.TryGetValue(t, out DateTimeOffset first) && now - first >= TimeSpan.FromDays(days)));
}
