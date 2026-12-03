# Tasks

## 1. Settings

- [x] 1.1 Store the theme and diff layout in the `branchview_prefs` cookie, with the old `localStorage` diff layout as fallback; verify with Vitest tests for read, write, fallback and blocked cookies
- [x] 1.2 Theme choice hook that returns the effective scheme and follows the operating system for System; verify with Vitest tests for all three choices and a system change

## 2. Page

- [x] 2.1 `data-theme` on the root element and the CSS guards for light and dark; verify in the browser on a light system
- [x] 2.2 Theme switch in the header that cycles System, Light, Dark; verify with a Vitest component test

## 3. Helm

- [x] 3.1 Helm file detection by path; verify with Vitest tests for templates, `.tpl`, `values.yaml` and files outside `templates`
- [x] 3.2 Shiki `helm` grammar for read-only code; verify with a Vitest test that a template expression and a YAML key get different scopes
- [x] 3.3 highlight.js `helm` language registered for the diff, also in the worker; verify with a Vitest test on the diff library's syntax output
- [x] 3.4 Check a real chart in the browser, in the diff and in read-only code

## 4. Several servers

- [x] 4.1 Name the token cookie after the server's port; verify with endpoint tests for the name and for another server's cookie sent alongside
- [x] 4.2 Check two running servers with one cookie jar: both stay signed in
