using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace SourceBK;

/// <summary>Opens a file of source code to change it. Never the way Explorer would: that starts a script instead of showing it.</summary>
static class Editor
{
    /// <summary>How a file is opened. Tests put something else here.</summary>
    internal static Action<string> Start { get; set; } = file =>
    {
        if (!OperatingSystem.IsWindows()) return;
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string editor = new[] { Path.Combine(local, "Programs", "Microsoft VS Code", "Code.exe"), Path.Combine(programs, "Microsoft VS Code", "Code.exe"), Path.Combine(programs, "Notepad++", "notepad++.exe") }.FirstOrDefault(File.Exists)
            ?? Path.Combine(Environment.SystemDirectory, "notepad.exe");
        using (Process.Start(new ProcessStartInfo(editor, [file]) { UseShellExecute = false })) { }
    };

    public static void Open(Shell shell, string file)
    {
        try { Start(file); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException) { shell.Say(Lang.Edits.CouldntOpen(file, ex.Message)); }
    }
}

/// <summary>
/// Finds one file of a program: of the finished one, to put another in its place, or of its source code ("code"), to change it.
/// </summary>
sealed class FindFilePage(string id, bool code) : Page
{
    const int Most = 40;
    static readonly Dictionary<string, string[]> Endings = new()
    {
        ["pictures"] = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".svg", ".ico", ".tga", ".tif", ".tiff", ".dds", ".aseprite", ".ase"], ["sounds"] = [".wav", ".ogg", ".mp3", ".flac", ".opus", ".mid", ".xm", ".mod", ".it"],
        ["texts"] = [".txt", ".json", ".xml", ".ini", ".cfg", ".po", ".mo", ".qm", ".ts", ".lang", ".csv", ".md", ".html", ".css", ".yml", ".yaml", ".toml", ".tr", ".strings"],
    };

    readonly TextBox search = new() { PlaceholderText = Lang.Swaps.Search, MinWidth = 240 };
    string kind = "";
    List<string>? files;
    string? trouble;
    string going = Lang.Edits.Looking;
    bool working;
    CancellationTokenSource stop = new();

    public override string Title => code ? Lang.Edits.Heading : Lang.Swaps.Heading;

    public override async void Opened()
    {
        AutomationProperties.SetName(search, Lang.Swaps.Search);
        search.TextChanged += (_, _) => Draw();
        Shell.Focus(search, 0);
        if (Library.Find(id) is not { } entry) return;
        if (!code)
        {
            files = [.. (entry.Installed?.Files.Keys ?? Enumerable.Empty<string>()).Where(f => f != entry.Installed!.Start?.Replace('\\', '/'))];
            Draw();
            return;
        }
        try { files = [.. await Task.Run(() => Library.Code(entry, p => going = Say.Doing(p), stop.Token))]; }
        catch (OperationCanceledException) { return; }
        catch (Problem ex) { trouble = ex.Message; }
        Draw();
    }

    public override void Changed() => Draw();

    /// <summary>Someone may be typing.</summary>
    void Draw()
    {
        int caret = search.CaretIndex;
        bool focus = search.IsFocused;
        Redraw();
        if (focus) Shell.Focus(search, caret);
    }

    List<string> Fitting()
    {
        string[] words = (search.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. files!.Where(f => words.All(w => f.Contains(w, StringComparison.OrdinalIgnoreCase)) && (kind.Length == 0 || Endings[kind].Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)))
            .OrderBy(f => f.Count(c => c == '/')).ThenBy(f => f, StringComparer.OrdinalIgnoreCase)];
    }

    public override Control Body()
    {
        if (Library.Find(id, true) is not { } entry) return Ui.Text(Lang.Common.NotHere);
        (search.Parent as Panel)?.Children.Remove(search);
        if (trouble != null) return Ui.Note(Ui.Text(trouble));
        if (files == null) return Ui.Quiet(going);
        ComboBox kinds = Ui.Small(Lang.Swaps.Kinds, [(Lang.Swaps.All, ""), (Lang.Swaps.Pictures, "pictures"), (Lang.Swaps.Sounds, "sounds"), (Lang.Swaps.Texts, "texts")], kind, to => { if (kind != to) { kind = to; Draw(); } });
        List<string> fit = Fitting();
        string root = code ? entry.Folder.Source : entry.Folder.App;
        List<Control> rows = [.. fit.Take(Most).Select(f => Line(entry, f, Path.Combine(root, f.Replace('/', Path.DirectorySeparatorChar))))];
        return Ui.Column(16, Ui.Quiet(code ? $"{Lang.Edits.About} {Lang.Edits.Safe}" : $"{Lang.Swaps.About} {Lang.Swaps.InCode}"), Ui.Flow(search, kinds),
            rows.Count == 0 ? Ui.Quiet(Lang.Swaps.None) : Ui.Rows(rows), fit.Count > Most ? Ui.Quiet(Lang.Swaps.More(fit.Count - Most)) : null);
    }

    Grid Line(Entry entry, string path, string at)
    {
        string name = path.Split('/')[^1], folder = path.Contains('/') ? path[..path.LastIndexOf('/')] + ", " : "";
        long size = File.Exists(at) ? new FileInfo(at).Length : 0;
        bool text = code && Edits.Readable(at);
        Button swap = Ui.Button(code ? Lang.Edits.Swap : Lang.Swaps.Swap, () => Pick(entry, path)), edit = Ui.Button(Lang.Edits.Edit, () => Edit(entry, path));
        AutomationProperties.SetName(swap, $"{swap.Content}, {path}");
        AutomationProperties.SetName(edit, $"{edit.Content}, {path}");
        swap.IsEnabled = edit.IsEnabled = !working;
        return Ui.Sides(Ui.Column(2, Ui.Text(name, bold: true), Ui.Quiet($"{folder}{(size is > 0 and < 1 << 20 ? Lang.Swaps.Kilobytes((size + 1023) / 1024) : Ui.Size(size))}", "Small")), text ? Ui.Row(8, edit, swap) : swap);
    }

    async void Edit(Entry entry, string path)
    {
        working = true;
        Draw();
        string? file = null;
        bool good = await Shell.Try(() => file = Library.Edit(entry, path));
        working = false;
        if (!good) { Draw(); return; }
        Leave();
        Editor.Open(Shell, file!);
        Shell.Say(Lang.Edits.File(file!), true);
    }

    async void Pick(Entry entry, string path)
    {
        string end = Path.GetExtension(path);
        IReadOnlyList<IStorageFile> picked = await Shell.StorageProvider.OpenFilePickerAsync(new() { Title = Lang.Swaps.PickFor(path.Split('/')[^1]), FileTypeFilter = [new(end.Length == 0 ? Lang.Common.Everything : $"*{end}") { Patterns = [end.Length == 0 ? "*" : $"*{end}"] }] });
        if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } file) Put(entry, path, file);
    }

    async void Put(Entry entry, string path, string file)
    {
        working = true;
        Draw();
        string at = code ? Path.Combine(entry.Folder.Source, path) : Swaps.Original(entry.Folder.App, path);
        string? sizes = Sizes(at, file);
        bool good = await Shell.Try(() => { if (code) Library.Edit(entry, path, file); else Library.Replace(entry, path, file); });
        working = false;
        if (!good) { Draw(); return; }
        Leave();
        Shell.Say(string.Join(' ', new[] { code ? Lang.Edits.Waits : Library.Find(id) is { } now && Swaps.Fits(now.Folder.App, now.Installed, now.Folder) ? Lang.Swaps.Done(path) : Lang.Swaps.Later, sizes, !code && Path.GetExtension(path).ToLowerInvariant() is ".dll" or ".exe" ? Lang.Swaps.Runs : null }.OfType<string>()), true);
    }

    /// <summary>A picture of another size often ends up cut off or stretched. Null if both are alike, or if it's none.</summary>
    static string? Sizes(string theirs, string mine)
    {
        try
        {
            using Bitmap a = new(theirs), b = new(mine);
            return a.PixelSize == b.PixelSize ? null : Lang.Swaps.Sizes(Lang.Swaps.Pixels(a.PixelSize.Width, a.PixelSize.Height), Lang.Swaps.Pixels(b.PixelSize.Width, b.PixelSize.Height));
        }
        catch (Exception) { return null; } // Whatever a file that isn't a picture leads to.
    }

    /// <summary>Back to the program's page, which shows what's been changed.</summary>
    void Leave()
    {
        stop.Cancel();
        Shell.Back();
    }

    /// <summary>A file dropped on this page goes where there's just one of its name.</summary>
    public override bool Drop(string file)
    {
        if (files == null || working || Library.Find(id, true) is not { } entry || !File.Exists(file)) return false;
        List<string> same = [.. files.Where(f => f.Split('/')[^1].Equals(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase))];
        if (same.Count != 1) { Shell.Say(same.Count == 0 ? Lang.Swaps.NoneOfThatName(Path.GetFileName(file)) : Lang.Swaps.SeveralOfThatName(Path.GetFileName(file))); return true; }
        Put(entry, same[0], file);
        return true;
    }
}
