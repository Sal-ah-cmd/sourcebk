namespace SourceBK;

/// <summary>An expected failure. The message can be shown to the user as it is.</summary>
public class Problem(string message) : Exception(message);

/// <summary>Windows can't start this program in a cage, whatever it does.</summary>
public sealed class NoCage(string message) : Problem(message)
{
    /// <summary>What Windows says if a program only works at one fixed place in memory. In a cage, it always picks another.</summary>
    public const int Fixed = 623;
}

/// <summary>A file that a newer SourceBK has written. This one neither uses it nor writes over it.</summary>
public sealed class TooNew() : Problem(Lang.Common.TooNew);

/// <summary>The program itself didn't build or didn't pass its check. Trying again changes nothing.</summary>
public sealed class BuildProblem(string message) : Problem(message);

/// <summary>It's the user's turn: something isn't the way it was when they agreed to it.</summary>
public sealed class Unanswered(Question question, string message) : Problem(message)
{
    public Question Question { get; } = question;
}

/// <summary>The folder with the whole library isn't there. A drive may be missing.</summary>
public sealed class Elsewhere(string folder) : Problem(Lang.Place.Gone(folder))
{
    public string Folder { get; } = folder;
}

/// <summary>Something has to be installed first.</summary>
public sealed class MissingTool(Tool tool, string message) : Problem(message)
{
    public Tool Tool { get; } = tool;
}
