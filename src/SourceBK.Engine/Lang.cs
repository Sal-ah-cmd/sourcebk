namespace SourceBK;

/// <summary>
/// Everything SourceBK says to people: in the window, in notifications, in the command and when something goes wrong. It's
/// all in here, so that one thing has one name everywhere, and so that it can be translated one day. Texts that belong to a
/// recipe or a project type are in those files. What goes into a log stays where it's written, in English, because a log is
/// for whoever helps.
/// </summary>
public static class Lang
{
    static string All(IEnumerable<string> things) => string.Join(", ", things);

    // ---- The window ----

    public static class Common
    {
        public const string TooNew = "A newer SourceBK has written this. Install the newest one to use it.";
        public const string Back = "‹  Back", Looking = "Looking...", Cancel = "Cancel", InstallIt = "Install it", BuildIt = "Build it", TryIt = "Try it", SeeSteps = "See the steps", Settings = "Settings",
            Uninstall = "Uninstall", Remove = "Remove", OpenFolder = "Open the folder", SaveToFile = "Save to a file", LoadFromFile = "Load from a file", Everything = "Everything";

        public static string Open(string name) => $"Open {name}";
        public static string NewSourceBK(string version) => $"SourceBK {version} is out.";
        public static string Unexpected(string why) => $"Something unexpected went wrong: {why}";
        public static string NotHere => "This program isn't in the library anymore.";

        /// <summary>Code without a release, at the start of a sentence or in one.</summary>
        public static string CodeOf(string date, bool start) => $"{(start ? "Code" : "the code")} of {date}";

        public static string Today(string time) => $"today at {time}";
        public const string Yesterday = "yesterday";
        public static string On(string date) => $"on {date}";

        public const string Working = "Working";
        public static string Percent(double percent) => $"{percent:0} percent";
        public const string LessThanMegabyte = "less than 1 MB", Nothing = "nothing";
        public static string Size(long bytes) => bytes >= 1L << 30 ? $"{(bytes / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} GB" : bytes >= 1L << 20 ? $"{bytes >> 20} MB" : bytes > 0 ? LessThanMegabyte : Nothing;
        public static string BuiltBy(string name) => $"{name}, built by SourceBK";
        public static string FileType(string name) => $"{name} file";

        /// <summary>What a program ended with. Windows' own codes are written the way they can be looked up.</summary>
        public static string Code(int code) => code is < 0 or > 0xFFFF ? $"code 0x{code:X8}" : $"code {code}";
    }

    public static class Add
    {
        public const string Title = "Add a program", Box = "Link to the source code", Question = "What do you want to build?",
            Paste = "Paste a link to its source code, or drop a zip or a project's folder here.", Folder = "Choose a folder", File = "Choose a file";

        // Before anything is typed
        public const string AllThere = "Every program with a recipe is in your library already.",
            NoList = "The list of tested recipes isn't installed, so SourceBK works out the steps for every link by itself. To get the list, run the installer again.", Pick = "Or pick one that has a recipe:";

        // What was found
        public const string Recipe = "Recipe", Version = "Version", Source = "Source", BuildsOn = "Builds on", AlsoGets = "Also gets", Needs = "Needs", License = "License",
            HasRecipe = "Comes with SourceBK", NoReleases = ". This project has no releases.",
            Offline = "This PC, in a sandbox without internet", PartlyOnline = "This PC, in a sandbox. Only the part that downloads has internet.";
        public static string NoRecipe(string? type, string? plugin) => type == null ? $"From the plugin {plugin}, not tested by SourceBK" : plugin == null ? $"None, but the project uses {type}" : $"None, but the plugin {plugin} knows how to build it: {type}";
        public static string Once(string tools) => $"{tools}. Only the first time.";
        public static string WindowsAsks(string tool, string size) => $"{tool}, {size}. Windows will ask before installing.";
        public static string Newest(string version) => $"{version}, the newest";
        public static string ThisFolder(string when) => $"This folder. Something in it last changed {when}.";
        public static string ThisFile(string date) => $"This file, from {date}";
        public static string NewestCode(string date) => $"The newest code, from {date}";
        public const string NotTried = "Not tried yet",
            NotTriedAbout = "There's no recipe for this, so SourceBK worked the steps out by itself. They can fail, and then nothing on your PC has changed. If it works, the program runs like any other, with access to your files. Only build projects you trust.";

        // How long, and how much room
        public const string Takes = "Takes", NoTime = "Nobody knows how long before the first time. Small projects take a minute, large ones an hour.";
        public static string Mine(string time) => $"About {time}, like the last time on this PC";
        public static string Tuned(int least, int most) => $"{(least >= most ? $"About {Builds.Minutes(Math.Max(1, least))}" : $"{least} to {Builds.Minutes(most)}")}, going by how fast this PC has built others";
        public static string Time(int least, int most, bool known) => most == 0 ? "A few seconds. There's nothing to compile" : $"{(least == most ? $"About {Builds.Minutes(least)}" : $"{least} to {Builds.Minutes(most)}")} on a PC with 4 processor cores{(known ? "" : ". That's how long projects of this kind took in our tests, so yours can take longer")}";
        public static string Room(string all, string? tools, string? build) => $"Needs {all} of room{(tools != null && build != null ? $": {tools} for tools that all programs share, and {build} for source and build files" : tools != null ? " for tools that all programs share" : " for source and build files")}.";
        public static string Besides(string tool, string size) => $"{tool} come on top of that, {size}.";
        public static string NoRoom(string free, string drive) => $"There's only {free} free on {drive}. Make some room first, or it can stop in the middle.";

        // What to expect
        public static string There(string name) => $"{name} is in your library already.";
        public const string Busy = "Another program is being built. This one starts right after it.",
            AfterFolder = "SourceBK builds a copy. The folder is only read, never changed. After you've changed something in it, SourceBK can build it again.",
            AfterFile = "SourceBK keeps its own copy of the file. To update, put a newer one in its place.",
            AfterLink = "You get your own copy. SourceBK looks now and then whether there's a newer file behind this link.",
            AfterCode = "It updates to newer code by itself, once a week at most.", AfterRelease = "It updates by itself.";
        /// <summary>Only of the tested recipes does SourceBK know that their source is the official one.</summary>
        public static string Copy(bool known, string then) => $"You get your own copy, built from {(known ? "the official" : "this")} source. {then}";
        public static string OfBranch(string name, string date) => $"The branch {name}, from {date}";
        public static string OfCommit(string name, string date) => $"The commit {name}, from {date}";
        public static string InBranch(string branch) => $"New code in the branch {branch} goes in by itself, once a week at most.";
        public const string Stays = "It stays on this version until you pick another one.", OrLink = "To get a branch or a commit, paste the link of its page.", TryNext = "Once it's built, open it from its page here.";
        public const string UseReleases = "Use its releases", UseCode = "Use its newest code", TheCode = "Its newest code";

        // What can't be built, or not yet
        public static string Going(string what) => $"There's no recipe for this. {what}...";
        public const string Cant = "SourceBK can't build this by itself", CantAbout = "A recipe file can tell it how. Look at its steps first, because they run on your PC.";
        public const string NoLink = "That isn't a link to a project", NoLinkAbout = "Copy the address of the page that has the source code, for example on GitHub, GitLab or Codeberg. Links to a zip or tar.gz work too.";
        public const string Unknown = "There's no recipe for this yet", LookAtIt = "Look at it", GetsFile = "It downloads the file for that.";
        public static string UnknownAbout(string? first) => $"SourceBK can look at the project and try to work out the steps by itself. {first}";
        public static string GetsGit(string size) => $"It gets Git for that first ({size}).";

        // Windows' own dialogs
        public const string PickFolder = "Pick the project's folder", PickFile = "Pick a zip, a project file or a recipe", Kinds = "Zips, project files and recipes",
            NotAFile = "This isn't a normal file or folder on this PC.", TooLarge = "This file is too large for a recipe.";
    }

    /// <summary>The six pages in the sidebar.</summary>
    public static class Pages
    {
        public const string Library = "Library", Projects = "Projects", Updates = "Updates", Building = "Building", Plugins = "Plugins";
        public static string Name(int page) => new[] { Library, Projects, Updates, Building, Plugins, Common.Settings }[page];

        /// <summary>What a screen reader adds to the name.</summary>
        public static string Status(bool here, int count) => string.Join(", ", new[] { here ? "selected" : null, count > 0 ? $"{count}" : null }.OfType<string>());
    }

    /// <summary>The first start.</summary>
    public static class Setup
    {
        public const string Newer = "Your library was used with a newer SourceBK", NewerAbout = "This one is older and could lose what it doesn't know about. So it leaves everything as it is. Your programs still open from the Start menu.",
            Newest = "Get the newest SourceBK";
        public const string Title = "Set up SourceBK", About = "Two choices, and you can leave both as they are.",
            Folder = "Where should programs and build files go?", PickFolder = "Pick a folder for everything SourceBK builds",
            First = "Start with something?", NoRecipes = "The list of tested recipes isn't installed. After this, you can add any project by its link.",
            Nothing = "Nothing is downloaded or built before you press this.", Empty = "Start with an empty library";
        public static string Room(string free, string? folder) => $"{(folder == null ? "" : $"It goes into {folder}. ")}{free} free on this drive. With a few programs and their build tools, expect 10 GB or more.";
        public static string Gets(string tools) => $"Also gets {tools}. Only the first time.";
        public static string Asks(string tool, string size) => $"Needs {tool} as well, {size}. Windows will ask before installing.";
        public static string BuildOne(string name) => $"Build {name}";
        public static string BuildSome(int count) => $"Build these {count}";

        public const string Lost = "Your library isn't there", LostAbout = "If it's on another drive, connect that first. Nothing in it was changed.", StartOver = "Start with a new library", StillGone = "It still isn't there.",
            StartOverAbout = "SourceBK goes back to its usual folder and starts empty. The old library stays where it is, but SourceBK doesn't look after it anymore.";
    }

    public static class Updates
    {
        public const string CheckNow = "Check now", NotChecked = "Not checked yet", Nothing = "There's nothing in the library yet.", AllCurrent = "Everything is up to date.", Missed = "Couldn't be checked", Staying = "Not updating", Skipped = "Skipped", Look = "Look at it";
        public static string Checking(string name) => $"Looking for a new {name}...";
        public static string Checked(int count, string when) => $"Checked {(count == 1 ? "1 program" : $"{count} programs")} {when}";
        public static string All(int count) => $"Update all {count}";
        public static string From(string name, string have) => $"{name}, from {have}";
        public static string Stays(string have) => $"Stays on {have}, because you picked it.";
        public static string StaysBehind(string have, string version) => $"Stays on {have}, because you picked it. {version} is out.";
    }

    public static class Builds
    {
        public const string None = "Nothing is being built.", NoneAbout = "New programs and updates show up here, one after the other.", Next = "Next", Waits = "Waits for its turn", TakeOut = "Take it out", Done = "Done since you opened SourceBK";
        public static string Installed(string when, string took) => $"Installed {when}. Took {took}.";
        public const string Here = "Waits for its turn. Its download is here already.";
        public const string Held = "Waits for another connection", Anyway = "Download it anyway", HeldAbout = "This connection is metered, like a phone's hotspot. Big downloads wait until you're on another one. What's on this PC already is still built.";
        public static string HeldTitle(string name) => $"{name} waits for another connection";
        public static string Takes(string time) => $"Takes about {time}";
        public static string Between(int least, int most) => $"{least} to {Minutes(most)}";
        public static string Together(string time) => $"All of them take about {time}.";
        public static string Coming(int percent) => percent is > 0 and < 100 ? $"Waits for its turn. Downloading it meanwhile, {percent / 5 * 5} percent." : "Waits for its turn. Downloading it meanwhile.";
        /// <summary>Said in steps, or it would jump about.</summary>
        public static string Left(TimeSpan time) => time.TotalMinutes >= 90 ? $"About {time.TotalHours:0.#} hours left" : time.TotalSeconds >= 90 ? $"About {Minutes((int)Math.Round(time.TotalMinutes))} left" : time.TotalSeconds >= 5 ? "Less than 2 minutes left" : "Almost done";
        public static string Hours(int hours, int minutes) => $"{hours} h {minutes} min";
        public static string Minutes(int minutes) => minutes == 1 ? "1 minute" : $"{minutes} minutes";
        public static string Seconds(int seconds) => seconds == 1 ? "1 second" : $"{seconds} seconds";
    }

    public static class Plugins
    {
        public const string On = "On", Off = "Not installed", Parts = "Parts of SourceBK", Command = "The sourcebk command", CommandAbout = "For terminals and scripts. Run the installer again to add it or take it out.",
            Title = "Plugins", About = "A plugin teaches SourceBK something new: programs, kinds of projects, tools, or what opens a file. It's made of text files, so nothing in it runs by itself.",
            Types = "Kinds of projects", Add = "Add a plugin", FromFolder = "From a folder", FromZip = "From a zip", PickFolder = "Pick the plugin's folder", PickZip = "Pick the plugin's zip", Zips = "Zip files",
            Ours = "Comes with SourceBK", Removed = "Removed", PutBack = "Put back", More = "What's in it", Use = "Use it", AddIt = "Add it", NotOurs = "Someone else has made this",
            NotOursAbout = "SourceBK's makers haven't looked at it. Nothing in it runs by itself. If you build something with it, you see the steps first, and they run locked in like any others.",
            Programs = "Programs it can build", Kinds = "Kinds of projects it knows", Tools = "Tools it brings", Opens = "Files it knows", Hosts = "Programs it has add-ons for", Made = "Work that it recognizes", Sites = "Where it gets things from", By = "Made by", Number = "Version", Nothing = "Nothing",
            GoesOn = "What you've built with it goes on working. It can't be updated while this is off.", Gone = "This plugin isn't there anymore.", Broken = "It can't be used";
        public static string TypesFor(IEnumerable<string> names) => $"For projects without a recipe: {All(names)}.";
        public static string Switch(string name) => $"Use {name}";
        public static string MoreAbout(string name) => $"What's in {name}";
        public static string Added(string name) => $"{name} is ready.";

        public const string NoFile = "There's no plugin in it. A plugin has a file called plugin.json.", TooNew = "This plugin was made for a newer SourceBK.", NoName = "The plugin's name or description can't be used.", Empty = "There's nothing in this plugin that SourceBK could use.",
            TooLarge = "This is too large for a plugin.";
        public static string BadMade(string name) => $"What it says about work that was made with {name} isn't right.";
        public static string BadEnding(string ending) => $"The plugin says it knows files that end in {ending}, and SourceBK can't use that.";
        public static string BadHost(string name) => $"What the plugin says about add-ons for {name} can't be used.";
        public static string BadTool(string name) => $"The plugin's tool {name} can't be used. A tool needs a name, and for each version a safe address and its SHA-256 fingerprint.";
        public static string BadPattern(string pattern) => $"The plugin has a search pattern that doesn't work: {pattern}";
        public static string Taken(string name) => $"There's {name} already, so the plugin can't bring it, too.";
        public static string NoShared(string name) => $"The plugin needs a part called {name}, and it isn't there.";
        public static string In(string file, string why) => $"{file}: {why}";
        public static string NeededFor(string name, string plugin) => $"{name} needs the plugin {plugin}, which is off. Switch it on under Plugins.";
        public static string Could(string name, string plugin) => $"The plugin {plugin} knows how to build {name}, but it's off. Switch it on under Plugins.";
        public static string Line(string name, string state, string about) => $"{name,-28} {state,-10} {about}";
        public const string StateOn = "on", StateOff = "off", StateGone = "removed", StateBroken = "broken";
    }

