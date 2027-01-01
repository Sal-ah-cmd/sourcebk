using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;

namespace SourceBK;

// These use "set" rather than "init" on purpose: the JSON reader would replace the defaults of "init" properties with null.

/// <summary>A file that says in which way it's written. An older SourceBK leaves a newer one's files alone.</summary>
public interface IFormatted
{
    int Format { get; }
}

/// <summary>How to build one thing. A plain text file; the engine knows no program by name.</summary>
public sealed partial record Recipe
{
    public const int Format = 1;

    [JsonPropertyName("recipe")] public int Version { get; set; } = Format;
    public string Name { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Kind { get; set; } = "app";
    public string Source { get; set; } = "";

    /// <summary>Set if SourceBK worked these steps out by itself, to the kind of project it took it for. It does so again for each version.</summary>
    public string? Type { get; set; }

    /// <summary>What of the project itself is in these steps: names of files, of its own scripts and the like. Everything else in them is SourceBK's.</summary>
    public Dictionary<string, string>? Found { get; set; }

    /// <summary>The plugin that it's from, if that isn't one of SourceBK's own. Then nobody here has tested it.</summary>
    public string? Plugin { get; set; }
    [JsonIgnore] public bool Tested => Type == null && Plugin == null;
    public string? Versions { get; set; }
    public string License { get; set; } = "";
    [JsonConverter(typeof(OneOrMany))] public List<string> Category { get; set; } = [];
    public List<string> Tags { get; set; } = [];
    public List<string> Opens { get; set; } = [];
    public Dictionary<string, string> Read { get; set; } = [];
    public Dictionary<string, Option> Options { get; set; } = [];
    public Dictionary<string, BuildEntry> Builds { get; set; } = [];

    /// <summary>The folder name: letters, digits and dashes only.</summary>
    [JsonIgnore] public string Id => Dashes().Replace(Name.ToLowerInvariant(), "-").Trim('-');

    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex Dashes();
    [GeneratedRegex(@"^https://[A-Za-z0-9.-]+(:\d+)?/[^\s""'\\]+$")] private static partial Regex Link();
    [GeneratedRegex(@"^[a-z][a-z0-9_-]{0,30}$")] private static partial Regex Key();

    /// <summary>
    /// Reads and checks a recipe. Only one of the library's own ("own") may build from a place on this PC. In a recipe from
    /// somewhere else that would let a stranger choose which of the user's folders to read.
    /// </summary>
    public static Recipe Parse(string text, bool own = false)
    {
        Recipe recipe = Json.Read(text, Json.Default.Recipe);
        if (recipe.Version > Format) throw new Problem(Lang.Recipe.Newer);
        if (recipe.Id.Length is 0 or > 60 || recipe.Name.Length > 80 || recipe.Name.Any(char.IsControl)) throw new Problem(Lang.Recipe.NoName);
        if (!Link().IsMatch(recipe.Source) && !(own && Address.Local(recipe.Source) && Uri.IsWellFormedUriString(recipe.Source, UriKind.Absolute))) throw new Problem(Lang.Recipe.NoSource);
        if (recipe.Builds.Count == 0 && recipe.Type != Makers.Only) throw new Problem(Lang.Recipe.NoSteps);
        foreach (string key in recipe.Read.Keys.Concat(recipe.Options.Keys))
            if (!Key().IsMatch(key) || Reserved.Contains(key)) throw new Problem(Lang.Recipe.BadKey(key));
        foreach (string extension in recipe.Opens)
            if (!Regex.IsMatch(extension, @"^\.[A-Za-z0-9_-]{1,20}$")) throw new Problem(Lang.Recipe.BadType(extension));
        foreach ((string system, BuildEntry build) in recipe.Builds)
        {
            if (build.Steps.Count == 0 && (!Kinds.Used(recipe.Kind) || recipe.Kind == Kinds.Files)) throw new Problem(Lang.Recipe.NoStepsFor(system));
            if (build.OwnSettings is { Fine: false }) throw new Problem(Lang.Recipe.BadSettings);
            foreach (string path in recipe.Read.Values.Append(build.Start ?? "").Concat(build.Keep.Select(SourceBK.Keep.Parse).SelectMany(k => new[] { k.From, k.To })).Concat(build.Write?.Keys.Select(k => k.Replace("instead: ", "")) ?? []).Concat(build.Get.Concat(build.Steps).Append(build.Scripts ?? "").Select(s => s.Folder)))
                if (Path.IsPathRooted(path) || path.Split('/', '\\').Contains("..")) throw new Problem(Lang.Recipe.PathOutside(path));
            foreach (string site in build.Sites ?? []) if (!Site(site)) throw new Problem(Lang.Recipe.BadSite(site));
            foreach (Download file in build.Files.Values)
                if (!file.From.StartsWith("https://", StringComparison.Ordinal) || file.Sums?.StartsWith("https://", StringComparison.Ordinal) == false) throw new Problem(Lang.Recipe.NotSafe);
        }
        return recipe;
    }

    /// <summary>True for the name of one site, "example.com". No address, no pattern.</summary>
    public static bool Site(string name) => name.Length < 254 && Sites().IsMatch(name);
    [GeneratedRegex(@"^([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z][a-z0-9-]*[a-z0-9]$")] private static partial Regex Sites();

    static readonly HashSet<string> Reserved = ["out", "build", "files", "sample", "source", "jobs", "version", "temp", "strict"];

    [GeneratedRegex(@"\d+(\.\d+)*")] private static partial Regex Numbers();
    internal static string Blur(string text) => Numbers().Replace(text, "#");

    /// <summary>
    /// A fingerprint of what a project makes SourceBK do. Two versions with the same one are built alike: a number may be
    /// another, such as the version of a tool, but no other file, script or address.
    /// </summary>
    public string Shape(string system)
    {
        IEnumerable<string> parts = Found?.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}={f.Value}") ?? (For(system) is { } build ? Commands(build).Concat(Places(build)) : []);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', parts.Select(Blur).Prepend(Type ?? "")))))[..16];
    }

