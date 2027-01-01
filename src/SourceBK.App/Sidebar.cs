using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace SourceBK;

enum Tab { Library, Projects, Updates, Building, Plugins, Settings }

/// <summary>The six pages at the left. It stays while pages come and go, so the keyboard doesn't lose its place.</summary>
sealed class Sidebar : Border
{
    readonly Dictionary<Tab, (Button Button, TextBlock Count)> items = [];

    readonly StackPanel groups = new() { Margin = new Thickness(12, 0, 0, 0), [!StackPanel.SpacingProperty] = Look.Of("Gap4") };
    readonly Action<string?> open;
    string[] named = [];

    /// <summary>"open" shows one of the user's own groups, or null to make another.</summary>
    public Sidebar(Action<Tab> go, Action<string?> open)
    {
        this.open = open;
        StackPanel panel = new() { [!StackPanel.SpacingProperty] = Look.Of("Gap4") };
        foreach (Tab tab in Enum.GetValues<Tab>())
        {
            TextBlock count = Ui.Text("", "Problem", bold: true);
            Button button = new() { Content = Ui.Sides(new TextBlock { Text = Lang.Pages.Name((int)tab), VerticalAlignment = VerticalAlignment.Center }, count), Classes = { "tab" } };
            AutomationProperties.SetName(button, Lang.Pages.Name((int)tab));
            button.Click += (_, _) => go(tab);
            items[tab] = (button, count);
            panel.Children.Add(button);
            if (tab == Tab.Library) panel.Children.Add(groups);
        }
        Child = new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        BorderThickness = new(0, 0, 1, 0);
        this[!BackgroundProperty] = Look.Of("Panel");
        this[!BorderBrushProperty] = Look.Of("Line");
        this[!PaddingProperty] = Look.Of("SidePad");
        this[!WidthProperty] = Look.Of("SideWidth");
    }

    /// <summary>The user's own groups, below the library that they're a part of. Only drawn again if there are others now.</summary>
    void Groups(List<Collection> all, string? group)
    {
        if (!named.SequenceEqual(all.Select(c => c.Name)))
        {
            named = [.. all.Select(c => c.Name)];
            groups.Children.Clear();
            foreach (string? name in named.Append(null))
            {
                Button button = new() { Content = new TextBlock { Text = name ?? Lang.Collections.New, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, Classes = { "tab" } };
                AutomationProperties.SetName(button, name ?? Lang.Collections.New);
                button.Click += (_, _) => open(name);
                groups.Children.Add(button);
            }
        }
        for (int i = 0; i < named.Length; i++)
        {
            bool on = named[i] == group;
            groups.Children[i].Classes.Set("here", on);
            AutomationProperties.SetItemStatus(groups.Children[i], Lang.Pages.Status(on, 0));
        }
    }

    public void Show(Tab here, int updates, int building, List<Collection> all, string? group)
    {
        groups.IsVisible = all.Count > 0;
        Groups(all, here == Tab.Library ? group : null);
        foreach ((Tab tab, (Button button, TextBlock text)) in items)
        {
            int count = tab switch { Tab.Updates => updates, Tab.Building => building, _ => 0 };
            button.Classes.Set("here", tab == here && (tab != Tab.Library || group == null));
            text[!TextBlock.ForegroundProperty] = Look.Of(tab == here ? "SoftProblem" : "Problem");
            text.Text = count > 0 ? count.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            AutomationProperties.SetItemStatus(button, Lang.Pages.Status(tab == here && (tab != Tab.Library || group == null), count));
        }
    }
}
