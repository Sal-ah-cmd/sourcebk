using System.Text.Json;

namespace SourceBK;

/// <summary>
/// A quick look at where a source comes from, before anything is built. It never says a project is safe, only points out
/// signs worth a second look: a project that's only days old, a name that copies a known one, or an owner that has changed.
/// The warnings are worked out from plain facts, so the decision stays testable without the network.
/// </summary>
public static class SourceCheck
{
    /// <summary>A project SourceBK knows by name, so that a copy kept by someone else stands out.</summary>
    public sealed record Known(string Name, string Host, string Owner);

    // A short list of well-known projects people might be led to a copy of. Not a safelist: being on it means nothing.
    public static readonly IReadOnlyList<Known> Popular =
    [
        new("godot", "github.com", "godotengine"),
        new("blender", "github.com", "blender"),
        new("aseprite", "github.com", "aseprite"),
        new("krita", "invent.kde.org", "graphics"),
        new("gimp", "github.com", "GNOME"),
        new("obs-studio", "github.com", "obsproject"),
        new("vlc", "github.com", "videolan"),
        new("audacity", "github.com", "audacity"),
        new("inkscape", "github.com", "inkscape"),
        new("ffmpeg", "github.com", "FFmpeg"),
        new("pixelorama", "github.com", "Orama-Interactive"),
        new("blockbench", "github.com", "JannisX11"),
        new("tiled", "github.com", "mapeditor"),
        new("lmms", "github.com", "LMMS"),
        new("handbrake", "github.com", "HandBrake"),
        new("shotcut", "github.com", "mltframework"),
        new("darktable", "github.com", "darktable-org"),
        new("musescore", "github.com", "musescore"),
        new("opentoonz", "github.com", "opentoonz"),
        new("synfig", "github.com", "synfig"),
    ];

    /// <summary>What's known about where a link leads. Any part can be missing when it couldn't be found.</summary>
    public sealed record Facts(DateTimeOffset? Created = null, string? FullName = null);

    /// <summary>
    /// What stands out about a link, given what's known about it. Pure: the same facts always give the same warnings, so
    /// it's tested without the network. "newDays" is how new a project has to be to be worth mentioning.
    /// </summary>
    public static List<string> Of(string link, Facts? facts, DateTimeOffset now, int newDays = 30)
    {
        List<string> warnings = [];
        if (Address.Local(link) || Address.Archive(link)) return warnings;
        (string? host, string? owner, string? repo) = Parts(link);
        if (host == null || repo == null) return warnings;

        // The repo now lives somewhere other than where the link points. Someone took the name over, or it was moved.
        if (facts?.FullName is { } full && owner != null && !full.Equals($"{owner}/{repo}", StringComparison.OrdinalIgnoreCase))
            warnings.Add(Lang.Check.Owner(full));

        // Only days old. A fresh copy of a known project is one of the oldest tricks.
        if (facts?.Created is { } born && now - born < TimeSpan.FromDays(newDays))
            warnings.Add((now - born).TotalDays < 1.5 ? Lang.Check.BrandNew : Lang.Check.Days((int)Math.Max(1, (now - born).TotalDays)));

        // The same name as a well-known project, or one typo away, but not the one everybody means.
        foreach (Known k in Popular)
        {
            bool same = repo.Equals(k.Name, StringComparison.OrdinalIgnoreCase);
            if ((same || OneApart(repo, k.Name)) && !(host.Equals(k.Host, StringComparison.OrdinalIgnoreCase) && owner != null && owner.Equals(k.Owner, StringComparison.OrdinalIgnoreCase)))
            {
                warnings.Add(same ? Lang.Check.SameName(k.Name, k.Owner) : Lang.Check.LikeName(k.Name, k.Owner));
                break;
            }
        }
        return warnings;
    }

    /// <summary>Host, owner and project from a link. Nulls where it isn't a plain https project link.</summary>
    static (string? Host, string? Owner, string? Repo) Parts(string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https") return (null, null, null);
        string host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        string[] parts = uri.AbsolutePath.Trim('/').Split('/');
        if (parts.Length < 2 || parts[0].Length == 0 || parts[1].Length == 0) return (host, null, null);
        string repo = parts[1];
        if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo[..^4];
        return (host, parts[0], repo);
    }

    /// <summary>True if two names differ by one typo: a letter changed, added or dropped. Same names are handled on their own.</summary>
    static bool OneApart(string a, string b)
    {
        a = a.ToLowerInvariant();
        b = b.ToLowerInvariant();
        if (a == b || a.Length < 4 || Math.Abs(a.Length - b.Length) > 1) return false;
        if (a.Length == b.Length)
        {
            int off = 0;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) off++;
            return off == 1;
        }
        string longer = a.Length > b.Length ? a : b, shorter = a.Length > b.Length ? b : a;
        for (int i = 0, j = 0, skips = 0; i < longer.Length; i++)
        {
            if (j < shorter.Length && longer[i] == shorter[j]) j++;
            else if (++skips > 1) return false;
        }
        return true;
    }

    /// <summary>Asks GitHub about a repo, over its public API. Best-effort: null if it can't, or it isn't a GitHub repo.</summary>
    public static Facts? Look(string link, CancellationToken cancel)
    {
        (string? host, string? owner, string? repo) = Parts(link);
        if (host != "github.com" || owner == null || repo == null) return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(Downloads.Small($"https://api.github.com/repos/{owner}/{repo}", cancel));
            JsonElement root = doc.RootElement;
            DateTimeOffset? created = root.TryGetProperty("created_at", out JsonElement c) && c.TryGetDateTimeOffset(out DateTimeOffset when) ? when : null;
            string? full = root.TryGetProperty("full_name", out JsonElement f) ? f.GetString() : null;
            return new(created, full);
        }
        catch (Exception ex) when (ex is Problem or JsonException or FormatException or InvalidOperationException) { return null; }
    }
}
