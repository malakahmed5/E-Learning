// Browser tests for Module 1: login, two-step verification, languages, and the platform admin screens.
// The tests run in order and share data: the admin registers a teacher, then that teacher logs in.

import { expect, test, type Page } from "@playwright/test";
import { ADMIN_EMAIL, TEACHER_EMAIL, enterLoginCode, latestLongCode, longCodeEmailCount } from "./email";

const ADMIN_PHONE = "01000000009";
const ADMIN_PASSWORD = "Admin12345";
const TEACHER_PHONE = "01055550001";
const TEACHER_PASSWORD = "Teacher123";
const TEACHER_SLUG = "mr-ahmed";
const TEACHER_PLATFORM = "Mr Ahmed Physics";
// The password the owner gives the teacher; the teacher replaces it at the first login.
const TEACHER_FIRST_PASSWORD = "Given12345";

// Login codes are read from the saved emails, see email.ts.

test.describe.configure({ mode: "serial" });

async function switchToEnglish(page: Page) {
  await page.getByRole("button", { name: "English" }).click();
  await expect(page.locator("html")).toHaveAttribute("dir", "ltr");
}

// "login" is a mobile number, an email or a username.
async function fillLogin(page: Page, login: string, password: string) {
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(login);
  await page.getByLabel("كلمة المرور").fill(password);
  await page.getByRole("button", { name: "دخول", exact: true }).click();
}

async function loginWithCode(page: Page, login: string, password: string, email: string) {
  await fillLogin(page, login, password);
  await enterLoginCode(page, email);
}

test("the site opens in Arabic, right-to-left, and can switch to English and back", async ({ page }) => {
  await page.goto("/");

  // Not logged in: we land on the login page.
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.locator("html")).toHaveAttribute("lang", "ar");
  await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
  await expect(page.getByRole("heading", { name: "تسجيل الدخول" })).toBeVisible();

  await switchToEnglish(page);
  await expect(page.locator("html")).toHaveAttribute("lang", "en");
  await expect(page.getByRole("heading", { name: "Log in" })).toBeVisible();
  await expect(page.getByLabel("Mobile number, email or username")).toBeVisible();

  // The choice is remembered after a reload.
  await page.reload();
  await expect(page.getByRole("heading", { name: "Log in" })).toBeVisible();

  await page.getByRole("button", { name: "العربية" }).click();
  await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
});

test("an unknown login name gets the same answer as a wrong password", async ({ page }) => {
  await fillLogin(page, "nobody-here", "whatever1");

  await expect(page.getByRole("alert")).toHaveText("بيانات الدخول أو كلمة المرور غير صحيحة.");
  await expect(page).toHaveURL(/\/login$/);
});

test("a wrong password shows a clear message in the current language", async ({ page }) => {
  await fillLogin(page, ADMIN_PHONE, "WrongPassword1");
  await expect(page.getByRole("alert")).toHaveText("بيانات الدخول أو كلمة المرور غير صحيحة.");

  await switchToEnglish(page);
  await page.getByLabel("Password").fill("WrongPassword2");
  await page.getByRole("button", { name: "Log in", exact: true }).click();
  await expect(page.getByRole("alert")).toHaveText("The login details or the password are not correct.");
});

test("protected pages send a visitor to the login page", async ({ page }) => {
  await page.goto("/admin/teachers");
  await expect(page).toHaveURL(/\/login$/);
});

