# Module 6 — AI: the owner's decisions (2026-12-01)

Asked in Egyptian Arabic, in two rounds of four questions. Builds on docs/12 (E2: AI question generation, E3: teacher's material per chapter, E11/E12: AI grade suggestion reviewed by a person).

| # | Topic | Decision |
|---|---|---|
| A1 | AI provider | **OpenAI** (ChatGPT API). The owner holds one API key for the whole platform (kept as a secret, never in git). The code talks to the provider through one interface so it can be changed later. |
| A2 | Who pays | **The teacher buys a package.** |
| A3 | What a package is | **A monthly package with fixed amounts** (for example: N generated questions + M AI gradings per month). What is not used ends with the month. |
| A4 | Packages and prices | **Set by the owner in the dashboard**: several packages (name, price, number of generated questions, number of gradings), editable at any time. |
| A5 | Buying a package | **Through Paymob (Module 10).** Until Paymob is built, **only the owner can turn a package on for a teacher** (for a trial or as a gift). Every activation is recorded. |
| A6 | Order of work | **Module 6 first**, with owner activation; real buying starts when Module 10 is done. |
| A7 | Package used up before the month ends | **The teacher waits for the next month.** AI stops for that teacher; manual grading keeps working. |
| A8 | Assistants | **Yes**: an assistant with the "Exams" permission uses the teacher's package. Every use is recorded with who did it, and the teacher sees who used how much. |
| A9 | Question generation source | **Both**: from the teacher's material (PDF / booklet uploaded per chapter) when it exists, otherwise from the year, chapter and topic names. The teacher picks which generated questions to keep (E2). |
| A10 | AI grading | **A suggestion only**: the AI puts a grade and a reason next to each written answer and each photo of a handwritten solution; the teacher or assistant accepts or changes it, then approves (E11, E12). Nothing reaches the student without approval. |
| A11 | Chatbot | **All three uses, built after generation and grading, at the end of Module 6**: students ask about the lessons (answers only from the teacher's material); students ask "why is my answer wrong?" after approval; a helper for the teacher in the question bank. |
| A12 | Chatbot cost | **Counted from the same gradings number** of the teacher's package: one chatbot answer = one grading. |
| A13 | Chatbot limit per student | **A daily limit set by the teacher** (messages per student per day). |
| A14 | Turning the chatbot off | **No: always on** while the teacher has a package with gradings left. |
| A15 | Privacy | **The teacher does not see what students ask the chatbot.** Conversations are visible to the student only; the teacher sees only how many chatbot answers came out of the package, as one line for all students. |

## Order of building inside Module 6

1. Packages (owner dashboard), owner activation, monthly usage counters, usage log per person.
2. Teacher's material per chapter (PDF upload).
3. AI question generation → preview → keep the chosen ones in the bank.
4. AI grade suggestions for written and photo answers (homework and exams).
5. Chatbot: student lesson questions, "explain my mistake", teacher helper.

## Still open

- Package prices and amounts (the owner enters them in the dashboard; no default prices are assumed in the code).
