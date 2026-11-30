# Module 4: Monthly tracking board

Short technical notes for developers. Status and test evidence are in `PROJECT_PROGRESS.md`.

## What this module does

The assistant's daily screen (features PDF, "المساعد" section). One table per group and month:
students down the side, and next to each name buttons that change with one click.

| Column | Values | Click does |
|---|---|---|
| One per lesson date in the month | empty, Present, Late, Absent | empty → Present → Late → Absent → empty |
| Paid this month | paid / not paid | switches |
| Custom columns (for example "paid booklet unit 3") | done / not done | switches |

Quick filters: who did not pay this month, who was absent this week, who has not done a custom column, and search by name or phone.

## Decisions

- The lesson dates come from the group's weekly lessons (`group_schedules`). A Saturday and Tuesday group has 8 or 9 dates a month. Two lessons on the same day count as one date.
- Attendance can be set only on a lesson day of the student's group, and not in the future. "Today" is Egypt's date (Africa/Cairo), not the UTC date.
- "Close lesson" marks every student that is still empty on that date as Absent. Without it, "absent" would only mean what someone clicked by hand.
- "This week" is Saturday to Friday, the Egyptian school week, and is measured from today.
- "Paid" means the teacher's own monthly fee, paid in cash at the center. It is not the platform fee (that is Module 3, codes). No amount is stored yet, only paid or not.
- Custom columns are not tied to a month: "paid booklet unit 3" stays until someone archives the column. A column can be for one grade only, or for all grades. Teacher and assistants can both add columns (the PDF says so).
- The board lists active students of the group. Suspended students are hidden.
- Every request sends the value it wants ("set to Late"), not "switch". Two people clicking at the same moment therefore end with one clear value, and repeating a request changes nothing.
- Every assistant click is written to the activity log by the existing `AuditInterceptor`, with the assistant's name and the time. Nothing in this module calls the log directly.

## Tables (teacher database)

| Table | Columns | Rules |
|---|---|---|
| `attendance_records` | student_id, group_id, lesson_date, status | one row per student and date (unique). group_id keeps the group of that day, in case the student moves later |
| `monthly_payments` | student_id, month (first day of the month) | one row per student and month (unique). A row means "paid"; marking "not paid" deletes it |
| `tracking_columns` | name, grade_level (null = all), is_archived | name unique among columns that are not archived |
| `tracking_marks` | column_id, student_id | one row per column and student (unique). A row means "done" |

## Two clicks at the same moment

Both requests may try to add the same row. The unique index lets only one in. The loser's save fails, the service clears what it had prepared and runs once more, and now finds the row and updates it. Removing a row that the other request already removed is treated as success.

## Endpoints (teacher and assistants; students get 403)

| Endpoint | What |
|---|---|
| `GET /api/board?groupId&year&month&filter&columnId&search` | the board. filter = `Unpaid`, `AbsentThisWeek`, `NotDone` (needs columnId) |
| `PUT /api/board/attendance` | `{ studentId, date, status }`, status null clears the cell |
| `POST /api/board/attendance/close-lesson` | `{ groupId, date }`, returns how many were marked Absent |
| `PUT /api/board/payments` | `{ studentId, year, month, isPaid }` |
| `PUT /api/board/marks` | `{ studentId, columnId, isDone }` |
| `GET, POST /api/tracking-columns`, `PUT /api/tracking-columns/{id}`, `PUT /api/tracking-columns/{id}/archive` | custom columns |

## Known limits

- No payment amount and no daily cash closing yet (competitors have it; see `docs/research/competitor-research.md`).
- No QR attendance cards yet.
- The board is one group at a time. "Who did not pay" across all groups of a grade is not available yet.
- Attendance is per date, so a group with two lessons on the same day gets one mark for that day.
