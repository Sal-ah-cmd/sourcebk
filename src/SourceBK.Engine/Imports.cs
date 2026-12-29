using System.Buffers.Binary;
using System.Text;

namespace SourceBK;

/// <summary>
/// Reads which libraries a Windows program needs to start. A build can pick up a library that happens to be on this PC.
/// The program then compiles fine and doesn't start, and Windows only says that something is missing.
/// </summary>
public static partial class Imports
{
    [System.Text.RegularExpressions.GeneratedRegex(@"[A-Za-z0-9_][\w.+-]{1,60}\.dll", System.Text.RegularExpressions.RegexOptions.IgnoreCase)] private static partial System.Text.RegularExpressions.Regex Library();

    /// <summary>Every library name that appears anywhere in a file, whether it's needed or only asked for in some cases.</summary>
    public static IEnumerable<string> Mentioned(byte[] file)
    {
        // Windows programs write names with one byte for each letter or with two. The second kind is the first one with zeros in between.
        string narrow = Encoding.Latin1.GetString(file), wide = Encoding.Unicode.GetString(file, 0, file.Length & ~1), shifted = file.Length < 3 ? "" : Encoding.Unicode.GetString(file, 1, (file.Length - 1) & ~1);
        return new[] { narrow, wide, shifted }.SelectMany(t => Library().Matches(t).Select(m => m.Value)).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Libraries that are neither next to the program nor part of Windows.</summary>
    public static List<string> Missing(string exe, string system)
    {
        string folder = Path.GetDirectoryName(exe)!;
        List<string> missing = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        Queue<string> open = new([exe]);
        while (open.TryDequeue(out string? file))
            foreach (string name in Of(File.ReadAllBytes(file)))
            {
                if (!seen.Add(name) || name.StartsWith("api-ms-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("ext-ms-", StringComparison.OrdinalIgnoreCase)) continue;
                string beside = Path.Combine(folder, name);
                if (File.Exists(beside)) open.Enqueue(beside);
                else if (!File.Exists(Path.Combine(system, name))) missing.Add(name);
            }
        return missing;
    }

    /// <summary>What one library asks for that's neither next to it, nor next to the program, nor part of Windows.</summary>
    public static List<string> Lacking(string file, string beside, string system) =>
        [.. Of(File.ReadAllBytes(file)).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !n.StartsWith("api-ms-", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("ext-ms-", StringComparison.OrdinalIgnoreCase) && !new[] { Path.GetDirectoryName(file)!, beside, system }.Any(f => File.Exists(Path.Combine(f, n))))];

    /// <summary>True for a library that 64-bit programs can use. Projects often carry one for each kind of processor.</summary>
    public static bool For64(string file)
    {
        using FileStream stream = File.OpenRead(file);
        Span<byte> start = stackalloc byte[1024];
        int got = stream.ReadAtLeast(start, start.Length, false);
        return got > 64 && BinaryPrimitives.ReadInt32LittleEndian(start[0x3C..]) is var pe && pe > 0 && pe + 6 <= got && BinaryPrimitives.ReadUInt16LittleEndian(start[(pe + 4)..]) == 0x8664;
    }

    /// <summary>The names in a program's import table. Empty if it isn't a Windows program.</summary>
    public static List<string> Of(byte[] file)
    {
        List<string> names = [];
        try
        {
            ReadOnlySpan<byte> all = file;
            int U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));
            int I32(int at) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));
            if (U16(0) != 0x5A4D) return names;
            int pe = I32(0x3C);
            if (I32(pe) != 0x4550) return names;
            int sections = U16(pe + 6), optional = pe + 24, first = optional + U16(pe + 20);
            int table = I32(optional + (U16(optional) == 0x20B ? 112 : 96) + 8); // The second entry of the directory: imports.
            if (table == 0) return names;
            int Place(int address)
            {
                for (int s = first; s < first + sections * 40; s += 40)
                    if (address >= I32(s + 12) && address < I32(s + 12) + Math.Max(I32(s + 8), I32(s + 16))) return address - I32(s + 12) + I32(s + 20);
                throw new InvalidDataException();
            }
            for (int at = Place(table); I32(at + 12) != 0; at += 20)
            {
                ReadOnlySpan<byte> name = all[Place(I32(at + 12))..];
                names.Add(Encoding.ASCII.GetString(name[..name.IndexOf((byte)0)]));
            }
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidDataException or IndexOutOfRangeException) { } // Not something we can read, so no opinion.
        return names;
    }
}
