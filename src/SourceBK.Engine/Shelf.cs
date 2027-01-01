namespace SourceBK;

/// <summary>How a program is doing, the most urgent first.</summary>
public enum Status { NeedsYou, DidntBuild, Building, InLine, NewerOut, Ready, NotBuilt, Pinned, UpToDate }

/// <summary>A program on the library page.</summary>
public sealed record Shelved(Entry Entry, Status Status, long Bytes = 0)
{
    public string Kind => Entry.Kind;
}

/// <summary>What the library page should show. Null shows everything.</summary>
public sealed record Filter(string Search = "", string? Kind = null, string? Category = null, string? Tag = null, Status? Status = null, Collection? Collection = null)
{
    public bool Any => this != new Filter();
}

/// <summary>Finds, groups and sorts the programs of a library. Only thinking, no window.</summary>
public static class Shelf
{
    public static Status Of(Entry entry, bool building = false, bool inLine = false, bool failed = false) =>
        building ? Status.Building : inLine ? Status.InLine : entry.Question != null || Library.Shaky(entry) || entry.Folder.Away || entry.Installed != null && (entry.Choices.Odd.Count > 0 || Library.Risks(entry).Count > 0) ? Status.NeedsYou
        : failed || entry.Choices.Failed is { } broken && (entry.Installed == null || broken == Library.Newer(entry)) ? Status.DidntBuild
        : entry.Waiting != null ? Status.Ready : entry.Installed == null ? Status.NotBuilt
        : entry.Choices.Version != null ? Status.Pinned : Library.Newer(entry) != null ? Status.NewerOut : Status.UpToDate;

    /// <summary>What there is to choose from, with how many programs have it. What no program has isn't offered.</summary>
    public static List<(string Name, int Count)> Kinds(IEnumerable<Shelved> all) => Count(all.Select(s => s.Kind));
    public static List<(string Name, int Count)> Categories(IEnumerable<Shelved> all, IReadOnlyList<CategoryLook>? looks = null) =>
        [.. Count(all.SelectMany(s => s.Entry.Category.Distinct())).Where(c => !SourceBK.Categories.Hidden(looks ?? [], c.Item1)).OrderBy(c => SourceBK.Categories.Place(looks ?? [], c.Item1))];
    public static List<(string Name, int Count)> Tags(IEnumerable<Shelved> all) => Count(all.SelectMany(s => s.Entry.Tags.Distinct()));
    public static List<Status> States(IEnumerable<Shelved> all) => [.. all.Select(s => s.Status).Distinct().Order()];

    static List<(string, int)> Count(IEnumerable<string> names) => [.. names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase).Select(g => (g.Key, g.Count()))];

    /// <summary>The programs that fit, in groups. With only one group there's no title, because it wouldn't say anything.</summary>
    public static List<(string Title, List<Shelved> Programs)> Arrange(IEnumerable<Shelved> all, Filter filter, string group, string sort, IReadOnlyList<CategoryLook>? looks = null)
    {
        looks ??= [];
        List<Shelved> fit = [.. all.Where(s => Fits(s, filter))];
        IOrderedEnumerable<Shelved> order = sort switch
        {
            "opened" => fit.OrderByDescending(s => s.Entry.Choices.Opened ?? DateTimeOffset.MinValue),
            "size" => fit.OrderByDescending(s => s.Bytes),
            _ => fit.OrderBy(s => 0),
        };
        List<Shelved> sorted = [.. order.ThenBy(s => s.Entry.Recipe.Name, StringComparer.OrdinalIgnoreCase)];
        IEnumerable<IGrouping<string, Shelved>> groups = group switch
        {
            "category" => sorted.GroupBy(s => s.Entry.Category.FirstOrDefault(c => !SourceBK.Categories.Hidden(looks, c)) ?? "", StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key.Length == 0).ThenBy(g => SourceBK.Categories.Place(looks, g.Key)).ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
            "kind" => sorted.GroupBy(s => Lang.Shelf.Kinds(s.Kind)).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
            "status" => sorted.GroupBy(s => s.Status).OrderBy(g => g.Key).SelectMany(g => g.GroupBy(_ => Lang.Shelf.State(g.Key))),
            _ => sorted.GroupBy(_ => ""),
        };
        List<(string, List<Shelved>)> result = [.. groups.Select(g => (g.Key.Length == 0 ? Lang.Shelf.Else : g.Key, g.ToList()))];
        return result is [var only] ? [("", only.Item2)] : result;
    }

    static bool Fits(Shelved one, Filter filter)
    {
        Recipe recipe = one.Entry.Recipe;
        bool Is(string? wanted, IEnumerable<string> has) => wanted == null || has.Contains(wanted, StringComparer.OrdinalIgnoreCase);
        if (!Is(filter.Kind, [one.Kind]) || !Is(filter.Category, one.Entry.Category) || !Is(filter.Tag, one.Entry.Tags) || filter.Status is { } status && status != one.Status || filter.Collection is { } own && !Library.In(own, one.Entry, DateTimeOffset.UtcNow)) return false;
        // Every word has to be somewhere: in the name, in what it's for, or in the kind of file it opens.
        string about = string.Join('\n', [recipe.Name, recipe.Summary, Lang.Shelf.Kind(one.Kind), .. one.Entry.Category, .. one.Entry.Tags, .. recipe.Opens]);
        return filter.Search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => about.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
