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

    public Sidebar(Action<Tab> go)
    {
        StackPanel panel = new() { [!StackPanel.SpacingProperty] = Look.Of("Gap4") };
        foreach (Tab tab in Enum.GetValues<Tab>())
        {
            TextBlock count = Ui.Text("", "Problem", bold: true);
            Button button = new() { Content = Ui.Sides(new TextBlock { Text = Lang.Pages.Name((int)tab), VerticalAlignment = VerticalAlignment.Center }, count), Classes = { "tab" } };
            AutomationProperties.SetName(button, Lang.Pages.Name((int)tab));
            button.Click += (_, _) => go(tab);
            items[tab] = (button, count);
            panel.Children.Add(button);
        }
        Child = new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        BorderThickness = new(0, 0, 1, 0);
        this[!BackgroundProperty] = Look.Of("Panel");
        this[!BorderBrushProperty] = Look.Of("Line");
        this[!PaddingProperty] = Look.Of("SidePad");
        this[!WidthProperty] = Look.Of("SideWidth");
    }

    public void Show(Tab here, int updates, int building)
    {
        foreach ((Tab tab, (Button button, TextBlock text)) in items)
        {
            int count = tab switch { Tab.Updates => updates, Tab.Building => building, _ => 0 };
            button.Classes.Set("here", tab == here);
            text[!TextBlock.ForegroundProperty] = Look.Of(tab == here ? "SoftProblem" : "Problem");
            text.Text = count > 0 ? count.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            AutomationProperties.SetItemStatus(button, Lang.Pages.Status(tab == here, count));
        }
    }
}