    static IEnumerable<string> Commands(BuildEntry build) => build.Get.Concat(build.Steps).Select(s => s.Run);
    static IEnumerable<string> Places(BuildEntry build) => build.Files.Values.Select(f => f.From).Concat(build.Sites ?? []);

    /// <summary>What a newer recipe does that this one didn't, and the other way around. Numbers don't count here either.</summary>
    public (List<string> New, List<string> Gone) Changes(Recipe newer, string system)
    {
        static List<string> Only(IEnumerable<string> these, IEnumerable<string> those) => those.Select(Blur).ToHashSet() is var known ? [.. these.Where(t => !known.Contains(Blur(t)))] : [];
        if (For(system) is not { } before || newer.For(system) is not { } after) return ([], []);
        List<string> was = [.. Places(before), .. Commands(before)], now = [.. Places(after), .. Commands(after)];
        return (Only(now, was), Only(was, now));
    }

    /// <summary>The build for this computer: made for its system, and makeable on it.</summary>
    public BuildEntry? For(string system)
    {
        string here = system.Split('-')[0];
        return new[] { system, "any" }.Select(s => Builds.GetValueOrDefault(s)).FirstOrDefault(b => b != null && (b.On.Count == 0 || b.On.Contains(here)));
    }
}

public sealed record BuildEntry
{
    [JsonConverter(typeof(OneOrMany))] public List<string> On { get; set; } = [];
    public Dictionary<string, string> Tools { get; set; } = [];
    public Dictionary<string, Download> Files { get; set; } = [];
    public Dictionary<string, string> Set { get; set; } = [];   // Environment variables for the steps.
    public Dictionary<string, string>? Write { get; set; }      // Small files the project should have but doesn't. "instead: name" also takes the place of one it has.
    public List<Step> Get { get; set; } = [];                    // Only downloads. Internet on.
    public List<string>? Sites { get; set; }                     // What those may reach besides the places that its tools get packages from.
    public Step? Scripts { get; set; }                           // Runs the scripts that the parts themselves bring. Internet on. Only once the user has agreed to exactly this.
    public List<Step> Steps { get; set; } = [];                  // Builds. Internet off, unless a step says "online:".
    public List<string> Keep { get; set; } = [];
    public string? Start { get; set; }                           // Without it, the program is looked for after building.
    public string? Pack { get; set; }                            // Project types only: where the project's own script puts the program.
    public Check? Check { get; set; }
    public Takes? Takes { get; set; }                            // How long it takes and how much room, to say it before the first build.
    [JsonPropertyName("goes to")] public string? GoesTo { get; set; }
    [JsonPropertyName("own settings")] public OwnSettings? OwnSettings { get; set; } // How the program can be told to keep its settings elsewhere.

