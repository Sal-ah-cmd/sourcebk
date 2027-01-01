using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SourceBK;

/// <summary>A change that isn't in the program yet, and that the user wants in theirs: a pull request, or a single commit of the project.</summary>
public sealed record Fix
{
    public string Id { get; set; } = "";         // "123" for a pull request, or the start of a commit.
    public string Link { get; set; } = "";       // Its page.
    public string Title { get; set; } = "";
    public string By { get; set; } = "";         // Who made it, as the site calls them.
    public string? Role { get; set; }            // What that person is to the project, one of Fixes' words. Null if the site doesn't say.
    public bool Request { get; set; }            // It's a pull request, not a commit.
    public bool Taken { get; set; }              // The project has taken it in, it just isn't in a release yet.
    public DateTimeOffset? Changed { get; set; } // When that was last said to be different.
    public string Print { get; set; } = "";      // The fingerprint of what's in it. Only exactly that is ever built.

    /// <summary>"#123", or what there is of a commit's id.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Called => Request ? $"#{Id}" : Id;
}

/// <summary>A change that was just looked up, with what it does. Nothing of it was built, and nobody has agreed to it.</summary>
public sealed record Offered(Fix Fix, List<Touched> Files, byte[] Diff)
{
    /// <summary>Files that say how the program is built, what's downloaded for it or what runs then. Changes in there reach further than others.</summary>
    public List<string> Steering => [.. Files.Select(f => f.Path).Where(Fixes.Steers)];
    public bool Opaque => Files.Exists(f => f.Opaque);
}

/// <summary>
/// Gets a change from the project's site, keeps exactly what the user has seen of it, and puts it on top of every version
/// that's built. A pull request can be changed at any time by whoever made it. That changes nothing here.
/// </summary>
public static partial class Fixes
{
    public const string Keeper = "keeper", Helper = "helper", Newcomer = "newcomer";

    /// <summary>How the sites are asked. Tests put something else here.</summary>
    internal static Func<string, CancellationToken, byte[]> Get { get; set; } = (url, cancel) => Downloads.Small(url, cancel, Patch.Most);

