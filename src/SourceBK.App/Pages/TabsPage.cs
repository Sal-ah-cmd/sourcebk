using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

enum Part { Overview, Versions, Build, Customize, Launch, Files, Log }

/// <summary>Everything about one program: its name and what to do with it on top, and seven tabs below.</summary>
sealed class TabsPage(string id, Part start = Part.Overview, bool remove = false) : Page
{
    readonly Dictionary<Part, Page> parts = [];
    Part here = start;

    public string Id => id;

    Page Now
    {
        get
        {
            if (parts.TryGetValue(here, out Page? page)) return page;
            parts[here] = page = here switch
            {
                Part.Overview => new ProgramPage(id), Part.Versions => new VersionsPage(id), Part.Build => new BuildPart(id), Part.Customize => new CustomizePart(id),
                Part.Launch => new LaunchPart(id), Part.Files => new FilesPart(id, remove), _ => new LogPart(id),
            };
            (page.Shell, page.Host) = (Shell, this);
            return page;
        }
    }

    public override object Place => Now;
    public override void Opened() => Now.Opened();
    public override void Tick() => Now.Tick();
    public override void Changed() => Now.Changed();
    public override bool Drop(string file) => Now.Drop(file);

    public override void Refresh()
    {
        if (here != Part.Overview) Go(Part.Overview);
        Now.Refresh();
    }

    public void Go(Part part)
    {
        here = part;
        Shell.Say(null);
        Redraw();
        Now.Opened();
    }

    /// <summary>One tab on, or one back.</summary>
    public void Step(int by) => Go((Part)(((int)here + by + 7) % 7));

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        Shelved one = Shell.Shelved().Find(s => s.Entry.Id == id) ?? new(entry, Shelf.Of(entry));
        Button? open = null;
        if (entry.Installed is { } built)
        {
            open = Ui.Button(Lang.Programs.Open, () => { Rows.Open(Shell, entry); }, "main");
            AutomationProperties.SetName(open, Lang.Common.Open(name));
        }
        StackPanel names = Ui.Column(2, Ui.Title(name), entry.Installed is { } there ? Ui.Quiet(Lang.Tabs.Sub(Ui.Called(there.Version), Lang.Tabs.System(there.System), Ui.When(there.Date))) : entry.Recipe.Summary.Length > 0 ? Ui.Quiet(entry.Recipe.Summary) : null);
        WrapPanel strip = new();
        foreach (Part part in Enum.GetValues<Part>())
        {
            Button tab = Ui.Button(Lang.Tabs.Name((int)part), () => Go(part), "sub");
            tab.Classes.Set("here", part == here);
            // "Launch" and the like are also said elsewhere, and a screen reader should know which of them is a tab.
            AutomationProperties.SetItemStatus(tab, Lang.Pages.Status(part == here, 0));
            strip.Children.Add(tab);
        }
        return Ui.Column(16,
            Ui.Sides(Ui.Beside(Images.For(entry, 60), names), Ui.Row(8, open, Rows.Menu(Shell, one, Go, () => { parts[Part.Files] = new FilesPart(id, true) { Shell = Shell, Host = this }; Go(Part.Files); }, true))),
            Ui.Column(0, strip, Ui.Rule()),
            Now.Body());
    }
}
