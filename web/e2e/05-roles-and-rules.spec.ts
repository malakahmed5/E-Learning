// Browser tests for the owner decisions of step 3, played as each role, with the things each role
// must NOT be able to do (black-box: only what a person sees and clicks).
//
// Runs after 01–04 and uses their data: the teacher "Mr Ahmed Physics" (link mr-ahmed), the assistant Sara,
// the student Omar (activated in 03 on one browser), and the group "مجموعة كل يوم" from 04.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ADMIN_EMAIL, ASSISTANT_EMAIL, STUDENT_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";

const ADMIN_LOGIN = "01000000009";
const ADMIN_PASSWORD = "Admin12345";
const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
const TEACHER_SLUG = "mr-ahmed";
const ASSISTANT_PHONE = "01055550077";
const ASSISTANT_PASSWORD = "Assistant123";
const ASSISTANT_NAME = "Sara Assistant";
const STUDENT_NAME = "Omar Khaled Hassan";
const STUDENT_PHONE = "01055550101";
const STUDENT_PASSWORD = "Student123";
const GROUP_NAME = "مجموعة كل يوم";
const JOINER = "Mona Joined Online";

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

// ---------- Visitor → join request → teacher ----------

test("a visitor opens the teacher's public page and asks to join; the teacher accepts", async ({ browser }) => {
  // The teacher writes the page first (subject and bio).
  const teacher = await loginAsTeacher(browser);
  await teacher.getByRole("link", { name: "صفحتي" }).click();
  await teacher.getByLabel("المادة").fill("فيزياء");
  await teacher.getByLabel("نبذة عنك").fill("مدرس فيزياء للمرحلة الإعدادية");
  await teacher.getByRole("button", { name: "حفظ", exact: true }).first().click();
  await expect(teacher.getByText("تم الحفظ")).toBeVisible();

  // A visitor (not logged in) sees the page.
  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto(`/t/${TEACHER_SLUG}`);
  await expect(visitor.getByRole("heading", { name: TEACHER_PLATFORM })).toBeVisible();
  await expect(visitor.getByText("مدرس فيزياء للمرحلة الإعدادية")).toBeVisible();

  // A wrong link name says the teacher does not exist.
  const lost = await (await browser.newContext()).newPage();
  await lost.goto("/t/no-such-teacher-here");
  await expect(lost.getByText("المدرس مش موجود")).toBeVisible();
  await lost.context().close();

  // Sending the form with a bad phone number is refused before anything is sent.
  await visitor.getByRole("button", { name: "طالب جديد؟ سجّل هنا" }).click();
  await visitor.getByLabel("اسم الطالب").fill(JOINER);
  await visitor.getByLabel("موبايل الطالب").fill("123");
  await visitor.getByLabel("إيميل الطالب").fill("mona@e2e.test");
  await visitor.getByLabel("اسم ولي الأمر").fill("Parent of Mona");
  await visitor.getByLabel("واتساب ولي الأمر").fill("01155509877");
  await visitor.getByRole("button", { name: "إرسال الطلب" }).click();
  await expect(visitor.getByText("تم إرسال طلبك")).toHaveCount(0);

  await visitor.getByLabel("موبايل الطالب").fill("01055550301");
  await visitor.getByRole("button", { name: "إرسال الطلب" }).click();
  await expect(visitor.getByText(/تم إرسال طلبك/)).toBeVisible();
  await visitor.context().close();

  // The request waits in "طلبات التسجيل"; the teacher accepts it into the group.
  await teacher.getByRole("link", { name: "طلبات التسجيل" }).click();
  const row = teacher.getByRole("row", { name: new RegExp(JOINER) });
  await expect(row).toBeVisible();
  await row.getByLabel(`مجموعة ${JOINER}`).selectOption({ label: GROUP_NAME });
  await row.getByRole("button", { name: `قبول ${JOINER}` }).click();
  await expect(teacher.getByText(`تم قبول ${JOINER}`)).toBeVisible();
  await expect(teacher.getByRole("row", { name: new RegExp(JOINER) })).toHaveCount(0);

  // The student is now in the students list.
  await teacher.getByRole("link", { name: "الطلاب" }).click();
  await expect(teacher.getByRole("row", { name: new RegExp(JOINER) })).toBeVisible();
  await teacher.context().close();
});

// ---------- Assistant permissions ----------

