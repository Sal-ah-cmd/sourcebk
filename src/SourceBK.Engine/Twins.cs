namespace SourceBK;

/// <summary>
/// Some projects keep a file or a folder in one place and lead to it from others. On Windows, Git and zips leave only a small
/// text file there, with the name of the real place in it, because links need an administrator. Builds stumble over that. So
/// a copy takes its place, but only of something in the same project: a link could name anything on this PC.
/// </summary>
static class Twins
{
    const long Most = 512L << 20;
    const int Many = 50_000;

    /// <summary>"links" are the small text files. Returns those that are copies now.</summary>
    public static List<string> Fill(string folder, IEnumerable<string> links, Action<string> log)
    {
        HashSet<string> open = new(links.Select(l => Path.Combine(folder, l.Replace('/', Path.DirectorySeparatorChar))), Files.Names);
        List<string> done = [], left = [];
        long bytes = 0;
        int count = 0;
        while (open.Count > 0) Do(open.First());
        if (done.Count > 0) log($"Put copies in place of {done.Count} links between the project's own folders");
        if (left.Count > 0) log($"Left alone, because they lead out of the project or nowhere: {string.Join(", ", left.Take(10))}");
        return done;

        void Do(string link)
        {
            open.Remove(link); // Right away: two that lead to each other would never end.
            string name = Path.GetRelativePath(folder, link).Replace('\\', '/');
            if (!Files.Inside(folder, link) || !Files.Straight(folder, link) || !File.Exists(link) || new FileInfo(link).Length > 4096) return;
            string says = File.ReadAllText(link);
            if (says.Length == 0 || says.Any(c => char.IsControl(c) || c == ':') || says[0] is '/' or '\\') { left.Add(name); return; }
            string real = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(link)!, says)));
            if (!Files.Inside(folder, real) || Files.Inside(real, link) || Path.GetRelativePath(folder, real).Split(Path.DirectorySeparatorChar).Contains(".git", StringComparer.OrdinalIgnoreCase)) { left.Add(name); return; }
            // What it leads to, or a folder on the way there, can be such a link itself.
            for (string at = real; at.Length > folder.Length; at = Path.GetDirectoryName(at)!) if (open.TryGetValue(at, out string? first)) { Do(first); break; }
            if (File.Exists(real))
            {
                if (!Room(new FileInfo(real).Length, 1)) { left.Add(name); return; }
                File.Delete(link);
                File.Copy(real, link);
            }
            else if (Directory.Exists(real))
            {
                foreach (string inner in open.Where(o => Files.Inside(real, o)).ToList()) if (open.Contains(inner)) Do(inner);
                List<string> all = Files.List(real);
                if (!File.Exists(link) || !Room(all.Sum(f => new FileInfo(Path.Combine(real, f)).Length), all.Count)) { left.Add(name); return; }
                File.Delete(link);
                Files.Copy(real, link);
            }
            else { left.Add(name); return; }
            done.Add(name);
        }

        // A small project can have links that lead to each other, and grow with every copy.
        bool Room(long more, int files) => (bytes += more) <= Most && (count += files) <= Many;
    }

    /// <summary>Takes the copies away again, before something else brings the small text files back.</summary>
    public static void Clear(string folder, IEnumerable<string> done)
    {
        foreach (string name in done)
        {
            string at = Path.Combine(folder, name);
            if (!Files.Inside(folder, at) || !Files.Straight(folder, at)) continue;
            if (Directory.Exists(at)) Files.Delete(at);
            else if (File.Exists(at)) { Files.Loose(at); File.Delete(at); }
        }
    }
}
