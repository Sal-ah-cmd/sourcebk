using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Simple;

namespace SourceBK;

/// <summary>Turns a theme into colors, sizes and shapes. Controls refer to them by name, so a change shows at once.</summary>
static class Look
{
    public static Theme Now { get; private set; } = Theme.Light;

    /// <summary>Colors that had to be moved to stay readable.</summary>
    public static List<string> Moved { get; private set; } = [];

    public static BindingBase Of(string key) => new DynamicResourceExtension(key);

    /// <summary>The theme a setting stands for: "system", "light", "dark" or the name of one of the user's own.</summary>
    public static Theme Named(string name, Home home, bool dark) => name switch
    {
        "light" => Theme.Light, "dark" => Theme.Dark, "system" => dark ? Theme.Dark : Theme.Light,
        _ => Own(home).FirstOrDefault(t => t.Name == name) ?? (dark ? Theme.Dark : Theme.Light),
    };

    public static List<Theme> Own(Home home)
    {
        List<Theme> all = [];
        if (Directory.Exists(home.Themes))
            foreach (string file in Directory.GetFiles(home.Themes, "*.json"))
                try { all.Add(Json.Read(File.ReadAllText(file), Json.Default.Theme)); }
                catch (Problem) { } // One bad file must not hide the rest.
        return all;
    }

