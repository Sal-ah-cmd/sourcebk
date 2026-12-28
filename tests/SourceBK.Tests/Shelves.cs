using SourceBK;

/// <summary>The library page's thinking, and choosing the folder everything lives in.</summary>
static class Shelves
{
    static Entry Made(string name, string kind, string[] category, string[] tags, string? have, Choices? choices = null, string[]? opens = null, string? waiting = null, Question? question = null) =>
        new(new("/x/" + name), new Recipe { Name = name, Kind = kind, Category = [.. category], Tags = [.. tags], Opens = [.. opens ?? []], Summary = $"About {name}", Source = "https://example.com/a/b" },
            choices ?? new(), have == null ? null : new Built { Version = have }, null, waiting == null ? null : new Built { Version = waiting }, question);

    public static void Sorting(Action<string, object?, object?> equal)
    {
        string State(Choices? choices, string? have = "v1.0", string? waiting = null, Question? question = null, bool failed = false) => $"{Shelf.Of(Made("A", "app", [], [], have, choices, null, waiting, question), failed: failed)}";
        equal("nothing newer", State(new() { Latest = "v1.0" }), "UpToDate");
        equal("something newer", State(new() { Latest = "v1.1" }), "NewerOut");
        equal("told to stay", State(new() { Latest = "v1.1", Version = "v1.0" }), "Pinned");
        equal("built, and waits for the old one to close", State(new() { Latest = "v1.1" }, waiting: "v1.1"), "Ready");
        equal("not built yet", State(new() { Latest = "v1.1" }, null), "NotBuilt");
        equal("tried, and it didn't work", State(new() { Latest = "v1.1", Failed = "v1.1" }), "DidntBuild");
        equal("also after SourceBK was closed, if there's none yet", State(new() { Latest = "v1.1", Failed = "v1.1" }, null), "DidntBuild");
        equal("an old failure is over once there's a newer one", State(new() { Latest = "v1.2", Failed = "v1.1" }), "NewerOut");
        equal("going back leaves a failure behind", State(new() { Latest = "v1.1", Failed = "v1.1", Version = "v1.0" }), "Pinned");
        equal("a question comes first", State(new() { Latest = "v1.1", Failed = "v1.1" }, question: new()), "NeedsYou");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Shelved> all =
        [
            .. new[]
            {
                Made("Tiled", "app", ["Game development"], [], "v1", new() { Opened = now.AddDays(-3) }),
                Made("Pixelorama", "app", ["Graphics and design", "Game development"], ["Pixel art"], "v1", new() { Opened = now }, [".pxo"]),
                Made("aseprite", "app", ["Graphics and design"], ["Pixel art"], null),
                Made("Pixelify Sans", "font", [], [], "v1"),
            }.Select((e, i) => new Shelved(e, Shelf.Of(e), i * 100)),
        ];
        string Show(Filter filter, string group = "none", string sort = "name") =>
            string.Join(" / ", Shelf.Arrange(all, filter, group, sort).Select(g => (g.Title.Length > 0 ? g.Title + ": " : "") + string.Join(", ", g.Programs.Select(p => p.Entry.Recipe.Name))));
        equal("by name, whatever the letters are", Show(new()), "aseprite, Pixelify Sans, Pixelorama, Tiled");
        equal("last opened first, never opened last", Show(new(), "none", "opened"), "Pixelorama, Tiled, aseprite, Pixelify Sans");
        equal("largest first", Show(new(), "none", "size"), "Pixelify Sans, aseprite, Pixelorama, Tiled");
        equal("in categories, the rest at the end", Show(new(), "category"), "Game development: Tiled / Graphics and design: aseprite, Pixelorama / Everything else: Pixelify Sans");
        equal("by kind", Show(new(), "kind"), "Apps: aseprite, Pixelorama, Tiled / Fonts: Pixelify Sans");
        equal("by status", Show(new(), "status"), "Not built yet: aseprite / Up to date: Pixelify Sans, Pixelorama, Tiled");
        equal("a single group has no title", Show(new(Kind: "font"), "category"), "Pixelify Sans");
        equal("a second category counts too", Show(new(Category: "Game development")), "Pixelorama, Tiled");
        equal("a tag", Show(new(Tag: "Pixel art")), "aseprite, Pixelorama");
        equal("a status", Show(new(Status: Status.NotBuilt)), "aseprite");
        equal("part of a name", Show(new("PIXEL")), "aseprite, Pixelify Sans, Pixelorama");
        equal("every word has to fit", Show(new("pixel game")), "Pixelorama");
        equal("the files it opens", Show(new(".pxo")), "Pixelorama");
        equal("nothing fits", Shelf.Arrange(all, new("zzz"), "category", "name").Count, 0);
        equal("only what's there is offered", string.Join(", ", Shelf.Categories(all)), "(Game development, 2), (Graphics and design, 2)");
        equal("kinds with their number", string.Join(", ", Shelf.Kinds(all)), "(app, 3), (font, 1)");
        equal("a filter that's set", (new Filter().Any, new Filter(Tag: "x").Any), (false, true));
    }

