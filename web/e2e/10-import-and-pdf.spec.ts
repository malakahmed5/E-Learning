// Browser tests for Module 5, phase 3b (docs/12: E2): importing questions from a file, and an exam written as a PDF.
// Runs after 09 and uses its teacher, group, student (Laila) and the chapter written in 06.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { TEACHER_EMAIL, enterLoginCode } from "./email";
import { samplePdf } from "./pdf";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const CHAPTER = "الفصل الأول - الكهربية";
const GROUP = "مجموعة الواجب";
const STUDENT = "Laila Homework";
const STUDENT_PHONE = "01055550401";
const STUDENT_EMAIL = "laila@e2e.test";
const STUDENT_PASSWORD = "Student123";
const EXAM = "امتحان الـ PDF";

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

test("the teacher imports questions from a file and sees the problem of each one before saving", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "بنك الأسئلة" }).click();
  await page.getByRole("button", { name: "استيراد من Word أو Excel" }).click();
  const dialog = page.getByRole("dialog", { name: "استيراد أسئلة من ملف" });
  await dialog.getByLabel("الشابتر").selectOption({ label: CHAPTER });

  // The Excel template downloads as a real file.
  const download = page.waitForEvent("download");
  await dialog.getByRole("button", { name: "قالب Excel" }).click();
  expect((await download).suggestedFilename()).toBe("questions-template.xlsx");

  const file =
    "1) وحدة قياس الشحنة الكهربية\nأ) الكولوم\nب) الأمبير\nالإجابة: أ\n\n" +
    "2) شدة التيار تزيد بزيادة المقاومة\nالإجابة: غلط\nالصعوبة: صعب\n\n" +
    "3) سؤال من غير إجابة\nأ) اختيار\nب) اختيار تاني\n";
  await dialog.locator("input[type=file]").setInputFiles({ name: "أسئلة.txt", mimeType: "text/plain", buffer: Buffer.from(file, "utf8") });

  await expect(dialog.getByRole("status")).toContainText("لقينا 3 سؤال، منهم 2 جاهزين للحفظ.");
  await expect(dialog.getByText("الإجابة الصح مش مكتوبة")).toBeVisible();
  await expect(dialog.getByRole("checkbox", { name: "احفظ سؤال سطر 10" })).toBeDisabled();

  // The teacher keeps only the first one.
  await dialog.getByRole("checkbox", { name: "احفظ سؤال سطر 6" }).uncheck();
  await dialog.getByRole("button", { name: "حفظ 1 سؤال" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("تم إضافة 1 سؤال للبنك")).toBeVisible();
  await expect(page.getByText("وحدة قياس الشحنة الكهربية")).toBeVisible();
  await expect(page.getByText("شدة التيار تزيد بزيادة المقاومة")).toHaveCount(0);
  await page.context().close();
});

test("the teacher uploads an exam as a PDF and fills its answer sheet", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // Laila's browser from 09 is closed: open her account on a new device.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("row", { name: new RegExp(STUDENT) }).getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.getByRole("link", { name: "الامتحانات" }).click();
  await page.getByRole("button", { name: "امتحان جديد" }).click();
  const dialog = page.getByRole("dialog", { name: "امتحان جديد" });
  await dialog.getByLabel("اسم الامتحان").fill(EXAM);
  await dialog.getByRole("checkbox", { name: new RegExp(GROUP) }).check();
  await dialog.getByLabel("المدة (دقيقة)").fill("30");
  await dialog.getByRole("radio", { name: /امتحان PDF/ }).check();
  // The order of a PDF is the file's: no shuffling options.
  await expect(dialog.getByRole("checkbox", { name: /ترتيب الأسئلة/ })).toHaveCount(0);

  await dialog.locator("#exam-paper-file").setInputFiles({ name: "exam.pdf", mimeType: "application/pdf", buffer: samplePdf(["1) Unit of charge?  a) coulomb  b) ampere  c) volt  d) watt", "2) Current rises with resistance (true / false)", "3) State Ohm's law"]) });
  await expect(dialog.getByText("exam.pdf")).toBeVisible();
  await dialog.getByLabel("عدد الأسئلة في الملف").fill("3");
  await expect(dialog.getByText("3 من غير إجابة صح")).toBeVisible();
  await expect(dialog.getByRole("button", { name: "إنشاء الامتحان" })).toBeDisabled();

  await dialog.getByRole("radio", { name: "السؤال 1: الإجابة أ" }).check();
  await dialog.getByLabel("نوع السؤال 2").selectOption("TrueFalse");
  await dialog.getByRole("radio", { name: "السؤال 2: الإجابة غلط" }).check();
  await dialog.getByLabel("نوع السؤال 3").selectOption("Written");
  await dialog.getByLabel("الإجابة النموذجية للسؤال 3").fill("V = I R");
  await dialog.getByLabel("درجة السؤال 3").fill("3");
  await expect(dialog.getByText("3 سؤال، المجموع 5 درجة")).toBeVisible();

  await dialog.getByRole("button", { name: "إنشاء الامتحان" }).click();
  await expect(dialog).toHaveCount(0);
  const card = page.locator(".exam-card", { hasText: EXAM });
  await expect(card).toContainText("PDF");
  await expect(card).toContainText("3 سؤال");
  await page.context().close();
});

test("the student reads the PDF in the page and answers on the sheet", async ({ browser }) => {
  const page = await login(browser, STUDENT_PHONE, STUDENT_PASSWORD, STUDENT_EMAIL);
  const exams = page.getByRole("region", { name: "امتحاناتي" });
  await exams.locator(".my-homework", { hasText: EXAM }).getByRole("button", { name: "ابدأ الامتحان" }).click();
  await expect(page.getByRole("heading", { name: EXAM })).toBeVisible();

  // pdf.js draws the page.
  const paper = page.getByRole("region", { name: "ورقة الامتحان" });
  await expect(paper.getByRole("img", { name: "صفحة 1 من 1" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "ورقة الإجابة" })).toBeVisible();

  await page.getByRole("listitem", { name: "سؤال 1" }).locator(".answer-option", { hasText: "أ" }).locator("input").check();
  await page.getByRole("listitem", { name: "سؤال 2" }).getByLabel("غلط", { exact: true }).check();
  await page.getByRole("listitem", { name: "سؤال 3" }).getByRole("textbox").fill("V = I R");
  await page.getByRole("listitem", { name: "سؤال 3" }).getByRole("button", { name: "حفظ الإجابة" }).click();
  await expect(page.getByText("كل إجابة بتتحفظ أول ما تختارها", { exact: false })).toBeVisible();

  await page.getByRole("button", { name: "تسليم الامتحان" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "تسليم الامتحان" }).click();
  await expect(page.getByText("سلّمت الامتحان.")).toBeVisible();
  await page.context().close();
});

test("the teacher sees the paper next to the results and the choice answers already graded", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الامتحانات" }).click();
  await page.locator(".exam-card", { hasText: EXAM }).getByRole("link", { name: "النتايج" }).click();

  await page.getByRole("button", { name: "اعرض ورقة الامتحان" }).click();
  await expect(page.getByRole("region", { name: "ورقة الامتحان" }).getByRole("img", { name: "صفحة 1 من 1" })).toBeVisible();

  const row = page.getByRole("row", { name: new RegExp(STUDENT) });
  await row.getByRole("button", { name: `تسليم ${STUDENT}` }).click();
  const review = page.getByRole("dialog", { name: `تسليم ${STUDENT}` });
  await expect(review).toContainText("V = I R");
  await page.context().close();
});
