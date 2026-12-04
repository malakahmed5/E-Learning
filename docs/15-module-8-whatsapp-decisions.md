# Module 8 — WhatsApp messages to parents: the owner's decisions (2026-12-01)

Asked in Egyptian Arabic, in two rounds. Builds on docs/12 (E14: missed homework → WhatsApp; E16: grade after approval and a monthly report; no parent account).

| # | Topic | Decision |
|---|---|---|
| W1 | How messages are sent | **Decided later.** Built like the AI (Module 6): one interface for the sending service and a fake service that keeps the messages instead of sending them, until the owner chooses (Meta's official WhatsApp Cloud API, Twilio, ...). |
| W2 | Which number sends | **Each teacher's own number.** The teacher connects their WhatsApp number in their settings; messages carry the teacher's name. |
| W3 | Who pays | **A separate WhatsApp package**, not part of the AI package. |
| W4 | Package shape | **Like the AI packages**: monthly, a number of messages, prices set by the owner, turned on by the owner until Paymob (Module 10); unused messages end with the month. |
| W5 | Package used up | **Messages stop and the teacher is alerted** in the platform, with the number of messages that were not sent. |
| W6 | Message types | **Absence** (when the lesson is closed on the board), **missed homework** (when the deadline passes without a hand-in), **exam grade** (after approval), **monthly report** (attendance + homework + grades + points and place). |
| W7 | Teacher control | **Each type can be turned on or off** by the teacher. |
| W8 | Monthly report timing | **The teacher sets which day their month ends**; the reports are sent automatically on that day for the month that ended. |

## Notes

- Messages go only to parents who gave consent (the student's "parent consent" already exists from Module 2).
- Every message (sent, failed, not sent because the package ran out) is kept in a log the teacher can see.
