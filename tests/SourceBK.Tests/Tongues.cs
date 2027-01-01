using SourceBK;

/// <summary>Projects in Rust, Go and Python: what's built, with which tool, and what isn't taken from a project.</summary>
static class Tongues
{
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }
    static Recipe Work(Dictionary<string, string> files, string link = "https://example.com/someone/finder") => TypeBook.Known.Work(Guesses.Made(files, link), "windows-x64");

    public static void Kinds(Action<string, object?, object?> equal)
    {
        const string package = "[package]\nname = \"finder\"\ndescription = \"Finds things\"\n", locked = "version = 4\n\n[[package]]\nname = \"finder\"\nversion = \"1.0.0\"\n";
        string Path(Recipe recipe) => recipe.Builds["windows-x64"].Steps[0].Run.Split(' ')[3];
        Recipe plain = Work(new() { ["Cargo.toml"] = package, ["Cargo.lock"] = locked, ["src/main.rs"] = "" });
        BuildEntry build = plain.Builds["windows-x64"];
        equal("a program in Rust", (plain.Type, plain.Summary, build.Tools["rust"], build.Tools.ContainsKey("msvc"), build.Tools.ContainsKey("cmake")), ("Rust", "Finds things", "any", true, false));
        equal("its steps", string.Join('|', build.Get.Concat(build.Steps)), "cargo fetch --locked|cargo install --path . --root {out} --locked --offline --no-track --force --jobs {jobs}");
        equal("nothing is set that it doesn't need", (build.Set.ContainsKey("RUSTC_BOOTSTRAP"), build.Set.ContainsKey("CMAKE_GENERATOR")), (false, false));
        equal("one of several parts", Path(Work(new() { ["Cargo.toml"] = "[workspace]\nmembers = [\"crates/*\"]\n", ["Cargo.lock"] = locked, ["crates/core/Cargo.toml"] = "[package]\nname = \"core\"\n", ["crates/core/src/lib.rs"] = "", ["crates/finder-cli/Cargo.toml"] = package, ["crates/finder-cli/src/main.rs"] = "", ["docs/Cargo.toml"] = package, ["docs/src/main.rs"] = "" })), "crates/finder-cli");
        equal("one that names its main part", Path(Work(new() { ["Cargo.toml"] = "[workspace]\nmembers = [\"*\"]\ndefault-members = [\n  \"finder-term\"\n]\n", ["Cargo.lock"] = locked, ["finder-load/Cargo.toml"] = package, ["finder-load/src/main.rs"] = "", ["finder-term/Cargo.toml"] = package, ["finder-term/src/main.rs"] = "" })), "finder-term");
        equal("one that says where it begins", Path(Work(new() { ["Cargo.toml"] = package + "\n[[bin]]\nname = \"finder\"\npath = \"core/start.rs\"\n", ["Cargo.lock"] = locked, ["core/start.rs"] = "", ["tools/x/src/main.rs"] = "", ["tools/x/Cargo.toml"] = package })), ".");
        equal("a library isn't a program", Said(() => Work(new() { ["Cargo.toml"] = package, ["Cargo.lock"] = locked, ["src/lib.rs"] = "" })).Contains("Cargo.toml"), true);
        equal("without a list of its parts", Said(() => Work(new() { ["Cargo.toml"] = package, ["src/main.rs"] = "" })).Contains("Cargo.lock"), true);
        string Rust(string toolchain, string more = "") => Work(new() { ["Cargo.toml"] = package, ["Cargo.lock"] = locked + more, ["src/main.rs"] = "", ["rust-toolchain.toml"] = toolchain }).Builds["windows-x64"].Tools["rust"];
        equal("the version it asks for, or the next one that's there", (Rust("[toolchain]\nchannel = \"1.82.0\"\n"), Rust("[toolchain]\nchannel = \"stable\"\n"), Toolbox.Has("rust", "1.82^", "windows-x64"), Toolbox.Has("rust", "1.79", "windows-x64"), Toolbox.Has("rust", "1.999^", "windows-x64")), ("1.82^", "any", true, true, true));
        equal("a part that newer versions don't build anymore", Rust("", "\n[[package]]\nname = \"time\"\nversion = \"0.3.28\"\n"), "1.79");
        equal("one that's made with unfinished features", Work(new() { ["Cargo.toml"] = package, ["Cargo.lock"] = locked, ["src/main.rs"] = "", ["rust-toolchain"] = "nightly-2026-01-01" }).Builds["windows-x64"].Set["RUSTC_BOOTSTRAP"], "1");
        equal("a Tauri app says that it can't be built yet", Said(() => Work(new() { ["package.json"] = "{}", ["src-tauri/tauri.conf.json"] = "{}", ["src-tauri/Cargo.toml"] = package, ["src-tauri/src/main.rs"] = "", ["Cargo.lock"] = locked })).Contains("Tauri"), true);

        const string mod = "module example.com/someone/finder\n\ngo 1.25\n\nrequire (\n\tgithub.com/spf13/cobra v1.8.0\n\tgithub.com/mattn/go-sqlite3 v1.14.0 // indirect\n)\n";
        Recipe go = Work(new() { ["go.mod"] = mod, ["main.go"] = "package main\n\nfunc main() {}\n", ["gen.go"] = "//go:build ignore\n\npackage main\n" });
        equal("a program in Go", (go.Type, go.Builds["windows-x64"].Steps[0].Run, go.Builds["windows-x64"].Set["CGO_ENABLED"], go.Builds["windows-x64"].Tools.ContainsKey("w64devkit")),
            ("Go", "go build -trimpath -buildvcs=false -p {jobs} -ldflags \"-s -w -X main.version={version}\" -o {out}/finder.exe .", "0", false));
        equal("one with its programs in a folder", Work(new() { ["go.mod"] = mod, ["lib.go"] = "package finder\n", ["cmd/other/main.go"] = "package main\n", ["cmd/finder/main.go"] = "package main\n" }).Builds["windows-x64"].Steps[0].Run.EndsWith(" ./cmd/finder", StringComparison.Ordinal), true);
        BuildEntry fyne = Work(new() { ["go.mod"] = mod.Replace("github.com/spf13/cobra v1.8.0", "fyne.io/fyne/v2 v2.5.0"), ["main.go"] = "package main\n" }).Builds["windows-x64"];
        equal("one with windows, and with parts in C", (fyne.Set["CGO_ENABLED"], fyne.Tools.GetValueOrDefault("w64devkit"), fyne.Steps[0].Run.Contains("-H=windowsgui")), ("1", "any", true));
        equal("one whose pages nobody has built", Said(() => Work(new() { ["go.mod"] = mod, ["main.go"] = "package main\n", ["frontend/package.json"] = "{}", ["frontend/dist/.gitkeep"] = "" })).Contains("pages"), true);
        equal("with its pages among its files, it's fine", Work(new() { ["go.mod"] = mod, ["main.go"] = "package main\n", ["frontend/package.json"] = "{}", ["frontend/dist/index.html"] = "" }).Type, "Go");
        equal("a library in Go isn't a program", Said(() => Work(new() { ["go.mod"] = mod, ["lib.go"] = "package finder\n" })).Length > 0, true);

        const string project = "[project]\nname = \"finder\"\ndescription = \"Finds things\"\nrequires-python = \">=3.9\"\n\n[project.scripts]\nfinder = \"finder.cli:main\"\n";
        Recipe python = Work(new() { ["pyproject.toml"] = project, ["finder/cli.py"] = "" });
        equal("a program in Python", (python.Type, python.Summary, python.Builds["windows-x64"].Tools["python"], string.Join('|', python.Builds["windows-x64"].Steps)),
            ("Python", "Finds things", "any", "python-program ask {files}/python {out}|online: python-program more {files}/python {out}|python-program wheel {files}/python {out}|online: python-program parts {files}/python {out}|python-program pack {files}/python {out}"));
        string For(string wanted) => Work(new() { ["pyproject.toml"] = project.Replace(">=3.9", wanted), ["finder/cli.py"] = "" }).Builds["windows-x64"].Tools["python"];
        equal("the version of Python it can be used with", (For(">=3.9,<3.13"), For(">=3.10, <3.14"), For("==3.11.*"), For(">=3.9,<4"), For("~=3.12.0")), ("3.12", "3.13", "3.11", "any", "3.12"));
        foreach (string version in new[] { "3.11", "3.12", "3.13", "3.14" }) equal($"Python {version} is there", Toolbox.Has("python", version, "windows-x64"), true);
        equal("only a script", Work(new() { ["main.py"] = "import tkinter\n", ["requirements.txt"] = "pillow==11.0\n" }).Builds["windows-x64"].Steps[^1].Run, "python-program pack {files}/python {out} \"main.py\" \"finder\"");
        equal("a project that only has its settings for tools in there", Said(() => Work(new() { ["pyproject.toml"] = "[tool.black]\nline-length = 100\n", ["finder/x.py"] = "" })).Length > 0, true);
    }

    /// <summary>What a Cargo.lock names, from a made up crates.io. Nothing else may get in.</summary>
    public static void Parts(Action<string, object?, object?> equal, string temp)
    {
        equal("the step that SourceBK does itself", (Crates.Does(new("cargo fetch --locked")), Crates.Does(new("cargo build"))), (OperatingSystem.IsWindows(), false));
        ProgramFolder folder = new Home(temp).Program("demo");
        const string Print = "checksum = \"3d7dda693251331fe851acc565fc7f24fb29a10877bf8d108b635cf34159b735\"\n";
        Files.Write(Path.Combine(folder.Source, "Cargo.toml"), "[package]\nname = \"demo\"\n");
        void Lock(string source, string more = Print) => Files.Write(Path.Combine(folder.Source, "Cargo.lock"), $"version = 4\n\n[[package]]\nname = \"demo\"\nversion = \"1.0.0\"\n\n[[package]]\nname = \"part\"\nversion = \"1.2.3\"\nsource = \"{source}\"\n{more}");
        string Get() => Said(() => Crates.Get(folder, new GitSource(new Toolbox(new Home(temp), "windows-x64")), path => path, _ => { }, _ => { }, default));
        equal("without a list", Get(), Lang.Build.NoLock);
        Lock("registry+https://evil.example.org/index");
        equal("a part from a place that nobody knows", Get(), Lang.Build.OddPart("part", "registry+https://evil.example.org/index"));
        Lock("git+ssh://git@example.com/x/y#0123456789012345678901234567890123456789", "");
        equal("or over a way that isn't safe", Get().Length > 0, true);
        Lock("registry+https://github.com/rust-lang/crates.io-index", "");
        equal("a part without a fingerprint", Get(), Lang.Build.OddPart("part", "1.2.3"));
        Files.Write(Path.Combine(folder.Source, "Cargo.lock"), "version = 4\n\n[[package]]\nname = \"demo\"\nversion = \"1.0.0\"\n");
        equal("one that needs nothing", Get(), "");
        equal("Cargo looks only in there", File.ReadAllText(Path.Combine(folder.Downloads, "cargo", "config.toml")).Contains("replace-with = \"here\""), true);
    }
}
