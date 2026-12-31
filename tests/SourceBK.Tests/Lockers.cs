using SourceBK;

/// <summary>Finished programs that only get to what the user has picked. With a real one in the real cage.</summary>
static class Lockers
{
    const string? No = null;
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
    static string Said(Action action) { try { action(); return ""; } catch (Problem ex) { return ex.Message; } }

    public static void Kept(Action<string, object?, object?> equal, string temp)
    {
        bool windows = OperatingSystem.IsWindows();
        if (!windows && !File.Exists("/usr/bin/bwrap")) { Console.WriteLine("     skipped: there's no bubblewrap here"); return; }
        // Tests have their folder where nothing can be picked: that's inside of AppData.
        string user = windows ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "sourcebk test") : Path.Combine(temp, "user"), roaming = Path.Combine(user, "roaming"), art = Path.Combine(user, "Art"), diary = Path.Combine(user, "diary.txt"), beside = Path.Combine(user, "Letters", "letter.txt"), near = Path.Combine(user, "Letters", "other.txt");
        Put(Path.Combine(roaming, "Demo", "settings.ini"), "dark"); Put(Path.Combine(roaming, "Demo", "Cache", "x"), "passes");
        Put(Path.Combine(art, "cat.txt"), "a cat"); Put(diary, "secret"); Put(beside, "a letter"); Put(near, "another letter");
        IReadOnlyList<(string, string)> was = Backups.Homes;
        Backups.Homes = [("{appdata}", roaming)];
        Library library = new(new Home(Path.Combine(temp, "library")));
        Entry entry = library.Add(Recipe.Parse("""{ "name": "Demo", "source": "https://github.com/a/demo", "opens": [".demo"], "builds": { "any": { "steps": ["x"] } } }"""));
        ProgramFolder f = entry.Folder;
        string home = Locking.Home(f), report = Path.Combine(Locking.Documents(f), "report.txt"), start = windows ? "demo.exe" : "demo";
        if (windows) File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Path.Combine(Directory.CreateDirectory(f.App).FullName, start));
        try
        {
            // Windows' own commands look for a file in its folder first, and that's closed. This way, one is just opened.
            // What it does is written down again for each start: the lines are tries, and each says how it went.
            void Program(params (string Name, string Way, string Path, string Text)[] tries)
            {
                List<string> lines = [windows ? "@echo off" : "#!/bin/sh"];
                foreach ((string name, string way, string path, string text) in tries)
                    lines.Add(windows
                        ? way == "read" ? $"(set /p said=<\"{path}\") 2>\"%TEMP%\\why.txt\" && (echo {name}=yes>>\"%USERPROFILE%\\Documents\\report.txt\") || (echo {name}=no>>\"%USERPROFILE%\\Documents\\report.txt\")"
                            : $"(echo {text}>\"{path}\") 2>\"%TEMP%\\why.txt\" && (echo {name}=yes>>\"%USERPROFILE%\\Documents\\report.txt\") || (echo {name}=no>>\"%USERPROFILE%\\Documents\\report.txt\")"
                        : way == "read" ? $"cat \"{path}\" >/dev/null 2>&1 && echo {name}=yes >>\"$HOME/Documents/report.txt\" || echo {name}=no >>\"$HOME/Documents/report.txt\""
                            : $"(echo {text} >\"{path}\") 2>/dev/null && echo {name}=yes >>\"$HOME/Documents/report.txt\" || echo {name}=no >>\"$HOME/Documents/report.txt\"");
                lines.Add(windows ? "echo done>>\"%USERPROFILE%\\Documents\\report.txt\"" : "echo done >>\"$HOME/Documents/report.txt\"");
                string file = Path.Combine(f.App, windows ? "report.cmd" : start);
                Directory.CreateDirectory(f.App);
                File.WriteAllText(file, string.Join(windows ? "\r\n" : "\n", lines) + "\n");
                if (!windows) File.SetUnixFileMode(file, (UnixFileMode)0b111_101_101);
                Files.Write(Path.Combine(f.App, ProgramFolder.Record), Json.Text(new Built { Name = "Demo", Version = "1.0", Source = entry.Recipe.Source, Start = start, Files = new(Files.Fingerprints(f.App).Where(p => p.Key is "demo" or "demo.exe" or "report.cmd").ToDictionary()) }));
            }
            string Its0() // Also while it's still being written.
            {
                try { using StreamReader open = new(new FileStream(report, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)); return open.ReadToEnd().TrimEnd(); }
                catch (IOException) { return ""; }
            }
            string Run(string? file = null)
            {
                if (File.Exists(report)) File.Delete(report);
                library.Open(library.Programs().Single(p => p.Id == "demo"), file); // Without the list of its files, like the pages have it.
                for (int i = 0; i < 100 && !Its0().EndsWith("done", StringComparison.Ordinal); i++) Thread.Sleep(100);
                for (int i = 0; i < 50 && Library.Running(library.Find("demo")!); i++) Thread.Sleep(100);
                return File.Exists(report) ? string.Join(' ', Its0().Split('\n').Select(l => l.Trim()).Where(l => l != "done")) : "nothing";
            }
            string Its(params string[] parts) => Path.Combine([home, .. parts]);
            string places = windows ? Its("AppData", "Roaming") : Its(".config");

            string Why(string folder) => Locking.Against(folder, library.Home.Root) is { } why ? why == Lang.Locked.WholeDrive ? "drive" : why == Lang.Locked.NotLocal ? "elsewhere" : "too much" : "fine";
            string real = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            Directory.CreateDirectory(data);
            equal("a folder of the user's can be picked", Why(art), "fine");
            equal("not what's meant to be safe", string.Join(' ', new[] { real, data, library.Home.Root, Path.GetPathRoot(real)!, f.App, @"\\server\share" }.Select(Why)), "too much too much too much drive too much elsewhere");

            Program(("diary", "read", diary, ""), ("program", "read", Path.Combine(f.App, ProgramFolder.Record), ""));
            entry = library.Change(library.Find("demo")!, c => c with { Arguments = windows ? $"/d /c call \"{Path.Combine(f.App, "report.cmd")}\"" : null });
            equal("a program that isn't locked in has its usual settings", Backups.Places(entry).Count == 1 && Backups.Places(entry)[0].StartsWith(roaming, StringComparison.Ordinal), true);
            string note = Path.Combine(f.App, ProgramFolder.Record), before = File.ReadAllText(note);
            Files.Write(note, Json.Text(ProgramFolder.BuiltIn(f.App)! with { Trial = Trial.Of(new(Trial.NeverCode, [])) }));
            equal("one that can't be started in a cage isn't locked in", (Said(() => library.Lock(library.Find("demo")!, new())), library.Find("demo")!.Choices.Locked == null), (Lang.Locked.CantStart("Demo"), true));
            Files.Write(note, before);
            Put(Path.Combine(f.App, "mine", "kept.txt"), "mine"); Put(Path.Combine(f.App, "kept.ini"), "before");
            entry = library.Lock(entry, new());
            equal("one that is begins with a copy of them, without what passes", (File.Exists(Path.Combine(places, "Demo", "settings.ini")), File.Exists(Path.Combine(places, "Demo", "Cache", "x"))), (true, false));
            equal("its shortcuts go through SourceBK", Apart.Starts(entry), (Home.Window, "--open demo"));
            equal("it runs, but doesn't get to the user's files", Run(), "diary=no program=yes");

            Program(("own", "write", Path.Combine(places, "Demo", "new.ini"), "x"), ("itself", "write", Path.Combine(f.App, ProgramFolder.Record), "x"), ("beside", "write", Path.Combine(f.App, "kept.ini"), "x"), ("art", "read", Path.Combine(art, "cat.txt"), ""), ("work", "write", f.Choices, "x"));
            string ran = Run();
            equal("it can write in its own folder, but not change itself or what was picked for it", (ran[..ran.IndexOf(" work", StringComparison.Ordinal)], File.ReadAllText(f.Choices).Length > 10), ($"own=yes itself=no beside={(windows ? "yes" : "no")} art=no", true)); // On Linux it has a file of its own in that place.

            entry = library.Let(library.Find("demo")!, art, true);
            Program(("art", "read", Path.Combine(art, "cat.txt"), ""), ("change", "write", Path.Combine(art, "dog.txt"), "a dog"), ("documents", "read", Path.Combine(Locking.Documents(f), "Art", "cat.txt"), ""), ("diary", "read", diary, ""));
            equal("a folder that was picked is open to it, also from its documents", Run(), "art=yes change=yes documents=yes diary=no");
            equal("a whole drive can't be added", Said(() => library.Let(library.Find("demo")!, Path.GetPathRoot(temp)!, true)), Lang.Locked.WholeDrive);

            Program(("letter", "read", beside, ""), ("other", "read", near, ""));
            equal("a file that it's opened with is let in, and nothing next to it", Run(beside), "letter=yes other=no");
            equal("the next time, not anymore", Run(), "letter=no other=no");

            // What it leaves behind for whoever goes there without a lock.
            Directory.CreateDirectory(Path.Combine(places, "Trap"));
            Directory.Delete(Path.Combine(places, "Trap"));
            Links.Create(Path.Combine(places, "Trap"), Path.Combine(user, "Letters"));
            library.SaveSettings(library.Find("demo")!);
            List<(string Name, Saved About)> saved = Backups.List(f);
            equal("its own settings are saved, and nothing that it has a link to", (saved[0].About.Places.Count, saved[0].About.Places[0], System.IO.Compression.ZipFile.OpenRead(Path.Combine(f.Backups, saved[0].Name + ".zip")) is var zip && zip.Entries.Any(z => z.FullName.Contains("letter") || z.FullName.Contains("cat"))), (1, "{program}/locked", false));
            zip.Dispose();
            Put(Path.Combine(places, "Demo", "settings.ini"), "broken");
            library.RestoreSettings(library.Find("demo")!, saved[0].Name);
            equal("and can be put back", File.ReadAllText(Path.Combine(places, "Demo", "settings.ini")), "dark");
            Program(("own", "read", Path.Combine(places, "Demo", "settings.ini"), ""));
            equal("a link that it made is gone before SourceBK works there again", (Run(), Files.Linked(Path.Combine(places, "Trap")), File.Exists(beside)), ("own=yes", false, true));

            entry = library.Let(library.Find("demo")!, art, false);
            Program(("art", "read", Path.Combine(art, "cat.txt"), ""));
            equal("what's taken away is closed again", (Run(), Files.Linked(Path.Combine(Locking.Documents(f), "Art"))), ("art=no", false));
            if (windows)
            {
                Program(("kept", "write", Path.Combine(f.App, "kept.ini"), "y"), ("drive", "read", @"B:\home\Documents\none.txt", ""));
                equal("what it has put next to itself, it can change", (Run(), File.ReadAllText(Path.Combine(f.App, "kept.ini")).Trim()), ("kept=yes drive=no", "y"));
                for (int i = 0; i < 60 && Drives.Shown(f.Locked) != null; i++) Thread.Sleep(200);
                equal("its drive is gone once it's closed", Drives.Shown(f.Locked), No);
            }
            string dll = Path.Combine(f.App, "version.dll"), mine = Path.Combine(f.App, "mine", "kept.txt");
            File.WriteAllText(dll, "x"); File.WriteAllText(Path.Combine(f.App, "kept.ini"), "changed"); File.Delete(mine);
            Links.Create(Path.Combine(f.App, "trap"), Path.Combine(user, "Letters"));
            entry = library.Lock(library.Find("demo")!, null);
            equal("let out, it has next to it what it had before, and nothing that it put there", (File.Exists(dll), Path.Exists(Path.Combine(f.App, "trap")), File.Exists(beside), File.ReadAllText(Path.Combine(f.App, "kept.ini")), File.ReadAllText(mine)), (false, false, true, "before", "mine"));
            Program(("diary", "read", diary, ""));
            string there = Path.Combine(user, "Documents", "report.txt");
            equal("without the lock, its shortcuts lead to it again", Apart.Starts(entry).File, entry.Exe);
            equal("and it has its settings from before", Backups.Places(entry)[0].StartsWith(roaming, StringComparison.Ordinal), true);

            entry = library.Lock(entry, new() { Folders = [art] });
            equal("locked in once more, it has what it had then", (File.Exists(Path.Combine(places, "Demo", "new.ini")), File.Exists(dll), File.ReadAllText(Path.Combine(f.App, "kept.ini")), File.Exists(mine)), (true, true, "changed", false));
            File.Delete(dll);
            Run();
            equal("uninstalled, it leaves its settings if they aren't to go", (library.Remove(library.Find("demo")!), File.Exists(Path.Combine(places, "Demo", "settings.ini")), File.Exists(Path.Combine(art, "cat.txt"))), (f.App, true, true)); // What was next to it is the user's, too.
            entry = library.Add(entry.Recipe);
            if (windows) File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), Path.Combine(Directory.CreateDirectory(f.App).FullName, start), true); else Directory.CreateDirectory(f.App);
            Program(("own", "read", Path.Combine(places, "Demo", "settings.ini"), ""));
            entry = library.Lock(library.Find("demo")!, new() { Folders = [art] });
            library.Change(entry, c => c with { Arguments = windows ? $"/d /c call \"{Path.Combine(f.App, "report.cmd")}\"" : null });
            equal("installed again, it finds them", Run(), "own=yes");
            library.Change(library.Find("demo")!, c => c with { Own = new() { Set = new() { ["APPDATA"] = "{settings}" } } });
            Program(("apart", "write", windows ? @"%APPDATA%\mine.txt" : "$APPDATA/mine.txt", "x"));
            equal("settings that are kept next to it are open to it", (Run(), File.Exists(Path.Combine(f.App, Apart.Folder, "mine.txt"))), ("apart=yes", true));
            library.Change(library.Find("demo")!, c => c with { Own = null });
            Files.Delete(Path.Combine(f.App, Apart.Folder));
            equal("and they go if they're to go, but never what it had links to", (library.Remove(library.Find("demo")!, new() { Settings = true, Own = true }), Directory.Exists(f.Root), File.Exists(Path.Combine(art, "cat.txt")), File.Exists(beside)), (No, false, true, true));
        }
        finally { Backups.Homes = was; new LocalBuild().Forget(f); if (windows) Files.Delete(user); }
    }
}