    /// <summary>What the user is making, and the programs it needs.</summary>
    public static class Projects
    {
        public const string About = "Something you're making depends on the programs you make it with. Add its folder, and SourceBK keeps those programs at the versions it needs. A newer one goes next to them.",
            Empty = "No projects yet", Add = "Add a folder", PickFolder = "Pick the folder of something you're making", Uses = "Programs it needs", UsesNone = "None yet. Add the ones you make it with.",
            AddProgram = "Add a program", AddAbout = "The version that's installed now goes on the list.", Nothing = "There's nothing in your library yet that could go on the list.", NotThese = "Another PC couldn't get these, because they come from a folder or a file on this one:",
            List = "The list is in the project's folder, in sourcebk.json. If you take the folder to another PC, SourceBK gets the same programs there.", Out = "Take it out of SourceBK", TakeOut = "Take it out", OutAbout = "The folder and its list stay as they are. Its programs get updates again.",
            Newer = "This list was made with a newer SourceBK.", BadList = "sourcebk.json in this folder isn't a list of programs.", BadName = "A name in sourcebk.json isn't one that a program can have.", Away = "This folder isn't there right now. Its programs stay as they are.",
            Ours = "That's SourceBK's own folder. Pick the one that your own files are in.", Get = "Get what's missing", GetIt = "Get it", GetTitle = "Get the programs it needs", GetAbout = "This list can come from anyone. So look at where each program is from before you build it.",
            Working = "Looking at where they come from and how they're built...", Build = "Build these", Later = "Only add them", Kept = "Stays at this version", KeptAbout = "Updates don't replace it. Newer versions go next to it.", OrNewer = "This version or any newer one", Exactly = "Only this version",
            Use = "Use the one you have", TakeOff = "Take it off the list", OpenIn = "Open the project with it", MadeWith = "Its files say", OnList = "Put it on the list", NotSaid = "Nothing was added.", ByHand = "Add it by hand", Here = "Installed", NotBuilt = "Not built yet", Missing = "Not in your library";
        public static string Mistake(long line) => $"sourcebk.json has a mistake in line {line}. SourceBK leaves it as it is.";
        public static string BadVersion(string name) => $"The version of {name} in sourcebk.json isn't one.";
        public static string BadSource(string name) => $"The address of {name} in sourcebk.json isn't a link to a project.";
        public static string NoFolder(string folder) => $"There's no folder {folder}, or it's a whole drive.";
        public static string OnlyHere(string name) => $"{name} comes from a folder or a file on this PC. Another PC couldn't get it from there, so it can't go on the list.";
        public static string NoSuch(string name, string version) => $"There's no version {version} of {name}.";
        public static string Has(string version) => $"You have {version}";
        public static string It(string version) => $"It needs {Wants(version)}";
        public static string Wants(string version) => version.EndsWith('+') ? $"{version[..^1]} or newer" : version;
        public static string Beside(string version) => $"Get {version} next to it";
        public static string Holds(IReadOnlyList<string> projects, string version) => $"{string.Join(", ", projects)} {(projects.Count == 1 ? "needs" : "need")} version {version}, so updates don't replace it.";
        public static string IsOut(string version) => $"{version} is out.";
        public static string Keep(string version) => $"Put {version} next to it";
        public static string Made(string name, string version, string file) => $"Made with {name} {version}, says {file}.";
        public static string Count(int programs) => programs == 1 ? "1 program" : $"{programs} programs";
        public static string Gets(int missing) => missing == 1 ? "1 program isn't here yet" : $"{missing} programs aren't here yet";
        public static string Needs(string name, IReadOnlyList<string> projects) => $"{string.Join(", ", projects)} {(projects.Count == 1 ? "needs" : "need")} this version of {name}. Without it, {(projects.Count == 1 ? "it" : "they")} may not open the way {(projects.Count == 1 ? "it" : "they")} did.";
        public static string NoProject(string name) => $"There's no project {name}. \"projects\" shows them.";
        public static string NotOn(string name) => $"{name} isn't on its list.";
        public static string Tied(string project, string name, string version) => $"{project} uses {name} {version} now.";
    }

    /// <summary>The user's own groups of programs.</summary>
    public static class Collections
    {
        public const string Title = "Collections", New = "New collection", Edit = "Change this collection", Name = "Name", NameHint = "For example my-game or Office", Fill = "What's in it", Mine = "I pick the programs", Fills = "It fills itself", Delete = "Delete this collection", DeleteAbout = "Its programs stay in your library.",
            Empty = "Nothing is in it yet.", EmptyRule = "No program fits right now. As soon as one does, it's in here.", Save = "Save", RuleAbout = "Programs that fit all of this are in it.", AnyKind = "Any kind", Opened = "Last opened", Whenever = "At any time", NoRule = "Pick at least one thing that its programs have in common.",
            TooMany = "There can't be more collections than these.", About = "Your own groups. They're in the sidebar, below Library.", AllPrograms = "All programs";
        public static string There(string name) => $"There's a collection called {name} already.";
        public static string None(string name) => $"There's no collection called {name}.";
        public static string Itself(string name) => $"{name} fills itself, so programs can't be put into it by hand.";
        public static string Unopened(int days) => days switch { 30 => "More than a month ago", 365 => "More than a year ago", _ when days % 30 == 0 => $"More than {days / 30} months ago", _ => $"More than {days} days ago" };
        public static string Says(Rule rule) => string.Join(", ", new[] { rule.Kind == null ? null : Shelf.Kinds(rule.Kind), rule.Category, rule.Tag, rule.Unopened is { } days ? $"last opened {Unopened(days).ToLowerInvariant()}" : null }.OfType<string>());
        public static string Saved(string name) => $"{name} is saved.";
        public static string Deleted(string name) => $"{name} is gone. Its programs are still there.";
        public static string Put(string name) => $"Put {name} into it";
    }

    public static class Programs
    {
        public const string Title = "Your programs", Open = "Open", NotBuilt = "Not built yet";
        public static string Building(string version) => $"Building {version}";
        public static string DidntBuild(string version) => $"{version} didn't build";
        public static string GoesIn(string version) => $"{version} goes in when you close it";
        public static string Stays(string version) => $"{version}, stays on this version";
        public static string Newer(string have) => $"{have}, there's newer";
        public static string IsOut(string have, string version) => $"{have}, {version} is out";
        public static string UpToDate(string have) => $"{have}, up to date";
        public static string NeedsYou(string version) => $"{version} waits for your answer";
        public static string ToTry(string have) => $"{have}, here to try";
        public static string AsZip(string have) => $"{have}, packed as a zip";
        public static string KeepsClosing(string have) => $"{have} keeps closing by itself";
        public static string Risky(string have) => $"{have}, with a known security problem";
        public static string Odd(string have) => $"{have}, its files were changed";
        public static string Gone(string have) => $"{have}, its project is gone from the internet";
        public static string Back(string have) => $"{have}, you went back to it";
        public static string Passed(string have, string version) => $"{have}, you skipped {version}";
    }

    /// <summary>The library page, where programs are sorted by what they are and how they're doing.</summary>
    public static class Shelf
    {
        public const string Else = "Everything else", Empty = "Your library is empty", EmptyAbout = "Add a program with a link to its source code. SourceBK builds it on this PC and keeps it updated.",
            Search = "Search", All = "All", Category = "Category", AnyCategory = "Any category", Tag = "Tag", AnyTag = "Any tag", Doing = "Status", AnyStatus = "Any status",
            Group = "Group by", NoGroups = "Not grouped", ByCategory = "By category", ByKind = "By kind", ByStatus = "By status", Sort = "Sort by", ByName = "Sorted by name", ByOpened = "Last opened first", BySize = "Largest first",
            BadName = "Give it a name of up to 40 letters, without commas.",
            View = "Show as", List = "List", Compact = "Compact list", Grid = "Grid", NoMatch = "No program fits that.", ShowAll = "Show all", Fix = "Fix it";
        public static string More(string name) => $"More for {name}";
        public const string ChangeIcon = "Change the icon";

        /// <summary>The categories that SourceBK comes with, in the order they're offered in.</summary>
        public static readonly IReadOnlyList<string> Categories = ["Graphics and design", "3D", "Video and animation", "Audio and music", "Game development", "Games", "Development", "Internet", "Office and writing", "Education", "Science", "Utilities", "System"];

        /// <summary>One of a kind, and several of them.</summary>
        static readonly Dictionary<string, (string One, string Many)> Known = new(StringComparer.OrdinalIgnoreCase)
        {
            ["app"] = ("App", "Apps"), ["command line"] = ("Command line tool", "Command line tools"), ["extension"] = ("Browser extension", "Extensions"), ["add-on"] = ("Add-on", "Add-ons"),
            ["opened with another program"] = ("File for another program", "Files for other programs"), ["font"] = ("Font", "Fonts"), ["web app"] = ("Web app", "Web apps"), ["files"] = ("Files only", "Files only"),
        };
        public static string Kind(string kind) => Known.TryGetValue(kind, out var name) ? name.One : kind;
        public static string Kinds(string kind) => Known.TryGetValue(kind, out var name) ? name.Many : kind;

        public static string State(Status status) => status switch
        {
            Status.NeedsYou => "Waits for your answer", Status.DidntBuild => "Didn't build", Status.Building => "Building", Status.InLine => "In line", Status.NewerOut => "Newer version out",
            Status.Ready => "Update ready", Status.NotBuilt => "Not built yet", Status.Pinned => "Stays on its version", _ => "Up to date",
        };
    }

    public static class Program
    {
        // Being built
        public static string Building(string name) => $"Building {name}";
        public static string Updating(string name) => $"Updating {name}";
        public const string Stop = "Stop", InLineAbout = "Something else is being built. This one starts after it.";
        public static string InLine(string name) => $"{name} is in line";

        // Didn't build
        public static string NeedsMore(string name) => $"{name} needs one more thing";
        public static string DidntBuild(string name) => $"{name} didn't build";
        public static string StillHave(string version) => $"You still have {version}.";
        public const string NothingInstalled = "Nothing was installed.", TryAgain = "Try again", ViewLog = "View the log", NoLog = "There's no log yet.",
            OwnSteps = "There's no recipe for this program. SourceBK worked the steps out by itself, and they can be wrong. If you know better, change them.";

        // Waits for an answer
        public static string Moved(string name) => $"{name} was changed after it came out";
        public static string OtherWay(string name) => $"{name} would be built in another way";
        public static string OtherScripts(string name) => $"{name} brings new scripts";
        public static string OtherKeeper(string name) => $"{name} is in other hands";
        public static string OtherKeeperAbout(string? was, string now) => was == now ? $"The address is the same and so is the name {now}, but it's another project than the one you added. That happens when a project is deleted and someone puts another one in its place."
            : $"{was} kept this project when you added it. Now it's {now}. That's fine if it was handed over. But taking over a project that people already have is also how attacks start. Look at its page before you go on.";
        public const string SeeProject = "Open its page";
        public const string MovedAbout = "There's something else behind this version now than when SourceBK first saw it. That can be a quick correction by its makers. It can also mean that someone took over the project. Look at what's new there before you go on.",
            OtherWayAbout = "It would run something you haven't seen yet, or download from another place. SourceBK hasn't run any of it.",
            ScriptsAbout = "If you allow them, they run locked in like the rest, but with internet. Attacks like to hide in scripts like these, so only allow parts you know.",
            SeeDifferent = "See what's different", BuildAnyway = "Build it anyway", Allow = "Allow them and try again";
        public static string Scripts(string parts) => $"These parts of it bring scripts of their own, and SourceBK didn't run them: {parts}. If it needs them, that's why it didn't build.";
        public static string NewScripts(string parts) => $"You allowed the scripts of its parts, but this version has others: {parts}.";

        public static string ClosesAtOnce(string name) => $"{name} closes right after it starts";
        public static string ClosesAtOnceAbout(string code, bool have) => $"SourceBK built it and started it once in the sandbox. It ended by itself with {code}{(have ? ", and the version you have doesn't do that" : "")}. So it wasn't installed. If you think that it's fine, you can use it anyway.";
        public const string UseAnyway = "Use it anyway";

        // Keeps closing, once it's there
        public static string KeepsClosing(string name, int times) => $"{name} has closed by itself {(times == 2 ? "twice" : $"{times} times")}";
        public static string KeepsClosingAbout(string before) => $"That didn't happen as often with {before}, which is still here. If you go back, this version isn't offered again, but the next one is.";
        public static string BackTo(string version) => $"Go back to {version}";
        public const string KeepUsing = "Keep this one";
        public static string WentBack(string name) => $"{name} is here again";
        public static string Skipped(string version) => $"You went back from {version}, so that isn't offered again. The next version will be.";
        public const string Skip = "Skip this one", Unskip = "Don't skip it";
        public static string Passed(string name, string version) => $"{name}, without {version}";
        public static string PassedAbout(string version) => $"You skipped {version}. The next version will be offered again.";

        // The project is gone
        public const string ProjectGone = "Its project is gone from the internet";
        public static string ProjectGoneAbout(string host, string? name, bool kept) => $"{host} says there's nothing at its address anymore. It was deleted, moved or made private.{(name == null ? "" : $" {name} stays and goes on working, but there won't be any updates, not even for security holes.")}{(kept ? " Its source is kept on this PC, so you can still build it." : "")}";

        // Waiting for the program to close
        public static string NewerReady(string name) => $"The newer {name} is ready";
        public static string Ready(string name) => $"{name} is ready";
        public static string OnceClosed(string name) => $"It goes in as soon as you close {name}.";

        // Not built yet
        public static string NotBuilt(string name) => $"{name} isn't built yet";
        public static string SourceFrom(string date) => $"The source is from {date}.";
        public static string NewestIs(string version) => $"The newest version is {version}.";
        public const string LookingForVersions = "Looking for versions...";

        // There
        public static string Stays(string name, string version) => $"{name} stays on {version}";
        public static string UpToDate(string name) => $"{name} is up to date";
        public static string IsOut(string name) => $"{name} is out";
        public static string FolderChanged(string name) => $"{name}'s folder has changed";
        public static string NewerFile(string name) => $"There's a newer file for {name}";
        public static string NewerCode(string name) => $"There's newer code for {name}";
        public const string LookingForNew = "Looking for a new version...", Picked = "You picked this version. Go to Versions to follow the newest again.";
        public static string YouHave(string version, string more) => $"You have {version}. {more}";
        public static string Built(string? looked, string when, string? code) => $"{(looked == null ? "" : $"Checked {looked}. ")}Built {when}{(code == null ? "" : $", from {code}")}.";
        public const string UpdateNow = "Update now", LookForChanges = "Look for changes", CheckForUpdates = "Check for updates", Versions = "Versions",
            BusyElsewhere = "SourceBK is busy in the background. This page shows the result once it's done.";

        // When an update goes in
        public const string UpToYou = "Updating is up to you.", CodeWeekly = "Newer code goes in by itself, once a week at most.", NextCheck = "It goes in at the next check.", FailedBefore = "It didn't build the last time, so SourceBK doesn't try it again by itself.";
        public static string GoesInAfter(double days) => $"It goes in by itself in {(days < 1 ? "less than a day" : Math.Ceiling(days) == 1 ? "a day" : $"{Math.Ceiling(days):0} days")}, unless there's a problem with it.";

        // Below
        public const string Auto = "Update automatically", OnlyByHand = "Only when you say so.", WhatsNew = "What's new";
        public static string Every(int hours) => hours switch { 1 => "every hour", 24 => "once a day", 168 => "once a week", _ => $"every {hours} hours" };
        public static string AutoOn(int hours) => $"Checks {Every(hours)}. Nothing runs in between.";
        public static string AutoOff(int hours) => $"Checks {Every(hours)} and tells you.";
    }

    /// <summary>The tabs of a program's page.</summary>
    public static class Tabs
    {
        static readonly string[] Names = ["Overview", "Versions", "Build", "Customize", "Launch", "Files", "Log"];
        public static string Name(int tab) => Names[tab];

        // Overview
        public static string Sub(string version, string system, string when, bool here) => $"{version} · {system} · {(here ? "built here" : "from its makers,")} {when}";
        public static string System(string system) => system switch
        {
            "windows-x64" => "Windows 64-bit", "windows-arm64" => "Windows on ARM", "linux-x64" => "Linux 64-bit", "linux-arm64" => "Linux on ARM", "macos-arm64" => "macOS", "macos-x64" => "macOS on Intel", _ => system,
        };
        public const string Updates = "Updates", Before = "The one before", Space = "Space", Source = "Source", License = "License", NoLicense = "The project doesn't say", GoBack = "Go back",
            RightAway = "Right away", AfterDay = "After 1 day", AfterThree = "After 3 days", AfterWeek = "After a week", ByHand = "Only when you say so", WhenChanged = "When something in it has changed", KeptHere = "A copy is kept on this PC.";
        public static string LikeOthers(string how) => $"{how}, like the others";
        public static string AfterDays(int days) => days switch { 0 => RightAway, 1 => AfterDay, 3 => AfterThree, 7 => AfterWeek, _ => $"After {days} days" };
        public static string Sizes(string all, string program, string build) => $"{all}. The program with the version before takes {program}, its source and build files {build}.";
        public const string How = "How this version was built", LockedIn = "Locked in", Offline = "Internet off", PartlyOnline = "Internet off, apart from downloads", Scanned = "Defender scan", NotScanned = "Not scanned", Tried = "Tried out", Started = "Started once", NotStarted = "Didn't stay open in the sandbox";
        public static string With(string tools, string took, string? commit) => $"With {tools}, in {took}.{(commit == null ? "" : $" Commit {commit}.")}";
        public const string Betas = "Update to betas, too", BetasAbout = "Early versions, which may still have problems.";

        // Launch
        public const string Options = "Start options", OptionsAbout = "What the program is started with, such as --fullscreen. Its own help says what it knows.", StartIn = "Start in", ChooseFolder = "Choose a folder", Documents = "Use your documents",
            Shortcuts = "Shortcuts", Menu = "Start menu", MenuAbout = "A shortcut in the folder SourceBK there.", NoShortcuts = "It has no shortcuts and opens no files by itself, because of how it's installed. You can change that under Files.", Desktop = "Desktop", DesktopAbout = "A shortcut on your desktop.",
            Types = "File types", TypesNone = "This program doesn't say which files it opens.", Opens = "Opens with this program.", OpensOther = "Another program opens these. To change that, right-click such a file and pick \"Open with\".", OpensNot = "SourceBK leaves these alone.";

        // Files
        public const string Folder = "Its folder", Clear = "Source and build files", ClearAbout = "Without them, the next update takes longer.", Check = "Check its files", CheckAbout = "Compares every file with what was built.", CheckNow = "Check", Checking = "Checking...";
        public static string Whole(int count, int own) => $"{(count == 1 ? "Its one file is as it was built." : $"All {count:N0} files are as they were built.")}{(own == 0 ? "" : own == 1 ? " One more is yours or the program's own." : $" {own:N0} more are yours or the program's own.")}";
        public static string Damaged(int changed, int missing, string names) => $"{(changed == 0 ? "" : changed == 1 ? "1 file was changed" : $"{changed:N0} files were changed")}{(changed > 0 && missing > 0 ? ", " : "")}{(missing == 0 ? "" : missing == 1 ? "1 file is missing" : $"{missing:N0} files are missing")}: {names}";
        public const string Repair = "Building it again puts them back.";

