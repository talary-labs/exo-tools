## MODIFIED Requirements

### Requirement: One row per pipeline, its newest run as stage chips

Each row SHALL show the pipeline's name and kind (CI/CD, PR validation, Infra or Scheduled), its newest run on the
default branch (or its newest run when it never ran there) with a link to it, the run's stages as chips, and its state in
plain words. A pipeline's name SHALL leave out the repo's name in front of it, here and on the map. Stages that deploy
to an environment SHALL keep their environment's blue ring. Passed chips carry a tick, failed chips are red with a
cross.

#### Scenario: Waiting for approval

- **GIVEN** a pipeline's newest run waits for approval to deploy to Production
- **WHEN** the overview shows it
- **THEN** its state reads "Waiting for approval to deploy to Prod"

#### Scenario: Failed

- **GIVEN** a pipeline's newest run failed at Build
- **WHEN** the overview shows it
- **THEN** its state reads "Failed at Build. Not covered." in red

#### Scenario: Name without the repo

- **GIVEN** the repo Contoso.Cargo.Inspection has the pipeline "Contoso.Cargo.Inspection - CICD"
- **WHEN** the overview and the map show it
- **THEN** it is named "CICD"
