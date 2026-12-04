// Browser tests for Module 5, phase 2b (docs/12: E7, E13, E14): the quiz after the homework, its lock on the
// next homework, and a new deadline for one student. Runs after 07 and uses its group and student (Laila).
// Two homeworks for lessons that already passed (two days ago with a quiz, and yesterday), reopened for Laila.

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
const FIRST = "واجب بكويز";
const SECOND = "الواجب اللي بعده";

test.describe.configure({ mode: "serial" });

// Egypt's date some days ago as "yyyy-mm-dd".
function daysAgo(days: number): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date(Date.now() - days * 86_400_000));
}

async function login(browser: Browser, loginName: string, password: string, email: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(loginName);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, email);
  return page;
}

async function newHomework(page: Page, title: string, lessonDate: string, quiz: boolean) {
  await page.getByRole("button", { name: "واجب جديد" }).click();
  const dialog = page.getByRole("dialog", { name: "واجب جديد" });
  await dialog.getByLabel("عنوان الواجب").fill(title);
  await dialog.getByLabel("تاريخ الحصة").fill(lessonDate);
  await dialog.getByLabel("يقفل قبل الحصة الجاية بكام ساعة").fill("0");
  await dialog.getByRole("checkbox", { name: new RegExp(GROUP) }).check();
  // Only the written question: the multiple choice and true/false ones stay for the quiz.
  await dialog.locator(".pick-row", { hasText: "اكتب نص قانون أوم" }).locator("input").check();
  if (quiz) {
    await dialog.getByLabel("عدد أسئلة الكويز").fill("1");
    await dialog.getByLabel("النجاح من (%)").fill("100");
    await dialog.getByLabel("عدد المحاولات").fill("2");
  }
  await dialog.getByRole("button", { name: "إنشاء الواجب" }).click();
  await expect(dialog).toHaveCount(0);
}

async function reopenFor(page: Page, title: string) {
  await page.getByRole("link", { name: "الواجبات" }).click();
  await page.locator(".homework-card", { hasText: title }).getByRole("link", { name: "التسليمات" }).click();
  const row = page.getByRole("row", { name: new RegExp(STUDENT) });
  await expect(row).toContainText("ماتسلّمش");
  await row.getByRole("button", { name: `فتح الواجب تاني لـ ${STUDENT}` }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح تاني" }).click();
  await expect(page.getByText("تم فتح الواجب للطالب")).toBeVisible();
  await expect(row).toContainText("مفتوح");
}

test("the teacher makes two past homeworks, the first with a quiz, and reopens both for one student", async ({ browser }) => {
  const page = await login(browser, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();

  // Laila's browser from 07 is closed: open her account on a new device.
  await page.getByRole("link", { name: "الطلاب" }).click();
  const studentRow = page.getByRole("row", { name: new RegExp(STUDENT) });
  await studentRow.getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.getByRole("link", { name: "الواجبات" }).click();
  await newHomework(page, FIRST, daysAgo(2), true);
  await newHomework(page, SECOND, daysAgo(1), false);
  await expect(page.locator(".homework-card", { hasText: FIRST })).toContainText("كويز 1 أسئلة");

  // Both lessons are over: the student missed them. The teacher gives her a new deadline.
  await reopenFor(page, FIRST);
  await reopenFor(page, SECOND);

  // The board shows the homework under each lesson, and the new filter.
  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: `${GROUP} (الأول الإعدادي)` });
  await expect(page.getByLabel("فلتر").locator("option", { hasText: "مين ماسلّمش واجب الشهر ده" })).toHaveCount(1);
  await page.context().close();
});

test("failing the quiz locks the next homework; passing it on the second try opens it", async ({ browser }) => {
  const page = await login(browser, STUDENT_PHONE, STUDENT_PASSWORD, STUDENT_EMAIL);
  const list = page.getByRole("region", { name: "واجباتي" });
  await expect(list).toContainText(FIRST);

  // Hand in the first homework.
  await list.locator(".my-homework", { hasText: FIRST }).getByRole("link", { name: "حل الواجب" }).click();
  await page.getByRole("textbox").fill("التيار يساوي الجهد على المقاومة");
  await page.getByRole("button", { name: "تسليم الواجب" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "تسليم الواجب" }).click();
  await expect(page.getByText("سلّمت الواجب.")).toBeVisible();

  // The quiz: answer wrong on purpose.
  const quiz = page.getByRole("region", { name: "كويز بعد الواجب" });
  await quiz.getByRole("button", { name: "ابدأ الكويز" }).click();
  await answerQuiz(quiz, false);
  await quiz.getByRole("button", { name: "خلّصت، شوف النتيجة" }).click();
  await expect(quiz.getByText(/ماعدّيتش/)).toBeVisible();

  // The next homework is locked, with a way back to the quiz.
  await page.getByRole("link", { name: "الرئيسية" }).click();
  const next = list.locator(".my-homework", { hasText: SECOND });
  await expect(next).toContainText("مقفول لحد ما تعدّي الكويز");
  await expect(list).toContainText(`لسه ماعدّيتش كويز "${FIRST}"`);
  await next.getByRole("link", { name: "حل الواجب" }).click();
  await expect(page.getByText(`الواجب ده هيفتح لما تعدّي كويز "${FIRST}"`)).toBeVisible();
  await expect(page.getByRole("textbox")).toBeDisabled();
  await page.getByRole("link", { name: "روح للكويز" }).click();

  // Second try: right answers.
  await quiz.getByRole("button", { name: /حاول تاني/ }).click();
  await answerQuiz(quiz, true);
  await quiz.getByRole("button", { name: "خلّصت، شوف النتيجة" }).click();
  await expect(quiz.getByText(/برافو! عدّيت الكويز/)).toBeVisible();

  // Now the next homework opens.
  await page.getByRole("link", { name: "الرئيسية" }).click();
  await expect(list.locator(".my-homework", { hasText: SECOND })).not.toContainText("مقفول");
  await list.locator(".my-homework", { hasText: SECOND }).getByRole("link", { name: "حل الواجب" }).click();
  await expect(page.getByRole("textbox")).toBeEnabled();
  await page.context().close();
});

// The pool from 06: "لو الجهد 12 فولت..." (right: 4 أمبير) and "المقاومة تزيد بزيادة طول السلك" (right: صح).
async function answerQuiz(quiz: ReturnType<Page["getByRole"]>, right: boolean) {
  const question = quiz.locator(".solve-list > li").first();
  const text = await question.innerText();
  if (text.includes("طول السلك")) {
    await question.getByLabel(right ? "صح" : "غلط", { exact: true }).check();
  } else {
    await question.locator(".answer-option", { hasText: right ? "4 أمبير" : "2 أمبير" }).locator("input").check();
  }
}
