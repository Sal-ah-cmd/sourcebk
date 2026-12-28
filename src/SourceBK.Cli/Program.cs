using SourceBK;

const string Help = """
    sourcebk add <source> [code]               Adds a program to the library. With "code", its newest code
                                               instead of its releases.
    sourcebk steps <source>                    Shows how a program would be built
                                               A source is a link to a project, a link to a zip or tar.gz, a zip,
                                               tar.gz or folder on this PC, a name, or a recipe file.
    sourcebk build <program> [version]         Builds and installs it. The version "code" follows the newest code
                                               instead of releases.
    sourcebk update [program]                  Looks for new versions and builds them
    sourcebk list                              Shows the library
    sourcebk versions <program>                Shows every version that can be built
    sourcebk back <program>                    Goes back to the version before
    sourcebk open <program>                    Opens it
    sourcebk remove <program>                  Uninstalls it
    sourcebk recipes                           Shows the programs SourceBK has a recipe for
    sourcebk check                             What the background check does: builds what's new
    sourcebk inside <program> "<command>"      Runs a command in a program's sandbox, for working on a recipe
    sourcebk takeover                          Moves Aseprite over from Aseprite Updater

    For making releases of SourceBK itself:
    sourcebk key <file>                        Makes a signing key
    sourcebk sign <installer> <version> <key>  Signs an installer
    """;

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Library library = new(new Home());
try
{
    switch (args.ElementAtOrDefault(0))
    {
        case "add":
        {
            bool code = args.ElementAtOrDefault(2) == "code";
            Entry entry = library.Add(Load(Need(1), code));
            if (code && !Library.TakesCode(entry.Recipe)) throw new Problem($"{entry.Recipe.Name}'s recipe is only for certain releases.");
            if (code) entry = library.Change(entry, c => c with { Code = true });
            if (entry.Recipe.Type != null) Console.WriteLine($"There's no recipe for this. SourceBK worked the steps out by itself and took it for {entry.Recipe.Type}. That may be wrong. To see them: sourcebk steps {(args[1].Contains(' ') ? $"\"{args[1]}\"" : args[1])}");
            Console.WriteLine($"Added {entry.Recipe.Name}. Build it with: sourcebk build {entry.Id}");
            return 0;
        }
        case "steps":
            Console.WriteLine(Json.Text(Load(Need(1))));
            return 0;
        case "build":
        {
            Entry entry = Get(Need(1));
            string? wanted = args.ElementAtOrDefault(2);
            if (wanted == "code")
            {
                if (!Library.TakesCode(entry.Recipe)) throw new Problem($"{entry.Recipe.Name}'s recipe is only for certain releases.");
                entry = library.Change(entry, c => c with { Code = true });
                wanted = null;
            }
            (entry, List<string> releases) = library.Look(entry, stop.Token);
            string release = wanted == null ? Versions.Latest(releases, entry.Choices.Betas) ?? releases[0]
                : releases.FirstOrDefault(r => r == wanted || Versions.Pretty(r) == wanted || wanted.Length >= 7 && Versions.Id(r).StartsWith(wanted, StringComparison.Ordinal)) ?? throw new Problem($"There's no version {wanted}.");
            return Build(library.Change(entry, c => c with { Version = wanted == null ? null : release }), release);
        }
        case "update":
        {
            int worst = 0;
            foreach (Entry each in args.Length > 1 ? [Get(args[1])] : library.Programs())
            {
                (Entry entry, List<string> releases) = library.Look(each, stop.Token);
                if (library.Due(entry, releases, args.Length > 1) is { } release) worst = Math.Max(worst, Build(entry, release));
                else Console.WriteLine($"{entry.Recipe.Name} {(entry.Installed is { } have ? Versions.Pretty(have.Version) + " is up to date" : "isn't installed")}");
            }
            return worst;
        }
        case "list":
            foreach (Entry entry in library.Programs())
                Console.WriteLine($"{entry.Id,-24} {(entry.Installed is { } have ? Versions.Pretty(have.Version) : "not built"),-16} {library.Space(entry) >> 20,6} MB{(entry.Waiting == null ? "" : "  update ready")}");
            return 0;
        case "versions":
            foreach (string release in library.Look(Get(Need(1)), stop.Token).Releases) Console.WriteLine(Versions.IsCode(release) ? $"{Versions.Pretty(release)}  {Versions.Id(release)[..10]}" : Versions.Pretty(release));
            return 0;
        case "back":
        {
            Entry entry = Get(Need(1));
            string before = entry.Previous?.Version ?? throw new Problem($"There's no earlier {entry.Recipe.Name} to go back to.");
            return Build(library.Change(entry, c => c with { Version = before }), before);
        }
        case "open":
            Library.Open(Get(Need(1)));
            return 0;
        case "remove":
        {
            Entry entry = Get(Need(1));
            string? left = library.Remove(entry);
            Console.WriteLine($"Removed {entry.Recipe.Name}." + (left == null ? "" : $" Files you had saved in its folder are still in {left}"));
            return 0;
        }
        case "recipes":
            foreach (Recipe recipe in RecipeBook.Bundled.All()) Console.WriteLine($"{recipe.Name,-20} {recipe.Source}{(recipe.For(library.System) == null ? "  (not on this computer yet)" : "")}");
            return 0;
        case "check":
            foreach (News news in Checker.Run(library, Console.WriteLine, stop.Token)) Console.WriteLine($"{news.Title}. {news.Text}");
            return 0;
        case "inside":
        {
            int code = library.Inside(Get(Need(1)), Need(2), Console.WriteLine, stop.Token);
            Console.WriteLine($"It ended with code {code} (0x{code:X8})");
            return code;
        }
        case "takeover":
        {
            Entry entry = TakeOver.Take(library, Load("Aseprite"), TakeOver.Folder, p => Console.WriteLine(p.Text));
            Console.WriteLine($"{entry.Recipe.Name} {Versions.Pretty(entry.Installed!.Version)} is in the library.");
            return 0;
        }
        case "key":
        {
            string file = Need(1);
            if (File.Exists(file)) throw new Problem($"{file} is already there.");
            string password = Secret("Password for the key: ");
            if (password.Length < 12) throw new Problem("Use at least 12 characters.");
            if (Secret("Once more: ") != password) throw new Problem("Those weren't the same.");
            (string secret, string open) = SelfUpdate.NewKey(password);
            File.WriteAllText(file, secret);
            Console.WriteLine($"The key is in {file}. Keep it and its password off GitHub.\nThis half belongs in SelfUpdate.cs:\n{open}");
            return 0;
        }
        case "sign":
        {
            string installer = Need(1), folder = Path.GetDirectoryName(Path.GetFullPath(installer))!;
            (byte[] manifest, byte[] signature) = SelfUpdate.Sign(installer, Need(2), File.ReadAllText(Need(3)), Secret("Password for the key: "));
            File.WriteAllBytes(Path.Combine(folder, "sourcebk.json"), manifest);
            File.WriteAllBytes(Path.Combine(folder, "sourcebk.json.sig"), signature);
            Console.WriteLine("Upload the installer, sourcebk.json and sourcebk.json.sig together.");
            return 0;
        }
        default:
            Console.WriteLine(Help);
            return args.Length == 0 ? 0 : 1;
    }
}
catch (OperationCanceledException) { Console.WriteLine("Stopped."); return 1; }
catch (Problem ex) { Console.WriteLine($"Error: {ex.Message}"); return 1; }

