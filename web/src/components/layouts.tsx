// The two page frames of the website:
//   AuthLayout - the login screens (before the user is inside).
//   AppLayout  - the screens after login (top bar, menu, content).
//
// The menu is a single <nav>: a side bar on wide screens and a bar fixed to the
// bottom of the screen on phones (it scrolls sideways when there are many links).
// All icons are decorative (aria-hidden), so the links keep their plain text names.

import { useEffect, useRef, type ReactNode } from "react";
import { NavLink, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";
import { useI18n } from "../i18n";
import type { TranslationKey } from "../i18n/ar";
import { can } from "../pages/teacher/teacherNav";
import { AlertsBell } from "./AlertsBell";
import { useSupportUnread } from "./supportUnread";
import { LanguageSwitch } from "./ui";

// ---------- Icons (decorative, 24x24 line icons) ----------

function Icon({ children, size = 20 }: { children: ReactNode; size?: number }) {
  return (
    <svg
      className="icon"
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {children}
    </svg>
  );
}

const NAV_ICONS: Record<string, ReactNode> = {
  home: (
    <>
      <path d="M3 10.5 12 3l9 7.5" />
      <path d="M5 9.5V20h5v-6h4v6h5V9.5" />
    </>
  ),
  board: (
    <>
      <rect x="3" y="4" width="18" height="17" rx="3" />
      <path d="M3 9h18M8 2.5v3M16 2.5v3M8 13h2M14 13h2M8 17h2M14 17h2" />
    </>
  ),
  students: (
    <>
      <circle cx="9" cy="8" r="3.5" />
      <path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5" />
      <path d="M16 4.8a3.3 3.3 0 0 1 0 6.4M18.5 14.8c1.7.8 2.7 2.5 3 5.2" />
    </>
  ),
  groups: (
    <>
      <path d="m12 3 9 4.5-9 4.5-9-4.5L12 3Z" />
      <path d="m3 12 9 4.5 9-4.5M3 16.5 12 21l9-4.5" />
    </>
  ),
  centers: (
    <>
      <path d="M4 21V6l8-3 8 3v15" />
      <path d="M2.5 21h19M9 21v-4h6v4M8.5 9h1M14.5 9h1M8.5 13h1M14.5 13h1" />
    </>
  ),
  assistants: (
    <>
      <circle cx="10" cy="8" r="3.5" />
      <path d="M3.5 20c.6-3.6 3.2-5.5 6.5-5.5 1.3 0 2.5.3 3.5.8" />
      <path d="m15.5 18 2 2 4-4.5" />
    </>
  ),
  activity: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7v5l3 2" />
    </>
  ),
  codes: (
    <>
      <path d="M3 8.5V6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2.5a3.5 3.5 0 0 0 0 7V18a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2.5a3.5 3.5 0 0 0 0-7Z" />
      <path d="M14 4v16" strokeDasharray="2 2.5" />
    </>
  ),
  terms: (
    <>
      <path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v15H6.5A2.5 2.5 0 0 0 4 20.5v-15Z" />
      <path d="M4 20.5A2.5 2.5 0 0 0 6.5 23H20M8.5 8h7M8.5 12h5" />
    </>
  ),
  joinRequests: (
    <>
      <circle cx="9" cy="8" r="3.5" />
      <path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5 1.6 0 3 .4 4.2 1.2" />
      <path d="M18 13v7M14.5 16.5h7" />
    </>
  ),
  myPage: (
    <>
      <rect x="3" y="4" width="18" height="16" rx="3" />
      <circle cx="9" cy="10" r="2" />
      <path d="M6 16c.5-1.6 1.6-2.5 3-2.5s2.5.9 3 2.5M14.5 9h3.5M14.5 13h3.5" />
    </>
  ),
  dashboard: (
    <>
      <rect x="3" y="3" width="7.5" height="9" rx="2" />
      <rect x="13.5" y="3" width="7.5" height="5" rx="2" />
      <rect x="13.5" y="11" width="7.5" height="10" rx="2" />
      <rect x="3" y="15" width="7.5" height="6" rx="2" />
    </>
  ),
  questionBank: (
    <>
      <path d="M5 4h11l3 3v13H5z" />
      <path d="M9.5 10a2.5 2.5 0 1 1 3.5 2.3c-.6.3-1 .8-1 1.5v.4M12 17.5h.01" />
    </>
  ),
  homework: (
    <>
      <path d="M6 3h9l4 4v14H6z" />
      <path d="M9 12l2 2 4-4M9 17h6" />
    </>
  ),
  exams: (
    <>
      <circle cx="12" cy="13" r="8" />
      <path d="M12 9v4l2.5 2M9.5 2.5h5M12 2.5V5" />
    </>
  ),
  ai: (
    <>
      <path d="M12 3l1.8 4.7L18.5 9.5l-4.7 1.8L12 16l-1.8-4.7L5.5 9.5l4.7-1.8z" />
      <path d="M18.5 15l.8 2 2 .8-2 .8-.8 2-.8-2-2-.8 2-.8z" />
    </>
  ),
  chat: (
    <>
      <path d="M4 5h16v11H9l-5 4z" />
      <path d="M8 9.5h8M8 12.5h5" />
    </>
  ),
  analytics: (
    <>
      <path d="M4 20V10M10 20V4M16 20v-7M22 20H2" />
    </>
  ),
  trophy: (
    <>
      <path d="M8 4h8v5a4 4 0 0 1-8 0z" />
      <path d="M8 6H5a3 3 0 0 0 3 4M16 6h3a3 3 0 0 1-3 4M12 13v4M8.5 20h7" />
    </>
  ),
  whatsapp: (
    <>
      <path d="M4 20l1.4-4.2A8 8 0 1 1 8.6 19z" />
      <path d="M9.5 9.5c.3 1.8 2.2 3.8 4 4.2l1-1.2 1.8.8c-.2 1.2-1.3 1.9-2.5 1.6-2.7-.6-5.1-3-5.6-5.7-.2-1.2.4-2.3 1.6-2.5l.8 1.8z" />
    </>
  ),
  dot: <circle cx="12" cy="12" r="3" />,
};

