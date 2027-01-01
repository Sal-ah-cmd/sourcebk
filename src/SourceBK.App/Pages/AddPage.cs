using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>
/// Paste a link or pick a zip or a folder, see what would happen, build it. Without a recipe, SourceBK works the steps out
/// and says so. With "into", it's not for another program, but the new address of that one.
/// </summary>
sealed class AddPage(string start = "", string? into = null) : Page
{
    bool anew; // Works the steps out from the new project's own files, although there are ones for the program.
    bool same; // Uses the ones for the program.
    string typed = "";
    string? address; // What was typed, as a link to build from.
    bool code;       // Its newest code, not its last release.
    bool named;      // The link is one to a branch, a commit or a release.
    Pick? pick;      // That one, or a version that was picked here.
    string? how;     // How to install it, one of Installs.
    bool request;    // The link is one to a change that isn't in the project yet.
    Recipe? recipe;
    List<string>? releases;
    string? trouble;
    string? going; // What it's doing while it looks at a project that has no recipe.
    Origin? origin; // What the project's site says about it.
    List<string> stands = []; // What stands out about that.
    bool asked; // The site has answered, or it can't be asked.
    bool makers;     // Their finished program, not one that's built here.
    string? like, theirs; // Which of their files, and of which release. Null for the best guess and the newest.
    List<(MakersRelease Release, MakersFile File)> offers = []; // What there is.
    bool installer;  // There's only one for installing it, and SourceBK can't take that.
    DateTime began, drivesAt;
    IReadOnlyList<OpenDrive> drives = []; // The ones that nothing is built for while they're there.
    CancellationTokenSource looking = new();
    TextBox box = new();

    public override string Title => into == null ? Lang.Add.Title : Lang.Pointing.Title;

    /// <summary>The program that gets another address.</summary>
    Entry? For => into == null ? null : Library.Find(into, true);

    public override Control Body()
    {
        box = new() { Text = typed, PlaceholderText = "https://github.com/...", MinWidth = 200 };
        Avalonia.Automation.AutomationProperties.SetName(box, Lang.Add.Box);
        box.TextChanged += (_, _) => { if (box.Text != typed) Typed(box.Text ?? ""); };
        // The light version has no sidebar, and this can be all there is.
        Button? settings = Shell.Full ? null : Ui.Button(Lang.Common.Settings, () => Shell.Open(new SettingsPage()), "link");
        if (For is { } old) return Ui.Column(16, Ui.Column(4, Ui.Title(Lang.Pointing.From(old.Recipe.Name)), Ui.Quiet(Lang.Pointing.About)), box, Stands(), recipe != null ? Found(recipe) : typed.Trim().Length > 3 ? Unknown() : null);
        return Ui.Column(16, Ui.Sides(Ui.Column(4, Ui.Title(Lang.Add.Question), Ui.Quiet(Lang.Add.Paste)), settings),
            Ui.Column(8, box, recipe != null ? null : Ui.Flow(Ui.Button(Lang.Add.Folder, Folder), Ui.Button(Lang.Add.File, Pick))), Stands(), recipe != null ? Found(recipe) : typed.Trim().Length > 3 ? Unknown() : Start());
    }

    public override void Opened()
    {
        Shell.Focus(box, 0);
        if (start.Length > 0) Use(start);
    }

    /// <summary>What to offer before anything is typed.</summary>
    Control Start()
    {
        List<Control> rows = [];
        List<Recipe> known = [.. RecipeBook.Known.All()];
        foreach (Recipe each in known.Where(r => r.For(Library.System) != null && Library.Find(r.Id) == null).ToList())
        {
            Grid row = Ui.Sides(Ui.Beside(new Tile(each, 36), Ui.Column(2, Ui.Text(each.Name, bold: true), Ui.Quiet(each.Summary, "Small"))), Ui.Text("›", "Quiet", "Title"));
            Button button = new() { Content = row, Classes = { "row" } };
            Avalonia.Automation.AutomationProperties.SetName(button, each.Name);
            button.Click += (_, _) => Typed(each.Source, true);
            rows.Add(button);
        }
        if (rows.Count == 0) return Ui.Quiet(known.Count == 0 ? Lang.Add.NoList : Lang.Add.AllThere);
        return Ui.Column(8, Ui.Quiet(Lang.Add.Pick), Ui.Rows(rows));
    }

