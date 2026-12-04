// Takes a picture of every page for the guide in docs/11-platform-guide-and-testing.md.
// Not a test of behaviour: run it last, after 01–05, so the pages have data in them.
// Pictures are saved in docs/screenshots/ (one per page).

import { expect, test, type Browser, type Page } from "@playwright/test";
import { join } from "path";
import { ADMIN_EMAIL, ASSISTANT_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";
import { samplePdf } from "./pdf";

const OUT = join(process.cwd(), "..", "docs", "screenshots");
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const GROUP = "مجموعة كل يوم (الأول الإعدادي)";

test.describe.configure({ mode: "serial" });
// Each test visits many pages, so it gets more time than a normal test.
test.setTimeout(180_000);

async function shot(page: Page, name: string) {
  // Some pages load their code on first visit, then their data: wait for both,
  // until no loading placeholder is left.
  await page.waitForLoadState("networkidle");
  await page.waitForTimeout(500);
  await expect(page.locator(".skeleton-list, .skeleton-row")).toHaveCount(0, { timeout: 15_000 });
  await page.waitForLoadState("networkidle");
  // Dialogs fade in; wait until the animation has finished.
  await page.waitForTimeout(800);
  await page.screenshot({ path: join(OUT, `${name}.png`), fullPage: true });
}

async function login(browser: Browser, loginName: string, password: string, email: string, before?: (page: Page) => Promise<void>) {
  const page = await (await browser.newContext({ viewport: { width: 1280, height: 800 } })).newPage();
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(loginName);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await expect(page.getByRole("heading", { name: "رمز التحقق" })).toBeVisible();
  if (before) await before(page);
  await enterLoginCode(page, email);
  await expect(page.getByRole("heading", { name: "رمز التحقق" })).toHaveCount(0);
  return page;
}

test("public pages", async ({ browser }) => {
  const page = await (await browser.newContext({ viewport: { width: 1280, height: 800 } })).newPage();
  await page.goto("/login");
  await shot(page, "01-login");
  await page.getByRole("link", { name: "نسيت كلمة المرور؟" }).click();
  await shot(page, "02-forgot-password");
  await page.goto("/activate");
  await shot(page, "03-activate");
  await page.goto("/t/mr-ahmed");
  await shot(page, "04-teacher-public-page");
  await page.getByRole("button", { name: "طالب جديد؟ سجّل هنا" }).click();
  await shot(page, "05-join-form");
  await page.context().close();

  // The phone layout of the login page.
  const phone = await (await browser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true })).newPage();
  await phone.goto("/login");
  await shot(phone, "06-login-phone");
  await phone.context().close();
});

test("owner pages", async ({ browser }) => {
  const page = await login(browser, "01000000009", "Admin12345", ADMIN_EMAIL, (p) => shot(p, "07-login-code"));
  await shot(page, "10-owner-dashboard");
  await page.getByRole("link", { name: "المدرسون" }).click();
  await shot(page, "11-owner-teachers");
  await page.getByRole("button", { name: "تسجيل مدرس" }).first().click();
  await shot(page, "12-owner-new-teacher");
  await page.keyboard.press("Escape");
  await page.getByRole("link", { name: "أكواد الاشتراك" }).click();
  await shot(page, "13-owner-codes");
  await page.getByRole("button", { name: "توليد أكواد" }).click();
  await shot(page, "14-owner-generate-codes");
  await page.keyboard.press("Escape");
  await page.getByRole("link", { name: "الفصول الدراسية" }).click();
  await shot(page, "15-owner-terms");
  await page.getByRole("link", { name: "باقات الذكاء الاصطناعي" }).click();
  await shot(page, "48-owner-ai-packages");
  await page.getByRole("link", { name: "باقات الواتساب" }).click();
  await shot(page, "57-owner-whatsapp-packages");
  await page.getByRole("link", { name: "الإدارة المالية" }).click();
  await shot(page, "58-owner-finance");
  await page.getByRole("link", { name: "Mr Ahmed Physics" }).click();
  await expect(page.getByRole("heading", { name: "Mr Ahmed Physics", level: 1 })).toBeVisible();
  await shot(page, "59-owner-teacher");
  await page.getByRole("link", { name: "الدعم" }).click();
  await page.getByRole("button", { name: /الكود مش راضي/ }).click();
  await expect(page.getByRole("log")).toBeVisible();
  await shot(page, "60-owner-support");
  await page.context().close();
});

