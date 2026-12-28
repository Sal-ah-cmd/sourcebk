# SourceBK

Builds programs from their source code on your own PC and keeps them up to date. For open-source software that has no ready-made download, or where you want your own build.

You paste a link. SourceBK gets the tools, builds the program in a sandbox, tests it, and puts it in your Start menu. New versions go in by themselves.

## What works now

The engine and the light window.

- Builds three programs from tested recipes: Aseprite, Furnace and Pixelorama.
- Works the steps out by itself for a link that has no recipe. See below for how well that goes.
- Pick any version, go back to the one before in seconds, or stay on one.
- Checks for new versions every few hours through Windows' own scheduler. Nothing runs in between.
- Light, dark and your own themes.
- Takes over an Aseprite that Aseprite Updater built, with its settings.

## Links without a recipe

SourceBK looks at the project's own files: what kind of project it is, and how its build scripts on GitHub build it for Windows. It knows Godot 4, Electron with npm, .NET, CMake and SCons, the last two with Microsoft's compiler or with MSYS2. The result is marked "Not tried yet" and can be wrong. It's worked out again for every new version.

Tried on GitHub's Windows machines in December 2026, with nothing but the link:

| Program | Uses | Result |
|---|---|---|
| Pixelorama 1.2.5 | Godot | Runs |
| Material Maker 1.8 | Godot | Runs |
| Blockbench 5.2.4 | Electron | Runs |
| Pinta 3.1.2 | .NET with MSYS2 | Runs |
| Goxel 0.15.1 | SCons with MSYS2 | Runs |
| LibreSprite 1.3 | CMake with MSYS2 | Runs, but calls itself "1.2-dev (local build)" |
| Furnace 0.6.8.3 | CMake | Runs, without the demo songs its recipe brings along |
| Godot 4.8 | SCons | Runs. Took almost two hours on two processor cores |
| ArmorPaint | its own build tool | Not recognized |
| TrenchBroom | CMake with vcpkg | Doesn't build |
| Tiled | Qbs | Not recognized |

SourceBK was adjusted until those worked, so they flatter it. Of six others that it had never seen, osu! and SolveSpace ran right away, and draw.io after one more general fix. ScreenToGif and ImageGlass don't build, and Marble has a file whose name Windows doesn't allow. So expect about half.

It can't do these yet: projects without releases, Godot 3 and Godot with C#, Electron with yarn or pnpm, vcpkg, Qt, Rust, Go and Python.

## What protects you

- Every build is locked into its own folder by Windows (an AppContainer). It can't read your files or another program's.
- Building has no internet. Some projects have a step before it that gets their parts, for example from npm or NuGet. That one has internet, and can run scripts from the project, but in the same locked folder.
- Steps are never handed to a command prompt. They're split into words and started directly.
- Tools are only used if their SHA-256 is the one written down in SourceBK, and are checked again before every build. Libraries from MSYS2 are checked by their makers' signature, and Electron by the SHA-256 its makers publish.
- A new version has to pass a Defender scan before it replaces the old one, and a small test if its recipe has one. The old one stays.
- New releases wait three days before they go in by themselves.

What it can't do: once installed, a program runs with your rights, like any other. Only build projects you trust. That goes twice for links without a recipe: nobody has looked at those.

## A recipe

A recipe is a text file in `recipes/` that says how one program is built.

| Part | Meaning |
|---|---|
| `source`, `versions` | Where the code is, and which releases this recipe fits, such as `1.3.14+` |
| `read` | Values to read from files in the source |
| `options` | Choices for the user, and what each adds to a step |
| `tools` | What's needed: `msvc`, `clang`, `cmake`, `ninja`, `scons`, `python`, `node`, `dotnet`, `godot`, `godot-templates`, or `msys2` with a list of its packages |
| `files` | Extra downloads, each with its fingerprint |
| `write` | Small files the project should have but doesn't |
| `get` | Steps that download parts. The only ones with internet |
| `steps` | The build. `try: ...` may fail, `or: ...` only runs if the one before it did, `in folder: ...` runs in a folder of the project |
| `keep`, `start` | What to keep, as `folder` or `folder -> new name`, and what to start. Without `start` SourceBK looks for the program |
| `check` | A small job the finished program has to manage |

`sourcebk steps <link>` prints the recipe that SourceBK worked out for a link. That's a good start for one of your own.

Steps can use `{source}`, `{build}`, `{out}`, `{files}`, `{sample}`, `{temp}`, `{version}` and `{jobs}`.

## A kind of project

The files in `types/` describe the kinds of projects SourceBK recognizes. Each is a recipe with blanks, such as `<preset>`, and says where to find what goes into them: `in` is a file of the project, or `@commands`, `@packages` and others for what its build scripts on GitHub say. `find` is a regular expression. If a value can't be found, the project is of another kind, unless there's an `or`, or an `else` that says why it can't be built.

## The parts

| Folder | What's in it |
|---|---|
| `src/SourceBK.Engine` | Everything except the window. New kinds of sources, build places and destinations plug in here |
| `src/SourceBK.App` | The window, and the check in the background |
| `src/SourceBK.Cli` | The `sourcebk` command |
| `types` | The kinds of projects it recognizes |
| `tools` | What builds need to run in Windows' sandbox: our own Ninja with two small changes, a stand-in for Git, and helpers for Node.js and SCons |
| `installer` | The installer, and a script that tries it out |
| `tests` | Checks for the engine, a program that clicks through the window and takes pictures, and a script that builds links without their recipes |

## Making a release

Updates for SourceBK itself have to be signed with a key that only you have. Until there is one, a copy doesn't update itself.

1. Once: `sourcebk key sourcebk.pem`. Keep that file and its password in your password manager and on a USB stick, never on GitHub. Put the line it prints into `SelfUpdate.cs`, together with the address of the releases.
2. Run the Installer workflow and download the result.
3. `sourcebk sign SourceBK-Setup.exe 0.2.0 sourcebk.pem`, then upload the three files as a release.