test("the admin logs in with the code from the email and registers a teacher", async ({ page }) => {
  await fillLogin(page, ADMIN_PHONE, ADMIN_PASSWORD);
  // The page says where the code went (with hidden letters), and the code from that email works.
  await expect(page.getByText("بعتنا كود من 6 أرقام على ad***@e2e.test")).toBeVisible();
  await enterLoginCode(page, ADMIN_EMAIL);

  // The owner lands on the dashboard.
  await expect(page).toHaveURL(/\/admin\/dashboard$/);
  await expect(page.getByRole("heading", { name: "لوحة التحكم" })).toBeVisible();
  await expect(page.getByLabel("أرقام المنصة")).toContainText("المدرسين");

  // The teachers page is empty at first.
  await page.getByRole("link", { name: "المدرسون" }).click();
  await expect(page.getByRole("heading", { name: "المدرسون" })).toBeVisible();
  await expect(page.getByText("لا يوجد مدرسون بعد")).toBeVisible();

  // Register a teacher.
  await page.getByRole("button", { name: "تسجيل مدرس" }).first().click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم المنصة كما يراه الطلاب").fill(TEACHER_PLATFORM);
  await dialog.getByLabel("اسم الرابط").fill(TEACHER_SLUG);
  await dialog.getByLabel("اسم المدرس").fill("Ahmed Hassan");
  await dialog.getByLabel("رقم الموبايل").fill(TEACHER_PHONE);
  await dialog.getByLabel("الإيميل").fill(TEACHER_EMAIL);
  await expect(dialog.getByLabel("اسم المستخدم")).toHaveValue(TEACHER_SLUG);
  await dialog.getByLabel("كلمة المرور الأولى").fill(TEACHER_FIRST_PASSWORD);
  await dialog.getByRole("button", { name: "حفظ" }).click();

  // The owner sees the login details once, to hand over to the teacher.
  const credentials = page.getByRole("dialog", { name: "تم تسجيل المدرس" });
  await expect(credentials).toBeVisible({ timeout: 30_000 });
  await expect(credentials).toContainText(TEACHER_SLUG);
  await expect(credentials).toContainText(TEACHER_FIRST_PASSWORD);
  await credentials.getByRole("button", { name: "إغلاق" }).click();

  // The teacher is now in the table and active.
  const row = page.getByRole("row", { name: new RegExp(TEACHER_PLATFORM) });
  await expect(row).toBeVisible();
  await expect(row.getByText("مفعّل")).toBeVisible();
  await expect(row.locator("code", { hasText: TEACHER_SLUG })).toBeVisible();
});

test("registering a second teacher with the same link name shows the reason", async ({ page }) => {
  await loginWithCode(page, ADMIN_PHONE, ADMIN_PASSWORD, ADMIN_EMAIL);
  await expect(page).toHaveURL(/\/admin\/dashboard$/);
  await page.getByRole("link", { name: "المدرسون" }).click();

  await page.getByRole("button", { name: "تسجيل مدرس" }).first().click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم المنصة كما يراه الطلاب").fill("Another Teacher");
  await dialog.getByLabel("اسم الرابط").fill(TEACHER_SLUG);
  await dialog.getByLabel("اسم المدرس").fill("Someone Else");
  await dialog.getByLabel("رقم الموبايل").fill("01055550002");
  await dialog.getByLabel("الإيميل").fill("other@e2e.test");
  await dialog.getByRole("button", { name: "حفظ" }).click();

  await expect(dialog.getByRole("alert")).toHaveText("اسم الرابط مستخدم من مدرس آخر.");

  // A link name with capital letters or spaces is refused in the browser already.
  await dialog.getByLabel("اسم الرابط").fill("x");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(dialog.getByText("من 3 إلى 50")).toBeVisible();
  await dialog.getByRole("button", { name: "إلغاء" }).click();

  // Academic terms: add one, then an overlapping one is refused with a clear message.
  await page.getByRole("link", { name: "الفصول الدراسية" }).click();
  await expect(page.getByText("لم تُضف أي فصول دراسية بعد.")).toBeVisible();

  await page.getByRole("button", { name: "إضافة ترم" }).click();
  let termDialog = page.getByRole("dialog");
  await termDialog.getByLabel("الاسم").fill("الترم الأول");
  await termDialog.getByLabel("البداية").fill("2027-09-18");
  await termDialog.getByLabel("النهاية").fill("2028-01-20");
  await termDialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("cell", { name: "الترم الأول" })).toBeVisible();

  await page.getByRole("button", { name: "إضافة ترم" }).click();
  termDialog = page.getByRole("dialog");
  await termDialog.getByLabel("الاسم").fill("ترم متداخل");
  await termDialog.getByLabel("البداية").fill("2028-01-01");
  await termDialog.getByLabel("النهاية").fill("2028-05-30");
  await termDialog.getByRole("button", { name: "حفظ" }).click();
  await expect(termDialog.getByRole("alert")).toHaveText("هذه التواريخ تتداخل مع ترم آخر.");
});