    /// <summary>True if any of it has internet.</summary>
    [JsonIgnore] public bool Online => Get.Count > 0 || Scripts != null || Steps.Any(s => s.Online);
}

/// <summary>
/// One command. Never given to a shell: it's split into words here, then started directly. "try: ..." is a step that may
/// fail, "or: ..." only runs if the one before it did, "online: ..." has internet even if it isn't one that downloads, and
/// "in folder: ..." runs in a folder of the project.
/// </summary>
[JsonConverter(typeof(StepConverter))]
public sealed partial record Step(string Run)
{
    [GeneratedRegex(@"^(?:(try:\s+)|(or:\s+))?(online:\s+)?(?:in\s+(?:""([^""]+)""|(\S+)):\s+)?(.*)$", RegexOptions.Singleline)] private static partial Regex Parts();

    public bool MayFail => Parts().Match(Run).Groups[1].Success;
    public bool Otherwise => Parts().Match(Run).Groups[2].Success;
    public bool Online => Parts().Match(Run).Groups[3].Success; // Of the ones that build. Those that download always are.
    public string Folder => Parts().Match(Run) is var m && m.Groups[4].Success ? m.Groups[4].Value : m.Groups[5].Value;
    public string Command => Parts().Match(Run).Groups[6].Value;
    public override string ToString() => Run;
    public static implicit operator Step(string run) => new(run);
}

public sealed record Option
{
    public string Label { get; set; } = "";
    public bool Default { get; set; }
    public string On { get; set; } = "";
    public string Off { get; set; } = "";
}

/// <summary>A finished file the build needs. The key in "sha256" is the version it belongs to, or "any".</summary>
public sealed record Download
{
    public string From { get; set; } = "";
    public Dictionary<string, string> Sha256 { get; set; } = [];
    public string? Sums { get; set; } // For steps that were worked out: the list of fingerprints its makers publish. A recipe names them itself.
}

public sealed record Check
{
    public string Run { get; set; } = "";
    public string? Makes { get; set; }
}

