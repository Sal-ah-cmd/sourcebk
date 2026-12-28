using Avalonia.Controls;

namespace SourceBK;

/// <summary>Projects come later. Until then this says what they'll do, and what does something like it today.</summary>
sealed class ProjectsPage : Page
{
    public override Control Body() => Ui.Column(16, Ui.Title(Lang.Pages.Projects),
        Ui.Note(Ui.Heading(Lang.Projects.Later), Ui.Text(Lang.Projects.About), Ui.Text(Lang.Projects.Today)));
}