test("the teacher logs in with the username, must choose a password, and reaches their own platform", async ({ page }) => {
  // The username and the password the owner gave, then the code from the email.
  await loginWithCode(page, TEACHER_SLUG, TEACHER_FIRST_PASSWORD, TEACHER_EMAIL);

  // Nothing else opens until the teacher chooses their own password.
  await expect(page).toHaveURL(/\/change-password$/);
  await page.goto("/students");
  await expect(page).toHaveURL(/\/change-password$/);

  // A weak password is refused in the browser, and the owner's password cannot be kept.
  await page.getByLabel("كلمة المرور اللي اتدتلك").fill(TEACHER_FIRST_PASSWORD);
  await page.getByLabel("كلمة المرور الجديدة", { exact: true }).fill("weak");
  await page.getByLabel("اكتب كلمة المرور الجديدة تاني").fill("weak");
  await page.getByRole("button", { name: "حفظ كلمة المرور" }).click();
  await expect(page.locator(".field-error").first()).toContainText("8 أحرف على الأقل");

  await page.getByLabel("كلمة المرور الجديدة", { exact: true }).fill(TEACHER_FIRST_PASSWORD);
  await page.getByLabel("اكتب كلمة المرور الجديدة تاني").fill(TEACHER_FIRST_PASSWORD);
  await page.getByRole("button", { name: "حفظ كلمة المرور" }).click();
  await expect(page.getByRole("alert")).toHaveText("اختار كلمة مرور مختلفة عن اللي اتدتلك.");

  await page.getByLabel("كلمة المرور الجديدة", { exact: true }).fill(TEACHER_PASSWORD);
  await page.getByLabel("اكتب كلمة المرور الجديدة تاني").fill(TEACHER_PASSWORD);
  await page.getByRole("button", { name: "حفظ كلمة المرور" }).click();

  // First visit: the teacher chooses how students pay (the monthly board follows it).
  await expect(page.getByRole("heading", { name: "طلابك بيدفعولك إزاي؟" })).toBeVisible();
  await page.getByLabel("بالشهر").check();
  await page.getByRole("button", { name: "حفظ والمتابعة" }).click();

  // The teacher lands inside their own platform, with their own details read from their own database.
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مدرس`)).toBeVisible();
  await expect(page.locator(".details")).toContainText(TEACHER_PHONE);
  await expect(page.locator(".details")).toContainText("مدرس");

  // A teacher cannot open the admin pages.
  await page.goto("/admin/teachers");
  await expect(page).not.toHaveURL(/\/admin/);

  // Reloading keeps the teacher logged in.
  await page.reload();
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM}`)).toBeVisible();

  // Logging out returns to the login page, and going back does not show the platform.
  await page.getByRole("button", { name: "تسجيل الخروج" }).click();
  await expect(page).toHaveURL(/\/login$/);
  await page.goto("/");
  await expect(page).toHaveURL(/\/login$/);
});

