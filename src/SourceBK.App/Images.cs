using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace SourceBK;

/// <summary>Reads pictures of the user's, and shows icons.</summary>
static class Images
{
    static readonly Dictionary<string, Bitmap?> Known = [];

    /// <summary>What can be made into an icon.</summary>
    public static readonly string[] Kinds = [".png", ".jpg", ".jpeg", ".webp", ".bmp", ".ico"];
    public static bool Fits(string file) => Kinds.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

    /// <summary>An icon file made from any picture. One that is an icon already stays the way its maker made it.</summary>
    public static byte[] Icon(string file)
    {
        if (!Fits(file) || !File.Exists(file)) throw new Problem(Lang.Own.NotAPicture);
        if (new FileInfo(file).Length > 64 << 20) throw new Problem(Lang.Own.TooLarge);
        byte[] data = File.ReadAllBytes(file);
        if (Path.GetExtension(file).Equals(".ico", StringComparison.OrdinalIgnoreCase)) { _ = Icons.Read(data); return data; }
        using SKData all = SKData.CreateCopy(data);
        using SKCodec? codec = SKCodec.Create(all);
        if (codec == null) throw new Problem(Lang.Own.NotAPicture);
        // The size is known before anything is unpacked. A small file can claim to be a huge picture.
        SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        if (info.Width < 1 || info.Height < 1) throw new Problem(Lang.Own.NotAPicture);
        if ((long)info.Width * info.Height > 100_000_000) throw new Problem(Lang.Own.TooLarge);
        byte[] pixels = new byte[info.Width * info.Height * 4];
        unsafe
        {
            fixed (byte* to = pixels)
                if (codec.GetPixels(info, (nint)to) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) throw new Problem(Lang.Own.NotAPicture);
        }
        return Icons.From(new Picture(info.Width, info.Height, pixels).Turned((int)codec.EncodedOrigin));
    }

    /// <summary>An icon file as a picture to show. Kept, because the library asks for the same ones all the time.</summary>
    static Bitmap? Of(string file)
    {
        string key = $"{file}|{File.GetLastWriteTimeUtc(file).Ticks}"; // Another version can have another one in the same place.
        if (Known.TryGetValue(key, out Bitmap? there)) return there;
        if (Known.Count > 200) Known.Clear();
        try { return Known[key] = Shown(File.ReadAllBytes(file)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    static Bitmap? Shown(byte[] icon)
    {
        try { return Icons.Largest(icon) is { } png ? new Bitmap(new MemoryStream(png)) : null; }
        catch (Exception ex) when (ex is Problem or ArgumentException or InvalidOperationException) { return null; } // An icon that can't be drawn isn't worth more than the tile.
    }

    /// <summary>How many times larger that's drawn than it's shown, for screens with small pixels.</summary>
    public const float Sharp = 2;

    /// <summary>Some text in a font that's only a file so far. It's drawn in the color of the text around it. Null if the font can't be drawn.</summary>
    public static Bitmap? Written(string file, string text, float size)
    {
        using SKTypeface? face = File.Exists(file) ? SKTypeface.FromFile(file) : null;
        if (face == null || text.Length == 0) return null;
        if (text.Length > 200) text = text[..200];
        using SKFont font = new(face, size * Sharp) { Subpixel = true, Edging = SKFontEdging.Antialias };
        using SKPaint paint = new() { Color = Avalonia.Application.Current?.FindResource("Text") is ISolidColorBrush { Color: var c } ? new(c.R, c.G, c.B, c.A) : SKColors.Gray, IsAntialias = true };
        SKFontMetrics about = font.Metrics;
        int width = (int)Math.Clamp(Math.Ceiling(font.MeasureText(text)) + 8, 1, 4000), height = (int)Math.Clamp(Math.Ceiling(about.Descent - about.Ascent) + 4, 1, 400);
        using SKSurface surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        surface.Canvas.DrawText(text, 2, 2 - about.Ascent, font, paint);
        using SKImage picture = surface.Snapshot();
        using SKPixmap pixels = picture.PeekPixels();
        return new Bitmap(Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul, pixels.GetPixels(), new(width, height), new(96, 96), pixels.RowBytes);
    }

    static Image Show(Bitmap picture, double size)
    {
        Image image = new() { Source = picture, Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
        return image;
    }

    /// <summary>The picture that stands for a program: the user's own icon, or else its pixel tile.</summary>
    public static Control For(Entry entry, double size) => (Own.Icon(entry) ?? Web.Mark(entry)) is { } own && Of(own) is { } picture ? Show(picture, size) : new Tile(entry.Recipe, size);

    /// <summary>The user's own, also if it isn't used now. Null if there's none.</summary>
    public static Control? Yours(Entry entry, double size) =>
        (Own.Icon(entry) ?? (Own.Spare(entry) is { } spare ? Own.PathOf(entry, spare) : null)) is { } file && Of(file) is { } picture ? Show(picture, size) : null;

    /// <summary>The icon a program was built with, or its pixel tile if it has none.</summary>
    public static Control Original(Entry entry, double size) =>
        Web.Mark(entry) is { } page && Of(page) is { } own ? Show(own, size) : entry.Installed?.Start is { } start && Executable.Icon(Own.Original(entry.Folder.App, start)) is { } icon && Shown(icon) is { } picture ? Show(picture, size) : new Tile(entry.Recipe, size);
}
