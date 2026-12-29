using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace SourceBK;

/// <summary>What takes up space, how much of it SourceBK may use, and the tools that builds share.</summary>
sealed class StoragePage : Page
{
    Usage? usage;
    long over;
    bool busy;

    public override string Title => Lang.Storage.Title;
    public override void Opened() => Measure();
    public override void Changed() => Measure();
    public override void Refresh() => Measure();

    async void Measure()
    {
        usage = await Task.Run(() => Storage.Measure(Library));
        Redraw();
    }

    /// <summary>Does something about the space, and measures again. Nothing else can be pressed meanwhile.</summary>
    async void Do(Action what)
    {
        busy = true;
        Redraw();
        await Shell.Try(what);
        busy = false;
        Measure();
    }

    Button Press(string name, string about, Action what, bool on = true, string kind = "")
    {
        Button button = Ui.Button(name, () => Do(what), kind);
        AutomationProperties.SetName(button, about);
        button.IsEnabled = on && !busy && !Shell.Work.Busy;
        return button;
    }

    public override Control Body()
    {
        if (usage is not { } now) return Ui.Quiet(Lang.Storage.Measuring);
        int limit = Library.Settings.SpaceLimit;
        string drive = Storage.Drive(Library.Home), left = Lang.Storage.Left(Ui.Size(Storage.Room(Library.Home.Root)), drive);
        List<ProgramShare> idle = Storage.Idle(now, DateTimeOffset.UtcNow);
        List<ToolShare> spare = [.. now.Tools.Where(t => t.UsedBy.Count == 0)];
        long back = idle.Sum(p => p.Build) + spare.Sum(t => t.Bytes);
        void Clean()
        {
            if (idle.Count > 0) Library.ClearBuilds(idle.Select(p => p.Entry));
            if (spare.Count > 0) Library.RemoveTools(spare.Select(t => t.Folder));
        }
        (string, int)[] limits = [(Lang.Storage.NoLimit, 0), .. new[] { 10, 20, 30, 50, 100, 200 }.Append(limit).Where(l => l > 0).Distinct().Order().Select(l => (Lang.Storage.Limit(l), l))];
        return Ui.Column(16,
            Ui.Column(8, Ui.Text($"{Lang.Storage.Used(Ui.Size(now.All), limit)}. {left}."), Bar(now, limit), Legend(now)),
            Rows.Low(Shell, now),
            back == 0 ? null : Ui.Note(Ui.Ends(Ui.Column(4, Ui.Heading(Lang.Storage.FreeUp(Ui.Size(back))), Ui.Quiet(Lang.Storage.Idle(idle.Count, spare.Count), "Small")), Press(Lang.Storage.Clean, Lang.Storage.Clean, Clean, kind: "main"))),
            Ui.Rows([Ui.Setting(Lang.Storage.LimitName, Lang.Storage.LimitAbout, Ui.Dropdown(limits, limit, gigabytes => Do(() => over = Library.Limit(gigabytes))))]),
            limit > 0 && over > 0 ? Ui.Note(Ui.Text(Lang.Storage.Over(Ui.Size(over)))) : null,
            now.Programs.Count == 0 ? null : Ui.Ends(Ui.Heading(Lang.Storage.Programs), Press(Lang.Storage.ClearAll, Lang.Storage.ClearAll, () => Library.ClearBuilds(now.Programs.Select(p => p.Entry)), now.OfBuilds > 0)),
            now.Programs.Count == 0 ? null : Ui.Rows(now.Programs.OrderByDescending(p => p.Program + p.Source + p.Build).Select(Program)),
            Ui.Column(2, Ui.Heading(Lang.Storage.Tools), Ui.Quiet(Lang.Storage.ToolsAbout, "Small")), Ui.Rows(Tools(now)),
            now.Kept.Count == 0 ? null : Ui.Column(2, Ui.Heading(Lang.Storage.Removed), Ui.Quiet(Lang.Storage.RemovedAbout, "Small")),
            now.Kept.Count == 0 ? null : Ui.Rows(now.Kept.Select(Left)));
    }

