// Small building blocks used by every page, so all screens look and behave the same.

import { useEffect, useId, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode } from "react";
import { useI18n } from "../i18n";

// ---------- Small decorative icons ----------
// Always aria-hidden, so they never change the accessible name of what they sit in.

const ICON_PATHS = {
  error: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7.5v5.5M12 16.5v.01" />
    </>
  ),
  success: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="m8 12.5 2.8 2.8L16.5 9.5" />
    </>
  ),
  info: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 11v5.5M12 7.5v.01" />
    </>
  ),
  globe: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M3 12h18M12 3c2.5 2.6 3.7 5.6 3.7 9s-1.2 6.4-3.7 9c-2.5-2.6-3.7-5.6-3.7-9S9.5 5.6 12 3Z" />
    </>
  ),
  empty: (
    <>
      <path d="M3.5 13.5 6 5.5A2 2 0 0 1 7.9 4h8.2A2 2 0 0 1 18 5.5l2.5 8" />
      <path d="M3.5 13.5V18a2 2 0 0 0 2 2h13a2 2 0 0 0 2-2v-4.5h-5a3 3 0 0 1-6 0h-6Z" />
    </>
  ),
};

function UiIcon({ name, size = 20 }: { name: keyof typeof ICON_PATHS; size?: number }) {
  return (
    <svg
      className="icon"
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.9"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {ICON_PATHS[name]}
    </svg>
  );
}

// ---------- Button ----------

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: "primary" | "secondary" | "danger" | "ghost";
  // Shows a spinner and blocks clicks while work is in progress (prevents double submits).
  busy?: boolean;
  block?: boolean;
}

export function Button({ variant = "primary", busy = false, block = false, children, disabled, ...rest }: ButtonProps) {
  const className = ["btn", `btn-${variant}`, block ? "btn-block" : ""].join(" ").trim();
  return (
    <button className={className} disabled={disabled || busy} aria-busy={busy} {...rest}>
      {busy && <span className="spinner" aria-hidden="true" />}
      <span>{children}</span>
    </button>
  );
}

// ---------- Text field ----------

interface FieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  hint?: string;
  error?: string | null;
}

export function Field({ label, hint, error, ...inputProps }: FieldProps) {
  const id = useId();
  const messageId = `${id}-message`;
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input
        id={id}
        className={error ? "input input-error" : "input"}
        aria-invalid={error ? true : undefined}
        aria-describedby={error || hint ? messageId : undefined}
        {...inputProps}
      />
      {error ? (
        <p id={messageId} className="field-error" role="alert">
          {error}
        </p>
      ) : hint ? (
        <p id={messageId} className="field-hint">
          {hint}
        </p>
      ) : null}
    </div>
  );
}

// ---------- Messages ----------

export function Alert({ kind = "error", children }: { kind?: "error" | "success" | "info"; children: ReactNode }) {
  return (
    <div className={`alert alert-${kind}`} role={kind === "error" ? "alert" : "status"}>
      <span className="alert-icon">
        <UiIcon name={kind} />
      </span>
      <div className="alert-text">{children}</div>
    </div>
  );
}

// A short message that appears at the bottom and disappears by itself.
export function Toast({ message, onDone }: { message: string | null; onDone: () => void }) {
  useEffect(() => {
    if (!message) {
      return;
    }
    const timer = window.setTimeout(onDone, 3500);
    return () => window.clearTimeout(timer);
  }, [message, onDone]);

  if (!message) {
    return null;
  }
  return (
    <div className="toast" role="status">
      <UiIcon name="success" size={18} />
      <span>{message}</span>
    </div>
  );
}

// ---------- States of a page ----------

export function LoadingScreen() {
  const { t } = useI18n();
  return (
    <div className="center-screen" role="status">
      <span className="spinner spinner-large" aria-hidden="true" />
      <p>{t("common.loading")}</p>
    </div>
  );
}

// Grey placeholder rows shown while a table is loading.
export function SkeletonRows({ rows = 4 }: { rows?: number }) {
  return (
    <div className="skeleton-list" aria-hidden="true">
      {Array.from({ length: rows }, (_, index) => (
        <div key={index} className="skeleton-row" />
      ))}
    </div>
  );
}

export function EmptyState({ message, action }: { message: string; action?: ReactNode }) {
  return (
    <div className="empty-state">
      <div className="empty-icon" aria-hidden="true">
        <UiIcon name="empty" size={30} />
      </div>
      <p>{message}</p>
      {action}
    </div>
  );
}

export function ErrorState({ message, onRetry }: { message: string; onRetry: () => void }) {
  const { t } = useI18n();
  return (
    <div className="empty-state error-state">
      <Alert>{message}</Alert>
      <Button variant="secondary" onClick={onRetry}>
        {t("common.retry")}
      </Button>
    </div>
  );
}

// ---------- Dialog ----------

interface DialogProps {
  title: string;
  onClose: () => void;
  children: ReactNode;
  footer?: ReactNode;
}

// Open dialogs, newest last. Escape closes only the newest one (a dialog can open another on top).
const openDialogs: string[] = [];

export function Dialog({ title, onClose, children, footer }: DialogProps) {
  const titleId = useId();

  useEffect(() => {
    openDialogs.push(titleId);
    return () => {
      const index = openDialogs.lastIndexOf(titleId);
      if (index >= 0) openDialogs.splice(index, 1);
    };
  }, [titleId]);

  // Close with the Escape key, like users expect from a dialog.
  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape" && openDialogs[openDialogs.length - 1] === titleId) {
        onClose();
      }
    }
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [onClose, titleId]);

  // The page behind the dialog should not scroll while the dialog is open.
  useEffect(() => {
    document.body.classList.add("has-dialog");
    // Only when the last open dialog closes (another dialog may still be open below this one).
    return () => {
      if (openDialogs.length === 0) document.body.classList.remove("has-dialog");
    };
  }, []);

  return (
    <div className="dialog-backdrop" onMouseDown={onClose}>
      <div
        className="dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        onMouseDown={(event) => event.stopPropagation()}
      >
        <h2 id={titleId}>{title}</h2>
        <div className="dialog-body">{children}</div>
        {footer && <div className="dialog-footer">{footer}</div>}
      </div>
    </div>
  );
}

interface ConfirmDialogProps {
  title: string;
  body: string;
  confirmLabel: string;
  danger?: boolean;
  busy?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

// Asks "are you sure?" before an action that affects other people.
export function ConfirmDialog({ title, body, confirmLabel, danger, busy, onConfirm, onCancel }: ConfirmDialogProps) {
  const { t } = useI18n();
  return (
    <Dialog
      title={title}
      onClose={onCancel}
      footer={
        <>
          <Button variant="ghost" onClick={onCancel} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button variant={danger ? "danger" : "primary"} onClick={onConfirm} busy={busy}>
            {confirmLabel}
          </Button>
        </>
      }
    >
      <p>{body}</p>
    </Dialog>
  );
}

// ---------- Language switch ----------

export function LanguageSwitch() {
  const { language, setLanguage, t } = useI18n();
  return (
    <button
      type="button"
      className="btn btn-ghost btn-small lang-switch"
      lang={language === "ar" ? "en" : "ar"}
      onClick={() => setLanguage(language === "ar" ? "en" : "ar")}
    >
      <UiIcon name="globe" size={18} />
      <span>{t("app.language")}</span>
    </button>
  );
}
