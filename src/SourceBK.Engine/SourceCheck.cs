using System.Text.Json;

namespace SourceBK;

/// <summary>What a site says about one of its projects. Whatever it didn't say is missing.</summary>
public sealed record Origin
{
    public string Name { get; init; } = "";       // "godotengine/godot", as it's called today.
    public string Keeper { get; init; } = "";     // Who it belongs to, for people.
    public string Id { get; init; } = "";         // This very project and this very owner. Names can be taken over, these can't.
    public DateTimeOffset? Since { get; init; }
    public string? CopyOf { get; init; }          // Made on that site as a copy of this one.
    public int Stars { get; init; }
    public (string Name, int Stars)? Better { get; init; } // Another project of the same name that far more people know.
}

/// <summary>What stands out about where a program comes from, before anything of it is built. It can't tell that a project is safe, and never says so.</summary>
public static class SourceCheck
{
    /// <summary>How the sites are asked. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, byte[]> Get { get; set; } = (url, cancel) => Downloads.Small(url, cancel, 2 << 20);

    static readonly TimeSpan Patience = TimeSpan.FromSeconds(8);

    static readonly Lazy<Dictionary<string, List<string>>> Known = new(() =>
    {
        using StreamReader reader = new(typeof(SourceCheck).Assembly.GetManifestResourceStream("known.json")!);
        return Json.Read(reader.ReadToEnd(), Json.Default.DictionaryStringListString);
    });

    /// <summary>The well-known projects a name is compared with. Being on it means nothing else.</summary>
    internal static IReadOnlyDictionary<string, List<string>> Names => Known.Value;

    static readonly string[] Sites = ["github.com", "gitlab.com", "codeberg.org", "bitbucket.org", "sourceforge.net", "sr.ht"];

