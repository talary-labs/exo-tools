# Design

## Remembering settings across restarts

The server listens on a random port on each start. Browser storage (`localStorage`) belongs to one origin, and the origin includes the port, so anything stored there is lost on the next start. That is why the diff layout choice is forgotten today.

Cookies are not split by port. The page stores its settings in one small cookie, `branchview_prefs`, readable by the page (not HttpOnly), `SameSite=Strict`, path `/`, kept for one year. The value is URL-encoded JSON, for example `{"theme":"dark","diffLayout":"unified"}`.

The page reads the cookie first. If the cookie has no value for a setting, the page falls back to the old `localStorage` key, so a choice made before this change is not lost in the current run.

Alternative considered: a settings file in the user profile, served by a new API. It survives a change of browser too, but needs a new route, a file format and server tests. The cookie needs no server change and is read before the first paint, so the page never flashes in the wrong theme. Losing the setting on a change of browser is acceptable.

The cookie is sent to the server with every request. It is a few bytes and the server ignores it.

## Theme switch

Three choices: `system`, `light`, `dark`. The page sets `data-theme` on the root element for `light` and `dark` and removes it for `system`.

The CSS keeps its dark colours under `@media (prefers-color-scheme: dark)`, now guarded by `:root:not([data-theme="light"])`, and repeats them under `:root[data-theme="dark"]`. The colour scheme hook returns the effective scheme (the choice, or the operating system's when the choice is `system`), and the diff view and the read-only code take it from there as today.

The switch sits in the header. It cycles through the three choices on click, and its label names the current choice.

## Helm templates

A file is a Helm template when its extension is `.tpl`, or when it is a `.yaml`, `.yml` or `.txt` file inside a `templates` folder. The path alone decides; the page does not look for `Chart.yaml`. A YAML file in some other `templates` folder (for example Azure Pipelines templates) gets Helm colours too. Its `${{ }}` expressions then get template colours, which is harmless.

The two highlighters each get a small `helm` language:

- Read-only code (Shiki): a TextMate grammar that includes the YAML grammar and injects a template rule with high priority, so `{{ ... }}` is recognised inside any YAML construct. Inside the braces it marks comments, strings, variables (`$x`, `.Values.x`), keywords (`if`, `range`, `define`, and so on) and functions.
- Diff (highlight.js, through the diff library's lowlight engine): a language with YAML as its sub-language and the template expression as an island, the same pattern highlight.js uses for Handlebars. It is registered where the diff is built, so the diff worker has it too.

Neither library has a Helm grammar. Plain YAML for templates was the alternative; it leaves the expressions, which are the part most likely to be wrong, without colours.

## Token cookie per server

The server keeps its session token in an HttpOnly cookie. The cookie was always called `branchview_token`. Browsers share cookies between ports on the same host, so the second server's cookie replaced the first one's, and the first page got 401 on its next request. Each server now names its cookie after its port: `branchview_token_<port>`. The header `X-BranchView-Token` is unchanged.

Old `branchview_token` cookies are left in the browser. No server reads them, and they end with the browser session.
