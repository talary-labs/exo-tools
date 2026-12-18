# Security

The Exo tools run on your computer, read your code and your Azure DevOps data, and take requests from an agent, so security reports are welcome and are read first.

## Report a problem

Report it in private. Do not open a public issue for it.

1. Open the **Security** tab of this repository.
2. Choose **Report a vulnerability**.
3. Say what you did, what happened, and which tool and version, and which operating system, you use.

You can expect a first answer within 7 days. The Exo tools are maintained by one person in spare time, so a fix can take longer.

## Which versions get fixes

Only the newest release. Install it from the
[Releases page](https://github.com/talary-labs/exo-tools/releases) before you report.

## What counts

- A web page, a file or an agent's output that makes a tool run a command, open a page, read a file or write to Azure DevOps that the user
  did not ask for.
- A way for another program or another user on the computer to read or control a tool's page or its saved data.
- A secret that a tool writes to a log, a file or a web address.

A problem in Claude Code, in a browser, in git or in the Azure CLI belongs to that tool's own project.
