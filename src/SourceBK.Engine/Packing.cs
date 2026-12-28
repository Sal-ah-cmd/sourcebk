namespace SourceBK;

/// <summary>
/// Many programs need folders next to them that no build tool knows about, such as brushes or examples. The project's own
/// script copies them there after building. This finds those copies and turns them into "keep" lines.
/// </summary>
public static class Packing
{
    static readonly HashSet<string> Copies = new(StringComparer.OrdinalIgnoreCase) { "cp", "copy", "xcopy", "copy-item", "mv", "move-item" };

    /// <summary>"pack" is where the project's script puts the finished program: a file, a folder, or empty if it isn't known.</summary>
    public static List<string> Beside(Project project, Hints hints, string pack)
    {
        List<string> keep = [];
        HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase);
        List<(Command Command, List<string> From, string To)> copies = [];
        foreach (Command command in hints.Commands)
        {
            string name = command.Words[0];
            if (name is "mkdir" or "md") foreach (string made in command.Words.Skip(1).Where(w => !w.StartsWith('-'))) folders.Add(Workflow.Join(command.Folder, made));
            if (!Copies.Contains(name)) continue;
            bool slashes = name.Equals("copy", StringComparison.OrdinalIgnoreCase) || name.Equals("xcopy", StringComparison.OrdinalIgnoreCase);
            List<string> paths = [.. command.Words.Skip(1).Where(w => !w.StartsWith('-') && !(slashes && w.Length <= 3 && w.StartsWith('/')))];
            if (paths.Count >= 2) copies.Add((command, paths[..^1], paths[^1]));
        }

        // The folder that's being packed: given, or wherever the script copies a program to.
        string root;
        if (pack.Length > 0)
        {
            root = Workflow.Join("", pack);
            if (Ends(root)) root = Folder(root);
        }
        else
        {
            (Command Command, List<string> From, string To) hit = copies.FirstOrDefault(c => c.From.Any(Ends));
            if (hit.Command == null) return keep;
            root = Workflow.Join(hit.Command.Folder, hit.To);
            if (Ends(root)) root = Folder(root);
        }
        if (root.Length == 0 || root[0] is '/' or '~' || root.Contains('$')) return keep;
        string bin = root.EndsWith("/bin", StringComparison.OrdinalIgnoreCase) ? root[^3..] : ""; // Programs with a "bin" keep the rest next to it.
        if (bin.Length > 0) root = root[..^4];
        folders.Add(root);

        foreach ((Command command, List<string> from, string to) in copies)
        {
            string target = Workflow.Join(command.Folder, to);
            if (!Under(root, target)) continue;
            foreach (string each in from.Select(f => Workflow.Join(command.Folder, f)).SelectMany(f => Spread(project, f)))
            {
                bool mine = project.Has(each) || project.HasFolder(each) && each.Length > 0, made = !mine && Under(root, each) && each.Length > root.Length;
                if (!mine && !made || Ends(each)) continue;
                bool into = from.Count > 1 || to.EndsWith('/') || folders.Contains(target) || project.HasFolder(target) || to is "." or "./";
                string at = Path.GetRelativePath("/" + root, "/" + (into ? $"{target}/{each.Split('/')[^1]}" : target)).Replace('\\', '/');
                string source = made ? "try: {out}/" + Path.GetRelativePath("/" + root, "/" + each).Replace('\\', '/') : each;
                keep.Add(at == source.Split('/')[^1] ? source : $"{source} -> {at}");
                if (project.HasFolder(each) || made) folders.Add(into ? $"{target}/{each.Split('/')[^1]}" : target);
            }
        }
        return keep.Count <= 200 ? [.. keep.Distinct()] : [];
    }

    static bool Ends(string path) => path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    static string Folder(string path) => path.Contains('/') ? path[..path.LastIndexOf('/')] : ".";
    static bool Under(string root, string path) => path.Equals(root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>"folder/*" stands for everything in that folder.</summary>
    static IEnumerable<string> Spread(Project project, string path)
    {
        if (!path.Contains('*')) return [path];
        System.Text.RegularExpressions.Regex fits = Project.Pattern(path);
        int depth = path.Count(c => c == '/') + 1;
        return project.Files.Select(f => string.Join('/', f.Split('/').Take(depth))).Distinct().Where(f => fits.IsMatch(f)).Take(200);
    }
}
