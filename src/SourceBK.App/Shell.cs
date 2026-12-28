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

    /// <summary>A build started or ended.</summary>
    public virtual void Changed() => Redraw();

    protected void Redraw() => Shell.Redraw(this);
}

/// <summary>The window: a stack of pages, with a way back.</summary>
sealed class Shell : Window
{
    readonly Stack<Page> pages = [];
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly StackPanel notice = new();
    bool leaving;

    public Library Library { get; }
    public Work Work { get; }
    public bool Dark { get; private set; }

    /// <summary>For pictures of the window: no clock, no internet.</summary>
    public static bool Still { get; set; }

    public Shell(Library library)
    {
        Library = library;
        Work = new(library);
        Title = "SourceBK";
        Width = 760;
        Height = 480;
        MinWidth = 520;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using (Stream icon = typeof(Shell).Assembly.GetManifestResourceStream("app.ico")!) Icon = new(icon);
        Work.Changed += () =>
        {
            if (pages.TryPeek(out Page? page)) page.Changed();
            if (leaving && !Work.Busy) Leave();
        };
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
        DragDrop.AddDropHandler(this, (_, e) => { if (Dropped(e.DataTransfer) is { } from) Open(new AddPage(from)); });
        Closing += (_, e) =>
        {
            if (!Work.Busy || Still) return;
            // Closing hides the window and lets the build finish. Pressing Stop is the way to end it.
            e.Cancel = leaving = true;
            Hide();
        };
    }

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
            Say($"Something unexpected went wrong: {args.Exception.Message}");
        };
        if (!Still) timer.Start();
    }

    public void Paint() => Look.Apply(Application.Current!, Look.Named(Library.Settings.Theme, Library.Home, Dark));

    public void Beat()
    {
        if (pages.TryPeek(out Page? page)) page.Tick();
    }

    /// <summary>The window was closed during a build, and now that build is over.</summary>
    async void Leave()
    {
        if (Work.Now is { } job && Library.Settings.Notify)
        {
            string name = Ui.Named(job.Entry, job.Release);
            (string title, string text) = job.Problem != null ? ($"{name} didn't build", "Open SourceBK to see why.") : job.Result == Outcome.Waiting ? ($"{name} is ready", "It goes in once you close the old one.") : ($"{name} is installed", "Built from its source on this PC.");
            if (await Task.Run(() => Notice.Show(title, text, TimeSpan.FromSeconds(20)))) Return();
        }
        if (leaving && !Work.Busy) Close();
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
            notice.Children.Clear();
            notice.IsVisible = true;
            notice.Children.Add(Ui.Card(Ui.Sides(Ui.Text($"SourceBK {release.Version} is out."), Ui.Button("Install it", async () => { if (await Try(() => SelfUpdate.Install(release, Library.Home, true, _ => { }, default))) Close(); })), "Panel"));
        }
        catch (Problem ex) { InBackground.Log(ex.Message); }
    }

    /// <summary>The page to begin with: adding a program, the one program there is, or the list of them.</summary>
    public void Home()
    {
        pages.Clear();
        List<Entry> programs = Library.Programs();
        Open(programs.Count switch { 0 => new AddPage(), 1 => new ProgramPage(programs[0].Id), _ => new ListPage() });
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
        if (e.Handled || pages.Count < 2 || e.Key != Key.Escape && !(e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt)) return;
        e.Handled = true;
        Back();
    }

    /// <summary>Draws the page that's showing. A page that isn't on top anymore is left alone.</summary>
    public void Redraw(Page? asked)
    {
        if (!pages.TryPeek(out Page? page) || asked != null && asked != page) return;
        ScrollViewer? before = (Content as Panel)?.Children.OfType<ScrollViewer>().FirstOrDefault();
        Vector offset = before?.Tag == page ? before!.Offset : default;
        DockPanel all = new();
        if (pages.Count > 1)
        {
            Button back = Ui.Button("‹  Back", Back, "link");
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
        (notice.Parent as Panel)?.Children.Remove(notice);
        ScrollViewer scroll = new() { Tag = page, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = new Border { Child = Ui.Column(16, notice, page.Body()), [!Border.PaddingProperty] = Look.Of("Page") } };
        all.Children.Add(scroll);
        Content = all;
        if (offset != default) Dispatcher.UIThread.Post(() => scroll.Offset = offset, DispatcherPriority.Loaded);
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
