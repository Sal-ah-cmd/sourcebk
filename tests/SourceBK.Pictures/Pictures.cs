using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SourceBK;

// Goes through the window without a screen, with a made-up library, and saves a picture of every page.
// The same run clicks its way through, so a page that crashes or a button that does nothing shows up here.
string folder = Path.GetFullPath(args.ElementAtOrDefault(0) ?? "pictures"), temp = Directory.CreateTempSubdirectory("sourcebk-").FullName;
Directory.CreateDirectory(folder);
Environment.SetEnvironmentVariable("ASEPRITE_UPDATER_HOME", Path.Combine(temp, "updater"));
Shell.Still = true;
AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new() { UseHeadlessDrawing = false }).With(new FontManagerOptions { DefaultFamilyName = "Open Sans" }).SetupWithoutStarting();

int problems = 0;
AutomationPeer? reader = null;
string exe = OperatingSystem.IsWindows() ? "aseprite.exe" : "aseprite";
Write(Path.Combine(temp, "updater", "Aseprite", exe), "x");
Write(Path.Combine(temp, "updater", "Aseprite", ".version"), "v1.3.18.7");
Made made = new();
Library library = new(new Home(Path.Combine(temp, "home")), null, made, made);
string game = Path.Combine(temp, "My games", "Storm");
Write(Path.Combine(game, "CMakeLists.txt"), "project(storm)");
Write(Path.Combine(game, "main.c"), "int main(void) { return 0; }");
Shell shell = new(library);
shell.Show();
shell.Home();
Picture("start");

// Adding
TextBox box = Find<TextBox>("Link to the source code");
box.Text = "https://github.com/tildearrow/furnace/releases";
Picture("add");
Click("See the steps");
Picture("steps");
Click("‹  Back");
Find<TextBox>("Link to the source code").Text = "https://github.com/someone/tile-painter";
Wait(1.5);
Picture("can't build this one");
Find<TextBox>("Link to the source code").Text = "hello there";
Wait(1);
Picture("not a link");
Find<TextBox>("Link to the source code").Text = "https://github.com/strangers/tracker";
Wait(1.5);
Picture("not tried yet");
Click("See the steps");
Picture("steps it worked out");
Click("‹  Back");
Click("Try it");
Wait(2);
Picture("failed without a recipe");
library.Remove(library.Find("tracker")!);

// Code without a release, a zip and a folder
shell.Work.Clear();
shell.Home();
Find<TextBox>("Link to the source code").Text = "https://github.com/strangers/untagged";
Wait(1.5);
Picture("no releases");
Find<TextBox>("Link to the source code").Text = "https://example.com/files/paint-1.2.zip";
Wait(1.5);
Picture("a link to a zip");
Click("Look at it");
Wait(1);
Picture("a zip");
Find<TextBox>("Link to the source code").Text = Path.Combine(temp, "nothing here");
Wait(1.5);
Picture("no such folder");
shell.Open(new AddPage(Path.Combine(game, "CMakeLists.txt"))); // As if it had been dropped on the window.
Wait(1.5);
Picture("a folder");
Click("See the steps");
Picture("steps for a folder");
Click("‹  Back");
Click("Try it");
Done();
Check("a folder is built", library.Find("storm")?.Installed != null);
Picture("a folder, built");
made.Code = Versions.Code(new(2026, 12, 28, 16, 5, 0, TimeSpan.Zero), "0123456789012345678901234567890123456789");
Click("Look for changes");
Wait(1);
Done();
Check("and built again", library.Find("storm")?.Installed?.Version == made.Code);
Click("Versions");
Wait(1);
Picture("versions of a folder");
Click("Go back");
Wait(2);
Check("went back to the one before", library.Find("storm")?.Installed is { } earlier && earlier.Version != made.Code);
Picture("a folder, gone back");
library.Look(library.Change(library.Find("storm")!, c => c with { Version = null }));
shell.Home();
Picture("the folder has changed");
library.Remove(library.Find("storm")!);

