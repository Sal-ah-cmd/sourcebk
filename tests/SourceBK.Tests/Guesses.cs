using SourceBK;

/// <summary>Working out how to build a project from its own files. The projects here are made up, after the ways real ones do it.</summary>
static class Guesses
{
    public static Project Made(Dictionary<string, string> files, string link = "https://example.com/someone/paint-box", string release = "v1.2") =>
        new(link, release, [.. files.Keys], f => files.GetValueOrDefault(f));

    public static BuildEntry Work(Dictionary<string, string> files, string link = "https://example.com/someone/paint-box") => TypeBook.Bundled.Work(Made(files, link), "windows-x64").Builds["windows-x64"];

    public static void Yamls(Action<string, object?, object?> equal)
    {
        Dictionary<string, object> read = Yaml.Read("""
            # comment
            name: "Build: all" # why
            on: [push, pull_request]
            env:
              A: 1
              B: 'it''s'
              C: { x: 1, y: [2, 3] }
            jobs:
              one:
                steps:
                - run: |
                    first # not a comment

                      second
                  name: x
                - uses: a/b@v1
                  with:
                    install: >-
                      gcc
                      make
                -
                  run: cmake -S .
                    -B build
            last: done
            """);
        List<object> steps = (List<object>)((Dictionary<string, object>)((Dictionary<string, object>)read["jobs"])["one"])["steps"];
        Dictionary<string, object> env = (Dictionary<string, object>)read["env"];
        equal("quoted, with a colon", read["name"], "Build: all");
        equal("a list on one line", string.Join('|', (List<object>)read["on"]), "push|pull_request");
        equal("a doubled quote", env["B"], "it's");
        equal("a table on one line", string.Join('|', (List<object>)((Dictionary<string, object>)env["C"])["y"]), "2|3");
        equal("a script keeps its lines", ((Dictionary<string, object>)steps[0])["run"], "first # not a comment\n\n  second");
        equal("what comes after the script", ((Dictionary<string, object>)steps[0])["name"], "x");
        equal("folded text", ((Dictionary<string, object>)((Dictionary<string, object>)steps[1])["with"])["install"], "gcc make");
        equal("a line that goes on", ((Dictionary<string, object>)steps[2])["run"], "cmake -S . -B build");
        equal("the end is reached", read["last"], "done");
        equal("not a table", Yaml.Read("- a\n- b").Count, 0);
        equal("nonsense", Yaml.Read("a: [1, {b\n\t: \"").Count is 0 or 1, true);
        equal("too deep", Yaml.Read(new string('[', 100_000)).Count, 0);
        equal("too deep below each other", Yaml.Read(string.Concat(Enumerable.Range(0, 5000).Select(i => new string(' ', i) + "a:\n"))).Count, 0);
    }

    const string Matrix = """
        on:
          workflow_dispatch:
            inputs:
              store: { default: "false" }
        env:
          NAME: paint_box
          SUFFIX: "${{ github.event.inputs.store == 'true' && ' Store' || '' }}"
        jobs:
          lint:
            runs-on: windows-latest
            steps: [{ run: npm run lint }]
          build:
            runs-on: ${{ matrix.os }}
            strategy:
              matrix:
                os: [ubuntu-latest, windows-latest]
                arch: [arm64, x64]
                include:
                  - { os: windows-latest, extra: yes }
            steps:
              - if: runner.os == 'Linux'
                run: sudo apt-get install things
              - if: ${{ matrix.os == 'windows-latest' && matrix.extra != '' }}
                run: echo "FOLDER=out/$NAME" >> $GITHUB_ENV
              - run: |
                  if [[ "${{ matrix.arch }}" == "x64" ]]; then
                    build --for ${{ matrix.arch }} --to $FOLDER \
                      --suffix "a${SUFFIX}"
                  else
                    build --wrong
                  fi
                  cd sub && ../make.sh ${{ secrets.KEY }} | tee log
                  if python tools/get.py; then
                    echo fine
                  fi
        """;

