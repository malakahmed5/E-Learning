// Browser tests for Module 5, phase 1: chapters, topics and the question bank (docs/12, E1–E5, E12).
// Runs after 01–05 and uses the teacher "Mr Ahmed Physics" and the assistant Sara.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ASSISTANT_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const ASSISTANT_PHONE = "01055550077";
const ASSISTANT_PASSWORD = "Assistant123";
const ASSISTANT_NAME = "Sara Assistant";
const CHAPTER = "الفصل الأول - الكهربية";
const TOPIC = "قانون أوم";

test.describe.configure({ mode: "serial" });

async function login(browser: Browser, phone: string, password: string, email: string): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(phone);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, email);
  return page;
}

async function openBankAsTeacher(browser: Browser): Promise<Page> {
  const page = await login(browser, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await page.getByRole("link", { name: "بنك الأسئلة" }).click();
  await expect(page.getByRole("heading", { name: "بنك الأسئلة" })).toBeVisible();
  return page;
}

test("the teacher adds a chapter and a topic, and a repeated chapter name is refused", async ({ browser }) => {
  const page = await openBankAsTeacher(browser);

  // No chapters yet: adding questions waits for a chapter.
  await expect(page.getByText("مفيش شابترات للسنة دي لسه.")).toBeVisible();
  await expect(page.getByRole("button", { name: "سؤال جديد" })).toBeDisabled();

  await page.getByRole("button", { name: "شابتر جديد" }).click();
  let dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الشابتر").fill(CHAPTER);
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("button", { name: new RegExp(`^${CHAPTER}`) })).toBeVisible();

  await page.getByRole("button", { name: "شابتر جديد" }).click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الشابتر").fill(CHAPTER);
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(dialog.getByRole("alert")).toHaveText("فيه شابتر تاني بنفس الاسم في السنة دي.");
  await dialog.getByRole("button", { name: "إلغاء" }).click();

  await page.getByRole("button", { name: `إضافة درس في ${CHAPTER}` }).click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الدرس").fill(TOPIC);
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("button", { name: new RegExp(`^${TOPIC}`) })).toBeVisible();

  await page.context().close();
});

test("the teacher writes a multiple choice question with an equation, and a true/false question", async ({ browser }) => {
  const page = await openBankAsTeacher(browser);
  await page.getByRole("button", { name: new RegExp(`^${TOPIC}`) }).click();

  // Multiple choice, with an equation inserted from the equation editor (typed as LaTeX here).
  await page.getByRole("button", { name: "سؤال جديد" }).click();
  const dialog = page.getByRole("dialog", { name: "سؤال جديد" });
  await expect(dialog.getByLabel("الدرس")).toHaveValue(/\d+/); // the chosen topic is filled in
  await dialog.getByLabel("نص السؤال").fill("لو الجهد 12 فولت، احسب");
  await dialog.getByRole("button", { name: "∑ معادلة" }).click();
  const equation = page.getByRole("dialog", { name: "إدراج معادلة" });
  await equation.getByLabel("المعادلة بصيغة LaTeX (اختياري)").fill("I=\\frac{V}{R}");
  await equation.getByRole("button", { name: "إدراج" }).click();
  await expect(equation).toHaveCount(0);
  await expect(dialog.getByLabel("نص السؤال")).toHaveValue(/\\\(I=\\frac\{V\}\{R\}\\\)/);
  await expect(dialog.locator(".question-preview .katex")).toBeVisible();

  await dialog.getByLabel("الاختيار 1", { exact: true }).fill("2 أمبير");
  await dialog.getByLabel("الاختيار 2", { exact: true }).fill("4 أمبير");
  await dialog.getByLabel("الاختيار 3", { exact: true }).fill("6 أمبير");
  await dialog.getByLabel("الاختيار 4", { exact: true }).fill("4 أمبير");
  await dialog.getByLabel("الاختيار 2 هو الصح").check();
  await dialog.getByRole("button", { name: "حفظ" }).click();
  // Two choices with the same text are refused.
  await expect(dialog.getByRole("alert")).toHaveText("فيه اختيارين بنفس الكلام.");
  await dialog.getByLabel("الاختيار 4", { exact: true }).fill("8 أمبير");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("تم إضافة السؤال")).toBeVisible();

  const card = page.locator(".question-card").first();
  await expect(card).toContainText("اختيار من متعدد");
  await expect(card).toContainText(TOPIC);
  await expect(card.locator(".katex")).toBeVisible();
  await expect(card.locator(".choice-list .is-correct")).toContainText("4 أمبير");

  // True/false: the right answer is required.
  await page.getByRole("button", { name: "سؤال جديد" }).click();
  const second = page.getByRole("dialog", { name: "سؤال جديد" });
  await second.getByLabel("نوع السؤال").selectOption({ label: "صح وغلط" });
  await second.getByLabel("الصعوبة").selectOption({ label: "صعب" });
  await second.getByLabel("نص السؤال").fill("المقاومة تزيد بزيادة طول السلك");
  await second.getByRole("button", { name: "حفظ" }).click();
  await expect(second.getByRole("alert")).toHaveText("اختار الجملة صح ولا غلط.");
  await second.getByLabel("صح", { exact: true }).check();
  await second.getByRole("button", { name: "حفظ" }).click();
  await expect(second).toHaveCount(0);
  await expect(page.locator(".question-card")).toHaveCount(2);

  // Filters: by difficulty, and by words.
  await page.getByLabel("الصعوبة").selectOption({ label: "صعب" });
  await expect(page.getByText("1 سؤال")).toBeVisible();
  await expect(page.locator(".question-card").first()).toContainText("طول السلك");
  await page.getByLabel("الصعوبة").selectOption({ label: "كل المستويات" });
  await expect(page.getByText("2 سؤال")).toBeVisible();
  await page.getByRole("searchbox").fill("الجهد");
  await expect(page.getByText("1 سؤال")).toBeVisible();
  await expect(page.locator(".question-card")).toHaveCount(1);
  await expect(page.locator(".question-card").first()).toContainText("الجهد");
  await page.getByRole("searchbox").fill("");
  await expect(page.getByText("2 سؤال")).toBeVisible();

  // The chapter shows how many questions it has.
  await expect(page.getByRole("button", { name: new RegExp(`^${CHAPTER}`) })).toContainText("(2)");
  await page.context().close();
});

