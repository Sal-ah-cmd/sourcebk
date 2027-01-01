using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>Makes a group of programs, or changes one: its name, and either its programs or what they have in common.</summary>
sealed class CollectionPage : Page
{
    readonly string? before;
    readonly TextBox name = new() { MinWidth = 260, MaxLength = 40, PlaceholderText = Lang.Collections.NameHint };
    readonly HashSet<string> programs = [];
    Rule rule = new();
    bool fills;

    /// <summary>"first" is a program to begin a new one with.</summary>
    public CollectionPage(Collection? one = null, string? first = null)
    {
        before = one?.Name;
        name.Text = before ?? "";
        AutomationProperties.SetName(name, Lang.Collections.Name);
        if (first != null) programs.Add(first);
        if (one == null) return;
        programs.UnionWith(one.Programs);
        (rule, fills) = (one.When ?? new(), one.When != null);
    }

    public override string Title => before == null ? Lang.Collections.New : Lang.Collections.Edit;

    public override void Opened()
    {
        if (before == null) Shell.Focus(name, 0);
    }

    /// <summary>Someone may be typing.</summary>
    public override void Changed() { }

    public override Control Body()
    {
        (name.Parent as Panel)?.Children.Remove(name);
        List<Shelved> all = Shell.Shelved();
        return Ui.Column(16, Ui.Fields((Lang.Collections.Name, name), (Lang.Collections.Fill, Ui.Choice([(Lang.Collections.Mine, false), (Lang.Collections.Fills, true)], fills, to => { if (fills == to) return; fills = to; Redraw(); }))),
            fills ? Rules(all) : all.Count == 0 ? Ui.Quiet(Lang.Shelf.Empty) : Ui.Rows(all.Select(one => Ui.Sides(Ui.Beside(Images.For(one.Entry, 28), Ui.Text(one.Entry.Recipe.Name, bold: true)),
                Ui.Switch(Lang.Collections.Put(one.Entry.Recipe.Name), programs.Contains(one.Entry.Id), on => { if (on) programs.Add(one.Entry.Id); else programs.Remove(one.Entry.Id); })))),
            before == null ? null : Ui.Rows([Ui.Setting(Lang.Collections.Delete, Lang.Collections.DeleteAbout, Ui.Button(Lang.Collections.Delete, Delete))]));
    }

    StackPanel Rules(List<Shelved> all)
    {
        void Now(Rule to) { rule = to; Redraw(); }
        List<(string, string?)> Options(string any, IEnumerable<(string Name, int)> there, string? now, Func<string, string> said) => [(any, null), .. there.Select(t => t.Name).Concat(now == null ? [] : [now]).Distinct(StringComparer.OrdinalIgnoreCase).Select(t => (said(t), (string?)t))];
        List<Entry> fit = rule.Empty ? [] : [.. all.Select(s => s.Entry).Where(e => rule.Fits(e, DateTimeOffset.UtcNow))];
        return Ui.Column(16, Ui.Quiet(Lang.Collections.RuleAbout), Ui.Rows([
                Ui.Setting(Lang.Kind.Title, null, Ui.Dropdown(Options(Lang.Collections.AnyKind, Shelf.Kinds(all), rule.Kind, Lang.Shelf.Kinds), rule.Kind, k => Now(rule with { Kind = k }))),
                Ui.Setting(Lang.Shelf.Category, null, Ui.Dropdown(Options(Lang.Shelf.AnyCategory, Shelf.Categories(all, Library.Settings.Categories), rule.Category, c => c), rule.Category, c => Now(rule with { Category = c }))),
                Ui.Setting(Lang.Shelf.Tag, null, Ui.Dropdown(Options(Lang.Shelf.AnyTag, Shelf.Tags(all), rule.Tag, t => t), rule.Tag, t => Now(rule with { Tag = t }))),
                Ui.Setting(Lang.Collections.Opened, null, Ui.Dropdown([(Lang.Collections.Whenever, (int?)null), .. new[] { 30, 90, 180, 365 }.Select(d => (Lang.Collections.Unopened(d), (int?)d))], rule.Unopened, d => Now(rule with { Unopened = d }))),
            ]), rule.Empty ? null : Ui.Text(fit.Count == 0 ? Lang.Collections.EmptyRule : string.Join(", ", fit.Select(f => f.Recipe.Name))));
    }

    public override Control Foot() => Ui.Sides(Ui.Text(""), Ui.Row(8, Ui.Button(Lang.Collections.Save, Save, "main"), Ui.Button(Lang.Common.Cancel, Shell.Back)));

    async void Save()
    {
        Collection one = new() { Name = name.Text ?? "", Programs = [.. programs.Order(StringComparer.Ordinal)], When = fills ? rule : null };
        Collection? made = null;
        if (!await Shell.Try(() => made = Library.Collect(before, one))) return;
        Shell.Group(made!.Name);
        Shell.Say(Lang.Collections.Saved(made.Name), true);
    }

    async void Delete()
    {
        if (!await Shell.Try(() => Library.Uncollect(before!))) return;
        Shell.Go(Tab.Library);
        Shell.Say(Lang.Collections.Deleted(before!), true);
    }
}
