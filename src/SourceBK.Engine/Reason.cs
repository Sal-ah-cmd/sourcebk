using System.Text.RegularExpressions;

namespace SourceBK;

/// <summary>Listens to a build and remembers the first thing that went wrong. What comes after is mostly a consequence of it.</summary>
public sealed partial class Reason
{
    [GeneratedRegex(@"^CMake Error( at |:)")] private static partial Regex CMake();
    [GeneratedRegex(@"(^|[\s:(])(fatal )?error( [A-Z]+\d+)?\s*:|^\s*(⨯|npm error|SCRIPT ERROR:|scons: \*\*\*|\w*Error:)", RegexOptions.IgnoreCase)] private static partial Regex Plain();
    [GeneratedRegex(@"\bwarning\b|DeprecationWarning|^npm warn|-Werror", RegexOptions.IgnoreCase)] private static partial Regex Harmless();

    bool follows; // CMake says where first, and what in the lines after that.

    public string Text { get; private set; } = "";

    public void Hear(string line)
    {
        string text = line.Trim();
        if (follows)
        {
            if (text.Length == 0) { if (Text.Length > 0) follows = false; return; }
            if (!line.StartsWith(' ')) { follows = false; return; }
            Text = Cut(Text.Length == 0 ? text : $"{Text} {text}");
            return;
        }
        if (Text.Length > 0 || text.Length == 0) return;
        if (CMake().IsMatch(line)) follows = true;
        else if (Plain().IsMatch(text) && !Harmless().IsMatch(text)) Text = Cut(text);
    }

    static string Cut(string text) => text.Length <= 300 ? text : text[..297] + "...";
}
