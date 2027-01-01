# SourceBK

Builds programs from their source code on your own PC and keeps them up to date. For open-source software that has no ready-made download, or where you want your own build. If the makers do publish a finished program, you can choose that instead.

You paste a link, or pick a zip or a folder. SourceBK gets the tools, builds the program in a sandbox, tests it, and puts it in your Start menu. New versions go in by themselves.

## What works now

Six pages with a sidebar: Library, Projects, Updates, Building, Plugins and Settings.

- Projects: add the folder of something you're making, and SourceBK keeps the programs it needs at the right versions. See below.
- Collections: your own groups of programs in the sidebar. You fill them, or they fill themselves, for example with everything you haven't opened in three months.
- Library: search, filters for category, tag, kind and status, groups, sorting, and three ways to show it. Every program has a menu.
- A program's page has seven tabs: how it's doing, its versions, how it's built, your own icon, how it starts, its files and its log.
- Your own icon: drop in a picture, and it shows in the library, on the shortcuts and in the program file. It stays through updates and going back, and the original is one press away. See below for where it can't go in.
- Adding a program says who keeps it, since when, and what stands out about that. `sourcebk look <link>` does the same in a terminal.
- A program's settings are saved before each update and can be put back. After going back a version, SourceBK offers the settings from back then.
- Updates: everything that's newer than what you have, in one place, with how long each takes.
- Watch list: hear about the releases of a project without having it. See below.
- History: what SourceBK changed on your PC, and when, with undo. See below.
- Building: one program at a time, and the others wait in line. While one is being compiled, the source of the next one is downloaded.
- For every program whose makers publish a finished one, you choose: your own build, or their download. You can switch later. See below.
- Your own files in place of a program's, such as its splash screen, and your own changes to its code. Both stay through updates. See below.
- Before a program is opened, SourceBK looks whether its files are still what was installed. See below.
- Any program with windows can be locked in. Then it only gets to its own files and the folders you pick. See below.
- "What's new" shows what a version's makers wrote about it, before it goes in. If they wrote nothing, it shows what was changed in the code.
- If a version you have is on the public list of known security problems, SourceBK says so, and the version that ends it doesn't wait. See below.
- Storage and tools, in the settings: what every program and tool takes up, clearing build files, removing single tools, and a space limit. When the limit is reached, the build files that have gone unused the longest are cleared, and never anything else. SourceBK says so when its drive has less than 5 GB left.
- Uninstalling asks what goes and what stays. What you picked for a program and your icon can be kept for when you add it again. A program's own settings and files you saved in its folder only go if you tick them, and then to the Recycle Bin.
- The first start asks where everything should go and offers the tested recipes. It can be any folder on a drive of this PC that uses NTFS, and only you get into it.
- Light goes without all that and shows just the one program. A switch in the settings brings the library in.
- Builds three programs from tested recipes: Aseprite, Furnace and Pixelorama.
- Works the steps out by itself for anything that has no recipe. See below for how well that goes.
- When a build fails, it shows the step, what that said and what could help, and you can change the steps yourself. "Copy report" makes a short text about it without your name or folders. See below.
- Builds from a project's releases, its newest code, a link to a zip, a zip on this PC, or a folder.
- Pick any version, a branch or one exact commit, go back to the one before in seconds, or stay on one. "A branch or commit" takes a name or the link of its page. So does the box for adding a program.
- Add a fix before it's released: paste the link of a pull request, and SourceBK puts it on top of the version you have. See below.
- Two versions side by side: "Keep both" next to a version builds it as a program of its own, with its own name and shortcut.
- Four ways to install: normal, portable, just to try, or as a zip for another PC. See below.
- A new version is started once in the sandbox before it replaces the one you have, and one that keeps closing by itself is noticed. See below.
- What you have can be built again without the internet, also when its project is gone. See below.
- Your own categories and tags for every program. A project's own come from its files, if they say what it's for. Categories can be moved, colored, hidden and renamed.
- Command line tools work in every terminal, and a build that only makes files is fine, too. See below.
- If a build makes a file that another program opens, you pick that program once for all files of its kind. See below.
- Plugins teach it more, and what only some people need is in one. Each can be switched off or removed, and you can add others from a folder or a zip. See below.
- Web apps: programs made of pages open in your browser, and only on this PC. See below.
- Browser extensions, add-ons for Godot, Blender, Krita, Aseprite, VS Code, Obsidian and Kodi, and fonts. For an extension, it shows what it may do, and asks before a new version may do more. See below.
- Before the first build, SourceBK says how long it takes and how much room it needs. While it builds, it shows how long each part took and, from the second build on, how much time is left.
- Any version can be skipped. The next one is offered again.
- A program can come from another address, go to another drive, and your whole library can go to another PC. See below.
- Checks for new versions every few hours through Windows' own scheduler. Nothing runs in between. Updates can wait for the night or until you're away, and big downloads wait while you're on a phone's hotspot. See below.
- Light, dark and your own themes. Windows' high contrast mode comes before all of them.
- The installer has three types: Light, Full and Custom.

## Where the source comes from

| You add | What it builds | When it builds again |
|---|---|---|
| A link to a project in Git | Its newest release. Without any releases, or if you say so, its newest code | A new release after three days. Newer code once a week at most, and also only after three days |
| A link to a zip or tar.gz | The file behind the link | When the file has changed, after three days |
| A zip or tar.gz on this PC | A copy of it, which SourceBK keeps | When there's a newer file in its place and you press "Update now" |
| A folder on this PC, or a file such as `project.godot` in it | A copy of the folder. The folder itself is only read | When something in it has changed and you press "Update now", or by itself if you turn that on |

