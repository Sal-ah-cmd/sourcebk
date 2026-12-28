using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;

namespace SourceBK;

// These use "set" rather than "init" on purpose: the JSON reader would replace the defaults of "init" properties with null.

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
        if (recipe.Version > Format) throw new Problem("This recipe was made for a newer SourceBK.");
        if (recipe.Id.Length is 0 or > 60 || recipe.Name.Length > 80 || recipe.Name.Any(char.IsControl)) throw new Problem("This recipe has no usable name.");
        if (!Link().IsMatch(recipe.Source) && !(own && Address.Local(recipe.Source) && Uri.IsWellFormedUriString(recipe.Source, UriKind.Absolute))) throw new Problem("This recipe's source isn't an https link.");
        if (recipe.Builds.Count == 0) throw new Problem("This recipe has no build steps.");
        foreach (string key in recipe.Read.Keys.Concat(recipe.Options.Keys))
            if (!Key().IsMatch(key) || Reserved.Contains(key)) throw new Problem($"\"{key}\" can't be used as a name in a recipe.");
        foreach (string extension in recipe.Opens)
            if (!Regex.IsMatch(extension, @"^\.[A-Za-z0-9_-]{1,20}$")) throw new Problem($"\"{extension}\" isn't a file type.");
        foreach ((string system, BuildEntry build) in recipe.Builds)
        {
            if (build.Steps.Count == 0) throw new Problem($"This recipe has no build steps for {system}.");
            foreach (string path in recipe.Read.Values.Concat(build.Keep.Select(SourceBK.Keep.Parse).SelectMany(k => new[] { k.From, k.To })).Concat(build.Write?.Keys.Select(k => k.Replace("instead: ", "")) ?? []).Concat(build.Get.Concat(build.Steps).Select(s => s.Folder)))
                if (Path.IsPathRooted(path) || path.Split('/', '\\').Contains("..")) throw new Problem($"\"{path}\" points outside the program's own folder.");
            foreach (Download file in build.Files.Values)
                if (!file.From.StartsWith("https://", StringComparison.Ordinal) || file.Sums?.StartsWith("https://", StringComparison.Ordinal) == false) throw new Problem("This recipe downloads something without https.");
        }
        return recipe;
    }

    static readonly HashSet<string> Reserved = ["out", "build", "files", "sample", "source", "jobs", "version", "temp"];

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
    public List<Step> Steps { get; set; } = [];                  // Builds. Internet off.
    public List<string> Keep { get; set; } = [];
    public string? Start { get; set; }                           // Without it, the program is looked for after building.
    public string? Pack { get; set; }                            // Project types only: where the project's own script puts the program.
    public Check? Check { get; set; }
    [JsonPropertyName("goes to")] public string? GoesTo { get; set; }
}

/// <summary>
/// One command. Never given to a shell: it's split into words here, then started directly. "try: ..." is a step that may
/// fail, "or: ..." only runs if the one before it did, and "in folder: ..." runs in a folder of the project.
/// </summary>
[JsonConverter(typeof(StepConverter))]
public sealed partial record Step(string Run)
{
    [GeneratedRegex(@"^(?:(try:\s+)|(or:\s+))?(?:in\s+(?:""([^""]+)""|(\S+)):\s+)?(.*)$", RegexOptions.Singleline)] private static partial Regex Parts();

    public bool MayFail => Parts().Match(Run).Groups[1].Success;
    public bool Otherwise => Parts().Match(Run).Groups[2].Success;
    public string Folder => Parts().Match(Run) is var m && m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value;
    public string Command => Parts().Match(Run).Groups[5].Value;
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
public sealed record Choices
{
    public int Format { get; set; } = 1;
    public string? Version { get; set; }         // Set when a version was picked on purpose. It then stays.
    public bool Betas { get; set; }
    public bool? Code { get; set; }              // The newest code instead of releases.
    public bool? Auto { get; set; }
    public int? WaitDays { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
    public string? Failed { get; set; }          // A release that didn't build isn't tried again by itself.
    public string? Approved { get; set; }        // Fingerprint of the recipe the user has seen.
    public DateTimeOffset? Checked { get; set; }
    public string? Latest { get; set; }
    public Dictionary<string, DateTimeOffset> Seen { get; set; } = []; // When each new release was first noticed.
}

/// <summary>Exactly what was built, and from what.</summary>
public sealed record Built
{
    public int Format { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Commit { get; set; } = "";
    public string System { get; set; } = "";
    public string Recipe { get; set; } = "";
    public string Sandbox { get; set; } = "";
    public string? Start { get; set; }
    public DateTimeOffset Date { get; set; }
    public int Seconds { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
    public Dictionary<string, string> Tools { get; set; } = [];
    public SortedDictionary<string, string> Files { get; set; } = [];
}

public sealed record Settings
{
    public int Format { get; set; } = 1;
    public int CheckHours { get; set; } = 6;
    public int WaitDays { get; set; } = 3;
    public bool Auto { get; set; } = true;
    public string Processor { get; set; } = "balanced";
    public bool WaitForFullScreen { get; set; } = true;
    public bool Notify { get; set; } = true;
    public bool KeepBuildFiles { get; set; } = true;
    public string Theme { get; set; } = "system";
    public bool DesktopShortcuts { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Recipe))]
[JsonSerializable(typeof(ProjectType))]
[JsonSerializable(typeof(Choices))]
[JsonSerializable(typeof(Built))]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Theme))]
[JsonSerializable(typeof(Release))]
[JsonSerializable(typeof(Dictionary<string, Tool>))]
[JsonSerializable(typeof(SortedDictionary<string, string>))]
[JsonSerializable(typeof(List<string>))]
public sealed partial class Json : JsonSerializerContext
{
    static Json? plain;
    static Json Plain => plain ??= new(new JsonSerializerOptions(Default.GeneratedSerializerOptions!) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public static T Read<T>(string text, JsonTypeInfo<T> type)
    {
        try { return JsonSerializer.Deserialize(text, type) ?? throw new Problem("The file is empty."); }
        catch (JsonException ex) { throw new Problem($"This file isn't readable: line {ex.LineNumber + 1} has a mistake."); }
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
