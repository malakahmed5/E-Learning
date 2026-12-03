import type { TranslationKey } from "../../i18n/ar";

// The side menu of the platform admin area.
export const adminNavItems: { to: string; label: TranslationKey }[] = [
  { to: "/admin/dashboard", label: "admin.nav.dashboard" },
  { to: "/admin/finance", label: "admin.nav.finance" },
  { to: "/admin/teachers", label: "admin.nav.teachers" },
  { to: "/admin/codes", label: "admin.nav.codes" },
  { to: "/admin/terms", label: "admin.nav.terms" },
  { to: "/admin/ai", label: "admin.nav.ai" },
  { to: "/admin/whatsapp", label: "admin.nav.whatsapp" },
  { to: "/admin/support", label: "support.title" },
];
