using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace SourceBK;

/// <summary>The fixes on top of a program, on the page with its versions.</summary>
static class FixesPart
{
    public static Control? Body(Shell shell, Entry entry, Action redraw, Action done)
    {
        bool waits = Library.Unmended(entry);
        if (!Library.Fixable(entry) || entry.Choices.Fixes.Count == 0 && !waits) return null;
        Control Line(Fix fix)
        {
            bool on = entry.Installed?.Fixes?.Exists(f => f.Print == fix.Print) == true;
            Button look = Ui.Button(Lang.Fixes.Newer, () => shell.Open(new AddFixPage(entry.Id, fix.Link)), "link"), drop = Ui.Button(Lang.Fixes.Remove, async () =>
            {
                if (await shell.Try(() => entry = shell.Library.Unmend(entry, fix.Id))) shell.Say(Lang.Fixes.Out(fix.Called), true);
                redraw();
            });
            foreach (Button button in new[] { look, drop }) AutomationProperties.SetName(button, $"{button.Content}, {fix.Called}");
            return Ui.Ends(Ui.Column(2, Ui.Text(Lang.Fixes.Heading(fix), bold: true), Ui.Quiet(Lang.Fixes.State(fix, on), "Small")), Ui.Row(8, look, drop));
        }
        bool fewer = entry.Choices.Fixes.TrueForAll(f => entry.Installed?.Fixes?.Exists(x => x.Print == f.Print) == true);
        Button? build = !waits || shell.Work.For(entry.Id) is { Ended: var ended } && ended == default ? null : Ui.Button(fewer ? Lang.Fixes.BuildWithout : Lang.Fixes.Build(entry.Choices.Fixes.Count), () => { done(); shell.Work.Start(entry, entry.Installed!.Version); }, "main");
        return Ui.Column(8, Ui.Heading(Lang.Fixes.Title), Ui.Quiet(Lang.Fixes.About), entry.Choices.Fixes.Count == 0 ? null : Ui.Rows(entry.Choices.Fixes.Select(Line)),
            build == null ? null : Ui.Flow(build));
    }
}

/// <summary>Shows what a pull request or a commit does, before it goes on top of a program.</summary>
sealed class AddFixPage(string id, string start = "") : Page
{
    static readonly FontFamily Mono = new("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");
    const int Few = 300, Most = 8000;
    string typed = start;
    Offered? offered;
    string? trouble;
    bool looking, all;
    CancellationTokenSource stop = new();
    TextBox box = new();

    public override string Title => Lang.Fixes.For(Library.Find(id, true)?.Recipe.Name ?? id);

    public override void Opened()
    {
        if (offered != null) return;
        Shell.Focus(box, 0);
        if (typed.Length > 0) Typed(typed, true);
    }

    async void Typed(string text, bool now = false)
    {
        typed = text;
        stop.Cancel();
        CancellationToken over = (stop = new()).Token;
        (offered, trouble, looking, all) = (null, null, false, false);
        if (text.Trim().Length == 0) { Draw(); return; }
        if (!now) try { await Task.Delay(700, over); } catch (TaskCanceledException) { return; }
        if (Library.Find(id, true) is not { } entry) return;
        looking = true;
        Draw();
        try
        {
            Offered found = await Task.Run(() => Fixes.Ask(entry.Recipe.Source, text, over), over);
            if (over.IsCancellationRequested) return;
            offered = found;
        }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { if (over.IsCancellationRequested) return; trouble = ex.Message; }
        looking = false;
        Draw();
    }

    public override void Changed() => Draw();

    void Draw()
    {
        int caret = box.CaretIndex;
        bool focus = box.IsFocused;
        Redraw();
        if (focus) Shell.Focus(box, caret);
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        box = new() { Text = typed, PlaceholderText = Lang.Fixes.Box, MinWidth = 200 };
        AutomationProperties.SetName(box, Lang.Fixes.Box);
        box.TextChanged += (_, _) => { if (box.Text != typed) Typed(box.Text ?? ""); };
        return Ui.Column(16, Ui.Quiet(Lang.Fixes.Paste), box, offered != null ? Found(entry, offered) : trouble != null ? Ui.Note(Ui.Text(trouble)) : looking ? Ui.Quiet(Lang.Fixes.Looking) : null);
    }

