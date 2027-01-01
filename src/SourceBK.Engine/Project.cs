using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>A project's files, for finding out how to build it. Only reads, and never through a link that leads out of it.</summary>
public sealed class Project(string link, string release, IReadOnlyList<string> files, Func<string, string?> read)
{
    const int Most = 4 << 20;

    public string Link => link;
    public string Release => release;
    public IReadOnlyList<string> Files => files;
    readonly HashSet<string> all = new(files, StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> seen = [];

    /// <summary>A project that's on this disk, or the part of it that was looked at.</summary>
    public static Project In(string folder, string link, string release, IReadOnlyList<string> files) => new(link, release, files, name =>
    {
        string at = Path.Combine(folder, name);
        return File.Exists(at) && (File.GetAttributes(at) & FileAttributes.ReparsePoint) == 0 && new FileInfo(at).Length <= Most ? File.ReadAllText(at) : null;
    });

    /// <summary>Files that say how a project is built. Pointing at one means the folder it's in.</summary>
    public static readonly Regex[] Names = [.. new[] { "CMakeLists.txt", "project.godot", "SConstruct", "SConstruct.py", "package.json", "manifest.json", "blender_manifest.toml", "Cargo.toml", "go.mod", "pyproject.toml", "setup.py", "*.sln", "*.slnx", "*.csproj", "*.fsproj", "*.vbproj" }.Select(Pattern)];

    public string Name => Address.Name(link);

    public string Read(string name) => seen.TryGetValue(name, out string? text) ? text : seen[name] = read(name) ?? "";

    public bool Has(string path) => all.Contains(path);
    public bool HasFolder(string path) => path.Length == 0 || files.Any(f => f.Length > path.Length && f[path.Length] == '/' && f.StartsWith(path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Files that fit a pattern, the ones closest to the top first. "*" is any part of a name, "**/" any folders.</summary>
    public IEnumerable<string> Find(string pattern)
    {
        Regex fits = Pattern(pattern);
        return files.Where(f => fits.IsMatch(f)).OrderBy(f => f.Count(c => c == '/')).ThenBy(f => f, StringComparer.OrdinalIgnoreCase);
    }

    public static Regex Pattern(string pattern) =>
        new("^" + Regex.Escape(pattern).Replace(@"\*\*/", "(?:[^/]+/){0,4}").Replace(@"\*", "[^/]*") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    Hints? hints;
    public Hints Hints(string system) => hints ??= Workflow.Read(system, Find(".github/workflows/*.yml").Concat(Find(".github/workflows/*.yaml")).Take(40).Select(f => (f, Read(f))));

    static readonly (string Says, string Name)[] Licenses =
    [
        ("GNU AFFERO GENERAL PUBLIC LICENSE", "AGPL"), ("GNU LESSER GENERAL PUBLIC LICENSE", "LGPL"), ("GNU GENERAL PUBLIC LICENSE", "GPL"), ("Mozilla Public License", "MPL 2.0"),
        ("Apache License", "Apache 2.0"), ("Permission is hereby granted, free of charge", "MIT"), ("Permission to use, copy, modify, and", "ISC"), ("Redistribution and use in source and binary forms", "BSD"),
        ("free and unencumbered software", Lang.Recipe.PublicDomain),
    ];

    /// <summary>What the license file says it is, in short. Empty if it's not one of the usual ones.</summary>
    public string License
    {
        get
        {
            string? file = files.Where(f => !f.Contains('/')).FirstOrDefault(f => Regex.IsMatch(f, "^(licen[sc]e|copying|eula)", RegexOptions.IgnoreCase));
            if (file == null) return "";
            string text = Read(file)[..Math.Min(Read(file).Length, 3000)];
            // The one that's named first: licenses mention each other further down.
            (string Name, int At) first = Licenses.Select(l => (l.Name, text.IndexOf(l.Says, StringComparison.OrdinalIgnoreCase))).Where(l => l.Item2 >= 0).OrderBy(l => l.Item2).FirstOrDefault();
            if (first.Name != null) return first.Name.EndsWith("GPL", StringComparison.Ordinal) && Regex.Match(text, @"Version (\d(?:\.\d)?)") is { Success: true } v ? $"{first.Name} {v.Groups[1].Value}" : first.Name;
            return Lang.Recipe.OwnLicense;
        }
    }
}

/// <summary>Where one value in a project type comes from.</summary>
public sealed record Reading
{
    [System.Text.Json.Serialization.JsonConverter(typeof(OneOrMany))] public List<string> In { get; set; } = [];
    [System.Text.Json.Serialization.JsonConverter(typeof(OneOrMany))] public List<string> Find { get; set; } = [];
    public string Take { get; set; } = "text"; // Or "all", "pairs" (all, as "name@version"), "file", "folder", "above" (the folder that this one is in), "files" (all, each as "each" says).
    public string? Each { get; set; }          // For "files": what to make of every one of them.
    public bool Akin { get; set; }             // Only a folder, or for "file" a file, that's called like the project. A project can also have those of others in it.
    public string? Unless { get; set; }        // Any folder will do if the project doesn't have this file.
    public string? Prefer { get; set; }        // Which file to take if several fit: one that has this in it,
    public string? Avoid { get; set; }         // and not this.
    public string Join { get; set; } = " ";    // Goes between the values for "all".
    public string As { get; set; } = "<it>";   // What to make of it.
    public string? Or { get; set; }            // Used if there's nothing to be found. Without it, the type doesn't fit.
    public string? Else { get; set; }          // It is this type, but it can't be built, and this is why.
    public string? With { get; set; }          // Everything that this file in "types/shared" reads goes here. Several types need the same.
    public Dictionary<string, string>? If { get; set; } // Only if these values are that. Otherwise it's empty.
    public List<Reading> First { get; set; } = []; // Several ways to find it. The first one that fits counts. One that only has "as" always does.
}

/// <summary>
/// A kind of project: how to recognize one, what to read from its files, and the recipe to fill in. A text file, so a new
/// kind needs no new version of SourceBK.
/// </summary>
public sealed partial record ProjectType
{
    [System.Text.Json.Serialization.JsonPropertyName("type")] public int Version { get; set; } = 1;
    public string Name { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Kind { get; set; } = Kinds.App;
    public string Category { get; set; } = "";     // What such projects are usually for. It only counts if the project doesn't say so itself.
    public int Order { get; set; } = 100;
    public bool Later { get; set; }                // It's only recognized, to say why it can't be built yet.
    public List<string> Unless { get; set; } = []; // It's another kind if one of these files is there. Programs can bring along an extension, an add-on or a font.
    public Dictionary<string, Reading> Read { get; set; } = [];
    public Dictionary<string, BuildEntry> Builds { get; set; } = [];

    [GeneratedRegex("<([a-z][a-z0-9-]*)>")] private static partial Regex Blank();

    // What a value from a project may look like. No quotes and no braces, so it can't turn into anything but a value.
    [GeneratedRegex(@"^[\p{L}\p{N} _.,:;=+\-/\\@~()\[\]!?'#*]*$")] private static partial Regex Harmless();

    [GeneratedRegex(@"[^\p{L}\p{N} _.()'+-]")] private static partial Regex Odd();

    static string Fill(string text, Dictionary<string, string> values) => Blank().Replace(text, m => values.GetValueOrDefault(m.Groups[1].Value, m.Value));

    /// <summary>The recipe for this project, or null if it's another kind. Throws a Problem if it's this kind but can't be built.</summary>
    public Recipe? Work(Project project, string system)
    {
        string at = Builds.ContainsKey(system) ? system : "any";
        if (Unless.Exists(u => project.Find(u).Any())) return null;
        if (!Builds.ContainsKey(at)) return null;
        Hints hints = project.Hints(system);
        Dictionary<string, string> values = new() { ["repo"] = Odd().Replace(project.Name, "_"), ["version"] = Versions.Number(project.Release) };
        HashSet<string> ours = []; // Those that are our own words, and not the project's.
        foreach ((string key, Reading reading) in Read)
        {
            bool fits = Fits(reading, values);
            Reading? way = !fits ? null : reading.First.Count == 0 ? reading : reading.First.Find(f => Fits(f, values) && Value(project, hints, f, values) != null);
            string? value = way == null ? null : Value(project, hints, way, values);
            if (reading.First.Count > 0 && way?.As.Contains("<it>") != true) ours.Add(key);
            if (!fits) { values[key] = ""; continue; }
            if (value == null && reading.Else != null) throw new Problem(reading.Else);
            if (value == null && reading.Or == null) return null;
            values[key] = value ?? Fill(reading.Or!, values);
        }

        BuildEntry model = Builds[at];
        BuildEntry build = model with
        {
            Tools = model.Tools.ToDictionary(t => t.Key, t => Fill(t.Value, values)).Where(t => t.Value.Length > 0).ToDictionary(),
            Files = model.Files.ToDictionary(f => f.Key, f => new Download { From = Fill(f.Value.From, values), Sha256 = f.Value.Sha256, Sums = f.Value.Sums == null ? null : Fill(f.Value.Sums, values) }),
            Set = model.Set.Select(s => (s.Key, Was: s.Value, Value: Fill(s.Value, values))).Where(s => s.Value.Length > 0 || s.Was.Length == 0).ToDictionary(s => s.Key, s => s.Value),
            Write = model.Write?.ToDictionary(w => Here(Fill(w.Key, values)).Replace(": ./", ": "), w => Fill(w.Value, values)).Where(w => w.Key.StartsWith("instead: ", StringComparison.Ordinal) || !project.Has(w.Key)).ToDictionary() is { Count: > 0 } write ? write : null,
            Get = Steps(model.Get, values), Steps = Steps(model.Steps, values), Scripts = model.Scripts == null || Fill(model.Scripts.Run, values) is var run && Blank().Matches(model.Scripts.Run).Any(b => values.GetValueOrDefault(b.Groups[1].Value, "").Length == 0) ? null : new(run),
            Keep = [.. model.Keep.Select(k => Fill(k, values)).Where(k => k.Length > 0).Concat(Packing.Beside(project, hints, model.Pack == null ? "" : Fill(model.Pack, values))).Distinct()],
            Start = model.Start == null ? null : Fill(model.Start, values), Pack = null,
        };
        string summary = values.GetValueOrDefault("summary", ""), name = values.GetValueOrDefault("name", project.Name);
        if (new Recipe { Name = name }.Id.Length is 0 or > 60) name = project.Name; // In signs that no folder can be called by.
        List<string> category = Categories.Of(project);
        if (category.Count == 0 && Fill(Category, values) is var usual && Categories.Known.Contains(usual)) category = [usual];
        Recipe recipe = new()
        {
            Name = name, Type = Name, Kind = Kind, Category = category, Found = Found(model, values, ours), Source = project.Link, License = project.License,
            Summary = summary.Length is > 0 and <= 90 ? summary : Address.Local(project.Link) ? Address.Show(project.Link) : new Uri(project.Link) is var uri ? $"{uri.Host}/{uri.AbsolutePath.Trim('/')}" : "", Builds = new() { [system] = build },
        };
        return Recipe.Parse(Json.Text(recipe), true); // Through the same checks as any other recipe.
    }

    /// <summary>What was read from the project and ends up in a command or an address.</summary>
    static Dictionary<string, string> Found(BuildEntry model, Dictionary<string, string> values, HashSet<string> ours) =>
        model.Get.Concat(model.Steps).Select(s => s.Run).Concat(model.Files.Values.SelectMany(f => new[] { f.From, f.Sums ?? "" })).Concat(model.Set.Values)
            .SelectMany(t => Blank().Matches(t)).Select(m => m.Groups[1].Value).Distinct().Where(k => !ours.Contains(k) && values.GetValueOrDefault(k, "").Length > 0).Order(StringComparer.Ordinal).ToDictionary(k => k, k => values[k]);

    /// <summary>A step that's nothing but a blank can turn into several, or into none.</summary>
    static List<Step> Steps(List<Step> steps, Dictionary<string, string> values) =>
        [.. steps.SelectMany(s => Blank().Match(s.Run) is { Success: true } m && m.Value == s.Run.Trim() ? values.GetValueOrDefault(m.Groups[1].Value, "").Split("&&", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(p => new Step(p)) : [new(Regex.Replace(Fill(s.Run, values), " {2,}", " ").Trim())])];

    static bool Fits(Reading reading, Dictionary<string, string> values) => reading.If?.All(i => values.GetValueOrDefault(i.Key, "") == i.Value) != false;

    static string? Value(Project project, Hints hints, Reading reading, Dictionary<string, string> values)
    {
        if (reading.In.Count == 0 && reading.First.Count == 0) return Fill(reading.As, values);
        List<Regex?> finds = reading.Find.Count == 0 ? [null] : [.. reading.Find.Select(f => new Regex(Blank().Replace(f, m => Regex.Escape(values.GetValueOrDefault(m.Groups[1].Value, ""))), RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)))];
        foreach (string place in reading.In.Select(i => Here(Fill(i, values))))
            foreach (Regex? find in finds)
                try { if (Value(project, hints, reading, place, find) is { } value) return Fill(reading.As.Replace("<it>", value), values); }
                catch (RegexMatchTimeoutException) { }
        return null;
    }

    /// <summary>"./project.godot" is "project.godot".</summary>
    static string Here(string path) => path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path;

    static string? Value(Project project, Hints hints, Reading reading, string place, Regex? find)
    {
        List<(string File, string Text)> texts = place[0] == '@' ? [("", place switch
        {
            "@commands" => string.Join('\n', hints.Commands), "@msystem" => hints.Msystem, "@packages" => string.Join(' ', hints.Packages.Where(Msys2.Wanted)),
            _ => hints.Setup.GetValueOrDefault(place[1..], ""),
        })] : [.. project.Find(place).Take(200).Select(f => (f, find == null ? "" : project.Read(f)))];
        if (place[0] == '@' && texts[0].Text.Length == 0) return null;
        List<(string File, string Text)> hits = find == null ? texts : texts.FindAll(t => find.IsMatch(t.Text));
        if (reading.Akin && (reading.Unless == null || project.Has(reading.Unless))) hits = hits.FindAll(h => AddonDestination.Akin((reading.Take == "file" ? Path.GetFileName(h.File).Split('-', '.', '[')[0] : Path.GetFileName(Path.GetDirectoryName(h.File))) ?? "", project.Name) > 0);
        if (hits.Count == 0) return null;
        if (reading.Take == "files")
        {
            // Each one by itself, so that an odd name in one of them is no reason to leave out the others. A UFO is a folder with a list in it.
            IEnumerable<string> all = hits.Select(h => h.File.EndsWith(".ufo/metainfo.plist", StringComparison.OrdinalIgnoreCase) ? h.File[..h.File.LastIndexOf('/')] : h.File).Where(f => Harmless().IsMatch(f) && !f.Contains("..") && !Regex.IsMatch(f, "(^|[/ _-])(old|archive|backup|test)", RegexOptions.IgnoreCase)).Take(12);
            return string.Join(" && ", all.Select(f => (reading.Each ?? "<it>").Replace("<it>", f))) is { Length: > 0 } made ? made : null;
        }
        // Several files can fit. The one that's called like the project is the program; the others are parts or tests of it.
        static bool Has(string text, string? find) => find != null && Regex.IsMatch(text, find, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        int Score((string File, string Text) hit) => Path.GetFileNameWithoutExtension(hit.File) is var name && hits.Count == 1 ? 0 :
            Math.Max(Finder.Alike(name, project.Name), Finder.Alike(Path.GetFileName(reading.Take == "above" ? Path.GetDirectoryName(Path.GetDirectoryName(hit.File)) : Path.GetDirectoryName(hit.File)) ?? "", project.Name)) - (Finder.IsSide(name) ? 50 : 0) - (Regex.IsMatch(hit.File, @"(^|/)(tests?|fuzz|samples?|examples?|benchmarks?|benches|tools?|build|docs?|xtasks?|ci)/", RegexOptions.IgnoreCase) ? 80 : 0) + (Has(hit.Text, reading.Prefer) ? 30 : 0) - (Has(hit.Text, reading.Avoid) ? 200 : 0);
        string file = hits.OrderByDescending(Score).First().File;
        string value = (reading.Take switch
        {
            "file" => file,
            "folder" => Path.GetDirectoryName(file)!.Replace('\\', '/') is { Length: > 0 } folder ? folder : ".",
            "above" => Path.GetDirectoryName(Path.GetDirectoryName(file))?.Replace('\\', '/') is { Length: > 0 } above ? above : ".",
            "all" => string.Join(reading.Join, hits.SelectMany(h => find!.Matches(h.Text)).Select(Group).Distinct()),
            "pairs" => string.Join(reading.Join, hits.SelectMany(h => find!.Matches(h.Text)).Select(m => $"{m.Groups[1].Value}@{m.Groups[2].Value}").Distinct()),
            _ => find == null ? hits[0].Text : Group(find.Match(hits[0].Text)),
        }).Trim();
        if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) value = Regex.Replace(value, @"\\u([0-9a-fA-F]{4})", m => $"{(char)Convert.ToInt32(m.Groups[1].Value, 16)}");
        // MSYS2 calls its own folder that. Here it's a tool like any other.
        value = value.Replace("${MINGW_PREFIX}", "{msys2}").Replace("$MINGW_PREFIX", "{msys2}");
        return value.Length is > 0 and < 3000 && !value.Any(char.IsControl) && Harmless().IsMatch(value.Replace("&&", "").Replace("{msys2}", "")) ? value : null;
    }

    static string Group(Match m) => m.Groups.Cast<Group>().Skip(1).FirstOrDefault(g => g.Success)?.Value ?? m.Value;
}

/// <summary>The kinds of projects SourceBK knows: its own, and those of the plugins in use.</summary>
public sealed class TypeBook(IReadOnlyList<string> folders)
{
    static string Own => Home.Shipped("types");
    public static TypeBook Known => new([Own, .. Plugins.On.Select(p => p.Types)]);

    public List<ProjectType> All() =>
        [.. folders.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.json").Order(StringComparer.Ordinal).Select(f => Whole(Json.Read(File.ReadAllText(f), Json.Default.ProjectType), d))).OrderBy(t => t.Order)];

    /// <summary>With what it shares with other types in its place. A plugin can use SourceBK's, too.</summary>
    static ProjectType Whole(ProjectType type, string folder) => !type.Read.Values.Any(r => r.With != null) ? type : type with
    {
        Read = type.Read.SelectMany(r => r.Value.With == null ? [r] : Json.Read(File.ReadAllText(Shared(folder, r.Value.With)), Json.Default.DictionaryStringReading).AsEnumerable()).ToDictionary(),
    };

    static string Shared(string folder, string name)
    {
        if (!Regex.IsMatch(name, "^[a-z0-9-]{1,40}$")) throw new Problem(Lang.Plugins.NoShared(name));
        string here = Path.Combine(folder, "shared", name + ".json"), own = Path.Combine(Own, "shared", name + ".json");
        return File.Exists(here) ? here : File.Exists(own) ? own : throw new Problem(Lang.Plugins.NoShared(name));
    }

    /// <summary>The files a look at a project needs. Everything else can wait until it's really built.</summary>
    public List<string> Wanted() => [.. All().SelectMany(t => t.Read.Values).SelectMany(r => r.First.Prepend(r)).Where(r => r.Find.Count > 0 || r.Take == "text").SelectMany(r => r.In).Select(Anywhere).OfType<string>().Concat(Categories.Files).Append("*.md").Append("LICENSE*").Append("COPYING*").Append("EULA*").Append(".github/workflows/*.yml").Append(".github/workflows/*.yaml").Distinct()];

    /// <summary>
    /// "&lt;folder&gt;/project.godot" is only known once the project has been looked at. So before that, it's wanted from any folder.
    /// Null for what isn't a file of its own.
    /// </summary>
    static string? Anywhere(string file) => file[0] == '@' ? null : file[0] != '<' ? file : file.LastIndexOf(">/", StringComparison.Ordinal) is > 0 and int at ? $"**/{file[(at + 2)..]}" : null;

    /// <summary>Works out how to build a project from its own files. Not tried yet, and it may be wrong.</summary>
    public Recipe Work(Project project, string system)
    {
        Problem? why = null;
        foreach (ProjectType type in All())
            try { if (type.Work(project, system) is { } recipe) return recipe; }
            catch (Problem ex) { if (type.Later) throw; why ??= ex; }
        // It may be something that a plugin knows which the user has switched off.
        if (why == null && Plugins.With(p => new TypeBook([p.Types]).All().Exists(t => Fits(t, project, system))) is { } off) throw new Problem(Lang.Plugins.Could(project.Name, off.About.Name));
        throw why ?? new Problem(Lang.Recipe.Unrecognized(project.Name, All().Where(t => !t.Later).Select(t => t.Summary).Distinct()));
    }
    static bool Fits(ProjectType type, Project project, string system)
    {
        try { return type.Work(project, system) != null; }
        catch (Problem) { return false; }
    }
}
