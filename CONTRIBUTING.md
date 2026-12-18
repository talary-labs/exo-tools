# Contributing

The Exo tools are personal tools that change fast. Issues and pull requests are welcome. This page gives the rules.

## Issues

Open an issue for a bug or an idea. For a bug, say:

- what you did, what you expected and what happened;
- the tool and its version, from `dotnet tool list --global`;
- your operating system.

Report a security problem in private, as [SECURITY.md](SECURITY.md) says. Never put it in an issue or a pull request.

## Pull requests

1. **Ask first for anything bigger than a small fix.** Open an issue and say what you want to build. The design still
   moves quickly, so work that was not agreed first can be out of date before it is reviewed.
2. **One change in one pull request.** Keep it small. Do not mix a fix with a tidy-up of other code.
3. **Requirements come with the change.** What each feature must do is written in `openspec/specs`. When your change
   alters what the user sees or can do, change the spec in the same pull request. A fix that makes the code match its
   spec needs no spec change.
4. **Tests come with the change.** A fix has a test that fails without it. A feature has tests for its scenarios.
5. **Run the checks before you push.** They also run on the pull request, and all must pass:

   ```
   ./build.ps1
   ```

   It runs the web tests and builds, the unit tests, and packs every tool. `CLAUDE.md` lists the single commands.

6. **Write plainly.** Use plain, direct English in code comments, docs and text the user sees, with no em-dashes. A
   comment says what the code is for, not how it does it.
7. **Say what changed in the commit and the pull request.** One clear sentence on what is different for the user. Add
   no lines that credit a tool. Pull requests are squashed into one commit when they merge.
8. **No secrets and no personal data.** Use made-up names, addresses and ids in code, tests and pictures.

The first build of a pull request from a fork waits for the maintainer's approval.

## Your work and the license

You keep the rights to what you write. By opening a pull request you agree that your work is given under the
[MIT license](LICENSE) of this repository, and that you have the right to give it.

## No promise of support

There are no fixed dates and no promise that an issue or a pull request gets an answer, a review or a merge. A pull
request can be closed when it does not fit where the project goes. The MIT license lets you fork the code and change
it as you like.
