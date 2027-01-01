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
Shell.Still = true;
AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new() { UseHeadlessDrawing = false }).With(new FontManagerOptions { DefaultFamilyName = "Open Sans" }).SetupWithoutStarting();

int problems = 0;
AutomationPeer? reader = null;
Made made = new();
string settings = Path.Combine(temp, "settings of all");
Backups.Homes = [("{appdata}", settings)];
SourceCheck.Get = (url, _) => System.Text.Encoding.UTF8.GetBytes(url.Contains("/compare/") ? url.Contains("66666") ? """{"status":"diverged"}""" : """{"status":"behind"}""" : url.Contains("branches-where-head") ? "[]" : url.Contains("/search/") ? """{"items":[{"full_name":"mapeditor/tiled","stargazers_count":12400}]}""" : url.Contains("/releases/") ? throw new Problem("not here")
    : url.Contains("strangers/tiled") ? About("strangers/tiled", DateTimeOffset.UtcNow.AddDays(-4), 2) : About(url[(url.IndexOf("/repos/", StringComparison.Ordinal) + 7)..], new(2016, 5, 1, 0, 0, 0, TimeSpan.Zero), 900));
static string About(string name, DateTimeOffset since, int stars) => $$"""{"id":1,"full_name":"{{name}}","owner":{"login":"{{name.Split('/')[0]}}","id":2},"created_at":"{{since:yyyy-MM-ddTHH:mm:ssZ}}","stargazers_count":{{stars}}}""";
SourceCheck.Missing = (_, _) => made.Away;
Makers.Get = (url, _) => System.Text.Encoding.UTF8.GetBytes(url.Contains("/pencil/") || url.Contains("/brush/") ? Published(url.Contains("/brush/") ? "brush" : "pencil") : "[]");
Makers.Fetch = (file, to, far, _) => { far(file.Size, file.Size); Pack(to, file.Name.Split('-')[0]); return Files.Hash(to); };
/// What a site says about two releases with two files each.
static string Published(string name) => $"[{string.Join(',', new[] { "0.6.8.3", "0.6.8.2" }.Select(v => $$"""{"tag_name":"v{{v}}","draft":false,"prerelease":false,"assets":[{{string.Join(',', new[] { "linux-x64", "linux-x64-lite", "win64", "macos" }.Select((s, i) => $$"""{"id":{{i}},"name":"{{name}}-{{v}}-{{s}}.tar.gz","size":{{(38 - i) << 20}},"digest":null,"browser_download_url":"https://github.com/strangers/{{name}}/releases/download/v{{v}}/{{name}}-{{v}}-{{s}}.tar.gz"}"""))}}]}"""))}]";
static void Pack(string to, string name)
{
    using System.IO.Compression.GZipStream zip = new(File.Create(to), System.IO.Compression.CompressionLevel.Fastest);
    using System.Formats.Tar.TarWriter tar = new(zip);
    tar.WriteEntry(new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, $"{name}/{name}") { Mode = (UnixFileMode)493, DataStream = new MemoryStream([0x7F, (byte)'E', (byte)'L', (byte)'F', 2, 1]) });
    tar.WriteEntry(new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, $"{name}/splash.txt") { DataStream = new MemoryStream("a picture"u8.ToArray()) });
}
AppControl.Read = () => 0;
Library library = new(new Home(Path.Combine(temp, "home")), null, made, made);
string game = Path.Combine(temp, "My games", "Storm");
Write(Path.Combine(game, "CMakeLists.txt"), "project(storm)");
Write(Path.Combine(game, "main.c"), "int main(void) { return 0; }");
library.Settings = library.Settings with { Library = false }; // First the light version, without the sidebar.
Shell shell = new(library, home => new Library(home, null, made, made));
shell.Show();
shell.Home();
Picture("start");

// Adding
TextBox box = Find<TextBox>("Link to the source code");
Check("the cursor is in the box", box.IsFocused);
box.Text = "https://github.com/tildearrow/furnace/releases";
box.CaretIndex = 5;
Picture("add");
Check("it says where a program is from", Has("Kept by tildearrow, there since May 2016.") && !Has(Lang.Check.Heading));
Check("and stays there while someone types", Find<TextBox>("Link to the source code") is { IsFocused: true, CaretIndex: 5 });
Click("See the steps");
Picture("steps");
Click("‹  Back");
Check("versions to choose from", Find<ComboBox>("Version").ItemsSource!.Cast<string>().First() == "0.6.8.3, the newest");
Find<TextBox>("Link to the source code").Text = "https://github.com/tildearrow/furnace/tree/dev";
Wait(1.5);
Press("Portable");
Picture("add, a branch", 800);
Check("a link to a branch is that branch", Find<ComboBox>("Version").SelectedItem as string == Lang.Add.OfBranch("dev", Versions.Pretty(made.Heads["dev"])) && Has(Lang.Picking.Unfit) && Has(Lang.Installing.PortableAbout));
Choose("Version", "0.6.8.2");
Check("another version is one choice away", Has(Lang.Add.Copy(true, Lang.Add.Stays)));
Find<TextBox>("Link to the source code").Text = $"https://github.com/tildearrow/furnace/commit/{new string('6', 40)}";
Wait(1.5);
Picture("add, a stranger's commit", 900);
Check("a commit that could be a stranger's is said to be", Has(Lang.Picking.Strange));
Find<TextBox>("Link to the source code").Text = "https://github.com/tildearrow/furnace/pull/12";
Wait(1.5);
Check("a pull request is said to be one, and its project can be added", Has(Lang.Fixes.FirstAdd("Furnace")) && Has(Lang.Common.BuildIt));
Find<TextBox>("Link to the source code").Text = "https://github.com/someone/tile-painter";
Wait(1.5);
Picture("can't build this one");
Find<TextBox>("Link to the source code").Text = "https://github.com/strangers/tiled";
Wait(1.5);
Picture("a copy of a known project", 900);
Check("it says what stands out about a copy", Has(Lang.Check.Heading) && Has(Lang.Check.New(4)) && Has(Lang.Check.Better("tiled", "mapeditor/tiled", 12400, 2)));
Check("and it can still be built", Find<Button>("Try it").IsEffectivelyEnabled);
OpenDrive stick = new("E:", "PHOTOS", "12345678");
void Plug(params OpenDrive[] drives)
{
    OpenDrives.List = () => drives;
    Wait(3.2);
    shell.Beat();
    Wait(0.5);
}
Check("nothing about drives if all of them are locked", !Has("Unplug", true));
Plug(stick);
Check("a stick that's plugged in meanwhile is named", Has(Lang.Check.Unplug([stick])));
Picture("a stick, before building", 1180);
Plug();
Check("and not anymore once it's unplugged", !Has("Unplug", true));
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
Choose("Version", Lang.Add.TheCode);
Wait(1);
Picture("newest code");
Choose("Version", "0.6.8.3, the newest");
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
library.Add(RecipeBook.Known.For("Pixelorama")!);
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
DropFile(game);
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
made.Says = ["> cmake --build B:/build", "[823/1294] Building CXX object src/gui/about.cpp.obj", "[824/1294] Building CXX object src/gui/patchManager.cpp.obj", "FAILED: src/gui/patchManager.cpp.obj", "B:/source/src/gui/patchManager.cpp(212,9): error C2065: 'visibleSystems': undeclared identifier", "B:/source/src/gui/patchManager.cpp(219,16): error C2228: left of '.size' must have class/struct/union", "'python' is not recognized as an internal or external command,", "operable program or batch file.", "ninja: build stopped: subcommand failed."];
Click("Check for updates");
Wait(2);
Picture("failed", 900);
Check("the failed step, what it said, and what could help", Has("What it said") && Has("Copy report") && Has("Full log") && Has("Add Python") && !Has("Give it internet"));
Click("Edit steps");
Wait(0.5);
Picture("edit steps", 1180);
Find<TextBox>("Commands that build").Text = "make {prefix}";
Click("Save");
Wait(0.5);
Picture("edit steps, a mistake", 1180);
Check("what's wrong is said before anything is saved", Has("SourceBK doesn't know what {prefix} stands for.", true) && library.Find("furnace")!.Choices.Steps == null);
Find<TextBox>("Commands that build").Text = "cmake -S {source} -B {build}\nonline: cmake --build {build}";
Click("Save");
Wait(0.5);
Check("the user's own steps are kept", library.Find("furnace")!.Choices.Steps?.Steps.Count == 2);
shell.Open(new StepsPage(library.Find("furnace")!.Recipe));
Wait(0.5);
Picture("own steps", 1000);
Check("it says so, and which has internet", Has("These are your own steps. They stay for new versions.") && Has("With internet, but only to sites that are known for packages, and those you allow."));
Click("Edit steps");
Wait(0.5);
Click("Back to the recipe's steps");
Wait(0.5);
Check("and there's a way back", library.Find("furnace")!.Choices.Steps == null);
shell.Home();
Click("Versions");
Wait(1);
Picture("versions");
Click("Go back");
Wait(2);
Check("went back", library.Find("furnace")?.Installed?.Version == "v0.6.8.3");
Picture("stays");

// More than one
made.Broken = false;
Entry second = library.Look(library.Add(RecipeBook.Known.For("Aseprite")!)).Entry;
Write(Path.Combine(second.Folder.App, "aseprite"), "x");
Write(Path.Combine(second.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = "Aseprite", Version = "v1.3.18.7", System = library.System, Recipe = Builder.Print(second.Recipe), Start = "aseprite", Date = DateTimeOffset.UtcNow }));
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

// The light version has the rest one step away
Look.Apply(Application.Current!, Theme.Light);
shell.Width = 760;
shell.Height = 480;
shell.Home();
Click("Aseprite");
Click("Settings");
Wait(0.5);
Click("Open");
Picture("light, more about a program");
Check("light can change an icon, too", Has("Choose a picture") && !Has("Projects"));

// With the library: programs in every state there is
shell.Work.Clear();
library.Settings = library.Settings with { Library = true, Theme = "light" };
shell.Paint();
Put("Pixelorama", "app", ["Graphics and design"], ["Pixel art"], "v1.2.5", "v1.2.5");
Put("Tiled", "app", ["Game development"], ["Maps"], "v1.11", "v1.12", c => c with { Seen = new() { ["v1.12"] = DateTimeOffset.UtcNow.AddDays(-1) } });
Put("Goxel", "app", ["3D"], [], "v0.15.1", "v0.16", c => c with { Version = "v0.15.1" });
Put("Material Maker", "app", ["3D", "Game development"], [], "v1.3", "v1.4", c => c with { Failed = "v1.4" });
Put("Tile Painter", "app", [], [], null, "v0.3");
Put("Pixelify Sans", "font", ["Graphics and design"], ["Pixel art"], "v1.0", "v1.0");
Files.Write(Put("Sound Box", "app", ["Audio and music"], [], "v2.0", "v2.1", c => c with { Failed = "v2.1" }).Folder.Question, Json.Text(new Question { Release = "v2.1", Moved = "3333" }));
shell.Home();
Check("the window grew for the library", shell.Width >= 1000);
Picture("library");
Check($"the sidebar counts what needs a look: {Said("Updates")}, {Said("Library")}", Said("Updates") == "3" && Said("Library") == "selected");
Keys(Avalonia.Input.PhysicalKey.F, true);
TextBox search = Find<TextBox>("Search");
Check("Ctrl+F goes to the search", search.IsFocused);
search.Text = "pixel";
Picture("library, searched");
Check($"only what fits is shown: {Rows()}", Rows() == "Aseprite, Pixelify Sans, Pixelorama");
library.Change(library.Find("pixelorama")!, c => c with { Betas = true }); // As the background check would.
shell.Beat();
Wait(0.2);
Check($"the search stays when something changes meanwhile: {search.IsFocused}, {Rows()}", ReferenceEquals(Find<TextBox>("Search"), search) && search.IsFocused && Rows() == "Aseprite, Pixelify Sans, Pixelorama");
search.Text = "zzz";
Picture("library, nothing found");
Click("Show all");
Check($"everything is back: {Rows()}", Rows().Split(", ").Length == 9);
Click("Fonts 1");
Check("one kind", Rows() == "Pixelify Sans");
Click("All 9");
Choose("Category", "Game development");
Check($"one category: {Rows()}", Rows() == "Material Maker, Tiled");
Choose("Category", "Any category");
Choose("Tag", "Pixel art");
Check($"one tag: {Rows()}", Rows() == "Aseprite, Pixelify Sans, Pixelorama");
Choose("Tag", "Any tag");
Choose("Status", "Didn't build");
Check($"one status: {Rows()}", Rows() == "Material Maker");
Choose("Status", "Any status");
Choose("Group by", "By status");
Choose("Show as", "Compact list");
Picture("library, compact, by status", 900);
Choose("Show as", "Grid");
Choose("Group by", "By category");
Picture("library, as a grid", 1300);
Choose("Sort by", "Largest first");
Wait(0.5);
Choose("Group by", "Not grouped");
Choose("Show as", "List");
Picture("library, by size", 900);
Check("the choices are kept", library.Settings is { Group: "none", Sort: "size", View: "list" });
Choose("Sort by", "Sorted by name");
Choose("Group by", "By category");
Button more = Find<Button>("More for Tiled");
MenuFlyout menu = (MenuFlyout)more.Flyout!;
string offers = string.Join(", ", menu.Items.OfType<MenuItem>().Select(i => i.Header));
Check($"a program's menu: {offers}", offers == "Update now, Versions, Change the icon, What's new, Open the folder, History, Uninstall");
menu.ShowAt(more);
Picture("library, a menu");
menu.Items.OfType<MenuItem>().Last().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
menu.Hide();
Wait(0.3);
Wait(0.5);
Check("it asks before removing something", Has(Lang.Parting.Title("Tiled")) && library.Find("tiled") != null);
Check("the user's choices aren't ticked", Find<CheckBox>(Lang.Parting.Builds).IsChecked == true && Find<CheckBox>(Lang.Parting.OnlyChoices).IsChecked == false && !Find<CheckBox>(Lang.Parting.Program).IsEffectivelyEnabled);
Click("‹  Back");
Check("back to the library", Has("Category"));

// A line of builds
made.Hold = new(false);
Find<Button>("Tile Painter").Focus();
Keys(Avalonia.Input.PhysicalKey.Enter, false);
Check("Enter on a program does what its button says", Has("Category") && shell.Work.Now?.Entry.Id == "tile-painter");
Click("Stop");
for (int i = 0; i < 20 && shell.Work.Busy; i++) Wait(0.2);
Check("a build can be stopped from the library", !shell.Work.Busy && shell.Work.Past.Count == 0);
Click("Build it");
Wait(0.5);
Check("a button on a row does only what it says", Has("Category") && shell.Work.Now?.Entry.Id == "tile-painter");
Keys(Avalonia.Input.PhysicalKey.Digit3, true);
Picture("updates", 800);
Check("Ctrl+3 shows the updates", Has("Tiled 1.12, from 1.11") && Has("Not updating") && Has("Stays on 0.15.1, because you picked it. 0.16 is out."));
Click("Update now");
Check($"it gets in line: {Said("Building")}", Said("Building") == "2");
Keys(Avalonia.Input.PhysicalKey.Digit4, true);
shell.Beat();
Picture("building page");
Plug(stick);
Picture("building page, a stick", 620);
Check("a build stands still while a stick is plugged in", Has(Lang.Check.Standing([stick])) && Has(Lang.Check.GoOn));
Click(Lang.Check.GoOn);
Wait(1.5);
shell.Beat();
Check("until the user lets it go on", !Has(Lang.Check.Standing([stick])));
Plug();
Click("Take it out");
Check("and out again", shell.Work.Next.Count == 0 && Said("Building") == "selected, 1");
shell.Open(shell.PageOf("tiled"));
Click("Update now");
Picture("in line");
made.Hold.Set();
Done();
Check("both were built, one after the other", library.Find("tile-painter")?.Installed?.Version == "v0.3" && library.Find("tiled")?.Installed?.Version == "v1.12" && shell.Work.Past.Count == 2);
Keys(Avalonia.Input.PhysicalKey.Digit4, true);
Picture("builds that are done");

// Everything about one program
Keys(Avalonia.Input.PhysicalKey.Digit1, true);
Click("Tiled");
Wait(0.5);
Picture("program", 820);
Check("when and how it was built", Has("How this version was built") && Has("The one before") && Has("Open Tiled"));
Choose("Updates", "After a week");
Check("updates have their own answer", library.Find("tiled")!.Choices is { Auto: true, WaitDays: 7 });
Choose("Updates", "Only when you say so");
Check("or none by themselves", library.Find("tiled")!.Choices is { Auto: false, WaitDays: null });
Choose("Updates", "After 3 days, like the others");
Check("or like the others", library.Find("tiled")!.Choices is { Auto: null, WaitDays: null });
Click("Versions");
Wait(0.5);
Picture("program, versions");
Click("Build");
Picture("program, build", 900);
Click("Customize");
Picture("program, customize");
Check("without an icon of the user's there's only the original", Has("Original") && !Has("Yours"));
string art = Path.Combine(temp, "art");
Directory.CreateDirectory(art);
using (SkiaSharp.SKSurface drawn = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(700, 500)))
{
    drawn.Canvas.Clear(SkiaSharp.SKColors.Transparent);
    using SkiaSharp.SKPaint paint = new() { Color = new(0x2E, 0x63, 0x90), IsAntialias = true };
    drawn.Canvas.DrawCircle(350, 250, 240, paint);
    paint.Color = new(0xFF, 0xB0, 0x2E);
    drawn.Canvas.DrawRect(270, 170, 160, 160, paint);
    foreach ((SkiaSharp.SKEncodedImageFormat kind, string name) in new[] { (SkiaSharp.SKEncodedImageFormat.Png, "mine.png"), (SkiaSharp.SKEncodedImageFormat.Jpeg, "mine.jpg"), (SkiaSharp.SKEncodedImageFormat.Webp, "mine.webp") })
        using (SkiaSharp.SKData data = drawn.Snapshot().Encode(kind, 90)) File.WriteAllBytes(Path.Combine(art, name), data.ToArray());
}
DropFile(Path.Combine(art, "mine.png"));
Wait(1);
Picture("program, own icon");
Entry worn = library.Find("tiled")!;
Check("a dropped picture becomes the icon", Own.Icon(worn) != null && Has("Yours") && Has("Use the original") && !Has("What do you want to build?"));
Check("with its colors, and see-through around it", Middle(Own.Icon(worn)!) == "FFB02E 0");
foreach (string kind in new[] { "mine.jpg", "mine.webp" })
{
    string before = Own.Icon(library.Find("tiled")!)!;
    DropFile(Path.Combine(art, kind));
    Wait(1);
    Check($"{kind} works, too", Own.Icon(library.Find("tiled")!) is { } next && next != before && Math.Abs(Convert.ToInt32(Middle(next)[..2], 16) - 0xFF) < 12);
}
File.WriteAllText(Path.Combine(art, "text.png"), "not a picture");
DropFile(Path.Combine(art, "text.png"));
Wait(0.5);
Picture("program, not a picture");
Check("something that isn't a picture is refused with a reason", Has(Lang.Own.NotAPicture) && Own.Icon(library.Find("tiled")!) != null);
DropFile(Path.Combine(art, "mine.png"));
Wait(1);
Click("Use the original");
Wait(0.5);
Check("the original is one press away", Own.Icon(library.Find("tiled")!) == null && Has("Use yours again"));
Click("Use yours again");
Wait(0.5);
Check("and so is the own one", Own.Icon(library.Find("tiled")!) != null);
Click("Launch");
Picture("program, launch");
Find<TextBox>("Start options").Text = "--fullscreen \"my map.tmx\"";
Wait(1.2);
Check("start options are saved", library.Find("tiled")!.Choices.Arguments == "--fullscreen \"my map.tmx\"");
Find<Avalonia.Controls.Primitives.ToggleButton>("Desktop").IsChecked = true;
Wait(0.5);
Check("so is a shortcut on the desktop", library.Find("tiled")!.Choices.Desktop == true);
Click("Overview");
Wait(0.5);
bool Sized(string size) => shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.EndsWith($"its source and build files {size}.", StringComparison.Ordinal) == true);
Check("it's small", Sized("less than 1 MB"));
Write(Path.Combine(library.Find("tiled")!.Folder.Work, "large.bin"), new string('x', 5 << 20));
library.Change(library.Find("tiled")!, c => c with { Betas = true }); // Something happened, as at the end of a build.
shell.Beat();
Wait(0.5);
Check("its size is measured again after that", Sized("5 MB"));
Click("Files");
Wait(0.5);
Click("Check");
Wait(0.5);
Picture("program, files");
Check("its files are whole", Has("Its one file is as it was built."));
Click("See backups");
Picture("backups, none yet");
Check("it says when it finds no settings, and has saved what's next to the program", Has(Lang.Backups.NotFound, true) && Backups.List(library.Find("tiled")!.Folder) is [{ About.Version: "v1.11" }]);
Write(Path.Combine(settings, "Tiled", "tiled.ini"), "zoom=2");
Write(Path.Combine(settings, "Tiled", "brushes", "stone.json"), "{}");
Click("Save them now");
Wait(0.5);
Check("saved by hand", Has(Lang.Backups.Done) && Backups.List(library.Find("tiled")!.Folder).Count == 2);
Write(Path.Combine(settings, "Tiled", "tiled.ini"), "zoom=9");
Entry then = library.Find("tiled")!;
Backups.Save(then with { Installed = then.Installed! with { Version = "v1.13" } }, Saved.Back);
library.Change(then, c => c); // As if another SourceBK had done it.
shell.Beat();
Wait(0.5);
Picture("backups", 760);
Click("‹  Back");
Click("Overview");
Wait(0.5);
Picture("program, went back");
Check("after going back, the settings from back then are offered", Has(Lang.Backups.Bring) && Has(Lang.Backups.Leave));
Click(Lang.Backups.Bring);
Wait(1);
Check("and put back", File.ReadAllText(Path.Combine(settings, "Tiled", "tiled.ini")) == "zoom=2" && !Has(Lang.Backups.Bring));
Files.Write(then.Folder.Question, Json.Text(new Question { Release = "v1.13", Origin = "x", Keeper = "newcomer", Was = "mapeditor" }));
shell.Work.Clear();
library.Change(then, c => c);
shell.Beat();
Click("Launch");
Click("Overview");
Wait(0.5);
Picture("program, in other hands");
Check("another owner is asked about", Has(Lang.Program.OtherKeeper("Tiled")) && Has(Lang.Program.BuildAnyway));
File.Delete(then.Folder.Question);
library.Change(then, c => c);
shell.Beat();
Click("Files");
Wait(0.5);
Click("Check");
Wait(0.5);
File.AppendAllText(library.Find("tiled")!.Exe!, "x");
Click("Check");
Wait(0.5);
Picture("program, damaged files");
Check("a changed one is found", Has("1 file was changed: furnace") && Has(Lang.Tabs.Repair));
Click("Log");
Picture("program, log");
Check("the log can be read here", shell.GetVisualDescendants().OfType<SelectableTextBlock>().Any(t => t.Text?.Contains("Finished in") == true));
Keys(Avalonia.Input.PhysicalKey.Tab, true);
Check("Ctrl+Tab goes to the next tab", Has("How this version was built"));
Click("‹  Back");
Picture("library, own icon", 900);
Check("the library shows it, too", shell.GetVisualDescendants().OfType<Image>().Any());
shell.Open(shell.PageOf("furnace"));
Click("Versions");
Click("Go back");
Wait(0.5);
Done();
Check("picking a version leads back to the overview", Has("How this version was built"));

Keys(Avalonia.Input.PhysicalKey.Digit1, true);
Keys(Avalonia.Input.PhysicalKey.F5, false);
for (int i = 0; i < 20 && !Has("Checked 9 programs", true); i++) Wait(0.2);
Check("F5 looks for new versions", Has("Checked 9 programs", true));
Picture("updates, checked", 800);
Keys(Avalonia.Input.PhysicalKey.Digit2, true);
Picture("projects, none yet");
string comic = Path.Combine(temp, "My comic"), song = Path.Combine(temp, "Summer song");
Write(Path.Combine(comic, "project.godot"), "config/features=PackedStringArray(\"4.8\")\n");
Write(Path.Combine(song, "sourcebk.json"), """{ "sourcebk": 1, "programs": { "furnace": { "version": "0.6.8", "from": "https://github.com/tildearrow/furnace" }, "pencil": { "version": "0.5", "from": "https://github.com/pencil2d/pencil" } } }""");
Entry tied = library.Programs().First(p => p.Installed != null && RecipeBook.Link(p.Recipe.Source) != null && p.Choices.Version == null);
Making comics = library.Tie(library.Begin(comic), tied, true);
library.Needs(comics, "inker", new() { Version = "0.6.8", From = "https://github.com/strangers/inker" });
library.Begin(song);
shell.Refresh();
shell.Go(Tab.Projects);
Picture("projects");
Check("projects say what they need", Has("My comic") && Has("Summer song") && Has(Lang.Projects.Gets(1)));
Click("My comic");
Wait(1);
Picture("project", 760);
Check("a project says what its files were made with", Has(Lang.Projects.Made("Godot", "4.8", "project.godot")) && Has(tied.Recipe.Name));
Click($"{Lang.Projects.OnList}, Godot");
Wait(1);
Check("and it goes on the list", File.ReadAllText(Path.Combine(comic, "sourcebk.json")).Contains("godotengine/godot") && !Has(Lang.Projects.Made("Godot", "4.8", "project.godot")));
Click(Lang.Projects.AddProgram);
Picture("project, add a program", 900);
Click("‹  Back");
Click(Lang.Projects.Get);
Wait(2);
Picture("project, what's missing", 760);
Check("nothing of it is added before someone says so", library.Find("inker") == null && Has(Lang.Projects.GetAbout) && Has("inker") && Find<Button>(Lang.Projects.Build).IsEffectivelyEnabled);
Click("‹  Back");
Click(Lang.Projects.Out); // A setting gives its button its own name.
Wait(0.5);
library.Forget(library.Makings()[0]);
Check("a project that's taken out leaves its list", library.Makings().Count == 0 && File.Exists(Path.Combine(comic, "sourcebk.json")));
Files.Delete(comic);

// The user's own groups
shell.Go(Tab.Library);
Click(Lang.Collections.New);
Find<TextBox>(Lang.Collections.Name).Text = "Weekend";
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Collections.Put(tied.Recipe.Name)).IsChecked = true;
Wait(0.3);
Picture("collection, new", 900);
Click(Lang.Collections.Save);
Wait(0.5);
Picture("collection");
Check("a group shows only its programs, and it's in the sidebar", library.Collection("Weekend")?.Programs is [var inside] && inside == tied.Id && Said("Weekend") == "selected" && Has(tied.Recipe.Name));
Click(Lang.Collections.New);
Find<TextBox>(Lang.Collections.Name).Text = "Forgotten";
Press(Lang.Collections.Fills);
Wait(0.3);
Choose(Lang.Collections.Opened, Lang.Collections.Unopened(90));
Wait(0.3);
Picture("collection, it fills itself", 760);
Click(Lang.Collections.Save);
Wait(0.5);
Check("one that fills itself says what's in it", library.Collection("Forgotten")?.When?.Unopened == 90 && Has("last opened", true));
Click("Library");
Check("and the library still shows everything", Said("Library") == "selected" && Said("Forgotten") != "selected");
library.Uncollect("Forgotten");
library.Uncollect("Weekend");
Keys(Avalonia.Input.PhysicalKey.Digit5, true);
Picture("plugins");
Keys(Avalonia.Input.PhysicalKey.Digit6, true);
Wait(1);
Picture("settings with the library", 2700);
Find<Avalonia.Controls.Primitives.ToggleButton>("Library with a sidebar").IsChecked = false;
Wait(0.3);
Picture("settings without the library", 700);
Check("the library can be switched off", !Has("Projects") && Has("Settings"));
Find<Avalonia.Controls.Primitives.ToggleButton>("Library with a sidebar").IsChecked = true;
Wait(0.3);
Check("and on again", Said("Settings") == "selected");

// Branches and commits
shell.Go(Tab.Library);
shell.Open(shell.PageOf("furnace", Part.Versions));
Wait(1);
Picture("program, versions, to keep both", 900);
Click(Lang.Picking.Other);
Wait(0.5);
Picture("a branch or commit");
Check("its branches are there", Has("dev") && Has("master") && Has(Lang.Picking.MainOne));
Find<TextBox>(Lang.Picking.Box).Text = new string('6', 40);
Wait(1.5);
Picture("a branch or commit, a stranger's", 800);
Check("a stranger's commit is said to be one", Has(Lang.Picking.TheCommit("6666666")) && Has(Lang.Picking.Strange) && Has(Lang.Picking.Unfit));
Find<TextBox>(Lang.Picking.Box).Text = "nope";
Wait(1.5);
Check("one that isn't there", Has(Lang.Picking.NotThere("nope")));
Click($"{Lang.Picking.Use}, dev");
Wait(0.5);
Click(Lang.Picking.FollowBranch);
Done();
Check("it follows the branch", library.Find("furnace")!.Choices is { Code: true, Branch: "dev", Version: null } && library.Find("furnace")!.Installed!.Version == made.Heads["dev"] && Has("How this version was built"));
Click("Versions");
Wait(1);
Picture("program, follows a branch", 900);
Check("and says so", Has(Lang.Picking.Followed("Furnace", "dev")));
Click(Lang.Picking.BackToReleases);
Wait(1);
Check("and goes back to releases", library.Find("furnace")!.Choices is { Code: null, Branch: null });

// Two versions side by side
Click($"{Lang.Installing.KeepBoth}, 0.6.8.2");
Wait(0.5);
Picture("keep both, the same settings");
Check("it warns if both would use the same settings", Has(Lang.Installing.SharedAbout("Furnace")) && Find<TextBox>(Lang.Installing.NameOfCopy).Text == "Furnace 0.6.8.2");
Click(Lang.Common.Cancel);
Recipe maker = library.Find("material-maker")!.Recipe;
library.Add(maker with { Builds = new() { ["any"] = maker.Builds["any"] with { OwnSettings = new() { Set = new() { ["APPDATA"] = "{settings}" } } } } });
Write(Path.Combine(settings, "Material Maker", "maker.ini"), "size=512");
shell.Go(Tab.Library);
shell.Open(shell.PageOf("material-maker", Part.Versions));
Wait(1);
Click($"{Lang.Installing.KeepBoth}, 1.4");
Wait(0.5);
Picture("keep both");
Find<TextBox>(Lang.Installing.NameOfCopy).Text = "Tiled";
Click(Lang.Installing.BuildNext);
Wait(0.5);
Check("a name that's taken is refused", Has(Lang.Installing.Taken("Tiled")));
Find<TextBox>(Lang.Installing.NameOfCopy).Text = "Material Maker, the new one";
Click(Lang.Installing.BuildNext);
Done();
Entry twin = library.Find("material-maker-the-new-one")!;
Check("both are there", twin.Installed?.Version == "v1.4" && library.Find("material-maker")!.Installed!.Version == "v1.3" && File.ReadAllText(Path.Combine(Apart.At(twin), "Material Maker", "maker.ini")) == "size=512");
Picture("program, next to another version", 760);
Check("it says that its settings are its own", Has(Lang.Installing.Named(null, Lang.Installing.OwnSettings)));

// Ways to install it
Click("Files");
Wait(0.5);
Press("Portable");
Wait(1);
Picture("program, files of a portable one", 760);
Check("portable, with a script to start it", library.Find(twin.Id)!.Choices.Install == Installs.Portable && File.Exists(Path.Combine(twin.Folder.App, Carry.Script(twin.Recipe.Name))));
Click(Lang.Installing.SaveZip);
Wait(1);
string zip = library.Find(twin.Id)!.Choices.Packed ?? "";
Check("packed", File.Exists(zip) && Has(Lang.Installing.PackedAt(zip)));
Click("Launch");
Check("a portable one has no shortcuts", Has(Lang.Tabs.NoShortcuts));
library.Install(library.Find(twin.Id)!, Installs.Zip);
shell.Go(Tab.Library);
shell.Open(shell.PageOf(twin.Id));
Picture("program, packed");
Check("where the zip is", Has(Lang.Installing.PackedAt(zip)) && Has(Lang.Installing.InstallToo));
File.Delete(zip);
library.Remove(library.Find(twin.Id)!, new() { Settings = true });
library.Add(maker);
shell.Go(Tab.Library);
Keys(Avalonia.Input.PhysicalKey.N, true);
Find<TextBox>("Link to the source code").Text = "https://github.com/strangers/storm-lab";
Wait(1.5);
Press("Just to try");
Click("Try it");
Done();
Entry tried = library.Programs().Single(p => p.Choices.Install == Installs.Try);
Picture("program, to try");
Check("only there to try", Has(Lang.Installing.KeepIt) && Has(Lang.Installing.ToTryShared));
library.Change(tried, c => c with { Opened = DateTimeOffset.UtcNow.AddMinutes(-1) });
Wait(3.1);
shell.Beat();
Wait(1.5);
Picture("gone after it was tried");
Check("gone once it was closed", library.Find(tried.Id) == null && Has(Lang.Installing.Gone(tried.Recipe.Name)) && Has("Category"));

// Space
Entry goxel = library.Find("goxel")!;
Write(Path.Combine(goxel.Folder.Work, "build", "a.obj"), new string('x', 24 << 20));
Write(Path.Combine(goxel.Folder.Given, "git", "pack"), new string('x', 3 << 20));
Write(goxel.Folder.Log, "built");
File.SetLastWriteTimeUtc(goxel.Folder.Log, DateTime.UtcNow.AddDays(-80));
Write(Path.Combine(library.Find("tiled")!.Folder.Work, "build", "b.obj"), new string('x', 9 << 20));
foreach ((string tool, int size) in new[] { ("godot-4.8", 14), ("godot-templates-4.8", 31) })
{
    Write(Path.Combine(library.Home.Tools, tool, "tool"), new string('x', size << 20));
    Write(Path.Combine(library.Home.Tools, tool, ".fingerprints.json"), "{}");
}
Click("Settings");
Click("Open"); // Storage and tools
Wait(1);
Picture("storage", 1500);
Check("what takes up space", Has(Lang.Storage.Used(Lang.Common.Size(Storage.Measure(library).All), 0), true) && Has(Lang.Storage.Unused));
Check("the tools have names", Has("Godot 4.8") && Has("Godot's export templates 4.8"));
Click(Lang.Storage.Clean);
Wait(1);
Check("cleaned up: unused tools and old build files", !Has(Lang.Storage.Unused) && !Has(Lang.Storage.Clean) && Library.Building(library.Find("goxel")!.Folder) == 0 && Library.Building(library.Find("tiled")!.Folder) > 0);
Choose(Lang.Storage.LimitName, "30 GB");
Wait(1);
Check("a limit", library.Settings.SpaceLimit == 30 && Has(Lang.Storage.Used(Lang.Common.Size(Storage.Measure(library).All), 30), true));
Click($"{Lang.Preferences.ClearFiles}, Tiled");
Wait(1);
Check("one program's build files", Library.Building(library.Find("tiled")!.Folder) == 0);
Storage.Room = _ => 3L << 30;
shell.Back();
shell.Go(Tab.Library);
Picture("library, almost no space left", 760);
Check("little space is said", Has(Lang.Storage.Low("3.0 GB", Storage.Drive(library.Home))));
Click(Lang.Storage.Look);
Wait(1);
Picture("storage, almost no space left", 900);
Storage.Room = Place.Free;

// Uninstalling
shell.Go(Tab.Library);
shell.Open(new UninstallPage("tiled"));
Wait(1);
Picture("uninstall", 760);
Check("where its settings are is said", Has(Lang.Parting.Settings("Tiled")) && Has(Path.Combine(settings, "Tiled"), true) && Find<CheckBox>(Lang.Parting.Settings("Tiled")).IsChecked == false);
Find<CheckBox>(Lang.Parting.Saved).IsChecked = false;
Click("Uninstall");
Wait(1);
Check("it's gone, and what wasn't ticked isn't", library.Find("tiled") == null && File.Exists(Path.Combine(settings, "Tiled", "tiled.ini")) && library.Remaining() is [{ Name: "Tiled" }] && Has("Library"));
Picture("uninstalled", 760);
Click("Settings");
Click("Open");
Wait(1);
Picture("storage, from a removed program", 1300);
Check("what's left of it is named", Has(Lang.Storage.Removed) && Has("Tiled"));
Click($"{Lang.Storage.Recycle}, Tiled");
Wait(1);
Check("and can go, too", library.Remaining().Count == 0 && !Has(Lang.Storage.Removed));
shell.Back();
Keys(Avalonia.Input.PhysicalKey.N, true);
Picture("add, with the library");
shell.Go(Tab.Library);
library.Settings = library.Settings with { Theme = "dark" };
shell.Paint();
Picture("library, dark");
shell.Width = 760;
shell.Height = 520;
Look.Apply(Application.Current!, Theme.Light with { TextSize = 140 });
Picture("library, small window, large text");
library.Settings = library.Settings with { Theme = "system" };
shell.Paint();
shell.Width = 1000;
shell.Height = 660;

// The very first start, with another folder
const string where = "Where should programs and build files go?";
string elsewhere = Path.Combine(temp, "drive", "SourceBK");
shell.Use(new Home(Path.Combine(temp, "fresh")));
AppControl.Read = () => 1;
shell.Begin();
Check("Smart App Control is said right at the start", Has(Lang.Check.AppControlTitle));
AppControl.Read = () => 0;
shell.Begin();
Picture("first start");
Check("the first start has the window to itself", !Has("Projects"));
Find<TextBox>(where).Text = "SourceBK";
Picture("first start, not a folder");
Check("it says why", Has(Lang.Place.NotAFolder) && !Find<Button>("Start with an empty library").IsEffectivelyEnabled);
Find<TextBox>(where).Text = elsewhere;
Find<Avalonia.Controls.Primitives.ToggleButton>("Furnace").IsChecked = true;
Find<Avalonia.Controls.Primitives.ToggleButton>("Aseprite").IsChecked = true;
Picture("first start, two picked");
Click("See the steps");
Check("nothing else can be opened yet", !Has("Projects"));
Click("‹  Back");
Check("what was picked is still there", Find<TextBox>(where).Text == elsewhere && Find<Avalonia.Controls.Primitives.ToggleButton>("Furnace").IsChecked == true && !Directory.Exists(elsewhere));
made.Hold = new(false);
Click("Build these 2");
Wait(0.5);
Check("both are in line", shell.Work.Count + shell.Work.Past.Count == 2);
for (int i = 0; i < 60 && shell.Work.Past.Count == 0; i++) Wait(0.5); // It gets the tools first.
shell.Beat();
Picture("after the first start");
Check("the library is in the folder that was picked", shell.Library.Home.Root == elsewhere && File.Exists(shell.Library.Home.Settings) && Place.Chosen(Place.Usual) == elsewhere);
Check("one didn't work out, and the other goes on", shell.Work is { Now.Entry.Id: "furnace", Past: [{ Problem: not null }] }); // This pretend Aseprite has nothing in it.
made.Hold.Set();
Done();
Check("and things are built there", File.Exists(Path.Combine(elsewhere, "programs", "furnace", "app", ProgramFolder.Record)));
shell.Begin();
Check("the second start goes to the library", Said("Library") == "selected" && Rows() == "Aseprite, Furnace");

// Its drive is gone
Files.Delete(elsewhere);
string lost = "";
try { _ = new Home(); } catch (Elsewhere ex) { lost = ex.Folder; }
shell.Open(new LostPage(lost));
Picture("the library is gone");
Click("Try again");
Check("it doesn't start over by itself", Has("It still isn't there.") && lost == elsewhere && !Directory.Exists(elsewhere));
Click("Start with a new library");
Picture("the library is gone, starting over");
Click("Start with a new library");
Check("only when the user says so", Has("Set up SourceBK") && shell.Library.Home.Root == Place.Usual);
Click("Start with an empty library");
Picture("empty library");
Check("nothing picked, nothing built", Has("Your library is empty") && shell.Library.Programs().Count == 0);

// A new version that doesn't stay open
library = new(new Home(Path.Combine(temp, "staying")), null, made, made);
library.Settings = library.Settings with { Library = true };
shell.Use(library);
Entry krita = Put("Krita", "app", ["Drawing"], [], null, "v5.1", c => c with { Install = null });
shell.Home();
shell.Open(shell.PageOf("krita"));
Click("Build it");
Done();
library.Change(library.Find("krita")!, c => c with { Latest = "v5.2" });
made.Own[krita.Recipe.Source].Insert(0, "v5.2");
made.Starts = _ => new(OperatingSystem.IsWindows() ? unchecked((int)0xC0000005) : 139, []);
shell.Beat();
Wait(0.3);
Click(Lang.Program.UpdateNow);
Done();
string ended = Lang.Common.Code(OperatingSystem.IsWindows() ? unchecked((int)0xC0000005) : 139);
Picture("program, the new version closes at once", 860);
Check("a new version that closes at once isn't installed", Has(Lang.Program.ClosesAtOnce("Krita 5.2")) && Has(Lang.Program.ClosesAtOnceAbout(ended, true)) && library.Find("krita")!.Installed!.Version == "v5.1");
Click(Lang.Program.UseAnyway);
Done();
Picture("program, used anyway", 860);
Check("but the user can have it", library.Find("krita")!.Installed!.Version == "v5.2" && Has(Lang.Tabs.NotStarted));

made.Starts = _ => new(null, []);

// One that keeps closing
library.Change(library.Find("krita")!, c => c with { Closes = 3 });
Wait(3.1);
shell.Beat();
Picture("program, keeps closing", 960);
Check("the version before is offered", Has(Lang.Program.KeepsClosing("Krita 5.2", 3)) && Has(Lang.Program.KeepUsing));
shell.Go(Tab.Library);
Picture("library, keeps closing");
Check("the library says so, too", Has(Lang.Programs.KeepsClosing("5.2")));
Click(Lang.Shelf.Fix);
Click(Lang.Program.BackTo("5.1"));
Done();
Picture("program, went back", 860);
Check("back again, and that one isn't offered anymore", library.Find("krita")!.Installed!.Version == "v5.1" && Has(Lang.Program.WentBack("Krita 5.1")) && Has(Lang.Program.Skipped("5.2")) && !Has(Lang.Program.UpdateNow));
library.Change(library.Find("krita")!, c => c with { Closes = 2 });
Wait(3.1);
shell.Beat();
Click(Lang.Program.KeepUsing);
Check("or it's kept", !Has(Lang.Program.KeepUsing) && library.Find("krita")!.Choices.Calm == "v5.1");

// Its project disappears
made.Away = true;
Click(Lang.Program.CheckForUpdates);
Wait(1);
Picture("program, its project is gone", 960);
Check("a project that's gone is said", Has(Lang.Program.ProjectGone) && Has(Lang.Program.ProjectGoneAbout("example.com", "Krita", true)));
Click("Versions");
Wait(1);
Picture("versions, only what's on this PC", 700);
Check("what can be had without it", Has(Lang.Picking.OnThisPc) && Has(Lang.Picking.InstalledKept) && Has(Lang.Picking.Before));
int built = made.Built;
Click($"{Lang.Preferences.BuildAgain}, 5.1");
Done();
Check("and it's built from the source on this PC", made.Built == built + 1 && shell.Work.Past is [{ Problem: null }]);
shell.Go(Tab.Library);
Check("the library says that it's gone", Has(Lang.Programs.Gone("5.1")));
made.Away = false;

// The project goes on somewhere else
const string fork = "https://example.com/strangers/krita";
made.Own[fork] = ["v5.3", "v5.2", "v5.1"];
made.Away = true;
library.Change(library.Find("krita")!, c => c with { Gone = DateTimeOffset.UtcNow, Skip = null });
shell.Open(shell.PageOf("krita"));
Wait(0.3);
made.Away = false;
Click(Lang.Pointing.Link);
box = Find<TextBox>("Link to the source code");
Check("the cursor is in the box for a new address", box.IsFocused);
box.Text = krita.Recipe.Source;
Wait(1.5);
if (Find<Button>(Lang.Pointing.Use).IsEffectivelyEnabled) Click(Lang.Pointing.Use);
Check("the same address again is no use", Has(Lang.Pointing.Same));
Find<TextBox>("Link to the source code").Text = fork;
Wait(1.5);
Picture("a new address", 700);
Check("the same steps are used", Has(Lang.Pointing.From("Krita")) && Has(Lang.Pointing.Reuse) && Find<ComboBox>("Version").ItemsSource!.Cast<string>().First() == "5.3, the newest");
Click(Lang.Pointing.OtherSteps);
Wait(1.5);
Check("or worked out anew", Has(Lang.Pointing.SameSteps));
Click(Lang.Pointing.SameSteps);
Wait(1.5);
Click(Lang.Pointing.Use);
Wait(1);
Picture("program, has a new address", 900);
Check("it has the new address", library.Find("krita")!.Recipe.Source == fork && Has(Lang.Pointing.Now("Krita")) && Has(Lang.Pointing.Was("example.com/makers/krita")) && !Has(Lang.Program.ProjectGone));
Click(Lang.Program.UpdateNow);
Done();
Check("and is built from there", library.Find("krita")!.Installed is { Version: "v5.3", Source: fork });
Click(Lang.Pointing.Undo);
Wait(0.5);
Check("and back, with the version from before", library.Find("krita")! is { Installed.Version: "v5.1", Recipe.Source: not fork } && Has(Lang.Pointing.Back("Krita")));

// On another drive
string otherDrive = Path.Combine(temp, "second drive");
Directory.CreateDirectory(otherDrive);
List<Drive> drives = [new(temp, "Windows", 90L << 30), new(otherDrive, "Games", 700L << 30)];
Moving.Known = () => drives;
shell.Open(shell.PageOf("krita"));
Wait(0.8);
Click(Lang.Moving.Move);
Wait(0.5);
Picture("move a program", 560);
string games = Lang.Moving.Drive(otherDrive, "Games");
Check("the other drives are offered", Has(games) && Has(Lang.Moving.IsHere("Krita")) && !Has(Lang.Moving.Drive(temp, "Windows")));
Click($"{Lang.Moving.Move}, {games}");
Wait(1);
string far = Path.Combine(otherDrive, "SourceBK programs", "krita");
Picture("move a program, done", 560);
Check("it's there", library.Find("krita")! is { Installed.Version: "v5.1" } there && there.Folder.Far == far && Has(Lang.Moving.Done("Krita", far)));
Directory.Move(otherDrive, otherDrive + " out");
drives.RemoveAt(1);
Click("‹  Back");
Wait(3.1);
shell.Beat();
Wait(0.3);
Picture("program, its drive isn't there", 760);
Check("a drive that's gone is said", Has(Lang.Moving.Missing("Krita")) && Has(Lang.Moving.ReturnAbout));
Click(Lang.Moving.Again);
Wait(0.5);
Check("it isn't found yet", Has(Lang.Moving.NotFound));
shell.Go(Tab.Library);
Check("the library says it, too", Has(Lang.Moving.NoDriveShort));
Click(Lang.Shelf.Fix);
Directory.Move(otherDrive + " out", otherDrive);
drives.Add(new(otherDrive, "Games", 700L << 30));
Click(Lang.Moving.Again);
Wait(0.5);
Check("and there it is again", library.Find("krita")!.Installed != null && !Has(Lang.Moving.Missing("Krita")));

// What it's for
Click("Customize");
Picture("program, categories and tags", 1500);
Check("every category can be picked", Has("Game development") && Has(Lang.Sorting.About) && !Has(Lang.Sorting.Usual));
Click("Games");
box = Find<TextBox>(Lang.Sorting.Own);
box.Text = "Things for work";
Click(Lang.Sorting.Add);
Check("the cursor stays in the box", Find<TextBox>(Lang.Sorting.Own) is { IsFocused: true, Text: "" });
Find<TextBox>(Lang.Sorting.NewTag).Text = "brushes";
Click(Lang.Sorting.AddTag);
Picture("program, own categories and tags", 1500);
Check("own ones, too", string.Join('|', library.Find("krita")!.Category) == "Drawing|Games|Things for work" && string.Join('|', library.Find("krita")!.Tags) == "brushes" && Said("Games") == Lang.Sorting.Picked && Said("3D") == "");
Put("Blender", "app", ["3D"], ["brushes"], "v4.0", "v4.0");
shell.Go(Tab.Library);
Wait(0.3);
Choose(Lang.Shelf.Category, "Things for work");
Picture("library, one category");
Check("the library knows them", Rows() == "Krita");
Click(Lang.Sorting.RenameThis);
Check("the cursor is in the box for another name", Find<TextBox>(Lang.Sorting.Rename).IsFocused);
Find<TextBox>(Lang.Sorting.Rename).Text = "3d";
Picture("another name for a category", 420);
Click(Lang.Sorting.Rename);
Check("two of the same name become one", library.Find("krita")!.Category.Contains("3D") && Has(Lang.Sorting.Renamed("Things for work", "3d", 1)));
Click("Krita");
Click("Customize");
Click(Lang.Sorting.Usual);
Check("and back to the project's own", library.Find("krita")!.Choices is { Category: null, Tags: null });

// To another PC
library.Launch(library.Find("krita")!, c => c with { Arguments = "--nosplash" });
Write(Path.Combine(settings, "Krita", "kritarc"), "brush=soft");
library.Add(library.WorkOut(Address.For(game), _ => { }, default).Recipe);
shell.Go(Tab.Settings);
Click(Lang.Taking.Save);
Picture("save the library", 760);
Check("what stays is said", Has(Lang.Taking.Stays) && Has(Lang.Taking.FromHere(game)));
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Taking.WithSettings).IsChecked = true;
string packed = Path.Combine(temp, "My library.sourcebk");
SavePage save = new();
shell.Open(save);
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Taking.WithSettings).IsChecked = true;
save.Save(packed);
Wait(1.5);
Picture("save the library, done", 760);
Check("it's saved", File.Exists(packed) && Has(Lang.Taking.Saved(2, Lang.Common.Size(new FileInfo(packed).Length))));
library = new(new Home(Path.Combine(temp, "new pc")), null, made, made);
Put("Blender", "app", ["3D"], [], "v4.0", "v4.0");
library.Settings = library.Settings with { Library = true };
shell.Use(library);
shell.Home();
Backups.Homes = [("{appdata}", Path.Combine(temp, "new settings"))];
if (!OperatingSystem.IsWindows()) DropFile(packed); else shell.Open(new BringPage(packed));
Wait(1);
Picture("bring in a library", 900);
Check("and where it comes from is looked at", Has("The well-known krita", true));
Check("everything in it is shown first", Has(Lang.Taking.Only) && Has(Lang.Taking.There) && Has("example.com/makers/krita", true) && library.Programs().Count == 1);
Click(Lang.Taking.BringThese);
Wait(1);
Picture("bring in a library, done", 560);
Check("then it's here, and nothing is built yet", library.Find("krita") is { Installed: null, Choices.Arguments: "--nosplash" } && Has(Lang.Taking.Brought(1)));
Click(Lang.Common.BuildIt);
Done();
Check("until it's asked for, and with its settings", library.Find("krita")!.Installed != null && File.Exists(Path.Combine(temp, "new settings", "Krita", "kritarc")));
Write(packed, "nothing");
shell.Open(new BringPage(packed));
Wait(0.5);
Check("another file is refused", Has(Lang.Taking.CouldntRead(""), true) || Has(Lang.Taking.NotOne));
Backups.Homes = [("{appdata}", settings)];

// Windows would block it
AppControl.Read = () => 1;
shell.Open(new AddPage("https://github.com/tildearrow/furnace"));
Wait(1.5);
Picture("add, Windows would block it", 1080);
Check("Smart App Control is said before the first build", Has(Lang.Check.AppControlTitle) && Has(Lang.Check.OpenSecurity) && Find<Button>("Build it").IsEffectivelyEnabled);
AppControl.Read = () => 2;
shell.Go(Tab.Settings);
Check("one that only watches is said in the settings", Has(Lang.Check.AppControlWatches));
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Preferences.Offer).IsChecked = false;
Check("offering the version before can be turned off", !library.Settings.OfferPrevious);
AppControl.Read = () => 0;

// A version that nobody wants
library = new(new Home(Path.Combine(temp, "twelve")), null, made, made);
library.Settings = library.Settings with { Library = true };
shell.Use(library);
Put("Krita", "app", ["Graphics and design"], [], "v5.1", "v5.2");
Put("Tiled", "app", ["Game development"], [], "v1.10", "v1.11");
Files.Write(library.Find("krita")!.Folder.Times, Json.Text(new Times { Whole = new() { Full = true, Stages = [new() { Name = Lang.Build.Building("Krita #"), Seconds = 312 }] } }));
shell.Go(Tab.Updates);
Picture("updates, one can be skipped");
Check("how long an update takes is said before", shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.EndsWith("Takes about 5 minutes", StringComparison.Ordinal) == true));
Click(Lang.Program.Skip);
Wait(0.5);
Picture("updates, one skipped");
Check("a version can be skipped", library.Find("krita")!.Choices is { Skip: "v5.2", Passed: true } && Has(Lang.Updates.Skipped) && Has(Lang.Programs.Passed("5.1", "5.2")));
shell.Open(shell.PageOf("krita"));
Check("its page says so, too", Has(Lang.Program.Passed("Krita 5.1", "5.2")) && Has(Lang.Program.PassedAbout("5.2")));
Picture("program, a version skipped", 820);
Click(Lang.Program.Unskip);
Check("and it can be had after all", Has(Lang.Program.UpdateNow) && Has(Lang.Program.Skip));

// How long, and how much room
box = null!;
shell.Open(new AddPage("https://github.com/tildearrow/furnace"));
Wait(1.5);
Picture("add, how long it takes", 1000);
Check("how long it takes is said before", Has(Lang.Add.Takes));
Entry slow = library.Find("krita")!;
Files.Write(slow.Folder.Times, Json.Text(new Times { Whole = new() { Full = true, Stages = [new() { Name = Lang.Build.GettingReady, Seconds = 2 }, new() { Name = Lang.Build.Building("Krita #"), Seconds = 600 }, new() { Name = Lang.Build.Collecting("Krita #"), Seconds = 20 }] } }));
made.Hold.Reset();
shell.Work.Start(slow, "v5.2");
shell.Go(Tab.Building);
Wait(2.5);
shell.Beat();
Picture("building page, time left");
Check("the time that's left", Has(Lang.Builds.Left(TimeSpan.FromSeconds(618))) && Has(Lang.Build.Building("Krita 5.2")));
shell.Open(shell.PageOf("krita"));
shell.Beat();
Wait(0.3);
Check("on the program's page, too", shell.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.EndsWith(" left", StringComparison.Ordinal) == true));
made.Hold.Set();
Done();
Check("and it's written down for the next time", Times.Of(slow.Folder).Whole!.Total < TimeSpan.FromSeconds(60));

// Which categories show, and how
shell.Go(Tab.Settings);
Click(Lang.Sorting.Edit);
Picture("categories", 1300);
Click($"{Lang.Sorting.Up}, Game development");
library.Show("Game development", l => l with { Color = "blue" });
library.Show("Graphics and design", l => l with { Color = "red" });
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Sorting.Shown("3D")).IsChecked = false;
Wait(0.3);
Picture("categories, changed", 1300);
Check("order and hiding", library.AllCategories().IndexOf("Game development") == 3 && Categories.Hidden(library.Settings.Categories, "3D") && Has(Lang.Sorting.Reset));
for (int i = 0; i < 3; i++) library.Shift("Game development", true);
library.Settings = library.Settings with { Group = "category" };
shell.Go(Tab.Library);
Picture("library, own order and colors");
Check("the library follows", string.Join("|", shell.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).Where(t => t is "Game development" or "Graphics and design")) == "Game development|Graphics and design");
shell.Open(shell.PageOf("krita", Part.Customize));
Wait(0.3);
Check("a hidden one isn't offered", !Has("3D") && Has("Games"));

// Command line tools, and only files
Choose(Lang.Kind.Title, Lang.Kind.One(Kinds.Command));
Wait(0.5);
Picture("program, what it is", 1500);
Check("the button says what happens", library.Find("krita")!.Kind == Kinds.Command && Has(Lang.Kind.For(Kinds.Command, "Krita")));
Click(Lang.Tabs.Name((int)Part.Launch));
Picture("program, commands");
Check("a tool has commands", Has(Lang.Kind.Commands) && Has(Lang.Kind.InTerminals));
library.Be(library.Find("krita")!, Kinds.Files);
shell.Go(Tab.Library);
Check("the library knows the kinds", Has(Lang.Shelf.Kinds(Kinds.Files) + " 1") && Has(Lang.Kind.OpenFolder));
shell.Open(shell.PageOf("krita", Part.Launch));
Check("files have nothing to start", Has(Lang.Kind.NothingToStart));

// Windows' high contrast mode
HighContrast.Read = () => new(new(0, 0, 0), new(255, 255, 255), new(26, 235, 255), new(0, 0, 0), new(0, 0, 0), new(255, 255, 255), new(255, 255, 0), new(63, 242, 63));
shell.Beat();
shell.Go(Tab.Library);
Picture("high contrast, library");
shell.Go(Tab.Settings);
Check("Windows' colors come first", Has(Lang.Preferences.Contrast));
Picture("high contrast, settings", 900);
HighContrast.Read = () => new(new(255, 255, 255), new(0, 0, 0), new(55, 0, 110), new(255, 255, 255), new(255, 255, 255), new(0, 0, 0), new(0, 0, 159), new(96, 0, 0));
shell.Beat();
shell.Open(shell.PageOf("tiled", Part.Customize));
Picture("high contrast, white", 1300);
HighContrast.Read = () => null;
shell.Beat();
Check("and go again", ((Avalonia.Media.ISolidColorBrush)shell.Background!).Color == Color.Parse(Theme.Light.Colors["background"]));

// A library that a newer SourceBK has used
string newer = Path.Combine(temp, "twelve", "settings.json"), older = File.ReadAllText(newer);
File.WriteAllText(newer, older.Replace("\"format\": 1,", "\"format\": 2,"));
shell.Begin();
Picture("a newer library");
Check("a newer library is left alone", Has(Lang.Setup.Newer) && Has(Lang.Setup.Newest) && File.ReadAllText(newer).Contains("\"format\": 2,"));
File.WriteAllText(newer, older);
Click(Lang.Program.TryAgain);
Check("until it isn't newer", !Has(Lang.Setup.Newer));

// The makers' own download
library = new(new Home(Path.Combine(temp, "theirs")), null, made, made);
shell.Use(library);
shell.Home();
shell.Open(new AddPage("https://github.com/strangers/pencil"));
Wait(1.5);
Picture("add, two ways", 1000);
Check("a program that its makers publish can be had in two ways", Has(Lang.Makers.BuildAbout));
Press(Lang.Makers.Take);
Picture("add, the makers' download", 900);
Check("it's said that this isn't built here", Has(Lang.Makers.TakeAbout) && Find<ComboBox>(Lang.Add.Version).SelectedItem as string == "0.6.8.3, the newest" && Find<ComboBox>(Lang.Makers.File).SelectedItem as string == "pencil-0.6.8.3-linux-x64.tar.gz");
Choose(Lang.Makers.File, "pencil-0.6.8.3-linux-x64-lite.tar.gz");
Choose(Lang.Add.Version, "0.6.8.2");
Check("another file, also of another version", Find<ComboBox>(Lang.Makers.File).SelectedItem as string == "pencil-0.6.8.2-linux-x64-lite.tar.gz");
Choose(Lang.Add.Version, "0.6.8.3, the newest");
Choose(Lang.Makers.File, "pencil-0.6.8.3-linux-x64.tar.gz");
Click(Lang.Makers.Download);
Done();
Picture("a program from its makers", 900);
Check("it's here, and said to be theirs", library.Find("pencil")!.Installed?.File == "pencil-0.6.8.3-linux-x64.tar.gz" && Has(Lang.Makers.From("pencil-0.6.8.3-linux-x64.tar.gz")) && Has(Lang.Makers.NotProven));
shell.Home();
Check("the library says so, too", Has(Lang.Programs.UpToDate("0.6.8.3") + ", " + Lang.Makers.Mark));
shell.Open(shell.PageOf("pencil", Part.Versions));
Wait(0.5);
Check("its versions are theirs", Has(Lang.Makers.Mark1) && !Has(Lang.Picking.Other));
shell.Open(shell.PageOf("pencil", Part.Build));
Wait(0.5);
Picture("build, from its makers", 800);
Press(Lang.Makers.Build);
Picture("build, here again", 1000);
Check("nothing changes before that's pressed", Has(Lang.Makers.Changed) && library.Find("pencil")!.Choices.Makers);
Click(Lang.Common.Cancel);
Check("and it can be left", !Has(Lang.Makers.Changed) && Has(Lang.Makers.TakeAbout));
Press(Lang.Makers.Build);
Click(Lang.Makers.SwitchBack);
Done();
Check("now it's built here", library.Find("pencil")!.Installed is { File: null } && !library.Find("pencil")!.Choices.Makers);
shell.Open(shell.PageOf("pencil"));
Click(Lang.Tabs.GoBack);
Done();
Check("going back leads to theirs", library.Find("pencil")!.Installed is { File: not null } && library.Find("pencil")!.Choices.Makers);

// The user's own files in it
string opened = "", splash = Path.Combine(temp, "to put in", "splash.txt");
Editor.Start = file => opened = file;
Write(splash, "another picture");
shell.Open(shell.PageOf("pencil", Part.Customize));
Click(Lang.Swaps.Pick);
Picture("swap a file");
Check("the program itself isn't among them", Has("splash.txt") && !Has("pencil", true));
Find<TextBox>(Lang.Swaps.Search).Text = "nothing like that";
Check("nothing fits that", Has(Lang.Swaps.None));
Find<TextBox>(Lang.Swaps.Search).Text = "spl";
Check("but this does", Has("splash.txt"));
DropFile(splash);
Wait(0.5);
Picture("program, a swapped file", 1400);
Check("the user's file is in", Has(Lang.Swaps.Done("splash.txt")) && Has(Lang.Swaps.Yours) && File.ReadAllText(Path.Combine(library.Find("pencil")!.Folder.App, "splash.txt")) == "another picture");
Click($"{Lang.Swaps.Original}, splash.txt");
Check("and out again", Has(Lang.Swaps.Back("splash.txt")) && File.ReadAllText(Path.Combine(library.Find("pencil")!.Folder.App, "splash.txt")) == "a picture");

// Changes to its code
library.Take(library.Find("pencil")!, false);
shell.Work.Start(library.Look(library.Find("pencil")!).Entry);
Done();
shell.Open(shell.PageOf("pencil", Part.Build));
Wait(0.5);
Click(Lang.Edits.Pick);
Wait(0.5);
Picture("change a file");
Click($"{Lang.Edits.Edit}, CMakeLists.txt");
Check("it's opened in an editor", opened.EndsWith("CMakeLists.txt", StringComparison.Ordinal) && File.ReadAllText(opened).StartsWith("project(storm)", StringComparison.Ordinal) && Has(Lang.Edits.Same));
File.WriteAllText(opened, "project(storm)\n# mine");
shell.Open(shell.PageOf("pencil", Part.Build));
Picture("program, a change to its code", 900);
Check("the change waits for the next build", Has(Lang.Edits.Waits));
shell.Open(shell.PageOf("pencil"));
Check("that's said on the first page, too", Has(Lang.Edits.NotYet));
Click(Lang.Edits.Build);
Done();
Check("and then it's in", !Library.Outdated(library.Find("pencil")!) && library.Find("pencil")!.Installed!.Edits != null && !Has(Lang.Edits.NotYet));
made.Extra = "# theirs";
made.Tags.Insert(0, "v0.9");
library.Look(library.Find("pencil")!);
shell.Work.Start(library.Find("pencil")!, "v0.9");
Done();
Picture("program, changes that don't fit");
Check("changes that don't fit are asked about", Has(Lang.Edits.Heading1("pencil 0.9")) && Has("CMakeLists.txt"));
opened = "";
Click(Lang.Edits.Sort);
Check("both versions are in one file", File.ReadAllText(opened) is var both && both.Contains("# mine") && both.Contains("# theirs") && Edits.Marked(opened) && Has(Lang.Edits.Sorting(1)));
File.WriteAllText(opened, "project(storm)\n# ours");
shell.Open(shell.PageOf("pencil"));
Wait(0.5);
Click(Lang.Program.UpdateNow);
Done();
Check("once that's sorted out, it's built", library.Find("pencil")!.Installed!.Version == "v0.9");
made.Tags.Remove("v0.9");
made.Extra = "";

// Files that someone else has changed
string exe = library.Find("pencil")!.Exe!;
File.AppendAllText(exe, "a virus");
shell.Home();
Click(Lang.Programs.Open);
Wait(0.7);
Picture("program, changed files");
Check("a program with a changed file isn't opened", Has(Lang.Odd.Title) && Has(Lang.Odd.Line(Path.GetFileName(exe), Wrong.Changed)));
Click(Lang.Odd.Mend);
Done();
Check("the right one is back", !Has(Lang.Odd.Title) && !File.ReadAllText(exe).Contains("virus"));
File.AppendAllText(exe, "an update of its own");
library.LookOver(library.Find("pencil")!);
shell.Open(shell.PageOf("pencil"));
Click(Lang.Odd.Fine);
Check("or the user knows about it", !Has(Lang.Odd.Title) && Library.Odd(library.Find("pencil")!).Count == 0);

// A program that only gets to what the user picks
shell.Open(shell.PageOf("pencil", Part.Launch));
Check("a program that isn't locked in gets everywhere, and it says so", Has(Lang.Locked.Open) && !Has(Lang.Locked.Internet));
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Locked.Lock).IsChecked = true;
Wait(1);
Check("locked in, it gets to nothing yet", library.Find("pencil")!.Choices.Locked is { Internet: false, Folders.Count: 0 } && Has(Lang.Locked.LockAbout) && Has(Lang.Locked.InternetOff));
library.Let(library.Find("pencil")!, game, true);
shell.Open(shell.PageOf("pencil", Part.Launch));
Picture("launch, locked in", 1250);
Check("its folder is there, and can be taken away", Has(game) && Has($"{Lang.Locked.Remove}, {game}"));
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Locked.Internet).IsChecked = true;
Wait(1);
shell.Open(shell.PageOf("pencil"));
Check("its page says how far it gets", library.Find("pencil")!.Choices.Locked!.Internet && Has(Lang.Locked.Reach(1, true)));
Picture("program, locked in", 900);
shell.Open(shell.PageOf("pencil", Part.Launch));
Click($"{Lang.Locked.Remove}, {game}");
Wait(1);
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Locked.Lock).IsChecked = false;
Wait(1);
Check("and it can be let out again", library.Find("pencil")!.Choices.Locked == null && Has(Lang.Locked.Open));

// What's new
Makers.Forget();
Makers.Get = (_, _) => System.Text.Encoding.UTF8.GetBytes("""[{"tag_name":"v1.0","published_at":"2026-12-12T10:00:00Z","assets":[],"body":"## Drawing\r\n- Brushes can have **two colors** now, see [the manual](https://example.com)\r\n  - Their sizes follow the pressure of a pen\r\n- Large pictures open much faster\r\n\r\n## Fixed\r\n* Undo after closing a tab by @someone in https://github.com/a/pencil/pull/412\r\n\r\nThanks to everyone who helped!\r\n\r\n**Full Changelog**: https://github.com/a/pencil/compare/v0.6.8.3...v1.0"}]""");
library.Change(library.Find("pencil")!, c => c with { Latest = "v1.0", Version = null, Skip = null });
shell.Go(Tab.Updates);
Click(Lang.Program.WhatsNew);
Wait(1);
Picture("what's new", 800);
Check("what its makers wrote is shown, without links", Has("Brushes can have two colors now, see the manual") && Has("Undo after closing a tab by @someone in #412") && Has(Lang.Notes.Update("1.0")));
Makers.Forget();
Makers.Get = (_, _) => throw new Problem("There's no answer.");
shell.Open(new NewsPage("pencil"));
Wait(1);
Check("without an answer it says so", Has("There's no answer.") && Has(Lang.Notes.Page));

// A build that wants to download from somewhere else
Entry chat = library.Add(Recipe.Parse("""{ "name": "Chat Window", "source": "https://github.com/someone/chat-window", "builds": { "any": { "tools": { "node": "any" }, "get": ["npm ci --ignore-scripts"], "steps": ["npm run pack"] } } }"""));
Write(Path.Combine(chat.Folder.Given, "refused.txt"), "cdn.example.com");
Files.Write(chat.Folder.Question, Json.Text(new Question { Release = "v0.6.8.3", Sites = ["cdn.example.com"] }));
shell.Open(shell.PageOf("chat-window"));
Picture("another site", 800);
Check("it's asked before a build gets to a site that nobody knows", Has(Lang.Sites.Question("Chat Window 0.6.8.3")) && Has(Lang.Sites.Wants(["cdn.example.com"])) && Has(Lang.Sites.Allow));
shell.Open(shell.PageOf("chat-window", Part.Build));
Picture("build, its sites", 1100);
Check("the build's sites are listed", Has(Lang.Sites.Title) && Has(Lang.Sites.Refused));
Click($"{Lang.Sites.Allow}, cdn.example.com");
Wait(0.5);
Check("one more can be allowed", library.Find("chat-window")!.Choices.Sites is ["cdn.example.com"] && Has(Lang.Sites.Yours));
Click($"{Lang.Sites.Forbid}, cdn.example.com");
Wait(0.5);
Check("and taken back", library.Find("chat-window")!.Choices.Sites.Count == 0 && Has(Lang.Sites.Refused));

// A version that has a known security problem
Makers.Get = (_, _) => "[]"u8.ToArray();
library.Change(library.Find("pencil")!, c => c with { Holes = [new() { Id = "CVE-2026-31337", About = "Opening a picture that someone made for it can run their code.", Fix = "v1.0" }] });
shell.Go(Tab.Library);
Check("the library says so", Has(Lang.Programs.Risky(library.Find("pencil")!.Installed!.Version.TrimStart('v')), true));
shell.Open(shell.PageOf("pencil"));
Picture("program, a known problem", 1000);
Check("and its page says what it is, and what ends it", Has(Lang.Holes.Has("pencil " + Versions.Pretty(library.Find("pencil")!.Installed!.Version))) && Has(Lang.Program.UpdateNow) && !Has(Lang.Notes.Update("1.0")) && Has($"{Lang.Holes.See}, CVE-2026-31337"));
Click(Lang.Holes.Fine);
Wait(0.5);
Check("the user can know about it", !Has(Lang.Holes.Fine) && Library.Risks(library.Find("pencil")!).Count == 0);
library.Change(library.Find("pencil")!, c => c with { Holes = [], Latest = library.Find("pencil")!.Installed!.Version });
Makers.Forget();
Makers.Get = (url, _) => System.Text.Encoding.UTF8.GetBytes(url.Contains("/pencil/") || url.Contains("/brush/") ? Published(url.Contains("/brush/") ? "brush" : "pencil") : "[]");

// An extension for browsers, first not loaded, then loaded, and then wanting more
void Finished(Entry of, string? host, params (string File, string Text)[] files)
{
    foreach (string old in Files.List(of.Folder.App)) File.Delete(Path.Combine(of.Folder.App, old));
    foreach ((string file, string text) in files) Write(Path.Combine(of.Folder.App, file), text);
    Write(Path.Combine(of.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = of.Recipe.Name, Version = "v4.9", System = library.System, Recipe = Builder.Print(of.Recipe), For = host, Date = DateTimeOffset.Now.AddDays(-1), Files = Files.Fingerprints(of.Folder.App) }));
}
Finished(Put("Dimmer", Kinds.Extension, ["Internet"], [], "v4.9", "v4.9"), null, ("manifest.json", """{ "manifest_version": 3, "name": "Dimmer", "version": "4.9", "permissions": ["storage", "tabs"], "optional_permissions": ["history"], "host_permissions": ["<all_urls>"] }"""));
Finished(Put("Studio", Kinds.Web, ["Graphics and design"], [], "v4.9", "v4.9"), null, ("index.html", "<title>Studio</title>"));
shell.Open(shell.PageOf("studio", Part.Launch));
Wait(1);
Check("a web app says who gets to it", Has(Lang.Web.Off) && Has(Lang.Web.About) && Has(Lang.Web.Saved) && !Has(Lang.Web.Stop));
library.Change(library.Find("studio")!, c => c with { Port = 41973 });
using (CancellationTokenSource closed = new())
{
    Task serving = Task.Run(() => Web.Serve(library.Find("studio")!, TimeSpan.FromMinutes(1), closed.Token));
    Wait(1);
    Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Tabs.Desktop).IsChecked = true;
    Wait(1);
    Picture("web app", 860);
    Check("and where it is while it's open", Has(Lang.Web.On("http://studio.localhost:41973/")) && Has(Lang.Web.Stop));
    Click(Lang.Web.Stop);
    Wait(1);
    Check("it can be closed", Has(Lang.Web.Off) && serving.Wait(3000));
}
library.Remove(library.Find("studio")!);
string browser = Path.Combine(temp, "browser"), dimmer = library.Find("dimmer")!.Folder.App;
Browser.Instead = () => [new("Chrome", "/none/chrome", browser, "chrome://extensions"), new("Firefox", "/none/firefox", browser, "about:debugging#/runtime/this-firefox")];
shell.Open(shell.PageOf("dimmer"));
Check("an extension says what it may do", Has(Lang.Extensions.May) && Has(Lang.Extensions.AllSites) && Has("See the addresses and titles of your open tabs"));
Click(Lang.Kind.For(Kinds.Extension, "Dimmer"));
Wait(1);
Picture("extension, how to load it", 1150);
Check("its button leads to the steps if no browser has it", Has(Lang.Extensions.NotIn("Dimmer")) && Has(Lang.Extensions.OpenAt("Chrome", "chrome://extensions")) && Has(dimmer) && Has(Lang.Extensions.Fox) && Has("Browser"));
Write(Path.Combine(browser, "Default", "Secure Preferences"), "{\"path\":\"" + dimmer + "\"}");
Click(Lang.Extensions.Look);
Wait(1);
Picture("extension, loaded", 900);
Check("once it's loaded, that's seen", Has(Lang.Extensions.In(["Chrome"])) && !Has(Lang.Extensions.LoadIt));
Files.Write(library.Find("dimmer")!.Folder.Question, Json.Text(new Question { Release = "v5.0", Access = ["cookies", "nativeMessaging"] }));
shell.Open(shell.PageOf("dimmer"));
Picture("extension, it wants more", 1000);
Check("a version that wants more asks", Has(Lang.Extensions.Wants("Dimmer 5.0")) && Has("Talk to programs on your PC") && Has(Lang.Extensions.Allow));
Browser.Instead = null;

// A file that another program opens, here one from the library
Finished(Put("Ledger", Kinds.Opened, ["Office and writing"], [], "v4.9", "v4.9"), null, ("ledger.jar", "x"));
Built ledger = ProgramFolder.BuiltIn(library.Find("ledger")!.Folder.App)!;
Write(Path.Combine(library.Find("ledger")!.Folder.App, ProgramFolder.Record), Json.Text(ledger with { Start = "ledger.jar" }));
shell.Open(shell.PageOf("ledger"));
Click("Open Ledger");
Wait(1);
Picture("open with, nothing picked", 700);
Check("the first time, it asks what opens it", Has(Lang.Opening.Title(".jar files")) && Has(Lang.Opening.Pick));
library.OpenWith("a.jar", null, library.Openers().First().Id);
shell.Open(shell.PageOf("ledger", Part.Launch));
Wait(1);
Picture("open with, picked", 700);
Check("then it's known for all of them", Has(Lang.Programs.Open) && !Has(Lang.Opening.Title(".jar files")));
library.OpenWith("a.jar", null);

// Plugins: those that come along, and one that someone else has made
shell.Go(Tab.Plugins);
Wait(1);
Picture("plugins", 900);
Check("the plugins are there", Has("Console games") && Has("Tested programs") && Has("Add-ons for other programs") && Has(Lang.Plugins.FromFolder) && !Has(Lang.Plugins.PutBack));
Find<Avalonia.Controls.Primitives.ToggleButton>(Lang.Plugins.Switch("Console games")).IsChecked = false;
Wait(1);
Check("one can be switched off", !library.Settings.Plugins.ContainsKey("tested") && library.Settings.Plugins.GetValueOrDefault("games") == Plugins.Off && !Toolbox.Catalog.ContainsKey("rgbds"));
Click(Lang.Plugins.MoreAbout("Console games"));
Wait(1);
Picture("plugin, what's in it", 900);
Check("its page says what's in it", Has(Lang.Plugins.Opens) && Has("RGBDS") && Has("github.com") && Has(Lang.Plugins.GoesOn));
Click(Lang.Common.Remove);
Wait(1);
Picture("plugins, one removed", 900);
Check("a removed one can be put back", Has(Lang.Plugins.PutBack) && library.Settings.Plugins.GetValueOrDefault("games") == Plugins.Removed);
Click(Lang.Plugins.PutBack);
Wait(1);
Check("and is in use again", Plugins.On.Any(p => p.Id == "games") && !Has(Lang.Plugins.PutBack));
string teachers = Path.Combine(temp, "Recipes for teachers");
Write(Path.Combine(teachers, "plugin.json"), """{ "plugin": 1, "name": "For teachers", "about": "Programs for the classroom, and the files of an old quiz program.", "by": "Someone", "number": "1.2", "opens": { ".quiz": "quizzes" } }""");
Write(Path.Combine(teachers, "recipes", "quiz.json"), """{ "recipe": 1, "name": "Quiz Maker", "source": "https://github.com/someone/quiz-maker", "builds": { "windows-x64": { "steps": ["cmake --build ."], "start": "quiz.exe" } } }""");
shell.Open(new PluginPage(Plugins.Peek(library.Home, teachers), teachers));
Wait(1);
Picture("plugin of someone else, before it's added", 900);
Check("it says that it's someone else's", Has(Lang.Plugins.NotOurs) && Has("Quiz Maker") && Plugins.All.Count == 3);
Click(Lang.Plugins.AddIt);
Wait(1);
Check("then it's there", Plugins.On.Any(p => p.Id == "for-teachers") && Has("For teachers"));
library.Remove(Plugins.All.First(p => p.Id == "for-teachers"));

// An add-on that goes into two of the user's projects
Finished(Put("Talker", Kinds.AddOn, ["Development"], [], "v4.9", "v4.9"), "godot", ("addons/talker/plugin.cfg", "x"), ("addons/talker/talker.gd", "x"));
string cave = Path.Combine(temp, "Godot", "Cave Game"), town = Path.Combine(temp, "Godot", "Town");
foreach (string project in new[] { cave, town }) Write(Path.Combine(project, "project.godot"), "");
Write(Path.Combine(town, "addons", "talker", "plugin.cfg"), "from somewhere else");
shell.Open(shell.PageOf("talker", Part.Launch));
Wait(1);
Check("an add-on for Godot asks for a project", Has(Lang.Addons.For("Godot")) && Has(Lang.Addons.Projects(0)) && Has(Lang.Addons.Pick));
library.Into(library.Find("talker")!, cave, true);
library.Change(library.Find("talker")!, c => c with { Places = [cave, town] });
shell.Open(shell.PageOf("talker", Part.Launch));
Wait(1);
Picture("add-on, its places", 700);
Check("it says how it is with each one", Has(Lang.Addons.In) && Has(Lang.Addons.Another) && Has("Then turn it on in Godot: Project > Project Settings > Plugins.") && Has("Places"));
Click($"{Lang.Addons.Replace}, Town");
Wait(1);
Check("one that isn't from SourceBK can be replaced", File.ReadAllText(Path.Combine(town, "addons", "talker", "plugin.cfg")) == "x" && library.Find("talker")!.Choices.Places?.Count == 2);
Click($"{Lang.Addons.Take}, Cave Game");
Wait(1);
Check("and taken out", !Directory.Exists(Path.Combine(cave, "addons")));

// A font, with whatever someone types
if (Directory.GetFiles("/usr/share/fonts", "*.ttf", SearchOption.AllDirectories).FirstOrDefault(f => f.Contains("Bold")) is { } letters)
{
    Entry font = Put("Letters", Kinds.Font, ["Art and design"], [], "v4.9", "v4.9");
    Finished(font, null, ("OFL.txt", "x"));
    File.Copy(letters, Path.Combine(font.Folder.App, "Letters.ttf"));
    shell.Open(shell.PageOf("letters", Part.Launch));
    Wait(1);
    Picture("font, preview", 700);
    Check("a font shows what it looks like", Has(Face.Read(letters)!.Name) && Has(Lang.Fonts.NotInstalled) && shell.GetVisualDescendants().OfType<Image>().Any(i => i.Source != null && i.Bounds.Height is > 25 and < 60));
}

// The next one's download while one is being built
made.Hold.Reset();
Entry one = Put("First", "app", [], [], null, "v1.0"), two = Put("Second", "app", [], [], null, "v1.0");
shell.Work.Start(one);
shell.Work.Start(two);
shell.Go(Tab.Building);
Wait(2);
Picture("building page, the next one is here");
Check("the next one's download comes meanwhile", Has(Lang.Builds.Here));
made.Hold.Set();
Done();
Check("and both get built", library.Find("first")!.Installed != null && library.Find("second")!.Installed != null);

// A connection where every download counts
Entry away = Put("Third", "app", [], [], null, "v1.0"), here = Put("Fourth", "app", [], [], null, "v1.0");
Write(Path.Combine(temp, "here", "main.c"), "x");
Network.Look = () => true;
Network.Forget();
shell.Work.Start(away);
shell.Go(Tab.Building);
Wait(1);
Picture("building page, waits for another connection");
Check("nothing big comes over a phone's hotspot", shell.Work.Now == null && Has(Lang.Builds.Held) && Has(Lang.Builds.HeldAbout) && !shell.Work.Busy);
shell.Open(shell.PageOf("third"));
Wait(0.5);
Picture("program, waits for another connection");
Check("its own page says so, too", Has(Lang.Builds.HeldTitle("Third")));
Click(Lang.Builds.Anyway);
Wait(2.5);
Done();
Check("unless the user wants it now", library.Find("third")!.Installed != null);
shell.Work.Start(here);
Wait(1);
Network.Look = () => false;
Network.Forget();
for (int i = 0; i < 20 && library.Find("fourth")!.Installed == null; i++) Wait(0.5);
Check("or once the connection is another one", library.Find("fourth")!.Installed != null);

// A project that's only watched
shell.Go(Tab.Updates);
Click(Lang.Watching.Title);
Picture("watch list, empty");
Find<TextBox>(Lang.Watching.Box).Text = "https://github.com/someone/synth";
Click(Lang.Watching.Watch);
Wait(0.5);
Check("a project can be watched", library.Watching.Single().Name == "synth" && Has(Lang.Watching.Watches("synth")));
library.Hear("https://github.com/someone/untagged");
made.Own["https://github.com/someone/synth"] = ["v2.1", "v2.0"];
library.Listen(_ => { }, default);
made.Own["https://github.com/someone/synth"] = ["v2.2", "v2.1", "v2.0"];
library.Listen(_ => { }, default);
shell.Go(Tab.Updates);
Picture("updates, something new on the watch list", 800);
Check("something new is on the page with all updates", Has(Lang.Watching.Title) && Has("synth, new"));
Click(Lang.Watching.Title);
Picture("watch list");
Check("and the list says how it is with each", Has("synth, new") && Has(Lang.Watching.NoReleases));
Click($"{Lang.Watching.Seen}, synth");
Wait(0.3);
Check("until it's been seen", !library.Watching.Find(w => w.Name == "synth")!.News);
Click($"{Lang.Watching.Stop}, untagged");
Wait(0.3);
Check("and one can go", library.Watching.Count == 1);

// A fix that isn't released yet
const string change = "https://github.com/demo/third/pull/42";
string diff = "diff --git a/src/song.c b/src/song.c\nindex 1..2 100644\n--- a/src/song.c\n+++ b/src/song.c\n@@ -41,7 +41,9 @@ int load(song *s, const char *path)\n   FILE *f = fopen(path, \"rb\");\n   if (!f) return 0;\n   fread(&s->head, sizeof s->head, 1, f);\n-  s->rows = malloc(s->head.rows * 4);\n+  if (s->head.rows > MAX_ROWS) { fclose(f); return 0; }\n+  s->rows = calloc(s->head.rows, 4);\n+  if (!s->rows) { fclose(f); return 0; }\n   fread(s->rows, 4, s->head.rows, f);\n   fclose(f);\n   return 1;\ndiff --git a/CMakeLists.txt b/CMakeLists.txt\nindex 1..2 100644\n--- a/CMakeLists.txt\n+++ b/CMakeLists.txt\n@@ -1,1 +1,2 @@\n project(storm)\n+add_compile_definitions(MAX_ROWS=65536)\n";
Fixes.Get = (url, _) => System.Text.Encoding.UTF8.GetBytes(url.EndsWith(".diff", StringComparison.Ordinal) ? diff : """{ "title": "Don't crash on songs with too many rows", "user": { "login": "wavetable-fan" }, "merged": false, "author_association": "CONTRIBUTOR", "updated_at": "2026-12-30T10:00:00Z" }""");
Entry third = library.Find("third")!;
library.Change(third, c => c);
Write(third.Folder.Recipe, File.ReadAllText(third.Folder.Recipe).Replace(third.Recipe.Source, "https://github.com/demo/third"));
Write(Path.Combine(third.Folder.App, ProgramFolder.Record), File.ReadAllText(Path.Combine(third.Folder.App, ProgramFolder.Record)).Replace(third.Recipe.Source, "https://github.com/demo/third"));
library.Change(library.Find("third")!, c => c);
shell.Open(shell.PageOf("third", Part.Versions));
Wait(1);
Picture("versions, with fixes on top", 800);
Check("a fix can be added there", Has(Lang.Fixes.Add) && !Has(Lang.Fixes.Title));
Click(Lang.Fixes.Add);
Find<TextBox>(Lang.Fixes.Box).Text = change;
Wait(1.5);
Picture("add a fix", 1000);
Check("it shows who, what and every line before anything is built", Has("Don't crash on songs with too many rows (#42)") && Has(Lang.Fixes.Anyone) && Has("src/song.c") && Has($"{Lang.Fixes.Steers} CMakeLists.txt") && library.Find("third")!.Choices.Fixes.Count == 0);
Click(Lang.Fixes.Use);
Wait(0.5);
Check("added, it waits for a build", library.Find("third")!.Choices.Fixes.Count == 1 && Library.Unmended(library.Find("third")!));
shell.Open(shell.PageOf("third", Part.Versions));
Wait(1);
Picture("versions, a fix waits", 800);
Check("fixes have their place above the versions", Has(Lang.Fixes.Title) && Has(Lang.Fixes.About) && Has(Lang.Fixes.Build(1)));
shell.Open(shell.PageOf("third"));
Wait(0.5);
Picture("program, a fix waits");
Check("and its page says so", Has("Don't crash on songs with too many rows (#42) isn't in the version you have yet."));
Files.Write(library.Find("third")!.Folder.Question, Json.Text(new Question { Release = "v1.1", Fixes = ["42"] }));
library.Change(library.Find("third")!, c => c);
shell.Work.Clear("third");
shell.Open(shell.PageOf("third"));
Wait(0.5);
Picture("program, a fix doesn't fit");
Check("one that doesn't fit is asked about", Has(Lang.Fixes.Question("Third 1.1")) && Has(Lang.Fixes.Without(1)));
File.Delete(library.Find("third")!.Folder.Question);

// What SourceBK did
library.History.Clear();
string spot = Path.Combine(temp, "Godot", "Town");
DateTimeOffset moment = DateTimeOffset.Now;
library.History.Add(new() { What = Did.Checks, Date = moment.AddDays(-3), Put = [new(Trace.Task, "SourceBK updates")] });
library.History.Add(new() { What = Did.Installed, Date = moment.AddDays(-3), Program = "third", Name = "Third", To = "v0.9", Put = [new(Trace.Menu, "Third"), .. new[] { ".fur", ".dmf", ".ftm", ".mod", ".it", ".s3m", ".xm" }.Select(t => new Trace(Trace.Opens, t)), new(Trace.Offers, ".wav")] });
library.History.Add(new() { What = Did.Installed, Date = moment.AddDays(-1), Program = "talker", Name = "Talker", To = "v4.9", Put = [new(Trace.AddOn, spot)] });
library.History.Add(new() { What = Did.Updated, Date = moment.AddMinutes(-50), Program = "third", Name = "Third", From = "v0.9", To = "v1.0", Alone = true });
library.History.Add(new() { What = Did.Removed, Date = moment.AddMinutes(-20), Program = "gone", Name = "Old Player", From = "v2.0", Source = "https://github.com/someone/old-player", Taken = [new(Trace.Menu, "Old Player"), new(Trace.Desktop, "Old Player")] });
shell.Open(new HistoryPage());
Wait(1);
Picture("history", 1000);
Check("it says what was done and what that changed", Has("Updated Third from 0.9 to 1.0") && Has("Uninstalled Old Player 2.0") && Has(Lang.History.Line(new(Trace.Opens, ".fur"), true)) && !Has(Lang.History.Line(new(Trace.Offers, ".wav"), true)));
Click(Lang.History.ShowAll(9));
Check("also all of it", Has(Lang.History.Line(new(Trace.Offers, ".wav"), true)));
Click($"{Lang.History.Undo}, {Lang.History.Line(new(Trace.AddOn, spot), true)}");
Wait(1);
Check("and takes back what's still there", !Directory.Exists(Path.Combine(spot, "addons", "talker")) && Has(Lang.History.Undone(1)) && library.History.All()[0] is { What: Did.Changed, Taken.Count: 1 });
shell.Open(new HistoryPage("third"));
Wait(1);
Check("or only of one program", Has("Installed Third 0.9") && !Has("Installed Talker 4.9"));

shell.Home();
shell.Open(new AddPage("https://github.com/makers/brush"));
Wait(1.5);
Picture("add, only a download", 900);
Check("what can't be built can be had from its makers", Has(Lang.Makers.CantBuildAbout));
Click(Lang.Makers.Switch);
Picture("add, only a download, taken", 900);
Click(Lang.Makers.Download);
Done();
Check("and is there", library.Find("brush")!.Installed?.File != null);
shell.Open(shell.PageOf("brush", Part.Build));
Wait(0.5);
Picture("build, only from its makers");

// Fifty programs
library = new(new Home(Path.Combine(temp, "fifty")), null, made, made);
for (int i = 0; i < 50; i++) Put($"Program {i}", "app", [i % 2 == 0 ? "3D" : "Games"], [], "v1.0", "v1.0");
shell.Use(library);
System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
shell.Home();
Dispatcher.UIThread.RunJobs();
AvaloniaHeadlessPlatform.ForceRenderTimerTick(1);
Console.WriteLine($"A library of 50 programs shows after {clock.ElapsedMilliseconds} ms");
Check("that's quick enough", clock.ElapsedMilliseconds < 1000);
Picture("fifty programs");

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

void Press(string name)
{
    RadioButton part = Find<RadioButton>(name);
    if (!part.IsEffectivelyEnabled) throw new InvalidOperationException($"\"{name}\" is switched off.");
    part.IsChecked = true;
    Wait(0.3);
}

void Click(string name)
{
    Button button = Find<Button>(name);
    if (!button.IsEffectivelyEnabled) throw new InvalidOperationException($"\"{name}\" is switched off.");
    button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    Walk(); // A screen reader doesn't wait until a page is complete.
    Wait(0.3);
    HashSet<string> heard = Walk();
    foreach (Button there in shell.GetVisualDescendants().OfType<Button>())
        if (there.IsEffectivelyVisible && (AutomationProperties.GetName(there) ?? there.Content as string) is { } label && !heard.Contains(label)) { Check($"after \"{name}\", a screen reader gets to \"{label}\"", false); return; }
}

/// Goes through the window the way Windows does it for a screen reader: to the first part inside, and from there to the next one beside it.
HashSet<string> Walk()
{
    HashSet<string> heard = [];
    void Into(AutomationPeer? at, int depth)
    {
        for (int i = 0; at != null && i < 2000 && depth < 60; i++)
        {
            heard.Add(at.GetName());
            Into(at.GetChildren().FirstOrDefault(), depth + 1);
            IReadOnlyList<AutomationPeer>? beside = at.GetParent()?.GetChildren();
            int here = -1;
            for (int k = 0; k < (beside?.Count ?? 0); k++) if (ReferenceEquals(beside![k], at)) here = k;
            at = here >= 0 && here + 1 < beside!.Count ? beside[here + 1] : null;
        }
    }
    Into(reader ??= ControlAutomationPeer.CreatePeerForElement(shell), 0);
    return heard;
}

/// A program as if it had been built, or only added if there's no version.
Entry Put(string name, string kind, string[] category, string[] tags, string? have, string latest, Func<Choices, Choices>? choices = null)
{
    string link = $"https://example.com/makers/{name.ToLowerInvariant().Replace(' ', '-')}";
    made.Own[link] = [.. new[] { latest, have }.OfType<string>().Distinct()];
    Entry entry = library.Add(new Recipe
    {
        Name = name, Kind = kind, Category = [.. category], Tags = [.. tags], Source = link, Summary = "Made up", License = "MIT",
        Builds = new() { ["any"] = new() { Steps = ["cmake --build {build}"], Keep = ["{build}/furnace"], Start = "furnace" } },
    });
    if (have != null)
    {
        Write(Path.Combine(entry.Folder.App, "furnace"), new string('x', name.Length * 200_000));
        Write(Path.Combine(entry.Folder.App, ProgramFolder.Record), Json.Text(new Built { Name = name, Version = have, System = library.System, Recipe = Builder.Print(entry.Recipe), Start = "furnace", Date = DateTimeOffset.UtcNow }));
    }
    return library.Change(entry, c => (choices ?? (x => x))(c with { Latest = latest, Checked = DateTimeOffset.UtcNow.AddHours(-1) }));
}

/// Drops a file or a folder on the window, the way Explorer does it.
void DropFile(string path)
{
    Avalonia.Input.DataTransfer dropped = new();
    dropped.Add(Avalonia.Input.DataTransferItem.CreateFile(Directory.Exists(path) ? shell.StorageProvider.TryGetFolderFromPathAsync(new Uri(path)).GetAwaiter().GetResult() : (Avalonia.Platform.Storage.IStorageItem?)shell.StorageProvider.TryGetFileFromPathAsync(new Uri(path)).GetAwaiter().GetResult()));
    foreach (var type in new[] { Avalonia.Input.Raw.RawDragEventType.DragEnter, Avalonia.Input.Raw.RawDragEventType.DragOver, Avalonia.Input.Raw.RawDragEventType.Drop }) shell.DragDrop(new(300, 200), type, dropped, Avalonia.Input.DragDropEffects.Copy);
}

/// The color in the middle of an icon, and how solid its corner is.
string Middle(string icon)
{
    using SkiaSharp.SKBitmap picture = SkiaSharp.SKBitmap.Decode(Icons.Largest(File.ReadAllBytes(icon)));
    SkiaSharp.SKColor middle = picture.GetPixel(picture.Width / 2, picture.Height / 2);
    return $"{middle.Red:X2}{middle.Green:X2}{middle.Blue:X2} {picture.GetPixel(0, 0).Alpha}";
}

/// The programs on the page, whatever they look like.
string Rows()
{
    Wait(0.2);
    return string.Join(", ", shell.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && (b.Classes.Contains("row") || b.Classes.Contains("tight") || b.Classes.Contains("card"))).Select(b => AutomationProperties.GetName(b)).Order(StringComparer.OrdinalIgnoreCase));
}

/// What a screen reader adds to a button's name.
string Said(string name) => AutomationProperties.GetItemStatus(Find<Button>(name)) ?? "";

bool Has(string text, bool start = false)
{
    Wait(0.2);
    return shell.GetVisualDescendants().OfType<Control>().Any(c => c.IsEffectivelyVisible && ((c is TextBlock t ? t.Text : AutomationProperties.GetName(c)) is { } said && (start ? said.StartsWith(text, StringComparison.Ordinal) : said == text)));
}

void Choose(string name, string option)
{
    ComboBox from = Find<ComboBox>(name);
    int at = from.ItemsSource!.Cast<string>().ToList().IndexOf(option);
    Check($"{name} offers \"{option}\"", at >= 0);
    from.SelectedIndex = at;
    Wait(0.2);
}

void Keys(Avalonia.Input.PhysicalKey key, bool control)
{
    shell.KeyPressQwerty(key, control ? Avalonia.Input.RawInputModifiers.Control : Avalonia.Input.RawInputModifiers.None);
    shell.KeyReleaseQwerty(key, control ? Avalonia.Input.RawInputModifiers.Control : Avalonia.Input.RawInputModifiers.None);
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
    public string[] Says { get; set; } = []; // What the step that fails has to say.
    public bool Away { get; set; }
    public int Built { get; private set; }
    public Func<string, Tried?> Starts { get; set; } = _ => new(null, []);
    public Tried? Start(ProgramFolder program, string exe, string settings, Action<string> line, CancellationToken cancel) => Starts(exe);
    public bool Has(string link, string commit, string folder, string keep) => commit == "0000";
    public bool Again(string link, string commit, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel) => true;
    public string Extra { get; set; } = ""; // One more line in a project's CMakeLists.txt.
    public string Code { get; set; } = Versions.Code(new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), "8c5903ddf96717a94d1b4f227d1b968ad4f3fcb1");
    public ManualResetEventSlim Hold { get; set; } = new(true);

    public bool Handles(string link) => true;
    public Dictionary<string, string> Ids { get; } = [];
    public Dictionary<string, List<string>> Own { get; } = []; // Projects with releases of their own.
    public Dictionary<string, string> Releases(string link, CancellationToken cancel) => Away ? throw new Problem("There's no answer.") :
        (Own.TryGetValue(link, out List<string>? own) ? own : Address.Local(link) || Address.Archive(link) || link.Contains("untagged") ? [] : link.Contains("aseprite") ? ["v1.3.18.7", "v1.3.18.6", "v1.3.18-beta3", "v1.3.17"] : (List<string>)[.. Tags]).ToDictionary(t => t, t => Ids.GetValueOrDefault(t, "1111"));
    public string Newest(string link, string? branch, IEnumerable<string> known, CancellationToken cancel) => branch == null ? Code : Heads.GetValueOrDefault(branch) ?? throw new Problem(Lang.Source.NoBranch(branch));
    public Dictionary<string, string> Heads { get; } = new() { ["master"] = Versions.Code(new(2026, 12, 20, 9, 30, 0, TimeSpan.Zero), "8c5903ddf96717a94d1b4f227d1b968ad4f3fcb1"), ["dev"] = Versions.Code(new(2026, 12, 27, 8, 15, 0, TimeSpan.Zero), new('5', 40)), ["wavetable-editor"] = Versions.Code(new(2026, 11, 2, 8, 15, 0, TimeSpan.Zero), new('4', 40)) };
    public Dictionary<string, string> Branches(string link, CancellationToken cancel) => Heads.ToDictionary(h => h.Key, h => Versions.Id(h.Value));
    public string? Commit(string link, string id, CancellationToken cancel) => id[0] == '9' ? null : Versions.Code(new(2026, 12, 24, 20, 4, 0, TimeSpan.Zero), id);
    public bool KeepsOld => true;
    public string Fetch(string link, string release, string? id, string folder, string keep, Action<Progress> say, Action<string> log, CancellationToken cancel)
    {
        foreach (string dir in new[] { "papers", "demos", "instruments", "wavetables" })
        {
            Directory.CreateDirectory(Path.Combine(folder, dir));
            File.WriteAllText(Path.Combine(folder, dir, "a.txt"), "x");
        }
        if (link.Contains("storm", StringComparison.OrdinalIgnoreCase) || link.Contains("pencil")) File.WriteAllText(Path.Combine(folder, "CMakeLists.txt"), $"project(storm)\n{Extra}");
        if (id != null && Ids.GetValueOrDefault(release, "1111") is var now && now != id) throw new Unanswered(new() { Release = release, Moved = now }, "Changed.");
        return "0000";
    }

    public IReadOnlyList<string> Tracked(string folder, string keep) => Files.List(folder);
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
        if (Broken) foreach (string one in Says) line(one); else line("[824/1294] Building CXX object");
        Hold.Wait(cancel);
        Built++;
        File.WriteAllText(Path.Combine(room.Program.Build, "furnace"), "x");
        File.WriteAllText(Path.Combine(room.Program.Build, "furnace.exe"), "x");
        string storm = Path.Combine(room.Program.Build, "storm");
        File.WriteAllBytes(storm, [0x7F, (byte)'E', (byte)'L', (byte)'F']);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(storm, File.GetUnixFileMode(storm) | UnixFileMode.UserExecute);
        return Broken ? 1 : 0;
    }
}