    public static void Apply(Application app, Theme theme)
    {
        Now = theme.Complete(out List<string> moved);
        Moved = moved;
        Dictionary<string, Rgb> c = Now.Colors.ToDictionary(p => p.Key, p => Rgb.Parse(p.Value));
        if (Now.Accent && app.PlatformSettings?.GetColorValues().AccentColor1 is { } accent) c["main"] = new(accent.R, accent.G, accent.B);
        Rgb back = c["background"], text = c["text"], main = c["main"], line = c["lines"], quiet = c["quiet"];
        Rgb onMain = Theme.OnMain(main);
        bool dark = back.Contrast(new(255, 255, 255)) > back.Contrast(new(0, 0, 0));
        Rgb raise = dark ? back.Mix(text, 0.07) : back, edge = line.Mix(quiet, 0.18);
        ResourceDictionary all = [];
        void Brush(Rgb color, params string[] keys) { foreach (string key in keys) all[key] = new ImmutableSolidColorBrush(Color.FromRgb(color.R, color.G, color.B)); }
        Brush(back, "Back", "ThemeBackgroundBrush");
        Brush(c["panels"], "Panel", "ThemeControlMidBrush");
        Brush(text, "Text", "ThemeForegroundBrush", "ThemeControlVeryHighBrush");
        Brush(quiet, "Quiet", "ThemeForegroundLowBrush", "ThemeBorderHighBrush", "ThemeControlHighBrush");
        Brush(main, "Main", "HighlightBrush", "HighlightBrush2", "ThemeAccentBrush");
        Brush(main.Mix(onMain, 0.1), "MainHover");
        Brush(onMain, "OnMain", "HighlightForegroundBrush");
        Brush(back.Mix(main, 0.14), "Soft");
        Brush(line, "Line", "ThemeBorderLowBrush");
        Brush(edge, "Edge", "ThemeBorderMidBrush", "ThemeControlMidHighBrush");
        Brush(raise, "Raise");
        Brush(raise.Mix(text, 0.05), "Hover", "ThemeAccentBrush4", "ThemeControlHighlightLowBrush");
        Brush(raise.Mix(text, 0.11), "Press", "ThemeAccentBrush3", "ThemeAccentBrush2", "ThemeControlHighlightMidBrush");
        Brush(c["good"], "Good");
        Brush(c["problem"], "Problem", "ErrorBrush");
        Brush(text, "SoftText");
        Brush(c["problem"], "SoftProblem");
        Brush(edge, "HoverEdge");
        // The parts of the bar on the storage page. Build files have the main color, because those can be cleared.
        Brush(dark ? new(0x7C, 0x8A, 0xE0) : new(0x3F, 0x4B, 0x9B), "SharePrograms");
        Brush(dark ? new(0x4F, 0xA8, 0x93) : new(0x2E, 0x72, 0x64), "ShareSource");
        Brush(dark ? new(0xC0, 0x8A, 0x55) : new(0x8B, 0x5A, 0x30), "ShareTools");
        // Someone who needs Windows' high contrast colors gets exactly those, and lines around everything that can be pressed.
        if (HighContrast.Now is { } own)
        {
            Brush(own.Back, "Back", "Panel", "ThemeBackgroundBrush", "ThemeControlMidBrush");
            Brush(own.Text, "Text", "Quiet", "Line", "Edge", "Good", "Problem", "ErrorBrush", "ShareSource", "ThemeForegroundBrush", "ThemeControlVeryHighBrush", "ThemeForegroundLowBrush", "ThemeBorderHighBrush", "ThemeControlHighBrush",
                "ThemeBorderLowBrush", "ThemeBorderMidBrush", "ThemeControlMidHighBrush");
            Brush(own.Picked, "Main", "MainHover", "Soft", "HoverEdge", "HighlightBrush", "HighlightBrush2", "ThemeAccentBrush");
            Brush(own.OnPicked, "OnMain", "SoftText", "SoftProblem", "HighlightForegroundBrush");
            Brush(own.Back, "Raise", "Hover", "Press", "ThemeAccentBrush4", "ThemeControlHighlightLowBrush", "ThemeAccentBrush3", "ThemeAccentBrush2", "ThemeControlHighlightMidBrush");
            Brush(own.Link, "SharePrograms");
            Brush(own.Off, "ShareTools");
            dark = own.Back.Contrast(new(255, 255, 255)) > own.Back.Contrast(new(0, 0, 0));
        }
        double size = Now.TextSize!.Value / 100.0, room = Now.Spacing switch { "compact" => 0.75, "roomy" => 1.3, _ => 1 };
        all["Small"] = 12.5 * size;
        all["Normal"] = all["FontSizeNormal"] = 14 * size;
        all["Large"] = 16 * size;
        all["Title"] = 21 * size;
        foreach (int gap in new[] { 2, 4, 8, 12, 16, 24 }) all[$"Gap{gap}"] = Math.Round(gap * room);
        all["Page"] = new Thickness(Math.Round(28 * room), Math.Round(22 * room));
        all["Foot"] = new Thickness(Math.Round(28 * room), Math.Round(14 * room));
        all["ButtonPad"] = new Thickness(Math.Round(14 * room), Math.Round(7 * room));
        all["FieldPad"] = new Thickness(11, Math.Round(7 * room));
        all["CardPad"] = new Thickness(Math.Round(18 * room), Math.Round(14 * room));
        all["TightPad"] = new Thickness(Math.Round(14 * room), Math.Round(5 * room));
        all["SidePad"] = new Thickness(10, Math.Round(14 * room));
        all["SideWidth"] = Math.Round(170 * Math.Max(1, size));
        all["CardWidth"] = Math.Round(196 * Math.Max(1, size));
        all["CardHeight"] = Math.Round(176 * Math.Max(1, size) * Math.Max(1, room));
        all["Corner"] = new CornerRadius(Now.Corners!.Value);
        all["CornerIn"] = new CornerRadius(Math.Max(0, Now.Corners.Value - 3));
        all["CornerCard"] = new CornerRadius(Now.Corners.Value * 1.4);
        all["Font"] = all["ContentControlThemeFontFamily"] = Now.Font is { Length: > 0 } font ? new FontFamily(font) : FontFamily.Default;
        all["ScrollBarThickness"] = 12.0;
        app.Resources = all;
        app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light; // Also colors the window's title bar.
    }

    static Style Style(Func<Selector?, Selector> where, params (AvaloniaProperty Property, object? Value)[] values)
    {
        Style style = new(where);
        foreach ((AvaloniaProperty property, object? value) in values) style.Setters.Add(new Setter(property, value));
        return style;
    }