// The newest code of a project that has releases
shell.Work.Clear();
shell.Home();
Find<TextBox>("Link to the source code").Text = "https://github.com/strangers/storm";
Wait(1.5);
Click("Use its newest code");
Wait(1);
Picture("newest code");
Click("Use its releases");
Wait(1);
Click("Try it");
Done();
Check("a release is built", library.Find("storm")?.Installed?.Version == "v0.6.8.3");
Click("Versions");
Wait(1);
Picture("versions without a recipe");
Find<Avalonia.Controls.Primitives.ToggleButton>("Newest code instead of releases").IsChecked = true;
Wait(1);
Picture("versions of the newest code");
Check("follows the newest code", library.Find("storm")?.Choices.Latest == made.Code);
Click("‹  Back");
Picture("newer code");
Click("Update now");
Done();
Check("newest code is built", library.Find("storm")?.Installed?.Version == made.Code);

// What SourceBK doesn't do without asking: other steps than before, a release that was changed, and scripts that parts bring
made.Extra = "option(STORM_WERROR \"Stop at warnings\" ON)";
made.Code = Versions.Code(new(2026, 12, 28, 18, 30, 0, TimeSpan.Zero), "9123456789012345678901234567890123456789");
library.Look(library.Find("storm")!);
shell.Home();
Click("Update now");
Done();
Picture("another way");
Check("nothing was built in another way", library.Find("storm")?.Installed?.Version != made.Code);
Click("See what's different");
Picture("what's different");
Click("Build it");
Done();
Check("built once it was agreed to", library.Find("storm")?.Installed?.Version == made.Code);
library.Look(library.Change(library.Find("storm")!, c => c with { Code = null }));
made.Ids["v0.6.8.3"] = "2222";
shell.Home();
Click("Update now");
Done();
Picture("changed after it came out");
library.Add(RecipeBook.Bundled.For("Pixelorama")!);
shell.Home();
Picture("list with a question");
library.Remove(library.Find("pixelorama")!);
shell.Work.Clear();
shell.Home();
Click("Build it anyway");
Done();
Check("built anyway", library.Find("storm")?.Installed?.Version == "v0.6.8.3");
Files.Write(library.Find("storm")!.Folder.Question, Json.Text(new Question { Release = "v0.6.8.3", Scripts = "npm rebuild better-sqlite3@12.4.1 @tiny/sound-box@2.1.0" }));
shell.Work.Clear();
shell.Home();
Picture("scripts of its parts");
Click("Allow them and try again");
Done();
Check("allowed", library.Find("storm")!.Choices.Scripts!.EndsWith("2.1.0"));
made.Extra = "";
made.Ids.Clear();
library.Remove(library.Find("storm")!);

// Dropped on the window
shell.Work.Clear();
shell.Home();
Avalonia.Input.DataTransfer dropped = new();
dropped.Add(Avalonia.Input.DataTransferItem.CreateFile(shell.StorageProvider.TryGetFolderFromPathAsync(new Uri(game)).GetAwaiter().GetResult()));
foreach (var type in new[] { Avalonia.Input.Raw.RawDragEventType.DragEnter, Avalonia.Input.Raw.RawDragEventType.DragOver, Avalonia.Input.Raw.RawDragEventType.Drop }) shell.DragDrop(new(300, 200), type, dropped, Avalonia.Input.DragDropEffects.Copy);
Wait(1.5);
Check("a folder dropped on the window", Find<TextBox>("Link to the source code").Text == game && Find<Button>("Try it").IsEffectivelyEnabled);
shell.Work.Clear();
shell.Home();
Find<TextBox>("Link to the source code").Text = "furnace";
Wait(1);
made.Hold = new(false);
Click("Build it");
Wait(1);
shell.Beat();
Picture("building");
Check("one build at a time", shell.Work.Busy);
made.Hold.Set();
Wait(2);
Picture("up to date");
Check("built and installed", library.Find("furnace")?.Installed?.Version == "v0.6.8.3");