    /// <summary>True for a link to a pull request, whoever's it is.</summary>
    public static bool Is(string link)
    {
        try { return Picking.In(link)?.Kind == "request"; }
        catch (Problem) { return false; }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"(^|/)(cmakelists\.txt|[^/]*\.cmake|makefile[^/]*|[^/]*\.mk|configure[^/]*|meson[^/]*|build\.(gradle|zig|rs|ps1|sh|bat|xml)[^/]*|[^/]*\.(csproj|vcxproj|fsproj|props|targets|sln|slnx|gradle|ps1|sh|bat|cmd)|package(-lock)?\.json|yarn\.lock|pnpm-[^/]*|cargo\.(toml|lock)|go\.(mod|sum)|pyproject\.toml|setup\.(py|cfg)|requirements[^/]*\.txt|conanfile\.[^/]*|vcpkg\.json|\.gitmodules|\.npmrc|\.yarnrc[^/]*|nuget\.config|global\.json)$|^\.github/|^\.gitlab", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Steering();
    internal static bool Steers(string path) => Steering().IsMatch(path);

    /// <summary>Looks up a pull request or a commit of a project. Throws a Problem if there's nothing like it, or nothing in it.</summary>
    public static Offered Ask(string source, string link, CancellationToken cancel)
    {
        (string kind, string id) = Picking.Read(link, source) is var (said, name) && said is "request" or "commit" ? (said, name) : throw new Problem(Lang.Fixes.OnlyThose);
        if (!SourceCheck.Asks(source) || SourceCheck.Parts(source) is not { } at) throw new Problem(Lang.Fixes.NoSite);
        bool request = kind == "request", lab = at.Site == "gitlab.com", hub = at.Site == "github.com";
        if (request ? id.Length > 9 || !id.All(char.IsAsciiDigit) : !Picking.IsHash(id)) throw new Problem(Lang.Fixes.OnlyThose);
        id = id.ToLowerInvariant();
        string path = $"{at.Owner}/{at.Name}", page = $"https://{at.Site}/{path}/{(lab ? "-/" : "")}{(request ? hub ? "pull" : lab ? "merge_requests" : "pulls" : "commit")}/{id}";
        byte[] diff = Get(page + ".diff", cancel);
        List<Touched> files = Patch.Read(diff);
        if (files.Count == 0) throw new Problem(Lang.Fixes.Empty);
        Fix fix = new() { Id = request ? id : id[..Math.Min(7, id.Length)], Link = page, Request = request, Title = request ? "" : id, Print = Print(diff) };
        // Without these, it's only the number. What it does is known already.
        string project = lab ? Uri.EscapeDataString(path) : path;
        string asks = (at.Site, request) switch
        {
            ("github.com", true) => $"https://api.github.com/repos/{project}/pulls/{id}",
            ("github.com", false) => $"https://api.github.com/repos/{project}/commits/{id}?per_page=1&page=2",
            ("gitlab.com", true) => $"https://gitlab.com/api/v4/projects/{project}/merge_requests/{id}",
            ("gitlab.com", false) => $"https://gitlab.com/api/v4/projects/{project}/repository/commits/{id}",
            (_, true) => $"https://codeberg.org/api/v1/repos/{project}/pulls/{id}",
            _ => $"https://codeberg.org/api/v1/repos/{project}/git/commits/{id}?stat=false&verification=false&files=false",
        };
        if (Said(asks, cancel) is { } about)
            using (about)
            {
                JsonElement all = about.RootElement;
                static string First(string? text) => Notes.Plain((text ?? "").Split('\n')[0]);
                string? By(string part) => SourceCheck.Part(all, part) is { } who ? SourceCheck.Text(who, lab ? "username" : "login") : null;
                fix = request
                    ? fix with
                    {
                        Title = First(SourceCheck.Text(all, "title")), By = By(lab ? "author" : "user") ?? "", Taken = Taken(all), Changed = Date(SourceCheck.Text(all, "updated_at")),
                        Role = SourceCheck.Text(all, "author_association") switch { "OWNER" or "MEMBER" or "COLLABORATOR" => Keeper, "CONTRIBUTOR" => Helper, "FIRST_TIME_CONTRIBUTOR" or "FIRST_TIMER" or "NONE" or "MANNEQUIN" => Newcomer, _ => null },
                    }
                    : fix with
                    {
                        Title = First(SourceCheck.Part(all, "commit") is { } commit ? SourceCheck.Text(commit, "message") : SourceCheck.Text(all, "title")),
                        By = By("author") ?? (SourceCheck.Part(all, "commit") is { } its && SourceCheck.Part(its, "author") is { } author ? SourceCheck.Text(author, "name") : SourceCheck.Text(all, "author_name")) ?? "",
                        Taken = SourceCheck.Belongs(source, id, cancel) == true,
                    };
            }
        return new(fix, files, diff);
    }

    static bool Taken(JsonElement request) => SourceCheck.Part(request, "merged") is { ValueKind: JsonValueKind.True } || SourceCheck.Text(request, "state") == "merged" || SourceCheck.Text(request, "merged_at") != null;
    static DateTimeOffset? Date(string? text) => DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out DateTimeOffset date) ? date : null;

    static JsonDocument? Said(string url, CancellationToken cancel)
    {
        try { return JsonDocument.Parse(Get(url, cancel)); }
        catch (Exception ex) when (ex is Problem or JsonException) { return null; } // GitHub only answers so many questions an hour.
    }

