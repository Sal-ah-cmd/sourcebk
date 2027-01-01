using System.Text.RegularExpressions;

namespace SourceBK;

public enum Picked { Release, Branch, Commit }

/// <summary>A version that someone asked for by name or by link, found at the project.</summary>
public sealed record Pick(Picked Kind, string Name, string Release)
{
    /// <summary>For a commit: true if it's part of the project's own history, false if it could be anyone's, null if nobody could say.</summary>
    public bool? Belongs { get; init; } = true;
}

/// <summary>
/// Reads which version someone means. They can type a release, a branch or a commit, or paste the link of its page. Sites
/// write those links in their own ways: "/tree/dev" is GitHub, "/-/tree/dev" GitLab and "/src/branch/dev" Codeberg.
/// </summary>
public static partial class Picking
{
    [GeneratedRegex("^[0-9a-fA-F]{7,64}$")] private static partial Regex Hash();

    /// <summary>True for something that can be a commit, or the start of one.</summary>
    public static bool IsHash(string text) => Hash().IsMatch(text);

    /// <summary>Which kind of version a link names, and its name. "Pages" are of a file or folder in it, so there can be a path behind the name. A "request" is a change that isn't in the project yet, by its number. Null if it's a link to the project as a whole.</summary>
    public static (string Kind, string Name)? In(string link)
    {
        link = link.Trim();
        if (!link.Contains("://")) link = "https://" + link;
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || Address.Archive(link)) return null;
        string[] parts = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        int dash = Array.IndexOf(parts, "-");
        string[] rest = [.. (dash > 0 ? parts.Skip(dash + 1) : parts.Skip(2)).Select(Uri.UnescapeDataString)];
        string After(int count) => string.Join('/', rest.Skip(count));
        return rest switch
        {
            ["commit", var id, ..] => ("commit", id),
            ["pull" or "pulls" or "merge_requests", _, "commits", var id, ..] => ("commit", id),
            ["pull" or "pulls" or "merge_requests", var number, ..] when number.All(char.IsAsciiDigit) => ("request", number),
            ["releases", "tag", _, ..] => ("release", After(2)),
            ["releases" or "tags", not "permalink", ..] when dash > 0 && rest.Length > 1 => ("release", After(1)),
            ["src" or "commits" or "raw" or "blame", "branch", _, ..] => ("pages", After(2)),
            ["src" or "commits" or "raw" or "blame", "tag", _, ..] => ("release", After(2)),
            ["src" or "commits" or "raw" or "blame", "commit", var id, ..] => ("commit", id),
            ["tree" or "blob" or "commits" or "blame" or "raw", _, ..] => ("pages", After(1)),
            _ => null,
        };
    }

    /// <summary>What someone typed on a program's page: a link to a version of this very project, or just a name.</summary>
    public static (string Kind, string Name) Read(string text, string source)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Length > 400 || text.Any(char.IsControl)) throw new Problem(Lang.Picking.Nothing);
        bool link = text.Contains("://");
        if (RecipeBook.Link(text) is { } project && project.Equals(source, StringComparison.OrdinalIgnoreCase)) return In(text) ?? throw new Problem(Lang.Picking.WholeProject);
        if (link) throw new Problem(Lang.Picking.OtherProject);
        return ("", text);
    }
}