    public static void Workflows(Action<string, object?, object?> equal)
    {
        string Said(string system, string text) => string.Join('\n', Workflow.Read(system, [("ci.yml", text)]).Commands.Select(c => $"[{c.Folder}] {c}"));
        equal("picks the right job and follows it", Said("windows-x64", Matrix), "[] build --for x64 --to out/paint_box --suffix a\n[sub] ../make.sh ${{ secrets.KEY }}\n[sub] python tools/get.py");
        equal("the same file for another system", Said("linux-x64", Matrix).StartsWith("[] sudo apt-get", StringComparison.Ordinal) || Said("linux-x64", Matrix).StartsWith("[] apt-get", StringComparison.Ordinal), true);
        equal("nothing for this system", Said("windows-x64", "jobs: { a: { runs-on: macos-latest, steps: [{ run: make }] } }"), "");
        Hints msys = Workflow.Read("windows-x64", [("a.yml", """
            jobs:
              win:
                runs-on: windows-latest
                strategy: { matrix: { sys: [ { name: clang64, repo: clang-x86_64 } ] } }
                steps:
                - uses: actions/setup-dotnet@v5
                  with: { dotnet-version: 9.0.x }
                - uses: msys2/setup-msys2@v2
                  with:
                    msystem: ${{ matrix.sys.name }}
                    install: mingw-w64-${{ matrix.sys.repo }}-gtk4 git
                    pacboy: "gcc:p make:"
            """)]);
        equal("MSYS2's system", msys.Msystem, "clang64");
        equal("MSYS2's packages", string.Join(' ', msys.Packages), "mingw-w64-clang-x86_64-gtk4 git mingw-w64-clang-x86_64-gcc");
        equal("a version", msys.Setup["dotnet"], "9.0.x");
        equal("today's names", string.Join(' ', Msys2.Complete("mingw-w64-x86_64-gcc mingw-w64-x86_64-cmake make mingw-w64-x86_64-libtre-git")), "mingw-w64-ucrt-x86_64-gcc mingw-w64-ucrt-x86_64-libtre-git mingw-w64-ucrt-x86_64-pkgconf mingw-w64-ucrt-x86_64-gettext-tools");
        equal("nothing to get", Msys2.Complete("").Count, 0);
        equal("cd", Workflow.Join("a/b", "../c/./d"), "a/c/d");
        equal("cd out of the project", Workflow.Join("a", "../../x"), "../x");
    }