function navIconKey(to: string): string {
  const keys: Record<string, string> = {
    "/": "home",
    "/board": "board",
    "/students": "students",
    "/groups": "groups",
    "/centers": "centers",
    "/assistants": "assistants",
    "/activity": "activity",
    "/admin/teachers": "students",
    "/admin/codes": "codes",
    "/admin/terms": "terms",
    "/admin/dashboard": "dashboard",
    "/join-requests": "joinRequests",
    "/codes": "codes",
    "/my-page": "myPage",
    "/question-bank": "questionBank",
    "/homework": "homework",
    "/exams": "exams",
    "/ai": "ai",
    "/whatsapp": "whatsapp",
    "/admin/whatsapp": "whatsapp",
    "/analytics": "analytics",
    "/leaderboard": "trophy",
    "/ai/chat": "chat",
    "/support": "chat",
    "/admin/support": "chat",
    "/admin/finance": "analytics",
    "/admin/ai": "ai",
  };
  return keys[to] ?? "dot";
}

// The platform's mark: an open book with a spark.
export function BrandMark({ small = false }: { small?: boolean }) {
  return (
    <span className={small ? "brand-mark brand-mark-small" : "brand-mark"} aria-hidden="true">
      <svg viewBox="0 0 32 32" width="60%" height="60%" fill="none" focusable="false">
        <path
          d="M4 9.5c4-1.8 8-1.6 12 1v15c-4-2.6-8-2.8-12-1v-15Z"
          fill="currentColor"
          opacity="0.75"
        />
        <path d="M28 9.5c-4-1.8-8-1.6-12 1v15c4-2.6 8-2.8 12-1v-15Z" fill="currentColor" />
        <path d="M23.5 2.5 24.6 5l2.4 1.1-2.4 1.1-1.1 2.4-1.1-2.4L20 6.1 22.4 5l1.1-2.5Z" fill="var(--color-accent)" />
      </svg>
    </span>
  );
}

// ---------- Login screens ----------

export function AuthLayout({ title, subtitle, children }: { title: string; subtitle?: string; children: ReactNode }) {
  const { t } = useI18n();
  return (
    <div className="auth-page">
      <aside className="auth-brand">
        <div className="auth-brand-inner">
          <BrandMark />
          <h1>{t("app.name")}</h1>
          <p>{t("app.tagline")}</p>
        </div>

        {/* A small picture of the monthly board, only for decoration. */}
        <svg className="auth-illustration" viewBox="0 0 320 200" aria-hidden="true" focusable="false">
          <rect x="1" y="1" width="318" height="198" rx="22" className="ill-card" />
          <rect x="22" y="22" width="110" height="12" rx="6" className="ill-line" />
          <rect x="22" y="42" width="70" height="8" rx="4" className="ill-line ill-faint" />
          {[0, 1, 2, 3].map((row) => (
            <g key={row}>
              <rect x="22" y={74 + row * 30} width="62" height="10" rx="5" className="ill-line ill-faint" />
              {[0, 1, 2, 3, 4, 5].map((col) => {
                const kind = (row * 7 + col * 3) % 9 === 0 ? "ill-absent" : (row + col * 2) % 7 === 0 ? "ill-late" : "ill-present";
                return <rect key={col} x={104 + col * 34} y={68 + row * 30} width="24" height="22" rx="7" className={kind} />;
              })}
            </g>
          ))}
        </svg>
      </aside>

      <main className="auth-main">
        <div className="auth-top">
          <LanguageSwitch />
        </div>
        <div className="auth-card">
          <h2>{title}</h2>
          {subtitle && <p className="muted">{subtitle}</p>}
          {children}
        </div>
      </main>
    </div>
  );
}