// A newer version, then one that fails
made.Tags.Insert(0, "v0.6.9");
library.Look(library.Find("furnace")!);
shell.Home();
Picture("newer version");
Click("Update now");
Wait(2);
Check("updated", library.Find("furnace")?.Installed?.Version == "v0.6.9");
made.Tags.Insert(0, "v0.7");
made.Broken = true;
Click("Check for updates");
Wait(2);
Picture("failed");
Click("Versions");
Wait(1);
Picture("versions");
Click("Go back");
Wait(2);
Check("went back", library.Find("furnace")?.Installed?.Version == "v0.6.8.3");
Picture("stays");

// More than one
made.Broken = false;
TakeOver.Take(library, RecipeBook.Bundled.For("Aseprite")!, Path.Combine(temp, "updater"), _ => { });
library.Look(library.Find("aseprite")!);
shell.Home();
Picture("list");
Click("Aseprite");
Click("Settings");
Wait(1);
Picture("settings", 2300);
library.Settings = library.Settings with { Theme = "dark" };
shell.Paint();
shell.Home();
Click("Aseprite");
Picture("dark");
Click("Settings");
Click("Customize");
Picture("theme", 1250);
Look.Apply(Application.Current!, new Theme
{
    Name = "Arcade", From = "dark", Corners = 2, Font = "Pixelify Sans", TextSize = 105,
    Colors = new() { ["background"] = "#171327", ["panels"] = "#110E1E", ["text"] = "#F1ECFF", ["quiet"] = "#8378A9", ["main"] = "#FFB02E", ["lines"] = "#332B52", ["good"] = "#5FE0A8", ["problem"] = "#FF7A9A" },
});
shell.Back();
shell.Back();
Picture("arcade");
shell.Width = 520;
shell.Height = 420;
Look.Apply(Application.Current!, Theme.Light with { TextSize = 140 });
Picture("small window, large text");

Console.WriteLine(problems == 0 ? "All good" : $"{problems} problems");
return problems == 0 ? 0 : 1;

void Wait(double seconds)
{
    DateTime end = DateTime.Now.AddSeconds(seconds);
    using Timer stuck = new(_ => { Console.WriteLine("FAIL: the window hangs"); Environment.Exit(3); }, null, TimeSpan.FromSeconds(seconds + 20), Timeout.InfiniteTimeSpan);
    while (DateTime.Now < end)
    {
        Dispatcher.UIThread.RunJobs();
        Thread.Sleep(20);
    }
}

/// Waits for the build to end.
void Done()
{
    for (int i = 0; i < 60 && shell.Work.Busy; i++) Wait(0.5);
    Wait(0.5);
}

void Picture(string name, double height = 0)
{
    double before = shell.Height;
    if (height > 0) shell.Height = height;
    Wait(0.7);
    AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
    shell.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    // Text that doesn't fit is the easiest thing to miss.
    foreach (TextBlock text in shell.GetVisualDescendants().OfType<TextBlock>())
        if (text.IsEffectivelyVisible && text.Text is { Length: > 0 } && text.TranslatePoint(new(text.Bounds.Width, 0), shell) is { } right && (right.X > shell.Bounds.Width + 1 || text.Bounds.Width < 4))
            Check($"{name}: \"{text.Text}\" fits", false);
    // A screen reader sees the window through these, and keeps the ones it has while pages come and go.
    HashSet<string> heard = [];
    void Hear(AutomationPeer peer) { heard.Add(peer.GetName()); foreach (AutomationPeer child in peer.GetChildren()) Hear(child); }
    Hear(reader ??= ControlAutomationPeer.CreatePeerForElement(shell));
    foreach (Button button in shell.GetVisualDescendants().OfType<Button>())
        if (button.IsEffectivelyVisible && (AutomationProperties.GetName(button) ?? button.Content as string) is { } label && !heard.Contains(label)) Check($"{name}: a screen reader finds \"{label}\"", false);
    if (height > 0) shell.Height = before;
    Wait(0.1);
}

T Find<T>(string name) where T : Control
{
    Wait(0.2); // A page only has its controls once it was laid out.
    return shell.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.IsEffectivelyVisible && (AutomationProperties.GetName(c) == name || c is Button { Content: string text } && text == name)) ??
    throw new InvalidOperationException($"There's no \"{name}\" here. There is: {string.Join(" | ", shell.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text))}");
}

