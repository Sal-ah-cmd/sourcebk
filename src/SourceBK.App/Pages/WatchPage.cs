using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>Projects that the user wants to hear about without having them.</summary>
sealed class WatchPage : Page
{
    readonly TextBox box = new() { PlaceholderText = "https://github.com/...", MinWidth = 260 };
    List<string> trouble = [];
    bool going;

    public override string Title => Lang.Watching.Title;
    public override void Opened() => Shell.Focus(box, 0);
    public override void Changed() { } // Someone may be typing.
    public override void Refresh() => Look();

    async void Look()
    {
        if (going) return;
        going = true;
        List<string> missed = [];
        Redraw();
        await Shell.Try(() => Library.Listen(_ => { }, default, missed));
        (going, trouble) = (false, missed);
        Redraw();
    }

    async void Watch()
    {
        string link = box.Text ?? "";
        if (going || link.Trim().Length == 0) return;
        going = true;
        Redraw();
        Watched? one = null;
        bool good = await Shell.Try(() => one = Library.Hear(link));
        going = false;
        if (good)
        {
            box.Text = "";
            InBackground.Sync(Library);
            Shell.Say(Lang.Watching.Watches(one!.Name), true);
        }
        Redraw();
    }

    public override Control Body()
    {
        List<Watched> all = Library.Watching;
        (box.Parent as Panel)?.Children.Remove(box);
        AutomationProperties.SetName(box, Lang.Watching.Box);
        Button add = Ui.Button(Lang.Watching.Watch, Watch, "main"), check = Ui.Button(Lang.Updates.CheckNow, Look);
        (add.IsEnabled, check.IsEnabled, add.IsDefault) = (!going, !going && all.Count > 0, true);
        return Ui.Column(16, Ui.Quiet(Lang.Watching.About), Ui.Sides(box, Ui.Row(8, add, check)), going ? Ui.Quiet(Lang.Watching.Looking) : null,
            trouble.Count == 0 ? null : Ui.Note([Ui.Heading(Lang.Updates.Missed), .. trouble.Select(t => Ui.Text(t))]),
            all.Count == 0 ? Ui.Note(Ui.Text(Lang.Watching.None), Ui.Quiet(Lang.Watching.Empty)) : Ui.Rows(all.Select(w => Row(Shell, w, Redraw))));
    }

    /// <summary>One project, with what can be done about it. Also on the page with all updates, if there's something new.</summary>
    public static Control Row(Shell shell, Watched one, Action redraw)
    {
        Recipe recipe = RecipeBook.Known.For(one.Source) ?? new() { Name = one.Name, Source = one.Source };
        Button Named(string text, Action click, string kind = "") { Button button = Ui.Button(text, click, kind); AutomationProperties.SetName(button, $"{text}, {one.Name}"); return button; }
        string about = one.Gone ? Lang.Watching.Gone : one.Latest is { } latest && Versions.IsRelease(latest) ? Lang.Watching.Out(Versions.Pretty(latest), one.Out is { } date ? Ui.When(date) : null) : Lang.Watching.NoReleases;
        return Ui.Ends(Ui.Beside(new Tile(recipe, 40), Ui.Column(2, Ui.Text(one.News ? $"{one.Name}, {Lang.Watching.New.ToLowerInvariant()}" : one.Name, bold: true), Ui.Text(about, one.Gone ? "Problem" : "Quiet", "Small"))), Ui.Row(8,
            one.Gone || !Makers.Asks(one.Source) || one.Latest == null || !Versions.IsRelease(one.Latest) ? null : Named(Lang.Program.WhatsNew, () => shell.Open(new NewsPage(one))),
            !one.News ? null : Named(Lang.Watching.Seen, () => { shell.Library.Heard(one.Source); redraw(); }),
            one.Gone ? null : Named(Lang.Watching.AddIt, () => shell.Open(new AddPage(one.Source)), one.News ? "main" : ""),
            Named(Lang.Watching.Stop, () => { shell.Library.Unhear(one.Source); InBackground.Sync(shell.Library); shell.Say(Lang.Watching.Stopped(one.Name), true); redraw(); }, "link")));
    }
}
