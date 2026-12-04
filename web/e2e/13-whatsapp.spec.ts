// Browser tests for Module 8 (docs/15): WhatsApp messages to parents, with the fake sender (nothing leaves the machine).
// Runs after 12: the teacher's group "مجموعة الواجب" and Laila.

import { expect, test, type Browser, type Page } from "@playwright/test";
import { ADMIN_EMAIL, TEACHER_EMAIL, enterLoginCode } from "./email";

const TEACHER_PLATFORM = "Mr Ahmed Physics";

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

test("the owner makes a WhatsApp package and turns it on for the teacher", async ({ browser }) => {
  const page = await login(browser, "01000000009", "Admin12345", ADMIN_EMAIL);
  await page.getByRole("link", { name: "باقات الواتساب" }).click();
  await page.getByRole("button", { name: "باقة جديدة" }).click();
  const dialog = page.getByRole("dialog", { name: "باقة جديدة" });
  await dialog.getByLabel("اسم الباقة").fill("باقة 500 رسالة");
  await dialog.getByLabel("السعر في الشهر (جنيه)").fill("100");
  await dialog.getByLabel("رسايل في الشهر").fill("500");
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByText("تم حفظ الباقة")).toBeVisible();

  await page.getByRole("button", { name: `تفعيل باقة لـ ${TEACHER_PLATFORM}` }).click();
  await page.getByRole("dialog").getByRole("button", { name: "تفعيل باقة" }).click();
  await expect(page.getByRole("row", { name: new RegExp(TEACHER_PLATFORM) })).toContainText("اتبعت 0 من 500 رسالة");
  await page.context().close();
});

test("the teacher connects a number, closes a lesson, and sees the absence messages in the log", async ({ browser }) => {
  const page = await login(browser, "01055550001", "Teacher123", TEACHER_EMAIL);
  await page.getByRole("button", { name: new RegExp(TEACHER_PLATFORM) }).click();
  await page.getByRole("link", { name: "واتساب أولياء الأمور" }).click();
  await expect(page.getByRole("heading", { name: "باقة 500 رسالة" })).toBeVisible();

  const settings = page.getByRole("region", { name: "الإعدادات" });
  await settings.getByLabel("رقم الواتساب بتاعك").fill("0123");
  await expect(settings.getByText("اكتب رقم موبايل مصري صحيح", { exact: false })).toBeVisible();
  await settings.getByLabel("رقم الواتساب بتاعك").fill("01012345678");
  await settings.getByLabel("شهرك بيخلص يوم").selectOption({ label: "يوم 25" });
  await settings.getByRole("button", { name: "حفظ" }).click();
  await expect(settings.getByRole("status")).toHaveText("تم الحفظ");

  // A new student in the daily group, with the parent's consent, and no mark today.
  await page.getByRole("link", { name: "الطلاب" }).click();
  await page.getByRole("button", { name: "طالب جديد" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByLabel("اسم الطالب").fill("Omar WhatsApp");
  await dialog.getByLabel("موبايل الطالب").fill("01055550911");
  await dialog.getByLabel("إيميل الطالب").fill("omar.whatsapp@e2e.test");
  await dialog.getByLabel("المجموعة").selectOption({ label: "مجموعة كل يوم (الأول الإعدادي)" });
  await dialog.getByLabel("اسم ولي الأمر").fill("Parent WhatsApp");
  await dialog.getByLabel("واتساب ولي الأمر").fill("01155504321");
  await dialog.getByLabel("ولي الأمر موافق على استقبال رسائل واتساب").check();
  await dialog.getByRole("button", { name: "حفظ" }).click();
  await expect(page.getByRole("row", { name: /Omar WhatsApp/ })).toBeVisible();

  // Closing today's lesson marks him absent, and his parent gets a message.
  await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
  await page.getByLabel("المجموعة").selectOption({ label: "مجموعة كل يوم (الأول الإعدادي)" });
  await page.getByRole("button", { name: /^إغلاق حصة / }).last().click();
  await page.getByRole("dialog").getByRole("button", { name: "إغلاق الحصة" }).click();
  await expect(page.getByText(/تم تسجيل \d+ غائب/)).toBeVisible();

  await page.getByRole("link", { name: "واتساب أولياء الأمور" }).click();
  const log = page.getByRole("region", { name: "سجل الرسايل" });
  const omar = log.locator(".wa-message", { hasText: "Omar WhatsApp" });
  await expect(omar).toContainText("غياب");
  await expect(omar).toContainText("اتبعتت");
  await expect(omar).toContainText("01155504321");
  await log.getByLabel("النوع").selectOption({ label: "درجة امتحان" });
  await expect(log).toBeVisible();
  await page.context().close();
});
