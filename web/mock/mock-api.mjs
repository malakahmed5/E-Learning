// A fake API ("mock server") for trying the website without the real backend or a database.
//
// Start it with:   npm run mock        (from the "web" folder)
// It runs the fake API on port 5299 and the website on http://localhost:5173 pointed at it.
//
// Ready-made accounts (the login code is always 123456):
//   admin      / Admin12345      the platform owner
//   teacher    / Teacher123      teacher "Mr Ahmed Physics"
//   assistant  / Assistant123    assistant WITHOUT the "Payments" permission
//   student    / Student123      student with an active subscription
//   expired    / Student123      student whose subscription ended
//   blocked    / Student123      student who tried a second device (shows the lock message)
//
// Data lives in memory only: restarting the mock server brings everything back to the start.
// It answers like the real API (same addresses, same JSON shapes, same error codes),
// but it is not the real thing: rules are simplified. Real testing happens with scripts/run-e2e.ps1.

import { createServer } from "node:http";

export const LOGIN_CODE = "123456";
const TENANT = { id: 1, slug: "mr-ahmed", name: "Mr Ahmed Physics" };

function today() {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date());
}
function daysFromNow(days) {
  return new Date(Date.now() + days * 86_400_000).toISOString();
}

// ---------- The data ----------

export function createState() {
  const users = {
    admin: { id: 1, fullName: "Platform Owner", phoneNumber: "01000000000", username: "admin", email: "owner@example.com", password: "Admin12345", isPlatformAdmin: true, role: null },
    teacher: { id: 2, fullName: "Ahmed Hassan", phoneNumber: "01055550001", username: "teacher", email: "teacher@example.com", password: "Teacher123", isPlatformAdmin: false, role: "Teacher" },
    assistant: { id: 3, fullName: "Sara Assistant", phoneNumber: "01055550077", username: "assistant", email: "sara@example.com", password: "Assistant123", isPlatformAdmin: false, role: "Assistant", permissions: ["Students", "Groups", "Attendance", "ExtraColumns", "Codes", "Exams"] },
    student: { id: 4, fullName: "Omar Khaled", phoneNumber: "01055550101", username: "student", email: "omar@example.com", password: "Student123", isPlatformAdmin: false, role: "Student", subscription: { status: "Active", daysLeft: 23 } },
    expired: { id: 5, fullName: "Hana Ended", phoneNumber: "01055550102", username: "expired", email: "hana@example.com", password: "Student123", isPlatformAdmin: false, role: "Student", subscription: { status: "Expired", daysLeft: 0 } },
    blocked: { id: 6, fullName: "Youssef Locked", phoneNumber: "01055550103", username: "blocked", email: "youssef@example.com", password: "Student123", isPlatformAdmin: false, role: "Student", blocked: true },
  };
  const centers = [{ id: 1, name: "سنتر النور", address: "مدينة نصر", groupCount: 2 }];
  const groups = [
    { id: 1, name: "مجموعة السبت", gradeLevel: 1, centerId: 1, centerName: "سنتر النور", isActive: true, studentCount: 3, schedules: [{ dayOfWeek: "Saturday", startTime: "16:00:00", endTime: "18:00:00" }, { dayOfWeek: "Tuesday", startTime: "16:00:00", endTime: "18:00:00" }] },
    { id: 2, name: "مجموعة الأحد", gradeLevel: 1, centerId: 1, centerName: "سنتر النور", isActive: true, studentCount: 1, schedules: [{ dayOfWeek: "Sunday", startTime: "14:00:00", endTime: "16:00:00" }] },
  ];
  const student = (id, fullName, phoneNumber, groupId, subscription, days) => ({
    id, fullName, phoneNumber, email: `s${id}@example.com`, groupId, groupName: groups.find((g) => g.id === groupId).name, gradeLevel: 1,
    parentName: `ولي أمر ${fullName}`, parentWhatsApp: "01155509876", parentConsent: true, hideFromHonorBoard: false,
    isActive: true, isActivated: subscription !== "NotActivated", hasDevice: subscription !== "NotActivated", subscription, accessEndsAt: days === null ? null : daysFromNow(days), expiringSoon: days !== null && days <= 3,
  });
  const students = [
    student(4, "Omar Khaled", "01055550101", 1, "Active", 23),
    student(5, "Hana Ended", "01055550102", 1, "Expired", -2),
    student(6, "Youssef Locked", "01055550103", 1, "Trial", 2),
    student(7, "Mariam New", "01055550104", 2, "NotActivated", null),
  ];
  const codes = Array.from({ length: 6 }, (_, i) => ({
    id: i + 1, code: `MOCK-${String(1000 + i)}-CODE`, type: i < 2 ? "FreeWeek" : "Subscription30", durationDays: i < 2 ? 7 : 30,
    status: i === 0 ? "Redeemed" : "Available", batchId: 1, batchNote: "دفعة تجريبية", createdAt: daysFromNow(-5), redeemBefore: null,
    redeemedByName: i === 0 ? "Omar Khaled" : null, redeemedByPhone: i === 0 ? "01055550101" : null, redeemedAtTeacher: i === 0 ? TENANT.name : null, redeemedAt: i === 0 ? daysFromNow(-4) : null,
    assignedTeacher: i >= 3 ? TENANT.name : null, handedOutAt: null, handedOutNote: null,
  }));
  return {
    users, centers, groups, students, codes,
    assistantsActive: { 3: true },
    attendance: {}, // "studentId|date" -> status
    paid: {}, // "studentId|yyyy-m" -> true
    columns: [{ id: 1, name: "ملزمة الوحدة 1", gradeLevel: null, isArchived: false, createdAt: daysFromNow(-10), doneCount: 1 }],
    marks: { "4|1": true },
    joinRequests: [{ id: 1, fullName: "Nour Online", phoneNumber: "01055550201", email: "nour@example.com", parentName: "ولي أمر نور", parentWhatsApp: "01155501111", parentConsent: true, gradeLevel: 1, preferredGroupId: 1, preferredGroupName: "مجموعة السبت", createdAt: daysFromNow(-1) }],
    alerts: [{ id: 1, kind: "TwoDeviceLogin", studentId: 6, studentName: "Youssef Locked", studentPhone: "01055550103", groupName: "مجموعة السبت", createdAt: daysFromNow(-0.1) }],
    profile: { slug: TENANT.slug, displayName: TENANT.name, subject: "فيزياء", bio: "مدرس فيزياء للمرحلة الإعدادية", logoUrl: null, photoUrl: null, customDomain: null },
    paymentMode: "PerMonth",
    // Module 5: chapters, topics and the question bank.
    chapters: [
      { id: 1, name: "الفصل الأول - الكهربية", gradeLevel: 1, sortOrder: 1, isArchived: false, topics: [{ id: 1, name: "قانون أوم", sortOrder: 1, isArchived: false }] },
      { id: 2, name: "الفصل الثاني - المغناطيسية", gradeLevel: 1, sortOrder: 2, isArchived: false, topics: [] },
    ],
    questions: [
      { id: 1, gradeLevel: 1, chapterId: 1, topicId: 1, type: "MultipleChoice", difficulty: "Easy", text: "لو الجهد 12 فولت والمقاومة 3 أوم، احسب \\(I=\\frac{V}{R}\\)", imageId: null, correctAnswer: null, modelAnswer: null, points: 2, isArchived: false, createdAt: daysFromNow(-2), choices: [{ text: "2 أمبير", isCorrect: false }, { text: "4 أمبير", isCorrect: true }, { text: "6 أمبير", isCorrect: false }] },
      { id: 2, gradeLevel: 1, chapterId: 1, topicId: null, type: "TrueFalse", difficulty: "Hard", text: "المقاومة تزيد بزيادة طول السلك", imageId: null, correctAnswer: true, modelAnswer: null, points: 1, isArchived: false, createdAt: daysFromNow(-1), choices: [] },
      { id: 3, gradeLevel: 1, chapterId: 2, topicId: null, type: "Written", difficulty: "Medium", text: "اشرح قاعدة اليد اليمنى", imageId: null, correctAnswer: null, modelAnswer: "الإبهام في اتجاه التيار...", points: 5, isArchived: false, createdAt: daysFromNow(-1), choices: [] },
    ],
    challenges: {}, // challenge token -> user key
    nextId: 100,
  };
}

