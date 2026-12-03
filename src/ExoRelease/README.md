# ExoRelease

Track a change through every pipeline of its repo until it is released, and act on what happens, with Claude.

- Lists every pipeline of the repo, found from the repo and not by name, the ones that need you first.
- Watches a change (a commit or a merged pull request) across every run that carries it, PR validation first.
- Draws the release map: one row per pipeline, Dev, Staging and Prod bands, parallel stages stacked, covered failures
  in grey.
- Opens with a banner that says where the change is now, and the one action that moves it on.
- Holds follow-ups per outcome; Claude proposes them, you confirm anything that changes things. Claude never approves
  a deployment, and ExoRelease only reads Azure DevOps.
- Every stage, pipeline and change has the Exo thread button; threads go to Claude and back.

## Needs

.NET 10 SDK, git, and the Azure CLI signed in with `az login` (or `AZURE_DEVOPS_EXT_PAT`).

## Use

Install the `exorelease` plugin and ask Claude to "track this change until it is released". By hand:
`exorelease open --repo <folder>`. The agent loop is in the plugin's skill, `/exo:release`.
