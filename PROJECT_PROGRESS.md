# PROJECT_PROGRESS

Single source of truth for where the project stands. Updated after every milestone.
If a session ends, resume from the first module that is not COMPLETE.

Last updated: 2026-11-30

## How we work

- One module at a time, in the order below. A module is COMPLETE only when every gate passed with real execution evidence.
- Gates: 1 Research, 2 Design, 3 Implementation (backend + frontend + DB), 4 Unit tests, 5 Integration tests, 6 End-to-end tests, 7 Code review, 8 Regression.
- Status words: NOT STARTED, IN PROGRESS, INCOMPLETE (work exists but a gate failed or is missing), COMPLETE.
- Integration status words: Implemented, Mock-tested, Real-provider-tested, Blocked by external configuration.

## Technology

| Part | Choice |
|---|---|
| Backend | ASP.NET Core 8 Web API, layered (API, Presentation, Services, Services.Abstraction, Core, Infrastructure, Shared) |
| Data access | EF Core 8 used directly through `IHubDbContext` and `IELearningDbContext` (no repository layer, decided by the owner) |
| Database | PostgreSQL 17. One central Hub database + one database per teacher |
| Errors | Result pattern + `ApiBaseController.HandleResult` + ProblemDetails |
| Frontend | `web/`: React 18 + TypeScript + Vite 4 (Vite 4 was chosen when the machine had Node 16; Node is now 24). Arabic default (RTL) + English |
| Tests | xUnit. Integration tests run against real PostgreSQL test databases |

## Module map

| # | Module | Depends on | Status |
|---|---|---|---|
| 0 | Foundation: solution layout, Result pattern, Hub + per-teacher databases | - | COMPLETE (see evidence below) |
| 1 | Accounts, login, two-factor, choosing a teacher, platform admin (register teachers) | 0 | COMPLETE |
| 2 | Teacher management: centers, groups, schedules, students, assistants, audit log | 1 | COMPLETE |
| 3 | Subscription code generator and redemption: 30-day code and free-week code (owner request of 2026-11-22) | 1, 2 | COMPLETE (all database and browser tests passed 2026-11-30) |
| 4 | Monthly tracking board: attendance, cash payments, custom columns, filters | 2 | COMPLETE (all database and browser tests passed 2026-11-30) |
| 5 | Exams, homework, quiz after homework, grading with teacher approval, anti-cheat | 2 | DONE (AI parts are Module 6, WhatsApp parts Module 8): decisions in docs/12; question bank and Word/Excel import, homework, quiz and lock, board, online exams, PDF exams, grading, approval, honour board |
| 6 | AI: question generation, essay grading, chatbot (needs AI provider key) | 5 | DONE with the fake AI (works for real once the OpenAI key is set): decisions in docs/13; packages, chapter booklet, question generation, grade suggestions, chatbot for students and teachers |
| 7 | Points, leaderboards, teacher analytics dashboard | 4, 5 | DONE: decisions in docs/14; points from attendance, on-time homework and marks; top 10 of the year + top 3 per group (month and term); analytics; follow-up list |
| 8 | Parent weekly WhatsApp report (needs WhatsApp provider) | 4, 5 | DONE with a fake sender (the real service is chosen later): decisions in docs/15; packages, teacher's number, absence / missed homework / exam grade / monthly report, on/off per kind, message log |
| 9 | Recorded videos with watermark, live classes (needs video/live provider) | 2, 3 | NOT STARTED |
| 10 | Online payment (needs Paymob account) | 3 | NOT STARTED |
| 11 | Platform Owner Dashboard (owner request of 2026-11-22): built in parts, each part after the module that produces its data | see below | DONE: finance, teacher page and growth, support (docs/16) |
| X | Cross-cutting: mock server for external providers, performance tests, final QA report, UI PDF | all | NOT STARTED |

## Module 0 — Foundation — COMPLETE

Evidence (executed on 2026-11-22):

- `dotnet build E-Learning.sln`: 0 errors, 0 warnings.
- Hub migration applied to `elearning_hub`: tables `tenants, accounts, memberships, refresh_tokens, account_devices, device_resets, academic_terms, code_batches, codes`.
- Teacher migration applied to `elearning_demo`: tables `users, centers, groups, group_schedules, students, subscription_periods, audit_logs`.
- API started; request with a token for an existing teacher passed the tenant middleware; a token for a missing teacher got `404 Tenant.NotFound`.

Design documents: `docs/01` to `docs/05`. The current database design is `docs/05-design-hub-and-teacher-databases.md`.

## Module 1 — Accounts, login, platform admin — COMPLETE

### Requirements (from docs/01, docs/05 and the features PDF)

- One account per person (phone number, unique on the platform). One login, then choose the teacher.
- Teacher and assistant must use two-factor (authenticator app, TOTP).
- Student account works on one device only.
- Account locks for a while after repeated wrong passwords.
- Platform admin registers teachers; each new teacher gets a new database.
- Requests are routed to the chosen teacher's database; a suspended membership stops working at once.

### Gate status

| Gate | Status | Evidence (all executed on 2026-11-22) |
|---|---|---|
| 1 Research | done | docs/01, docs/05 |
| 2 Design | done | docs/06-module-1-accounts-and-login.md |
| 3 Implementation: backend | done | `dotnet build`: 0 errors, 0 warnings |
| 3 Implementation: frontend | done | `web/` (React + TypeScript). `npm run build`: type check and build pass. Arabic RTL default, English LTR |
| 4 Unit tests | done | backend 66 passed, 0 failed. frontend 15 passed, 0 failed |
| 5 Integration tests | done | 70 passed, 0 failed, against real PostgreSQL |
| 6 End-to-end tests | done | 10 browser tests passed, 0 failed (Playwright, Chromium), on temporary databases |
| 7 Code review | done | fixes listed under "Review fixes" below |
| 8 Regression | done | full run after the review fixes: 66 + 70 + 15 + 10, all passed |

