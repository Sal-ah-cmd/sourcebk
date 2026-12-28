using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>All programs, once there's more than one.</summary>
sealed class ListPage : Page
{
    public override Control Body()
    {
        List<Control> rows = [];
        foreach (Entry entry in Library.Programs())
        {
            Job? job = Shell.Work.For(entry);
            string have = entry.Installed is { } built ? Ui.Called(built.Version) : Lang.Programs.NotBuilt;
            (string text, string color) = job is { Running: true } ? (Lang.Programs.Building(Ui.Called(job.Release, false)), "Quiet") : job?.Problem != null ? (Lang.Programs.DidntBuild(Ui.Called(job.Release)), "Problem")
                : entry.Question != null ? (Lang.Programs.NeedsYou(Ui.Called(entry.Question.Release)), "Problem")
                : entry.Waiting != null ? (Lang.Programs.GoesIn(Ui.Called(entry.Waiting.Version)), "Quiet") : entry.Choices.Version != null ? (Lang.Programs.Stays(have), "Quiet")
                : entry.Installed != null && entry.Choices.Latest is { } latest && Versions.Newer(entry.Installed.Version, latest) ? (Versions.IsCode(latest) ? Lang.Programs.Newer(have) : Lang.Programs.IsOut(have, Versions.Pretty(latest)), "Quiet")
                : (entry.Installed == null ? have : Lang.Programs.UpToDate(have), "Quiet");
            Button open = Ui.Button(Lang.Programs.Open, async () => await Shell.Try(() => Library.Open(entry)));
            open.IsVisible = entry.Installed != null;
            Button row = new() { Content = Ui.Sides(Ui.Beside(new Tile(entry.Recipe, 40), Ui.Column(2, Ui.Text(entry.Recipe.Name, bold: true), Ui.Text(text, color, "Small"))), open), Classes = { "row" } };
            AutomationProperties.SetName(row, entry.Recipe.Name);
            row.Click += (_, _) => Shell.Open(new ProgramPage(entry.Id));
            rows.Add(row);
        }
        return Ui.Column(16, Ui.Ends(Ui.Title(Lang.Programs.Title), Ui.Row(8, Ui.Button(Lang.Common.Settings, () => Shell.Open(new SettingsPage())), Ui.Button(Lang.Add.Title, () => Shell.Open(new AddPage()), "main"))), Ui.Rows(rows));
    }
}
