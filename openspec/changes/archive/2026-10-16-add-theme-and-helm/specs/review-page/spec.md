## ADDED Requirements

### Requirement: Theme switch

The page SHALL offer three themes: System, Light and Dark. System SHALL follow the operating system's setting and change with it. Light and Dark SHALL apply to the whole page, the diff and read-only code, whatever the operating system's setting.

#### Scenario: Choosing dark on a light system

- **GIVEN** the operating system uses a light theme
- **WHEN** the developer chooses Dark
- **THEN** the page, the diff and read-only code show dark colours at once

#### Scenario: System follows the operating system

- **GIVEN** the developer chose System
- **WHEN** the operating system switches from light to dark
- **THEN** the page switches to dark colours without a reload

### Requirement: Remembered page settings

The page SHALL remember the theme and the diff layout in that browser across reloads and across restarts of BranchView.

#### Scenario: Restart keeps the settings

- **GIVEN** the developer chose Dark and inline diffs
- **WHEN** BranchView stops, starts again on a new port, and the developer opens a review
- **THEN** the page opens in Dark with inline diffs

#### Scenario: Storage blocked

- **GIVEN** the browser blocks the page from storing settings
- **WHEN** the developer changes the theme
- **THEN** the theme changes for this page and the page keeps working

### Requirement: Helm template colours

The page SHALL show Helm template files with YAML colours and with template expressions (`{{ ... }}`) in colours of their own, in the diff and in read-only code. A file SHALL count as a Helm template when it is a `.tpl` file, or a `.yaml`, `.yml` or `.txt` file inside a `templates` folder.

#### Scenario: Template expression in a changed manifest

- **WHEN** the developer opens a diff of `charts/api/templates/deployment.yaml` with the line `replicas: {{ .Values.replicaCount }}`
- **THEN** `replicas` has the YAML key colour and `.Values.replicaCount` has a template colour

#### Scenario: Helper file

- **WHEN** the developer opens `charts/api/templates/_helpers.tpl`
- **THEN** `define`, `include` and the strings in the template expressions have colours

#### Scenario: YAML outside templates

- **WHEN** the developer opens `charts/api/values.yaml`
- **THEN** it is shown with plain YAML colours
