using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;

namespace SourceBK;

/// <summary>What a build that failed got to, what the step said, and what could help.</summary>
static class Failed
{
    static readonly FontFamily Mono = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");

    public static Control Body(Library library, Entry entry, Stop stop, Action<OwnSteps> change)
    {
        BuildEntry? build = entry.Recipe.For(library.System);
        List<string> said = Report.Said(entry, stop, 24);
        Help? help = build == null ? null : Help.For(stop, [.. said, stop.Said], build.Tools);
        List<(string Text, int At)> steps = [(Lang.Fixing.GetSource, 0)];
        int here = 0;
        void Add(string text, bool stopped) { if (stopped) here = steps.Count; steps.Add((text, steps.Count)); }
        for (int i = 0; i < build?.Get.Count; i++) Add(build.Get[i].Command, stop.Part == Stop.Get && stop.Step == i);
        if (stop.Part == Stop.Get && stop.Step == build?.Get.Count) Add(stop.Command ?? "", true); // Scripts that its parts bring along.
        for (int i = 0; i < build?.Steps.Count; i++) Add(build.Steps[i].Command, stop.Part == Stop.Steps && stop.Step == i);
        Add(Lang.Fixing.CollectFiles, stop.Part == Stop.Collect);
        if (stop.Part == Stop.Try) Add(Lang.Fixing.TryIt, true);

        StackPanel list = new();
        foreach ((string text, int at) in steps)
        {
            if (at > 0) list.Children.Add(Ui.Rule());
            string mark = at < here ? "\u2713" : at == here ? "\u2715" : $"{at + 1}", state = at < here ? Lang.Fixing.Done : at == here ? Lang.Fixing.Here : Lang.Fixing.NotYet;
            TextBlock name = Ui.Text(text, at > here ? "Quiet" : "Text", bold: at == here), sign = Ui.Text(mark, at == here ? "Problem" : at > here ? "Quiet" : "Good", bold: at == here);
            sign.Width = 18;
            name.MaxLines = 3;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            AutomationProperties.SetName(sign, state);
            Border row = new() { Child = Ui.Beside(sign, name), [!Border.PaddingProperty] = Look.Of("CardPad") };
            if (at == here) row[!Border.BackgroundProperty] = Look.Of("Panel");
            list.Children.Add(row);
        }
        SelectableTextBlock box = new() { Text = said.Count == 0 ? Lang.Fixing.Nothing : string.Join('\n', said), TextWrapping = TextWrapping.Wrap, FontFamily = Mono, [!TextBlock.FontSizeProperty] = Look.Of("Small"), [!TextBlock.ForegroundProperty] = Look.Of("Text") };
        AutomationProperties.SetName(box, Lang.Fixing.Said);
        ScrollViewer scroll = new() { Content = box, MaxHeight = 320, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        scroll.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(scroll.ScrollToEnd); // What went wrong is mostly at the end.
        Pair pair = new() { Children = { Ui.Column(8, Ui.Heading(Lang.Fixing.Steps), Ui.Card(list, pad: false)), Ui.Column(8, Ui.Heading(Lang.Fixing.Said), Ui.Card(scroll, "Panel")) } };
        if (help == null || build == null) return pair;
        Button? go = help.Tool != null ? Ui.Button(Lang.Fixing.AddTool(Toolbox.Catalog[help.Tool].Name), () => change(OwnSteps.With(build, help.Tool)), "main") : help.Online ? Ui.Button(Lang.Fixing.Online, () => change(OwnSteps.Online(build, stop.Step)), "main") : null;
        return Ui.Column(16, Ui.Note(Ui.Text(help.Text), go == null ? null : Ui.Flow(go)), pair);
    }

    public static async void Copy(Shell shell, Entry entry, Stop stop)
    {
        string text = await Task.Run(() => Report.Of(shell.Library, entry, stop));
        if (TopLevel.GetTopLevel(shell)?.Clipboard is not { } board) return;
        await board.SetTextAsync(text);
        shell.Say(Lang.Fixing.Copied, true);
    }
}

/// <summary>Two things next to each other. In a narrow window, the second goes below the first.</summary>
sealed class Pair : Panel
{
    const double Gap = 16, Least = 300;
    bool below;

    protected override Avalonia.Size MeasureOverride(Avalonia.Size room)
    {
        double width = double.IsInfinity(room.Width) ? Least * 2 + Gap : room.Width;
        below = width < Least * 2 + Gap;
        Avalonia.Size each = new(below ? width : (width - Gap) / 2, double.PositiveInfinity);
        foreach (Control child in Children) child.Measure(each);
        return new(width, below ? Children[0].DesiredSize.Height + Gap + Children[1].DesiredSize.Height : Math.Max(Children[0].DesiredSize.Height, Children[1].DesiredSize.Height));
    }

    protected override Avalonia.Size ArrangeOverride(Avalonia.Size size)
    {
        double half = below ? size.Width : (size.Width - Gap) / 2;
        Children[0].Arrange(new(0, 0, half, Children[0].DesiredSize.Height));
        Children[1].Arrange(below ? new(0, Children[0].DesiredSize.Height + Gap, half, Children[1].DesiredSize.Height) : new(half + Gap, 0, half, Children[1].DesiredSize.Height));
        return size;
    }
}

/// <summary>
/// The steps of one program as text that can be changed: of one in the library, or of a new one that SourceBK doesn't
/// recognize. "start" is what the boxes begin with.
/// </summary>
sealed class FixPage(Recipe recipe, string? id) : Page
{
    public override string Title => Lang.Fixing.Title(recipe.Name);

