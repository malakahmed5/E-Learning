// Browser tests for Module 5, phase 2: homework (docs/12: E6, E9, E11, E12).
// Runs after 06 (it uses the questions written there). It makes its own group with a lesson every day
// from 00:00 to 00:01 (Cairo), so today's homework is open the whole day, and a new student activated with a code.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ADMIN_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const GROUP = "مجموعة الواجب";
const STUDENT = "Laila Homework";
const STUDENT_PHONE = "01055550401";
const STUDENT_EMAIL = "laila@e2e.test";
const STUDENT_PASSWORD = "Student123";
const HOMEWORK = "واجب الحصة الأولى";
const DAYS = ["Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];

test.describe.configure({ mode: "serial" });

// One student, one device: the student keeps the same browser between the tests
// (a new browser would be a second device, and the account would be locked).
let studentPage: Page | null = null;

test.afterAll(async () => {
  await studentPage?.context().close();
});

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

test("the teacher prepares a group, a student and a written question", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // A group with a lesson every day, 00:00 to 00:01.
  await page.getByRole("link", { name: "المجموعات" }).click();
  await page.getByRole("button", { name: "مجموعة جديدة" }).first().click();
  let dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم المجموعة").fill(GROUP);
  await dialog.getByLabel("السنة الدراسية").selectOption({ label: "الأول الإعدادي" });
  for (let i = 1; i < DAYS.length; i++) {
    await dialog.getByRole("button", { name: "إضافة موعد" }).click();
  }
  for (let i = 0; i < DAYS.length; i++) {
    await dialog.getByLabel("اليوم").nth(i).selectOption(DAYS[i]);
    await dialog.getByLabel("من", { exact: true }).nth(i).fill("00:00");
    await dialog.getByLabel("إلى", { exact: true }).nth(i).fill("00:01");
  }
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("row", { name: new RegExp(GROUP) })).toBeVisible();

  // The student.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("button", { name: "طالب جديد" }).click();
  dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الطالب").fill(STUDENT);
  await dialog.getByLabel("موبايل الطالب").fill(STUDENT_PHONE);
  await dialog.getByLabel("إيميل الطالب").fill(STUDENT_EMAIL);
  await dialog.getByLabel("المجموعة").selectOption({ label: `${GROUP} (الأول الإعدادي)` });
  await dialog.getByLabel("اسم ولي الأمر").fill("Parent of Laila");
  await dialog.getByLabel("واتساب ولي الأمر").fill("01155509878");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("row", { name: new RegExp(STUDENT) })).toBeVisible();

  // A written question for the person who grades.
  await page.getByRole("link", { name: "بنك الأسئلة" }).click();
  await page.getByRole("button", { name: "سؤال جديد" }).click();
  dialog = page.getByRole("dialog", { name: "سؤال جديد" });
  await dialog.getByLabel("نوع السؤال").selectOption({ label: "مقالي" });
  await dialog.getByLabel("الدرجة").fill("4");
  await dialog.getByLabel("نص السؤال").fill("اكتب نص قانون أوم");
  await dialog.getByLabel("الإجابة النموذجية").fill("شدة التيار تتناسب طرديًا مع فرق الجهد");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(dialog).toHaveCount(0);
  await page.context().close();
});

test("the student opens the account with a free-week code", async ({ browser }) => {
  const owner = await login(browser, "01000000009", "Admin12345", ADMIN_EMAIL);
  await owner.getByRole("link", { name: "أكواد الاشتراك" }).click();
  await owner.getByRole("button", { name: "توليد أكواد" }).click();
  const dialog = owner.getByRole("dialog");
  await dialog.getByLabel("نوع الكود").selectOption({ label: "أسبوع مجاني" });
  await dialog.getByLabel("عدد الأكواد").fill("1");
  await dialog.getByRole("button", { name: "توليد أكواد" }).click();
  const code = (await owner.getByRole("dialog", { name: "تم توليد 1 كود" }).locator(".code-list li").first().innerText()).trim();
  await owner.context().close();

  const student = await (await browser.newContext()).newPage();
  await student.goto("/activate");
  await student.getByLabel("رقم الموبايل").fill(STUDENT_PHONE);
  await student.getByLabel("الكود", { exact: true }).fill(code);
  await student.getByLabel("كلمة المرور الجديدة").fill(STUDENT_PASSWORD);
  await student.getByRole("button", { name: "تفعيل الحساب" }).click();
  await expect(student.getByRole("heading", { name: "تم تفعيل حسابك" })).toBeVisible();
  await student.context().close();
});