What earlier builds have left in a folder isn't copied: `.git`, `node_modules`, `.godot`, `bin` and `obj` next to a .NET project, and folders CMake built in. Neither are links that lead out of it. The next build only compiles what has changed.

Other kinds of archives, such as .7z and .tar.xz, have to be unpacked first. A Git link means the project's main branch, unless it's the link of a branch, a commit or a release. The link of a pull request adds its project, and then shows what the request would change.

## Links without a recipe

SourceBK looks at the project's own files: what kind of project it is, and how its build scripts on GitHub build it for Windows. It knows Rust, Go, Python, .NET, Electron, Godot 4, CMake and SCons, the last two with Microsoft's compiler or with MSYS2, and web apps, browser extensions, add-ons and fonts. Projects in JavaScript can use npm, yarn or pnpm. Plugins can add others. The result is marked "Not tried yet" and can be wrong. It's worked out again for every new version.

Tried on GitHub's Windows machines in December 2026, with nothing but the link, and opened without any of the tools that those machines have:

| Program | Uses | Result |
|---|---|---|
| Pixelorama 1.2.5 | Godot | Runs |
| Material Maker 1.8 | Godot | Runs |
| Blockbench 5.2.4 | Electron | Runs |
| Pinta 3.1.2 | .NET with MSYS2 | Runs since 0.10.0. Before that, it only did on a PC that happened to have some of its libraries |
| Goxel 0.15.1 | SCons with MSYS2 | Runs |
| LibreSprite 1.3 | CMake with MSYS2 | Runs, but calls itself "1.2-dev (local build)" |
| Furnace 0.6.8.3 | CMake | Runs, without the demo songs its recipe brings along |
| Godot 4.8 | SCons | Runs. Took almost two hours on two processor cores |
| ArmorPaint | its own build tool | Not recognized |
| TrenchBroom | CMake with vcpkg | Doesn't build |
| Tiled | Qbs | Not recognized |

SourceBK was adjusted until those worked, so they flatter it. Of six others that it had never seen, osu! and SolveSpace ran right away, and draw.io after one more general fix. ScreenToGif and ImageGlass don't build, and Marble has a file whose name Windows doesn't allow. So expect about half.

Of four Godot projects without releases that it had never seen, Starter Kit City Builder and Godot-GameTemplate built from their newest code right away and ran, and GDQuest's 3D Characters built after one more general fix. The fourth, Metroidvania System, is an add-on with a demo game around it. Since 0.15.0, SourceBK takes it for that.

Of projects that use yarn or pnpm, YouTube Music and Heroic Games Launcher run, and the extensions Stylus, Violentmonkey and ChatHub were built, all after more general fixes. Ferdium, LosslessCut, Web Clipper, GitLens and Tabby don't build, and neither did any of the three that it had never seen: FreeTube, i18n Ally and Iconify for VS Code. Expect less than half here. LosslessCut only lacks a file that a script of its own downloads, so a step for that is all it needs.

Rust, Go and Python came with 0.17.0. These were built from nothing but their link, and either open a window or answer in a terminal:

| Language | Built |
|---|---|
| Rust | Lapce, Halloy and Ludusavi, which have windows, and ripgrep, bat, Typst, Zola, zoxide, broot and the command line part of Czkawka |
| Go | lazygit, fzf, Hugo, rclone, croc, Glow, yq, K9s and age |
| Python | yt-dlp, beets, HTTPie, Streamlink, Black, buku, gallery-dl, spotDL and MkDocs |

Most of them needed a general fix first, so they flatter it. Of ten that it had never seen when everything above was in place, yq, K9s, age, gallery-dl, spotDL and Yazi were built right away, and MkDocs after one more fix. Yazi needs a real terminal, which the test doesn't have, so nobody has seen it run yet. Atuin and Difftastic build since 0.18.0. They use links between their own folders, which became text files before, and now copies take their place. File Browser can't, because its pages have to be built first, and SourceBK says so. GitUI needs Perl, Helix downloads more with Git while it's being built, and Syncthing has a build tool of its own. A project in Python has to say what it's started with, or have a `main.py`, and all of its parts have to be there as finished packages for Windows. Tauri apps are recognized, but not built yet.

Web apps came with 0.18.0. SVGOMG, drawDB, Mermaid Live Editor, IT Tools, Maputnik, reveal.js and 2048 were built from nothing but their link, and their pages show in Chrome. CyberChef, Excalidraw, Squoosh, Piskel and Penrose don't build: the first two stop at their own build tools, the next two need older ones, and Penrose has a file whose name Windows doesn't allow. So expect about half here, too. HedgeDoc needs a server of its own, and SourceBK doesn't run those.

Large projects in Rust take their time: Halloy and Ludusavi took about 14 minutes on four processor cores.

Of six Game Boy games, uCity and Back to Color were built. Geometrix, big2small and Aevilia need older tools than SourceBK has or knows about, and libbet needs a Python library.

It can't do these yet: Godot 3 and Godot with C#, vcpkg, Qt, Tauri, and anything in Java.

