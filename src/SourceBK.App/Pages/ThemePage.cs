using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>Makes a theme. Every change shows at once in the whole window, and nothing is kept until it's saved.</summary>
sealed class ThemePage : Page
{
    static readonly (string Key, string Name)[] Colors =
        [("background", Lang.Themes.Background), ("panels", Lang.Themes.Panels), ("text", Lang.Themes.Text), ("quiet", Lang.Themes.Quiet), ("main", Lang.Themes.Main), ("lines", Lang.Themes.Lines), ("good", Lang.Themes.Good), ("problem", Lang.Themes.Problem)];

    Theme theme = Look.Now;
    string picked = "main";

    public override string Title => Lang.Themes.Title;

    public override void Opened()
    {
        Theme now = Look.Now;
        bool own = Look.Own(Library.Home).Any(t => t.Name == now.Name);
        theme = now with { Name = own ? now.Name : Lang.Themes.Unnamed, Colors = new(now.Colors) };
        Redraw();
    }

    void Set(Theme changed, bool redraw = true)
    {
        theme = changed;
        Look.Apply(Application.Current!, theme);
        if (redraw) Redraw();
    }

    void Color(string key, string value, bool redraw)
    {
        if (!Rgb.TryParse(value, out _)) return;
        Set(theme with { Colors = new(theme.Colors) { [key] = value.ToUpperInvariant() } }, redraw);
    }

    public override Control Body()
    {
        TextBox name = new() { Text = theme.Name, MaxLength = 40, MinWidth = 200 };
        name.TextChanged += (_, _) => theme = theme with { Name = name.Text ?? "" };
        WrapPanel colors = new() { ItemWidth = 168 };
        foreach ((string key, string label) in Colors) colors.Children.Add(Swatch(key, label));
        Grid start = Ui.Setting(Lang.Themes.Start, Lang.Themes.StartAbout, Ui.Row(8, Ui.Button(Lang.Preferences.Light, () => Set(Theme.Light with { Name = theme.Name })), Ui.Button(Lang.Preferences.Dark, () => Set(Theme.Dark with { Name = theme.Name }))));
        string? moved = Look.Moved.Count == 0 ? null : Lang.Themes.Moved(Look.Moved.Select(k => Colors.First(c => c.Key == k).Name), Rgb.Parse(theme.Colors["background"]).Contrast(new(0, 0, 0)) < 5);
        return Ui.Column(16,
            Ui.Rows([Ui.Setting(Lang.Themes.Name, null, name), start]),
            Ui.Heading(Lang.Themes.Colors),
            Ui.Card(Ui.Column(12, colors, Mixer(), moved == null ? null : Ui.Quiet(moved, "Small"))),
            Ui.Rows([Ui.Setting(Lang.Themes.Accent, null, Ui.Switch(Lang.Themes.Accent, theme.Accent, on => Set(theme with { Accent = on })))]),
            Ui.Heading(Lang.Themes.Shape),
            Ui.Rows(
            [
                Ui.Setting(Lang.Themes.Corners, null, Slide(0, 16, theme.Corners ?? 5, 1, value => Set(theme with { Corners = (int)value }, false))),
                Ui.Setting(Lang.Themes.TextSize, null, Slide(90, 140, theme.TextSize ?? 100, 5, value => Set(theme with { TextSize = (int)value }, false))),
                Ui.Setting(Lang.Themes.Spacing, null, Ui.Choice([(Lang.Themes.Compact, "compact"), (Lang.Themes.Normal, "normal"), (Lang.Themes.Roomy, "roomy")], theme.Spacing ?? "normal", value => Set(theme with { Spacing = value }, false))),
                Ui.Setting(Lang.Themes.Progress, null, Ui.Choice([(Lang.Themes.Pixels, "pixels"), (Lang.Themes.Smooth, "smooth")], theme.Progress ?? "pixels", value => Set(theme with { Progress = value }))),
                Ui.Setting(Lang.Themes.Font, Lang.Themes.FontAbout, Ui.Dropdown([(Lang.Themes.WindowsOwn, ""), .. Fonts()], theme.Font ?? "", value => Set(theme with { Font = value }, false))),
            ]),
            Ui.Column(8, Ui.Quiet(Lang.Themes.Preview), new PixelBar { Percent = 60 }, Ui.Flow(Ui.Button(Lang.Themes.MainButton, () => { }, "main"), Ui.Button(Lang.Themes.OtherButton, () => { }), Ui.Text(Lang.Themes.Good, "Good", bold: true), Ui.Text(Lang.Themes.Problem, "Problem", bold: true))));
    }

    public override Control Foot() => Ui.Ends(
        Ui.Row(8, Ui.Button(Lang.Common.SaveToFile, Export), Ui.Button(Lang.Common.LoadFromFile, Import)),
        Ui.Row(8, Ui.Button(Lang.Common.Cancel, () => { Shell.Paint(); Shell.Back(); }), Ui.Button(Lang.Themes.Save, Save, "main")));

