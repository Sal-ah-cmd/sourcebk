using SourceBK;

/// <summary>Games: what counts as one, those that another program plays, and which one that is.</summary>
static class Playing
{
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.GetType().Name; } }

    static Recipe? Work(string temp, params (string File, string Text)[] files)
    {
        string folder = Path.Combine(temp, Guid.NewGuid().ToString("n"));
        foreach ((string file, string text) in files) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!); File.WriteAllText(Path.Combine(folder, file), text); }
        return TypeBook.Bundled.Work(Project.In(folder, "https://example.com/someone/box", "v1.0", [.. files.Select(f => f.File)]), "windows-x64");
    }

    public static void Kind(Action<string, object?, object?> equal, string temp)
    {
        const string godot = "config/name=\"Box\"\nconfig/features=PackedStringArray(\"4.7\")\n", make = "RGBASM := rgbasm\nall: box.gb\nbox.gb: box.asm\n\trgbasm -o box.o box.asm\n";
        Recipe? plain = Work(temp, ("project.godot", godot)), quiet = Work(temp, ("project.godot", godot + "run/low_processor_mode=true\n")), art = Work(temp, ("project.godot", godot), ("box.desktop", "[Desktop Entry]\nCategories=Graphics;\n"));
        equal("a Godot project is a game", (plain!.Kind, string.Join('|', plain.Category)), (Kinds.Game, Categories.Games));
        equal("unless it only draws when something happens, as apps do", (quiet!.Kind, quiet.Category.Count), (Kinds.App, 0));
        equal("or says that it's for something else", art!.Kind, Kinds.App);
        equal("another project that says so is one, too", Work(temp, ("CMakeLists.txt", "project(box)"), ("box.desktop", "Categories=Game;ArcadeGame;"))!.Kind, Kinds.Game);
        equal("an emulator isn't", Work(temp, ("CMakeLists.txt", "project(box)"), ("box.desktop", "Categories=Game;Emulator;"))!.Kind, Kinds.App);
        Recipe boy = Work(temp, ("Makefile", make), ("README.md", "# Box\nBuild it with [RGBDS](https://rgbds.gbdev.io) v0.7.0 and make."))!;
        equal("a Game Boy game", (boy.Type, boy.Kind, boy.Builds["windows-x64"].Tools["rgbds"], boy.Builds["windows-x64"].Tools.ContainsKey("python")), ("Game Boy", Kinds.Game, "0.7^", false));
        equal("one that doesn't say which version", Work(temp, ("Makefile", make + "gfx:\n\tpython3 tools/gfx.py\n"))!.Builds["windows-x64"].Tools is var tools ? (tools["rgbds"], tools["python"]) : default, ("any", "any"));
        equal("one that looks for its tools somewhere else", Work(temp, ("Makefile", make.Replace("RGBASM := rgbasm", "RGBASM  = ../rgbasm")))!.Builds["windows-x64"].Steps[0].Run, "make -j{jobs} RGBASM=rgbasm RGBLINK=rgblink RGBFIX=rgbfix");
        equal("any other Makefile isn't one", Said(() => Work(temp, ("Makefile", "all:\n\tcc box.c\n"))).Length > 0, true);
        equal("a version of its tools that isn't there anymore gets the next one", Toolbox.Has("rgbds", "0.9^", "windows-x64") && Toolbox.Has("rgbds", "0.5^", "windows-x64"), true);
    }

    public static void Roms(Action<string, object?, object?> equal, string temp)
    {
        equal("which file is the game", (Games.Best(["tools/x.exe", "bin/box_compat.gbc", "bin/box.gbc", "bin/box.sym"], ["Box"]), Games.Best(["a.txt"], ["Box"]), Games.Best(["test.gb", "other.gb"], ["Box"])), ("bin/box.gbc", (string?)null, "other.gb"));
        equal("what it's for", (Games.Console("a/B.GBC"), Games.Rom("a.exe"), Games.Rom(null)), ("Game Boy Color", false, false));

        Pretend project = new() { Tags = ["v1.0"], Project = new() { ["Makefile"] = "all: box.gb\n\trgbasm -o box.o box.asm\n", ["box.gb"] = "made by someone else" } };
        Making place = new();
        Library library = new(new Home(temp), "windows-x64", place, project);
        void Build(string id) => library.Build(library.Find(id)!, "v1.0", false, _ => { }, null, default, true);
        Entry added = library.Look(library.Add(library.WorkOut("https://example.com/someone/box", _ => { }, default).Recipe)).Entry;
        library.Way(added, OwnSteps.Read("", "", "make", "", "", added.Recipe, "windows-x64")); // Without tools, which are there for Windows only.
        string box = library.Find("box")!.Folder.Work;
        place.Makes = [Path.Combine(box, "source", "box.gbc"), Path.Combine(box, "source", "box_compat.gbc"), Path.Combine(box, "source", "tools", "png2gb.exe")];
        Build("box");
        Entry game = library.Find("box")!;
        equal("the game is taken, and not its tools", (game.Installed?.Start, game.Kind, string.Join('|', Directory.GetFiles(game.Folder.App).Select(Path.GetFileName).Where(f => f![0] != '.').Order())), ("box.gbc", Kinds.Game, "box.gbc"));
        equal("one that came with the project isn't", File.ReadAllText(game.Exe!), "MZ");
        equal("nobody has tried to start it", game.Installed!.Trial, null);
        equal("without a program that plays it, it says so", Said(() => library.Open(game)), nameof(NoPlayer));
        equal("it can't be locked in by itself", Said(() => library.Lock(game, new())), nameof(Problem));

        string played = Path.Combine(temp, "played.txt"), player = Path.Combine(temp, OperatingSystem.IsWindows() ? "player.exe" : "player");
        File.WriteAllText(player, $"#!/bin/sh\necho \"$1\" > '{played}'\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(player, (UnixFileMode)0b111_101_101);
        library.Plays(game.Exe!, player);
        equal("one that was picked", (library.Player(game.Exe!)?.Name, library.Player("other.gbc")?.Name, library.Player("other.gba")?.Name), ("player", "player", (string?)null));
        if (!OperatingSystem.IsWindows())
        {
            library.Open(game);
            for (int i = 0; i < 50 && !File.Exists(played); i++) Thread.Sleep(50);
            Thread.Sleep(50);
            equal("it gets the game", File.ReadAllText(played).Trim(), game.Exe);
        }
        equal("and that's written down", library.Find("box")!.Choices.Opened != null, !OperatingSystem.IsWindows());
        equal("something that isn't there can't play", Said(() => library.Plays(game.Exe!, Path.Combine(temp, "gone.exe"))), nameof(Problem));
        File.Delete(player);
        equal("a program that's gone doesn't play anything", library.Player(game.Exe!), null);

        // One from the library.
        library.Look(library.Add(Recipe.Parse("""{"recipe":1,"name":"Emu","source":"https://example.com/someone/emu","builds":{"windows-x64":{"steps":["make"],"start":"emu.exe"} } }""")));
        string emu = library.Find("emu")!.Folder.Work;
        place.Makes = [Path.Combine(emu, "out", "emu.exe")];
        Build("emu");
        equal("the library's own programs can play", string.Join('|', library.Players().Select(p => p.Id)), "emu");
        library.Plays(game.Exe!, null, "emu");
        equal("one of them", library.Player(game.Exe!), ("Emu", (string?)null, (string?)"emu"));
        equal("a shortcut goes through SourceBK, which knows who plays", Apart.Starts(game).Arguments, "--open box");
        library.Plays(game.Exe!, null);
        equal("and nobody again", (library.Player(game.Exe!), library.Settings.Players.Count), (((string, string?, string?)?)null, 0));
    }

    sealed class Making : IBuildPlace
    {
        public string[] Makes { get; set; } = [];
        public string Name => "making";
        public IDisposable Enter(ProgramFolder program) { Directory.CreateDirectory(program.Work); return new MemoryStream(); }
        public IDisposable Try(ProgramFolder program) => new MemoryStream();
        public string Seen(ProgramFolder program, string path) => path;
        public void Forget(ProgramFolder program) { }
        public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
        {
            foreach (string file in Makes) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, "MZ"); }
            return 0;
        }
    }
}
