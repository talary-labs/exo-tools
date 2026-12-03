using System.CommandLine;
using System.Text;
using System.Text.RegularExpressions;
using ExoCode.Cli;
using ExoCode.UnitTests.Support;

namespace ExoCode.UnitTests.Cli;

public sealed partial class AgentSkillShould : IDisposable
{
    private static readonly string[] LoopTools =
        ["open_review", "wait_for_feedback", "reply_to_comment", "refresh_review", "close_review"];

    private readonly TempFolder temp = new();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    public void Dispose()
    {
        temp.Dispose();
        output.Dispose();
        error.Dispose();
    }

    [Fact]
    public void EmbedTheSkillExactlyAsInTheRepo() =>
        AgentSkill.ReadBytes().ShouldBe(File.ReadAllBytes(RepoSkillPath()));

    [Fact]
    public async Task PrintTheSkillAndNothingElse_WhenRunningExobranchSkill()
    {
        // Act
        var exitCode = await RunAsync("skill");

        // Assert
        exitCode.ShouldBe(0);
        output.ToString().ShouldBe(File.ReadAllText(RepoSkillPath(), Encoding.UTF8));
        error.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task WriteSkillMdIntoTheFolder_WhenAskedToInstall()
    {
        // Arrange
        var folder = temp.Combine("skills/exocode-review");

        // Act
        var exitCode = await RunAsync("skill", "--install", folder);

        // Assert
        exitCode.ShouldBe(0);
        File.ReadAllBytes(Path.Join(folder, "SKILL.md")).ShouldBe(File.ReadAllBytes(RepoSkillPath()));
    }

    [Fact]
    public void HaveFrontmatterThatClaudeCodeLoads()
    {
        var text = File.ReadAllText(RepoSkillPath());

        text.ShouldStartWith("---\ndescription: ");
    }

    [Fact]
    public void TakeItsCommandNameFromTheFolder_SoThePluginCommandIsExoCode()
    {
        var path = RepoSkillPath();

        Path.GetFileName(Path.GetDirectoryName(path)).ShouldBe("code");
        File.ReadAllText(path).ShouldNotContain("\nname:");
    }

    [Fact]
    public void StayAscii_SoNoConsoleCodePageCanChangeIt() =>
        File.ReadAllBytes(RepoSkillPath()).ShouldAllBe(value => value < 0x80);

    [Fact]
    public void NameEveryLoopToolInTheSkill()
    {
        var text = File.ReadAllText(RepoSkillPath());

        LoopTools.ShouldAllBe(tool => text.Contains($"`{tool}`"));
    }

    [Theory]
    [InlineData("## The live companion loop")]
    [InlineData("## The pre-merge loop")]
    public void NameEveryToolOfTheSkillsLoop_InTheServerInstructionsSummary(string heading)
    {
        // Arrange
        var loop = Section(File.ReadAllText(RepoSkillPath()), heading);
        var named = ToolName().Matches(loop).Select(match => match.Groups[1].Value).Distinct().ToList();

        // Assert
        named.ShouldNotBeEmpty();
        named.ShouldAllBe(tool => AgentSkill.LoopSummary.Contains(tool));
        AgentSkill.LoopSummary.ShouldContain("finished");
    }

    [Fact]
    public void DescribeBothLoops_InTheServerInstructions()
    {
        var summary = AgentSkill.LoopSummary;

        summary.ShouldContain("Live companion loop");
        summary.ShouldContain("Pre-merge loop");
        summary.ShouldContain("ends when feedback is waiting");
        summary.ShouldContain("watchCommand");
        summary.ShouldContain("commit only when the developer asks");
        summary.ShouldContain("Never push");
        LoopTools.ShouldAllBe(tool => summary.Contains(tool));
    }

    [Fact]
    public void TellTheAgentToRunTheWatcherAndNotToCommit_InTheLiveLoop()
    {
        var loop = Section(File.ReadAllText(RepoSkillPath()), "## The live companion loop");

        loop.ShouldContain("Run the `watchCommand`");
        loop.ShouldContain("background command");
        loop.ShouldContain("Do not commit unless the developer asks you to.");
    }

    [Theory]
    [InlineData("## The live companion loop")]
    [InlineData("## The pre-merge loop")]
    public void TellTheAgentToReportEachCommentInTheChat_AfterABatch(string heading)
    {
        var skill = File.ReadAllText(RepoSkillPath());

        Section(skill, heading).ShouldContain("Report the batch in the chat");
        var report = Section(skill, "## Reporting a batch");
        report.ShouldContain("one short line per comment");
        report.ShouldContain("need the developer's decision last");
        AgentSkill.LoopSummary.ShouldContain("one short line per comment");
    }

    [Fact]
    public void TellTheAgentToExplainCodeInExoCode_WheneverItDescribesCode()
    {
        var skill = File.ReadAllText(RepoSkillPath());
        var section = Section(skill, "## Explaining code");

        section.ShouldContain("Whenever you describe or walk through how code in the repo works, call `explain`");
        section.ShouldContain("Use it as often as it helps");
        section.ShouldContain("`title`");
        section.ShouldContain("`summary`");
        section.ShouldContain("`steps`");
        section.ShouldContain("`note`");
        section.ShouldContain("one line in the chat");
        section.ShouldContain("Do not repeat its text");
        Section(skill, "## Pointing at one place").ShouldContain("`point_at`");
        Section(skill, "## Pointing at one place").ShouldContain("`pointerLinkPattern`");
    }

    [Fact]
    public void LeaveOutTheOldNoteGuidance()
    {
        var skill = File.ReadAllText(RepoSkillPath());

        foreach (var text in (string[])[skill, AgentSkill.LoopSummary])
        {
            text.ShouldNotContain("Prefer plain links", Case.Insensitive);
            text.ShouldNotContain("few links per answer", Case.Insensitive);
            text.ShouldNotContain("never annotate", Case.Insensitive);
            text.ShouldNotContain("capped at 20", Case.Insensitive);
        }
    }

    [Fact]
    public void DescribeExplainingAndPointing_InTheServerInstructions()
    {
        var summary = AgentSkill.LoopSummary;

        summary.ShouldContain("whenever you describe or walk through code, call explain");
        summary.ShouldContain("as often as it helps");
        summary.ShouldContain("mention it in one chat line");
        summary.ShouldContain("point_at");
        summary.ShouldContain("pointerLinkPattern");
    }

    [Fact]
    public void NameLinesByWhetherThePageIsOpen()
    {
        var section = Section(File.ReadAllText(RepoSkillPath()), "## Showing code in the chat");

        section.ShouldContain("`pageOpen: true`: write plain text such as `src/Orders/OrderService.cs:40-52`, with no link.");
        section.ShouldContain("`pageOpen: false`: write a Markdown link");
        AgentSkill.LoopSummary.ShouldContain("When it is true, name lines as plain path:start-end text with no link");
    }

    [Fact]
    public void MakeExoCodeTheDefaultWayToShowCode()
    {
        var skill = File.ReadAllText(RepoSkillPath());
        var section = Section(skill, "## Showing code in the chat");

        skill.ShouldContain("Also use whenever you are about to show, explain or discuss specific lines of code");
        section.ShouldContain("Do this even when the developer");
        section.ShouldContain("call `open_review` with the absolute repo path");
        section.ShouldContain("`[src/Orders/OrderService.cs:40-52](link)`");
        section.ShouldContain("Paste code only when the developer asks for it");
        section.ShouldContain("Do not take the review over for this.");
    }

    [Fact]
    public void MakeExoCodeTheDefault_InTheServerInstructions()
    {
        var summary = AgentSkill.LoopSummary;

        summary.ShouldContain("ExoCode is the default way to show code");
        summary.ShouldContain("even when the developer did not mention ExoCode");
        summary.ShouldContain("[path:start-end](link)");
        summary.ShouldContain("Never take over another session's branch just to show code");
    }

    [Fact]
    public void TellTheAgentToCloseTheReview_OnceTheDeveloperFinished()
    {
        var skill = File.ReadAllText(RepoSkillPath());

        foreach (var loop in (string[])["## The live companion loop", "## The pre-merge loop"])
        {
            var section = Section(skill, loop);
            section.ShouldContain("On `finished`: stop the");
            section.ShouldContain("call `close_review`");
            section.ShouldContain("If the result has `finished: true`");
        }

        AgentSkill.LoopSummary.ShouldContain("after the replies to feedback with finished: true");
        AgentSkill.LoopSummary.ShouldContain("Call close_review only when the developer finished the review or asks you to.");
    }

    [Fact]
    public void LeaveTheModeOut_InBothLoops()
    {
        var skill = Encoding.UTF8.GetString(AgentSkill.ReadBytes());

        foreach (var loop in (string[])["## The live companion loop", "## The pre-merge loop"])
        {
            var section = Section(skill, loop);
            section.ShouldContain("Leave `mode` out");
            section.ShouldNotContain("mode: \"committed\"");
        }

        Section(skill, "## The pre-merge loop").ShouldContain("a branch just to use as the base");
        AgentSkill.LoopSummary.ShouldContain("In both loops leave mode out");
        AgentSkill.LoopSummary.ShouldNotContain("mode 'committed'");
    }

    [Fact]
    public void KeepSomeoneElsesPullRequestReadOnly()
    {
        var section = Section(File.ReadAllText(RepoSkillPath()), "## Reviewing someone else's pull request");

        section.ShouldContain("`git fetch origin <branch>:<branch>`");
        section.ShouldContain("never change, commit or push code");
        section.ShouldContain("leave the thread open");
        section.ShouldContain("Post to the pull request only when the developer asks");
        AgentSkill.LoopSummary.ShouldContain("Someone else's pull request: the repo is read only.");
        AgentSkill.LoopSummary.ShouldContain("then call explain with a summary of what the pull request changes and why");
        AgentSkill.LoopSummary.ShouldContain("only the comments the developer asks you to post");
    }

    [Fact]
    public void TellTheAgentToCompleteTheReview_WithTheChosenOutcome()
    {
        var skill = File.ReadAllText(RepoSkillPath());

        foreach (var loop in (string[])["## The live companion loop", "## The pre-merge loop"])
        {
            var section = Section(skill, loop);
            section.ShouldContain("If it has `reviewOutcome`");
            section.ShouldContain("Every one of these comes with `nextSteps`");
        }

        var finishing = Section(skill, "## Finishing a review of someone else's pull request");
        finishing.ShouldContain("a skill that tracks pull request reviews");
        finishing.ShouldContain("Report one line per step");
        finishing.ShouldContain("give its message and stop");
        AgentSkill.LoopSummary.ShouldContain("When it has reviewOutcome");
        AgentSkill.LoopSummary.ShouldContain("complete the review the way the developer's team does (a skill that tracks pull request reviews");
        AgentSkill.LoopSummary.ShouldContain("Each of these finishes comes with nextSteps");
    }

    [Fact]
    public void TellTheAgentToOfferTheTracker_BeforeOpeningSomeoneElsesPullRequest()
    {
        Section(File.ReadAllText(RepoSkillPath()), "## Reviewing someone else's pull request")
            .ShouldContain("Mark it (\"start reviewing\") only on yes.");
        AgentSkill.LoopSummary.ShouldContain("first ask the developer whether to mark the pull request as theirs to review");
    }

    [Fact]
    public void TellTheAgentToReplyInTheThread_WhenTheDeveloperAnswersInTheChat()
    {
        var section = Section(File.ReadAllText(RepoSkillPath()), "## Awkward cases");

        section.ShouldContain("When the developer answers a thread in the chat instead of on the page");
        section.ShouldContain("call `reply_to_comment` on that thread");
        section.ShouldContain("only when the change fully fixes the comment, and never on someone else's pull request");
    }

    [Fact]
    public void TellTheAgentToCheckThePullRequest_BeforeCallingAReplyNotPosted()
    {
        var section = Section(File.ReadAllText(RepoSkillPath()), "## Awkward cases");

        section.ShouldContain("Call a reply a draft or \"not posted\" only after you checked");
        section.ShouldContain("even in part or");
        section.ShouldContain("find out which threads it changed and tell the developer");
    }

    [Fact]
    public void TellTheAgentWhatToDo_WhenTheServerDoesNotStart()
    {
        var section = Section(File.ReadAllText(RepoSkillPath()), "## When ExoCode does not start");

        section.ShouldContain("dotnet tool list --global");
        section.ShouldContain("Only with the developer's yes");
        section.ShouldContain("update-exo.ps1");
        section.ShouldContain("exocode doctor");
    }

    private static string Section(string skill, string heading)
    {
        var start = skill.IndexOf(heading, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);
        var end = skill.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return skill[start..end];
    }

    private static string RepoSkillPath()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Join(folder.FullName, "plugins", "exo", "skills", "code", "SKILL.md");
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("plugins/exo/skills/code/SKILL.md was not found above the test output folder.");
    }

    private Task<int> RunAsync(params string[] args) =>
        ExoCodeCli.Create().Parse(args).InvokeAsync(
            new InvocationConfiguration { Output = output, Error = error },
            TestContext.Current.CancellationToken);

    [GeneratedRegex(@"`([a-z]+_[a-z_]+)`")]
    private static partial Regex ToolName();
}
