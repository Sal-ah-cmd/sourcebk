namespace SourceBK;

/// <summary>The one folder everything lives in.</summary>
public sealed class Home
{
    public string Root { get; }
    public string Programs => Path.Combine(Root, "programs");
    public string Tools => Path.Combine(Root, "tools");
    public string Themes => Path.Combine(Root, "themes");
    public string Settings => Path.Combine(Root, "settings.json");
    public string Downloaded => Path.Combine(Root, "downloaded"); // The last zip that was looked at, so that building it doesn't download it twice.

    /// <summary>Without a folder, it's the one the user chose. Throws if that isn't there anymore.</summary>
    public Home(string? root = null)
    {
        Root = Path.GetFullPath(root ?? Environment.GetEnvironmentVariable("SOURCEBK_HOME") ?? Place.Chosen(Place.Usual));
        Directory.CreateDirectory(Root);
    }

    /// <summary>A folder that came with SourceBK. The command is installed one level below the window and shares them.</summary>
    public static string Shipped(string name)
    {
        string here = Path.Combine(AppContext.BaseDirectory, name), above = Path.Combine(AppContext.BaseDirectory, "..", name);
        return Directory.Exists(here) || !Directory.Exists(above) ? here : Path.GetFullPath(above);
    }

    /// <summary>The window's program file, also when it's the command that asks.</summary>
    public static string Window => Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Shipped("types")))!, "SourceBK.exe");

    public ProgramFolder Program(string id) => new(Path.Combine(Programs, id));
}

/// <summary>Everything about one program. Deleting this folder removes it completely.</summary>
public sealed record ProgramFolder(string Root)
{
    public string Id => Path.GetFileName(Root);
    public string Recipe => Path.Combine(Root, "recipe.json");    // How to build it.
    public string Choices => Path.Combine(Root, "choices.json");  // What the user picked.
    public string Question => Path.Combine(Root, "question.json"); // Something that waits for the user's answer.
    public string Kept => Path.Combine(Root, "kept.json");        // Of a program that was removed: what the user picked, in case it comes back.
    public string Log => Path.Combine(Root, "log.txt");
    public string App => Path.Combine(Root, "app");               // The version in use.
    public string Previous => Path.Combine(Root, "previous");
    public string Replaced => Path.Combine(Root, "replaced");     // The version in use, for the moment in which the same one takes its place.
    public string Fresh => Path.Combine(Root, "new");             // Built and checked, waiting for the program to close.
    public string Given => Path.Combine(Root, "given");           // Our own copy of a zip, and which files came with the source.
    public string Git => Path.Combine(Given, "git");              // What git knows about the source. Never in "work".
    public string Own => Path.Combine(Root, "own");               // What the user made of it, such as another icon.
    public string Backups => Path.Combine(Root, "backups");       // Snapshots of the user's own settings, taken before updates.
    public string Work => Path.Combine(Root, "work");             // All a build may write to.
    public string Source => Path.Combine(Work, "source");
    public string Build => Path.Combine(Work, "build");
    public string Out => Path.Combine(Work, "out");
    public string Downloads => Path.Combine(Work, "files");
    public string Sample => Path.Combine(Work, "sample");
    public string Temp => Path.Combine(Work, "temp");

    /// <summary>Lives inside the build it describes, so the two always move together.</summary>
    public const string Record = ".sourcebk.json";

    public static Built? BuiltIn(string folder, bool brief = false)
    {
        string file = Path.Combine(folder, Record);
        if (!File.Exists(file)) return null;
        try { return brief ? new(Json.Read(File.ReadAllText(file), Json.Default.Head)) : Json.Read(File.ReadAllText(file), Json.Default.Built); }
        catch (Problem) { return null; } // Half-written: treat the build as unfinished.
    }
}
