using System.IO.Compression;
using SourceBK;

/// <summary>A program's settings: finding them, saving them before an update, and putting them back.</summary>
static class Settling
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }

    public static void Backed(Action<string, object?, object?> equal, Action<string, Action> refused, string temp)
    {
        IReadOnlyList<(string, string)> real = Backups.Homes;
        string roaming = Path.Combine(temp, "Roaming"), local = Path.Combine(temp, "Local"), user = Path.Combine(temp, "user");
        Backups.Homes = [("{appdata}", roaming), ("{localappdata}", local), ("{user}", user)];
        try { Work(); }
        finally { Backups.Homes = real; }

        void Work()
        {
            Pretend place = new() { Tags = ["v1", "v2"] };
            Home home = new(Path.Combine(local, "SourceBK")); // Where it really is: among the folders of all the others.
            Library library = new(home, "linux-x64", place, place);
            Entry Add(string name, string start) => library.Add(Recipe.Parse($$"""{"recipe":1,"name":"{{name}}","source":"https://example.com/a/{{name.ToLowerInvariant().Replace(' ', '-')}}","builds":{"any":{"steps":["x"],"start":"{{start}}"} } }"""));
            Entry Install(Entry entry, string version, params (string File, string Text)[] files)
            {
                entry = library.Find(entry.Id)!;
                string fresh = entry.Folder.Fresh;
                foreach ((string file, string text) in files) Put(Path.Combine(fresh, file), text);
                Built built = new() { Name = entry.Recipe.Name, Version = version, Start = files[0].File, Recipe = Builder.Print(entry.Recipe), Files = Files.Fingerprints(fresh) };
                Files.Write(Path.Combine(fresh, ProgramFolder.Record), Json.Text(built));
                equal($"{entry.Recipe.Name} {version} goes in", library.Swap(library.Find(entry.Id)!), Outcome.Installed);
                return library.Find(entry.Id)!;
            }

            // Finding them, by the name of the program, wherever programs put them
            string mine = Path.Combine(roaming, "Paint Box"), makers = Path.Combine(local, "Good People", "paintbox"), game = Path.Combine(roaming, "Godot", "app_userdata", "Paint-Box"), dot = Path.Combine(user, ".paintbox");
            Put(Path.Combine(mine, "settings.ini"), "volume=5");
            Put(Path.Combine(makers, "window.json"), "{}");
            Put(Path.Combine(game, "save.cfg"), "level=3");
            Put(Path.Combine(dot, "rc"), "x");
            Put(Path.Combine(roaming, "Paint Boxes", "other.ini"), "another program");
            Put(Path.Combine(roaming, "Microsoft", "Paint Box", "no.ini"), "Windows' own");
            Put(Path.Combine(user, "Paint Box", "work.txt"), "the user's work");
            Entry paint = Add("Paint Box", "paint-box");
            string Where(Entry entry) => string.Join('|', Backups.Places(entry).Select(p => Path.GetRelativePath(temp, p).Replace('\\', '/')).Order(StringComparer.Ordinal));
            equal("finds its settings", Where(paint), "Local/Good People/paintbox|Roaming/Godot/app_userdata/Paint-Box|Roaming/Paint Box|user/.paintbox");
            equal("never SourceBK's own folder", Where(Add("SourceBK", "x")), "");
            equal("and none for a program that has none", Where(Add("Nothing", "x")), "");

            // Before the first install, too: there can be settings from a copy that the user had before.
            foreach (string cache in new[] { "Cache", "GPUCache", "Code Cache", "Crashpad", "logs" }) Put(Path.Combine(mine, cache, "a.bin"), "passing");
            Put(Path.Combine(mine, "plugins", "own.lua"), "a plugin");
            Put(Path.Combine(mine, "helper.dll"), "not a setting");
            File.WriteAllBytes(Path.Combine(mine, "huge.db"), new byte[21 << 20]);
            paint = Install(paint, "v1", ("paint-box", "one"), ("data/default.cfg", "speed=1"));
            List<(string Name, Saved About)> all = Backups.List(paint.Folder);
            equal("saved before the first version goes in", (all.Count, all[0].About.Version, all[0].About.Files, all[0].About.LeftOut), (1, "", 5, 1));
            equal("without what passes", Names(paint, all[0].Name), "0/save.cfg|1/plugins/own.lua|1/settings.ini|2/window.json|3/rc|backup.json");

            // An update that ruins them
            Put(Path.Combine(paint.Folder.App, "my brush.txt"), "a brush");
            Put(Path.Combine(paint.Folder.App, "data", "default.cfg"), "speed=9"); // Came with it, and the program wrote into it.
            Put(Path.Combine(mine, "settings.ini"), "volume=7");
            paint = Install(paint, "v2", ("paint-box", "two"), ("data/default.cfg", "speed=1"));
            all = Backups.List(paint.Folder);
            equal("saved before an update", (all.Count, all[0].About.Version, all[0].About.Why), (2, "v1", Saved.Update));
            equal("also what was put next to it or changed there", Names(paint, all[0].Name), "0/save.cfg|1/plugins/own.lua|1/settings.ini|2/window.json|3/rc|app/data/default.cfg|app/my brush.txt|backup.json");
            Put(Path.Combine(mine, "settings.ini"), "RUINED");
            Files.Delete(Path.Combine(mine, "plugins"));
            Put(Path.Combine(mine, "new in v2.ini"), "new");
            string good = all[0].Name;
            equal("puts them back", library.RestoreSettings(paint, good), 7);
            equal("as they were", (File.ReadAllText(Path.Combine(mine, "settings.ini")), File.ReadAllText(Path.Combine(mine, "plugins", "own.lua")), File.ReadAllText(Path.Combine(paint.Folder.App, "data", "default.cfg"))), ("volume=7", "a plugin", "speed=9"));
            equal("what's new since then stays", File.Exists(Path.Combine(mine, "new in v2.ini")), true);
            all = Backups.List(paint.Folder);
            equal("how it was just before is saved, too", (all[0].About.Why, all[0].About.Version), (Saved.Undo, "v2"));
            library.RestoreSettings(paint, all[0].Name);
            equal("so that can be undone", File.ReadAllText(Path.Combine(mine, "settings.ini")), "RUINED");
            equal("nothing half-written is left", Directory.GetFiles(temp, "*.sourcebk", SearchOption.AllDirectories).Length, 0);

            // Going back a version
            equal("nothing to decide while there was no going back", Backups.Before(paint), null);
            paint = Install(paint, "v1", ("paint-box", "one"), ("data/default.cfg", "speed=1"));
            equal("after going back, the settings from back then are offered", Backups.Before(paint)?.Name, good);
            equal("until they're put back", (library.RestoreSettings(paint, good), Backups.Before(library.Find(paint.Id)!) == null), (7, true));
            paint = library.Change(paint, c => c with { Settled = null });
            Put(Path.Combine(mine, "settings.ini"), "volume=8");
            paint = Install(paint, "v2", ("paint-box", "two"), ("data/default.cfg", "speed=1"));
            Put(Path.Combine(mine, "settings.ini"), "newer");
            paint = Install(paint, "v1", ("paint-box", "one"), ("data/default.cfg", "speed=1"));
            equal("offered again the next time", Backups.Before(paint) != null, true);
            paint = library.Change(paint, c => c with { Settled = Backups.List(paint.Folder)[0].Name });
            equal("until the user wants to keep the new ones", Backups.Before(paint), null);

            // Only what's new, and only a few
            Put(Path.Combine(mine, "settings.ini"), "changed");
            equal("the same settings aren't saved twice", library.SaveSettings(paint) && !library.SaveSettings(paint), true);
            for (int i = 0; i < 8; i++) { Put(Path.Combine(mine, "settings.ini"), $"volume={i}"); library.SaveSettings(paint); }
            all = Backups.List(paint.Folder);
            equal("five are kept", (all.Count, Directory.GetFiles(paint.Folder.Backups).Length), (5, 5));
            Put(Path.Combine(mine, "settings.ini"), "again");
            string oldest = all[^1].Name;
            library.RestoreSettings(paint, oldest);
            equal("the one that's put back isn't cleared away for it", Backups.List(paint.Folder).Exists(b => b.Name == oldest) && File.ReadAllText(Path.Combine(mine, "settings.ini")) == "volume=3", true);

            // The user's own choice
            string own = Path.Combine(temp, "elsewhere", "paint");
            Put(Path.Combine(own, "all.json"), "chosen");
            Backups.Fits(own, paint);
            paint = library.Change(paint, c => c with { SettingsAt = own });
            equal("only the folder that was picked", Where(paint), "elsewhere/paint");
            refused("not the folder of all programs' settings", () => Backups.Fits(roaming, paint));
            refused("nor the user's own folder", () => Backups.Fits(user, paint));
            refused("nor the library", () => Backups.Fits(home.Root, paint));
            refused("nor a folder that isn't there", () => Backups.Fits(own + "-none", paint));
            paint = library.Change(paint, c => c with { SettingsAt = null, NoBackups = true });
            int before = Backups.List(paint.Folder).Count;
            Put(Path.Combine(mine, "settings.ini"), "another");
            string last = Backups.List(paint.Folder)[0].Name;
            paint = Install(paint, "v2", ("paint-box", "two"), ("data/default.cfg", "speed=1"));
            equal("switched off, nothing is saved", Backups.List(paint.Folder)[0].Name, last);

            // Things that aren't as they should be
            string victim = Path.Combine(temp, "victim");
            Put(Path.Combine(victim, "own.lua"), "the user's own");
            Put(Path.Combine(mine, "plugins", "own.lua"), "a plugin");
            library.SaveSettings(paint);
            string with = Backups.List(paint.Folder)[0].Name;
            Files.Delete(Path.Combine(mine, "plugins"));
            Links.Create(Path.Combine(mine, "plugins"), victim);
            library.SaveSettings(paint);
            equal("a linked folder isn't followed", Names(paint, Backups.List(paint.Folder)[0].Name).Contains("plugins"), false);
            library.RestoreSettings(paint, with);
            equal("nor written through", File.ReadAllText(Path.Combine(victim, "own.lua")), "the user's own");
            string bad = Path.Combine(paint.Folder.Backups, "20200101-000000.zip");
            using (ZipArchive zip = ZipFile.Open(bad, ZipArchiveMode.Create))
            {
                using (StreamWriter note = new(zip.CreateEntry("backup.json").Open())) note.Write(Json.Text(new Saved { Places = ["{appdata}/Paint Box"], Files = 1 }));
                using (StreamWriter out1 = new(zip.CreateEntry("0/../../escaped.txt").Open())) out1.Write("x");
            }
            refused("nothing gets out of the folder", () => library.RestoreSettings(paint, "20200101-000000"));
            equal("really", File.Exists(Path.Combine(temp, "escaped.txt")) || File.Exists(Path.Combine(roaming, "escaped.txt")), false);
            File.WriteAllText(bad, "damaged");
            equal("a damaged one isn't offered", Backups.List(paint.Folder).Exists(b => b.Name == "20200101-000000"), false);
            refused("one that's gone can't be used", () => library.RestoreSettings(paint, "20200101-000001"));
            using (FileStream held = new(Path.Combine(mine, "settings.ini"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                if (OperatingSystem.IsWindows()) { Put(Path.Combine(mine, "more.ini"), "x"); library.SaveSettings(paint); equal("a file in use is left out, and that's said", Backups.List(paint.Folder)[0].About.LeftOut, 2); }
            library.Remove(paint);
            equal("uninstalling takes the backups along, not the settings", (Directory.Exists(paint.Folder.Backups), File.Exists(Path.Combine(mine, "settings.ini"))), (false, true));

            static string Names(Entry entry, string name) { using ZipArchive zip = ZipFile.OpenRead(Path.Combine(entry.Folder.Backups, name + ".zip")); return string.Join('|', zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal)); }
        }
    }
}
