// Reads the emails the API saved during the browser tests.
// scripts/run-e2e.ps1 starts the API with the "File" email sender, which writes every email as a JSON file
// into the outbox folder (E2E_OUTBOX). The tests read the login codes and invite codes from there,
// exactly like a person would read them from their inbox.

import { expect, type Page } from "@playwright/test";
import { existsSync, readdirSync, readFileSync } from "fs";
import { join } from "path";

export const ADMIN_EMAIL = "admin@e2e.test";
export const TEACHER_EMAIL = "ahmed@e2e.test";
export const ASSISTANT_EMAIL = "sara@e2e.test";
// Students get one each: every login, also a student's, sends a code by email.
export const STUDENT_EMAIL = "omar@e2e.test";

const OUTBOX = process.env.E2E_OUTBOX ?? join(process.cwd(), "e2e", ".email-outbox");

interface SavedEmail {
  To: string;
  Subject: string;
  Text: string;
}

// Every email to this address, oldest first (the file names start with the time).
export function emailsTo(address: string): SavedEmail[] {
  if (!existsSync(OUTBOX)) {
    return [];
  }
  return readdirSync(OUTBOX)
    .filter((name) => name.endsWith(".json"))
    .sort()
    .map((name) => JSON.parse(readFileSync(join(OUTBOX, name), "utf8")) as SavedEmail)
    .filter((email) => email.To.toLowerCase() === address.toLowerCase());
}

// "after" = how many wanted emails were there before the action; then only a newer email counts.
async function newestMatching(address: string, isWanted: (email: SavedEmail) => boolean, pattern: RegExp, after = 0): Promise<string> {
  let found = "";
  await expect
    .poll(() => {
      const wanted = emailsTo(address).filter(isWanted);
      const email = wanted.length > after ? wanted.pop() : undefined;
      found = email?.Text.match(pattern)?.[0] ?? "";
      return found;
    }, { message: `no email with a code reached ${address}`, timeout: 15_000 })
    .not.toBe("");
  return found;
}

// The 6-digit code of the newest login email.
export function latestLoginCode(address: string): Promise<string> {
  return newestMatching(address, (email) => email.Subject.startsWith("كود الدخول"), /\b\d{6}\b/);
}

// The XXXX-XXXX-XXXX code of the newest invite, password reset or subscription email.
const isLongCodeEmail = (email: SavedEmail) => !email.Subject.startsWith("كود الدخول");

export function latestLongCode(address: string, after = 0): Promise<string> {
  return newestMatching(address, isLongCodeEmail, /[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}/, after);
}

// How many invite, reset or subscription emails reached this address so far.
// Pass it to latestLongCode to wait for the next one instead of reading an older one.
export function longCodeEmailCount(address: string): number {
  return emailsTo(address).filter(isLongCodeEmail).length;
}

// On the "رمز التحقق" screen: types the code from the newest login email and confirms.
export async function enterLoginCode(page: Page, address: string): Promise<void> {
  await expect(page.getByRole("heading", { name: "رمز التحقق" })).toBeVisible();
  await page.getByLabel("رمز التحقق").fill(await latestLoginCode(address));
  await page.getByRole("button", { name: "تأكيد" }).click();
}
