## MODIFIED Requirements

### Requirement: The context switcher

The header SHALL offer a drop-down of every piece of work in the session, with a status dot in the level's colour of
the one shown. It SHALL look the same in every tool. Each entry SHALL name the kind of work and its name, and SHALL say
"needs you" when that work needs the engineer. Picking an entry SHALL show that work. In ExoRelease an entry is a repo;
in ExoInsights it is an investigation; in ExoBranch it is a review of one repo and branch, with the worktree folder
named when the branch is checked out in a linked worktree, and with the reviews of one repo listed together under the
repo's name.

#### Scenario: Switch repo

- **WHEN** the engineer picks repo B in the switcher
- **THEN** the page shows repo B's pipelines

#### Scenario: Switch review

- **GIVEN** the session opened ExoBranch reviews of `feature/x` in Shop.Api and of `fix/y` in Shop.Web
- **WHEN** the engineer picks `Shop.Web · fix/y` in the drop-down
- **THEN** the page shows the review of `fix/y`

#### Scenario: Two branches of one repo

- **GIVEN** the session reviews `feature/x` in the main folder of Shop.Api and `feature/z` in its linked worktree
  folder `shop-z`
- **WHEN** the engineer opens the drop-down
- **THEN** both reviews are listed under Shop.Api, and the `feature/z` entry names the worktree `shop-z`

#### Scenario: Only one piece of work

- **GIVEN** the session has one review open
- **WHEN** the engineer opens ExoBranch
- **THEN** the drop-down shows that one review