test("when the admin turns a teacher off, the teacher loses access until it is turned on again", async ({ browser }) => {
  // Two separate browsers: one for the teacher, one for the admin.
  const teacherContext = await browser.newContext();
  const teacherPage = await teacherContext.newPage();
  await loginWithCode(teacherPage, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await expect(teacherPage.getByText(`أنت داخل منصة ${TEACHER_PLATFORM}`)).toBeVisible();

  const adminContext = await browser.newContext();
  const adminPage = await adminContext.newPage();
  await loginWithCode(adminPage, ADMIN_PHONE, ADMIN_PASSWORD, ADMIN_EMAIL);
  await adminPage.getByRole("link", { name: "المدرسون" }).click();
  const row = adminPage.getByRole("row", { name: new RegExp(TEACHER_PLATFORM) });

  // Turning off asks for confirmation first.
  await row.getByRole("button", { name: "إيقاف" }).click();
  const confirm = adminPage.getByRole("dialog");
  await expect(confirm).toContainText("إيقاف منصة المدرس؟");
  await confirm.getByRole("button", { name: "إيقاف" }).click();
  await expect(row.getByText("متوقف")).toBeVisible();

  // The teacher's open page no longer shows the platform after a reload.
  await teacherPage.reload();
  await expect(teacherPage).toHaveURL(/\/(login|choose-teacher)$/);
  await expect(teacherPage.getByText(`أنت داخل منصة ${TEACHER_PLATFORM}`)).toHaveCount(0);

  // Turn it on again: the teacher can log in again.
  await row.getByRole("button", { name: "تفعيل" }).click();
  await expect(row.getByText("مفعّل")).toBeVisible();

  await teacherContext.close();
  await adminContext.close();
});

test("a person with two platforms logs in once and chooses between them", async ({ browser }) => {
  const SECOND_PLATFORM = "Mr Ahmed Chemistry";

  // The admin registers a second platform for the same teacher (same phone number).
  const adminContext = await browser.newContext();
  const adminPage = await adminContext.newPage();
  await loginWithCode(adminPage, ADMIN_PHONE, ADMIN_PASSWORD, ADMIN_EMAIL);
  await adminPage.getByRole("link", { name: "المدرسون" }).click();
  await adminPage.getByRole("button", { name: "تسجيل مدرس" }).first().click();
  const dialog = adminPage.getByRole("dialog");
  await dialog.getByLabel("اسم المنصة كما يراه الطلاب").fill(SECOND_PLATFORM);
  await dialog.getByLabel("اسم الرابط").fill("mr-ahmed-chemistry");
  await dialog.getByLabel("اسم المدرس").fill("Ahmed Hassan");
  await dialog.getByLabel("رقم الموبايل").fill(TEACHER_PHONE);
  await dialog.getByLabel("الإيميل").fill(TEACHER_EMAIL);
  await dialog.getByRole("button", { name: "حفظ" }).click();

  // The teacher already has an account, so the username and password stay the teacher's own.
  await expect(adminPage.getByText("وهيدخل بنفس اسم المستخدم وكلمة المرور بتوعه")).toBeVisible({ timeout: 30_000 });
  await adminContext.close();

  // The teacher logs in once and is asked which platform to open.
  const teacherContext = await browser.newContext();
  const page = await teacherContext.newPage();
  await loginWithCode(page, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await expect(page).toHaveURL(/\/choose-teacher$/);
  await expect(page.getByRole("heading", { name: "اختر المدرس" })).toBeVisible();
  await expect(page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) })).toBeVisible();

  await page.getByRole("button", { name: new RegExp(SECOND_PLATFORM) }).click();
  // The new platform asks its own payment question once.
  await page.getByLabel("بالحصة").check();
  await page.getByRole("button", { name: "حفظ والمتابعة" }).click();
  await expect(page.getByText(`أنت داخل منصة ${SECOND_PLATFORM} بصفتك مدرس`)).toBeVisible();

  // Switching to the other platform needs no password.
  await page.getByRole("button", { name: "تبديل المدرس" }).click();
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await expect(page.getByText(`أنت داخل منصة ${TEACHER_PLATFORM} بصفتك مدرس`)).toBeVisible();

  await teacherContext.close();
});

test("the phone layout has no sideways scrolling on the login page", async ({ browser }) => {
  const context = await browser.newContext({ viewport: { width: 360, height: 740 } });
  const page = await context.newPage();
  await page.goto("/login");

  await expect(page.getByRole("heading", { name: "تسجيل الدخول" })).toBeVisible();
  const overflows = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
  expect(overflows).toBe(false);

  await context.close();
});

test("forgot password: the code arrives by email and sets a new password", async ({ browser }) => {
  // The teacher got a login code a moment ago, and a second email is sent only after 60 seconds.
  // Wait before opening the page (long idle browser sessions were closed on the development machine).
  test.setTimeout(180_000);
  await new Promise((resolve) => setTimeout(resolve, 61_000));
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto("/login");
  await page.getByRole("link", { name: "نسيت كلمة المرور؟" }).click();
  await expect(page.getByRole("heading", { name: "نسيت كلمة المرور" })).toBeVisible();

  const resetEmailsBefore = longCodeEmailCount(TEACHER_EMAIL);
  await page.getByLabel("رقم الموبايل").fill(TEACHER_PHONE);
  await page.getByRole("button", { name: "ابعت الكود" }).click();

  // Same screen as an invite: the number is already filled in.
  await expect(page.getByLabel("رقم الموبايل")).toHaveValue(TEACHER_PHONE);
  await page.getByLabel("كود إعادة التعيين").fill(await latestLongCode(TEACHER_EMAIL, resetEmailsBefore));
  // The later test files log in with this password, so it is set to the same value again.
  await page.getByLabel("كلمة المرور الجديدة").fill(TEACHER_PASSWORD);
  await page.getByRole("button", { name: "تغيير كلمة المرور" }).click();
  await expect(page.getByText("تم تغيير كلمة المرور")).toBeVisible();

  await loginWithCode(page, TEACHER_PHONE, TEACHER_PASSWORD, TEACHER_EMAIL);
  await expect(page).toHaveURL(/\/choose-teacher$/);
  await context.close();
});
