using Avalonia;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>What a new version brings, before it goes in. It's a stranger's text, so there's nothing in it to press.</summary>
sealed class NewsPage(string id) : Page
{
    readonly Watched? only; // A project that's only watched, and not in the library.
    public NewsPage(Watched one) : this("") => only = one;
    WhatsNew? news;
    string? problem;
    bool asked;

    public override async void Opened()
    {
        Entry? entry = only == null ? Library.Find(id, true) : null;
        if (asked || only == null && entry == null) return;
        asked = true;
        try { news = await Task.Run(() => only != null ? Library.News(only) : Library.News(entry!)) ?? new([], [], false); }
        catch (Problem ex) { problem = ex.Message; }
        Redraw();
    }

    public override Control Body()
    {
        Entry? entry = only == null ? Library.Find(id, true) : null;
        if (only == null && entry == null) return Ui.Text(Lang.Common.NotHere);
        string name = only?.Name ?? entry!.Recipe.Name;
        string? found = entry == null ? null : Library.Newer(entry), page = only != null ? Address.News(only.Source, false) : Say.News(entry!);
        Button? go = entry == null || found == null || entry.Question != null || Versions.IsCode(found) ? null : Ui.Button(Lang.Notes.Update(Versions.Pretty(found)), () => { Done(); Shell.Work.Start(entry); }, "main");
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
        return Ui.Column(16, Ui.Beside(entry == null ? new Tile(RecipeBook.Known.For(only!.Source) ?? new() { Name = name }, 40) : Images.For(entry, 40), Ui.Title(Lang.Notes.Title(name))),
            Ui.Flow(go, only == null ? null : Ui.Button(Lang.Watching.AddIt, () => Shell.Open(new AddPage(only.Source)), "main"), page == null ? null : Ui.Button(Lang.Notes.Page, () => Shell.Show(page), "link")),
            problem != null ? Ui.Note(Ui.Text(problem)) : news == null ? Ui.Quiet(Lang.Notes.Asking) : Ui.Column(16, [.. all]));
    }
}
