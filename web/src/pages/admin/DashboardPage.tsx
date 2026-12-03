import { useCallback, useState } from "react";
import { Link } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { DashboardOverview, DashboardSecurity, DashboardTeacher, LockedAccount, OwnerGrowth, WeekCount } from "../../api/types";
import { AppLayout, PageHeader } from "../../components/layouts";
import { useLoad } from "../../components/shared";
import { Alert, Button, EmptyState, ErrorState, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { adminNavItems } from "./adminNav";
import { GrowthCharts } from "./GrowthCharts";

// The owner's dashboard: the whole platform in numbers, each teacher, and security.
export function DashboardPage() {
  const { t, errorMessage } = useI18n();
  const overview = useLoad<DashboardOverview>(api.getDashboardOverview);
  const teachers = useLoad<DashboardTeacher[]>(api.getDashboardTeachers);
  const growth = useLoad<OwnerGrowth>(api.getOwnerGrowth);
  const security = useLoad<DashboardSecurity>(api.getDashboardSecurity);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  return (
    <AppLayout navItems={adminNavItems}>
      <PageHeader title={t("dashboard.title")} subtitle={t("dashboard.subtitle")} />

      {overview.error !== null && <ErrorState message={errorMessage(overview.error)} onRetry={overview.reload} />}
      {overview.error === null && overview.data === null && <SkeletonRows rows={3} />}
      {overview.data !== null && <Overview data={overview.data} />}
      {growth.error !== null && <ErrorState message={errorMessage(growth.error)} onRetry={growth.reload} />}
      {growth.data !== null && growth.data.alerts.length > 0 && (
        <section className="card" aria-labelledby="alerts-title">
          <h2 id="alerts-title">{t("growth.alerts")}</h2>
          <ul className="plain-list">
            {growth.data.alerts.map((alert) => (
              <li key={`${alert.tenantId}-${alert.kind}`}>
                <Link to={`/admin/teacher/${alert.tenantId}`}>{alert.displayName}</Link> — {t(`growth.kind.${alert.kind}` as TranslationKey)}: {t("growth.usedOf", { used: String(alert.used), limit: String(alert.limit) })}
              </li>
            ))}
          </ul>
        </section>
      )}
      {growth.data !== null && <GrowthCharts months={growth.data.months} />}

      <section className="card">
        <h2 className="section-title">{t("dashboard.teachers")}</h2>
        {teachers.error !== null && <ErrorState message={errorMessage(teachers.error)} onRetry={teachers.reload} />}
        {teachers.error === null && teachers.data === null && <SkeletonRows />}
        {teachers.data !== null && teachers.data.length === 0 && <EmptyState message={t("teachers.empty")} />}
        {teachers.data !== null && teachers.data.length > 0 && <TeachersTable rows={teachers.data} />}
      </section>

      <section className="card">
        <h2 className="section-title">{t("dashboard.security")}</h2>
        {security.error !== null && <ErrorState message={errorMessage(security.error)} onRetry={security.reload} />}
        {security.error === null && security.data === null && <SkeletonRows />}
        {security.data !== null && (
          <Security
            data={security.data}
            onChanged={(message) => {
              setToast(message);
              security.reload();
            }}
          />
        )}
      </section>

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function Overview({ data }: { data: DashboardOverview }) {
  const { t, language } = useI18n();
  const money = new Intl.NumberFormat(language === "ar" ? "ar-EG" : "en-GB", { style: "currency", currency: "EGP", maximumFractionDigits: 0 });

  const tiles: { label: TranslationKey; value: string; note?: string }[] = [
    { label: "dashboard.tile.teachers", value: String(data.teachers), note: t("dashboard.tile.activeOf", { count: String(data.activeTeachers) }) },
    { label: "dashboard.tile.assistants", value: String(data.assistants) },
    { label: "dashboard.tile.students", value: String(data.students), note: t("dashboard.tile.newThisWeek", { count: String(data.newStudentsThisWeek) }) },
    { label: "dashboard.tile.activeSubscriptions", value: String(data.activeSubscriptions), note: t("dashboard.tile.ended", { count: String(data.endedSubscriptions) }) },
    { label: "dashboard.tile.notActivated", value: String(data.notActivated) },
    { label: "dashboard.tile.paidCodes", value: String(data.paidCodesUsed), note: t("dashboard.tile.freeCodes", { count: String(data.freeWeekCodesUsed) }) },
    { label: "dashboard.tile.codesAvailable", value: String(data.codesAvailable) },
    { label: "dashboard.tile.income", value: money.format(data.expectedIncome), note: t("dashboard.tile.incomeNote", { fee: money.format(data.monthlyFee) }) },
  ];

  return (
    <>
      {data.unreachableTeachers.length > 0 && <Alert kind="info">{t("dashboard.unreachable", { names: data.unreachableTeachers.join("، ") })}</Alert>}
      <section className="stat-grid dashboard-tiles" aria-label={t("dashboard.overview")}>
        {tiles.map((tile) => (
          <div key={tile.label} className="stat-card">
            <span className="muted small">{t(tile.label)}</span>
            <strong className="stat-value">{tile.value}</strong>
            {tile.note && <span className="muted small">{tile.note}</span>}
          </div>
        ))}
      </section>
      <section className="card">
        <h2 className="section-title">{t("dashboard.newStudentsChart")}</h2>
        <WeeklyBars weeks={data.newStudentsByWeek} />
      </section>
    </>
  );
}

// One series: new students per week. Bars grow from the baseline; the value shows on hover or keyboard focus.
// A table with the same numbers is there for screen readers.
function WeeklyBars({ weeks }: { weeks: WeekCount[] }) {
  const { t, language } = useI18n();
  const [active, setActive] = useState<number | null>(null);
  const max = Math.max(1, ...weeks.map((w) => w.count));
  const weekLabel = (date: string) =>
    new Date(`${date}T00:00:00Z`).toLocaleDateString(language === "ar" ? "ar-EG" : "en-GB", { day: "numeric", month: "short", timeZone: "UTC" });

  return (
    <div className="week-chart">
      <div className="week-bars" aria-hidden="true">
        {weeks.map((week, index) => (
          <div
            key={week.weekStart}
            className="week-slot"
            tabIndex={0}
            onMouseEnter={() => setActive(index)}
            onMouseLeave={() => setActive(null)}
            onFocus={() => setActive(index)}
            onBlur={() => setActive(null)}
          >
            {active === index && (
              <span className="week-tooltip">
                <strong>{week.count}</strong> {t("dashboard.studentsWord")}
                <br />
                {t("dashboard.weekOf", { date: weekLabel(week.weekStart) })}
              </span>
            )}
            <span className="week-bar" style={{ height: `${(week.count / max) * 100}%` }} />
          </div>
        ))}
      </div>
      <div className="week-axis" aria-hidden="true">
        {weeks.map((week) => (
          <span key={week.weekStart}>{weekLabel(week.weekStart)}</span>
        ))}
      </div>
      <table className="visually-hidden">
        <caption>{t("dashboard.newStudentsChart")}</caption>
        <tbody>
          {weeks.map((week) => (
            <tr key={week.weekStart}>
              <th scope="row">{t("dashboard.weekOf", { date: weekLabel(week.weekStart) })}</th>
              <td>{week.count}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function TeachersTable({ rows }: { rows: DashboardTeacher[] }) {
  const { t, formatDate, language } = useI18n();
  const money = new Intl.NumberFormat(language === "ar" ? "ar-EG" : "en-GB", { style: "currency", currency: "EGP", maximumFractionDigits: 0 });

  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th scope="col">{t("teachers.name")}</th>
            <th scope="col">{t("dashboard.col.students")}</th>
            <th scope="col">{t("dashboard.col.groups")}</th>
            <th scope="col">{t("dashboard.col.assistants")}</th>
            <th scope="col">{t("dashboard.col.codes")}</th>
            <th scope="col">{t("dashboard.col.income")}</th>
            <th scope="col">{t("dashboard.col.lastLogin")}</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.tenantId}>
              <td>
                <Link to={`/admin/teacher/${row.tenantId}`}><strong>{row.displayName}</strong></Link>
                {!row.isActive && <span className="badge badge-muted">{t("common.inactive")}</span>}
                <div className="muted small" dir="ltr">
                  {row.teacherUsername ?? row.slug}
                </div>
              </td>
              <td>
                {row.students}
                <div className="muted small">{t("dashboard.activeCount", { count: String(row.activeSubscriptions) })}</div>
              </td>
              <td>{row.groups ?? "—"}</td>
              <td>{row.assistants}</td>
              <td>
                {row.paidCodesUsed}
                <div className="muted small">{t("dashboard.tile.freeCodes", { count: String(row.freeWeekCodesUsed) })}</div>
              </td>
              <td>{money.format(row.expectedIncome)}</td>
              <td>{row.teacherLastLoginAt ? formatDate(row.teacherLastLoginAt) : t("dashboard.never")}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Security({ data, onChanged }: { data: DashboardSecurity; onChanged: (message: string) => void }) {
  const { t, errorMessage, formatDate } = useI18n();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function run(action: () => Promise<void>, message: string) {
    setBusy(true);
    setError(null);
    try {
      await action();
      onChanged(message);
    } catch (actionError) {
      setError(errorMessage(actionError));
    } finally {
      setBusy(false);
    }
  }

  const lockList = (items: LockedAccount[], kind: "device" | "password") =>
    items.length === 0 ? (
      <p className="muted small">{t("dashboard.noneNow")}</p>
    ) : (
      <ul className="column-list">
        {items.map((item) => (
          <li key={item.accountId}>
            <span>
              <strong>{item.fullName}</strong>
              <span className="muted small" dir="ltr">
                {item.phoneNumber}
              </span>
              <span className="muted small">
                {item.teachers.join("، ")}
                {" · "}
                {kind === "password" && item.lockedUntil
                  ? t("dashboard.lockedUntil", { date: formatDate(item.lockedUntil) })
                  : formatDate(item.lockedAt)}
              </span>
            </span>
            <Button
              variant="ghost"
              disabled={busy}
              aria-label={`${kind === "device" ? t("dashboard.clearDevice") : t("dashboard.unlock")} ${item.fullName}`}
              onClick={() =>
                kind === "device"
                  ? run(() => api.clearAccountDevice(item.accountId), t("dashboard.deviceCleared"))
                  : run(() => api.unlockAccount(item.accountId), t("dashboard.unlocked"))
              }
            >
              {kind === "device" ? t("dashboard.clearDevice") : t("dashboard.unlock")}
            </Button>
          </li>
        ))}
      </ul>
    );

  return (
    <>
      {error && <Alert>{error}</Alert>}
      <h3>{t("dashboard.deviceLocks")}</h3>
      {lockList(data.deviceLocks, "device")}
      <h3>{t("dashboard.passwordLocks")}</h3>
      {lockList(data.passwordLocks, "password")}
      <h3>{t("dashboard.recentActions")}</h3>
      {data.recentActions.length === 0 ? (
        <p className="muted small">{t("dashboard.noneNow")}</p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">{t("dashboard.col.when")}</th>
                <th scope="col">{t("dashboard.col.who")}</th>
                <th scope="col">{t("dashboard.col.action")}</th>
              </tr>
            </thead>
            <tbody>
              {data.recentActions.map((action) => (
                <tr key={action.id}>
                  <td>{formatDate(action.createdAt)}</td>
                  <td>{action.accountName ?? t("dashboard.system")}</td>
                  <td>
                    {actionLabel(t, action.action)}
                    <div className="muted small" dir="ltr">
                      {action.entityName} #{action.entityId}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}

// Known actions have a translated name; new ones fall back to their code name.
function actionLabel(t: (key: TranslationKey) => string, action: string): string {
  const key = `dashboard.action.${action}` as TranslationKey;
  const text = t(key);
  return text === key ? action : text;
}
