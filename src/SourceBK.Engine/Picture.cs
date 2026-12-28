using System.Buffers.Binary;
using System.IO.Compression;

namespace SourceBK;

/// <summary>A picture as plain pixels: blue, green, red and opacity, one byte each, from the top left.</summary>
public sealed record Picture(int Width, int Height, byte[] Pixels)
{
    /// <summary>Turned and mirrored the way a photo's own note about it says: 1 is as it is, 3 upside down, 6 and 8 on its sides.</summary>
    public Picture Turned(int how)
    {
        if (how is < 2 or > 8) return this;
        (int wide, int high) = how >= 5 ? (Height, Width) : (Width, Height);
        byte[] result = new byte[Pixels.Length];
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                (int fx, int fy) = how switch { 2 => (Width - 1 - x, y), 3 => (Width - 1 - x, Height - 1 - y), 4 => (x, Height - 1 - y), 5 => (y, x), 6 => (y, Height - 1 - x), 7 => (Width - 1 - y, Height - 1 - x), _ => (Width - 1 - y, x) };
                Pixels.AsSpan((fy * Width + fx) * 4, 4).CopyTo(result.AsSpan((y * wide + x) * 4));
            }
        return new(wide, high, result);
    }

    /// <summary>The picture in a square of this size. What's left over at the sides is see-through.</summary>
    public Picture Fit(int size)
    {
        double scale = size / (double)Math.Max(Width, Height);
        int wide = Math.Max(1, (int)Math.Round(Width * scale)), high = Math.Max(1, (int)Math.Round(Height * scale));
        Picture part = wide == Width && high == Height ? this : scale > 1 ? Larger(wide, high) : Smaller(wide, high);
        if (wide == size && high == size) return part;
        byte[] square = new byte[size * size * 4];
        int left = (size - wide) / 2, top = (size - high) / 2;
        for (int y = 0; y < high; y++) part.Pixels.AsSpan(y * wide * 4, wide * 4).CopyTo(square.AsSpan(((top + y) * size + left) * 4));
        return new(size, size, square);
    }

    /// <summary>Every new pixel is the average of the ones it stands for, also of parts of them. Nothing gets lost or jagged.</summary>
    Picture Smaller(int wide, int high)
    {
        // First the rows, then the columns. Colors count as much as they're opaque, so that see-through edges don't turn dark.
        float[] middle = new float[wide * Height * 4], end = new float[wide * high * 4];
        for (int x = 0; x < wide; x++)
        {
            double from = x * (double)Width / wide, to = (x + 1) * (double)Width / wide;
            for (int s = (int)from; s < Math.Min(Width, Math.Ceiling(to)); s++)
            {
                float share = (float)((Math.Min(to, s + 1) - Math.Max(from, s)) / (to - from));
                for (int y = 0; y < Height; y++)
                {
                    int a = (y * Width + s) * 4, b = (y * wide + x) * 4;
                    float solid = Pixels[a + 3] * share;
                    for (int c = 0; c < 3; c++) middle[b + c] += Pixels[a + c] * solid;
                    middle[b + 3] += solid;
                }
            }
        }
        for (int y = 0; y < high; y++)
        {
            double from = y * (double)Height / high, to = (y + 1) * (double)Height / high;
            for (int s = (int)from; s < Math.Min(Height, Math.Ceiling(to)); s++)
            {
                float share = (float)((Math.Min(to, s + 1) - Math.Max(from, s)) / (to - from));
                for (int i = 0; i < wide * 4; i++) end[y * wide * 4 + i] += middle[s * wide * 4 + i] * share;
            }
        }
        byte[] result = new byte[wide * high * 4];
        for (int i = 0; i < result.Length; i += 4)
        {
            float solid = end[i + 3];
            for (int c = 0; c < 3; c++) result[i + c] = solid <= 0 ? (byte)0 : (byte)Math.Clamp(MathF.Round(end[i + c] / solid), 0, 255);
            result[i + 3] = (byte)Math.Clamp(MathF.Round(solid), 0, 255);
        }
        return new(wide, high, result);
    }

    /// <summary>Small pictures are mostly pixel art, and its pixels should stay square. Anything else gets smooth steps in between.</summary>
    Picture Larger(int wide, int high)
    {
        bool blocks = Math.Max(Width, Height) <= 64;
        byte[] result = new byte[wide * high * 4];
        Span<float> sum = stackalloc float[4];
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                int at = (y * wide + x) * 4;
                if (blocks)
                {
                    Pixels.AsSpan((y * Height / high * Width + x * Width / wide) * 4, 4).CopyTo(result.AsSpan(at));
                    continue;
                }
                float sx = Math.Clamp((x + 0.5f) * Width / wide - 0.5f, 0, Width - 1), sy = Math.Clamp((y + 0.5f) * Height / high - 0.5f, 0, Height - 1);
                int x0 = (int)sx, y0 = (int)sy, x1 = Math.Min(Width - 1, x0 + 1), y1 = Math.Min(Height - 1, y0 + 1);
                sum.Clear();
                foreach ((int px, int py, float share) in new[] { (x0, y0, (1 - sx + x0) * (1 - sy + y0)), (x1, y0, (sx - x0) * (1 - sy + y0)), (x0, y1, (1 - sx + x0) * (sy - y0)), (x1, y1, (sx - x0) * (sy - y0)) })
                {
                    int from = (py * Width + px) * 4;
                    float solid = Pixels[from + 3] * share;
                    for (int c = 0; c < 3; c++) sum[c] += Pixels[from + c] * solid;
                    sum[3] += solid;
                }
                for (int c = 0; c < 3; c++) result[at + c] = sum[3] <= 0 ? (byte)0 : (byte)Math.Clamp(MathF.Round(sum[c] / sum[3]), 0, 255);
                result[at + 3] = (byte)Math.Clamp(MathF.Round(sum[3]), 0, 255);
            }
        return new(wide, high, result);
    }

    /// <summary>As a PNG file.</summary>
    public byte[] Png()
    {
        byte[] rows = new byte[Height * (Width * 4 + 1)];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int from = (y * Width + x) * 4, to = y * (Width * 4 + 1) + 1 + x * 4;
                (rows[to], rows[to + 1], rows[to + 2], rows[to + 3]) = (Pixels[from + 2], Pixels[from + 1], Pixels[from], Pixels[from + 3]);
            }
        byte[] head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, Width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), Height);
        (head[8], head[9]) = (8, 6); // Eight bits for each color, and opacity.
        return Png(head, rows);
    }

    public static ReadOnlySpan<byte> PngStart => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static byte[] Png(byte[] head, byte[] rows)
    {
        using MemoryStream packed = new(), png = new();
        using (ZLibStream zip = new(packed, CompressionLevel.Optimal, true)) zip.Write(rows);
        png.Write(PngStart);
        Chunk("IHDR"u8, head);
        Chunk("IDAT"u8, packed.ToArray());
        Chunk("IEND"u8, []);
        return png.ToArray();

        void Chunk(ReadOnlySpan<byte> type, byte[] data)
        {
            byte[] body = [.. type, .. data];
            png.Write(Big((uint)data.Length));
            png.Write(body);
            png.Write(Big(Crc(body)));
        }
        static byte[] Big(uint n) => [(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n];
        static uint Crc(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ crc >> 1 : crc >> 1;
            }
            return ~crc;
        }
    }
}

