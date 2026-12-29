using SourceBK;

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Library library;
try { library = new(new Home()); }
catch (Problem ex) { Console.WriteLine(Lang.Command.Error(ex.Message)); return 1; }
try
{
    switch (args.ElementAtOrDefault(0))
    {
        case "add":
        {
            bool code = args.ElementAtOrDefault(2) == "code";
            Entry entry = library.Add(Load(Need(1), code));
            Origin? origin = Look(entry.Recipe.Source);
            if (origin != null) entry = library.Change(entry, c => c with { Origin = origin.Id, Keeper = origin.Keeper });
            if (code && !Library.TakesCode(entry.Recipe)) throw new Problem(Lang.Command.OnlyReleases(entry.Recipe.Name));
            if (code) entry = library.Change(entry, c => c with { Code = true });
            if (entry.Recipe.Type != null) Console.WriteLine(Lang.Command.WorkedOut(entry.Recipe.Type, args[1]));
            Console.WriteLine(Lang.Command.Added(entry.Recipe.Name, entry.Id));
            return 0;
        }
        case "look":
            Look(File.Exists(Need(1)) || Directory.Exists(Need(1)) ? Address.For(Need(1)) : RecipeBook.Bundled.For(Need(1))?.Source ?? Address.Read(Need(1)) ?? throw new Problem(Lang.Command.NoRecipe));
            return 0;
        case "steps":
            Console.WriteLine(Json.Text(Load(Need(1))));
            return 0;
        case "build":
        {
            Entry entry = Get(Need(1));
            string? wanted = args.ElementAtOrDefault(2);
            if (wanted == "code")
            {
                if (!Library.TakesCode(entry.Recipe)) throw new Problem(Lang.Command.OnlyReleases(entry.Recipe.Name));
                entry = library.Change(entry, c => c with { Code = true });
                wanted = null;
            }
            (entry, List<string> releases) = library.Look(entry, stop.Token);
            string release = wanted == null ? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0]
                : releases.FirstOrDefault(r => r == wanted || Versions.Pretty(r) == wanted || wanted.Length >= 7 && Versions.Id(r).StartsWith(wanted, StringComparison.Ordinal)) ?? throw new Problem(Lang.Command.NoVersion(wanted));
            return Build(library.Change(entry, c => c with { Version = wanted == null ? null : release }), release);
        }
        case "agree":
        {
            Entry entry = Get(Need(1));
            string release = entry.Question?.Release ?? throw new Problem(Lang.Command.Nothing);
            return Build(library.Agree(entry), release);
        }
        case "update":
        {
            int worst = 0;
            foreach (Entry each in args.Length > 1 ? [Get(args[1])] : library.Programs())
            {
                (Entry entry, List<string> releases) = library.Look(each, stop.Token);
                if (library.Due(entry, releases, args.Length > 1) is { } release) worst = Math.Max(worst, Build(entry, release));
                else Console.WriteLine($"{entry.Recipe.Name} {(entry.Installed is { } have ? Lang.Command.UpToDate(Versions.Pretty(have.Version)) : Lang.Command.NotInstalled)}");
            }
            return worst;
        }
        case "list":
            foreach (Entry entry in library.Programs())
                Console.WriteLine($"{entry.Id,-24} {(entry.Installed is { } have ? Versions.Pretty(have.Version) : Lang.Command.NotBuilt),-16} {library.Space(entry) >> 20,6} MB{(entry.Waiting == null ? "" : $"  {Lang.Command.UpdateReady}")}");
            return 0;
        case "versions":
            foreach (string release in library.Look(Get(Need(1)), stop.Token).Releases) Console.WriteLine(Versions.IsCode(release) ? $"{Versions.Pretty(release)}  {Versions.Id(release)[..10]}" : Versions.Pretty(release));
            return 0;
        case "back":
        {
            Entry entry = Get(Need(1));
            string before = entry.Previous?.Version ?? throw new Problem(Lang.Command.NoEarlier(entry.Recipe.Name));
            return Build(library.Change(entry, c => c with { Version = before }), before);
        }
        case "open":
            library.Open(Get(Need(1)));
            return 0;
        case "icon":
        {
            Entry entry = Get(Need(1));
            string from = Need(2);
            entry = from == "original" ? library.Wear(entry, c => c with { Icon = null }) : library.Wear(entry, File.Exists(from) ? File.ReadAllBytes(from) : throw new Problem(Lang.Source.No(from)));
            Changed now = Own.Of(entry.Folder.App);
            Console.WriteLine(from == "original" ? Lang.Command.OriginalIcon(entry.Recipe.Name) : now.Why != null ? Lang.Own.OnlyOutside(Lang.Own.Why(now.Why)) : Own.Fits(entry.Folder.App, entry.Installed, entry.Folder, entry.Choices) ? Lang.Command.OwnIcon(entry.Recipe.Name) : Lang.Own.Later);
            return 0;
        }
        case "settings":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) == "save") Console.WriteLine(library.SaveSettings(entry) ? Lang.Backups.Done : Lang.Backups.Same);
            List<(string Name, Saved About)> saved = Backups.List(entry.Folder);
            if (args.ElementAtOrDefault(2) == "restore")
            {
                (string name, Saved about) = saved.FirstOrDefault(s => s.Name == Need(3));
                Console.WriteLine(Lang.Backups.Restored(library.RestoreSettings(entry, name ?? throw new Problem(Lang.Backups.Gone)), $"{about.Date.ToLocalTime():yyyy-MM-dd HH:mm}"));
                return 0;
            }
            foreach (string place in Backups.Places(entry)) Console.WriteLine($"{Lang.Backups.Where}: {place}");
            foreach ((string name, Saved about) in saved) Console.WriteLine($"{name,-20} {Lang.Backups.From(Versions.Pretty(about.Version))}. {Lang.Backups.Holds(Lang.Backups.Why(about.Why), about.Files, $"{(about.Bytes + 1023) / 1024:N0} KB", about.LeftOut)}");
            if (saved.Count == 0) Console.WriteLine(Lang.Backups.Nothing);
            return 0;
        }
        case "remove":
        {
            Entry entry = Get(Need(1));
            bool keep = args.ElementAtOrDefault(2) == "keep";
            string? left = library.Remove(entry, new() { Choices = !keep, Saved = !keep });
            Console.WriteLine(Lang.Command.Removed(entry.Recipe.Name, left));
            return 0;
        }
        case "space":
        {
            string? what = args.ElementAtOrDefault(1);
            if (what == "clear") library.ClearBuilds(args.ElementAtOrDefault(2) is { } one ? [Get(one)] : library.Programs());
            else if (what == "remove") library.RemoveTools([Need(2)]);
            else if (what == "limit") { if (!int.TryParse(Need(2), out int most) || most < 0) throw new Problem(Lang.Command.NoNumber(args[2])); if (library.Limit(most) is > 0 and var over) Console.WriteLine(Lang.Storage.Over(Size(over))); }
            else if (what != null) throw new Problem(Lang.Command.NoWord(what));
            Usage usage = Storage.Measure(library, stop.Token);
            foreach (ProgramShare p in usage.Programs) Console.WriteLine($"{p.Entry.Id,-28} {Lang.Storage.Share(Size(p.Program), p.Source > 0 ? Size(p.Source) : null, p.Build > 0 ? Size(p.Build) : null)}");
            foreach (ToolShare t in usage.Tools) Console.WriteLine($"{t.Folder,-28} {Size(t.Bytes)}. {(t.UsedBy.Count == 0 ? Lang.Storage.Unused : Lang.Storage.UsedBy(t.UsedBy))}");
            foreach (Remains r in usage.Kept) Console.WriteLine($"{r.Id,-28} {Size(r.Bytes)}. {Lang.Storage.Removed}");
            Console.WriteLine($"{Lang.Storage.Used(Size(usage.All), library.Settings.SpaceLimit)}. {Lang.Storage.Left(Size(Place.Free(library.Home.Root)), Path.GetPathRoot(library.Home.Root)!)}");
            return 0;
        }
        case "allow":
        {
            if (args.Length > 1)
            {
                string which = args[1].TrimEnd('\\', ':');
                OpenDrive drive = OpenDrives.Now().FirstOrDefault(d => d.Letter.TrimEnd(':').Equals(which, StringComparison.OrdinalIgnoreCase)) ?? throw new Problem(Lang.Command.NoDrive(args[1]));
                library.Allow(drive, args.ElementAtOrDefault(2) != "off");
            }
            foreach (OpenDrive drive in OpenDrives.Now()) Console.WriteLine(library.Settings.Drives.ContainsKey(drive.Id) ? Lang.Command.Allowed(drive.Name) : Lang.Command.NotAllowed(drive.Name));
            if (OpenDrives.Now().Count == 0) Console.WriteLine(Lang.Command.NoDrives);
            return 0;
        }
        case "recipes":
            foreach (Recipe recipe in RecipeBook.Bundled.All()) Console.WriteLine($"{recipe.Name,-20} {recipe.Source}{(recipe.For(library.System) == null ? $"  {Lang.Command.NotHere}" : "")}");
            return 0;
        case "check":
            foreach (News news in Checker.Run(library, Console.WriteLine, stop.Token)) Console.WriteLine($"{news.Title}. {news.Text}");
            return 0;
        case "inside":
        {
            int code = library.Inside(Get(Need(1)), Need(2), Console.WriteLine, stop.Token);
            Console.WriteLine(Lang.Command.Ended(code));
            return code;
        }
        case "key":
        {
            string file = Need(1);
            if (File.Exists(file)) throw new Problem(Lang.Command.FileThere(file));
            string password = Secret(Lang.Command.Password);
            if (password.Length < 12) throw new Problem(Lang.Command.Short);
            if (Secret(Lang.Command.Again) != password) throw new Problem(Lang.Command.Different);
            (string secret, string open) = SelfUpdate.NewKey(password);
            File.WriteAllText(file, secret);
            Console.WriteLine(Lang.Command.KeyMade(file, open));
            return 0;
        }
        case "release":
        {
            string installer = args.ElementAtOrDefault(1) ?? SelfUpdate.Newest(Place.Downloads) ?? throw new Problem(Lang.Command.NoInstaller);
            if (!File.Exists(installer)) throw new Problem(Lang.Source.No(installer));
            string version = System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.GetFullPath(installer)).ProductVersion?.Trim() ?? "";
            Console.WriteLine(Lang.Command.Signing(installer, version));
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string?[] places = [args.ElementAtOrDefault(2), library.Settings.KeyFile, .. new[] { user, Path.Combine(user, "Documents"), Path.Combine(user, "Desktop"), Place.Downloads }.Select(f => Path.Combine(f, "sourcebk.key"))];
            string? key = Array.Find(places, File.Exists);
            while (key == null)
            {
                Console.Write(Lang.Command.WhereKey);
                string said = (Console.ReadLine() ?? throw new OperationCanceledException()).Trim().Trim('"');
                if (File.Exists(said)) key = Path.GetFullPath(said);
            }
            string folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(installer))!, $"SourceBK {version}");
            for (int left = 3; ; left--)
                try { SelfUpdate.Pack(installer, version, File.ReadAllText(key), Secret(Lang.Command.Password), folder); break; }
                catch (Problem ex) when (ex.Message == Lang.Self.WrongKey && left > 1 && !Console.IsInputRedirected) { Console.WriteLine(Lang.Command.TryAgain); }
            if (library.Settings.KeyFile != key) library.Settings = library.Settings with { KeyFile = key };
            Console.WriteLine(Lang.Command.Packed(folder, SelfUpdate.Page(version)));
            // Someone who types gets the page and the folder. A script doesn't.
            if (OperatingSystem.IsWindows() && !Console.IsInputRedirected)
                foreach (string open in new[] { SelfUpdate.Page(version), folder }) using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(open) { UseShellExecute = true })) { }
            return 0;
        }
        case "sign":
        {
            string installer = Need(1), folder = Path.GetDirectoryName(Path.GetFullPath(installer))!;
            (byte[] manifest, byte[] signature) = SelfUpdate.Sign(installer, Need(2), File.ReadAllText(Need(3)), Secret(Lang.Command.Password));
            File.WriteAllBytes(Path.Combine(folder, "sourcebk.json"), manifest);
            File.WriteAllBytes(Path.Combine(folder, "sourcebk.json.sig"), signature);
            Console.WriteLine(Lang.Command.Upload);
            return 0;
        }
        default:
            Console.WriteLine(Lang.Command.Help);
            return args.Length == 0 ? 0 : 1;
    }
}
catch (OperationCanceledException) { Console.WriteLine(Lang.Command.Stopped); return 1; }
catch (Problem ex) { Console.WriteLine(Lang.Command.Error(ex.Message)); return 1; }

