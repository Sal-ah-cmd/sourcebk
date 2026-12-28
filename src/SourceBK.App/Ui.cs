using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace SourceBK;

/// <summary>The few building blocks every page is made of.</summary>
static class Ui
{
    public static TextBlock Text(string text, string color = "Text", string size = "Normal", bool bold = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center,
        [!TextBlock.ForegroundProperty] = Look.Of(color), [!TextBlock.FontSizeProperty] = Look.Of(size),
    };

    public static TextBlock Quiet(string text, string size = "Normal") => Text(text, "Quiet", size);
    public static TextBlock Title(string text) => Text(text, size: "Title", bold: true);
    public static TextBlock Heading(string text) => Text(text, size: "Large", bold: true);

    public static StackPanel Column(int gap, params Control?[] children) => Stack(Orientation.Vertical, gap, children);
    public static StackPanel Row(int gap, params Control?[] children) => Stack(Orientation.Horizontal, gap, children);

    static StackPanel Stack(Orientation way, int gap, Control?[] children)
    {
        StackPanel panel = new() { Orientation = way, [!StackPanel.SpacingProperty] = Look.Of($"Gap{gap}") };
        foreach (Control? child in children) if (child != null) panel.Children.Add(child);
        return panel;
    }

    /// <summary>Buttons and the like that move to the next line when the window is narrow.</summary>
    public static WrapPanel Flow(params Control?[] children)
    {
        WrapPanel panel = new() { [!WrapPanel.ItemSpacingProperty] = Look.Of("Gap8"), [!WrapPanel.LineSpacingProperty] = Look.Of("Gap8") };
        foreach (Control? child in children) if (child != null) panel.Children.Add(child);
        return panel;
    }

    /// <summary>One thing that takes the room there is, and one at the right edge.</summary>
    public static Grid Sides(Control wide, Control? right)
    {
        Grid grid = new() { ColumnDefinitions = new("*,Auto"), [!Grid.ColumnSpacingProperty] = Look.Of("Gap16") };
        grid.Children.Add(wide);
        if (right == null) return grid;
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    /// <summary>A picture or switch, and text next to it that wraps when it gets tight.</summary>
    public static Grid Beside(Control small, Control text)
    {
        Grid grid = new() { ColumnDefinitions = new("Auto,*"), [!Grid.ColumnSpacingProperty] = Look.Of("Gap12"), VerticalAlignment = VerticalAlignment.Center };
        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 1);
        grid.Children.Add(small);
        grid.Children.Add(text);
        return grid;
    }

    public static Ends Ends(Control left, Control right) => new() { Children = { left, right } };

    /// <summary>A name on the left, what it's about on the right.</summary>
    public static Grid Fields(params (string Name, Control Value)[] fields)
    {
        Grid grid = new() { ColumnDefinitions = new("120,*"), [!Grid.RowSpacingProperty] = Look.Of("Gap8") };
        for (int i = 0; i < fields.Length; i++)
        {
            grid.RowDefinitions.Add(new(GridLength.Auto));
            TextBlock name = Quiet(fields[i].Name);
            name.VerticalAlignment = fields[i].Value is TextBlock or Panel ? VerticalAlignment.Top : VerticalAlignment.Center;
            Grid.SetRow(name, i);
            Grid.SetRow(fields[i].Value, i);
            Grid.SetColumn(fields[i].Value, 1);
            grid.Children.Add(name);
            grid.Children.Add(fields[i].Value);
        }
        return grid;
    }

    public static Button Button(string text, Action click, string kind = "")
    {
        Button button = new() { Content = text };
        if (kind.Length > 0) button.Classes.Add(kind);
        button.Click += (_, _) => click();
        return button;
    }

    public static Border Card(Control inside, string color = "Back", bool pad = true)
    {
        Border card = new()
        {
            Child = inside, BorderThickness = new(1), ClipToBounds = true,
            [!Border.BackgroundProperty] = Look.Of(color), [!Border.BorderBrushProperty] = Look.Of("Line"), [!Border.CornerRadiusProperty] = Look.Of("CornerCard"),
        };
        if (pad) card[!Border.PaddingProperty] = Look.Of("CardPad");
        return card;
    }

    /// <summary>A quiet box for an explanation or a problem.</summary>
    public static Border Note(params Control?[] inside) => Card(Column(8, inside), "Panel");

    public static Border Rule() => new() { Height = 1, [!Border.BackgroundProperty] = Look.Of("Line") };

    /// <summary>Rows with a thin line in between, in a card.</summary>
    public static Border Rows(IEnumerable<Control> rows)
    {
        StackPanel panel = new();
        foreach (Control row in rows)
        {
            if (panel.Children.Count > 0) panel.Children.Add(Rule());
            panel.Children.Add(row is Button ? row : new Border { Child = row, [!Border.PaddingProperty] = Look.Of("CardPad") });
        }
        return Card(panel, pad: false);
    }

    public static ToggleButton Switch(string name, bool on, Action<bool> changed)
    {
        ToggleButton button = new() { IsChecked = on, Classes = { "switch" } };
        AutomationProperties.SetName(button, name);
        button.IsCheckedChanged += (_, _) => changed(button.IsChecked == true);
        return button;
    }