Of what isn't a program, these were built from nothing but their link: the extensions Dark Reader, Vimium, Privacy Badger, Refined GitHub, Buster and Saka Key, the Godot add-ons Dialogue Manager, Dialogic 1.5.1, GUT and Phantom Camera, Screencast Keys and BlenderGIS for Blender, godot-tools for VS Code, and the fonts Pixelify Sans, JetBrains Mono, Lexend, Space Mono and Monocraft. SourceBK was adjusted until those worked, too. Of seven that it had never seen, Beehave, Red Hat's fonts and League Spartan were built right away, and Hide Files on GitHub after one more general fix. uBlock Origin, DeArrow and Error Lens weren't. Neither were Stylus, SponsorBlock, Return YouTube Dislike, Terrain3D, Inter and Source Code Pro. So here, too, expect about half.

Windows keeps what's in its sandbox from `NUL`, the place for output that nobody wants. Rust, Go and Python can't do without it, so builds with those get a stand-in that only they see. All other builds still go without, and a build script of theirs that writes to `NUL` fails. None of the programs above need it.

## What protects you

- Every build is locked into its own folder by Windows (an AppContainer). It can't read your files or another program's.
- Building has no internet. Some projects have a step before it that gets their parts, for example from npm or NuGet. That one runs in the same locked folder, and it only gets to sites that are known for such packages: npm's, NuGet's, Go's, PyPI for Python, and GitHub for what comes from there. Everything else is refused. If a build wants to go anywhere else, SourceBK names the site and asks. You can allow it for that one program, and take it back on its Build tab.
- For Rust, there's no such step. SourceBK gets the parts itself, each with the fingerprint that the project's `Cargo.lock` names, and the build has no internet at all. For Python, only finished packages are downloaded, because anything else could run something while it's online. If the project doesn't name exact versions, none goes in that came out in the last three days. `pip` also refuses a list that asks for another source, a folder or a link.
- Packages from npm can bring scripts that run as soon as they're downloaded, and that's how most attacks through them spread. Those stay off. If a build fails and some of its packages have such scripts, SourceBK names them and asks. What you allow is one version of them. A newer one is asked about again.
- Steps that SourceBK worked out by itself don't change unseen. If a new version would run another command or download from another place, nothing of it runs until you've seen what's different. A new number, such as a newer Electron, doesn't count.
- SourceBK remembers what each release pointed to when it first saw it. If that changes, the release isn't built until you say so.
- Steps are never handed to a command prompt. They're split into words and started directly.
- Tools are only used if their SHA-256 is the one written down in SourceBK, and are checked again before every build. Libraries from MSYS2 are checked by their makers' signature, and Electron by the SHA-256 its makers publish.
- A new version has to pass a Defender scan before it replaces the old one, then a small test if its recipe has one, and it's started once in the sandbox. The old one stays.
- If you go back to an older version and it has to be built again, that starts clean. Nothing that the newer one left behind gets into it.
- What git knows about a project lies outside the folder a build may write to, and links that a build leaves behind are removed before SourceBK works in that folder again. Up to 0.6.0 that wasn't so: a hostile project could leave commands behind that ran without the lock at its next update. If you use an older version, update.
- When you add something from GitHub, GitLab or Codeberg, SourceBK asks that site about it. It tells you if the project is less than 30 days old, is somebody's copy, has moved, has a name that most people know from another project, or has a release that was changed after it came out. For other sites, it only looks at the link. If it couldn't ask, it says so. Small projects' names are looked up on GitHub for that, names from your own servers never.
- Before a new version is built, it asks again who the project belongs to. If that's someone else now, nothing of it is downloaded until you say so.
- Before each update, a program's settings are saved, and the last five are kept. SourceBK finds them by the program's name in AppData and shows you where, and you can pick another folder. Caches, files over 20 MB and what's over 100 MB in total stay out, and it says how many files that were. Settings in the registry aren't saved.
- No version of SourceBK goes out before a hostile project (`tests/hostile`) has tried to break out of it. It goes for documents, saved passwords, the clipboard, the screen, the internet, other programs and what starts with Windows, and it leaves traps for the next update. The same attacks then run without the lock, to prove that they work at all.
- GitHub shows commits from anyone's copy of a project under the address of the project itself. So a link to a commit can look right and lead to a stranger's code. SourceBK asks GitHub and GitLab whether the commit is part of the project, and says so if it isn't, or if it couldn't find out.
- A pull request can be written by anyone, and changed by them at any time. SourceBK shows who made it, whether the project has accepted it, and every line it changes, and then only ever builds exactly that. It puts the lines in itself, never outside the source folder, through a link or into what belongs to Git, and says if the change also touches how the program is built.
- New releases wait three days before they go in by themselves. New code in a branch does, too, and goes in once a week at most.
- Zips are opened with care: nothing in one can end up outside its folder or be written through a link. A folder of yours is only read, and the build works on a copy that it can't leave.
- If you pick another folder for the library, it's closed to other people who use the PC, because Windows would let them change files there. OneDrive's folders, network drives and USB sticks are refused.
- Nothing is built while a drive is plugged in that Windows can't lock: USB sticks and other drives formatted as FAT32 or exFAT. The lock is made of Windows' own file permissions, and files on those drives have none. SourceBK names the drive and waits until it's unplugged. If one is plugged in while something is building, the build is frozen as soon as Windows reports the new disk, before it has a letter, and goes on afterwards. In the attack test nothing gets through in that moment, but that can't be promised for every PC. Updates in the background wait for the next check. You can let one build go on, or allow a drive for good, and then builds can reach it.
- Builds can't reach network drives and folders shared by other computers. That's tested, too.
- If that folder isn't there, for example because its drive isn't connected, SourceBK says so. It never starts over by itself.
- A project's `sourcebk.json` can come from anyone, so it's checked before anything in it is used: only links to projects, no folders, and nothing is downloaded from there before you've asked for it.
- A web app's helper can't be reached from your network, and only hands out the app's own files. It refuses every other name than the app's own, so that a website can't get in by pretending to be it.
- A plugin from someone else is only text. It can't run anything by itself, take the place of a tool or a kind of project that SourceBK has, or open sites for builds. Its tools need a fingerprint, and you see its steps before they run for the first time.
- A recipe from someone else can't name a folder on your PC as its source. Only you can pick one. The same goes for a library from another PC.