    public static void Stamps(Action<string, object?, object?> equal, string temp)
    {
        Library library = new(new Home(temp));
        int before = library.Stamp();
        equal("nothing happened", library.Stamp(), before);
        Entry entry = library.Add(Recipe.Parse("""{"recipe":1,"name":"Test","source":"https://example.com/a/b","builds":{"any":{"steps":["make"]}}}"""));
        int added = library.Stamp();
        equal("adding shows", added != before, true);
        library.Change(entry, c => c with { Betas = true });
        int changed = library.Stamp();
        equal("so does a change right after", changed != added, true);
        Thread.Sleep(30);
        new Library(new Home(temp)).Change(entry, c => c with { Betas = false });
        equal("and one by another SourceBK", library.Stamp() != changed, true);
    }

    public static void Folders(Action<string, object?, object?> equal, string temp)
    {
        string usual = Path.Combine(temp, "usual"), other = Path.Combine(temp, "other");
        Directory.CreateDirectory(usual);
        Directory.CreateDirectory(other);
        string Why(string picked)
        {
            try { return Place.Check(picked, usual); }
            catch (Problem ex) { return ex.Message; }
        }
        equal("without a choice it's the usual one", Place.Chosen(usual), usual);
        equal("an empty folder is used as it is", Why(other), other);
        equal("one that isn't there yet, too", Why(Path.Combine(other, "new")), Path.Combine(other, "new"));
        equal("quotes and a slash at the end don't matter", Why($"\"{other}{Path.DirectorySeparatorChar}\" "), other);
        equal("looking changes nothing", Directory.Exists(Path.Combine(other, "new")) || File.Exists(Path.Combine(usual, "where.txt")), false);
        File.WriteAllText(Path.Combine(other, "holiday.jpg"), "x");
        equal("next to other files it gets a folder of its own", Why(other), Path.Combine(other, "SourceBK"));
        Directory.CreateDirectory(Path.Combine(other, "SourceBK"));
        equal("that one may be there, empty", Why(other), Path.Combine(other, "SourceBK"));
        File.WriteAllText(Path.Combine(other, "SourceBK", "x"), "x");
        equal("but not with something in it", Why(other), Lang.Place.Full(Path.Combine(other, "SourceBK")));
        File.Delete(Path.Combine(other, "SourceBK", "x"));
        equal("half a path", Why("SourceBK"), Lang.Place.NotAFolder);
        equal("nothing", Why("  "), Lang.Place.NotAFolder);
        equal("a file", Why(Path.Combine(other, "holiday.jpg")), Lang.Place.NotAFolder);
        equal("inside the usual one", Why(Path.Combine(usual, "programs")), Lang.Place.Taken);
        equal("too long", Why(Path.Combine(other, new string('x', 100))), Lang.Place.TooLong);
        Environment.SetEnvironmentVariable("OneDriveCommercial", Path.Combine(temp, "cloud"));
        equal("what OneDrive uploads", Why(Path.Combine(temp, "cloud", "SourceBK")), Lang.Place.Cloud);
        Environment.SetEnvironmentVariable("OneDriveCommercial", null);
        if (OperatingSystem.IsWindows())
        {
            equal("another computer", Why(@"\\server\share\SourceBK"), Lang.Place.NotLocal);
            equal("Windows' own folder", Why(@"C:\Windows\SourceBK"), Lang.Place.Taken);
            equal("where programs are installed", Why(@"C:\Program Files\SourceBK"), Lang.Place.Taken);
            equal("a drive that isn't there", Why(@"Q:\SourceBK"), Lang.Place.NoDrive(@"Q:\"));
            equal("a whole drive gets a folder", Why(@"C:\"), @"C:\SourceBK");
        }
        else
        {
            Directory.CreateSymbolicLink(Path.Combine(temp, "link"), other);
            equal("through a link", Why(Path.Combine(temp, "link", "new")), Lang.Place.Link);
        }

        string chosen = Place.Choose(other, usual);
        equal("chosen, made and remembered", (chosen, Directory.Exists(chosen), Place.Chosen(usual)), (Path.Combine(other, "SourceBK"), true, Path.Combine(other, "SourceBK")));
        if (OperatingSystem.IsWindows())
        {
            equal("nobody else gets in", Allowed(chosen), "3, none inherited, none for everyone");
        }
        Files.Delete(chosen);
        string missing = "";
        try { Place.Chosen(usual); } catch (Elsewhere ex) { missing = ex.Folder; }
        equal("if it's gone, it says so and doesn't start over", missing, chosen);
        Place.Forget(usual);
        equal("until the user says so", Place.Chosen(usual), usual);
        Directory.CreateDirectory(chosen);
        Place.Choose(chosen, usual);
        equal("picking the usual one again", (Place.Choose(usual, usual), Place.Chosen(usual)), (usual, usual));
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static string Allowed(string folder)
    {
        int count = 0, inherited = 0, everyone = 0;
        foreach (System.Security.AccessControl.FileSystemAccessRule rule in new DirectoryInfo(folder).GetAccessControl().GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)))
        {
            count++;
            if (rule.IsInherited) inherited++;
            if (rule.IdentityReference.Value is "S-1-1-0" or "S-1-5-11" or "S-1-5-32-545") everyone++;
        }
        return $"{count}, {(inherited == 0 ? "none" : inherited)} inherited, {(everyone == 0 ? "none" : everyone)} for everyone";
    }

    /// <summary>The library page reads everything once when it opens. That has to stay quick.</summary>
    public static void Fifty(Action<string, object?, object?> equal, string temp)
    {
        Library library = new(new Home(temp));
        SortedDictionary<string, string> files = [];
        for (int i = 0; i < 2000; i++) files[$"data/folder/some file with a name {i}.png"] = new string('a', 64);
        for (int i = 0; i < 50; i++)
        {
            Entry entry = library.Add(Recipe.Parse($$"""{"recipe":1,"name":"Program {{i}}","source":"https://example.com/a/b{{i}}","builds":{"any":{"steps":["make"] } } }"""));
            foreach (string folder in new[] { entry.Folder.App, entry.Folder.Previous })
                Files.Write(Path.Combine(folder, ProgramFolder.Record), Json.Text(new Built { Name = "x", Version = "v1", Files = files }));
        }
        library.Programs();
        System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        int count = library.Programs().Count;
        long all = clock.ElapsedMilliseconds;
        clock.Restart();
        for (int i = 0; i < 10; i++) library.Stamp();
        double stamp = clock.Elapsed.TotalMilliseconds / 10;
        Console.WriteLine($"     50 programs with 2,000 files each: read in {all} ms, looked over in {stamp:0.0} ms");
        equal("50 programs are read in less than a second", (count, all < 1000), (50, true));
    }
}
