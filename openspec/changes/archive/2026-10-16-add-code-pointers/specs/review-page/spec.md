## ADDED Requirements

### Requirement: Opening the page from a pointer

The page SHALL handle a pointer link whether the review page is already open or not, and SHALL bring the existing tab to the pointed lines when the browser reuses it.

#### Scenario: Page already open in another tab

- **GIVEN** the review page is open in one tab
- **WHEN** the developer opens a pointer link, which opens a second tab
- **THEN** the second tab shows the pointed lines with all review features working

#### Scenario: Browser has not opened the review yet

- **GIVEN** the browser has never opened this review in this session
- **WHEN** the developer opens a pointer link
- **THEN** the page says to open the review from the agent's review link first, and shows no review data

#### Scenario: Highlight clears

- **GIVEN** the page shows a highlighted range from a pointer link
- **WHEN** the developer clicks elsewhere in the diff or opens another file
- **THEN** the highlight and note card close and the address no longer carries the pointer
