# Owner decisions of 2026-11-26 (review of Modules 1 to 4)

The owner reviewed the modules that are already built, question by question.
Each line is a decision to implement. Status of the work is in `PROJECT_PROGRESS.md`.

## Module 1: accounts and login

| # | Decision | Change needed |
|---|---|---|
| D1.1 | Log in with the mobile number **or** the email. | Login accepts either. |
| D1.2 | Every email belongs to one account only (no sharing, also not between brothers and sisters). | Unique email index (case-insensitive); refuse a taken email when adding a person. Replaces the earlier "not unique" rule. |
| D1.3 | A student who forgot the password: by email if the account has one, **and** the assistant can give a one-time reset code. | New assistant action "reset code" (shown once, written to the activity log). |
| D1.4 | Teacher branding: logo, teacher photo with a short bio, and the teacher's own domain (for example mr-ahmed.com). | Upload logo and photo, bio text, public profile on the teacher's link, custom domain mapped to the teacher (needs hosting and DNS setup). |
| D1.5 | Session length and lockout stay: 30 days logged in, locked 15 minutes after 5 wrong tries. | None. |

## Module 2: teacher management

| # | Decision | Change needed |
|---|---|---|
| D2.1 | Permissions per assistant (the teacher ticks what each assistant may do). | Permission list per assistant, checked on every endpoint; the website hides what is not allowed. |
| D2.2 | An assistant sees all centers (no limit per center). | None. |
| D2.3 | Students can register themselves from the teacher's link; an assistant approves and puts them in a group. | Public sign-up form, "waiting for approval" list. |
| D2.4 | Every student gets a QR card. | Printable card with a QR code per student. |

## Module 3: subscription codes

| # | Decision | Change needed |
|---|---|---|
| D3.1 | When the platform subscription ends, everything is blocked except the subscription page. Attendance at the center and the parent report keep working. | Every student endpoint of later modules checks the subscription. |
| D3.2 | The free week stays a code (no automatic free week). | None. |
| D3.3 | Codes are sold by the platform owner directly **and** by teachers or centers. | The owner gives a batch to a teacher; the teacher sees their codes, who used them, and can hand them out or email them. |
| D3.4 | Only 7-day and 30-day codes. | None. |

## Module 4: monthly board

| # | Decision | Change needed |
|---|---|---|
| D4.1 | Payment system is set **per teacher** when the teacher logs in for the first time: "per lesson" or "per month". | First-login setup step for the teacher. |
| D4.2 | Per month: one tick for the month, and the tick shows on every lesson of that month. Per lesson: a payment tick next to every attendance cell, like attendance. | Board changes per teacher setting. |
| D4.3 | Only "paid or not" matters (no amount, no due date). The tick keeps the date it was made. | Show the date on the tick (already stored). |
| D4.4 | Extra columns stay for anything else the teacher wants students to pay or bring. | None (exists). |
| D4.5 | Attendance by ticking the sheet **and** by scanning the student's QR card with the assistant's phone (the scan fills the cell). | Scanner screen on the board. |
| D4.6 | Make-up lessons: a student of one group can attend another group's lesson; it is recorded as "attended make-up" and the original absence does not count as absence. | Attendance status "MakeUp", add a guest student to a lesson. |
| D4.7 | The parent gets a WhatsApp message right after the lesson when the student was absent. | Part of Module 8 (needs the WhatsApp provider); the trigger is "close lesson". |

## Login, devices and the owner's area (second review, same day)

These replace earlier decisions where they differ (D1.1 for staff, D1.3, the email-invite flow, and the device-change limit).

| # | Decision | Change needed |
|---|---|---|
| L1 | **Every** login needs a one-time code (OTP), for everyone: owner, teacher, assistant **and student**. A login stays valid 30 days (D1.5), so the code is asked at each new login, not at each visit. | Students also get the code step. |
| L2 | The OTP is sent **by email**. | Email becomes **required for students** too (it was optional). Students without an email must add one before they can log in. |
| L3 | Teachers and assistants log in with a **username**. Students log in with their mobile number (or their email, D1.1). The owner logs in with a username. | Username on accounts (unique); login accepts username, phone or email. |
| L4 | The owner creates the teacher's username and first password and hands them over. The person **must change the password at the first login**. | Replaces the emailed invite for staff. "Must change password" flag. |
| L5 | Assistants are created by the owner (from the owner's area, together with the teacher, any number of assistants) **and** by the teacher later. Both set username and first password the same way (L4). | Owner screen: create teacher + assistants; teacher screen keeps "add assistant". |
| L6 | One device per **student** only (staff can use any device, protected by the OTP). | None for staff. |
| L7 | If a student tries to log in from a second device: the new device is refused, the registered device is logged out too, the account stays locked, and the assistants get an alert. | Kill the old sessions, lock the device link, create an alert. |
| L8 | The alert shows **inside the platform** (bell with alerts) for the teacher's assistants and the teacher, with a link to the student. | Alerts table + bell in the header. |
| L9 | To move a student to a new device, the assistant clears the registered device; the next login registers the new one. **No limit** per term. Every clear is in the activity log. | Remove the "2 per term" limit. |
| L10 | The owner's area shows everything about the platform: overview numbers (teachers, assistants, students, active / ended subscriptions, new students per week), codes and money (codes sold and used per teacher, expected income = codes x price), each teacher's details (assistants, students, groups, last login, reset a password), and security (two-device attempts, locked accounts, log of owner actions). | Owner dashboard (Module 11 parts that need only Modules 1 to 4). |
| L11 | Only the owner uses the owner's area for now (one admin account). Team roles can come later. | None now. |
