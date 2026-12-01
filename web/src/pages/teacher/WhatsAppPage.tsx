import { useCallback, useEffect, useState } from "react";
import * as api from "../../api/endpoints";
import type { WhatsAppSettings } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { CheckboxField, Pagination, SelectField, useLoad } from "../../components/shared";
import { Alert, Button, EmptyState, ErrorState, Field, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { teacherNavItems } from "./teacherNav";

const KINDS = ["Absence", "MissedHomework", "ExamGrade", "MonthlyReport"] as const;
const STATUSES = ["Sent", "Failed", "NoPackage", "NoNumber"] as const;

// Module 8 (docs/15): the teacher's WhatsApp to parents: this month's package, the settings, and every message.
export function WhatsAppPage() {
  const { t, errorMessage, formatDate, formatDateTime } = useI18n();
  const { session } = useAuth();
  const status = useLoad(useCallback(() => api.getWhatsApp(), []));
  const [kind, setKind] = useState("");
  const [state, setState] = useState("");
  const [pageIndex, setPageIndex] = useState(1);
  const messages = useLoad(useCallback(() => api.listParentMessages(kind || null, state || null, pageIndex), [kind, state, pageIndex]));

  if (!session?.activeMembership) {
    return null;
  }
  const current = status.data?.current ?? null;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("wa.title")} subtitle={t("wa.subtitle")} />
      {status.error !== null && <ErrorState message={errorMessage(status.error)} onRetry={status.reload} />}
      {status.error === null && status.data === null && <SkeletonRows />}

      {status.data && (
        <>
          {status.data.notSentThisMonth > 0 && <Alert>{t("wa.notSent", { count: String(status.data.notSentThisMonth) })}</Alert>}
          <section className="card" aria-labelledby="wa-package-title">
            <h2 id="wa-package-title">{current ? current.planName : t("wa.noPackage")}</h2>
            {current ? (
              <>
                <p className="muted small">{t("ai.period", { from: formatDate(current.startsAt), to: formatDate(current.endsAt) })}</p>
                <p>
                  {t("wa.used", { used: String(current.messagesUsed), limit: String(current.messagesLimit) })} · {t("wa.sentThisMonth", { count: String(status.data.sentThisMonth) })}
                </p>
              </>
            ) : (
              <p className="muted">{t("wa.noPackageBody")}</p>
            )}
          </section>
          <SettingsCard settings={status.data.settings} onSaved={status.reload} />
        </>
      )}

      <section className="card" aria-labelledby="wa-log-title">
        <h2 id="wa-log-title">{t("wa.log")}</h2>
        <div className="toolbar">
          <select className="input" aria-label={t("wa.kind")} value={kind} onChange={(event) => { setKind(event.target.value); setPageIndex(1); }}>
            <option value="">{t("wa.allKinds")}</option>
            {KINDS.map((k) => (
              <option key={k} value={k}>
                {t(`wa.kind.${k}` as TranslationKey)}
              </option>
            ))}
          </select>
          <select className="input" aria-label={t("wa.status")} value={state} onChange={(event) => { setState(event.target.value); setPageIndex(1); }}>
            <option value="">{t("wa.allStatuses")}</option>
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {t(`wa.status.${s}` as TranslationKey)}
              </option>
            ))}
          </select>
        </div>
        {messages.error !== null && <ErrorState message={errorMessage(messages.error)} onRetry={messages.reload} />}
        {messages.error === null && messages.data === null && <SkeletonRows />}
        {messages.data !== null && messages.data.data.length === 0 && <EmptyState message={t("wa.empty")} />}
        {messages.data !== null && messages.data.data.length > 0 && (
          <>
            <ul className="wa-log">
              {messages.data.data.map((message) => (
                <li key={message.id} className="wa-message">
                  <div className="wa-message-head">
                    <strong>{message.studentName}</strong>
                    <span className="badge">{t(`wa.kind.${message.kind}` as TranslationKey)}</span>
                    <span className={message.status === "Sent" ? "badge badge-success" : message.status === "Failed" ? "badge badge-danger" : "badge badge-warning"}>
                      {t(`wa.status.${message.status}` as TranslationKey)}
                    </span>
                    <span className="muted small">{formatDateTime(message.at)} · <span dir="ltr">{message.toNumber}</span></span>
                  </div>
                  <p className="wa-text">{message.text}</p>
                </li>
              ))}
            </ul>
            <Pagination pageIndex={pageIndex} pageSize={messages.data.pageSize} totalCount={messages.data.count} onChange={setPageIndex} />
          </>
        )}
      </section>
    </AppLayout>
  );
}

function SettingsCard({ settings, onSaved }: { settings: WhatsAppSettings; onSaved: () => void }) {
  const { t, errorMessage } = useI18n();
  const [values, setValues] = useState<WhatsAppSettings>(settings);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => setValues(settings), [settings]);

  const numberOk = values.number === null || values.number === "" || /^01[0125][0-9]{8}$/.test(values.number);

  async function save() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      await api.saveWhatsAppSettings({ ...values, number: values.number?.trim() || null });
      setMessage(t("bank.saved"));
      onSaved();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="card" aria-labelledby="wa-settings-title">
      <h2 id="wa-settings-title">{t("wa.settings")}</h2>
      <Field
        label={t("wa.number")}
        type="tel"
        inputMode="tel"
        dir="ltr"
        value={values.number ?? ""}
        onChange={(event) => setValues({ ...values, number: event.target.value })}
        placeholder="01xxxxxxxxx"
        error={numberOk ? undefined : t("wa.numberInvalid")}
      />
      <p className="field-hint">{t("wa.numberHint")}</p>
      <fieldset className="choices-editor">
        <legend>{t("wa.kinds")}</legend>
        <CheckboxField label={t("wa.kind.Absence")} checked={values.sendAbsence} onChange={(checked) => setValues({ ...values, sendAbsence: checked })} />
        <CheckboxField label={t("wa.kind.MissedHomework")} checked={values.sendMissedHomework} onChange={(checked) => setValues({ ...values, sendMissedHomework: checked })} />
        <CheckboxField label={t("wa.kind.ExamGrade")} checked={values.sendExamGrade} onChange={(checked) => setValues({ ...values, sendExamGrade: checked })} />
        <CheckboxField label={t("wa.kind.MonthlyReport")} checked={values.sendMonthlyReport} onChange={(checked) => setValues({ ...values, sendMonthlyReport: checked })} />
      </fieldset>
      <SelectField label={t("wa.reportDay")} value={values.reportDay} onChange={(event) => setValues({ ...values, reportDay: Number(event.target.value) })}>
        <option value={0}>{t("wa.lastDay")}</option>
        {Array.from({ length: 28 }, (_, index) => index + 1).map((day) => (
          <option key={day} value={day}>
            {t("wa.dayN", { day: String(day) })}
          </option>
        ))}
      </SelectField>
      <p className="field-hint">{t("wa.reportHint")}</p>
      <Button variant="secondary" busy={busy} disabled={!numberOk} onClick={save}>
        {t("common.save")}
      </Button>
      {message && <p className="small" role="status">{message}</p>}
      {error && <p className="field-error" role="alert">{error}</p>}
    </section>
  );
}