    async void Typed(string text, bool now = false)
    {
        typed = text;
        looking.Cancel();
        CancellationToken stop = (looking = new()).Token;
        Recipe? before = recipe;
        recipe = RecipeBook.Known.For(text);
        if (recipe?.For(Library.System) == null) recipe = null;
        going = address = null;
        same = false;
        (makers, like, theirs, offers, installer) = (false, null, null, [], false);
        if (into != null) Shell.Say(null); // What was said about another address.
        (code, named, pick) = (false, false, null);
        request = into == null && Fixes.Is(text);
        string? wrong = null;
        if (recipe == null) try { address = Address.Read(text); } catch (Problem ex) { wrong = ex.Message; }
        if (recipe != null || address is { } link0 && !Address.Local(link0) && !Address.Archive(link0)) try { named = Picking.In(text) is { Kind: not "request" }; } catch (Problem ex) { (wrong, recipe, address) = (ex.Message, null, null); }
        if (!now) try { await Task.Delay(recipe == null ? 700 : 50, stop); } catch (TaskCanceledException) { return; }
        // The same steps as before are as good for a copy of the project, until someone says otherwise.
        if (recipe == null && !anew && address is { } next && !Address.Local(next) && !Address.Archive(next) && For is { Recipe: { Tested: true } steps }) (recipe, same) = (steps with { Source = next }, true);
        if (recipe != before || recipe == null || named) { releases = null; trouble = null; }
        trouble ??= wrong;
        Inspect(recipe?.Source ?? address, stop);
        if (into == null) Offers(recipe ?? (address == null ? null : new() { Name = Address.Name(address), Source = address }), stop);
        // Looking at a project can need a download first, and those only start with a button.
        if (!same && address is { } link && First(link) == null) { WorkOut(link, stop); return; }
        Draw();
        if (recipe is not { } found || releases != null) return;
        try { (releases, pick) = await Task.Run(() => (Library.Releases(found, stop), named ? Library.Pick(found, text, stop) : null), stop); }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { trouble = ex.Message; }
        Usual();
        if (!stop.IsCancellationRequested) Draw();
    }

    /// <summary>A link to the newest release means the program as such, which goes on to the next one.</summary>
    void Usual()
    {
        if (pick is { Kind: Picked.Release } && releases != null && pick.Release == Versions.Latest(releases, false)) pick = null;
    }

