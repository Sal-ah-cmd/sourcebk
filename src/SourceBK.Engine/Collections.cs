namespace SourceBK;

/// <summary>A group of the user's own. Either they pick its programs, or "when" says which ones are in it.</summary>
public sealed record Collection
{
    public string Name { get; set; } = "";
    public List<string> Programs { get; set; } = []; // By the names of their folders.
    public Rule? When { get; set; }
}

/// <summary>Which programs are in a collection that fills itself. All of what's said has to fit.</summary>
public sealed record Rule
{
    public string? Kind { get; set; }
    public string? Category { get; set; }
    public string? Tag { get; set; }
    public int? Unopened { get; set; } // For at least this many days.

    public bool Empty => this == new Rule();

    public bool Fits(Entry entry, DateTimeOffset now) =>
        (Kind == null || Kind == entry.Kind) && (Category == null || entry.Category.Contains(Category, StringComparer.OrdinalIgnoreCase)) && (Tag == null || entry.Tags.Contains(Tag, StringComparer.OrdinalIgnoreCase)) &&
        (Unopened is not { } days || entry.Installed is { } have && now - (entry.Choices.Opened ?? have.Date) >= TimeSpan.FromDays(days));
}

public sealed partial class Library
{
    public const int MostCollections = 100;

    static bool Called(Collection one, string name) => one.Name.Equals(name, StringComparison.OrdinalIgnoreCase);
    public Collection? Collection(string name) => Settings.Collections.Find(c => Called(c, name));

    public static bool In(Collection one, Entry entry, DateTimeOffset now) => one.When is { } rule ? !rule.Empty && rule.Fits(entry, now) : one.Programs.Contains(entry.Id);

    /// <summary>Makes a collection, or changes the one with this name. It can get another name with that.</summary>
    public Collection Collect(string? before, Collection one)
    {
        List<Collection> all = Settings.Collections;
        string name = SourceBK.Categories.Tidy(one.Name, []) ?? throw new Problem(Lang.Shelf.BadName);
        if (all.Exists(c => Called(c, name) && !(before != null && Called(c, before)))) throw new Problem(Lang.Collections.There(name));
        if (one.When is { Empty: true }) throw new Problem(Lang.Collections.NoRule);
        Collection made = one with { Name = name, Programs = one.When != null ? [] : [.. one.Programs.Distinct()] };
        int at = before == null ? -1 : all.FindIndex(c => Called(c, before));
        if (at < 0 && all.Count >= MostCollections) throw new Problem(Lang.Collections.TooMany);
        Settings = Settings with { Collections = at < 0 ? [.. all, made] : [.. all.Select((c, i) => i == at ? made : c)] };
        Interlocked.Increment(ref changes);
        return made;
    }

    /// <summary>Puts a program into a collection that the user fills, or takes it out.</summary>
    public void Collect(string name, Entry entry, bool on)
    {
        Collection one = Collection(name) ?? throw new Problem(Lang.Collections.None(name));
        if (one.When != null) throw new Problem(Lang.Collections.Itself(one.Name));
        Collect(name, one with { Programs = [.. one.Programs.Where(p => p != entry.Id), .. on ? [entry.Id] : (string[])[]] });
    }

    /// <summary>Takes a collection away. Its programs stay.</summary>
    public void Uncollect(string name)
    {
        if (Collection(name) == null) throw new Problem(Lang.Collections.None(name));
        Settings = Settings with { Collections = [.. Settings.Collections.Where(c => !Called(c, name))] };
        Interlocked.Increment(ref changes);
    }
}