test("the teacher takes away payments and codes from the assistant, who then cannot see or open them", async ({ browser }) => {
  const teacher = await loginAsTeacher(browser);
  await teacher.getByRole("link", { name: "المساعدون" }).click();
  const assistantRow = teacher.getByRole("row", { name: new RegExp(ASSISTANT_NAME) });
  await assistantRow.getByRole("button", { name: "الصلاحيات" }).click();
  const dialog = teacher.getByRole("dialog");
  await dialog.getByLabel("الدفع").uncheck();
  await dialog.getByLabel("أكواد الاشتراك").uncheck();
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(teacher.getByText("تم حفظ الصلاحيات")).toBeVisible();

  const assistant = await login(browser, ASSISTANT_PHONE, ASSISTANT_PASSWORD, ASSISTANT_EMAIL);
  await expect(assistant.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مساعد`)).toBeVisible();

  // No codes in the menu, and no payment column on the board.
  await expect(assistant.getByRole("link", { name: "أكواد الاشتراك" })).toHaveCount(0);
  await assistant.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await assistant.getByLabel("المجموعة").selectOption({ label: `${GROUP_NAME} (الأول الإعدادي)` });
  await expect(assistant.getByRole("row", { name: /Hana Present/ })).toBeVisible();
  await expect(assistant.getByRole("columnheader", { name: "دفع", exact: true })).toHaveCount(0);

  // Typing the address of a page the assistant may not use does not open it.
  await assistant.goto("/codes");
  await expect(assistant.getByRole("heading", { name: "أكواد الاشتراك" })).toHaveCount(0);
  await assistant.goto("/assistants");
  await expect(assistant).not.toHaveURL(/\/assistants$/);
  await assistant.goto("/activity");
  await expect(assistant).not.toHaveURL(/\/activity$/);
  await assistant.goto("/admin/dashboard");
  await expect(assistant).not.toHaveURL(/\/admin/);
  await assistant.context().close();

  // Give everything back for the next tests.
  await assistantRow.getByRole("button", { name: "الصلاحيات" }).click();
  await teacher.getByRole("dialog").getByLabel("الدفع").check();
  await teacher.getByRole("dialog").getByLabel("أكواد الاشتراك").check();
  await teacher.getByRole("dialog").getByRole("button", { name: "حفظ" }).click();
  await expect(teacher.getByText("تم حفظ الصلاحيات")).toBeVisible();
  await teacher.context().close();
});

// ---------- One device per student ----------

test("a student who logs in from a second device is locked, the staff is alerted, and the assistant opens it again", async ({ browser }) => {
  // Omar activated the account on another browser in 03, so this browser is a second device.
  const phone = await (await browser.newContext()).newPage();
  await phone.goto("/login");
  await phone.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(STUDENT_PHONE);
  await phone.getByLabel("كلمة المرور").fill(STUDENT_PASSWORD);
  await phone.getByRole("button", { name: "دخول", exact: true }).click();
  await expect(phone.getByRole("alert")).toContainText("اتقفل");

  // The assistant sees the alert on the bell.
  const assistant = await login(browser, ASSISTANT_PHONE, ASSISTANT_PASSWORD, ASSISTANT_EMAIL);
  await assistant.getByRole("button", { name: /التنبيهات \(\d+\)/ }).click();
  await expect(assistant.getByText(`${STUDENT_NAME} حاول يدخل من جهاز تاني`)).toBeVisible();
  await assistant.keyboard.press("Escape");

  // The assistant opens the account on a new device from the students page.
  await assistant.getByRole("link", { name: "الطلاب" }).click();
  const row = assistant.getByRole("row", { name: new RegExp(STUDENT_NAME) });
  await row.getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await assistant.getByRole("dialog").getByRole("button", { name: "فتح على جهاز جديد" }).click();
  await expect(assistant.getByRole("dialog")).toHaveCount(0);
  await assistant.context().close();

  // Now the student gets in from this device.
  await phone.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(phone, STUDENT_EMAIL);
  await expect(phone.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك طالب`)).toBeVisible();

  // A student still cannot open staff pages.
  await phone.goto("/board");
  await expect(phone).not.toHaveURL(/\/board$/);
  await phone.context().close();
});

// ---------- Codes sold by the teacher ----------

test("the owner gives codes to the teacher, and the teacher records who got one", async ({ browser }) => {
  const owner = await login(browser, ADMIN_LOGIN, ADMIN_PASSWORD, ADMIN_EMAIL);
  await expect(owner).toHaveURL(/\/admin\/dashboard$/);
  await owner.getByRole("link", { name: "أكواد الاشتراك" }).click();
  await owner.getByRole("button", { name: "توليد أكواد" }).click();
  const dialog = owner.getByRole("dialog");
  await dialog.getByLabel("الأكواد لمين؟").selectOption({ label: TEACHER_PLATFORM });
  await dialog.getByLabel("نوع الكود").selectOption({ label: "اشتراك 30 يوم" });
  await dialog.getByLabel("عدد الأكواد").fill("2");
  await dialog.getByRole("button", { name: "توليد أكواد" }).click();
  const result = owner.getByRole("dialog", { name: "تم توليد 2 كود" });
  await expect(result).toBeVisible();
  await result.getByRole("button", { name: "إغلاق" }).click();
  await owner.context().close();

  const teacher = await loginAsTeacher(browser);
  await teacher.getByRole("link", { name: "أكواد الاشتراك" }).click();
  await expect(teacher.getByLabel("أرقام الأكواد")).toContainText("2");
  await teacher.getByRole("button", { name: "تسليم" }).first().click();
  await teacher.getByRole("dialog").getByLabel("اتسلم لمين؟").fill("عمر - مجموعة السبت");
  await teacher.getByRole("dialog").getByRole("button", { name: "تسليم" }).click();
  await expect(teacher.getByText("تم تسجيل التسليم")).toBeVisible();
  await expect(teacher.getByRole("row", { name: /عمر - مجموعة السبت/ })).toBeVisible();
  await teacher.context().close();
});