    /// <summary>
    /// True if the project has a change in this version already, in its own way: the site says that it was taken in, and that
    /// this version came after that. For when the lines themselves don't show it, because someone has changed them since.
    /// </summary>
    public static bool Included(string source, Fix fix, string release, CancellationToken cancel)
    {
        if (!SourceCheck.Asks(source) || SourceCheck.Parts(source) is not { } at) return false;
        string path = $"{at.Owner}/{at.Name}", there = Versions.IsCode(release) ? Versions.Id(release) : release;
        string? commit = fix.Request ? null : fix.Link.Split('/')[^1];
        if (at.Site == "gitlab.com")
        {
            string project = $"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(path)}";
            if (fix.Request) using (JsonDocument? all = Said($"{project}/merge_requests/{fix.Id}", cancel)) commit = all == null || !Taken(all.RootElement) ? null : SourceCheck.Text(all.RootElement, "merge_commit_sha") ?? SourceCheck.Text(all.RootElement, "squash_commit_sha") ?? SourceCheck.Text(all.RootElement, "sha");
            if (commit == null) return false;
            using JsonDocument? both = Said($"{project}/repository/merge_base?refs[]={commit}&refs[]={Uri.EscapeDataString(there)}", cancel);
            return both != null && SourceCheck.Text(both.RootElement, "id")?.StartsWith(commit, StringComparison.Ordinal) == true;
        }
        if (at.Site != "github.com") return false; // Codeberg can't say that in one answer.
        if (fix.Request) using (JsonDocument? all = Said($"https://api.github.com/repos/{path}/pulls/{fix.Id}", cancel)) commit = all == null || !Taken(all.RootElement) ? null : SourceCheck.Text(all.RootElement, "merge_commit_sha");
        if (commit == null) return false;
        using JsonDocument? between = Said($"https://api.github.com/repos/{path}/compare/{commit}...{Uri.EscapeDataString(there)}?per_page=1&page=2", cancel);
        return between != null && SourceCheck.Text(between.RootElement, "status") is "ahead" or "identical";
    }

    static string Print(byte[] diff) => Convert.ToHexStringLower(SHA256.HashData(diff));

    // ---- Of one program ----

    static string FileOf(ProgramFolder folder, Fix fix) => Path.Combine(folder.Own, "fixes", fix.Print + ".diff");
    static string Left(ProgramFolder folder) => Path.Combine(folder.Given, "fixed.txt"); // The files that a fix has brought into the source, next to what git knows.

    internal static void Keep(ProgramFolder folder, Offered offered)
    {
        string file = FileOf(folder, offered.Fix);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, offered.Diff);
    }

    /// <summary>What a fix does, exactly as the user has seen it.</summary>
    public static byte[] Kept(ProgramFolder folder, Fix fix)
    {
        string file = FileOf(folder, fix);
        byte[] diff = File.Exists(file) ? File.ReadAllBytes(file) : throw new Problem(Lang.Fixes.Lost(fix.Called));
        return Print(diff) == fix.Print ? diff : throw new Problem(Lang.Fixes.Lost(fix.Called));
    }

    /// <summary>Deletes what was kept of fixes that aren't wanted anymore.</summary>
    internal static void Tidy(ProgramFolder folder, IEnumerable<Fix> wanted)
    {
        string all = Path.Combine(folder.Own, "fixes");
        if (!Directory.Exists(all)) return;
        HashSet<string> keep = [.. wanted.Select(f => f.Print + ".diff")];
        foreach (string file in Directory.GetFiles(all)) if (!keep.Contains(Path.GetFileName(file))) File.Delete(file);
        if (!Directory.EnumerateFileSystemEntries(all).Any()) Directory.Delete(all);
    }

    /// <summary>One line that says which fixes are in a build. Null without any.</summary>
    public static string? Print(IEnumerable<Fix>? fixes) => fixes == null ? null : string.Join(' ', fixes.Select(f => f.Print)) is { Length: > 0 } all ? all : null;

    /// <summary>Takes the files out of the source again that a fix has brought. Everything else there is put back when the next version comes.</summary>
    internal static void Clear(ProgramFolder program)
    {
        if (!File.Exists(Left(program))) return;
        foreach (string path in File.ReadAllLines(Left(program)).Where(p => p.Length > 0))
        {
            string at = Path.GetFullPath(Path.Combine(program.Source, path.Replace('/', Path.DirectorySeparatorChar)));
            if (Files.Inside(program.Source, at) && Files.Straight(program.Source, at) && File.Exists(at)) { Files.Loose(at); File.Delete(at); }
        }
        File.Delete(Left(program));
    }

    /// <summary>Notes down, before anything is touched, which files weren't there. So they also go after a power cut.</summary>
    internal static void Mark(ProgramFolder program, IEnumerable<string> made) => Files.Write(Left(program), string.Join('\n', made));
}