        // Log
        public const string Last = "The last build", Second = "The one before", Third = "Before that", WholeFile = "Open the whole file", Empty = "Nothing has been built yet.";
        public static string Cut(int lines) => $"The last {lines} lines";
    }

    /// <summary>A program's settings, saved before updates.</summary>
    public static class Backups
    {
        public const string Name = "Settings backup", See = "See backups", None = "Its settings are saved before each update.";
        public static string Last(string when) => $"Saved before each update. The last one is from {when}.";
        public static string Title(string name) => $"{name}'s settings";
        public const string About = "Before each update, SourceBK saves the program's settings, so a bad version can't ruin them. The last five are kept.";
        public const string Do = "Save them before each update", Where = "Where they are", ChooseFolder = "Choose a folder", Find = "Find it for me", Pick = "Pick the folder with its settings",
            NotFound = "SourceBK found no folder with this program's name. It may not have been opened yet, or it keeps its settings somewhere else. Then choose the folder.",
            Next = "Files that you or the program put into its own folder are saved, too.", Off = "Not saved before updates.",
            Now = "Save them now", Saved = "Saved", Nothing = "Nothing has been saved yet.", Same = "They're the same as the last time, so there was nothing to save.", Empty = "There are no settings to save yet.", Done = "The settings are saved.", Restore = "Restore";
        public static string From(string version) => version.Length == 0 ? "From before SourceBK built it" : $"As {version} left them";
        public static string Why(string why) => why switch { "back" => "before going back a version", "hand" => "by hand", "undo" => "before other ones were restored", "pc" => "on another PC", _ => "before an update" };
        public static string Holds(string why, int files, string size, int left) => $"Saved {why}. {(files == 1 ? "1 file" : $"{files:N0} files")}, {size}.{(left == 0 ? "" : left == 1 ? " One file was too large or in use and isn't in it." : $" {left:N0} files were too large or in use and aren't in it.")}";
        public static string Restored(int files, string when) => $"{(files == 1 ? "1 file is" : $"{files:N0} files are")} back as {(files == 1 ? "it was" : "they were")} {when}. How it was just now is saved, too, in case you want that back.";
        public static string CloseFirst(string name) => $"Close {name} first. It would write its settings over the restored ones.";
        public const string Gone = "That backup isn't there anymore.", Damaged = "This backup is damaged, so nothing more was taken from it.", NotThis = "That folder is for more than one program's settings. Pick the program's own one.", TooMuch = "There are more than 20,000 files in that folder. Those aren't only settings.";
        public static string Couldnt(string why) => $"The settings couldn't be put back: {why}";
        public static string CouldntSave(string why) => $"The settings couldn't be saved: {why}";
        // After going back a version
        public static string StillNew(string older, string newer) => $"You went back to {older}, but its settings are still as {newer} left them. Older versions can't always read those.";
        public static string Older(string when) => $"SourceBK saved the ones from before, {when}.";
        public const string Bring = "Restore the old ones", Leave = "Keep these";
    }

    public static class Steps
    {
        public static string Title(string name) => $"How {name} is built";
        public const string MayFail = "If this one fails, the build goes on.", Otherwise = "Only if the one before it failed.";
        public const string Source = "Source", Published = "Only used if it has the fingerprint its makers publish", AnyVersion = "Any version";
        public static string Known(int count) => $"Only used if its fingerprint is one of {count} known ones";
        public static string Version(string wanted) => $"Version {wanted.Replace("+", " or newer")}";
        public static string WorkedOut(string type) => $"This project uses {type}. SourceBK worked these steps out from its files, and does so again for each new version.";
        public const string CorrectThem = "If they're wrong, you can change them.";
        public const string Trust = "Do you trust this recipe?",
            TrustAbout = "It didn't come with SourceBK. While building it's locked in, but the finished program runs like any other, with access to your files. Check that the source is the project you mean.";
        public static string Add(string name) => $"Add {name}";
        public const string Uses = "What it uses", Downloads = "What it downloads", Runs = "What it runs", Online = "Downloads parts. With internet.", OnlineToo = "With internet, but only to sites that are known for packages, and those you allow.", TriesOut = "Tries the finished program out";
        public const string PartsLater = "If its parts bring scripts of their own, those don't run unless you allow them. Which ones they are only shows after the first download.", PartsScripts = "Scripts that its parts bring along. They don't run unless you allow them.", PartsAllowed = "Scripts that its parts bring along. You allowed them. With internet.";
        public const string Different = "What's different", New = "New", Gone = "Not anymore", NotNow = "Not now", DifferentAbout = "Look at what's new. If it runs or downloads something you wouldn't expect from this project, leave it.",
            DifferentElsewhere = "The commands are the same, but SourceBK sets something else for them. All the steps are below.";
        public const string Reach = "What these steps can reach", ReachCopy = "Only a copy of this folder. Not the folder itself, your other files, your passwords or other programs.",
            ReachOwn = "Only this program's own build folder. Not your files, your passwords or other programs.", PartlyOnline = "No internet, apart from the steps where it says so.", Offline = "No internet.";
        public const string Save = "Save as a recipe file", SaveTitle = "Save the recipe", Recipes = "Recipes";
    }

    public static class Fixing
    {
        // What the user typed
        public static string NoTool(string name, IEnumerable<string> known) => $"SourceBK has no tool called {name}. It knows {All(known)}.";
        public static string NoVersion(string name, string wanted, IEnumerable<string> there) => $"There's no {name} {wanted}. There's {All(there)}. \"3.20+\" means that or newer, and \"any\" the newest.";
        public static string BadVariable(string line) => $"\"{line}\" isn't a variable. Write it like NAME=value.";
        public static string NoBlank(string name, IEnumerable<string> known) => $"SourceBK doesn't know what {{{name}}} stands for. These always work: {string.Join(", ", known.Select(k => $"{{{k}}}"))}.";
        public static string EmptyStep(string line) => $"\"{line}\" has no command.";
        public const string NoSteps = "There has to be at least one command that builds it.";

        // What could help
        public const string Away = "This step wanted to download something, but steps that build have no internet. You can give this one some. It still only gets to sites that are known for packages, and SourceBK asks about any other.";
        public static string NeedsTool(string name, string tool) => $"It needs {(name.Equals(tool, StringComparison.OrdinalIgnoreCase) ? tool : $"{name}, which comes with {tool}")}. SourceBK can get that and build again.";
        public const string NoLinks = "It wanted to link folders to each other, as projects in several pieces do. On some drives, Windows doesn't let anything that's locked in do that. It works on the drive that Windows is on, so having the library there helps.";
        public static string NeedsOther(string name) => $"It needs {name}, and SourceBK has no tool with that. The project's page may say where it comes from.";

        // The report
        public static string ReportTitle(string version) => $"Report from SourceBK {version}";
        public static string ReportProgram(string name, string? link) => $"Program: {name}, {link ?? "from a folder or file on this PC"}";
        public static string ReportSystem(string system, string kind) => $"PC: {system}, {kind}";
        public static string ReportWay(string? type, bool own, string tools) => $"Built {(own ? "with the user's own steps" : type != null ? $"as {type}" : "with a recipe")}{(tools.Length > 0 ? $", with {tools}" : "")}";
        public static string Left(int lines) => $"... {lines} lines left out ...";

        // The page
        public static string StoppedAt(int step, int of, string command) => $"Stopped at step {step} of {of}: {command}";
        public static string StoppedGetting(int step, int of, string command) => $"Stopped while downloading its parts, at step {step} of {of}: {command}";
        public const string StoppedBefore = "Stopped before the first step", StoppedCollecting = "Every step worked, but what came out isn't a program that SourceBK can use", StoppedTrying = "It was built, but it doesn't start";
        public const string Said = "What it said", Nothing = "It didn't say anything.", Steps = "Steps", GetSource = "Get the source", CollectFiles = "Collect the program's files", TryIt = "Try it out", Done = "Done", Here = "Stopped here", NotYet = "Not reached";
        public const string Edit = "Edit steps", Copy = "Copy report", Copied = "Copied. Your name, folders and PC aren't in it.", FullLog = "Full log", Online = "Give it internet";
        public static string AddTool(string name) => $"Add {name}";

        // The editor
        public static string Title(string name) => $"Steps for {name}";
        public const string About = "One thing on each line. They run in this order, locked in like every build, and stay for new versions until you go back to SourceBK's own.";
        public const string Tools = "Tools", ToolsAbout = "What SourceBK gets before it builds, with a version if it matters: \"node 24\", \"cmake 3.20+\" or \"ninja any\".";
        public const string Gets = "Commands that download", GetsAbout = "They run first and have internet, but only to the sites that are known for packages, and to those you allow.";
        public const string Builds = "Commands that build", BuildsAbout = "They have no internet, unless there's \"online: \" in front. \"try: \" means that it may fail, \"or: \" that it only runs if the one before it did, and \"in folder: \" runs it in that folder of the project.";
        public const string Variables = "Variables", VariablesAbout = "For every command. Write them like NAME=value.";
        public const string Program = "The program to open", ProgramAbout = "Its file in what was built, such as bin/box.exe. Leave it empty, and SourceBK looks for it.";
        public const string Words = "{source} is the project's folder, {build} is for build files, and what's in {out} at the end is the program. {version} and {jobs} work, too.";
        public const string SaveBuild = "Save and build", Save = "Save", Reset = "Back to SourceBK's steps", ResetRecipe = "Back to the recipe's steps", Yours = "These are your own steps. They stay for new versions.", Own = "Write the steps yourself",
            OwnAbout = "If you know how this project is built, you can type in the commands.", AddOne = "Add a tool", Saved = "Saved.", WentBack = "It's built the way it was before.";
    }

    public static class Picking
    {
        public static string Title(string? name) => $"Versions of {name}";
        public const string Installed = "Installed", Before = "The one before. Still here, so it goes back in seconds.", Waiting = "Built. Goes in when you close the program.", Beta = "Beta", Newest = "The newest", OnThisPc = "What's on this PC", InstalledKept = "Installed. Its source is here.",
            GoBack = "Go back", Build = "Build", Follow = "Follow the newest";
        public static string Commit(string about, string id) => $"{(about.Length > 0 ? about.TrimEnd('.') + ". " : "")}Commit {id}.";
        public static string Stays(string name, string version) => $"{name} stays on {version}, because you picked it.";
        public const string Betas = "Show betas", BetasAbout = "Early versions, which may still have problems.", Code = "Newest code instead of releases", CodeAbout = "What the makers are working on right now. It can be broken.";
        public const string OneFolder = "SourceBK builds the folder as it is right now.", OneFile = "There's one version, the file as it is right now.", NoReleases = "This project has no releases, so SourceBK follows its newest code.";
        public static string ShowAll(int count) => $"Show all {count}";

        // Another branch or one commit
        public const string Other = "A branch or commit", OtherAbout = "Type a branch's name or a commit, or paste the link of its page.", Box = "Branch, commit or link", Branches = "Its branches", MainOne = "Usually the main one",
            FollowBranch = "Follow this branch", BuildCommit = "Build this commit", BuildRelease = "Build this version", Use = "Look at it", BackToReleases = "Back to releases", BackToMain = "Back to the main branch";
        public static string OtherTitle(string? name) => $"A branch or commit of {name}";
        public static string TheBranch(string name) => $"The branch {name}";
        public static string TheCommit(string name) => $"The commit {name}";
        public static string TheRelease(string name) => $"Version {name}";
        /// <summary>The same in the middle of a sentence. Without a kind, it's the newest code.</summary>
        public static string Within(Picked? kind, string name) => kind switch { Picked.Branch => $"the branch {name}", Picked.Commit => $"the commit {name}", Picked.Release => $"version {name}", _ => "the newest code" };
        public static string CodeFrom(string date) => $"Its code is from {date}.";
        public static string Followed(string name, string branch) => $"{name} follows the branch {branch}.";
        public const string BranchAbout = "New code in it goes in by itself, once a week at most. A branch can be unfinished or broken.", CommitAbout = "It stays on this commit until you pick something else.",
            Unfit = "The recipe was made for this program's releases, so it may not fit this code. If it doesn't build, you keep what you have.";
        public const string Strange = "This commit isn't in the project's main branch. It can be from another branch of it, or from a stranger's copy: GitHub shows those under the project's own address, too. Look at its page before you go on.",
            Unknown = "SourceBK couldn't find out whether this commit is in the project's own history. Look at its page before you go on.";

        // What can't be picked
        public const string Nothing = "Type the name of a version, a branch or a commit.", IsRequest = "That's a pull request, a change that isn't in the project yet. It goes on top of the version you have, with \"Add a fix\".",
            WholeProject = "That's a link to the project itself. Paste the link of a branch, a commit or a release.", OtherProject = "That's a link to another project.", NoVersions = "A zip or a folder has only one version, the way it is right now.",
            WholeId = "SourceBK can only look up short commit ids on GitHub, GitLab and Codeberg. Paste the whole id, 40 letters and digits.";
        public static string NotThere(string name) => $"SourceBK couldn't find a version, branch or commit called {name} in this project.";
        public static string NoCommit(string name) => $"The project's server didn't give out a commit {name}.";
    }

    public static class Preferences
    {
        public const string Updates = "Updates", AutoAbout = "For every program that doesn't say otherwise.",
            Look = "Look for new versions", LookAbout = "Windows starts the check. Nothing runs in between.", EveryHour = "Every hour", EverySixHours = "Every 6 hours", Daily = "Once a day", Weekly = "Once a week",
            Wait = "Wait before installing", WaitAbout = "Time for others to notice a broken or tampered version. Updating by hand never waits.", NoWait = "Don't wait", OneDay = "1 day", ThreeDays = "3 days", OneWeek = "A week",
            Offer = "Offer the version before if a new one keeps closing", OfferAbout = "Windows writes down when a program crashes, and SourceBK looks there. Some programs catch their own crashes, and those can't always be noticed.",
            Notify = "Notifications", NotifyAbout = "When something was installed, or couldn't be.", FullScreen = "Not during full screen", FullScreenAbout = "Waits while a film, a game, a presentation or anything else fills the screen.";

        public const string When = "Build updates", AnyTime = "Any time", AtNight = "Only at night", WhileAway = "Only while you're away", Night = "What counts as the night", NightAbout = "Your PC has to be on then.", NightFrom = "From", NightTo = "Until",
            Hotspot = "No big downloads on a hotspot", HotspotAbout = "Waits while this PC is online over a phone or another connection that Windows calls metered. That goes for building by hand, too, but there you can say that you want it anyway. Looking for new versions goes on, that's tiny.";
        public static string WhenAbout(string when) => when == Moment.Idle ? "Once nobody has touched the mouse or the keyboard for a few minutes. A build that has begun goes on when you're back, without getting in your way. Updating by hand never waits." : "For updates in the background. Updating by hand never waits.";

        public const string Appearance = "Look", ShowLibrary = "Library with a sidebar", ShowLibraryAbout = "All programs on one page, with search, updates and builds. Without it, SourceBK shows only what's needed for one program.", Theme = "Theme", Contrast = "Windows' high contrast mode is on, so its colors come first.", LikeWindows = "Like Windows", Light = "Light", Dark = "Dark", OwnTheme = "Your own theme", OwnThemeAbout = "Colors, corners, spacing, text size and font.", Customize = "Customize";

        public const string Building = "Building", Processor = "Processor", ProcessorAbout = "For updates in the background. Building by hand uses all of it.", UseLight = "Light", UseBalanced = "Balanced", UseFull = "Full",
            KeepFiles = "Keep build files", KeepFilesAbout = "Updates are quicker, because only what changed is compiled again. Takes more space.", Desktop = "Shortcuts on the desktop", DesktopAbout = "The Start menu gets one either way, unless you turn that off for a program.";

        public const string Space = "Space", Measuring = "Measuring...", ClearFiles = "Clear build files", Tools = "Build tools";
        public const string Place = "Library folder", ChangePlace = "Choose another", PlaceAbout = "It can be changed as long as the library is empty.";
        public const string Allowed = "Builds may run while it's plugged in, and could read and change what's there.", NotAnymore = "Not anymore";

        public const string Safety = "Safety", WhileBuilding = "While building", WhileBuildingAbout = "Each program is locked into its own folder, without internet. It can't reach your files, your passwords or other programs. While a drive is plugged in that Windows can't lock, such as most USB sticks, nothing is built.",
            Downloads = "What it downloads", DownloadsAbout = "Tools and extra files are only used if their fingerprint is the expected one. Tools are checked again before every build. A build only gets to sites that are known for packages, and only while it downloads them. Scripts that a project's parts bring along don't run unless you allow them.",
            Changes = "What changed", ChangesAbout = "If a new version would be built in another way, or a version was changed after it came out, SourceBK asks you first.",
            BeforeInstall = "Before it installs", BeforeInstallAbout = "Windows Defender scans the new version, and SourceBK starts it once in the sandbox. If it closes at once and the one you have doesn't, it isn't installed. The version before stays, so you can go back.",
            NotProtected = "What isn't protected", NotProtectedAbout = "Once installed, a program runs like any other, with access to your files, unless you lock it in under Launch. If a project itself turns bad, no sandbox changes that. Of a download of its makers, only they know what's in it. A scan and a short start don't prove that it's safe. Only build projects you trust.";

        public const string About = "About", SelfOn = "Keeps itself current. Updates have to be signed.", SelfOff = "This copy doesn't update itself yet.";