/// <summary>Reads and writes .ico files, the kind Windows wants: one picture in many sizes.</summary>
public static class Icons
{
    /// <summary>All that Windows uses somewhere: in lists, on the taskbar and the desktop, also on sharper screens.</summary>
    static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
    public const int MostBytes = 8 << 20;

    public sealed record Part(int Width, int Height, int Colors, int Planes, int Bits, byte[] Data)
    {
        public bool IsPng => Data.AsSpan().StartsWith(Picture.PngStart);
    }

    /// <summary>An icon with every size, made from one picture.</summary>
    public static byte[] From(Picture picture)
    {
        Picture large = Math.Max(picture.Width, picture.Height) > 256 ? picture.Fit(256) : picture;
        // Only the largest is a PNG. Older programs expect the small ones to be plain pixels.
        return Write([.. Sizes.Select(size => large.Fit(size) is var one && size == 256 ? new Part(256, 256, 0, 1, 32, one.Png()) : new Part(size, size, 0, 1, 32, Plain(one)))]);
    }

    static byte[] Plain(Picture one)
    {
        int size = one.Width, mask = (size + 31) / 32 * 4;
        byte[] data = new byte[40 + size * size * 4 + mask * size];
        BinaryPrimitives.WriteInt32LittleEndian(data, 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), size);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), size * 2); // The picture, and a mask of the same size below it.
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(12), 1);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(14), 32);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(20), size * size * 4 + mask * size);
        for (int y = 0; y < size; y++)
        {
            one.Pixels.AsSpan((size - 1 - y) * size * 4, size * 4).CopyTo(data.AsSpan(40 + y * size * 4)); // From the bottom up.
            for (int x = 0; x < size; x++) if (one.Pixels[((size - 1 - y) * size + x) * 4 + 3] == 0) data[40 + size * size * 4 + y * mask + x / 8] |= (byte)(0x80 >> x % 8);
        }
        return data;
    }

    public static byte[] Write(IReadOnlyList<Part> parts)
    {
        byte[] file = new byte[6 + parts.Count * 16 + parts.Sum(p => p.Data.Length)];
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(4), (short)parts.Count);
        int at = 6 + parts.Count * 16;
        for (int i = 0; i < parts.Count; i++)
        {
            Part part = parts[i];
            Span<byte> line = file.AsSpan(6 + i * 16, 16);
            (line[0], line[1], line[2]) = ((byte)part.Width, (byte)part.Height, (byte)part.Colors); // 256 becomes 0, as it should.
            BinaryPrimitives.WriteInt16LittleEndian(line[4..], (short)part.Planes);
            BinaryPrimitives.WriteInt16LittleEndian(line[6..], (short)part.Bits);
            BinaryPrimitives.WriteInt32LittleEndian(line[8..], part.Data.Length);
            BinaryPrimitives.WriteInt32LittleEndian(line[12..], at);
            part.Data.CopyTo(file, at);
            at += part.Data.Length;
        }
        return file;
    }

    /// <summary>The pictures in an .ico file. Throws if it isn't one, or if anything in it points outside of it.</summary>
    public static List<Part> Read(byte[] file)
    {
        Problem broken = new(Lang.Own.NotAnIcon);
        if (file.Length is < 22 or > MostBytes || BinaryPrimitives.ReadInt32LittleEndian(file) != 0x10000) throw broken;
        int count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4));
        if (count is 0 or > 100 || 6 + count * 16 > file.Length) throw broken;
        List<Part> parts = [];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> line = file.AsSpan(6 + i * 16, 16);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(line[8..]), at = BinaryPrimitives.ReadUInt32LittleEndian(line[12..]);
            if (length < 40 || at < 6 + count * 16 || at + (long)length > file.Length) throw broken;
            Part part = new(line[0] == 0 ? 256 : line[0], line[1] == 0 ? 256 : line[1], line[2], BinaryPrimitives.ReadUInt16LittleEndian(line[4..]), BinaryPrimitives.ReadUInt16LittleEndian(line[6..]), file[(int)at..(int)(at + length)]);
            if (!part.IsPng && BinaryPrimitives.ReadInt32LittleEndian(part.Data) < 40) throw broken;
            parts.Add(part);
        }
        return parts;
    }

    /// <summary>The largest picture in an icon as a PNG, for showing it. Null if it's of a kind that nobody uses anymore.</summary>
    public static byte[]? Largest(byte[] icon) =>
        Read(icon).OrderByDescending(p => p.Width * p.Height).ThenByDescending(p => p.Bits).Select(p => p.IsPng ? p.Data : Pixels(p.Data)?.Png()).FirstOrDefault(p => p != null);

    /// <summary>Plain pixels in an icon: with their own opacity, or with fewer colors and a mask that says what's see-through.</summary>
    static Picture? Pixels(byte[] data)
    {
        int head = BinaryPrimitives.ReadInt32LittleEndian(data), wide = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4)), high = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8)) / 2, bits = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(14));
        if (head is < 40 or > 200 || wide is < 1 or > 1024 || high is < 1 or > 1024 || bits is not (1 or 4 or 8 or 24 or 32) || BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(16)) != 0) return null;
        int used = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(32)), colors = bits > 8 ? 0 : used is > 0 and <= 256 ? used : 1 << bits;
        int row = (wide * bits + 31) / 32 * 4, mask = (wide + 31) / 32 * 4, start = head + colors * 4;
        if (start + (long)row * high > data.Length) return null;
        bool masked = start + (long)(row + mask) * high <= data.Length;
        byte[] pixels = new byte[wide * high * 4];
        bool solid = false;
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                int line = start + (high - 1 - y) * row, to = (y * wide + x) * 4;
                if (bits >= 24)
                {
                    int from = line + x * bits / 8;
                    data.AsSpan(from, 3).CopyTo(pixels.AsSpan(to));
                    pixels[to + 3] = bits == 32 ? data[from + 3] : (byte)255;
                }
                else
                {
                    int color = data[line + x * bits / 8] >> (8 - bits - x * bits % 8) & (1 << bits) - 1;
                    if (color < colors) data.AsSpan(head + color * 4, 3).CopyTo(pixels.AsSpan(to));
                    pixels[to + 3] = 255;
                }
                solid |= bits == 32 && pixels[to + 3] != 0;
            }
        if (!(bits == 32 && solid))
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                    pixels[(y * wide + x) * 4 + 3] = masked && (data[start + row * high + (high - 1 - y) * mask + x / 8] >> 7 - x % 8 & 1) != 0 ? (byte)0 : (byte)255;
        return new(wide, high, pixels);
    }
}