/// <summary>What the user picked for one program. Anything missing uses the shared setting.</summary>
public sealed record Choices : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string? Version { get; set; }         // Set when a version was picked on purpose. It then stays.
    public List<string> HeldBy { get; set; } = []; // The user's projects that need exactly the version in use. It then stays, too.
    public bool Held { get; set; }               // It only stays because of them.
    public bool Betas { get; set; }
    public bool? Code { get; set; }              // The newest code instead of releases.
    public string? Branch { get; set; }          // Of this branch, not of the main one. Only together with Code.
    public bool Makers { get; set; }             // The finished program that its makers publish, not one that's built here.
    public string? Like { get; set; }            // Which of their files, by its name without the version. Unset, SourceBK picks one.
    public bool? Auto { get; set; }
    public int? WaitDays { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
    public string? Failed { get; set; }          // A release that didn't build isn't tried again by itself.
    public string? Trust { get; set; }           // A release that goes in although it closed right after it was started for a try.
    public string? Skip { get; set; }            // A release that the user went back from. It isn't offered again, the next one is.
    public bool Passed { get; set; }             // The user never had that one, and didn't want it.
    public string? Calm { get; set; }            // A release that the user wants to keep although it keeps closing.
    public int Closes { get; set; }              // How often the version in use has closed by itself lately, if that's new.
    public List<DateTimeOffset> Closed { get; set; } = []; // When SourceBK saw that itself.
    public DateTimeOffset? Since { get; set; }   // When the version in use went in.
    public DateTimeOffset? Gone { get; set; }    // The project isn't where it was anymore, and this is when that was noticed.
    public string? Approved { get; set; }        // Fingerprint of the recipe the user has seen.
    public List<string> Shapes { get; set; } = []; // Of steps that SourceBK worked out: every way of building it the user has seen.
    public string? Origin { get; set; }          // The project and its owner, as its site knows them. If that changes, the user is asked.
    public string? Keeper { get; set; }          // The owner's name back then.
    public List<Fix> Fixes { get; set; } = [];   // Changes that aren't in the project yet, and go on top of every version.
    public string? Scripts { get; set; }         // The step with its parts' own scripts that the user has agreed to.
    public OwnSteps? Steps { get; set; }         // How the user wants it built. Unset, it's the way that SourceBK or its recipe says.
    public List<string> Sites { get; set; } = []; // What its builds may download from besides the known places, because the user said so.
    public List<string> Access { get; set; } = []; // What a browser extension may do besides what it could before, because the user said so.
    public List<string>? Places { get; set; }    // The folders of other programs that an add-on is put into. Unset, wherever its program is found.
    public string? Kind { get; set; }            // What the user says it is, one of Kinds.
    public string? Install { get; set; }         // One of Installs. Unset, it's installed like any program.
    public string? CopyOf { get; set; }          // The name of the program that this is another version of, side by side.
    public OwnSettings? Own { get; set; }        // Its settings are kept next to it, and this is how it's told. Unset, they're in the user's profile.
    public bool TakeSettings { get; set; }       // The first version begins with a copy of the settings there are.
    public bool NoSettings { get; set; }         // Only for a program that's tried: it had none before.
    public string? Packed { get; set; }          // The last zip that was made of it.
    public List<string>? Category { get; set; }  // What the user says it's for. Unset, it's what the project says.
    public List<string>? Tags { get; set; }      // And the user's own words for it.
    public string? Bring { get; set; }           // Saved settings from another PC. They go in with the first version.
    public string? Icon { get; set; }            // The user's own icon, by its fingerprint.
    public bool? IconInside { get; set; }        // Also in the program file itself. Unset is yes.
    public string? Arguments { get; set; }       // What it's started with.
    public string? StartIn { get; set; }         // The folder it's started in. Unset, it's the user's documents.
    public int? Port { get; set; }               // Where its pages are in the browser, if it's made of pages. What's saved there belongs to that place.
    public bool Alone { get; set; }              // And they don't get to the internet.
    public Locked? Locked { get; set; }          // It only gets to its own files and these folders. Unset, to everything the user gets to.
    public bool? Desktop { get; set; }           // A shortcut on the desktop.
    public bool? Menu { get; set; }              // And one in the Start menu. Unset is yes.
    public List<string> NotOpens { get; set; } = []; // Kinds of files it could open, but shouldn't.
    public List<string> Not { get; set; } = []; // Single things of it that the user doesn't want on this PC, such as "command fd".
    public string? SettingsAt { get; set; }      // The folder with its own settings, if SourceBK didn't find the right one.
    public bool NoBackups { get; set; }          // Its settings aren't saved before updates.
    public string? Settled { get; set; }         // After going back a version: the backup up to which the user wants to keep the settings as they are.
    public DateTimeOffset? Opened { get; set; }  // When it was last opened from SourceBK.
    public List<Hole> Holes { get; set; } = [];  // Known security problems of the version in use.
    public List<string> Odd { get; set; } = [];  // Files that weren't as they were installed when SourceBK last looked.
    public DateTimeOffset? Looked { get; set; }  // And when that was.
    public Dictionary<string, string> Fine { get; set; } = []; // Such files that the user knows about, and what they were then.
    public DateTimeOffset? Checked { get; set; }
    public string? Latest { get; set; }
    public Dictionary<string, DateTimeOffset> Seen { get; set; } = []; // When each new release was first noticed.
    public Dictionary<string, string> Ids { get; set; } = [];          // What each release pointed to back then. It has to stay that way.
    public Dictionary<string, string> Prints { get; set; } = [];       // The same for the makers' downloads.
}