    public static void Types(Action<string, object?, object?> equal, Action<string, Action> refused)
    {
        const string godot = "config_version=5\n[application]\nconfig/name=\"Paint Box\"\nconfig/features=PackedStringArray(\"4.7\", \"Forward Plus\")\n";
        BuildEntry entry = Work(new()
        {
            ["project.godot"] = godot, ["export_presets.cfg"] = "[preset.0]\nname=\"Linux\"\nplatform=\"Linux\"\n[preset.1]\nname=\"Win 64\"\nplatform=\"Windows Desktop\"\n", ["brushes/a.png"] = "", ["LICENSE.txt"] = "",
            [".github/workflows/release.yml"] = """
                env: { NAME: box }
                jobs:
                  windows:
                    runs-on: ubuntu-latest
                    steps:
                    - run: |
                        mkdir -p build/$NAME-win
                        godot --headless --export-release "Win 64" ./build/$NAME-win/$NAME.exe
                        cp -R ./brushes ./build/$NAME-win
                        cp LICENSE.txt build/$NAME-win/license.txt
                        cp -R ./made/later ./build/$NAME-win
                        cp -R brushes /somewhere/else
                """,
        });
        equal("Godot's version", entry.Tools["godot"] + entry.Tools["godot-templates"], "4.74.7");
        equal("Godot's preset", entry.Steps[1].Run, "{godot} --headless --path \".\" --export-release \"Win 64\" \"{out}/paint-box.exe\"");
        equal("what the project's script copies along", string.Join('|', entry.Keep), "brushes|LICENSE.txt -> license.txt");
        equal("a preset that's there stays", entry.Write, null);
        entry = Work(new() { ["game/project.godot"] = godot });
        equal("a project in a folder, without presets", entry.Steps[0].Run + string.Join(' ', entry.Write!.Keys), "{godot} --headless --path \"game\" --importinstead: game/export_presets.cfg");
        entry = Work(new() { ["project.godot"] = godot, ["export_presets.cfg"] = "[preset.0]\nname=\"Web\"\nplatform=\"Web\"\n" });
        equal("presets for other systems only", $"{entry.Write!.Keys.Single()} {entry.Steps[1].Run.Contains("Windows Desktop")}", "instead: export_presets.cfg True");
        refused("Godot 3", () => Work(new() { ["project.godot"] = "config_version=4\n" }));
        refused("Godot with C#", () => Work(new() { ["project.godot"] = godot.Replace("Forward Plus", "C#") }));

        const string package = """{ "productName": "Paint Box", "scripts": { "start": "electron .", "dist:mac": "npm run pack && electron-builder --mac", "dist:win": "npm run a && npm run b && electron-builder -w && node x.js && electron-builder" }, "devDependencies": { "electron": "^40.0.0", "electron-builder": "VERSION" } }""";
        entry = Work(new() { ["package.json"] = package, ["package-lock.json"] = "{ \"node_modules/electron\": { \"version\": \"40.1.2\" }, \"node_modules/electron-builder\": {\n\t\"version\": \"26.15.7\" } }" });
        equal("Electron: only what comes before packing", string.Join('|', entry.Steps.Take(2)), "npm run a|npm run b");
        equal("Electron: its own version", entry.Files["electron"].From.EndsWith("/v40.1.2/electron-v40.1.2-win32-x64.zip", StringComparison.Ordinal), true);
        equal("Electron: keeps the icon where it can", entry.Steps[2].MayFail && entry.Steps[3].Otherwise && entry.Steps[2].Run.EndsWith("-c.win.signExecutable=false", StringComparison.Ordinal), true);
        const string locked = "{ \"node_modules/electron\": { \"version\": \"40.1.2\" }, \"node_modules/electron-builder\": { \"version\": \"26.15.7\" } }";
        const string split = """{ "scripts": { "build": "tsc", "dist:win": "electron-builder --win" }, "devDependencies": { "electron": "^40.0.0", "electron-builder": "26" } }""";
        equal("Electron: what's built before packing, although packing doesn't say so", Work(new() { ["package.json"] = split, ["package-lock.json"] = locked }).Steps[0].Run, "try: npm run build");
        equal("Electron: but not if that's the packing itself", Work(new() { ["package.json"] = split.Replace("tsc", "electron-builder"), ["package-lock.json"] = locked }).Steps[0].Run.Contains("electron-builder/cli.js"), true);
        string Unix(string script) => Work(new() { ["package.json"] = package.Replace("npm run a &&", script + " &&"), ["package-lock.json"] = locked }).Tools.GetValueOrDefault("w64devkit", "none");
        equal("scripts that count on Linux get what they need, and others don't", string.Join(' ', new[] { "rm -rf build", "cp -r a b", "mkdir -p out", "npm run a", "shx rm -rf build", "rimraf build", "npm run confirm -rf" }.Select(Unix)), "any any any none none none none");
        equal("Electron: older ones", Work(new() { ["package.json"] = package, ["package-lock.json"] = "{ \"node_modules/electron\": { \"version\": \"40.1.2\" }, \"node_modules/electron-builder\": { \"version\": \"26.4.0\" } }" }).Steps[2].Run.EndsWith("signAndEditExecutable=false", StringComparison.Ordinal), true);
        const string classic = "# yarn lockfile v1\n\n\nelectron-builder@^26.0.0:\n  version \"26.15.7\"\n\nelectron-to@1:\n  version \"9.9.9\"\n\nelectron@^40.0.0:\n  version \"40.1.2\"\n";
        entry = Work(new() { ["package.json"] = package.Replace("npm run b && ", "yarn b && yarn "), ["yarn.lock"] = classic });
        equal("Electron with yarn", $"{string.Join('|', entry.Get.Concat(entry.Steps.Take(2)))} {entry.Tools["yarn"]} {entry.Tools.ContainsKey("pnpm")}", "yarn install --frozen-lockfile --ignore-scripts --ignore-engines --non-interactive|npm run a|yarn b 1^ False");
        equal("its own version of Electron", entry.Files["electron"].From.Contains("/v40.1.2/") && entry.Steps[2].Run.EndsWith("-c.win.signExecutable=false", StringComparison.Ordinal), true);
        entry = Work(new() { ["package.json"] = package, ["yarn.lock"] = "# This file is generated\n\n__metadata:\n  version: 10\n  cacheKey: 10c0\n\n\"electron@npm:^40.0.0\":\n  version: 40.1.2\n  resolution: \"electron@npm:40.1.2\"\n" });
        equal("a newer yarn", $"{string.Join('|', entry.Get)} {entry.Tools["yarn"]} {entry.Files["electron"].From.Contains("/v40.1.2/")}", "try: yarn install --immutable --mode=skip-build|or: yarn install --mode=skip-build 4^ True");
        equal("and one in between", Work(new() { ["package.json"] = package, ["yarn.lock"] = "__metadata:\n  version: 6\n  cacheKey: 8\n\n\"electron@npm:^40.0.0\":\n  version: 40.1.2\n" }).Tools["yarn"], "3^");
        const string locks = "lockfileVersion: '9.0'\n\nimporters:\n\n  .:\n    devDependencies:\n      electron:\n        specifier: ^40.0.0\n        version: 40.1.2\n      electron-builder:\n        specifier: ^26.0.0\n        version: 26.15.7(electron@40.1.2)\n\npackages:\n\n  electron-builder@26.15.7:\n    hasBin: true\n\n  electron@40.1.2:\n    hasBin: true\n";
        entry = Work(new() { ["package.json"] = package.Replace("npm run", "pnpm").Replace("electron-builder -w", "pnpm electron-builder -w"), ["pnpm-lock.yaml"] = "---\n" + locks });
        equal("Electron with pnpm", $"{string.Join('|', entry.Get.Concat(entry.Steps.Take(2)))} {entry.Tools["pnpm"]} {entry.Tools.ContainsKey("yarn")} {entry.Scripts}", "pnpm install --frozen-lockfile --ignore-scripts|pnpm a|pnpm b 11^ False npm rebuild *");
        equal("and its own version of it", entry.Files["electron"].From.Contains("/v40.1.2/") && entry.Steps[2].Run.EndsWith("-c.win.signExecutable=false", StringComparison.Ordinal), true);
        string Pnpm(string lockfile, string more = "") => Work(new() { ["package.json"] = package[..^1] + $", {more} \"x\": 1 }}", ["pnpm-lock.yaml"] = lockfile }).Tools["pnpm"];
        equal("the pnpm that a project was made with", string.Join(' ', Pnpm(locks, "\"packageManager\": \"pnpm@10.2.0\","), Pnpm(locks, "\"packageManager\": \"pnpm@12.2.0\","), Pnpm(locks, "\n  \"pnpm\": { \"overrides\": {} },"),
            Pnpm("lockfileVersion: '6.0'\n\npackages:\n\n  /electron@40.1.2:\n    x: 1\n"), Pnpm("lockfileVersion: 5.4\n\npackages:\n\n  /electron/40.1.2:\n    x: 1\n")), "10^ 11^ 10^ 8^ 7^");
        string Named(string name) => TypeBook.Bundled.Work(Made(new() { ["package.json"] = package.Replace("Paint Box", name), ["package-lock.json"] = "\"node_modules/electron\": { \"version\": \"40.1.2\" }" }, "https://example.com/someone/paint-box"), "windows-x64").Name;
        equal("a name that no folder can have, and one in numbers", $"{Named("\u30DA\u30A4\u30F3\u30C8")}, {Named("\\u0050aint \\u0042ox")}", "paint-box, Paint Box");
        refused("Electron without a list of its parts", () => Work(new() { ["package.json"] = package }));

        entry = Work(new()
        {
            ["Tests/Tests.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\"><OutputType>Exe</OutputType>", ["src/PaintBox/PaintBox.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\">\n<OutputType>WinExe</OutputType>\n<TargetFramework>net9.0-windows</TargetFramework>",
            ["PaintBox.Android/PaintBox.Android.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\">\n<OutputType>Exe</OutputType>\n<TargetFramework>net9.0-android</TargetFramework>", ["src/PaintBox.Server/PaintBox.Server.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\">\n<OutputType>Exe</OutputType>",
            ["src/Lib/Lib.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\">", [".github/workflows/build.yml"] = """
                jobs:
                  win:
                    runs-on: windows-latest
                    steps:
                    - run: dotnet publish src/PaintBox -c Release -p:Themes=all -p:Version=${{ github.ref }} -o publish/bin
                    - run: cp docs/icon.ico publish/share/
                """, ["docs/icon.ico"] = "",
        });
        equal(".NET: the program, not its tests", entry.Steps[0].Run, "dotnet publish \"src/PaintBox/PaintBox.csproj\" -c Release -r win-x64 --self-contained true --no-restore -m:1 -o \"{out}/bin\" -p:Themes=all");
        equal(".NET: its version, or the next one there is", entry.Tools["dotnet"], "9.0^");
        equal(".NET: no MSYS2 unless it's asked for", entry.Tools.ContainsKey("msys2"), false);
        equal(".NET: what goes next to \"bin\"", string.Join('|', entry.Keep), "docs/icon.ico -> share/icon.ico");
        refused("the old .NET", () => Work(new() { ["A/A.csproj"] = "<Project ToolsVersion=\"15.0\"><OutputType>WinExe</OutputType>" }));

        const string cmake = "cmake_minimum_required(VERSION 3.1)\noption(PB_WERROR \"\" ON)\nproject(pb)\n";
        entry = Work(new() { ["CMakeLists.txt"] = cmake });
        equal("CMake with Microsoft's compiler", entry.Tools.ContainsKey("msvc") && entry.Set["CC"] == "cl" && entry.Steps[0].Run.EndsWith(" -DPB_WERROR=OFF", StringComparison.Ordinal), true);
        equal("CMake: installing may fail", entry.Steps[2].MayFail, true);
        entry = Work(new()
        {
            ["CMakeLists.txt"] = cmake, [".github/workflows/w.yml"] = """
                jobs:
                  w:
                    runs-on: windows-latest
                    steps:
                    - uses: msys2/setup-msys2@v2
                      with: { msystem: MINGW64, install: "mingw-w64-x86_64-SDL2 mingw-w64-x86_64-gcc base-devel" }
                    - run: cmake -G "Unix Makefiles" -DCMAKE_BUILD_TYPE=Release -DWITH_WEBP=ON -DENABLE_TESTS=ON -DVER="${{ steps.a.outputs.b }}" ..
                    - run: cmake -DWITH_WEBP=ON -DENABLE_TESTS=ON -DENABLE_GUI=OFF -DLAF_BACKEND=none ..
                """,
        });
        equal("CMake with MSYS2", entry.Tools["msys2"], "mingw-w64-x86_64-SDL2 mingw-w64-x86_64-gcc");
        equal("CMake: the project's own choices", entry.Steps[0].Run.EndsWith(" -DPB_WERROR=OFF -DWITH_WEBP=ON", StringComparison.Ordinal), true);

        entry = Work(new() { ["SConstruct"] = "BoolVariable('werror', 'x', True)", ["Makefile"] = "release:\n\tscons $(JOBS) mode=release\n", [".github/workflows/w.yml"] = "jobs: { w: { runs-on: windows-latest, steps: [{ uses: msys2/setup-msys2@v2, with: { install: mingw-w64-x86_64-gcc } }, { run: make release }] } }" });
        equal("SCons with MSYS2", entry.Steps[0].Run, "scons -j{jobs} mode=release werror=no");
        entry = Work(new() { ["SConstruct"] = "", [".github/workflows/w.yml"] = "jobs:\n  w:\n    runs-on: windows-latest\n    steps:\n    - run: |\n        if python ./misc/install_sdk.py; then\n          echo x\n        fi\n        python misc/download_b.py\n        python misc/other.py\n        scons\n" });
        equal("SCons: the project's own downloads", string.Join('|', entry.Get), "python ./misc/install_sdk.py|python misc/download_b.py");

        refused("nothing it knows", () => Work(new() { ["README.md"] = "hello" }));
        // Whatever a project writes into its files, it only ever fills in a blank.
        equal("quotes can't end a word", TypeBook.Bundled.Work(Made(new() { ["project.godot"] = godot, ["export_presets.cfg"] = "name=\"a' --script evil 'b\"\nplatform=\"Windows Desktop\"" }), "windows-x64").Builds["windows-x64"].Steps[1].Run.Contains("evil"), true);
        equal("nor start another", Runner.Words(TypeBook.Bundled.Work(Made(new() { ["project.godot"] = godot, ["export_presets.cfg"] = "name=\"a{version}\"\nplatform=\"Windows Desktop\"" }), "windows-x64").Builds["windows-x64"].Steps[1].Run)[5], "Windows Desktop");
        equal("license: the one named first", Made(new() { ["LICENSE"] = "GNU GENERAL PUBLIC LICENSE\nVersion 2, June 1991\n use the GNU Lesser General Public License instead" }).License, "GPL 2");
        foreach (ProjectType type in TypeBook.Bundled.All())
            foreach (string tool in type.Builds.Values.SelectMany(b => b.Tools.Keys)) equal($"{type.Name} needs a known tool: {tool}", Toolbox.Catalog.ContainsKey(tool), true);
    }

    public static void Small(Action<string, object?, object?> equal, string temp)
    {
        Step step = "try: in \"a b/c\": cmake --install x";
        equal("a step with everything", $"{step.MayFail}|{step.Folder}|{step.Command}", "True|a b/c|cmake --install x");
        step = "or: in a: b";
        equal("another way", $"{step.MayFail}|{step.Otherwise}|{step.Folder}|{step.Command}", "False|True|a|b");
        step = "make install: all";
        equal("a plain step", $"{step.MayFail}|{step.Folder}|{step.Command}", "False||make install: all");
        equal("a link to a page", RecipeBook.Link("http://www.github.com/a/b/tree/main/c?x=1"), "https://github.com/a/b");
        equal("GitLab, with groups", RecipeBook.Link("gitlab.com/a/b/c/-/releases"), "https://gitlab.com/a/b/c");
        equal("not a link", RecipeBook.Link("hello there"), null);
        equal("only a site", RecipeBook.Link("https://github.com/a"), null);
        equal("a password in it", RecipeBook.Link("https://me:secret@github.com/a/b"), null);
        equal("how alike", Finder.Alike("godot.windows.editor.x86_64", "godot") > Finder.Alike("tests", "godot"), true);

        string program = Path.Combine(temp, "program");
        File.WriteAllBytes(program, [1, .. "pipe-long"u8, 0, 2]);
        Toolbox.Patch(program, "pipe-long", "pipe");
        equal("a text in a program", Convert.ToHexString(File.ReadAllBytes(program)), Convert.ToHexString([1, .. "pipe"u8, 0, 0, 0, 0, 0, 0, 2]));
        bool refused = false;
        try { Toolbox.Patch(program, "pipe-long", "pipe"); } catch (Problem) { refused = true; }
        equal("but not in another program", refused, true);

        // A program that only loads its libraries once it runs, and a library that needs one more than the project knows.
        string built = Path.Combine(temp, "loads later"), tool = Path.Combine(temp, "a tool"), system = Path.Combine(temp, "a system");
        foreach ((string file, string[] needs) in new[] { ("loads later/bin/app.exe", (string[])["kernel32.dll"]), ("loads later/bin/gtk.dll", ["kernel32.dll", "Pango.dll", "tray.dll"]), ("loads later/lib/loader.dll", ["gtk.dll", "webp.dll"]), ("a tool/pango.dll", ["fribidi.dll", "api-ms-win-core.dll"]), ("a tool/fribidi.dll", []), ("a tool/webp.dll", ["gtk.dll"]), ("a tool/other.dll", []), ("a system/kernel32.dll", []) })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(temp, file))!);
            File.WriteAllBytes(Path.Combine(temp, file), Program64(needs));
        }
        if (!OperatingSystem.IsWindows()) File.Move(Path.Combine(tool, "pango.dll"), Path.Combine(tool, "Pango.dll")); // Only Windows doesn't care.
        equal("reads what a library needs", string.Join('|', Imports.Lacking(Path.Combine(built, "bin", "gtk.dll"), Path.Combine(built, "bin"), system)), "Pango.dll|tray.dll");
        List<string> log = [];
        Builder.Complete(built, Path.Combine(built, "bin", "app.exe"), [tool], system, log.Add);
        equal("what they need comes along, and what that needs", string.Join('|', Files.List(built).Select(f => f.Replace('\\', '/').ToLowerInvariant()).Order(StringComparer.Ordinal)), "bin/app.exe|bin/fribidi.dll|bin/gtk.dll|bin/pango.dll|bin/webp.dll|lib/loader.dll");
        equal("and nothing twice", log.Count, 3);
        equal("names of libraries, in both kinds of writing", string.Join('|', Imports.Mentioned([1, 0, .. "SDL3.dll"u8, 0, 0, 0, .. System.Text.Encoding.Unicode.GetBytes("lib-a.dll"), 0, 0, 7])), "SDL3.dll|lib-a.dll");
        HashSet<string> lost = [];
        Msys2.Lost(@"error: ""T:\msys2-1\msys64\clang64\bin\libx-5.dll"" and T:/msys2-1/msys64/clang64/../clang64/bin/a.exe", lost);
        equal("files that MSYS2 doesn't have", string.Join('|', lost), "clang64/bin/libx-5.dll|clang64/bin/a.exe");

        string Why(params string[] lines)
        {
            Reason reason = new();
            foreach (string line in lines) reason.Hear(line);
            return reason.Text;
        }
        equal("CMake's reason", Why("-- Found x", "CMake Warning at a", "  nothing", "", "CMake Error at CMakeLists.txt:12 (find_package):", "  By not providing \"FindQt6.cmake\"", "  it can't be found.", "", "  More.", "error: later"), "By not providing \"FindQt6.cmake\" it can't be found.");
        equal("the compiler's reason", Why("[1/2] cl a.cpp", "a.cpp(3): warning C4100: x", "a.cpp(4): error C2065: 'y': undeclared identifier", "b.cpp(1): error C1: z"), "a.cpp(4): error C2065: 'y': undeclared identifier");
        equal("no reason", Why("compiling error.cpp", "0 errors"), "");

        // Which of a build's programs is the one?
        string folder = Path.Combine(temp, "finder");
        byte[] exe = new byte[4096];
        exe[0] = (byte)'M'; exe[1] = (byte)'Z'; exe[0x3C] = 0x80;
        void Put(string name, int size, bool window)
        {
            byte[] file = [.. exe, .. new byte[size]];
            file[0x80 + 92] = (byte)(window ? 2 : 3);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, name))!);
            File.WriteAllBytes(Path.Combine(folder, name), file);
        }
        Put("bin/paint-box.exe", 1000, true);
        Put("bin/paint-box-tests.exe", 900_000, false);
        Put("bin/gen.exe", 500_000, false);
        Put("CMakeFiles/3/paint-box.exe", 5000, true);
        File.WriteAllText(Path.Combine(folder, "bin", "data.txt"), "");
        Directory.CreateDirectory(Path.Combine(folder, "bin", "obj")); // Godot keeps its compiled pieces there. Gigabytes of them.
        File.WriteAllText(Path.Combine(folder, "bin", "paint-box.pdb"), "");
        string[] files = [.. Files.List(folder)];
        equal("the one called like the project", Finder.Best(folder, files, ["Paint Box", "paint-box"], true), "bin/paint-box.exe");
        equal("if none is, the one with a window", Finder.Best(folder, files, ["other"], true), "bin/paint-box.exe");
        equal("no program at all", Finder.Best(folder, ["bin/data.txt"], ["x"], true), null);
        equal("its folder comes along, without the leftovers", string.Join('|', Finder.Around(folder, "bin/paint-box.exe", false).Select(Path.GetFileName).Order(StringComparer.Ordinal)), "data.txt|gen.exe|paint-box.exe");
        equal("it has files of its own", Finder.Furnished(folder, "bin/paint-box.exe"), true);
        File.WriteAllText(Path.Combine(folder, "bin", "main.obj"), "");
        File.WriteAllText(Path.Combine(folder, "bin", "a.dll"), "");
        equal("from a workbench, only the program and its libraries", string.Join('|', Finder.Around(folder, "bin/paint-box.exe", false).Select(Path.GetFileName)), "paint-box.exe|a.dll");
    }

    /// <summary>The least of a 64-bit Windows program: its headers, and the table with the libraries it needs.</summary>
    static byte[] Program64(params string[] needs)
    {
        byte[] file = new byte[1024 + needs.Sum(n => n.Length + 1)];
        void Put(int at, int value, int size = 4) { for (int i = 0; i < size; i++) file[at + i] = (byte)(value >> 8 * i); }
        Put(0, 0x5A4D, 2); Put(0x3C, 0x40); Put(0x40, 0x4550); Put(0x44, 0x8664, 2); Put(0x46, 1, 2); Put(0x54, 0xF0, 2); // One section, and how long the next part is.
        Put(0x58, 0x20B, 2); Put(0x58 + 120, 512); // Where the table is.
        const int section = 0x58 + 0xF0;
        Put(section + 8, file.Length); Put(section + 12, 512); Put(section + 16, file.Length - 512); Put(section + 20, 512);
        int name = 1024;
        for (int i = 0; i < needs.Length; i++)
        {
            Put(512 + i * 20 + 12, name);
            System.Text.Encoding.ASCII.GetBytes(needs[i]).CopyTo(file, name);
            name += needs[i].Length + 1;
        }
        return file;
    }
}
