using Avalonia;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>What a new version brings, before it goes in. It's a stranger's text, so there's nothing in it to press.</summary>
sealed class NewsPage(string id) : Page
{
    WhatsNew? news;
    string? problem;
    bool asked;

    public override async void Opened()
    {
        if (asked || Library.Find(id, true) is not { } entry) return;
        asked = true;
        try { news = await Task.Run(() => Library.News(entry)) ?? new([], [], false); }
        catch (Problem ex) { problem = ex.Message; }
        Redraw();
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        string? found = Library.Newer(entry);
        Button? go = found == null || entry.Question != null || Versions.IsCode(found) ? null : Ui.Button(Lang.Notes.Update(Versions.Pretty(found)), () => { Done(); Shell.Work.Start(entry); }, "main");
        if (go != null) go.IsEnabled = !Shell.Work.Busy;
        Control Said(NoteLine line) => line.Kind switch
        {
            NoteKind.Heading => new Border { Padding = new(0, 6, 0, 0), Child = Ui.Text(line.Text, bold: true) },
            NoteKind.Item => new Border { Padding = new(4 + 16 * line.Level, 0, 0, 0), Child = Ui.Beside(Ui.Quiet("\u2022"), Ui.Text(line.Text)) },
            NoteKind.Code => Ui.Quiet(line.Text, "Small"),
            _ => Ui.Text(line.Text),
        };
        Control Card(string title, IEnumerable<Control> lines) => Ui.Column(8, Ui.Heading(title), Ui.Card(Ui.Column(6, [.. lines])));
        List<Control> all = [];
        if (news != null)
        {
            all.AddRange(news.Releases.Select(r => Card(Lang.Notes.Head(Ui.Called(r.Release), r.Date is { } date ? Ui.When(date) : null), r.Lines.Select(Said))));
            if (news.Changes.Count > 0) all.Add(Card(Lang.Notes.Changes, [.. news.Changes.Select(c => Said(new(NoteKind.Item, c))), .. news.More ? [Ui.Quiet(Lang.Notes.More)] : Array.Empty<Control>()]));
            all.Insert(0, all.Count == 0 ? Ui.Note(Ui.Text(Lang.Notes.Nothing)) : Ui.Quiet(Lang.Notes.Theirs));
        }
        return Ui.Column(16, Ui.Beside(Images.For(entry, 40), Ui.Title(Lang.Notes.Title(name))),
            Ui.Flow(go, Say.News(entry) is { } page ? Ui.Button(Lang.Notes.Page, () => Shell.Show(page), "link") : null),
            problem != null ? Ui.Note(Ui.Text(problem)) : news == null ? Ui.Quiet(Lang.Notes.Asking) : Ui.Column(16, [.. all]));
    }
}
