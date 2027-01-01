namespace SourceBK;

/// <summary>A project that the user wants to hear about, without having anything of it.</summary>
public sealed record Watched
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public string? Latest { get; set; }          // The newest release, or the newest code of a project without any.
    public DateTimeOffset? Out { get; set; }     // When SourceBK first saw that one. Unset for what was there from the beginning.
    public string? Known { get; set; }           // The one that the user knows about.
    public DateTimeOffset? Checked { get; set; }
    public bool Gone { get; set; }               // There's nothing at its address anymore.
    public string? Origin { get; set; }          // The project and its owner, as its site knew them in the beginning.

    /// <summary>There's a release that the user hasn't seen yet. New code alone isn't news, or there would be some every day.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool News => Latest is { } latest && latest != Known && Versions.IsRelease(latest);
}

public sealed record WatchList : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public List<Watched> Projects { get; set; } = [];
}

public sealed partial class Library
{
    /// <summary>The projects that the user only wants to hear about, by name.</summary>
    public List<Watched> Watching
    {
        get
        {
            try { return File.Exists(Home.Watching) ? Json.Read(File.ReadAllText(Home.Watching), Json.Default.WatchList).Projects : []; }
            catch (Problem) { return []; }
        }
        private set
        {
            if (File.Exists(Home.Watching) && Json.FromNewer(File.ReadAllText(Home.Watching))) throw new TooNew();
            if (value.Count == 0) File.Delete(Home.Watching);
            else Files.Write(Home.Watching, Json.Text(new WatchList { Projects = [.. value.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)] }));
            Interlocked.Increment(ref changes);
        }
    }

    static bool Same(string a, string b) => a.TrimEnd('/').Equals(b.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Begins to watch a project. Asks it for its releases, so a link that leads nowhere is noticed. Nothing of it is downloaded.</summary>
    public Watched Hear(string link, CancellationToken cancel = default)
    {
        Recipe? known = RecipeBook.Known.For(link);
        string source = known?.Source ?? Address.Read(link) ?? throw new Problem(Lang.Watching.NoLink);
        if (Address.Local(source) || Address.Archive(source)) throw new Problem(Lang.Watching.NoVersions);
        string name = known?.Name ?? Address.Name(source);
        if (Programs().Find(p => Same(p.Recipe.Source, source)) is { } there) throw new Problem(Lang.Watching.HaveIt(there.Recipe.Name));
        if (Watching.Find(w => Same(w.Source, source)) is { } already) return already;
        Watched one = Ask(new() { Name = name, Source = source }, cancel);
        one = one with { Known = one.Latest, Out = null, Origin = SourceCheck.Ask(source, cancel)?.Id };
        Watching = [.. Watching, one];
        return one;
    }

    /// <summary>Doesn't watch a project anymore.</summary>
    public void Unhear(string source) => Watching = [.. Watching.Where(w => !Same(w.Source, source))];

    /// <summary>The user has seen what's out.</summary>
    public void Heard(string? source = null) => Watching = [.. Watching.Select(w => source == null || Same(w.Source, source) ? w with { Known = w.Latest } : w)];

    /// <summary>What's out of a project right now.</summary>
    Watched Ask(Watched one, CancellationToken cancel)
    {
        string? latest;
        Recipe recipe = RecipeBook.Known.For(one.Source) ?? new() { Name = one.Name, Source = one.Source };
        try { (List<string> releases, _) = Ask(recipe with { Versions = "" }, cancel, null, [one.Latest]); latest = Versions.Latest(releases, false) ?? releases[0]; }
        catch (Problem) when (SourceCheck.Gone(one.Source, cancel)) { return one with { Gone = true, Checked = DateTimeOffset.UtcNow }; }
        return one with { Latest = latest, Out = latest == one.Latest ? one.Out : DateTimeOffset.UtcNow, Checked = DateTimeOffset.UtcNow, Gone = false };
    }

    /// <summary>
    /// Asks every project on the list what's out, one after the other. Returns those with a release that wasn't there the last
    /// time. Each is said once. "missed" has the ones that couldn't be asked.
    /// </summary>
    public List<Watched> Listen(Action<string> log, CancellationToken cancel, List<string>? missed = null)
    {
        List<Watched> fresh = [];
        foreach (Watched one in Watching)
        {
            cancel.ThrowIfCancellationRequested();
            try
            {
                Watched now = Ask(one, cancel);
                Watching = [.. Watching.Select(w => Same(w.Source, one.Source) ? now with { Known = w.Known } : w)]; // It may have been taken off the list meanwhile.
                log(now.Gone ? $"{one.Name}, only watched: gone" : now.Latest == one.Latest ? $"{one.Name}, only watched: nothing new" : $"{one.Name}, only watched: {Versions.Pretty(now.Latest!)} is out");
                if (now.Latest != one.Latest && now.News) fresh.Add(now);
            }
            catch (Problem ex) { log($"{one.Name}, only watched: {ex.Message}"); missed?.Add($"{one.Name}: {ex.Message}"); }
        }
        return fresh;
    }

    /// <summary>What a project says about one of its releases. Null if its site can't be asked.</summary>
    public WhatsNew? News(Watched one, CancellationToken cancel = default)
    {
        if (!Makers.Asks(one.Source) || one.Latest is not { } latest) return null;
        List<ReleaseNotes> notes = !Versions.IsRelease(latest) ? [] : [.. Makers.Releases(one.Source, cancel).Where(r => r.Release == latest || one.Known is { } known && Versions.IsRelease(known) && !Versions.IsBeta(r.Release) && Versions.IsRelease(r.Release) && Versions.Compare(r.Release, known) > 0 && Versions.Compare(r.Release, latest) < 0)
            .OrderByDescending(r => r.Release, Comparer<string>.Create(Versions.Compare)).Select(r => new ReleaseNotes(r.Release, r.Date, Notes.Read(r.Notes))).Where(n => n.Lines.Count > 0)];
        return new(notes, [], false);
    }
}
