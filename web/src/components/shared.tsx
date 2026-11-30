// Larger shared pieces used by several pages: loading data, form controls, paging and the invite code dialog.

import { useCallback, useEffect, useId, useState, type ReactNode, type SelectHTMLAttributes } from "react";
import { useI18n } from "../i18n";
import { Button, Dialog } from "./ui";

// ---------- Loading data for a page ----------

interface Loaded<T> {
  // null while loading (or after an error).
  data: T | null;
  // The thrown error, or null.
  error: unknown;
  reload: () => void;
}

// Calls "loader" when the page opens and whenever "loader" changes.
// Wrap the loader in useCallback so it only changes when its inputs change.
export function useLoad<T>(loader: () => Promise<T>): Loaded<T> {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    // If the inputs change while a request is running, the older answer must be ignored.
    let isLatest = true;
    setError(null);

    loader()
      .then((result) => {
        if (isLatest) {
          setData(result);
        }
      })
      .catch((loadError) => {
        if (isLatest) {
          setData(null);
          setError(loadError);
        }
      });

    return () => {
      isLatest = false;
    };
  }, [loader, version]);

  const reload = useCallback(() => setVersion((current) => current + 1), []);
  return { data, error, reload };
}

// ---------- Form controls ----------

interface SelectFieldProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label: string;
  children: ReactNode;
}

export function SelectField({ label, children, ...selectProps }: SelectFieldProps) {
  const id = useId();
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <select id={id} className="input" {...selectProps}>
        {children}
      </select>
    </div>
  );
}

export function CheckboxField({ label, checked, onChange }: { label: string; checked: boolean; onChange: (checked: boolean) => void }) {
  const id = useId();
  return (
    <div className="checkbox-field">
      <input id={id} type="checkbox" checked={checked} onChange={(event) => onChange(event.target.checked)} />
      <label htmlFor={id}>{label}</label>
    </div>
  );
}

// ---------- Paging ----------

export function Pagination({ pageIndex, pageSize, totalCount, onChange }: {
  pageIndex: number;
  pageSize: number;
  totalCount: number;
  onChange: (pageIndex: number) => void;
}) {
  const { t } = useI18n();
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));

  if (pageCount === 1) {
    return null;
  }

  return (
    <div className="pagination">
      <Button variant="secondary" disabled={pageIndex <= 1} onClick={() => onChange(pageIndex - 1)}>
        {t("common.previous")}
      </Button>
      <span className="muted">{t("common.pageOf", { page: String(pageIndex), pages: String(pageCount) })}</span>
      <Button variant="secondary" disabled={pageIndex >= pageCount} onClick={() => onChange(pageIndex + 1)}>
        {t("common.next")}
      </Button>
    </div>
  );
}

// ---------- Invite code ----------

// ---------- New staff logins ----------

// A first password that is easy to read aloud: 4 letters + 4 digits, for example "Kqwm4821".
// The person must change it at the first login, so it only has to survive until then.
export function generateFirstPassword(): string {
  const letters = "abcdefghjkmnpqrstuvwxyz";
  const random = new Uint32Array(8);
  crypto.getRandomValues(random);
  const head = Array.from(random.slice(0, 4), (n) => letters[n % letters.length]).join("");
  const digits = Array.from(random.slice(4), (n) => String(n % 10)).join("");
  return head.charAt(0).toUpperCase() + head.slice(1) + digits;
}

// Shown once after creating a teacher or an assistant, or after setting a new password:
// the login details to hand over. The person must choose a new password at the first login.
export function CredentialsDialog({ title, username, password, onClose }: {
  title: string;
  username: string | null;
  password: string;
  onClose: () => void;
}) {
  const { t } = useI18n();
  const [copied, setCopied] = useState(false);

  async function copy() {
    const text = username ? `${t("staff.username")}: ${username}\n${t("staff.firstPassword")}: ${password}` : password;
    await navigator.clipboard.writeText(text);
    setCopied(true);
  }

  return (
    <Dialog title={title} onClose={onClose} footer={<Button onClick={onClose}>{t("common.close")}</Button>}>
      <p>{t("staff.handOver")}</p>
      <dl className="details" dir="ltr">
        {username && (
          <div>
            <dt>{t("staff.username")}</dt>
            <dd className="invite-code">{username}</dd>
          </div>
        )}
        <div>
          <dt>{t("staff.firstPassword")}</dt>
          <dd className="invite-code">{password}</dd>
        </div>
      </dl>
      <p className="muted small">{t("staff.mustChange")}</p>
      <Button variant="secondary" onClick={copy}>
        {copied ? t("common.copied") : t("common.copy")}
      </Button>
    </Dialog>
  );
}
