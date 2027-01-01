using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>A program that something the user is making needs, and in which version: "1.4" and its fixes, or "1.4+" and anything newer.</summary>
public sealed partial record Need
{
    public string Version { get; set; } = "";
    public string From { get; set; } = "";
    public bool? Download { get; set; } // The makers' finished one, not one that's built.
    [JsonExtensionData] public Dictionary<string, JsonElement>? More { get; set; } // What others keep in there stays.

    /// <summary>Newer ones are as good.</summary>
    [JsonIgnore] public bool Open => Version.EndsWith('+');

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,79}\+?$")] private static partial Regex Number();
    public static bool Valid(string version) => Number().IsMatch(version);

    /// <summary>True if a version is what was asked for. Code without a version goes by its commit.</summary>
    public bool Fits(string release)
    {
        string wanted = Version.TrimEnd('+');
        if (Versions.IsCode(release)) return !Open && Picking.IsHash(wanted) && Versions.Id(release).StartsWith(wanted, StringComparison.OrdinalIgnoreCase);
        if (Open) return Versions.IsRelease(release) && Versions.IsRelease(wanted) && Versions.Compare(release, wanted) >= 0;
        string pretty = Versions.Pretty(release);
        return release == wanted || pretty == wanted || pretty.StartsWith(wanted + ".", StringComparison.Ordinal) || Versions.IsRelease(release) && Versions.IsRelease(wanted) && Versions.Compare(release, wanted) == 0;
    }
}

/// <summary>The list in a project's folder, "sourcebk.json". It goes along with the project, also to someone else's PC.</summary>
public sealed record Needs
{
    public const string File = "sourcebk.json";
    public const int Newest = 1;

    [JsonPropertyName("sourcebk")] public int Version { get; set; } = Newest;
    public Dictionary<string, Need> Programs { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? More { get; set; }
}

/// <summary>The folders that the user has added, with the list that each one had when it was last there.</summary>
public sealed record MakingList : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public List<MakingNote> Projects { get; set; } = [];
}
public sealed record MakingNote { public string Folder { get; set; } = ""; public Dictionary<string, Need> Programs { get; set; } = []; }

/// <summary>Something the user is making, in a folder of theirs. "Problem" says why its list can't be read or changed right now.</summary>
public sealed record Making(string Folder, Needs Needs, string? Problem = null)
{
    public string Name => Path.GetFileName(Folder) is { Length: > 0 } name ? name : Folder;
}

public enum Having { Here, NotBuilt, Other, Missing }

/// <summary>One line of such a list, and what this library has of it.</summary>
public sealed record Needed(string Name, Need Need, Entry? Entry, Having State);

/// <summary>How a program's own files say which version they were made with. Comes with a plugin.</summary>
public sealed record MadeWith
{
    public string Name { get; set; } = "";
    public string From { get; set; } = "";
    public string File { get; set; } = "";  // "*" is any part of a name.
    public string Find { get; set; } = "";  // The version is in its first group.
}

/// <summary>A program that a project was made with, by what its files say.</summary>
public sealed record Made(string Name, string From, string Version, string File);

/// <summary>A program that isn't here yet, found and worked out. Nothing of it was added.</summary>
public sealed record Obtainable(Needed Wanted, Recipe Recipe, string Release, Entry? Beside, Origin? Origin);

