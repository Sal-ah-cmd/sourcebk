using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>What SourceBK did on this PC, day by day, and what of that can be taken back. With "id", only what it did with one program.</summary>
sealed class HistoryPage(string? id = null) : Page
{
    const int Few = 30, Lines = 5;
    List<(Happened Done, List<Trace> Can)>? all;
    readonly HashSet<string> open = []; // Those that show all of their changes.
    int shown = Few;

    public override string Title => id == null ? Lang.History.Title : Lang.History.For(Library.Find(id, true)?.Recipe.Name ?? id);
    public override void Opened() => Read();
    public override void Changed() => Read();
    public override void Refresh() => Read();

    /// <summary>Looking up what's still there asks Windows, and that can take a moment.</summary>
    async void Read()
    {
        all = await Task.Run(() => Library.History.All().Where(h => id == null || h.Program == id).Take(500).Select(h => (h, h.Put.Count + h.Taken.Count == 0 ? [] : Library.Undoable(h))).ToList());
        Redraw();
    }

    static string Day(DateTimeOffset date) => DateOnly.FromDateTime(date.LocalDateTime) is var day && DateOnly.FromDateTime(DateTime.Now) is var now && day == now ? Lang.History.Today : day == now.AddDays(-1) ? Lang.History.Yesterday : day.ToString(day.Year == now.Year ? "MMMM d" : "MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public override Control Body()
    {
        Button clear = Ui.Button(Lang.History.Clear, () => { Library.History.Clear(); Read(); Shell.Say(Lang.History.Cleared, true); }, "link");
        List<Control?> parts = [Ui.Quiet(Lang.History.About)];
        if (all == null) return Ui.Column(16, Ui.Quiet(Lang.Common.Looking));
        if (all.Count == 0) parts.Add(Ui.Note(Ui.Text(Lang.History.None), Ui.Quiet(Lang.History.OnlyFrom)));
        foreach (IGrouping<string, (Happened Done, List<Trace> Can)> day in all.Take(shown).GroupBy(h => Day(h.Done.Date))) parts.Add(Ui.Column(8, Ui.Heading(day.Key), Ui.Rows(day.Select(h => Row(h.Done, h.Can)))));
        if (all.Count > shown) parts.Add(Ui.Flow(Ui.Button(Lang.History.More, () => { shown += Few; Redraw(); })));
        if (all.Count > 0 && id == null) parts.Add(Ui.Flow(clear));
        return Ui.Column(16, [.. parts]);
    }

    Control Row(Happened done, List<Trace> can)
    {
        string what = Lang.History.What(done), when = done.Date.ToLocalTime().ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        Entry? entry = done.Program.Length == 0 ? null : Library.Find(done.Program, true);
        Button? whole = Library.Returns(done) ? Named(Lang.History.GoBack, what, () => Return(done)) : Library.Resets(done) ? Named(Lang.History.PutBack, what, () => Reset(done))
            : done.What == Did.Removed && done.Source is { } source && entry == null ? Named(Lang.History.AddAgain, what, () => Shell.Open(new AddPage(source))) : can.Count > 1 ? Named(Lang.History.UndoAll, what, () => Undo(done, can)) : null;
        List<(Trace Trace, bool Put)> changes = [.. done.Put.Select(t => (t, true)), .. done.Taken.Select(t => (t, false))];
        bool every = open.Contains(done.Id) || changes.Count <= Lines + 1;
        List<Control> lines = [.. changes.Take(every ? changes.Count : Lines).Select(c => (Control)Ui.Sides(Ui.Text(Lang.History.Line(c.Trace, c.Put), size: "Small"), !can.Contains(c.Trace) ? null : Named(Lang.History.Undo, Lang.History.Line(c.Trace, c.Put), () => Undo(done, [c.Trace]), "link")))];
        if (!every) lines.Add(Link(Lang.History.ShowAll(changes.Count), () => { open.Add(done.Id); Redraw(); }));
        Control about = Ui.Column(2, Ui.Text(what, bold: true), Ui.Quiet(done.Alone ? $"{when} · {Lang.History.ByItself}" : when, "Small"));
        Control head = Ui.Sides(entry == null ? about : Ui.Beside(Images.For(entry, 32), about), whole);
        return lines.Count == 0 ? head : Ui.Column(8, head, new Border { Padding = new(entry == null ? 0 : 44, 0, 0, 0), Child = Ui.Column(4, [.. lines]) });
    }

    static Button Link(string text, Action click)
    {
        Button button = Ui.Button(text, click, "link");
        button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        return button;
    }

    /// <summary>There are many buttons that say the same. A screen reader should know which of them is which.</summary>
    static Button Named(string text, string of, Action click, string kind = "")
    {
        Button button = Ui.Button(text, click, kind);
        AutomationProperties.SetName(button, $"{text}, {of}");
        return button;
    }

    async void Undo(Happened done, List<Trace> traces)
    {
        if (await Shell.Try(() => Library.Undo(done, traces))) Shell.Say(Lang.History.Undone(traces.Count), true);
        Read();
    }

    async void Reset(Happened done)
    {
        int count = 0;
        if (Library.Find(done.Program) is { } entry && await Shell.Try(() => count = Library.RestoreSettings(entry, done.Saved!))) Shell.Say(Lang.Backups.Restored(count, Ui.When(done.Date)), true);
        Read();
    }

    /// <summary>The same as "Go back" on the program's own page.</summary>
    void Return(Happened done)
    {
        if (Library.Find(done.Program) is not { Previous: { } before } entry) return;
        string to = before.Version;
        if (!Library.Ours(entry, before)) to = Library.GoBack(ref entry); else entry = Library.Change(entry, c => c with { Version = Versions.Same(before.Version, c.Latest ?? "") ? null : before.Version });
        Shell.Work.Start(entry, to);
        Shell.Program(entry.Id);
    }
}