        // One program
        public const string More = "More", MoreAbout = "Its icon, how it starts, its files and its log.", NextBuild = "Takes effect with the next build.", Betas = "Betas", BetasAbout = "Also follow early versions, which may still have problems.", How = "How it's built", HowAbout = "Everything that gets downloaded and run.",
            Again = "Build again", AgainAbout = "For example after changing something above.", AgainPlain = "Compiles this version once more.", BuildAgain = "Build it again", UninstallAbout = "Asks first what to delete and what to keep.",
            StillBuilding = "Something is being built. Try again when it's done.";
        public static string Uninstall(string name) => $"Uninstall {name}";
        public static string Removed(string name, string? left) => $"{name} was removed.{(left == null ? "" : $" What you or the program saved in its folder is still in {left}")}";
    }

    // ---- What SourceBK did ----

    public static class History
    {
        public const string Title = "History", About = "What SourceBK changed on your PC, and when. Only you can see this.", Open = "Open", None = "Nothing has happened yet.", Undo = "Undo", UndoAll = "Undo all of it", GoBack = "Go back", AddAgain = "Add it again", PutBack = "Put them back",
            Clear = "Clear the history", Cleared = "The history is empty now.", ByItself = "By itself, in the background", Different = "That's not as it was anymore, so there's nothing to undo.", Today = "Today", Yesterday = "Yesterday", All = "Everything", More = "Show earlier ones",
            OnlyFrom = "It begins with version 0.19.0 of SourceBK. What was there before isn't in it.", Never = "Only when I look";
        public static string For(string name) => $"What happened with {name}";
        public static string ShowAll(int count) => $"Show all {count} changes";
        public static string Undone(int count) => count == 1 ? "That's undone." : $"Those {count} changes are undone.";

        /// <summary>What was done, as a heading.</summary>
        public static string What(Happened done)
        {
            static string Named(string name, string? version) => version == null ? name : Versions.Named(name, version);
            return done.What switch
            {
                Did.Installed => $"Installed {Named(done.Name, done.To)}",
                Did.Updated => $"Updated {done.Name} from {Versions.Pretty(done.From ?? "")} to {Versions.Pretty(done.To ?? "")}",
                Did.Back => $"Went back from {Named(done.Name, done.From)} to {Versions.Pretty(done.To ?? "")}",
                Did.Again => $"Built {Named(done.Name, done.To)} again",
                Did.Removed => $"Uninstalled {Named(done.Name, done.From)}",
                Did.Settings => $"Put back saved settings of {done.Name}",
                Did.Checks => done.Put.Count > 0 ? "Windows starts SourceBK's check for updates now" : "Windows doesn't start SourceBK's check for updates anymore",
                Did.Merged => $"{Named(done.Name, done.To)} has {done.Fix} in it by itself now",
                Did.Self => $"Updated SourceBK from {done.From} to {done.To}",
                _ => $"Changed {done.Name}",
            };
        }

        /// <summary>One thing that's there since then, or isn't anymore.</summary>
        public static string Line(Trace trace, bool put) => trace.What switch
        {
            Trace.Menu => put ? "A shortcut in the Start menu" : "Removed the shortcut from the Start menu",
            Trace.Desktop => put ? "A shortcut on the desktop" : "Removed the shortcut from the desktop",
            Trace.Opens => put ? $"Opens {trace.Where} files" : $"Doesn't open {trace.Where} files anymore",
            Trace.Offers => put ? $"Windows offers it for {trace.Where} files" : $"Windows doesn't offer it for {trace.Where} files anymore",
            Trace.Command => put ? $"The command {trace.Where}, in every terminal" : $"Removed the command {trace.Where}",
            Trace.Path => put ? $"Terminals look for commands in {trace.Where}" : $"Terminals don't look in {trace.Where} anymore",
            Trace.Font => put ? $"The font {trace.Where}, for all your programs" : $"Removed the font {trace.Where}",
            Trace.AddOn => put ? $"Put into {trace.Where}" : $"Taken out of {trace.Where}",
            Trace.Folder => put ? $"It may use {trace.Where}" : $"It may not use {trace.Where} anymore",
            Trace.Settings => $"Moved its settings to the Recycle Bin: {trace.Where}",
            Trace.Task => put ? $"The task \"{trace.Where}\" in Windows' Task Scheduler" : $"Removed the task \"{trace.Where}\" from Windows' Task Scheduler",
            _ => trace.Where,
        };
    }

    public static class Themes
    {
        public const string Title = "Your own theme", Unnamed = "My theme", Name = "Name", NameFirst = "Give your theme a name first.", Start = "Start from", StartAbout = "Replaces the colors below.",
            Background = "Background", Panels = "Panels", Text = "Text", Quiet = "Quiet text", Main = "Main color", Lines = "Lines", Good = "Good", Problem = "Problem",
            Colors = "Colors", Accent = "Use Windows' accent as the main color", Shape = "Shape and text", Corners = "Corners", TextSize = "Text size", Spacing = "Spacing", Compact = "Compact", Normal = "Normal", Roomy = "Roomy",
            Progress = "Progress bar", Pixels = "Pixels", Smooth = "Smooth", Font = "Font", FontAbout = "Any font that's installed on this PC.", WindowsOwn = "Windows' own",
            Preview = "How it looks", MainButton = "Main button", OtherButton = "Other button", Save = "Save and use", SaveTitle = "Save theme", PickTitle = "Pick a theme", Files = "Themes",
            Code = "Code", CodeName = "Color code", Hue = "Hue", Strength = "Strength", Brightness = "Brightness";
        public static string Moved(IEnumerable<string> colors, bool lighter) => $"{string.Join(" and ", colors)} would be hard to read on this background, so it's shown a little {(lighter ? "lighter" : "darker")}.";
        public static string NoColor(string text) => $"\"{text}\" isn't a color.";
    }

    // ---- Space on this PC ----

    public static class Storage
    {
        public const string Title = "Storage and tools", Programs = "Programs", Source = "Source", Builds = "Build files", Tools = "Shared tools", Free = "Free up", Clean = "Clean up", Measuring = "Measuring what everything takes up...",
            LimitName = "Space limit", LimitAbout = "When it's reached, SourceBK clears the build files that have gone unused the longest. Never programs, their source or anything of yours.", NoLimit = "No limit",
            ToolsAbout = "Shared by all programs, and downloaded again when a build needs them.", Unused = "Not used by anything", RemoveUnused = "Remove unused tools", Remove = "Remove", Windows = "Remove in Windows",
            Installed = "Installed in Windows, not by SourceBK alone", Removed = "From programs you removed", RemovedAbout = "What you wanted to keep, and files you saved in their folders.", Recycle = "Move to the Recycle Bin",
            NoTools = "There are none yet.", ClearAll = "Clear all build files", Look = "See what takes up space", Open = "Open";
        public static string Used(string all, int limit) => limit > 0 ? $"{all} used of the {limit} GB you allowed" : $"{all} used";
        public static string Left(string free, string drive) => $"{free} free on {drive}";
        public static string Limit(int gigabytes) => $"{gigabytes} GB";
        public static string FreeUp(string much) => $"Free up {much}";
        public static string Idle(int programs, int tools) =>
            $"{(programs == 0 ? "" : $"Build files of {(programs == 1 ? "a program" : $"{programs} programs")} you haven't updated in 2 months{(tools == 0 ? "" : ", and ")}")}{(tools == 0 ? "" : $"{(tools == 1 ? "a tool" : $"{tools} tools")} that nothing uses")}.{(programs == 0 ? "" : $" {(programs == 1 ? "Its" : "Their")} next update takes longer.")}";
        public static string UsedBy(List<string> names) => names.Count > 3 ? $"Used by {names.Count} programs" : $"Used by {string.Join(", ", names)}";
        public static string Share(string program, string? source, string? build) =>
            $"{program}{(source == null && build == null ? "" : ", plus ")}{(source == null ? "" : $"{source} of source")}{(source != null && build != null ? " and " : "")}{(build == null ? "" : $"{build} of build files")}";
        public static string Low(string free, string drive) => $"Only {free} left on {drive}";
        public static string LowAbout(string builds) => $"Builds can fail without room. SourceBK's build files take up {builds}, and they can be made again.";
        public static string Over(string over) => $"Without any build files, it's still {over} more than you allowed. SourceBK doesn't remove anything else by itself.";
        public static string Cleared(string name, long bytes) => $"Cleared {Common.Size(bytes)} of {name}'s build files, to stay within the space limit";
        public static string StillOver(long bytes) => $"Everything takes up {Common.Size(bytes)} more than the space limit, also without build files";
        public static string NotRecycled(string what) => $"Windows couldn't move all of this to the Recycle Bin. Nothing else was removed: {what}";
    }

    public static class Parting
    {
        public const string About = "What's ticked is deleted.", Program = "The program and the version before", Shortcuts = "Its shortcuts and file types", Builds = "Source and build files",
            Choices = "Your choices and your icon", OnlyChoices = "Your choices", ChoicesAbout = "Kept, they're back if you add it again.", Saved = "Saved copies of its settings", Bin = "Goes to the Recycle Bin.", Cancel = "Cancel", Always = "Always";
        public static string Title(string name) => $"Uninstall {name}?";
        public const string KeptChoices = " What you picked for it is kept, in case you add it again.";
        public static string Settings(string name) => $"{name}'s own settings";
        public static string Own(int files) => files == 1 ? "1 file you saved in its folder" : $"{files} files you saved in its folder";
        public static string Copies(int count) => count == 1 ? "1 copy" : $"{count} copies";
        public const string Before = "From before", Back = "Your choices from when you had it are back.", BackIcon = "Your choices and your icon from when you had it are back.";
    }

    // ---- Notifications ----

    public static class News
    {
        public static string Installed(string name) => $"{name} is installed";
        public static string Ready(string name) => $"{name} is ready";
        public static string DidntBuild(string name) => $"{name} didn't build";
        public static string IsOut(string name) => $"{name} is out";
        public static string CouldntUpdate(string name) => $"{name} couldn't be updated";
        public static string Several(int count) => $"{count} programs have news";
        public static string NeedsYou(string name) => $"{name} waits for your answer";
        public const string OtherKeeper = "Someone else keeps this project now. Open SourceBK to decide.", Moved = "This version was changed after it came out. Open SourceBK to decide.", OtherSteps = "It would be built in another way than before. Open SourceBK to see what's different.";
        public static string KeepsClosing(string name) => $"{name} keeps closing by itself";
        public static string ProjectGone(string name) => $"{name}'s project is gone from the internet";
        public const string OpenToGoBack = "The version before is still here. Open SourceBK to go back.", WontStay = "It closes right after it starts, so it wasn't installed. Open SourceBK to decide.",
            ProjectGoneAbout = "What you have stays and goes on working. There won't be any updates.";
        public static string NotAsInstalled(string name) => $"{name}'s files were changed";
        public const string OpenToDecide = "That can be an update that it made itself, or something that shouldn't be there. Open SourceBK to decide.", OtherEdits = "It changed the same places in its code as you. Open SourceBK to decide.", OtherFixes = "A fix that you've added doesn't fit it. Open SourceBK to decide.";
        public static string LowSpace(string free, string drive) => $"Only {free} left on {drive}";
        public static string LowSpaceAbout(string builds) => $"SourceBK's build files take up {builds}. Open SourceBK to clear some.";
        public static string DriveIn(string drives) => $"It's built once {drives} is unplugged. Windows can't lock the files there.";
        public static string StillHave(string version) => $"You still have {version}. The log says why.";
        public const string FromSource = "Built from its source on this PC.", WaitedForYou = "It was waiting for you to close the old one.", OnceOldClosed = "It goes in once you close the old one.",
            OpenToBuild = "Open SourceBK to build it.", OpenToSee = "Open SourceBK to see why.", LogSays = "The log says why.";
    }

    // ---- The library ----

    public static class Library
    {
        public static string Gone(string name) => $"{name} isn't in the library anymore.";
        public static string Taken(string name) => $"There's already a {name} from another source in the library.";
        public static string NoReleases(string name) => $"{name} has no releases this recipe can build.";
        public static string RecipeChanged(string name) => $"{name}'s recipe has changed. Look at its steps before building it.";
        public const string ThisProject = "This project", MyCopy = "my copy", Busy = "SourceBK is already building something.";
        public static string NotInstalled(string name) => $"{name} isn't installed.";
        public static string CouldntOpen(string name, string why) => $"{name} couldn't be opened: {why}";
        public static string CloseFirst(string name) => $"Close {name} first.";
        public static string ProjectGone(string name, string host) => $"{name}'s project isn't on {host} anymore, or it's private now.";
        public static string Schedule(string why) => $"Windows didn't accept the schedule: {why}";
    }

    /// <summary>Choosing another folder for all of it.</summary>
    public static class Place
    {
        public const string NotAFolder = "That isn't a folder on this PC. A whole path looks like D:\\SourceBK.", NotLocal = "SourceBK needs a drive that's always in this PC. A network drive or a USB stick is too slow for building, and updates can't run while it isn't there.",
            Taken = "Windows or another program uses that folder. Pick one of your own.", Cloud = "OneDrive would upload everything that gets built. Pick a folder outside of it.", Link = "That path goes through a linked folder. Pick the place it really is.",
            TooLong = "That path is too long for some compilers. Pick one that's closer to the top, such as D:\\SourceBK.";
        public static string NoDrive(string drive) => $"There's no drive {drive}";
        public static string NoLocks(string format) => $"This drive uses {format}. SourceBK needs NTFS, because otherwise it can't lock builds in.";
        public static string Full(string folder) => $"There's something in {folder} already. Pick an empty folder.";
        public static string NoAccess(string folder, string why) => $"SourceBK can't use {folder}: {why}";
        public static string Gone(string folder) => $"Your library is in {folder}, and that isn't there right now.";
    }

    /// <summary>Normal, portable, only to try, or a zip. And two versions side by side.</summary>
    public static class Installing
    {
        public const string How = "Install", Normal = "Normal", Portable = "Portable", Try = "Just to try", Zip = "Zip file";
        public const string OwnSettings = "Its settings are kept next to it, apart from other versions.";
        public const string NormalAbout = "With shortcuts, and it opens its kinds of files.", PortableAbout = "One folder that you can copy to a stick or another PC. No shortcuts and nothing else in Windows.",
            TryAbout = "No shortcuts. Once you close it, SourceBK removes it again.", ZipAbout = "Builds it and puts a zip into your Downloads folder, for another PC of yours.";
        public static string About(string? how) => how switch { Installs.Portable => PortableAbout, Installs.Try => TryAbout, Installs.Zip => ZipAbout, _ => NormalAbout };
        public static string Name(string? how) => how switch { Installs.Portable => Portable, Installs.Try => Try, Installs.Zip => Zip, _ => Normal };

        /// <summary>How it's installed, and where its settings are if that's not where they'd usually be.</summary>
        public static string Named(string? how, string settings) => settings.Length > 0 ? $"{Name(how)}. {settings}" : Name(how);

        // On its page, once it's there
        public static string ToTry(string name) => $"{name} is here to try";
        public const string ToTryAbout = "SourceBK removes it once you've opened and closed it. What it saved goes to the Recycle Bin.", ToTryShared = "SourceBK removes it once you've opened and closed it. If you have settings of it from before, they stay.", KeepIt = "Keep it";
        public static string Gone(string name) => $"{name} is gone again.";
        public static string IsPacked(string name) => $"{name} is packed";
        public static string PackedAt(string file) => $"The zip is {file}";
        public const string ShowZip = "Show the zip", SaveZip = "Save as a zip", InstallToo = "Install it here, too";
        public static string SaveZipAbout(string license) => $"The program without your settings, for another PC of yours.{(license.Length == 0 ? "" : $" License: {license.TrimEnd('.')}.")}";
        public const string OwnFolder = "Its settings are in its folder.", SharedFolder = "Its settings stay in your Windows profile, because SourceBK doesn't know how to move them.";
        public static string StartWith(string script) => $"On another PC, start it with \"{script}\", so that it finds its settings.";
        public static string CouldntPack(string why) => $"The zip couldn't be made: {why}";
        public const string BackToNormal = "Its settings from before are used again. The ones in its folder stay there.";

        // Two versions
        public const string KeepBoth = "Keep both", Code = "newest code", Beta = "beta", NameOfCopy = "Name", NameAbout = "For its shortcut and in your library.", BuildNext = "Build it";
        public static string Beside(string name) => $"Another {name}, next to the one you have";
        public static string BesideAbout(string version) => $"It gets {version}, with its own shortcut. The one you have stays as it is.";
        public const string Settings = "Settings", TakeThem = "Begin with a copy of your settings", TakeAbout = "Otherwise it starts like new.", ApartAbout = "Each version keeps its own, so one can't spoil the other's.";
        public static string SharedAbout(string name) => $"Both would use the same settings. A newer version can change them so that an older one can't read them anymore. SourceBK saves {name}'s settings before each update, and you can bring them back under Files.";
        public static string Taken(string name) => $"There's already a program called {name}, or something very close to it. Pick another name.";
        public const string BadName = "This name can't be used. It needs at least one letter or digit, and can have up to 60.";
        public static string SharedWith(IReadOnlyList<string> names) => $"{string.Join(" and ", names)} {(names.Count == 1 ? "uses" : "use")} them, too, so they stay.";
        public static string FromCopy(string name) => $"Copied the source from {name}, so only what's different has to be downloaded";
    }

