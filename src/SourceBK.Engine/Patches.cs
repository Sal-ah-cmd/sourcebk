using System.Text;

namespace SourceBK;

/// <summary>One place in a file that's changed: where it was, and its lines. ' ' stays, '-' goes and '+' is new.</summary>
public sealed record Spot(int At, List<(char Kind, string Text)> Lines)
{
    /// <summary>The lines as they are before, or after.</summary>
    internal List<string> Side(char not) => [.. Lines.Where(l => l.Kind != not).Select(l => l.Text)];
    public bool EndsBare { get; set; }    // The last line of the new file has no line break after it.
}

/// <summary>What a change does to one file. Without a name before, the file is new. Without one after, it goes.</summary>
public sealed record Touched(string? From, string? To, List<Spot> Spots)
{
    public string Path => To ?? From!;
    public int Added => Spots.Sum(s => s.Lines.Count(l => l.Kind == '+'));
    public int Gone => Spots.Sum(s => s.Lines.Count(l => l.Kind == '-'));

    /// <summary>Why it can't be put in: the change has a picture or the like, whose content isn't in a text, or something that's no file.</summary>
    public bool Opaque { get; init; }
}

public enum Fit { Yes, Already, No }

/// <summary>
/// Reads a change the way git writes it down, and puts it into a source folder. It comes from strangers, so SourceBK does
/// that itself instead of handing it to another program: it only ever touches files inside the folder, never through a
/// link, and never anything of git's. Either all of it goes in or nothing.
/// </summary>
public static class Patch
{
    public const int Most = 4 << 20; // Bytes.

    /// <summary>Every byte is a letter, so that whatever an unusual encoding says stays the same.</summary>
    static readonly Encoding Bytes = Encoding.Latin1;