    /// <summary>How buttons, switches and fields look. On top of Avalonia's plain theme, which supplies the rest.</summary>
    public static void Install(Application app)
    {
        app.Styles.Add(new SimpleTheme());
        void Add(Func<Selector?, Selector> where, params (AvaloniaProperty, object?)[] values) => app.Styles.Add(Style(where, values));
        static Selector Face(Selector button) => button.Template().OfType<ContentPresenter>();

        Add(x => x.OfType<Window>(), (Window.BackgroundProperty, Of("Back")), (Window.ForegroundProperty, Of("Text")), (Window.FontSizeProperty, Of("Normal")), (Window.FontFamilyProperty, Of("Font")));
        Add(x => x.OfType<Button>(), (Button.BackgroundProperty, Of("Raise")), (Button.BorderBrushProperty, Of("Edge")), (Button.PaddingProperty, Of("ButtonPad")), (Button.CornerRadiusProperty, Of("Corner")),
            (Button.ForegroundProperty, Of("Text")), (Button.FontSizeProperty, Of("Normal")), (Button.VerticalAlignmentProperty, VerticalAlignment.Center));
        Add(x => Face(x.OfType<Button>().Class(":pointerover")), (ContentPresenter.BackgroundProperty, Of("Hover")), (ContentPresenter.BorderBrushProperty, Of("HoverEdge")));
        Add(x => Face(x.OfType<Button>().Class(":pressed")), (ContentPresenter.BackgroundProperty, Of("Press")));
        Add(x => x.OfType<Button>().Class("main"), (Button.BackgroundProperty, Of("Main")), (Button.BorderBrushProperty, Of("Main")), (Button.ForegroundProperty, Of("OnMain")), (Button.FontWeightProperty, FontWeight.SemiBold));
        Add(x => Face(x.OfType<Button>().Class("main").Class(":pointerover")), (ContentPresenter.BackgroundProperty, Of("MainHover")), (ContentPresenter.BorderBrushProperty, Of("MainHover")));
        Add(x => x.OfType<Button>().Class("link"), (Button.BackgroundProperty, Brushes.Transparent), (Button.BorderThicknessProperty, new Thickness(0)), (Button.PaddingProperty, new Thickness(0)), (Button.CursorProperty, new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)));
        Add(x => Face(x.OfType<Button>().Class("link").Class(":pointerover")), (ContentPresenter.BackgroundProperty, Brushes.Transparent));
        Add(x => x.OfType<Button>().Class("row"), (Button.BackgroundProperty, Brushes.Transparent), (Button.BorderThicknessProperty, new Thickness(0)), (Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
            (Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), (Button.PaddingProperty, Of("CardPad")), (Button.CornerRadiusProperty, new CornerRadius(0)));

        Add(x => x.OfType<Button>().Class("tight"), (Button.BackgroundProperty, Brushes.Transparent), (Button.BorderThicknessProperty, new Thickness(0)), (Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
            (Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), (Button.PaddingProperty, Of("TightPad")), (Button.CornerRadiusProperty, new CornerRadius(0)));
        Add(x => x.OfType<Button>().Class("card"), (Button.BackgroundProperty, Of("Back")), (Button.BorderBrushProperty, Of("Line")), (Button.WidthProperty, Of("CardWidth")), (Button.HeightProperty, Of("CardHeight")), (Button.PaddingProperty, new Thickness(14)),
            (Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), (Button.VerticalContentAlignmentProperty, VerticalAlignment.Stretch), (Button.CornerRadiusProperty, Of("CornerCard")));

        // The pages at the left, and the kinds of software on the library page.
        Add(x => x.OfType<Button>().Class("tab"), (Button.BackgroundProperty, Brushes.Transparent), (Button.BorderThicknessProperty, new Thickness(0)), (Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
            (Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), (Button.ForegroundProperty, Of("Quiet")), (Button.PaddingProperty, new Thickness(12, 8)));
        Add(x => x.OfType<Button>().Class("tab").Class("here"), (Button.BackgroundProperty, Of("Soft")), (Button.ForegroundProperty, Of("SoftText")), (Button.FontWeightProperty, FontWeight.SemiBold));
        Add(x => Face(x.OfType<Button>().Class("tab").Class("here").Class(":pointerover")), (ContentPresenter.BackgroundProperty, Of("Soft")));
        // The tabs of a program's page: only words, and a line below the one that's open.
        Add(x => x.OfType<Button>().Class("sub"), (Button.BackgroundProperty, Brushes.Transparent), (Button.BorderThicknessProperty, new Thickness(0, 0, 0, 3)), (Button.BorderBrushProperty, Brushes.Transparent), (Button.CornerRadiusProperty, new CornerRadius(0)),
            (Button.ForegroundProperty, Of("Quiet")), (Button.PaddingProperty, new Thickness(12, 7, 12, 6)));
        Add(x => Face(x.OfType<Button>().Class("sub").Class(":pointerover")), (ContentPresenter.BorderBrushProperty, Brushes.Transparent));
        Add(x => x.OfType<Button>().Class("sub").Class("here"), (Button.BorderBrushProperty, Of("Main")), (Button.ForegroundProperty, Of("Text")), (Button.FontWeightProperty, FontWeight.SemiBold));
        Add(x => Face(x.OfType<Button>().Class("sub").Class("here").Class(":pointerover")), (ContentPresenter.BorderBrushProperty, Of("Main")));
        Add(x => x.OfType<Button>().Class("chip"), (Button.CornerRadiusProperty, new CornerRadius(20)), (Button.PaddingProperty, new Thickness(14, 5)), (Button.ForegroundProperty, Of("Quiet")));
        Add(x => x.OfType<Button>().Class("chip").Class("here"), (Button.BackgroundProperty, Of("Text")), (Button.BorderBrushProperty, Of("Text")), (Button.ForegroundProperty, Of("Back")));
        Add(x => Face(x.OfType<Button>().Class("chip").Class("here").Class(":pointerover")), (ContentPresenter.BackgroundProperty, Of("Text")));

        Add(x => x.OfType<MenuFlyoutPresenter>(), (MenuFlyoutPresenter.BackgroundProperty, Of("Back")), (MenuFlyoutPresenter.BorderBrushProperty, Of("Edge")), (MenuFlyoutPresenter.BorderThicknessProperty, new Thickness(1)), (MenuFlyoutPresenter.PaddingProperty, new Thickness(4)));
        Add(x => x.OfType<MenuItem>(), (MenuItem.PaddingProperty, new Thickness(10, 7)), (MenuItem.FontSizeProperty, Of("Normal")), (MenuItem.ForegroundProperty, Of("Text")));

        Add(x => x.OfType<TextBox>(), (TextBox.BackgroundProperty, Of("Raise")), (TextBox.BorderBrushProperty, Of("Edge")), (TextBox.PaddingProperty, Of("FieldPad")), (TextBox.CornerRadiusProperty, Of("Corner")), (TextBox.FontSizeProperty, Of("Normal")));
        Add(x => x.OfType<TextBox>().Class(":focus").Template().OfType<Border>().Name("border"), (Border.BorderBrushProperty, Of("Main")));
        Add(x => x.OfType<ComboBox>(), (ComboBox.BackgroundProperty, Of("Raise")), (ComboBox.BorderBrushProperty, Of("Edge")), (ComboBox.PaddingProperty, new Thickness(11, 6, 26, 6)), (ComboBox.CornerRadiusProperty, Of("Corner")), (ComboBox.FontSizeProperty, Of("Normal")));
        Add(x => x.OfType<ComboBoxItem>(), (ComboBoxItem.PaddingProperty, new Thickness(11, 6)));

        // A switch: a track with a square knob.
        FuncControlTemplate<ToggleButton> track = new((_, _) => new Border
        {
            Name = "track", Width = 38, Height = 20, BorderThickness = new(1), [!Border.CornerRadiusProperty] = Of("Corner"),
            Child = new Border { Name = "knob", Width = 12, Height = 12, Margin = new(3, 0), VerticalAlignment = VerticalAlignment.Center, [!Border.CornerRadiusProperty] = Of("CornerIn") },
        });
        Add(x => x.OfType<ToggleButton>().Class("switch"), (ToggleButton.TemplateProperty, track), (ToggleButton.VerticalAlignmentProperty, VerticalAlignment.Center));
        Add(x => x.OfType<ToggleButton>().Class("switch").Template().OfType<Border>().Name("track"), (Border.BackgroundProperty, Of("Raise")), (Border.BorderBrushProperty, Of("Quiet")));
        Add(x => x.OfType<ToggleButton>().Class("switch").Template().OfType<Border>().Name("knob"), (Border.BackgroundProperty, Of("Quiet")), (Border.HorizontalAlignmentProperty, HorizontalAlignment.Left));
        Add(x => x.OfType<ToggleButton>().Class("switch").Class(":checked").Template().OfType<Border>().Name("track"), (Border.BackgroundProperty, Of("Main")), (Border.BorderBrushProperty, Of("Main")));
        Add(x => x.OfType<ToggleButton>().Class("switch").Class(":checked").Template().OfType<Border>().Name("knob"), (Border.BackgroundProperty, Of("OnMain")), (Border.HorizontalAlignmentProperty, HorizontalAlignment.Right));

        // A tick, for what goes and what stays.
        FuncControlTemplate<CheckBox> box = new((_, _) => new Border
        {
            Name = "box", Width = 20, Height = 20, BorderThickness = new(1), [!Border.CornerRadiusProperty] = Of("CornerIn"),
            Child = new Avalonia.Controls.Shapes.Path { Name = "mark", Data = Geometry.Parse("M 4,9.5 L 7.8,13 L 14,5.5"), StrokeThickness = 2, [!Avalonia.Controls.Shapes.Shape.StrokeProperty] = Of("OnMain") },
        });
        Add(x => x.OfType<CheckBox>(), (CheckBox.TemplateProperty, box), (CheckBox.VerticalAlignmentProperty, VerticalAlignment.Center));
        Add(x => x.OfType<CheckBox>().Template().OfType<Border>().Name("box"), (Border.BackgroundProperty, Of("Raise")), (Border.BorderBrushProperty, Of("Quiet")));
        Add(x => x.OfType<CheckBox>().Template().OfType<Avalonia.Controls.Shapes.Path>().Name("mark"), (Visual.IsVisibleProperty, false));
        Add(x => x.OfType<CheckBox>().Class(":checked").Template().OfType<Border>().Name("box"), (Border.BackgroundProperty, Of("Main")), (Border.BorderBrushProperty, Of("Main")));
        Add(x => x.OfType<CheckBox>().Class(":checked").Template().OfType<Avalonia.Controls.Shapes.Path>().Name("mark"), (Visual.IsVisibleProperty, true));
        Add(x => x.OfType<CheckBox>().Class(":disabled"), (Visual.OpacityProperty, 0.45));

        // One of a few choices, side by side.
        FuncControlTemplate<RadioButton> part = new((_, _) => new ContentPresenter
        {
            Name = "part", [!ContentPresenter.PaddingProperty] = Of("ButtonPad"), [!ContentPresenter.ContentProperty] = new TemplateBinding(ContentControl.ContentProperty),
            [!ContentPresenter.CornerRadiusProperty] = Of("CornerIn"),
        });
        Add(x => x.OfType<RadioButton>().Class("part"), (RadioButton.TemplateProperty, part), (RadioButton.FontSizeProperty, Of("Normal")), (RadioButton.ForegroundProperty, Of("Quiet")));
        Add(x => x.OfType<RadioButton>().Class("part").Template().OfType<ContentPresenter>(), (ContentPresenter.BackgroundProperty, Brushes.Transparent));
        Add(x => x.OfType<RadioButton>().Class("part").Class(":pointerover").Template().OfType<ContentPresenter>(), (ContentPresenter.BackgroundProperty, Of("Hover")));
        Add(x => x.OfType<RadioButton>().Class("part").Class(":checked"), (RadioButton.ForegroundProperty, Of("OnMain")), (RadioButton.FontWeightProperty, FontWeight.SemiBold));
        Add(x => x.OfType<RadioButton>().Class("part").Class(":checked").Template().OfType<ContentPresenter>(), (ContentPresenter.BackgroundProperty, Of("Main")));
    }
}