What it can't do: once installed, a program runs with your rights, like any other, unless you lock it in. Only build projects you trust. If a version turns out to have been hostile, uninstall the program and add it again instead of only updating it: what it left in its build folder could end up in the next version. That goes twice for links without a recipe: nobody has looked at those. A zip from a link also has no published fingerprint, so SourceBK can't tell whether it's the one its makers meant. The log has its SHA-256, in case you want to compare.

## Two versions, and ways to install

| Install | What you get |
|---|---|
| Normal | Shortcuts, and it opens its kinds of files |
| Portable | One folder without shortcuts or anything else in Windows. Copy it to a stick or another PC. SourceBK keeps the one in your library up to date, not its copies. With it come Microsoft's runtime libraries, if it needs them |
| Just to try | No shortcuts. Once you've opened and closed it, SourceBK removes it |
| Zip file | It's built and packed into your Downloads folder, without your settings. "Save as a zip" under Files does that for any program |

A second version and a portable program keep their settings in a folder called `settings` next to them, and begin with a copy of the ones you have. SourceBK knows how to tell that to Godot and Electron programs and to Aseprite. Other programs go on using your Windows profile, and SourceBK says so first. A portable program that has its own settings comes with a small script, "Start (its name).cmd". Start it with that on another PC. The shortcut of a second version goes through SourceBK, which passes the folder on. If you uninstall SourceBK and keep the programs, those shortcuts use the script instead.

A recipe can say how with `"own settings"`: `{ "start": "--user-data-dir={settings}" }` or `{ "set": { "APPDATA": "{settings}" } }`. Nothing else is allowed there.

A zip for another PC is for your own PCs. If you give it to someone else, the program's license applies. Aseprite's doesn't allow it.

## The makers' own download

When you add a program from GitHub, GitLab or Codeberg, SourceBK looks at what its makers publish there. If there's a finished program for your PC, "You get" lets you choose between your own build and theirs. The Build tab of a program changes it later. Your settings, icon and shortcuts stay, and "Go back" also works between the two. Projects that SourceBK can't build, such as those in Rust or Go, can be had this way, too.

A download is marked "not built here". What that means:

- You trust the PC of its makers and whoever can put files there, and not only the code that everyone can read.
- SourceBK compares the file with the SHA-256 that its site or its makers publish. GitHub does that for everything that was uploaded since the middle of 2025. If nobody publishes one, SourceBK says so. This finds a broken or swapped download. It doesn't find something bad that the makers themselves uploaded, knowingly or not.
- If another file takes the place of one that was published before, SourceBK asks you first.
- Defender scans it, and it's started once in the sandbox before it's installed. After that, it runs with your rights, like any other program.
- SourceBK marks it as a file from the internet, as a browser does. So Windows can ask before it opens the first time.

SourceBK goes by the names of the files to find the right one, and that can be wrong. Then pick another under "Which file". It takes zip and tar.gz files and single programs. It doesn't take installers (`setup.exe`, `.msi`), because those put files all over the PC, and it can't open .7z yet. `sourcebk makers <link>` shows what there is.

## Making a program your own

**Its files.** "Swap a file" on the Customize tab lists the program's files. Pick one, and then the one of yours that goes in its place. It has to be the same kind of file. Yours is kept apart from the program and put into every new version. The original is one press away. If a new version doesn't have that file anymore, SourceBK says so.

**Its code.** Many programs have their pictures and texts packed inside. Those can be changed in the source code, under "Your changes to the code" on the Build tab. "Edit" gives you a copy of the file in your editor: Visual Studio Code or Notepad++ if you have one of them, and otherwise Notepad. Save it and press "Build it with your changes". For a new version, SourceBK puts your change together with what the project has changed. If both changed the same lines, it asks you: sort it out in your editor, or build that version without your change. As long as a change isn't in the program yet, it isn't updated by itself.

Nobody checks what you change. The build is still locked in, but the program that comes out of it runs with your rights. Neither your files nor your changes, nor fixes that you've put on top, are in the file that takes a library to another PC. They're in the program's folder in your library, under `own`.

## A fix before it's released

Someone has fixed what bothers you, but the project hasn't released it yet, or hasn't even accepted it. "Add a fix" on the Versions tab takes the link of a pull request on GitHub or Codeberg, of a merge request on GitLab, or of a single commit. It shows who made it, whether the project has accepted it, and every line that it changes. "Add it and build" then puts exactly that on top of the version you have, and on top of every new one.

Once the project has the fix in a release, it drops off by itself. SourceBK sees that from the lines, and if those look different by now, it asks GitHub or GitLab. If a new version has changed the same places and doesn't have the fix, you're asked: build it without the fix, or stay on the version you have.

If whoever made the request changes it later, yours stays as it was. "Look for changes in it" shows the new one. Changes with pictures or other files that aren't text can't be added this way.

`sourcebk fix <program> <link>` does the same in a terminal.

Look at a fix before you add it. It's built in the sandbox like everything else, but afterwards it's a part of the program and can do what the program can.

## Projects you only watch

