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
            string have = entry.Installed is { } built ? Ui.Called(built.Version) : "Not built yet";
            (string text, string color) = job is { Running: true } ? ($"Building {Ui.Called(job.Release, false)}", "Quiet") : job?.Problem != null ? ($"{Ui.Called(job.Release)} didn't build", "Problem")
                : entry.Waiting != null ? ($"{Ui.Called(entry.Waiting.Version)} goes in when you close it", "Quiet") : entry.Choices.Version != null ? ($"{have}, stays on this version", "Quiet")
                : entry.Installed != null && entry.Choices.Latest is { } latest && Versions.Newer(entry.Installed.Version, latest) ? (Versions.IsCode(latest) ? $"{have}, there's newer" : $"{have}, {Versions.Pretty(latest)} is out", "Quiet")
                : (entry.Installed == null ? have : $"{have}, up to date", "Quiet");
            Button open = Ui.Button("Open", async () => await Shell.Try(() => Library.Open(entry)));
            open.IsVisible = entry.Installed != null;
            Button row = new() { Content = Ui.Sides(Ui.Beside(new Tile(entry.Recipe, 40), Ui.Column(2, Ui.Text(entry.Recipe.Name, bold: true), Ui.Text(text, color, "Small"))), open), Classes = { "row" } };
            AutomationProperties.SetName(row, entry.Recipe.Name);
            row.Click += (_, _) => Shell.Open(new ProgramPage(entry.Id));
            rows.Add(row);
        }
        return Ui.Column(16, Ui.Ends(Ui.Title("Your programs"), Ui.Row(8, Ui.Button("Settings", () => Shell.Open(new SettingsPage())), Ui.Button("Add a program", () => Shell.Open(new AddPage()), "main"))), Ui.Rows(rows));
    }
}
