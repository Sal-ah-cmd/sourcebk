namespace SourceBK;

/// <summary>The recipes of all plugins in use, found by the link they build. SourceBK's own come first, and only those are tested.</summary>
public sealed class RecipeBook(IReadOnlyList<(string Folder, string? Plugin)> folders)
{
    public static RecipeBook Known => new([.. Plugins.On.OrderBy(p => !p.Ours).Select(p => (p.Recipes, p.Ours ? null : p.About.Name))]);

    public IEnumerable<Recipe> All()
    {
        foreach ((string folder, string? plugin) in folders.Where(f => Directory.Exists(f.Folder)))
            foreach (string file in Directory.GetFiles(folder, "*.json").Order(StringComparer.Ordinal))
            {
                Recipe? recipe = null;
                try { recipe = Recipe.Parse(File.ReadAllText(file)) with { Type = null, Found = null, Plugin = plugin }; }
                catch (Problem) { } // One bad file must not hide the rest.
                if (recipe != null) yield return recipe;
            }
    }

    public Recipe? For(string link) => Address.Local(link) ? null : All().FirstOrDefault(r => Same(r.Source, link)) ?? All().FirstOrDefault(r => r.Name.Equals(link.Trim(), StringComparison.OrdinalIgnoreCase));

    internal static bool Same(string a, string b) => Trim(a) == Trim(b);

    /// <summary>A pasted link as the address of the project itself, or null if it isn't one.</summary>
    public static string? Link(string text)
    {
        text = text.Trim();
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) text = "https://" + text[7..];
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https" || !uri.Host.Contains('.') || uri.UserInfo.Length > 0) return null;
        if (Address.Archive(text)) return uri.GetLeftPart(UriPartial.Query).Replace("/blob/", "/raw/"); // On GitHub, "blob" is a page about the file.
        string host = uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host;
        string[] parts = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        if (host is "github.com" or "codeberg.org") parts = [.. parts.Take(2)];
        else if (Array.IndexOf(parts, "-") is > 0 and int at) parts = parts[..at]; // GitLab: everything after "-" is a page about the project.
        string path = string.Join('/', parts);
        return $"https://{host}{(uri.IsDefaultPort ? "" : $":{uri.Port}")}/{(path.EndsWith(".git", StringComparison.Ordinal) ? path[..^4] : path)}";
    }

    /// <summary>People paste links with www, a trailing slash, .git, or the page of a release. All mean the same project.</summary>
    static string Trim(string link)
    {
        link = link.Trim();
        if (!link.Contains("://")) link = "https://" + link;
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri)) return link;
        string host = uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host;
        string[] parts = uri.AbsolutePath.Trim('/').Split('/');
        if (host is "github.com" or "codeberg.org") parts = [.. parts.Take(2)];
        string path = string.Join('/', parts);
        return $"{host}/{(path.EndsWith(".git", StringComparison.Ordinal) ? path[..^4] : path)}".ToLowerInvariant();
    }
}
