using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace SourceBK;

static class Program
{
    static readonly EventWaitHandle? Again = OperatingSystem.IsWindows() ? new(false, EventResetMode.AutoReset, "SourceBK.Show") : null;

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--check")) return InBackground.Run();
            if (args is ["--open", var id, ..]) return InBackground.Open(id, args.ElementAtOrDefault(2)); // From a shortcut.
            if (args is ["--serve", var pages, var home]) return InBackground.Serve(pages, home);
            if (args.Contains("--goodbye")) return InBackground.Goodbye(args.Contains("--everything"));
            using Mutex only = new(true, "SourceBK.Window", out bool first);
            if (!first && OperatingSystem.IsWindows())
            {
                Again!.Set(); // It's open already, maybe hidden while it finishes a build. That one comes to the front.
                return 0;
            }
            return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
        }
        catch (Exception ex)
        {
            InBackground.Log($"SourceBK stopped: {ex}");
            return 1;
        }
    }

    /// <summary>Waits for a second start of SourceBK, for as long as this one runs.</summary>
    public static void ComeBack(Shell shell)
    {
        if (Again == null) return;
        new Thread(() => { while (Again.WaitOne()) Dispatcher.UIThread.Post(shell.Return); }) { IsBackground = true, Name = "Second start" }.Start();
    }
}

sealed class App : Application
{
    public override void Initialize()
    {
        Name = "SourceBK";
        Look.Install(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string? lost = null;
            Home home;
            try { home = new(); }
            catch (Elsewhere ex) { (home, lost) = (new(Place.Usual), ex.Folder); }
            Shell shell = new(new Library(home));
            desktop.MainWindow = shell;
            if (lost != null) shell.Open(new LostPage(lost)); else shell.Begin();
            Program.ComeBack(shell);
            shell.LookForItself();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
