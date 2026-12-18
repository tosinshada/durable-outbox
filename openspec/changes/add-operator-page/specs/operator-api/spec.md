# Spec Delta

## MODIFIED Requirements

### Requirement: Parked and rejected messages can be listed
The operator API SHALL list messages of one status, `Parked` or `Rejected`, optionally of one kind and optionally of one record reference, one page at a time by page number from 1, with the query's limit, from 1 to 1,000, as the page size. A page SHALL hold the entries in the order newest finished first and then by ID descending, so that entries finished in the same instant keep the same order on every read. Each entry SHALL carry the message's ID, kind, record reference, uniqueness key, priority, status, attempts, creation time, deadline, finish time, last error and error history. Each page SHALL carry its number, its size, the number of messages the same status, kind and record reference match, not only those on the page, and the earliest creation time among those messages, or none when no message matches. A page past the end SHALL hold no entries and the true count and earliest creation time. While no message joins or leaves the list, its pages SHALL hold each entry exactly once. Listing any other status SHALL be refused with `ArgumentException`, a limit outside 1 to 1,000 or a page number below 1 with `ArgumentOutOfRangeException`. Listing SHALL change nothing.

#### Scenario: Parked messages of one kind
- **WHEN** an operator lists page 1 of `Parked` messages of kind `receipt.send` and that kind has two parked messages, one completed message and one parked message of another kind exists
- **THEN** exactly the two parked `receipt.send` messages are returned, the more recently finished first, each with its error history, and the page counts 2

#### Scenario: Paging
- **WHEN** five messages of one kind are parked, three of them in the same instant, beside one parked message of another kind, and an operator reads pages 1 to 4 of that kind two at a time
- **THEN** the pages hold 2, 2, 1 and 0 entries, each page counts 5 and carries the creation time of the oldest of the five, and together they hold the five messages once each, newest finished first

#### Scenario: Count without a kind
- **WHEN** the same operator reads page 1 without a kind
- **THEN** the page counts 6 and carries the creation time of the oldest of the six

#### Scenario: Messages of one record
- **WHEN** two messages of one kind about record `order-1` and one about record `order-2` are parked, and an operator lists page 1 of that kind for record `order-1`
- **THEN** exactly the two messages about `order-1` are returned and the page counts 2

#### Scenario: Nothing matches
- **WHEN** an operator lists page 1 of `Rejected` messages and none is rejected
- **THEN** the page holds no entries, counts 0 and carries no creation time

#### Scenario: Status that has no list
- **WHEN** an operator lists `Pending` messages
- **THEN** the call throws `ArgumentException`

#### Scenario: Page number below 1
- **WHEN** an operator asks for page 0
- **THEN** the call throws `ArgumentOutOfRangeException`
