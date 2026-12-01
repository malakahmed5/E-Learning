// Browser tests for Module 7 (docs/14): leaderboards, the teacher's analytics and point values.
// Runs after 11: Laila (group "مجموعة الواجب") already has attendance and approved exams.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PLATFORM = "Mr Ahmed Physics";
const STUDENT = "Laila Homework";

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
  const page = await login(browser, "01055550001", "Teacher123", TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مدرس`)).toBeVisible();
  return page;
}

test("the teacher sees the leaderboard, the analytics, and changes the point values", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // Laila's browser from 11 is closed: open her account on a new device for the next test.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("row", { name: new RegExp(STUDENT) }).getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.getByRole("link", { name: "المتصدرين" }).click();
  await expect(page.getByRole("heading", { name: "المتصدرين", level: 1 })).toBeVisible();
  const top = page.getByRole("region", { name: "أعلى 10 في السنة (كل المجموعات)" });
  await expect(top).toContainText(STUDENT);
  await page.getByRole("button", { name: "الترم كله" }).click();
  await expect(page.getByRole("button", { name: "الترم كله" })).toHaveAttribute("aria-pressed", "true");
  await expect(top).toContainText(STUDENT);
  await expect(page.getByRole("region", { name: "أعلى 3 في كل مجموعة" })).toContainText("مجموعة الواجب");

  await page.getByRole("link", { name: "الإحصائيات" }).click();
  await expect(page.getByRole("region", { name: "الحضور والغياب" })).toContainText("مجموعة الواجب");
  await expect(page.getByRole("region", { name: "الفلوس" })).toBeVisible();
  await expect(page.getByRole("region", { name: "الدرجات" })).toContainText("مجموعة الواجب");
  await expect(page.getByRole("region", { name: "طلاب محتاجين متابعة" })).toBeVisible();

  const values = page.getByRole("region", { name: "قيم النقاط" });
  await expect(values.getByLabel("نقاط درجة الامتحان (لحد)")).toHaveValue("10");
  await values.getByLabel("نقاط الحضور لكل حصة").fill("2");
  await values.getByRole("button", { name: "حفظ" }).click();
  await expect(values.getByRole("status")).toHaveText("تم الحفظ");
  await page.context().close();
});

test("the student sees the top lists and their own place", async ({ browser }) => {
  const page = await login(browser, "01055550401", "Student123", "laila@e2e.test");
  await page.getByRole("link", { name: "افتح المتصدرين" }).click();
  const mine = page.getByRole("region", { name: "مكانك" });
  await expect(mine).toContainText("ترتيبك");
  await expect(mine).toContainText("في مجموعتك");
  await expect(page.getByRole("region", { name: "أعلى 10 في السنة (كل المجموعات)" })).toContainText(STUDENT);
  await page.context().close();
});