void Click(string name)
{
    Button button = Find<Button>(name);
    if (!button.IsEffectivelyEnabled) throw new InvalidOperationException($"\"{name}\" is switched off.");
    button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    Wait(0.3);
}

void Check(string what, bool good)
{
    if (good) return;
    problems++;
    Console.WriteLine($"FAIL {what}");
}

static void Write(string file, string text)
{
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, text);
}

/// <summary>A project and a build place that only pretend.</summary>
sealed class Made : ISource, IBuildPlace
{
    public List<string> Tags { get; } = ["v0.6.8.3", "v0.6.8.2", "v0.6.8.1", "v0.6.8", "v0.6.7"];
    public bool Broken { get; set; }
    public string Extra { get; set; } = ""; // One more line in a project's CMakeLists.txt.
    public string Code { get; set; } = Versions.Code(new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), "8c5903ddf96717a94d1b4f227d1b968ad4f3fcb1");
    public ManualResetEventSlim Hold { get; set; } = new(true);

    public bool Handles(string link) => true;
    public Dictionary<string, string> Ids { get; } = [];
    public Dictionary<string, string> Releases(string link, CancellationToken cancel) =>
        (Address.Local(link) || Address.Archive(link) || link.Contains("untagged") ? [] : link.Contains("aseprite") ? ["v1.3.18.7", "v1.3.18.6", "v1.3.18-beta3", "v1.3.17"] : (List<string>)[.. Tags]).ToDictionary(t => t, t => Ids.GetValueOrDefault(t, "1111"));
    public string Newest(string link, IEnumerable<string> known, CancellationToken cancel) => Code;
    public string Fetch(string link, string release, string? id, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        foreach (string dir in new[] { "papers", "demos", "instruments", "wavetables" })
        {
            Directory.CreateDirectory(Path.Combine(folder, dir));
            File.WriteAllText(Path.Combine(folder, dir, "a.txt"), "x");
        }
        if (link.Contains("storm", StringComparison.OrdinalIgnoreCase)) File.WriteAllText(Path.Combine(folder, "CMakeLists.txt"), $"project(storm)\n{Extra}");
        if (id != null && Ids.GetValueOrDefault(release, "1111") is var now && now != id) throw new Unanswered(new() { Release = release, Moved = now }, "Changed.");
        return "0000";
    }

    public IReadOnlyList<string> Tracked(string folder) => Files.List(folder);
    public IReadOnlyList<string> Peek(string link, string release, string folder, IReadOnlyList<string> wanted, Action<Progress> say, CancellationToken cancel)
    {
        if (!link.Contains("strangers") && !Address.Local(link) && !Address.Archive(link)) return ["README.md"];
        File.WriteAllText(Path.Combine(folder, "CMakeLists.txt"), $"project({Address.Name(link).ToLowerInvariant()})");
        File.WriteAllText(Path.Combine(folder, "LICENSE"), "MIT License\n\nPermission is hereby granted, free of charge");
        return ["CMakeLists.txt", "LICENSE", "src/main.c"];
    }

    public string Name => "pretend";
    public IDisposable Enter(ProgramFolder program) { Directory.CreateDirectory(program.Work); return new MemoryStream(); }
    public IDisposable Try(ProgramFolder program) => new MemoryStream();
    public string Seen(ProgramFolder program, string path) => path;
    public void Forget(ProgramFolder program) { }
    public int Run(BuildRoom room, Step step, bool internet, Action<string> line, CancellationToken cancel)
    {
        if (!step.Run.Contains("--build")) return 0;
        line("[824/1294] Building CXX object");
        Hold.Wait(cancel);
        File.WriteAllText(Path.Combine(room.Program.Build, "furnace"), "x");
        File.WriteAllText(Path.Combine(room.Program.Build, "furnace.exe"), "x");
        string storm = Path.Combine(room.Program.Build, "storm");
        File.WriteAllBytes(storm, [0x7F, (byte)'E', (byte)'L', (byte)'F']);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(storm, File.GetUnixFileMode(storm) | UnixFileMode.UserExecute);
        return Broken ? 1 : 0;
    }
}
