import { useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import * as api from "../api/endpoints";
import { AuthLayout } from "../components/layouts";
import { Alert, Button, Field } from "../components/ui";
import { useI18n } from "../i18n";
import { isEgyptianMobile } from "../validation";
import { AcceptInvitePage } from "./AcceptInvitePage";

// "Forgot password": step 1 asks for the mobile number and emails a code;
// step 2 is the same screen as an invite: number, code, new password.
export function ForgotPasswordPage() {
  const { t, errorMessage } = useI18n();

  const [phone, setPhone] = useState("");
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    if (!isEgyptianMobile(phone)) {
      setPhoneError(t("validation.phone"));
      return;
    }
    setPhoneError(null);

    setBusy(true);
    try {
      await api.forgotPassword(phone);
      setSent(true);
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  if (sent) {
    return <AcceptInvitePage mode="reset" initialPhone={phone} />;
  }

  return (
    <AuthLayout title={t("forgot.title")} subtitle={t("forgot.subtitle")}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}

        <Field
          label={t("login.phone")}
          type="tel"
          inputMode="numeric"
          autoComplete="username"
          dir="ltr"
          placeholder={t("login.phonePlaceholder")}
          value={phone}
          onChange={(event) => setPhone(event.target.value)}
          error={phoneError}
          autoFocus
          required
        />

        <Button type="submit" block busy={busy} disabled={!phone}>
          {t("forgot.send")}
        </Button>
      </form>

      <p className="muted small">{t("forgot.noEmail")}</p>
      <p className="auth-footer">
        <Link to="/login">{t("invite.backToLogin")}</Link>
      </p>
    </AuthLayout>
  );
}
