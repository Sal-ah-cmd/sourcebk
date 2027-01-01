using System.IO.Compression;
using SourceBK;

/// <summary>Plugins: what each brings, what's gone while one is off, and what someone else's can't do.</summary>
static class Plugs
{
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    const string Tool = """{ "foo": { "name": "Foo", "versions": [ { "version": "1.0", "get": { "windows-x64": { "from": "https://files.example.org/foo.zip", "sha256": "3d7dda693251331fe851acc565fc7f24fb29a10877bf8d108b635cf34159b735", "exe": "foo.exe" } } } ] } }""";
    const string Kind = """{ "type": 1, "name": "Foo book", "summary": "a book made with Foo (book.foo)", "kind": "opened with another program", "category": "Office and writing", "order": 50, "read": { "book": { "in": "book.foo", "take": "file" } }, "builds": { "windows-x64": { "tools": { "foo": "1.0" }, "steps": ["foo <book>"] } } }""";

    static string Make(string temp, string about, string? tools = Tool, string? kind = Kind, string? recipe = null)
    {
        string folder = Path.Combine(temp, "made", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(Path.Combine(folder, "types"));
        Directory.CreateDirectory(Path.Combine(folder, "recipes"));
        File.WriteAllText(Path.Combine(folder, "plugin.json"), about);
        if (tools != null) File.WriteAllText(Path.Combine(folder, "tools.json"), tools);
        if (kind != null) File.WriteAllText(Path.Combine(folder, "types", "foo.json"), kind);
        if (recipe != null) File.WriteAllText(Path.Combine(folder, "recipes", "one.json"), recipe);
        return folder;
    }

    public static void All(Action<string, object?, object?> equal, string temp)
    {
        Home home = new(Path.Combine(temp, "home"));
        Library library = new(home, "windows-x64");
        string On() => string.Join(' ', Plugins.On.Select(p => p.Id));
        equal("three come along", string.Join(' ', Plugins.All.Select(p => (p.Id, p.Ours, p.On))), "(add-ons, True, True) (games, True, True) (tested, True, True)");
        equal("none of them is broken", string.Join(' ', Plugins.All.Select(p => p.Broken).OfType<string>()), "");
        equal("a tool of one is a tool like any other", (Toolbox.Catalog.ContainsKey("rgbds"), Toolbox.Own.ContainsKey("rgbds"), Toolbox.Has("rgbds", "0.9", "windows-x64")), (true, false, true));
        equal("so are its kinds of projects", TypeBook.Known.All().Exists(t => t.Name == "Game Boy"), true);
        equal("and its recipes", RecipeBook.Known.For("aseprite")?.Tested, true);

        Plugin games = Plugins.All.First(p => p.Id == "games");
        library.Switch(games, false);
        equal("one that's off brings nothing", (On(), Toolbox.Catalog.ContainsKey("rgbds"), TypeBook.Known.All().Exists(t => t.Name == "Game Boy"), Opening.Known("a.gb")), ("add-ons tested", false, false, false));
        equal("its files are still called what they are", Opening.What("a.gb"), "Game Boy games");
        Project boy = Guesses.Made(new() { ["Makefile"] = "all: box.gb\n\trgbasm -o box.o box.asm\n" }, "https://example.com/someone/box");
        equal("a project that it knows says so", Said(() => TypeBook.Known.Work(boy, "windows-x64")), Lang.Plugins.Could("box", "Console games"));
        equal("and so does a build that needs its tool", Said(() => Toolbox.Has("rgbds", "any", "windows-x64")), Lang.Plugins.NeededFor("RGBDS", "Console games"));
        equal("it stays off", new Library(home, "windows-x64").Settings.Plugins.GetValueOrDefault("games") + On(), "offadd-ons tested");
        library.Switch(games, true);
        equal("and on again", (On(), TypeBook.Known.Work(boy, "windows-x64").Type), ("add-ons games tested", "Game Boy"));
        library.Remove(Plugins.All.First(p => p.Id == "tested"));
        equal("the tested programs can be removed", (RecipeBook.Known.For("aseprite"), Plugins.All.First(p => p.Id == "tested").Gone), ((Recipe?)null, true));
        library.Switch(Plugins.All.First(p => p.Id == "tested"), true);
        equal("and put back", RecipeBook.Known.For("aseprite")?.Name, "Aseprite");

        // One that someone else has made.
        const string about = """{ "plugin": 1, "name": "Foo books", "about": "Builds books.", "by": "Someone", "number": "2", "opens": { ".foobook": "Foo books" } }""";
        const string recipe = """{ "recipe": 1, "name": "The Foo Book", "source": "https://example.com/foo/book", "builds": { "windows-x64": { "tools": { "foo": "any" }, "steps": ["foo all"], "start": "book.foobook" } } }""";
        string made = Make(temp, about, recipe: recipe);
        File.WriteAllText(Path.Combine(made, "run.exe"), "MZ");
        Plugin look = Plugins.Peek(home, made);
        equal("before it's added, it can be looked at", (look.About.Name, look.Ours, string.Join(' ', look.Reaches()), On()), ("Foo books", false, "example.com files.example.org", "add-ons games tested"));
        Plugin foo = library.Plug(made);
        equal("then it's there", (foo.On, foo.Id, string.Join(' ', Files.List(foo.Folder).Select(f => f.Replace('\\', '/')).Order())), (true, "foo-books", "plugin.json recipes/one.json tools.json types/foo.json"));
        Recipe? its = RecipeBook.Known.For("https://example.com/foo/book");
        equal("its recipe isn't one that SourceBK has tested", $"{its?.Name}, {its?.Tested}, {its?.Plugin}", "The Foo Book, False, Foo books");
        Recipe book = TypeBook.Known.Work(Guesses.Made(new() { ["book.foo"] = "x" }, "https://example.com/someone/novel"), "windows-x64");
        equal("its kind of project is known", (book.Type, string.Join('|', book.Category), Plugins.Of(book), Opening.Best(["a.txt", "novel.foobook"], ["novel"])), ("Foo book", "Office and writing", "Foo books", "novel.foobook"));
        equal("after the next start, too", (new Library(home, "windows-x64"), Plugins.All.First(p => p.Id == "foo-books").On).On, true);
        library.Plug(Make(temp, about.Replace("\"2\"", "\"3\"")));
        equal("a newer one takes its place", (Plugins.All.Count(p => p.Id == "foo-books"), Plugins.All.First(p => p.Id == "foo-books").About.Number, RecipeBook.Known.For("https://example.com/foo/book")), (1, "3", (Recipe?)null));
        library.Remove(Plugins.All.First(p => p.Id == "foo-books"));
        equal("removing it deletes it", (Plugins.All.Count, Directory.Exists(foo.Folder)), (3, false));
        string zip = Path.Combine(temp, "foo.zip");
        ZipFile.CreateFromDirectory(made, zip, CompressionLevel.Fastest, true);
        equal("from a zip", library.Plug(zip).About.Name, "Foo books");
        File.WriteAllText(Path.Combine(foo.Folder, "tools.json"), "{ nonsense");
        library.Switch(foo, true);
        equal("one that's broken later does nothing", (Plugins.All.First(p => p.Id == "foo-books") is { On: false, Broken: not null }, Toolbox.Catalog.ContainsKey("foo"), Toolbox.Catalog.ContainsKey("git")), (true, false, true));
        library.Remove(Plugins.All.First(p => p.Id == "foo-books"));
        equal("nothing is left over", Directory.Exists(home.Plugins) ? string.Join(' ', Directory.GetFileSystemEntries(home.Plugins)) : "", "");

        // What it can't do.
        string Refused(string folder) => Said(() => library.Plug(folder));
        equal("a folder without one", Refused(temp), Lang.Plugins.NoFile);
        equal("one for a newer SourceBK", Refused(Make(temp, about.Replace("\"plugin\": 1", "\"plugin\": 2"))), Lang.Plugins.TooNew);
        equal("one without a name", Refused(Make(temp, about.Replace("Foo books\", \"about", "\", \"about"))), Lang.Plugins.NoName);
        equal("one that calls itself like ours", Refused(Make(temp, about.Replace("\"name\": \"Foo books\"", "\"name\": \"Games\""))), Lang.Plugins.Taken("Games"));
        equal("an empty one", Directory.CreateDirectory(Path.Combine(temp, "none")) is var none && Said(() => { File.WriteAllText(Path.Combine(none.FullName, "plugin.json"), """{ "plugin": 1, "name": "None" }"""); library.Plug(none.FullName); }) == Lang.Plugins.Empty, true);
        equal("a tool instead of SourceBK's own", Refused(Make(temp, about, Tool.Replace("\"foo\": {", "\"git\": {"), null)), Lang.Plugins.Taken("git"));
        equal("or of another plugin's", Refused(Make(temp, about, Tool.Replace("\"foo\": {", "\"rgbds\": {"), null)), Lang.Plugins.Taken("rgbds"));
        foreach ((string what, string from, string to) in new[] { ("without a fingerprint", "3d7dda693251331fe851acc565fc7f24fb29a10877bf8d108b635cf34159b735", "none"), ("that isn't safe to download", "https://files", "http://files"), ("outside its folder", "\"foo.exe\"", "\"../../foo.exe\""),
            ("that gets an installer", "\"versions\"", "\"winget\": \"Foo.Foo\", \"versions\""), ("that opens a site for builds", "\"versions\"", "\"sites\": [\"example.org\"], \"versions\"") })
            equal($"a tool {what}", Refused(Make(temp, about, Tool.Replace(from, to), null)), Lang.Plugins.BadTool("foo"));
        equal("a kind of project that SourceBK has already", Refused(Make(temp, about, Tool, Kind.Replace("Foo book\"", "CMake\""))), Lang.Plugins.Taken("CMake"));
        equal("one that needs a tool nobody has", Refused(Make(temp, about, null)), Lang.Tools.Unknown("foo"));
        equal("a pattern that doesn't work", Refused(Make(temp, about, Tool, Kind.Replace("\"take\": \"file\"", "\"find\": \"(\""))), Lang.Plugins.BadPattern("("));
        equal("steps that leave the folder", Refused(Make(temp, about, recipe: recipe.Replace("book.foobook", "../../x.foobook"))).Length > 0, true);
        equal("a file that Windows starts", Refused(Make(temp, about.Replace(".foobook", ".exe"))), Lang.Plugins.BadEnding(".exe"));
        string host(string place) => about.Replace("\"opens\"", $$"""
            "hosts": [ { "id": "foo", "name": "Foo", "with": "foo.xml", "called": "id=\"([a-z]+)\"", "place": "{{place}}" } ], "opens"
            """);
        equal("add-ons for a place that Windows looks at", Refused(Make(temp, host("{appdata}/Microsoft/Windows/Start Menu/Programs/Startup"))), Lang.Plugins.BadHost("foo"));
        equal("or outside the usual one", (Refused(Make(temp, host("C:/Windows"))), Refused(Make(temp, host("{appdata}/../Local")))), (Lang.Plugins.BadHost("foo"), Lang.Plugins.BadHost("foo")));
        equal("a good one is fine", Refused(Make(temp, host("{appdata}/Foo/addons"))), "");
        library.Remove(Plugins.All.First(p => p.Id == "foo-books"));
        equal("and then everything is as it was", On(), "add-ons games tested");
    }
}
