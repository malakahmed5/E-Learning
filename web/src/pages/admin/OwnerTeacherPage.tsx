import { useCallback, useState } from "react";
import { Link, useParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { OwnerPackage, OwnerStudent } from "../../api/types";
import { AppLayout, PageHeader } from "../../components/layouts";
import { useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, EmptyState, ErrorState, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { adminNavItems } from "./adminNav";
import { GrowthCharts } from "./GrowthCharts";

// Module 11 (docs/16: O2, O4, O8): everything about one teacher. Students: subscription and device only.
export function OwnerTeacherPage() {
  const { t, errorMessage, formatDate, language } = useI18n();
  const tenantId = Number(useParams().tenantId);
  const teacher = useLoad(useCallback(() => api.getOwnerTeacher(tenantId), [tenantId]));
  const [search, setSearch] = useState("");
  const [clearing, setClearing] = useState<OwnerStudent | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);
  const money = new Intl.NumberFormat(language === "ar" ? "ar-EG" : "en-GB", { style: "currency", currency: "EGP", maximumFractionDigits: 2 });

  const data = teacher.data;
  const word = search.trim().toLowerCase();
  const students = (data?.studentList ?? []).filter((s) => word === "" || s.fullName.toLowerCase().includes(word) || s.phoneNumber.includes(word));

  async function clearDevice() {
    if (!clearing) return;
    setBusy(true);
    setError(null);
    try {
      await api.clearAccountDevice(clearing.accountId);
      setToast(t("dashboard.deviceCleared"));
      teacher.reload();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
      setClearing(null);
    }
  }

  return (
    <AppLayout navItems={adminNavItems}>
      <PageHeader title={data?.displayName ?? t("owner.teacher")} subtitle={data?.teacherName ?? undefined} action={<Link className="btn btn-secondary" to="/admin/dashboard">{t("owner.back")}</Link>} />
      {error && <Alert>{error}</Alert>}
      {teacher.error !== null && <ErrorState message={errorMessage(teacher.error)} onRetry={teacher.reload} />}
      {teacher.error === null && data === null && <SkeletonRows rows={6} />}

      {data && (
        <>
          {data.groups === null && <Alert kind="info">{t("owner.unreachable")}</Alert>}
          <section className="stat-grid dashboard-tiles" aria-label={t("owner.numbers")}>
            {[
              { label: t("finance.allStudents"), value: String(data.students), note: t("dashboard.activeCount", { count: String(data.activeSubscriptions) }) },
              { label: t("owner.ended"), value: String(data.endedSubscriptions), note: t("owner.notActivated", { count: String(data.notActivated) }) },
              { label: t("owner.paidCodes"), value: String(data.paidCodesUsed), note: t("owner.codesLeft", { left: String(data.codesLeft), given: String(data.codesGiven) }) },
              { label: t("owner.totalIncome"), value: money.format(data.income) },
            ].map((tile) => (
              <div key={tile.label} className="stat-card">
                <span className="muted small">{tile.label}</span>
                <strong className="stat-value">{tile.value}</strong>
                {tile.note && <span className="muted small">{tile.note}</span>}
              </div>
            ))}
          </section>

          <section className="card" aria-labelledby="owner-info">
            <h2 id="owner-info">{t("owner.info")}</h2>
            <ul className="plain-list">
              <li>{t("owner.username")}: <span dir="ltr">{data.teacherUsername ?? "—"}</span></li>
              <li>{t("owner.phone")}: <span dir="ltr">{data.teacherPhone ?? "—"}</span></li>
              <li>{t("owner.joined")}: {formatDate(data.joinedAt)}</li>
              <li>{t("dashboard.col.lastLogin")}: {data.lastLoginAt ? formatDate(data.lastLoginAt) : t("dashboard.never")}</li>
              <li>{t("dashboard.col.assistants")}: {data.assistants.length === 0 ? "—" : data.assistants.join("، ")}</li>
            </ul>
          </section>

          <section className="card" aria-labelledby="owner-packages">
            <h2 id="owner-packages">{t("owner.packages")}</h2>
            <Package title={t("owner.ai")} item={data.aiPackage} price={money} lines={(p) => [t("ai.questionsUsed", { used: String(p.questionsUsed), limit: String(p.questionsLimit) }), t("ai.gradingsUsed", { used: String(p.gradingsUsed), limit: String(p.gradingsLimit) })]} />
            <Package title={t("owner.whatsapp")} item={data.whatsAppPackage} price={money} lines={(p) => [t("wa.used", { used: String(p.messagesUsed), limit: String(p.messagesLimit) })]} />
          </section>

          <GrowthCharts months={data.months} />

          {data.groups && (
            <section className="card" aria-labelledby="owner-groups">
              <h2 id="owner-groups">{t("dashboard.col.groups")}</h2>
              {data.groups.length === 0 ? <EmptyState message={t("owner.noGroups")} /> : (
                <div className="table-wrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th scope="col">{t("analytics.group")}</th>
                        <th scope="col">{t("groups.grade")}</th>
                        <th scope="col">{t("finance.allStudents")}</th>
                        <th scope="col">{t("owner.active")}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.groups.map((group, index) => (
                        <tr key={index}>
                          <td>{group.name}</td>
                          <td>{t(`grade.${group.gradeLevel}` as TranslationKey)}</td>
                          <td>{group.students}</td>
                          <td>{group.activeSubscriptions}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

          <section className="card" aria-labelledby="owner-students">
            <h2 id="owner-students">{t("owner.students")}</h2>
            <p className="field-hint">{t("owner.studentsHint")}</p>
            <input className="input" type="search" aria-label={t("common.search")} placeholder={t("owner.searchHint")} value={search} onChange={(event) => setSearch(event.target.value)} />
            {students.length === 0 ? <EmptyState message={t("owner.noStudents")} /> : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th scope="col">{t("analytics.student")}</th>
                      <th scope="col">{t("analytics.group")}</th>
                      <th scope="col">{t("owner.subscription")}</th>
                      <th scope="col">{t("owner.device")}</th>
                      <th scope="col">{t("common.actions")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {students.map((student) => (
                      <tr key={student.accountId}>
                        <td>
                          {student.fullName} {!student.isActive && <span className="badge badge-muted">{t("common.inactive")}</span>}
                          <div className="muted small" dir="ltr">{student.phoneNumber}</div>
                        </td>
                        <td>{student.groupName}</td>
                        <td>{student.accessEndsAt === null ? t("owner.neverActivated") : t(new Date(student.accessEndsAt) > new Date() ? "owner.until" : "owner.endedOn", { date: formatDate(student.accessEndsAt) })}</td>
                        <td>{student.deviceLocked ? <span className="badge badge-danger">{t("owner.locked")}</span> : student.hasDevice ? t("owner.linked") : t("owner.noDevice")}</td>
                        <td>
                          {student.hasDevice && (
                            <Button variant="ghost" onClick={() => setClearing(student)} aria-label={t("owner.clearFor", { name: student.fullName })}>
                              {t("owner.clear")}
                            </Button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      )}

      {clearing && (
        <ConfirmDialog title={t("owner.clearFor", { name: clearing.fullName })} body={t("owner.clearBody")} confirmLabel={t("owner.clear")} busy={busy} onConfirm={clearDevice} onCancel={() => setClearing(null)} />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function Package({ title, item, price, lines }: { title: string; item: OwnerPackage | null; price: Intl.NumberFormat; lines: (item: OwnerPackage) => string[] }) {
  const { t, formatDate } = useI18n();
  return (
    <div>
      <h3>{title}</h3>
      {item === null ? (
        <p className="muted">{t("owner.noPackage")}</p>
      ) : (
        <p>
          <span className="badge badge-success">{t("owner.on")}</span> {item.planName} · {price.format(item.price)} · {t("ai.until", { date: formatDate(item.endsAt) })}
          <br />
          <span className="muted small">{lines(item).join(" · ")}</span>
        </p>
      )}
    </div>
  );
}
