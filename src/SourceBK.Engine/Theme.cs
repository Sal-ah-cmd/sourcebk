using System.Globalization;

namespace SourceBK;

/// <summary>A theme is a small text file. Anything it leaves out comes from the preset it starts from.</summary>
public sealed record Theme : IFormatted
{
    public int Format { get; set; } = Json.Newest;
    public string Name { get; set; } = "";
    public string From { get; set; } = "light";
    public Dictionary<string, string> Colors { get; set; } = [];
    public int? Corners { get; set; }
    public string? Spacing { get; set; }
    public int? TextSize { get; set; }
    public string? Font { get; set; }
    public string? Progress { get; set; }

    /// <summary>Use Windows' own accent color as the main one.</summary>
    public bool Accent { get; set; }

    public static readonly string[] Keys = ["background", "panels", "text", "quiet", "main", "lines", "good", "problem"];

    public static readonly Theme Light = new()
    {
        Name = "Light", From = "light", Corners = 5, Spacing = "normal", TextSize = 100, Font = "", Progress = "pixels",
        Colors = new() { ["background"] = "#FFFFFF", ["panels"] = "#F5F6F9", ["text"] = "#23253A", ["quiet"] = "#5F637B", ["main"] = "#EF6351", ["lines"] = "#DDE0E8", ["good"] = "#2F7A4D", ["problem"] = "#B0341F" },
    };

    public static readonly Theme Dark = new()
    {
        Name = "Dark", From = "dark", Corners = 5, Spacing = "normal", TextSize = 100, Font = "", Progress = "pixels",
        Colors = new() { ["background"] = "#1E1F2E", ["panels"] = "#191A27", ["text"] = "#EDF2F4", ["quiet"] = "#A3A8BD", ["main"] = "#EF6351", ["lines"] = "#34374D", ["good"] = "#7FD1A0", ["problem"] = "#FF9A8B" },
    };

    /// <summary>Fills in what's missing and moves every text color just far enough to be readable.</summary>
    public Theme Complete(out List<string> moved)
    {
        Theme start = From == "dark" ? Dark : Light;
        Dictionary<string, string> colors = new(start.Colors);
        foreach (string key in Keys)
            if (Colors.TryGetValue(key, out string? value) && Rgb.TryParse(value, out _)) colors[key] = value;
        moved = [];
        Rgb back = Rgb.Parse(colors["background"]), panel = Rgb.Parse(colors["panels"]);
        foreach (string key in new[] { "text", "quiet", "good", "problem" })
        {
            Rgb was = Rgb.Parse(colors[key]), now = was.Readable(back, panel);
            if (now == was) continue;
            colors[key] = now.ToString();
            moved.Add(key);
        }
        return this with
        {
            Colors = colors, Corners = Math.Clamp(Corners ?? start.Corners!.Value, 0, 16), Spacing = Spacing is "compact" or "roomy" ? Spacing : "normal",
            TextSize = Math.Clamp(TextSize ?? 100, 90, 140), Font = Font ?? "", Progress = Progress == "smooth" ? "smooth" : "pixels",
        };
    }

    /// <summary>Dark or white text, whichever reads better on the main color.</summary>
    public static Rgb OnMain(Rgb main)
    {
        Rgb white = new(255, 255, 255), dark = new(27, 28, 43);
        return main.Contrast(white) >= Math.Min(4.5, main.Contrast(dark)) ? white : dark;
    }
}

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static bool TryParse(string? text, out Rgb color)
    {
        color = default;
        if (text is not { Length: 7 } || text[0] != '#' || !uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, null, out uint v)) return false;
        color = new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static Rgb Parse(string text) => TryParse(text, out Rgb color) ? color : throw new Problem(Lang.Themes.NoColor(text));
    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    double Light()
    {
        static double Part(byte value) => value / 255.0 is var x && x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        return 0.2126 * Part(R) + 0.7152 * Part(G) + 0.0722 * Part(B);
    }

    public double Contrast(Rgb other)
    {
        double a = Light(), b = other.Light();
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    public Rgb Mix(Rgb other, double share) =>
        new((byte)Math.Round(R + (other.R - R) * share), (byte)Math.Round(G + (other.G - G) * share), (byte)Math.Round(B + (other.B - B) * share));

    /// <summary>This color, moved toward black or white until it reads at 4.5 to 1 on every one of the backgrounds.</summary>
    public Rgb Readable(params ReadOnlySpan<Rgb> backgrounds)
    {
        Rgb target = backgrounds[0].Light() < 0.18 ? new(255, 255, 255) : new(0, 0, 0), color = this;
        for (int step = 1; step <= 50; step++)
        {
            bool enough = true;
            foreach (Rgb back in backgrounds) enough &= color.Contrast(back) >= 4.5;
            if (enough) break;
            color = Mix(target, step / 50.0);
        }
        return color;
    }
}
