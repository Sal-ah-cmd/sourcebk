namespace SourceBK;

/// <summary>The recipes that come with SourceBK, found by the link they build.</summary>
public sealed class RecipeBook(string folder)
{
    public static RecipeBook Bundled => new(Path.Combine(AppContext.BaseDirectory, "recipes"));

    public IEnumerable<Recipe> All()
    {
        if (!Directory.Exists(folder)) yield break;
        foreach (string file in Directory.GetFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            Recipe? recipe = null;
            try { recipe = Recipe.Parse(File.ReadAllText(file)); }
            catch (Problem) { } // One bad file must not hide the rest.
            if (recipe != null) yield return recipe;
        }
    }

    public Recipe? For(string link) => All().FirstOrDefault(r => Same(r.Source, link)) ?? All().FirstOrDefault(r => r.Name.Equals(link.Trim(), StringComparison.OrdinalIgnoreCase));

    static bool Same(string a, string b) => Trim(a) == Trim(b);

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