Totals: 161 automated tests executed, 161 passed, 0 failed, 0 skipped. Coverage percentage was not measured.

### Review fixes made in gate 7

- Login now spends the same time on unknown phone numbers as on real accounts (stops finding accounts by timing).
- Phone validation rejects digits followed by other text (found by a test).
- The website renews the session only once at a time. Two renewals at the same moment would have sent a used refresh token and ended every session.
- The two-factor setup screen asks the server for a secret exactly once.
- Added protective response headers, `.gitignore` and `appsettings.Development.example.json`.
- Teacher database connections: no idle connections, capped pool per teacher.

### Not covered (honest list)

- The single-device rule and the lockout are tested through the API, not in the browser.
- No performance or load test was run for this module.
- Test coverage percentage was not measured.
### Backend endpoints (all implemented and tested)

| Method and path | Who | What |
|---|---|---|
| POST /api/auth/login | anyone | phone + password (+ device id for students) |
| POST /api/auth/two-factor/setup | staff, first login | returns the authenticator secret |
| POST /api/auth/two-factor/verify | staff | 6-digit code, returns the session |
| POST /api/auth/refresh | anyone with a refresh token | new session; also chooses or switches teacher |
| POST /api/auth/logout | anyone | cancels the refresh token |
| POST /api/auth/accept-invite | staff | sets the password with the one-time invite code |
| GET /api/auth/tenants/{slug} | anyone | teacher name and logo for the teacher's link |
| GET /api/profile | member of a teacher | own row in that teacher's database |
| GET, POST /api/admin/tenants | platform admin | list and register teachers |
| PUT /api/admin/tenants/{id}/status | platform admin | turn a teacher on or off |
| POST /api/admin/tenants/{id}/teacher-invite | platform admin | new invite code (password reset) |
| GET, POST /api/admin/academic-terms | platform admin | school term dates |

### Where the code is

- Services: `E-Learning.Services/Auth`, `/Admin`, `/Profile`, `/Security` (Totp, TokenService, SecureCode, AccountInvite).
- Controllers: `E-Learning.Presentation/Controllers`.
- Wiring: `E-Learning/Extensions/ServiceCollectionExtensions.cs`, `E-Learning/Tenancy`, `E-Learning/Security`.
- Tests: `tests/ELearning.UnitTests`, `tests/ELearning.IntegrationTests`, `web/src/frontend.test.ts`, `web/e2e`.
- Website: `web/src` (pages, components, i18n, api, auth).

### How to run the tests

`dotnet test E-Learning.sln` (needs local PostgreSQL; the server settings are read from `E-Learning/appsettings.Development.json`, or from the `ELEARNING_TEST_POSTGRES` environment variable). Each run creates its own databases named `eltest_...` and deletes them at the end.

### Security review notes so far

- Verified by tests: same answer for unknown phone and wrong password; lockout after 5 wrong tries; two-factor codes cannot be reused; guessing two-factor codes locks the account even when the password is known; a challenge token is refused as a login token; changed and expired tokens are refused; refresh tokens rotate and reuse ends all sessions; suspended membership and turned-off teacher lose access at once; students and teachers cannot call admin endpoints; connection strings, password hashes and two-factor secrets never appear in responses; two-factor secret, refresh token and invite code are not stored as plain text.
- Bug found by a test and fixed: a phone number followed by other text (for example `01012345678; DROP TABLE ...`) was accepted as a valid phone. No injection was possible (queries are parameterised), but the input is now rejected.
- Known limits: two-factor secrets are encrypted with ASP.NET Data Protection keys kept on the server's disk; production must store these keys in a safe, persistent place. Rate limiting is per IP address and in memory (one server only).

## Module 2 — Teacher management — COMPLETE

Requirements: docs/01 (T-03 to T-10, A-02, A-03, S-04). Design notes: docs/07-module-2-teacher-management.md.

| Gate | Status | Evidence (executed on 2026-11-23) |
|---|---|---|
| 1 Research | done | docs/01 |
| 2 Design | done | docs/07 |
| 3 Implementation: backend | done | `dotnet build`: 0 errors, 0 warnings |
| 3 Implementation: frontend | done | pages in `web/src/pages/teacher` (students, groups, centers, assistants, activity log), Arabic and English; `npm run build` passes |
| 4 Unit tests | done | no new pure logic in this module; backend 66 and frontend 15 unit tests still pass |
| 5 Integration tests | done | 44 new tests; full suite 114 passed, 0 failed, real PostgreSQL |
| 6 End-to-end tests | done | 6 new browser tests; all 16 browser tests passed, 0 failed |
| 7 Code review | done | imports tidied; shared invite dialog reused instead of copied |
| 8 Regression | done | 66 + 114 + 15 + 16 = 211 tests, all passed |

Rules verified by tests: a teacher cannot read, change, suspend or unlock another teacher's student; students get 403 on all staff endpoints; assistants get 403 on assistants and activity log; the parent phone is masked for assistants and kept when an assistant edits a student; every assistant change is logged automatically and a failed change leaves no log row; suspension works on the next request; device changes are limited to 2 per term per account, shared across teachers.

Not covered: no load test; competitor ideas (Excel import, QR attendance cards) are not built; assistants have one fixed permission set (no per-assistant permissions yet).

