// Quick check of the mock server in a real browser: each ready-made account logs in and sees its pages.
// Run "npm run mock" first, then from another terminal (in "web"):
//   set E2E_BASE_URL=http://localhost:5173 && npx playwright test e2e/mock-smoke.spec.ts
// Not part of scripts/run-e2e.ps1 (that one uses the real API).

import { expect, test } from "@playwright/test";
for (const [user, pass, check] of [["admin", "Admin12345", "لوحة التحكم"], ["teacher", "Teacher123", "اللوحة الشهرية"], ["assistant", "Assistant123", "اللوحة الشهرية"], ["student", "Student123", "اشتراكك في المنصة"]] as const) {
  test(`mock ${user}`, async ({ page }) => {
    await page.goto("/login");
    await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill(user);
    await page.getByLabel("كلمة المرور").fill(pass);
    await page.getByRole("button", { name: "دخول", exact: true }).click();
    await page.getByLabel("رمز التحقق").fill("123456");
    await page.getByRole("button", { name: "تأكيد" }).click();
    await expect(page.getByText(check).first()).toBeVisible();
    if (user !== "student" && user !== "admin") {
      await page.getByRole("link", { name: "اللوحة الشهرية" }).click();
      await expect(page.getByRole("row", { name: /Omar Khaled/ })).toBeVisible();
    }
  });
}
test("mock blocked", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("رقم الموبايل أو الإيميل أو اسم المستخدم").fill("blocked");
  await page.getByLabel("كلمة المرور").fill("Student123");
  await page.getByRole("button", { name: "دخول", exact: true }).click();
  await expect(page.getByRole("alert")).toContainText("اتقفل");
});
