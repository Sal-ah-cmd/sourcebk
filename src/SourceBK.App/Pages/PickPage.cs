using Avalonia.Automation;
using Avalonia.Controls;

namespace SourceBK;

/// <summary>Finds a branch or a commit by its name or link, and says what it is before anything is done with it.</summary>
sealed class PickPage(string id) : Page
{
    const int Few = 15;
    string typed = "";
    Pick? found;
    List<string>? branches;
    string? trouble;
    bool looking, all;
    CancellationTokenSource stop = new();
    TextBox box = new();

    public override string Title => Lang.Picking.OtherTitle(Library.Find(id, true)?.Recipe.Name);

    public override async void Opened()
    {
        Shell.Focus(box, 0);
        if (Library.Find(id, true) is not { } entry) return;
        try { branches = await Task.Run(() => Library.Branches(entry.Recipe)); }
        catch (Problem) { branches = []; } // Typing one still works, and says what's wrong.
        Draw();
    }

    async void Typed(string text, bool now = false)
    {
        typed = text;
        stop.Cancel();
        CancellationToken over = (stop = new()).Token;
        (found, trouble, looking) = (null, null, false);
        if (text.Trim().Length == 0) { Draw(); return; }
        if (!now) try { await Task.Delay(700, over); } catch (TaskCanceledException) { return; }
        if (Library.Find(id, true) is not { } entry) return;
        looking = true;
        Draw();
        try
        {
            Pick one = await Task.Run(() => Library.Pick(entry.Recipe, text, over), over);
            if (over.IsCancellationRequested) return;
            found = one;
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
        box = new() { Text = typed, PlaceholderText = Lang.Picking.Box, MinWidth = 200 };
        AutomationProperties.SetName(box, Lang.Picking.Box);
        box.TextChanged += (_, _) => { if (box.Text != typed) Typed(box.Text ?? ""); };
        Control? result = found != null ? Found(entry, found) : trouble != null ? Ui.Note(Ui.Text(trouble)) : looking ? Ui.Quiet(Lang.Common.Looking) : null;
        List<string> shown = [.. (branches ?? []).Take(all ? int.MaxValue : Few)];
        return Ui.Column(16, Ui.Quiet(Lang.Picking.OtherAbout), box, result,
            branches is not { Count: > 0 } there ? branches == null ? Ui.Quiet(Lang.Common.Looking) : null : Ui.Column(8, Ui.Heading(Lang.Picking.Branches),
                Ui.Rows(shown.Select(b => Ui.Sides(Ui.Row(16, Ui.Text(b, bold: true), b is "main" or "master" ? Ui.Quiet(Lang.Picking.MainOne, "Small") : null), Named(Ui.Button(Lang.Picking.Use, () => { all = false; Typed(b, true); }), b)))),
                !all && there.Count > Few ? Ui.Button(Lang.Picking.ShowAll(there.Count), () => { all = true; Draw(); }) : null));
    }

    static Button Named(Button button, string branch) { AutomationProperties.SetName(button, $"{Lang.Picking.Use}, {branch}"); return button; }

    Border Found(Entry entry, Pick pick)
    {
        string source = entry.Recipe.Source;
        string title = pick.Kind == Picked.Branch ? Lang.Picking.TheBranch(pick.Name) : pick.Kind == Picked.Commit ? Lang.Picking.TheCommit(pick.Name) : Lang.Picking.TheRelease(pick.Name);
        string about = pick.Kind == Picked.Release ? "" : $"{Lang.Picking.CodeFrom(Versions.Pretty(pick.Release))} {(pick.Kind == Picked.Branch ? Lang.Picking.BranchAbout : Lang.Picking.CommitAbout)}";
        Button go = Ui.Button(pick.Kind == Picked.Branch ? Lang.Picking.FollowBranch : pick.Kind == Picked.Commit ? Lang.Picking.BuildCommit : Lang.Picking.BuildRelease, () => Take(entry, pick), "main");
        return Ui.Note(Ui.Heading(title), about.Length > 0 ? Ui.Text(about) : null,
            pick.Belongs == true ? null : Ui.Text(pick.Belongs == false ? Lang.Picking.Strange : Lang.Picking.Unknown, "Problem"),
            pick.Kind == Picked.Release || Library.TakesCode(entry.Recipe) ? null : Ui.Quiet(Lang.Picking.Unfit),
            Ui.Flow(go, entry.Installed == null ? null : Ui.Button(Lang.Installing.KeepBoth, () => Shell.Open(new BesidePage(id, pick))), Page(source, pick) is { } page ? Ui.Button(Lang.Check.Page, () => Shell.Show(page)) : null));
    }

    /// <summary>Where its site shows this commit. Only for sites where that's known.</summary>
    static string? Page(string source, Pick pick) => pick.Kind == Picked.Release ? null : new Uri(source).Host switch
    {
        "github.com" or "codeberg.org" => $"{source}/commit/{Versions.Id(pick.Release)}", "gitlab.com" => $"{source}/-/commit/{Versions.Id(pick.Release)}", _ => source,
    };

    void Take(Entry entry, Pick pick)
    {
        entry = Library.Stay(entry, pick);
        Shell.Program(id);
        Shell.Work.Start(entry, pick.Release);
    }
}

/// <summary>Another version of a program, next to the one that's there: its name, and what happens with the settings.</summary>
sealed class BesidePage(string id, Pick? pick) : Page
{
    readonly TextBox name = new() { MinWidth = 260 };
    OwnSettings? way;
    bool take = true, busy, known;

