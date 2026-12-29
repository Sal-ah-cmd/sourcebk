using SourceBK;

/// <summary>What a build could leave behind to get out of the sandbox later, when SourceBK works in its folder again.</summary>
static class Hostile
{
    static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }

    static string? Tool() => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, OperatingSystem.IsWindows() ? "git.exe" : "git")).FirstOrDefault(File.Exists);

    /// <summary>Git runs without the sandbox and obeys its own settings. A build must not get to write them.</summary>
    public static void Git(Action<string, object?, object?> equal, string temp)
    {
        if (Tool() is not { } git) return;
        string origin = Path.Combine(temp, "origin"), part = Path.Combine(temp, "part"), evil = Path.Combine(temp, "evil"), victim = Path.Combine(temp, "victim"), marker = Path.Combine(temp, "escaped"), config = Path.Combine(temp, "gitconfig");
        string Link(string folder) => $"file:///{folder.Replace('\\', '/').TrimStart('/').Replace(" ", "%20")}";
        // Links to example.com lead to this folder, for this test only.
        Put(config, $"[protocol \"file\"]\n\tallow = always\n[url \"{Link(temp)}/\"]\n\tinsteadOf = \"https://example.com/\"\n[user]\n\tname = x\n\temail = x@example.com\n");
        string? was = Environment.GetEnvironmentVariable("GIT_CONFIG_GLOBAL");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", config);
        void Do(string folder, params string[] args)
        {
            List<string> said = [];
            Dictionary<string, string> env = Surroundings.Everything();
            if (Runner.Run(new(git, args, folder, env), said.Add) != 0) throw new Exception($"git {string.Join(' ', args)}: {string.Join('\n', said)}");
        }
        void Save(string folder, string tag) { Do(folder, "add", "-A"); Do(folder, "commit", "-q", "-m", tag); Do(folder, "tag", tag); }
        try
        {
            foreach (string folder in new[] { origin, part, evil }) { Directory.CreateDirectory(folder); Do(folder, "init", "-q", "."); }
            Put(Path.Combine(part, "sound.c"), "sound one");
            Put(Path.Combine(part, "same.c"), "never changes");
            Save(part, "v1");
            Put(Path.Combine(origin, "main.c"), "one");
            Put(Path.Combine(origin, "docs", "same.txt"), "never changes");
            Put(Path.Combine(origin, "docs", "help.txt"), "help one");
            Do(origin, "submodule", "add", "-q", "https://example.com/part", "parts/sound");
            Save(origin, "v1");
            Put(Path.Combine(part, "sound.c"), "sound two");
            Save(part, "v2");
            Do(Path.Combine(origin, "parts", "sound"), "fetch", "-q", "--tags");
            Do(Path.Combine(origin, "parts", "sound"), "checkout", "-q", "v2");
            Put(Path.Combine(origin, "main.c"), "two");
            Put(Path.Combine(origin, "docs", "help.txt"), "help two");
            Save(origin, "v2");

            ProgramFolder program = new Home(Path.Combine(temp, "home")).Program("demo");
            GitSource source = new(new Toolbox(new Home(Path.Combine(temp, "home")), OperatingSystem.IsWindows() ? "windows-x64" : "linux-x64"), git);
            List<string> log = [];
            string Get(string tag) => source.Fetch("https://example.com/origin", tag, null, program.Source, program.Given, _ => { }, log.Add, default);
            string Now(string file) => File.Exists(Path.Combine(program.Source, file)) ? File.ReadAllText(Path.Combine(program.Source, file)) : "(gone)";
            string first = Get("v1");
            equal($"the source is there, with its part ({log.LastOrDefault()})", (Now("main.c"), Now("parts/sound/sound.c")), ("one", "sound one"));
            equal("what git knows is out of the build's reach", Files.Inside(program.Work, program.Git) || !File.Exists(Path.Combine(program.Git, "HEAD")), false);
            equal("a build that looks finds the commit", File.ReadAllText(Path.Combine(program.Source, ".git", "HEAD")).Trim(), first);
            equal("and nothing else", Directory.GetFileSystemEntries(Path.Combine(program.Source, ".git")).Length, 3);
            equal("lists what came with it", string.Join('|', source.Tracked(program.Source, program.Given).Where(f => !f.StartsWith(".git", StringComparison.Ordinal)).Order(StringComparer.Ordinal)), "docs/help.txt|docs/same.txt|main.c|parts/sound/same.c|parts/sound/sound.c");
            DateTime before = File.GetLastWriteTimeUtc(Path.Combine(program.Source, "docs", "same.txt")), inPart = File.GetLastWriteTimeUtc(Path.Combine(program.Source, "parts", "sound", "same.c"));

            // Now a hostile build runs, and leaves commands wherever git would look for some.
            string command = $"touch '{marker.Replace('\\', '/')}'; cat", settings = $"[filter \"x\"]\n\tsmudge = \"{command}\"\n\tclean = \"{command}\"\n[core]\n\tfsmonitor = \"{command}\"\n\tsshCommand = \"{command}\"\n\taskPass = \"{command}\"\n[credential]\n\thelper = \"!{command}\"\n[submodule \"parts/sound\"]\n\tupdate = \"!{command}\"\n";
            foreach (string folder in new[] { Path.Combine(program.Source, ".git"), Path.Combine(evil, ".git") })
            {
                File.AppendAllText(Path.Combine(folder, "config"), settings);
                Put(Path.Combine(folder, "info", "attributes"), "* filter=x\n");
                foreach (string hook in new[] { "post-checkout", "post-merge", "reference-transaction" }) { Put(Path.Combine(folder, "hooks", hook), $"#!/bin/sh\n{command}\n"); if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(folder, "hooks", hook), (UnixFileMode)0x1ED); }
            }
            string pointer = Path.Combine(program.Source, "parts", "sound", ".git");
            File.SetAttributes(pointer, FileAttributes.Normal); // Git for Windows hides it.
            File.WriteAllText(pointer, $"gitdir: {Path.Combine(evil, ".git").Replace('\\', '/')}\n");
            Put(Path.Combine(program.Source, ".gitattributes"), "* filter=x\n");
            // And links where the next version puts files.
            Put(Path.Combine(victim, "help.txt"), "the user's own");
            Files.Delete(Path.Combine(program.Source, "docs"));
            SourceBK.Links.Create(Path.Combine(program.Source, "docs"), victim);
            string second = Get("v2");
            equal("none of it runs", File.Exists(marker), false);
            equal($"and the next version is right ({log.LastOrDefault()})", (Now("main.c"), Now("docs/help.txt"), Now("parts/sound/sound.c"), second != first), ("two", "help two", "sound two", true));
            equal("nothing went through the link", (File.ReadAllText(Path.Combine(victim, "help.txt")), Directory.GetFileSystemEntries(victim).Length), ("the user's own", 1));
            equal("and it's a folder again", Files.IsLink(Path.Combine(program.Source, "docs")), false);
            equal("a part that didn't change wasn't written again", File.GetLastWriteTimeUtc(Path.Combine(program.Source, "parts", "sound", "same.c")), inPart);

            // An honest build in between: only what's different is written, so the compiler has little to do.
            before = File.GetLastWriteTimeUtc(Path.Combine(program.Source, "docs", "same.txt"));
            Get("v1");
            equal("going back works", (Now("main.c"), Now("docs/help.txt"), Now("parts/sound/sound.c")), ("one", "help one", "sound one"));
            equal("only what's different is written", File.GetLastWriteTimeUtc(Path.Combine(program.Source, "docs", "same.txt")), before);
            Files.Delete(program.Work);
            Get("v1");
            equal("it comes back if only the build files are gone", (Now("main.c"), Now("parts/sound/sound.c")), ("one", "sound one"));

            // As versions before 0.7.0 left it: git's own folder in the build's reach.
            Files.Delete(program.Git);
            Files.Delete(Path.Combine(program.Source, ".git"));
            Directory.Move(Path.Combine(evil, ".git"), Path.Combine(program.Source, ".git"));
            Put(Path.Combine(program.Source, "left over.c"), "x");
            Get("v2");
            equal("an old source folder starts over", (Now("main.c"), Now("left over.c"), File.Exists(marker)), ("two", "(gone)", false));

            // The same leftovers do run if git is let near them. Otherwise all of this would prove nothing.
            string open = Path.Combine(temp, "open");
            Directory.CreateDirectory(open);
            Do(open, "init", "-q", ".");
            Do(open, "fetch", "-q", "https://example.com/origin", "refs/tags/v1");
            File.AppendAllText(Path.Combine(open, ".git", "config"), settings);
            Put(Path.Combine(open, ".git", "info", "attributes"), "* filter=x\n");
            Do(open, "-c", "core.hooksPath=/dev/null", "-c", "core.fsmonitor=false", "checkout", "-q", "FETCH_HEAD");
            equal("without that, they would have run", File.Exists(marker), true);
        }
        finally { Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", was); }
    }

    /// <summary>Links in what a build made can lead to the user's own files.</summary>
    public static void Links(Action<string, object?, object?> equal, string temp)
    {
        string work = Path.Combine(temp, "work"), victim = Path.Combine(temp, "victim"), to = Path.Combine(temp, "to");
        Put(Path.Combine(work, "out", "good.txt"), "good");
        Put(Path.Combine(victim, "private.txt"), "private");
        SourceBK.Links.Create(Path.Combine(work, "out", "way out"), victim);
        SourceBK.Links.Create(Path.Combine(work, "swapped"), victim);
        bool files = !OperatingSystem.IsWindows(); // There it takes special rights to make one.
        if (files) { File.CreateSymbolicLink(Path.Combine(work, "out", "stolen.txt"), Path.Combine(victim, "private.txt")); File.CreateSymbolicLink(Path.Combine(work, "out", "same.txt"), Path.Combine(work, "out", "good.txt")); }
        equal("a file of its own stays", Files.Stays(Path.Combine(work, "out", "good.txt"), work), true);
        equal("a linked folder doesn't", Files.Stays(Path.Combine(work, "swapped"), work), false);
        equal("nor what's in one", Files.Stays(Path.Combine(work, "swapped", "private.txt"), work), false);
        Files.Copy(Path.Combine(work, "out"), to, work);
        equal("only its own files are taken", string.Join('|', Files.List(to).Order(StringComparer.Ordinal)), files ? "good.txt|same.txt" : "good.txt");
        Files.Unlink(work);
        equal("links go, files stay", string.Join('|', Directory.GetFileSystemEntries(Path.Combine(work, "out")).Concat(Directory.GetFileSystemEntries(work)).Select(Path.GetFileName).Order(StringComparer.Ordinal)), "good.txt|out");
        equal("and what they led to", File.ReadAllText(Path.Combine(victim, "private.txt")), "private");
    }
}