// ---------- Helpers ----------

function problem(res, status, code) {
  send(res, status, { title: code, status });
}
function send(res, status, body) {
  res.writeHead(status, { "Content-Type": "application/json" });
  res.end(body === undefined ? "" : JSON.stringify(body));
}
function membershipFor(user) {
  if (!user.role) return null;
  return { tenantId: TENANT.id, tenantSlug: TENANT.slug, tenantName: TENANT.name, tenantLogoUrl: null, role: user.role, permissions: user.role === "Assistant" ? user.permissions : null };
}
function sessionFor(key, user, withTenant) {
  const membership = membershipFor(user);
  const active = withTenant ? membership : null;
  return {
    accessToken: `mock.${key}.${active ? TENANT.id : 0}`,
    accessTokenExpiresAt: daysFromNow(1),
    refreshToken: `refresh.${key}`,
    account: { id: user.id, fullName: user.fullName, phoneNumber: user.phoneNumber, isPlatformAdmin: user.isPlatformAdmin, username: user.username, email: user.email, mustChangePassword: false },
    memberships: membership ? [membership] : [],
    activeMembership: active,
  };
}
function paged(items, url) {
  const pageIndex = Number(url.searchParams.get("pageIndex") ?? 1);
  const pageSize = Number(url.searchParams.get("pageSize") ?? 20);
  return { count: items.length, pageIndex, pageSize, data: items.slice((pageIndex - 1) * pageSize, pageIndex * pageSize) };
}
function readBody(req) {
  return new Promise((resolve) => {
    let text = "";
    req.on("data", (chunk) => (text += chunk));
    req.on("end", () => {
      try {
        resolve(text ? JSON.parse(text) : {});
      } catch {
        resolve({});
      }
    });
  });
}
function lessonDates(group, year, month) {
  const names = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
  const days = new Set(group.schedules.map((s) => s.dayOfWeek));
  const result = [];
  for (let day = 1; day <= new Date(Date.UTC(year, month, 0)).getUTCDate(); day++) {
    const date = new Date(Date.UTC(year, month - 1, day));
    if (days.has(names[date.getUTCDay()])) result.push(date.toISOString().slice(0, 10));
  }
  return result;
}

