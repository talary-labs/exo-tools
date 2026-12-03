using System.Text.RegularExpressions;

namespace Exo.Platform.Conversations;

/// <summary>Rules about the text of an agent's reply that every tool applies the same way.</summary>
public static partial class ReplyText
{
    /// <summary>What the agent is told when a reply that asks something tried to resolve its thread.</summary>
    public const string KeptOpen =
        "The thread stays open: the reply asks the developer something, and a resolved thread folds away on the page. Resolve it after they answer.";

    /// <summary>True when the reply asks the developer something; question marks in code and links do not count.</summary>
    public static bool AsksAQuestion(string markdown)
    {
        var prose = Links().Replace(InlineCode().Replace(CodeBlocks().Replace(markdown, ""), ""), "");
        return Question().IsMatch(prose);
    }

    [GeneratedRegex(@"```.*?```|~~~.*?~~~", RegexOptions.Singleline)]
    private static partial Regex CodeBlocks();

    [GeneratedRegex(@"`[^`\n]*`")]
    private static partial Regex InlineCode();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Links();

    [GeneratedRegex(@"\?(?=[\s)*_""']|$)", RegexOptions.Multiline)]
    private static partial Regex Question();
}
