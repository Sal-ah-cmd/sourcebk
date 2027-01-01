using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SourceBK;

/// <summary>One screen. Builds its controls anew each time something about it changes.</summary>
abstract class Page
{
    public Shell Shell { get; set; } = null!;
    protected Library Library => Shell.Library;

    /// <summary>Shown next to the way back. The first page has none.</summary>
    public virtual string Title => "";
    public abstract Control Body();
    public virtual Control? Foot() => null;

    /// <summary>Called once, when the page is first shown.</summary>
    public virtual void Opened() { }

    /// <summary>Called several times a second while the page is showing.</summary>
    public virtual void Tick() { }

    /// <summary>A build started or ended, or something else about the programs is different now.</summary>
    public virtual void Changed() => Redraw();

    /// <summary>F5. Looks for new versions.</summary>
    public virtual void Refresh() { }

    /// <summary>Has the window to itself, without the sidebar.</summary>
    public virtual bool Alone => false;

    /// <summary>A file, folder or link was dropped on the window. True if this page has a use for it.</summary>
    public virtual bool Drop(string what) => false;

    /// <summary>The page that this one is a part of: a program's, for each of its tabs.</summary>
    public Page? Host { get; set; }

    /// <summary>What the place in a long page is remembered for. A tab has its own.</summary>
    public virtual object Spot => this;

    /// <summary>Nothing more to do here. Goes to where the result shows.</summary>
    protected void Done()
    {
        if (Host is TabsPage tabs) tabs.Go(Part.Overview); else Shell.Back();
    }

    protected void Redraw() => Shell.Redraw(Host ?? this);
}

/// <summary>
/// The window: a sidebar with six pages, and what was opened from them on top, with a way back. The light version has no
/// sidebar. It begins with its one program.
/// </summary>
sealed class Shell : Window
{
    readonly Stack<Page> pages = [];
    readonly Dictionary<Tab, Page> tabs = [];
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly StackPanel notice = new() { IsVisible = false }, news = new() { IsVisible = false };
    readonly Sidebar sidebar;
    readonly Border room = new();
    readonly Func<Home, Library> make;
    ScrollViewer? scroll;
    Tab here;
    List<Entry> programs = [];
    int stamp;
    bool leaving, wide, told, sweeping;
    DateTime looked, left;
    TextBox? first;

    public Library Library { get; private set; } = null!;
    public Work Work { get; private set; } = null!;

    /// <summary>With the library and its sidebar. Light is installed without, and the settings can change it.</summary>
    public bool Full => Library.Settings.Library ?? !File.Exists(Path.Combine(AppContext.BaseDirectory, "light"));

    /// <summary>All programs, read again only if something about them changed.</summary>
    public IReadOnlyList<Entry> Programs
    {
        get
        {
            int now = Library.Stamp();
            if (now == stamp) return programs;
            programs = Library.Programs();
            stamp = now;
            return programs;
        }
    }

    /// <summary>All programs, with how they're doing.</summary>
    public List<Shelved> Shelved() => [.. Programs.Select(e => new Shelved(e, Work.For(e.Id) is { } job ? Shelf.Of(e, job.Running, job.InLine, job.Problem != null) : Shelf.Of(e)))];
    public bool Dark { get; private set; }

    /// <summary>For pictures of the window: no clock, no internet.</summary>
    public static bool Still { get; set; }