    /// <summary>A setting: what it does, and the control that changes it.</summary>
    public static Grid Setting(string name, string? about, Control control)
    {
        if (control is not ToggleButton) AutomationProperties.SetName(control, name);
        control.VerticalAlignment = VerticalAlignment.Center;
        StackPanel text = Column(2, Text(name), about == null ? null : Quiet(about, "Small"));
        text.VerticalAlignment = VerticalAlignment.Center;
        return Sides(text, control);
    }

    public static Control Choice<T>(IReadOnlyList<(string Name, T Value)> options, T now, Action<T> pick)
    {
        StackPanel panel = new() { Orientation = Orientation.Horizontal };
        string group = Guid.NewGuid().ToString();
        foreach ((string name, T value) in options)
        {
            RadioButton part = new() { Content = name, GroupName = group, IsChecked = Equals(value, now), Classes = { "part" } };
            part.IsCheckedChanged += (_, _) => { if (part.IsChecked == true) pick(value); };
            panel.Children.Add(part);
        }
        return new Border
        {
            Child = panel, BorderThickness = new(1), Padding = new(1), HorizontalAlignment = HorizontalAlignment.Left,
            [!Border.BackgroundProperty] = Look.Of("Raise"), [!Border.BorderBrushProperty] = Look.Of("Edge"), [!Border.CornerRadiusProperty] = Look.Of("Corner"),
        };
    }

    public static ComboBox Dropdown<T>(IReadOnlyList<(string Name, T Value)> options, T now, Action<T> pick)
    {
        ComboBox box = new() { ItemsSource = options.Select(o => o.Name).ToList(), MinWidth = 150 };
        for (int i = 0; i < options.Count; i++) if (Equals(options[i].Value, now)) box.SelectedIndex = i;
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) pick(options[box.SelectedIndex].Value); };
        return box;
    }

    /// <summary>A dropdown that's only as wide as what's in it. Its first line says what it's for, so it needs no text next to it.</summary>
    public static ComboBox Small<T>(string name, IReadOnlyList<(string Name, T Value)> options, T now, Action<T> pick)
    {
        ComboBox box = Dropdown(options, now, pick);
        box.MinWidth = 0;
        box.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(box, name);
        return box;
    }

    /// <summary>A small button with a list of things to do. Null puts a line between them.</summary>
    public static Button Menu(string name, IEnumerable<(string Name, Action Do)?> items)
    {
        MenuFlyout menu = new() { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach ((string Name, Action Do)? item in items)
        {
            if (item is not { } one) { menu.Items.Add(new Separator()); continue; }
            MenuItem line = new() { Header = one.Name };
            line.Click += (_, _) => one.Do();
            menu.Items.Add(line);
        }
        Button button = new() { Content = "…", Flyout = menu };
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>How long something took.</summary>
    public static string Long(TimeSpan time) => time.TotalHours >= 1 ? Lang.Builds.Hours((int)time.TotalHours, time.Minutes) : time.TotalMinutes >= 1 ? Lang.Builds.Minutes((int)Math.Round(time.TotalMinutes)) : Lang.Builds.Seconds(Math.Max(1, (int)time.TotalSeconds));

    public static string Size(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : bytes >= 1L << 20 ? $"{bytes >> 20} MB" : bytes > 0 ? Lang.Common.LessThanMegabyte : Lang.Common.Nothing;

    /// <summary>A version as it's called in a sentence, or at the start of one.</summary>
    public static string Called(string version, bool start = true) => !Versions.IsCode(version) ? Versions.Pretty(version) : Lang.Common.CodeOf(Versions.Pretty(version), start);

    public static string Named(Entry entry, string version) => $"{entry.Recipe.Name} {Versions.Pretty(version)}";

    /// <summary>"today at 9:14 PM", "on December 20", in the user's own time.</summary>
    public static string When(DateTimeOffset time)
    {
        DateTime there = time.LocalDateTime, now = DateTime.Now;
        System.Globalization.CultureInfo us = System.Globalization.CultureInfo.InvariantCulture;
        return there.Date == now.Date ? Lang.Common.Today(there.ToString("h:mm tt", us)) : there.Date == now.Date.AddDays(-1) ? Lang.Common.Yesterday : Lang.Common.On(there.ToString(there.Year == now.Year ? "MMMM d" : "MMMM d, yyyy", us));
    }
}

/// <summary>Two things at opposite ends of a line. If there isn't room for both, the second goes below the first.</summary>
sealed class Ends : Panel
{
    const double Gap = 16;
    bool below;

    protected override Size MeasureOverride(Size room)
    {
        Children[0].Measure(Size.Infinity);
        Children[1].Measure(Size.Infinity);
        Size first = Children[0].DesiredSize, second = Children[1].DesiredSize;
        below = first.Width + Gap + second.Width > room.Width;
        if (!below) return new(double.IsInfinity(room.Width) ? first.Width + Gap + second.Width : room.Width, Math.Max(first.Height, second.Height));
        Children[0].Measure(room.WithHeight(double.PositiveInfinity));
        Children[1].Measure(room.WithHeight(double.PositiveInfinity));
        return new(room.Width, Children[0].DesiredSize.Height + 10 + Children[1].DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        Size first = Children[0].DesiredSize, second = Children[1].DesiredSize;
        Children[0].Arrange(new(0, below ? 0 : (size.Height - first.Height) / 2, Math.Min(size.Width, first.Width), first.Height));
        Children[1].Arrange(below ? new(0, first.Height + 10, Math.Min(size.Width, second.Width), second.Height) : new(size.Width - second.Width, (size.Height - second.Height) / 2, second.Width, second.Height));
        return size;
    }
}
