# Exo: decisions made in the first build

The hand-off (`initial-design/exo-handoff.md`) set the direction. These are the calls made while building, each with
the reason and what was not done. Review them first; each one is cheap to change now.

## Repo and names

| Decision | Why | Not done |
| --- | --- | --- |
| Build in `C:\dev\exo-tools` as its own repo; BranchView in its original repo is left untouched | You asked for a standalone folder and BranchView left alone | Moving Exo into BranchView's repo; it can move later as a folder |
| Name each tool after what it is about: ExoCode (was ExoBranch), ExoRelease, ExoInvestigate (was ExoInsights), ExoMessageBus later; commands `/exo:code`, `/exo:release`, `/exo:investigate`, `/exo:message-bus` | You chose them on 2026-10-27. "Code" covers both reviewing a branch and showing or explaining code; "investigate" pairs with the team's investigate skill. Saved reviews (`.git/exobranch`) and investigations (`Exo\exoinsights`) move to the new folder on first use | "code-review" (only one of ExoCode's jobs), "insights", "release-watch" |
| One plugin, `exo`, with the skills `code`, `release`, `investigate` and `open`: the commands are `/exo:code`, `/exo:release`, `/exo:investigate`, `/exo:open` | You asked for `/exo:code`. Claude Code names a skill `/<plugin>:<skill>`, so one plugin gives one prefix. Cost: every tool's MCP server starts in each session with the plugin on (each stays small until used), and all tools share the plugin's version | One plugin per tool, which gave `/exocode:review`; a bare `/exo code` (Claude Code needs the prefix) |
| Package ids `Talary.ExoCode`, `.ExoRelease`, `.ExoInvestigate`, `.Exo.Platform` | Same feed and naming as BranchView | Final package naming |
| Versions from commits with Nerdbank.GitVersioning: `version.json` holds `0.1`, each build is `0.1.<commits that changed Exo>`; path filters leave out `docs` and `openspec`, and in a shared repo the file sits in Exo's folder so other commits do not count (2026-10-28) | A new build must be told apart from an old one for the update notice; you have used commit-based semver before | MinVer (needs tags); a hand-kept version |
| The tools are installed once as global .NET tools and the plugin starts `exocode`, `exorelease`, `exoinvestigate` directly; `update-exo.ps1` installs and updates all three (2026-10-28) | `dotnet dnx` kept a 66 MB SDK process waiting beside each tool, about 200 MB per Claude session | Staying on `dnx` (no install step, but the memory) |
| Only the session that opened ExoRelease polls Azure DevOps; a tool checks for updates only once its page opens (2026-10-28) | Every Claude session starts every tool; idle copies must cost nothing | Sharing one process between sessions |

## Platform

| Decision | Why | Not done |
| --- | --- | --- |
| `Exo.Platform` holds: MCP host, local web server, token and Host checks, SSE, event hub, atomic and versioned state, process claim, git runner, Azure DevOps GET client and az sign-in, and the conversation (threads, drafts, batches, notices, delivery, wait for feedback, core MCP tools, HTTP routes) | Everything the hand-off listed, plus the conversation so ExoRelease and later tools get threads for free | A NuGet package build of the platform in a pipeline |
| ExoCode uses the platform's infrastructure but keeps its own review comments model and MCP tool names | Its comments carry diff anchors, re-anchoring and Azure DevOps threads; you asked that it stay as it is | Moving ExoCode's server-side threads onto the platform conversation (a later, separate change) |
| Shared token header `X-Exo-Token`; cookie `<tool>_token_<port>` | One rule for every tool; two tools in one browser never share a secret | |
| Azure DevOps messages say "to read from Azure DevOps" instead of "to see pull request comments" | The client is shared; ExoCode's page still shows its own pull request wording | |
| `@exo/ui` is an npm workspace package used as TypeScript source | No build step or publish needed while the tools live in one repo | Publishing `@exo/ui` to the feed |
| The stylesheet was split by selector: shared rules (themes, header, tabs, buttons, threads, Conversation) into `exo.css` | ExoCode keeps its look; new tools get it for free | A visual diff of ExoCode before and after (tests pass; look it over) |
| ExoRelease and ExoInvestigate keep a state folder per Claude session (`CLAUDE_CODE_SESSION_ID`); earlier work moves in on request or when the agent asks for the same change or investigation | Each session runs its own copy and hears only about its own work, as ExoCode does per branch; a reload keeps the same id | ExoCode stays per branch. Saved queries stay shared in the tool folder |
| One preferences cookie, `exo_prefs`, for every tool | A theme chosen once follows the engineer | Carrying over BranchView's old `branchview_prefs` choices |

## ExoRelease

