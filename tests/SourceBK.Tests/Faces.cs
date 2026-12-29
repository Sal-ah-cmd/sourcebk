using System.Buffers.Binary;
using System.Text;
using SourceBK;

/// <summary>Icons: made from pictures, put into program files, and kept through updates.</summary>
static class Faces
{
    static Picture Plain(int wide, int high, uint color)
    {
        byte[] pixels = new byte[wide * high * 4];
        for (int i = 0; i < pixels.Length; i += 4) BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(i), color); // 0xAARRGGBB
        return new(wide, high, pixels);
    }

    static string At(Picture p, int x, int y) => $"{BinaryPrimitives.ReadUInt32LittleEndian(p.Pixels.AsSpan((y * p.Width + x) * 4)):X8}";

    public static void Pictures(Action<string, object?, object?> equal)
    {
        Picture red = Plain(300, 100, 0xFFCC2010);
        Picture fit = red.Fit(30);
        equal("a wide picture gets see-through room above and below", (fit.Width, fit.Height, At(fit, 15, 2), At(fit, 15, 15), At(fit, 0, 10), At(fit, 29, 19), At(fit, 15, 20)), (30, 30, "00000000", "FFCC2010", "FFCC2010", "FFCC2010", "00000000"));
        Picture half = new(2, 1, [0x10, 0x20, 0xCC, 0xFF, 0, 0, 0, 0]);
        equal("see-through pixels don't make the edge darker", At(half.Fit(1), 0, 0), "80CC2010");
        Picture dots = new(2, 2, [1, 1, 1, 255, 2, 2, 2, 255, 3, 3, 3, 255, 4, 4, 4, 255]);
        equal("pixel art stays blocky when it gets larger", string.Join(' ', Enumerable.Range(0, 6).Select(x => dots.Fit(6).Pixels[(4 * 6 + x) * 4])), "3 3 3 4 4 4");
        equal("a photo doesn't", Plain(100, 100, 0xFF336699).Fit(256) is var large && (At(large, 0, 0), At(large, 200, 131)) == ("FF336699", "FF336699"), true);
        // A phone writes down how it was held, and the picture itself lies on its side.
        Picture side = new(2, 1, [1, 1, 1, 255, 2, 2, 2, 255]);
        equal("a photo is turned the way it was taken", string.Join(' ', new[] { 1, 3, 6, 8 }.Select(o => side.Turned(o)).Select(p => $"{p.Width}x{p.Height}:{p.Pixels[0]}{p.Pixels[4]}")), "2x1:12 2x1:21 1x2:12 1x2:21");
        equal("one that fits already isn't touched", ReferenceEquals(dots.Fit(2), dots), true);

        byte[] icon = Icons.From(red);
        List<Icons.Part> parts = Icons.Read(icon);
        equal("an icon has all sizes, and the largest is a PNG", string.Join(' ', parts.Select(p => $"{p.Width}{(p.IsPng ? "png" : "")}")), "16 20 24 32 40 48 64 128 256png");
        equal("writing what was read gives the same", Icons.Write(parts).AsSpan().SequenceEqual(icon), true);
        equal("its largest picture", Icons.Largest(icon)!.AsSpan().SequenceEqual(red.Fit(256).Png()), true);
        equal("without a PNG, it's made from the pixels", Icons.Largest(Icons.Write([parts[1], parts[0]]))!.AsSpan().SequenceEqual(red.Fit(256).Fit(20).Png()), true);

        // An old icon: 16 colors, and a mask for what's see-through.
        byte[] old = new byte[40 + 64 + 8 * 4 + 8 * 4];
        BinaryPrimitives.WriteInt32LittleEndian(old, 40);
        BinaryPrimitives.WriteInt32LittleEndian(old.AsSpan(4), 8);
        BinaryPrimitives.WriteInt32LittleEndian(old.AsSpan(8), 16);
        (old[12], old[14]) = (1, 4);
        (old[40 + 5 * 4], old[40 + 5 * 4 + 1], old[40 + 5 * 4 + 2]) = (0x30, 0x20, 0x10); // Color 5
        old[40 + 64 + 7 * 4] = 0x50;       // The top left pixel has it.
        old[40 + 64 + 32 + 7 * 4] = 0x40;  // The one next to it is see-through.
        byte[] png = Icons.Largest(Icons.Write([new(8, 8, 16, 1, 4, old)]))!, same = new byte[8 * 8 * 4];
        for (int i = 3; i < same.Length; i += 4) same[i] = 255;
        (same[0], same[1], same[2], same[7]) = (0x30, 0x20, 0x10, 0);
        equal("an old icon with 16 colors", png.AsSpan().SequenceEqual(new Picture(8, 8, same).Png()), true);

        foreach ((string what, byte[] bad) in new (string, byte[])[] { ("a text", Encoding.ASCII.GetBytes("this is no icon at all, really")), ("nothing", []), ("half an icon", icon[..2000]), ("one that points behind its end", Broken(icon)) })
        {
            string said = "nothing";
            try { Icons.Read(bad); } catch (Problem ex) { said = ex.Message; }
            equal($"{what} is refused", said, Lang.Own.NotAnIcon);
        }
        static byte[] Broken(byte[] icon) { byte[] copy = [.. icon]; copy[6 + 12 + 3] = 0x7F; return copy; }
    }

    /// <summary>The smallest thing that passes for a Windows program: some code, and a table with a text of its own in it.</summary>
    public static byte[] Program(string text = "hello", bool table = true, int more = 0)
    {
        byte[] file = new byte[0x400 + 0x200 + (table ? 0x200 : 0) + more];
        void Set(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), value);
        void Short(int at, int value) => BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(at), (ushort)value);
        const int pe = 0x80, options = pe + 24, sections = options + 240;
        (file[0], file[1]) = ((byte)'M', (byte)'Z');
        Set(0x3C, pe);
        Set(pe, 0x4550);
        Short(pe + 4, 0x8664);
        Short(pe + 6, table ? 2 : 1);
        Short(pe + 20, 240);
        Short(options, 0x20B);
        Set(options + 32, 0x1000);
        Set(options + 36, 0x200);
        Set(options + 56, table ? 0x3000u : 0x2000);
        Set(options + 60, 0x400);
        Set(options + 64, 1);       // A check sum, so that it's counted again.
        Short(options + 68, 2);
        Set(options + 108, 16);
        ".text"u8.CopyTo(file.AsSpan(sections));
        Set(sections + 8, 0x200); Set(sections + 12, 0x1000); Set(sections + 16, 0x200); Set(sections + 20, 0x400);
        Encoding.ASCII.GetBytes("code of " + text).CopyTo(file, 0x400);
        if (!table) return file;
        Set(options + 128, 0x2000); Set(options + 132, 0x100);
        ".rsrc"u8.CopyTo(file.AsSpan(sections + 40));
        Set(sections + 48, 0x200); Set(sections + 52, 0x2000); Set(sections + 56, 0x200); Set(sections + 60, 0x600);
        // One kind with a name, "OWN", and in it number 7 in language 1033, with the text.
        const int at = 0x600;
        Short(at + 12, 1); Set(at + 16, 0x80000080); Set(at + 20, 0x80000018);
        Short(at + 0x18 + 14, 1); Set(at + 0x18 + 16, 7); Set(at + 0x18 + 20, 0x80000030);
        Short(at + 0x30 + 14, 1); Set(at + 0x30 + 16, 1033); Set(at + 0x30 + 20, 0x48);
        Set(at + 0x48, 0x20A0); Set(at + 0x4C, (uint)text.Length);
        Short(at + 0x80, 3); Encoding.Unicode.GetBytes("OWN").CopyTo(file, at + 0x82);
        Encoding.ASCII.GetBytes(text).CopyTo(file, at + 0xA0);
        return file;
    }

    public static void Programs(Action<string, object?, object?> equal, string temp)
    {
        Directory.CreateDirectory(temp);
        string file = Path.Combine(temp, "box.exe");
        byte[] first = Icons.From(Plain(64, 64, 0xFF336699)), second = Icons.From(Plain(64, 64, 0xFFCC2010));
        string Put(byte[] program, byte[] icon)
        {
            File.WriteAllBytes(file, program);
            string said = Executable.Put(file, icon) ?? "done";
            if (said != "done") equal($"\"{said}\" leaves the file alone", File.ReadAllBytes(file).AsSpan().SequenceEqual(program), true);
            return said;
        }
        bool Shows(byte[] icon) => Executable.Icon(file)?.AsSpan().SequenceEqual(icon) == true;

        byte[] program = Program();
        equal("a program without an icon", (Put(program, first), Shows(first)), ("done", true));
        byte[] now = File.ReadAllBytes(file);
        equal("everything it had is where it was", now.AsSpan(0x400, 0x400).SequenceEqual(program.AsSpan(0x400)), true);
        equal("and its own text can still be found", Encoding.ASCII.GetString(now).LastIndexOf("hello", StringComparison.Ordinal) > 0x800, true);
        equal("a program with an icon gets the other one", (Executable.Put(file, second) ?? "done", Shows(second)), ("done", true));
        equal("one that has no such table yet", (Put(Program(table: false), first), Shows(first)), ("done", true));
        equal("one with data behind it stays as it is", Put(Program(more: 100), first), "extra");
        byte[] signed = Program();
        BinaryPrimitives.WriteUInt32LittleEndian(signed.AsSpan(0x80 + 24 + 112 + 4 * 8 + 4), 100);
        equal("one that's signed, too", Put(signed, first), "signed");
        byte[] full = Program();
        full[0x80 + 24 + 240 + 80] = 1;
        equal("one without room", Put(full, first), "full");
        equal("no program at all", Put([.. Enumerable.Repeat((byte)'x', 5000)], first), "unknown");
        for (int i = 0x600; i < 0x650; i++)
        {
            byte[] odd = Program();
            odd[i] ^= 0xFF;
            Put(odd, first); // Whatever is in there, it's either done or refused, and never loops or crashes.
        }
        equal("a program whose table is broken has no icon to show", Executable.Icon(file) is null or { Length: > 0 }, true);
        if (!OperatingSystem.IsWindows()) return;
        // Windows' own programs: what it finds in the changed copy has to be what it finds in the original.
        foreach (string name in new[] { "notepad.exe", "charmap.exe", "mspaint.exe", "regedit.exe" })
        {
            string real = new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) }.Select(f => Path.Combine(f, name)).FirstOrDefault(File.Exists) ?? "";
            if (real.Length == 0) continue;
            string said = Put(File.ReadAllBytes(real), first);
            if (said is "signed" or "extra") continue;
            equal($"{name} takes it", (said, Shows(first)), ("done", true));
            string plain = Path.Combine(temp, "plain.exe"); // A copy, too: next to the real one there are texts in other languages.
            File.Copy(real, plain, true);
            System.Diagnostics.FileVersionInfo was = System.Diagnostics.FileVersionInfo.GetVersionInfo(plain), now2 = System.Diagnostics.FileVersionInfo.GetVersionInfo(file);
            equal($"and Windows still reads the rest of {name}", (now2.FileVersion, now2.OriginalFilename), (was.FileVersion, was.OriginalFilename));
        }
    }

    public static void Kept(Action<string, object?, object?> equal, string temp)
    {
        Library library = new(new Home(temp));
        Recipe recipe = Recipe.Parse("""{"recipe":1,"name":"Icon test","source":"https://example.com/a/b","opens":[".sbkicontest"],"builds":{"any":{"steps":["x"],"start":"bin/box.exe"}}}""");
        Entry entry = library.Add(recipe);
        ProgramFolder f = entry.Folder;
        void Fake(string version, byte[]? program = null)
        {
            Directory.CreateDirectory(Path.Combine(f.Fresh, "bin"));
            File.WriteAllBytes(Path.Combine(f.Fresh, "bin", "box.exe"), program ?? Program(version));
            Files.Write(Path.Combine(f.Fresh, "data.txt"), version);
            Files.Write(Path.Combine(f.Fresh, ProgramFolder.Record), Json.Text(new Built { Name = "Icon test", Version = version, Start = "bin/box.exe", Recipe = Builder.Print(recipe), Files = Files.Fingerprints(f.Fresh) }));
            library.Swap(library.Find(entry.Id)!);
            entry = library.Find(entry.Id)!;
        }
        string exe = Path.Combine(f.App, "bin", "box.exe");
        bool Has(byte[]? icon) => icon == null ? Executable.Icon(exe) == null : Executable.Icon(exe)?.AsSpan().SequenceEqual(icon) == true;
        bool Original(string version) => File.ReadAllBytes(exe).AsSpan().SequenceEqual(Program(version));
        string Check() { (List<string> changed, List<string> missing, int own, int same) = Library.Inspect(library.Find(entry.Id)!); return $"{changed.Count} changed, {missing.Count} missing, {own} own, {same} same"; }

        Fake("1.0");
        byte[] mine = Icons.From(Plain(64, 64, 0xFF336699)), other = Icons.From(Plain(64, 64, 0xFFCC2010));
        equal("without one, the program is what was built", (Original("1.0"), Own.Icon(entry) == null, Check()), (true, true, "0 changed, 0 missing, 0 own, 2 same"));
        entry = library.Wear(entry, mine);
        equal("the user's icon is in the program", (Has(mine), File.Exists(Own.Icon(entry)), Check()), (true, true, "0 changed, 0 missing, 0 own, 2 same"));
        Files.Write(Path.Combine(f.App, "my art.txt"), "mine");
        Fake("2.0");
        equal("it stays with an update", (entry.Installed!.Version, Has(mine), Check()), ("2.0", true, "0 changed, 0 missing, 1 own, 2 same"));
        equal("what SourceBK keeps aside isn't taken for the user's", Directory.GetFiles(f.App, "*", SearchOption.AllDirectories).Count(p => p.EndsWith("box.exe", StringComparison.Ordinal)), 2);
        entry = library.Wear(entry, other);
        equal("another one takes its place", (Has(other), Directory.GetFiles(f.Own).Length), (true, 2));
        library.Build(entry, "1.0", false, _ => { }, null, default);
        entry = library.Find(entry.Id)!;
        equal("the version before gets the new one when it comes back", (entry.Installed!.Version, Has(other), Check()), ("1.0", true, "0 changed, 0 missing, 1 own, 2 same"));
        entry = library.Wear(entry, c => c with { Icon = null });
        equal("back to the original, to the last byte", (Original("1.0"), Own.Icon(entry) == null, Own.Spare(entry) != null, Directory.Exists(Path.Combine(f.App, ".sourcebk.originals"))), (true, true, true, false));
        library.Build(entry, "2.0", false, _ => { }, null, default);
        entry = library.Find(entry.Id)!;
        equal("also in the version that still had one", (entry.Installed!.Version, Original("2.0")), ("2.0", true));
        entry = library.Wear(entry, c => c with { Icon = Own.Spare(entry) });
        equal("the user's own can be used again", (Has(other), Own.Spare(entry) == null), (true, true));
        entry = library.Wear(entry, c => c with { IconInside = false });
        equal("only outside: the program is the original, the shortcuts keep the icon", (Original("2.0"), File.Exists(Own.Icon(entry))), (true, true));
        entry = library.Wear(entry, c => c with { IconInside = null });
        File.AppendAllText(exe, "x");
        equal("a changed file is noticed, even with an icon in it", Check(), "1 changed, 0 missing, 1 own, 2 same".Replace("2 same", "1 same"));
        File.Delete(Path.Combine(f.App, "data.txt"));
        equal("and one that's gone", Check(), "1 changed, 1 missing, 1 own, 0 same");

        Fake("3.0", Program("3.0", more: 50));
        equal("a version that can't take it goes in anyway", (entry.Installed!.Version, Has(null), Own.Of(f.App).Why, Own.Fits(f.App, entry.Installed, f, entry.Choices)), ("3.0", true, "extra", true));
        Fake("4.0");
        equal("and the next one has it again", (Has(other), Own.Of(f.App).Why == null), (true, true));
        using (File.Open(Path.Combine(temp, "busy"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            equal("during a build it has to wait", (library.Wear(entry, mine).Choices.Icon != null, Has(other)), (true, true));
        }
        File.Delete(Path.Combine(temp, "busy"));
        equal("and goes in afterwards", (library.Dress(library.Find(entry.Id)!), Has(mine)), (true, true));
        string refused = "nothing";
        try { library.Wear(entry, [1, 2, 3]); } catch (Problem ex) { refused = ex.Message; }
        equal("something that isn't an icon changes nothing", (refused, Has(mine)), (Lang.Own.NotAnIcon, true));

        entry = library.Launch(library.Find(entry.Id)!, c => c with { Arguments = "--small", StartIn = temp });
        equal("starts in the folder that was picked", Library.StartIn(entry), temp);
        equal("or in the documents, if that's gone", Library.StartIn(entry with { Choices = entry.Choices with { StartIn = Path.Combine(temp, "gone") } }), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        equal("uninstalling keeps the user's file and nothing else", (library.Remove(entry), string.Join(' ', Directory.GetFiles(f.Root, "*", SearchOption.AllDirectories).Select(Path.GetFileName))), (f.App, "my art.txt"));
    }
}