    TextBox? tools, gets, builds, variables, program;
    string? wrong;
    string first = "";

    static TextBox Box(string name, string text, bool lines = true)
    {
        TextBox box = new() { Text = text, AcceptsReturn = lines, TextWrapping = TextWrapping.Wrap, FontFamily = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace"), HorizontalAlignment = HorizontalAlignment.Stretch, [!TextBox.FontSizeProperty] = Look.Of("Small") };
        if (lines) box.MinHeight = 64;
        AutomationProperties.SetName(box, name);
        return box;
    }

    void Fill(BuildEntry build)
    {
        string Lines(IEnumerable<string> all) => string.Join('\n', all);
        tools = Box(Lang.Fixing.Tools, Lines(build.Tools.Select(t => $"{t.Key} {t.Value}")));
        gets = Box(Lang.Fixing.Gets, Lines(build.Get.Select(s => s.Run)));
        builds = Box(Lang.Fixing.Builds, Lines(build.Steps.Select(s => s.Run)));
        variables = Box(Lang.Fixing.Variables, Lines(build.Set.Select(s => $"{s.Key}={s.Value}")));
        program = Box(Lang.Fixing.Program, build.Start ?? "", false);
        first = Typed();
    }

    string Typed() => string.Join('\0', new[] { tools, gets, builds, variables, program }.Select(b => b?.Text));

    OwnSteps Now() => OwnSteps.Read(tools!.Text ?? "", gets!.Text ?? "", builds!.Text ?? "", variables!.Text ?? "", program!.Text ?? "", recipe, Library.System);

    public override Control Body()
    {
        Entry? entry = id == null ? null : Library.Find(id, true);
        if (tools == null) Fill(recipe.For(Library.System) ?? new());
        static StackPanel Field(string name, string about, params Control?[] inside) => Ui.Column(8, [Ui.Column(2, Ui.Heading(name), Ui.Quiet(about, "Small")), .. inside]);
        // Loose from where they were before, because the page is put together anew.
        foreach (TextBox? box in new[] { tools, gets, builds, variables, program }) (box!.Parent as Panel)?.Children.Remove(box);
        ComboBox more = Ui.Small(Lang.Fixing.AddOne, [(Lang.Fixing.AddOne, ""), .. OwnSteps.Known().Select(k => (Toolbox.Catalog[k].Name, k))], "", key =>
        {
            if (key.Length == 0) return;
            tools!.Text = $"{(tools.Text ?? "").TrimEnd()}\n{key} any".TrimStart();
            Redraw();
        });
        more.HorizontalAlignment = HorizontalAlignment.Left;
        Button save = Ui.Button(entry == null ? Lang.Steps.Add(recipe.Name) : Lang.Fixing.SaveBuild, () => Save(true), "main");
        return Ui.Column(24,
            Ui.Text(entry == null ? Lang.Fixing.OwnAbout : entry.Choices.Steps != null ? Lang.Fixing.Yours : Lang.Fixing.About),
            wrong == null ? null : Ui.Note(Ui.Text(wrong, "Problem")),
            Field(Lang.Fixing.Tools, Lang.Fixing.ToolsAbout, tools, more),
            Field(Lang.Fixing.Gets, Lang.Fixing.GetsAbout, gets),
            Field(Lang.Fixing.Builds, Lang.Fixing.BuildsAbout, builds, Ui.Quiet(Lang.Fixing.Words, "Small")),
            Field(Lang.Fixing.Variables, Lang.Fixing.VariablesAbout, variables),
            Kinds.Used(recipe.Kind) ? null : Field(Lang.Fixing.Program, Lang.Fixing.ProgramAbout, program),
            Ui.Flow(save, entry == null ? null : Ui.Button(Lang.Fixing.Save, () => Save(false)), entry?.Choices.Steps?.Undoes(recipe) != true ? null : Ui.Button(recipe.Type != null ? Lang.Fixing.Reset : Lang.Fixing.ResetRecipe, Reset), Ui.Button(Lang.Common.Cancel, Shell.Back)));
    }

    async void Save(bool build)
    {
        wrong = null;
        OwnSteps own;
        try { own = Now(); }
        catch (Problem ex) { wrong = ex.Message; Redraw(); return; }
        if (id == null)
        {
            Entry? made = null;
            if (!await Shell.Try(() => made = Library.Add(own.Into(recipe, Library.System)))) return;
            Shell.Open(new TabsPage(made!.Id));
            Shell.Work.Start(made);
            return;
        }
        if (Library.Find(id) is not { } entry) return;
        string? release = entry.Stopped?.Release ?? entry.Choices.Failed ?? entry.Installed?.Version;
        if (!await Shell.Try(() => entry = Library.Way(entry, own))) return;
        Shell.Work.Clear(id);
        Shell.Back();
        if (build) Shell.Work.Start(entry, release, true); else Shell.Say(Lang.Fixing.Saved, true);
    }

    async void Reset()
    {
        if (Library.Find(id!) is not { } entry || !await Shell.Try(() => Library.Way(entry, null))) return;
        Shell.Work.Clear(id!);
        Shell.Back();
        Shell.Say(Lang.Fixing.WentBack, true);
    }
}
