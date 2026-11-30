import { useCallback, useEffect, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import type { CodeItem, CodeState, TeacherCodeStats } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { Pagination, useLoad } from "../../components/shared";
import { Alert, Button, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { isEmail } from "../../validation";
import { teacherNavItems } from "./teacherNav";

const PAGE_SIZE = 20;

// The subscription codes the platform gave this teacher to sell (decision D3.3).
// Note who got each one, or email it. They work only for this teacher's students.
export function TeacherCodesPage() {
  const { t, errorMessage, formatDate } = useI18n();
  const { session } = useAuth();
  const [status, setStatus] = useState<CodeState | null>("Available");
  const [searchText, setSearchText] = useState("");
  const [search, setSearch] = useState("");
  const [pageIndex, setPageIndex] = useState(1);
  const [action, setAction] = useState<{ code: CodeItem; kind: "handOut" | "email" } | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearch(searchText.trim());
      setPageIndex(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [searchText]);

  const loadCodes = useCallback(() => api.listTeacherCodes({ status, search, pageIndex, pageSize: PAGE_SIZE }), [status, search, pageIndex]);
  const codes = useLoad(loadCodes);
  const stats = useLoad<TeacherCodeStats>(api.getTeacherCodeStats);

  if (!session?.activeMembership) {
    return null;
  }

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("teacherCodes.title")} subtitle={t("teacherCodes.subtitle")} />

      {stats.data && (
        <section className="stat-grid dashboard-tiles" aria-label={t("teacherCodes.numbers")}>
          {(["assigned", "available", "handedOut", "redeemed"] as const).map((key) => (
            <div key={key} className="stat-card">
              <span className="muted small">{t(`teacherCodes.stat.${key}`)}</span>
              <strong className="stat-value">{stats.data![key]}</strong>
            </div>
          ))}
        </section>
      )}

      <section className="card">
        <div className="toolbar">
          <input className="input" type="search" aria-label={t("common.search")} placeholder={t("codes.searchPlaceholder")} value={searchText} onChange={(event) => setSearchText(event.target.value)} />
          <select
            className="input"
            aria-label={t("codes.status")}
            value={status ?? ""}
            onChange={(event) => {
              setStatus(event.target.value === "" ? null : (event.target.value as CodeState));
              setPageIndex(1);
            }}
          >
            <option value="">{t("codes.allStatuses")}</option>
            {(["Available", "Redeemed", "Expired", "Revoked"] as CodeState[]).map((state) => (
              <option key={state} value={state}>
                {t(`codes.status.${state}` as TranslationKey)}
              </option>
            ))}
          </select>
        </div>

        {codes.error !== null && <ErrorState message={errorMessage(codes.error)} onRetry={codes.reload} />}
        {codes.error === null && codes.data === null && <SkeletonRows />}
        {codes.data !== null && codes.data.count === 0 && <EmptyState message={t("teacherCodes.empty")} />}
        {codes.data !== null && codes.data.count > 0 && (
          <>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("codes.code")}</th>
                    <th scope="col">{t("codes.type")}</th>
                    <th scope="col">{t("codes.status")}</th>
                    <th scope="col">{t("teacherCodes.handedOut")}</th>
                    <th scope="col">{t("common.actions")}</th>
                  </tr>
                </thead>
                <tbody>
                  {codes.data.data.map((code) => (
                    <tr key={code.id}>
                      <td dir="ltr">
                        <code>{code.code}</code>
                      </td>
                      <td>{t(`codes.type.${code.type}` as TranslationKey)}</td>
                      <td>
                        {t(`codes.status.${code.status}` as TranslationKey)}
                        {code.redeemedByName && <div className="muted small">{code.redeemedByName}</div>}
                      </td>
                      <td>
                        {code.handedOutAt ? (
                          <>
                            {code.handedOutNote}
                            <div className="muted small">{formatDate(code.handedOutAt)}</div>
                          </>
                        ) : (
                          <span className="muted">—</span>
                        )}
                      </td>
                      <td>
                        {code.status === "Available" && (
                          <div className="row-actions">
                            <Button variant="ghost" onClick={() => setAction({ code, kind: "handOut" })}>
                              {t("teacherCodes.handOut")}
                            </Button>
                            <Button variant="ghost" onClick={() => setAction({ code, kind: "email" })}>
                              {t("codes.sendEmail")}
                            </Button>
                          </div>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination pageIndex={pageIndex} pageSize={PAGE_SIZE} totalCount={codes.data.count} onChange={setPageIndex} />
          </>
        )}
      </section>

      {action !== null && (
        <CodeActionDialog
          code={action.code}
          kind={action.kind}
          onClose={() => setAction(null)}
          onDone={(message) => {
            setAction(null);
            setToast(message);
            codes.reload();
            stats.reload();
          }}
        />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function CodeActionDialog({ code, kind, onClose, onDone }: {
  code: CodeItem;
  kind: "handOut" | "email";
  onClose: () => void;
  onDone: (message: string) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [value, setValue] = useState("");
  const [fieldError, setFieldError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (kind === "email" && !isEmail(value)) {
      setFieldError(t("validation.email"));
      return;
    }
    setFieldError(null);
    setBusy(true);
    setError(null);
    try {
      if (kind === "email") {
        await api.sendTeacherCodeByEmail(code.id, value.trim());
        onDone(t("codes.emailSent", { email: value.trim() }));
      } else {
        await api.handOutCode(code.id, value.trim());
        onDone(t("teacherCodes.handedOutDone"));
      }
    } catch (actionError) {
      setError(errorMessage(actionError));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={kind === "email" ? t("codes.sendEmailTitle") : t("teacherCodes.handOutTitle")} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        {error && <Alert>{error}</Alert>}
        <p className="muted small" dir="ltr">
          {code.code}
        </p>
        <Field
          label={kind === "email" ? t("codes.sendEmailTo") : t("teacherCodes.note")}
          hint={kind === "handOut" ? t("teacherCodes.noteHint") : undefined}
          type={kind === "email" ? "email" : "text"}
          dir={kind === "email" ? "ltr" : undefined}
          value={value}
          onChange={(event) => setValue(event.target.value)}
          error={fieldError}
          maxLength={kind === "email" ? 254 : 200}
          autoFocus
          required
        />
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={!value.trim()}>
            {kind === "email" ? t("codes.sendEmail") : t("teacherCodes.handOut")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
