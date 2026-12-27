using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Makes sense of release tags: "v1.3.18.7", "4.8-stable", "v2026.3-RC2", "release-1.2_beta3".</summary>
public static partial class Versions
{
    [GeneratedRegex(@"^(?:[A-Za-z][A-Za-z-]*[-_/])?[vV]?(\d{1,9}(?:[._]\d{1,9})*)(?:[-._]?(alpha|beta|rc|pre|preview|dev|a|b)[-._]?(\d{0,6}))?(?:[-._]?(?:stable|final|release))?$", RegexOptions.IgnoreCase)]
    private static partial Regex Tag();

    public static bool IsRelease(string tag) => Tag().IsMatch(tag);
    public static bool IsBeta(string tag) => Tag().Match(tag).Groups[2].Success;

    /// <summary>The tag as people say it: "v1.3.18.7" is 1.3.18.7.</summary>
    public static string Pretty(string tag)
    {
        Match m = Tag().Match(tag);
        if (!m.Success) return tag;
        string number = m.Groups[1].Value.Replace('_', '.');
        return m.Groups[2].Success ? $"{number}-{m.Groups[2].Value.ToLowerInvariant()}{m.Groups[3].Value}" : number;
    }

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

    /// <summary>The releases a recipe can build, newest first. "range" is empty, "1.3+" or one version.</summary>
    public static List<string> Buildable(IEnumerable<string> tags, string? range)
    {
        List<string> found = [.. tags.Where(IsRelease)];
        if (!string.IsNullOrWhiteSpace(range))
        {
            bool newer = range.EndsWith('+');
            string from = range.TrimEnd('+');
            if (!IsRelease(from)) throw new Problem($"\"{range}\" isn't a version.");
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