    Control Program(ProgramShare p)
    {
        string name = p.Entry.Recipe.Name;
        return Ui.Sides(Ui.Beside(Images.For(p.Entry, 36), Ui.Column(2, Ui.Text(name, bold: true), Ui.Quiet(Lang.Storage.Share(Ui.Size(p.Program), p.Source > 0 ? Ui.Size(p.Source) : null, p.Build > 0 ? Ui.Size(p.Build) : null), "Small"))),
            Press(Lang.Preferences.ClearFiles, $"{Lang.Preferences.ClearFiles}, {name}", () => Library.ClearBuilds([p.Entry]), p.Build > 0));
    }

    IEnumerable<Control> Tools(Usage now)
    {
        bool any = false;
        if (Shell.Programs.Any(p => p.Recipe.For(Library.System)?.Tools.ContainsKey("msvc") == true) && VisualStudio.Find() != null)
        {
            any = true;
            Button windows = Ui.Button(Lang.Storage.Windows, () => Shell.Show("ms-settings:appsfeatures"));
            yield return Ui.Setting(Toolbox.Catalog["msvc"].Name, Lang.Storage.Installed, windows);
        }
        foreach (ToolShare t in now.Tools.OrderByDescending(t => t.Bytes))
        {
            any = true;
            string name = $"{t.Name} {t.Version}".TrimEnd();
            yield return Ui.Sides(Ui.Column(2, Ui.Text(name), Ui.Quiet(t.UsedBy.Count == 0 ? Lang.Storage.Unused : Lang.Storage.UsedBy(t.UsedBy), "Small")),
                Ui.Row(12, Ui.Quiet(Ui.Size(t.Bytes), "Small"), Press(Lang.Storage.Remove, $"{Lang.Storage.Remove}, {name}", () => Library.RemoveTools([t.Folder]))));
        }
        if (!any) yield return Ui.Quiet(Lang.Storage.NoTools);
    }

    Control Left(Remains r) => Ui.Sides(Ui.Column(2, Ui.Text(r.Name), Ui.Quiet(Ui.Size(r.Bytes), "Small")),
        Ui.Row(8, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(r.Folder)), Press(Lang.Storage.Recycle, $"{Lang.Storage.Recycle}, {r.Name}", () => Library.Forget(r))));

    // ---- The bar ----

    static (string Name, long Bytes, string Color)[] Shares(Usage now) =>
        [(Lang.Storage.Programs, now.OfPrograms, "SharePrograms"), (Lang.Storage.Source, now.OfSource, "ShareSource"), (Lang.Storage.Builds, now.OfBuilds, "Main"), (Lang.Storage.Tools, now.OfTools, "ShareTools")];

    /// <summary>One bar for all of it. With a limit, its whole width is the limit, and what's free of that stays gray.</summary>
    static Control Bar(Usage now, int limit)
    {
        long whole = Math.Max(Math.Max(now.All, (long)limit << 30), 1);
        Grid bar = new() { Height = 22, ColumnSpacing = 2 };
        void Part(long bytes, string color)
        {
            if (bytes * 400 < whole) return; // Too thin to see. The words below still name it.
            bar.ColumnDefinitions.Add(new(bytes, GridUnitType.Star));
            Border part = new() { [!Border.BackgroundProperty] = Look.Of(color) };
            Grid.SetColumn(part, bar.ColumnDefinitions.Count - 1);
            bar.Children.Add(part);
        }
        foreach ((_, long bytes, string color) in Shares(now)) Part(bytes, color);
        Part(whole - now.All, "Line");
        AutomationProperties.SetName(bar, string.Join(", ", Shares(now).Select(s => $"{s.Name} {Ui.Size(s.Bytes)}")));
        return bar;
    }

    static WrapPanel Legend(Usage now)
    {
        WrapPanel all = Ui.Flow([.. Shares(now).Select(s => Ui.Row(8, new Border { Width = 12, Height = 12, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, [!Border.BackgroundProperty] = Look.Of(s.Color) }, Ui.Quiet($"{s.Name} {Ui.Size(s.Bytes)}", "Small")))]);
        all.ItemSpacing = 20;
        return all;
    }
}
