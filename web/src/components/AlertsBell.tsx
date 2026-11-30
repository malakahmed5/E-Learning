// The bell in the top bar of the teacher and the assistants.
// It shows alerts that need a person, for example a student who tried to log in from a second device
// (the account is locked until someone clears the student's device).

import { useCallback, useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import * as api from "../api/endpoints";
import type { StaffAlert } from "../api/types";
import { useI18n } from "../i18n";
import { Alert, Button, Dialog } from "./ui";

// Checked again every minute while the page is open.
const REFRESH_MS = 60_000;

export function AlertsBell() {
  const { t, errorMessage, formatDate } = useI18n();
  const navigate = useNavigate();
  const [alerts, setAlerts] = useState<StaffAlert[]>([]);
  const [open, setOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(() => {
    api.listAlerts().then(setAlerts).catch(() => {
      // A failed check is not worth an error on every page; the next check tries again.
    });
  }, []);

  useEffect(() => {
    load();
    const timer = window.setInterval(load, REFRESH_MS);
    return () => window.clearInterval(timer);
  }, [load]);

  async function resolve(alert: StaffAlert) {
    setError(null);
    try {
      await api.resolveAlert(alert.id);
      setAlerts((current) => current.filter((a) => a.id !== alert.id));
    } catch (resolveError) {
      setError(errorMessage(resolveError));
    }
  }

  function openStudent(alert: StaffAlert) {
    setOpen(false);
    navigate(`/students?search=${encodeURIComponent(alert.studentPhone)}`);
  }

  const count = alerts.length;
  const label = count > 0 ? t("alerts.bellCount", { count: String(count) }) : t("alerts.bell");

  return (
    <>
      <button type="button" className="btn btn-ghost btn-small bell-button" onClick={() => setOpen(true)} aria-label={label} title={label}>
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
          <path d="M6 9a6 6 0 1 1 12 0c0 6 2.5 7.5 2.5 7.5h-17S6 15 6 9" />
          <path d="M10 20a2 2 0 0 0 4 0" />
        </svg>
        {count > 0 && (
          <span className="bell-count" aria-hidden="true">
            {count > 9 ? "9+" : count}
          </span>
        )}
      </button>

      {open && (
        <Dialog title={t("alerts.title")} onClose={() => setOpen(false)} footer={<Button onClick={() => setOpen(false)}>{t("common.close")}</Button>}>
          {error && <Alert>{error}</Alert>}
          {count === 0 ? (
            <p className="muted">{t("alerts.empty")}</p>
          ) : (
            <ul className="column-list">
              {alerts.map((alert) => (
                <li key={alert.id}>
                  <span>
                    <strong>{t("alerts.twoDevices", { name: alert.studentName })}</strong>
                    <span className="muted small">
                      {" · "}
                      {alert.groupName}
                      {" · "}
                      {formatDate(alert.createdAt)}
                    </span>
                    <span className="muted small">{t("alerts.twoDevicesHelp")}</span>
                  </span>
                  <span className="row-actions">
                    <Button variant="ghost" onClick={() => openStudent(alert)}>
                      {t("alerts.openStudent")}
                    </Button>
                    <Button variant="ghost" onClick={() => resolve(alert)} aria-label={`${t("alerts.done")} ${alert.studentName}`}>
                      {t("alerts.done")}
                    </Button>
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Dialog>
      )}
    </>
  );
}