test("the teacher sets homework for today's lesson from the bank", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الواجبات" }).click();
  await expect(page.getByRole("heading", { name: "الواجبات" })).toBeVisible();

  await page.getByRole("button", { name: "واجب جديد" }).click();
  const dialog = page.getByRole("dialog", { name: "واجب جديد" });
  await dialog.getByLabel("عنوان الواجب").fill(HOMEWORK);
  await dialog.getByLabel("تاريخ الحصة").fill(new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date()));
  await dialog.getByLabel("يقفل قبل الحصة الجاية بكام ساعة").fill("0");
  await dialog.getByRole("checkbox", { name: new RegExp(GROUP) }).check();

  // Every question of the year from the bank (two from 06 and the written one).
  const picks = dialog.locator(".pick-row input");
  await expect(picks.first()).toBeVisible();
  const count = await picks.count();
  for (let i = 0; i < count; i++) {
    await picks.nth(i).check();
  }
  await dialog.getByRole("button", { name: "إنشاء الواجب" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("تم إنشاء الواجب")).toBeVisible();

  const card = page.locator(".homework-card", { hasText: HOMEWORK });
  await expect(card).toContainText(GROUP);
  await expect(card).toContainText("0 / 1");

  // The same lesson cannot get a second homework.
  await page.getByRole("button", { name: "واجب جديد" }).click();
  const again = page.getByRole("dialog", { name: "واجب جديد" });
  await again.getByLabel("عنوان الواجب").fill("واجب مكرر");
  await again.getByLabel("تاريخ الحصة").fill(new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date()));
  await again.getByRole("checkbox", { name: new RegExp(GROUP) }).check();
  await again.locator(".pick-row input").first().check();
  await again.getByRole("button", { name: "إنشاء الواجب" }).click();
  await expect(again.getByRole("alert")).toContainText("الحصة دي ليها واجب بالفعل");
  await again.getByRole("button", { name: "إلغاء" }).click();
  await page.context().close();
});

test("the student solves the homework and hands it in, without seeing the right answers", async ({ browser }) => {
  const page = await login(browser, STUDENT_PHONE, STUDENT_PASSWORD, STUDENT_EMAIL);
  studentPage = page;
  const list = page.getByRole("region", { name: "واجباتي" });
  await expect(list).toContainText(HOMEWORK);
  await list.getByRole("link", { name: "حل الواجب" }).click();
  await expect(page.getByRole("heading", { name: HOMEWORK })).toBeVisible();

  // No right answer is marked before approval.
  await expect(page.locator(".answer-option.is-correct")).toHaveCount(0);

  const questions = page.locator(".solve-list > li");
  const total = await questions.count();
  for (let i = 0; i < total; i++) {
    const question = questions.nth(i);
    const radios = question.getByRole("radio");
    if ((await radios.count()) > 0) {
      await radios.first().check();
      await expect(radios.first()).toBeChecked();
    } else {
      await question.getByRole("textbox").fill("التيار يساوي الجهد على المقاومة");
      await question.getByRole("button", { name: "حفظ الإجابة" }).click();
      await expect(question.getByRole("button", { name: "حفظ الإجابة" })).toHaveCount(0);
    }
  }

  // Answers are kept: they are still there after reloading the page (once the page says they are saved).
  await expect(page.getByText("كل إجابة بتتحفظ أول ما تختارها", { exact: false })).toBeVisible();
  await page.reload();
  await expect(page.locator(".solve-list input[type=radio]:checked")).toHaveCount(total - 1);

  await page.getByRole("button", { name: "تسليم الواجب" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "تسليم الواجب" }).click();
  await expect(page.getByText("سلّمت الواجب.")).toBeVisible();
  await expect(page.getByRole("button", { name: "تسليم الواجب" })).toHaveCount(0);
  await expect(page.locator(".solve-list input[type=radio]").first()).toBeDisabled();
});

test("the teacher grades the written answer and approves, then the student sees the result", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الواجبات" }).click();
  const card = page.locator(".homework-card", { hasText: HOMEWORK });
  await expect(card).toContainText("1 / 1");
  await card.getByRole("link", { name: "التسليمات" }).click();

  const row = page.getByRole("row", { name: new RegExp(STUDENT) });
  await expect(row).toContainText("اتسلّم");
  await expect(row).toContainText("1 إجابة مستنية تصحيح");
  await row.getByRole("button", { name: `تسليم ${STUDENT}` }).click();

  const review = page.getByRole("dialog", { name: `تسليم ${STUDENT}` });
  // Approving before grading the written answer is refused.
  await review.getByRole("button", { name: "اعتماد النتيجة" }).click();
  await expect(review.getByRole("alert")).toHaveText("صحح كل الإجابات المقالية والصور الأول.");

  await review.getByLabel("الدرجة من 4").fill("3");
  await review.getByRole("button", { name: "حفظ" }).click();
  await expect(review.locator(".review-total")).not.toContainText("لسه");
  await review.getByRole("button", { name: "اعتماد النتيجة" }).click();
  await expect(page.getByText("تم الاعتماد. الطالب يقدر يشوف درجته دلوقتي.")).toBeVisible();
  await review.getByRole("button", { name: "إغلاق" }).first().click();
  await expect(row).toContainText("اتصحح");
  await page.context().close();

  // The student now sees the score and the right answers.
  const student = studentPage!;
  await student.goto("/");
  const list = student.getByRole("region", { name: "واجباتي" });
  await expect(list).toContainText("درجتك");
  await list.getByRole("link", { name: "عرض" }).click();
  await expect(student.getByText("الدرجة:")).toBeVisible();
  await expect(student.locator(".answer-option.is-correct").first()).toBeVisible();
  await expect(student.getByText("شدة التيار تتناسب طرديًا مع فرق الجهد")).toBeVisible();
});
