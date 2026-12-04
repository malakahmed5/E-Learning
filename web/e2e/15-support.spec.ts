// Browser test for Module 11 phase 3 (docs/16: O3, O9-O12): support. Runs after 14.
import { expect, test, type Browser, type Page } from "@playwright/test";
import { ADMIN_EMAIL, TEACHER_EMAIL, emailsTo, enterLoginCode } from "./email";

const TEACHER_PLATFORM = "Mr Ahmed Physics";
const LAILA_EMAIL = "laila@e2e.test";

test.describe.configure({ mode: "serial" });

async function login(page: Page, loginName: string, password: string, email: string) {
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(loginName);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, email);
}

async function teacherPage(browser: Browser): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await login(page, "01055550001", "Teacher123", TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  return page;
}

// The student's browser stays open through the three steps: one device per student.
let student: Page;

test("the student sends a lesson problem to the teacher", async ({ browser }) => {
  // Laila's browser from 12 is closed: open her account on a new device.
  const teacher = await teacherPage(browser);
  await teacher.getByRole("link", { name: "الطلاب" }).click();
  await teacher.getByRole("row", { name: /Laila Homework/ }).getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await teacher.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(teacher.getByRole("dialog")).toHaveCount(0);
  await teacher.context().close();

  student = await (await browser.newContext()).newPage();
  await login(student, "01055550401", "Student123", LAILA_EMAIL);
  await student.getByRole("link", { name: "افتح الدعم" }).click();
  await student.getByRole("button", { name: "مشكلة جديدة" }).click();
  await expect(student.getByRole("button", { name: "إرسال المشكلة" })).toBeDisabled();
  await student.getByLabel("المشكلة في إيه؟").selectOption({ label: "درس أو درجة (المدرس بيرد)" });
  await student.getByLabel("عنوان المشكلة").fill("درجة الواجب");
  await student.getByLabel("اشرح المشكلة").fill("درجتي ناقصة");
  await student.getByRole("button", { name: "إرسال المشكلة" }).click();
  await expect(student.getByRole("log")).toContainText("درجتي ناقصة");
  await expect(student.getByRole("button", { name: "إقفال المشكلة" })).toHaveCount(0);
});

test("the teacher answers and closes it", async ({ browser }) => {
  const before = emailsTo(LAILA_EMAIL).length;
  const teacher = await teacherPage(browser);
  await expect(teacher.getByRole("link", { name: "الدعم 1" })).toBeVisible();
  await teacher.getByRole("link", { name: "الدعم" }).click();
  await teacher.getByRole("region", { name: "مشاكل الطلاب" }).getByRole("button", { name: /درجة الواجب/ }).click();
  await expect(teacher.getByRole("log")).toContainText("درجتي ناقصة");
  await expect(teacher.getByRole("link", { name: "الدعم", exact: true })).toBeVisible();
  await teacher.getByLabel("اكتب رسالتك").fill("هراجعها وأصلحها");
  await teacher.getByRole("button", { name: "إرسال", exact: true }).click();
  await expect(teacher.getByRole("log")).toContainText("هراجعها وأصلحها");
  await expect.poll(() => emailsTo(LAILA_EMAIL).slice(before).filter((email) => email.Subject === "رد جديد من الدعم").length).toBe(1);
  await teacher.getByRole("button", { name: "إقفال المشكلة" }).click();
  await expect(teacher.getByText("المشكلة مقفولة")).toBeVisible();
  await teacher.context().close();
});

test("the student reads the answer and writes again, which opens it", async () => {
  await student.goto("/");
  await expect(student.getByText("ردود جديدة: 1")).toBeVisible();
  await student.getByRole("link", { name: "افتح الدعم" }).click();
  await student.getByRole("button", { name: /درجة الواجب/ }).click();
  await expect(student.getByRole("log")).toContainText("هراجعها وأصلحها");
  await student.getByLabel("اكتب رسالتك").fill("شكرًا، لسه ناقصة");
  await student.getByRole("button", { name: "إرسال", exact: true }).click();
  await expect(student.getByRole("region", { name: "مشاكلي" }).getByRole("button", { name: /درجة الواجب/ })).toContainText("مفتوحة");
  await student.context().close();
});

test("the owner answers the teacher's problem", async ({ browser }) => {
  const teacher = await teacherPage(browser);
  await teacher.getByRole("link", { name: "الدعم" }).click();
  await teacher.getByRole("button", { name: "مشكلة جديدة" }).click();
  await teacher.getByLabel("عنوان المشكلة").fill("الكود مش راضي يشتغل");
  await teacher.getByLabel("اشرح المشكلة").fill("كود طالب بيقول غلط");
  await teacher.getByRole("button", { name: "إرسال المشكلة" }).click();
  await expect(teacher.getByRole("log")).toContainText("كود طالب بيقول غلط");

  const owner = await (await browser.newContext()).newPage();
  await login(owner, "01000000009", "Admin12345", ADMIN_EMAIL);
  await owner.getByRole("link", { name: "الدعم" }).click();
  const inbox = owner.getByRole("region", { name: "مشاكل المدرسين والطلاب" });
  await inbox.getByRole("button", { name: /الكود مش راضي يشتغل/ }).click();
  await expect(inbox).not.toContainText("درجة الواجب"); // sent to the teacher, not to the owner
  await owner.getByLabel("اكتب رسالتك").fill("ابعت آخر 4 حروف من الكود");
  await owner.getByRole("button", { name: "إرسال", exact: true }).click();
  await expect(owner.getByRole("log")).toContainText("ابعت آخر 4 حروف");
  await owner.context().close();

  await teacher.reload();
  await expect(teacher.getByRole("log")).toContainText("ابعت آخر 4 حروف");
  await teacher.context().close();
});
