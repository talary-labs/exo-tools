## ADDED Requirements

### Requirement: Making a pointer

The tools SHALL let the agent make a note on lines of a review and get back its link, and SHALL give the agent what it needs to build plain links without a tool call.

#### Scenario: Note and link

- **WHEN** the agent asks for a note on `src/a.cs` lines 40 to 52 with a short text
- **THEN** it gets back the note's link and how many notes it has left this session

#### Scenario: Link base for plain links

- **WHEN** the agent opens a review
- **THEN** the result includes the address pattern for plain pointer links

#### Scenario: File not in the repo

- **WHEN** the agent asks for a note on a file that is not in the branch
- **THEN** the request is refused with a message naming the file

### Requirement: Guidance on pointing

The agent instructions SHALL tell the agent to point only at code it is discussing in that answer, to prefer plain links, to use notes only when an explanation belongs next to the code, and to keep to a few links per answer.

#### Scenario: Instructions mention pointers

- **WHEN** an agent connects to the BranchView server
- **THEN** the server instructions describe plain links, notes, when to use each, and the per-answer restraint
