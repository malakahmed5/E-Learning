import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import * as api from "../api/endpoints";
import { useAuth } from "../auth/AuthContext";
import { getDeviceId } from "../auth/deviceId";
import { AuthLayout } from "../components/layouts";
import { Alert, Button, Field } from "../components/ui";
import { useI18n } from "../i18n";

// Step 1 of login: phone number and password.
// The login box takes a mobile number, an email or a username. Everyone then gets a code by email.
export function LoginPage() {
  const { t, errorMessage } = useI18n();
  const { startSession } = useAuth();
  const navigate = useNavigate();

  const [phone, setPhone] = useState("");
  const [password, setPassword] = useState("");
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    setPhoneError(null);

    setBusy(true);
    try {
      const response = await api.login(phone, password, getDeviceId());

      if (response.status === "Authenticated" && response.session) {
        startSession(response.session);
        navigate("/");
        return;
      }

      // Staff: a code was emailed. Carry the challenge token to the next screen in memory only (never in the URL).
      navigate("/two-factor", { state: { challengeToken: response.challengeToken, codeSentTo: response.codeSentTo } });
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthLayout title={t("login.title")} subtitle={t("login.subtitle")}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}

        <Field
          label={t("login.identifier")}
          autoComplete="username"
          autoCapitalize="none"
          dir="ltr"
          placeholder={t("login.identifierPlaceholder")}
          value={phone}
          onChange={(event) => setPhone(event.target.value)}
          error={phoneError}
          required
        />
        <Field
          label={t("login.password")}
          type="password"
          autoComplete="current-password"
          dir="ltr"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          required
        />

        <p className="auth-footer">
          <Link to="/forgot-password">{t("login.forgot")}</Link>
        </p>

        <Button type="submit" block busy={busy} disabled={!phone || !password}>
          {t("login.submit")}
        </Button>
      </form>

      <p className="auth-footer">
        <Link to="/activate">{t("login.firstTime")}</Link>
      </p>
    </AuthLayout>
  );
}
