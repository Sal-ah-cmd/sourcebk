namespace SourceBK;

/// <summary>An expected failure. The message can be shown to the user as it is.</summary>
public class Problem(string message) : Exception(message);

/// <summary>The program itself didn't build or didn't pass its check. Trying again changes nothing.</summary>
public sealed class BuildProblem(string message) : Problem(message);

/// <summary>It's the user's turn: something isn't the way it was when they agreed to it.</summary>
public sealed class Unanswered(Question question, string message) : Problem(message)
{
    public Question Question { get; } = question;
}

/// <summary>Something has to be installed first.</summary>
public sealed class MissingTool(Tool tool, string message) : Problem(message)
{
    public Tool Tool { get; } = tool;
}
