namespace SourceBK;

public sealed partial class Library
{
    /// <summary>
    /// Has a program come from another address from now on, such as a copy of the project that goes on where the first one
    /// stopped. Its name, icon, shortcuts, settings and everything else that the user picked stay. What was known about the
    /// old project says nothing about the new one, so that starts over. The version in use stays until a new one is built.
    /// </summary>
    public Entry Point(Entry entry, Recipe recipe, Origin? origin)
    {
        using FileStream only = OnlyOne();
        entry = Now(entry);
        ProgramFolder f = entry.Folder;
        Recipe was = entry.Recipe;
        if (was.Source == recipe.Source) throw new Problem(Lang.Pointing.Same);
        if (f.Away) throw new Problem(Lang.Moving.Away(was.Name, f.Far!));
        if (recipe.For(System) == null) throw new Problem(Lang.Recipe.NotHere(recipe.Name));
        foreach (string folder in new[] { f.App, f.Previous }) From(folder, was.Source);
        Empty(f);
        recipe = recipe with
        {
            Name = was.Name, Kind = was.Kind, Opens = recipe.Opens.Count > 0 ? recipe.Opens : was.Opens,
            Category = recipe.Category.Count > 0 ? recipe.Category : was.Category, Tags = recipe.Tags.Count > 0 ? recipe.Tags : was.Tags,
        };
        // If nothing was built from this one, the way back still leads to the one before it.
        if (Pointed(entry) == null || FromHere(entry, entry.Installed)) Files.Write(f.Before, Json.Text(new Before { Recipe = was, Choices = entry.Choices }));
        if (PointedFrom(entry) == recipe.Source) File.Delete(f.Before); // The user found the way back alone.
        Files.Write(f.Recipe, Json.Text(recipe));
        return Change(entry, c => About(c, new()
        {
            Origin = origin?.Id, Keeper = origin?.Keeper, Approved = Builder.Print(recipe), Shapes = [recipe.Shape(System)],
            Steps = recipe.Shape(System) == was.Shape(System) ? entry.Choices.Steps : null,
        }) with { Options = c.Options.Where(o => recipe.Options.ContainsKey(o.Key)).ToDictionary() });
    }

    /// <summary>The address that a program had before, or null if it never had another.</summary>
    public static string? PointedFrom(Entry entry) => Pointed(entry)?.Recipe.Source;

    static Before? Pointed(Entry entry)
    {
        try { return File.Exists(entry.Folder.Before) ? Json.Read(File.ReadAllText(entry.Folder.Before), Json.Default.Before) : null; }
        catch (Problem) { return null; }
    }

    /// <summary>
    /// Takes a program back to the address it had before. If the last version from there is still here, it goes in at once.
    /// This can be taken back the same way.
    /// Returns the version to build otherwise, or null if there's nothing to build.
    /// </summary>
    public (Entry Entry, string? Release) PointBack(Entry entry)
    {
        entry = Now(entry);
        Before before = Pointed(entry) ?? throw new Problem(Lang.Pointing.Never(entry.Recipe.Name));
        ProgramFolder f = entry.Folder;
        if (f.Away) throw new Problem(Lang.Moving.Away(entry.Recipe.Name, f.Far!));
        using (OnlyOne())
        {
            foreach (string folder in new[] { f.App, f.Previous }) From(folder, entry.Recipe.Source);
            Empty(f);
            if (FromHere(entry, entry.Installed)) Files.Write(f.Before, Json.Text(new Before { Recipe = entry.Recipe, Choices = entry.Choices })); else File.Delete(f.Before);
            Files.Write(f.Recipe, Json.Text(before.Recipe with { Name = entry.Recipe.Name }));
            entry = Change(entry, c => About(c, before.Choices) with { Options = new(before.Choices.Options) });
            entry = Now(entry);
            if (entry.Installed == null || Ours(entry, entry.Installed)) return (entry, null);
            if (entry.Previous is { } last && Ours(entry, last))
            {
                Keep.DropOwn(f.Previous, last);
                Files.Retry(() => Directory.Move(f.Previous, f.Fresh));
                PutIn(entry, null);
                return (Now(entry), null);
            }
        }
        return (entry, entry.Choices.Version ?? entry.Choices.Latest ?? "");
    }

    /// <summary>These choices with everything in them that's about the project itself taken from others.</summary>
    static Choices About(Choices c, Choices from) => c with
    {
        Version = from.Version, Code = from.Code, Branch = from.Branch, Failed = null, Skip = from.Skip, Passed = from.Passed, Trust = from.Trust, Calm = from.Calm, Gone = null, Approved = from.Approved, Shapes = from.Shapes,
        Origin = from.Origin, Keeper = from.Keeper, Fixes = from.Fixes, Scripts = from.Scripts, Sites = from.Sites, Checked = from.Checked, Latest = from.Latest, Seen = from.Seen, Ids = from.Ids, Makers = from.Makers, Like = from.Like, Prints = from.Prints, Steps = from.Steps,
    };

    /// <summary>Takes away what was made of the project so far, apart from the versions that are in use.</summary>
    static void Empty(ProgramFolder f)
    {
        foreach (string folder in new[] { f.Fresh, f.Work }) Files.Delete(folder);
        File.Delete(f.Question);
        File.Delete(f.Stopped);
        if (Directory.Exists(f.Given)) foreach (string note in new[] { "last.txt", "parts.txt" }) File.Delete(Path.Combine(f.Given, note));
    }

    /// <summary>Writes down where a build came from, if that isn't said yet.</summary>
    static void From(string folder, string source)
    {
        if (ProgramFolder.BuiltIn(folder) is not { Source: null } built) return;
        built.Source = source;
        Files.Write(Path.Combine(folder, ProgramFolder.Record), Json.Text(built));
    }
}
