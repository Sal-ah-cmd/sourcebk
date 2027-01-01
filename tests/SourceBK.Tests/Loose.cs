using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using SourceBK;

/// <summary>Projects without releases, and code from zips and folders.</summary>
static class Loose
{
    const string A = "0123456789012345678901234567890123456789", B = "8c5903ddf96717a94d1b4f227d1b968ad4f3fcb1";
    static readonly DateTimeOffset Then = new(2026, 12, 5, 9, 7, 0, TimeSpan.Zero);

    static void Put(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    static string Said(Action action)
    {
        try { action(); return ""; }
        catch (Problem ex) { return ex.Message; }
    }

    static string Have(string folder) => string.Join('|', Files.List(folder).Select(f => f.Replace('\\', '/')).Order(StringComparer.Ordinal));

    /// <summary>What a server says, as GitHub really sent it.</summary>
    public static void Git(Action<string, object?, object?> equal)
    {
        equal("reads what a server has", string.Join(',', GitSource.Names([.. "003c0123456789012345678901234567890123456789 refs/tags/v1.0\n0000"u8]) ?? ["?"]), $"{A} refs/tags/v1.0");
        equal("notices when it's cut off", GitSource.Names([.. "003d01234567"u8]), null);
        equal("no answer", GitSource.Names(null), null);
        byte[] commit = Convert.FromBase64String("MDAxMXNoYWxsb3ctaW5mbwowMDM0c2hhbGxvdyA4YzU5MDNkZGY5NjcxN2E5NGQxYjRmMjI3ZDFiOTY4YWQ0ZjNmY2IxMDAwMTAwMGRwYWNrZmlsZQowMGJkAVBBQ0sAAAACAAAAAZsNeJyVjFsKwjAQAP9zivwLkk2zbgIiXsBD7DbbGrQP0hSvb8ET+DUwMNOqqh0gSgC8JIqUQk/QacAQckwCTrRXEk6UvFm56tysdn5Alx11wqwAEhPH7HNEh8eJkUQc+mx4b8+l2tci+in2+mPQ+zhxeZ/7ZbpZoOMcCBDsyYFz5rBTaU3/zMyjbFuZR7uvY+Wsm/kCrjJBlgluw+3fiSsrS787PA/Ppqx2CowwMDA2Ab8wMDAw");
        equal("when a commit was made", GitSource.Born(commit)?.ToUnixTimeSeconds(), 1797947151L);
        equal("half a commit", GitSource.Born(commit[..200]), null);
        byte[] odd = [.. commit];
        for (int i = 130; i < 200; i++) odd[i] ^= 85;
        equal("a damaged commit", GitSource.Born(odd), null);
    }

    public static void Codes(Action<string, object?, object?> equal, string temp)
    {
        string code = Versions.Code(Then, A), other = Versions.Code(Then.AddDays(1), B);
        equal("code is called by its date", code, $"2026.12.05.0907+{A}");
        equal("and is no release", Versions.IsRelease(code) || !Versions.IsCode(code) || Versions.IsCode("v1.2") || Versions.IsBeta(code), false);
        equal("its date", Versions.When(code), Then);
        equal("as people read it", Versions.Pretty(code), Then.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
        equal("as build scripts want it", Versions.Number(code), "2026.12.5.907");
        equal("a release as build scripts want it", Versions.Number("v1.2-rc1"), "1.2-rc1");
        equal("other code is newer, whatever its date", $"{Versions.Newer(code, other)} {Versions.Newer(other, code)} {Versions.Newer(code, Versions.Code(Then.AddDays(9), A))}", "True True False");
        equal("from code to a release and back", $"{Versions.Newer(code, "v1.0")} {Versions.Newer("v1.0", code)} {Versions.Newer("v1.1", "v1.0")}", "True True False");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string Code(int day) => Versions.Code(now.AddDays(-day), $"{day:x40}");
        Dictionary<string, DateTimeOffset> seen = new() { [Code(9)] = DateTimeOffset.UnixEpoch, ["v1.0"] = now, [Code(5)] = now.AddDays(-5), [Code(4)] = now.AddDays(-4), [Code(2)] = now.AddDays(-2), [Versions.Code(now, B)] = now.AddDays(-1.8), [Code(0)] = now };
        equal("remembers one version a day, and the last that waited long enough", string.Join('|', Versions.Worth(seen, 3, now)), string.Join('|', Code(0), Code(2), Code(4)));

        // A project that never made a release.
        Pretend project = new() { Code = code, Project = new() { ["project.godot"] = "config/name=\"Cave\"\nconfig/features=PackedStringArray(\"4.7\")\n" } };
        Library library = new(new Home(temp), "windows-x64", new Exported(project), project);
        Exported.Tools(library.Home);
        library.Settings = library.Settings with { WaitDays = 3 };
        const string link = "https://example.com/someone/cave";
        (Recipe recipe, List<string> found) = library.WorkOut(link, _ => { }, default);
        string release = found[0];
        equal("a project without releases", $"{recipe.Name} {release == code}", "Cave True");
        (Entry entry, List<string> releases) = library.Look(library.Add(recipe));
        equal("the newest code is what there is", string.Join('|', releases), code);
        equal("it's built like a release", library.Build(entry, release, false, _ => { }, null, default), Outcome.Installed);
        equal("from that very commit", project.Fetched, code);
        (entry, releases) = library.Look(library.Find(entry.Id)!);
        equal("nothing new", library.Due(entry, releases, true), null);
        project.Code = other;
        (entry, releases) = library.Look(entry);
        equal("newer code by hand", library.Due(entry, releases, true), other);
        equal("the old code can still be had", string.Join('|', releases), $"{other}|{code}");
        equal("not by itself yet", library.Due(entry, releases, false), null);
        entry = library.Change(entry, c => c with { Seen = new(c.Seen) { [other] = now.AddDays(-4) } });
        equal("waited, but it was built today", library.Due(entry, releases, false), null);
        string record = Path.Combine(entry.Folder.App, ProgramFolder.Record);
        File.WriteAllText(record, Json.Text(entry.Installed! with { Date = now.AddDays(-8) }));
        equal("a week later it's built by itself", library.Due(library.Find(entry.Id)!, releases, false), other);
        project.Tags = ["v0.1"];
        (entry, releases) = library.Look(library.Find(entry.Id)!);
        equal("once there's a release, that's what it follows", $"{string.Join('|', releases)} {library.Due(entry, releases, true)}", "v0.1 v0.1");
        entry = library.Change(entry, c => c with { Code = true });
        (entry, releases) = library.Look(entry);
        equal("unless the user wants the code", $"{releases[0] == other} {releases[^1]} {library.Due(entry, releases, true) == other}", "True v0.1 True");
        equal("looking at the code of a project with releases", string.Join('|', library.WorkOut("https://example.com/other/cave", _ => { }, default, true).Releases), $"{other}|v0.1");
        project.Tags = [];
        Recipe certain = Recipe.Parse(Json.Text(recipe with { Type = null, Versions = "1.0+", Name = "Certain" }));
        equal("a recipe for certain releases isn't used for just any code", Said(() => library.Releases(certain)), "Certain has no releases this recipe can build.");
        (Recipe fork, _) = library.WorkOut("https://example.com/friend/cave", _ => { }, default);
        equal("someone else's copy gets a name of its own", $"{fork.Name} {fork.Id}", "Cave (friend) cave-friend");
    }

    public static void Addresses(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        foreach ((string text, string? link, string name) in new[]
        {
            ("https://github.com/guillaumechereau/goxel/archive/refs/tags/v0.15.1.tar.gz", "https://github.com/guillaumechereau/goxel/archive/refs/tags/v0.15.1.tar.gz", "goxel"),
            ("https://gitlab.com/group/part/-/archive/v2/part-v2.zip?path=a", "https://gitlab.com/group/part/-/archive/v2/part-v2.zip?path=a", "part"),
            ("example.com/files/Paint-Box_2.1.zip", "https://example.com/files/Paint-Box_2.1.zip", "Paint-Box"),
            ("https://sourceforge.net/projects/grafx2/files/grafx2-2.9-src.tgz/download", "https://sourceforge.net/projects/grafx2/files/grafx2-2.9-src.tgz/download", "grafx2"),
            ("https://github.com/a/b/blob/main/old/thing-main.zip#x", "https://github.com/a/b/raw/main/old/thing-main.zip", "thing"),
            ("https://github.com/a/zip.zip.git", "https://github.com/a/zip.zip", "zip.zip"), ("https://github.com/a/b/releases", "https://github.com/a/b", "b"), ("hello", null, ""),
            (@"\\server\share", null, ""), ("//server/share", null, ""), ("file://server/share", null, ""),
        })
        {
            string? got = Address.Read(text);
            equal(text, got, link);
            if (got != null) equal($"the name of {text}", Address.Name(got), name);
        }
        refused("a kind of archive it can't open", () => Address.Read("https://example.com/files/x-1.0.tar.xz"));

        string game = Path.Combine(temp, "Sal's #1 game 50%"), zip = Path.Combine(temp, "Game-1.2.zip");
        Put(Path.Combine(game, "project.godot"), "");
        Put(Path.Combine(game, "notes.txt"), "");
        Put(zip, "");
        string folder = Address.For(game);
        equal("a folder and back", $"{Address.Local(folder)} {Address.Folder(folder)} {Address.Place(folder) == game} {Address.Name(folder)}", "True True True Sal's #1 game 50%");
        equal("a project's own file means its folder", Address.For(Path.Combine(game, "project.godot")), folder);
        equal("typed, with quotes as Explorer copies it", Address.Read($"\"{game}\""), folder);
        equal("a link to it", Address.Read(folder), folder);
        equal("a zip", $"{Address.Folder(Address.For(zip))} {Address.Place(Address.For(zip)) == zip} {Address.Name(Address.For(zip))}", "False True Game");
        refused("some other file", () => Address.For(Path.Combine(game, "notes.txt")));
        refused("nothing there", () => Address.For(Path.Combine(temp, "nope")));
        refused("a whole drive", () => Address.For(Path.GetPathRoot(temp)!));
        refused("everything of the user's", () => Address.For(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        equal("news", $"{Address.News("https://github.com/a/b", false)} {Address.News("https://github.com/a/b", true)} {Address.News("https://gitlab.com/a/b", true)} {Address.News(folder, true) ?? "none"}", "https://github.com/a/b/releases https://github.com/a/b/commits https://gitlab.com/a/b/-/commits none");

        string recipe = Json.Text(new Recipe { Name = "Game", Source = folder, Builds = new() { ["any"] = new() { Steps = ["make"] } } });
        equal("the library's own recipe may build from a folder", Recipe.Parse(recipe, true).Source, folder);
        refused("a recipe from somewhere else may not", () => Recipe.Parse(recipe));
        refused("nor from another computer", () => Recipe.Parse(recipe.Replace("file:///", "file://server/"), true));
    }

    public static void Matching(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        string from = Path.Combine(temp, "from"), to = Path.Combine(temp, "to"), away = Path.Combine(temp, "away");
        foreach ((string file, string text) in new[] { ("a.txt", "a"), ("sub/b.txt", "b"), ("sub/deep/c.txt", "c"), ("was-folder", "now a file"), ("was-file/x", "x") }) Put(Path.Combine(from, file), text);
        foreach ((string file, string text) in new[] { ("a.txt", "a"), ("sub/b.txt", "B"), ("gone.txt", "g"), ("made.o", "m"), ("was-folder/y", "y"), ("was-file", "f") }) Put(Path.Combine(to, file), text);
        DateTime old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (string file in Files.List(to)) File.SetLastWriteTimeUtc(Path.Combine(to, file), old);
        foreach (string file in Files.List(from)) File.SetLastWriteTimeUtc(Path.Combine(from, file), old);
        Put(Path.Combine(away, "b.txt"), "mine");
        bool links = true;
        try { Directory.CreateSymbolicLink(Path.Combine(to, "sub", "deep"), away); File.CreateSymbolicLink(Path.Combine(to, "sub", "l.txt"), Path.Combine(away, "b.txt")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { links = false; } // Windows only lets some users make them.
        Files.Match(from, Files.List(from), to, ["gone.txt", "a.txt", "../away/b.txt"], default);
        equal("the same files, and what the build made", Have(to), "a.txt|made.o|sub/b.txt|sub/deep/c.txt|was-file/x|was-folder");
        equal("what's the same keeps its time", File.GetLastWriteTimeUtc(Path.Combine(to, "a.txt")), old);
        equal("what's different is new", $"{File.ReadAllText(Path.Combine(to, "sub", "b.txt"))} {File.GetLastWriteTimeUtc(Path.Combine(to, "sub", "b.txt")) > old}", "b True");
        equal("nothing is written or deleted through a link", $"{Have(away)} {File.ReadAllText(Path.Combine(away, "b.txt"))}", "b.txt mine");
        refused("a file outside", () => Files.Match(from, ["../away/b.txt"], to, [], default));
        if (!links) return;
        Directory.CreateSymbolicLink(Path.Combine(temp, "link"), away);
        Files.Delete(Path.Combine(temp, "link"));
        equal("deleting a link leaves what's behind it", $"{Have(away)} {Directory.Exists(Path.Combine(temp, "link"))}", "b.txt False");
    }

    static void Zip(string file, params (string Name, string Text)[] entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.Delete(file);
        using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create);
        foreach ((string name, string text) in entries)
        {
            using StreamWriter writer = new(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
    }

    static void Tar(string file, params TarEntry[] entries)
    {
        using GZipStream packed = new(File.Create(file), CompressionMode.Compress);
        using TarWriter tar = new(packed);
        foreach (TarEntry entry in entries) tar.WriteEntry(entry);
    }

    static PaxTarEntry Entry(TarEntryType type, string name, string text) =>
        type == TarEntryType.RegularFile ? new(type, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)) } : type == TarEntryType.Directory ? new(type, name) : new(type, name) { LinkName = text };

    public static void Packed(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        string zip = Path.Combine(temp, "a.zip"), tar = Path.Combine(temp, "a.tar.gz"), into = Path.Combine(temp, "into");
        string Open(string file)
        {
            List<string> files = Archives.Unpack(file, into, default, out string top);
            return $"{Path.GetFileName(top)}: {string.Join('|', files.Select(f => f.Replace('\\', '/')).Order(StringComparer.Ordinal))}";
        }
        Zip(zip, ("game-1.0/", ""), ("game-1.0/a.txt", "a"), ("game-1.0/src\\b.c", "b"), ("__MACOSX/game-1.0/._a.txt", "x"));
        equal("a zip with everything in one folder", Open(zip), "game-1.0: a.txt|src/b.c");
        Zip(zip, ("a.txt", "a"), ("src/b.c", "b"));
        equal("a zip without", Open(zip), "into: a.txt|src/b.c");
        foreach (string name in new[] { "../out.txt", "a/../../out.txt", "/out.txt", "a\\..\\..\\out.txt" })
        {
            Zip(zip, (name, "x"));
            refused($"a zip with {name}", () => Open(zip));
        }
        Zip(zip);
        refused("an empty zip", () => Open(zip));
        File.WriteAllText(zip, "<html>");
        refused("a zip that isn't one", () => Open(zip));
        if (OperatingSystem.IsWindows())
            foreach (string name in new[] { "aux.c", "a:b.txt", "nul", "what?.txt", "dir /x", "com1.txt" })
            {
                Zip(zip, (name, "x"));
                refused($"a name Windows doesn't allow, {name}", () => Open(zip));
            }

        Tar(tar, Entry(TarEntryType.Directory, "game/", ""), Entry(TarEntryType.RegularFile, "game/a.txt", "a"), Entry(TarEntryType.SymbolicLink, "game/l.txt", "a.txt"), Entry(TarEntryType.HardLink, "game/h.txt", "game/a.txt"));
        equal("a tar", Open(tar), "game: a.txt|h.txt|l.txt");
        equal("a link in it is a copy of what it leads to", $"{File.ReadAllText(Path.Combine(into, "game", "l.txt"))} {File.ReadAllText(Path.Combine(into, "game", "h.txt"))}", "a a");
        Tar(tar, Entry(TarEntryType.SymbolicLink, "way", temp), Entry(TarEntryType.RegularFile, "way/out.txt", "x"));
        refused("a tar that writes through its own link", () => Open(tar));
        equal("and nothing got out", File.Exists(Path.Combine(temp, "out.txt")), false);
        Tar(tar, Entry(TarEntryType.HardLink, "h.txt", "../secret.txt"));
        File.WriteAllText(Path.Combine(temp, "secret.txt"), "s");
        refused("a tar that links to a file outside", () => Open(tar));
        File.WriteAllText(tar, "nope");
        refused("a tar that isn't one", () => Open(tar));
    }

    public static void Local(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        string game = Path.Combine(temp, "my game"), home = Path.Combine(temp, "home");
        Put(Path.Combine(game, "project.godot"), "config/name=\"Storm\"\nconfig/features=PackedStringArray(\"4.7\")\n");
        foreach (string file in new[] { "a.gd", ".git/config", ".godot/imported/x", "node_modules/y/z.js", "old build/CMakeCache.txt", "old build/x.o", "tool/tool.csproj", "tool/obj/x", "tool/Program.cs", "bin/keep.txt" }) Put(Path.Combine(game, file), file);
        string before = string.Join('|', Files.Fingerprints(game).Select(f => f.Key + f.Value));

        Pretend pretend = new();
        Exported place = new(pretend);
        Library library = new(new Home(home), "windows-x64", place);
        Exported.Tools(library.Home);
        string link = Address.For(game);
        (Recipe recipe, List<string> found) = library.WorkOut(link, _ => { }, default);
        string release = found[0];
        equal("a folder on this PC", $"{recipe.Name}, {recipe.Summary == game}, {Versions.IsCode(release)}", "Storm, True, True");
        (Entry entry, List<string> releases) = library.Look(library.Add(recipe));
        equal("has one version, the one it is now", string.Join('|', releases), release);
        equal("is built", library.Build(entry, release, false, _ => { }, null, default), Outcome.Installed);
        equal("from a copy without leftovers", Have(entry.Folder.Source), "a.gd|bin/keep.txt|export_presets.cfg|project.godot|tool/Program.cs|tool/tool.csproj");
        equal("and nothing in the folder has changed", string.Join('|', Files.Fingerprints(game).Select(f => f.Key + f.Value)), before);
        entry = library.Find(entry.Id)!;
        equal("isn't updated by itself", library.Auto(entry), false);
        equal("nothing new", library.Due(entry, library.Look(entry).Releases, true), null);
        File.Delete(Path.Combine(game, "a.gd"));
        Put(Path.Combine(game, "b.gd"), "b");
        (entry, releases) = library.Look(entry);
        equal("notices a change", releases.Count == 1 && releases[0] != release && library.Due(entry, releases, true) == releases[0], true);
        equal("and builds that at once if it may", library.Due(entry, releases, false), releases[0]);
        equal("is built again", library.Build(entry, releases[0], false, _ => { }, null, default), Outcome.Installed);
        entry = library.Find(entry.Id)!;
        equal("the version before is still here", library.Build(entry, release, false, _ => { }, null, default), Outcome.Installed);
        equal("and it's that one, although the folder has moved on", $"{library.Find(entry.Id)!.Installed!.Version == release} {library.Find(entry.Id)!.Previous!.Version == releases[0]}", "True True");
        equal("the older one can't be built again, only what's there now", library.Build(library.Find(entry.Id)!, release, false, _ => { }, null, default, true) == Outcome.Installed && library.Find(entry.Id)!.Installed!.Version == releases[0], true);
        equal("what was deleted is gone from the copy too", Have(entry.Folder.Source), "b.gd|bin/keep.txt|export_presets.cfg|project.godot|tool/Program.cs|tool/tool.csproj");

        string zip = Path.Combine(temp, "Storm-2.zip");
        ZipFile.CreateFromDirectory(game, zip, CompressionLevel.Fastest, true);
        (Recipe own, found) = library.WorkOut(Address.For(zip), _ => { }, default);
        string first = found[0];
        equal("a zip of something that's there already", own.Name, "Storm (my copy)");
        entry = library.Look(library.Add(own)).Entry;
        equal("a zip is built", library.Build(entry, first, false, _ => { }, null, default), Outcome.Installed);
        equal("what it was", library.Find(entry.Id)!.Installed!.Commit, "sha256:" + Files.Hash(zip));
        File.Delete(zip);
        (entry, releases) = library.Look(library.Find(entry.Id)!);
        equal("the zip is gone, but there's a copy", $"{library.Due(entry, releases, true) ?? "none"} {library.Build(entry, first, false, _ => { }, null, default, true)}", "none Installed");
        library.Remove(library.Find(entry.Id)!);
        equal("removing it takes the copy along", Directory.Exists(entry.Folder.Root), false);
        Put(Path.Combine(game, ".gitmodules"), "[submodule \"x\"]\n\tpath = parts/sound\n\turl = https://example.com/x\n");
        pretend.Broken = true;
        entry = library.Look(library.Find("storm")!).Entry;
        equal("says when parts are missing", Said(() => library.Build(entry, entry.Choices.Latest!, false, _ => { }, null, default)).Contains("Parts of the project are missing, such as parts/sound. In the folder,"), true);
        refused("a folder that's gone", () => library.WorkOut(new Uri(Path.Combine(temp, "gone")).AbsoluteUri + "/", _ => { }, default));
        refused("SourceBK's own folder", () => library.WorkOut(Address.For(home), _ => { }, default));
        refused("a folder around it", () => library.WorkOut(Address.For(temp), _ => { }, default));
        Put(Path.Combine(temp, "plain", "notes.txt"), "x");
        refused("a folder without a project", () => library.WorkOut(Address.For(Path.Combine(temp, "plain")), _ => { }, default));
        equal("nothing is left from looking", Directory.Exists(Path.Combine(home, "look")), false);
    }
}
