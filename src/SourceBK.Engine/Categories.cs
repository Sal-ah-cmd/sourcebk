using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>What programs are for. Many projects say it in a file of their own, in the words that Linux and macOS use for it.</summary>
public static partial class Categories
{
    /// <summary>The ones SourceBK knows. The user can add any others.</summary>
    public static IReadOnlyList<string> Known => Lang.Shelf.Categories;

    /// <summary>The one for games, which SourceBK treats a little differently than other programs.</summary>
    public static string Games => Known[5];

    /// <summary>What a category can be marked with. In the middle between light and dark, so they show on both.</summary>
    public static readonly IReadOnlyList<(string Name, string Value)> Colors =
        [("red", "#D9534A"), ("orange", "#D9822B"), ("yellow", "#B8960C"), ("green", "#3E9B5F"), ("teal", "#2A9D9D"), ("blue", "#4A7BD9"), ("purple", "#8B62D1"), ("pink", "#CC5C9B")];

    public static CategoryLook? Look(IReadOnlyList<CategoryLook> looks, string name) => looks.FirstOrDefault(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    public static bool Hidden(IReadOnlyList<CategoryLook> looks, string name) => Look(looks, name)?.Hidden == true;

    /// <summary>The place of a category in the user's order. Those that aren't in it come after all others, by name.</summary>
    public static int Place(IReadOnlyList<CategoryLook> looks, string name)
    {
        for (int i = 0; i < looks.Count; i++) if (looks[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
        return int.MaxValue;
    }

    /// <summary>Files that say it, wherever they are in a project.</summary>
    internal static readonly string[] Files = ["**/*.desktop", "**/*.desktop.in", "**/*.desktop.in.in", "**/*.metainfo.xml", "**/*.metainfo.xml.in", "**/*.metainfo.xml.in.in", "**/*.appdata.xml", "**/*.appdata.xml.in", "**/*.appdata.xml.in.in"];

    [GeneratedRegex(@"^\s*Categories\s*=\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant, 2000)] private static partial Regex Desktop();
    [GeneratedRegex(@"<category>\s*([A-Za-z0-9-]{1,60})\s*</category>", RegexOptions.CultureInvariant, 2000)] private static partial Regex Store();
    [GeneratedRegex(@"""category""\s*:\s*""(?:public\.app-category\.)?([A-Za-z0-9;-]{1,120})""", RegexOptions.CultureInvariant, 2000)] private static partial Regex Package();

    // By what says more: a program for 3D is also one for graphics, and what draws games' pictures isn't a game.
    static readonly (int Name, string[] Says)[] Words =
    [
        (1, ["3DGraphics", "Engineering"]), (0, ["Graphics", "2DGraphics", "VectorGraphics", "RasterGraphics", "Photography", "Publishing", "graphics-design", "photography"]),
        (2, ["Video", "AudioVideoEditing", "video"]), (3, ["Audio", "Music", "Midi", "Mixer", "Sequencer", "Tuner", "music"]), (5, ["Game", "games"]),
        (6, ["Development", "IDE", "Debugger", "GUIDesigner", "developer-tools"]), (7, ["Network", "WebBrowser", "Email", "Chat", "InstantMessaging", "FileTransfer", "social-networking", "news"]),
        (8, ["Office", "WordProcessor", "Spreadsheet", "Presentation", "Calendar", "productivity", "business", "finance"]), (9, ["Education", "education", "reference"]), (10, ["Science", "Math", "Astronomy", "Chemistry", "Physics", "DataVisualization", "medical", "weather"]),
        (12, ["System", "Settings", "Monitor", "Emulator"]), (11, ["Utility", "Archiving", "Calculator", "Clock", "TextEditor", "FileManager", "utilities"]), (2, ["AudioVideo", "entertainment"]),
    ];

    /// <summary>At most two, the one that fits best first. None if the project doesn't say.</summary>
    public static List<string> Of(Project project)
    {
        List<string> said = [];
        foreach (string file in Files.SelectMany(project.Find).Where(f => !Finder.IsSide(Path.GetFileName(f))).Take(6))
            try
            {
                string text = project.Read(file);
                said.AddRange(Desktop().Matches(text).SelectMany(m => m.Groups[1].Value.Split(';')));
                said.AddRange(Store().Matches(text).Select(m => m.Groups[1].Value));
                if (said.Count > 0) break;
            }
            catch (RegexMatchTimeoutException) { }
        if (said.Count == 0)
            foreach (string file in project.Find("package.json").Take(1))
                try { said.AddRange(Package().Matches(project.Read(file)).SelectMany(m => m.Groups[1].Value.Split(';'))); }
                catch (RegexMatchTimeoutException) { }
        HashSet<string> all = [.. said.Select(s => s.Trim())];
        // "Audio" and "AudioVideo" both stand for sound. Only what's left without a finer word is taken by the wide one.
        List<int> fit = [.. Words.Where(w => w.Says.Any(all.Contains)).Select(w => w.Name)];
        if (all.Contains("AudioVideo") && fit.Contains(3) && !all.Contains("Video")) fit.Remove(2);
        if (all.Contains("Emulator")) fit.Remove(5); // It plays games, but it isn't one.
        return [.. fit.Distinct().Take(2).Select(i => Known[i])];
    }

    /// <summary>A name the way it's kept: without odd spaces, and one of the known ones if it only differs in capitals. Null if it's no name.</summary>
    public static string? Tidy(string? text, IEnumerable<string> known)
    {
        string name = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is 0 or > 40 || name.Any(c => char.IsControl(c) || c is ',' or '|')) return null;
        return known.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name;
    }
}

public sealed partial class Library
{
    /// <summary>Every category there is: the known ones, and those that the user has added.</summary>
    public List<string> AllCategories()
    {
        List<CategoryLook> looks = Settings.Categories;
        // The order that sorts is stable: without one of the user's, it's SourceBK's own.
        return [.. SourceBK.Categories.Known.Concat(Programs().SelectMany(p => p.Category)).Concat(looks.Select(l => l.Name)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => SourceBK.Categories.Place(looks, c))];
    }

    /// <summary>Changes how a category is shown. All of them are written down then, so that their order stays as it was on the screen.</summary>
    public void Show(string name, Func<CategoryLook, CategoryLook> change)
    {
        List<CategoryLook> looks = Looks();
        int at = SourceBK.Categories.Place(looks, name);
        if (at < looks.Count) looks[at] = change(looks[at]);
        Settings = Settings with { Categories = looks };
    }

    /// <summary>Moves a category up or down by one.</summary>
    public void Shift(string name, bool up)
    {
        List<CategoryLook> looks = Looks();
        int at = SourceBK.Categories.Place(looks, name), to = up ? at - 1 : at + 1;
        if (at >= looks.Count || to < 0 || to >= looks.Count) return;
        (looks[at], looks[to]) = (looks[to], looks[at]);
        Settings = Settings with { Categories = looks };
    }

    /// <summary>Shows them all again, in the usual order and without colors.</summary>
    public void ResetCategories() => Settings = Settings with { Categories = [] };

    List<CategoryLook> Looks() => Settings.Categories is var looks ? [.. AllCategories().Select(c => SourceBK.Categories.Look(looks, c) ?? new() { Name = c })] : [];

    public List<string> AllTags() => [.. Programs().SelectMany(p => p.Tags).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Says what a program is for. Null goes back to what the project says.</summary>
    public Entry Sort(Entry entry, IEnumerable<string>? category) => Change(entry, c => c with { Category = Names(category, AllCategories(), entry.Recipe.Category) });
    public Entry Tag(Entry entry, IEnumerable<string>? tags) => Change(entry, c => c with { Tags = Names(tags, AllTags(), entry.Recipe.Tags) });

    /// <summary>What's the same as what the project says is left to it. Then it follows if that changes one day.</summary>
    static List<string>? Names(IEnumerable<string>? names, List<string> known, List<string> usual)
    {
        if (names == null) return null;
        List<string> all = [.. names.Select(n => SourceBK.Categories.Tidy(n, known)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(12)];
        return all.SequenceEqual(usual) ? null : all;
    }

    /// <summary>Gives a category or a tag another name, for every program that has it. If there's one of that name already, the two become one.</summary>
    public int Rename(string from, string to, bool tag)
    {
        string name = SourceBK.Categories.Tidy(to, tag ? AllTags().Where(t => t != from) : AllCategories().Where(c => c != from)) ?? throw new Problem(Lang.Shelf.BadName);
        List<Entry> all = [.. Programs().Where(p => (tag ? p.Tags : p.Category).Contains(from, StringComparer.OrdinalIgnoreCase))];
        foreach (Entry entry in all)
        {
            List<string> now = [.. (tag ? entry.Tags : entry.Category).Select(n => n.Equals(from, StringComparison.OrdinalIgnoreCase) ? name : n)];
            _ = tag ? Tag(entry, now) : Sort(entry, now);
        }
        // Its color and place go along, unless there's one of that name with its own.
        List<CategoryLook> looks = Settings.Categories;
        if (!tag && SourceBK.Categories.Look(looks, from) is { } look)
            Settings = Settings with { Categories = [.. looks.Exists(l => l != look && l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ? looks.Where(l => l != look) : looks.Select(l => l == look ? l with { Name = name } : l)] };
        return all.Count;
    }
}
