using System.IO.Compression;

namespace SourceBK;

/// <summary>A library in one file, for another PC. The programs themselves aren't in it. The other PC builds them again.</summary>
public sealed record Taken : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public DateTimeOffset Date { get; set; }
    public List<TakenProgram> Programs { get; set; } = [];

    /// <summary>What was set for SourceBK itself.</summary>
    public Settings? Settings { get; set; }
}

/// <summary>One program in it: how it's built, and what the user picked.</summary>
public sealed record TakenProgram
{
    public Recipe Recipe { get; set; } = new();
    public Choices Choices { get; set; } = new();
    public string? Version { get; set; }  // The one that was in use.
    public string? Icon { get; set; }     // The user's icon, as a file in "icons".
    public string? Settings { get; set; } // The program's own settings, as a file in "settings".
}

/// <summary>What came out of bringing a library in.</summary>
public sealed record Brought(List<Entry> Added, List<string> Problems);

/// <summary>
/// Writes and reads such files. Anyone could have made one, so reading takes nothing in it for granted. Whatever would be a
/// permission, such as scripts that may run or drives that builds may reach, is never in there and never taken from there.
/// </summary>
public static class Taking
{
    public const string Extension = ".sourcebk";
    const string Note = "library.json", Icons = "icons/", Saves = "settings/", Looks = "themes/";
    const long NoteMost = 32L << 20, IconMost = 4L << 20, SettingsMost = 120L << 20;

    /// <summary>Why a program can't come along, or null if it can.</summary>
    public static string? Stays(Entry entry) =>
        Address.Local(entry.Recipe.Source) ? Lang.Taking.FromHere(Address.Place(entry.Recipe.Source)) : entry.Choices.Install == Installs.Try ? Lang.Taking.OnlyToTry : null;

    /// <summary>
    /// Saves the library into one file. With "settings", every program's own settings are in it, too. Returns how many
    /// programs that were.
    /// </summary>
    public static int Save(Library library, string file, bool settings, Action<Progress> say, CancellationToken cancel)
    {
        string fresh = $"{file}.{Guid.NewGuid():N}.part";
        List<Entry> all = [.. library.Programs().Where(p => Stays(p) == null)];
        Taken taken = new() { Date = DateTimeOffset.UtcNow, Settings = Plain(library.Settings) };
        try
        {
            using (ZipArchive zip = ZipFile.Open(fresh, ZipArchiveMode.Create))
            {
                for (int i = 0; i < all.Count; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    Entry entry = all[i];
                    say(new(Lang.Taking.Saving(entry.Recipe.Name), "", i * 100 / all.Count));
                    TakenProgram one = new() { Recipe = entry.Recipe, Choices = Plain(entry.Choices), Version = entry.Installed?.Version };
                    if (Own.Icon(entry) is { } icon) { one.Icon = $"{entry.Id}.ico"; zip.CreateEntryFromFile(icon, Icons + one.Icon); }
                    if (settings && Backups.Export(library.Find(entry.Id)!, fresh + ".settings"))
                    {
                        one.Settings = $"{entry.Id}.zip";
                        zip.CreateEntryFromFile(fresh + ".settings", Saves + one.Settings, CompressionLevel.NoCompression);
                    }
                    taken.Programs.Add(one);
                }
                if (Directory.Exists(library.Home.Themes)) foreach (string theme in Directory.GetFiles(library.Home.Themes, "*.json").Take(100)) zip.CreateEntryFromFile(theme, Looks + Path.GetFileName(theme));
                using StreamWriter note = new(zip.CreateEntry(Note).Open());
                note.Write(Json.Text(taken));
            }
            File.Move(fresh, file, true);
            return all.Count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new Problem(Lang.Taking.CouldntSave(ex.Message)); }
        finally { foreach (string left in new[] { fresh, fresh + ".settings" }) if (File.Exists(left)) File.Delete(left); }
    }

