using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>A browser extension: what it may do, and how it gets into the browser. The last steps are the user's, because browsers don't let any program do them.</summary>
sealed class BrowserPart(string id) : Page
{
    List<(Browser Browser, bool Has)>? browsers;

    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override async void Opened()
    {
        if (Library.Find(id) is not { } entry) return;
        List<(Browser, bool)> found = await Task.Run(() => Browser.Here().ConvertAll(b => (b, entry.Installed != null && b.Has(entry.Folder.App))));
        if (browsers != null && browsers.SequenceEqual(found)) return;
        browsers = found;
        Redraw();
    }

    public override void Refresh() => Opened();

    async void Copy(string text)
    {
        if (TopLevel.GetTopLevel(Shell)?.Clipboard is { } board) await board.SetTextAsync(text);
        Shell.Say(Lang.Extensions.Copied, true);
    }

    async void Start(Browser browser) => await Shell.Try(browser.Start);

    /// <summary>What it's allowed to do, one line for each.</summary>
    public static StackPanel May(Manifest manifest) => Ui.Column(4, [.. (manifest.Access.Count == 0 ? [Lang.Extensions.Nothing] : Manifest.Say(manifest.Access)).Select(s => Ui.Text(s))]);

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        if (entry.Installed == null) return Ui.Text(Lang.Program.NotBuilt(entry.Recipe.Name));
        if (Manifest.In(entry.Folder.App) is not { } manifest) return Ui.Text(Lang.Extensions.None, "Problem");
        string folder = entry.Folder.App;
        List<Control?> all = [];
        if (Host == null) all.Add(Ui.Title(entry.Recipe.Name));
        List<Browser> has = [.. (browsers ?? []).Where(b => b.Has).Select(b => b.Browser)];
        if (has.Count > 0) all.Add(Ui.Note(Ui.Heading(Lang.Extensions.In([.. has.Select(b => b.Name)])), Ui.Text(Lang.Extensions.InAbout(has[0].Name)), Ui.Flow(Ui.Button(Lang.Extensions.Start(has[0].Name), () => Start(has[0])))));
        Browser? next = browsers?.Find(b => !b.Has && !b.Browser.IsFirefox).Browser;
        if (browsers != null && has.Count == 0) all.Add(Ui.Heading(Lang.Extensions.NotIn(entry.Recipe.Name)));
        if (next != null)
        {
            static Control Step(int number, Control what) => Ui.Beside(Ui.Text($"{number}", bold: true), what);
            Button page = Ui.Button(Lang.Extensions.CopyAddress, () => Copy(next.Page)), where = Ui.Button(Lang.Extensions.CopyFolder, () => Copy(folder));
            if (has.Count > 0) all.Add(Ui.Heading(Lang.Extensions.Another));
            all.Add(Ui.Rows([
                Step(1, Ui.Column(8, Ui.Text(Lang.Extensions.OpenAt(next.Name, next.Page)), Ui.Flow(Ui.Button(Lang.Extensions.Start(next.Name), () => Start(next), has.Count == 0 ? "main" : ""), page))),
                Step(2, Ui.Text(Lang.Extensions.Developer)),
                Step(3, Ui.Column(8, Ui.Text(Lang.Extensions.LoadIt), Ui.Text(folder, bold: true), Ui.Flow(where, Ui.Button(Lang.Common.OpenFolder, () => Shell.Show(folder)), Ui.Button(Lang.Extensions.Look, Opened)))),
            ]));
        }
        else if (browsers != null && has.Count == 0) all.Add(Ui.Text(Lang.Extensions.NoBrowser));
        all.Add(Ui.Heading(Lang.Extensions.May));
        all.Add(May(manifest));
        if (manifest.Later.Count > 0) all.Add(Ui.Quiet($"{Lang.Extensions.MayLater}: {string.Join("; ", Manifest.Say(manifest.Later))}."));
        all.Add(Ui.Quiet(Lang.Extensions.Asks));
        if (browsers?.Exists(b => b.Browser.IsFirefox) == true) all.Add(Ui.Note(Ui.Heading(Lang.Extensions.Fox), Ui.Text(Lang.Extensions.FoxAbout), Ui.Flow(Ui.Button(Lang.Extensions.CopyAddress, () => Copy("about:debugging#/runtime/this-firefox")))));
        return Ui.Column(16, [.. all]);
    }
}

