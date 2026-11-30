// Browser tests for Module 4: the monthly tracking board.
//
// Runs after 02-teacher-management.spec.ts and uses the teacher and the assistant registered there.
// It makes its own group with a lesson every day, so "today" is a lesson day whatever day the run is on.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ASSISTANT_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const ASSISTANT_PHONE = "01055550077";
const ASSISTANT_PASSWORD = "Assistant123";
const ASSISTANT_NAME = "Sara Assistant";
const GROUP_NAME = "مجموعة كل يوم";
const CAME = "Hana Present";
const MISSING = "Youssef Missing";
const COLUMN = "دفع ملزمة الوحدة 3";
const DAY_VALUES = ["Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];

// Egypt's date today as "yyyy-mm-dd" (the board uses Egypt's date, not the computer's).
const TODAY = new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date());

let teacherPage: Page | null = null;

test.describe.configure({ mode: "serial" });

test.afterAll(async () => {
  await teacherPage?.context().close();
});

async function loginAsTeacher(browser: Browser): Promise<Page> {
  if (teacherPage) {
    await teacherPage.goto("/");
    return teacherPage;
  }
  const page = await (await browser.newContext()).newPage();
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(TEACHER_PHONE);
  await page.getByLabel("كلمة المرور").fill(TEACHER_PASSWORD);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مدرس`)).toBeVisible();
  teacherPage = page;
  return page;
}

function studentRow(page: Page, name: string) {
  return page.getByRole("row", { name: new RegExp(name) });
}

function todayCell(page: Page, name: string) {
  return studentRow(page, name).locator(`button[data-date="${TODAY}"]`);
}

async function addStudent(page: Page, name: string, phone: string) {
  await page.getByRole("button", { name: "طالب جديد" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الطالب").fill(name);
  await dialog.getByLabel("موبايل الطالب").fill(phone);
  await dialog.getByLabel("إيميل الطالب").fill(`${phone}@e2e.test`);
  await dialog.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });
  await dialog.getByLabel("اسم ولي الأمر").fill("Parent of " + name);
  await dialog.getByLabel("واتساب ولي الأمر").fill("01155509876");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(studentRow(page, name)).toBeVisible();
}

test("the teacher marks attendance, closes the lesson, and records payments", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // A group with a lesson on all seven days.
  await page.getByRole("link", { name: "المجموعات" }).click();
  await page.getByRole("button", { name: "مجموعة جديدة" }).first().click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم المجموعة").fill(GROUP_NAME);
  await dialog.getByLabel("السنة الدراسية").selectOption({ label: "الأول الإعدادي" });
  for (let i = 1; i < DAY_VALUES.length; i++) {
    await dialog.getByRole("button", { name: "إضافة موعد" }).click();
  }
  for (let i = 0; i < DAY_VALUES.length; i++) {
    await dialog.getByLabel("اليوم").nth(i).selectOption(DAY_VALUES[i]);
  }
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("row", { name: new RegExp(GROUP_NAME) })).toBeVisible();

  await page.getByRole("link", { name: "الطلاب" }).click();
  await addStudent(page, CAME, "01055550201");
  await addStudent(page, MISSING, "01055550202");

  // The board.
  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });
  await expect(studentRow(page, CAME)).toBeVisible();

  // One click per step: present, then late.
  const cell = todayCell(page, CAME);
  await expect(cell).toHaveAttribute("title", "لم يُسجَّل");
  await cell.click();
  await expect(cell).toHaveAttribute("title", "حضر");
  await expect(cell).toBeEnabled();
  await cell.click();
  await expect(cell).toHaveAttribute("title", "متأخر");
  await expect(cell).toBeEnabled();
  await cell.click();
  await expect(cell).toHaveAttribute("title", "غاب");
  await expect(cell).toBeEnabled();
  await cell.click();
  await expect(cell).toHaveAttribute("title", "لم يُسجَّل");
  await expect(cell).toBeEnabled();
  await cell.click();
  await expect(cell).toHaveAttribute("title", "حضر");

  // Tomorrow's cell (if it is in this month) cannot be clicked yet.
  const tomorrow = new Date(`${TODAY}T00:00:00Z`);
  tomorrow.setUTCDate(tomorrow.getUTCDate() + 1);
  const tomorrowText = tomorrow.toISOString().slice(0, 10);
  if (tomorrowText.slice(0, 7) === TODAY.slice(0, 7)) {
    await expect(studentRow(page, CAME).locator(`button[data-date="${tomorrowText}"]`)).toBeDisabled();
  }

  // Closing the lesson marks the student who was not clicked as absent.
  // The last "close" button belongs to today: later dates have none.
  const closeButtons = page.getByRole("button", { name: /^إغلاق حصة / });
  await closeButtons.last().click();
  await page.getByRole("dialog").getByRole("button", { name: "إغلاق الحصة" }).click();
  await expect(page.getByText("تم تسجيل 1 غائب")).toBeVisible();
  await expect(todayCell(page, MISSING)).toHaveAttribute("title", "غاب");
  await expect(todayCell(page, CAME)).toHaveAttribute("title", "حضر");

  // Payment, then the "who has not paid" filter.
  await studentRow(page, CAME).getByRole("button", { name: `دفع ${CAME} لهذا الشهر` }).click();
  await expect(studentRow(page, CAME).getByRole("button", { name: `دفع ${CAME} لهذا الشهر` })).toHaveAttribute("aria-pressed", "true");
  await page.getByLabel("فلتر").selectOption({ label: "مين مدفعش الشهر ده" });
  await expect(studentRow(page, MISSING)).toBeVisible();
  await expect(studentRow(page, CAME)).toHaveCount(0);
  await expect(page.getByText("1 من 2 طالب")).toBeVisible();

  await page.getByLabel("فلتر").selectOption({ label: "مين غاب الأسبوع ده" });
  await expect(studentRow(page, MISSING)).toBeVisible();
  await expect(studentRow(page, CAME)).toHaveCount(0);

  // Everything was saved on the server: it is still there after reloading the page.
  await page.reload();
  await page.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });
  await expect(todayCell(page, CAME)).toHaveAttribute("title", "حضر");
  await expect(todayCell(page, MISSING)).toHaveAttribute("title", "غاب");
});

test("an extra column is added, ticked, and used as a filter", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });

  await page.getByRole("button", { name: "الأعمدة الإضافية" }).click();
  let dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم العمود").fill(COLUMN);
  await dialog.getByRole("button", { name: "إضافة عمود" }).click();
  await expect(dialog.getByText(COLUMN)).toBeVisible();

  // The same name twice is refused.
  await dialog.getByLabel("اسم العمود").fill(COLUMN);
  await dialog.getByRole("button", { name: "إضافة عمود" }).click();
  await expect(dialog.getByRole("alert")).toHaveText("يوجد عمود آخر بنفس الاسم.");
  await dialog.getByRole("button", { name: "إغلاق" }).click();

  await expect(page.getByRole("columnheader", { name: COLUMN })).toBeVisible();
  const tick = studentRow(page, CAME).getByRole("button", { name: `${COLUMN} - ${CAME}` });
  await tick.click();
  await expect(tick).toHaveAttribute("aria-pressed", "true");

  await page.getByLabel("فلتر").selectOption({ label: `مين لسه: ${COLUMN}` });
  await expect(studentRow(page, MISSING)).toBeVisible();
  await expect(studentRow(page, CAME)).toHaveCount(0);

  // Archiving removes the column from the board.
  await page.getByRole("button", { name: "الأعمدة الإضافية" }).click();
  dialog = page.getByRole("dialog");
  await dialog.getByRole("button", { name: `أرشفة ${COLUMN}` }).click();
  await expect(dialog.getByText("مؤرشف")).toBeVisible();
  await dialog.getByRole("button", { name: "إغلاق" }).click();
  await expect(page.getByRole("columnheader", { name: COLUMN })).toHaveCount(0);
});

test("the assistant's clicks on the board appear in the teacher's activity log", async ({ browser }) => {
  // 02-teacher-management.spec.ts ends by suspending the assistant; the teacher turns them back on.
  const owner = await loginAsTeacher(browser);
  await owner.getByRole("link", { name: "المساعدون" }).click();
  const assistantRow = owner.getByRole("row", { name: new RegExp(ASSISTANT_NAME) });
  await expect(assistantRow).toBeVisible();
  const reactivate = assistantRow.getByRole("button", { name: "إعادة التفعيل" });
  if (await reactivate.isVisible()) {
    await reactivate.click();
    await expect(assistantRow.getByText("موقوف")).toHaveCount(0);
  }

  const assistant = await (await browser.newContext()).newPage();
  await assistant.goto("/login");
  await assistant.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(ASSISTANT_PHONE);
  await assistant.getByLabel("كلمة المرور").fill(ASSISTANT_PASSWORD);
  await assistant.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(assistant, ASSISTANT_EMAIL);
  await expect(assistant.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مساعد`)).toBeVisible();

  await assistant.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await assistant.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });
  const cell = todayCell(assistant, MISSING);
  await expect(cell).toHaveAttribute("title", "غاب");
  // Absent → empty → present.
  await cell.click();
  await expect(cell).toHaveAttribute("title", "لم يُسجَّل");
  await expect(cell).toBeEnabled();
  await cell.click();
  await expect(cell).toHaveAttribute("title", "حضر");
  await assistant.context().close();

  const teacher = await loginAsTeacher(browser);
  await teacher.getByRole("link", { name: "سجل المساعدين" }).click();
  await expect(teacher.getByRole("row", { name: new RegExp(ASSISTANT_NAME) }).first()).toBeVisible();
  await expect(teacher.getByRole("row", { name: new RegExp(`${ASSISTANT_NAME}.*حضور`) }).first()).toBeVisible();
});
