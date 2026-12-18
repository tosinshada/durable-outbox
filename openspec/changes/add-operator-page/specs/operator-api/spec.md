# Spec Delta

## ADDED Requirements

### Requirement: Parked and rejected messages can be listed by page number
The operator API SHALL also return the list of one status, `Parked` or `Rejected`, optionally of one kind, one page at a time by page number from 1, with the query's limit as the page size. A page SHALL hold the entries in the list's order, newest finished first and then by ID descending, so that entries finished in the same instant keep the same order on every read. Each page SHALL carry its number, its size and the number of messages the same status and kind match, not only those on the page. A page past the end SHALL hold no entries and the true count. A page number below 1 SHALL be refused with `ArgumentOutOfRangeException`, and a query that also continues after an entry SHALL be refused with `ArgumentException`; the status and the limit SHALL be checked as for the list. Paging by number SHALL change nothing, and while no message joins or leaves the list its pages SHALL hold each entry exactly once. Listing after an entry SHALL be kept unchanged beside it.

#### Scenario: Pages by number
- **WHEN** five messages of one kind are parked, three of them in the same instant, beside one parked message of another kind, and an operator reads pages 1 to 4 of that kind two at a time
- **THEN** the pages hold 2, 2, 1 and 0 entries, each page counts 5, and together they hold the five messages once each, in the order of the list

#### Scenario: Count without a kind
- **WHEN** the same operator reads page 1 without a kind
- **THEN** the page counts 6

#### Scenario: Page number below 1
- **WHEN** an operator asks for page 0
- **THEN** the call throws `ArgumentOutOfRangeException`