| Decision | Why | Not done |
| --- | --- | --- |
| "Released" means a run that carries the change passed a stage that deploys to Prod; a pipeline without Prod counts as passed when all its stages passed | Matches the banner examples in the hand-off | Per-environment "released" (open question) |
| A run carries the change when its commit is the change or contains it (`git merge-base --is-ancestor`); the PR's newest validation run is the first row | The hand-off's covered-failure rule, applied to row selection too | Pipelines in other repos that deploy the same change |
| Scheduled runs never join a watch; PR validation rows on the overview never "need you" | Found on real data: a nightly bot run "carries" every commit, and the newest PR run is usually someone else's | |
| A failure is covered when a later run of the same pipeline, carrying the change, passed the same stage | The hand-off rule | Covering across pipelines |
| Stuck: longer than 3 times the stage's usual length and at least 15 minutes (1 hour without history) | Simple and visible as "usually about N min" | Tuning per stage |
| Environment and parallel stages are read from stage names and start times | The timeline has no environments or dependencies | Reading the YAML |
| State is per engineer (`%LOCALAPPDATA%\Exo\exorelease`), one process claims it, take-over like ExoCode | Watches must outlast a session, and two sessions must not both act | |
| The agent is told each outcome once, with follow-ups and the failed log; follow-ups that change things wait for the engineer's confirm; the agent can never approve | The hand-off's safety rules | An Azure DevOps write tool (open question: draft for the human instead) |
| The selected stage's thread shows under its row, not in a side panel | Hand-off: "no thread rail" overrides the mockup's side panel | |
| Notifications stay in the terminal and the page | Open question in the hand-off | Desktop notifications |

## ExoInvestigate

| Decision | Why | Not done |
| --- | --- | --- |
| ExoInvestigate runs KQL itself over the stores' query APIs (Log Analytics, App Insights, ADX) with tokens from the engineer's `az` sign-in | The design: the tool runs and stores, the agent gets summaries. Calling the APIs lets ExoInvestigate set the time window itself, so the `--offset` clamp cannot happen | Shelling out to `az monitor ... query` |
| The agent runs service MCP calls through the gateway and sends the results (or the dump file) with `add_evidence` | ExoInvestigate has no gateway sign-in; the gateway's OAuth lives in the Claude Code session | ExoInvestigate calling the gateway itself |
| Nothing runs before the pre-flight confirm; the confirm names the scope's version; a query on another store than the confirmed one needs a new confirm | The skill's pre-flight rule, made hard to get around | |
| Ladder: 24 hours, then 7 days on its own, then only a range the engineer chose. Below that, a query whose range cannot be read (fixed dates, `now()`, `ago()` of a variable) is refused | An unreadable range could climb the ladder without the engineer | Reading `let` values |
| Large results come back as counts plus 20 chosen rows (errors, one of each key value, first and last, gaps and bursts, new versions); every row is saved in the investigation's folder | The design's sampling rules | |
| Only the engineer confirms or rejects a finding; the agent cannot change a status the engineer set; new words or new proof open a decided finding again | "Only you confirm" | |
| The report is Markdown, redacted by fixed rules (emails, phone, ID and card numbers), saved in the investigation's folder | The design's open question on format and redaction: the simplest checkable answer. It says names are not found | HTML or Word export; agent-marked redaction the engineer approves |
| Charts with Apache ECharts 5.6, tree-shaken; the timeline is plain SVG | The design named ECharts; the timeline needs lanes and markers ECharts does not give easily | |
| Timeline: one lane per service and per stream, at most 12 lanes (the service under investigation and the most errors first), summaries drawn as no points | Real data had 73 services in one exceptions query | Grouping lanes by domain |
| The investigation skill stays in its own repo and gets a short "When ExoInvestigate Is Running" section and a Route 3 for ADX, driven by the service's `service-info` | The hand-off: the skill stays the source of method | Moving the skill into this repo |

## Checked against real data

ExoRelease was run against Contoso.Crews.Boarding (read only). It found all 8 pipelines by repo, matched runs to a
commit, drew parallel stages (Development Deployment and the Security Scan), showed the App Config run waiting for
approval, and covered run 1.0.1814's Staging Service Tests failure with run 1.0.1819. Those answers are the test
fixtures, with emails and names removed. The pending approvals fixture was read with a direct REST call, because the
approvals endpoint is not listed for `az devops invoke`.

ExoInvestigate was run against the staging Log Analytics workspace (read only, event names, versions and counts, no
customer data): requests per 30 minutes as a time chart (25 rows), exceptions across services (1,583 rows) and
versions seen (271 rows). The sample picked the rare event names and the errors; the timeline drew the 12 services
with the most errors and said 61 more were left out. The stream and the state in the demo were made up, because no
gateway was connected. The recorded answers are the test fixtures.

## Open questions

- Final naming pattern: current, verb first, or role names.
- ExoRelease: what counts as released (Prod only, or each environment); notifications outside the terminal; pipelines
  in other repos that deploy the same change; whether the agent may ever act through an Azure DevOps write tool.
- ExoCode: when to move its server-side threads onto the platform conversation, and whether it gets a Session tab
  (one context per repo) like ExoRelease.
- ExoInvestigate: where the service-to-store map comes from (each service's `service-info`, or a config copy); whether ADX
  should reach App Insights through its proxy cluster; HTML or Word export; agent-marked redaction.

## Next steps

1. Review the specs (`openspec/specs`): the five `exo-*` specs are new; the eleven `exocode-*` specs are BranchView's,
   reworded to behaviour with technical facts moved to `design-notes.md`.
2. Run ExoCode on a real branch to check its look after the stylesheet split.
3. Publish the packages, for example to GitHub Releases, so others can install without a build.
4. Point the plugins at a local build to try them before publishing:
   `dotnet run --project src/ExoRelease` as the `exorelease` MCP command.
5. Try ExoInvestigate on a real investigation with the gateway connected, so stream and state evidence come from a
   service.
6. Then ExoMessageBus, from the same platform.