    public static List<Touched> Read(byte[] diff)
    {
        string[] lines = Bytes.GetString(diff).Split('\n');
        List<Touched> all = [];
        int i = 0;
        while (i < lines.Length)
        {
            if (!lines[i].StartsWith("diff --git ", StringComparison.Ordinal)) { i++; continue; }
            (string? from, string? to) = Both(lines[i++][11..].TrimEnd('\r'));
            bool opaque = false, made = false, gone = false;
            List<Spot> spots = [];
            for (; i < lines.Length && !lines[i].StartsWith("diff --git ", StringComparison.Ordinal); i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.StartsWith("new file mode ", StringComparison.Ordinal)) made = true;
                if (line.StartsWith("deleted file mode ", StringComparison.Ordinal)) gone = true;
                // 120000 is a link and 160000 another project.
                if ((line.StartsWith("new file mode ", StringComparison.Ordinal) || line.StartsWith("deleted file mode ", StringComparison.Ordinal) || line.StartsWith("new mode ", StringComparison.Ordinal) || line.StartsWith("index ", StringComparison.Ordinal)) && line.Split(' ')[^1] is "120000" or "160000") opaque = true;
                else if (line.StartsWith("Binary ", StringComparison.Ordinal) || line.StartsWith("GIT ", StringComparison.Ordinal)) opaque = true;
                else if (line.StartsWith("rename from ", StringComparison.Ordinal)) from = Name(line[12..], false);
                else if (line.StartsWith("rename to ", StringComparison.Ordinal)) to = Name(line[10..], false);
                else if (line.StartsWith("copy from ", StringComparison.Ordinal)) throw new Problem(Lang.Fixes.NoSense);
                else if (line.StartsWith("--- ", StringComparison.Ordinal)) from = Name(line[4..], true) ?? from;
                else if (line.StartsWith("+++ ", StringComparison.Ordinal)) to = Name(line[4..], true) ?? to;
                else if (line.StartsWith("@@ ", StringComparison.Ordinal)) { (Spot spot, i) = Take(lines, i); spots.Add(spot); }
            }
            if (made) from = null;
            if (gone) to = null;
            if (from == null && to == null) throw new Problem(Lang.Fixes.NoSense);
            all.Add(new(from, to, spots) { Opaque = opaque });
        }
        return all;
    }

    /// <summary>One spot, from "@@ -12,3 +12,4 @@" on. Its own numbers say where it ends, so a line in it can look like anything.</summary>
    static (Spot Spot, int Last) Take(string[] lines, int at)
    {
        string[] words = lines[at].Split(' ');
        static (int At, int Count) Numbers(string text, char sign)
        {
            string[] parts = text.TrimStart(sign).Split(',');
            return text.StartsWith(sign) && int.TryParse(parts[0], out int from) && from >= 0 && (parts.Length == 1 || int.TryParse(parts[1], out _)) ? (from, parts.Length == 1 ? 1 : int.Parse(parts[1])) : throw new Problem(Lang.Fixes.NoSense);
        }
        if (words.Length < 4) throw new Problem(Lang.Fixes.NoSense);
        ((int from, int before), (_, int after)) = (Numbers(words[1], '-'), Numbers(words[2], '+'));
        if (before < 0 || after < 0) throw new Problem(Lang.Fixes.NoSense);
        Spot spot = new(from, []);
        int i = at;
        while (before > 0 || after > 0)
        {
            if (++i >= lines.Length) throw new Problem(Lang.Fixes.NoSense);
            string line = lines[i];
            char kind = line.Length == 0 ? ' ' : line[0]; // Some sites leave out the space of an empty line.
            if (kind == '\\') continue;
            if (kind is not (' ' or '-' or '+')) throw new Problem(Lang.Fixes.NoSense);
            if (kind != '+') before--;
            if (kind != '-') after--;
            spot.Lines.Add((kind, line.Length == 0 ? "" : line[1..]));
            if (before < 0 || after < 0) throw new Problem(Lang.Fixes.NoSense);
            if (i + 1 < lines.Length && lines[i + 1].StartsWith("\\ ", StringComparison.Ordinal) && kind != '-') spot.EndsBare = true;
        }
        return (spot, i);
    }

    /// <summary>The two names in "a/some file b/some file". They're only needed if nothing else says them, and then they're the same.</summary>
    static (string? From, string? To) Both(string text)
    {
        if (text.StartsWith('"')) return (null, null);
        int half = text.Length / 2;
        return text.Length > 5 && text.Length % 2 == 1 && text[half] == ' ' && text[..half].StartsWith("a/", StringComparison.Ordinal) && text[(half + 1)..].StartsWith("b/", StringComparison.Ordinal) && text[2..half] == text[(half + 3)..] ? (Name(text[..half], true), Name(text[..half], true)) : (null, null);
    }

    /// <summary>A file's name as git writes it: with "a/" or "b/" in front, and in quotes if there's something unusual in it. Null for no file.</summary>
    static string? Name(string text, bool side)
    {
        text = text.TrimEnd('\t');
        if (text == "/dev/null") return null;
        if (text is ['"', .. string inner, '"'])
        {
            List<byte> bytes = [];
            for (int i = 0; i < inner.Length; i++)
            {
                if (inner[i] != '\\') { bytes.Add((byte)inner[i]); continue; }
                if (++i >= inner.Length) throw new Problem(Lang.Fixes.NoSense);
                if (inner[i] is >= '0' and <= '3' && i + 2 < inner.Length) { bytes.Add((byte)((inner[i] - '0') * 64 + (inner[i + 1] - '0') * 8 + (inner[i + 2] - '0'))); i += 2; }
                else bytes.Add((byte)(inner[i] switch { 't' => '\t', 'n' => '\n', 'r' => '\r', var c => c }));
            }
            text = Encoding.UTF8.GetString([.. bytes]);
        }
        else text = Encoding.UTF8.GetString(Bytes.GetBytes(text));
        if (side) text = text.Length > 2 && text[1] == '/' ? text[2..] : throw new Problem(Lang.Fixes.NoSense);
        // Names that Windows would take for something else, or that lead out of the folder.
        string[] parts = text.Split('/');
        if (text.Any(c => char.IsControl(c) || c is '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|') || parts.Any(p => p.Length == 0 || p.Trim() is "." or ".." || p.EndsWith('.') || p.EndsWith(' ') || p.StartsWith(".git", StringComparison.OrdinalIgnoreCase) && p.Equals(".git", StringComparison.OrdinalIgnoreCase)))
            throw new Problem(Lang.Download.Outside(text));
        return text;
    }

    /// <summary>A file as lines, without what ends each one. "Returns" says whether that's "\r\n".</summary>
    sealed record Text(List<string> Lines, bool Returns, bool EndsBare)
    {
        public static Text Of(byte[] file)
        {
            string all = Bytes.GetString(file);
            bool returns = all.Count(c => c == '\n') is > 0 and var breaks && all.Split("\r\n").Length - 1 > breaks / 2, bare = all.Length > 0 && !all.EndsWith('\n');
            List<string> lines = [.. all.Split('\n')];
            if (!bare) lines.RemoveAt(lines.Count - 1);
            return new(lines, returns, bare);
        }

        public byte[] Out() => Bytes.GetBytes(string.Join('\n', Lines) + (EndsBare || Lines.Count == 0 ? "" : "\n"));
    }

    static bool Like(string a, string b) => a.AsSpan().TrimEnd('\r').SequenceEqual(b.AsSpan().TrimEnd('\r'));

    /// <summary>Where these lines are, as near as possible to where they should be, but not before "first". Or -1.</summary>
    static int Find(List<string> all, List<string> lines, int near, int first)
    {
        int last = all.Count - lines.Count;
        near = Math.Clamp(near, first, Math.Max(first, last));
        for (int away = 0; near - away >= first || near + away <= last; away++)
        {
            if (near + away <= last && There(near + away)) return near + away;
            if (away > 0 && near - away >= first && near - away <= last && There(near - away)) return near - away;
        }
        return -1;

        bool There(int at)
        {
            for (int i = 0; i < lines.Count; i++) if (!Like(all[at + i], lines[i])) return false;
            return true;
        }
    }

    /// <summary>One file with a change in it, or what's wrong with that. "Already" if everything is as it would be afterwards.</summary>
    static (Fit Fit, byte[]? File) Turn(byte[] file, List<Spot> spots)
    {
        Text text = Text.Of(file);
        List<string> lines = [.. text.Lines];
        int moved = 0, shift = 0, first = 0, had = 0; // How far the file has moved from where the change expects it, and how much longer it is by now.
        bool bare = text.EndsBare;
        foreach (Spot spot in spots)
        {
            List<string> before = spot.Side('+'), after = spot.Side('-');
            int near = Math.Max(0, spot.At - (before.Count == 0 ? 0 : 1)) + moved + shift;
            int old = before.Count == 0 && lines.Count > 0 ? -1 : Find(lines, before, near, first), there = after.Count == 0 ? -1 : Find(lines, after, near, first);
            // Something that's added at the end of a file leaves the lines before it as they were, so both are found in the same place. Then the longer one is right.
            if (there >= 0 && (old < 0 || Math.Abs(there - near) < Math.Abs(old - near) || there == old && after.Count > before.Count)) { had++; moved += there - near; first = there + after.Count; shift += after.Count - before.Count; continue; }
            if (old < 0) return (Fit.No, null);
            moved += old - near;
            List<string> made = [];
            int at = old;
            foreach ((char kind, string line) in spot.Lines)
                if (kind == '+') made.Add(text.Returns ? line.TrimEnd('\r') + "\r" : line.TrimEnd('\r'));
                else { if (kind == ' ') made.Add(lines[at]); at++; }
            bool end = old + before.Count == lines.Count;
            lines.RemoveRange(old, before.Count);
            lines.InsertRange(old, made);
            if (end) bare = spot.EndsBare && made.Count > 0;
            if (bare && end) lines[^1] = lines[^1].TrimEnd('\r');
            shift += after.Count - before.Count;
            first = old + made.Count;
        }
        return had == spots.Count && spots.Count > 0 ? (Fit.Already, null) : (Fit.Yes, new Text(lines, text.Returns, bare).Out());
    }

    /// <summary>
    /// Puts a change into a source folder. "Already" if the project has it by now, and then nothing is done. If some file
    /// doesn't fit, nothing is done either, and "stuck" has those. "made" are the files that weren't there before.
    /// </summary>
    public static Fit Apply(string folder, List<Touched> files, out List<string> stuck, out List<string> made)
    {
        (stuck, made) = ([], []);
        string At(string path)
        {
            string at = Path.GetFullPath(Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar)));
            return Files.Inside(folder, at) && at.Length > folder.Length && Files.Straight(folder, at) ? at : throw new Problem(Lang.Download.Outside(path));
        }
        List<(string? Delete, string? Write, byte[]? Content)> plan = [];
        int had = 0;
        foreach (Touched file in files)
        {
            string? from = file.From == null ? null : At(file.From), to = file.To == null ? null : At(file.To);
            bool moves = from != null && to != null && from != to;
            if (file.Opaque || Directory.Exists(to ?? from) || from != null && Files.Linked(from) || to != null && Files.Linked(to)) { stuck.Add(file.Path); continue; }
            if (from == null)
            {
                byte[] content = Turn([], file.Spots) is (Fit.Yes, { } whole) ? whole : [];
                if (!File.Exists(to)) { plan.Add((null, to, content)); made.Add(file.To!); }
                else if (Same(File.ReadAllBytes(to!), content)) had++;
                else stuck.Add(file.Path);
                continue;
            }
            if (to == null)
            {
                if (!File.Exists(from)) had++;
                else if (Turn(File.ReadAllBytes(from), file.Spots) is (Fit.Yes, { Length: 0 }) || file.Spots.Count == 0 && new FileInfo(from).Length == 0) plan.Add((from, null, null));
                else stuck.Add(file.Path);
                continue;
            }
            if (moves && !File.Exists(from) && File.Exists(to) && (file.Spots.Count == 0 || Turn(File.ReadAllBytes(to), file.Spots).Fit == Fit.Already)) { had++; continue; }
            if (!File.Exists(from) || moves && File.Exists(to)) { stuck.Add(file.Path); continue; }
            if (!moves && file.Spots.Count == 0) { had++; continue; } // Only whether it can be started on Linux.
            (Fit fit, byte[]? turned) = file.Spots.Count == 0 ? (Fit.Yes, File.ReadAllBytes(from)) : Turn(File.ReadAllBytes(from), file.Spots);
            if (fit == Fit.Already && !moves) had++;
            else if (fit != Fit.Yes) stuck.Add(file.Path);
            else { plan.Add((moves ? from : null, to, turned)); if (moves) made.Add(file.To!); }
        }
        if (stuck.Count > 0) { made = []; return Fit.No; }
        if (plan.Count == 0) { made = []; return had > 0 ? Fit.Already : Fit.No; }
        foreach ((string? delete, string? write, byte[]? content) in plan)
        {
            if (write != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(write)!);
                using FileStream output = new(write, FileMode.Create, FileAccess.Write);
                output.Write(content!);
            }
            if (delete != null) { Files.Loose(delete); File.Delete(delete); }
        }
        return Fit.Yes;
    }

    static bool Same(byte[] a, byte[] b) => Bytes.GetString(a).Replace("\r\n", "\n") == Bytes.GetString(b).Replace("\r\n", "\n");
}
