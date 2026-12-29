using Avalonia.Controls;

namespace SourceBK;

/// <summary>What's being built, what comes next, and how the last ones went.</summary>
sealed class BuildingPage : Page
{
    PixelBar bar = new();
    TextBlock detail = new();
    Job? drawn;
    bool elsewhere;
    IReadOnlyList<OpenDrive> held = [];

    public override Control Body()
    {
        Work work = Shell.Work;
        drawn = work.Now;
        elsewhere = drawn == null && Library.Busy;
        List<Control?> parts = [Ui.Title(Lang.Pages.Building)];
        if (drawn is { } job)
        {
            bar = new();
            detail = Ui.Quiet("");
            held = Library.Held;
            Tick();
            parts.Add(Ui.Card(Ui.Column(12, Ui.Sides(Ui.Beside(Images.For(job.Entry, 48), Ui.Column(2, Ui.Heading(job.Name), detail)), Ui.Button(Lang.Program.Stop, () => job.Stop.Cancel())), bar)));
            parts.Add(Rows.Standing(Shell));
        }
        else parts.Add(elsewhere ? Ui.Note(Ui.Text(Lang.Program.BusyElsewhere)) : Ui.Note(Ui.Text(Lang.Builds.None), Ui.Quiet(Lang.Builds.NoneAbout)));
        if (work.Next.Count > 0)
            parts.AddRange(Ui.Heading(Lang.Builds.Next), Ui.Rows(work.Next.Select(next => Line(next, Lang.Builds.Waits, "Quiet", Ui.Button(Lang.Builds.TakeOut, () => work.Drop(next))))));
        if (work.Past.Count > 0)
            parts.AddRange(Ui.Heading(Lang.Builds.Done), Ui.Rows(work.Past.Select(Ended)));
        return Ui.Column(16, [.. parts]);
    }

    static Control Line(Job job, string about, string color, Button button) =>
        Ui.Sides(Ui.Beside(Images.For(job.Entry, 36), Ui.Column(2, Ui.Text(job.Name, bold: true), Ui.Text(about, color, "Small"))), button);

    Control Ended(Job job)
    {
        string id = job.Entry.Id;
        if (job.Problem is { } problem) return Line(job, problem, "Problem", Ui.Button(Lang.Shelf.Fix, () => Shell.Open(Shell.PageOf(id))));
        string about = job.Result == Outcome.Waiting ? Lang.Program.OnceClosed(job.Entry.Recipe.Name) : Lang.Builds.Installed(Ui.When(job.Ended), Ui.Long(job.Ended - job.Began));
        return Line(job, about, "Quiet", Ui.Button(Lang.Programs.Open, async () => await Shell.Try(() => { if (Library.Find(id) is { } entry) Library.Open(entry); })));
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
    }
}