/// <summary>Something SourceBK doesn't do without asking. It stays with the program until the user has answered.</summary>
public sealed record Question : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Release { get; set; } = "";
    public string? Moved { get; set; }     // The release was changed after it came out. This is what it points to now.
    public string? Origin { get; set; }    // The project belongs to someone else now, or it's another one under the same name.
    public string? Keeper { get; set; }    // Who that is.
    public string? Was { get; set; }       // Who it was before.
    public Recipe? Steps { get; set; }     // It's built in a way the user hasn't seen.
    public string? Scripts { get; set; }   // Its parts bring scripts of their own that weren't run, or not in this version.
    public string? Trial { get; set; }     // It was built, but closes right after it starts, with this code. The one in use doesn't.
    public List<string>? Fixes { get; set; } // These fixes don't fit this version, and it doesn't have them either.
    public List<string>? Edits { get; set; } // The user's changes to these files don't fit this version.
    public List<string>? Sites { get; set; } // It wanted to download something from here, and packages don't come from there.
    public List<string>? Access { get; set; } // A browser extension that wants to be allowed more than the version before. In the words of Manifest.

    /// <summary>Those parts by name, "sound-box@2.1.1".</summary>
    [JsonIgnore] public string Parts => Scripts == null ? "" : string.Join(", ", Scripts.Split(' ').Where(w => w.LastIndexOf('@') > 0)) is { Length: > 0 } names ? names : Scripts;
}

/// <summary>What goes with a program when it's removed. The program itself always does, with its shortcuts and file types.</summary>
public sealed record Parting
{
    public bool Build { get; init; } = true;     // Source and build files.
    public bool Choices { get; init; } = true;   // What the user picked for it, and their icon.
    public bool Saved { get; init; } = true;     // The backups of its settings.
    public bool Settings { get; init; }          // Its settings themselves, in the user's own folders.
    public bool Own { get; init; }               // Files the user has put into its folder.
}

/// <summary>What the user had picked for a program that was removed.</summary>
public sealed record Kept : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public DateTimeOffset Date { get; set; }
    public Choices Choices { get; set; } = new();
}

/// <summary>How a program was built before the user pointed it to another address.</summary>
public sealed record Before : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public Recipe Recipe { get; set; } = new();
    public Choices Choices { get; set; } = new();
}

