using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>The light version's short list, once there's more than one program.</summary>
sealed class ListPage : Page
{
    public override Control Body()
    {
        List<Control> rows = [];
        foreach (Shelved one in Shell.Shelved())
        {
            Entry entry = one.Entry;
            (string text, string color) = Say.State(one, Shell.Work.For(entry.Id));
            Button open = Ui.Button(Lang.Programs.Open, async () => await Shell.Try(() => Library.Open(entry)));
            open.IsVisible = entry.Installed != null;
            Button row = new() { Content = Ui.Sides(Ui.Beside(new Tile(entry.Recipe, 40), Ui.Column(2, Ui.Text(entry.Recipe.Name, bold: true), Ui.Text(text, color, "Small"))), open), Classes = { "row" } };
            AutomationProperties.SetName(row, entry.Recipe.Name);
            row.Click += (_, e) => { if (e.Source == row) Shell.Open(new ProgramPage(entry.Id)); };
            rows.Add(row);
        }
        return Ui.Column(16, Ui.Ends(Ui.Title(Lang.Programs.Title), Ui.Row(8, Ui.Button(Lang.Common.Settings, () => Shell.Open(new SettingsPage())), Ui.Button(Lang.Add.Title, () => Shell.Open(new AddPage()), "main"))), Ui.Rows(rows));
    }
}