    public static class Opening
    {
        public static string Files(string ending) => $"{ending} files";
        public static string Nothing(string name, string what) => $"{name} needs another program, one that opens {what}. Pick that first.";
        public static string NotAProgram(string file) => $"{file} isn't a program.";
        public static string OwnFeet(string name) => $"{name} doesn't need another program to run.";
        public const string LockThat = "Another program opens this. Lock that one in.";
        public static string Title(string what) => $"What opens {what}?";
        public static string About(string what) => $"This needs another program. What you pick here opens all your {what}.";
        public const string With = "Open it with", None = "Nothing yet", Usual = "The usual program", Pick = "Another program on this PC", PickTitle = "Pick a program that opens this", Programs = "Programs", Change = "Change",
            Saves = "What that program saves next to the file is kept when a new version goes in, and is in its backups.";
        public static string Now(string what, string? with) => with == null ? $"Nothing opens {what} yet." : $"{with} opens {what}.";
    }

    /// <summary>What the user makes of a program.</summary>
    public static class Kind
    {
        public const string Title = "What it is", About = "SourceBK finds that out when it builds it. If it's wrong, change it here.", OpenTerminal = "Open terminal", OpenFolder = "Open folder", Commands = "Commands",
            InTerminals = "These work in every terminal that you open from now on.", OnlyHere = "These only work in the terminal that opens from here, because it isn't installed.", NoCommands = "None that could be typed.",
            NothingToStart = "There's nothing in it to start. It has files that other programs use.", OpenBrowser = "Open browser", WhereItGoes = "Where it goes", Preview = "Preview";
        public static string One(string kind) => kind switch { Kinds.Command => "Command line tool", Kinds.Files => "Files only", Kinds.Extension => "Browser extension", Kinds.AddOn => "Add-on for another program", Kinds.Font => "Font", Kinds.Opened => "File for another program", Kinds.Web => "Web app", _ => "Program with windows" };
        public static string OpenFor(string kind) => kind switch { Kinds.Command => OpenTerminal, Kinds.Files => OpenFolder, Kinds.Extension => OpenBrowser, Kinds.AddOn => WhereItGoes, Kinds.Font => Preview, _ => Programs.Open };
        public static string For(string kind, string name) => kind switch { Kinds.Command => $"Open a terminal for {name}", Kinds.Files => $"Open {name}'s folder", Kinds.Extension => $"Open the browser for {name}", Kinds.AddOn => $"Where {name} goes", Kinds.Font => $"Preview of {name}", _ => Common.Open(name) };
        public static string Tab(string kind) => kind switch { Kinds.Extension => "Browser", Kinds.AddOn => "Places", Kinds.Font => Preview, Kinds.Web => "Browser", _ => Tabs.Name(4) };
        public static string Before(string name, string place) => $"If you type {name}, you get another one first: {place}.";
        public static string Is(string name, string kind) => $"{name}: {One(kind)}";
    }

    /// <summary>Programs made of pages.</summary>
    public static class Web
    {
        public const string None = "It didn't make any pages that work by themselves. It may need a server of its own, and SourceBK can't run that.", NoPlace = "There's no free place on this PC for its pages.",
            Title = "In your browser", About = "SourceBK hands its pages to your browser. Only this PC gets to them, nobody else in your network.",
            Saved = "What you save in it stays in this browser, under this address. It isn't in SourceBK's backups, and clearing the browser's data deletes it.",
            Ends = "SourceBK stops handing them out after twelve hours without a request, and when you sign out of Windows. Then open it from here or the Start menu again. A bookmark alone doesn't start it.",
            Alone = "Keep it off the internet", AloneAbout = "Your browser then refuses whatever its pages want to load from elsewhere or send there. Some need that, for maps or fonts. A link that you click still opens.",
            Stop = "Stop it", Copy = "Copy the address", Off = "It isn't open now.";
        public const string IsAlone = "Its pages don't get to the internet.", IsOnline = "Its pages get to the internet.";
        public static string IsNot(string name) => $"{name} isn't a web app.";
        public static string On(string address) => $"It's at {address} now.";
        public static string NoAnswer(string name) => $"{name} doesn't answer. Try it again in a moment.";
        public static string Taken(string name, int port) => $"Another program on this PC uses the place where {name} has its pages (port {port}). What you've saved in {name} belongs to that place, so SourceBK doesn't pick another one. Close that program and try again.";
        public static string Stopped(string name) => $"{name} is closed. A page that's still open in your browser may not load everything anymore.";
    }

    /// <summary>Browser extensions.</summary>
    public static class Extensions
    {
        public const string AllSites = "Read and change everything on all websites", None = "There's no browser extension in what was built, or parts of it are missing.", May = "What it may do", MayLater = "It can ask for this later. Your browser then asks you",
            Nothing = "Nothing that your browser would ask you about. It only gets to its own things, or to a page when you click its button there.", Title = "In your browser", Copy = "Copy", CopyAddress = "Copy the address", CopyFolder = "Copy the folder",
            NoBrowser = "SourceBK didn't find Chrome, Edge, Brave, Vivaldi or Opera on this PC. It's for one of those.", Developer = "Turn on \"Developer mode\" there. Leave it on. Without it, the browser switches the extension off.", Allow = "Allow and build", Moving = "If it's somewhere else later, the browser loses it.",
            LoadIt = "Click \"Load unpacked\" and pick this folder:", Asks = "An extension that you build yourself skips the store's review. So SourceBK asks you whenever a new version wants to be allowed more.", RemoveFirst = "Remove it in your browser, too. It only shows an error there once the files are gone.",
            Fox = "Firefox", FoxAbout = "The usual Firefox only keeps extensions that Mozilla has signed. You can load this one until you close Firefox: paste about:debugging#/runtime/this-firefox into the address bar, click \"Load Temporary Add-on\" and pick manifest.json in this folder.",
            WantsAbout = "Only allow it if that fits what the extension does. Someone who has hijacked a project would ask for the same.", Copied = "Copied.", Look = "Look again", Another = "In another browser, too";
        public static string OnSites(IReadOnlyList<string> sites) => $"Read and change everything on {Some(sites, 6)}";
        static string Some(IReadOnlyList<string> all, int most) => all.Count <= most ? All(all) : $"{string.Join(", ", all.Take(most))} and {all.Count - most} more";
        public static string Unknown(string word) => $"Something that SourceBK doesn't know: {word}";
        public static string WantsMore(string name, IReadOnlyList<string> what) => $"{name} wants to be allowed more: {string.Join("; ", what)}.";
        public static string Wants(string name) => $"{name} wants to be allowed more";
        public static string OpenAt(string browser, string page) => $"Open {browser} and paste {page} into the address bar.";
        public static string In(IReadOnlyList<string> browsers) => $"Loaded in {All(browsers)}";
        public static string InAbout(string browser) => $"New versions go in while {browser} is closed. It uses them from its next start.";
        public static string OnceClosed(IReadOnlyList<string> browsers) => $"It goes in once {All(browsers)} is closed.";
        public static string Start(string browser) => $"Open {browser}";
        public static string NotIn(string name) => $"{name} isn't loaded in a browser yet";

        /// <summary>What each permission lets an extension do. The ones that matter most come first.</summary>
        public static readonly (string Word, string Says)[] Can =
        [
            ("debugger", "Control your browser and read every page"), ("nativeMessaging", "Talk to programs on your PC"), ("proxy", "Send everything you do online through another computer"), ("cookies", "Read and change cookies, also the ones that keep you signed in"),
            ("history", "Read and change your browsing history"), ("tabs", "See the addresses and titles of your open tabs"), ("webNavigation", "See which pages you go to"), ("webRequest", "See what websites load"), ("webRequestBlocking", "Block and change what websites load"),
            ("declarativeNetRequest", "Block and change what websites load"), ("declarativeNetRequestWithHostAccess", "Block and change what websites load"), ("userScripts", "Run scripts on websites that you or others add to it"), ("clipboardRead", "Read what you copy"), ("clipboardWrite", "Change what you've copied"),
            ("bookmarks", "Read and change your bookmarks"), ("downloads", "Start and manage downloads"), ("downloads.open", "Open files that you've downloaded"), ("files", "Read files on your PC, if you allow that in the browser"), ("management", "Manage your other extensions"),
            ("privacy", "Change your privacy settings"), ("browsingData", "Delete your browsing data"), ("contentSettings", "Change what websites are allowed to do"), ("desktopCapture", "Record your screen, once you've picked what"), ("tabCapture", "Record what a tab shows and plays"), ("pageCapture", "Save whole pages"),
            ("identity", "Sign you in to other services"), ("identity.email", "See the email address you use in the browser"), ("geolocation", "See where you are"), ("sessions", "See your recently closed tabs and your other devices"), ("topSites", "See which websites you visit most"), ("readingList", "Read and change your reading list"),
            ("devtools", "Add to the developer tools and read the page that they're opened on"), ("instead newtab", "Show its own page in new tabs"), ("instead history", "Replace the history page"), ("instead bookmarks", "Replace the bookmarks page"), ("instead settings", "Change your start page or your search engine"),
            ("ttsEngine", "Read text aloud, and see what's read"), ("processes", "See what your browser is running"), ("system.cpu", "See which processor you have"), ("system.memory", "See how much memory you have"), ("system.storage", "See which drives you have"), ("accessibilityFeatures.modify", "Change accessibility settings"),
        ];
    }

    /// <summary>Add-ons for other programs.</summary>
    public static class Addons
    {
        public const string NeedsBuilding = "This add-on has parts in C++ that have to be built first. SourceBK can't do that yet. If its makers publish it finished, you can use theirs.", NoProgram = "SourceBK doesn't know which program this add-on is for.", Title = "Where it goes",
            NotForCode = "This isn't an extension for VS Code.", Pick = "Pick a folder", PickTitle = "Pick the folder you work in", Add = "Put it in", Take = "Take it out", Replace = "Replace it", In = "It's in there.", Out = "It's not in there.", Old = "An older version is in there.",
            Lost = "It was in there, but someone has removed it.", Another = "There's one already that SourceBK didn't put there. If you replace it, that one goes into the Recycle Bin.", Again = "Put it in again", PickFolder = "Pick another folder";
        public static string None(string? program) => program == null ? "There's no add-on in what was built." : $"There's no add-on for {program} in what was built.";
        public static string For(string program) => $"An add-on for {program}";
        public static string NoProject(string folder, string program) => $"{folder} isn't a folder that {program} works in.";
        public static string LeadsAway(string file) => $"{file} leads to another place on this PC, so nothing was put there.";
        public static string Foreign(string file) => $"{file} is there already, and it isn't from SourceBK.";
        public static string CodeSaid(string said) => said.Length == 0 ? "VS Code didn't take it, and didn't say why." : $"VS Code didn't take it: {said}";
        public static string Apart(string name) => $"{name}, with its own settings";
        public static string LockedIn(string name) => $"{name}, locked in";
        public static string NotFound(string program) => $"SourceBK didn't find {program} on this PC. Start it once, so that it makes its folder, or pick the folder yourself.";
        public static string How(There state) => state switch { There.Yes => In, There.Older => Old, There.Foreign => Another, There.Gone => Lost, _ => Out };
        public static string Projects(int count) => count == 0 ? "It isn't in any of your folders yet." : count == 1 ? "In 1 folder" : $"In {count} folders";
        public static string Into(int count) => count == 0 ? "Not put in yet" : count == 1 ? "In 1 place" : $"In {count} places";
        public static string Now(string name, string folder, bool on) => on ? $"{name} is in {folder} now." : $"{name} isn't in {folder} anymore.";
    }

    public static class Fonts
    {
        public const string None = "There's no font in what was built that Windows can use.", Title = "Its fonts", Sample = "The quick brown fox jumps over the lazy dog. 0123456789", Installed = "They're installed for you, so every program that you start from now on has them.", NotInstalled = "They aren't installed.",
            Try = "Type something to see it in this font", Size = "Size";
        public static string Taken(IReadOnlyList<string> names) => $"Windows has {All(names)} from somewhere else already. That one stays as it is.";
        public static string Count(int count) => count == 1 ? "1 font" : $"{count} fonts";
    }

    public static class Sorting
    {
        public const string All = "Categories", AllAbout = "The library shows them in this order. A hidden one isn't offered anymore. Its programs go into their next category, or into \"Everything else\".",
            Change = "Order, colors and which ones show", Edit = "Change them", Up = "Up", Down = "Down", Color = "Color", NoColor = "No color", Reset = "As they were at first", InUse = "In use", NotUsed = "Not used yet";
        public static string Used(int programs) => programs == 1 ? "1 program" : $"{programs} programs";
        public static string For(string what, string name) => $"{what}, {name}";
        public static string Shown(string name) => $"Show {name}";
        public static string Named(string color) => char.ToUpperInvariant(color[0]) + color[1..];
        public const string Categories = "Categories", Tags = "Tags", About = "The library groups and filters by these.", Own = "Another category", NewTag = "A tag, such as pixel art", Add = "Add category", AddTag = "Add tag", Picked = "picked", Usual = "Use the project's own",
            Rename = "Rename", RenameThis = "Rename this category", RenameTag = "Rename this tag", Same = "If another one has that name already, the two become one.";
        public static string Renamed(string from, string to, int programs) => $"\"{from}\" is called \"{to}\" now, for {(programs == 1 ? "1 program" : $"{programs} programs")}.";
        public static string Remove(string name) => $"Remove {name}";
    }

    public static class Pointing
    {
        public const string Same = "That's the address it already has.", Title = "Another address", Change = "Change the address", Link = "The project's new address", Use = "Use this address", Undo = "Go back to the old address",
            About = "For a project that moved, or a copy of it that someone else keeps going. Its name, icon, shortcuts, settings and what you picked stay. The version you use stays until one from the new address is built.",
            Reuse = "The same as before, only from the new address", OtherSteps = "Work them out anew", SameSteps = "Use the same steps", Steps = "Steps", AlsoNow = "Its new address", Paste = "Paste the project's new address.";
        public static string From(string name) => $"Where does {name} come from now?";
        public static string Never(string name) => $"{name} never had another address.";
        public static string Now(string name) => $"{name} comes from a new address now. The next version is built from there.";
        public static string Was(string address) => $"It came from {address} before.";
        public static string Back(string name) => $"{name} comes from its old address again.";
    }

    public static class Moving
    {
        public const string Title = "Where it is", Here = "In your SourceBK library", Move = "Move it", Back = "Move it back", None = "This PC has no other drive that a program could go to. It has to be built in, and use Windows' own format, NTFS.",
            About = "Its shortcuts and file types follow. Build files stay behind, because they're made again. If you pinned it to the taskbar, pin it again afterwards.",
            Again = "Look again", Return = "Build it here again", ReturnAbout = "If that drive won't come back, SourceBK can build the program in your library again. What you picked for it is still there.",
            NoDriveShort = "Its drive isn't there", NotFound = "It isn't on any drive that's connected right now.", Found = "It's back.";
        public static string Named(string name) => $"Move {name}";
        public static string IsHere(string name) => $"{name} is in your SourceBK library now.";
        public static string IsIn(string name, string folder) => $"{name} is in {folder} now.";
        public static string Missing(string name) => $"{name}'s drive isn't there";
        public static string Free(string bytes) => $"{bytes} free";
        public static string Drive(string root, string label) => label.Length == 0 ? $"Drive {root}" : $"{label} ({root})";
        public static string Away(string name, string folder) => $"{name} is in {folder}, and that isn't there right now. Is the drive connected?";
        public static string NotOurs(string folder) => $"{folder} was made by someone else. SourceBK doesn't put programs where others can change them. Rename that folder, then try again.";
        public static string NoRoom(string needed, string drive) => $"That needs {needed} on {drive}, and there isn't that much.";
        public static string NotWhole(string file) => $"{file} didn't arrive as it was. That drive may be damaged. Nothing was moved.";
        public static string Couldnt(string name, string why) => $"{name} couldn't be moved, so it stays where it was: {why}";
        public static string Going(string name) => $"Moving {name}";
        public static string Done(string name, string folder) => $"{name} is in {folder} now.";
        public static string Left(string folder) => $"Something in {folder} is still open. It's deleted later.";
        public static string NoDrive(string drive) => $"There's no drive {drive} here that a program could go to.";
    }

