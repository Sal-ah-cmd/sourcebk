# SourceBK

Builds programs from their source code on your own PC and keeps them up to date. For open-source software that has no ready-made download, or where you want your own build.

You paste a link. SourceBK gets the tools, builds the program in a sandbox, tests it, and puts it in your Start menu. New versions go in by themselves.

## What works now

This is the first stage of the plan: the engine and the light window.

- Builds anything that has a recipe. Three come with it: Aseprite, Furnace and Pixelorama.
- Pick any version, go back to the one before in seconds, or stay on one.
- Checks for new versions every few hours through Windows' own scheduler. Nothing runs in between.
- Light, dark and your own themes.
- Takes over an Aseprite that Aseprite Updater built, with its settings.

It can't work out the steps for a link without a recipe yet. That's next.

## What protects you

- Every build is locked into its own folder by Windows (an AppContainer), without internet. It can't read your files or another program's.
- Steps are never handed to a command prompt. They're split into words and started directly.
- Tools and extra files are only used if their SHA-256 is the expected one. Tools are checked again before every build.
- A new version has to pass a small test and a Defender scan before it replaces the old one. The old one stays.
- New releases wait three days before they go in by themselves.

What it can't do: once installed, a program runs with your rights, like any other. Only build projects you trust.

## A recipe

A recipe is a text file in `recipes/` that says how one program is built.

| Part | Meaning |
|---|---|
| `source`, `versions` | Where the code is, and which releases this recipe fits, such as `1.3.14+` |
| `read` | Values to read from files in the source |
| `options` | Choices for the user, and what each adds to a step |
| `tools` | What's needed: `msvc`, `clang`, `cmake`, `ninja`, `godot`, `godot-templates` |
| `files` | Extra downloads, each with its fingerprint |
| `get` | Steps that only download. The only ones with internet |
| `steps` | The build |
| `keep`, `start` | What to keep, and what to start |
| `check` | A small job the finished program has to manage |

Steps can use `{source}`, `{build}`, `{out}`, `{files}`, `{sample}`, `{temp}`, `{version}` and `{jobs}`.

## The parts

| Folder | What's in it |
|---|---|
| `src/SourceBK.Engine` | Everything except the window. New kinds of sources, build places and destinations plug in here |
| `src/SourceBK.App` | The window, and the check in the background |
| `src/SourceBK.Cli` | The `sourcebk` command |
| `tools` | Builds our own Ninja, with two small changes that Windows' sandbox needs, and a stand-in for Git, which can't start in there |
| `installer` | The installer, and a script that tries it out |
| `tests` | Checks for the engine, and a program that clicks through the window and takes pictures |

## Making a release

Updates for SourceBK itself have to be signed with a key that only you have. Until there is one, a copy doesn't update itself.

1. Once: `sourcebk key sourcebk.pem`. Keep that file and its password in your password manager and on a USB stick, never on GitHub. Put the line it prints into `SelfUpdate.cs`, together with the address of the releases.
2. Run the Installer workflow and download the result.
3. `sourcebk sign SourceBK-Setup.exe 0.2.0 sourcebk.pem`, then upload the three files as a release.