/// <summary>Reads and writes the lists. Anyone could have made one, so it's checked like everything from a stranger.</summary>
public static partial class Makings
{
    const int Most = 1 << 20, Many = 100;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,59}$")] private static partial Regex Called();

    public static Needs Read(string text)
    {
        Needs all;
        try { all = JsonSerializer.Deserialize(text.TrimStart('\uFEFF'), Json.Default.Needs) ?? throw new Problem(Lang.Projects.BadList); }
        catch (JsonException ex) { throw new Problem(Lang.Projects.Mistake((ex.LineNumber ?? 0) + 1)); }
        if (all.Version > Needs.Newest) throw new Problem(Lang.Projects.Newer);
        if (all.Programs.Count > Many) throw new Problem(Lang.Projects.BadList);
        foreach ((string name, Need need) in all.Programs)
        {
            if (!Called().IsMatch(name)) throw new Problem(Lang.Projects.BadName);
            if (!Need.Valid(need.Version)) throw new Problem(Lang.Projects.BadVersion(name));
            if (need.From.Length > 400 || RecipeBook.Link(need.From) is not { } link || Address.Local(link)) throw new Problem(Lang.Projects.BadSource(name));
            need.From = link;
        }
        return all;
    }

    /// <summary>The list of a folder. An empty one if there's none yet.</summary>
    internal static Needs In(string folder)
    {
        string file = Path.Combine(folder, Needs.File);
        if (!System.IO.File.Exists(file)) return new();
        if (Files.Linked(file) || new FileInfo(file).Length > Most) throw new Problem(Lang.Projects.BadList);
        return Read(System.IO.File.ReadAllText(file));
    }

    /// <summary>
    /// Which programs made the files in a folder, as far as a plugin knows how they say so. Only looks at the top and two
    /// folders below, and only at the beginning of files.
    /// </summary>
    public static List<Made> Look(string folder)
    {
        List<MadeWith> known = [.. Plugins.On.SelectMany(p => p.About.Made)];
        if (known.Count == 0) return [];
        List<Made> found = [];
        EnumerationOptions near = new() { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };
        List<string> files = [];
        try { files = [.. new DirectoryInfo(folder).EnumerateFiles("*", near).Take(5000).Select(f => f.FullName).OrderBy(f => f.Count(c => c == Path.DirectorySeparatorChar))]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        foreach (MadeWith way in known.Where(k => !found.Exists(f => f.From == k.From)))
        {
            Regex fits = Project.Pattern(way.File);
            foreach (string file in files.Where(f => fits.IsMatch(Path.GetFileName(f))).Take(5))
                try
                {
                    using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    byte[] start = new byte[256 << 10];
                    string text = System.Text.Encoding.UTF8.GetString(start, 0, stream.ReadAtLeast(start, start.Length, false));
                    if (Regex.Match(text, way.Find, RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) is not { Success: true } m || !Need.Valid(m.Groups[1].Value)) continue;
                    found.Add(new(way.Name, way.From, m.Groups[1].Value, file));
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RegexMatchTimeoutException) { }
        }
        return found;
    }
}

public sealed partial class Library
{
    MakingList Noted()
    {
        if (!File.Exists(Home.Projects)) return new();
        try { return Json.Read(File.ReadAllText(Home.Projects), Json.Default.MakingList); }
        catch (Problem ex) when (ex is not TooNew) { return new(); }
    }

