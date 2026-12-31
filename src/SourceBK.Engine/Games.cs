using System.Diagnostics;

namespace SourceBK;

/// <summary>No program has been picked yet that plays games for this console.</summary>
public sealed class NoPlayer(string name, string file) : Problem(Lang.Games.NoPlayer(name, Games.Console(file)));

/// <summary>
/// Games that don't run by themselves: what was built is for a console, and an emulator plays it. The user picks one for each
/// console, on this PC or from the library.
/// </summary>
public static class Games
{
    static readonly Dictionary<string, string> Consoles = new(StringComparer.OrdinalIgnoreCase)
    {
        [".gb"] = "Game Boy", [".gbc"] = "Game Boy Color", [".gba"] = "Game Boy Advance", [".nes"] = "NES", [".sfc"] = "Super Nintendo", [".smc"] = "Super Nintendo", [".n64"] = "Nintendo 64", [".z64"] = "Nintendo 64",
        [".nds"] = "Nintendo DS", [".3dsx"] = "Nintendo 3DS", [".sms"] = "Master System", [".gg"] = "Game Gear", [".gen"] = "Mega Drive", [".pce"] = "PC Engine", [".a26"] = "Atari 2600", [".lnx"] = "Atari Lynx",
        [".ws"] = "WonderSwan", [".wsc"] = "WonderSwan Color", [".love"] = "LÖVE",
    };

    /// <summary>True for a game that needs another program to run.</summary>
    public static bool Rom(string? file) => file != null && Consoles.ContainsKey(Path.GetExtension(file));

    /// <summary>What it's for, as people call that.</summary>
    public static string Console(string file) => Consoles.GetValueOrDefault(Path.GetExtension(file), Path.GetExtension(file));

    /// <summary>The game among some files that's called most like the project. A game can come out in several forms, for older consoles or for testing.</summary>
    public static string? Best(IEnumerable<string> files, IReadOnlyList<string> names) =>
        files.Select(f => f.Replace('\\', '/')).Where(Rom).OrderByDescending(f => names.Max(n => Finder.Alike(Path.GetFileNameWithoutExtension(f), n)) - 2 * f.Count(c => c == '/') - (Finder.IsSide(Path.GetFileNameWithoutExtension(f)) ? 50 : 0)).ThenBy(f => f.Length).ThenBy(f => f, StringComparer.Ordinal).FirstOrDefault();
}

public sealed partial class Library
{
    const string FromLibrary = "library:";

    /// <summary>What plays this file: the program's path, and its place in the library if it's from there. Null if nobody has picked one, or it's gone.</summary>
    public (string Name, string? Path, string? Id)? Player(string file)
    {
        if (Settings.Players.GetValueOrDefault(Path.GetExtension(file).ToLowerInvariant()) is not { } chosen) return null;
        if (!chosen.StartsWith(FromLibrary, StringComparison.Ordinal)) return File.Exists(chosen) ? (Path.GetFileNameWithoutExtension(chosen), chosen, null) : null;
        return Find(chosen[FromLibrary.Length..], true) is { Installed: not null } there ? (there.Recipe.Name, null, there.Id) : null;
    }

    /// <summary>Has a program play all games for the same console as this file. "program" is a path, or null for none. "id" is one from the library.</summary>
    public void Plays(string file, string? program, string? id = null)
    {
        if (program != null && (!File.Exists(program) || OperatingSystem.IsWindows() && !Path.GetExtension(program).Equals(".exe", StringComparison.OrdinalIgnoreCase))) throw new Problem(Lang.Games.NotAProgram(program));
        if (id != null && Find(id, true) is null) throw new Problem(Lang.Library.Gone(id));
        Dictionary<string, string> players = new(Settings.Players);
        string kind = Path.GetExtension(file).ToLowerInvariant();
        if (program == null && id == null) players.Remove(kind); else players[kind] = id != null ? FromLibrary + id : Path.GetFullPath(program!);
        Settings = Settings with { Players = players };
    }

    /// <summary>Programs of the library that could play a game: any that opens a window and isn't a game itself.</summary>
    public IEnumerable<Entry> Players() => Programs().Where(p => p.Installed != null && p.Kind == Kinds.App && !Games.Rom(p.Exe));

    void Play(Entry game, bool sure)
    {
        if (Player(game.Exe!) is not { } player) throw new NoPlayer(game.Recipe.Name, game.Exe!);
        if (player.Id != null) Open(Find(player.Id)!, game.Exe, sure);
        else
            try { using (Process.Start(new ProcessStartInfo(player.Path!) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(game.Exe)!, Arguments = $"\"{game.Exe}\"" })) { } }
            catch (global::System.ComponentModel.Win32Exception ex) { throw new Problem(Lang.Library.CouldntOpen(player.Name, ex.Message)); }
        Change(game, c => c with { Opened = DateTimeOffset.UtcNow });
    }
}
