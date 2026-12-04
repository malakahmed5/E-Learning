// Browser tests for Module 5, phase 3 (docs/12: E8, E10, E11, E17): online exams.
// Runs after 08 and uses its group and student (Laila), and the questions written in 06.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const GROUP = "مجموعة الواجب";
const STUDENT = "Laila Homework";
const STUDENT_PHONE = "01055550401";
const STUDENT_EMAIL = "laila@e2e.test";
const STUDENT_PASSWORD = "Student123";
const EXAM = "امتحان الكهربية";

test.describe.configure({ mode: "serial" });

async function login(browser: Browser, loginName: string, password: string, email: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(loginName);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, email);
  return page;
}

async function loginAsTeacher(browser: Browser): Promise<Page> {
  const page = await login(browser, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مدرس`)).toBeVisible();
  return page;
}

test("the teacher makes a timed exam that is open now", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // Laila's browser from 08 is closed: open her account on a new device.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("row", { name: new RegExp(STUDENT) }).getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.getByRole("link", { name: "الامتحانات" }).click();
  await expect(page.getByRole("heading", { name: "الامتحانات" })).toBeVisible();
  await page.getByRole("button", { name: "امتحان جديد" }).click();
  const dialog = page.getByRole("dialog", { name: "امتحان جديد" });
  await dialog.getByLabel("اسم الامتحان").fill(EXAM);
  await dialog.getByRole("checkbox", { name: new RegExp(GROUP) }).check();
  await dialog.getByLabel("المدة (دقيقة)").fill("20");

  // Nothing chosen yet: the button waits.
  await expect(dialog.getByRole("button", { name: "إنشاء الامتحان" })).toBeDisabled();
  await dialog.locator(".pick-row", { hasText: "لو الجهد 12 فولت" }).locator("input").check();
  await dialog.locator(".pick-row", { hasText: "طول السلك" }).locator("input").check();
  await dialog.getByRole("button", { name: "إنشاء الامتحان" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("تم إنشاء الامتحان")).toBeVisible();

  const card = page.locator(".exam-card", { hasText: EXAM });
  await expect(card).toContainText("شغال دلوقتي");
  await expect(card).toContainText("سلّموا 0 من 1");
  await page.context().close();
});

test("the student takes the exam with a countdown, leaves the page once, and hands it in", async ({ browser }) => {
  const page = await login(browser, STUDENT_PHONE, STUDENT_PASSWORD, STUDENT_EMAIL);
  const exams = page.getByRole("region", { name: "امتحاناتي" });
  await expect(exams).toContainText(EXAM);
  await exams.locator(".my-homework", { hasText: EXAM }).getByRole("button", { name: "ابدأ الامتحان" }).click();

  await expect(page.getByRole("heading", { name: EXAM })).toBeVisible();
  await expect(page.getByRole("timer")).toContainText(/\d{2}:\d{2}/);

  // Right answers: "4 أمبير" and "صح".
  await page.locator(".answer-option", { hasText: "4 أمبير" }).locator("input").check();
  await page.locator(".question-card", { hasText: "طول السلك" }).getByLabel("صح", { exact: true }).check();
  await expect(page.getByText("كل إجابة بتتحفظ أول ما تختارها", { exact: false })).toBeVisible();

  // The student switches to another tab and back: the page tells the server.
  const reported = page.waitForResponse((response) => response.url().includes("/page") && response.request().method() === "POST");
  await page.evaluate(() => {
    Object.defineProperty(document, "visibilityState", { value: "hidden", configurable: true });
    document.dispatchEvent(new Event("visibilitychange"));
  });
  await reported;
  await page.evaluate(() => {
    Object.defineProperty(document, "visibilityState", { value: "visible", configurable: true });
    document.dispatchEvent(new Event("visibilitychange"));
  });

  await page.getByRole("button", { name: "تسليم الامتحان" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "تسليم الامتحان" }).click();
  await expect(page.getByText("سلّمت الامتحان.")).toBeVisible();
  await expect(page.getByRole("timer")).toHaveCount(0);
  await page.context().close();
});

test("the teacher sees the left-page record, approves, and the student is on the honour board", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الامتحانات" }).click();
  const card = page.locator(".exam-card", { hasText: EXAM });
  await expect(card).toContainText("سلّموا 1 من 1");
  await card.getByRole("link", { name: "النتايج" }).click();

  const row = page.getByRole("row", { name: new RegExp(STUDENT) });
  await expect(row).toContainText("اتسلّم");
  await expect(row).toContainText("1 مرة");
  await row.getByRole("button", { name: `تسليم ${STUDENT}` }).click();
  const review = page.getByRole("dialog", { name: `تسليم ${STUDENT}` });
  await expect(review).toContainText("الطالب خرج من صفحة الامتحان 1 مرة");
  await review.getByRole("button", { name: "اعتماد النتيجة" }).click();
  await expect(page.getByText("تم الاعتماد. الطالب يقدر يشوف درجته دلوقتي.")).toBeVisible();
  await review.getByRole("button", { name: "إغلاق" }).first().click();

  await expect(row).toContainText("اتصحح");
  await expect(page.getByRole("region", { name: "لوحة الشرف" })).toContainText(STUDENT);
  await page.context().close();
});