    public static class Taking
    {
        public const string Title = "Another PC", About = "Take your library along as one small file. The other PC builds the programs again from their source.",
            Save = "Save your library", Bring = "Bring one in", BringAbout = "From a file that you saved on the other PC.", From = "Do you have a library on another PC?", BringTitle = "Bring in a library", PickTitle = "Pick the file with your library", LookingAt = "Looking at where they come from...", SaveTitle = "Save your library to a file", File = "SourceBK library", Name = "My library.sourcebk",
            In = "In the file: how each program is built, what you picked for it, its icon, and what you set for SourceBK.", NotIn = "Not in it: the programs themselves, files you swapped and changes you made to their code, your signing key, and anything you allowed on this PC, such as drives. The other PC asks you again.",
            WithSettings = "The programs' own settings, too", WithAbout = "Brushes, layouts, accounts you're signed in to. Then keep the file to yourself. It isn't locked with a password.",
            Stays = "These stay here", Choose = "Choose the file", Only = "Only open a file that you made yourself. A program from it is built from the address you see here, and then runs like any other.",
            SettingsToo = "Put the programs' settings in place", SettingsAbout = "Only for programs that have none on this PC yet.", OwnToo = "Set up SourceBK the same way", BringThese = "Bring these in", Building = "Each one waits in your library. Building them all can take hours, so you say when.",
            BuildAll = "Build them all now", Later = "I'll build them later", LaterOne = "I'll build it later", There = "Already here", NotOne = "That isn't a file with a SourceBK library in it.", Newer = "That file is from a newer SourceBK. Update SourceBK on this PC first.",
            OnlyToTry = "It's only here to try.", BadIcon = "its icon was damaged, so it has the usual one", BadSettings = "its settings were damaged, so they weren't taken", OwnPlace = "its settings are in a folder that isn't called like the program, so they weren't taken", Nothing = "There's nothing in it that isn't here already.", NothingToSave = "There's nothing to take along yet.",
            Mixed = "It didn't come with SourceBK, so look at its steps", Private = "Keep this file to yourself.", OwnAbout = "When it updates, how it looks and the like. Your own themes come along.", LeftOut = "These couldn't come along", Library = "Go to the library";
        public static string FromHere(string place) => $"It's built from {place}, and that's only on this PC.";
        public static string Saving(string name) => $"Saving {name}";
        public static string Saved(int programs, string size) => $"{(programs == 1 ? "1 program is" : $"{programs} programs are")} in the file. It's {size}.";
        public static string Brought(int programs) => programs == 1 ? "1 program is in your library now. It isn't built yet." : $"{programs} programs are in your library now. They aren't built yet.";
        public static string Made(string when, int programs) => $"Made {when}, with {(programs == 1 ? "1 program" : $"{programs} programs")}.";
        public static string Starts(string arguments) => $"Started with {arguments}";
        public static string CouldntSave(string why) => $"The library couldn't be saved: {why}";
        public static string CouldntRead(string why) => $"That file couldn't be read: {why}";
    }

    public static class Own
    {
        public const string NotAnIcon = "This isn't an icon file that SourceBK can read.", NotAPicture = "SourceBK can't read this picture. PNG, JPG, WEBP, BMP and ICO files work.", TooLarge = "This picture is too large. An icon doesn't need more than 256 by 256 pixels.",
            Icon = "Icon", Yours = "Yours", Original = "Original", Drop = "Drop a picture here", DropAbout = "PNG, JPG, WEBP, BMP or ICO. It shows in the library, on the shortcuts and in the program.", Pick = "Choose a picture", PickTitle = "Pick a picture for the icon", Pictures = "Pictures",
            UseOriginal = "Use the original", UseYours = "Use yours again", Inside = "Also in the program itself", InsideAbout = "Then Windows also shows it on the program file, and most programs show it on the taskbar. If a program doesn't open anymore, turn this off.",
            Kept = "It's kept apart from the program and put back in after every update, and when you go back a version. If the program is pinned to the taskbar, pin it again to see the new icon there.",
            Later = "It goes into the program itself as soon as that's closed and nothing is being built.", NotBuilt = "It goes in once the program is built.";
        public static string OnlyOutside(string why) => $"The program itself keeps its original icon. {why} Yours is in the library and on the shortcuts.";
        public static string Why(string why) => why switch
        {
            "signed" => "Its makers signed the program file, and a change would break that.",
            "extra" => "The program file carries data at its end that has to stay where it is.",
            "full" => "There's no room for another icon in the program file.",
            _ => "SourceBK doesn't know this kind of program file.",
        };
    }

    // ---- The source check ----

    public static class Check
    {
        public const string Name = "Where it's from", Heading = "Look twice at where this comes from", About = "None of this has to mean something bad. If you're not sure, open its page and see whether it's the project you mean.",
            Page = "Open its page", OnlyLink = "SourceBK can't ask this site about its projects, so only the link was checked.";
        public static string NoAnswer(string site) => $"{site} didn't say anything about it, so only the link was checked.";
        public static string Kept(string keeper, DateTimeOffset? since) => $"Kept by {keeper}{(since is { } day ? $", there since {day.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}" : "")}.";
        public static string Site(string site, string meant) => $"{site} looks like {meant}, but it's another site.";
        public static string Moved(string was, string now) => $"{was} is {now} now. Projects do move, for example when others take over. If you didn't expect that, look at its page first.";
        public static string New(int days) => $"This project was only made {(days == 0 ? "today" : days == 1 ? "yesterday" : $"{days} days ago")}. Fresh copies of known projects are a common trick.";
        public static string Copy(string name, string first) => $"{name} is somebody's copy of {first}. That's fine if you want exactly this one. Otherwise take the original.";
        public static string Better(string name, string better, int stars, int own) => $"Most people mean {better} when they say {name}. That one has {stars:N0} stars, and this one has {(own == 0 ? "none" : $"{own:N0}")}.";
        public static string SameName(string name, string home) => $"The well-known {name} is at {home}, not here.";
        public static string NearName(string name, string home) => $"The name is almost the same as {name}, which is at {home}. Is it spelled right?";
        public static string Changed(string version, DateTimeOffset made, DateTimeOffset published) => $"{version} came out on {Day(published)}, but the code behind it is from {Day(made)}. Someone changed it after it came out.";
        static string Day(DateTimeOffset day) => day.ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>Before a build: what to do about a drive that Windows can't lock.</summary>
        public const string AppControlTitle = "Windows would block what you build",
            AppControl = "Smart App Control is on. It blocks every program that has no signature and that Microsoft doesn't know, and that's true of everything you build. Windows allows no exceptions. SourceBK doesn't change this setting.",
            AppControlWhere = "It's in Windows Security, under App & browser control, Smart App Control settings. If you turn it off, all programs lose that protection. Microsoft Defender stays on. Newer versions of Windows 11 let you turn it back on there, older ones only after a reset of the PC.",
            AppControlWatches = "Smart App Control is only watching right now. Windows may turn it on by itself one day, and then it blocks the programs you've built.", OpenSecurity = "Open Windows Security";
        public static string Unplug(IReadOnlyList<OpenDrive> drives) => $"Unplug {Names(drives)} first";
        public static string UnplugAbout(int drives) => $"Windows can't lock the files on {(drives == 1 ? "a drive like this" : "drives like these")}, so SourceBK builds nothing while {(drives == 1 ? "it's" : "they're")} plugged in. If {(drives == 1 ? "it always is" : "they always are")}, you can allow {(drives == 1 ? "it" : "them")}. Builds could then read and change what's on {(drives == 1 ? "it" : "them")}.";
        public static string Standing(IReadOnlyList<OpenDrive> drives) => $"Waiting until {Names(drives)} {(drives.Count == 1 ? "is" : "are")} unplugged";
        public static string StandingAbout(int drives) => $"Windows can't lock the files on {(drives == 1 ? "a drive like this" : "drives like these")}, so the project could read and change what's there. The build stands still and goes on by itself.";
        public static string AllowDrive(int drives) => drives == 1 ? "Always allow this drive" : "Always allow these drives";
        public const string GoOn = "Go on anyway";
        static string Names(IReadOnlyList<OpenDrive> drives) => drives.Count == 1 ? drives[0].Name : $"{string.Join(", ", drives.SkipLast(1).Select(d => d.Name))} and {drives[^1].Name}";
        public static string NotLocked(string drives) => $"Not locked out, because you allowed it: {drives}";
    }

    // ---- Where source comes from ----

    /// <summary>The user's own files in place of the program's.</summary>
    public static class Swaps
    {
        public const string Title = "Its files", About = "Put a file of your own in place of one of the program's: a splash screen, a sound, a picture or a translation. Yours stay through updates, and the originals are kept.",
            Pick = "Swap a file", Heading = "Swap a file", Search = "Search for a file", Kinds = "Kind of file", All = "All files", Pictures = "Pictures", Sounds = "Sounds", Texts = "Texts and data", Swap = "Swap", Another = "Choose another", Original = "Use the original",
            Yours = "Yours is in its place.", Later = "Yours goes in as soon as the program is closed and nothing is being built.", Missing = "This version doesn't have this file anymore, so yours isn't used. It's kept in case the file comes back.",
            Itself = "That's the program itself. You can change its icon above, or its code under Build.", None = "No file fits that.", Runs = "This file runs as part of the program. Only put one in its place that you trust.",
            NotThere = "Build the program first. Then you can swap its files.", InCode = "A file that you don't find here is packed inside the program. Then swap it in the source code, under Build.";
        public static string NoFile(string path) => $"This version has no {path}.";
        public static string OtherKind(string path, string kind) => $"{path} can only be swapped for {(kind.Length == 0 ? "a file without an ending" : $"another {kind} file")}. The program expects that kind.";
        public static string Kilobytes(long count) => $"{count:N0} KB";
        public static string NoneOfThatName(string name) => $"The program has no file called {name}.";
        public static string SeveralOfThatName(string name) => $"There are several files called {name}. Search for the right one and press its button.";
        public static string PickFor(string path) => $"Pick a file to put in place of {path}";
        public static string Pixels(int width, int height) => $"{width} by {height}";
        public static string Sizes(string theirs, string yours) => $"The original is {theirs} pixels large, and yours is {yours}. If it looks wrong, use one of the same size.";
        public static string More(int count) => count == 1 ? "1 more file. Search for it to see it." : $"{count:N0} more files. Search to see them.";
        public static string Done(string path) => $"Your file is in place of {path} now.";
        public static string Back(string path) => $"The original {path} is back.";
    }

    /// <summary>Security problems that everyone knows about.</summary>
    public static class Holes
    {
        public const string Setting = "Look for known security problems", SettingAbout = "Once a day, SourceBK asks GitHub what a program's makers have published, and compares your versions with a public list, on this PC. For small projects, hardly anyone reports such problems, so no warning doesn't mean that there's none.",
            NoFix = "There's no version without it yet.", See = "Read about it", Fine = "I know about this", None = "None of your programs has a problem that's on the list. For small projects, hardly anyone reports them.", BadList = "The list isn't complete. It's tried again the next time.";
        public static string Of(string date) => $"The public list is of {date}.";
        public static string Has(string name) => $"{name} has a known security problem";
        public static string Several(string name, int count) => count == 1 ? Has(name) : $"{name} has {count} known security problems";
        public static string Without(string version) => $"{version} doesn't have it.";
        public static string Line(string id, string about) => about.Length == 0 ? id : $"{id}: {about}";
        public static string More(int count) => $"and {count} more";
        public static string Advice(string? fix) => fix != null ? "The update doesn't have to wait a few days like others." : "Until there's one, open only files with it that you trust, or lock it in under Launch.";
    }

    /// <summary>Programs that only get to what the user has picked.</summary>
    public static class Locked
    {
        public const string Title = "What it can get to", Lock = "Lock it in", LockAbout = "It only gets to its own files and the folders you pick, and has its settings to itself.", Open = "It can get to everything that you can get to, like any program you install.",
            Internet = "Internet", InternetOn = "It can go online.", InternetOff = "It can't go online.", Add = "Add a folder", PickTitle = "Pick a folder that it can use", Remove = "Take it away", FolderAbout = "It can read and change everything in here.", FolderGone = "This folder isn't there right now.",
            Own = "Its own folder", OwnAbout = "Its settings and what you save there. It shows up in the program as your documents. While it's open, Windows shows this folder as a drive, such as B:.",
            Settings = "It started with a copy of its settings. If you let it out, it uses the ones from before again. What it saved meanwhile is kept for the next time you lock it in.",
            Still = "It can still see your screen and, while you work in it, what you copy. It goes through SourceBK when you open it, so files you open with it are let in, too.",
            Good = "It started fine locked in when SourceBK tried it.", Bad = "It didn't start well locked in when SourceBK tried it, so it may not work like this.", Unknown = "Not every program works like this. If it doesn't, let it out again.",
            Field = "Can get to", OnlyOwn = "Only its own files",
            Busy = "It's being opened or closed right now. Try again in a moment.",
            OnlyPrograms = "Only programs with a window can be locked in so far.", NotLocal = "Only folders on this PC can be added.", WholeDrive = "A whole drive is too much. Pick a folder on it.";
        public static string TooMuch(string place) => $"That's too much. It includes {place}, or is a part of it, and a program that's locked in shouldn't get there.";
        public static string CouldntLet(string path, string why) => $"Windows doesn't let SourceBK change who gets to {path}: {why}";
        public static string Not(string name) => $"{name} isn't locked in.";
        public static string CantStart(string name) => $"Windows can't start {name} locked in. The file it starts with is too old-fashioned for that.";
        public const string LetOut = "Let it out again under Launch.";
        public static string InTheWay(string file, string why) => $"{file} can't be moved: {why}";
        public static string Drives(string drives) => $"Windows can't lock the files on {drives}. While that's plugged in, this program gets to them.";
        public static string Reach(int folders, bool internet) => $"{(folders == 0 ? OnlyOwn : folders == 1 ? "Its own files and 1 folder" : $"Its own files and {folders} folders")}{(internet ? ", and the internet" : "")}";
        public static string Now(string name, bool on) => on ? $"{name} is locked in from the next time you open it." : $"{name} isn't locked in anymore from the next time you open it.";
    }

    /// <summary>What a new version brings.</summary>
    public static class Notes
    {
        public const string Asking = "Asking its site", Nothing = "Its makers wrote nothing about it. Its page may say more.", Changes = "Changed in the code since the version you have", More = "There are more changes before these. Its page has them all.",
            Page = "Open its page", Theirs = "Written by the project's makers.";
        public static string Title(string name) => $"What's new in {name}";
        public static string Update(string version) => $"Update to {version}";
        public static string Head(string version, string? when) => when == null ? version : $"{version}, {when}";
    }

    /// <summary>Where a build may download its packages from.</summary>
    public static class Sites
    {
        public const string Title = "Where its packages come from", None = "This build downloads no packages. Nothing in it gets to the internet.", Allow = "Allow", Forbid = "Don't allow anymore",
            Yours = "You allowed it.", Refused = "It wanted to download from here the last time, and SourceBK didn't let it.", Known = "Known for packages",
            QuestionAbout = "Only allow it if the project itself says that it needs this site. A project that someone has hijacked would ask in the same way.";
        public const string NoLimit = "Nothing limits which sites this can reach. The part of SourceBK that does isn't here.";
        public static string About(IEnumerable<string> sites) => $"While they're downloaded, the build only gets to {All(sites)}. Everything else is refused.";
        public static string Question(string name) => $"{name} wants to download from somewhere else";
        public static string Wants(IReadOnlyList<string> sites) => $"It wanted to get something from {All(sites)}. Packages don't usually come from there, so SourceBK didn't let it.";
        public static string Allowed(string name, string site) => $"{name} may download from {site} from now on.";
        public static string Forbidden(string name, string site) => $"{name} can't download from {site} anymore.";
        public static string Agree(string id, string site) => $"To allow it: sourcebk sites {id} allow {site}";
    }

    /// <summary>Files that aren't as SourceBK installed them.</summary>
    public static class Odd
    {
        public const string Title = "Its files aren't as SourceBK installed them", Mend = "Put the right ones back", Fine = "I know about this", Setting = "Check programs before opening them",
            SettingAbout = "Compares what a program runs with what was installed, before you open it from SourceBK and once a day. It finds changes by other programs, such as a virus. It can't stop them.",
            About = "Some programs update themselves, and then this is fine. It can also be a virus, or an antivirus that took something away. If you don't know where it comes from, put the right ones back.";
        public static string Stopped(string name, int count) => $"{name} wasn't opened. {(count == 1 ? "One of its files isn't" : $"{count} of its files aren't")} as SourceBK installed {(count == 1 ? "it" : "them")}.";
        public static string Say(Wrong what) => what switch { Wrong.Changed => "was changed", Wrong.Missing => "is gone", _ => "wasn't there before" };
        public static string Line(string file, Wrong what) => $"{file} {Say(what)}";
        public static string More(int count) => $"and {count} more";
        public static string Open(string id) => $"To open it anyway: sourcebk open {id} anyway";
        public static string Repair(string id) => $"To put the right ones back: sourcebk repair {id}";
    }

    /// <summary>The user's own changes to a program's code.</summary>
    public static class Edits
    {
        public const string Yours = "yours", Title = "Your changes to the code", About = "Change any file of the source code, or put one of your own in its place. Your changes go into this version when it's built again, and into every new one.",
            Pick = "Change a file", Heading = "Change a file of the source code", Looking = "Getting the source code ready...", Edit = "Edit", Open = "Open", Folder = "Show it in its folder", Undo = "Take it back", Swap = "Use another file",
            Same = "Opened, but nothing in it is different yet.", In = "In the version you have.", Waits = "Goes in with the next build.", Build = "Build it with your changes", BuildWithout = "Build it without this",
            NotYet = "Your changes aren't in the version you have yet.", NotTheirs = "This program comes from its makers as a finished file. To change its code, choose your own build above.",
            Sort = "Sort it out", Without = "Build it without them", DontFitTitle = "changed the same places as you", Gone = "isn't in this version anymore",
            DontFitAbout = "You can sort it out: both versions are then in one file, with marks around them. Keep the lines you want, delete the rest and the marks, and save it. Or build this version without these changes.",
            Safe = "Your changes are yours alone. They stay on this PC, and nobody checks what they do.", Binary = "This isn't a text. You can only put another file in its place.";
        public static string ToSort(string id) => $"To sort them out in your editor: sourcebk edit {id} sort\nThe other way builds it without them:";
        public const string Paused = "Until then, it isn't updated by itself.", GoneAbout = "The project has moved or removed what you changed. You can build this version without that change, or stay on the one you have.", Kept = "Changes that are left out stay in the program's folder, under \"own\".";
        public static string DontFit(string version, IReadOnlyCollection<string> files) => $"Your changes to {All(files)} don't fit {version}, so it wasn't built.";
        public static string Heading1(string name) => $"{name} changed the same places as you";
        public static string Marked(string file) => $"There are still marks between two versions in {file}. Keep the lines you want, and delete the rest and the marks.";
        public static string OwnFolder(string folder) => $"This program is built from your own folder. Change its files there: {folder}";
        public static string Sorting(int count) => $"{(count == 1 ? "The file is" : $"{count} files are")} open. Look for the marks <<<<<<< and >>>>>>>, save, and build this version again.";
        public static string File(string file) => $"This is your copy: {file}";
        public static string CouldntOpen(string file, string why) => $"The editor didn't open: {why} The file is {file}";
        public static string Undone(string path) => $"Your change to {path} is gone. The next build is without it.";
    }

