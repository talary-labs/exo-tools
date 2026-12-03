namespace ExoInvestigate.Mcp;

/// <summary>What the agent reads first about ExoInvestigate: the loop, the rules, and where the full skill is.</summary>
public static class AgentSkill
{
    public const string ResourceName = "exoinvestigate-investigate.SKILL.md";

    public const string LoopSummary =
        """
        ExoInvestigate is the page for an investigation run with the developer's investigation skill: the skill decides what to read and in what order; ExoInvestigate runs the KQL, keeps every result as evidence and shows the findings, timeline and report. Tell the developer the url that open_investigation returns.
        Loop: open_investigation; set_scope (phase 1) and ask the developer to confirm it on the page or in the chat (confirm_scope with their words); nothing runs before. Then run_query for each KQL read, add_evidence for each service MCP result you read through the gateway, add_case for each crew member or booking, add_finding with its evidence ids, set_overview as you go, set_report_section for the report. Then wait_for_feedback, and on 'pending' call it again without asking.
        Run `exoinvestigate watch` as a background command instead of blocking when you keep chatting: it ends when something waits for you; then call wait_for_feedback.
        On 'finished' from wait_for_feedback the developer pressed Finish: stop the watcher, call close_session, and say in one line per investigation where it got to; unfinished ones stay saved.
        Large results come back as a summary with counts and chosen sample rows, not random ones: read frequencies from the counts, get more with get_rows or read dataFile.
        No claim without proof: link evidence to every finding. A log line is a claim; the event stream is truth. Only the developer confirms or rejects a finding; set readyForReview when the evidence is enough.
        Widening: an empty 24 h result may widen to 7 days with widen_time_range (tell the developer); beyond that ask them.
        ExoInvestigate only reads. Next steps that change things (a work item, a file in the repo) wait for the developer's confirm on the page.
        If open_investigation says ExoInvestigate is open in another session, ask the developer before calling it again with takeOver: true.
        """;

    /// <summary>The full skill, as shipped in the plugin.</summary>
    public static string Text()
    {
        using var stream = typeof(AgentSkill).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The {ResourceName} resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