/// <summary>What was built, and from what.</summary>
public record Head : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Commit { get; set; } = "";
    public string? Source { get; set; }          // Where that came from. Unset for builds of SourceBK before 0.11.0, and then it's the program's one address.
    public string System { get; set; } = "";
    public string Recipe { get; set; } = "";
    public string Sandbox { get; set; } = "";
    public string? Start { get; set; }
    public string? Kind { get; set; }            // What it turned out to be, if that's not a program with windows.
    public string? File { get; set; }            // The makers' download that this is. Then nothing of it was built here.
    public bool? Proven { get; set; }            // Of such a download: whether it's the file that its makers or their site say it is. False if nobody says.
    public DateTimeOffset Date { get; set; }
    public int Seconds { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
    public string? Edits { get; set; }           // Which of the user's own changes to the code are in it, as a fingerprint of them all.
    public List<Fix>? Fixes { get; set; }        // What's in it on top of that version.
    public Dictionary<string, string> Tools { get; set; } = [];
    public string? For { get; set; }             // Of an add-on: which program it's for, one of Host, and the folder that it belongs into.
    public List<string>? Refused { get; set; }   // The sites that it wanted to download from while it was built, and wasn't let to.
    public bool? Scanned { get; set; }           // Windows Defender looked through it and found nothing.
    public bool? Tried { get; set; }             // It did a small job before it went in. Only with a recipe that has one.
    public string? Trial { get; set; }           // It was started once before it went in, and this is how that went. One of those in Trial.
    public List<string> Added { get; set; } = []; // Files that SourceBK put next to it, so that it can be carried around.
}

/// <summary>The same, with every file that belongs to it. That can be thousands, so a list of programs goes without them.</summary>
public sealed record Built : Head
{
    public SortedDictionary<string, string> Files { get; set; } = [];

    /// <summary>The files were left out. They're still needed to tell what belongs to the build from what's the user's.</summary>
    [JsonIgnore] public bool Brief { get; }

    [JsonConstructor] public Built() { }
    public Built(Head head) : base(head) => Brief = true;
}

/// <summary>How the user wants to see a category. Their place in the list is the order the library shows them in.</summary>
public sealed record CategoryLook
{
    public string Name { get; set; } = "";
    public string? Color { get; set; }           // One of Categories.Colors.
    public bool Hidden { get; set; }
}

