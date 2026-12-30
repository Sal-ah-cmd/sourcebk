using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace SourceBK;

/// <summary>All categories: their order, their colors, and which ones show.</summary>
sealed class CategoriesPage : Page
{
    public override string Title => Lang.Sorting.All;

    /// <summary>A small square in the color of a category, or null if it has none.</summary>
    public static Border? Mark(IReadOnlyList<CategoryLook> looks, string name, double size = 12) =>
        Categories.Colors.FirstOrDefault(c => c.Name == Categories.Look(looks, name)?.Color).Value is { } color ? Square(color, size) : null;

    static Border Square(string? color, double size) => new()
    {
        Width = size, Height = size, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, BorderThickness = new(1), [!Border.CornerRadiusProperty] = Look.Of("CornerIn"),
        Background = color == null ? null : new SolidColorBrush(Color.Parse(color)), [!Border.BorderBrushProperty] = Look.Of(color == null ? "Quiet" : "Edge"),
    };

    public override Control Body()
    {
        List<string> all = Library.AllCategories();
        List<CategoryLook> looks = Library.Settings.Categories;
        Dictionary<string, int> used = Shelf.Categories(Shell.Shelved()).ToDictionary(c => c.Name, c => c.Count, StringComparer.OrdinalIgnoreCase);
        List<Control> rows = [];
        for (int i = 0; i < all.Count; i++)
        {
            string name = all[i];
            CategoryLook look = Categories.Look(looks, name) ?? new();
            int programs = used.GetValueOrDefault(name);
            Button up = Small("↑", Lang.Sorting.Up, () => Library.Shift(name, true)), down = Small("↓", Lang.Sorting.Down, () => Library.Shift(name, false));
            (up.IsEnabled, down.IsEnabled) = (i > 0, i < all.Count - 1);
            Button? rename = programs == 0 ? null : Ui.Button(Lang.Sorting.Rename, () => Shell.Open(new RenamePage(name, false)), "link");
            if (rename != null) AutomationProperties.SetName(rename, Lang.Sorting.For(Lang.Sorting.Rename, name));
            rows.Add(Ui.Sides(Ui.Beside(Paint(name, look), Ui.Column(2, Ui.Text(name, look.Hidden ? "Quiet" : "Text", bold: true), Ui.Quiet(programs == 0 ? Lang.Sorting.NotUsed : Lang.Sorting.Used(programs), "Small"))),
                Ui.Row(8, rename, up, down, Ui.Switch(Lang.Sorting.Shown(name), !look.Hidden, on => Change(() => Library.Show(name, l => l with { Hidden = !on }))))));

            Button Small(string sign, string what, Action go)
            {
                Button button = Ui.Button(sign, () => Change(go));
                AutomationProperties.SetName(button, Lang.Sorting.For(what, name));
                return button;
            }
        }
        return Ui.Column(16, Ui.Quiet(Lang.Sorting.AllAbout), Ui.Rows(rows), looks.Count == 0 ? null : Ui.Flow(Ui.Button(Lang.Sorting.Reset, () => Change(Library.ResetCategories))));
    }

    void Change(Action change)
    {
        change();
        Redraw();
    }

    /// <summary>The color of a category, and a menu to give it another.</summary>
    Button Paint(string name, CategoryLook look)
    {
        MenuFlyout menu = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
        foreach ((string color, string value) in Categories.Colors.Prepend(("", "")))
        {
            MenuItem line = new() { Header = color.Length == 0 ? Lang.Sorting.NoColor : Lang.Sorting.Named(color), Icon = Square(value.Length == 0 ? null : value, 12) };
            line.Click += (_, _) => Change(() => Library.Show(name, l => l with { Color = color.Length == 0 ? null : color }));
            menu.Items.Add(line);
        }
        string? now = Categories.Colors.FirstOrDefault(c => c.Name == look.Color).Value;
        Button button = new() { Content = Square(now, 16), Flyout = menu, Padding = new Thickness(8) };
        AutomationProperties.SetName(button, Lang.Sorting.For(Lang.Sorting.Color, name));
        AutomationProperties.SetItemStatus(button, now == null ? Lang.Sorting.NoColor : Lang.Sorting.Named(look.Color!));
        return button;
    }
}

/// <summary>Another name for a category or a tag, for all programs that have it.</summary>
sealed class RenamePage : Page
{
    readonly string name;
    readonly bool tag;
    readonly TextBox box = new() { MinWidth = 240, MaxLength = 40 };

    public RenamePage(string name, bool tag)
    {
        (this.name, this.tag) = (name, tag);
        AutomationProperties.SetName(box, Lang.Sorting.Rename);
        box.Text = name;
    }

    public override string Title => tag ? Lang.Sorting.RenameTag : Lang.Sorting.RenameThis;

    public override void Opened()
    {
        Shell.Focus(box, name.Length);
        box.SelectAll();
    }

    /// <summary>Nothing on here changes by itself, and someone is typing.</summary>
    public override void Changed() { }

    public override Control Body()
    {
        (box.Parent as Panel)?.Children.Remove(box);
        Button go = Ui.Button(Lang.Sorting.Rename, Go, "main");
        go.IsDefault = true;
        return Ui.Column(16, Ui.Sides(box, go), Ui.Quiet(Lang.Sorting.Same));
    }

    async void Go()
    {
        int programs = 0;
        string to = box.Text ?? "";
        if (!await Shell.Try(() => programs = Library.Rename(name, to, tag))) return;
        Shell.Back();
        Shell.Say(Lang.Sorting.Renamed(name, to.Trim(), programs), true);
    }
}