test("teacher pages", async ({ browser }) => {
  const page = await login(browser, "01055550001", "Teacher123", TEACHER_EMAIL);
  await shot(page, "20-choose-teacher");
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await shot(page, "21-teacher-home");

  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: GROUP });
  await shot(page, "22-teacher-board");
  await page.getByRole("button", { name: "طالب تعويض" }).click();
  await shot(page, "23-board-make-up");
  await page.keyboard.press("Escape");
  await page.getByRole("button", { name: "مسح QR" }).click();
  await shot(page, "24-board-scan");
  await page.keyboard.press("Escape");
  await page.getByRole("button", { name: "الأعمدة الإضافية" }).click();
  await shot(page, "25-board-columns");
  await page.keyboard.press("Escape");

  for (const [link, name] of [
    ["الطلاب", "26-teacher-students"],
    ["طلبات التسجيل", "27-teacher-join-requests"],
    ["المجموعات", "28-teacher-groups"],
    ["السناتر", "29-teacher-centers"],
    ["أكواد الاشتراك", "30-teacher-codes"],
    ["بنك الأسئلة", "37-question-bank"],
    ["الواجبات", "39-homework"],
    ["الامتحانات", "44-exams"],
    ["الذكاء الاصطناعي", "49-teacher-ai"],
    ["المساعد الذكي", "52-teacher-chat"],
    ["المتصدرين", "53-leaderboard"],
    ["الإحصائيات", "54-analytics"],
    ["واتساب أولياء الأمور", "56-teacher-whatsapp"],
    ["صفحتي", "31-teacher-my-page"],
    ["المساعدون", "32-teacher-assistants"],
  ] as const) {
    await page.getByRole("link", { name: link, exact: true }).click();
    await shot(page, name);
    if (name === "37-question-bank") {
      await page.getByRole("button", { name: "سؤال جديد" }).click();
      await shot(page, "38-question-editor");
      await page.keyboard.press("Escape");
      await page.getByRole("button", { name: "استيراد من Word أو Excel" }).click();
      await shot(page, "45-question-import");
      await page.keyboard.press("Escape");
      await page.getByRole("button", { name: "توليد أسئلة بالذكاء الاصطناعي" }).click();
      const generate = page.getByRole("dialog", { name: "توليد أسئلة بالذكاء الاصطناعي" });
      await generate.getByLabel("عدد الأسئلة (لحد 20)").fill("3");
      await generate.getByRole("button", { name: "اعمل 3 سؤال" }).click();
      await expect(generate.getByText("جاهزين", { exact: false })).toBeVisible();
      await shot(page, "50-ai-generate");
      await page.keyboard.press("Escape");
    }
    if (name === "44-exams") {
      await page.getByRole("button", { name: "امتحان جديد" }).click();
      const dialog = page.getByRole("dialog", { name: "امتحان جديد" });
      await dialog.getByRole("checkbox").first().check();
      await dialog.getByRole("radio", { name: /امتحان PDF/ }).check();
      await dialog.locator("#exam-paper-file").setInputFiles({ name: "exam.pdf", mimeType: "application/pdf", buffer: samplePdf(["Exam"]) });
      await dialog.getByLabel("عدد الأسئلة في الملف").fill("4");
      await dialog.getByRole("radio", { name: "السؤال 1: الإجابة ب" }).check();
      await shot(page, "46-pdf-exam-sheet");
      await page.keyboard.press("Escape");
      await page.locator(".exam-card", { hasText: "امتحان الـ PDF" }).getByRole("link", { name: "النتايج" }).click();
      await page.getByRole("button", { name: "اعرض ورقة الامتحان" }).click();
      await expect(page.getByRole("img", { name: "صفحة 1 من 1" })).toBeVisible();
      await shot(page, "47-pdf-exam-results");
    }
  }
  await page.getByRole("button", { name: "الصلاحيات" }).first().click();
  await shot(page, "33-assistant-permissions");
  await page.keyboard.press("Escape");
  await page.getByRole("link", { name: "سجل المساعدين" }).click();
  await shot(page, "34-teacher-activity-log");
  await page.getByRole("button", { name: /التنبيهات/ }).click();
  await shot(page, "35-alerts");
  await page.keyboard.press("Escape");

  // The printable QR cards open in their own tab.
  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: GROUP });
  const [cards] = await Promise.all([page.context().waitForEvent("page"), page.getByRole("link", { name: "طباعة الكروت" }).click()]);
  await shot(cards, "36-qr-cards");
  await page.context().close();
});