string Need(int at) => args.ElementAtOrDefault(at) ?? throw new Problem(Lang.Command.Missing);

Origin? Look(string link)
{
    if (library.InTheWay() is { Count: > 0 } drives) Console.WriteLine(Lang.Command.Warning($"{Lang.Check.Unplug(drives)}. {Lang.Check.UnplugAbout(drives.Count)}"));
    if (Address.Local(link)) return null;
    Origin? origin = SourceCheck.Ask(link, stop.Token);
    if (origin != null) origin = SourceCheck.Compare(link, origin, DateTimeOffset.UtcNow, stop.Token);
    Console.WriteLine(SourceCheck.About(link, origin));
    foreach (string what in SourceCheck.Of(link, origin, DateTimeOffset.UtcNow)) Console.WriteLine(Lang.Command.Warning(what));
    return origin;
}

Entry Get(string id) => library.Find(id.ToLowerInvariant()) ?? throw new Problem(Lang.Command.NoProgram(id));

static string Size(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : $"{(bytes + (1 << 20) - 1) >> 20} MB";

static string Secret(string question)
{
    Console.Write(question);
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
    System.Text.StringBuilder typed = new();
    while (Console.ReadKey(true) is var key && key.Key != ConsoleKey.Enter)
        if (key.Key == ConsoleKey.Backspace) typed.Length = Math.Max(0, typed.Length - 1);
        else if (!char.IsControl(key.KeyChar)) typed.Append(key.KeyChar);
    Console.WriteLine();
    return typed.ToString();
}

Recipe Load(string from, bool code = false) => File.Exists(from) && from.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(from) != "package.json" ? Recipe.Parse(File.ReadAllText(from))
    : (Environment.GetEnvironmentVariable("SOURCEBK_NO_RECIPES") == null ? RecipeBook.Bundled.For(from) : null)
    ?? library.WorkOut((Path.Exists(from) ? Address.For(from) : Address.Read(from)) ?? throw new Problem(Lang.Command.NoRecipe), p => Console.Error.WriteLine(p.Text), stop.Token, code).Recipe;

void Asked(Entry entry)
{
    if (library.Find(entry.Id)?.Question is not { } question) return;
    if (question.Origin != null) Console.WriteLine(Lang.Command.OtherKeeper(question.Was, question.Keeper));
    if (question.Moved != null) Console.WriteLine(Lang.Command.MovedTo(question.Moved));
    if (question.Scripts != null) Console.WriteLine(Lang.Command.Scripts(question.Scripts));
    if (question.Steps != null)
    {
        (List<string> fresh, List<string> gone) = entry.Recipe.Changes(question.Steps, library.System);
        foreach ((string title, List<string> lines) in new[] { (Lang.Command.New, fresh), (Lang.Command.Gone, gone) })
            if (lines.Count > 0) Console.WriteLine($"{title}\n  {string.Join("\n  ", lines)}");
    }
    Console.WriteLine(Lang.Command.Agree(entry.Id));
}

int Build(Entry entry, string release)
{
    string last = "";
    bool all = Environment.GetEnvironmentVariable("SOURCEBK_VERBOSE") != null;
    Outcome outcome;
    try
    {
        outcome = library.Build(entry, release, false, p =>
        {
            if (p.Text != last && !all) Console.WriteLine(p.Text);
            last = p.Text;
        }, all ? Console.WriteLine : null, stop.Token);
    }
    catch (Problem ex) when (library.Find(entry.Id)?.Question != null)
    {
        Console.WriteLine(Lang.Command.Error(ex.Message));
        Asked(entry);
        return 1;
    }
    Console.WriteLine(outcome switch
    {
        Outcome.Waiting => Lang.Command.Ready($"{entry.Recipe.Name} {Versions.Pretty(release)}", entry.Recipe.Name),
        Outcome.Installed => Lang.Command.Installed($"{entry.Recipe.Name} {Versions.Pretty(release)}"),
        _ => Lang.Command.Current($"{entry.Recipe.Name} {Versions.Pretty(release)}"),
    });
    return 0;
}
