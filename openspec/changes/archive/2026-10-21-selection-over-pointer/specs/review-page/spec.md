## ADDED Requirements

### Requirement: The selection shows over other highlights

The lines the developer is selecting, and the lines of a comment being written, SHALL show in the selection colour over the highlight of pointed lines and of threads.

#### Scenario: Select pointed lines

- **GIVEN** the developer opened lines 40 to 46 from an explanation, and they show as pointed lines
- **WHEN** the developer selects lines 42 to 44 to comment on them
- **THEN** lines 42 to 44 show in the selection colour, and lines 40, 41, 45 and 46 still show as pointed lines