    /// <summary>
    /// Everything the user is making, each with its list as it is now. Of a folder that isn't there, such as one on a stick,
    /// it's the list from the last time. So nothing it needs is replaced meanwhile.
    /// </summary>
    public List<Making> Makings()
    {
        MakingList noted = Noted();
        List<Making> all = [];
        bool changed = false;
        foreach (MakingNote one in noted.Projects)
        {
            Needs last = new() { Programs = one.Programs };
            if (!Directory.Exists(one.Folder)) { all.Add(new(one.Folder, last, Lang.Projects.Away)); continue; }
            try
            {
                Needs now = SourceBK.Makings.In(one.Folder);
                all.Add(new(one.Folder, now));
                if (Json.Text(now.Programs) != Json.Text(one.Programs)) { one.Programs = now.Programs; changed = true; }
            }
            catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { all.Add(new(one.Folder, last, ex.Message)); }
        }
        if (changed) Files.Write(Home.Projects, Json.Text(noted));
        return [.. all.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public Making? Making(string folder) => Makings().Find(m => Files.Names.Equals(m.Folder, folder));

    /// <summary>Adds a folder of the user's. Nothing in it is changed until something is put on its list.</summary>
    public Making Begin(string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Directory.Exists(folder) || Path.GetDirectoryName(folder) == null) throw new Problem(Lang.Projects.NoFolder(folder));
        if (Files.Inside(Home.Root, folder)) throw new Problem(Lang.Projects.Ours);
        MakingList noted = Noted();
        if (!noted.Projects.Exists(p => Files.Names.Equals(p.Folder, folder)))
        {
            _ = SourceBK.Makings.In(folder); // Says what's wrong with its list before it's added.
            noted.Projects.Add(new() { Folder = folder });
            Files.Write(Home.Projects, Json.Text(noted));
        }
        Hold();
        return Making(folder)!;
    }

    /// <summary>Takes a folder out. The list stays in it.</summary>
    public void Forget(Making making)
    {
        MakingList noted = Noted();
        noted.Projects.RemoveAll(p => Files.Names.Equals(p.Folder, making.Folder));
        if (noted.Projects.Count == 0) File.Delete(Home.Projects); else Files.Write(Home.Projects, Json.Text(noted));
        Hold();
    }

    /// <summary>Puts a program on a list, changes its version there, or takes it off.</summary>
    public Making Needs(Making making, string name, Need? need)
    {
        Needs now = SourceBK.Makings.In(making.Folder); // Someone else can have changed it meanwhile.
        if (need == null) now.Programs.Remove(name);
        else
        {
            if (!Need.Valid(need.Version)) throw new Problem(Lang.Projects.BadVersion(name));
            now.Programs[name] = need with { More = need.More ?? now.Programs.GetValueOrDefault(name)?.More };
        }
        string text = Json.Text(now);
        _ = SourceBK.Makings.Read(text); // Never one that couldn't be read again.
        string file = Path.Combine(making.Folder, SourceBK.Needs.File);
        if (now.Programs.Count == 0 && now.More == null) File.Delete(file); else Files.Write(file, text + "\n");
        Hold();
        return Making(making.Folder) ?? making;
    }

    /// <summary>Ties a program of the library to it, in the version that's installed.</summary>
    public Making Tie(Making making, Entry entry, bool newer = false)
    {
        if (entry.Installed is not { } have) throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name));
        if (Address.Local(entry.Recipe.Source) || RecipeBook.Link(entry.Recipe.Source) == null) throw new Problem(Lang.Projects.OnlyHere(entry.Recipe.Name));
        string version = Versions.IsCode(have.Version) ? Versions.Id(have.Version)[..Math.Min(12, Versions.Id(have.Version).Length)] : Need.Valid(Versions.Pretty(have.Version)) ? Versions.Pretty(have.Version) : have.Version;
        string name = Needs(making).Find(n => RecipeBook.Same(n.Need.From, entry.Recipe.Source))?.Name ?? IdOf(entry.Choices.CopyOf ?? entry.Recipe.Name);
        return Needs(making, name, new() { Version = version + (newer && !Versions.IsCode(have.Version) ? "+" : ""), From = entry.Recipe.Source, Download = have.File != null ? true : null });
    }

    /// <summary>What's on a list, and what this library has of it. The version that fits comes first if there are several.</summary>
    public List<Needed> Needs(Making making, IReadOnlyList<Entry>? programs = null)
    {
        programs ??= Programs();
        return [.. making.Needs.Programs.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p =>
        {
            List<Entry> same = [.. programs.Where(e => RecipeBook.Same(e.Recipe.Source, p.Value.From))];
            if (same.Find(e => e.Installed != null && p.Value.Fits(e.Installed.Version)) is { } here) return new Needed(p.Key, p.Value, here, Having.Here);
            if (same.Find(e => e.Choices.Version is { } picked && p.Value.Fits(picked) || e.Installed == null && p.Value.Open && e.Choices.Version == null) is { } coming) return new(p.Key, p.Value, coming, Having.NotBuilt);
            return same.Find(e => e.Installed != null) is { } other ? new(p.Key, p.Value, other, Having.Other) : new(p.Key, p.Value, null, Having.Missing);
        })];
    }

    /// <summary>
    /// A version that a project needs isn't replaced by an update. So a program that fits one exactly stays as it is, and goes
    /// on getting updates once no project needs it like that anymore.
    /// </summary>
    public void Hold()
    {
        List<Making> makings = Makings();
        List<Entry> programs = Programs();
        Dictionary<string, SortedSet<string>> by = [];
        foreach (Making making in makings)
            foreach (Needed one in Needs(making, programs))
                if (one is { State: Having.Here or Having.NotBuilt, Entry: { } entry, Need.Open: false }) (by.TryGetValue(entry.Id, out SortedSet<string>? names) ? names : by[entry.Id] = new(StringComparer.OrdinalIgnoreCase)).Add(making.Name);
        foreach (Entry entry in programs)
        {
            List<string> now = by.TryGetValue(entry.Id, out SortedSet<string>? names) ? [.. names] : [];
            if (now.SequenceEqual(entry.Choices.HeldBy) && (now.Count == 0 || entry.Choices.Version != null)) continue;
            Change(entry, c => now.Count > 0 ? c with { HeldBy = now, Held = c.Held || c.Version == null, Version = c.Version ?? entry.Installed?.Version } : c with { HeldBy = [], Held = false, Version = c.Held ? null : c.Version });
        }
    }

    /// <summary>Looks for a program that a list asks for, in a version that fits, and how it's built. Adds nothing.</summary>
    public Obtainable Obtain(Needed wanted, Action<Progress> say, CancellationToken cancel)
    {
        string link = wanted.Need.From;
        Recipe known = RecipeBook.Known.For(link) is { } there && there.For(System) != null ? there : new() { Name = wanted.Name, Source = link };
        Entry? beside = Programs().Find(e => RecipeBook.Same(e.Recipe.Source, link));
        if (beside != null) known = beside.Recipe;
        Choices how = new() { Makers = wanted.Need.Download == true, Betas = true };
        string release;
        if (!wanted.Need.Open && Picking.IsHash(wanted.Need.Version) && !Versions.IsRelease(wanted.Need.Version)) release = Pick(known, wanted.Need.Version, cancel).Release;
        else
        {
            List<string> fit = [.. Versions.Buildable(Releases(known, cancel, how).Where(Versions.IsRelease), null).Where(wanted.Need.Fits)];
            release = Versions.Latest(fit, false) ?? fit.FirstOrDefault() ?? throw new Problem(Lang.Projects.NoSuch(wanted.Name, wanted.Need.Version));
        }
        Origin? origin = null;
        try { origin = SourceCheck.Ask(link, cancel) is { } about ? SourceCheck.Compare(link, about, DateTimeOffset.UtcNow, cancel) : null; }
        catch (Problem) { } // Then only the address says something about it.
        Recipe recipe = beside != null || known.Builds.Count > 0 ? known : how.Makers ? Unbuilt(link) : WorkOut(link, say, cancel, wanted: release).Recipe;
        return new(wanted, recipe, release, beside, origin);
    }

    /// <summary>Adds one that was found. It isn't built yet.</summary>
    public Entry Add(Obtainable one)
    {
        bool stays = !one.Wanted.Need.Open;
        Entry entry;
        if (one.Beside is { } beside)
        {
            if (beside.Installed == null) return Change(beside, c => c with { Version = stays ? one.Release : null, Held = stays, Failed = null });
            return Beside(beside, NameBeside(beside, Versions.Pretty(one.Release)), true, c => c with { Version = one.Release, Held = true, Makers = one.Wanted.Need.Download == true });
        }
        entry = Add(one.Recipe);
        return Change(entry, c => c with { Version = stays ? one.Release : null, Held = stays, Makers = one.Wanted.Need.Download == true, Origin = one.Origin?.Id ?? c.Origin, Keeper = one.Origin?.Keeper ?? c.Keeper, Failed = null });
    }
}