    // ---- Changes that aren't in a project yet ----

    public static class Fixes
    {
        public const string Title = "Fixes on top", About = "A change that someone has suggested to the project goes on top of the version you have, before it's released. Once the project has it in a version, it drops off by itself.", Add = "Add a fix", Box = "Link to a pull request or a commit",
            Paste = "Paste the link of a pull request, a merge request or a commit. SourceBK shows what it changes before anything is built.", Looking = "Looking at the change...", See = "Open its page", Files = "What it changes", Use = "Add it", UseAndBuild = "Add it and build", Remove = "Take it out", Newer = "Look for changes in it",
            NotAnymore = "A fix that you took out is still in the version you have.", BuildNow = "Build it again", BuildWithout = "Build it without that", In = "In the version you have.", Waits = "Goes in with the next build.",
            DontFitAbout = "The project has changed the same places since, and it doesn't have the fix in this version either. You can build this version without it, or stay on the one you have until someone updates the fix.",
            OnlyThose = "Paste a link to a pull request, a merge request or a commit of this project.", NoSite = "SourceBK can only get changes from projects on GitHub, GitLab and Codeberg.", Empty = "There's no change in it.",
            NoSense = "SourceBK can't read this change.", Opaque = "This change has pictures or other files in it that the project's site doesn't give out as text, so it can't be put on top of a version.", NotTheirs = "This program comes from its makers as a finished file. To add a fix to it, choose your own build first.",
            Same = "Nothing in it is different since you've added it.", Different = "It's different since you've added it. You still have it the way you've seen it. This is how it is now.", Anyone = "Anyone can suggest a change, and nobody at the project has accepted this one yet. Look at what it does before you go on.",
            Accepted = "The project has accepted this change. If the version you build has it already, it isn't put in a second time.", Unsaid = "SourceBK couldn't find out more about it, because the site only answers so many questions an hour. What it changes is all there.",
            InHistory = "This commit is in the project's own history.", Strange = "This commit isn't in the project's main branch. It can be from another branch of it, or from a stranger's copy: GitHub shows those under the project's own address, too.",
            Steers = "It also changes how the program is built or what's downloaded for it:", Locked = "It's built in the sandbox like everything else. Once installed, it can do whatever the program can.", Exactly = "SourceBK keeps exactly what you see here. If it's changed later, yours stays as it is until you look at it again.",
            WholeFile = "A whole file", NewFile = "New file", GoneFile = "Deleted", Renamed = "Renamed", More = "Show all of it";
        public static string For(string name) => $"A fix for {name}";
        public static string Heading(Fix fix) => fix.Title.Length == 0 ? fix.Called : $"{fix.Title} ({fix.Called})";
        public static string By(Fix fix) => fix.By.Length == 0 ? "" : fix.Role switch
        {
            SourceBK.Fixes.Keeper => $"By {fix.By}, who works on the project.", SourceBK.Fixes.Helper => $"By {fix.By}, who has contributed to the project before.", SourceBK.Fixes.Newcomer => $"By {fix.By}, who hasn't contributed to the project before.", _ => $"By {fix.By}.",
        };
        public static string Build(int count) => count == 1 ? "Build it with the fix" : $"Build it with the {count} fixes";
        public static string Without(int count) => count == 1 ? "Build it without the fix" : $"Build it without these {count} fixes";
        public static string NotIn(List<Fix> fixes) => $"{string.Join(", ", fixes.Select(Heading))} {(fixes.Count == 1 ? "isn't" : "aren't")} in the version you have yet.";
        public static string State(Fix fix, bool on) => $"{By(fix)} {(on ? In : Waits)}".Trim();
        public static string Size(int files, int added, int gone) => $"{(files == 1 ? "1 file" : $"{files} files")}, {(added == 1 ? "1 new line" : $"{added} new lines")}, {gone} removed";
        public static string Lines(int added, int gone) => $"+{added} -{gone}";
        public static string DontFit(string version, int count) => $"{(count == 1 ? "A fix that you've added doesn't" : $"{count} fixes that you've added don't")} fit {version}, so it wasn't built.";
        public static string Question(string name) => $"A fix doesn't fit {name}";
        public static string None(string id) => $"There's no fix {id} on top of this program.";
        public static string Lost(string id) => $"What was kept of the fix {id} isn't there or isn't the same anymore. Take it out and add it again.";
        public static string NowIn(List<Fix> fixes) => $"{string.Join(" and ", fixes.Select(f => f.Called))} {(fixes.Count == 1 ? "is a part" : "are parts")} of it now, so you don't need {(fixes.Count == 1 ? "that fix" : "those fixes")} on top anymore.";
        public static string Added(string id) => $"{id} goes in with the next build.";
        public static string Out(string id) => $"{id} is out with the next build.";
        public static string With(int count) => count == 1 ? "with a fix on top" : $"with {count} fixes on top";
        public static string FirstAdd(string name) => $"This is a link to a change for {name}. Once the program is in your library, SourceBK shows you what it does, and you decide.";
    }

    // ---- Projects that are only watched ----

    public static class Watching
    {
        public const string Title = "Watch list", About = "Hear about new releases of projects without installing them. Nothing of them is downloaded.", Box = "Link to a project", Watch = "Watch it", Only = "Only watch it", Stop = "Stop watching", AddIt = "Add to the library", Seen = "Mark as seen", None = "You aren't watching anything yet.",
            NoVersions = "A zip, a file or a folder has no releases to hear about. Paste the link of the project itself.", OnlyWatched = "It's on your watch list. Open SourceBK to add it to your library.", Gone = "The project is gone from the internet.", New = "New", NoReleases = "No releases yet, SourceBK tells you about the first one", Open = "Open the watch list",
            NoLink = "Paste the link of a project, such as https://github.com/tildearrow/furnace.", Empty = "Paste a link here, or choose \"Only watch it\" when you look at a project.", Looking = "Asking the project...";
        public static string HaveIt(string name) => $"{name} is in your library, so you hear about it anyway.";
        public static string Out(string version, string? when) => when == null ? $"Its newest release is {version}" : $"{version} is out, SourceBK noticed {when}";
        public static string Watches(string name) => $"You'll hear about new releases of {name}.";
        public static string Stopped(string name) => $"{name} isn't on your watch list anymore.";
        public static string Count(int news) => news == 1 ? "One of the projects you watch has a new release." : $"{news} of the projects you watch have new releases.";
    }

    public static class Source
    {
        public const string OtherPc = "This is on another computer. Copy it to this PC first.",
            Unreadable = "SourceBK can open zip and tar.gz files, but not this kind. Unpack it and pick the folder instead.", UnreadableLink = "SourceBK can open zip and tar.gz files, but not this kind. Many projects offer both.",
            WholeDrive = "That's a whole drive or everything of yours. Pick the folder of one project.", OwnFolder = "That's SourceBK's own folder.", EmptyFolder = "There are no files in this folder.",
            TooMany = "There are more than 300,000 files in this folder. Pick the folder of one project.", FetchFirst = "The source has to be fetched first.", LeadsToPage = "This link leads to a page, not to a file. Copy the address of the download itself.",
            UnknownLink = "SourceBK can't read this kind of link yet.";
        public static string SaysNothing(string name) => $"{name} doesn't say how a project is built. Pick the project's folder, or a zip of it.";
        public static string No(string path) => $"There's no {path}.";
        public static string Gone(string place) => $"{place} isn't there anymore.";
        public static string CouldntRead(string why) => $"SourceBK couldn't read this folder. {why}";
        public static string CouldntCopy(string place, string why) => $"SourceBK couldn't copy {place}. {why}";

        // Git
        public static string NoBranch(string name) => $"The project doesn't have a branch called {name} anymore.";
        public const string NoCode = "There's no code in this project yet.", GitList = "Git couldn't list the project's files.", GitStart = "Git couldn't start here. The log has the details.";
        public static string NoVersions(string host) => $"{host} didn't show any versions. Check that the link is right, that the project is public, and that you're online.";
        public static string CouldntLook(string host, IEnumerable<string> said) => $"Couldn't look at the project on {host}{(said.Any() ? $": {string.Join(' ', said)}" : ".")}";
        public static string CouldntDownload(string host) => $"Couldn't download the source from {host}.";
        public static string BadName(string file) => $"This project has a file whose name Windows doesn't allow, so it can't be built here: {file}";

        // Zips
        public const string LeadsOut = "This archive tries to put files outside its folder, so it wasn't used.", NoRoom = "There isn't enough room on this drive for what's in this archive.",
            Password = "This zip has a password. Unpack it and pick the folder instead.", EmptyArchive = "There's nothing in this archive.";
        public static string CouldntUnpack(string why) => $"This archive can't be unpacked. {why}";

        // While it happens
        public const string NotWhole = "The source on this PC isn't whole anymore. Downloading it again.", FromHere = "Using the source on this PC", Looking = "Looking at the project", LookingFolder = "Looking at the folder", CopyingFolder = "Copying the folder", CopyingFile = "Copying the file", Unpacking = "Unpacking", Downloading = "Downloading the source", DownloadingCode = "Downloading the newest code";
        public static string DownloadingOf(string version) => $"Downloading the source of {version}";
        public static string Parts(int done, int all) => $"{done} of {all} parts";
    }

    public static class Download
    {
        public static string TooLarge(string url) => $"{url} is larger than it should be.";
        public static string Couldnt(string host, string why) => $"Couldn't download from {host}: {why}";
        public static string NotSafe(string host) => $"{host} sent the download somewhere without https.";
        public static string TooOften(string host) => $"{host} only answers so many questions in an hour from one PC. Try again later.";
        public static string NoSize(string host) => $"{host} doesn't say how big the file is.";
        public const string ClosedEarly = "the connection closed early.", WentQuiet = "the connection went quiet.", WholeFile = "The server sent the whole file instead of a part.", LeadsOut = "The download tries to write outside its folder.",
            Over8 = "This file is larger than 8 GB. That's too much for source code.";
        public static string NotInThere(string name) => $"{name} isn't in the download anymore.";
        public static string WrongFile(string name) => $"{name} isn't the file it should be, so it wasn't used.";
        public static string WrongDownload(string name) => $"The download of {name} isn't the file it should be, so it wasn't used.";
        public static string CouldntUnpack(string name, string why) => $"Couldn't unpack {name}: {why}";
        public static string Far(long done, long? all) => all == null ? $"{done >> 20} MB" : $"{done >> 20} of {Math.Max(1, all.Value >> 20)} MB";
        public static string CouldntClear(string folder) => $"Couldn't clear {folder}. Close anything using it and try again.";
        public static string Outside(string file) => $"{file} would end up outside its folder.";
    }

    // ---- Recipes, and working out how to build something ----

    public static class Recipe
    {
        public const string Newer = "This recipe was made for a newer SourceBK.", NoName = "This recipe has no usable name.", NoSource = "This recipe's source isn't an https link.", NoSteps = "This recipe has no build steps.",
            NotSafe = "This recipe downloads something without https.", EmptyFile = "The file is empty.", EmptyStep = "The recipe has an empty step.", StepOutside = "The recipe has a step that runs outside the program's own folder.",
            TakesOutside = "The recipe tries to take files from outside its own folder.", PutsOutside = "The recipe tries to put files outside its own folder.";
        public static string BadKey(string key) => $"\"{key}\" can't be used as a name in a recipe.";
        public static string BadType(string extension) => $"\"{extension}\" isn't a file type.";
        public const string BadSettings = "This recipe changes more than the place for the program's settings.";
        public static string BadSite(string site) => $"\"{site}\" isn't the name of one site, such as example.com.";
        public static string NoStepsFor(string system) => $"This recipe has no build steps for {system}.";
        public static string PathOutside(string path) => $"\"{path}\" points outside the program's own folder.";
        public static string Mistake(long line) => $"This file isn't readable: line {line} has a mistake.";
        public static string BadVersion(string version) => $"\"{version}\" isn't a version.";
        public static string NotHere(string name) => $"{name}'s recipe can't be built on this computer yet.";
        public static string Starts(string exe) => $"The recipe starts {exe}, which isn't part of the build.";
        public static string OpenQuote(string command) => $"A quote isn't closed in: {command}";
        public static string Undefined(string name) => $"The recipe uses {name}, which nothing defines.";
        public static string OwnLicense => "Its own. See its license file.";
        public const string PublicDomain = "Public domain";
        public static string Unrecognized(string name, IEnumerable<string> looked) => $"SourceBK doesn't recognize how {name} is built. It looked for {All(looked)}.";
    }

    // ---- Building ----

    /// <summary>The finished program that a project's makers publish.</summary>
    public static class Makers
    {
        public const string How = "You get", Build = "Your own build", Take = "Its makers' download", File = "Which file", Mark = "not built here", Mark0 = "Not built here", Mark1 = "These are the versions that its makers publish as a finished program. To pick from its source code, choose your own build under Build.", Get = "Get",
            BuildAbout = "Built on this PC from its source code.",
            TakeAbout = "Not built here. With this, you trust the PC of its makers, and not only their code. SourceBK compares it with the fingerprint that was published, scans it and starts it once in the sandbox.",
            CantBuildAbout = "SourceBK can't build this project, but its makers publish a finished program. You can have that one.",
            OnlyInstaller = "Its makers only publish an installer. That puts files where SourceBK can't look after them, so it can't take that one.",
            Nothing = "Its makers don't publish a finished program that SourceBK can take.", Looking = "Looking what its makers publish...",
            FileAbout = "SourceBK goes by the names of the files. If this is the wrong one, pick another.",
            Switch = "Take this one", SwitchBack = "Build it here again", Changed = "The version you have stays until the other one is in.",
            Proven = "Matches its fingerprint", NotProven = "Nobody published a fingerprint", Asks = "Windows can ask before it opens the first time, as with any download.";
        public const string Download = "Download it", Again = "Get it again", AgainAbout = "From the download that's kept on this PC.", NoSize = "Nobody says how large it is.";
        public static string Size(string size) => $"{size} to download";
        public static string Getting(string name) => $"Getting {name}";
        public static string NotHere(string name) => $"{name} isn't downloaded yet";
        public static string Downloaded(string? looked, string when) => $"{(looked == null ? "" : $"Checked {looked}. ")}Downloaded from its makers {when}.";
        public const string FromMakers = "It's the download of its makers, not built on this PC.";
        public static string From(string file) => $"This version is {file} from its makers. It wasn't built on this PC, so nobody can say from which code it was made.";
        public static string None(string name) => $"The makers of {name} don't publish a finished program that SourceBK can take.";
        public static string NotFor(string name) => $"There's no finished {name} for this PC anymore.";
        public static string NoSense(string site) => $"SourceBK can't read what {site} says about this project's downloads.";
        public static string WrongFile(string file) => $"{file} isn't the file that was published, so it wasn't used.";
        public static string NoProgram(string file) => $"There's no program for Windows in {file}.";
        public static string IsInstaller(string file) => $"{file} is an installer. That puts files where SourceBK can't look after them, so it wasn't used.";
        public static string CantBuild(string name) => $"SourceBK doesn't know how to build {name}.";
        public static string NoFile(string name) => $"There's no {name} among the files that its makers publish for this PC.";
        public static string Added(string name, string id) => $"Added {name}. Get it with: sourcebk build {id}";
        public static string Now(string name, bool makers) => makers ? $"{name} comes from its makers from now on." : $"{name} is built on this PC from now on.";
        public static string Offer(string version, string file, string size) => $"{version,-14} {file}  ({size})";
    }

    public static class Build
    {
        // While it happens
        public const string GettingReady = "Getting ready", DownloadingParts = "Downloading parts", FindingLibraries = "Looking for missing libraries";
        public static string Building(string name) => $"Building {name}";
        public static string WorkingOut(string name) => $"Working out how to build {name}";
        public static string Collecting(string name) => $"Collecting {name}";
        public static string Testing(string name) => $"Testing {name}";
        public static string Scanning(string name) => $"Scanning {name}";
        public static string Downloading(string name) => $"Downloading {name}";
        public static string Step(int step, int all) => $"Step {step} of {all}";
        public static string Pieces(int done, int all) => $"{done:N0} of {all:N0} pieces";

