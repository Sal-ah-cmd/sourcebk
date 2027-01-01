namespace SourceBK;

/// <summary>The one folder everything lives in.</summary>
public sealed class Home
{
    public string Root { get; }
    public string Programs => Path.Combine(Root, "programs");
    public string Tools => Path.Combine(Root, "tools");
    public string Plugins => Path.Combine(Root, "plugins");       // Those the user has added. SourceBK's own are next to the program.
    public string Themes => Path.Combine(Root, "themes");
    public string Commands => Path.Combine(Root, "commands");     // Stand-ins for command line tools, where every terminal finds them.
    public string Settings => Path.Combine(Root, "settings.json");
    public string Later => Path.Combine(Root, "later");             // There while an update in the background waits for a better moment.
    public string Watching => Path.Combine(Root, "watching.json"); // Projects that the user only wants to hear about.
    public string History => Path.Combine(Root, "history.jsonl");     // What SourceBK did, one line for each.
    public string Projects => Path.Combine(Root, "projects.json"); // Which folders the user is making something in.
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

    public ProgramFolder Program(string id) => ProgramFolder.At(Path.Combine(Programs, id));
}

/// <summary>
/// Everything about one program. Deleting this folder removes it completely. What's large in it can be on another drive. Then
/// a note in here says where, and what the user picked stays with the library, also while that drive isn't there.
/// </summary>
public sealed record ProgramFolder(string Root)
{
    const string Note = "elsewhere.txt";

    /// <summary>Where the large part is, if that's another drive.</summary>
    public string? Far { get; init; }

    public static ProgramFolder At(string root) => new(root) { Far = Path.Combine(root, Note) is var note && File.Exists(note) && File.ReadAllText(note).Trim() is var far && Moving.Ours(far) ? far : null };

    /// <summary>Notes down where the large part is from now on. Without a folder, it's all in here again.</summary>
    internal ProgramFolder Point(string? far)
    {
        if (far == null) File.Delete(Path.Combine(Root, Note)); else Files.Write(Path.Combine(Root, Note), far);
        return this with { Far = far };
    }

    /// <summary>The drive with the large part isn't there right now, or that part is gone.</summary>
    public bool Away => Far != null && !Directory.Exists(Far);

    /// <summary>Where the program itself is, with everything that takes up space.</summary>
    public string Large => Far ?? Root;

    public long Size() => Files.Size(Root) + (Far == null ? 0 : Files.Size(Far));

    public string Id => Path.GetFileName(Root);
    public string Recipe => Path.Combine(Root, "recipe.json");    // How to build it.
    public string Choices => Path.Combine(Root, "choices.json");  // What the user picked.
    public string Question => Path.Combine(Root, "question.json"); // Something that waits for the user's answer.
    public string Kept => Path.Combine(Root, "kept.json");        // Of a program that was removed: what the user picked, in case it comes back.
    public string Before => Path.Combine(Root, "before.json");    // How it was built before the user pointed it to another address.
    public string Left => Path.Combine(Root, "left.txt");         // Where it was before it was moved, as long as that isn't deleted.
    public string Times => Path.Combine(Root, "times.json");      // How long its last builds took, part by part.
    public string Log => Path.Combine(Root, "log.txt");
    public string Stopped => Path.Combine(Root, "stopped.json"); // Where the last build stopped, if it did.
    public string App => Path.Combine(Large, "app");               // The version in use.
    public string Previous => Path.Combine(Large, "previous");
    public string Replaced => Path.Combine(Large, "replaced");    // The version in use, for the moment in which the same one takes its place.
    public string Fresh => Path.Combine(Large, "new");            // Built and checked, waiting for the program to close.
    public string Given => Path.Combine(Large, "given");          // Our own copy of a zip, and which files came with the source.
    public string Git => Path.Combine(Given, "git");              // What git knows about the source. Never in "work".
    public string Own => Path.Combine(Root, "own");               // What the user made of it, such as another icon.
    public string Backups => Path.Combine(Root, "backups");       // Snapshots of the user's own settings, taken before updates.
    public string Locked => Path.Combine(Root, "locked");         // What it takes for the user's folders if it's locked in, with its settings. They're the user's.
    public string Work => Path.Combine(Large, "work");            // All a build may write to.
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
