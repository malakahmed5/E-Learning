// Black-box tests against the fake API (mock/mock-api.mjs): only HTTP requests and answers, per role.
// They make sure the mock server you test the website with behaves like the real rules:
// who may log in, what each role may open, and what is refused.

import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { createServer, type Server } from "node:http";
import type { AddressInfo } from "node:net";
// @ts-ignore: plain JavaScript module without types.
import { createHandler, LOGIN_CODE } from "../../mock/mock-api.mjs";

let server: Server;
let base = "";

beforeAll(async () => {
  server = createServer(createHandler());
  await new Promise<void>((resolve) => server.listen(0, "127.0.0.1", resolve));
  base = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
});

afterAll(() => {
  server.close();
});

async function call(path: string, options: { method?: string; body?: unknown; token?: string } = {}) {
  const response = await fetch(base + path, {
    method: options.method ?? "GET",
    headers: { "Content-Type": "application/json", ...(options.token ? { Authorization: `Bearer ${options.token}` } : {}) },
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });
  const text = await response.text();
  return { status: response.status, body: text ? JSON.parse(text) : null };
}

// Logs in with the password and the emailed code; returns the access token.
async function login(name: string, password: string): Promise<string> {
  const first = await call("/api/auth/login", { method: "POST", body: { login: name, password, deviceId: "test" } });
  expect(first.status).toBe(200);
  expect(first.body.status).toBe("TwoFactorRequired");
  const second = await call("/api/auth/two-factor/verify", { method: "POST", body: { challengeToken: first.body.challengeToken, code: LOGIN_CODE, deviceId: "test" } });
  expect(second.status).toBe(200);
  return second.body.accessToken;
}

describe("login", () => {
  it("refuses a wrong password and an unknown name with the same answer", async () => {
    const wrong = await call("/api/auth/login", { method: "POST", body: { login: "teacher", password: "nope" } });
    const unknown = await call("/api/auth/login", { method: "POST", body: { login: "nobody", password: "nope" } });
    expect(wrong.status).toBe(401);
    expect(unknown.status).toBe(401);
    expect(wrong.body.title).toBe(unknown.body.title);
  });

  it("refuses a wrong login code", async () => {
    const first = await call("/api/auth/login", { method: "POST", body: { login: "teacher", password: "Teacher123" } });
    const second = await call("/api/auth/two-factor/verify", { method: "POST", body: { challengeToken: first.body.challengeToken, code: "000000" } });
    expect(second.status).toBe(401);
    expect(second.body.title).toBe("Auth.InvalidTwoFactorCode");
  });

  it("stops a student on a second device before any code is sent", async () => {
    const response = await call("/api/auth/login", { method: "POST", body: { login: "blocked", password: "Student123" } });
    expect(response.status).toBe(403);
    expect(response.body.title).toBe("Auth.DeviceBlocked");
  });

  it("accepts the username, the phone number and the email", async () => {
    for (const name of ["teacher", "01055550001", "teacher@example.com"]) {
      const response = await call("/api/auth/login", { method: "POST", body: { login: name, password: "Teacher123" } });
      expect(response.status).toBe(200);
    }
  });
});

describe("what each role may open", () => {
  it("nobody gets in without logging in", async () => {
    expect((await call("/api/students")).status).toBe(401);
    expect((await call("/api/admin/dashboard")).status).toBe(401);
  });

  it("the owner sees the dashboard, but not a teacher's students", async () => {
    const token = await login("admin", "Admin12345");
    expect((await call("/api/admin/dashboard", { token })).status).toBe(200);
    expect((await call("/api/students", { token })).status).toBe(403);
  });

  it("the teacher sees students and assistants, but not the owner's pages", async () => {
    const token = await login("teacher", "Teacher123");
    expect((await call("/api/students", { token })).body.count).toBeGreaterThan(0);
    expect((await call("/api/assistants", { token })).status).toBe(200);
    expect((await call("/api/admin/dashboard", { token })).status).toBe(403);
  });

  it("the assistant without the payments permission cannot see or mark payments", async () => {
    const token = await login("assistant", "Assistant123");
    const board = await call("/api/board?groupId=1&year=2026&month=11", { token });
    expect(board.body.canSeePayments).toBe(false);
    expect(board.body.rows.every((row: { isPaid: boolean }) => row.isPaid === false)).toBe(true);
    const pay = await call("/api/board/payments", { method: "PUT", token, body: { studentId: 4, year: 2026, month: 11, isPaid: true } });
    expect(pay.status).toBe(403);
    expect(pay.body.title).toBe("Auth.PermissionDenied");
    expect((await call("/api/board?groupId=1&year=2026&month=11&filter=Unpaid", { token })).status).toBe(403);
  });

  it("the assistant cannot open the teacher-only pages and sees parents' numbers hidden", async () => {
    const token = await login("assistant", "Assistant123");
    expect((await call("/api/assistants", { token })).status).toBe(403);
    expect((await call("/api/audit-logs", { token })).status).toBe(403);
    const students = await call("/api/students", { token });
    expect(students.body.data[0].parentWhatsApp).toContain("*");
  });

  it("a student sees the subscription but no staff data", async () => {
    const token = await login("student", "Student123");
    expect((await call("/api/subscription", { token })).body.status).toBe("Active");
    expect((await call("/api/students", { token })).status).toBe(403);
    expect((await call("/api/board?groupId=1&year=2026&month=11", { token })).status).toBe(403);
  });
});