    public override string Title => Lang.Installing.KeepBoth;

    public override async void Opened()
    {
        if (Library.Find(id, true) is not { } entry) return;
        name.Text = Library.NameBeside(entry, pick?.Name ?? Lang.Installing.Code);
        AutomationProperties.SetName(name, Lang.Installing.NameOfCopy);
        way = await Task.Run(() => entry.Choices.Own ?? Apart.Way(entry.Recipe, Library.System));
        known = true;
        Redraw();
    }

    public override void Changed() { } // Someone may be typing.

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string program = entry.Choices.CopyOf ?? entry.Recipe.Name;
        (name.Parent as Panel)?.Children.Remove(name);
        string version = Lang.Picking.Within(pick?.Kind, pick?.Name ?? "");
        return Ui.Column(16, Ui.Column(4, Ui.Title(Lang.Installing.Beside(program)), Ui.Quiet(Lang.Installing.BesideAbout(version))),
            Ui.Rows([Ui.Setting(Lang.Installing.NameOfCopy, Lang.Installing.NameAbout, name), .. !known || way == null ? [] : new Control[] { Ui.Setting(Lang.Installing.TakeThem, $"{Lang.Installing.ApartAbout} {Lang.Installing.TakeAbout}", Ui.Switch(Lang.Installing.TakeThem, take, on => take = on)) }]),
            known && way == null ? Ui.Note(Ui.Heading(Lang.Installing.Settings), Ui.Text(Lang.Installing.SharedAbout(program))) : null);
    }

    public override Control? Foot()
    {
        Button go = Ui.Button(Lang.Installing.BuildNext, Go, "main");
        go.IsEnabled = known && !busy;
        return Ui.Sides(Ui.Text(""), Ui.Row(8, go, Ui.Button(Lang.Common.Cancel, Shell.Back)));
    }

    async void Go()
    {
        if (Library.Find(id) is not { } entry) return;
        string called = name.Text ?? "";
        Entry? made = null;
        busy = true;
        Redraw();
        bool done = await Shell.Try(() =>
        {
            made = Library.Beside(entry, called, take, c => c);
            made = pick == null ? Library.Follow(made, true) : Library.Stay(made, pick);
        });
        busy = false;
        if (!done) { Redraw(); return; }
        Shell.Program(made!.Id);
        Shell.Work.Start(made, pick?.Release);
    }
}