    static List<(string, string)> Fonts()
    {
        try { return [.. FontManager.Current.SystemFonts.Select(f => f.Name).Where(n => n.Length > 0 && n[0] != '@').Distinct().Order(StringComparer.OrdinalIgnoreCase).Select(n => (n, n))]; }
        catch (InvalidOperationException) { return []; }
    }

    Button Swatch(string key, string label)
    {
        Rgb color = Rgb.Parse(theme.Colors[key]);
        Border patch = new() { Width = 26, Height = 26, BorderThickness = new(key == picked ? 2 : 1), Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb(color.R, color.G, color.B)), [!Border.BorderBrushProperty] = Look.Of(key == picked ? "Main" : "Edge"), [!Border.CornerRadiusProperty] = Look.Of("CornerIn") };
        Button button = new() { Content = Ui.Row(8, patch, Ui.Column(2, Ui.Text(label, bold: key == picked), Ui.Quiet(color.ToString(), "Small"))), Classes = { "link" }, Margin = new(0, 5), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => { picked = key; Redraw(); };
        return button;
    }

    /// <summary>Hue, saturation, brightness and the plain code of the picked color.</summary>
    Control Mixer()
    {
        Color now = Avalonia.Media.Color.Parse(theme.Colors[picked]);
        HsvColor hsv = now.ToHsv();
        double hue = hsv.H, saturation = hsv.S * 100, value = hsv.V * 100;
        TextBox code = new() { Text = theme.Colors[picked], MaxLength = 7, Width = 100, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        AutomationProperties.SetName(code, Lang.Themes.CodeName);
        string key = picked;
        void Mixed()
        {
            Color mixed = new HsvColor(1, hue, saturation / 100, value / 100).ToRgb();
            Color(key, $"#{mixed.R:X2}{mixed.G:X2}{mixed.B:X2}", false);
            code.Text = theme.Colors[key];
        }
        // This is raised a moment later, also for text that was just put there. So only react to something new.
        code.TextChanged += (_, _) => { if (Rgb.TryParse(code.Text, out Rgb typed) && typed != Rgb.Parse(theme.Colors[key])) Color(key, code.Text!, true); };
        return Ui.Fields((Lang.Themes.Hue, Slide(0, 359, hue, 1, v => { hue = v; Mixed(); })), (Lang.Themes.Strength, Slide(0, 100, saturation, 1, v => { saturation = v; Mixed(); })), (Lang.Themes.Brightness, Slide(0, 100, value, 1, v => { value = v; Mixed(); })), (Lang.Themes.Code, code));
    }

    static Slider Slide(double from, double to, double now, double step, Action<double> changed)
    {
        Slider slider = new() { Minimum = from, Maximum = to, Value = now, TickFrequency = step, IsSnapToTickEnabled = true, Width = 220, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        slider.ValueChanged += (_, e) => changed(e.NewValue);
        return slider;
    }

    static string FileName(string name) => string.Concat(name.Trim().Split(Path.GetInvalidFileNameChars())) + ".json";

    void Save()
    {
        string name = theme.Name.Trim();
        if (name.Length == 0 || name is "system" or "light" or "dark") { Shell.Say(Lang.Themes.NameFirst); return; }
        theme = theme with { Name = name };
        Files.Write(Path.Combine(Library.Home.Themes, FileName(name)), Json.Text(theme));
        Library.Settings = Library.Settings with { Theme = name };
        Shell.Paint();
        Shell.Back();
    }

    async void Export()
    {
        IStorageFile? file = await Shell.StorageProvider.SaveFilePickerAsync(new() { Title = Lang.Themes.SaveTitle, SuggestedFileName = FileName(theme.Name), DefaultExtension = "json" });
        if (file == null) return;
        await using Stream stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(Json.Text(theme)));
    }

    async void Import()
    {
        IReadOnlyList<IStorageFile> files = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Themes.PickTitle, FileTypeFilter = [new(Lang.Themes.Files) { Patterns = ["*.json"] }] });
        if (files.Count == 0) return;
        try
        {
            await using Stream stream = await files[0].OpenReadAsync();
            using StreamReader reader = new(stream);
            char[] room = new char[64 << 10];
            int length = await reader.ReadBlockAsync(room);
            Theme other = Json.Read(new string(room, 0, length), Json.Default.Theme);
            Set(other.Complete(out _) with { Name = other.Name.Length is > 0 and <= 40 ? other.Name : Lang.Themes.Unnamed });
        }
        catch (Exception ex) when (ex is Problem or IOException or UnauthorizedAccessException) { Shell.Say(ex.Message); }
    }
}