    /// <summary>
    /// Reads what's in such a file, without changing anything. Programs that can't be built here are left out, and what's
    /// wrong with them is said.
    /// </summary>
    public static (Taken Taken, List<string> Left) Read(string file, string system)
    {
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(file);
            if (zip.GetEntry(Note) is not { } note) throw new Problem(Lang.Taking.NotOne);
            Taken taken = Json.Read(Text(note), Json.Default.Taken);
            List<string> left = [];
            List<TakenProgram> good = [];
            foreach (TakenProgram one in taken.Programs.Take(1000))
            {
                try
                {
                    Recipe recipe = Recipe.Parse(Json.Text(one.Recipe)); // As one from a stranger: it can't name a folder on this PC.
                    if (recipe.For(system) == null && !one.Choices.Makers) throw new Problem(Lang.Recipe.NotHere(recipe.Name));
                    if (good.Exists(g => g.Recipe.Id == recipe.Id)) continue;
                    good.Add(new() { Recipe = recipe, Choices = Plain(one.Choices), Version = one.Version, Icon = There(zip, Icons, one.Icon, IconMost), Settings = There(zip, Saves, one.Settings, SettingsMost) });
                }
                catch (Problem ex) { left.Add($"{(one.Recipe.Name.Length is > 0 and < 80 ? one.Recipe.Name : "?")}: {ex.Message}"); }
            }
            return (new() { Date = taken.Date, Programs = good, Settings = taken.Settings == null ? null : Plain(taken.Settings) }, left);
        }
        catch (TooNew) { throw new Problem(Lang.Taking.Newer); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { throw new Problem(Lang.Taking.CouldntRead(ex.Message)); }
    }

    static string? There(ZipArchive zip, string folder, string? name, long most) => name != null && zip.GetEntry(folder + name) is { } entry && entry.Length <= most ? name : null;

    static string Text(ZipArchiveEntry entry)
    {
        if (entry.Length > NoteMost) throw new Problem(Lang.Taking.NotOne);
        return System.Text.Encoding.UTF8.GetString(Bytes(entry, NoteMost));
    }

    /// <summary>Never more than that, whatever the file says about itself.</summary>
    static byte[] Bytes(ZipArchiveEntry entry, long most)
    {
        using Stream stream = entry.Open();
        using MemoryStream all = new();
        byte[] room = new byte[1 << 16];
        while (stream.Read(room) is > 0 and int got)
        {
            all.Write(room, 0, got);
            if (all.Length > most) throw new Problem(Lang.Taking.NotOne);
        }
        return all.ToArray();
    }

