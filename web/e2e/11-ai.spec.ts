// Browser tests for Module 6 (docs/13): AI packages, the chapter booklet, AI questions and AI grade suggestions.
// The API runs with the fake AI (no key): fixed answers, no cost. Runs after 10 (its PDF exam has an ungraded written answer).

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ADMIN_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";
import { samplePdf } from "./pdf";

const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const CHAPTER = "الفصل الأول - الكهربية";
const STUDENT = "Laila Homework";
const PLAN = "الباقة المتوسطة";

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

test("the owner makes a package and turns it on for the teacher", async ({ browser }) => {
  const page = await login(browser, "01000000009", "Admin12345", ADMIN_EMAIL);
  await page.getByRole("link", { name: "باقات الذكاء الاصطناعي" }).click();
  await expect(page.getByRole("heading", { name: "باقات الذكاء الاصطناعي", level: 1 })).toBeVisible();

  await page.getByRole("button", { name: "باقة جديدة" }).click();
  const dialog = page.getByRole("dialog", { name: "باقة جديدة" });
  await dialog.getByLabel("اسم الباقة").fill(PLAN);
  await dialog.getByLabel("السعر في الشهر (جنيه)").fill("250");
  await dialog.getByLabel("أسئلة في الشهر").fill("100");
  await dialog.getByLabel("تصحيحات في الشهر").fill("300");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByText("تم حفظ الباقة")).toBeVisible();
  await expect(page.getByRole("row", { name: new RegExp(PLAN) })).toContainText("250 جنيه / شهر");

  await page.getByRole("button", { name: `تفعيل باقة لـ ${TEACHER_PLATFORM}` }).click();
  const activate = page.getByRole("dialog", { name: `تفعيل باقة لـ ${TEACHER_PLATFORM}` });
  await activate.getByLabel("ملاحظة (اختياري)").fill("تجربة");
  await activate.getByRole("button", { name: "تفعيل باقة" }).click();
  await expect(page.getByText(`تم تفعيل الباقة لـ ${TEACHER_PLATFORM}`)).toBeVisible();
  await expect(page.getByRole("row", { name: new RegExp(TEACHER_PLATFORM) })).toContainText("أسئلة: 0 من 100");
  await page.context().close();
});

test("the teacher uploads a booklet, the AI writes questions and the teacher keeps two", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الذكاء الاصطناعي" }).click();
  await expect(page.getByRole("heading", { name: PLAN })).toBeVisible();
  await expect(page.getByRole("meter", { name: "أسئلة بالذكاء الاصطناعي" })).toHaveAttribute("aria-valuetext", "فاضل 100 من 100");

  await page.getByRole("link", { name: "بنك الأسئلة" }).click();
  await page.getByRole("button", { name: new RegExp(`^${CHAPTER}`) }).click();
  const bar = page.getByRole("group", { name: `ملزمة ${CHAPTER}` });
  await expect(bar).toContainText("مفيش");
  await bar.getByLabel("ارفع ملزمة (PDF)").setInputFiles({ name: "ملزمة الكهربية.pdf", mimeType: "application/pdf", buffer: samplePdf(["Electricity booklet"]) });
  await expect(bar).toContainText("ملزمة الكهربية.pdf");

  await page.getByRole("button", { name: "توليد أسئلة بالذكاء الاصطناعي" }).click();
  const dialog = page.getByRole("dialog", { name: "توليد أسئلة بالذكاء الاصطناعي" });
  await expect(dialog.getByRole("status").first()).toContainText("فاضل في باقة الشهر ده 100 سؤال.");
  await dialog.getByLabel("عدد الأسئلة (لحد 20)").fill("3");
  await dialog.getByRole("button", { name: "اعمل 3 سؤال" }).click();
  await expect(dialog.getByText("اتعمل 3 سؤال، منهم 3 جاهزين.", { exact: false })).toBeVisible();

  await dialog.getByRole("checkbox", { name: "احفظ سؤال سطر 3" }).uncheck();
  await dialog.getByRole("button", { name: "حفظ 2 سؤال" }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText("تم إضافة 2 سؤال للبنك")).toBeVisible();
  await expect(page.getByText(`سؤال 1 عن ${CHAPTER}`)).toBeVisible();

  await page.getByRole("link", { name: "الذكاء الاصطناعي" }).click();
  await expect(page.getByRole("meter", { name: "أسئلة بالذكاء الاصطناعي" })).toHaveAttribute("aria-valuetext", "فاضل 97 من 100");
  await expect(page.getByRole("region", { name: "مين استخدم كام" })).toContainText("Ahmed");
  await page.context().close();
});