public sealed partial class Builder
{
    /// <summary>The fixes that the version which was built last has in it already, so nobody needs them anymore.</summary>
    public List<Fix> Included { get; private set; } = [];

    /// <summary>Puts the user's fixes on top of a version. Returns those that are in it now, and how its list of files is different.</summary>
    (List<Fix> In, List<string> Made, List<string> Gone) Mend(ProgramFolder program, Recipe recipe, string release, IEnumerable<Fix> fixes, Action<string> log, CancellationToken cancel)
    {
        List<Fix> on = [];
        List<string> made = [], gone = [], stuck = [];
        Included = [];
        foreach (Fix fix in fixes)
        {
            List<Touched> files = Patch.Read(Fixes.Kept(program, fix));
            List<string> fresh = [.. files.Where(f => f.To != null && f.To != f.From).Select(f => f.To!).Where(f => !File.Exists(Path.Combine(program.Source, f)))];
            Fixes.Mark(program, made.Concat(fresh));
            Fit fit = Patch.Apply(program.Source, files, out List<string> odd, out List<string> brought);
            if (fit == Fit.Yes)
            {
                on.Add(fix);
                made.AddRange(brought);
                gone.AddRange(files.Where(f => f.From != null && f.To != f.From).Select(f => f.From!));
                log($"{fix.Called} is in: {fix.Title}");
            }
            else if (fit == Fit.Already || Fixes.Included(recipe.Source, fix, release, cancel)) { Included.Add(fix); log($"{fix.Called} is a part of {Versions.Pretty(release)} now: {fix.Title}"); }
            else { stuck.Add(fix.Id); log($"{fix.Called} doesn't fit {Versions.Pretty(release)}, because of {string.Join(", ", odd.Take(5))}"); }
        }
        Fixes.Mark(program, made);
        if (stuck.Count > 0) throw new Unanswered(new() { Release = release, Fixes = stuck }, Lang.Fixes.DontFit(Versions.Pretty(release), stuck.Count));
        return (on, made, gone);
    }
}

public sealed partial class Library
{
    /// <summary>A program that's built from a project which can be asked about its pull requests.</summary>
    public static bool Fixable(Entry entry) => !entry.Choices.Makers && !Address.Archive(entry.Recipe.Source) && SourceCheck.Asks(entry.Recipe.Source);

    /// <summary>Puts a change that the user has looked at on top of this program, from the next build on. The same one again takes the place of how it was.</summary>
    public Entry Mend(Entry entry, Offered offered)
    {
        entry = Now(entry);
        if (entry.Choices.Makers) throw new Problem(Lang.Fixes.NotTheirs);
        if (!Fixable(entry)) throw new Problem(Lang.Fixes.NoSite);
        if (offered.Opaque) throw new Problem(Lang.Fixes.Opaque);
        Fixes.Keep(entry.Folder, offered);
        entry = Change(entry, c => c with { Fixes = [.. c.Fixes.Where(f => f.Id != offered.Fix.Id), offered.Fix], Failed = null });
        if (!Busy) Fixes.Tidy(entry.Folder, entry.Choices.Fixes); // The build that's running may still need one.
        return entry;
    }

    /// <summary>Leaves a fix out from the next build on.</summary>
    public Entry Unmend(Entry entry, string id)
    {
        entry = Now(entry);
        if (!entry.Choices.Fixes.Exists(f => f.Id == id)) throw new Problem(Lang.Fixes.None(id));
        entry = Change(entry, c => c with { Fixes = [.. c.Fixes.Where(f => f.Id != id)], Failed = null });
        if (!Busy) Fixes.Tidy(entry.Folder, entry.Choices.Fixes);
        return entry;
    }

    /// <summary>True if the version in use was built with other fixes than the user wants now.</summary>
    public static bool Unmended(Entry entry) => entry.Installed is { File: null } built && !entry.Choices.Makers && Fixes.Print(built.Fixes) != Fixes.Print(entry.Choices.Fixes);
}
