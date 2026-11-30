import { useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import * as api from "../api/endpoints";
import { AuthLayout } from "../components/layouts";
import { Alert, Button, Field } from "../components/ui";
import { useI18n } from "../i18n";
import { isEgyptianMobile, isStrongPassword } from "../validation";

// Sets a password with a one-time code from an email:
//   mode "invite": a new teacher or assistant sets the first password with the invite code.
//   mode "reset":  anyone who forgot the password sets a new one with the reset code.
export function AcceptInvitePage({ mode = "invite", initialPhone = "" }: { mode?: "invite" | "reset"; initialPhone?: string }) {
  const { t, errorMessage } = useI18n();

  const [phone, setPhone] = useState(initialPhone);
  const isReset = mode === "reset";
  const title = isReset ? t("forgot.title") : t("invite.title");
  const [inviteCode, setInviteCode] = useState("");
  const [password, setPassword] = useState("");
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [passwordError, setPasswordError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    const phoneIsValid = isEgyptianMobile(phone);
    const passwordIsValid = isStrongPassword(password);
    setPhoneError(phoneIsValid ? null : t("validation.phone"));
    setPasswordError(passwordIsValid ? null : t("validation.password"));
    if (!phoneIsValid || !passwordIsValid) {
      return;
    }

    setBusy(true);
    try {
      await api.acceptInvite(phone, inviteCode, password);
      setDone(true);
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  if (done) {
    return (
      <AuthLayout title={title}>
        <Alert kind="success">{isReset ? t("forgot.success") : t("invite.success")}</Alert>
        <Link className="btn btn-primary btn-block" to="/login">
          {t("invite.backToLogin")}
        </Link>
      </AuthLayout>
    );
  }

  return (
    <AuthLayout title={title} subtitle={isReset ? t("forgot.codeSubtitle") : t("invite.subtitle")}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}

        <Field
          label={t("login.phone")}
          type="tel"
          inputMode="numeric"
          dir="ltr"
          placeholder={t("login.phonePlaceholder")}
          value={phone}
          onChange={(event) => setPhone(event.target.value)}
          error={phoneError}
          required
        />
        <Field
          label={isReset ? t("forgot.code") : t("invite.code")}
          dir="ltr"
          autoComplete="off"
          placeholder={t("invite.codePlaceholder")}
          value={inviteCode}
          onChange={(event) => setInviteCode(event.target.value.toUpperCase())}
          required
        />
        <Field
          label={t("invite.newPassword")}
          type="password"
          autoComplete="new-password"
          dir="ltr"
          hint={t("invite.passwordHint")}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          error={passwordError}
          required
        />

        <Button type="submit" block busy={busy} disabled={!phone || !inviteCode || !password}>
          {isReset ? t("forgot.submit") : t("invite.submit")}
        </Button>
      </form>

      <p className="auth-footer">
        <Link to="/login">{t("invite.backToLogin")}</Link>
      </p>
    </AuthLayout>
  );
}