## How to run the browser tests

- Normal way: `powershell -File scripts\run-e2e.ps1` (starts everything on temporary databases, runs the tests in short sessions, cleans up).
- On this development machine, inside the assistant's tool, any single process tree that ran the browser for more than about 70 seconds was frozen and closed from outside (cause not found; an endpoint protection service is running on the machine and may be related). The tests themselves pass. Workaround that was used for the evidence above: `powershell -File scripts\run-e2e.ps1 -ServersOnly` in one terminal, then in `web`: `npx playwright test e2e/accounts-and-login.spec.ts` and after it `npx playwright test e2e/teacher-management.spec.ts`.

## Session of 2026-11-26: what was found and done

- Module 3 code, design note (`docs/08`), integration tests and browser tests were already in the repository, but this file still said NOT STARTED. On this date: `dotnet build` 0 errors 0 warnings, backend unit tests and frontend unit tests pass. The integration and browser tests were NOT run, because `E-Learning/appsettings.Development.json` (PostgreSQL password, not in git) is missing on this machine.
- Module 4 was built (see below).


## Owner request of 2026-11-26: codes by email + new design — IMPLEMENTED, TESTED 2026-11-30

- Every account has an email (required for teachers and assistants, optional for students). Hub migration `EmailCodes`.
- Staff login: after the password, a 6-digit code is emailed (10 minutes, works once, wrong codes count towards the lockout, resend at most once a minute). The authenticator app (TOTP) was removed.
- Invites for teachers and assistants are emailed; the code is no longer shown on screen. Teacher can resend an assistant's invite; admin can resend a teacher's.
- New "forgot password": emails a reset code (60 minutes). Same answer for unknown numbers.
- The platform owner can email one unused subscription code from the codes page (logged in the platform audit log, masked address, never the code).
- An account that already has a password keeps its email when someone adds the same phone again (stops redirecting another person's codes).
- Sending: Resend (`Email:Provider = Resend`, `Email:ResendApiKey`, `Email:From` with a domain verified in Resend). Without a key, `Provider = File` saves each email in `email-outbox/` (open the .html file to see it).
- New visual design: `web/src/styles.css`, `components/layouts.tsx`, `components/ui.tsx`, `index.html` (indigo theme, sidebar on desktop, bottom tab bar on phones, dark mode).
- Evidence on 2026-11-26: `dotnet build` 0 errors 0 warnings; backend unit tests 86 passed (TOTP tests removed, 8 email tests added); frontend 21 passed; `npm run build` passes. Integration tests (rewritten for emailed codes, new tests for resend, forgot password, failed provider, emailing a code) and the 24 browser tests were NOT run: PostgreSQL settings are still missing on this machine. Nothing was checked in a real browser.



## Owner decisions step 3 (docs/10: D2.1, D4.1/D4.2, D4.6, D2.4/D4.5, D2.3, D1.4, D3.3) — IMPLEMENTED, TESTED 2026-11-30

- D2.1 Permissions per assistant: Students, Groups, Attendance, Payments, ExtraColumns, Codes (flags on the hub membership, read on every request by the tenant middleware; `[RequirePermission]` on actions; `PUT /api/assistants/{id}/permissions`). Existing assistants keep everything (migration default 63). The board hides payments/columns the assistant may not see; the menu hides pages.
- D4.1/D4.2 Payment per month or per lesson: teacher settings table (one row), asked on the teacher's first visit (`/setup`), changeable on "My page". Per lesson: `lesson_payments`, `PUT /api/board/lesson-payments`; the Unpaid filter follows the mode.
- D4.6 Make-up: attendance status MadeUp; a visit record in the host group with `make_up_for_date`; `POST/DELETE /api/board/make-ups`, candidates search; guests listed under the host board.
- D2.4/D4.5 QR cards: `students.card_code` made when cards are first printed (`/cards?groupId=`), scanning (`POST /api/board/scan`) with the phone camera (BarcodeDetector, Chrome) or by typing the code.
- D2.3 Sign-up on the teacher's link (`/t/<slug>`, public `/api/public/teachers/{slug}/groups|join`), waiting list for staff (`/join-requests`), approve into a group of the same grade, or reject.
- D1.4 Teacher profile: subject, bio, logo and photo (hub `tenant_images`, PNG/JPEG/WebP checked from the file, max 1 MB), public page `/t/<slug>`; owner sets a custom domain (`PUT /api/admin/tenants/{id}/domain`), the website looks it up (`/api/auth/tenants/by-domain`, `VITE_MAIN_HOSTS`). DNS and hosting are still needed for a real domain.
- D3.3 Teachers selling codes: owner assigns a batch to a teacher; such codes work only at that teacher (`Code.OtherTeacher`); teacher page `/codes` (stats, hand out with a note, email a code).
- Migrations: hub `PermissionsBrandingCodeSales`; teacher `PaymentsMakeUpsCardsJoin`.
- Evidence on 2026-11-30: `dotnet build` 0 errors 0 warnings; backend unit tests 86 passed; frontend 21 passed; `npm run build` passes; new integration test files (AssistantPermissionsTests, BoardExtrasTests, JoinRequestTests, BrandingAndTeacherCodesTests) compile; 24 browser tests listed (01 now also answers the payment question). NOT run: integration and browser tests. Nothing checked in a real browser; the camera scanner was never tried on a phone.

Next: run every test against PostgreSQL (password still missing in appsettings.Development.json), then the questions for Module 5.

## Owner decisions L1 to L11 (docs/10): step 1 (login and accounts) and step 2 (owner's dashboard) — IMPLEMENTED, TESTED 2026-11-30

Step 1, login and accounts:
- Login box takes mobile number, email or username. Usernames and emails are unique (case-insensitive, stored lower case).
- Every login (owner, teacher, assistant, student) needs the code sent by email. Students must send the same device id with the code.
- Email is required for new students; the teacher can replace a student's email, an assistant can only fill a missing one.
- Teachers and assistants are created with a username and a first password (by the owner, or by the teacher for assistants). They must change it at the first login: until then the API answers 403 `Auth.PasswordChangeRequired` (except `/api/profile` and `/api/account`). Emailed invites for staff are gone; "forgot password" still emails a reset code.
- Owner and teacher can set a new first password (`PUT /api/admin/tenants/{id}/teacher-password`, `.../assistants/{id}/password`, `PUT /api/assistants/{id}/password`).
- Student on a second device: refused, the first device is logged out at once (middleware returns `Auth.DeviceBlocked`), the account stays locked, and an alert is written in the teacher database of every teacher of that student (bell for teacher and assistants, `GET /api/alerts`). Clearing the device (assistant, teacher or owner) unlocks it and closes the alert. No limit per term.
- Migrations: hub `UsernamesAndDeviceLock`, `AccountLastLogin`; teacher `StaffAlerts`. The owner's username comes from `SeedAdmin:Username` (default `admin`).

Step 2, owner's dashboard (`/admin/dashboard`, `GET /api/admin/dashboard`, `/teachers`, `/security`):
- Numbers: teachers, assistants, students, new this week, active / ended / not activated subscriptions (read from every teacher database), codes, expected income = 30-day codes used x `Platform:StudentMonthlyFee` (50), new students per week (8 weeks).
- Per teacher: students, groups, assistants, codes, income, teacher's last login.
- Security: two-device locks (clear device), wrong-password locks (unlock), latest platform actions. Owner actions are now logged (TeacherRegistered, TeacherTurnedOn/Off, password resets, assistants added, unlocks).

Evidence on 2026-11-30: `dotnet build` 0 errors 0 warnings; backend unit tests 86 passed; frontend unit tests 21 passed; `npm run build` passes; integration tests rewritten and added (device lock, alerts, usernames, first password, owner dashboard) and compile; 24 browser tests listed. NOT run: integration and browser tests (PostgreSQL password still a placeholder in E-Learning/appsettings.Development.json). Nothing checked in a real browser.

Next: step 3 (D2.1 permissions per assistant, D4.1/D4.2 payment per lesson or per month, D4.6 make-up lessons, D4.5/D2.4 QR cards, D2.3 student self-registration, D1.4 teacher branding, D3.3 teachers selling codes), then the questions for Module 5.

## Module 4 — Monthly tracking board — INCOMPLETE (resume here)

Requirements: features PDF, "المساعد" section (monthly board, attendance present/late/absent, payment, extra columns, quick filters, every assistant click logged). Design notes: `docs/09-module-4-tracking-board.md`.

| Gate | Status | Evidence (executed on 2026-11-26) |
|---|---|---|
| 1 Research | done | features PDF; competitor notes in docs/research (QR cards, cash closing: not built, listed as limits) |
| 2 Design | done | docs/09 |
| 3 Implementation: backend | done | 4 new tables (migration `TrackingBoard`), `TrackingBoardService`, `TrackingColumnService`, `LessonCalendar`, 2 controllers. `dotnet build`: 0 errors, 0 warnings |
| 3 Implementation: frontend | done | `web/src/pages/teacher/BoardPage.tsx` + `boardLogic.ts`, menu link "اللوحة الشهرية", Arabic and English. `npm run build` passes |
| 4 Unit tests | done | backend 94 passed (11 new: lesson dates, Saturday week, Egypt date in winter and summer time). frontend 21 passed (6 new) |
| 5 Integration tests | PASSED 2026-11-30 | `tests/ELearning.IntegrationTests/Tracking/TrackingBoardTests.cs`, 14 tests incl. concurrent clicks, assistant activity log, student 403. Compile cleanly. Needs PostgreSQL settings |
| 6 End-to-end tests | PASSED 2026-11-30 | `web/e2e/04-tracking-board.spec.ts`, 3 tests (Playwright lists them). Needs PostgreSQL settings |
| 7 Code review | done (self-review) | fixes: filter reset when changing group; activity log shows Arabic/English names for the new record types |
| 8 Regression | NOT DONE | needs gates 5 and 6 |

To finish Modules 3 and 4: create `E-Learning/appsettings.Development.json` from `appsettings.Development.example.json`, then run `dotnet test E-Learning.sln` and `powershell -File scripts\run-e2e.ps1`, fix what fails, and record the numbers here.

## Module 3 — Subscription codes — INCOMPLETE (see the session note above)
Requested: the platform owner generates two code types (30-day subscription, free week of 7 days), one or many per batch, optional last date to redeem, searchable table, copy and export, statuses Available / Redeemed / Expired / Revoked, who redeemed and when, revoke unused codes, statistics per type, audit log of generate / redeem / revoke, student redemption screen showing type, start and end dates. Tests must include concurrent redemption.

Already in place: hub tables `code_batches` and `codes` (with a concurrency token), secure code generator `SecureCode` (unit tested), teacher table `subscription_periods`.

Open point for the design step: docs/02 described an "activation code" that opens the account and starts the trial. The new request describes a "free week code" for trials and promotions. The design must say whether these are the same code. Stacking rule already agreed in docs/02 (D6): redeeming before the end adds to the end of the current period.

## Module 11 — Platform Owner Dashboard (owner request of 2026-11-22) — NOT STARTED

A separate area for the platform owner, never reachable by teachers. It will be built in parts, because most parts show data that other modules produce:

| Part | Needs | 
|---|---|
| Internal roles (Super, Support, Finance, Technical, Content) with fine permissions, and an audit log of admin actions | Module 1 (done). This part comes first. |
| Teacher management: search, filter, profile, counts, activity | Module 2 |
| Student management across teachers, device and activation status | Modules 2 and 3 |
| Subscription codes | Module 3 |
| Overview numbers and charts, growth analytics | Modules 2, 3 |
| Financial management, refunds, gateway reconciliation | Module 10 (needs Paymob account) |
| AI usage and cost | Module 6 (needs AI provider key) |
| Support tickets | independent, can be built any time after the internal roles |
| Platform configuration, system monitoring | after the providers exist; secrets must never reach the frontend |

Existing today from Module 1: admin login with two-factor, list of teachers, register teacher, turn a teacher on or off, new invite code, academic terms.
## Module 11, phase 1 (2026-12-03): the owner's money — IMPLEMENTED

- Decisions: docs/16. Income = paid (30-day) codes on the day they are used; packages and lesson cash are not counted.
- Hub migration `OwnerFinance`: `codes.used_price` (the fee of the day; old paid codes set to 50, the only fee so far; the dashboard uses it too, so changing the fee no longer changes past income) and `expenses`.
- `GET /api/admin/finance?month=yyyy-MM`, `POST|DELETE /api/admin/finance/expenses`; owner only, changes written to the platform log. Months follow Egypt's calendar. Website: "الإدارة المالية".
- Tests: `FinanceTests` (3), `web/e2e/14-finance.spec.ts` (1). Totals at that commit: unit 185, integration 285, frontend 43, browser 60, all passing.
- Phase 3 (done; unit 185, integration 293, frontend 43, browser 65, all passing): support. Hub migration `SupportTickets` (`support_tickets`, `support_messages`), `SupportService`, `/api/support` and `/api/admin/support`, pages "/support" and "/admin/support", unread number in the menu, email on each answer. A ticket is visible only to the opener and the side it was sent to. Tests: `SupportTests` (5), `web/e2e/15-support.spec.ts` (4).
- Phase 2 (done): unit 185, integration 288, frontend 43, browser 61. In the full run 287 of 288 integration tests passed; the one failure was a timing-dependent exam test (4-second window on a busy machine), now 20 seconds, then passed 3 times alone and with its class (the full suite was not repeated). Contents: `/api/admin/dashboard/teachers/{id}` and `/growth`, page "/admin/teacher/{id}", growth charts, packages 80% used; `OwnerTeacherTests` (3).
- Next: support for teachers and students (O3, O9–O12).

## Module 8 (2026-12-01): WhatsApp messages to parents — IMPLEMENTED (fake sender)

- Decisions: docs/15 (service chosen later; each teacher's own number; a separate monthly WhatsApp package like the AI ones; used up = stop and tell the teacher; each kind on/off; the teacher's month-end day for the report).
- Hub migration `WhatsAppPackages`: `message_plans`, `message_subscriptions` (guarded `messages_used`). Teacher-database migration `WhatsAppMessages`: `parent_messages` (kind, status Sent / Failed / NoPackage / NoNumber, unique `event_key` so an event is never sent twice), and in `teacher_settings`: WhatsApp number, four on/off switches (on for existing teachers), report day (0 = last day).
- `ParentMessenger`: only parents with consent; one message per event key; takes one message from the month (given back when the send fails). Hooks: closing a lesson → absences; approving an exam → the grade (first approval). `ParentMessagesJob` (hosted service, every 15 minutes, all active teachers; off in the integration tests with `WhatsApp:RunJob=false`): homework closed in the last 7 days with nothing handed in (activated students, no open extension), and the monthly report on the teacher's month-end day from 6 pm Cairo time (attendance, homework, exam average, points and place).
- `IWhatsAppSender` + `FakeWhatsAppSender` (keeps the messages; numbers ending in 0000 fail, to try failures). Owner `/api/admin/whatsapp/*`; teacher `/api/whatsapp` (status, `PUT settings`, `GET messages` with kind/status filters). A message problem never fails the click that caused it.
- Website: owner "باقات الواتساب"; teacher "واتساب أولياء الأمور" (package, alert for not-sent messages, number, kinds, month-end day, log).
- Tests: unit 185 (+3), integration 282 (+6, `WhatsAppTests`), frontend 43, browser 01–13 + screenshots all passing (`web/e2e/13-whatsapp.spec.ts`, 2 new).

## Module 7 (2026-12-01): points, leaderboards, analytics — IMPLEMENTED

- Decisions: docs/14.
- Points are computed, not stored (`PointsRules`, `PointsService`): attendance (present, late, made up) × value; approved homework of lessons in the period = on-time points (handed in before the deadline or the student's extension) + mark points × percentage; best approved attempt of each exam that started in the period = mark points × percentage. Values per teacher (`teacher_settings`, migration `PointsSettings` with the defaults 1 / 2 / 3 / 10 and follow-up lines 2 / 2 / 50% for existing teachers).
- `GET /api/points/leaderboard?gradeLevel&period=month|term` (staff), `GET /api/my/points?period` (student: own year, own place in the year and in the group), `GET|PUT /api/points/settings` (PUT teacher only). Month = Egypt calendar month; term = the owner's current academic term (else since 1 September). Hidden students are left out of the lists but see their own place; equal points share a place.
- `GET /api/analytics?month=yyyy-MM` (teacher only): attendance per group and rate, most absent, money (per month: paid rows; per lesson: attended lessons without a payment tick), homework and exam averages per group, the 5 weakest questions and topics (3+ graded answers), and the follow-up list (absences in a row from the latest lessons, missed homework of the month without an open extension, grades dropped).
- Website: "المتصدرين" (staff) and the student's page from the home card; "الإحصائيات" (teacher) with the point values and follow-up lines.
- Tests: unit 182 (+8), integration 276 (+3, `PointsTests`), frontend 43, browser 01–12 + screenshots all passing (`web/e2e/12-points.spec.ts`, 2 new).
- Fixed on the way (found by the browser tests): the AI page's chat limit, the point values, opening a chat conversation and the make-up search could take an old server answer over what the teacher had just typed (React runs effects twice while developing; a slow network does the same). Late answers are now ignored. The browser test run also waits up to 30 s for a database connection (it opens a new one per query).

## Module 6, phase 1 (2026-12-01): AI packages, booklet, question writing, grade suggestions — IMPLEMENTED

- Decisions: docs/13 (OpenAI; monthly packages set by the owner, bought through Paymob later, turned on by the owner until then; used-up = wait for next month; assistants use the teacher's package and the teacher sees who used how much; questions from the booklet or the curriculum; grades are suggestions only).
- Hub migration `AiPackages`: `ai_plans`, `ai_subscriptions` (amounts copied from the plan; `questions_used`/`gradings_used` raised with one guarded UPDATE so two uses at once never pass the limit; checks in the database too), `ai_usages` (who, what, how many, given back or not).
- Teacher-database migration `AiMaterialAndSuggestions`: `chapter_materials` (one PDF per chapter), `ai_points`/`ai_reason` on homework answers and exam answers.
- Owner: `/api/admin/ai/plans` (list, create, edit, hide), `/api/admin/ai/teachers` (list with this month), `.../{tenantId}/activate` (30 days from now, replaces a running month), `.../stop`. All written to the platform log.
- Staff (Exams permission): `GET /api/ai/status` (per-person use for the teacher only), `POST /api/ai/questions/generate` (returns the same preview as the Word/Excel import; saved with `POST /api/questions/import`; only usable questions are counted, the rest and failures are given back), `POST /api/ai/suggest/homework|exam/{answerId}` (written and photo answers; points rounded to halves and capped; stored next to the answer; staff reviews only, never in the student's result), `/api/ai/chapters/{id}/material` (upload, info, file, delete).
- AI service: `IAiProvider`; `OpenAiProvider` (Responses API, strict JSON schema, the booklet as `input_file`, photos as `input_image`); `FakeAiProvider` (default, fixed answers, no cost). Settings section `Ai` (Provider, ApiKey, Model) — the key goes only in appsettings.Development.json / the server environment.
- Website: owner page "باقات الذكاء الاصطناعي"; teacher page "الذكاء الاصطناعي" (meters, who used how much); booklet bar and "توليد أسئلة بالذكاء الاصطناعي" in the bank; "اقتراح درجة بالذكاء الاصطناعي" with "استخدم الاقتراح" in homework and exam grading.
- Tests: unit 174 (+6), integration 273 (+17: `AiPackageTests`, `AiTeachingTests`, `ChatTests`), frontend 43, browser 01–11 + screenshots all passing (`web/e2e/11-ai.spec.ts`, 5 new).
- Chatbot (A11–A15): teacher-database migration `Chatbot` (`chat_threads`, `chat_messages`, `teacher_settings.chat_daily_limit` default 20). Student `/api/my/chat` (chapters of their year with a booklet, own conversations, daily limit and used today), staff `/api/ai/chat` (teacher helper; `PUT /api/ai/chat/settings` teacher only). Kinds: Lesson (answers only from the booklet, sent as a PDF), Mistake (own approved answer only; the question, choices, right answer, model answer and the student's answer are given to the AI), TeacherHelper. Each answer takes one grading (given back on failure); the last 12 messages are sent; 60 messages per conversation. Privacy: conversations are returned only to their owner (no staff endpoint); in "who used how much" students are one line without names. Website: student "اسأل المساعد الذكي" (home card, page, "اسأل المساعد: ليه إجابتي غلط؟" on wrong answers in approved results), teacher "المساعد الذكي", the daily limit on the teacher's AI page.
- Not yet tried against the real OpenAI (no key): the request and answer handling are covered by unit tests with a fake server.

## Module 5, phase 3b (2026-12-01): import from Word / Excel, PDF exams — IMPLEMENTED

- Import (E2): `GET /api/questions/import/template?format=xlsx|docx`, `POST /api/questions/import/preview` (file + chapter + default difficulty and marks → every question with its problem codes, nothing saved), `POST /api/questions/import` (the kept questions, all or nothing). Reads .xlsx, .docx, .csv (UTF-8 or Arabic Windows-1256, comma / semicolon / tab) and .txt with no extra library (`QuestionImport.cs`: zip + XML, no DTDs). Word format: numbered questions, lettered choices (أ) ب) or a) b), or Word's own list), `الإجابة:` or a * before the right choice, optional `الصعوبة:` `الدرجة:` `النوع:` `الموضوع:` `الإجابة النموذجية:`. Arabic letters and digits are normalised (أ/ا, ٢/2). Limits: 5 MB, 300 questions.
- PDF exam (E2): `POST /api/exams/papers` (real PDF only, read from the bytes, 20 MB), then the exam is created with `paperId` + `answerSheet` (type, number of choices and the right one, true/false answer, model answer, marks). The sheet becomes hidden questions (`IsAnswerSheet`, no chapter, "سؤال 1"... with choices أ ب ج د) so timing, saving, auto-grading, staff grading, approval and the honour board work unchanged; never shuffled; never shown in the bank or usable in homework/other exams; deleted with the exam. Staff `GET /api/exams/{id}/paper`; student `GET /api/my/exams/attempts/{id}/paper` (own attempt only).
- Migration `ExamPapersAndImport`: `exam_papers`, `exams.paper_id`, `questions.is_answer_sheet`, `questions.chapter_id` nullable with check "answer sheet or chapter".
- Website: "استيراد من Word أو Excel" in the bank (templates, preview with problems per question, untick, save); "امتحان PDF" in the new exam dialog (upload, number of questions, type/right answer/marks per row); the student's exam page shows the PDF with pdf.js (legacy build, loaded only for PDF exams, works on phones that cannot show a PDF in a frame) above the answer sheet; the results page can show the paper.
- Tests: unit 168 (+21), integration 256 (+7, `ImportAndPaperTests.cs`), frontend 43, browser 01–10 + screenshots all passing (`web/e2e/10-import-and-pdf.spec.ts`, 4 new).
- Test helper fix: the shared admin login now logs in again before its 30-minute token runs out (the full run passed 30 minutes and the owner tests at the end failed with 401).
- Note: vitest must be started from a path with a capital drive letter (PowerShell `C:\...`); from Git Bash (`/c/...`) it loads itself twice and finds no tests.

## Module 5, phase 3a (2026-11-30): online exams — IMPLEMENTED

- Teacher database migration `Exams`: exams, exam_questions (fixed list), exam_rules (chapter/topic + difficulty + count + marks each), exam_groups, exam_attempts (unique per exam, student and attempt number), exam_attempt_questions (the student's own order and choice order, the answer and its grade), exam_page_events.
- Timing (E8): fixed time (everyone ends together) or an open window (own duration from the start, never past the end); attempts 1–10. The server keeps the clock; an attempt whose time ran out is handed in with what was saved the first time anyone looks (`TimedOut`).
- Anti-cheating (E10): question order and choice order shuffled per student (optional); with rules each student gets their own questions with the same difficulty mix (no repeats within an attempt); leaving the page (visibilitychange) is recorded with times, shown to the teacher. Choices are answered by their bank number, so a shuffled order never changes grading.
- Grading and results (E11, E12): multiple choice / true-false graded at hand-in; written / photo graded by staff with the model answer; approval required; students see score and right answers only after approval. Results table: state, score, attempts, left-page count, timed out.
- Honour board (E17): top 10 by best approved score; hidden students left out; equal scores share a place; students see it only after the exam ends.
- Website: "الامتحانات" (create with fixed questions or rules; results page with grading dialog and honour board); student "امتحاناتي" on the home page and the exam page with a countdown from the server's clock.
- Tests: unit 147 (+6), integration 249 (+8, `ExamTests.cs`), frontend 43, browser 01–09 + screenshots all passing (`web/e2e/09-exams.spec.ts`, 3 new).

## Module 5, phase 2b (2026-11-30): quiz after homework, lock, reopening, board, reminder — IMPLEMENTED

- Teacher database migration `HomeworkQuizAndReopen`: homework_extensions (a new deadline per student and lesson), quiz_attempts (unique per hand-in and try number), quiz_attempt_questions.
- Quiz (E7): set per homework (questions 0–30, pass %, tries 1–10). Checked at creation: enough multiple choice / true-false questions in the homework's chapters, not counting the homework's own. Opens after the hand-in; each try draws questions not used in earlier tries first; an unfinished try continues with the same questions; graded at once; right answers only in the result.
- Lock (E7): a handed-in homework whose quiz is not passed locks the group's next homework (answers and hand-in refused with `Homework.LockedByQuiz`; the page links to the quiz). A missed homework does not lock (it already counts as zero).
- Staff (E14): reopen a missed homework for one student for N hours (1–168); start the quiz tries over. Hand-ins table shows the quiz result and own deadlines.
- Board (E13): each lesson shows its homework (open, handed in, graded score, not handed in = 0) for staff with "Exams"; filter "MissedHomework". Hidden (and the filter refused) without the permission.
- Reminder (E15): the student's home shows homework closing within 6 hours and quizzes still to pass.
- Not done: mock server support for homework (the mock board sends an empty homework list).
- Tests: unit 141 (+8: quiz picking, pass mark), integration `HomeworkQuizTests.cs` (5, passed; whole suite 241 passed), browser 39 passed, browser `web/e2e/08-quiz-and-lock.spec.ts` (2).

## Module 5, phase 2a (2026-11-30): homework — IMPLEMENTED

- Teacher database migration `Homework`: homeworks, homework_questions (marks copied from the bank), homework_targets (one per group and lesson; unique per group + lesson date), homework_submissions (one per student and lesson), homework_answers (one per question), answer_photos.
- Opening and closing times from the group schedule (`HomeworkSchedule`): opens when the lesson ends, closes N hours (0–72) before the next lesson, never before it opens. Egypt time to UTC in `LessonCalendar.EgyptToUtc`.
- Staff (`/api/homework`, "Exams" permission): create for a lesson of one or more groups of one year from bank questions; list; hand-ins per group with states (not open yet, open, handed in, graded, not handed in = zero); review with the model answer; grade written/photo answers (up to the question's marks, halves allowed); approve (only when everything is graded); delete only while no student started.
- Student (`/api/my/homework`): list on the home page; solve page saves every answer at once; photo of a handwritten solution (real image, 4 MB); hand in once (unanswered = zero); right answers, model answers and marks only after approval. Needs a running subscription (`Subscription.Required`). Only the own group's homework, own photos, and pictures of questions in that homework.
- Website: "الواجبات" page (new homework dialog with question picker), hand-ins page with grading dialog; student "واجباتي" on the home page and the solve page. The pages load on demand (equation library not in the main bundle).
- Not yet (phase 2b): quiz after homework and the lock, reopening for one student, homework on the board, reminder before closing, mock server support.
- Tests: unit 133 (+16: schedule, grading, states), integration `tests/ELearning.IntegrationTests/Exams/HomeworkTests.cs` (10, passed; whole suite 236 passed), browser `web/e2e/07-homework.spec.ts` (5).

## Module 5, phase 1 of 3 (2026-11-30): chapters, topics, question bank — IMPLEMENTED

Decisions: `docs/12-module-5-exams-decisions.md` (E1–E18). Phases: 1 bank, 2 homework + quiz, 3 exams + grading + board + honour board.

- New assistant permission "Exams" (64; All is now 127). Hub migration `AssistantExamsPermission`: assistants that had every permission (63) get 127; limited assistants stay limited.
- Teacher database migration `QuestionBank`: chapters, topics (per school year, ordered, archived not deleted, unique names among those in use), questions (4 types, difficulty, points, LaTeX equations between \( \), optional picture, true/false answer, model answer), choices (2–6, exactly one right), question pictures (real PNG/JPEG/WebP only, 1 MB).
- API: `/api/chapters`, `/api/topics`, `/api/questions`, `/api/questions/images` (staff with "Exams"; students refused).
- Website: "بنك الأسئلة" page (chapters tree + questions with filters), question editor with an equation editor (MathLive, loaded only when opened) and KaTeX display (chemistry with \ce{}). Dialogs: Escape now closes only the top dialog.
- Not yet: import from Word/Excel and whole-exam PDF upload (E2) come with phase 3; AI question generation is Module 6.
- Tests: unit 117 (+6), integration `tests/ELearning.IntegrationTests/Exams/QuestionBankTests.cs` (13, passed), frontend 43 (+7: equation splitting, mock bank), browser `web/e2e/06-question-bank.spec.ts` (4).

## Full test run of 2026-11-30 (guide: docs/11-platform-guide-and-testing.md)

- Backend unit tests: 111 passed (25 new in `tests/ELearning.UnitTests/Rules/Step3RulesTests.cs`).
- Integration (white-box) tests on real PostgreSQL: 213 passed (final run before the commit). First run: 210/212; the 2 failures were test timing (60-second email interval), fixed in the tests.
- Browser (black-box) tests: 28 passed on fresh databases, including the new `web/e2e/05-roles-and-rules.spec.ts` (visitor join, assistant without permissions, student second device, codes sold by the teacher). `99-screenshots.spec.ts` refreshes `docs/screenshots` (34 pictures).
- Mock server: `web/mock/` (`npm run mock`), 15 HTTP tests in `web/src/api/mockApi.test.ts`, 5 browser checks in `web/e2e/mock-smoke.spec.ts` (run by hand).
- Frontend unit tests: 21 passed. `npm run build` OK.
- Real problems found and fixed: table headers were not exposed as column headers (added scope="col", 61 places); login subtitle said "mobile number" only; menu items without icons.
- Still not checked: QR camera scan on a real phone.

## Research

- Competitor research: DONE on 2026-11-22, in `docs/research/competitor-research.md` (about 30 products, feature matrix against the 8 closest, sources). Nothing was tested hands-on: "verified" there means stated in a published source.
- Findings that change our plan (to be decided module by module, not yet implemented):
  - Egyptian competitors offer QR/barcode attendance with student cards, offline attendance, daily cash closing, Excel import (relevant to Modules 2 and 4).
  - Hader sells a student card for 75 EGP per year; our plan is 50 EGP per 30 days. Pricing needs the owner's attention.
  - Egypt's data protection law (151/2020) regulations were issued 1 Nov 2025: licensing, parental consent for children's data, and a permit to send data abroad (this covers sending students' answers to a foreign AI provider). A local lawyer is needed before the pilot.
  - Sending WhatsApp reports from the teacher's own number needs the WhatsApp Business API with opt-in and approved templates (Module 8).

## Blockers and external configuration needed from the owner

| Item | Needed for | Status |
|---|---|---|
| AI provider API key | Module 6 | not requested yet |
| WhatsApp Business provider account | Module 8 | not requested yet |
| Video / live streaming provider account | Module 9 | not requested yet |
| Paymob merchant account | Module 10 | not requested yet |
| Hosting inside Egypt | data residency claim | not configured; do not claim it yet |
| Email sending: Gmail App Password (Provider=Smtp, chosen 2026-11-26) or a Resend key | login codes, invites, password reset, emailed subscription codes | Gmail SMTP working (test email sent); App Password is in appsettings.Development.json (gitignored). Rotate it before going live |

## Known issues

- git is now installed (checked 2026-11-26); the project has a history from commit "Add project files.".
- Node is now version 24 (checked 2026-11-26). The frontend still uses Vite 4; upgrading to Vite 5+ is now possible but not done.
- The unused empty projects `E-LearningHub.API`, `.Presentation`, `.Services`, `.Services.Abstraction`, `.Shared` and the orphan folder `E-Learning.Infrastructure` are still in the solution folder.
