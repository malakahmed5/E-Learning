import { useCallback, useEffect, useState } from "react";
import * as api from "../../api/endpoints";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { useLoad } from "../../components/shared";
import { Button, ErrorState, Field, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import { teacherNavItems } from "./teacherNav";

// Module 6 (docs/13: A3, A7, A8): this month's AI package, what is left, and (teacher only) who used how much.
export function AiPage() {
  const { t, errorMessage, formatDate } = useI18n();
  const { session } = useAuth();
  const status = useLoad(useCallback(() => api.getAiStatus(), []));

  if (!session?.activeMembership) {
    return null;
  }
  const isTeacher = session.activeMembership.role === "Teacher";
  const current = status.data?.current ?? null;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("ai.title")} subtitle={t("ai.subtitle")} />
      {status.error !== null && <ErrorState message={errorMessage(status.error)} onRetry={status.reload} />}
      {status.error === null && status.data === null && <SkeletonRows />}

      {status.data !== null && current === null && (
        <section className="card">
          <h2>{t("ai.noPackageTitle")}</h2>
          <p>{t("ai.noPackageBody")}</p>
        </section>
      )}

      {current !== null && (
        <section className="card" aria-labelledby="ai-month-title">
          <h2 id="ai-month-title">{current.planName}</h2>
          <p className="muted small">{t("ai.period", { from: formatDate(current.startsAt), to: formatDate(current.endsAt) })}</p>
          <div className="ai-meters">
            <Meter label={t("ai.questionsMeter")} used={current.questionsUsed} limit={current.questionsLimit} />
            <Meter label={t("ai.gradingsMeter")} used={current.gradingsUsed} limit={current.gradingsLimit} />
          </div>
          <p className="field-hint">{t("ai.monthHint")}</p>
        </section>
      )}

      {isTeacher && <ChatLimitCard />}

      {current !== null && isTeacher && (
        <section className="card" aria-labelledby="ai-people-title">
          <h2 id="ai-people-title">{t("ai.people")}</h2>
          {status.data!.people.length === 0 ? (
            <p className="muted">{t("ai.nobodyYet")}</p>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("ai.person")}</th>
                    <th scope="col">{t("ai.questionsMeter")}</th>
                    <th scope="col">{t("ai.gradingsMeter")}</th>
                  </tr>
                </thead>
                <tbody>
                  {status.data!.people.map((person) => (
                    <tr key={person.accountId}>
                      <td>{person.isStudents ? t("ai.studentsChat") : person.fullName}</td>
                      <td>{person.questions}</td>
                      <td>{person.gradings}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}
    </AppLayout>
  );
}

// A13: how many chatbot messages each student may send per day. The teacher never sees the messages (A15).
function ChatLimitCard() {
  const { t, errorMessage } = useI18n();
  const [limit, setLimit] = useState("");
  const [saved, setSaved] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    // A late answer (React runs effects twice while developing, or a slow network) must not put the saved
    // value back over what the teacher already typed: answers of a finished effect are ignored.
    let active = true;
    api.getChatSettings().then((settings) => active && setLimit(String(settings.dailyLimit))).catch((problem) => active && setError(errorMessage(problem)));
    return () => {
      active = false;
    };
  }, [errorMessage]);

  async function save() {
    setBusy(true);
    setError(null);
    setSaved(null);
    try {
      const settings = await api.setChatSettings(Number(limit));
      setLimit(String(settings.dailyLimit));
      setSaved(t("bank.saved"));
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  const value = Number(limit);
  return (
    <section className="card" aria-labelledby="chat-limit-title">
      <h2 id="chat-limit-title">{t("ai.chatLimitTitle")}</h2>
      <p className="muted small">{t("ai.chatLimitHint")}</p>
      <div className="row-actions">
        <Field label={t("ai.chatLimit")} type="number" inputMode="numeric" min={1} max={500} value={limit} onChange={(event) => setLimit(event.target.value)} />
        <Button variant="secondary" busy={busy} disabled={!(value >= 1 && value <= 500)} onClick={save}>
          {t("common.save")}
        </Button>
      </div>
      {saved && <p className="small" role="status">{saved}</p>}
      {error && <p className="field-error" role="alert">{error}</p>}
    </section>
  );
}

function Meter({ label, used, limit }: { label: string; used: number; limit: number }) {
  const { t } = useI18n();
  const left = Math.max(limit - used, 0);
  const percent = limit === 0 ? 100 : Math.min(100, Math.round((used / limit) * 100));
  return (
    <div className="ai-meter">
      <div className="ai-meter-head">
        <span>{label}</span>
        <strong>{t("ai.left", { left: String(left), limit: String(limit) })}</strong>
      </div>
      <div className="ai-meter-bar" role="meter" aria-label={label} aria-valuemin={0} aria-valuemax={limit} aria-valuenow={used} aria-valuetext={t("ai.left", { left: String(left), limit: String(limit) })}>
        <span className={percent >= 90 ? "ai-meter-fill is-low" : "ai-meter-fill"} style={{ width: `${percent}%` }} />
      </div>
    </div>
  );
}
