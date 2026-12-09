## ADDED Requirements

### Requirement: Open the review's folder

The review page SHALL offer to show the review's folder in the file manager of the computer ExoCode runs on. The control SHALL say which folder it opens. The page SHALL only be able to ask for the folder of an open review, never for a folder it names itself, and SHALL say why when the folder cannot be shown. The control SHALL stay usable when the review is closed, as it changes nothing.

#### Scenario: Open the folder

- **GIVEN** a review of a branch in the folder `C:/dev/app` is open
- **WHEN** the engineer chooses "Open folder"
- **THEN** the file manager shows `C:/dev/app`

#### Scenario: The request names another folder

- **WHEN** a request to open a review's folder names another folder
- **THEN** only the review's own folder is shown

#### Scenario: The folder cannot be shown

- **GIVEN** the review's folder was deleted
- **WHEN** the engineer chooses "Open folder"
- **THEN** the page says the folder is not there

#### Scenario: The review is closed

- **GIVEN** the review was finished and closed, and ExoCode still runs
- **WHEN** the engineer chooses "Open folder"
- **THEN** the file manager shows the review's folder
