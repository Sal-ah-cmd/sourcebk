using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;

namespace SourceBK;

/// <summary>A progress bar made of blocks. Below zero means that nobody knows how far it is.</summary>
sealed class PixelBar : Control
{
    static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<PixelBar, IBrush?>("Fill"), TrackProperty = AvaloniaProperty.Register<PixelBar, IBrush?>("Track");
    static readonly StyledProperty<double> PercentProperty = AvaloniaProperty.Register<PixelBar, double>("Percent");
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    int step;

    static PixelBar() => AffectsRender<PixelBar>(FillProperty, TrackProperty, PercentProperty);

    public PixelBar()
    {
        Height = 10;
        this[!FillProperty] = Look.Of("Main");
        this[!TrackProperty] = Look.Of("Line");
        timer.Tick += (_, _) => { step++; InvalidateVisual(); };
    }

    public double Percent
    {
        get => GetValue(PercentProperty);
        set
        {
            SetValue(PercentProperty, value);
            if (value < 0 && IsAttached) timer.Start(); else timer.Stop();
        }
    }

    bool IsAttached { get; set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        IsAttached = true;
        if (Percent < 0) timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        IsAttached = false;
        timer.Stop();
    }

    public override void Render(DrawingContext context)
    {
        IBrush fill = GetValue(FillProperty) ?? Brushes.Gray, track = GetValue(TrackProperty) ?? Brushes.LightGray;
        double width = Bounds.Width, height = Bounds.Height, percent = Percent;
        if (Look.Now.Progress == "smooth")
        {
            context.DrawRectangle(track, null, new RoundedRect(new(0, 0, width, height), height / 2));
            double part = percent < 0 ? 0.25 : Math.Clamp(percent / 100, 0, 1), at = percent < 0 ? step % 25 / 24.0 * 0.75 : 0;
            if (part > 0) context.DrawRectangle(fill, null, new RoundedRect(new(at * width, 0, Math.Max(height, part * width), height), height / 2));
            return;
        }
        int blocks = Math.Max(10, (int)(width / 13));
        double size = (width + 3) / blocks;
        for (int i = 0; i < blocks; i++)
        {
            bool on = percent < 0 ? (i - step % blocks + blocks) % blocks < 5 : (i + 0.5) / blocks < percent / 100;
            double left = Math.Round(i * size), right = Math.Round((i + 1) * size) - 3;
            context.FillRectangle(on ? fill : track, new(left, 0, right - left, height));
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    sealed class Peer(PixelBar bar) : ControlAutomationPeer(bar)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar;
        protected override string GetNameCore() => bar.Percent < 0 ? Lang.Common.Working : Lang.Common.Percent(bar.Percent);
    }
}

/// <summary>A small pixel picture for a program, chosen by what kind of program it is.</summary>
sealed class Tile : Control
{
    static readonly Dictionary<string, string[]> Pictures = new()
    {
        ["pencil"] = ["..........#.", ".........###", "........###.", ".......###..", "......###...", ".....###....", "....###.....", "...###......", "..oo#.......", "..oo........", ".#..........", "............"],
        ["cube"] = ["............", ".....##.....", "...##..##...", ".##......##.", ".#.##..##.#.", ".#...##...#.", ".#...oo...#.", ".#...oo...#.", ".##..oo..##.", "...##oo##...", ".....##.....", "............"],
        ["note"] = ["............", "....#######.", "....#######.", "....#.....#.", "....#.....#.", "....#.....#.", "....#.....#.", "..###...###.", ".####..####.", ".####..####.", "..oo....oo..", "............"],
        ["pad"] = ["............", "............", "..########..", ".##########.", ".##.####oo#.", ".#...###oo#.", ".##.##oo###.", ".#####oo###.", ".###....###.", ".##......##.", "............", "............"],
        ["letter"] = ["............", ".....##.....", "....####....", "....#..#....", "...##..##...", "...#....#...", "..########..", "..########..", ".##......##.", ".oo......oo.", ".oo......oo.", "............"],
        ["puzzle"] = ["............", "....oo......", "....oo......", ".#######....", ".#######....", ".########oo.", ".########oo.", ".#######....", ".#######....", ".###..##....", ".###..##....", "............"],
        ["tool"] = ["............", "..##...##...", ".##.....##..", ".##.....##..", ".####.####..", "..#######...", "....###.....", "....###.....", "....###.....", "....#o#.....", "....###.....", "............"],
    };

    static readonly Color[] Backs = [Color.Parse("#3D4C9A"), Color.Parse("#7A4A8E"), Color.Parse("#4F5A2E"), Color.Parse("#2E6390"), Color.Parse("#94485C"), Color.Parse("#8C5630"), Color.Parse("#35704B"), Color.Parse("#50566F")];

    readonly string[] picture;
    readonly IBrush back;

    public Tile(Recipe recipe, double size)
    {
        Width = Height = size;
        string about = string.Join(' ', [recipe.Kind, .. recipe.Category, .. recipe.Tags]).ToLowerInvariant();
        picture = Pictures[about.Contains("pixel") || about.Contains("graphics") ? "pencil" : about.Contains("model") || about.Contains("3d") ? "cube" : about.Contains("audio") ? "note" :
            about.Contains("game") ? "pad" : about.Contains("font") ? "letter" : about.Contains("extension") || about.Contains("add-on") ? "puzzle" : "tool"];
        int sum = 0;
        foreach (char c in recipe.Id) sum = sum * 31 + c & 0xFFFFFF; // The same color every time.
        back = new ImmutableSolidColorBrush(Backs[sum % Backs.Length]);
    }

    public override void Render(DrawingContext context)
    {
        double unit = Bounds.Width / 16;
        context.FillRectangle(back, new(unit, 0, 14 * unit, 16 * unit));
        context.FillRectangle(back, new(0, unit, 16 * unit, 14 * unit));
        IBrush light = new ImmutableSolidColorBrush(Color.Parse("#F3F5F8")), warm = new ImmutableSolidColorBrush(Color.Parse("#FFB3A6"));
        for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
                if (picture[y][x] != '.') context.FillRectangle(picture[y][x] == '#' ? light : warm, new((x + 2) * unit, (y + 2) * unit, unit + 0.4, unit + 0.4));
    }
}