    public Shell(Library library, Func<Home, Library>? make = null)
    {
        this.make = make ?? (home => new Library(home));
        sidebar = new(Go, name => { if (name == null) Open(new CollectionPage()); else Group(name); });
        Use(library);
        Title = "SourceBK";
        wide = Full;
        Width = wide ? 1000 : 760;
        Height = wide ? 660 : 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using (Stream icon = typeof(Shell).Assembly.GetManifestResourceStream("app.ico")!) Icon = new(icon);
        DockPanel.SetDock(sidebar, Dock.Left);
        Content = new DockPanel { Children = { sidebar, room } };
        timer.Tick += (_, _) => Beat();
        if (Application.Current?.PlatformSettings is { } platform)
        {
            Dark = platform.GetColorValues().ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Dark;
            platform.ColorValuesChanged += (_, values) => { Dark = values.ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Dark; Paint(); };
        }
        Paint();
        // A zip, a folder or a link can be dropped anywhere.
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, (_, e) => e.DragEffects = Dropped(e.DataTransfer) != null ? DragDropEffects.Copy : DragDropEffects.None);
        DragDrop.AddDropHandler(this, (_, e) => { if (Dropped(e.DataTransfer) is { } from && !(pages.TryPeek(out Page? page) && page.Drop(from))) Open(from.EndsWith(Taking.Extension, StringComparison.OrdinalIgnoreCase) ? new BringPage(from) : new AddPage(from)); });
        Closing += (_, e) =>
        {
            if (!Work.Busy || Still) return;
            // Closing hides the window and lets the build finish. Pressing Stop is the way to end it.
            e.Cancel = leaving = true;
            left = DateTime.Now;
            Hide();
        };
    }

    /// <summary>Goes on with another library, for example in the folder that the user has just chosen.</summary>
    public void Use(Library library)
    {
        Library = library;
        Work = new(library);
        Work.Changed += () =>
        {
            if (pages.TryPeek(out Page? page)) page.Changed();
            Count();
            if (leaving && !Work.Busy) Leave();
        };
        (programs, stamp) = (library.Programs(), library.Stamp());
        InBackground.Moved(library.Home);
    }

    public void Use(Home home) => Use(make(home));

    /// <summary>Of several files, the one that says how the project is built, or else the first.</summary>
    static string? Dropped(IDataTransfer data)
    {
        List<string> files = [.. (data.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>()];
        return files.FirstOrDefault(f => Project.Names.Any(n => n.IsMatch(Path.GetFileName(f)))) ?? files.FirstOrDefault() ?? (data.TryGetText()?.Trim() is { Length: > 0 and < 2000 } text && !text.Contains('\n') ? text : null);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // Whatever still goes wrong is said and written down. It doesn't take the window with it, or a build that's running.
        if (!Still) Dispatcher.UIThread.UnhandledException += (_, args) =>
        {
            args.Handled = true;
            InBackground.Log(args.Exception.ToString());
            Say(Lang.Common.Unexpected(args.Exception.Message));
        };
        if (!Still) timer.Start();
        if (first != null) Focus(first, 0);
    }

    public void Paint()
    {
        contrast = HighContrast.Now;
        Look.Apply(Application.Current!, Look.Named(Library.Settings.Theme, Library.Home, Dark));
    }

    WindowsColors? contrast;

    public void Beat()
    {
        if (!pages.TryPeek(out Page? page)) return;
        if (Library.Held.Count == 0) told = false;
        else if (!IsVisible && !told) Tell();
        page.Tick();
        if (HighContrast.Now != contrast) { Paint(); page.Changed(); } // Turned on or off, or other colors.
        if (page is NewerPage) return; // Nothing here is for this SourceBK to touch.
        if (!Still && DateTime.Now - looked < TimeSpan.FromSeconds(3)) return;
        looked = DateTime.Now;
        // The background check may have done something meanwhile.
        if (Library.Stamp() != stamp)
        {
            _ = Programs;
            page.Changed();
            Count();
        }
        if (!Still && !watching && DateTime.Now - watched > TimeSpan.FromMinutes(5)) Watch();
        if (!sweeping && programs.Exists(p => p.Choices is { Install: Installs.Try, Opened: not null })) Sweep();
    }

    bool watching;
    DateTime watched;

    /// <summary>Looks up whether a program has closed by itself. The page notices if that's something to tell.</summary>
    async void Watch()
    {
        watching = true;
        try { await Task.Run(() => Library.Watch(DateTimeOffset.UtcNow)); }
        catch (Exception ex) when (ex is Problem or System.IO.IOException or UnauthorizedAccessException) { InBackground.Log(ex.Message); }
        watching = false;
        watched = DateTime.Now;
    }

    /// <summary>Programs that were only there to try go once they've been closed.</summary>
    async void Sweep()
    {
        sweeping = true;
        List<(string Id, string Name)> gone = await Task.Run(Library.Sweep);
        sweeping = false;
        if (gone.Count == 0) return;
        foreach ((string id, _) in gone) Work.Clear(id);
        if (pages.Any(p => p is TabsPage tabs && gone.Exists(g => g.Id == tabs.Id) || p is ProgramPage page && gone.Exists(g => g.Id == page.Id))) Home();
        InBackground.Sync(Library);
        Say(Lang.Installing.Gone(string.Join(", ", gone.Select(g => g.Name))), true);
    }

    /// <summary>The window was closed during a build, and now that build is over.</summary>
    async void Leave()
    {
        List<Job> done = [.. Work.Past.Where(j => j.Ended >= left)];
        if (done.Count > 0 && Library.Settings.Notify)
        {
            Job job = done[0];
            string name = job.Name;
            (string title, string text) = done.Count > 1 ? (Lang.News.Several(done.Count), string.Join(". ", done.Select(j => j.Problem != null ? Lang.News.DidntBuild(j.Name) : Lang.News.Installed(j.Name)))) : job.Problem != null ? (Lang.News.DidntBuild(name), Lang.News.OpenToSee) : job.Result == Outcome.Waiting ? (Lang.News.Ready(name), Lang.News.OnceOldClosed) : (Lang.News.Installed(name), Lang.News.FromSource);
            if (await Task.Run(() => Notice.Show(title, text, TimeSpan.FromSeconds(20)))) Return();
        }
        if (leaving && !Work.Busy) Close();
    }

    /// <summary>The window is closed, and its build stands still because of a drive. Nobody would know why it doesn't end.</summary>
    async void Tell()
    {
        told = true;
        IReadOnlyList<OpenDrive> drives = Library.Held;
        if (Library.Settings.Notify && await Task.Run(() => Notice.Show(Lang.Check.Standing(drives), Lang.Check.StandingAbout(drives.Count), TimeSpan.FromSeconds(20)))) Return();
    }

    /// <summary>Back from hiding, or to the front.</summary>
    public void Return()
    {
        leaving = false;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Redraw(null);
    }

    /// <summary>Asks whether there's a newer SourceBK, and offers it.</summary>
    public async void LookForItself()
    {
        if (!SelfUpdate.On || Still) return;
        try
        {
            if (await Task.Run(() => SelfUpdate.Look(default)) is not { } release) return;
            news.Children.Clear();
            news.IsVisible = true;
            news.Children.Add(Ui.Card(Ui.Sides(Ui.Text(Lang.Common.NewSourceBK(release.Version)), Ui.Button(Lang.Common.InstallIt, async () => { if (await Try(() => SelfUpdate.Install(release, Library.Home, true, _ => { }, default))) Close(); })), "Panel"));
        }
        catch (Problem ex) { InBackground.Log(ex.Message); }
    }

    /// <summary>What a start of SourceBK shows. The very first one asks where things should go.</summary>
    public void Begin()
    {
        if (Library.FromNewer()) { pages.Clear(); Open(new NewerPage()); return; }
        Library.Ran();
        if (!Full || Programs.Count > 0 || File.Exists(Library.Home.Settings)) { Home(); return; }
        pages.Clear();
        Open(new SetupPage());
    }

    /// <summary>The page to begin with: the library. In the light version it's adding a program, the one there is, or a short list.</summary>
    public void Home()
    {
        if (Full) { Go(Tab.Library); return; }
        pages.Clear();
        Open(Programs.Count switch { 0 => new AddPage(), 1 => new ProgramPage(Programs[0].Id), _ => new ListPage() });
    }

    /// <summary>One of the six pages. They're kept, so a search or a filter is still there when the user comes back.</summary>
    public void Go(Tab tab)
    {
        here = tab;
        if (!tabs.TryGetValue(tab, out Page? page)) tabs[tab] = page = tab switch
        {
            Tab.Library => new LibraryPage(), Tab.Projects => new ProjectsPage(), Tab.Updates => new UpdatesPage(), Tab.Building => new BuildingPage(), Tab.Plugins => new PluginsPage(), _ => new SettingsPage(),
        };
        if (page is LibraryPage library) library.Group = null;
        pages.Clear();
        Open(page);
    }

    /// <summary>The library, but only one of the user's own groups.</summary>
    public void Group(string name)
    {
        Go(Tab.Library);
        ((LibraryPage)tabs[Tab.Library]).Group = name;
        Redraw(null);
    }

    /// <summary>Looks for new versions, the way the page that's showing does it.</summary>
    public void Refresh()
    {
        if (pages.TryPeek(out Page? page)) page.Refresh();
    }

    /// <summary>A program's own page, with the first page behind it.</summary>
    public void Program(string id)
    {
        Home();
        if (pages.Peek() is not ProgramPage) Open(PageOf(id));
    }

    /// <summary>A program's page: all of its tabs, or in the light version just how it's doing.</summary>
    public Page PageOf(string id, Part part = Part.Overview) => Full ? new TabsPage(id, part) : new ProgramPage(id);

    /// <summary>The page about how something that isn't started gets to where it's used.</summary>
    public void Where(Entry entry)
    {
        if (pages.TryPeek(out Page? now) && now is TabsPage tabs && tabs.Id == entry.Id) { tabs.Go(Part.Launch); return; }
        Open(Full ? new TabsPage(entry.Id, Part.Launch) : entry.Kind switch { Kinds.Extension => new BrowserPart(entry.Id), Kinds.Font => new FontPart(entry.Id), Kinds.Opened => new OpenWithPart(entry.Id), Kinds.Web => new WebPart(entry.Id), _ => new PlacesPart(entry.Id) });
    }

    void Count()
    {
        bool shown = Full && !pages.Any(p => p.Alone);
        sidebar.IsVisible = shown;
        if (shown) sidebar.Show(here, Shelved().Count(SourceBK.Say.News), Work.Count, Library.Settings.Collections, (tabs.GetValueOrDefault(Tab.Library) as LibraryPage)?.Group);
        // Bigger when the library comes in. Never smaller, that's up to the user.
        if (Full && !wide) (Width, Height) = (Math.Max(Width, 1000), Math.Max(Height, 660));
        wide = Full;
        MinWidth = wide ? 760 : 520;
        MinHeight = wide ? 520 : 400;
    }

    public void Open(Page page)
    {
        page.Shell = this;
        pages.Push(page);
        Say(null);
        Redraw(page);
        page.Opened();
    }

    public void Back()
    {
        if (pages.Count < 2) { Home(); return; }
        pages.Pop();
        Say(null);
        Redraw(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !pages.TryPeek(out Page? page)) return;
        bool back = e.Key == Key.Escape || e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt, control = e.KeyModifiers == KeyModifiers.Control;
        if (back && pages.Count > 1) Back();
        else if (pages.Any(p => p.Alone)) return;
        else if (e.Key == Key.F5) page.Refresh();
        else if (e.Key == Key.Tab && page is TabsPage tabbed && e.KeyModifiers is KeyModifiers.Control or (KeyModifiers.Control | KeyModifiers.Shift)) tabbed.Step(control ? 1 : -1);
        else if (control && e.Key == Key.N) { if (page is not AddPage) Open(new AddPage()); }
        else if (control && Full && e.Key is >= Key.D1 and <= Key.D6) Go((Tab)(e.Key - Key.D1));
        else if (control && Full && e.Key == Key.F)
        {
            if (page is not LibraryPage) Go(Tab.Library);
            ((LibraryPage)tabs[Tab.Library]).Find();
        }
        else return;
        e.Handled = true;
    }

    /// <summary>Draws the page that's showing. A page that isn't on top anymore is left alone.</summary>
    public void Redraw(Page? asked)
    {
        if (!pages.TryPeek(out Page? page) || asked != null && asked != page) return;
        Vector offset = scroll?.Tag == page.Spot ? scroll.Offset : default;
        DockPanel all = new();
        if (pages.Count > 1)
        {
            Button back = Ui.Button(Lang.Common.Back, Back, "link");
            Border top = new() { Child = Ui.Row(16, back, Ui.Heading(page.Title)), BorderThickness = new(0, 0, 0, 1), [!Border.BackgroundProperty] = Look.Of("Panel"), [!Border.BorderBrushProperty] = Look.Of("Line"), [!Border.PaddingProperty] = Look.Of("Foot") };
            DockPanel.SetDock(top, Dock.Top);
            all.Children.Add(top);
        }
        if (page.Foot() is { } inside)
        {
            Border foot = new() { Child = inside, BorderThickness = new(0, 1, 0, 0), [!Border.BackgroundProperty] = Look.Of("Panel"), [!Border.BorderBrushProperty] = Look.Of("Line"), [!Border.PaddingProperty] = Look.Of("Foot") };
            DockPanel.SetDock(foot, Dock.Bottom);
            all.Children.Add(foot);
        }
        foreach (StackPanel said in new[] { news, notice }) (said.Parent as Panel)?.Children.Remove(said);
        ScrollViewer view = scroll = new() { Tag = page.Spot, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = new Border { Child = Ui.Column(16, news, notice, page.Body()), [!Border.PaddingProperty] = Look.Of("Page") } };
        all.Children.Add(view);
        room.Child = all;
        Count();
        if (offset != default) Dispatcher.UIThread.Post(() => view.Offset = offset, DispatcherPriority.Loaded);
    }

    /// <summary>Puts the cursor into a box on a page that was only just drawn.</summary>
    public void Focus(TextBox box, int caret)
    {
        if (!IsVisible) { first = box; return; } // The very first page is ready before the window is.
        UpdateLayout(); // Until then, the box isn't really in the window yet.
        box.Focus();
        box.CaretIndex = caret;
    }

    /// <summary>A message at the top of the page, until the next page or message.</summary>
    public void Say(string? text, bool good = false)
    {
        notice.Children.Clear();
        notice.IsVisible = text != null;
        if (text != null) notice.Children.Add(Ui.Card(Ui.Text(text, good ? "Text" : "Problem"), "Panel"));
    }

    /// <summary>Does something that may take a moment or go wrong, and says so if it does.</summary>
    public async Task<bool> Try(Action action)
    {
        try
        {
            await Task.Run(action);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Problem ex) { Say(ex.Message); return false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say(ex.Message); return false; }
    }

    /// <summary>Opens a folder, a file or a page with whatever Windows uses for it.</summary>
    public void Show(string what)
    {
        try { using System.Diagnostics.Process? _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(what) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception ex) { Say(ex.Message); }
    }
}