test("assistant and student pages", async ({ browser }) => {
  const assistant = await login(browser, "01055550077", "Assistant123", ASSISTANT_EMAIL);
  await shot(assistant, "40-assistant-home");
  await assistant.context().close();

  // A student who joined online (05) opens the account with a free-week code from the owner.
  const owner = await login(browser, "01000000009", "Admin12345", ADMIN_EMAIL);
  await owner.getByRole("link", { name: "أكواد الاشتراك" }).click();
  await owner.getByRole("button", { name: "توليد أكواد" }).click();
  const dialog = owner.getByRole("dialog");
  await dialog.getByLabel("نوع الكود").selectOption({ label: "أسبوع مجاني" });
  await dialog.getByLabel("عدد الأكواد").fill("1");
  await dialog.getByRole("button", { name: "توليد أكواد" }).click();
  const result = owner.getByRole("dialog", { name: "تم توليد 1 كود" });
  const code = (await result.locator(".code-list li").first().innerText()).trim();
  await owner.context().close();

  const student = await (await browser.newContext({ viewport: { width: 1280, height: 800 } })).newPage();
  await student.goto("/activate");
  await student.getByLabel("رقم الموبايل").fill("01055550301");
  await student.getByLabel("الكود", { exact: true }).fill(code);
  await student.getByLabel("كلمة المرور الجديدة").fill("Student123");
  await student.getByRole("button", { name: "تفعيل الحساب" }).click();
  await expect(student.getByRole("heading", { name: "تم تفعيل حسابك" })).toBeVisible();
  await shot(student, "41-student-activated");
  await student.getByRole("link", { name: "العودة لتسجيل الدخول" }).click();
  await student.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill("01055550301");
  await student.getByLabel("كلمة المرور").fill("Student123");
  await student.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(student, "mona@e2e.test");
  await expect(student.getByTestId("subscription-card")).toBeVisible();
  await shot(student, "42-student-home");
  await student.getByRole("link", { name: "افتح المساعد" }).click();
  await expect(student.getByRole("heading", { name: "اسأل المساعد الذكي" })).toBeVisible();
  await shot(student, "51-student-chat");
  await student.goBack();
  await student.getByRole("link", { name: "افتح المتصدرين" }).click();
  await expect(student.getByRole("heading", { name: "المتصدرين" })).toBeVisible();
  await shot(student, "55-student-points");
  await student.goBack();

  // The same student on a second device: locked.
  const second = await (await browser.newContext({ viewport: { width: 1280, height: 800 } })).newPage();
  await second.goto("/login");
  await second.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill("01055550301");
  await second.getByLabel("كلمة المرور").fill("Student123");
  await second.getByRole("button", { name: "دخول", exact: true }).click();
  await expect(second.getByRole("alert")).toBeVisible();
  await shot(second, "43-student-second-device");
  await second.context().close();
  await student.context().close();

});