    /// <summary>Adds programs from such a file. None of them is built yet.</summary>
    public static Brought Bring(Library library, string file, Taken taken, IReadOnlyCollection<string> wanted, bool settings, bool own)
    {
        List<Entry> added = [];
        List<string> problems = [];
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(file);
            foreach (TakenProgram one in taken.Programs.Where(p => wanted.Contains(p.Recipe.Id) && library.Find(p.Recipe.Id, true) == null))
                try
                {
                    // One that comes with SourceBK is newer than what the file has, if anything.
                    Recipe recipe = one.Recipe.Type == null && RecipeBook.Known.For(one.Recipe.Source) is { } known && known.For(library.System) != null ? known with { Name = one.Recipe.Name } : one.Recipe;
                    Choices c = one.Choices;
                    Entry entry = library.Add(recipe);
                    entry = library.Change(entry, now => c with { Approved = now.Approved, Shapes = now.Shapes, Own = c.Install == Installs.Portable || c.CopyOf != null ? Apart.Way(recipe, library.System) : null });
                    if (one.Icon != null && zip.GetEntry(Icons + one.Icon) is { } picture)
                        try { string name = Own.Add(entry.Folder, Bytes(picture, IconMost)); entry = library.Change(entry, now => now with { Icon = name }); }
                        catch (Exception ex) when (ex is Problem or IOException or InvalidDataException) { problems.Add($"{recipe.Name}: {Lang.Taking.BadIcon}"); }
                    if (settings && one.Settings != null && zip.GetEntry(Saves + one.Settings) is { } saved)
                        try { if (Backups.Import(entry, Bytes(saved, SettingsMost)) is { } name) entry = library.Change(entry, now => now with { Bring = name }); else problems.Add($"{recipe.Name}: {Lang.Taking.OwnPlace}"); }
                        catch (Exception ex) when (ex is Problem or IOException or InvalidDataException) { problems.Add($"{recipe.Name}: {Lang.Taking.BadSettings}"); }
                    added.Add(entry);
                }
                catch (Problem ex) { problems.Add($"{one.Recipe.Name}: {ex.Message}"); }
            if (own)
            {
                Directory.CreateDirectory(library.Home.Themes);
                foreach (ZipArchiveEntry look in zip.Entries.Where(e => e.FullName.StartsWith(Looks, StringComparison.Ordinal) && e.FullName == Looks + e.Name && e.Name.EndsWith(".json", StringComparison.Ordinal) && e.Length < 1 << 20).Take(100))
                    try
                    {
                        Theme theme = Json.Read(System.Text.Encoding.UTF8.GetString(Bytes(look, 1 << 20)), Json.Default.Theme);
                        string at = Path.Combine(library.Home.Themes, string.Concat(Path.GetFileNameWithoutExtension(look.Name).Split(Path.GetInvalidFileNameChars())) + ".json");
                        if (!File.Exists(at)) Files.Write(at, Json.Text(theme));
                    }
                    catch (Problem) { }
                if (taken.Settings is { } s)
                    library.Settings = library.Settings with
                    {
                        CheckHours = Math.Clamp(s.CheckHours, 0, 168), WaitDays = Math.Clamp(s.WaitDays, 0, 30), Auto = s.Auto, Processor = s.Processor, BuildWhen = s.BuildWhen is Moment.Night or Moment.Idle ? s.BuildWhen : Moment.Any, NightFrom = Math.Clamp(s.NightFrom, 0, 23), NightTo = Math.Clamp(s.NightTo, 0, 23), WaitForHotspot = s.WaitForHotspot, WaitForFullScreen = s.WaitForFullScreen, Notify = s.Notify, OfferPrevious = s.OfferPrevious, CheckFiles = s.CheckFiles || library.Settings.CheckFiles,
                        KeepBuildFiles = s.KeepBuildFiles, Theme = s.Theme, DesktopShortcuts = s.DesktopShortcuts, Group = s.Group, Sort = s.Sort, View = s.View,
                        Collections = [.. library.Settings.Collections, .. s.Collections.Where(c => Categories.Tidy(c.Name, []) == c.Name && library.Collection(c.Name) == null && c.Programs.Count <= 1000).Take(Library.MostCollections - library.Settings.Collections.Count).Select(c => c with { Programs = [.. c.Programs.Where(p => p == new Recipe { Name = p }.Id)] })],
                        Categories = [.. s.Categories.Where(c => Categories.Tidy(c.Name, []) == c.Name).Take(100).Select(c => c with { Color = Categories.Colors.Any(o => o.Name == c.Color) ? c.Color : null })],
                    };
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { throw new Problem(Lang.Taking.CouldntRead(ex.Message)); }
        return new(added, problems);
    }

    /// <summary>
    /// What means the same on any PC. Not what only this one can know, such as folders and dates, and nothing that lets
    /// something happen: which steps the user has seen, scripts that may run, versions that go in although something's odd.
    /// The project's owner and what its releases were do come along, because those only make SourceBK ask more.
    /// </summary>
    static Choices Plain(Choices c) => new()
    {
        Version = c.Held ? null : c.Version, Betas = c.Betas, Code = c.Code, Branch = c.Branch, Auto = c.Auto, WaitDays = c.WaitDays, Options = new(c.Options), Origin = c.Origin, Keeper = c.Keeper, Ids = new(c.Ids), Makers = c.Makers, Like = c.Like is { Length: < 200 } ? c.Like : null, Prints = new(c.Prints), Skip = c.Skip, Passed = c.Passed,
        Kind = c.Kind != null && Kinds.All.Contains(c.Kind) ? c.Kind : null, Install = c.Install is Installs.Portable or Installs.Zip ? c.Install : null, CopyOf = c.CopyOf, IconInside = c.IconInside, Arguments = c.Arguments is { Length: < 1000 } said && !said.Any(char.IsControl) ? said : null,
        Locked = c.Locked == null ? null : new() { Internet = c.Locked.Internet }, // Its folders are those of the other PC.
        Desktop = c.Desktop, Menu = c.Menu, Alone = c.Alone, NotOpens = [.. c.NotOpens], Not = [.. c.Not], NoBackups = c.NoBackups, Category = c.Category, Tags = c.Tags, Access = [.. c.Access], Steps = c.Steps == null ? null : c.Steps with { Before = null }, // Nobody has seen what was before on the new PC.
    };

    static Settings Plain(Settings s) => s with { Drives = [], OpenWith = [], Plugins = [], KeyFile = null, Library = null, SpaceLimit = 0 };
}

public sealed partial class Library
{
    /// <summary>Puts settings from another PC in place, once the program is here. Not if it has some on this PC already. Then they stay with the saved ones.</summary>
    Entry Bring(Entry entry, string name, Action<string>? log)
    {
        entry = Change(entry, c => c with { Bring = null });
        try
        {
            if (SourceBK.Backups.Places(entry).Count > 0) { log?.Invoke("There are settings on this PC already, so those from the other one only wait among the saved ones."); return entry; }
            int count = SourceBK.Backups.Restore(entry, name);
            if (log != null) log($"Put {count} files with settings from the other PC in place");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Problem) { if (log != null) log($"The settings from the other PC couldn't go in: {ex.Message}"); }
        return Now(entry);
    }
}