/// <summary>A program made of pages: where they are in the browser, and what they get to.</summary>
sealed class WebPart(string id) : Page
{
    bool? on;

    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override async void Opened()
    {
        if (Library.Find(id, true) is not { Installed: not null } entry) return;
        bool now = await Task.Run(() => Library.Serving(entry));
        if (on == now) return;
        on = now;
        Redraw();
    }

    public override void Refresh() => Opened();
    public override void Changed() { Opened(); Redraw(); }

    async void Do(Action<Entry> what, string? said = null)
    {
        if (Library.Find(id) is not { } entry) return;
        if (await Shell.Try(() => what(entry)) && said != null) Shell.Say(said, true);
        on = null;
        Opened();
    }

    async void Copy(string text)
    {
        if (TopLevel.GetTopLevel(Shell)?.Clipboard is { } board) await board.SetTextAsync(text);
        Shell.Say(Lang.Extensions.Copied, true);
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        string name = entry.Recipe.Name;
        if (entry.Installed == null) return Ui.Text(Lang.Program.NotBuilt(name));
        string? address = on == true && entry.Choices.Port is { } port ? Web.Address(entry, port) : null;
        return Ui.Column(16, Host == null ? Ui.Title(name) : null,
            Ui.Note(Ui.Heading(Lang.Web.Title), Ui.Text(address != null ? Lang.Web.On(address) : Lang.Web.Off), Ui.Flow(Ui.Button(Lang.Programs.Open, () => Rows.Open(Shell, entry), address == null ? "main" : ""),
                address == null ? null : Ui.Button(Lang.Web.Copy, () => Copy(address)), address == null ? null : Ui.Button(Lang.Web.Stop, () => Do(Library.Close, Lang.Web.Stopped(name))))),
            Ui.Text(Lang.Web.About), Ui.Text(Lang.Web.Saved),
            Ui.Rows([Ui.Setting(Lang.Web.Alone, Lang.Web.AloneAbout, Ui.Switch(Lang.Web.Alone, entry.Choices.Alone, alone => Do(e => Library.Alone(e, alone)))),
                entry.Choices.Install != null ? Ui.Quiet(Lang.Tabs.NoShortcuts) : Ui.Setting(Lang.Tabs.Menu, Lang.Tabs.MenuAbout, Ui.Switch(Lang.Tabs.Menu, entry.Choices.Menu != false, on => Do(e => Library.Launch(e, c => c with { Menu = on ? null : false })))),
                .. entry.Choices.Install != null ? [] : new Control[] { Ui.Setting(Lang.Tabs.Desktop, Lang.Tabs.DesktopAbout, Ui.Switch(Lang.Tabs.Desktop, entry.Choices.Desktop ?? Library.Settings.DesktopShortcuts, on => Do(e => Library.Launch(e, c => c with { Desktop = on })))) }]),
            Ui.Quiet(Lang.Web.Ends));
    }
}

/// <summary>An add-on: the folders it's in, and the ones it can go into.</summary>
sealed class PlacesPart(string id) : Page
{
    List<(string Name, string Folder, There State)>? places;

    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override async void Opened()
    {
        if (Library.Find(id) is not { Installed: not null } entry) return;
        try { places = await Task.Run(() => Library.Places(entry)); }
        catch (Problem ex) { Shell.Say(ex.Message); return; }
        Redraw();
    }

    public override void Refresh() => Opened();
    public override void Changed() => Opened();

    async void Into(string folder, bool on, bool instead = false)
    {
        if (Library.Find(id) is not { } entry) return;
        if (await Shell.Try(() => Library.Into(entry, folder, on, instead))) Shell.Say(Lang.Addons.Now(entry.Recipe.Name, folder, on), true);
        Opened();
    }

