import type { Membership, Permission, Role } from "../../api/types";
import type { TranslationKey } from "../../i18n/ar";

interface NavItem {
  to: string;
  label: TranslationKey;
}

// The side menu inside a teacher's platform. It depends on the role:
// students see only the home page, and only the teacher sees the two "settings" areas.
// (This only hides links. The API refuses the calls anyway.)
// True when this member may do this: teachers always, assistants when the teacher allowed it.
export function can(membership: Pick<Membership, "role" | "permissions">, ...anyOf: Permission[]): boolean {
  if (membership.role === "Teacher") {
    return true;
  }
  return membership.role === "Assistant" && anyOf.some((permission) => membership.permissions?.includes(permission));
}

export function teacherNavItems(role: Role, permissions: Permission[] | null = null): NavItem[] {
  if (role === "Student") {
    return [];
  }
  const member = { role, permissions };

  const items: NavItem[] = [{ to: "/", label: "teacher.nav.home" }];
  if (role === "Teacher") items.push({ to: "/analytics", label: "teacher.nav.analytics" });
  if (can(member, "Attendance", "Payments", "ExtraColumns")) items.push({ to: "/board", label: "teacher.nav.board" });
  if (can(member, "Students")) {
    items.push({ to: "/students", label: "teacher.nav.students" });
    items.push({ to: "/join-requests", label: "teacher.nav.joinRequests" });
  }
  if (can(member, "Groups")) {
    items.push({ to: "/groups", label: "teacher.nav.groups" });
    items.push({ to: "/centers", label: "teacher.nav.centers" });
  }

  if (can(member, "Exams")) {
    items.push({ to: "/homework", label: "teacher.nav.homework" });
    items.push({ to: "/exams", label: "teacher.nav.exams" });
    items.push({ to: "/question-bank", label: "teacher.nav.questionBank" });
    items.push({ to: "/ai", label: "teacher.nav.ai" });
    items.push({ to: "/ai/chat", label: "teacher.nav.aiChat" });
  }
  if (can(member, "Codes")) items.push({ to: "/codes", label: "teacher.nav.codes" });
  items.push({ to: "/leaderboard", label: "teacher.nav.leaderboard" });
  items.push({ to: "/support", label: "support.title" });

  if (role === "Teacher") {
    items.push({ to: "/whatsapp", label: "teacher.nav.whatsapp" });
    items.push({ to: "/my-page", label: "teacher.nav.myPage" });
    items.push({ to: "/assistants", label: "teacher.nav.assistants" });
    items.push({ to: "/activity", label: "teacher.nav.activity" });
  }
  return items;
}

export const GRADE_LEVELS = [1, 2, 3, 4, 5, 6];

// Saturday first, the way a school week is written in Egypt.
export const DAY_NAMES = ["Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday"] as const;
