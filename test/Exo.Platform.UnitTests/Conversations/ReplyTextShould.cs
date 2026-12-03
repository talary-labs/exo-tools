using Exo.Platform.Conversations;

namespace Exo.Platform.UnitTests.Conversations;

public sealed class ReplyTextShould
{
    [Theory]
    [InlineData("Done. Should the retry also cover Prod?")]
    [InlineData("Two options:\n1. Keep it?\n2. Drop it")]
    [InlineData("**Which one do you want?**")]
    public void FindAQuestion(string reply) => ReplyText.AsksAQuestion(reply).ShouldBeTrue();

    [Theory]
    [InlineData("Done in `3052d6e`.")]
    [InlineData("It uses `value ?? fallback` and `x?.y`.")]
    [InlineData("See https://dev.azure.com/org/_build?buildId=12 for the run.")]
    [InlineData("```csharp\nvar a = b ? c : d;\nreturn x?.y;\n```\nFixed.")]
    public void IgnoreQuestionMarksInCodeAndLinks(string reply) => ReplyText.AsksAQuestion(reply).ShouldBeFalse();
}