public sealed record Settings : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public int CheckHours { get; set; } = 6;     // Zero is never by itself.
    public int WaitDays { get; set; } = 3;
    public bool Auto { get; set; } = true;
    public string Processor { get; set; } = "balanced";
    public bool WaitForFullScreen { get; set; } = true;
    public string BuildWhen { get; set; } = Moment.Any; // When updates are built in the background: one of Moment's words.
    public int NightFrom { get; set; } = 22;     // What counts as the night, in hours.
    public int NightTo { get; set; } = 7;
    public bool WaitForHotspot { get; set; } = true; // Nothing big is downloaded over a metered connection.
    public bool Notify { get; set; } = true;
    public bool KeepBuildFiles { get; set; } = true;
    public string Theme { get; set; } = "system";
    public bool DesktopShortcuts { get; set; }
    public bool OfferPrevious { get; set; } = true;
    public bool CheckFiles { get; set; } = true; // Whether a program's files are what was installed, before it's opened and once a day.
    public bool KnownProblems { get; set; } = true; // Whether versions are compared with the public list of known security problems.
    public bool? Library { get; set; }           // The sidebar and its pages. Unset, it's as it was installed: Light goes without.
    public string Group { get; set; } = "category";
    public string Sort { get; set; } = "name";
    public string View { get; set; } = "list";
    public List<CategoryLook> Categories { get; set; } = []; // Empty until the user changes something about them.
    public List<Collection> Collections { get; set; } = []; // The user's own groups, in their order.
    public Dictionary<string, string> Drives { get; set; } = []; // The ones that Windows can't lock and the user allows anyway: their ids, and what they were called.
    [JsonPropertyName("players")] public Dictionary<string, string> OpenWith { get; set; } = []; // What opens a kind of file: ".jar" and a program, or "library:" and its place there.
    public Dictionary<string, string> Plugins { get; set; } = []; // Those that aren't in use: their names, and "off" or "removed".
    public int SpaceLimit { get; set; }          // In GB. Zero is none.
    public string? Ran { get; set; }             // The version of SourceBK that ran last.
    public string? KeyFile { get; set; }         // Only for whoever makes the releases: where the key is. Never what's in it.
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Recipe))]
[JsonSerializable(typeof(ProjectType))]
[JsonSerializable(typeof(Dictionary<string, Reading>))]
[JsonSerializable(typeof(Choices))]
[JsonSerializable(typeof(Saved))]
[JsonSerializable(typeof(Kept))]
[JsonSerializable(typeof(Happened))]
[JsonSerializable(typeof(WatchList))]
[JsonSerializable(typeof(Before))]
[JsonSerializable(typeof(Times))]
[JsonSerializable(typeof(Taken))]
[JsonSerializable(typeof(Question))]
[JsonSerializable(typeof(Stop))]
[JsonSerializable(typeof(Put))]
[JsonSerializable(typeof(Changed))]
[JsonSerializable(typeof(Swapped))]
[JsonSerializable(typeof(List<Holes.Told>))]
[JsonSerializable(typeof(Head))]
[JsonSerializable(typeof(Built))]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Needs))]
[JsonSerializable(typeof(Dictionary<string, Need>))]
[JsonSerializable(typeof(MakingList))]
[JsonSerializable(typeof(Theme))]
[JsonSerializable(typeof(PluginFile))]
[JsonSerializable(typeof(Release))]
[JsonSerializable(typeof(Dictionary<string, Tool>))]
[JsonSerializable(typeof(SortedDictionary<string, string>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(Dictionary<string, List<string>>))]
public sealed partial class Json : JsonSerializerContext
{
    /// <summary>
    /// One number for all files. It only goes up if an older SourceBK would get something wrong with what a newer one writes,
    /// and then for all of them. One more thing in a file is no reason: older ones read over that.
    /// </summary>
    public const int Newest = 1;

    static Json? plain;
    static Json Plain => plain ??= new(new JsonSerializerOptions(Default.GeneratedSerializerOptions!) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public static T Read<T>(string text, JsonTypeInfo<T> type)
    {
        try
        {
            T value = JsonSerializer.Deserialize(text, type) ?? throw new Problem(Lang.Recipe.EmptyFile);
            return value is IFormatted { Format: > Newest } ? throw new TooNew() : value;
        }
        catch (JsonException ex) { throw FromNewer(text) ? new TooNew() : new Problem(Lang.Recipe.Mistake((ex.LineNumber ?? 0) + 1)); }
    }

    /// <summary>Looks only at the number, also in a file that this SourceBK can't make sense of otherwise.</summary>
    public static bool FromNewer(string text)
    {
        try
        {
            using JsonDocument all = JsonDocument.Parse(text, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return all.RootElement.ValueKind == JsonValueKind.Object && (all.RootElement.TryGetProperty("format", out JsonElement number) || all.RootElement.TryGetProperty("recipe", out number)) && number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out int format) && format > Newest;
        }
        catch (JsonException) { return false; }
    }

    public static string Text<T>(T value) => JsonSerializer.Serialize(value, (JsonTypeInfo<T>)Plain.GetTypeInfo(typeof(T))!);
}

sealed class OneOrMany : JsonConverter<List<string>>
{
    public override List<string> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return [reader.GetString()!];
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException();
        List<string> all = [];
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            all.Add(reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException());
        return all;
    }

    public override void Write(Utf8JsonWriter writer, List<string> value, JsonSerializerOptions options)
    {
        if (value.Count == 1) writer.WriteStringValue(value[0]);
        else
        {
            writer.WriteStartArray();
            foreach (string item in value) writer.WriteStringValue(item);
            writer.WriteEndArray();
        }
    }
}

/// <summary>A step is one line, or a list of parts that make up one line.</summary>
sealed class StepConverter : JsonConverter<Step>
{
    public override Step Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String) return new(reader.GetString()!);
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException();
        List<string> parts = [];
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            parts.Add(reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException());
        return new(string.Join(' ', parts));
    }

    public override void Write(Utf8JsonWriter writer, Step value, JsonSerializerOptions options) => writer.WriteStringValue(value.Run);
}