// ---------- Screens after login ----------

interface NavItem {
  to: string;
  label: TranslationKey;
}

function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  return parts
    .slice(0, 2)
    .map((part) => part[0])
    .join("")
    .toUpperCase();
}

export function AppLayout({ navItems, children }: { navItems: NavItem[]; children: ReactNode }) {
  const { session, logout } = useAuth();
  const { t } = useI18n();
  const navigate = useNavigate();
  const location = useLocation();
  const navRef = useRef<HTMLElement>(null);
  // Counted only where the menu shows it (students see it on their home page).
  const supportArea = !session || session.account.mustChangePassword || navItems.length === 0 ? null : session.activeMembership ? "member" : session.account.isPlatformAdmin ? "owner" : null;
  const supportUnread = useSupportUnread(supportArea, session?.activeMembership?.tenantId);

  // On a phone the menu scrolls sideways: keep the current page's link in view.
  useEffect(() => {
    const nav = navRef.current;
    if (!nav || nav.scrollWidth <= nav.clientWidth) {
      return;
    }
    const active = nav.querySelector<HTMLElement>(".nav-link.active");
    if (active) {
      const navBox = nav.getBoundingClientRect();
      const linkBox = active.getBoundingClientRect();
      nav.scrollLeft += linkBox.left + linkBox.width / 2 - (navBox.left + navBox.width / 2);
    }
  }, [location.pathname]);

  if (!session) {
    return null;
  }

  const membership = session.activeMembership;
  const placeName = membership ? membership.tenantName : t("role.admin");
  const roleName = membership ? t(`role.${membership.role}` as TranslationKey) : t("role.admin");
  const hasNav = navItems.length > 0;

  async function handleLogout() {
    await logout();
    navigate("/login");
  }

  return (
    <div className={hasNav ? "app-page has-nav" : "app-page"}>
      <header className="app-header">
        <div className="app-title">
          <BrandMark small />
          <div>
            <strong>{placeName}</strong>
            <span className="muted small">{roleName}</span>
          </div>
        </div>

        <div className="app-header-actions">
          {session.memberships.length > 1 && (
            <button type="button" className="btn btn-ghost btn-small btn-icon-mobile" onClick={() => navigate("/choose-teacher")}>
              <Icon size={18}>
                <path d="M4 8h13l-3.5-3.5M20 16H7l3.5 3.5" />
              </Icon>
              <span className="btn-label">{t("choose.switch")}</span>
            </button>
          )}
          {membership && can(membership, "Students") && <AlertsBell />}
          <LanguageSwitch />
          <button
            type="button"
            className="btn btn-ghost btn-small btn-icon-mobile"
            onClick={() => navigate("/change-password")}
            aria-label={t("password.title")}
            title={t("password.title")}
          >
            <Icon size={18}>
              <circle cx="8" cy="15" r="4" />
              <path d="M10.8 12.2 20 3M17 6l2 2M15 8l2 2" />
            </Icon>
          </button>
          <span className="user-chip">
            <span className="user-avatar" aria-hidden="true">
              {initials(session.account.fullName)}
            </span>
            <span className="user-name">{session.account.fullName}</span>
          </span>
          <button type="button" className="btn btn-secondary btn-small btn-icon-mobile" onClick={handleLogout}>
            <Icon size={18}>
              <path d="M14 4h4a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-4" />
              <path d="M10 16.5 5.5 12 10 7.5M5.5 12H15" />
            </Icon>
            <span className="btn-label">{t("common.logout")}</span>
          </button>
        </div>
      </header>

      <div className="app-body">
        {hasNav && (
          <nav className="app-nav" aria-label={placeName} ref={navRef}>
            {navItems.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === "/"}
                className={({ isActive }) => (isActive ? "nav-link active" : "nav-link")}
              >
                <span className="nav-icon">
                  <Icon size={22}>{NAV_ICONS[navIconKey(item.to)]}</Icon>
                </span>
                <span className="nav-label">{t(item.label)}</span>
                {supportUnread > 0 && item.label === "support.title" && <> <span className="nav-count">{supportUnread}</span></>}
              </NavLink>
            ))}
          </nav>
        )}
        <main className="app-content">{children}</main>
      </div>
    </div>
  );
}

export function PageHeader({ title, subtitle, action }: { title: string; subtitle?: string; action?: ReactNode }) {
  return (
    <div className="page-header">
      <div className="page-header-text">
        <h1>{title}</h1>
        {subtitle && <p className="muted">{subtitle}</p>}
      </div>
      {action && <div className="page-header-action">{action}</div>}
    </div>
  );
}