    /// <summary>Site, owner and name of a project, also if the link is one to a zip of it.</summary>
    internal static (string Site, string Owner, string Name)? Parts(string link)
    {
        if (Address.Local(link) || !Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https") return null;
        string site = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        string[] path = uri.AbsolutePath.Trim('/').Split('/');
        if (site is "github.com" or "codeberg.org") path = [.. path.Take(2)];
        else if (Address.Archive(link) && !path.Contains("-")) return (site, "", ""); // A file somewhere. All there is to look at is the site.
        else if (Array.IndexOf(path, "-") is > 0 and int at) path = path[..at];
        if (path.Length < 2) return (site, "", "");
        string name = path[^1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? path[^1][..^4] : path[^1];
        return (site, string.Join('/', path[..^1]), name);
    }

    /// <summary>How it's found out whether there's nothing at an address anymore. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, bool> Missing { get; set; } = Downloads.Missing;

    /// <summary>True if a project's server says that it isn't there: deleted, moved or private. False if it can't be asked, for example without the internet.</summary>
    public static bool Gone(string link, CancellationToken cancel) => link.StartsWith("https://", StringComparison.Ordinal) && Missing(link, cancel);

    /// <summary>True if this project's site can be asked about it.</summary>
    public static bool Asks(string link) => Parts(link) is { Name.Length: > 0, Site: "github.com" or "gitlab.com" or "codeberg.org" };

    /// <summary>Asks the project's site about it. Null if it can't be asked or doesn't answer.</summary>
    public static Origin? Ask(string link, CancellationToken cancel)
    {
        if (!Asks(link) || Parts(link) is not { } parts) return null;
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            string path = $"{parts.Owner}/{parts.Name}";
            using JsonDocument answer = JsonDocument.Parse(Get(parts.Site switch
            {
                "github.com" => $"https://api.github.com/repos/{path}",
                "gitlab.com" => $"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(path)}",
                _ => $"https://codeberg.org/api/v1/repos/{path}",
            }, limit.Token));
            JsonElement about = answer.RootElement;
            bool lab = parts.Site == "gitlab.com";
            JsonElement? owner = Part(about, lab ? "namespace" : "owner");
            string name = Text(about, lab ? "path_with_namespace" : "full_name") ?? path;
            return new()
            {
                Name = name, Keeper = (owner is { } o ? Text(o, lab ? "full_path" : "login") : null) ?? name[..Math.Max(0, name.LastIndexOf('/'))],
                Id = $"{parts.Site} {Text(about, "id")} {(owner is { } who ? Text(who, "id") : "")}",
                Since = Text(about, "created_at") is { } since && DateTimeOffset.TryParse(since, System.Globalization.CultureInfo.InvariantCulture, out DateTimeOffset born) ? born : null,
                CopyOf = Part(about, lab ? "forked_from_project" : "parent") is { } first ? Text(first, lab ? "path_with_namespace" : "full_name") : null,
                Stars = int.TryParse(Text(about, lab ? "star_count" : parts.Site == "github.com" ? "stargazers_count" : "stars_count"), out int stars) ? stars : 0,
            };
        }
        catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return null; }
        catch (Exception ex) when (ex is Problem or JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>
    /// Asks GitHub whether far more people know another project of this name. Copies that are meant to be mistaken for it are
    /// mostly new or have next to no stars, so an established project isn't bothered with it.
    /// </summary>
    public static Origin Compare(string link, Origin about, DateTimeOffset now, CancellationToken cancel)
    {
        if (Parts(link) is not { } parts || about.CopyOf != null || about.Stars >= 50 || about.Stars >= 10 && now - about.Since > TimeSpan.FromDays(365)) return about;
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            using JsonDocument answer = JsonDocument.Parse(Get($"https://api.github.com/search/repositories?q={Uri.EscapeDataString(parts.Name)}+in:name&sort=stars&order=desc&per_page=10", limit.Token));
            if (Part(answer.RootElement, "items") is not { ValueKind: JsonValueKind.Array } items) return about;
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (Text(item, "full_name") is not { } name || !int.TryParse(Text(item, "stargazers_count"), out int stars) || !Same(name[(name.IndexOf('/') + 1)..], parts.Name)) continue;
                return stars < 500 || stars < about.Stars * 10 || Same(name[..Math.Max(0, name.IndexOf('/'))], about.Keeper) ? about : about with { Better = (name, stars) };
            }
        }
        catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); }
        catch (Exception ex) when (ex is Problem or JsonException or InvalidOperationException) { }
        return about;
    }

    internal static JsonElement? Part(JsonElement from, string name) => from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out JsonElement part) && part.ValueKind is not JsonValueKind.Null ? part : null;
    internal static string? Text(JsonElement from, string name) => Part(from, name) is { } part ? part.ValueKind is JsonValueKind.String or JsonValueKind.Number ? part.ToString() : null : null;

    static string Plain(string name) => new([.. name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);
    static bool Same(string a, string b) => Plain(a) == Plain(b);

    /// <summary>
    /// What stands out, in words for the user. The same facts always give the same answer. Without any from the site, there's
    /// still the link itself.
    /// </summary>
    public static List<string> Of(string link, Origin? about, DateTimeOffset now)
    {
        List<string> all = [];
        if (Parts(link) is not { } parts) return all;
        if (!Sites.Contains(parts.Site) && Sites.FirstOrDefault(s => Near(parts.Site, s) || parts.Site.StartsWith(s + ".", StringComparison.OrdinalIgnoreCase) || parts.Site.StartsWith(s.Split('.')[0] + "-", StringComparison.OrdinalIgnoreCase)) is { } meant) all.Add(Lang.Check.Site(parts.Site, meant));
        if (parts.Name.Length == 0) return all;
        string path = $"{parts.Owner}/{parts.Name}";
        if (about != null)
        {
            // Another name with the same owner is only another name.
            if (!about.Name.Equals(path, StringComparison.OrdinalIgnoreCase) && !about.Name.StartsWith(parts.Owner + "/", StringComparison.OrdinalIgnoreCase)) all.Add(Lang.Check.Moved(path, about.Name));
            if (about.Since is { } since && now - since < TimeSpan.FromDays(30)) all.Add(Lang.Check.New(Math.Max(0, (int)(now - since).TotalDays)));
            if (about.CopyOf is { } first) all.Add(Lang.Check.Copy(about.Name, first));
            if (about.Better is { } better) all.Add(Lang.Check.Better(parts.Name, better.Name, better.Stars, about.Stars));
        }
        if (about is { CopyOf: null, Better: null, Stars: < 500 } or null)
        {
            (string name, List<string> homes) = Names.FirstOrDefault(k => Same(k.Key, parts.Name) || Near(parts.Name, k.Key));
            string at = $"{parts.Site}/{parts.Owner}";
            if (name != null && !homes.Contains(at, StringComparer.OrdinalIgnoreCase) && !homes.Contains($"{parts.Site}/{about?.Keeper}", StringComparer.OrdinalIgnoreCase))
                all.Add(Same(name, parts.Name) ? Lang.Check.SameName(name, homes[0]) : Lang.Check.NearName(name, homes[0]));
        }
        return all;
    }

    /// <summary>One sentence on what's known about a source, also if nothing stands out.</summary>
    public static string About(string link, Origin? about) => about != null ? Lang.Check.Kept(about.Keeper, about.Since) : Asks(link) ? Lang.Check.NoAnswer(Parts(link)!.Value.Site) : Lang.Check.OnlyLink;

    /// <summary>
    /// A release that was made to point to other code after it came out. That can be told by the times: the code behind it is
    /// younger than the release itself. Null if there's nothing to say, or if that can't be found out.
    /// </summary>
    public static string? Moved(string link, string release, string? id, CancellationToken cancel)
    {
        if (id is not { Length: 40 } || !Versions.IsRelease(release) || Parts(link) is not { Site: "github.com", Name.Length: > 0 } parts) return null;
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            using JsonDocument answer = JsonDocument.Parse(Get($"https://api.github.com/repos/{parts.Owner}/{parts.Name}/releases/tags/{Uri.EscapeDataString(release)}", limit.Token));
            if (Text(answer.RootElement, "published_at") is not { } text || !DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out DateTimeOffset published)) return null;
            return Made(link, id, limit.Token) is { } made && made - published > TimeSpan.FromHours(12) ? Lang.Check.Changed(Versions.Pretty(release), made, published) : null;
        }
        catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return null; }
        catch (Exception ex) when (ex is Problem or JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>The whole id of a commit that someone only gave the start of. Null if its site can't be asked or doesn't know one.</summary>
    public static string? Whole(string link, string id, CancellationToken cancel)
    {
        if (!Asks(link) || Parts(link) is not { } parts || !Picking.IsHash(id)) return null;
        return Answer(parts.Site switch
        {
            "github.com" => $"https://api.github.com/repos/{parts.Owner}/{parts.Name}/commits/{id}?per_page=1&page=2", // Without the changed files, which can be thousands.
            "gitlab.com" => $"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString($"{parts.Owner}/{parts.Name}")}/repository/commits/{id}",
            _ => $"https://codeberg.org/api/v1/repos/{parts.Owner}/{parts.Name}/git/commits/{id}?stat=false&verification=false&files=false",
        }, about => Text(about, parts.Site == "gitlab.com" ? "id" : "sha") is { } all && all.StartsWith(id, StringComparison.OrdinalIgnoreCase) && all.Length is 40 or 64 ? all : null, cancel);
    }

    /// <summary>
    /// GitHub shows commits from anyone's copy of a project under the address of the project itself. So a link to a commit can
    /// look right and still lead to a stranger's code. True if this one is in the project's own history, false if that can't
    /// be seen there, null if nobody could say.
    /// </summary>
    public static bool? Belongs(string link, string id, CancellationToken cancel)
    {
        if (Parts(link) is not { Name.Length: > 0 } parts) return null;
        if (parts.Site == "gitlab.com")
            return Answer<bool?>($"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString($"{parts.Owner}/{parts.Name}")}/repository/commits/{id}/refs?type=all&per_page=1", all => all.ValueKind == JsonValueKind.Array ? all.GetArrayLength() > 0 : null, cancel);
        if (parts.Site != "github.com") return null;
        string project = $"https://api.github.com/repos/{parts.Owner}/{parts.Name}";
        // "Behind" is everything that the main branch already has in it.
        string? state = Answer($"{project}/compare/HEAD...{id}?per_page=1&page=2", about => Text(about, "status"), cancel);
        if (state is "behind" or "identical") return true;
        bool? newest = Answer<bool?>($"{project}/commits/{id}/branches-where-head", all => all.ValueKind == JsonValueKind.Array ? all.GetArrayLength() > 0 : null, cancel);
        return newest == true ? true : state == null && newest == null ? null : false;
    }

    static T? Answer<T>(string url, Func<JsonElement, T?> read, CancellationToken cancel)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        try
        {
            using JsonDocument answer = JsonDocument.Parse(Get(url, limit.Token));
            return read(answer.RootElement);
        }
        catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return default; }
        catch (Exception ex) when (ex is Problem or JsonException or InvalidOperationException) { return default; }
    }

    /// <summary>When the code behind a release was made. Tests put something else here.</summary>
    internal static Func<string, string, CancellationToken, DateTimeOffset?> Made { get; set; } = GitSource.Born;

    /// <summary>True if two names are one typo apart: a letter more, less, swapped or another. Short names are too often close by chance.</summary>
    internal static bool Near(string a, string b)
    {
        (a, b) = (a.ToLowerInvariant(), b.ToLowerInvariant());
        if (a == b || Math.Min(a.Length, b.Length) < 5 || Math.Abs(a.Length - b.Length) > 1) return false;
        int start = 0, end = 0;
        while (start < Math.Min(a.Length, b.Length) && a[start] == b[start]) start++;
        while (end < Math.Min(a.Length, b.Length) - start && a[^(end + 1)] == b[^(end + 1)]) end++;
        int left = a.Length - start - end, right = b.Length - start - end;
        return left <= 1 && right <= 1 || left == 2 && right == 2 && a[start] == b[start + 1] && a[start + 1] == b[start];
    }
}