describe("the main actions", () => {
  it("a code works once: the second time it is refused", async () => {
    const owner = await login("admin", "Admin12345");
    const batch = await call("/api/admin/codes/batches", { method: "POST", token: owner, body: { type: "Subscription30", count: 1, redeemBefore: null, note: null } });
    const code = batch.body.codes[0];

    const student = await login("expired", "Student123");
    expect((await call("/api/subscription", { token: student })).body.status).toBe("Expired");
    expect((await call("/api/subscription/redeem", { method: "POST", token: student, body: { code } })).status).toBe(200);
    expect((await call("/api/subscription", { token: student })).body.status).toBe("Active");
    const again = await call("/api/subscription/redeem", { method: "POST", token: student, body: { code } });
    expect(again.body.title).toBe("Code.AlreadyUsed");
  });

  it("attendance cannot be marked for a future day", async () => {
    const token = await login("teacher", "Teacher123");
    const future = await call("/api/board/attendance", { method: "PUT", token, body: { studentId: 4, date: "2099-01-01", status: "Present" } });
    expect(future.body.title).toBe("Board.FutureLesson");
  });

  it("scanning a card marks the student present once", async () => {
    const token = await login("teacher", "Teacher123");
    const first = await call("/api/board/scan", { method: "POST", token, body: { groupId: 1, cardCode: "CARD4" } });
    const second = await call("/api/board/scan", { method: "POST", token, body: { groupId: 1, cardCode: "CARD4" } });
    expect(first.body.alreadyMarked).toBe(false);
    expect(second.body.alreadyMarked).toBe(true);
    expect((await call("/api/board/scan", { method: "POST", token, body: { groupId: 1, cardCode: "NOPE" } })).body.title).toBe("Board.CardNotFound");
  });

  it("a join request from the public page reaches the teacher and becomes a student when accepted", async () => {
    const sent = await call("/api/public/teachers/mr-ahmed/join", { method: "POST", body: { fullName: "Test Joiner", phoneNumber: "01055559999", email: "j@example.com", parentName: "P", parentWhatsApp: "01155509999", parentConsent: true, gradeLevel: 1, preferredGroupId: 1 } });
    expect(sent.status).toBe(204);
    const token = await login("teacher", "Teacher123");
    const requests = await call("/api/join-requests", { token });
    const request = requests.body.find((r: { fullName: string }) => r.fullName === "Test Joiner");
    expect(request).toBeTruthy();
    await call(`/api/join-requests/${request.id}/approve`, { method: "POST", token, body: { groupId: 1 } });
    const students = await call("/api/students?search=Test%20Joiner", { token });
    expect(students.body.count).toBe(1);
  });

  it("the assistant clears a locked device and the student can log in again", async () => {
    const assistant = await login("assistant", "Assistant123");
    expect((await call("/api/alerts", { token: assistant })).body.length).toBeGreaterThan(0);
    await call("/api/students/6/device-reset", { method: "POST", token: assistant });
    expect((await call("/api/auth/login", { method: "POST", body: { login: "blocked", password: "Student123" } })).status).toBe(200);
  });
});

describe("question bank (Module 5)", () => {
  it("the teacher sees chapters with counts and filters questions", async () => {
    const token = await login("teacher", "Teacher123");
    const chapters = await call("/api/chapters?gradeLevel=1", { token });
    expect(chapters.body[0].questionCount).toBe(2);
    const hard = await call("/api/questions?difficulty=Hard", { token });
    expect(hard.body.count).toBe(1);
  });

  it("a multiple choice question without exactly one right answer is refused", async () => {
    const token = await login("teacher", "Teacher123");
    const response = await call("/api/questions", { method: "POST", token, body: { chapterId: 1, type: "MultipleChoice", difficulty: "Easy", text: "سؤال", choices: [{ text: "أ", isCorrect: true }, { text: "ب", isCorrect: true }] } });
    expect(response.body.title).toBe("Exams.ChoicesNeeded");
  });

  it("a student cannot open the bank", async () => {
    const token = await login("student", "Student123");
    expect((await call("/api/questions", { token })).status).toBe(403);
  });
});
