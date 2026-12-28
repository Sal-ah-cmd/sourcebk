using System.Buffers.Binary;
using System.Text;

namespace SourceBK;

/// <summary>
/// Reads the icon of a Windows program, and gives it another. The new one goes into a part of its own at the end of the file,
/// together with a copy of the table that says where everything is. What was in the file before stays exactly as it was.
/// </summary>
public static class Executable
{
    const int IconType = 3, GroupType = 14, Entries = 20_000, MostBytes = 256 << 20;

    /// <summary>One line of the table. It's a tree: what kind, which one, in which language, and then the data.</summary>
    sealed class Node(uint id, string? name)
    {
        public uint Id => id;
        public string? Name => name;
        public List<Node>? Inside { get; set; }
        public byte[] Data { get; set; } = [];
        public uint CodePage { get; init; }
    }

    sealed record Section(uint Address, uint Room, uint At, uint Length);

    /// <summary>What has to be known about a program file to find things in it.</summary>
    sealed class Layout
    {
        public required Stream File { get; init; }
        public required byte[] Head { get; init; }
        public int Pe { get; init; }
        public int Options => Pe + 24;
        public bool Wide => U16(Options) == 0x20B;
        public int Table => Options + (Wide ? 112 : 96);
        public int Count => U16(Pe + 6);
        public int SectionsAt => Options + U16(Pe + 20);
        public List<Section> Sections { get; } = [];

        public ushort U16(int at) => BinaryPrimitives.ReadUInt16LittleEndian(Head.AsSpan(at));
        public uint U32(int at) => BinaryPrimitives.ReadUInt32LittleEndian(Head.AsSpan(at));
        public (uint Address, uint Length) Directory(int which) => which < U32(Table - 4) ? (U32(Table + which * 8), U32(Table + which * 8 + 4)) : (0, 0);

        public byte[] Read(uint address, uint length)
        {
            Section home = Sections.Find(s => address >= s.Address && address - s.Address < Math.Max(s.Room, s.Length)) ?? throw new InvalidDataException();
            uint into = address - home.Address;
            if (length > MostBytes || into + (long)length > home.Length || home.At + (long)into + length > File.Length) throw new InvalidDataException();
            byte[] data = new byte[length];
            File.Position = home.At + into;
            File.ReadExactly(data);
            return data;
        }
    }