    /// <summary>Looks at where the program comes from, while everything else goes on. Building it waits for that, but not for long.</summary>
    async void Inspect(string? link, CancellationToken stop)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (origin, asked, began) = (null, link == null || !SourceCheck.Asks(link), DateTime.UtcNow);
        stands = link == null ? [] : SourceCheck.Of(link, null, now);
        if (asked) return;
        try
        {
            Origin? found = await Task.Run(() => SourceCheck.Ask(link!, stop) is { } about ? SourceCheck.Compare(link!, about, now, stop) : null, stop);
            if (stop.IsCancellationRequested) return;
            (origin, stands) = (found, SourceCheck.Of(link!, found, now));
            Draw();
            while (releases == null && trouble == null) await Task.Delay(100, stop);
            if (releases != null && recipe is { } known && Newest() is { } release && await Task.Run(() => Library.Changed(known, release, stop), stop) is { } changed && !stop.IsCancellationRequested) stands.Add(changed);
        }
        catch (Exception ex) when (ex is OperationCanceledException or Problem) { }
        if (stop.IsCancellationRequested) return;
        asked = true;
        Draw();
    }

    /// <summary>Looks what its makers publish. If their site doesn't say, there's still the own build.</summary>
    async void Offers(Recipe? of, CancellationToken stop)
    {
        if (of == null || !Makers.Asks(of.Source)) return;
        try
        {
            (List<(MakersRelease, MakersFile)> found, bool only) = await Task.Run(() => (Library.Offers(of, new() { Like = like }, stop) is { Count: > 0 } all ? all : Library.Offers(of, new() { Betas = true }, stop), Library.OnlyInstaller(of, stop)), stop);
            if (stop.IsCancellationRequested) return;
            (offers, installer) = (found, only);
            if (offers.Count > 0 || installer && recipe == null) Draw();
        }
        catch (Exception ex) when (ex is OperationCanceledException or Problem) { }
    }

    /// <summary>The release of theirs that's picked, or the newest one that's no early version.</summary>
    (MakersRelease Release, MakersFile File) Theirs() => offers.Find(o => o.Release.Release == theirs) is { Release: not null } one ? one
        : Versions.Latest(Versions.Buildable(offers.Select(o => o.Release.Release), null), false) is { } newest ? offers.Find(o => o.Release.Release == newest) : offers[0];

    /// <summary>Between the own build and what the makers have built. Null if there's nothing to choose from.</summary>
    Control? Whose() => offers.Count == 0 ? null : Ui.Column(4,
        recipe?.Type == Makers.Only ? null : Ui.Choice([(Lang.Makers.Build, false), (Lang.Makers.Take, true)], makers, to => { makers = to; Draw(); }), Ui.Quiet(makers ? Lang.Makers.TakeAbout : Lang.Makers.BuildAbout, "Small"));

    /// <summary>What there is to know about the makers' download, and to pick.</summary>
    Control Download(Recipe found)
    {
        (MakersRelease release, MakersFile file) = Theirs();
        List<MakersFile> files = Library.Choice(found, release);
        List<string> all = Versions.Buildable(offers.Select(o => o.Release.Release), null);
        ComboBox version = Ui.Small(Lang.Add.Version, all.Select(r => (r == all[0] ? Lang.Add.Newest(Versions.Pretty(r)) : Versions.IsBeta(r) ? $"{Versions.Pretty(r)}, {Lang.Picking.Beta.ToLowerInvariant()}" : Versions.Pretty(r), r)).ToList(), release.Release, to => { theirs = to; Draw(); });
        version.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        ComboBox which = Ui.Small(Lang.Makers.File, files.Select(f => (f.Name, Makers.Like(f.Name))).ToList(), Makers.Like(file.Name), to => { like = to; Again(); });
        which.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        void Again()
        {
            offers = [.. offers.Select(o => (o.Release, Library.Choice(found, o.Release).Find(f => Makers.Like(f.Name) == like) ?? o.File))];
            Draw();
        }
        return Ui.Column(16, Rows.AppControl(Shell), Ui.Card(Ui.Column(16, Ui.Beside(new Tile(found, 48), Ui.Column(2, Ui.Heading(found.Name), found.Summary.Length == 0 ? null : Ui.Quiet(found.Summary, "Small"))), Ui.Fields(
        [
            (Lang.Makers.How, Whose()!), (Lang.Add.Version, version), (Lang.Makers.File, Ui.Column(4, files.Count > 1 ? which : Ui.Text(file.Name), files.Count > 1 ? Ui.Quiet(Lang.Makers.FileAbout, "Small") : null)),
            (Lang.Installing.How, How()), (Lang.Check.Name, asked || origin != null ? Ui.Text(SourceCheck.About(found.Source, origin)) : Ui.Quiet(Lang.Common.Looking)),
            (Lang.Add.Takes, Ui.Text(file.Size > 0 ? Lang.Makers.Size(Ui.Size(file.Size)) : Lang.Makers.NoSize)), .. found.License.Length == 0 ? [] : new (string, Control)[] { (Lang.Add.License, Ui.Text(found.License)) },
        ]))), Ui.Quiet($"{Lang.Add.AfterRelease} {Lang.Makers.Asks}"));
    }

    StackPanel How() => Ui.Column(4, Ui.Choice<string?>([(Lang.Installing.Normal, null), (Lang.Installing.Portable, Installs.Portable), (Lang.Installing.Try, Installs.Try), (Lang.Installing.Zip, Installs.Zip)], how, to => { how = to; Draw(); }), Ui.Quiet(Lang.Installing.About(how), "Small"));

    /// <summary>Looks for drives that a build could get at, also while one is being plugged in or out.</summary>
    async void Watch()
    {
        drivesAt = DateTime.UtcNow;
        IReadOnlyList<OpenDrive> now = await Task.Run(Library.InTheWay);
        if (now.SequenceEqual(drives)) return;
        drives = now;
        Draw();
    }

    public override void Tick()
    {
        if (DateTime.UtcNow - drivesAt > TimeSpan.FromSeconds(3)) Watch();
        if (asked || began == default || DateTime.UtcNow - began < TimeSpan.FromSeconds(10)) return;
        asked = true; // A site that doesn't answer is no reason not to build.
        Draw();
    }

    string? Newest() => pick?.Release ?? (releases == null ? null : Versions.Latest(releases, false) ?? releases[0]);

    List<string> Odd() => pick == null || pick.Belongs == true ? stands : [.. stands, pick.Belongs == false ? Lang.Picking.Strange : Lang.Picking.Unknown];

    Control? Stands() => Odd() is not { Count: > 0 } odd || recipe == null && address == null ? null
        : Ui.Note([Ui.Heading(Lang.Check.Heading), .. odd.Select(s => Ui.Text(s)), Ui.Quiet(Lang.Check.About, "Small"), Ui.Flow(Ui.Button(Lang.Check.Page, () => Shell.Show(pick is { Kind: not Picked.Release } one ? Address.Page(recipe?.Source ?? address!, one.Release) : recipe?.Source ?? address!)))]);

    static readonly Dictionary<string, string> Git = new() { ["git"] = "2+" };

    /// <summary>What has to be downloaded before SourceBK can look at a project. Null if nothing has to.</summary>
    string? First(string link) => Address.Local(link) ? null : Address.Archive(link) ? Lang.Add.GetsFile : Library.Tools.Needed(Git) is [var git, ..] ? Lang.Add.GetsGit(git.Size) : null;

    async void WorkOut(string link, CancellationToken stop)
    {
        trouble = null;
        going = Lang.Source.Looking;
        (recipe, releases) = (null, null);
        Draw();
        try
        {
            string text = typed;
            Pick? one = pick;
            (Recipe found, List<string> all) = await Task.Run(() =>
            {
                if (named) one = Library.Pick(new() { Name = "x", Source = link }, text, stop);
                return Library.WorkOut(link, p => going = p.Text, stop, code, one?.Release);
            }, stop);
            if (stop.IsCancellationRequested) return;
            (recipe, releases, pick, named) = (found, all, one, false);
            Usual();
        }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { if (stop.IsCancellationRequested) return; trouble = ex.Message; }
        going = null;
        Draw();
    }

    public override void Changed() => Draw();

    void Draw()
    {
        int caret = box.CaretIndex;
        bool focus = box.IsFocused;
        Redraw();
        if (focus) Shell.Focus(box, caret);
    }

    Control Found(Recipe found)
    {
        if (makers && offers.Count > 0 && Library.Find(found.Id, true) == null) return Download(found);
        if (found.For(Library.System) is not { } build) return Ui.Quiet(Lang.Add.There(found.Name)); // One that's only there as a download.
        (string once, (string Name, string Size)? big) = Say.Needs(Library, [found]);
        string? newest = Newest();
        bool there = into == null && Library.Find(found.Id) != null;
        List<(string, Control)> fields =
        [
            (Lang.Add.Recipe, found.Tested ? Ui.Row(4, Ui.Text("✓", "Good", bold: true), Ui.Text(Lang.Add.HasRecipe, "Good", bold: true)) : Ui.Text(Lang.Add.NoRecipe(found.Type, Plugins.Of(found)))),
            (newest != null && Versions.IsCode(newest) && pick == null && !code ? Lang.Add.Source : Lang.Add.Version, newest != null && Offer(found, there) is { } offer ? offer : newest != null ? Ui.Text(Kind(found.Source, newest) + (address != null && Versions.IsCode(newest) && !Address.Local(address) && !Address.Archive(address) && !releases!.Exists(Versions.IsRelease) ? Lang.Add.NoReleases : "")) : trouble != null ? Ui.Text(trouble, "Problem") : Ui.Quiet(Lang.Common.Looking)),
            .. Address.Local(found.Source) ? [] : new (string, Control)[] { (Lang.Check.Name, asked || origin != null ? Ui.Text(SourceCheck.About(found.Source, origin)) : Ui.Quiet(Lang.Common.Looking)) },
            (Lang.Add.BuildsOn, Ui.Text(build.Online ? Lang.Add.PartlyOnline : Lang.Add.Offline)),
        ];
        if (into != null)
        {
            if (address != null && For?.Recipe.Tested != false) fields[0] = (Lang.Pointing.Steps, Ui.Column(4, found.Tested ? Ui.Text(Lang.Pointing.Reuse) : Ui.Text(Lang.Add.NoRecipe(found.Type, Plugins.Of(found))), Anew()));
            if (found.License.Length > 0) fields.Add((Lang.Add.License, Ui.Text(found.License)));
            return Ui.Column(16, found.Tested ? null : Ui.Note(Ui.Heading(Lang.Add.NotTried), Ui.Text(Lang.Add.NotTriedAbout)),
                pick is not { Kind: not Picked.Release } || Library.TakesCode(found) ? null : Ui.Note(Ui.Text(Lang.Picking.Unfit)), Ui.Card(Ui.Fields([.. fields])));
        }
        if (!there && Library.KeptFor(found) is { } kept) fields.Add((Lang.Parting.Before, Ui.Text(kept.Choices.Icon == null ? Lang.Parting.Back : Lang.Parting.BackIcon)));
        if (!there) fields.Add((Lang.Add.Takes, Takes(Say.Expect(Library, found))));
        if (once.Length > 0) fields.Add((Lang.Add.AlsoGets, Ui.Text(Lang.Add.Once(once))));
        if (big is { } b) fields.Add((Lang.Add.Needs, Ui.Text(Lang.Add.WindowsAsks(b.Name, b.Size), "Problem")));
        if (found.License.Length > 0) fields.Add((Lang.Add.License, Ui.Text(found.License)));
        if (!there) fields.Insert(2, (Lang.Installing.How, How()));
        if (!there && Whose() is { } whose) fields.Insert(0, (Lang.Makers.How, whose));
        return Ui.Column(16,
            found.Tested || there ? null : Ui.Note(Ui.Heading(Lang.Add.NotTried),
                Ui.Text(Lang.Add.NotTriedAbout)),
            pick is not { Kind: not Picked.Release } || Library.TakesCode(found) ? null : Ui.Note(Ui.Text(Lang.Picking.Unfit)),
            request ? Ui.Note(Ui.Text(Lang.Fixes.FirstAdd(found.Name)), !there ? null : Ui.Flow(Ui.Button(Lang.Fixes.Add, () => Shell.Open(new AddFixPage(found.Id, typed)), "main"))) : null,
            there ? null : Rows.Unplug(Shell, drives, Watch),
            there ? null : Rows.AppControl(Shell),
            Ui.Card(Ui.Column(16, Ui.Beside(new Tile(found, 48), Ui.Column(2, Ui.Heading(found.Name), Ui.Quiet(found.Summary, "Small"))), Ui.Fields([.. fields]))),
            Ui.Quiet(there ? Lang.Add.There(found.Name) : Shell.Work.Busy ? Lang.Add.Busy : After(found, newest)));
    }

    /// <summary>Between the steps that the program has, and ones that fit the new project if it has changed.</summary>
    Button Anew()
    {
        Button button = Ui.Button(anew ? Lang.Pointing.SameSteps : Lang.Pointing.OtherSteps, () => { anew = !anew; recipe = null; releases = null; Typed(typed, true); }, "link");
        button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        return button;
    }

    public static StackPanel Takes((string Time, string? Room, string? Short) expect) =>
        Ui.Column(2, Ui.Text(expect.Time), expect.Room == null ? null : Ui.Quiet(expect.Room, "Small"), expect.Short == null ? null : Ui.Text(expect.Short, "Problem", "Small"));

    /// <summary>The versions to choose from, the newest first. Null if there's only the one.</summary>
    Control? Offer(Recipe found, bool there)
    {
        bool tagged = releases?.Exists(Versions.IsRelease) == true;
        if (there || !tagged && pick == null || releases == null || Address.Local(found.Source) || Address.Archive(found.Source)) return null;
        string? first = tagged ? Versions.Latest(releases.Where(Versions.IsRelease), false) ?? releases.Find(Versions.IsRelease) : null;
        List<(string Name, (Pick? Pick, bool Code) Value)> options = [];
        if (pick is { Kind: not Picked.Release }) options.Add(((pick.Kind == Picked.Branch ? Lang.Add.OfBranch : (Func<string, string, string>)Lang.Add.OfCommit)(pick.Name, Versions.Pretty(pick.Release)), (pick, false)));
        else if (pick != null && !releases.Contains(pick.Release)) options.Add((Versions.Pretty(pick.Release), (pick, false)));
        if (first != null) options.Add((Lang.Add.Newest(Versions.Pretty(first)), (null, false)));
        options.AddRange(releases.Where(r => Versions.IsRelease(r) && r != first).Select(r => (Versions.IsBeta(r) ? $"{Versions.Pretty(r)}, {Lang.Picking.Beta.ToLowerInvariant()}" : Versions.Pretty(r), ((Pick?)new Pick(Picked.Release, Versions.Pretty(r), r), false))));
        if (Library.TakesCode(found) || code) options.Insert(Math.Min(options.Count, first == null || pick is { Kind: not Picked.Release } ? 2 : 1), (Lang.Add.TheCode, (null, true)));
        ComboBox box = Ui.Small(Lang.Add.Version, options, (pick, code), value =>
        {
            (pick, code) = value;
            // Steps that were worked out are only right for the version they were worked out for.
            if (!same && address is { } link) WorkOut(link, looking.Token); else Again(found);
        });
        box.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        return Ui.Column(4, box, Ui.Quiet(Lang.Add.OrLink, "Small"));
    }

    /// <summary>With a recipe, only the list of versions can be another one.</summary>
    async void Again(Recipe found)
    {
        CancellationToken stop = looking.Token;
        bool on = code;
        try { releases = await Task.Run(() => Library.Releases(found, stop, new() { Code = on }), stop); }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { trouble = ex.Message; }
        if (!stop.IsCancellationRequested) Draw();
    }

    static string Kind(string source, string newest) => !Versions.IsCode(newest) ? Lang.Add.Newest(Versions.Pretty(newest))
        : Address.Folder(source) ? Lang.Add.ThisFolder(Ui.When(Versions.When(newest))) : Address.Local(source) || Address.Archive(source) ? Lang.Add.ThisFile(Versions.Pretty(newest))
        : Lang.Add.NewestCode(Versions.Pretty(newest));

    /// <summary>What to expect once it's built.</summary>
    string After(Recipe recipe, string? newest)
    {
        string source = recipe.Source;
        if (how == Installs.Try) return Lang.Add.TryNext;
        if (pick != null) return Lang.Add.Copy(recipe.Tested, pick.Kind == Picked.Branch ? Lang.Add.InBranch(pick.Name) : Lang.Add.Stays);
        if (Address.Local(source)) return Address.Folder(source) ? Lang.Add.AfterFolder : Lang.Add.AfterFile;
        return Address.Archive(source) ? Lang.Add.AfterLink : Lang.Add.Copy(recipe.Tested, newest != null && Versions.IsCode(newest) ? Lang.Add.AfterCode : Lang.Add.AfterRelease);
    }

    /// <summary>Always in sight, however much there is to say about a program.</summary>
    public override Control? Foot()
    {
        if (recipe is not { } found) return null;
        if (into != null)
        {
            Button use = Ui.Button(Lang.Pointing.Use, Point, "main");
            use.IsEnabled = releases != null && asked;
            return Ui.Sides(Ui.Flow(Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(found)))), use);
        }
        Button go = Ui.Button(found.Tested ? Lang.Common.BuildIt : Lang.Common.TryIt, Build, "main");
        Entry? there = Library.Find(found.Id, true);
        if (makers && there == null)
        {
            Button get = Ui.Button(Lang.Makers.Download, Get, "main");
            get.IsEnabled = asked && offers.Count > 0;
            return Ui.Sides(Ui.Quiet(""), get);
        }
        if (found.For(Library.System) == null) return null;
        if (there?.Installed != null && pick is { } other) go = Ui.Button(Lang.Installing.KeepBoth, () => Shell.Open(new BesidePage(there.Id, other)), "main"); // It's a link to another version of it.
        go.IsEnabled = releases != null && asked && (there == null || there.Installed != null && pick != null);
        return Ui.Sides(Ui.Flow(Ui.Button(Lang.Common.SeeSteps, () => Shell.Open(new StepsPage(found))), there == null ? Only(found.Source) : null), go);
    }

    /// <summary>Hearing about a project needs nothing of it here. The light version has no page for that.</summary>
    Button? Only(string source) => !Shell.Full || into != null || Address.Local(source) || Address.Archive(source) ? null : Ui.Button(Lang.Watching.Only, async () =>
    {
        Watched? one = null;
        if (!await Shell.Try(() => one = Library.Hear(source))) return;
        InBackground.Sync(Library);
        Shell.Go(Tab.Updates);
        Shell.Open(new WatchPage());
        Shell.Say(Lang.Watching.Watches(one!.Name), true);
    });

    /// <summary>A project's last release can be years old, while its code goes on.</summary>
    Button Other() => Ui.Button(code ? Lang.Add.UseReleases : Lang.Add.UseCode, () => { code = !code; WorkOut(address!, looking.Token); });

    async void Point()
    {
        if (recipe is not { } chosen || For is not { } entry) return;
        bool good = false;
        await Shell.Try(() =>
        {
            entry = Library.Point(entry, chosen, origin);
            good = true; // From here on, only looking for its versions can fail, and that's tried again.
            if (code) entry = Library.Follow(entry, true);
            if (pick != null) entry = Library.Stay(entry, pick);
            entry = Library.Look(entry).Entry;
        });
        if (!good) return;
        InBackground.Sync(Library);
        Shell.Work.Clear(entry.Id);
        Shell.Program(entry.Id);
        Shell.Say(Lang.Pointing.Now(entry.Recipe.Name), true);
    }

    async void Build()
    {
        if (recipe is not { } chosen || Newest() is not { } release) return;
        Entry? entry = null;
        if (!await Shell.Try(() => 
        {
            entry = Library.Add(chosen);
            if (origin is { } from) entry = Library.Change(entry, c => c with { Origin = from.Id, Keeper = from.Keeper });
            if (code) entry = Library.Follow(entry, true);
            if (pick != null) entry = Library.Stay(entry, pick);
            if (how != null) entry = Library.Install(entry, how);
            entry = Library.Look(entry).Entry;
        })) return; // Looking marks what's out already, so later releases get their waiting time.
        InBackground.Sync(Library);
        // If it was here before, what was picked back then is back, too.
        bool before = pick == null && (entry!.Choices.Version != null || entry.Choices.Code == true && !code);
        string link = typed;
        if (!request) Shell.Work.Start(entry!, before ? null : release);
        Shell.Program(entry!.Id);
        if (request) Shell.Open(new AddFixPage(entry.Id, link)); // That's built together with it, or not at all.
    }

    /// <summary>Takes the makers' download. No step of the recipe runs for that.</summary>
    async void Get()
    {
        if (recipe is not { } chosen) return;
        string release = Theirs().Release.Release;
        Entry? entry = null;
        if (!await Shell.Try(() =>
        {
            entry = Library.Add(chosen, like);
            if (origin is { } from) entry = Library.Change(entry, c => c with { Origin = from.Id, Keeper = from.Keeper });
            if (theirs != null && release != Versions.Latest(Versions.Buildable(offers.Select(o => o.Release.Release), null), false)) entry = Library.Change(entry, c => c with { Version = release });
            if (how != null) entry = Library.Install(entry, how);
            entry = Library.Look(entry).Entry;
        })) return;
        InBackground.Sync(Library);
        Shell.Work.Start(entry!, release);
        Shell.Program(entry!.Id);
    }

    /// <summary>What can't be built here can still have a download of its makers.</summary>
    Border? Instead(string link) => offers.Count == 0 ? !installer ? null : Ui.Note(Ui.Text(Lang.Makers.OnlyInstaller)) : Ui.Note(Ui.Heading(Lang.Makers.Take), Ui.Text(Lang.Makers.CantBuildAbout), Ui.Flow(Ui.Button(Lang.Makers.Switch, () =>
    {
        (recipe, makers, trouble) = (Library.Unbuilt(link), true, null);
        Draw();
    }, "main")));

    Control Unknown()
    {
        if (going != null) return Ui.Quiet(Lang.Add.Going(going));
        if (trouble != null && into == null && address is { } gone && Instead(gone) is { } instead) return Ui.Column(16, Cant(), instead);
        if (trouble != null) return Cant();
        if (address is not { } link) return Ui.Note(Ui.Heading(Lang.Add.NoLink), Ui.Text(Lang.Add.NoLinkAbout));
        return Ui.Note(Ui.Heading(Lang.Add.Unknown), Ui.Text(Lang.Add.UnknownAbout(First(link))), Ui.Flow(Ui.Button(Lang.Add.LookAtIt, () => WorkOut(link, looking.Token), "main")));
    }

    Border Cant() => Ui.Note(Ui.Heading(Lang.Add.Cant), Ui.Text(trouble!), anew ? Anew() : null, address != null && !Address.Local(address) ? Ui.Text(Lang.Add.CantAbout) : null, Ui.Flow(address != null && !Address.Local(address) && !Address.Archive(address) ? Other() : null, address == null ? null : Only(address), Own() is not { } self ? null : Ui.Button(Lang.Fixing.Own, () => Shell.Open(new FixPage(self, null)))));

    /// <summary>To begin with for someone who knows how a project is built that SourceBK doesn't recognize.</summary>
    Recipe? Own() => into != null || address is not { } link || new Recipe { Name = Address.Name(link), Source = link } is not { Id.Length: > 0 and <= 60 } self || Library.Find(self.Id) != null ? null : self;

    async void Folder()
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = Lang.Add.PickFolder });
        if (folders.Count > 0) Use(folders[0].TryGetLocalPath());
    }

    async void Pick()
    {
        FilePickerFileType known = new(Lang.Add.Kinds) { Patterns = ["*.zip", "*.tar.gz", "*.tgz", "*.tar", "*.json", "CMakeLists.txt", "SConstruct", "project.godot", "*.sln", "*.slnx", "*.csproj"] };
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Add.PickFile, FileTypeFilter = [known, new(Lang.Common.Everything) { Patterns = ["*"] }] });
        if (files.Count > 0) Use(files[0].TryGetLocalPath());
    }

    /// <summary>Something that was picked or dropped: a zip, a folder, a link or a recipe.</summary>
    void Use(string? from)
    {
        if (from == null) { Shell.Say(Lang.Add.NotAFile); return; }
        if (from.EndsWith(Taking.Extension, StringComparison.OrdinalIgnoreCase) && File.Exists(from)) { Shell.Back(); Shell.Open(new BringPage(from)); return; }
        if (!from.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(from).Equals("package.json", StringComparison.OrdinalIgnoreCase) || !File.Exists(from)) { Typed(from, true); return; }
        try
        {
            if (new FileInfo(from).Length > 256 << 10) throw new Problem(Lang.Add.TooLarge);
            Recipe own = Recipe.Parse(File.ReadAllText(from));
            if (own.For(Library.System) == null) throw new Problem(Lang.Recipe.NotHere(own.Name));
            Shell.Open(new StepsPage(own, true));
        }
        catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Shell.Say(ex.Message); }
    }
}
