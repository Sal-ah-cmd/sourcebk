namespace SourceBK;

public sealed partial class Builder
{
    /// <summary>
    /// Downloads the source of a program that's built later, while another one is being built. That one has the sandbox and its
    /// drives to itself, so this only gets the folder ready and never starts anything of the project.
    /// </summary>
    internal void Ahead(ProgramFolder program, Recipe recipe, string release, Choices choices, Action<Progress> say, CancellationToken cancel)
    {
        Room(program);
        place.Ready(program);
        SourceOf(recipe).Fetch(recipe.Source, release, choices.Ids.GetValueOrDefault(release), program.Source, program.Given, say, _ => { }, cancel);
    }
}

public sealed partial class Library
{
    string Front => Path.Combine(Home.Root, "ahead");

    /// <summary>The program whose source is being downloaded ahead right now, by any SourceBK. Nothing else may touch its files.</summary>
    string? Coming
    {
        get
        {
            try
            {
                if (!File.Exists(Front)) return null;
                // After a power cut it's still there, and nobody holds it. While someone does, Windows doesn't let it be deleted.
                if (OperatingSystem.IsWindows()) try { File.Delete(Front); return null; } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                using StreamReader reader = new(new FileStream(Front, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                return reader.ReadToEnd();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; } // Just gone.
        }
    }

    /// <summary>
    /// Gets what the next build has to download, while another one is still running. The build itself then finds it there. Returns
    /// the version, or null if there was nothing to get ahead. Whatever is odd about it comes up in the build, not here.
    /// </summary>
    public string? Ahead(Entry entry, string? release, Action<Progress> say, CancellationToken cancel)
    {
        FileStream mine;
        _ = Coming; // Clears away what a power cut left.
        try { mine = new(Front, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 1, FileOptions.DeleteOnClose); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; } // Another SourceBK does it.
        using (mine)
        {
            mine.Write(global::System.Text.Encoding.UTF8.GetBytes(entry.Id));
            mine.Flush();
            entry = Now(entry);
            if (entry.Folder.Away) return null;
            if (string.IsNullOrEmpty(release))
            {
                (entry, List<string> releases) = Look(entry, cancel);
                release = entry.Choices.Version ?? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0];
            }
            if (Here(entry, release) != null || entry.Previous?.Version == release && Ours(entry, entry.Previous)) return release; // It needs no download.
            if (!Address.Local(entry.Recipe.Source)) entry = Kept(entry, release, _ => { }, cancel); // Nothing is downloaded from someone who took the project over.
            if (entry.Choices.Makers)
            {
                (MakersRelease from, MakersFile file) = Offered(entry, release, _ => { }, cancel);
                Makers.Ahead(entry.Folder, from, file, say, cancel);
            }
            else if (!Address.Local(entry.Recipe.Source)) builder.Ahead(entry.Folder, entry.Recipe, release, entry.Choices, say, cancel);
            return release;
        }
    }
}