        // What can go wrong
        public const string BuildFirst = "There's no source here yet. Build it once first.", GoesOn = "Unplugged or allowed. Going on.";
        public static string StandsStill(string drives) => $"Standing still while {drives} is plugged in. Windows can't lock the files there.";
        public static string DriveIn(string drives) => $"Stopped because {drives} is plugged in. Windows can't lock the files there.";
        public static string NeedsFolder(string folder) => $"The build needs the folder {folder}, which isn't there.";
        public static string NeedsFile(string file) => $"The build needs {file}, which isn't there.";
        public static string NeedsTool(string tool) => $"The build needs {tool}, which none of its tools include.";
        public static string Failed(string name, string step, string reason, string lacking) => $"{name} didn't build. It stopped at: {step}{(reason.Length > 0 ? $"\nIt says: {reason}" : "")}{(lacking.Length > 0 ? $"\n{lacking}" : "")}";
        public static string Lacking(string part, bool folder) => $"Parts of the project are missing, such as {part}. {(folder ? "In the folder, \"git submodule update --init --recursive\" gets them." : "Zips often leave them out. A link to the project itself gets them.")}";
        public const string NoSpace = "Building needs at least 2 GB of free space on this drive.", LinkOutside = "A tool asks for a link outside the build folder.", NoResult = "The steps ran without an error, but there's no finished program in the result.",
            NoLink = "Windows couldn't prepare a tool for the sandbox.";
        public static string BadValue(string file) => $"{file} doesn't hold what the recipe expects.";
        public static string NoFingerprint(string name, string version) => $"This version needs {name} {version}, and the recipe doesn't know its fingerprint yet.";
        public static string WrongDownload(string name) => $"The download of {name} isn't the file it should be, so nothing was built.";
        public static string NoScreen(string program) => $"Windows ended {program} before it could begin (0xC0000142). If a browser or a similar program is open, close it and try again.";
        public static string EndedWith(int code) => $"It ended with {(code is > -1000 and < 1000 ? $"{code}" : $"0x{(uint)code:X8}")}.";
        public static string PartsSoFar(int now, int all) => $"{now} of {all}";
        public const string NoLock = "This project doesn't say which versions of its parts it needs. It has no Cargo.lock.";
        public static string OddPart(string name, string from) => $"The project gets a part called {name} from somewhere that SourceBK doesn't know: {from}";
        public static string PartsFailed(string step) => $"Downloading the project's parts failed at: {step}";
        public static string NotMade(string file) => $"The build finished without making {file}.";
        public static string OtherKeeper(string version, string? was, string now) => $"This project was kept by {was} and is kept by {now} now, so {version} wasn't built.";
        public static string Swapped(string folder) => $"This project swapped its folder \"{folder}\" for a link to another place on this PC. Honest builds don't do that, so SourceBK stopped it. What the link leads to wasn't touched.";
        public static string LeadsAway(string what) => $"This project made {what} a link to another place on this PC, so nothing was taken from there.";
        public static string NotIncluded(IEnumerable<string> missing) => $"The build used something that's installed on this PC but not part of the program, so it wouldn't start: {All(missing)}. The recipe has to leave that out or bring it along.";
        public static string Starting(string name) => $"Starting {name} once";
        public static string WontStay(string name, string code) => $"{name} was built, but it closes right after it starts, with {code}. So it wasn't installed.";
        public static string NotAllowed(string name) => $"Windows doesn't allow {name} to start. That's usually Smart App Control, which blocks programs without a signature.";
        public static string FailedTest(string name) => $"{name} was built but failed its test, so it wasn't installed.";
        public static string Defender(string name) => $"Windows Defender objects to {name}, so it wasn't installed. The log names the file.";

        // What it doesn't do without asking
        public static string Moved(string version) => $"{version} was changed after it came out, so it wasn't built.";
        public static string OtherSteps(string version) => $"{version} would be built in another way than what you've seen, so it wasn't.";
        public static string OtherSites(string name, IReadOnlyList<string> sites) => $"{name} didn't build. It wanted to download from {All(sites)}, and packages don't come from there.";
        public static string OtherScripts(string version) => $"In {version}, other scripts of its parts want to run than the ones you allowed.";

        // Starting programs, and the sandbox
        public static string CouldntStart(string exe, string why) => $"Couldn't start {exe}: {why}";
        public static string NoSandbox(int code) => $"Windows couldn't create a sandbox (0x{code:X8}).";
        public static string Characters(string exe) => $"A step passes special characters to {exe}.";
        public static string Windows(string what, string why) => $"Windows couldn't {what}: {why}";
        public const string PrepareOutput = "prepare output", PrepareStart = "prepare the start", PrepareLeash = "prepare the leash", AllowInternet = "allow the internet", PrepareSandbox = "prepare the sandbox", PrepareScreen = "prepare a screen for it";
    }

    public static class Tools
    {
        public const string Compiler = "the compiler";
        public static string Unknown(string key) => $"This recipe needs \"{key}\", which this SourceBK doesn't know.";
        public static string Several(string name, string? size) => $"{name} aren't installed. They're a download of {size}.";
        public static string NotInstalled(string name) => $"{name} isn't installed.";
        public static string None(string name) => $"There's no {name} for this computer.";
        public static string Checking(string name) => $"Checking {name}";
        public static string Preparing(string name) => $"Preparing {name}";
        public static string Getting(string name) => $"Getting {name}";
        public static string Unpacking(string name) => $"Unpacking {name}";
        public static string Changed(string name) => $"{name} was changed since it was put here. Getting a clean copy";
        public static string Libraries(string name) => $"Getting libraries from {name}";
        public static string Unexpected(string file) => $"{file} isn't the program SourceBK expected.";
        public static string Missing(string name) => $"{name} is missing from SourceBK. Install SourceBK again.";
        public static string CouldntUnpack(string name) => $"{name} couldn't be unpacked.";
        public static string ByHand(string name) => $"SourceBK can't install {name} by itself on this PC. Get \"Build Tools for Visual Studio 2022\" from visualstudio.microsoft.com, and pick \"Desktop development with C++\".";
        public static string NotYet(string name) => $"{name} aren't installed yet. If Windows asks for a restart, do that first and try again.";
        public const string NoMsys2 = "MSYS2 couldn't be set up.";
        public static string NoPackages(string why) => $"MSYS2 couldn't get what this program needs: {why}.";
    }

    // ---- SourceBK itself ----

    public static class Self
    {
        public const string NotSigned = "An update for SourceBK isn't signed the way it should be, so it was ignored.", Unreadable = "The update for SourceBK can't be read.", Getting = "Getting the new SourceBK",
            WrongDownload = "The download of the new SourceBK isn't the file it should be, so it wasn't used.", WrongKey = "The key or its password is wrong.",
            OtherKey = "This isn't the key that SourceBK trusts, so nobody's copy would take this release.";
        public static string NoVersion(string file) => $"{file} doesn't say which version it is. Is it SourceBK's installer?";
    }

    // ---- The command ----

    public static class Command
    {
        public static string SeeFix(string id, string link) => $"The link leads to a change that isn't in it yet. Once it's built, this shows what that does: sourcebk fix {id} {link}";
        public static string AddFix(string id, string link, string print) => $"To put exactly this on top: sourcebk fix {id} {link} {print}";
        public static string BuildFixes(string id) => $"Build it with: sourcebk build {id} again";
        public static string Metered(string name) => $"{name} is out, but this connection is metered. To get it anyway, name the program.";
        public const string Help = """
            sourcebk add <source> [version]            Adds a program to the library. The version can be "code" for its
                                                       newest code, a branch, a commit, or the link of one. "portable",
                                                       "try" or "zip" after it says how to install it, and "download"
                                                       takes the finished program of its makers, not one built here.
            sourcebk makers <program or source> [what] Shows what its makers publish as a finished program. "on" takes that
                                                       instead of building it here, the name of a file takes that one, and
                                                       "off" builds it here again.
            sourcebk steps <source>                    Shows how a program would be built
                                                       A source is a link to a project, a link to a zip or tar.gz, a zip,
                                                       tar.gz or folder on this PC, a name, or a recipe file.
            sourcebk steps <program> own <file>        Builds it with steps of your own from now on: what "steps" shows, saved
                                                       to a file and changed. "reset" instead goes back.
            sourcebk report <program>                  Where its last build failed, as a short text without your name or folders
            sourcebk look <source>                     Shows what stands out about where a program comes from
            sourcebk build <program> [version]         Builds and installs it. The version "code" or a branch follows its
                                                       newest code from now on, and "releases" its releases again.
                                                       "again" builds the one that's there once more, from the source
                                                       on this PC. That works without the internet.
            sourcebk beside <program> <version> [name] Builds another version next to the one that's there
            sourcebk branches <program>                Shows the branches of its project
            sourcebk install <program> <how>           Makes it "portable", or "normal" again
            sourcebk zip <program> [folder]            Packs it for another PC, into your downloads or that folder
            sourcebk update [program]                  Looks for new versions and builds them
            sourcebk fix <program> [link]              Shows what a pull request or a commit changes, and how to put exactly
                                                       that on top of the version you have. Without a link, the fixes there
                                                       are. "out" with a number leaves one out again.
            sourcebk watch [project]                   Hear about the releases of a project without having it. "look" asks all
                                                       of them, and "stop" with a name ends it. Alone, it shows the list.
            sourcebk history [program]                 What SourceBK changed on this PC, and when. "undo" with the number in
                                                       front takes the shortcuts, file types and commands of that back, and
                                                       "clear" empties the list.
            sourcebk list                              Shows the library
            sourcebk versions <program> [here]         Shows every version that can be built. With "here", only the ones
                                                       that need no internet.
            sourcebk agree <program>                   Says yes to what SourceBK asked about a version, and builds it
            sourcebk back <program>                    Goes back to the version before. If the one in use keeps closing,
                                                       it isn't offered again, but the next one is.
            sourcebk point <program> <source> [anew]   Has it come from another address from now on, for a project that
                                                       moved. With "anew", the build steps are worked out again.
                                                       "back" instead of a source takes that back.
            sourcebk move <program> <drive>            Moves it to another drive, and with "back" into the library again
            sourcebk kind <program> [what]             Shows what it is, or changes that to "app", "command", "files",
                                                       "web app", "extension", "add-on" or "font". "original" is what SourceBK
                                                       found. Commands work in every terminal.
            sourcebk open-with <program> [other]       Which program opens it, if what was built needs another one. With a
                                                       program's file or the name of one from your library, that one does from
                                                       now on, for all files of this kind.
            sourcebk plugins                           The plugins, and which are on. "on", "off", "remove" and "back" with a
                                                       name change that. "look" and "add" with a folder or a zip show what's in
                                                       one and add it.
            sourcebk projects [project] [what]         What you're making, and the programs it needs. "add <folder>" adds a folder
                                                       of yours. After a project's name, "use <program>" puts a program on its
                                                       list in the version that's installed, with "newer" also any newer one,
                                                       and "drop <program>" takes it off. "get" shows where the missing ones are
                                                       from, "get add" adds them, and "remove" takes the project out again.
            sourcebk collections [name] [what]         Your own groups of programs. "add <program>" and "drop <program>"
                                                       change what's in one, and "delete" takes it away.
            sourcebk web <program> [what]              Where a web app is in your browser. "close" closes it, "alone" keeps it
                                                       off the internet, and "online" lets it in again.
            sourcebk places <add-on>                   Shows where it goes. "add <folder>" and "remove <folder>" change that,
                                                       and "replace <folder>" also if there's one that SourceBK didn't put there.
            sourcebk category <program> [names]        Shows what it's for, or sets it: "Games,3D". "original" is what its
                                                       project says. "tags" does the same with its tags.
            sourcebk known [program]                   Compares your programs with the public list of known security
                                                       problems. With a program, that you know about its problems.
            sourcebk lock <program> [what]             Locks it in, so that it only gets to its own files. "add <folder>"
                                                       lets it into one of yours, "online" into the internet, and "off"
                                                       lets it out again.
            sourcebk news <program>                    Shows what's new in the version that's out
            sourcebk skip <program> [off]              Doesn't offer the version that's out now. The next one is offered
                                                       again. With "off", this one is, too.
            sourcebk open <program> [anyway]           Opens it. If its files aren't what was installed, only with "anyway".
            sourcebk repair <program>                  Puts files right that aren't what was installed
            sourcebk sites <program>                   Which sites its builds may download from. "allow example.com" adds
                                                       one, "forbid example.com" takes it back
            sourcebk swap <program> [file] [yours]     Puts your own file in place of one of the program's. "original" takes
                                                       that back. Without your file, it shows which ones there are.
            sourcebk edit <program> [file] [yours]     Gives you a file of its source code to change, or puts yours in its
                                                       place. It goes in with the next build. "original" takes that back.
                                                       "sort" instead of a file opens changes that don't fit a new version.
            sourcebk icon <program> <file.ico>         Gives it your own icon. With "original" instead of a file, it gets
                                                       its first one back.
            sourcebk settings <program>                Shows which of its settings are saved. "save" saves them now, and
                                                       "restore <backup>" puts them back.
            sourcebk remove <program> [keep]           Uninstalls it. With "keep", your choices for it, your icon and the
                                                       copies of its settings stay, in case you add it again.
            sourcebk space                             Shows what everything takes up. "clear [program]" clears build files,
                                                       "remove <tool>" removes a tool, and "limit <GB>" sets how much
                                                       room SourceBK may take. 0 is no limit.
            sourcebk allow [drive]                     Lets builds run while a drive is plugged in that Windows can't lock,
                                                       such as most USB sticks. With "off" after it, not anymore.
            sourcebk export <file> [settings]          Saves your library to a file for another PC. With "settings", the
                                                       programs' own settings are in it, too. Then keep it to yourself.
            sourcebk import <file> [add]               Shows what's in such a file. With "add", it goes into your library.
            sourcebk recipes                           Shows the programs SourceBK has a recipe for
            sourcebk check                             What the background check does: builds what's new
            sourcebk inside <program> "<command>"      Runs a command in a program's sandbox, for working on a recipe

            For making releases of SourceBK itself:
            sourcebk release [installer]               Signs the newest installer in your downloads and opens GitHub's
                                                       page for it. You only drag three files and publish.
            sourcebk key <file>                        Makes a signing key
            sourcebk sign <installer> <version> <key>  Signs an installer
            """;
        public const string StepsHow = "Write \"own\" and a file, or \"reset\".";
        public static string NoReport(string name) => $"The last build of {name} didn't fail.";

        public const string Missing = "Something is missing. Run sourcebk without anything to see how it works.", NoRecipe = "There's no recipe with that name, and it isn't a link to a project.", Stopped = "Stopped.",
            NotBuilt = "not built", NotInstalled = "isn't installed", UpdateReady = "update ready", KeepsClosing = "keeps closing", ProjectGone = "project gone", NotHere = "(not on this computer yet)";
        public static string Error(string why) => $"Error: {why}";
        public static string Warning(string what) => $"Note: {what}";
        public static string ToBring(string file) => $"To add them: sourcebk import \"{file}\" add";
        public static string NoWord(string text) => $"\"{text}\" isn't one of the words that can go here.";
        public static string NoNumber(string text) => $"\"{text}\" isn't a number of GB.";
        public static string NoDrive(string letter) => $"Windows can lock the files on {letter}, or it isn't there.";
        public static string Allowed(string drive) => $"{drive}: builds run while it's plugged in, and could read and change what's there";
        public static string NotAllowed(string drive) => $"{drive}: nothing is built while it's plugged in";
        public const string NoDrives = "Windows can lock the files on every drive that's plugged in.";
        public static string OtherKeeper(string? was, string? now) => $"It was kept by {was} before, and is kept by {now} now.";
        public static string WorkedOut(string? type, string source) => $"There's no recipe for this. SourceBK worked the steps out by itself and took it for {type}. That may be wrong. To see them: sourcebk steps {(source.Contains(' ') ? $"\"{source}\"" : source)}";
        public static string Added(string name, string id) => $"Added {name}. Build it with: sourcebk build {id}";
        public static string NoEarlier(string name) => $"There's no earlier {name} to go back to.";
        public static string NoProgram(string id) => $"There's no {id} in the library.";
        public static string UpToDate(string version) => $"{version} is up to date";
        public static string Installed(string name) => $"{name} is installed.";
        public static string Current(string name) => $"{name} is up to date.";
        public static string Ready(string name, string program) => $"{name} is ready. It goes in once {program} is closed.";
        public static string Removed(string name, string? left) => $"Removed {name}.{(left == null ? "" : $" What you or the program saved in its folder is still in {left}")}";
        public static string Ended(int code) => $"It ended with code {code} (0x{code:X8})";

        // What it asks about
        public const string Nothing = "There's nothing to agree to.", New = "New:", Gone = "Not anymore:";
        public static string MovedTo(string id) => $"It points to {id} now. That can be a quick correction by its makers, or a sign that someone took over the project.";
        public static string Scripts(string step) => $"These parts of it bring scripts of their own, which SourceBK didn't run: {step}";
        public static string Agree(string id) => $"To go ahead anyway: sourcebk agree {id}";

        public static string OwnIcon(string name) => $"{name} has your icon now.";
        public static string OriginalIcon(string name) => $"{name} has its original icon again.";

        // A release
        public const string NoInstaller = "There's no SourceBK-Setup.exe in your downloads. Download it first, or say where it is.", WhereKey = "Where is your key file? You can drag it into this window: ", TryAgain = "The key or its password is wrong. Try again.";
        public static string Signing(string file, string version) => $"Signing SourceBK {version} from {file}";
        public static string Packed(string folder, string page) => $"""
            Done. The three files are in {folder}

            1. On GitHub's page, drag those three files into the box "Attach binaries".
            2. Press "Publish release".

            If the page didn't open: {page}
            """;

        // The signing key
        public const string Password = "Password for the key: ", Again = "Once more: ", Short = "Use at least 12 characters.", Different = "Those weren't the same.", Upload = "Upload the installer, sourcebk.json and sourcebk.json.sig together.";
        public static string FileThere(string file) => $"{file} is already there.";
        public static string KeyMade(string file, string open) => $"The key is in {file}. Keep it and its password off GitHub.\nThis half belongs in SelfUpdate.cs:\n{open}";
    }
}