    async void Pick(bool project)
    {
        IReadOnlyList<IStorageFolder> folders = await Shell.StorageProvider.OpenFolderPickerAsync(new() { Title = project ? Lang.Addons.PickTitle : Lang.Addons.PickFolder });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } chosen) Into(chosen, true);
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        if (entry.Installed == null) return Ui.Text(Lang.Program.NotBuilt(entry.Recipe.Name));
        if (AddonDestination.HostOf(entry) is not { } host) return Ui.Text(Lang.Addons.NoProgram);
        List<Control> rows = [];
        foreach ((string name, string folder, There state) in places ?? [])
        {
            Button Do(string what, bool on, bool instead = false)
            {
                Button button = Ui.Button(what, () => Into(folder, on, instead));
                AutomationProperties.SetName(button, $"{what}, {name}");
                return button;
            }
            Control go = state switch
            {
                There.Yes => Do(Lang.Addons.Take, false), There.Foreign => Do(Lang.Addons.Replace, true, true), There.No => Do(Lang.Addons.Add, true),
                _ => Ui.Row(8, Do(Lang.Addons.Again, true), Do(Lang.Addons.Take, false)),
            };
            Grid row = Ui.Sides(Ui.Column(2, Ui.Text(name, bold: true), Ui.Text(Lang.Addons.How(state), state is There.Foreign or There.Gone ? "Problem" : "Text", "Small"), Ui.Quiet(folder, "Small")), go);
            rows.Add(row);
        }
        bool project = host.Mark != null;
        return Ui.Column(16, Host == null ? Ui.Title(entry.Recipe.Name) : null, Ui.Heading(Lang.Addons.For(host.Name)),
            rows.Count > 0 ? Ui.Rows(rows) : places == null ? null : Ui.Text(project ? Lang.Addons.Projects(0) : Lang.Addons.NotFound(host.Name)),
            host.Id == "vscode" ? null : Ui.Flow(Ui.Button(project ? Lang.Addons.Pick : Lang.Addons.PickFolder, () => Pick(project), rows.Count == 0 ? "main" : "")),
            places?.Exists(p => p.State == There.Yes) == true && host.Then.Length > 0 ? Ui.Quiet(host.Then) : null);
    }
}

/// <summary>Fonts: what they look like, with whatever the user types.</summary>
sealed class FontPart(string id) : Page
{
    const int Most = 12;
    readonly TextBox text = new() { Text = Lang.Fonts.Sample };
    List<(string File, Face Face)>? fonts;
    readonly List<(Image Image, string File)> shown = [];

    public override string Title => Library.Find(id, true)?.Recipe.Name ?? "";

    public override async void Opened()
    {
        if (Library.Find(id) is not { } entry) return;
        fonts = await Task.Run(() => FontDestination.Of(entry));
        Redraw();
    }

    void Write()
    {
        foreach ((Image image, string file) in shown)
        {
            image.Source = Images.Written(file, text.Text ?? "", 26);
            image.MaxHeight = (image.Source as Avalonia.Media.Imaging.Bitmap)?.PixelSize.Height / Images.Sharp ?? 40;
        }
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        if (entry.Installed == null) return Ui.Text(Lang.Program.NotBuilt(entry.Recipe.Name));
        shown.Clear();
        (text.Parent as Panel)?.Children.Remove(text);
        text.TextChanged -= Typed;
        text.TextChanged += Typed;
        AutomationProperties.SetName(text, Lang.Fonts.Try);
        List<Control> rows = [];
        foreach ((string file, Face face) in (fonts ?? []).Take(Most))
        {
            Image image = new() { MinHeight = 30, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, Stretch = Avalonia.Media.Stretch.Uniform, StretchDirection = Avalonia.Media.StretchDirection.DownOnly }; // Long ones get smaller, so that all of it can be seen.
            AutomationProperties.SetName(image, face.Name);
            shown.Add((image, Path.Combine(entry.Folder.App, file)));
            rows.Add(Ui.Column(4, Ui.Quiet(face.Name, "Small"), image));
        }
        Write();
        List<string> taken = FontDestination.Taken(entry);
        return Ui.Column(16, Host == null ? Ui.Title(entry.Recipe.Name) : null, Ui.Column(4, Ui.Text(Lang.Fonts.Try), text), rows.Count == 0 ? null : Ui.Rows(rows), fonts is { Count: > Most } ? Ui.Quiet(Lang.Odd.More(fonts.Count - Most)) : null,
            Ui.Quiet(FontDestination.Installed(entry) ? Lang.Fonts.Installed : Lang.Fonts.NotInstalled), taken.Count == 0 ? null : Ui.Text(Lang.Fonts.Taken(taken)));
    }

    void Typed(object? sender, TextChangedEventArgs e) => Write();
}