    StackPanel Found(Entry entry, Offered what)
    {
        Fix fix = what.Fix;
        string by = Lang.Fixes.By(fix);
        Fix? had = entry.Choices.Fixes.Find(f => f.Id == fix.Id);
        bool known = fix.Title.Length > 0 && fix.Title != fix.Link.Split('/')[^1];
        return Ui.Column(16,
            Ui.Column(4, Ui.Heading(Lang.Fixes.Heading(fix)), Ui.Quiet($"{(by.Length == 0 ? "" : by + " ")}{Lang.Fixes.Size(what.Files.Count, what.Files.Sum(f => f.Added), what.Files.Sum(f => f.Gone))}")),
            had == null ? null : Ui.Note(Ui.Text(had.Print == fix.Print ? Lang.Fixes.Same : Lang.Fixes.Different)),
            what.Opaque ? Ui.Note(Ui.Text(Lang.Fixes.Opaque, "Problem")) : Ui.Note(
                fix.Taken ? Ui.Text(fix.Request ? Lang.Fixes.Accepted : Lang.Fixes.InHistory) : Ui.Text(!known ? Lang.Fixes.Unsaid : fix.Request ? Lang.Fixes.Anyone : Lang.Fixes.Strange, "Problem"),
                what.Steering is { Count: > 0 } steers ? Ui.Text($"{Lang.Fixes.Steers} {string.Join(", ", steers)}", "Problem") : null, Ui.Quiet($"{Lang.Fixes.Exactly} {Lang.Fixes.Locked}")),
            Ui.Column(8, Ui.Sides(Ui.Heading(Lang.Fixes.Files), Ui.Button(Lang.Fixes.See, () => Shell.Show(fix.Link), "link")), Changes(what)));
    }

    /// <summary>Every file with its lines, as text that can be marked and copied. Nothing in it can be pressed: it's a stranger's.</summary>
    StackPanel Changes(Offered what)
    {
        int left = all ? Most : Few, total = what.Files.Sum(f => f.Spots.Sum(s => s.Lines.Count));
        List<Control> files = [];
        foreach (Touched file in what.Files)
        {
            SelectableTextBlock text = new() { TextWrapping = TextWrapping.Wrap, FontFamily = Mono, [!TextBlock.FontSizeProperty] = Look.Of("Small"), [!TextBlock.ForegroundProperty] = Look.Of("Text") };
            AutomationProperties.SetName(text, file.Path);
            foreach ((Spot spot, int at) in file.Spots.Select((s, i) => (s, i)))
            {
                if (left <= 0) break;
                if (at > 0) text.Inlines!.Add(new Avalonia.Controls.Documents.Run("…\n") { [!Avalonia.Controls.Documents.TextElement.ForegroundProperty] = Look.Of("Quiet") });
                foreach ((char kind, string line) in spot.Lines.Take(left))
                    text.Inlines!.Add(new Avalonia.Controls.Documents.Run($"{kind} {Plain(line)}\n") { [!Avalonia.Controls.Documents.TextElement.ForegroundProperty] = Look.Of(kind == '+' ? "Good" : kind == '-' ? "Problem" : "Quiet") });
                left -= spot.Lines.Count;
            }
            string kind1 = file.From == null ? Lang.Fixes.NewFile : file.To == null ? Lang.Fixes.GoneFile : file.From != file.To ? $"{Lang.Fixes.Renamed}, {file.From}" : "";
            if (text.Inlines!.LastOrDefault() is Avalonia.Controls.Documents.Run last) last.Text = last.Text!.TrimEnd('\n');
            files.Add(Ui.Column(8, Ui.Sides(Ui.Column(2, Ui.Text(file.Path, bold: true), kind1.Length == 0 ? null : Ui.Quiet(kind1, "Small")), Ui.Quiet(Lang.Fixes.Lines(file.Added, file.Gone), "Small")), text.Inlines!.Count == 0 ? null : Ui.Card(text, "Panel")));
        }
        return Ui.Column(16, [.. files, !all && total > Few ? Ui.Flow(Ui.Button(Lang.Fixes.More, () => { all = true; Redraw(); })) : null]);
    }

    /// <summary>The line as it reads, with every character that nobody would see, or that turns a text around, made visible.</summary>
    static string Plain(string line)
    {
        string text = System.Text.Encoding.UTF8.GetString(System.Text.Encoding.Latin1.GetBytes(line.TrimEnd('\r'))).Replace("\t", "    ");
        return string.Concat(text.Take(1000).Select(c => char.IsControl(c) || c is >= '\u200B' and <= '\u200F' or >= '\u202A' and <= '\u202E' or >= '\u2060' and <= '\u2069' or '\uFEFF' ? $"[U+{(int)c:X4}]" : c.ToString())) + (text.Length > 1000 ? "…" : "");
    }

    public override Control? Foot()
    {
        if (offered is not { Opaque: false } what || Library.Find(id, true) is not { } entry || entry.Choices.Fixes.Exists(f => f.Id == what.Fix.Id && f.Print == what.Fix.Print)) return null;
        bool busy = Shell.Work.For(id) is { Ended: var ended } && ended == default;
        Button go = Ui.Button(Lang.Fixes.UseAndBuild, () => Use(what, true), "main"), only = Ui.Button(Lang.Fixes.Use, () => Use(what, false));
        go.IsEnabled = !busy;
        return Ui.Sides(Ui.Text(""), entry.Installed == null ? Ui.Row(8, go) : Ui.Row(8, go, only));
    }

    async void Use(Offered what, bool build)
    {
        if (Library.Find(id) is not { } entry || !await Shell.Try(() => entry = Library.Mend(entry, what))) return;
        if (build) { Shell.Work.Clear(id); Shell.Work.Start(entry, entry.Installed?.Version); Shell.Program(id); }
        else Shell.Back();
        Shell.Say(Lang.Fixes.Added(what.Fix.Called), true);
    }
}