    static Layout Open(Stream file)
    {
        byte[] head = new byte[(int)Math.Min(file.Length, 64 << 10)];
        file.Position = 0;
        file.ReadExactly(head);
        if (head.Length < 512 || head[0] != 'M' || head[1] != 'Z') throw new InvalidDataException();
        int pe = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(0x3C));
        if (pe < 64 || pe > head.Length - 512 || BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(pe)) != 0x4550) throw new InvalidDataException();
        Layout all = new() { File = file, Head = head, Pe = pe };
        if (all.U16(all.Options) is not (0x10B or 0x20B) || all.SectionsAt + all.Count * 40 > head.Length) throw new InvalidDataException();
        for (int i = 0; i < all.Count; i++)
        {
            int at = all.SectionsAt + i * 40;
            all.Sections.Add(new(all.U32(at + 12), all.U32(at + 8), all.U32(at + 20), all.U32(at + 16)));
        }
        return all;
    }

    static List<Node> Tree(Layout all)
    {
        (uint address, uint length) = all.Directory(2);
        if (address == 0 || length == 0) return [];
        // The size that a program gives for this part is often wrong, so everything up to the end of its section counts.
        Section home = all.Sections.Find(s => address >= s.Address && address - s.Address < Math.Max(s.Room, s.Length)) ?? throw new InvalidDataException();
        byte[] table = all.Read(address, home.Length - (address - home.Address));
        int left = Entries;
        return Lines(0, 0);

        List<Node> Lines(uint at, int depth)
        {
            if (depth > 2 || at + 16 > table.Length) throw new InvalidDataException();
            int count = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan((int)at + 12)) + BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan((int)at + 14));
            if ((left -= count) < 0 || at + 16 + count * 8 > table.Length) throw new InvalidDataException();
            List<Node> lines = [];
            for (int i = 0; i < count; i++)
            {
                uint id = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan((int)at + 16 + i * 8)), to = BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan((int)at + 20 + i * 8));
                string? name = null;
                if ((id & 0x80000000) != 0)
                {
                    int text = (int)(id & 0x7FFFFFFF);
                    if (text + 2 > table.Length || BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(text)) * 2 + text + 2 > table.Length) throw new InvalidDataException();
                    name = Encoding.Unicode.GetString(table, text + 2, BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(text)) * 2);
                }
                if ((to & 0x80000000) != 0) { lines.Add(new(id, name) { Inside = Lines(to & 0x7FFFFFFF, depth + 1) }); continue; }
                if (to + 16 > table.Length) throw new InvalidDataException();
                ReadOnlySpan<byte> entry = table.AsSpan((int)to, 16);
                lines.Add(new(id, name) { Data = all.Read(BinaryPrimitives.ReadUInt32LittleEndian(entry), BinaryPrimitives.ReadUInt32LittleEndian(entry[4..])), CodePage = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]) });
            }
            return lines;
        }
    }

    static Node? Of(List<Node>? lines, uint id) => lines?.Find(n => n.Name == null && n.Id == id);

    /// <summary>The icon that Windows shows for a program, as an .ico file. Null if it has none, or isn't a Windows program.</summary>
    public static byte[]? Icon(string file)
    {
        try
        {
            using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            List<Node> tree = Tree(Open(stream));
            // Windows takes the first one, whatever it's called.
            if (Of(tree, GroupType)?.Inside?.FirstOrDefault()?.Inside?.FirstOrDefault()?.Data is not { Length: >= 20 } group) return null;
            List<Icons.Part> parts = [];
            for (int i = 0; i < BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(4)) && 6 + i * 14 + 14 <= group.Length; i++)
            {
                ReadOnlySpan<byte> line = group.AsSpan(6 + i * 14, 14);
                if (Of(Of(tree, IconType)?.Inside, BinaryPrimitives.ReadUInt16LittleEndian(line[12..]))?.Inside?.FirstOrDefault()?.Data is { Length: >= 40 } data)
                    parts.Add(new(line[0] == 0 ? 256 : line[0], line[1] == 0 ? 256 : line[1], line[2], BinaryPrimitives.ReadUInt16LittleEndian(line[4..]), BinaryPrimitives.ReadUInt16LittleEndian(line[6..]), data));
            }
            return parts.Count == 0 ? null : Icons.Write(parts);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /// <summary>
    /// Puts an icon into a program file, in place of its first one. Returns null if that worked. Otherwise the file is as it
    /// was, and this says what's in the way: "signed", "extra" (it carries data that has to stay at the end), "full" or "unknown".
    /// </summary>
    public static string? Put(string file, byte[] icon)
    {
        List<Icons.Part> parts = Icons.Read(icon);
        try
        {
            using FileStream stream = new(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Layout all = Open(stream);
            if (all.Directory(4).Length != 0) return "signed"; // Its makers vouch for every byte. A change would break that.
            long end = all.Sections.Max(s => s.Length == 0 ? 0 : s.At + (long)s.Length);
            if (stream.Length > end && !OnlySymbols(all, end)) return "extra";
            uint fileStep = all.U32(all.Options + 36), memoryStep = all.U32(all.Options + 32);
            int line = all.SectionsAt + all.Count * 40;
            uint first = all.Sections.Where(s => s.Length > 0).Min(s => s.At);
            if (all.U32(all.Table - 4) < 3 || all.Count >= 96 || fileStep is 0 or > 1 << 16 || memoryStep is 0 or > 1 << 20) return "unknown";
            if (line + 40 > Math.Min(Math.Min(all.U32(all.Options + 60), first), all.Head.Length) || all.Head.AsSpan(line, 40).ContainsAnyExcept((byte)0)) return "full";

            List<Node> tree = Tree(all);
            Swap(tree, parts);
            uint address = Step(all.Sections.Max(s => s.Address + Math.Max(s.Room, s.Length)), memoryStep), at = Step((uint)stream.Length, fileStep);
            byte[] table = Lay(tree, address);
            uint length = Step((uint)table.Length, fileStep);

            // The new part first. As long as nothing points to it, the program is what it was.
            stream.SetLength(at + (long)length);
            stream.Position = at;
            stream.Write(table);
            byte[] head = all.Head;
            void Set(int where, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(head.AsSpan(where), value);
            ".rsrcbk"u8.CopyTo(head.AsSpan(line));
            Set(line + 8, (uint)table.Length);
            Set(line + 12, address);
            Set(line + 16, length);
            Set(line + 20, at);
            Set(line + 36, 0x40000040); // Data that's only read.
            BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(all.Pe + 6), (ushort)(all.Count + 1));
            Set(all.Options + 8, all.U32(all.Options + 8) + length);
            Set(all.Options + 56, Step(address + (uint)table.Length, memoryStep));
            Set(all.Table + 16, address);
            Set(all.Table + 20, (uint)table.Length);
            bool summed = all.U32(all.Options + 64) != 0;
            Set(all.Options + 64, 0);
            stream.Position = 0;
            stream.Write(head);
            if (summed)
            {
                uint sum = Sum(stream);
                stream.Position = all.Options + 64;
                stream.Write(BitConverter.GetBytes(sum));
            }
            return null;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or OverflowException) { return "unknown"; }
    }

    static uint Step(uint value, uint step) => checked((value + step - 1) / step * step);

    /// <summary>Compilers from the GNU family leave a list of names behind the last part. It has a place of its own and doesn't mind more after it.</summary>
    static bool OnlySymbols(Layout all, long end)
    {
        uint at = all.U32(all.Pe + 12), count = all.U32(all.Pe + 16);
        if (at < end || at == 0 || at + 18L * count + 4 > all.File.Length || at - end > 4096) return false;
        Span<byte> size = stackalloc byte[4];
        all.File.Position = at + 18L * count;
        all.File.ReadExactly(size);
        long names = all.File.Position - 4 + Math.Max(4, BinaryPrimitives.ReadUInt32LittleEndian(size));
        return all.File.Length >= names && all.File.Length - names < 4096;
    }

    static void Swap(List<Node> tree, List<Icons.Part> parts)
    {
        Node Kind(uint id)
        {
            if (Of(tree, id) is { Inside: not null } there) return there;
            Node made = new(id, null) { Inside = [] };
            int before = tree.FindIndex(n => n.Name == null && n.Id > id); // Windows looks things up in order: names first, then numbers.
            tree.Insert(before < 0 ? tree.Count : before, made);
            return made;
        }
        List<Node> icons = Kind(IconType).Inside!, groups = Kind(GroupType).Inside!;
        uint next = icons.Where(n => n.Name == null).Select(n => n.Id).DefaultIfEmpty(0u).Max() + 1;
        if (next + parts.Count > 0xFFFF) throw new InvalidDataException();
        byte[] group = new byte[6 + parts.Count * 14];
        BinaryPrimitives.WriteInt16LittleEndian(group.AsSpan(2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(group.AsSpan(4), (short)parts.Count);
        for (int i = 0; i < parts.Count; i++)
        {
            Icons.Part part = parts[i];
            Span<byte> line = group.AsSpan(6 + i * 14, 14);
            (line[0], line[1], line[2]) = ((byte)part.Width, (byte)part.Height, (byte)part.Colors);
            BinaryPrimitives.WriteInt16LittleEndian(line[4..], (short)part.Planes);
            BinaryPrimitives.WriteInt16LittleEndian(line[6..], (short)part.Bits);
            BinaryPrimitives.WriteInt32LittleEndian(line[8..], part.Data.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(line[12..], (ushort)(next + i));
            icons.Add(new((uint)(next + i), null) { Inside = [new(1033, null) { Data = part.Data }] });
        }
        if (groups.Count == 0) groups.Add(new(1, null) { Inside = [new(1033, null)] });
        foreach (Node language in groups[0].Inside ?? throw new InvalidDataException()) language.Data = group;
    }

    /// <summary>The table as it goes into the file: first all lines, then the names, then where the data is, then the data.</summary>
    static byte[] Lay(List<Node> tree, uint address)
    {
        List<List<Node>> folders = [tree];
        for (int i = 0; i < folders.Count; i++) foreach (Node node in folders[i]) if (node.Inside != null) folders.Add(node.Inside);
        Dictionary<List<Node>, uint> places = new(ReferenceEqualityComparer.Instance);
        uint at = 0;
        foreach (List<Node> folder in folders) { places[folder] = at; at += 16 + (uint)folder.Count * 8; }
        List<Node> all = [.. folders.SelectMany(f => f)], leaves = [.. all.Where(n => n.Inside == null)];
        Dictionary<Node, uint> entries = [];
        foreach (Node leaf in leaves) { entries[leaf] = at; at += 16; }
        Dictionary<string, uint> names = [];
        foreach (string name in all.Select(n => n.Name).OfType<string>().Distinct()) { names[name] = at; at += 2 + (uint)name.Length * 2; }
        Dictionary<Node, uint> data = [];
        foreach (Node leaf in leaves) { at = Step(at, 8); data[leaf] = at; at = checked(at + (uint)leaf.Data.Length); }
        if (at > MostBytes) throw new InvalidDataException();

        byte[] table = new byte[at];
        foreach (List<Node> folder in folders)
        {
            int place = (int)places[folder];
            BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(place + 12), (ushort)folder.Count(n => n.Name != null));
            BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(place + 14), (ushort)folder.Count(n => n.Name == null));
            for (int i = 0; i < folder.Count; i++)
            {
                Node node = folder[i];
                BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(place + 16 + i * 8), node.Name != null ? 0x80000000 | names[node.Name] : node.Id);
                BinaryPrimitives.WriteUInt32LittleEndian(table.AsSpan(place + 20 + i * 8), node.Inside != null ? 0x80000000 | places[node.Inside] : entries[node]);
            }
        }
        foreach ((string name, uint place) in names)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan((int)place), (ushort)name.Length);
            Encoding.Unicode.GetBytes(name, table.AsSpan((int)place + 2));
        }
        foreach (Node leaf in leaves)
        {
            Span<byte> entry = table.AsSpan((int)entries[leaf], 16);
            BinaryPrimitives.WriteUInt32LittleEndian(entry, address + data[leaf]);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], (uint)leaf.Data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], leaf.CodePage);
            leaf.Data.CopyTo(table, (int)data[leaf]);
        }
        return table;
    }

    /// <summary>The check sum in a program's header, the way Windows counts it.</summary>
    static uint Sum(Stream file)
    {
        byte[] block = new byte[1 << 20];
        uint sum = 0;
        file.Position = 0;
        while (file.ReadAtLeast(block, block.Length, false) is > 0 and var got)
        {
            if (got % 2 != 0) block[got] = 0; // Only the very last block can be odd, and it's never a full one.
            for (int i = 0; i < got; i += 2)
            {
                sum += BinaryPrimitives.ReadUInt16LittleEndian(block.AsSpan(i));
                sum = (sum & 0xFFFF) + (sum >> 16);
            }
        }
        return sum + (uint)file.Length;
    }
}
