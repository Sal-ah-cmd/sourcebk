using Avalonia.Controls;

namespace SourceBK;

/// <summary>What's being built, what comes next, and how the last ones went.</summary>
sealed class BuildingPage : Page
{
    PixelBar bar = new();
    TextBlock detail = new(), left = new();
    StackPanel parts = new();
    Job? drawn;
    bool elsewhere;
    string waits = "";
    IReadOnlyList<OpenDrive> held = [];

    public override Control Body()
    {
        Work work = Shell.Work;
        drawn = work.Now;
        elsewhere = drawn == null && Library.Busy;
        waits = work.Next is [var first, ..] ? Waits(first) : "";
        List<Control?> all = [Ui.Title(Lang.Pages.Building)];
        if (drawn is { } job)
        {
            bar = new();
            (detail, left, parts) = (Ui.Quiet(""), Ui.Quiet("", "Small"), Ui.Column(4));
            held = Library.Held;
            Tick();
            all.Add(Ui.Card(Ui.Column(12, Ui.Sides(Ui.Beside(Images.For(job.Entry, 48), Ui.Column(2, Ui.Heading(job.Name), detail)), Ui.Button(Lang.Program.Stop, () => job.Stop.Cancel())), bar, left, parts)));
            all.Add(Rows.Standing(Shell));
        }
        else all.Add(elsewhere ? Ui.Note(Ui.Text(Lang.Program.BusyElsewhere)) : Ui.Note(Ui.Text(Lang.Builds.None), Ui.Quiet(Lang.Builds.NoneAbout)));
        if (work.Next.Count > 0)
        {
            bool held = work.Next.Any(j => j.Held);
            all.AddRange(Ui.Column(2, Ui.Heading(Lang.Builds.Next), Say.All(Library, work.Next) is { } sum ? Ui.Quiet(sum) : null), held ? Ui.Note(Ui.Text(Lang.Builds.HeldAbout)) : null, Ui.Rows(work.Next.Select(next => Ui.Ends(Name(next, Waits(next) + Say.Takes(Library, next.Entry), "Quiet"),
                Ui.Row(8, next.Held ? Ui.Button(Lang.Builds.Anyway, () => work.Anyway(next), "main") : null, Ui.Button(Lang.Builds.TakeOut, () => work.Drop(next)))))));
        }
        if (work.Past.Count > 0)
            all.AddRange(Ui.Heading(Lang.Builds.Done), Ui.Rows(work.Past.Select(Ended)));
        return Ui.Column(16, [.. all]);
    }

    static string Waits(Job job) => job.Held ? Lang.Builds.Held : job.Ready ? Lang.Builds.Here : job.Coming is { } now ? Lang.Builds.Coming(now.Percent) : Lang.Builds.Waits;

    static Control Line(Job job, string about, string color, Button button) => Ui.Sides(Name(job, about, color), button);
    static Grid Name(Job job, string about, string color) => Ui.Beside(Images.For(job.Entry, 36), Ui.Column(2, Ui.Text(job.Name, bold: true), Ui.Text(about, color, "Small")));

    Control Ended(Job job)
    {
        string id = job.Entry.Id;
        if (job.Problem is { } problem) return Line(job, problem, "Problem", Ui.Button(Lang.Shelf.Fix, () => Shell.Open(Shell.PageOf(id))));
        string about = job.Result == Outcome.Waiting ? Extensions.Waits(job.Entry) : Lang.Builds.Installed(Ui.When(job.Ended), Ui.Long(job.Ended - job.Began));
        return Line(job, about, "Quiet", Ui.Button(Lang.Kind.OpenFor(Library.Find(id, true)?.Kind ?? Kinds.App), () => { if (Library.Find(id, true) is { } entry) Rows.Open(Shell, entry); }));
    }

    /// <summary>What the build has done so far, with how long each part took. Only what's different is touched.</summary>
    void Show(List<(string Name, TimeSpan Took, bool Now)> done)
    {
        parts.IsVisible = done.Count > 0;
        if (parts.Children.Count > done.Count) parts.Children.Clear();
        for (int i = 0; i < done.Count; i++)
        {
            string took = Ui.Long(done[i].Took), color = done[i].Now ? "Text" : "Quiet";
            if (i < parts.Children.Count && parts.Children[i] is Grid { Children: [TextBlock name, TextBlock time] } && name.Text == done[i].Name && (string?)name.Tag == color)
            {
                if (time.Text != took) time.Text = took;
                continue;
            }
            TextBlock said = Ui.Text(done[i].Name, color, "Small");
            said.Tag = color;
            Grid row = Ui.Sides(said, Ui.Text(took, color, "Small"));
            if (i < parts.Children.Count) parts.Children[i] = row; else parts.Children.Add(row);
        }
    }

    public override void Tick()
    {
        if (drawn == null)
        {
            if (elsewhere != (Shell.Work.Now == null && Library.Busy)) Redraw();
            return;
        }
        if (!held.SequenceEqual(Library.Held)) { Redraw(); return; }
        Progress now = drawn.Latest;
        bar.Percent = now.Percent;
        string text = Say.Doing(now);
        if (detail.Text != text) detail.Text = text;
        Pace? pace = Library.Pace;
        string rest = pace?.Left is { } time ? Lang.Builds.Left(time) : "";
        if (left.Text != rest) left.Text = rest;
        left.IsVisible = rest.Length > 0;
        Show(pace?.Parts ?? []);
        if (Shell.Work.Next is [var next, ..] && Waits(next) is var said && said != waits) { waits = said; Redraw(); }
    }
}