test("the AI suggests a grade for a written answer; the teacher uses it, saves and approves", async ({ browser }) => {
  const page = await loginAsTeacher(browser);
  await page.getByRole("link", { name: "الامتحانات" }).click();
  await page.locator(".exam-card", { hasText: "امتحان الـ PDF" }).getByRole("link", { name: "النتايج" }).click();
  await page.getByRole("row", { name: new RegExp(STUDENT) }).getByRole("button", { name: `تسليم ${STUDENT}` }).click();
  const review = page.getByRole("dialog", { name: `تسليم ${STUDENT}` });

  await review.getByRole("button", { name: "اقتراح درجة بالذكاء الاصطناعي" }).click();
  await expect(review.getByText("اقتراح الذكاء الاصطناعي: 3 من 3")).toBeVisible();
  await review.getByRole("button", { name: "استخدم الاقتراح" }).click();
  await expect(review.getByLabel("الدرجة من 3")).toHaveValue("3");
  await review.getByRole("button", { name: "حفظ" }).click();
  await review.getByRole("button", { name: "اعتماد النتيجة" }).click();
  await expect(page.getByText("تم الاعتماد. الطالب يقدر يشوف درجته دلوقتي.")).toBeVisible();
  await page.context().close();
});

test("the teacher sets the students' daily chatbot limit", async ({ browser }) => {
  const page = await loginAsTeacher(browser);

  // Laila's browser from 10 is closed: open her account on a new device.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("row", { name: new RegExp(STUDENT) }).getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);

  await page.getByRole("link", { name: "الذكاء الاصطناعي", exact: true }).click();
  const card = page.getByRole("region", { name: "المساعد الذكي للطلاب" });
  await expect(card.getByLabel("رسايل لكل طالب في اليوم")).toHaveValue("20");
  await card.getByLabel("رسايل لكل طالب في اليوم").fill("2");
  await card.getByRole("button", { name: "حفظ" }).click();
  await expect(card.getByRole("status")).toHaveText("تم الحفظ");

  // The teacher's own helper works with the chapter's booklet.
  await page.getByRole("link", { name: "المساعد الذكي" }).click();
  await page.getByLabel("الشابتر").selectOption({ label: CHAPTER });
  await page.getByRole("button", { name: "ابدأ" }).click();
  await page.getByLabel("رسالتك").fill("اقترح سؤال صعب");
  await page.getByRole("button", { name: "إرسال" }).click();
  await expect(page.getByRole("log")).toContainText("إجابة تجريبية (من ملزمة الكهربية.pdf) على: اقترح سؤال صعب");
  await page.context().close();
});

test("the student asks the chatbot about a chapter until the daily limit", async ({ browser }) => {
  const page = await login(browser, "01055550401", "Student123", "laila@e2e.test");
  await page.getByRole("link", { name: "افتح المساعد" }).click();
  await expect(page.getByText("محادثاتك محدش بيشوفها غيرك.")).toBeVisible();
  await page.getByLabel("الشابتر").selectOption({ label: CHAPTER });
  await page.getByRole("button", { name: "ابدأ" }).click();

  await page.getByLabel("رسالتك").fill("يعني إيه مقاومة؟");
  await page.keyboard.press("Enter");
  await expect(page.getByRole("log")).toContainText("إجابة تجريبية (من ملزمة الكهربية.pdf) على: يعني إيه مقاومة؟");
  await expect(page.getByRole("status").filter({ hasText: "فاضل لك" })).toHaveText("فاضل لك النهارده 1 رسالة من 2.");

  await page.getByLabel("رسالتك").fill("وإيه وحدتها؟");
  await page.getByRole("button", { name: "إرسال" }).click();
  await expect(page.getByRole("log")).toContainText("على: وإيه وحدتها؟");
  await expect(page.getByRole("button", { name: "إرسال" })).toBeDisabled();
  await page.context().close();
});
