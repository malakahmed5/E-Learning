// Browser test for Module 11 (docs/16): the owner's money. Runs after 13.
import { expect, test, type Page } from "@playwright/test";
import { ADMIN_EMAIL, enterLoginCode } from "./email";

async function loginAsOwner(page: Page) {
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill("01000000009");
  await page.getByLabel("كلمة المرور").fill("Admin12345");
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await enterLoginCode(page, ADMIN_EMAIL);
}

test("the owner sees income per teacher, adds an expense and deletes it", async ({ page }) => {
  await loginAsOwner(page);

  await page.getByRole("link", { name: "الإدارة المالية" }).click();
  await expect(page.getByRole("heading", { name: "الإدارة المالية", level: 1 })).toBeVisible();
  await expect(page.getByRole("region", { name: "المدرسين" })).toContainText("Mr Ahmed Physics");

  const expenses = page.getByRole("region", { name: "المصاريف" });
  await expect(expenses.getByRole("button", { name: "إضافة مصروف" })).toBeDisabled();
  await expenses.getByLabel("المصروف").fill("سيرفر");
  await expenses.getByLabel("المبلغ (جنيه)").fill("120");
  await expenses.getByRole("button", { name: "إضافة مصروف" }).click();
  const row = expenses.getByRole("row", { name: /سيرفر/ });
  await expect(row).toBeVisible();

  await row.getByRole("button", { name: "حذف سيرفر" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "حذف" }).click();
  await expect(page.getByText("تم حذف المصروف")).toBeVisible();
  await expect(row).toHaveCount(0);
});

test("the owner opens a teacher's full page with packages, groups and students", async ({ page }) => {
  await loginAsOwner(page);
  await expect(page.getByRole("heading", { name: "النمو في آخر 12 شهر" })).toBeVisible();
  await page.getByRole("link", { name: "Mr Ahmed Physics" }).first().click();
  await expect(page.getByRole("heading", { name: "Mr Ahmed Physics", level: 1 })).toBeVisible();
  const packages = page.getByRole("region", { name: "الباقات" });
  await expect(packages).toContainText("الباقة المتوسطة");
  await expect(packages).toContainText("باقة 500 رسالة");
  const students = page.getByRole("region", { name: "الطلاب" });
  await students.getByRole("searchbox").fill("Laila");
  await expect(students.getByRole("row", { name: /Laila Homework/ })).toContainText("شغال لحد");
  await expect(students).not.toContainText("Omar WhatsApp");
});