// ---------- The routes ----------

export function createHandler(state = createState()) {
  return async function handle(req, res) {
    const url = new URL(req.url, "http://mock");
    const path = url.pathname;
    const method = req.method;
    const body = method === "GET" ? {} : await readBody(req);

    // Who is calling: the token looks like "mock.<user>.<tenantId>".
    const token = (req.headers.authorization ?? "").replace("Bearer ", "").split(".");
    const callerKey = token[0] === "mock" ? token[1] : null;
    const caller = callerKey ? state.users[callerKey] : null;
    const inTenant = token[2] === String(TENANT.id);
    const isStaff = inTenant && (caller?.role === "Teacher" || caller?.role === "Assistant");
    const can = (permission) => caller?.role === "Teacher" || (caller?.role === "Assistant" && caller.permissions.includes(permission));

    // ----- Login -----
    if (path === "/api/auth/login" && method === "POST") {
      const entry = Object.entries(state.users).find(([, u]) => [u.username, u.phoneNumber, u.email].includes(String(body.login ?? "").trim().toLowerCase()));
      if (!entry || entry[1].password !== body.password) return problem(res, 401, "Auth.InvalidCredentials");
      if (entry[1].blocked) return problem(res, 403, "Auth.DeviceBlocked");
      const challenge = `challenge.${entry[0]}.${Date.now()}`;
      state.challenges[challenge] = entry[0];
      return send(res, 200, { status: "TwoFactorRequired", challengeToken: challenge, codeSentTo: entry[1].email.replace(/^(..)[^@]*/, "$1***"), session: null });
    }
    if (path === "/api/auth/two-factor/resend" && method === "POST") {
      return send(res, 200, { status: "TwoFactorRequired", challengeToken: body.challengeToken, codeSentTo: "***", session: null });
    }
    if (path === "/api/auth/two-factor/verify" && method === "POST") {
      const key = state.challenges[body.challengeToken];
      if (!key) return problem(res, 401, "Auth.InvalidChallenge");
      if (body.code !== LOGIN_CODE) return problem(res, 401, "Auth.InvalidTwoFactorCode");
      const user = state.users[key];
      // One teacher only: staff and students go straight in, like a person with one platform.
      return send(res, 200, sessionFor(key, user, Boolean(user.role)));
    }
    if (path === "/api/auth/refresh" && method === "POST") {
      const key = String(body.refreshToken ?? "").split(".")[1];
      const user = state.users[key];
      if (!user) return problem(res, 401, "Auth.InvalidRefreshToken");
      return send(res, 200, sessionFor(key, user, body.tenantId === TENANT.id || Boolean(user.role)));
    }
    if (path === "/api/auth/logout") return send(res, 204);
    if (path === "/api/auth/forgot-password") return send(res, 204);
    if (path === "/api/auth/accept-invite") return body.inviteCode === "MOCK-RESET-CODE" ? send(res, 204) : problem(res, 400, "Auth.InvalidInvite");
    if (path === "/api/auth/activate" && method === "POST") {
      const code = state.codes.find((c) => c.code === String(body.code ?? "").trim().toUpperCase());
      if (!code) return problem(res, 400, "Code.Invalid");
      if (code.status !== "Available") return problem(res, 400, "Code.AlreadyUsed");
      code.status = "Redeemed";
      return send(res, 200, { type: code.type, durationDays: code.durationDays, startsAt: new Date().toISOString(), endsAt: daysFromNow(code.durationDays) });
    }
    if (path === `/api/auth/tenants/${TENANT.slug}` || path === "/api/auth/tenants/by-domain") {
      if (path.endsWith("by-domain")) return problem(res, 404, "Tenant.NotFound");
      const p = state.profile;
      return send(res, 200, { slug: p.slug, displayName: p.displayName, logoUrl: null, photoUrl: null, subject: p.subject, bio: p.bio });
    }
    if (path.startsWith("/api/auth/tenants/")) return problem(res, 404, "Tenant.NotFound");
    if (path === `/api/public/teachers/${TENANT.slug}/groups`) {
      return send(res, 200, state.groups.map((g) => ({ id: g.id, name: g.name, gradeLevel: g.gradeLevel, centerName: g.centerName, lessonTimes: g.schedules.map((s) => `${s.dayOfWeek} ${s.startTime.slice(0, 5)}`) })));
    }
    if (path === `/api/public/teachers/${TENANT.slug}/join` && method === "POST") {
      state.joinRequests.push({ ...body, id: state.nextId++, preferredGroupName: state.groups.find((g) => g.id === body.preferredGroupId)?.name ?? null, createdAt: new Date().toISOString() });
      return send(res, 204);
    }

    // ----- Everything below needs a login -----
    if (!caller) return problem(res, 401, "Auth.Unauthorized");

    if (path === "/api/account/password") return send(res, 204);
    if (path === "/api/profile") return send(res, 200, { userId: caller.id, fullName: caller.fullName, phoneNumber: caller.phoneNumber, role: caller.role });

    // ----- Student -----
    if (path === "/api/subscription" && caller.role === "Student") {
      const s = caller.subscription;
      return send(res, 200, { status: s.status, endsAt: s.daysLeft > 0 ? daysFromNow(s.daysLeft) : daysFromNow(-2), daysLeft: s.daysLeft, expiringSoon: s.daysLeft > 0 && s.daysLeft <= 3 });
    }
    if (path === "/api/subscription/redeem" && caller.role === "Student") {
      const code = state.codes.find((c) => c.code === String(body.code ?? "").trim().toUpperCase());
      if (!code) return problem(res, 400, "Code.Invalid");
      if (code.status !== "Available") return problem(res, 400, "Code.AlreadyUsed");
      code.status = "Redeemed";
      caller.subscription = { status: "Active", daysLeft: Math.max(caller.subscription.daysLeft, 0) + code.durationDays };
      return send(res, 200, { type: code.type, durationDays: code.durationDays, startsAt: new Date().toISOString(), endsAt: daysFromNow(caller.subscription.daysLeft) });
    }

    // ----- Platform owner -----
    if (path.startsWith("/api/admin/")) {
      if (!caller.isPlatformAdmin) return problem(res, 403, "Auth.Forbidden");
      if (path === "/api/admin/dashboard") {
        return send(res, 200, {
          teachers: 1, activeTeachers: 1, assistants: 1, students: state.students.length, newStudentsThisWeek: 2, activeSubscriptions: 2, endedSubscriptions: 1, notActivated: 1,
          codesAvailable: state.codes.filter((c) => c.status === "Available").length, freeWeekCodesUsed: 1, paidCodesUsed: 1, expectedIncome: 100, monthlyFee: 50,
          newStudentsByWeek: [3, 1, 4, 2, 0, 5, 2, 2].map((count, i) => ({ weekStart: daysFromNow(-7 * (7 - i)).slice(0, 10), count })), unreachableTeachers: [],
        });
      }
      if (path === "/api/admin/dashboard/teachers") {
        return send(res, 200, [{ tenantId: 1, displayName: TENANT.name, slug: TENANT.slug, isActive: true, teacherName: "Ahmed Hassan", teacherUsername: "teacher", teacherLastLoginAt: daysFromNow(-0.2), assistants: 1, students: 4, activeSubscriptions: 2, groups: 2, freeWeekCodesUsed: 1, paidCodesUsed: 1, expectedIncome: 100 }]);
      }
      if (path === "/api/admin/dashboard/security") {
        return send(res, 200, { deviceLocks: [{ accountId: 6, fullName: "Youssef Locked", phoneNumber: "01055550103", lockedAt: daysFromNow(-0.1), lockedUntil: null, teachers: [TENANT.name] }], passwordLocks: [], recentActions: [] });
      }
      if (path.startsWith("/api/admin/dashboard/accounts/")) {
        state.users.blocked.blocked = false;
        return send(res, 204);
      }
      if (path === "/api/admin/tenants" && method === "GET") {
        return send(res, 200, [{ id: 1, slug: TENANT.slug, displayName: TENANT.name, logoUrl: null, isActive: true, createdAt: daysFromNow(-30), teacherFullName: "Ahmed Hassan", teacherPhoneNumber: "01055550001", teacherEmail: "teacher@example.com", teacherUsername: "teacher", customDomain: state.profile.customDomain }]);
      }
      if (path === "/api/admin/academic-terms") return send(res, 200, [{ id: 1, name: "الترم الأول", startDate: "2026-09-15", endDate: "2027-01-31" }]);
      if (path === "/api/admin/codes/stats") {
        const stat = (type) => {
          const list = state.codes.filter((c) => c.type === type);
          return { type, total: list.length, available: list.filter((c) => c.status === "Available").length, redeemed: list.filter((c) => c.status === "Redeemed").length, expired: 0, revoked: list.filter((c) => c.status === "Revoked").length };
        };
        return send(res, 200, [stat("FreeWeek"), stat("Subscription30")]);
      }
      if (path === "/api/admin/codes") return send(res, 200, paged(state.codes, url));
      if (path === "/api/admin/codes/batches" && method === "POST") {
        const count = Math.min(Number(body.count) || 1, 50);
        const fresh = Array.from({ length: count }, () => `MOCK-${Math.random().toString(36).slice(2, 6).toUpperCase()}-${Math.random().toString(36).slice(2, 6).toUpperCase()}`);
        for (const code of fresh) {
          state.codes.unshift({ ...state.codes[state.codes.length - 1], id: state.nextId++, code, type: body.type, durationDays: body.type === "FreeWeek" ? 7 : 30, status: "Available", batchNote: body.note, redeemedByName: null, redeemedByPhone: null, redeemedAtTeacher: null, redeemedAt: null, assignedTeacher: body.assignedTenantId ? TENANT.name : null, createdAt: new Date().toISOString() });
        }
        return send(res, 200, { batchId: state.nextId++, type: body.type, durationDays: body.type === "FreeWeek" ? 7 : 30, redeemBefore: body.redeemBefore, codes: fresh });
      }
      const revoke = path.match(/^\/api\/admin\/codes\/(\d+)\/revoke$/);
      if (revoke) {
        const code = state.codes.find((c) => c.id === Number(revoke[1]));
        if (code) code.status = "Revoked";
        return send(res, 204);
      }
      if (/^\/api\/admin\/tenants\/\d+\/assistants$/.test(path) && method === "GET") {
        return send(res, 200, [{ id: 3, fullName: "Sara Assistant", phoneNumber: "01055550077", username: "assistant", email: "sara@example.com", isActive: true, permissions: state.users.assistant.permissions }]);
      }
      // Other owner actions (create teacher, reset password, set domain...) just succeed.
      return send(res, method === "GET" ? 200 : 204, method === "GET" ? [] : undefined);
    }

    // ----- Teacher and assistants -----
    if (!isStaff) return problem(res, 403, "Auth.Forbidden");
    const denied = (permission) => !can(permission) && (problem(res, 403, "Auth.PermissionDenied"), true);

    if (path === "/api/alerts") return send(res, 200, can("Students") ? state.alerts : []);
    const resolveAlert = path.match(/^\/api\/alerts\/(\d+)\/resolve$/);
    if (resolveAlert) {
      state.alerts = state.alerts.filter((a) => a.id !== Number(resolveAlert[1]));
      return send(res, 204);
    }
    if (path === "/api/settings" && method === "GET") return send(res, 200, { paymentMode: state.paymentMode });
    if (path === "/api/settings/payment-mode") {
      if (caller.role !== "Teacher") return problem(res, 403, "Auth.Forbidden");
      state.paymentMode = body.paymentMode;
      return send(res, 204);
    }
    if (path === "/api/branding") {
      if (method === "PUT") Object.assign(state.profile, { subject: body.subject, bio: body.bio });
      return send(res, 200, state.profile);
    }
    if (path === "/api/centers" && method === "GET") return send(res, 200, state.centers);
    if (path === "/api/groups" && method === "GET") return send(res, 200, state.groups);
    if (path === "/api/students" && method === "GET") {
      const search = (url.searchParams.get("search") ?? "").toLowerCase();
      const list = state.students.filter((s) => !search || s.fullName.toLowerCase().includes(search) || s.phoneNumber.includes(search));
      // An assistant never sees the parent's full number.
      return send(res, 200, paged(caller.role === "Assistant" ? list.map((s) => ({ ...s, parentWhatsApp: s.parentWhatsApp.slice(0, 3) + "*****" + s.parentWhatsApp.slice(-3) })) : list, url));
    }
    if (path === "/api/students" && method === "POST") {
      if (denied("Students")) return;
      if (!body.email) return send(res, 400, { title: "One or more validation errors occurred.", status: 400, errors: { Email: ["The Email field is required."] } });
      const group = state.groups.find((g) => g.id === body.groupId) ?? state.groups[0];
      const created = { ...state.students[0], ...body, id: state.nextId++, groupName: group.name, gradeLevel: group.gradeLevel, isActivated: false, hasDevice: false, subscription: "NotActivated", accessEndsAt: null, expiringSoon: false };
      state.students.push(created);
      return send(res, 201, created);
    }
    if (/^\/api\/students\/\d+\/device-reset$/.test(path)) {
      if (denied("Students")) return;
      state.users.blocked.blocked = false;
      state.alerts = [];
      return send(res, 200, { totalResets: 1 });
    }
    if (path === "/api/assistants" && method === "GET") {
      if (caller.role !== "Teacher") return problem(res, 403, "Auth.Forbidden");
      return send(res, 200, [{ id: 3, fullName: "Sara Assistant", phoneNumber: "01055550077", username: "assistant", email: "sara@example.com", isActive: state.assistantsActive[3], permissions: state.users.assistant.permissions }]);
    }
    const permissions = path.match(/^\/api\/assistants\/(\d+)\/permissions$/);
    if (permissions && caller.role === "Teacher") {
      state.users.assistant.permissions = body.permissions;
      return send(res, 204);
    }
    const assistantStatus = path.match(/^\/api\/assistants\/(\d+)\/status$/);
    if (assistantStatus && caller.role === "Teacher") {
      state.assistantsActive[3] = body.isActive;
      return send(res, 204);
    }
    if (path === "/api/audit-logs") {
      if (caller.role !== "Teacher") return problem(res, 403, "Auth.Forbidden");
      return send(res, 200, paged([{ id: 1, userId: 3, userName: "Sara Assistant", action: "Update", entityName: "AttendanceRecord", entityId: "1", details: null, createdAt: daysFromNow(-0.05) }], url));
    }
    if (path === "/api/join-requests") return send(res, 200, state.joinRequests);
    const join = path.match(/^\/api\/join-requests\/(\d+)\/(approve|reject)$/);
    if (join) {
      if (denied("Students")) return;
      const request = state.joinRequests.find((r) => r.id === Number(join[1]));
      state.joinRequests = state.joinRequests.filter((r) => r.id !== Number(join[1]));
      if (join[2] === "approve" && request) {
        const group = state.groups.find((g) => g.id === body.groupId) ?? state.groups[0];
        const created = { ...state.students[0], id: state.nextId++, fullName: request.fullName, phoneNumber: request.phoneNumber, email: request.email, groupId: group.id, groupName: group.name, isActivated: false, hasDevice: false, subscription: "NotActivated", accessEndsAt: null };
        state.students.push(created);
        return send(res, 200, created);
      }
      return send(res, 204);
    }
    if (path === "/api/codes/stats") {
      if (denied("Codes")) return;
      const mine = state.codes.filter((c) => c.assignedTeacher);
      return send(res, 200, { assigned: mine.length, available: mine.filter((c) => c.status === "Available").length, handedOut: mine.filter((c) => c.handedOutAt).length, redeemed: mine.filter((c) => c.status === "Redeemed").length });
    }
    if (path === "/api/codes") {
      if (denied("Codes")) return;
      const status = url.searchParams.get("status");
      return send(res, 200, paged(state.codes.filter((c) => c.assignedTeacher && (!status || c.status === status)), url));
    }
    const handOut = path.match(/^\/api\/codes\/(\d+)\/(hand-out|send-email)$/);
    if (handOut) {
      if (denied("Codes")) return;
      const code = state.codes.find((c) => c.id === Number(handOut[1]));
      if (code) Object.assign(code, { handedOutAt: new Date().toISOString(), handedOutNote: body.note ?? body.email });
      return send(res, 204);
    }

    // ----- Module 5: chapters and the question bank -----
    const bankDenied = () => !can("Exams") && (problem(res, 403, "Auth.PermissionDenied"), true);
    const chapterDto = (c) => ({
      ...c,
      questionCount: state.questions.filter((q) => q.chapterId === c.id && !q.isArchived).length,
      topics: c.topics.map((tp) => ({ ...tp, questionCount: state.questions.filter((q) => q.topicId === tp.id && !q.isArchived).length })),
    });
    const questionDto = (q) => {
      const chapter = state.chapters.find((c) => c.id === q.chapterId);
      return { ...q, chapterName: chapter?.name ?? "", topicName: chapter?.topics.find((tp) => tp.id === q.topicId)?.name ?? null };
    };
    if (path === "/api/chapters" && method === "GET") {
      if (bankDenied()) return;
      const grade = Number(url.searchParams.get("gradeLevel"));
      const archived = url.searchParams.get("includeArchived") === "true";
      return send(res, 200, state.chapters.filter((c) => c.gradeLevel === grade && (archived || !c.isArchived)).sort((a, b) => a.sortOrder - b.sortOrder).map(chapterDto));
    }
    if (path === "/api/chapters" && method === "POST") {
      if (bankDenied()) return;
      if (state.chapters.some((c) => c.gradeLevel === body.gradeLevel && !c.isArchived && c.name === String(body.name).trim())) return problem(res, 409, "Exams.ChapterNameTaken");
      const chapter = { id: state.nextId++, name: String(body.name).trim(), gradeLevel: body.gradeLevel, sortOrder: state.chapters.length + 1, isArchived: false, topics: [] };
      state.chapters.push(chapter);
      return send(res, 200, chapterDto(chapter));
    }
    const chapterAction = path.match(/^\/api\/chapters\/(\d+)(?:\/(topics|archive|move))?$/);
    if (chapterAction) {
      if (bankDenied()) return;
      const chapter = state.chapters.find((c) => c.id === Number(chapterAction[1]));
      if (!chapter) return problem(res, 404, "Exams.ChapterNotFound");
      if (chapterAction[2] === "topics") {
        if (chapter.topics.some((tp) => tp.name === String(body.name).trim())) return problem(res, 409, "Exams.TopicNameTaken");
        chapter.topics.push({ id: state.nextId++, name: String(body.name).trim(), sortOrder: chapter.topics.length + 1, isArchived: false });
        return send(res, 200, chapterDto(chapter));
      }
      if (chapterAction[2] === "archive") chapter.isArchived = body.isArchived;
      else if (chapterAction[2] === "move") chapter.sortOrder += body.direction * 1.5;
      else chapter.name = String(body.name).trim();
      return chapterAction[2] ? send(res, 204) : send(res, 200, chapterDto(chapter));
    }
    if (path.startsWith("/api/topics/")) {
      if (bankDenied()) return;
      return send(res, 204);
    }
    if (path === "/api/questions" && method === "GET") {
      if (bankDenied()) return;
      const p = url.searchParams;
      const search = (p.get("search") ?? "").toLowerCase();
      const list = state.questions.filter((q) =>
        (p.get("includeArchived") === "true" || !q.isArchived) &&
        (!p.get("gradeLevel") || q.gradeLevel === Number(p.get("gradeLevel"))) &&
        (!p.get("chapterId") || q.chapterId === Number(p.get("chapterId"))) &&
        (!p.get("topicId") || q.topicId === Number(p.get("topicId"))) &&
        (!p.get("type") || q.type === p.get("type")) &&
        (!p.get("difficulty") || q.difficulty === p.get("difficulty")) &&
        (!search || q.text.toLowerCase().includes(search)));
      return send(res, 200, paged(list.map(questionDto), url));
    }
    const questionAction = path.match(/^\/api\/questions(?:\/(\d+))?(?:\/(archive))?$/);
    if (questionAction && method !== "GET") {
      if (bankDenied()) return;
      if (questionAction[2] === "archive") {
        const q = state.questions.find((x) => x.id === Number(questionAction[1]));
        if (q) q.isArchived = body.isArchived;
        return send(res, 204);
      }
      if (body.type === "MultipleChoice" && (!Array.isArray(body.choices) || body.choices.filter((c) => c.isCorrect).length !== 1 || body.choices.length < 2)) return problem(res, 400, "Exams.ChoicesNeeded");
      if (body.type === "TrueFalse" && body.correctAnswer == null) return problem(res, 400, "Exams.TrueFalseAnswerNeeded");
      const chapter = state.chapters.find((c) => c.id === body.chapterId);
      const saved = { ...body, gradeLevel: chapter?.gradeLevel ?? 1, isArchived: false, createdAt: new Date().toISOString(), choices: body.type === "MultipleChoice" ? body.choices : [] };
      if (questionAction[1]) {
        const index = state.questions.findIndex((x) => x.id === Number(questionAction[1]));
        state.questions[index] = { ...state.questions[index], ...saved, id: Number(questionAction[1]) };
        return send(res, 200, questionDto(state.questions[index]));
      }
      const created = { ...saved, id: state.nextId++ };
      state.questions.unshift(created);
      return send(res, 200, questionDto(created));
    }

    // ----- The monthly board -----
    if (path === "/api/board" && method === "GET") {
      const group = state.groups.find((g) => g.id === Number(url.searchParams.get("groupId"))) ?? state.groups[0];
      const year = Number(url.searchParams.get("year"));
      const month = Number(url.searchParams.get("month"));
      const dates = lessonDates(group, year, month);
      const filter = url.searchParams.get("filter");
      if (filter === "Unpaid" && !can("Payments")) return problem(res, 403, "Auth.PermissionDenied");
      let rows = state.students.filter((s) => s.groupId === group.id).map((s) => ({
        studentId: s.id, fullName: s.fullName, phoneNumber: s.phoneNumber,
        attendance: dates.filter((d) => state.attendance[`${s.id}|${d}`]).map((d) => ({ date: d, status: state.attendance[`${s.id}|${d}`] })),
        isPaid: can("Payments") && Boolean(state.paid[`${s.id}|${year}-${month}`]), paidLessonDates: [],
        doneColumnIds: can("ExtraColumns") ? state.columns.filter((c) => state.marks[`${s.id}|${c.id}`]).map((c) => c.id) : [],
        homework: [],
      }));
      const total = rows.length;
      if (filter === "Unpaid") rows = rows.filter((r) => !r.isPaid);
      return send(res, 200, {
        canMarkAttendance: can("Attendance"), canSeePayments: can("Payments"), canUseColumns: can("ExtraColumns"), canSeeHomework: false, paymentMode: state.paymentMode, guests: [],
        groupId: group.id, groupName: group.name, gradeLevel: group.gradeLevel, year, month, today: today(), lessonDates: dates,
        columns: can("ExtraColumns") ? state.columns.filter((c) => !c.isArchived).map((c) => ({ id: c.id, name: c.name })) : [], totalStudents: total, rows,
      });
    }
    if (path === "/api/board/attendance" && method === "PUT") {
      if (denied("Attendance")) return;
      if (body.date > today()) return problem(res, 400, "Board.FutureLesson");
      if (body.status) state.attendance[`${body.studentId}|${body.date}`] = body.status;
      else delete state.attendance[`${body.studentId}|${body.date}`];
      return send(res, 204);
    }
    if (path === "/api/board/attendance/close-lesson") {
      if (denied("Attendance")) return;
      let markedAbsent = 0;
      for (const s of state.students.filter((x) => x.groupId === body.groupId)) {
        if (!state.attendance[`${s.id}|${body.date}`]) {
          state.attendance[`${s.id}|${body.date}`] = "Absent";
          markedAbsent++;
        }
      }
      return send(res, 200, { markedAbsent });
    }
    if (path === "/api/board/payments") {
      if (denied("Payments")) return;
      state.paid[`${body.studentId}|${body.year}-${body.month}`] = body.isPaid;
      return send(res, 204);
    }
    if (path === "/api/board/marks") {
      if (denied("ExtraColumns")) return;
      state.marks[`${body.studentId}|${body.columnId}`] = body.isDone;
      return send(res, 204);
    }
    if (path === "/api/tracking-columns" && method === "GET") return send(res, 200, state.columns);
    if (path === "/api/tracking-columns" && method === "POST") {
      if (denied("ExtraColumns")) return;
      if (state.columns.some((c) => c.name === String(body.name).trim())) return problem(res, 409, "Board.ColumnNameTaken");
      const column = { id: state.nextId++, name: String(body.name).trim(), gradeLevel: body.gradeLevel, isArchived: false, createdAt: new Date().toISOString(), doneCount: 0 };
      state.columns.push(column);
      return send(res, 201, column);
    }
    const archive = path.match(/^\/api\/tracking-columns\/(\d+)\/archive$/);
    if (archive) {
      const column = state.columns.find((c) => c.id === Number(archive[1]));
      if (column) column.isArchived = body.isArchived;
      return send(res, 204);
    }
    if (path === "/api/board/cards") {
      const groupId = Number(url.searchParams.get("groupId"));
      return send(res, 200, state.students.filter((s) => s.groupId === groupId).map((s) => ({ studentId: s.id, fullName: s.fullName, groupName: s.groupName, gradeLevel: s.gradeLevel, cardCode: `CARD${s.id}` })));
    }
    if (path === "/api/board/scan") {
      if (denied("Attendance")) return;
      const s = state.students.find((x) => `CARD${x.id}` === String(body.cardCode).trim().toUpperCase());
      if (!s) return problem(res, 404, "Board.CardNotFound");
      const key = `${s.id}|${today()}`;
      const already = Boolean(state.attendance[key]);
      state.attendance[key] ??= "Present";
      return send(res, 200, { studentId: s.id, fullName: s.fullName, status: state.attendance[key], alreadyMarked: already });
    }
    if (path === "/api/board/make-up-candidates") {
      return send(res, 200, state.students.filter((s) => s.groupId !== Number(url.searchParams.get("groupId"))).map((s) => ({ studentId: s.id, fullName: s.fullName, phoneNumber: s.phoneNumber, groupName: s.groupName })));
    }

    // Anything else: a plain "done", so buttons that are not simulated still finish.
    return send(res, method === "GET" ? 200 : 204, method === "GET" ? [] : undefined);
  };
}

// Run as a program: "node mock/mock-api.mjs [port]".
if (process.argv[1] && process.argv[1].replace(/\\/g, "/").endsWith("mock/mock-api.mjs")) {
  const port = Number(process.argv[2] ?? 5299);
  createServer(createHandler()).listen(port, "127.0.0.1", () => {
    console.log(`Mock API on http://127.0.0.1:${port}  (login code: ${LOGIN_CODE})`);
  });
}
