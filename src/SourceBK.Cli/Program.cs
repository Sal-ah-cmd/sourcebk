using SourceBK;

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Library library;
try { library = new(new Home()); if (library.FromNewer()) throw new TooNew(); }
catch (Problem ex) { Console.WriteLine(Lang.Command.Error(ex.Message)); return 1; }
try
{
    switch (args.ElementAtOrDefault(0))
    {
        case "add":
        {
            List<string> words = [.. args.Skip(2)];
            string? how = words.Find(Installs.All.Contains);
            words.RemoveAll(w => Installs.All.Contains(w));
            bool code = words.Remove("code");
            if (words.Remove("download"))
            {
                string from = RecipeBook.Known.For(Need(1))?.Source ?? Address.Read(Need(1)) ?? throw new Problem(Lang.Command.NoRecipe);
                Recipe made = RecipeBook.Known.For(from) ?? library.Unbuilt(from);
                if (library.Offers(made, new() { Betas = true }, stop.Token).Count == 0) throw new Problem(library.OnlyInstaller(made, stop.Token) ? Lang.Makers.OnlyInstaller : Lang.Makers.Nothing);
                Origin? keeper = Look(made.Source);
                Entry added = library.Add(made, null);
                if (keeper != null) added = library.Change(added, c => c with { Origin = keeper.Id, Keeper = keeper.Keeper });
                if (words.FirstOrDefault() is { } one) added = library.Change(added, c => c with { Version = library.Look(added, stop.Token).Releases.Find(r => r == one || Versions.Pretty(r) == one) ?? throw new Problem(Lang.Makers.NotFor($"{made.Name} {one}")) });
                if (how != null) added = library.Install(added, how);
                Console.WriteLine(Lang.Makers.TakeAbout);
                Console.WriteLine(Lang.Makers.Added(added.Recipe.Name, added.Id));
                return 0;
            }
            // Which version can also be in the link itself.
            bool request = Need(1).Contains("://") && Fixes.Is(args[1]);
            string? which = words.FirstOrDefault() ?? (Need(1).Contains("://") && !request && Picking.In(args[1]) != null ? args[1] : null);
            Pick? pick = which == null ? null : Pick(new() { Name = "x", Source = Address.Read(Need(1)) is { } link && !Address.Local(link) ? link : throw new Problem(Lang.Picking.NoVersions) }, which);
            Entry entry = library.Add(Load(Need(1), code, pick?.Release));
            Origin? origin = Look(entry.Recipe.Source);
            if (origin != null) entry = library.Change(entry, c => c with { Origin = origin.Id, Keeper = origin.Keeper });
            if (code) entry = library.Follow(entry, true);
            if (pick != null) entry = library.Stay(entry, pick);
            if (how != null) entry = library.Install(entry, how);
            if ((code || pick is { Kind: not Picked.Release }) && !Library.TakesCode(entry.Recipe)) Console.WriteLine(Lang.Command.Warning(Lang.Picking.Unfit));
            if (entry.Recipe.Type != null) Console.WriteLine(Lang.Command.WorkedOut(entry.Recipe.Type, args[1]));
            if (AppControl.About is { } blocks) Console.WriteLine(Lang.Command.Warning(blocks));
            Expected expect = Expected.Of(library, entry.Recipe, entry);
            Console.WriteLine(expect.Least is not { } least ? Lang.Add.NoTime : expect.Mine ? Lang.Add.Mine(Lang.Builds.Minutes(Math.Max(1, (int)Math.Round(least.TotalMinutes)))) : $"{Lang.Add.Time((int)least.TotalMinutes, (int)expect.Most!.Value.TotalMinutes, entry.Recipe.Type == null)}.");
            if (expect.Room > 0) Console.WriteLine(Lang.Add.Room(Lang.Common.Size(expect.Room), expect.Tools == 0 ? null : Lang.Common.Size(expect.Tools), expect.Build == 0 ? null : Lang.Common.Size(expect.Build)));
            if (!expect.Fits) Console.WriteLine(Lang.Command.Warning(Lang.Add.NoRoom(Lang.Common.Size(expect.Free), Storage.Drive(library.Home))));
            Console.WriteLine(Lang.Command.Added(entry.Recipe.Name, entry.Id));
            if (request) Console.WriteLine(Lang.Command.SeeFix(entry.Id, args[1]));
            return 0;
        }
        case "makers":
        {
            Entry? entry = library.Find(Need(1));
            if (args.ElementAtOrDefault(2) is { } what)
            {
                entry = Get(args[1]);
                string? like = null;
                if (what is not ("on" or "off")) like = Makers.Like(library.Offers(entry.Recipe, new() { Betas = true }, stop.Token).SelectMany(o => library.Choice(entry.Recipe, o.Release)).FirstOrDefault(f => f.Name == what)?.Name ?? throw new Problem(Lang.Makers.NoFile(what)));
                entry = library.Take(entry, what != "off", like);
                Console.WriteLine(Lang.Makers.Now(entry.Recipe.Name, entry.Choices.Makers));
                return 0;
            }
            Recipe of = entry?.Recipe ?? RecipeBook.Known.For(Need(1)) ?? library.Unbuilt(Address.Read(Need(1)) ?? throw new Problem(Lang.Command.NoRecipe));
            List<(MakersRelease Release, MakersFile File)> all = library.Offers(of, new() { Betas = true, Like = entry?.Choices.Like }, stop.Token);
            if (all.Count == 0) { Console.WriteLine(library.OnlyInstaller(of, stop.Token) ? Lang.Makers.OnlyInstaller : Lang.Makers.Nothing); return 1; }
            all.Sort((a, b) => Versions.Compare(b.Release.Release, a.Release.Release));
            foreach ((MakersRelease release, MakersFile file) in all.Take(10)) Console.WriteLine(Lang.Makers.Offer(Versions.Pretty(release.Release), file.Name, Size(file.Size)));
            foreach (MakersFile other in library.Choice(of, all[0].Release).Skip(1)) Console.WriteLine(Lang.Makers.Offer("", other.Name, Size(other.Size)));
            return 0;
        }
        case "look":
            Look(File.Exists(Need(1)) || Directory.Exists(Need(1)) ? Address.For(Need(1)) : RecipeBook.Known.For(Need(1))?.Source ?? Address.Read(Need(1)) ?? throw new Problem(Lang.Command.NoRecipe));
            return 0;
        case "steps":
            if (args.ElementAtOrDefault(2) is { } way) // "own <file>" or "reset"
            {
                Entry mine = Get(Need(1));
                if (way is not ("own" or "reset")) throw new Problem(Lang.Command.StepsHow);
                OwnSteps? steps = way == "reset" ? null : OwnSteps.Of(Recipe.Parse(File.ReadAllText(Need(3)), true).For(library.System) ?? throw new Problem(Lang.Recipe.NotHere(mine.Recipe.Name)));
                library.Way(mine, steps);
                Console.WriteLine(steps == null ? Lang.Fixing.WentBack : Lang.Fixing.Saved);
                return 0;
            }
            Console.WriteLine(Json.Text(Load(Need(1))));
            return 0;
        case "open-with":
        {
            Entry entry = Get(Need(1));
            if (!Opening.Needed(entry.Exe)) throw new Problem(Lang.Opening.OwnFeet(entry.Recipe.Name));
            if (args.ElementAtOrDefault(2) is { } with)
            {
                if (File.Exists(with)) library.OpenWith(entry.Exe!, with); else library.OpenWith(entry.Exe!, null, with == "none" ? null : Get(with).Id);
                library.Shortcuts();
            }
            Console.WriteLine(Lang.Opening.Now(Opening.What(entry.Exe!), library.Opener(entry.Exe!)?.Name));
            return 0;
        }
        case "plugins":
        {
            string what = args.ElementAtOrDefault(1) ?? "";
            if (what is "look" or "add")
            {
                Plugin plugin = what == "add" ? library.Plug(Path.GetFullPath(Need(2))) : Plugins.Peek(library.Home, Path.GetFullPath(Need(2)));
                Console.WriteLine($"{plugin.About.Name}: {plugin.About.About}");
                foreach ((string name, IEnumerable<string> its) in new[] { (Lang.Plugins.Programs, new RecipeBook([(plugin.Recipes, null)]).All().Select(r => r.Name)), (Lang.Plugins.Kinds, new TypeBook([plugin.Types]).All().Select(t => t.Name)),
                    (Lang.Plugins.Hosts, plugin.About.Hosts.Select(h => h.Name)), (Lang.Plugins.Opens, plugin.About.Opens.Values), (Lang.Plugins.Tools, plugin.Tools.Values.Select(t => t.Name)), (Lang.Plugins.Sites, plugin.Reaches()) })
                    if (its.Any()) Console.WriteLine($"  {name}: {string.Join(", ", its.Distinct())}");
                return 0;
            }
            if (what.Length > 0)
            {
                string wanted = new Recipe { Name = Need(2) }.Id;
                Plugin plugin = Plugins.All.FirstOrDefault(p => p.Id == wanted || new Recipe { Name = p.About.Name }.Id == wanted) ?? throw new Problem(Lang.Plugins.Gone);
                switch (what)
                {
                    case "on" or "back": library.Switch(plugin, true); break;
                    case "off": library.Switch(plugin, false); break;
                    case "remove": library.Remove(plugin); break;
                    default: throw new Problem(Lang.Command.NoWord(what));
                }
            }
            foreach (Plugin one in Plugins.All) Console.WriteLine(Lang.Plugins.Line(one.Id, one.Broken != null ? Lang.Plugins.StateBroken : one.On ? Lang.Plugins.StateOn : one.Gone ? Lang.Plugins.StateGone : Lang.Plugins.StateOff, one.Broken ?? one.About.About));
            return 0;
        }
        case "report":
        {
            Entry entry = Get(Need(1));
            Console.WriteLine(entry.Stopped is { } stopped ? Report.Of(library, entry, stopped) : Lang.Command.NoReport(entry.Recipe.Name));
            return 0;
        }
        case "build":
        {
            Entry entry = Get(Need(1));
            string? wanted = args.ElementAtOrDefault(2);
            if (wanted == "again") return Build(entry, Library.Have(entry) ?? throw new Problem(Lang.Library.NotInstalled(entry.Recipe.Name)), true);
            if (wanted is "code" or "releases")
            {
                entry = library.Follow(entry, wanted == "code");
                wanted = null;
            }
            if (wanted == null && entry.Choices.Version != null && entry.Installed == null) wanted = entry.Choices.Version; // It was added for that one.
            (entry, List<string> releases) = library.Look(entry, stop.Token);
            string? release = wanted == null ? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0]
                : releases.Append(entry.Choices.Version).FirstOrDefault(r => r != null && (r == wanted || Versions.Pretty(r) == wanted || wanted.Length >= 7 && Versions.Id(r).StartsWith(wanted, StringComparison.Ordinal)));
            if (release != null) return Build(library.Change(entry, c => c with { Version = wanted == null ? null : release }), release);
            Pick pick = Pick(entry.Recipe, wanted!);
            if (pick.Kind != Picked.Release && !Library.TakesCode(entry.Recipe)) Console.WriteLine(Lang.Command.Warning(Lang.Picking.Unfit));
            return Build(library.Stay(entry, pick), pick.Release);
        }
        case "beside":
        {
            Entry entry = Get(Need(1));
            Pick? pick = Need(2) == "code" ? null : Pick(entry.Recipe, args[2]);
            string name = args.ElementAtOrDefault(3) ?? library.NameBeside(entry, pick?.Name ?? Lang.Installing.Code);
            Entry made = library.Beside(entry, name, true, c => c);
            made = pick == null ? library.Follow(made, true) : library.Stay(made, pick);
            Console.WriteLine(made.Choices.Own != null ? Lang.Installing.ApartAbout : Lang.Command.Warning(Lang.Installing.SharedAbout(entry.Recipe.Name)));
            (made, List<string> releases) = library.Look(made, stop.Token);
            return Build(made, pick?.Release ?? releases[0]);
        }
        case "branches":
            foreach (string branch in library.Branches(Get(Need(1)).Recipe, stop.Token)) Console.WriteLine(branch);
            return 0;
        case "install":
        {
            string how = Need(2);
            Entry entry = library.Install(Get(Need(1)), how switch { "normal" => null, Installs.Portable => how, _ => throw new Problem(Lang.Command.NoWord(how)) });
            Console.WriteLine($"{entry.Recipe.Name}: {Lang.Installing.About(entry.Choices.Install)}");
            if (entry.Choices.Install != null) Console.WriteLine(entry.Choices.Own != null ? $"{Lang.Installing.OwnFolder} {Lang.Installing.StartWith(Carry.Script(entry.Recipe.Name))}" : Lang.Installing.SharedFolder);
            if (entry.Installed != null) Console.WriteLine(entry.Folder.App);
            return 0;
        }
        case "zip":
            Console.WriteLine(Lang.Installing.PackedAt(library.Pack(Get(Need(1)), args.ElementAtOrDefault(2) is { } to ? Path.GetFullPath(to) : null)));
            return 0;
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
                string? release = library.Due(entry, releases, args.Length > 1);
                if (release != null && args.Length == 1 && library.Settings.WaitForHotspot && Network.Metered && library.Loads(entry, release)) Console.WriteLine(Lang.Command.Metered(Versions.Named(entry.Recipe.Name, release)));
                else if (release != null) worst = Math.Max(worst, Build(entry, release));
                else Console.WriteLine($"{entry.Recipe.Name} {(entry.Installed is { } have ? Lang.Command.UpToDate(Versions.Pretty(have.Version)) : Lang.Command.NotInstalled)}");
            }
            return worst;
        }
        case "list":
            foreach (Entry entry in library.Programs())
                Console.WriteLine($"{entry.Id,-24} {(entry.Installed is { } have ? Versions.Pretty(have.Version) : entry.Folder.Away ? Lang.Moving.NoDriveShort : Lang.Command.NotBuilt),-16} {library.Space(entry) >> 20,6} MB{(entry.Waiting == null ? "" : $"  {Lang.Command.UpdateReady}")}{(Library.Shaky(entry) ? $"  {Lang.Command.KeepsClosing}" : "")}{(entry.Choices.Gone != null ? $"  {Lang.Command.ProjectGone}" : "")}");
            return 0;
        case "versions":
            if (args.ElementAtOrDefault(2) == "here") { foreach (string release in library.OnThisPc(Get(Need(1)))) Console.WriteLine(Versions.Pretty(release)); return 0; }
            foreach (string release in library.Look(Get(Need(1)), stop.Token).Releases) Console.WriteLine(Versions.IsCode(release) ? $"{Versions.Pretty(release)}  {Versions.Id(release)[..10]}" : Versions.Pretty(release));
            return 0;
        case "back":
        {
            Entry entry = Get(Need(1));
            string before = entry.Previous?.Version ?? throw new Problem(Lang.Command.NoEarlier(entry.Recipe.Name));
            if (Library.Shaky(entry) || !Library.Ours(entry, entry.Previous)) return Build(entry, library.GoBack(ref entry));
            return Build(library.Change(entry, c => c with { Version = before }), before);
        }
        case "point":
        {
            Entry entry = Get(Need(1));
            if (Need(2) == "back")
            {
                (entry, string? old) = library.PointBack(entry);
                Console.WriteLine(Lang.Pointing.Back(entry.Recipe.Name));
                if (old != null) return Build(entry, old.Length > 0 ? old : library.Look(entry, stop.Token).Releases[0]);
                if (entry.Installed is { } now) Console.WriteLine(Lang.Command.Current(Versions.Named(entry.Recipe.Name, now.Version)));
                return 0;
            }
            string link = Address.Read(args[2]) ?? throw new Problem(Lang.Command.NoRecipe);
            // The program's own recipe is as good for a copy of the project. With "anew", or if there's none, it's worked out.
            bool same = entry.Recipe.Type == null && args.ElementAtOrDefault(3) != "anew" && !Address.Local(link) && !Address.Archive(link) && RecipeBook.Known.For(args[2]) == null;
            Recipe recipe = same ? entry.Recipe with { Source = link } : Load(args[2]);
            if (recipe.Source == entry.Recipe.Source) throw new Problem(Lang.Pointing.Same);
            Origin? origin = Look(recipe.Source);
            if (same) library.Releases(recipe, stop.Token); // It has to be there, at least.
            Console.WriteLine(same ? Lang.Pointing.Reuse : Lang.Command.WorkedOut(recipe.Type, args[2]));
            Console.WriteLine(Lang.Pointing.Now(library.Point(entry, recipe, origin).Recipe.Name));
            return 0;
        }
        case "move":
        {
            Entry entry = Get(Need(1));
            string? where = null;
            if (Need(2) != "back") where = (Moving.For(entry.Folder, library.Home).Find(d => d.Root.TrimEnd('\\', ':').Equals(args[2].TrimEnd('\\', ':'), StringComparison.OrdinalIgnoreCase)) ?? throw new Problem(Lang.Moving.NoDrive(args[2]))).Root;
            string? left = library.Move(entry, where, _ => { }, stop.Token);
            Console.WriteLine(Lang.Moving.Done(entry.Recipe.Name, library.Find(entry.Id)!.Folder.Large));
            if (left != null) Console.WriteLine(Lang.Moving.Left(left));
            return 0;
        }
        case "export":
        {
            string file = Path.GetFullPath(Need(1));
            if (!file.EndsWith(Taking.Extension, StringComparison.OrdinalIgnoreCase)) file += Taking.Extension;
            int programs = Taking.Save(library, file, args.ElementAtOrDefault(2) == "settings", p => Console.Error.WriteLine(p.Text), stop.Token);
            Console.WriteLine(Lang.Taking.Saved(programs, Lang.Common.Size(new FileInfo(file).Length)));
            foreach (Entry entry in library.Programs()) if (Taking.Stays(entry) is { } why) Console.WriteLine($"{entry.Recipe.Name}: {why}");
            return 0;
        }
        case "import":
        {
            string file = Path.GetFullPath(Need(1));
            (Taken taken, List<string> left) = Taking.Read(file, library.System);
            Console.WriteLine(Lang.Taking.Made($"{taken.Date.ToLocalTime():yyyy-MM-dd HH:mm}", taken.Programs.Count));
            foreach (TakenProgram one in taken.Programs)
            {
                string link = one.Recipe.Source;
                bool there = library.Find(one.Recipe.Id) != null;
                Console.WriteLine($"{one.Recipe.Id,-24} {link}{(one.Choices.Arguments is { } said ? $"  {Lang.Taking.Starts(said)}" : "")}{(there ? $"  ({Lang.Taking.There})" : "")}");
                if (there || RecipeBook.Known.For(link) != null) continue;
                Origin? origin = SourceCheck.Ask(link, stop.Token);
                if (origin != null) origin = SourceCheck.Compare(link, origin, DateTimeOffset.UtcNow, stop.Token);
                foreach (string what in SourceCheck.Of(link, origin, DateTimeOffset.UtcNow)) Console.WriteLine($"{"",-24} {Lang.Command.Warning(what)}");
            }
            foreach (string what in left) Console.WriteLine(Lang.Command.Warning(what));
            if (args.ElementAtOrDefault(2) is not { } add) { Console.WriteLine(Lang.Command.Warning(Lang.Taking.Only)); Console.WriteLine(Lang.Command.ToBring(args[1])); return 0; }
            if (add != "add") throw new Problem(Lang.Command.NoWord(add));
            Brought brought = Taking.Bring(library, file, taken, [.. taken.Programs.Select(p => p.Recipe.Id)], true, true);
            foreach (string what in brought.Problems) Console.WriteLine(Lang.Command.Warning(what));
            Console.WriteLine(Lang.Taking.Brought(brought.Added.Count));
            return 0;
        }
        case "kind":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) is { } what) entry = library.Be(entry, what switch { "original" => null, "command" => Kinds.Command, "extension" => Kinds.Extension, _ => what });
            Console.WriteLine(Lang.Kind.Is(entry.Recipe.Name, entry.Kind));
            if (entry.Kind == Kinds.Extension && Manifest.In(entry.Folder.App) is { } manifest)
            {
                Console.WriteLine($"{Lang.Extensions.May}:");
                foreach (string can in manifest.Access.Count == 0 ? [Lang.Extensions.Nothing] : Manifest.Say(manifest.Access)) Console.WriteLine($"  {can}");
                if (Extensions.Loaded(entry) is { Count: > 0 } browsers) Console.WriteLine(Lang.Extensions.In([.. browsers.Select(b => b.Name)]));
                else if (Browser.Here().Find(b => !b.IsFirefox) is { } one) Console.WriteLine($"{Lang.Extensions.OpenAt(one.Name, one.Page)}\n{Lang.Extensions.Developer}\n{Lang.Extensions.LoadIt}\n  {entry.Folder.App}");
                else Console.WriteLine($"{Lang.Extensions.NoBrowser}\n  {entry.Folder.App}");
            }
            if (entry.Kind == Kinds.Font)
            {
                foreach ((_, Face face) in FontDestination.Of(entry)) Console.WriteLine($"  {face.Name}");
                Console.WriteLine(FontDestination.Installed(entry) ? Lang.Fonts.Installed : Lang.Fonts.NotInstalled);
                if (FontDestination.Taken(entry) is { Count: > 0 } taken) Console.WriteLine(Lang.Fonts.Taken(taken));
            }
            if (entry.Kind != Kinds.Command) return 0;
            foreach ((string name, string? before) in library.Commands(entry)) Console.WriteLine($"{name}{(before == null ? "" : $"  ({Lang.Kind.Before(name, before)})")}");
            return 0;
        }
        case "--serve": // What SourceBK starts to hand out a web app's pages, if only the command is there.
            return new Library(new Home(Need(2))).Find(Need(1), true) is { Installed: not null } pages && Web.Serve(pages, TimeSpan.FromHours(12), stop.Token) ? 0 : 1;
        case "web":
        {
            Entry entry = Get(Need(1));
            if (entry.Kind != Kinds.Web) throw new Problem(Lang.Web.IsNot(entry.Recipe.Name));
            switch (args.ElementAtOrDefault(2))
            {
                case null: break;
                case "close": Library.Close(entry); Console.WriteLine(Lang.Web.Stopped(entry.Recipe.Name)); return 0;
                case "alone": entry = library.Alone(entry, true); break;
                case "online": entry = library.Alone(entry, false); break;
                case var other: throw new Problem(Lang.Command.NoWord(other));
            }
            Console.WriteLine(Library.Serving(entry) ? Lang.Web.On(Web.Address(entry, entry.Choices.Port!.Value)) : Lang.Web.Off);
            Console.WriteLine(entry.Choices.Alone ? Lang.Web.IsAlone : Lang.Web.IsOnline);
            return 0;
        }
        case "projects":
        {
            if (args.ElementAtOrDefault(1) is not { } which)
            {
                foreach (Making each in library.Makings()) Console.WriteLine($"{each.Name,-28} {each.Folder}  {each.Problem ?? Lang.Projects.Count(each.Needs.Programs.Count)}");
                return 0;
            }
            if (which == "add") { Show(library.Begin(Need(2))); return 0; }
            Making one = library.Makings().Find(m => m.Name.Equals(which, StringComparison.OrdinalIgnoreCase) || Files.Names.Equals(m.Folder, Path.GetFullPath(which))) ?? throw new Problem(Lang.Projects.NoProject(which));
            string On(string program) => library.Needs(one).Find(n => n.Name == program || n.Entry?.Id == program || n.Entry?.Recipe.Name.Equals(program, StringComparison.OrdinalIgnoreCase) == true)?.Name ?? throw new Problem(Lang.Projects.NotOn(program));
            switch (args.ElementAtOrDefault(2))
            {
                case null: Show(one); return 0;
                case "use": Show(library.Tie(one, Get(Need(3)), args.ElementAtOrDefault(4) == "newer")); return 0;
                case "drop": Show(library.Needs(one, On(Need(3)), null)); return 0;
                case "remove": library.Forget(one); return 0;
                case "get":
                    foreach (Needed need in library.Needs(one).Where(n => n.State is Having.Missing or Having.Other))
                    {
                        Obtainable found = library.Obtain(need, p => Console.Error.WriteLine(p.Text), stop.Token);
                        Console.WriteLine($"{Versions.Named(found.Recipe.Name, found.Release)}  {need.Need.From}");
                        if (found.Origin != null) Console.WriteLine($"  {SourceCheck.About(need.Need.From, found.Origin)}");
                        foreach (string odd in SourceCheck.Of(need.Need.From, found.Origin, DateTimeOffset.UtcNow)) Console.WriteLine(Lang.Command.Warning(odd));
                        if (args.ElementAtOrDefault(3) == "add") Console.WriteLine(Lang.Command.Added(found.Recipe.Name, library.Add(found).Id));
                    }
                    return 0;
                case var other: throw new Problem(Lang.Command.NoWord(other));
            }
            void Show(Making project)
            {
                Console.WriteLine($"{project.Name}  {project.Folder}");
                if (project.Problem != null) Console.WriteLine(Lang.Command.Warning(project.Problem));
                List<Needed> needs = library.Needs(project);
                foreach (Needed need in needs)
                    Console.WriteLine($"  {need.Name,-26} {Lang.Projects.Wants(need.Need.Version),-16} {need.State switch { Having.Here => $"{Lang.Projects.Here}: {Versions.Pretty(need.Entry!.Installed!.Version)} ({need.Entry.Id})", Having.Other => Lang.Projects.Has(Versions.Pretty(need.Entry!.Installed!.Version)), Having.NotBuilt => Lang.Projects.NotBuilt, _ => Lang.Projects.Missing }}");
                foreach (Made made in Makings.Look(project.Folder).Where(m => !needs.Exists(n => n.Need.From.Equals(m.From, StringComparison.OrdinalIgnoreCase)))) Console.WriteLine($"  {Lang.Projects.Made(made.Name, made.Version, Path.GetRelativePath(project.Folder, made.File))}");
            }
        }
        case "collections":
        {
            if (args.ElementAtOrDefault(1) is not { } which)
            {
                foreach (Collection each in library.Settings.Collections) Console.WriteLine($"{each.Name,-28} {(each.When is { } rule ? Lang.Collections.Says(rule) : Lang.Projects.Count(each.Programs.Count))}");
                return 0;
            }
            switch (args.ElementAtOrDefault(2))
            {
                case null: break;
                case "add": if (library.Collection(which) == null) library.Collect(null, new() { Name = which }); library.Collect(which, Get(Need(3)), true); break;
                case "drop": library.Collect(which, Get(Need(3)), false); break;
                case "delete": library.Uncollect(which); Console.WriteLine(Lang.Collections.Deleted(which)); return 0;
                case var other: throw new Problem(Lang.Command.NoWord(other));
            }
            Collection group = library.Collection(which) ?? throw new Problem(Lang.Collections.None(which));
            foreach (Entry entry in library.Programs().Where(p => Library.In(group, p, DateTimeOffset.UtcNow))) Console.WriteLine(entry.Recipe.Name);
            return 0;
        }
        case "places":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) is { } what)
            {
                if (what is not ("add" or "remove" or "replace")) throw new Problem(Lang.Command.NoWord(what));
                entry = library.Into(entry, Need(3), what != "remove", what == "replace");
                Console.WriteLine(Lang.Addons.Now(entry.Recipe.Name, Path.GetFullPath(args[3]), what != "remove"));
            }
            if (AddonDestination.HostOf(entry) is not { } host) throw new Problem(Lang.Addons.NoProgram);
            Console.WriteLine(Lang.Addons.For(host.Name));
            List<(string Name, string Folder, There State)> places = library.Places(entry);
            foreach ((string name, string folder, There state) in places) Console.WriteLine($"  {name}: {Lang.Addons.How(state)}\n    {folder}");
            if (places.Count == 0) Console.WriteLine(host.Mark != null ? Lang.Addons.Projects(0) : Lang.Addons.NotFound(host.Name));
            if (places.Exists(p => p.State == There.Yes) && host.Then.Length > 0) Console.WriteLine(host.Then);
            return 0;
        }
        case "category" or "tags":
        {
            Entry entry = Get(Need(1));
            string[]? names = args.Length < 3 ? null : args[2] == "original" ? [] : args[2].Split(',');
            if (names != null) entry = args[0] == "tags" ? library.Tag(entry, args[2] == "original" ? null : names) : library.Sort(entry, args[2] == "original" ? null : names);
            Console.WriteLine(string.Join(", ", args[0] == "tags" ? entry.Tags : entry.Category));
            return 0;
        }
        case "skip":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) == "off") { library.Unpass(entry); return 0; }
            string release = Library.Newer(entry) ?? Library.Skipped(entry) ?? throw new Problem(Lang.Command.Current(entry.Recipe.Name));
            library.Pass(entry, release);
            Console.WriteLine(Lang.Program.PassedAbout(Versions.Pretty(release)));
            return 0;
        }
        case "open":
        {
            Entry entry = Get(Need(1));
            try { library.Open(entry, sure: args.ElementAtOrDefault(2) == "anyway"); return 0; }
            catch (NotOurs ex)
            {
                Console.WriteLine(Lang.Command.Error(ex.Message));
                foreach ((string file, Wrong what) in ex.Files) Console.WriteLine(Lang.Odd.Line(file, what));
                Console.WriteLine(Lang.Odd.About);
                Console.WriteLine(Lang.Odd.Repair(entry.Id));
                Console.WriteLine(Lang.Odd.Open(entry.Id));
                return 1;
            }
        }
        case "repair":
        {
            Entry entry = Get(Need(1));
            foreach ((string file, Wrong what) in library.LookOver(entry)) Console.WriteLine(Lang.Odd.Line(file, what));
            return Build(entry, library.Mend(entry), true);
        }
        case "known":
        {
            if (args is [_, "make", var zip, var folder]) { Console.WriteLine(Holes.Make(zip, folder, DateTimeOffset.UtcNow)); return 0; }
            if (args.ElementAtOrDefault(1) is { } which) { library.Bear(Get(which)); return 0; }
            Holes.Refresh(library, DateTimeOffset.UtcNow, Console.WriteLine, stop.Token, true);
            library.Compare();
            List<Entry> risky = [.. library.Programs().Where(p => p.Choices.Holes.Count > 0)];
            foreach (Entry entry in risky)
            {
                Console.WriteLine(Lang.Holes.Several(Versions.Named(entry.Recipe.Name, entry.Installed!.Version), entry.Choices.Holes.Count));
                foreach (Hole one in entry.Choices.Holes) Console.WriteLine($"  {Lang.Holes.Line(one.Id, one.About)}\n    {(one.Fix is { } fix ? Lang.Holes.Without(Versions.Pretty(fix)) : Lang.Holes.NoFix)} {Holes.Page(one.Id, entry.Recipe.Source)}");
            }
            if (risky.Count == 0) Console.WriteLine(Lang.Holes.None);
            if (Holes.Made(library.Home) is { } made) Console.WriteLine(Lang.Holes.Of($"{made:yyyy-MM-dd}"));
            return 0;
        }
        case "lock":
        {
            Entry entry = Get(Need(1));
            string? what = args.ElementAtOrDefault(2);
            Locked now = entry.Choices.Locked ?? new();
            entry = what switch
            {
                null or "on" => library.Lock(entry, now),
                "off" => library.Lock(entry, null),
                "online" or "offline" => library.Lock(entry, now with { Internet = what == "online" }),
                "add" or "remove" => library.Let(library.Lock(entry, now), Need(3), what == "add"),
                _ => throw new Problem(Lang.Command.NoWord(what)),
            };
            Console.WriteLine(Lang.Locked.Now(entry.Recipe.Name, entry.Choices.Locked != null));
            if (entry.Choices.Locked is not { } locked) return 0;
            Console.WriteLine($"{Lang.Locked.Reach(locked.Folders.Count, locked.Internet)}{(locked.Folders.Count == 0 ? "" : $"\n  {string.Join("\n  ", locked.Folders)}")}");
            Console.WriteLine(entry.Installed?.Trial is not { } tried ? Lang.Locked.Unknown : tried == Trial.Good ? Lang.Locked.Good : Lang.Locked.Bad);
            Console.WriteLine(Lang.Locked.Still);
            if (OpenDrives.Now() is { Count: > 0 } open) Console.WriteLine(Lang.Command.Warning(Lang.Locked.Drives(OpenDrive.Names(open))));
            return 0;
        }
        case "news":
        {
            Entry entry = Get(Need(1));
            WhatsNew? news = library.News(entry, stop.Token);
            foreach (ReleaseNotes one in news?.Releases ?? [])
            {
                Console.WriteLine(Lang.Notes.Head(Versions.Named(entry.Recipe.Name, one.Release), one.Date?.ToLocalTime().ToString("yyyy-MM-dd")));
                foreach (NoteLine line in one.Lines) Console.WriteLine($"  {new string(' ', 2 * line.Level)}{(line.Kind == NoteKind.Item ? "- " : "")}{line.Text}");
            }
            if (news?.Changes.Count > 0) Console.WriteLine($"{Lang.Notes.Changes}\n  {string.Join("\n  ", news.Changes)}");
            if (news is not { Releases.Count: > 0 } and not { Changes.Count: > 0 }) Console.WriteLine($"{Lang.Notes.Nothing} {Address.News(entry.Recipe.Source, false)}");
            return 0;
        }
        case "sites":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) is { } what)
            {
                string site = Need(3).ToLowerInvariant();
                if (what is not ("allow" or "forbid")) throw new Problem(Lang.Command.NoWord(what));
                entry = library.Allow(entry, site, what == "allow");
                Console.WriteLine(what == "allow" ? Lang.Sites.Allowed(entry.Recipe.Name, site) : Lang.Sites.Forbidden(entry.Recipe.Name, site));
                return 0;
            }
            if (entry.Recipe.For(library.System) is not { } build || !build.Online) { Console.WriteLine(Lang.Sites.None); return 0; }
            foreach (string site in Toolbox.Sites(build, entry.Choices, Packages.Allowed(entry, build))) Console.WriteLine(entry.Choices.Sites.Contains(site) ? $"{site}  {Lang.Sites.Yours}" : site);
            foreach (string site in Library.Refused(entry)) Console.WriteLine($"{site}  {Lang.Sites.Refused}");
            return 0;
        }
        case "swap":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(3) is not { } with)
            {
                string? find = args.ElementAtOrDefault(2);
                Swapped wanted = Swaps.Wanted(entry.Folder);
                foreach (string file in find == null ? wanted.Files.Keys : entry.Installed?.Files.Keys.Where(f => f.Contains(find, StringComparison.OrdinalIgnoreCase)) ?? []) Console.WriteLine($"{file}{(wanted.Files.ContainsKey(file) ? $"  ({Lang.Swaps.Yours})" : "")}");
                return 0;
            }
            string path = args[2].Replace('\\', '/');
            entry = with == "original" ? library.Unreplace(entry, path) : library.Replace(entry, path, Path.GetFullPath(with));
            Console.WriteLine(!Swaps.Fits(entry.Folder.App, entry.Installed, entry.Folder) ? Lang.Swaps.Later : with == "original" ? Lang.Swaps.Back(path) : Lang.Swaps.Done(path));
            return 0;
        }
        case "edit":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) is not { } path)
            {
                foreach (Edit one in Edits.All(entry.Folder)) Console.WriteLine($"{one.Path}  {(one.Same ? Lang.Edits.Same : Library.Outdated(entry) ? Lang.Edits.Waits : Lang.Edits.In)}");
                return 0;
            }
            if (path == "sort")
            {
                foreach (string file in library.Untangle(entry)) Console.WriteLine(file);
                return 0;
            }
            if (args.ElementAtOrDefault(3) == "original") { library.Unedit(entry, path.Replace('\\', '/')); Console.WriteLine(Lang.Edits.Undone(path)); return 0; }
            Console.WriteLine(Lang.Edits.File(library.Edit(entry, path, args.ElementAtOrDefault(3) is { } own ? Path.GetFullPath(own) : null, cancel: stop.Token)));
            return 0;
        }
        case "fix":
        {
            Entry entry = Get(Need(1));
            if (args.ElementAtOrDefault(2) is not { } link)
            {
                foreach (Fix fix in entry.Choices.Fixes) Console.WriteLine($"{fix.Called,-10} {fix.Title}  ({(entry.Installed?.Fixes?.Exists(f => f.Print == fix.Print) == true ? Lang.Fixes.In : Lang.Fixes.Waits)})");
                if (entry.Choices.Fixes.Count == 0) Console.WriteLine(Lang.Fixes.Paste);
                if (Library.Unmended(entry)) Console.WriteLine(Lang.Command.BuildFixes(entry.Id));
                return 0;
            }
            if (link == "out") { entry = library.Unmend(entry, Need(3).TrimStart('#')); Console.WriteLine($"{Lang.Fixes.Out(args[3])} {Lang.Command.BuildFixes(entry.Id)}"); return 0; }
            if (!Library.Fixable(entry)) throw new Problem(entry.Choices.Makers ? Lang.Fixes.NotTheirs : Lang.Fixes.NoSite);
            Offered offered = Fixes.Ask(entry.Recipe.Source, link, stop.Token);
            string print = offered.Fix.Print[..12];
            if (args.ElementAtOrDefault(3) == print) { entry = library.Mend(entry, offered); Console.WriteLine($"{Lang.Fixes.Added(offered.Fix.Called)} {Lang.Command.BuildFixes(entry.Id)}"); return 0; }
            Console.WriteLine($"{Lang.Fixes.Heading(offered.Fix)}\n{Lang.Fixes.By(offered.Fix)}".Trim());
            Console.WriteLine(offered.Fix.Taken ? offered.Fix.Request ? Lang.Fixes.Accepted : Lang.Fixes.InHistory : Lang.Command.Warning(offered.Fix.Request ? Lang.Fixes.Anyone : Lang.Fixes.Strange));
            Console.WriteLine(Lang.Fixes.Size(offered.Files.Count, offered.Files.Sum(f => f.Added), offered.Files.Sum(f => f.Gone)));
            foreach (Touched file in offered.Files) Console.WriteLine($"  {file.Path}  {Lang.Fixes.Lines(file.Added, file.Gone)}");
            if (offered.Steering is { Count: > 0 } steers) Console.WriteLine(Lang.Command.Warning($"{Lang.Fixes.Steers} {string.Join(", ", steers)}"));
            if (offered.Opaque) throw new Problem(Lang.Fixes.Opaque);
            Console.WriteLine(Lang.Command.AddFix(entry.Id, link, print));
            return 0;
        }
        case "watch":
        {
            string? what = args.ElementAtOrDefault(1);
            if (what == "stop")
            {
                Watched one = library.Watching.Find(w => w.Name.Equals(Need(2), StringComparison.OrdinalIgnoreCase) || w.Source.Equals(args[2].TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) ?? throw new Problem(Lang.Command.NoProgram(args[2]));
                library.Unhear(one.Source);
                Console.WriteLine(Lang.Watching.Stopped(one.Name));
                return 0;
            }
            if (what == "look") library.Listen(Console.WriteLine, stop.Token);
            else if (what != null) Console.WriteLine(Lang.Watching.Watches(library.Hear(what, stop.Token).Name));
            foreach (Watched one in library.Watching) Console.WriteLine($"{one.Name,-24} {(one.Gone ? Lang.Watching.Gone : one.Latest is { } latest && Versions.IsRelease(latest) ? Versions.Pretty(latest) : Lang.Watching.NoReleases),-16} {(one.News ? Lang.Watching.New : "")}".TrimEnd());
            if (library.Watching.Count == 0) Console.WriteLine(Lang.Watching.None);
            return 0;
        }
        case "history":
        {
            List<Happened> all = library.History.All();
            if (args.ElementAtOrDefault(1) == "clear") { library.History.Clear(); Console.WriteLine(Lang.History.Cleared); return 0; }
            if (args.ElementAtOrDefault(1) == "undo")
            {
                Happened done = all.Find(h => h.Id == Need(2)) ?? throw new Problem(Lang.History.Different);
                if (library.Resets(done)) { int files = library.RestoreSettings(Get(done.Program), done.Saved!); Console.WriteLine(Lang.Backups.Restored(files, $"{done.Date.ToLocalTime():yyyy-MM-dd HH:mm}")); return 0; }
                List<Trace> can = library.Undoable(done);
                if (args.ElementAtOrDefault(3) is { } which) can = [.. can.Where(t => $"{t.What} {t.Where}".Contains(which, StringComparison.OrdinalIgnoreCase))];
                library.Undo(done, can);
                foreach (Trace trace in can) Console.WriteLine(Lang.History.Line(trace, !done.Put.Contains(trace)));
                return 0;
            }
            string? only = args.ElementAtOrDefault(1)?.ToLowerInvariant();
            foreach (Happened one in all.Where(h => only == null || h.Program == only).Take(100))
            {
                Console.WriteLine($"{one.Id}  {one.Date.ToLocalTime():yyyy-MM-dd HH:mm}  {Lang.History.What(one)}{(one.Alone ? $"  ({Lang.History.ByItself})" : "")}");
                foreach (Trace trace in one.Put) Console.WriteLine($"                + {Lang.History.Line(trace, true)}");
                foreach (Trace trace in one.Taken) Console.WriteLine($"                - {Lang.History.Line(trace, false)}");
            }
            if (all.Count == 0) Console.WriteLine(Lang.History.None);
            return 0;
        }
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
            foreach (Recipe recipe in RecipeBook.Known.All()) Console.WriteLine($"{recipe.Name,-20} {recipe.Source}{(recipe.For(library.System) == null ? $"  {Lang.Command.NotHere}" : "")}");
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

// Finds a version by its name or link, and says so if it could be from a stranger.
Pick Pick(Recipe recipe, string which)
{
    Pick found = library.Pick(recipe, which, stop.Token);
    Console.WriteLine($"{(found.Kind == Picked.Branch ? Lang.Picking.TheBranch(found.Name) : found.Kind == Picked.Commit ? Lang.Picking.TheCommit(found.Name) : Lang.Picking.TheRelease(found.Name))}{(Versions.IsCode(found.Release) ? $". {Lang.Picking.CodeFrom(Versions.Pretty(found.Release))}" : "")}");
    if (found.Belongs != true) Console.WriteLine(Lang.Command.Warning(found.Belongs == false ? Lang.Picking.Strange : Lang.Picking.Unknown));
    return found;
}

Recipe Load(string from, bool code = false, string? wanted = null) => File.Exists(from) && from.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(from) != "package.json" ? Recipe.Parse(File.ReadAllText(from))
    : (Environment.GetEnvironmentVariable("SOURCEBK_NO_RECIPES") == null ? RecipeBook.Known.For(from) : null)
    ?? library.WorkOut((Path.Exists(from) ? Address.For(from) : Address.Read(from)) ?? throw new Problem(Lang.Command.NoRecipe), p => Console.Error.WriteLine(p.Text), stop.Token, code, wanted).Recipe;

void Asked(Entry entry)
{
    if (library.Find(entry.Id)?.Question is not { } question) return;
    if (question.Origin != null) Console.WriteLine(Lang.Command.OtherKeeper(question.Was, question.Keeper));
    if (question.Trial != null) Console.WriteLine(Lang.Program.ClosesAtOnceAbout(question.Trial, entry.Installed != null));
    if (question.Moved != null) Console.WriteLine(Lang.Command.MovedTo(question.Moved));
    if (question.Sites is { } sites) Console.WriteLine($"{Lang.Sites.Wants(sites)} {Lang.Sites.QuestionAbout}");
    if (question.Access is { } more) Console.WriteLine($"{Lang.Extensions.Wants(entry.Recipe.Name)}:\n  {string.Join("\n  ", Manifest.Say(more))}\n{Lang.Extensions.WantsAbout}");
    if (question.Scripts != null) Console.WriteLine(Lang.Command.Scripts(question.Scripts));
    if (question.Fixes != null) Console.WriteLine(Lang.Fixes.DontFitAbout);
    if (question.Edits is { } edits)
    {
        foreach (string file in edits) Console.WriteLine(Edits.Open(entry.Folder, file) ? file : $"{file} {Lang.Edits.Gone}");
        Console.WriteLine(Lang.Edits.ToSort(entry.Id));
    }
    if (question.Steps != null)
    {
        (List<string> fresh, List<string> gone) = entry.Recipe.Changes(question.Steps, library.System);
        foreach ((string title, List<string> lines) in new[] { (Lang.Command.New, fresh), (Lang.Command.Gone, gone) })
            if (lines.Count > 0) Console.WriteLine($"{title}\n  {string.Join("\n  ", lines)}");
    }
    Console.WriteLine(Lang.Command.Agree(entry.Id));
}

int Build(Entry entry, string release, bool again = false)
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
        }, all ? Console.WriteLine : null, stop.Token, again);
    }
    catch (Problem ex) when (library.Find(entry.Id)?.Question != null)
    {
        Console.WriteLine(Lang.Command.Error(ex.Message));
        Asked(entry);
        return 1;
    }
    Console.WriteLine(outcome switch
    {
        Outcome.Waiting => Lang.Command.Ready(Versions.Named(entry.Recipe.Name, release), entry.Recipe.Name),
        Outcome.Installed => Lang.Command.Installed(Versions.Named(entry.Recipe.Name, release)),
        _ => Lang.Command.Current(Versions.Named(entry.Recipe.Name, release)),
    });
    return 0;
}
