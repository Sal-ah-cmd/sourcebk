using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>
/// The address source code comes from. Mostly a link to a project, but it can also be a link to a zip, or a zip or folder
/// on this PC. Those are written as links too, "file:///C:/Games/Thunderhead/", with a slash at the end of a folder.
/// </summary>
public static partial class Address
{
    [GeneratedRegex(@"\.(zip|tar\.gz|tgz|tar)$", RegexOptions.IgnoreCase)] private static partial Regex Packed();
    [GeneratedRegex(@"\.(7z|rar|tar\.\w+|txz|tbz2?|tzst|xz|bz2|zst)$", RegexOptions.IgnoreCase)] private static partial Regex Unreadable();
    [GeneratedRegex(@"(?<=.)[-_. ]v?\d[\w.+-]*$|(?<=.)[-_. ](?:main|master|source|src|sources)$", RegexOptions.IgnoreCase)] private static partial Regex Tail();

    // On these sites, the second part is always a project's name, even if that ends in ".zip".
    [GeneratedRegex(@"^https://(?:www\.)?(?:github\.com|codeberg\.org)/[^/]+/[^/]+/?$", RegexOptions.IgnoreCase)] private static partial Regex Named();

    public static bool Local(string link) => link.StartsWith("file:///", StringComparison.Ordinal);
    public static bool Folder(string link) => Local(link) && link.EndsWith('/');

    /// <summary>True for a link or a file name that ends the way a zip does. Some sites put "/download" behind it.</summary>
    public static bool Archive(string link) => Packed().IsMatch(Bare(link)) && !Named().IsMatch(link);

    static string Bare(string link)
    {
        string path = Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme != "file" ? uri.AbsolutePath : link;
        return path.EndsWith("/download", StringComparison.Ordinal) ? path[..^9] : path;
    }

    /// <summary>The file or folder on this PC that a local link stands for.</summary>
    public static string Place(string link) => Path.TrimEndingDirectorySeparator(new Uri(link).LocalPath);

    /// <summary>
    /// The link for something on this PC. Of a project's own files, such as project.godot, its folder is meant. Throws a
    /// Problem if there's nothing SourceBK could build from.
    /// </summary>
    public static string For(string path)
    {
        path = Path.GetFullPath(path);
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) throw new Problem(Lang.Source.OtherPc);
        if (File.Exists(path))
        {
            string name = Path.GetFileName(path);
            if (Packed().IsMatch(name)) return new Uri(path).AbsoluteUri;
            if (Unreadable().IsMatch(name)) throw new Problem(Lang.Source.Unreadable);
            if (!Project.Names.Any(p => p.IsMatch(name))) throw new Problem(Lang.Source.SaysNothing(name));
            path = Path.GetDirectoryName(path)!;
        }
        else if (!Directory.Exists(path)) throw new Problem(Lang.Source.No(path));
        if (Path.GetPathRoot(path) == path || Files.Inside(path, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))) throw new Problem(Lang.Source.WholeDrive);
        return new Uri(path).AbsoluteUri.TrimEnd('/') + "/";
    }

    /// <summary>What someone typed, pasted or dropped, as a link to build from. Null if it's none. Throws a Problem if it's one that can't work.</summary>
    public static string? Read(string text)
    {
        text = text.Trim().Trim('"');
        if (text.StartsWith("file://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(text, UriKind.Absolute, out Uri? file)) text = file.LocalPath;
        if (text.StartsWith(@"\\", StringComparison.Ordinal) || text.StartsWith("//", StringComparison.Ordinal)) return null; // Only asking for it would already sign in there.
        if (Path.IsPathFullyQualified(text)) return For(text);
        if (!Archive(text) && Unreadable().IsMatch(Bare(text)) && text.Contains('/')) throw new Problem(Lang.Source.UnreadableLink);
        return RecipeBook.Link(text);
    }

    /// <summary>The project's name, as far as its address has it. "https://.../goxel-0.15.1.tar.gz" is goxel.</summary>
    public static string Name(string link)
    {
        string path = Local(link) ? Place(link).Replace('\\', '/') : Uri.UnescapeDataString(Bare(link).TrimEnd('/'));
        string[] parts = path.Split('/');
        // GitHub and others make zips of a project by themselves. Those have its name further up.
        int at = Local(link) ? -1 : Array.FindIndex(parts, p => p is "archive" or "-" or "zipball" or "tarball");
        if (at > 1) return parts[at - 1];
        string last = parts[^1];
        if (last.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) return last[..^4];
        if (Folder(link) || !(Local(link) || Archive(link))) return last;
        last = Packed().Replace(last, "");
        for (int i = 0; i < 2; i++) last = Tail().Replace(last, "");
        return last;
    }

    /// <summary>The address as people know it.</summary>
    public static string Show(string link) => Local(link) ? Place(link) : link;

    /// <summary>Where a project's site shows one piece of its code. The project itself, if that isn't known.</summary>
    public static string Page(string link, string code) => new Uri(link).Host switch
    {
        "github.com" or "codeberg.org" => $"{link}/commit/{Versions.Id(code)}", var host when host.StartsWith("gitlab.", StringComparison.Ordinal) => $"{link}/-/commit/{Versions.Id(code)}", _ => link,
    };

    /// <summary>Where to read what's new in a project, or null. A zip or a folder has no such page.</summary>
    public static string? News(string link, bool code)
    {
        if (Local(link) || Archive(link)) return null;
        string host = new Uri(link).Host;
        return !code ? $"{link}/releases" : host is "github.com" or "codeberg.org" ? $"{link}/commits" : host.StartsWith("gitlab.", StringComparison.Ordinal) ? $"{link}/-/commits" : link;
    }
}