"Watch list" on the Updates page, or "Only watch it" when you look at a project, tells you about its new releases without having anything of it on your PC. For a project that never made a release, it tells you about the first one. Early versions and new code alone don't count. From there it's one press into your library. In a terminal it's `sourcebk watch <link>`.

## What SourceBK changed on your PC

"History" in the settings, and in the menu of every program, lists what was installed, updated and removed, whether you did that or SourceBK in the background, and what came with it: shortcuts, file types, commands, fonts, add-ons in other programs' folders, and the folders that a locked-in program may use. Each of those has an "Undo" as long as it's still the way SourceBK left it. That's a choice like any other, so it also holds for the next versions. An update can be undone as long as the version before is here, and settings that were put back can be swapped again for the ones they replaced.

It begins with version 0.19.0 and only you can see it: it's a file in your library's folder, and "Clear the history" empties it. `sourcebk history` shows it in a terminal.

## When updates are built

Anything you do by hand starts right away. In the background, updates wait:

- while something fills the screen, such as a film or a game, and while a laptop runs on battery,
- if you want that, until night, or until nobody has touched the mouse and keyboard for a few minutes,
- while a drive is plugged in that Windows can't lock,
- while this PC is online over a metered connection, if something has to be downloaded for them.

A phone's hotspot is only metered for Windows if you've told it so. SourceBK also recognizes iPhones by the addresses they hand out, and Android phones by what they tell Windows when it connects. That last part has only been tested with made-up answers, not with real phones. A build that you start by hand waits on such a connection, too, but there you can press "Download it anyway".

## Is it still what was installed?

A virus often hides in programs that are there already. So before SourceBK opens a program, it compares everything in it that can run with what was installed, and looks for libraries that turned up next to it. That takes less than a second for most programs, and about two for one with 400 MB. The background check does the same once a day, also for programs that you only open from the Start menu. If something is different, the program isn't opened, and you decide: put the right files back, or say that you know about it. Some programs update themselves, and then that's fine.

This finds changes, it doesn't stop them. A shortcut in the Start menu starts the program directly, so there the change is only noticed at the next check. And a virus that knows SourceBK could change what SourceBK remembers, too. A switch in the settings turns it off.

## Locked in

"Lock it in" on the Launch tab, or `sourcebk lock <program>`, opens a finished program in the same kind of sandbox that builds run in. From then on:

- It only gets to its own files, which it can't change, and to the folders that you add. In those it can read and change everything. It can put new files next to its own, because many programs keep their settings there.
- It can't go online unless you turn that on.
- It has a folder of its own that it takes for yours, with its settings and its documents. It begins with a copy of the settings it had. The folders you add show up in its documents, because it can't find its way to them otherwise. While it's open, Windows shows this folder as a drive, such as B:.
- A file that you open with it is let in as well, but nothing next to it. To save something next to it, add its folder.

Its shortcuts and file types go through SourceBK then. If you uninstall SourceBK and keep your programs, they open without the lock again.

What it doesn't do: the program is on your screen, so it can see what's on there and, while you work in it, what you copy. Windows' lock is made of file permissions, so files on drives without any, such as most USB sticks, are open to it. And not every program works like this. SourceBK shows whether it started well locked in when it was tried, but that doesn't say that everything in it works. Programs that keep their settings in the registry forget them. If something doesn't work, let it out again. Then it has its settings from before, also the ones next to it, and nothing that it put there meanwhile. That's kept for the next time you lock it in.

A few programs can't be started locked in at all, because Windows refuses their old-fashioned files. SourceBK notices when it tries them and says so before. And if you use the makers' own download, Windows asks before you open an unknown one for the first time. It doesn't ask if the program is locked in, because then SourceBK starts it. Defender still looks at it.

Command line tools can't be locked in yet.

## Known security problems

Once a day, the background check looks in two places:

