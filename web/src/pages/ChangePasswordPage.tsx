import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import * as api from "../api/endpoints";
import { useAuth } from "../auth/AuthContext";
import { AuthLayout } from "../components/layouts";
import { Alert, Button, Field } from "../components/ui";
import { useI18n } from "../i18n";
import { isStrongPassword } from "../validation";

// The first page after login for someone whose password was chosen by the owner or the teacher.
// Nothing else opens until they choose their own (the API refuses other calls too).
// Also reachable later from the menu to change the password at any time.
export function ChangePasswordPage() {
  const { t, errorMessage } = useI18n();
  const { session, startSession } = useAuth();
  const navigate = useNavigate();

  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [repeat, setRepeat] = useState("");
  const [nextError, setNextError] = useState<string | null>(null);
  const [repeatError, setRepeatError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  if (!session) {
    return null;
  }
  const required = session.account.mustChangePassword;

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    const strong = isStrongPassword(next);
    const same = next === repeat;
    setNextError(strong ? null : t("validation.password"));
    setRepeatError(same ? null : t("validation.passwordRepeat"));
    if (!strong || !same) {
      return;
    }

    setBusy(true);
    try {
      await api.changePassword(current, next);
      // The session stays valid; only the "must change" mark goes away.
      startSession({ ...session!, account: { ...session!.account, mustChangePassword: false } });
      navigate("/", { replace: true });
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout title={t("password.title")} subtitle={required ? t("password.requiredSubtitle") : t("password.subtitle")}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}

        <Field
          label={required ? t("password.given") : t("password.current")}
          type="password"
          autoComplete="current-password"
          dir="ltr"
          value={current}
          onChange={(event) => setCurrent(event.target.value)}
          autoFocus
          required
        />
        <Field
          label={t("password.new")}
          type="password"
          autoComplete="new-password"
          dir="ltr"
          hint={t("invite.passwordHint")}
          value={next}
          onChange={(event) => setNext(event.target.value)}
          error={nextError}
          required
        />
        <Field
          label={t("password.repeat")}
          type="password"
          autoComplete="new-password"
          dir="ltr"
          value={repeat}
          onChange={(event) => setRepeat(event.target.value)}
          error={repeatError}
          required
        />

        <Button type="submit" block busy={busy} disabled={!current || !next || !repeat}>
          {t("password.submit")}
        </Button>
      </form>
    </AuthLayout>
  );
}