test("archiving hides a question, and it can be brought back", async ({ browser }) => {
  const page = await openBankAsTeacher(browser);
  const card = page.locator(".question-card", { hasText: "طول السلك" });
  await card.getByRole("button", { name: "أرشفة" }).click();
  await expect(page.getByText("تمت الأرشفة")).toBeVisible();
  await expect(page.locator(".question-card", { hasText: "طول السلك" })).toHaveCount(0);

  await page.getByLabel("اعرض المؤرشف").check();
  const archived = page.locator(".question-card", { hasText: "طول السلك" });
  await expect(archived).toContainText("مؤرشف");
  await archived.getByRole("button", { name: "رجّعه" }).click();
  await expect(page.getByText("رجع تاني")).toBeVisible();
  await page.context().close();
});

test("an assistant without the exams permission has no question bank", async ({ browser }) => {
  const teacher = await login(browser, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await teacher.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await teacher.getByRole("link", { name: "المساعدون" }).click();
  const row = teacher.getByRole("row", { name: new RegExp(ASSISTANT_NAME) });
  await row.getByRole("button", { name: "الصلاحيات" }).click();
  await teacher.getByRole("dialog").getByLabel("الامتحانات والواجبات").uncheck();
  await teacher.getByRole("dialog").getByRole("button", { name: "حفظ" }).click();
  await expect(teacher.getByText("تم حفظ الصلاحيات")).toBeVisible();

  const assistant = await login(browser, ASSISTANT_PHONE, ASSISTANT_PASSWORD, ASSISTANT_EMAIL);
  await expect(assistant.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مساعد`)).toBeVisible();
  await expect(assistant.getByRole("link", { name: "بنك الأسئلة" })).toHaveCount(0);
  await assistant.goto("/question-bank");
  await expect(assistant.getByText("المدرس ما سمحلكش تعمل ده.").first()).toBeVisible();
  await assistant.context().close();

  // Give it back.
  await row.getByRole("button", { name: "الصلاحيات" }).click();
  await teacher.getByRole("dialog").getByLabel("الامتحانات والواجبات").check();
  await teacher.getByRole("dialog").getByRole("button", { name: "حفظ" }).click();
  await expect(teacher.getByText("تم حفظ الصلاحيات")).toBeVisible();
  await teacher.context().close();
});