- **What the makers say.** Projects on GitHub can publish security problems themselves, and which versions have them. SourceBK asks GitHub for that, as it does for new versions.
- **A public list.** [OSV](https://osv.dev) collects such reports for all projects. That's 250 MB, so a small list is made of it on the `known` branch of this repo, once a day. Every copy of SourceBK gets the same list and compares it on its own PC, so it tells nobody which programs you have.

If the version you use has one, SourceBK says so and shows what it's about. If the newest version doesn't have it, that one goes in without the usual wait of three days. A version that you picked yourself stays, but SourceBK still tells you. `sourcebk known` looks at once. A switch in the settings turns it off.

For small projects, hardly anyone reports such problems. So no warning doesn't mean that there's none. Records can also be wrong about versions, because people write them by hand. Only releases can be looked up, not the newest code of a project, and not the packages that a program was built with.

## What isn't a program with windows

**Command line tools.** If what was built is made for a terminal and shows no window when it's started for a try, SourceBK takes it for a command line tool. All of its commands go into one folder, `commands` in your library, and that folder goes to the end of your own `Path` in Windows. So they work in every terminal that you open from then on, and no command that you had before is replaced. If you have another one of the same name, that one still comes first, and SourceBK says so. What's in the folder are small stand-ins that start the real tool where it is and pass everything on. "Open terminal" opens one that knows them. When the last tool goes, so does the entry in `Path`. The names come from the project: one that calls its tool `python` puts a `python` into your terminals if you don't have one.

**Only files.** Some projects make no program, such as a library for other programs. Then you get a folder with what the build made, and "Open folder".

SourceBK can be wrong about this. "What it is" on the Customize tab, or `sourcebk kind <program>`, changes it.

**Web apps.** Browsers don't let pages do much when they're opened as files. So SourceBK hands them to your browser itself, from a small helper that takes about 9 MB and ends after twelve hours without a request, when you sign out, or when you press "Stop it". It answers only this PC, only under the app's own name, such as `http://svgomg.localhost:43451`, and only with the app's own files. Other websites can't read from it or show it inside themselves. What you save in a web app stays in your browser under that address, apart from every other one, and isn't in SourceBK's backups. Open it from SourceBK or the Start menu: a bookmark doesn't start the helper. The "Browser" tab, or `sourcebk web <program>`, has the address, and a switch that keeps the app off the internet. Your browser then refuses what its pages want to load or send. A link that you click still opens. Apps that need a server of their own aren't built.

**Files for another program.** Some builds make no program, but a file that one opens: a Java archive, a book, a game for an old console. The "Launch" tab, or `sourcebk open-with <program> <other>`, is where you pick what opens it, from your library or anywhere on this PC. It then opens all files of that kind. PDFs, pictures, music and the like open with what Windows has for them, unless you pick something else. If that program is from your library, you can lock it in. What it saves next to the file stays when a new version goes in.

**Browser extensions.** SourceBK builds them, or takes them as they are if nothing has to be built, and shows in plain words what they may do. No program is allowed to put an extension into your browser, so the first time is up to you. The "Browser" tab has the steps, with buttons that copy the address and the folder: open Chrome, Edge, Brave, Vivaldi or Opera at its page for extensions, turn on "Developer mode", click "Load unpacked", and pick the folder. "Developer mode" has to stay on, because the browser switches such extensions off without it. After that, new versions go in by themselves while the browser is closed, and it uses them from its next start. To know when that is, SourceBK looks in the browser's own list of extensions for its folder, and only for that. It changes nothing there.

An extension that you build yourself skips the store's review. So SourceBK asks you before a new version goes in that wants to be allowed more than the one you have, and shows what's new. Until you've agreed, the old one stays.

Firefox only keeps extensions that Mozilla has signed. You can load your own there, but only until you close it.

**Add-ons for other programs.** It knows those for Godot, Blender, Krita, Aseprite, VS Code, Obsidian and Kodi, and a plugin can add more. The "Places" tab, or `sourcebk places <add-on>`, shows where one goes: into the Godot projects or Obsidian vaults you pick, into the folder that Blender, Krita, Aseprite or Kodi have for them, or into VS Code through its own command. Blender, Krita, Aseprite, Kodi and VS Code are found by themselves, also the ones that SourceBK built. A new version goes to every place where the old one is. If there's one already that didn't come from SourceBK, it stays until you say "Replace it", and then goes into the Recycle Bin. Uninstalling takes the add-on out of every place. Files that you added there stay, and ones of it that you changed go into the Recycle Bin. You turn it on in the program itself, and SourceBK says where. An add-on runs with the rights of the program it's in. No lock is around it, and there's no list of what it may do.

Godot add-ons with parts in C++ can't be built yet, and neither can extensions for VS Code that don't bring the tool that packs them.

**Fonts.** Built from what they were drawn in (.glyphs, .designspace or .ufo) with fontmake, or taken as finished if the project only has those. They're installed for you alone, without administrator rights, and every program that you start from then on has them. If Windows has one of the same name from somewhere else, that one stays. The "Preview" tab shows every style with a text of yours. Fonts made with FontForge, FontLab or a project's own scripts aren't built, only taken as finished.

## Projects

Something you're making can depend on the exact versions of the programs you make it with. Add its folder on the Projects page, or with `sourcebk projects add <folder>`, and put those programs on its list. From then on, an update doesn't replace them. If a newer version is out, SourceBK offers to put it next to the one you have.

The list is a small text file, `sourcebk.json`, in the project's own folder:

```json
{
  "sourcebk": 1,
  "programs": {
    "godot": { "version": "4.8", "from": "https://github.com/godotengine/godot" },
    "blockbench": { "version": "5.2+", "from": "https://github.com/JannisX11/blockbench" }
  }
}
```

"4.8" is that version and its fixes, such as 4.8.1, and "5.2+" that one or any newer. If you take the folder to another PC and add it there, "Get what's missing" finds the same versions. It first shows where each one comes from, what stands out about that, and its steps. Nothing is added or built before you say so, because a list can come from anyone.

Files from Godot, draw.io and Tiled say which version they were made with. SourceBK reads that and offers to put it on the list. A plugin can teach it others, with `made with` in its `plugin.json`.

SourceBK writes nothing else into your folder, and leaves a list alone that it can't read. What others have added to it stays. If the folder isn't there, for example because its drive isn't, its programs stay as they are. Only programs from a link can be on a list. What you picked for them, such as your own steps, isn't in it.

## How long it takes, and how much room

For the tested recipes and most kinds of projects, SourceBK knows from tests on a PC with four processor cores. For anything else it says that it doesn't know. Yours can be faster or slower, and a large project of the same kind takes longer than the ones that were tested. Once you've built a few programs, it knows how fast your PC is and says that for new ones, too. From a program's second build on, it goes by how long the last one took. The time that's left comes from the build before, and later on from how quickly this one gets on.

## When things go wrong

**A build fails.** The program's page shows how far it got, what the failed step said, and what could help, if that's something SourceBK knows: a tool that's missing, which it can add, or a step that wanted the internet. It's still there after a restart. "Edit steps", also on the Build tab, opens everything as text: tools, commands that download, commands that build, variables, and the program to open. What you change is checked before it's saved, stays for new versions, and can be taken back. A step with `online:` in front has internet although it isn't one that downloads. It only gets to sites that are known for packages, and to those you allow. If SourceBK doesn't recognize a project at all, "Write the steps yourself" starts with empty boxes. `sourcebk steps <program> own <file>` does the same from a terminal.

"Copy report", or `sourcebk report <program>`, makes a text for the project's makers: the program, its version, the step, and its last lines. Your user name, your folders, your PC's name and mail addresses are taken out. Read it before you send it all the same, because a build can say other things that you'd rather keep to yourself.

**Linked folders on another drive.** Projects in several pieces link those to each other. On some drives, Windows doesn't let anything in its sandbox do that. In our tests it always worked on the drive with Windows, and on others only on some PCs. If that's why a build failed, SourceBK says so.

**A new version doesn't start.** Every new version is started once before it goes in: in the sandbox, without internet, on a screen that nobody sees, and with an empty folder for its settings. It's watched until it has shown a window for three seconds, or for ten seconds without one. If it crashes or ends with an error, it gets a second try. If the version you have does better in the same place, the new one isn't installed, and SourceBK asks you. "Use it anyway" installs it. If both do badly, it says nothing, because some programs don't like the sandbox. If a library is missing, the version you have doesn't matter, because then it can't start anywhere. A program that plays music when it starts can be heard for that moment. This only shows that a program starts. It doesn't show that it works, or that it's safe.

**A new version keeps closing.** Windows writes down each crash, also of programs that were started from the Start menu. SourceBK looks there every five minutes while its window is open, and with every check in the background. After the second crash within seven days it offers the version before, unless that one crashed as often. If you go back, the bad version isn't offered again, but the next one is. Programs that catch their own crashes don't show up in Windows' log. SourceBK only notices those if you opened them from its window and that's still open. A program that hangs isn't noticed.

**The project is gone.** The source of the version you have and of the one before stays on this PC, and clearing build files doesn't touch it. `sourcebk build <program> again` and "Build it again" use that and download nothing. If the project's server says that there's nothing at its address anymore, SourceBK tells you once, and says so on the program's page. There's nothing to update from then. A project that gets parts from npm or NuGet needs the internet again for those once its build files were cleared. Of a folder on your PC, there's only the copy that was built in, and clearing build files removes it.

**You use a version from before 0.15.0.** From 0.7.0 to 0.14.0, almost no build got anywhere while Chrome was open, and probably the same with other programs that lock parts of themselves in the way Chrome does. Its log ends right after the first step, without a reason. Windows had put the sandbox on the same hidden screen as the browser's own locked parts, and nothing in the sandbox may use that one. Update, or close the browser before you build.

**You go back to an older SourceBK.** Its files say in which way they're written. If a newer SourceBK has ever written them in another way, an older one leaves the whole library alone and says so, instead of losing what it doesn't know about. That starts with 0.12.0. Older ones don't look.

**Windows blocks it.** Smart App Control, a part of Windows 11, blocks programs without a signature, and that's everything you build. If it's on, SourceBK says so before the first build. It never changes the setting.

## Moving things

**To another address.** For a project that moved, or a copy that someone else keeps going: "Change the address" on the program's page, or `sourcebk point <program> <link>`. Its name, icon, shortcuts, settings and everything you picked stay, and so does the version you use until one from the new address is built. A program with a tested recipe is built with the same steps from there. "Work them out anew" is for when the project has changed too much for that. The new address is checked like one you add, and whoever keeps it decides what you get from then on, so look at what SourceBK says about it. "Go back to the old address" undoes it, with the last version from there if it's still on this PC.

**To another drive.** "Move it" on the program's page, or `sourcebk move <program> D:`. It goes into a folder called `SourceBK programs` that only you get into. Every file is compared after it was copied, and the old ones go only once all of it has arrived. Shortcuts and file types follow. A program that's pinned to the taskbar has to be pinned again. Only drives that are built in and use NTFS or ReFS are offered. What you picked, your icon and the saved settings stay in the library. If the drive isn't there, SourceBK says so and builds nothing for that program meanwhile. If Windows gave it another letter, "Look again" finds it.

**To another PC.** "Save your library" in the settings, or `sourcebk export <file>`, makes one small file with how each program is built and what you picked for it. The other PC builds them again. Programs from a folder or zip on this PC stay here, and so do files you put next to a program. The programs' own settings only come along if you say so. Then keep the file to yourself, because it has no password and settings can hold sign-ins. On the other PC, settings only go into folders that are called like the program, never over ones that are there already, and nothing goes in that Windows would start, such as programs, scripts for Windows and shortcuts. Each address is checked the way it is when you add a program, and whatever you allowed on this PC, you're asked again. All the same, only bring in a file that you made yourself: a program from it is built from the address it says, and then runs like any other. And some programs run scripts from their own settings.

## Your own icon

SourceBK makes all the sizes Windows uses from one picture (PNG, JPG, WEBP, BMP or ICO, not SVG yet). It adds them to the program file as a new part at its end and leaves the rest of the file as it was built. The original file is kept next to it, in `.sourcebk.originals`, and comes back byte for byte.

Some program files stay as they are: those their makers signed, and those that carry data of their own at the end. Then only the shortcuts and the library show your icon, and SourceBK says why. A program can also check its own file and refuse to start. For that there's a switch, "Also in the program itself".

`sourcebk icon <program> <file.ico>` does the same from a terminal, and `sourcebk icon <program> original` undoes it.

## Plugins

A plugin is a folder of text files. Nothing in it runs by itself. SourceBK comes with three, and the "Plugins" page, or `sourcebk plugins`, switches each on or off, removes it or puts it back:

| Plugin | What's in it |
|---|---|
| Tested programs | The steps for Aseprite, Furnace and Pixelorama |
| Add-ons for other programs | How to build them, and where each program looks for them |
| Console games | How to build Game Boy games, and the files that games for consoles come in |

What you've built with one goes on working while it's off, but can't be updated. You can add others from a folder or a zip. SourceBK shows what's in one and where it gets things from before it goes in. Getting one from a link, and keeping it up to date by itself, comes later. So do plugins that are programs of their own. If you take your library to another PC, plugins that you've added stay behind, so add them there again.

| File | Meaning |
|---|---|
| `plugin.json` | `name`, `about`, `by` and `number`, `opens` with kinds of files and what they're called, such as `{ ".novel": "novels" }`, and `hosts` with programs that add-ons are for. `"plugin": 1` comes first |
| `recipes/` | Recipes, see below |
| `types/` | Kinds of projects, see below |
| `tools.json` | Tools that those need, written like the ones in `src/SourceBK.Engine/tools.json` |

A host has an `id`, a `name`, its `program`, the file `with` which an add-on is recognized, `called` to find its name in there, and the `place` it goes to, such as `{appdata}/Kodi/addons`. If add-ons go into a folder of the user's instead, `mark` names a file or folder that's in there. `plugins/add-ons` has examples.

## A recipe

A recipe is a text file that says how one program is built. SourceBK's own are in `plugins/tested/recipes`.

| Part | Meaning |
|---|---|
| `source`, `versions` | Where the code is, and which releases this recipe fits, such as `1.3.14+` |
| `read` | Values to read from files in the source |
| `options` | Choices for the user, and what each adds to a step |
| `tools` | What's needed: `msvc`, `clang`, `cmake`, `ninja`, `scons`, `rust`, `go`, `python`, `node`, `pnpm`, `yarn`, `dotnet`, `godot`, `godot-templates`, `w64devkit` (Make, GCC and the small tools that scripts from Linux count on), or `msys2` with a list of its packages |
| `files` | Extra downloads, each with its fingerprint |
| `write` | Small files the project should have but doesn't |
| `get` | Steps that download parts, with internet |
| `sites` | Sites that those need besides the ones their tools get packages from, such as `cdn.example.com` |
| `scripts` | One step that runs the scripts those parts bring. Left out until the user has agreed to exactly this step. If it ends with ` *`, which parts those are is filled in after the download, as with yarn and pnpm |
| `steps` | The build, without internet. `online: ...` has it, `try: ...` may fail, `or: ...` only runs if the one before it did, `in folder: ...` runs in a folder of the project |
| `goes to` | For an add-on: the `id` of the program it's for, such as `blender` or `obsidian` |
| `keep`, `start` | What to keep, as `folder` or `folder -> new name`, and what to start. Without `start` SourceBK looks for the program |
| `check` | A small job the finished program has to manage |

`sourcebk steps <link>` prints the recipe that SourceBK worked out for a link. That's a good start for one of your own.

Steps can use `{source}`, `{build}`, `{out}`, `{files}`, `{sample}`, `{temp}`, `{version}`, `{jobs}` and `{strict}`, which is `true` as long as `scripts` is left out.

## A kind of project

The files in `types/` describe the kinds of projects SourceBK recognizes. Each is a recipe with blanks, such as `<preset>`, and says where to find what goes into them. `kind` says what comes out of it, if that isn't a program, and `goes to` which program an add-on is for: `in` is a file of the project, or `@commands`, `@packages` and others for what its build scripts on GitHub say. `find` is a regular expression. If a value can't be found, the project is of another kind, unless there's an `or`, or an `else` that says why it can't be built. `first` is a list of ways to find it, of which the first one that fits counts, and `if` says which other values it's for. What several kinds share is in `types/shared`, and `with` brings it in.

## The parts

| Folder | What's in it |
|---|---|
| `src/SourceBK.Engine` | Everything except the window. New kinds of sources, build places and destinations plug in here |
| `src/SourceBK.Engine/Lang.cs` | Every text that people see. A test makes sure that none is written anywhere else |
| `src/SourceBK.App` | The window, and the check in the background |
| `src/SourceBK.Cli` | The `sourcebk` command |
| `types` | The kinds of projects it recognizes |
| `plugins` | The plugins that come with it |
| `tools` | What builds need to run in Windows' sandbox: our own Ninja with two small changes, a stand-in for Git, the way out for downloads, the stand-in for command line tools, and helpers for Node.js, Python, Rust and SCons |
| `installer` | The installer, and scripts that try it out and attack it |
| `tests` | Checks for the engine, a program that clicks through the window and takes pictures, and a script that builds links without their recipes |

## Making a release

SourceBK keeps itself current from the newest release here. It only takes one that's signed with the key whose public half is in `SelfUpdate.cs`. The other half isn't on GitHub.

1. Run the Installer workflow. It also tries out updating, with a key that's made for that run only.
2. Download the installer and run `sourcebk release`. It takes the newest installer in your downloads, signs it, checks that the signature fits the key that's built in, puts the three files into a folder and opens GitHub's page for a new release with the version filled in.
3. Drag the three files into that page and publish it. Without `sourcebk.json` and `sourcebk.json.sig`, copies stay on the version they have.

A fork needs its own key, made once with `sourcebk key sourcebk.key`, and its own address in `SelfUpdate.cs`.