string Need(int at) => args.ElementAtOrDefault(at) ?? throw new Problem("Something is missing. Run sourcebk without anything to see how it works.");
Entry Get(string id) => library.Find(id.ToLowerInvariant()) ?? throw new Problem($"There's no {id} in the library.");

static string Secret(string question)
{
    Console.Write(question);
    System.Text.StringBuilder typed = new();
    while (Console.ReadKey(true) is var key && key.Key != ConsoleKey.Enter)
        if (key.Key == ConsoleKey.Backspace) typed.Length = Math.Max(0, typed.Length - 1);
        else if (!char.IsControl(key.KeyChar)) typed.Append(key.KeyChar);
    Console.WriteLine();
    return typed.ToString();
}

Recipe Load(string from, bool code = false) => File.Exists(from) && from.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(from) != "package.json" ? Recipe.Parse(File.ReadAllText(from))
    : (Environment.GetEnvironmentVariable("SOURCEBK_NO_RECIPES") == null ? RecipeBook.Bundled.For(from) : null)
    ?? library.WorkOut((Path.Exists(from) ? Address.For(from) : Address.Read(from)) ?? throw new Problem("There's no recipe with that name, and it isn't a link to a project."), p => Console.Error.WriteLine(p.Text), stop.Token, code).Recipe;

int Build(Entry entry, string release)
{
    string last = "";
    bool all = Environment.GetEnvironmentVariable("SOURCEBK_VERBOSE") != null;
    Outcome outcome = library.Build(entry, release, false, p =>
    {
        if (p.Text != last && !all) Console.WriteLine(p.Text);
        last = p.Text;
    }, all ? Console.WriteLine : null, stop.Token);
    Console.WriteLine(outcome switch
    {
        Outcome.Waiting => $"{entry.Recipe.Name} {Versions.Pretty(release)} is ready. It goes in once {entry.Recipe.Name} is closed.",
        Outcome.Installed => $"{entry.Recipe.Name} {Versions.Pretty(release)} is installed.",
        _ => $"{entry.Recipe.Name} {Versions.Pretty(release)} is up to date.",
    });
    return 0;
}
